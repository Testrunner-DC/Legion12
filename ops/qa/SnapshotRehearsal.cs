using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

// Only compiled by SnapshotRehearsal.targets. The caller supplies a fresh guarded
// fixture root. The store is only ever opened on a private test temporary file.
[Collection("Platform environment")]
public sealed class SnapshotRehearsal
{
    private const string Password = "Synthetic-layout-19";
    private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

    private static System.Collections.IList History(L12PlatformStore store)
    {
        var state = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(store)!;
        return (System.Collections.IList)state.GetType().GetProperty("AdminCommands")!.GetValue(state)!;
    }

    private static string Seed(L12PlatformStore store)
    {
        Assert.Equal(15, store.StorageStatus().SchemaVersion);
        var registered = store.Register("layoutowner", Password);
        Assert.True(registered.Success);
        var rows = History(store);
        var type = rows.GetType().GetGenericArguments()[0];
        for (int i = 0; i < 145; ++i)
        {
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(new string('a', 32768)));
            rows.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Private)!.Invoke(store, [true]);
        return registered.Account!.Id;
    }

    private static SqliteConnection Open(string file, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = file, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Export(string db, string output)
    {
        var snapshot = db + ".backup";
        using (var source = Open(db, SqliteOpenMode.ReadOnly))
        using (var copy = Open(snapshot, SqliteOpenMode.ReadWriteCreate))
            source.BackupDatabase(copy);
        File.Copy(snapshot, output, overwrite: false);
    }

    private static (long Revision, long Business, string Hash) Check(string db, bool split = true)
    {
        using var source = Open(db, SqliteOpenMode.ReadOnly);
        using var query = source.CreateCommand();
        query.CommandText = split ? """
            SELECT storage_revision,business_version,snapshot_sha256,snapshot_json
            FROM platform_state JOIN platform_body USING(singleton_id);
            """ : """
            SELECT storage_revision,business_version,snapshot_sha256,snapshot_json
            FROM platform_state WHERE schema_version=15;
            """;
        using var row = query.ExecuteReader();
        Assert.True(row.Read());
        var bytes = Encoding.UTF8.GetBytes(row.GetString(3));
        Assert.Equal(row.GetString(2), Convert.ToHexStringLower(SHA256.HashData(bytes)));
        using var doc = JsonDocument.Parse(bytes);
        Assert.Equal(row.GetInt64(0), doc.RootElement.GetProperty("Version").GetInt64());
        Assert.Equal(row.GetInt64(1), doc.RootElement.GetProperty("BusinessVersion").GetInt64());
        Assert.Equal(145, doc.RootElement.GetProperty("AdminCommands").GetArrayLength());
        return (row.GetInt64(0), row.GetInt64(1), row.GetString(2));
    }

    // A successful fresh login alone cannot establish that existing sessions survived.
    private static byte[] SessionDigest(string db)
    {
        using var source = Open(db, SqliteOpenMode.ReadOnly);
        using var query = source.CreateCommand();
        query.CommandText = """
            SELECT json_array(id,token_hash,account_id,created_utc,expires_utc,revoked_utc,
                              auth_strength,permission_version)
            FROM account_sessions ORDER BY id;
            """;
        using var rows = query.ExecuteReader();
        Assert.True(rows.HasRows);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        while (rows.Read())
            hash.AppendData(Encoding.UTF8.GetBytes(rows.GetString(0)));
        return hash.GetHashAndReset();
    }

    private static void ExerciseRankedRollback(string path, string db, string first)
    {
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        var store = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
        var second = store.Login("layoutnew", Password).Account!.Id;
        store.SelectRankedFaction(first, "order");
        store.SelectRankedFaction(second, "chaos");
        foreach (var tag in new[] { "before-commit", "after-rollback-serialize" })
        {
            var before = Check(db);
            var injected = false;
            store.StorageFailureInjector = stage =>
            {
                if (stage != tag) return;
                injected = true;
                throw new IOException("ranked rehearsal");
            };
            try
            {
                Assert.Throws<L12PlatformStorageUnavailableException>(() => store.SettleRankedMatch(tag, first, second, 0));
            }
            finally { store.StorageFailureInjector = null; }
            Assert.True(injected);
            Assert.Equal(before, Check(db));
            Assert.Equal(before.Revision, store.Version);
            store.SettleRankedMatch(tag, first, second, 0);
            Assert.True(Check(db).Revision > before.Revision);
        }
        Assert.True(L12ExperienceMetrics.Current.Snapshot().Saves["Ranked"].EqualLengthHistoryCommits >= 2);
    }

    private static void RejectDamagedCopies(string input, string folder)
    {
        foreach (var statement in new[] { "DELETE FROM platform_body", "DROP TABLE platform_body",
            "UPDATE platform_body SET snapshot_json=snapshot_json||' '",
            "UPDATE platform_state SET business_version=business_version+1",
            "ALTER TABLE platform_body ADD COLUMN extra TEXT",
            "DROP TABLE account_sessions", "DROP TABLE account_blocks", "DROP TABLE chat_messages",
            "DELETE FROM storage_meta WHERE key='deck_identity_state'",
            "UPDATE storage_meta SET value='pending' WHERE key='deck_domain_state'",
            "UPDATE storage_meta SET value='15' WHERE key='schema_version'" })
        {
            var file = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".db");
            File.Copy(input, file);
            using (var connection = Open(file, SqliteOpenMode.ReadWrite))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = statement;
                command.ExecuteNonQuery();
            }
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                new L12PlatformStore(Path.ChangeExtension(file, ".json")));
        }
    }

    // seed-width -> split-width -> back-width uses the same offline conversion
    // steps as seed -> split -> back. Append -32768 to all three phase names
    // for the next integer width boundary, in a separate fixture directory.
    private sealed record WidthRun(int Boundary, string Owner, string DeckId, long DeckRevision, string Sessions,
        string[] CoreHashes, long[] Frames);

    private static L12PresetDeckDefinition NamedDeck(string name) => new()
        { Name = name, MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"] };

    private static L12AccountDeckView Rename(L12PlatformStore store, string owner, L12AccountDeckView deck,
        string name)
    {
        var update = store.UpdateDeck(owner, deck.Id, deck.Revision, NamedDeck(name));
        Assert.True(update.Success);
        Assert.Equal(deck.Revision + 1, update.Deck!.Revision);
        return update.Deck;
    }

    private static void SeedWidth(string root, string path, int boundary)
    {
        // Import a blank legacy generation to avoid 32k synthetic writes. The
        // actual boundary is crossed only by UpdateDeck on the two stores.
        if (boundary > 128)
        {
            var start = boundary - 128;
            File.WriteAllText(path, JsonSerializer.Serialize(new { Version = start, BusinessVersion = start }));
        }
        var store = new L12PlatformStore(path);
        Assert.InRange(store.Version, boundary - 128L, boundary - 3L);
        var owner = Seed(store);
        store.PrivateDeckObjectPersistenceEnabled = true;
        var created = store.CreateDeck(owner, NamedDeck("initial"));
        Assert.True(created.Success);
        var deck = created.Deck!;
        for (var revision = store.Version + 1; revision <= boundary - 2; revision++)
            deck = Rename(store, owner, deck, $"deck-{revision:D4}");
        Assert.Equal(boundary - 2L, store.Version);
        // Export before advancing the baseline. Both layouts start from this generation.
        Export(store.TransactionalStoragePath, Path.Combine(root, "seed.db"));
        MeasureWidth(root, path, owner, boundary, split: false);
    }

    private static L12PlatformStore AbortRenameAndReopen(L12PlatformStore store, string path, string owner,
        L12AccountDeckView deck, bool split)
    {
        var db = store.TransactionalStoragePath;
        var before = Check(db, split);
        var sessions = SessionDigest(db);
        store.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("injected deck rollback");
        };
        var failure = Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            store.UpdateDeck(owner, deck.Id, deck.Revision, NamedDeck("must-rollback")));
        Assert.Equal("injected deck rollback", Assert.IsType<IOException>(failure.InnerException).Message);

        void Verify(L12PlatformStore current)
        {
            Assert.Equal(before.Revision, current.Version);
            Assert.Equal(before, Check(db, split));
            Assert.Equal(sessions, SessionDigest(db));
            var saved = Assert.Single(current.Decks(owner));
            Assert.Equal((deck.Id, deck.Revision, deck.Name), (saved.Id, saved.Revision, saved.Name));
        }
        Verify(store);
        var reopened = new L12PlatformStore(path) { PrivateDeckObjectPersistenceEnabled = true };
        Verify(reopened);
        return reopened;
    }

    private static WidthRun MeasureWidth(string root, string path, string owner, int boundary, bool split)
    {
        var store = new L12PlatformStore(path) { PrivateDeckObjectPersistenceEnabled = true };
        var db = store.TransactionalStoragePath;
        var deck = Assert.Single(store.Decks(owner));
        var sessions = SessionDigest(db);
        var seed = Check(db, split);
        Assert.Equal((boundary - 2L, boundary - 2L), (seed.Revision, seed.Business));
        var hashes = new List<string> { seed.Hash };
        var frames = new List<long>();
        // Keep the WAL observable until after each commit. The only database
        // we checkpoint here is the test runner's private, disposable copy.
        using (var witness = Open(db, SqliteOpenMode.ReadWrite))
        {
            using var command = witness.CreateCommand();
            command.CommandText = "PRAGMA journal_mode;";
            Assert.Equal("wal", command.ExecuteScalar());
            command.CommandText = "PRAGMA page_size;";
            var pageSize = Assert.IsType<long>(command.ExecuteScalar());
            for (int revision = boundary - 1; revision <= boundary + 1; revision++)
            {
                if (revision == boundary)
                    store = AbortRenameAndReopen(store, path, owner, deck, split);
                command.CommandText = "PRAGMA wal_checkpoint(TRUNCATE);";
                Assert.Equal(0L, command.ExecuteScalar());
                var walPath = db + "-wal";
                Assert.False(File.Exists(walPath) && new FileInfo(walPath).Length != 0);
                deck = Rename(store, owner, deck, $"deck-{revision:D4}");
                Assert.True(store.LastSavePatchedCore && store.LastSaveReusedHistory);
                var payload = new FileInfo(walPath).Length - 32;
                Assert.True(payload > 0);
                Assert.Equal(0L, payload % (pageSize + 24));
                frames.Add(payload / (pageSize + 24));
                var current = Check(db, split);
                Assert.Equal(((long)revision, (long)revision), (current.Revision, current.Business));
                hashes.Add(current.Hash);
            }
            if (split)
            {
                command.CommandText = "SELECT length(CAST(snapshot_json AS BLOB)) FROM platform_body;";
                var bytes = Assert.IsType<long>(command.ExecuteScalar());
                // Even at the integer width boundary, writes must stay below
                // a full body. Do not rely on a particular SQLite frame count.
                Assert.All(frames, n => Assert.True(n * pageSize < bytes));
            }
        }

        var reopened = new L12PlatformStore(path);
        Assert.Equal(split ? 16 : 15, reopened.StorageStatus().SchemaVersion);
        Assert.Equal(boundary + 1L, reopened.Version);
        var saved = Assert.Single(reopened.Decks(owner));
        Assert.Equal((deck.Id, deck.Revision, $"deck-{boundary + 1:D4}"), (saved.Id, saved.Revision, saved.Name));
        Assert.Equal(sessions, SessionDigest(db));
        Assert.Equal((boundary + 1L, boundary + 1L, hashes[^1]), Check(db, split));
        var result = new WidthRun(boundary, owner, deck.Id, deck.Revision, Convert.ToHexString(sessions),
            hashes.ToArray(), frames.ToArray());
        using var file = File.Open(Path.Combine(root, split ? "width16.json" : "width15.json"), FileMode.CreateNew);
        JsonSerializer.Serialize(file, result);
        return result;
    }

    [Fact]
    public async Task ExerciseLayout()
    {
        var root = Environment.GetEnvironmentVariable("L12_LAYOUT_FIXTURE")!;
        Assert.True(Path.IsPathFullyQualified(root) && Directory.Exists(root));
        var phase = Environment.GetEnvironmentVariable("L12_LAYOUT_PHASE");
        var temp = Directory.CreateTempSubdirectory("layout-rehearsal-").FullName;
        var path = Path.Combine(temp, "platform.json");
        var db = Path.ChangeExtension(path, ".db");
        if (phase == "seed-audio")
        {
            var initial = new L12PlatformStore(path);
            Seed(initial);
            var user = initial.Login("layoutowner", Password);
            Assert.True(user.Success);
            initial.TestRunAudioRowWrites = true;
            var saved = initial.ApplyAudioPreferences(user.Account!.Id, new(MusicVolume: 0.327));
            Export(db, Path.Combine(root, "pending.db"));
            Assert.True(initial.Login("layoutowner", Password).Success);
            Assert.Equal(saved, new L12PlatformStore(path).Account(user.Account.Id)!.AudioPreferences);
            Export(db, Path.Combine(root, "seed.db"));
            return;
        }
        if (phase == "seed")
        {
            Seed(new L12PlatformStore(path));
            Export(db, Path.Combine(root, "seed.db"));
            return;
        }
        var boundary = 128;
        if (phase is "seed-width-32768" or "split-width-32768" or "back-width-32768")
        {
            boundary = 32768;
            phase = phase[..^"-32768".Length];
        }
        if (phase == "seed-width")
        {
            SeedWidth(root, path, boundary);
            return;
        }
        WidthRun? baseline = null;
        if (phase is "split-width" or "back-width")
        {
            baseline = JsonSerializer.Deserialize<WidthRun>(File.ReadAllText(Path.Combine(root, "width15.json")));
            Assert.NotNull(baseline);
            Assert.Equal(boundary, baseline.Boundary);
            phase = phase == "split-width" ? "split" : "back";
        }
        Assert.True(phase is "split" or "back");
        var input = Path.Combine(root, phase!, "platform.db");
        File.Copy(input, db);
        if (phase == "back")
        {
            // Compare against the last committed split backup, not the initial seed.
            // Check before legacy startup or a new login can alter either domain.
            var reference = Path.Combine(temp, "reference.db");
            File.Copy(Path.Combine(root, "after.db"), reference);
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                new L12PlatformStore(Path.ChangeExtension(reference, ".json")));
            Assert.Equal(Check(reference), Check(db, split: false));
            Assert.Equal(SessionDigest(reference), SessionDigest(db));
        }
        if (phase == "split" && baseline is not null)
        {
            var actual = MeasureWidth(root, path, baseline.Owner, boundary, split: true);
            Assert.Equal(baseline.CoreHashes, actual.CoreHashes);
            Assert.Equal(baseline.Sessions, actual.Sessions);
            Assert.Equal((baseline.DeckId, baseline.DeckRevision), (actual.DeckId, actual.DeckRevision));
        }
        if (phase == "split" && baseline is null)
        {
            var missing = Path.Combine(temp, "missing.json");
            Assert.Throws<L12PlatformStorageUnavailableException>(() => new L12PlatformStore(missing));
            Assert.False(File.Exists(Path.ChangeExtension(missing, ".db")));
            var wrong = Path.Combine(temp, "wrong.db");
            File.Copy(Path.Combine(root, "seed.db"), wrong);
            var original = Check(wrong, split: false);
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                new L12PlatformStore(Path.ChangeExtension(wrong, ".json")));
            Assert.Equal(original, Check(wrong, split: false));
            File.WriteAllText(path, """{"Version":99999,"Accounts":[],"Decks":[],"PublishedDecks":[],"Tournaments":[]}""");
        }
        var store = new L12PlatformStore(path);
        if (baseline is not null)
        {
            // Give the split copy a unique final deck write. A reverse copy of
            // the original seed or the schema-15 control must not pass.
            var deck = Assert.Single(store.Decks(baseline.Owner));
            if (phase == "split")
            {
                store.PrivateDeckObjectPersistenceEnabled = true;
                deck = Rename(store, baseline.Owner, deck, "split-only");
            }
            Assert.Equal((baseline.DeckId, baseline.DeckRevision + 1, "split-only"),
                (deck.Id, deck.Revision, deck.Name));
            if (phase == "back")
            {
                // The old writer must recover from its first failed update on
                // the reversed database and retry the same deck revision.
                var before = Check(db, split: false);
                store.PrivateDeckObjectPersistenceEnabled = true;
                store = AbortRenameAndReopen(store, path, baseline.Owner, deck, split: false);
                var retryDeck = Rename(store, baseline.Owner, deck, "back-retry");
                var after = Check(db, split: false);
                Assert.Equal((before.Revision + 1, before.Business + 1), (after.Revision, after.Business));
                store = new L12PlatformStore(path);
                Assert.Equal(after, Check(db, split: false));
                var saved = Assert.Single(store.Decks(baseline.Owner));
                Assert.Equal((deck.Id, retryDeck.Revision, "back-retry"), (saved.Id, saved.Revision, saved.Name));
            }
        }
        if (phase == "back")
        {
            Assert.Equal(15, store.StorageStatus().SchemaVersion);
            var restored = store.Login("layoutowner", Password);
            Assert.True(restored.Success);
            if (File.Exists(Path.Combine(root, "pending.db")))
                Assert.Equal(0.327, store.Account(restored.Account!.Id)!.AudioPreferences!.MusicVolume, 3);
            Assert.True(store.Login("layoutnew", Password).Success);
            Assert.True(new L12PlatformStore(path).RehearseStorageRecovery().Success);
            return;
        }
        Assert.Equal(16, store.StorageStatus().SchemaVersion);
        var login = await store.LoginAsync("layoutowner", Password);
        Assert.True(login.Success);
        var owner = login.Account!.Id;
        if (File.Exists(Path.Combine(root, "pending.db")))
            Assert.Equal(0.327, store.Account(owner)!.AudioPreferences!.MusicVolume, 3);
        var sessions = store.Sessions(owner).Select(s => s.Id).Order().ToArray();
        var prior = Check(db);
        store.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("synthetic rollback");
        };
        await Assert.ThrowsAsync<L12PlatformStorageUnavailableException>(() => store.LoginAsync("layoutowner", Password));
        Assert.Equal(prior, Check(db));
        Assert.Equal(sessions, store.Sessions(owner).Select(s => s.Id).Order());
        var reopened = new L12PlatformStore(path);
        Assert.Equal(sessions, reopened.Sessions(owner).Select(s => s.Id).Order());
        Assert.NotNull(reopened.AuthenticateTokenSession(login.Token!));
        Assert.True((await reopened.LoginAsync("layoutowner", Password)).Success);
        // Both the first write after restart and the next update must be
        // incremental when the original canonical bytes were verified.
        Assert.True(reopened.LastSavePatchedCore && reopened.LastSaveReusedHistory);
        var first = Check(db);
        var stale = new L12PlatformStore(path);
        Assert.True(first.Revision > prior.Revision);
        Assert.True((await reopened.LoginAsync("layoutowner", Password)).Success);
        Assert.True(reopened.LastSavePatchedCore);
        var patched = Check(db);
        Assert.True(patched.Revision > first.Revision);
        await Assert.ThrowsAsync<L12PlatformStorageConflictException>(() => stale.LoginAsync("layoutowner", Password));
        Assert.Equal(patched, Check(db));
        Assert.Equal(reopened.Version, stale.Version);
        Assert.Equal(reopened.Sessions(owner).Select(s => s.Id).Order(), stale.Sessions(owner).Select(s => s.Id).Order());

        // Registration alone can patch the suffix. Change one historical value
        // on both attempts so the second SQL write must replace the full body.
        static void ChangeHistory(L12PlatformStore target)
        {
            var row = History(target)[0]!;
            row.GetType().GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(new string('b', 32768)));
        }
        void Sql(string sql)
        {
            using var connection = Open(db, SqliteOpenMode.ReadWrite);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        Sql("CREATE TRIGGER stop_body BEFORE UPDATE ON platform_body BEGIN SELECT RAISE(ABORT,'injected'); END;");
        ChangeHistory(reopened);
        var aborted = Assert.Throws<L12PlatformStorageUnavailableException>(() => reopened.Register("layoutnew", Password));
        Assert.Contains("injected", Assert.IsType<SqliteException>(aborted.InnerException).Message);
        Assert.Equal(patched, Check(db));
        Sql("DROP TRIGGER stop_body;");
        var retry = new L12PlatformStore(path);
        ChangeHistory(retry);
        Assert.True(retry.Register("layoutnew", Password).Success);
        Assert.False(retry.LastSavePatchedCore);
        Assert.False(retry.LastSaveReusedHistory);
        Assert.True(Check(db).Revision > patched.Revision);
        ExerciseRankedRollback(path, db, owner);
        Assert.True(new L12PlatformStore(path).RehearseStorageRecovery().Success);
        Export(db, Path.Combine(root, "after.db"));
        RejectDamagedCopies(input, temp);
    }
}
