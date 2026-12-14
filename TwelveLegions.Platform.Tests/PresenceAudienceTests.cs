using TwelveLegions.Server;
using Xunit;
using Member = TwelveLegions.Server.L12RoomManager.OnlineParticipant;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PresenceAudienceTests
{
    [Fact]
    public void RoomChangesOnlyProjectAffectedFriendsAndSelfButMembershipAndPolicyFallBack()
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
        Assert.Null(baseline.ChangedViewers(store, generation, default, next));
        next.Add("another", online[a]);
        Assert.Null(baseline.ChangedViewers(store, generation, default, next));
        next = new(online);
        next[b] = next[b] with { SessionId = Guid.NewGuid() };
        Assert.Null(baseline.ChangedViewers(store, generation, default, next));
        Assert.True(store.RemoveFriend(a, b));
        Assert.Null(baseline.ChangedViewers(store, generation, default, online));
        Assert.Null(baseline.ChangedViewers(store, store.PresenceGeneration(), default, online));
    }
}
