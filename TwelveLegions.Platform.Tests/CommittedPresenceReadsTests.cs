using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class CommittedPresenceReadsTests
{
    [Fact]
    public void PresenceFriendshipsAndRequestDirectionsMatchTheExistingAuthority()
    {
        using var f = new RankedIdentityFixture();
        var viewer = f.CreateAccount("presenceone");
        var friend = f.CreateAccount("presfriend");
        var incoming = f.CreateAccount("presin");
        var outgoing = f.CreateAccount("presout");
        Assert.True(f.Store.SendFriendRequest(viewer.Id, friend.Id).Success);
        Assert.True(f.Store.ResolveFriendRequest(friend.Id, viewer.Id, true).Success);
        Assert.True(f.Store.SendFriendRequest(incoming.Id, viewer.Id).Success);
        Assert.True(f.Store.SendFriendRequest(viewer.Id, outgoing.Id).Success);
        var view = f.Store.ReadCommittedPresencePlatformView(viewer.Id);
        var expected = f.Store.Friends(viewer.Id).Concat(f.Store.FriendRequests(viewer.Id)).ToArray();
        Assert.All(expected, row => Assert.Equal(row, view.Relationships[row.AccountId]));
        Assert.True(view.AcceptedFriendIds.Contains(friend.Id));
        Assert.False(view.AcceptedFriendIds.Contains(incoming.Id));
        Assert.Equal("incoming", view.Relationships[incoming.Id].Direction);
        Assert.Equal("outgoing", view.Relationships[outgoing.Id].Direction);
        AssertOverviewMatches(f.Store, viewer.Id);
        Assert.True(f.Store.BlockAccount(viewer.Id, friend.Id).Success);
        Assert.False(f.Store.ReadCommittedPresencePlatformView(viewer.Id).AcceptedFriendIds.Contains(friend.Id));
        Assert.True(view.AcceptedFriendIds.Contains(friend.Id));
        // Suppressed incoming requests are visible only to their requester, as before.
        Assert.True(f.Store.SendFriendRequest(friend.Id, viewer.Id).Success);
        Assert.DoesNotContain(friend.Id, f.Store.ReadCommittedPresencePlatformView(viewer.Id).Relationships.Keys);
        Assert.Equal("outgoing", f.Store.ReadCommittedPresencePlatformView(friend.Id).Relationships[viewer.Id].Direction);
        Assert.True(f.Store.BlockAccount(viewer.Id, outgoing.Id).Success);
        AssertOverviewMatches(f.Store, viewer.Id);
        AssertOverviewMatches(f.Store, friend.Id);
        Assert.DoesNotContain(f.Store.FriendOverview(viewer.Id).Requests, row => row.AccountId == friend.Id);
        Assert.Equal("outgoing", Assert.Single(f.Store.FriendOverview(friend.Id).Requests).Direction);
    }

    private static void AssertOverviewMatches(L12PlatformStore store, string accountId)
    {
        var overview = store.FriendOverview(accountId);
        Assert.Equal(store.Friends(accountId), overview.Friends);
        Assert.Equal(store.FriendRequests(accountId), overview.Requests);
        // BlockedAccounts stamps each response at read time. Compare all other fields in order.
        Assert.Equal(store.BlockedAccounts(accountId).Select(row => row with { CreatedAt = default }),
            overview.Blocked.Select(row => row with { CreatedAt = default }));
    }

    [Fact]
    public async Task OverviewHttpDoesNotQueueBehindAnotherPlayersDeckCommit()
    {
        using var f = new RankedIdentityFixture();
        var writer = f.CreateAccount("deckowner");
        var viewer = f.Store.Register("overview", "Password123!");
        Assert.True(viewer.Success);
        Assert.True(f.Store.SendFriendRequest(writer.Id, viewer.Account!.Id).Success);
        Assert.True(f.Store.ResolveFriendRequest(viewer.Account.Id, writer.Id, true).Success);
        await using var recorder = new MatchRecorder(Path.Combine(Path.GetDirectoryName(f.Path)!, "overview.db"));
        await recorder.InitializeAsync();
        var manager = new L12RoomManager(f.Catalog, recorder, f.Store);
        await using var server = new L12WebSocketServer(manager, recorder, f.Store, f.Catalog);
        await server.StartAsync(0);
        using var http = new HttpClient
        {
            BaseAddress = new UriBuilder(Assert.Single(server.Addresses)) { Host = "127.0.0.1" }.Uri,
        };
        const string path = "/api/friends/overview";
        using var anonymous = await http.GetAsync(path);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, anonymous.StatusCode);
        http.DefaultRequestHeaders.Authorization = new("Bearer", viewer.Token!);
        var expected = await http.GetStringAsync(path);
        using (var json = System.Text.Json.JsonDocument.Parse(expected))
            Assert.Equal(writer.Id, Assert.Single(json.RootElement.GetProperty("friends").EnumerateArray())
                .GetProperty("accountId").GetString());

        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage != "before-commit") return;
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(8))) throw new TimeoutException("deck commit barrier");
        };
        var write = Task.Factory.StartNew(() => f.Store.CreateDeck(writer.Id, new L12PresetDeckDefinition
        {
            Name = "isolated", MasterId = "M1", CardIds = ["C1"], MoraleIds = ["R1"],
        }), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(3)));
            Assert.Equal(expected, await http.GetStringAsync(path).WaitAsync(TimeSpan.FromSeconds(2)));
            Assert.False(write.IsCompleted);
        }
        finally
        {
            release.Set();
            f.Store.StorageFailureInjector = null;
            Assert.True((await write).Success);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PresenceUsesTheCommittedGenerationWhileFriendRemovalIsStaged(bool fail)
    {
        using var f = new RankedIdentityFixture();
        var viewer = f.CreateAccount("presowner");
        var friend = f.CreateAccount("prestarget");
        Assert.True(f.Store.SendFriendRequest(viewer.Id, friend.Id).Success);
        Assert.True(f.Store.ResolveFriendRequest(friend.Id, viewer.Id, true).Success);
        var pending = f.CreateAccount("prespending");
        Assert.True(f.Store.SendFriendRequest(pending.Id, viewer.Id).Success);
        var priorFriends = f.Store.Friends(viewer.Id);
        var priorRequests = f.Store.FriendRequests(viewer.Id);
        var priorBlocked = f.Store.BlockedAccounts(viewer.Id);
        bool? ownerSawRemoval = null;
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage != "before-commit") return;
            ownerSawRemoval = f.Store.FriendOverview(viewer.Id).Friends.Count == 0;
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(8))) throw new TimeoutException("synthetic presence barrier");
            if (fail) throw new IOException("synthetic rejected friendship removal");
        };
        var writer = Task.Factory.StartNew(() => f.Store.RemoveFriend(viewer.Id, friend.Id),
            CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        try
        {
            Assert.True(entered.Wait(TimeSpan.FromSeconds(3)));
            var view = await Task.Run(() => f.Store.ReadCommittedPresencePlatformView(viewer.Id))
                .WaitAsync(TimeSpan.FromSeconds(1));
            Assert.True(view.AcceptedFriendIds.Contains(friend.Id));
            Assert.True(ownerSawRemoval);
            var overview = await Task.Run(() => f.Store.FriendOverview(viewer.Id))
                .WaitAsync(TimeSpan.FromSeconds(1));
            Assert.Equal(priorFriends, overview.Friends);
            Assert.Equal(priorRequests, overview.Requests);
            Assert.Equal(priorBlocked, overview.Blocked);
        }
        finally
        {
            release.Set();
            if (fail) await Assert.ThrowsAsync<L12PlatformStorageUnavailableException>(async () => await writer);
            else Assert.True(await writer);
            f.Store.StorageFailureInjector = null;
        }
        Assert.Equal(fail, f.Store.ReadCommittedPresencePlatformView(viewer.Id).AcceptedFriendIds.Contains(friend.Id));
        AssertOverviewMatches(f.Store, viewer.Id);
        Assert.Equal(fail, f.Store.FriendOverview(viewer.Id).Friends.Any(row => row.AccountId == friend.Id));
    }
}
