using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PlatformLayoutSelectionTests
{
    [Theory]
    [InlineData(null, 15)]
    [InlineData("15", 15)]
    [InlineData("16", 16)]
    public void OnlyExplicitSixteenOptsIn(string? setting, int expected)
        => Assert.Equal(expected, L12PlatformStore.ParsePlatformStorageSchema(setting));

    [Theory]
    [InlineData("")]
    [InlineData(" 16")]
    [InlineData("016")]
    [InlineData("17")]
    [InlineData("true")]
    public void InvalidSettingsDoNotSelectALayout(string setting)
        => Assert.Throws<InvalidOperationException>(() => L12PlatformStore.ParsePlatformStorageSchema(setting));

    [Theory]
    [InlineData("CREATE TABLE platform_body(singleton_id INTEGER PRIMARY KEY,snapshot_json TEXT)")]
    [InlineData("UPDATE platform_state SET schema_version=16")]
    [InlineData("UPDATE storage_meta SET value='16' WHERE key='schema_version'")]
    public void DefaultProcessRejectsPartialConversionEvenWithLegacyMirror(string sql)
    {
        using var fixture = new RankedIdentityFixture();
        Assert.Equal(15, fixture.Store.StorageStatus().SchemaVersion);
        using (var db = new SqliteConnection(new SqliteConnectionStringBuilder
            { DataSource = fixture.Store.TransactionalStoragePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
        {
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = sql;
            command.ExecuteNonQuery();
        }
        const string mirror = """{"Version":99999,"Accounts":[],"Decks":[],"PublishedDecks":[],"Tournaments":[]}""";
        File.WriteAllText(fixture.Path, mirror);
        var error = Assert.Throws<L12PlatformStorageUnavailableException>(() => new L12PlatformStore(fixture.Path));
        Assert.IsType<L12PlatformStorageIncompatibleException>(error.InnerException);
        Assert.Equal(mirror, File.ReadAllText(fixture.Path));
    }
}
