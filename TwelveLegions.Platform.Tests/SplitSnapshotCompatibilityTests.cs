using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class SplitSnapshotCompatibilityTests
{
    [Fact]
    public void StandardBuildRefusesSplitCopyEvenWithAReadableLegacyMirror()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("splitguard");
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            BEGIN IMMEDIATE;
            CREATE TABLE platform_body(singleton_id INTEGER PRIMARY KEY, snapshot_json TEXT NOT NULL);
            INSERT INTO platform_body SELECT singleton_id,snapshot_json FROM platform_state;
            ALTER TABLE platform_state DROP COLUMN snapshot_json;
            UPDATE platform_state SET schema_version=16;
            UPDATE storage_meta SET value='16' WHERE key='schema_version';
            COMMIT;
            """;
        command.ExecuteNonQuery();
        command.CommandText = """
            SELECT json_array(schema_version, storage_revision, business_version, snapshot_sha256, snapshot_json)
            FROM platform_state JOIN platform_body USING(singleton_id);
            """;
        var before = Assert.IsType<string>(command.ExecuteScalar());
        Assert.Contains(user.Username, before);
        Assert.True(File.Exists(f.Path));
        Assert.Throws<L12PlatformStorageUnavailableException>(() => new L12PlatformStore(f.Path));
        Assert.Equal(before, command.ExecuteScalar());
    }
}
