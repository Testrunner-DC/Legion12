using TwelveLegions.Server;
using Xunit;
using Member = TwelveLegions.Server.L12RoomManager.OnlineParticipant;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PresenceAudienceTests
{
    [Fact]
    public void DistantFriendDecisionsDoNotRefreshUnchangedMiddlePair()
    {
        using var fixture = new RankedIdentityFixture();
        var store = fixture.Store;
        var ids = Enumerable.Range(0, 6).Select(i => fixture.CreateAccount($"gapuser{i}").Id).ToArray();
        for (int i = 0; i < 6; i += 2)
            Assert.True(store.SendFriendRequest(ids[i], ids[i + 1]).Success);
        var prior = store.PresenceGeneration()!;
        Assert.True(store.ResolveFriendRequest(ids[1], ids[0], true).Success);
        Assert.True(store.ResolveFriendRequest(ids[5], ids[4], true).Success);
        var changed = store.PresenceViewersForChanges(prior, store.PresenceGeneration(), [])!;
        Assert.Equal(new[] { ids[0], ids[1], ids[4], ids[5] }.Order(), changed.Order());
        Assert.True(store.ReadCommittedChatPair(ids[1], ids[0]).AcceptedAndUnblocked);
        Assert.False(store.ReadCommittedChatPair(ids[3], ids[2]).AcceptedAndUnblocked);
        Assert.True(store.ReadCommittedChatPair(ids[5], ids[4]).AcceptedAndUnblocked);
    }

    [Fact]
    public void ActivityAndKnownMembershipChangesTargetFriendsAndSelfButUnknownIdentitiesAndPolicyFallBack()
    {
        using var fixture = new RankedIdentityFixture();
        var store = fixture.Store;
        var a = fixture.CreateAccount("audiencea").Id;
        var b = fixture.CreateAccount("audienceb").Id;
        var c = fixture.CreateAccount("audiencec").Id;
        Assert.True(store.SendFriendRequest(a, b).Success);
        Assert.True(store.ResolveFriendRequest(b, a, true).Success);
        var online = new[] { a, b, c }.ToDictionary(id => id,
            _ => new Member(null, false, false, false, null, Guid.NewGuid()));
        var generation = store.PresenceGeneration()!;
        var baseline = new L12WebSocketServer.PresenceAudience(new(generation), default, online);
        Assert.Empty(baseline.ChangedViewers(store, generation, default, online)!);
        // A successful login changes the committed session index but not the public graph.
        var loggedIn = store.Login("audiencec", "Password123!");
        Assert.True(loggedIn.Success);
        Assert.Equal(c, store.AuthenticateTokenSession(loggedIn.Token!)!.Account.Id);
        Assert.Same(generation, store.PresenceGeneration());
        Assert.Empty(baseline.ChangedViewers(store, store.PresenceGeneration(), default, online)!);
        var next = new Dictionary<string, Member>(online);
        next[b] = next[b] with { RoomCode = "TEST01", InRoom = true };
        var affected = baseline.ChangedViewers(store, generation, default, next)!;
        Assert.Equal(2, affected.Count);
        Assert.Contains(a, affected);
        Assert.Contains(b, affected);
        Assert.DoesNotContain(c, affected);
        var inRoom = new L12WebSocketServer.PresenceAudience(new(generation), default, next);
        var started = new Dictionary<string, Member>(next);
        started[b] = next[b] with { Playing = true, Spectating = "friends" };
        Assert.Contains(a, inRoom.ChangedViewers(store, generation, default, started)!);
        Assert.Null(baseline.ChangedViewers(store, generation, new(true, "maintenance"), online));
        next.Remove(a);
        var departure = baseline.ChangedViewers(store, generation, default, next)!;
        Assert.Equal(2, departure.Count);
        Assert.Contains(b, departure);
        Assert.DoesNotContain(c, departure);
        var fewer = new L12WebSocketServer.PresenceAudience(new(generation), default, next);
        var arrival = fewer.ChangedViewers(store, generation, default, online)!;
        Assert.Contains(b, arrival);
        Assert.DoesNotContain(c, arrival);
        next.Add("another", online[a]);
        Assert.Null(baseline.ChangedViewers(store, generation, default, next));
        next = new(online);
        next[b] = next[b] with { SessionId = Guid.NewGuid() };
        var reconnect = baseline.ChangedViewers(store, generation, default, next)!;
        Assert.Contains(a, reconnect);
        Assert.Contains(b, reconnect);
        Assert.DoesNotContain(c, reconnect);
        Assert.True(store.RemoveFriend(a, b));
        Assert.Null(baseline.ChangedViewers(store, generation, default, online));
        var removed = baseline.ChangedViewers(store, store.PresenceGeneration(), default, online)!;
        Assert.Equal(2, removed.Count);
        Assert.Contains(a, removed);
        Assert.Contains(b, removed);
        Assert.DoesNotContain(c, removed);
        Assert.True(store.SendFriendRequest(b, c).Success);
        Assert.True(store.ResolveFriendRequest(c, b, true).Success);
        Assert.Equal(3, baseline.ChangedViewers(store, store.PresenceGeneration(), default, online)!.Count);
        fixture.CreateAccount("audienced");
        Assert.Null(baseline.ChangedViewers(store, store.PresenceGeneration(), default, online));
        GC.KeepAlive(generation);
    }
}
