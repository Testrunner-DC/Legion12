using System.Reflection;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class IncrementalReadAuditTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private static readonly L12AdminAuditContext Context = new("synthetic-read-audit", "admin.analytics.read");
    private static void Append(L12PlatformStore store, L12AccountView actor, string target = "synthetic")
        => store.RecordAdminRead(actor, L12Permission.AdminAnalyticsRead, "analytics", "read-card-list", target, Context);

    [Fact]
    public void ReadAuditChangesOnlyTheCanonicalLedgerNotCoreMirrorOrRollback()
    {
        using var f = new RankedIdentityFixture();
        var version = f.Store.Version;
        var mirror = File.ReadAllBytes(f.Path);
        var rollback = RankedIdentityTestState.RollbackCache(f.Store);
        var core = Scalar(f.Store, "SELECT snapshot_sha256 || ':' || storage_revision || ':' || business_version || ':' || updated_utc FROM platform_state;");
        Append(f.Store, f.Admin);
        Assert.Equal(version, f.Store.Version);
        Assert.Equal(core, Scalar(f.Store, "SELECT snapshot_sha256 || ':' || storage_revision || ':' || business_version || ':' || updated_utc FROM platform_state;"));
        Assert.Equal(mirror, File.ReadAllBytes(f.Path));
        Assert.Same(rollback, RankedIdentityTestState.RollbackCache(f.Store));
        Assert.Single(f.Store.AdminAudit(category: "analytics"), row => row.Target == "synthetic");
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Single(restarted.AdminAudit(category: "analytics"), row => row.Target == "synthetic");
    }

    [Fact]
    public void IndependentReadDoesNotRunTheFullSaveFailureHooks()
    {
        using var f = new RankedIdentityFixture();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage is "before-snapshot-write" or "after-rollback-serialize")
                throw new IOException("full platform work is forbidden for isolated reads");
        };
        Append(f.Store, f.Admin);
        Assert.Single(f.Store.AdminAudit(category: "analytics"));
    }

    [Fact]
    public async Task BlockedPlatformWriterDoesNotBlockAuditOnThePlatformGate()
    {
        using var f = new RankedIdentityFixture();
        var adminToken = f.Store.Login("Admin", "L12master").Token;
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage != "before-commit") return;
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(8))) throw new TimeoutException("synthetic read audit barrier");
        };
        var writer = Task.Factory.StartNew(() => f.Store.Register("auditwriter", "Password123!"),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        Task? read = null;
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(3)));
            read = Task.Run(() => Append(f.Store, f.Admin));
            await Assert.ThrowsAsync<L12PlatformStorageUnavailableException>(async () =>
                await read.WaitAsync(TimeSpan.FromSeconds(3)));
            Assert.NotNull(f.Store.AuthenticateTokenSession(adminToken));
        }
        finally
        {
            release.Set();
            Assert.True((await writer).Success);
            if (read is not null) { try { await read; } catch (L12PlatformStorageUnavailableException) { } }
            f.Store.StorageFailureInjector = null;
        }
    }

    [Fact]
    public void StaleInstanceAndRevokedPermissionCannotAppendAReadAudit()
    {
        using var f = new RankedIdentityFixture();
        var stale = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        f.Store.Register("auditnew", "Password123!");
        Assert.ThrowsAny<L12PlatformStorageUnavailableException>(() => Append(stale, f.Admin));
        f.Store.ExecuteAdminTransaction(() =>
        {
            var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(f.Store)!;
            var accounts = (System.Collections.IEnumerable)data.GetType().GetProperty("Accounts")!.GetValue(data)!;
            var account = accounts.Cast<object>().Single(row => (string)row.GetType().GetProperty("Id")!.GetValue(row)! == f.Admin.Id);
            account.GetType().GetProperty("Role")!.SetValue(account, "player");
            RankedIdentityTestState.RequestSave(f.Store);
            return true;
        });
        Assert.Throws<UnauthorizedAccessException>(() => Append(f.Store, f.Admin));
    }

    [Fact]
    public void QueryRejectsMetadataThatDisagreesWithChecksummedPayload()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        Execute(f.Store, "UPDATE admin_audit_events SET category='altered' WHERE category='analytics';");
        Assert.Throws<InvalidDataException>(() => f.Store.AdminAudit(category: "analytics"));
    }

    [Fact]
    public void AccountOnlySaveReusesItsTransactionLocalAuditValidation()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var before = AuditLedgerDigest(f.Store);
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        f.Store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "synthetic-audit-reuse");
        var measured = scope.Complete();
        Assert.Equal(0, measured.InstrumentationErrors);
        // One transaction-local migration filter and one complete window read.
        Assert.Equal(2, measured.AuditDomainStatements);
        Assert.Equal(before, AuditLedgerDigest(f.Store));
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(L12GameEngine.ValidOnlyResponseMode, restarted.ResponsePreference(f.Admin.Id));
        Assert.Equal(before, AuditLedgerDigest(restarted));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AccountOnlySaveStillRejectsAuditMetadataOrStagedBodyConflict(bool mutateAfterMerge)
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        f.Store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "synthetic-audit-stage");
        var core = Scalar(f.Store, "SELECT snapshot_sha256 FROM platform_state;");
        if (!mutateAfterMerge)
            Execute(f.Store, "UPDATE admin_audit_events SET category='altered' WHERE category='analytics';");
        else
            f.Store.StorageFailureInjector = stage =>
            {
                if (stage != "before-audit-append") return;
                var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(f.Store)!;
                var audits = (System.Collections.IEnumerable)data.GetType().GetProperty("AdminAudit")!.GetValue(data)!;
                var audit = audits.Cast<object>().Single(row =>
                    (string?)row.GetType().GetProperty("Category")!.GetValue(row) == "analytics");
                audit.GetType().GetProperty("Comment")!.SetValue(audit, "synthetic conflicting staged body");
            };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                f.Store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "synthetic-audit-reject"));
        }
        finally { f.Store.StorageFailureInjector = null; }
        Assert.Equal(core, Scalar(f.Store, "SELECT snapshot_sha256 FROM platform_state;"));
    }

    [Fact]
    public void StartupAuditImageCannotAuthorizeAChangedRowOnFirstWrite()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        var core = Scalar(restarted, "SELECT snapshot_sha256 FROM platform_state;");
        Execute(restarted, "UPDATE admin_audit_events SET category='altered' WHERE category='analytics';");
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            restarted.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "synthetic-first-reject"));
        Assert.Equal(core, Scalar(restarted, "SELECT snapshot_sha256 FROM platform_state;"));
    }

    private static void WarmAuditMerge(RankedIdentityFixture fixture)
    {
        var store = fixture.Store;
        store.ApplyResponsePreference(fixture.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "audit-cold");
        store.ApplyResponsePreference(fixture.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-warm");
        store.ApplyResponsePreference(fixture.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "audit-hit");
        Assert.True(store.LastAuditReusedRows > 0);
        Assert.Equal(store.LastAuditAppend.Compared, (long)store.LastAuditReusedRows);
    }

    [Theory]
    [InlineData(12)]
    [InlineData(4096)]
    public void AppendRejectsPostMergeMutationForBothWarmAndOversizedRows(int size)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        Append(store, f.Admin, new string('x', size));
        if (size < 2048) WarmAuditMerge(f);
        else store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "audit-large");
        var before = AuditLedgerDigest(store);
        var revision = store.Version;
        var edited = false;
        store.StorageFailureInjector = stage =>
        {
            if (stage != "before-audit-append") return;
            var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(store)!;
            var audits = (System.Collections.IEnumerable)data.GetType().GetProperty("AdminAudit")!.GetValue(data)!;
            var row = audits.Cast<object>().Single(r => (string?)r.GetType().GetProperty("Category")!.GetValue(r) == "analytics");
            var date = row.GetType().GetProperty("CreatedAt")!;
            var original = (DateTimeOffset)date.GetValue(row)!;
            date.SetValue(row, original.ToOffset(original.Offset == TimeSpan.Zero ? TimeSpan.FromHours(1) : TimeSpan.Zero));
            edited = true;
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-offset"));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.True(edited);
        Assert.Equal(revision, store.Version);
        Assert.Equal(before, AuditLedgerDigest(store));
    }

    [Theory]
    [InlineData("body")]
    [InlineData("digest")]
    [InlineData("body-and-digest")]
    [InlineData("metadata")]
    [InlineData("staged")]
    public void WarmMergeRejectsChangedInputsEvenWithTheSameIdAndRevision(string change)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        Append(store, f.Admin, "warm-one");
        WarmAuditMerge(f);
        var version = store.Version;
        var generation = RankedIdentityTestState.CommittedProjection(store);
        var original = (string)Scalar(store, "SELECT payload_json FROM admin_audit_events WHERE category='analytics';")!;
        var changed = original.Replace("warm-one", "warm-two", StringComparison.Ordinal);
        Assert.NotEqual(original, changed);
        Assert.Equal(original.Length, changed.Length);
        if (change == "staged")
        {
            var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(store)!;
            var rows = (System.Collections.IEnumerable)data.GetType().GetProperty("AdminAudit")!.GetValue(data)!;
            var item = rows.Cast<object>().Single(row => (string?)row.GetType().GetProperty("Target")!.GetValue(row) == "warm-one");
            item.GetType().GetProperty("Target")!.SetValue(item, "warm-two");
        }
        else if (change == "metadata")
        {
            // NULL and empty must not be conflated by a cached metadata comparison.
            Execute(store, "UPDATE admin_audit_events SET command_id='' WHERE category='analytics';");
        }
        else
        {
            using var db = Open(store);
            using var command = db.CreateCommand();
            command.CommandText = """
                UPDATE admin_audit_events SET payload_json=$body,payload_sha256=$sha WHERE category='analytics';
                """;
            command.Parameters.AddWithValue("$body", change == "digest" ? original : changed);
            var digestInput = change == "body" ? original : changed;
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(digestInput));
            command.Parameters.AddWithValue("$sha", Convert.ToHexString(hash).ToLowerInvariant());
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        var ledger = AuditLedgerDigest(store);
        var core = Scalar(store, "SELECT storage_revision || ':' || snapshot_sha256 FROM platform_state;");
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-reject"));
        Assert.Equal(core, Scalar(store, "SELECT storage_revision || ':' || snapshot_sha256 FROM platform_state;"));
        Assert.Equal(version, store.Version);
        Assert.Equal(L12GameEngine.ValidOnlyResponseMode, store.ResponsePreference(f.Admin.Id));
        Assert.Same(generation, RankedIdentityTestState.CommittedProjection(store));
        Assert.Equal(ledger, AuditLedgerDigest(store));
    }

    [Fact]
    public void WarmMergeRejectsTextAndBlobKeysDecodingToTheSameAuditId()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        Append(store, f.Admin, "duplicate-id");
        WarmAuditMerge(f);
        var version = store.Version;
        var core = Scalar(store, "SELECT storage_revision || ':' || snapshot_sha256 FROM platform_state;");
        // Both copies have valid and identical bodies. Only the SQLite key storage class differs.
        Execute(store, """
            INSERT INTO admin_audit_events
                (id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256)
            SELECT CAST(id AS BLOB),created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256
            FROM admin_audit_events WHERE category='analytics' AND typeof(id)='text';
            """);
        const string duplicate = """
            SELECT COUNT(*) FROM admin_audit_events t JOIN admin_audit_events b ON t.id=CAST(b.id AS TEXT)
            WHERE t.category='analytics' AND typeof(t.id)='text' AND typeof(b.id)='blob';
            """;
        Assert.Equal(1L, Scalar(store, duplicate));
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-duplicate-id"));
        Assert.Equal(version, store.Version);
        Assert.Equal(core, Scalar(store, "SELECT storage_revision || ':' || snapshot_sha256 FROM platform_state;"));
        Assert.Equal(1L, Scalar(store, duplicate));
    }

    [Fact]
    public void WarmMergeAbsorbsIndependentAppendsAfterFailedCommitWithoutReplayingThem()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        Append(store, f.Admin, "warm");
        WarmAuditMerge(f);
        var compared = store.LastAuditAppend.Compared;
        var version = store.Version;
        Append(store, f.Admin, "before-failure");
        var failed = false;
        store.StorageFailureInjector = stage =>
        {
            if (stage != "after-rollback-serialize") return;
            failed = true;
            throw new IOException("synthetic warm audit failure");
        };
        void SavePreference() => store.ApplyResponsePreference(f.Admin.Id,
            L12GameEngine.DefaultResponseMode, "audit-retry");
        try { Assert.Throws<L12PlatformStorageUnavailableException>(SavePreference); }
        finally { store.StorageFailureInjector = null; }
        Assert.True(failed);
        Append(store, f.Admin, "after-failure");
        Assert.Equal(version, store.Version);
        var ledger = AuditLedgerDigest(store);
        SavePreference();
        Assert.Equal(version + 1, store.Version);
        Assert.Equal(compared + 2, store.LastAuditAppend.Compared);
        Assert.Equal(0, store.LastAuditAppend.Inserted);
        Assert.Equal(ledger, AuditLedgerDigest(store));
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(L12GameEngine.DefaultResponseMode, restarted.ResponsePreference(f.Admin.Id));
        Assert.Equal(ledger, AuditLedgerDigest(restarted));
    }

    [Fact]
    public void OversizeAuditStillUsesFullValidationAlongsideHotRows()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        Append(store, f.Admin, "small");
        WarmAuditMerge(f);
        var hits = store.LastAuditReusedRows;
        Append(store, f.Admin, new string('x', 9 * 1024 * 1024));
        store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-mixed");
        store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "audit-mixed-repeat");
        Assert.Equal(hits, store.LastAuditReusedRows);
        Assert.Equal(hits + 1L, store.LastAuditAppend.Compared);
        Execute(store, "UPDATE admin_audit_events SET payload_sha256='bad' WHERE length(payload_json)>4096;");
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "audit-large-reject"));
    }

    [Fact]
    public void AuditValidationIdentityCoversEveryPersistedFieldAndExactDateOffset()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var payload = (string)Scalar(f.Store, "SELECT payload_json FROM admin_audit_events;")!;
        var rowType = typeof(L12PlatformStore).GetNestedType("AdminAuditRow", BindingFlags.NonPublic)!;
        var identityType = typeof(L12PlatformStore).GetNestedType("AuditContentIdentity", BindingFlags.NonPublic)!;
        var capture = identityType.GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic)!;
        object Row() => System.Text.Json.JsonSerializer.Deserialize(payload, rowType)!;
        var original = Row();
        var expected = capture.Invoke(null, [original]);
        var properties = rowType.GetProperties();
        var identityNames = identityType.GetProperties().Select(property => property.Name)
            .Where(name => name is not "CreatedAtTicks" and not "CreatedAtOffsetTicks").Append("CreatedAt");
        Assert.Equal(properties.Select(property => property.Name).Order(), identityNames.Order());
        foreach (var property in properties)
        {
            var changed = Row();
            object value = property.PropertyType == typeof(string) ? "synthetic changed " + property.Name
                : property.PropertyType == typeof(bool) ? !(bool)property.GetValue(changed)!
                : property.PropertyType == typeof(long?) ? 39483L
                : property.PropertyType == typeof(DateTimeOffset) ? ((DateTimeOffset)property.GetValue(changed)!).AddMinutes(1)
                : throw new InvalidOperationException("New audit value type needs identity coverage");
            property.SetValue(changed, value);
            Assert.NotEqual(expected, capture.Invoke(null, [changed]));
        }
        var differentOffset = Row();
        var createdAt = rowType.GetProperty("CreatedAt")!;
        var originalDate = (DateTimeOffset)createdAt.GetValue(original)!;
        var changedOffset = originalDate.Offset == TimeSpan.FromHours(8) ? TimeSpan.Zero : TimeSpan.FromHours(8);
        // Same local ticks, different offset: dropping only OffsetTicks must fail this guard.
        createdAt.SetValue(differentOffset, new DateTimeOffset(originalDate.Ticks, changedOffset));
        Assert.NotEqual(expected, capture.Invoke(null, [differentOffset]));
    }

    [Fact]
    public void AuditValidationProofCannotCrossConnectionOrTransactionLifetime()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(f.Store)!;
        var merge = typeof(L12PlatformStore).GetMethod("MergeIndependentAudit", BindingFlags.Static | BindingFlags.NonPublic)!;
        using var connection = Open(f.Store);
        using var transaction = connection.BeginTransaction();
        var proof = merge.Invoke(null, [connection, data, transaction, true])!;
        var require = proof.GetType().GetMethod("RequireScope", BindingFlags.Instance | BindingFlags.NonPublic)!;
        require.Invoke(proof, [connection, transaction]);
        using var other = Open(f.Store);
        var wrongConnection = Assert.Throws<TargetInvocationException>(() => require.Invoke(proof, [other, transaction]));
        Assert.IsType<InvalidOperationException>(wrongConnection.InnerException);
        transaction.Rollback();
        var retired = Assert.Throws<TargetInvocationException>(() => require.Invoke(proof, [connection, transaction]));
        Assert.IsType<InvalidOperationException>(retired.InnerException);
        using var next = connection.BeginTransaction();
        var wrongTransaction = Assert.Throws<TargetInvocationException>(() => require.Invoke(proof, [connection, next]));
        Assert.IsType<InvalidOperationException>(wrongTransaction.InnerException);
    }

    [Fact]
    public void AuditValidationUnionPreservesLatestWindowTieOrderAndAllLedgerRows()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var payload = System.Text.Json.Nodes.JsonNode.Parse((string)Scalar(f.Store,
            "SELECT payload_json FROM admin_audit_events;")!)!;
        var created = DateTimeOffset.UtcNow.AddHours(1).ToString("O");
        var ids = Enumerable.Range(0, 5001).Select(index => $"synthetic-tie-{index:D4}").ToArray();
        using (var connection = Open(f.Store))
        using (var transaction = connection.BeginTransaction())
        {
            using var command = connection.CreateCommand(); command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO admin_audit_events VALUES($id,$created,
                    json_extract($payload,'$.Category'),json_extract($payload,'$.Outcome'),
                    json_extract($payload,'$.ActorId'),json_extract($payload,'$.CommandId'),
                    json_extract($payload,'$.CorrelationId'),$payload,$sha);
                """;
            foreach (var id in ids)
            {
                payload["Id"] = id; payload["CreatedAt"] = created;
                var body = payload.ToJsonString();
                command.Parameters.Clear(); command.Parameters.AddWithValue("$id", id); command.Parameters.AddWithValue("$created", created);
                command.Parameters.AddWithValue("$payload", body);
                command.Parameters.AddWithValue("$sha", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body))).ToLowerInvariant());
                command.ExecuteNonQuery();
            }
            transaction.Commit();
        }
        var before = AuditLedgerDigest(f.Store);
        f.Store.ApplyResponsePreference(f.Admin.Id, L12GameEngine.ValidOnlyResponseMode, "synthetic-union-tie");
        Assert.Equal(before, AuditLedgerDigest(f.Store));
        string[] Retained(L12PlatformStore store)
        {
            var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(store)!;
            var rows = (System.Collections.IEnumerable)data.GetType().GetProperty("AdminAudit")!.GetValue(data)!;
            return rows.Cast<object>().Select(row => (string)row.GetType().GetProperty("Id")!.GetValue(row)!).ToArray();
        }
        var expected = ids.OrderByDescending(id => id, StringComparer.Ordinal).Take(5000).ToArray();
        Assert.Equal(expected, Retained(f.Store));
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(expected, Retained(restarted));
        restarted.ApplyResponsePreference(f.Admin.Id, L12GameEngine.DefaultResponseMode, "synthetic-first-write");
        Assert.Equal(5000, restarted.LastAuditReusedRows);
        Assert.Equal(expected, Retained(restarted));
        Assert.Equal(before, AuditLedgerDigest(restarted));
    }

    private static string AuditLedgerDigest(L12PlatformStore store)
    {
        using var connection = Open(store); using var command = connection.CreateCommand();
        command.CommandText = "SELECT id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256 FROM admin_audit_events ORDER BY id;";
        using var reader = command.ExecuteReader();
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        while (reader.Read())
            for (var index = 0; index < reader.FieldCount; index++)
            {
                var bytes = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(reader.IsDBNull(index) ? null : reader.GetString(index));
                hash.AppendData(BitConverter.GetBytes(bytes.Length)); hash.AppendData(bytes);
            }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static object? Scalar(L12PlatformStore store, string sql)
    {
        using var db = Open(store); using var command = db.CreateCommand();
        command.CommandText = sql; return command.ExecuteScalar();
    }
    private static void Execute(L12PlatformStore store, string sql)
    {
        using var db = Open(store); using var command = db.CreateCommand();
        command.CommandText = sql; command.ExecuteNonQuery();
    }
    private static SqliteConnection Open(L12PlatformStore store)
    {
        var db = new SqliteConnection($"Data Source={store.TransactionalStoragePath};Pooling=False");
        db.Open(); return db;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CancellationAndAppendFailureDoNotInvalidateTheBusinessGeneration(bool cancel)
    {
        using var f = new RankedIdentityFixture();
        var rollback = RankedIdentityTestState.RollbackCache(f.Store);
        var generation = RankedIdentityTestState.CommittedProjection(f.Store);
        var before = Convert.ToInt64(Scalar(f.Store, "SELECT count(*) FROM admin_audit_events;"));
        using var cancellation = new CancellationTokenSource();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage != "before-read-audit-commit") return;
            if (cancel) cancellation.Cancel(); else throw new IOException("synthetic isolated append failure");
        };
        void Read() => f.Store.RecordAdminRead(f.Admin, L12Permission.AdminAnalyticsRead,
            "analytics", "read-card-list", "synthetic", Context, cancellation.Token);
        if (cancel) Assert.Throws<OperationCanceledException>(Read);
        else Assert.Throws<L12PlatformStorageUnavailableException>(Read);
        Assert.Equal(before, Convert.ToInt64(Scalar(f.Store, "SELECT count(*) FROM admin_audit_events;")));
        Assert.Same(rollback, RankedIdentityTestState.RollbackCache(f.Store));
        Assert.Same(generation, RankedIdentityTestState.CommittedProjection(f.Store));
        f.Store.StorageFailureInjector = null;
        Append(f.Store, f.Admin);
    }

    [Fact]
    public void FullSaveAbsorbsIncrementalReadAndArchiveCannotResurrectIt()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var row = Assert.Single(f.Store.AdminAudit(category: "analytics"));
        f.Store.Register("auditabsorb", "Password123!");
        Assert.Contains(new L12PlatformStore(f.Path).AdminAudit(), item => item.Id == row.Id);
        f.Store.RunAuditLifecycle(DateTimeOffset.UtcNow.AddDays(32), []);
        Assert.DoesNotContain(f.Store.AdminAudit(), item => item.Id == row.Id);
        f.Store.Register("auditagain", "Password123!");
        Assert.DoesNotContain(new L12PlatformStore(f.Path).AdminAudit(), item => item.Id == row.Id);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DuplicateOrMigratedReadIdNeverReportsSuccess(bool migrated)
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var row = Assert.Single(f.Store.AdminAudit(category: "analytics"));
        var payload = (string)Scalar(f.Store, "SELECT payload_json FROM admin_audit_events WHERE category='analytics';")!;
        var rowType = typeof(L12PlatformStore).GetNestedType("AdminAuditRow", BindingFlags.NonPublic)!;
        var body = System.Text.Json.JsonSerializer.Deserialize(payload, rowType)!;
        if (migrated)
        {
            Execute(f.Store, $"INSERT INTO admin_audit_migrations VALUES('{row.Id}'); DELETE FROM admin_audit_events WHERE id='{row.Id}';");
        }
        var method = typeof(L12PlatformStore).GetMethod("AppendCommittedReadAuditRow", Private)!;
        var generation = RankedIdentityTestState.CommittedProjection(f.Store);
        var error = Assert.Throws<TargetInvocationException>(() => method.Invoke(f.Store,
            [generation, f.Admin, L12Permission.AdminAnalyticsRead, body, CancellationToken.None]));
        Assert.IsAssignableFrom<L12PlatformStorageUnavailableException>(error.InnerException);
        Assert.Same(generation, RankedIdentityTestState.CommittedProjection(f.Store));
    }

    [Theory]
    [InlineData("created")]
    [InlineData("id")]
    public void AuditQueryLimitCannotHideCorruptCreatedOrIdMetadata(string change)
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin, "older");
        Append(f.Store, f.Admin, "latest");
        var latest = f.Store.AdminAudit(category: "analytics", limit: 1).Single();
        Assert.Equal("latest", latest.Target);
        if (change == "created") Execute(f.Store, $"UPDATE admin_audit_events SET created_utc='1900' WHERE id='{latest.Id}';");
        else Execute(f.Store, $"INSERT INTO admin_audit_migrations VALUES('synthetic-migrated'); UPDATE admin_audit_events SET id='synthetic-migrated' WHERE id='{latest.Id}';");
        Assert.Throws<InvalidDataException>(() => f.Store.AdminAudit(category: "analytics", limit: 1));
    }

    [Fact]
    public void UnreadableCanonicalLedgerCannotReturnStaleCompatibilityAudit()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        File.Move(f.Store.TransactionalStoragePath, f.Store.TransactionalStoragePath + ".synthetic-unavailable");
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.AdminAudit());
    }

    [Fact]
    public void FullSaveRejectsSameIdDifferentBodyOutsideTheLatest5000Window()
    {
        using var f = new RankedIdentityFixture();
        Append(f.Store, f.Admin);
        var original = Assert.Single(f.Store.AdminAudit(category: "analytics"));
        Assert.True(f.Store.Register("audittail", "Password123!").Success);
        WarmAuditMerge(f);
        var payload = System.Text.Json.Nodes.JsonNode.Parse((string)Scalar(f.Store,
            "SELECT payload_json FROM admin_audit_events WHERE category='analytics';")!)!;
        using (var db = Open(f.Store))
        using (var tx = db.BeginTransaction())
        {
            using var command = db.CreateCommand();
            command.Transaction = tx;
            command.CommandText = "INSERT INTO admin_audit_events VALUES($id,$created,'analytics','succeeded',$actor,NULL,$correlation,$payload,$sha);";
            for (var index = 0; index < 5001; index++)
            {
                var id = $"synthetic-tail-{index}";
                var created = DateTimeOffset.UtcNow.AddMinutes(-index - 1).ToString("O");
                payload["Id"] = id; payload["CreatedAt"] = created;
                var body = payload.ToJsonString();
                command.Parameters.Clear();
                command.Parameters.AddWithValue("$id", id); command.Parameters.AddWithValue("$created", created);
                command.Parameters.AddWithValue("$actor", f.Admin.Id); command.Parameters.AddWithValue("$correlation", Context.CorrelationId);
                command.Parameters.AddWithValue("$payload", body);
                command.Parameters.AddWithValue("$sha", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body))).ToLowerInvariant());
                command.ExecuteNonQuery();
            }
            payload["Id"] = original.Id; payload["CreatedAt"] = "2000-01-01T00:00:00.0000000+00:00";
            var altered = payload.ToJsonString();
            command.CommandText = "UPDATE admin_audit_events SET created_utc=$created,payload_json=$payload,payload_sha256=$sha WHERE id=$id;";
            command.Parameters.Clear(); command.Parameters.AddWithValue("$id", original.Id);
            command.Parameters.AddWithValue("$created", (string)payload["CreatedAt"]!);
            command.Parameters.AddWithValue("$payload", altered);
            command.Parameters.AddWithValue("$sha", Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(altered))).ToLowerInvariant());
            command.ExecuteNonQuery(); tx.Commit();
        }
        var core = Scalar(f.Store, "SELECT snapshot_sha256 FROM platform_state;");
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.Register("auditbad", "Password123!"));
        Assert.Equal(core, Scalar(f.Store, "SELECT snapshot_sha256 FROM platform_state;"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SeasonFinalizationFullSnapshotAbsorbsIncrementalReadAudit(bool fail)
    {
        using var f = new RankedIdentityFixture();
        var config = f.Store.OperationsConfig(f.Admin);
        var endsAt = DateTimeOffset.UtcNow.AddMinutes(5);
        f.Store.ApplyOperationsConfig(f.Admin, config.Config with
        { Season = config.Config.Season with { EndsAt = endsAt } }, config.Version, "synthetic audit absorption", Context);
        Append(f.Store, f.Admin);
        var row = Assert.Single(f.Store.AdminAudit(category: "analytics"));
        var mirror = File.ReadAllBytes(f.Path);
        f.Store.StorageFailureInjector = stage =>
        {
            if (fail && stage == "before-season-finalization-commit") throw new IOException("synthetic rejected season commit");
        };
        if (fail)
        {
            Assert.ThrowsAny<L12PlatformStorageUnavailableException>(() =>
                f.Store.TryClaimDueSeasonFinalization("synthetic-worker", endsAt, TimeSpan.FromMinutes(1)));
            Assert.Equal(mirror, File.ReadAllBytes(f.Path));
        }
        else
        {
            Assert.NotNull(f.Store.TryClaimDueSeasonFinalization("synthetic-worker", endsAt, TimeSpan.FromMinutes(1)));
            Assert.Contains(row.Id, File.ReadAllText(f.Path));
        }
        f.Store.StorageFailureInjector = null;
        Assert.Single(f.Store.AdminAudit(category: "analytics"));
        Assert.Single(new L12PlatformStore(f.Path).AdminAudit(category: "analytics"));
    }

    [Fact]
    public void IsolatedReadAllocationDoesNotScaleWithFourMiBOfUnrelatedContent()
    {
        using var f = new RankedIdentityFixture();
        f.Store.ExecuteAdminTransaction(() =>
        {
            var data = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(f.Store)!;
            var content = (System.Collections.IDictionary)data.GetType().GetProperty("Content")!.GetValue(data)!;
            var random = new Random(20261013);
            for (var index = 0; index < 16; index++)
            {
                var bytes = new byte[196608]; random.NextBytes(bytes);
                content[$"synthetic-audit-allocation-{index}"] = Convert.ToBase64String(bytes);
            }
            RankedIdentityTestState.RequestSave(f.Store); return true;
        });
        Append(f.Store, f.Admin, "warm");
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var index = 0; index < 4; index++) Append(f.Store, f.Admin, $"isolated-{index}");
        var isolated = GC.GetAllocatedBytesForCurrentThread() - before;
        var gate = RankedIdentityTestState.Gate(f.Store);
        before = GC.GetAllocatedBytesForCurrentThread();
        lock (gate) Append(f.Store, f.Admin, "compatibility-full-save");
        var full = GC.GetAllocatedBytesForCurrentThread() - before;
        Console.WriteLine($"synthetic_4mib_audit isolated_avg_bytes={isolated / 4} compatibility_full_bytes={full}");
        Assert.InRange(isolated / 4, 0, 1024 * 1024);
        Assert.True(full > isolated * 4, "isolated ledger append must not reproduce aggregate-sized allocation");
    }
}
