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

    private static void Seed(L12PlatformStore store)
    {
        Assert.Equal(15, store.StorageStatus().SchemaVersion);
        Assert.True(store.Register("layoutowner", Password).Success);
        var state = typeof(L12PlatformStore).GetProperty("_data", Private)!.GetValue(store)!;
        var rows = (System.Collections.IList)state.GetType().GetProperty("AdminCommands")!.GetValue(state)!;
        var type = rows.GetType().GetGenericArguments()[0];
        for (int i = 0; i < 145; ++i)
        {
            var row = Activator.CreateInstance(type, nonPublic: true)!;
            type.GetProperty("PayloadJson")!.SetValue(row, JsonSerializer.Serialize(new string('a', 32768)));
            rows.Add(row);
        }
        typeof(L12PlatformStore).GetMethod("Save", Private)!.Invoke(store, [true]);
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

    private static void RejectDamagedCopies(string input, string folder)
    {
        foreach (var statement in new[] { "DELETE FROM platform_body", "DROP TABLE platform_body",
            "UPDATE platform_body SET snapshot_json=snapshot_json||' '",
            "UPDATE platform_state SET business_version=business_version+1",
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
        Assert.True(phase is "split" or "back");
        var input = Path.Combine(root, phase!, "platform.db");
        File.Copy(input, db);
        if (phase == "back")
        {
            // Compare against the last committed split backup, not the initial seed.
            // Check before legacy startup or a new login can alter either domain.
            var reference = Path.Combine(temp, "reference.db");
            File.Copy(Path.Combine(root, "after.db"), reference);
            Assert.Equal(Check(reference), Check(db, split: false));
            Assert.Equal(SessionDigest(reference), SessionDigest(db));
        }
        var store = new L12PlatformStore(path);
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

        // A full registration replaces the entire serialized core. Abort the
        // second SQL write after the header CAS and verify the old pair survived.
        void Sql(string sql)
        {
            using var connection = Open(db, SqliteOpenMode.ReadWrite);
            using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        Sql("CREATE TRIGGER stop_body BEFORE UPDATE ON platform_body BEGIN SELECT RAISE(ABORT,'injected'); END;");
        Assert.Throws<L12PlatformStorageUnavailableException>(() => reopened.Register("layoutnew", Password));
        Assert.Equal(patched, Check(db));
        Sql("DROP TRIGGER stop_body;");
        var retry = new L12PlatformStore(path);
        Assert.True(retry.Register("layoutnew", Password).Success);
        Assert.False(retry.LastSavePatchedCore);
        Assert.True(Check(db).Revision > patched.Revision);
        Assert.True(new L12PlatformStore(path).RehearseStorageRecovery().Success);
        Export(db, Path.Combine(root, "after.db"));
        RejectDamagedCopies(input, temp);
    }
}
