using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class RelationshipWriteBoundaryTests
{
    private static L12PlatformStore Reopen(RankedIdentityFixture f)
        => new(f.Path, f.Catalog.PresetDecks, officialCards: f.Catalog.Cards);

    private static void SingleScopedWrite(L12PlatformStore store, Action write)
    {
        var before = store.Version;
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        write();
        var result = scope.Complete();
        Assert.Equal(before + 1, store.Version);
        Assert.Equal(0, result.InstrumentationErrors);
        Assert.Equal(1, result.Connections);
        Assert.True(result.PlatformDomainStatements > 0);
        Assert.Equal(0, result.DeckDomainStatements);
        Assert.InRange(result.SchemaStatements, 1, 12);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RelationshipChangesSkipDeckReconciliationAndRecoverTogether(bool objectWrites)
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        store.PrivateDeckObjectPersistenceEnabled = objectWrites;
        var a = f.CreateAccount("relalpha");
        var b = f.CreateAccount("relbravo");
        var decks = store.Decks(a.Id).Select(d => d.Id).Order().ToArray();
        Assert.NotEmpty(decks);
        void Write(Action action) => SingleScopedWrite(store, action);

        Write(() => Assert.True(store.SendFriendRequest(a.Id, b.Id).Success));
        Write(() => Assert.True(store.ResolveFriendRequest(b.Id, a.Id, false).Success));
        Write(() => Assert.True(store.SendFriendRequest(b.Id, a.Id).Success));
        Write(() => Assert.True(store.ResolveFriendRequest(a.Id, b.Id, true).Success));
        Assert.True(Reopen(f).AreFriends(a.Id, b.Id));
        Write(() => Assert.True(store.BlockAccount(a.Id, b.Id).Success));
        Write(() => Assert.True(store.SendFriendRequest(b.Id, a.Id).Success));
        var blocked = Reopen(f);
        Assert.False(blocked.AreFriends(a.Id, b.Id));
        Assert.Single(blocked.BlockedAccounts(a.Id));
        Assert.Empty(blocked.FriendRequests(a.Id));
        Assert.Single(blocked.FriendRequests(b.Id));

        Write(() => Assert.True(store.UnblockAccount(a.Id, b.Id)));
        var unblocked = Reopen(f);
        Assert.Empty(unblocked.BlockedAccounts(a.Id));
        Assert.Empty(unblocked.FriendRequests(b.Id));
        Write(() => Assert.True(store.SendFriendRequest(a.Id, b.Id).Success));
        Write(() => Assert.True(store.ResolveFriendRequest(b.Id, a.Id, true).Success));
        Write(() => Assert.True(store.RemoveFriend(a.Id, b.Id)));
        var fresh = Reopen(f);
        Assert.False(fresh.AreFriends(a.Id, b.Id));
        Assert.Equal(decks, fresh.Decks(a.Id).Select(d => d.Id).Order());
    }

    [Fact]
    public void NestedFriendshipRetainsTheOuterTransactionAndSingleRevision()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var a = f.CreateAccount("nestedrela");
        var b = f.CreateAccount("nestedrelb");
        var before = store.Version;
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        store.ExecuteAdminTransaction(() =>
        {
            Assert.True(store.SendFriendRequest(a.Id, b.Id).Success);
            Assert.True(store.ResolveFriendRequest(b.Id, a.Id, true).Success);
            return true;
        });
        var measurement = scope.Complete();
        Assert.Equal(0, measurement.InstrumentationErrors);
        Assert.True(measurement.DeckDomainStatements > 0);
        Assert.Equal(before + 1, store.Version);
        Assert.True(Reopen(f).AreFriends(a.Id, b.Id));
    }

    [Fact]
    public void FailedBlockPreservesFriendshipInMemoryAndOnDisk()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var a = f.CreateAccount("blocktesta");
        var b = f.CreateAccount("blocktestb");
        Assert.True(store.SendFriendRequest(a.Id, b.Id).Success);
        Assert.True(store.ResolveFriendRequest(b.Id, a.Id, true).Success);
        var before = store.Version;
        store.StorageFailureInjector = stage =>
        {
            if (stage == "after-rollback-serialize") throw new IOException("block rollback");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() => store.BlockAccount(a.Id, b.Id));
        }
        finally { store.StorageFailureInjector = null; }

        foreach (var read in new[] { store, Reopen(f) })
        {
            Assert.Equal(before, read.Version);
            Assert.True(read.AreFriends(a.Id, b.Id));
            Assert.Empty(read.BlockedAccounts(a.Id));
        }
    }

    [Fact]
    public void PasswordAndRevocationsCommitTogetherWithoutDeckWork()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var current = store.Register("passscope", "Password123!");
        var session = store.AuthenticateTokenSession(current.Token!)!;
        var other = store.Login("passscope", "Password123!");
        Assert.True(other.Success);
        SingleScopedWrite(store, () => Assert.True(store.ChangePassword(
            current.Account!.Id, "Password123!", "Password456!", session.SessionId).Success));

        var fresh = Reopen(f);
        Assert.NotNull(fresh.AuthenticateTokenSession(current.Token!));
        Assert.Null(fresh.AuthenticateTokenSession(other.Token!));
        Assert.False(fresh.Login("passscope", "Password123!").Success);
        Assert.True(fresh.Login("passscope", "Password456!").Success);
    }
}
