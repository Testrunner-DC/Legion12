using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PartitionedSnapshotTests
{
    private static readonly BindingFlags Instance = BindingFlags.NonPublic | BindingFlags.Instance;

    private static object State(L12PlatformStore store)
        => typeof(L12PlatformStore).GetProperty("_data", Instance)!.GetValue(store)!;

    private static System.Collections.IList Rows(L12PlatformStore store, string property)
    {
        var data = State(store);
        return (System.Collections.IList)data.GetType().GetProperty(property)!.GetValue(data)!;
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

    private static void VerifyCore(string path)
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
        Assert.Equal(145, document.RootElement.GetProperty("AdminCommands").GetArrayLength());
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

    [Fact]
    public void HistoryDamageAndRehashedReplacementBothFailBeforeReadingAnyRollbackBytes()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("coldproof");
        SeedHistory(f.Store);
        Assert.True(f.Store.Login("coldproof", "Password123!").Success);
        var type = typeof(L12PlatformStore);
        var key = (byte[])type.GetField("_lastCommittedSnapshot", Instance)!.GetValue(f.Store)!;
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var table = type.GetField("RollbackHistory", flags)!.GetValue(null)!;
        object?[] args = [key, null];
        Assert.True((bool)table.GetType().GetMethod("TryGetValue")!.Invoke(table, args)!);
        var cold = (byte[])args[1]!.GetType().GetProperty("Compressed")!.GetValue(args[1])!;
        var open = type.GetMethod("OpenRollbackMembers", flags)!;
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
