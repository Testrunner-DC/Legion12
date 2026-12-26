using Microsoft.Data.Sqlite;
using TwelveLegions.TestInfrastructure;
using Xunit;

namespace TwelveLegions.Tests;

// This fixture owns exactly one new synthetic matches.db. The host supervisor
// alone owns the run root. Preserve a failed scenario for diagnosis.
internal sealed class OwnedMatchFixture
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("l12-match-case-");
    internal string Database => Path.Combine(_directory.FullName, "matches.db");

    internal async Task CompleteAsync()
    {
        // MatchRecorder uses this exact pool key. No global ClearAllPools:
        // other tests and other recorders may still be running.
        using var key = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database }.ToString());
        SqliteConnection.ClearPool(key);
        await TestStorageIsolationTests.DeleteFixtureAsync(() =>
        {
            _directory.Refresh();
            if (!_directory.Exists || _directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Missing or linked match fixture.");
            var files = _directory.GetFileSystemInfos();
            foreach (var file in files)
            {
                if (file is not FileInfo || file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                    file.Name is not ("matches.db" or "matches.db-wal" or "matches.db-shm" or "matches.db-journal"))
                    throw new IOException("Unexpected match fixture entry. Retain for inspection.");
                using var probe = File.Open(file.FullName, FileMode.Open, FileAccess.Read, FileShare.None);
            }
            foreach (var file in files) File.Delete(file.FullName);
            _directory.Delete();
        }, waitForMatchDatabase: true);
    }
}

public sealed class OwnedMatchFixtureTests
{
    [Fact]
    public async Task ClosesOnlyOwnedPoolAndRemovesCompletedDatabase()
    {
        var other = new OwnedMatchFixture();
        var fixture = new OwnedMatchFixture();
        await using (var active = new SqliteConnection($"Data Source={other.Database}"))
        {
            await active.OpenAsync();
            await using (var connection = new SqliteConnection($"Data Source={fixture.Database}"))
            {
                await connection.OpenAsync();
                using var setup = connection.CreateCommand();
                setup.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE sample(id INTEGER);";
                await setup.ExecuteNonQueryAsync();
            }
            await fixture.CompleteAsync();
            Assert.False(Directory.Exists(Path.GetDirectoryName(fixture.Database)));
            using var check = active.CreateCommand();
            check.CommandText = "SELECT 42;";
            Assert.Equal(42L, await check.ExecuteScalarAsync());
        }
        await other.CompleteAsync();
    }

    [Fact]
    public async Task TransientExclusiveLockCanOutlastTheShortRetryWindow()
    {
        if (!OperatingSystem.IsWindows()) return; // Win32 sharing violations only.
        var fixture = new OwnedMatchFixture();
        File.WriteAllText(fixture.Database, "synthetic");
        Task cleanup;
        using (var held = File.Open(fixture.Database, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            cleanup = fixture.CompleteAsync();
            await Task.Delay(1000);
            Assert.True(File.Exists(fixture.Database));
        }
        await cleanup;
        Assert.False(Directory.Exists(Path.GetDirectoryName(fixture.Database)));
    }

    [Fact]
    public async Task PersistentExclusiveLockSurfacesAndPreservesDatabase()
    {
        if (!OperatingSystem.IsWindows()) return; // Win32 sharing violations only.
        var fixture = new OwnedMatchFixture();
        File.WriteAllText(fixture.Database, "synthetic");
        using (var held = File.Open(fixture.Database, FileMode.Open, FileAccess.Read, FileShare.None))
            await Assert.ThrowsAsync<IOException>(fixture.CompleteAsync);
        Assert.Equal("synthetic", File.ReadAllText(fixture.Database));
        await fixture.CompleteAsync();
    }

    [Fact]
    public async Task UnexpectedEntryPreservesDatabaseAndNeighbour()
    {
        var fixture = new OwnedMatchFixture();
        var neighbour = fixture.Database + ".unknown";
        File.WriteAllText(fixture.Database, "synthetic");
        File.WriteAllText(neighbour, "keep");
        await Assert.ThrowsAsync<IOException>(fixture.CompleteAsync);
        Assert.Equal("keep", File.ReadAllText(neighbour));
        Assert.Equal("synthetic", File.ReadAllText(fixture.Database));
        File.Delete(neighbour);
        await fixture.CompleteAsync();
    }
}
