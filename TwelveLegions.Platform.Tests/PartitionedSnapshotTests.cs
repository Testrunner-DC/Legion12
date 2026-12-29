using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PartitionedSnapshotTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static readonly BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;

    private static object State(L12PlatformStore store)
        => typeof(L12PlatformStore).GetProperty("_data", Instance)!.GetValue(store)!;

    private static System.Collections.IList Rows(L12PlatformStore store, string property)
    {
        var data = State(store);
        return (System.Collections.IList)data.GetType().GetProperty(property)!.GetValue(data)!;
    }

    [Fact]
    public void RankedHistoryLargerThanTheHotBudgetStillAllowsSmallWritesAndDetectsCorrections()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("rankhistory");
        var peer = f.CreateAccount("rankpeer");
        var store = f.Store;
        const string history = "RankedSettlementProfileFacts";
        var rows = Rows(store, history);
        var type = rows.GetType().GetGenericArguments()[0];
        var key = type.GetProperty("MatchId")!;
        var first = type.GetProperty("FirstAccountId")!;
        var second = type.GetProperty("SecondAccountId")!;
        // Use the actual nested before/after profile rows. Ensure the old
        // ordering exceeds the suffix budget even without account data.
        var template = Activator.CreateInstance(type, nonPublic: true)!;
        int count = 9 * 1024 * 1024 / JsonSerializer.SerializeToUtf8Bytes(template).Length + 1;
        for (int i = 0; i < count; i++)
        {
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            key.SetValue(row, $"history-{i:D6}");
            first.SetValue(row, user.Id);
            second.SetValue(row, peer.Id);
            foreach (var part in new[] { "FirstBefore", "FirstAfter", "SecondBefore", "SecondAfter" })
            {
                var snapshot = type.GetProperty(part)!.GetValue(row)!;
                snapshot.GetType().GetProperty("AccountId")!.SetValue(snapshot,
                    part.StartsWith("First", StringComparison.Ordinal) ? user.Id : peer.Id);
            }
            rows.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(store, [true]);
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.23));
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory, store.LastSuffixOutcome);
        VerifyCore(f.Path, 0);

        // An in-place same-length change is not a cache hit. Simulate
        // failure after preparing the replacement and verify the old image.
        var revision = store.Version;
        var priorId = $"history-{count - 1:D6}";
        const string changedId = "history-999999";
        key.SetValue(rows[count - 1], changedId);
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("rank history rollback");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.42)));
        store.StorageFailureInjector = null;
        Assert.Equal(revision, store.Version);
        Assert.Equal(priorId, key.GetValue(Rows(store, history)[count - 1]));
        Assert.Equal(0.23, store.Account(user.Id)!.AudioPreferences!.SfxVolume);
        key.SetValue(Rows(store, history)[count - 1], changedId);
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.42));
        Assert.False(store.LastSavePatchedCore || store.LastSaveReusedHistory);
        Assert.Equal("history-changed", store.LastSuffixOutcome);
        Assert.Null(store.LastSuffixTimings);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(count, Rows(fresh, history).Count);
        Assert.Equal(changedId, key.GetValue(Rows(fresh, history)[count - 1]));
        Assert.Equal(0.42, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
        Assert.True(fresh.Login(user.Username, "Password123!").Success);
        Assert.True(fresh.LastSavePatchedCore && fresh.LastSaveReusedHistory, fresh.LastSuffixOutcome);
        VerifyCore(f.Path, 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FullWriteRollbackMatchesMigrationFieldsAcrossTheSuffixLimit(bool oversized)
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("prefixcapture");
        var store = f.Store;
        var account = Rows(store, "Accounts")[0]!;
        var reason = oversized ? new string('z', 8 * 1024 * 1024) : "],\"Accounts\":[";
        account.GetType().GetProperty("DisabledReason")!.SetValue(account, reason);
        var content = (System.Collections.IDictionary)State(store).GetType().GetProperty("Content")!
            .GetValue(State(store))!;
        content["PrefixCapture"] = new string('中', 17001) + "},\"Accounts\":[";
        SeedHistory(store);
        Assert.Equal(!oversized, store.LastSaveCapturedHistory);
        Assert.False(store.LastSaveReusedHistory);
        VerifyCore(f.Path);

        // The SQL core omits sessions and other object rows. The combined
        // rollback must still represent every field of the in-memory model.
        var open = typeof(L12PlatformStore).GetMethod("OpenRollbackMembers",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        using var stream = (Stream)open.Invoke(null, [CurrentRollback(store)])!;
        using var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var actual = JsonDocument.Parse(gzip);
        var expected = JsonSerializer.SerializeToElement(State(store));
        Assert.True(JsonElement.DeepEquals(expected, actual.RootElement));
    }

    [Fact]
    public void ProfileProofIncludesEveryFieldAndKeepsThePersistedSchema()
    {
        using var f = new RankedIdentityFixture();
        var facts = Rows(f.Store, "RankedSettlementProfileFacts");
        var fact = Activator.CreateInstance(facts.GetType().GetGenericArguments()[0], nonPublic: true)!;
        facts.Add(fact);
        var hash = typeof(L12PlatformStore).GetMethod("HistoryHash", BindingFlags.Static | BindingFlags.NonPublic)!;
        string Digest() => (string)hash.Invoke(null, [State(f.Store)])!;
        var baseline = Digest();
        var observed = new HashSet<string>();
        foreach (var slot in new[] { "FirstBefore", "FirstAfter", "SecondBefore", "SecondAfter" })
        {
            var row = fact.GetType().GetProperty(slot)!.GetValue(fact)!;
            foreach (var field in row.GetType().GetProperties())
            {
                var previous = field.GetValue(row);
                object sentinel = field.PropertyType switch
                {
                    var t when t == typeof(string) => "档案",
                    var t when t == typeof(int) => 17,
                    var t when t == typeof(bool) => true,
                    var t when t == typeof(double) => -0d,
                    _ => throw new InvalidOperationException("Unhandled proof field " + field.Name),
                };
                field.SetValue(row, sentinel);
                Assert.True(observed.Add(Digest()), slot + "." + field.Name);
                field.SetValue(row, previous);
                Assert.Equal(baseline, Digest());
            }
        }
        Assert.DoesNotContain(baseline, observed);
        var options = (JsonSerializerOptions)typeof(L12PlatformStore)
            .GetField("TailOptions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var persisted = JsonSerializer.SerializeToElement(State(f.Store), options);
        var saved = persisted.GetProperty("RankedSettlementProfileFacts")[0];
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(fact), saved));
    }

    private static void InsertAudit(L12PlatformStore store, int id, string body)
    {
        var rows = Rows(store, "AdminAudit");
        var type = rows.GetType().GetGenericArguments()[0];
        var row = Activator.CreateInstance(type, nonPublic: true)!;
        type.GetProperty("Id")!.SetValue(row, $"synthetic-{id:D6}");
        type.GetProperty("CreatedAt")!.SetValue(row, DateTimeOffset.UnixEpoch.AddYears(80).AddSeconds(id));
        type.GetProperty("Category")!.SetValue(row, "security");
        type.GetProperty("Action")!.SetValue(row, "synthetic");
        type.GetProperty("Target")!.SetValue(row, body);
        rows.Insert(0, row);
    }

    private static void CheckRollbackContent(L12PlatformStore store)
    {
        var open = typeof(L12PlatformStore).GetMethod("OpenRollbackMembers",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        using var stream = (Stream)open.Invoke(null, [CurrentRollback(store)])!;
        using var gzip = new System.IO.Compression.GZipStream(stream, System.IO.Compression.CompressionMode.Decompress);
        using var actual = JsonDocument.Parse(gzip);
        Assert.True(JsonElement.DeepEquals(JsonSerializer.SerializeToElement(State(store)), actual.RootElement));
    }

    [Fact]
    public void LargeAuditWindowSurvivesStableSavesAndPrependingRows()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("auditwindow");
        int original = Rows(store, "AdminAudit").Count;
        var body = new string('x', 16384);
        for (var i = 0; i < 512; i++) InsertAudit(store, i, body);
        SeedHistory(store);
        long start = 0, allocated = 0;
        double elapsed = 0;
        store.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit")
            {
                start = System.Diagnostics.Stopwatch.GetTimestamp();
                allocated = GC.GetAllocatedBytesForCurrentThread();
            }
            if (stage == "after-rollback-serialize")
            {
                elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                allocated = GC.GetAllocatedBytesForCurrentThread() - allocated;
            }
        };
        for (int i = 0; i < 9; i++)
        {
            if (i > 0 && i % 2 == 0) InsertAudit(store, 512 + i, "new");
            var clock = System.Diagnostics.Stopwatch.StartNew();
            store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.15 + 0.01 * i));
            clock.Stop();
            output.WriteLine(FormattableString.Invariant($"AUDIT_SAMPLE i={i} total={clock.Elapsed.TotalMilliseconds:F3} rollbackAndIndex={elapsed:F3} allocated={allocated}"));
        }
        store.StorageFailureInjector = null;
        Assert.True(store.LastSavePatchedCore);
        Assert.Equal(original + 516, Rows(store, "AdminAudit").Count);
        CheckRollbackContent(store);
        VerifyCore(f.Path);
    }

    private static object[] AuditIdentities(L12PlatformStore store)
    {
        var table = typeof(L12PlatformStore).GetField("RollbackHistory",
            BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        object?[] args = [CurrentRollback(store), null];
        Assert.True((bool)table.GetType().GetMethod("TryGetValue")!.Invoke(table, args)!);
        var blocks = (Array)args[1]!.GetType().GetProperty("AuditBlocks")!.GetValue(args[1])!;
        return blocks.Cast<object>().Select(b => b.GetType().GetProperty("Rows")!.GetValue(b)!).ToArray();
    }

    [Fact]
    public void AuditBlocksRespectIdentityRollbackBoundariesAndCorruption()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("auditguard");
        Assert.NotNull(user);
        int original = Rows(store, "AdminAudit").Count;
        for (var i = 0; i < 400; i++) InsertAudit(store, i, "before");
        SeedHistory(store);
        var first = AuditIdentities(store);
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.31));
        Assert.True(first.SequenceEqual(AuditIdentities(store), ReferenceEqualityComparer.Instance));
        for (int i = 400; i < 531; i++) InsertAudit(store, i, "after");
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.32));
        var shifted = AuditIdentities(store);
        Assert.Contains(shifted, rows => ReferenceEquals(rows, first[1]));
        CheckRollbackContent(store);

        // Replace a staged row in place. The ledger must still reject conflicts
        // before a block can be reused, and restore the exact committed window.
        var row = Rows(store, "AdminAudit")[290]!;
        var target = row.GetType().GetProperty("Target")!;
        target.SetValue(row, "forged");
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.33)));
        Assert.Equal("before", target.GetValue(Rows(store, "AdminAudit")[290]));
        CheckRollbackContent(store);

        InsertAudit(store, 532, "discard");
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("uncommitted audit block");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.34)));
        store.StorageFailureInjector = null;
        Assert.Equal(original + 531, Rows(store, "AdminAudit").Count);
        Assert.Equal(0.32, store.Account(user.Id)!.AudioPreferences!.SfxVolume);
        CheckRollbackContent(store);

        // Corrupt the trailer of the last hot block. None of this generation's
        // ranges may be copied into the next valid image.
        var damaged = AuditIdentities(store);
        CurrentRollback(store)[^4] ^= 1;
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.35));
        Assert.Empty(damaged.Intersect(AuditIdentities(store), ReferenceEqualityComparer.Instance));
        CheckRollbackContent(store);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(original + 531, Rows(fresh, "AdminAudit").Count);
        Assert.Equal(0.35, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
        CheckRollbackContent(fresh);
    }

    [Fact]
    public void CurrentSchemaReopenDoesNotRewriteEitherVersionMarker()
    {
        using var f = new RankedIdentityFixture();
        using var db = new SqliteConnection($"Data Source={f.Store.TransactionalStoragePath};Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = """
            CREATE TRIGGER reject_meta_update BEFORE UPDATE OF value ON storage_meta
              WHEN NEW.key='schema_version' BEGIN SELECT RAISE(ABORT,'rewrote meta version'); END;
            CREATE TRIGGER reject_state_update BEFORE UPDATE OF schema_version ON platform_state
              BEGIN SELECT RAISE(ABORT,'rewrote state version'); END;
            """;
        cmd.ExecuteNonQuery();
        var loaded = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(PlatformSchemaTestContract.Current, loaded.StorageStatus().SchemaVersion);
        Assert.Contains(loaded.Accounts(), account => account.Id == f.Admin.Id);
    }

    [Theory]
    [InlineData("DELETE FROM storage_meta WHERE key='schema_version';")]
    [InlineData("UPDATE platform_state SET schema_version=schema_version-1;")]
    [InlineData("UPDATE storage_meta SET value='0' WHERE key='schema_version';")]
    public void SchemaMarkerCheckCannotSkipRepairOfEitherMarker(string damage)
    {
        using var f = new RankedIdentityFixture();
        using var db = new SqliteConnection($"Data Source={f.Store.TransactionalStoragePath};Pooling=False");
        db.Open();
        using var transaction = db.BeginTransaction();
        using var cmd = db.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = damage;
        Assert.Equal(1, cmd.ExecuteNonQuery());
        var set = typeof(L12PlatformStore).GetMethod("SetStorageSchemaVersion",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        set.Invoke(null, [db, transaction, PlatformSchemaTestContract.Current]);
        cmd.CommandText = "SELECT value FROM storage_meta WHERE key='schema_version';";
        Assert.Equal(PlatformSchemaTestContract.Current.ToString(), cmd.ExecuteScalar());
        cmd.CommandText = "SELECT schema_version FROM platform_state WHERE singleton_id=1;";
        Assert.Equal((long)PlatformSchemaTestContract.Current, cmd.ExecuteScalar());
        transaction.Rollback();
    }

    [Fact]
    public void ProfileLargeCommandSettlements()
    {
        if (Environment.GetEnvironmentVariable("L12_COMMAND_PROFILE") != "1") return;
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var first = f.CreateAccount("cmdfirst");
        var second = f.CreateAccount("cmdsecond");
        store.SelectRankedFaction(first.Id, "order");
        store.SelectRankedFaction(second.Id, "chaos");
        var list = Rows(store, "AdminCommands");
        var type = list.GetType().GetGenericArguments()[0];
        var random = new Random(421);
        var bytes = new byte[65536];
        for (var i = 0; i < 64; ++i)
        {
            random.NextBytes(bytes);
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(Convert.ToBase64String(bytes)));
            type.GetProperty("ResultJson")!.SetValue(row, JsonSerializer.Serialize(new string('甲', 8192)));
            list.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(store, [true]);
        for (var i = 0; i < 8; ++i)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            var before = GC.GetAllocatedBytesForCurrentThread();
            store.SettleRankedMatch($"cmd-settle-{i}", first.Id, second.Id, i % 2);
            var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            output.WriteLine($"LARGE {i} {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F3} {allocated} {store.LastSuffixOutcome}");
            Assert.Equal("history-changed", store.LastSuffixOutcome);
        }
        VerifyCore(f.Path, 64);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(16, Rows(fresh, "RankedSettlements").Count);
    }

    [Fact]
    public void RankedMeasurementRequiresTheExactPrefixAndOnlyCountsCommittedReuse()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var first = f.CreateAccount("preone");
        var second = f.CreateAccount("pretwo");
        store.SelectRankedFaction(first.Id, "order");
        store.SelectRankedFaction(second.Id, "chaos");
        var state = State(store);
        var content = (Dictionary<string, string>)state.GetType().GetProperty("Content")!.GetValue(state)!;
        content["prefix-check"] = "aaa";
        SeedHistory(store);

        static long Hits() => L12ExperienceMetrics.Current.Snapshot().Saves
            .GetValueOrDefault("Ranked")?.CommandPrefixReuses ?? 0;
        var baseline = Hits();
        void Settle(string id, int hits)
        {
            store.SettleRankedMatch(id, first.Id, second.Id, 0);
            VerifyCore(f.Path);
            Assert.Equal(baseline + hits, Hits());
        }
        Settle("prefix-hit", 1);
        content["prefix-check"] = "bbb"; // Same length, different bytes before AdminCommands.
        Settle("prefix-change", 1);
        Settle("prefix-fresh", 2);

        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("abort");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                store.SettleRankedMatch("prefix-retry", first.Id, second.Id, 0));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.Equal(baseline + 2, Hits());
        Settle("prefix-retry", 2); // The failed measurement consumed the one-shot state.
        store = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Settle("prefix-reopened", 3);
        Assert.Equal(10, Rows(store, "RankedSettlements").Count);
    }

    [Fact]
    public void RankedCommandMemberTracksGenerationAndRejectsChangedOrDamagedInputs()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var first = f.CreateAccount("borrowfirst");
        var second = f.CreateAccount("borrowtwo");
        store.SelectRankedFaction(first.Id, "order");
        store.SelectRankedFaction(second.Id, "chaos");
        SeedHistory(store);
        var options = (JsonSerializerOptions)typeof(L12PlatformStore)
            .GetField("TailOptions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var members = typeof(L12PlatformStore).GetNestedType("CommandMember", BindingFlags.NonPublic)!
            .GetField("Members", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        ArraySegment<byte> Segment()
        {
            var history = CurrentHistory(store, out _);
            object?[] args = [history, null];
            Assert.True((bool)members.GetType().GetMethod("TryGetValue")!.Invoke(members, args)!);
            var bytes = (ArraySegment<byte>)args[1]!.GetType().GetProperty("Bytes")!.GetValue(args[1])!;
            Assert.Same(history, bytes.Array);
            return bytes;
        }
        string Verify()
        {
            var canonical = JsonSerializer.Serialize(State(store), options);
            using var db = new SqliteConnection($"Data Source={store.TransactionalStoragePath};Pooling=False");
            db.Open();
            using var query = db.CreateCommand();
            query.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1";
            Assert.True(canonical == ((string)query.ExecuteScalar()!).TrimEnd(' '));
            return canonical;
        }
        var initial = Segment();
        store.SettleRankedMatch("borrow-first", first.Id, second.Id, 0);
        Verify();
        var reused = Segment();
        Assert.NotSame(initial.Array, reused.Array);
        Assert.True(reused.AsSpan().SequenceEqual(initial.AsSpan()));

        var rows = Rows(store, "AdminCommands");
        var type = rows[0]!.GetType();
        type.GetProperty("ResultJson")!.SetValue(rows[0], "{\"里\":\"界\"}");
        store.SettleRankedMatch("borrow-result", first.Id, second.Id, 1);
        Verify();
        Assert.False(reused.AsSpan().SequenceEqual(Segment().AsSpan()));
        type.GetProperty("Status")!.SetValue(rows[0], "changed");
        (rows[0], rows[1]) = (rows[1], rows[0]);
        store.SettleRankedMatch("borrow-order", first.Id, second.Id, 0);
        Verify();
        type.GetProperty("Status")!.SetValue(rows[1], "another");
        store.SettleRankedMatch("borrow-meta", first.Id, second.Id, 1);
        Verify();

        var corrupt = Segment();
        corrupt.Array![corrupt.Offset + corrupt.Count / 2] ^= 1;
        store.SettleRankedMatch("borrow-repair", first.Id, second.Id, 1);
        Assert.False(corrupt.AsSpan().SequenceEqual(Segment().AsSpan()));
        var expected = Verify();
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("abort");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                store.SettleRankedMatch("borrow-failed", first.Id, second.Id, 0));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.True(expected == Verify());
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(10, Rows(fresh, "RankedSettlements").Count);
        Assert.Equal(145, Rows(fresh, "AdminCommands").Count);

        // Opening the database must seed a segment before any subsequent write.
        store = fresh;
        var reopened = Segment();
        Assert.True(expected == Verify());
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("reopen-abort");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                store.SettleRankedMatch("borrow-reopen", first.Id, second.Id, 0));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.True(expected == Verify());
        Assert.Equal(10, Rows(store, "RankedSettlements").Count);
        store.SettleRankedMatch("borrow-reopen", first.Id, second.Id, 0);
        Assert.True(reopened.AsSpan().SequenceEqual(Segment().AsSpan()));
        Verify();
        var restored = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(12, Rows(restored, "RankedSettlements").Count);
        Assert.Equal(145, Rows(restored, "AdminCommands").Count);
    }

    [Theory]
    [InlineData(128, 2048, 1536, 1024, 512)]
    [InlineData(127, 2048, 1536, 1024, 128)]
    [InlineData(169, 2047, 1536, 1024, 128)]
    [InlineData(169, 2048, 1536, 1025, 128)]
    [InlineData(169, 2048, 1536, 0, 128)]
    public void LargeMappingRequiresCapacityAndKnownHeadroom(int core, int limit, int high, int used, int expected)
    {
        const int mib = 1024 * 1024;
        Assert.Equal(expected * mib, L12PlatformStore.SnapshotMappingLimit(core * mib,
            (long)limit * mib, (long)high * mib, (long)used * mib));
    }

    [Fact]
    public void ProfileLargeSuffixMapping()
    {
        if (Environment.GetEnvironmentVariable("L12_PROFILE_SUFFIX_MAPPING") != "1") return;
        // Leave the body beyond the old 128 MiB file-offset ceiling.
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("sparseuser");
        using (var conn = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False"))
        {
            conn.Open();
            using var pad = conn.CreateCommand();
            pad.CommandText = "CREATE TABLE lab_padding(p BLOB); INSERT INTO lab_padding VALUES(zeroblob(251658240));";
            pad.ExecuteNonQuery();
        }
        var commands = Rows(store, "AdminCommands");
        var type = commands.GetType().GetGenericArguments()[0];
        var block = JsonSerializer.Serialize(new string('a', 512 * 1024));
        for (int i = 0; i < 330; i++)
        {
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, block);
            commands.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(store, [true]);
        for (int i = 0; i < 7; i++)
        {
            var start = System.Diagnostics.Stopwatch.GetTimestamp();
            store.ApplyResponsePreference(user.Id, i%2==0 ? L12GameEngine.ValidOnlyResponseMode : L12GameEngine.DefaultResponseMode, "synthetic-settings-" + i);
            var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            Assert.True(store.LastSavePatchedCore, store.LastSuffixOutcome);
            var phases = Assert.IsType<L12SuffixTimings>(store.LastSuffixTimings);
            output.WriteLine(JsonSerializer.Serialize(new { elapsed, phases }));
        }
    }

    private static void SeedHistory(L12PlatformStore store)
    {
        var commands = Rows(store, "AdminCommands");
        var type = commands.GetType().GetGenericArguments()[0];
        for (var index = 0; index < 145; index++)
        {
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(new string('a', 32768)));
            commands.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(store, [true]);
    }

    private static void VerifyCore(string path, int commands = 145)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(path, ".db"), Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT storage_revision,business_version,snapshot_json,snapshot_sha256 FROM platform_state";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read());
        var bytes = Encoding.UTF8.GetBytes(reader.GetString(2));
        Assert.Equal(reader.GetString(3), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var document = JsonDocument.Parse(bytes);
        Assert.Equal(reader.GetInt64(0), document.RootElement.GetProperty("Version").GetInt64());
        Assert.Equal(reader.GetInt64(1), document.RootElement.GetProperty("BusinessVersion").GetInt64());
        Assert.Equal(commands, document.RootElement.GetProperty("AdminCommands").GetArrayLength());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SuffixCoversPrivateDeckSettingsRankedAndLogoutWithRestart(bool objectDeck)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("suffixuser");
        SeedHistory(store);
        var result = store.Login(user.Username, "Password123!");
        var session = store.AuthenticateTokenSession(result.Token!)!;
        store.PrivateDeckObjectPersistenceEnabled = objectDeck;
        var created = store.CreateDeck(user.Id, new L12PresetDeckDefinition
            { Name = "牌组", MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"] });
        Assert.True(created.Success);
        Assert.True(store.LastSaveSkippedCoreEncoding && store.LastSaveReusedHistory);
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.12345678));
        Assert.True(store.LastSaveSkippedCoreEncoding && store.LastSaveReusedHistory);
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.2));
        Assert.True(store.LastSaveSkippedCoreEncoding && store.LastSaveReusedHistory);
        Assert.Equal("秩序", store.SelectRankedFaction(user.Id, "order").Faction);
        Assert.True(store.LastSaveSkippedCoreEncoding && store.LastSaveReusedHistory);
        Assert.Equal(1, store.RevokeOwnSession(session, session.SessionId).RevokedCount);
        Assert.True(store.LastSaveSkippedCoreEncoding && store.LastSaveReusedHistory);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(store.Version, fresh.Version);
        Assert.Equal(0.2, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
        Assert.Null(fresh.AuthenticateTokenSession(result.Token!));
        Assert.Equal(created.Deck!.Id, Assert.Single(fresh.Decks(user.Id), d => d.Name == "牌组").Id);
        Assert.Equal("秩序", fresh.RankedProfile(user.Id).Faction);
    }

    [Fact]
    public void MixedContentAndEffectHistoryPreservesCoreDigestAtLargeSaveBoundary()
    {
        using var f = new RankedIdentityFixture();
        var user = Assert.IsType<L12AccountView>(f.CreateAccount("mixhist28"));
        const int half = 2 * 1024 * 1024;
        var content = Rows(f.Store, "ContentVersions");
        var effects = Rows(f.Store, "EffectWorkbenchVersions");
        var contentType = content.GetType().GetGenericArguments()[0];
        var effectType = effects.GetType().GetGenericArguments()[0];
        var value = contentType.GetProperty("Value")!;
        var draft = effectType.GetProperty("DraftJson")!;
        var article = Activator.CreateInstance(contentType, nonPublic: true)!;
        var effect = Activator.CreateInstance(effectType, nonPublic: true)!;
        var text = new string('x', half);
        var json = JsonSerializer.Serialize(new string('d', half - 2));
        value.SetValue(article, text);
        draft.SetValue(effect, json);
        content.Add(article);
        effects.Add(effect);
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(f.Store, [true]);
        Assert.False(f.Store.LastSavePatchedCore);
        VerifyCore(f.Path, Rows(f.Store, "AdminCommands").Count);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.47));
        Assert.True(f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path, Rows(f.Store, "AdminCommands").Count);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(f.Store.Version, fresh.Version);
        Assert.Equal(text, value.GetValue(Rows(fresh, "ContentVersions")[content.Count - 1]));
        Assert.Equal(json, draft.GetValue(Rows(fresh, "EffectWorkbenchVersions")[effects.Count - 1]));
        Assert.Equal(0.47, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
    }

    [Fact]
    public void SiteTextProofRejectsSameLengthChangesIncludingPublishedAndOlderRevisions()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("siteproof");
        var data = State(f.Store);
        var content = (Dictionary<string, string>)data.GetType().GetProperty("Content")!.GetValue(data)!;
        static object Add(System.Collections.IList rows)
        {
            var row = Activator.CreateInstance(rows.GetType().GetGenericArguments()[0], nonPublic: true)!;
            rows.Add(row);
            return row;
        }
        static void Set(object row, string field, string value)
            => row.GetType().GetProperty(field)!.SetValue(row, value);

        content["SiteProof"] = "甲";
        content["SiteOther"] = "甲";
        var entry = Add(Rows(f.Store, "ContentEntries"));
        Set(entry, "Key", "SiteProof");
        var article = Add(Rows(f.Store, "Articles"));
        var property = article.GetType().GetProperty("Published")!;
        var published = Activator.CreateInstance(property.PropertyType, nonPublic: true)!;
        property.SetValue(article, published);
        var revisions = (System.Collections.IList)article.GetType().GetProperty("Revisions")!.GetValue(article)!;
        var older = Add(revisions);
        var latest = Add(revisions);
        (object Row, string Field)[] fields = [
            (entry, "DraftValue"), (entry, "PublishedValue"), (article, "Body"),
            (published, "Body"), (older, "Body"), (latest, "Body"), (article, "Title")
        ];
        foreach (var (row, field) in fields) Set(row, field, "甲");
        SeedHistory(f.Store);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.2));
        Assert.True(f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory);

        int step = 20;
        void CheckFullSave()
        {
            f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: ++step / 100d));
            Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        }
        foreach (var (row, field) in fields)
        {
            Set(row, field, "乙");
            CheckFullSave();
        }
        content["SiteProof"] = "乙";
        CheckFullSave();
        Assert.True(content.Remove("SiteProof"));
        content["siteproof"] = "乙";
        CheckFullSave();
        var reversed = content.Reverse().ToArray();
        content.Clear();
        foreach (var pair in reversed) content.Add(pair.Key, pair.Value);
        CheckFullSave();
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        var articles = Rows(fresh, "Articles");
        var restored = articles[articles.Count - 1]!;
        var saved = (System.Collections.IList)restored.GetType().GetProperty("Revisions")!.GetValue(restored)!;
        Assert.Equal("乙", older.GetType().GetProperty("Body")!.GetValue(saved[0]));
        Assert.Equal("乙", published.GetType().GetProperty("Body")!.GetValue(property.GetValue(restored)));
    }

    [Fact]
    public void ChangedHistoryOutsideCommandsCannotReuseEvenWithSameLengthOrWithoutLargeCommands()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("histproof");
        var content = Rows(f.Store, "ContentVersions");
        var type = content.GetType().GetGenericArguments()[0];
        var value = type.GetProperty("Value")!;
        var row = Activator.CreateInstance(type, nonPublic: true)!;
        var length = 4 * 1024 * 1024;
        value.SetValue(row, new string('x', length));
        content.Add(row);
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(f.Store, [true]);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.3));
        Assert.True(f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory);
        var replacement = new string('y', length);
        value.SetValue(row, replacement);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.4));
        Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        Assert.Equal("history-changed", f.Store.LastSuffixOutcome);
        Assert.Equal(0d, f.Store.LastSuffixAttemptMs);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(replacement, value.GetValue(Rows(fresh, "ContentVersions")[content.Count - 1]));
    }

    [Fact]
    public void HotGrowthFallsBackThenShrinksAndRestoresExactLastCommitAfterFailure()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("growthproof");
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.22));
        Assert.Equal("no-anchor", f.Store.LastSuffixOutcome);
        SeedHistory(f.Store);
        Assert.Equal("ineligible", f.Store.LastSuffixOutcome);
        var account = Rows(f.Store, "Accounts")[Rows(f.Store, "Accounts").Count - 1]!;
        var reason = account.GetType().GetProperty("DisabledReason")!;
        reason.SetValue(account, new string('x', 80000));
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.54));
        Assert.False(f.Store.LastSavePatchedCore);
        Assert.Equal("no-space", f.Store.LastSuffixOutcome);
        Assert.Equal(0d, f.Store.LastSuffixAttemptMs);
        reason.SetValue(account, "short");
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.35));
        Assert.True(f.Store.LastSavePatchedCore);
        var revision = f.Store.Version;
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("suffix failure");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.8)));
        f.Store.StorageFailureInjector = null;
        Assert.Equal(revision, f.Store.Version);
        Assert.Equal(0.35, f.Store.Account(user.Id)!.AudioPreferences!.SfxVolume);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(0.35, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
        Assert.Equal("short", fresh.Account(user.Id)!.DisabledReason);
        Assert.Equal(revision, fresh.Version);
    }

    [Fact]
    public void NonBusinessAdminWritesKeepIndependentAuditAndRollbackAtomic()
    {
        using var f = new RankedIdentityFixture();
        var actor = f.Admin;
        var store = f.Store;
        SeedHistory(store);
        var version = store.Version;
        void Outcome(string id) => store.RecordCommandOutcome(actor, new L12AdminAuditContext(id),
            "synthetic-outcome", "sample", "recorded");
        Outcome("first");
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
        Assert.Single(store.AdminAudit(correlationId: "first"));
        Assert.Equal(version, store.Version);
        VerifyCore(f.Path);
        using var connection = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False");
        connection.Open();
        long Revision()
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "SELECT storage_revision FROM platform_state";
            return (long)cmd.ExecuteScalar()!;
        }

        var revision = Revision();
        foreach (var failure in new[] { "after-audit-append", "after-rollback-serialize" })
        {
            store.StorageFailureInjector = stage =>
            {
                if (stage == failure) throw new IOException("synthetic rollback");
            };
            Assert.Throws<L12PlatformStorageUnavailableException>(() => Outcome("retry"));
            store.StorageFailureInjector = null;
            Assert.Equal(revision, Revision());
            Assert.Empty(store.AdminAudit(correlationId: "retry"));
            Assert.Single(store.AdminAudit(correlationId: "first"));
            VerifyCore(f.Path);
        }

        Outcome("retry");
        store.RecordAuthorizationDenied(null, new L12AdminAuditContext("denied"), "admin.analytics.read", "synthetic");
        Assert.True(store.LastSavePatchedCore);
        Assert.Equal(revision + 2, Revision());
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(version, fresh.Version);
        Assert.Single(fresh.AdminAudit(correlationId: "retry"));
        Assert.Single(fresh.AdminAudit(correlationId: "denied"));
        VerifyCore(f.Path);
    }

    [Fact]
    public void AdminSuffixRejectsChangedHistoryStaleWritersAndPendingAudio()
    {
        using var f = new RankedIdentityFixture();
        var actor = f.Admin;
        var store = f.Store;
        var user = f.CreateAccount("suffixuser");
        SeedHistory(store);
        void Outcome(string id) => store.RecordCommandOutcome(actor, new L12AdminAuditContext(id),
            "synthetic-outcome", "sample", "recorded");
        var first = Rows(store, "AdminCommands")[0]!;
        var property = first.GetType().GetProperty("PayloadJson")!;
        var changed = ((string)property.GetValue(first)!).Replace('a', 'b');
        property.SetValue(first, changed);
        Outcome("changed");
        Assert.False(store.LastSavePatchedCore);
        VerifyCore(f.Path);
        store.TestRunAudioRowWrites = true;
        store.ApplyAudioPreferences(user.Id, new(MusicVolume: 0.23));
        Outcome("fold");
        Assert.False(store.LastSavePatchedCore);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(0.23, fresh.Account(user.Id)!.AudioPreferences!.MusicVolume);
        Assert.Equal(changed, property.GetValue(Rows(fresh, "AdminCommands")[0]!));
        fresh.RecordCommandOutcome(actor, new L12AdminAuditContext("winner"), "synthetic-outcome", "sample", "recorded");
        Assert.Throws<L12PlatformStorageConflictException>(() => Outcome("stale"));
        Assert.Empty(store.AdminAudit(correlationId: "stale"));
        Assert.Single(store.AdminAudit(correlationId: "winner"));
        VerifyCore(f.Path);
    }

    [Fact]
    public void StalePrivateDeckWriterCannotReplaceTheCommittedSuffix()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("casowner");
        SeedHistory(f.Store);
        f.Store.PrivateDeckObjectPersistenceEnabled = true;
        var second = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        second.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.19));
        var before = f.Store.Decks(user.Id).Select(deck => deck.Id).Order().ToArray();
        var stale = f.Store.CreateDeck(user.Id, new L12PresetDeckDefinition
            { Name = "stale", MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"] });
        Assert.False(stale.Success);
        Assert.Equal(before, f.Store.Decks(user.Id).Select(deck => deck.Id).Order().ToArray());
        Assert.Equal(second.Version, f.Store.Version);
        Assert.Equal(0.19, f.Store.Account(user.Id)!.AudioPreferences!.SfxVolume);
        VerifyCore(f.Path);
    }

    [Fact]
    public void FirstLoginAfterReopenReusesHistoryEvenWhenTheTailLengthChanged()
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("coldlogin");
        SeedHistory(f.Store);
        f.Store.ApplyAudioPreferences(owner.Id, new(SfxVolume: 0.12345678));
        Assert.True(f.Store.LastSavePatchedCore);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        var login = fresh.Login("coldlogin", "Password123!");
        Assert.True(login.Success);
        Assert.True(fresh.LastSavePatchedCore && fresh.LastSaveSkippedCoreEncoding && fresh.LastSaveReusedHistory);
        VerifyCore(f.Path);
        var again = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(owner.Id, again.AuthenticateTokenSession(login.Token!)!.Account.Id);
        Assert.Equal(0.12345678, again.Account(owner.Id)!.AudioPreferences!.SfxVolume);
        Assert.Equal(145, Rows(again, "AdminCommands").Count);
    }

    private static byte[] CurrentRollback(L12PlatformStore store)
        => (byte[])typeof(L12PlatformStore).GetField("_lastCommittedSnapshot", Instance)!.GetValue(store)!;

    private static byte[]? AudioBase(byte[] token)
    {
        var table = (System.Runtime.CompilerServices.ConditionalWeakTable<byte[], byte[]>)
            typeof(L12PlatformStore).GetField("AudioRollbackBases", BindingFlags.NonPublic | BindingFlags.Static)!
                .GetValue(null)!;
        return table.TryGetValue(token, out var original) ? original : null;
    }

    [Fact]
    public void AudioRollbacksShareOneHistoryAndSurviveFailedRowAndFullWrite()
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("prefbasea");
        var b = f.CreateAccount("prefbaseb");
        SeedHistory(f.Store);
        f.Store.TestRunAudioRowWrites = true;
        var original = CurrentRollback(f.Store);
        for (var i = 0; i < 12; ++i)
        {
            f.Store.ApplyAudioPreferences(i % 2 == 0 ? a.Id : b.Id, new(MusicVolume: (i + 1) / 100d));
            var token = CurrentRollback(f.Store);
            Assert.Same(original, AudioBase(token));
            Assert.True(token.Length < 2048);
        }
        var version = f.Store.Version;
        var expected = CurrentRollback(f.Store);
        foreach (var rowOnly in new[] { true, false })
        {
            f.Store.TestRunAudioRowWrites = rowOnly;
            f.Store.StorageFailureInjector = point =>
            {
                if (point == "after-rollback-serialize") throw new IOException("synthetic rollback");
            };
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                f.Store.ApplyAudioPreferences(a.Id, new(MusicVolume: .88)));
            f.Store.StorageFailureInjector = null;
            Assert.Equal(version, f.Store.Version);
            Assert.Same(expected, CurrentRollback(f.Store));
            Assert.Equal(.11, f.Store.Account(a.Id)!.AudioPreferences!.MusicVolume);
            Assert.Equal(.12, f.Store.Account(b.Id)!.AudioPreferences!.MusicVolume);
            Assert.Equal(145, Rows(f.Store, "AdminCommands").Count);
        }
        f.Store.ApplyAudioPreferences(b.Id, new(MusicVolume: .77));
        Assert.Null(AudioBase(CurrentRollback(f.Store)));
        var reopened = new L12PlatformStore(f.Path, f.Catalog.PresetDecks);
        Assert.Equal(.11, reopened.Account(a.Id)!.AudioPreferences!.MusicVolume);
        Assert.Equal(.77, reopened.Account(b.Id)!.AudioPreferences!.MusicVolume);
        Assert.Equal(f.Store.Version, reopened.Version);
        VerifyCore(f.Path);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InvalidAudioRollbackRequiresIndependentRecovery(bool damageBase)
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("prefdamage");
        f.Store.TestRunAudioRowWrites = true;
        var saved = f.Store.ApplyAudioPreferences(owner.Id, new(MusicVolume: .33));
        var token = CurrentRollback(f.Store);
        var original = AudioBase(token);
        Assert.NotNull(original);
        var damaged = damageBase ? original : token;
        damaged[^1] ^= 1;
        var read = typeof(L12PlatformStore).GetMethod("DeserializeCompleteInMemoryState",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.IsType<InvalidDataException>(Assert.Throws<TargetInvocationException>(
            () => read.Invoke(null, [token])).InnerException);
        f.Store.StorageFailureInjector = point =>
        {
            if (point == "before-commit") throw new IOException("synthetic");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(owner.Id, new(MusicVolume: .99)));
        Assert.Equal(saved, f.Store.Account(owner.Id)!.AudioPreferences);
        Assert.NotSame(token, CurrentRollback(f.Store));
    }

    [Fact]
    public void AudioRollbackCompactsOnDistinctAccountLimitAndResumes()
    {
        using var f = new RankedIdentityFixture();
        var accounts = Enumerable.Range(0, 65).Select(i => f.CreateAccount($"audcap{i}")).ToArray();
        f.Store.TestRunAudioRowWrites = true;
        var original = CurrentRollback(f.Store);
        foreach (var owner in accounts.Take(64))
            f.Store.ApplyAudioPreferences(owner.Id, new(MusicVolume: .23));
        f.Store.ApplyAudioPreferences(accounts[0].Id, new(MusicVolume: .24));
        Assert.Same(original, AudioBase(CurrentRollback(f.Store)));
        f.Store.ApplyAudioPreferences(accounts[^1].Id, new(MusicVolume: .25));
        var compact = CurrentRollback(f.Store);
        Assert.Null(AudioBase(compact));
        f.Store.ApplyAudioPreferences(accounts[1].Id, new(MusicVolume: .26));
        Assert.Same(compact, AudioBase(CurrentRollback(f.Store)));
        f.Store.StorageFailureInjector = point =>
        {
            if (point == "before-commit") throw new IOException("synthetic");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(accounts[0].Id, new(MusicVolume: .99)));
        Assert.Equal(.24, f.Store.Account(accounts[0].Id)!.AudioPreferences!.MusicVolume);
        Assert.Equal(.26, f.Store.Account(accounts[1].Id)!.AudioPreferences!.MusicVolume);
        Assert.Equal(.25, f.Store.Account(accounts[^1].Id)!.AudioPreferences!.MusicVolume);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void VerifiedPreferenceRowsFoldIntoDeckAndAccountSaves(bool objectDeck)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var a = f.CreateAccount("prefdeck");
        var b = f.CreateAccount("prefother");
        SeedHistory(store);
        store.PrivateDeckObjectPersistenceEnabled = objectDeck;
        store.TestRunAudioRowWrites = true;
        store.ApplyAudioPreferences(a.Id, new(MusicVolume: .21));
        var second = store.ApplyAudioPreferences(b.Id, new(MusicVolume: .27));
        var last = store.ApplyAudioPreferences(a.Id, new(MusicVolume: .31));
        var prior = CurrentRollback(store);
        var deck = new L12PresetDeckDefinition
            { Name = "偏好回填", MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"] };
        store.StorageFailureInjector = point =>
        {
            if (point == "after-rollback-serialize") throw new IOException("synthetic");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() => store.CreateDeck(a.Id, deck));
        store.StorageFailureInjector = null;
        Assert.Same(prior, CurrentRollback(store));
        var failed = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.DoesNotContain(failed.Decks(a.Id), row => row.Name == deck.Name);
        Assert.Equal(last, failed.Account(a.Id)!.AudioPreferences);
        Assert.Equal(second, failed.Account(b.Id)!.AudioPreferences);
        var created = store.CreateDeck(a.Id, deck);
        Assert.True(created.Success);
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
        Assert.Null(AudioBase(CurrentRollback(store)));
        var login = store.Login(a.Username, "Password123!");
        Assert.True(login.Success);
        var registered = store.Register("foldregone", "Password123!");
        Assert.True(registered.Success, registered.Message);
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
        var third = store.ApplyAudioPreferences(b.Id, new(SfxVolume: .66));
        var more = store.Register("foldregtwo", "Password123!");
        Assert.True(more.Success, more.Message);
        Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(store.Version, fresh.Version);
        Assert.Equal(last, fresh.AuthenticateTokenSession(login.Token!)!.Account.AudioPreferences);
        Assert.Equal(third, fresh.Account(b.Id)!.AudioPreferences);
        Assert.Equal(registered.Account!.Id, fresh.AuthenticateTokenSession(registered.Token!)!.Account.Id);
        Assert.Equal(more.Account!.Id, fresh.AuthenticateTokenSession(more.Token!)!.Account.Id);
        Assert.Equal(created.Deck!.Id, Assert.Single(fresh.Decks(a.Id), row => row.Name == deck.Name).Id);
        VerifyCore(f.Path);
    }

    [Fact]
    public void DamagedPreferenceCannotBeErasedByASuffixSave()
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("damagedpref");
        SeedHistory(f.Store);
        f.Store.TestRunAudioRowWrites = true;
        var saved = f.Store.ApplyAudioPreferences(owner.Id, new(MusicVolume: .48));
        var before = f.Store.Version;
        using var db = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False");
        db.Open();
        using var sql = db.CreateCommand();
        sql.CommandText = "UPDATE account_audio_changes SET checksum='invalid'";
        Assert.Equal(1, sql.ExecuteNonQuery());
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.Register("neveradded", "Password123!"));
        Assert.Equal(before, f.Store.Version);
        Assert.Equal(saved, f.Store.Account(owner.Id)!.AudioPreferences);
        sql.CommandText = "SELECT COUNT(*) FROM account_audio_changes WHERE checksum='invalid'";
        Assert.Equal(1L, sql.ExecuteScalar());
        VerifyCore(f.Path);
    }

    [Fact]
    public void LargeReopenDoesNotApplyTheSameAudioOverlayTwice()
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("coldaudio");
        SeedHistory(f.Store);
        f.Store.TestRunAudioRowWrites = true;
        var saved = f.Store.ApplyAudioPreferences(owner.Id, new(MusicVolume: 0.327));
        using (var db = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False"))
        {
            db.Open();
            using var count = db.CreateCommand();
            count.CommandText = "SELECT count(*) FROM account_audio_changes";
            Assert.Equal(1L, count.ExecuteScalar());
        }
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(f.Store.Version, fresh.Version);
        Assert.Equal(saved, fresh.Account(owner.Id)!.AudioPreferences);
        var login = fresh.Login(owner.Username, "Password123!");
        Assert.True(login.Success);
        var reopened = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(saved, reopened.AuthenticateTokenSession(login.Token!)!.Account.AudioPreferences);
        VerifyCore(f.Path);
    }

    [Fact]
    public void LargeAccountTailMatchesCanonicalBytesAndRollsBackAfterFailedCommit()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var owner = f.CreateAccount("encodedtail");
        var accounts = Rows(store, "Accounts");
        var rowType = accounts.GetType().GetGenericArguments()[0];
        for (var i = 0; i < 256; i++)
        {
            var row = Activator.CreateInstance(rowType, nonPublic: true)!;
            rowType.GetProperty("Username")!.SetValue(row, $"large{i}");
            rowType.GetProperty("DisabledReason")!.SetValue(row, "合成 ],\"Accounts\": [ 边界");
            accounts.Add(row);
        }
        SeedHistory(store);
        store.ApplyResponsePreference(owner.Id, L12GameEngine.ValidOnlyResponseMode, "account-tail");
        Assert.True(store.LastSavePatchedCore);
        var options = (JsonSerializerOptions)typeof(L12PlatformStore)
            .GetField("TailOptions", BindingFlags.Static | BindingFlags.NonPublic)!.GetValue(null)!;
        var expected = JsonSerializer.Serialize(State(store), options);
        using (var db = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False"))
        {
            db.Open();
            using var query = db.CreateCommand();
            query.CommandText = "SELECT snapshot_json FROM platform_state";
            Assert.Equal(expected, ((string)query.ExecuteScalar()!).TrimEnd(' '));
        }
        var prior = store.Version;
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("account tail rollback");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                store.ApplyResponsePreference(owner.Id, L12GameEngine.DefaultResponseMode, "account-tail-fault"));
        }
        finally { store.StorageFailureInjector = null; }
        Assert.Equal(prior, store.Version);
        Assert.Equal(expected, JsonSerializer.Serialize(State(store), options));
        VerifyCore(f.Path);
        var reopened = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(L12GameEngine.ValidOnlyResponseMode, reopened.ResponsePreference(owner.Id));
        Assert.Equal(accounts.Count, Rows(reopened, "Accounts").Count);
    }

    [Fact]
    public void ReopenRollbackRemainsCompleteWhenFirstCommitFails()
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("coldfault");
        SeedHistory(f.Store);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        var prior = fresh.Version;
        var sessions = fresh.Sessions(owner.Id).Select(x => x.Id).Order().ToArray();
        fresh.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("injected first commit failure");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() => fresh.Login("coldfault", "Password123!"));
        Assert.Equal(prior, fresh.Version);
        Assert.Equal(145, Rows(fresh, "AdminCommands").Count);
        Assert.Equal(sessions, fresh.Sessions(owner.Id).Select(x => x.Id).Order());
        VerifyCore(f.Path);
        var again = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(prior, again.Version);
        Assert.Equal(sessions, again.Sessions(owner.Id).Select(x => x.Id).Order());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReopenedProofRejectsRehashedNonCanonicalJsonOrDamageAfterOpen(bool beforeOpen)
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("coldguard");
        SeedHistory(f.Store);
        void ChangePadding()
        {
            using var connection = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False");
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "SELECT snapshot_json FROM platform_state";
            var original = Assert.IsType<string>(command.ExecuteScalar());
            Assert.EndsWith(" ", original);
            var changed = original[..^1] + "\t";
            command.CommandText = "UPDATE platform_state SET snapshot_json=$json,snapshot_sha256=$sha";
            command.Parameters.AddWithValue("$json", changed);
            command.Parameters.AddWithValue("$sha", Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(changed))));
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        if (beforeOpen) ChangePadding();
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        if (!beforeOpen) ChangePadding();
        Assert.True(fresh.Login("coldguard", "Password123!").Success);
        Assert.False(fresh.LastSavePatchedCore || fresh.LastSaveReusedHistory);
        Assert.Equal(beforeOpen ? "no-proof" : "header", fresh.LastSuffixOutcome);
        Assert.Equal(!beforeOpen && L12ExperienceMetrics.Enabled, fresh.LastSuffixAttemptMs > 0);
        VerifyCore(f.Path);
        Assert.True(fresh.Login("coldguard", "Password123!").Success);
        Assert.True(fresh.LastSavePatchedCore && fresh.LastSaveReusedHistory);
    }

    [Fact]
    public void EvenDamagedPaddingForcesAFullWriteBeforeReusingAnotherSuffix()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("padproof");
        SeedHistory(f.Store);
        using var connection = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False");
        connection.Open();
        using (var blob = new SqliteBlob(connection, "platform_state", "snapshot_json", 1))
        {
            blob.Position = blob.Length - 1;
            Assert.Equal(32, blob.ReadByte());
            blob.Position--;
            blob.WriteByte(9); // Valid JSON whitespace but no longer the committed byte string.
        }
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.38));
        Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        Assert.Equal("checksum", f.Store.LastSuffixOutcome);
        var failedAttemptMs = f.Store.LastSuffixAttemptMs;
        Assert.Equal(L12ExperienceMetrics.Enabled, failedAttemptMs > 0);
        VerifyCore(f.Path);
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("uncommitted suffix");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.28)));
        f.Store.StorageFailureInjector = null;
        Assert.Equal("checksum", f.Store.LastSuffixOutcome);
        Assert.Equal(failedAttemptMs, f.Store.LastSuffixAttemptMs);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.18));
        Assert.True(f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory);
        Assert.Equal("patched", f.Store.LastSuffixOutcome);
        Assert.Equal(0d, f.Store.LastSuffixAttemptMs);
        VerifyCore(f.Path);
    }

    [Theory]
    [InlineData(0.3, false)]
    [InlineData(0.345, false)]
    [InlineData(0.3, true)]
    [InlineData(0.345, true)]
    public void SettingsPatchPreservesLargeDraftAndRollsBackBothEnds(double volume, bool largeMutableReview)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("sparseuser");
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.2));
        var drafts = Rows(store, "EffectWorkbenchDrafts");
        var type = drafts.GetType().GetGenericArguments()[0];
        var row = Activator.CreateInstance(type, nonPublic: true)!;
        var payload = JsonSerializer.Serialize(string.Concat(Enumerable.Repeat("abcdefgh", 131072)));
        type.GetProperty("CardId")!.SetValue(row, "sparse-draft");
        type.GetProperty("DraftJson")!.SetValue(row, payload);
        drafts.Add(row);
        // A draft now lives before the settings. Keep the dense shift case
        // with a second large field that really is in the mutable suffix.
        if (largeMutableReview)
        {
            var reviews = Rows(store, "EffectReviews");
            var review = Activator.CreateInstance(reviews.GetType().GetGenericArguments()[0], nonPublic: true)!;
            review.GetType().GetProperty("CardId")!.SetValue(review, "sparse-review");
            review.GetType().GetProperty("Note")!.SetValue(review, payload);
            reviews.Add(review);
        }
        SeedHistory(store);

        static long Written() => L12ExperienceMetrics.Current.Snapshot().Saves["Settings"].SuffixBytesWritten;
        var before = Written();
        store.ApplyAudioPreferences(user.Id, new(SfxVolume: volume));
        Assert.True(store.LastSavePatchedCore);
        if (L12ExperienceMetrics.Enabled)
        {
            var timing = Assert.IsType<L12SuffixTimings>(store.LastSuffixTimings);
            Assert.True(timing.HeaderReadMs >= 0 && timing.BodyValidationMs > 0);
            Assert.True(timing.ChangedRangesMs >= 0 && timing.HeaderUpdateMs >= 0);
            Assert.False(timing.HistoryJoinMs < 0);
        }
        var bytes = Written() - before;
        output.WriteLine($"Settings suffix bytes written: {bytes}");
        if (largeMutableReview && volume == 0.345) Assert.True(bytes >= 1024 * 1024);
        else if (volume == 0.345) Assert.InRange(bytes, 1, 64 * 1024);
        else Assert.InRange(bytes, 1, 4096);
        VerifyCore(f.Path);
        var committed = store.Version;
        store.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("sparse rollback");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.4)));
        store.StorageFailureInjector = null;
        Assert.Equal(committed, store.Version);
        Assert.Equal(volume, store.Account(user.Id)!.AudioPreferences!.SfxVolume);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(committed, fresh.Version);
        Assert.Equal(volume, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
        Assert.Equal(payload, type.GetProperty("DraftJson")!.GetValue(Rows(fresh, "EffectWorkbenchDrafts")[0]));
        if (largeMutableReview)
        {
            var restored = Rows(fresh, "EffectReviews")[0]!;
            Assert.Equal(payload, restored.GetType().GetProperty("Note")!.GetValue(restored));
        }
    }

    [Fact]
    public void VersionOnlyCoreUpdatesSurviveFailureRestartAndSocialWrites()
    {
        using var f = new RankedIdentityFixture();
        var account = f.CreateAccount("rowprobe");
        var other = f.CreateAccount("rowfriend");
        SeedHistory(f.Store);
        var hits = 0;
        string? token = null;
        for (var index = 0; index < 5; index++)
        {
            var login = f.Store.Login("rowprobe", "Password123!");
            Assert.True(login.Success);
            token = login.Token;
            if (f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory && f.Store.LastSaveSkippedCoreEncoding) hits++;
        }
        Assert.Equal(5, hits);
        var v = f.Store.Version;
        Assert.False(f.Store.Login("rowprobe", "wrong").Success);
        Assert.Equal(v, f.Store.Version);
        Assert.True(f.Store.SendFriendRequest(account.Id, other.Id).Success);
        Assert.True(f.Store.ResolveFriendRequest(other.Id, account.Id, true).Success);
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("rollback before commit");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.RemoveFriend(account.Id, other.Id));
        f.Store.StorageFailureInjector = null;
        Assert.True(f.Store.AreFriends(account.Id, other.Id));
        Assert.Equal(145, Rows(f.Store, "AdminCommands").Count);
        Assert.Equal(v + 2, f.Store.Version);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(account.Id, fresh.AuthenticateTokenSession(token)!.Account.Id);
        Assert.True(fresh.AreFriends(account.Id, other.Id));
        Assert.Equal(v + 2, fresh.Version);
        Assert.Equal(145, Rows(fresh, "AdminCommands").Count);
    }

    [Fact]
    public void DecimalCarryKeepsCanonicalTailLengthAndStillChecksPhysicalBytes()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("tailtest");
        SeedHistory(f.Store);
        using var connection = new SqliteConnection($"Data Source={Path.ChangeExtension(f.Path, ".db")};Pooling=False");
        connection.Open();
        using var query = connection.CreateCommand();
        query.CommandText = "SELECT storage_revision FROM platform_state";
        var revision = (long)query.ExecuteScalar()!;
        var boundary = 10L;
        while (boundary <= revision) boundary *= 10;
        Assert.InRange(boundary - revision, 1, 10);
        query.CommandText = "SELECT length(CAST(snapshot_json AS BLOB)) FROM platform_state";
        var size = query.ExecuteScalar();
        while (revision++ < boundary)
        {
            Assert.True(f.Store.Login("tailtest", "Password123!").Success);
            Assert.True(f.Store.LastSaveSkippedCoreEncoding);
            Assert.True(f.Store.LastSaveReusedHistory);
            Assert.Equal(size, query.ExecuteScalar());
        }
        VerifyCore(f.Path);
        using (var blob = new SqliteBlob(connection, "platform_state", "snapshot_json", 1))
        {
            blob.Position = blob.Length / 2;
            blob.WriteByte((byte)'!');
        }
        Assert.True(f.Store.Login("tailtest", "Password123!").Success);
        Assert.False(f.Store.LastSaveSkippedCoreEncoding);
        Assert.False(f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(f.Store.Version, fresh.Version);
    }

    [Fact]
    public void SplitHistoryCanRecoverAnOlderGenerationWithoutTheDatabase()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("oldproof");
        SeedHistory(f.Store);
        for (var i = 0; i < 4; i++) Assert.True(f.Store.Login("oldproof", "Password123!").Success);
        var key = typeof(L12PlatformStore).GetField("_lastCommittedSnapshot", Instance)!;
        var saved = (byte[])key.GetValue(f.Store)!;
        var originalVersion = f.Store.Version;
        var row = Rows(f.Store, "AdminCommands")[0]!;
        var status = row.GetType().GetProperty("Status")!;
        status.SetValue(row, "changed");
        Assert.True(f.Store.Login("oldproof", "Password123!").Success);
        Assert.False(f.Store.LastSaveSkippedCoreEncoding);
        Assert.False(f.Store.LastSavePatchedCore);
        var restore = typeof(L12PlatformStore).GetMethod("DeserializeCompleteInMemoryState",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var before = restore.Invoke(null, [saved])!;
        Assert.Equal(originalVersion, before.GetType().GetProperty("Version")!.GetValue(before));
        var commands = (System.Collections.IList)before.GetType().GetProperty("AdminCommands")!.GetValue(before)!;
        Assert.Equal(145, commands.Count);
        Assert.NotEqual("changed", status.GetValue(commands[0]));
        var clone = (byte[])saved.Clone();
        Assert.Throws<TargetInvocationException>(() => restore.Invoke(null, [clone]));
        saved[^1] ^= 1;
        Assert.Throws<TargetInvocationException>(() => restore.Invoke(null, [saved]));
    }

    private static byte[] CurrentHistory(L12PlatformStore store, out byte[] key)
    {
        var type = typeof(L12PlatformStore);
        key = (byte[])type.GetField("_lastCommittedSnapshot", Instance)!.GetValue(store)!;
        var table = type.GetField("RollbackHistory", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        object?[] args = [key, null];
        Assert.True((bool)table.GetType().GetMethod("TryGetValue")!.Invoke(table, args)!);
        return (byte[])args[1]!.GetType().GetProperty("Compressed")!.GetValue(args[1])!;
    }

    [Fact]
    public void LargeHistoryChecksRebuildDamageAndLeaveNoWorkerOnFailure()
    {
        using var f = new RankedIdentityFixture();
        var account = f.CreateAccount("overlap");
        Assert.NotNull(account);
        var commands = Rows(f.Store, "AdminCommands");
        var type = commands.GetType().GetGenericArguments()[0];
        var bytes = new byte[32768];
        var random = new Random(542);
        for (int i = 0; i < 300; i++)
        {
            random.NextBytes(bytes);
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(Convert.ToBase64String(bytes)));
            commands.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Instance)!.Invoke(f.Store, [true]);
        var cold = CurrentHistory(f.Store, out _);
        Assert.True(cold.Length >= 8 * 1024 * 1024);
        var gate = typeof(L12PlatformStore).GetField("_historyVerificationBusy",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        Assert.True(f.Store.Login(account.Username, "Password123!").Success);
        Assert.True(f.Store.LastSaveReusedHistory);
        Assert.Same(cold, CurrentHistory(f.Store, out _));

        cold[^1] ^= 1;
        Assert.True(f.Store.Login(account.Username, "Password123!").Success);
        Assert.True(f.Store.LastSavePatchedCore);
        Assert.False(f.Store.LastSaveReusedHistory);
        var rebuilt = CurrentHistory(f.Store, out _);
        Assert.NotSame(cold, rebuilt);
        Assert.Equal(SHA256.HashData(rebuilt.AsSpan(32)), rebuilt[..32]);

        // Abort the metadata update after streaming the SQL body. Both the
        // write and any worker must be finished before the next attempt.
        var version = f.Store.Version;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        db.Open();
        using var sql = db.CreateCommand();
        sql.CommandText = """
            CREATE TRIGGER overlap_abort BEFORE UPDATE OF storage_revision ON platform_state
            BEGIN SELECT RAISE(ABORT,'overlap abort'); END;
            """;
        sql.ExecuteNonQuery();
        try
        {
            var failure = Record.Exception(() => f.Store.Login(account.Username, "Password123!"));
            Assert.NotNull(failure);
            Assert.Contains("overlap abort", failure.ToString());
            Assert.Equal(version, f.Store.Version);
            Assert.Equal(0, (int)gate.GetValue(null)!);
            VerifyCore(f.Path, 300);
        }
        finally
        {
            sql.CommandText = "DROP TRIGGER overlap_abort";
            sql.ExecuteNonQuery();
        }
        Assert.True(f.Store.Login(account.Username, "Password123!").Success);
        Assert.True(f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path, 300);
    }

    [Fact]
    public void HistoryDamageAndRehashedReplacementBothFailBeforeReadingAnyRollbackBytes()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("coldproof");
        SeedHistory(f.Store);
        Assert.True(f.Store.Login("coldproof", "Password123!").Success);
        var cold = CurrentHistory(f.Store, out var key);
        var open = typeof(L12PlatformStore).GetMethod("OpenRollbackMembers",
            BindingFlags.NonPublic | BindingFlags.Static)!;
        var original = cold.ToArray();
        try
        {
            cold[^1] ^= 1;
            void Reject()
            {
                var error = Assert.Throws<TargetInvocationException>(() => open.Invoke(null, [key]));
                Assert.IsType<InvalidDataException>(error.InnerException);
            }
            Reject();
            SHA256.HashData(cold.AsSpan(32), cold.AsSpan(0, 32));
            Reject(); // A valid history checksum must also match this exact generation.
        }
        finally { original.CopyTo(cold, 0); }
        using var stream = (Stream)open.Invoke(null, [key])!;
        // Odd-sized reads cross the segment boundary. Neither member header belongs to the stream.
        var block = new byte[137];
        using var actual = new MemoryStream();
        int read;
        while ((read = stream.Read(block)) > 0) actual.Write(block, 0, read);
        Assert.Equal(key[64..].Concat(cold[32..]), actual.ToArray());
    }

    [Theory]
    [InlineData("EffectWorkbenchDrafts", "DraftJson")]
    [InlineData("BugReports", "Description")]
    public void BackgroundBodiesAreSharedOnlyUntilContentOrMetadataChanges(string collection, string field)
    {
        using var f = new RankedIdentityFixture();
        var owner = f.CreateAccount("bodyguard");
        var rows = Rows(f.Store, collection);
        var type = rows.GetType().GetGenericArguments()[0];
        var row = Activator.CreateInstance(type, nonPublic: true)!;
        type.GetProperty("CardId")?.SetValue(row, "M1");
        var body = type.GetProperty(field)!;
        var status = type.GetProperty("Status")!;
        body.SetValue(row, "{\"text\":\"one\"}");
        var index = rows.Add(row);
        SeedHistory(f.Store);
        var history = CurrentHistory(f.Store, out _);
        using (var gzip = new System.IO.Compression.GZipStream(new MemoryStream(history, 32, history.Length - 32),
                   System.IO.Compression.CompressionMode.Decompress))
        using (var reader = new StreamReader(gzip))
        using (var member = JsonDocument.Parse("{\"prefix\":0" + reader.ReadToEnd()))
            Assert.Equal(body.GetValue(row), member.RootElement.GetProperty(collection)[index].GetProperty(field).GetString());

        f.Store.ApplyAudioPreferences(owner.Id, new(SfxVolume: 0.21));
        Assert.True(f.Store.LastSavePatchedCore && f.Store.LastSaveReusedHistory);
        Assert.Same(history, CurrentHistory(f.Store, out _));

        body.SetValue(row, "{\"text\":\"two\"}");
        f.Store.ApplyAudioPreferences(owner.Id, new(SfxVolume: 0.22));
        Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        Assert.NotSame(history, CurrentHistory(f.Store, out _));
        status.SetValue(row, collection == "BugReports" ? "triaged" : "validated");
        f.Store.ApplyAudioPreferences(owner.Id, new(SfxVolume: 0.23));
        Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path);

        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        var restored = Rows(fresh, collection)[index];
        Assert.Equal("{\"text\":\"two\"}", body.GetValue(restored));
        Assert.Equal(status.GetValue(row), status.GetValue(restored));
        fresh.ApplyAudioPreferences(owner.Id, new(SfxVolume: 0.24));
        Assert.True(fresh.LastSavePatchedCore && fresh.LastSaveReusedHistory);
        VerifyCore(f.Path);
    }

    [Fact]
    public void RankedGrowthReusesTextExtentAndRepairsUnrelatedBytesWithoutLosingRollback()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var first = f.CreateAccount("growfirst");
        var second = f.CreateAccount("growsecond");
        store.SelectRankedFaction(first.Id, "order");
        store.SelectRankedFaction(second.Id, "chaos");
        SeedHistory(store);
        using var witness = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = store.TransactionalStoragePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        witness.Open();
        long Checkpoint()
        {
            using var command = witness.CreateCommand();
            command.CommandText = "PRAGMA wal_checkpoint(PASSIVE);";
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt64(0));
            return reader.GetInt64(1);
        }
        long Scalar(string query)
        {
            using var command = witness.CreateCommand();
            command.CommandText = query;
            return (long)command.ExecuteScalar()!;
        }

        const string lengthSql = "SELECT octet_length(snapshot_json) FROM platform_state;";
        var length = Scalar(lengthSql);
        var revision = store.Version;
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("ranked growth rollback");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.SettleRankedMatch("growth-failure", first.Id, second.Id, 0));
        store.StorageFailureInjector = null;
        Assert.Equal(revision, store.Version);
        Assert.Empty(Rows(store, "RankedSettlements"));
        VerifyCore(f.Path);

        // A full history replacement must also repair bytes outside the new rows.
        using (var blob = new SqliteBlob(witness, "platform_state", "snapshot_json", 1))
        {
            blob.Position = length / 2;
            var prior = blob.ReadByte();
            blob.Position--;
            blob.WriteByte((byte)(prior ^ 1));
        }
        Checkpoint();
        store.SettleRankedMatch("growth-real", first.Id, second.Id, 0);
        var frames = Checkpoint();
        var after = Scalar(lengthSql);
        output.WriteLine($"RANKED_GROWTH before={length} after={after} walFrames={frames}");
        Assert.Equal("history-changed", store.LastSuffixOutcome);
        Assert.Equal(length, after);
        Assert.InRange(frames, 1, length / Scalar("PRAGMA page_size;") / 2);
        Assert.False(store.LastSavePatchedCore || store.LastSaveReusedHistory);
        Assert.True(store.LastSaveCapturedHistory);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(2, Rows(fresh, "RankedSettlements").Count);
        var committed = fresh.Version;
        fresh.SettleRankedMatch("growth-real", first.Id, second.Id, 0);
        Assert.Equal(committed, fresh.Version);
        fresh.ApplyAudioPreferences(first.Id, new(SfxVolume: 0.42));
        Assert.True(fresh.LastSavePatchedCore && fresh.LastSaveReusedHistory, fresh.LastSuffixOutcome);
        VerifyCore(f.Path);

        // Beyond the old extent there must be a complete replacement and a fresh reserve.
        var row = Rows(fresh, "AdminCommands")[0]!;
        row.GetType().GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(new string('a', 98304)));
        fresh.SettleRankedMatch("growth-overflow", first.Id, second.Id, 1);
        Assert.True(Scalar(lengthSql) > after + 32768);
        VerifyCore(f.Path);
        var restored = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(4, Rows(restored, "RankedSettlements").Count);
        Assert.Equal(fresh.Version, restored.Version);
    }

    [Fact]
    public void EqualLengthHistoryCorrectionRepairsOtherBytesWithoutRewritingTheWholeBody()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("bodyrepair");
        // Establish a two-digit volume before the full save so its serialized
        // length stays fixed during the correction.
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.23));
        SeedHistory(f.Store);
        using var witness = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        witness.Open();
        long Checkpoint()
        {
            using var command = witness.CreateCommand();
            command.CommandText = "PRAGMA wal_checkpoint(PASSIVE);";
            using var reader = command.ExecuteReader();
            Assert.True(reader.Read());
            Assert.Equal(0, reader.GetInt64(0));
            return reader.GetInt64(1);
        }

        // Damage a different region from the corrected command. Comparing just
        // the changed object or trusting the header checksum would miss it.
        long length;
        using (var blob = new SqliteBlob(witness, "platform_state", "snapshot_json", 1))
        {
            length = blob.Length;
            blob.Position = length / 2;
            var original = blob.ReadByte();
            blob.Position--;
            blob.WriteByte((byte)(original ^ 1));
        }
        Checkpoint();
        var row = Rows(f.Store, "AdminCommands")[0]!;
        var property = row.GetType().GetProperty("PayloadJson")!;
        var changed = JsonSerializer.Serialize(new string('b', 32768));
        property.SetValue(row, changed);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.42));
        var frames = Checkpoint();
        using var size = witness.CreateCommand();
        size.CommandText = "PRAGMA page_size;";
        var pageSize = (long)size.ExecuteScalar()!;
        size.CommandText = "SELECT octet_length(snapshot_json) FROM platform_state;";
        Assert.Equal(length, (long)size.ExecuteScalar()!);
        Assert.Equal("history-changed", f.Store.LastSuffixOutcome);
        Assert.InRange(frames, 1, length / pageSize / 2);
        Assert.False(f.Store.LastSavePatchedCore || f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(changed, property.GetValue(Rows(fresh, "AdminCommands")[0]));
        Assert.Equal(0.42, fresh.Account(user.Id)!.AudioPreferences!.SfxVolume);
    }

    [Fact]
    public void HistoryCorrectionMetricsExcludeRollbackAndSeparateReplacementFromComparison()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("hmetrics");
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.23));
        SeedHistory(f.Store);

        static (long Corrections, long EqualLength, long Compared, long Written) Totals()
        {
            var row = L12ExperienceMetrics.Current.Snapshot().Saves.GetValueOrDefault("Settings");
            return (row?.HistoryCorrectionCommits ?? 0, row?.EqualLengthHistoryCommits ?? 0,
                row?.EqualLengthHistoryBytesCompared ?? 0, row?.EqualLengthHistoryBytesWritten ?? 0);
        }
        void Correct(int length, double volume)
        {
            var command = Rows(f.Store, "AdminCommands")[0]!;
            command.GetType().GetProperty("PayloadJson")!.SetValue(command, JsonSerializer.Serialize(new string('b', length)));
            f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: volume));
        }

        var before = Totals();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("history correction rollback");
        };
        Assert.Throws<L12PlatformStorageUnavailableException>(() => Correct(32768, 0.42));
        f.Store.StorageFailureInjector = null;
        Assert.Equal(before, Totals());
        VerifyCore(f.Path);

        Correct(32768, 0.42);
        Assert.Equal("history-changed", f.Store.LastSuffixOutcome);
        var equal = Totals();
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT octet_length(snapshot_json) FROM platform_state;";
        var length = (long)command.ExecuteScalar()!;
        Assert.Equal(before.Corrections + 1, equal.Corrections);
        Assert.Equal(before.EqualLength + 1, equal.EqualLength);
        Assert.Equal(length, equal.Compared - before.Compared);
        Assert.InRange(equal.Written - before.Written, 1, length - 1);

        Correct(32769, 0.43);
        Assert.Equal("history-changed", f.Store.LastSuffixOutcome);
        Assert.Equal(length + 1, (long)command.ExecuteScalar()!);
        var replaced = Totals();
        Assert.Equal((equal.Corrections + 1, equal.EqualLength, equal.Compared, equal.Written), replaced);
        f.Store.ApplyAudioPreferences(user.Id, new(SfxVolume: 0.44));
        Assert.True(f.Store.LastSavePatchedCore);
        Assert.Equal(replaced, Totals());
        VerifyCore(f.Path);
    }

    [Fact]
    public void EqualLengthDifferentContentRequiresFullSaveAndRollbackRebuild()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("rowguard");
        SeedHistory(f.Store);
        var command = Rows(f.Store, "AdminCommands")[0]!;
        var property = command.GetType().GetProperty("PayloadJson")!;
        var changed = JsonSerializer.Serialize(new string('b', 32768));
        property.SetValue(command, changed);
        Assert.True(f.Store.Login("rowguard", "Password123!").Success);
        Assert.False(f.Store.LastSavePatchedCore);
        Assert.False(f.Store.LastSaveReusedHistory);
        VerifyCore(f.Path);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(changed, property.GetValue(Rows(fresh, "AdminCommands")[0]));
    }
}
