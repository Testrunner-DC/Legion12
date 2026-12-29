using System.Diagnostics;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AudioRowTests(ITestOutputHelper output)
{
    private static string Read(RankedIdentityFixture f, string sql)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Pooling = false, Mode = SqliteOpenMode.ReadWrite
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(command.ExecuteScalar())!;
    }

    [Fact]
    public void ChangedValuesSurviveRestartConflictRehearsalAndFullSaveWithoutRewritingCore()
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("audiop1");
        var b = f.CreateAccount("audiop2");
        var auth = f.Store.Login(a.Username, "Password123!").Token;
        var stale = new L12PlatformStore(f.Path, f.Catalog.PresetDecks) { TestRunAudioRowWrites = true };
        f.Store.TestRunAudioRowWrites = true;
        const string core = "SELECT storage_revision||':'||snapshot_sha256||':'||snapshot_json FROM platform_state";
        const string count = "SELECT COUNT(*) FROM account_audio_changes";
        var previous = Read(f, core);
        var version = f.Store.Version;
        var elapsed = new List<double>();
        L12AudioPreferencesView current = a.AudioPreferences!;
        for (int i = 1; i <= 20; i++)
        {
            var start = Stopwatch.GetTimestamp();
            current = f.Store.ApplyAudioPreferences(a.Id, new(MusicVolume: i / 100d, Language: "ja"));
            elapsed.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
            Assert.Equal(current, f.Store.AuthenticateToken(auth)!.AudioPreferences);
        }
        elapsed.Sort();
        output.WriteLine("20 changes p50={0:F3} p95={1:F3} max={2:F3} ms", elapsed[9], elapsed[18], elapsed[19]);
        var other = f.Store.ApplyAudioPreferences(b.Id, new(Animation: "off", Language: "en"));
        Assert.Equal("ja", current.Language);
        Assert.Equal("en", other.Language);
        Assert.Equal(version + 21, f.Store.Version);
        Assert.Equal(previous, Read(f, core));
        Assert.Equal("2", Read(f, count));
        Assert.Throws<L12PlatformStorageConflictException>(() =>
            stale.ApplyAudioPreferences(a.Id, new(FontSize: "large")));
        Assert.Equal(current, stale.Account(a.Id)!.AudioPreferences);
        Assert.Equal(other, stale.Account(b.Id)!.AudioPreferences);
        var proof = f.Store.RehearseStorageRecovery();
        Assert.True(proof.Success, proof.Error);
        Assert.Equal(f.Store.Version, proof.BusinessVersion);
        var restarted = new L12PlatformStore(f.Path, f.Catalog.PresetDecks);
        Assert.Equal(current, restarted.Account(a.Id)!.AudioPreferences);
        Assert.Equal(other, restarted.Account(b.Id)!.AudioPreferences);
        var final = restarted.ApplyAudioPreferences(a.Id, new(SfxVolume: .83));
        Assert.Equal(current with { SfxVolume = .83 }, final);
        Assert.Equal("0", Read(f, count));
        Assert.NotEqual(previous, Read(f, core));
        var compat = new L12PlatformStore(f.Path, f.Catalog.PresetDecks);
        Assert.Equal(final, compat.Login(a.Username, "Password123!").Account!.AudioPreferences);
        Assert.Equal(other, compat.Account(b.Id)!.AudioPreferences);
    }

    [Theory]
    [InlineData("before-commit", true)]
    [InlineData("after-rollback-serialize", true)]
    [InlineData("after-session-index-build", false)]
    public void FailedRowOrFoldPreservesLastCommit(string point, bool fast)
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("audiop3");
        f.Store.TestRunAudioRowWrites = true;
        var expected = f.Store.ApplyAudioPreferences(a.Id, new(FontSize: "large"));
        var version = f.Store.Version;
        f.Store.TestRunAudioRowWrites = fast;
        f.Store.StorageFailureInjector = stage => { if (stage == point) throw new IOException("synthetic"); };
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(a.Id, new(MobileLayout: "off")));
        f.Store.StorageFailureInjector = null;
        Assert.Equal(version, f.Store.Version);
        Assert.Equal(expected, f.Store.Account(a.Id)!.AudioPreferences);
        Assert.Equal("1", Read(f, "SELECT COUNT(*) FROM account_audio_changes"));
        Assert.Equal(expected, new L12PlatformStore(f.Path, f.Catalog.PresetDecks).Account(a.Id)!.AudioPreferences);
    }

    [Fact]
    public void MissingOlderRowRejectsAdditionalChangesAndLegacyCoreUpdates()
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("audiop5");
        var b = f.CreateAccount("audiop6");
        f.Store.TestRunAudioRowWrites = true;
        f.Store.ApplyAudioPreferences(a.Id, new(Animation: "off"));
        var last = f.Store.ApplyAudioPreferences(b.Id, new(FontSize: "large"));
        Assert.Throws<SqliteException>(() => Read(f, "UPDATE platform_state SET storage_revision=storage_revision+1"));
        Read(f, "DELETE FROM account_audio_changes WHERE revision=(SELECT MIN(revision) FROM account_audio_changes)");
        Assert.False(f.Store.RehearseStorageRecovery().Success);
        Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.ApplyAudioPreferences(b.Id, new(Animation: "off")));
        Assert.Equal(last, f.Store.Account(b.Id)!.AudioPreferences);
    }

    [Fact]
    public void DamagedDeltaCannotPassBackupVerification()
    {
        using var f = new RankedIdentityFixture();
        var a = f.CreateAccount("audiop4");
        f.Store.TestRunAudioRowWrites = true;
        f.Store.ApplyAudioPreferences(a.Id, new(CardSize: "small"));
        Read(f, "UPDATE account_audio_changes SET payload='{}'");
        Assert.False(f.Store.RehearseStorageRecovery().Success);
    }
}
