using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AccountWriteBoundaryTests
{
    private static L12SyntheticStorageMeasurement Measure(Action action)
    {
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        action();
        var result = scope.Complete();
        Assert.Equal(0, result.InstrumentationErrors);
        Assert.Equal(1, result.Connections);
        return result;
    }

    private static void AccountOnly(Action action)
    {
        var m = Measure(action);
        Assert.Equal(0, m.DeckDomainStatements);
        Assert.True(m.PlatformDomainStatements > 0);
        // Connection settings and encoding checks are allowed. Schema setup
        // alone used to issue about a hundred statements on these paths.
        Assert.InRange(m.SchemaStatements, 1, 12);
    }

    [Fact]
    public void DirectAccountChangesDoNotReadDeckTablesAndSurviveRestart()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var account = f.CreateAccount("bounduser");
        var created = store.CreateDeck(account.Id, new L12PresetDeckDefinition
        {
            Name = "keep", MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"],
        });
        Assert.True(created.Success);
        var initialDecks = store.Decks(account.Id).Select(d => (d.Id, d.Name)).OrderBy(d => d.Id).ToArray();
        AccountOnly(() => Assert.False(store.Login(account.Username, "wrong").Success));
        string? token = null;
        AccountOnly(() =>
        {
            var login = store.Login(account.Username, "Password123!");
            Assert.True(login.Success);
            token = login.Token;
        });
        var session = store.AuthenticateTokenSession(token!)!;
        AccountOnly(() => store.ApplyAudioPreferences(account.Id, new(SfxVolume: 0.31)));
        AccountOnly(() => Assert.Equal(1, store.RevokeOwnSession(session, session.SessionId).RevokedCount));
        Assert.Null(store.AuthenticateTokenSession(token!));
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(store.Version, fresh.Version);
        Assert.Null(fresh.AuthenticateTokenSession(token!));
        Assert.Equal(0.31, fresh.Account(account.Id)!.AudioPreferences!.SfxVolume);
        var decks = fresh.Decks(account.Id);
        Assert.Equal(created.Deck!.Id, Assert.Single(decks, d => d.Name == "keep").Id);
        Assert.Equal(initialDecks, decks.Select(d => (d.Id, d.Name)).OrderBy(d => d.Id).ToArray());
    }

    [Fact]
    public void NestedPreferenceCannotNarrowAnOuterTransaction()
    {
        using var f = new RankedIdentityFixture();
        var account = f.CreateAccount("nestuser");
        var previous = f.Store.Version;
        var m = Measure(() => f.Store.ExecuteAdminTransaction(() =>
        {
            f.Store.ApplyAudioPreferences(account.Id, new(SfxVolume: 0.41));
            return true;
        }));
        Assert.True(m.DeckDomainStatements > 0);
        Assert.Equal(previous + 1, f.Store.Version);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(0.41, fresh.Account(account.Id)!.AudioPreferences!.SfxVolume);
    }

    [Fact]
    public void NestedPreferenceRollsBackWithOuterFailure()
    {
        using var f = new RankedIdentityFixture();
        var account = f.CreateAccount("nestabort");
        var previous = f.Store.Version;
        var original = account.AudioPreferences!.SfxVolume;
        Assert.Throws<IOException>(() => f.Store.ExecuteAdminTransaction<bool>(() =>
        {
            f.Store.ApplyAudioPreferences(account.Id, new(SfxVolume: 0.42));
            throw new IOException("outer failed");
        }));
        Assert.Equal(previous, f.Store.Version);
        Assert.Equal(original, f.Store.Account(account.Id)!.AudioPreferences!.SfxVolume);
        var fresh = new L12PlatformStore(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);
        Assert.Equal(previous, fresh.Version);
        Assert.Equal(original, fresh.Account(account.Id)!.AudioPreferences!.SfxVolume);
    }

    [Theory]
    [InlineData("UPDATE storage_meta SET value='999' WHERE key='schema_version'")]
    [InlineData("UPDATE platform_state SET schema_version=999")]
    public void SchemaDriftRejectsAccountChangeWithoutRepairingOrPublishing(string sql)
    {
        using var f = new RankedIdentityFixture();
        var account = f.CreateAccount("driftuser");
        var previous = f.Store.Version;
        var volume = account.AudioPreferences!.SfxVolume;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.ChangeExtension(f.Path, ".db"), Mode = SqliteOpenMode.ReadWrite, Pooling = false,
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = sql;
        Assert.Equal(1, cmd.ExecuteNonQuery());
        Assert.Throws<L12PlatformStorageUnavailableException>(() =>
            f.Store.ApplyAudioPreferences(account.Id, new(SfxVolume: 0.49)));
        Assert.Equal(previous, f.Store.Version);
        Assert.Equal(volume, f.Store.Account(account.Id)!.AudioPreferences!.SfxVolume);
        cmd.CommandText = "SELECT storage_revision FROM platform_state";
        Assert.Equal(previous, Convert.ToInt64(cmd.ExecuteScalar()));
        cmd.CommandText = """
            SELECT schema_version != CAST((SELECT value FROM storage_meta WHERE key='schema_version') AS INTEGER)
            FROM platform_state
            """;
        Assert.Equal(1L, cmd.ExecuteScalar());
    }
}
