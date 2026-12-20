using System.Collections;
using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class CommittedAccountIndexReuseTests
{
    private static object Read(object target, string key)
        => target.GetType().GetProperty(key)!.GetValue(target)!;

    private static object Entry(object index, string id)
        => index.GetType().GetProperty("Item")!.GetValue(index, [id])!;

    private static object Snapshot(L12PlatformStore store)
        => RankedIdentityTestState.CommittedProjection(store);

    private static object Ranked(object state) => Read(Read(state, "RankedIdentity"), "Accounts");
    private static object Modes(object state) => Read(Read(state, "GameplayReads"), "ResponseModes");
    private static object Tournament(object state) => Read(Read(state, "CommittedTournaments"), "Accounts");

    private static IList Accounts(L12PlatformStore store)
        => (IList)Read(typeof(L12PlatformStore).GetProperty("_data",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(store)!, "Accounts");

    private static void Change(L12PlatformStore store, string id, string key, object value)
        => store.ExecuteAdminTransaction(() =>
        {
            var row = Accounts(store).Cast<object>().Single(x => (string)Read(x, "Id") == id);
            row.GetType().GetProperty(key)!.SetValue(row, value);
            RankedIdentityTestState.RequestSave(store);
            return true;
        });

    [Fact]
    public void UnrelatedCommitSharesBindingsButDirectorAndExactTimeChangesReplaceThem()
    {
        using var f = new RankedIdentityFixture();
        var store = f.Store;
        var user = f.CreateAccount("indexshare");
        var login = store.Login(user.Username, "Password123!");
        var token = login.Token!;
        var before = Snapshot(store);
        store.ApplyResponsePreference(user.Id, L12GameEngine.ValidOnlyResponseMode, "index-share");
        var shared = Snapshot(store);
        Assert.NotSame(before, shared);
        foreach (var key in new[] { "Authentication", "ActiveAccounts", "Sessions" })
            Assert.Same(Read(before, key), Read(shared, key));
        Assert.False(store.AuthenticateTokenSession(token)!.Account.DirectorGranted);
        Change(store, user.Id, "DirectorGranted", true);
        var granted = Snapshot(store);
        Assert.NotSame(Read(shared, "Authentication"), Read(granted, "Authentication"));
        Assert.True(store.AuthenticateTokenSession(token)!.Account.DirectorGranted);
        var original = store.AuthenticateTokenSession(token)!.Account.CreatedAt;
        var changed = original.ToOffset(original.Offset == TimeSpan.Zero ? TimeSpan.FromHours(1) : TimeSpan.Zero);
        Change(store, user.Id, "CreatedAt", changed);
        Assert.NotSame(Read(granted, "ActiveAccounts"), Read(Snapshot(store), "ActiveAccounts"));
        Assert.True(changed.EqualsExact(store.AuthenticateTokenSession(token)!.Account.CreatedAt));
        Change(store, user.Id, "DirectorGranted", false);
        Assert.False(store.AuthenticateTokenSession(token)!.Account.DirectorGranted);
    }

    [Fact]
    public void EqualSizeSessionSetRejectsDuplicateBindingAndAnyDifferentExpiry()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("indextoken");
        var store = f.Store;
        Assert.True(store.Login(user.Username, "Password123!").Success);
        Assert.True(store.Login(user.Username, "Password123!").Success);
        var prior = Snapshot(store);
        var data = typeof(L12PlatformStore).GetProperty("_data",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(store)!;
        var rows = (IList)Read(data, "Sessions");
        var live = rows.Cast<object>().Where(x => (string)Read(x, "AccountId") == user.Id
            && Read(x, "RevokedAt") is null).ToArray();
        Assert.True(live.Length >= 2);
        var check = typeof(L12PlatformStore).GetMethod("SameAuthenticationInputs",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        bool Same() => (bool)check.Invoke(null, [data, prior, DateTimeOffset.UtcNow])!;
        var second = rows.IndexOf(live[1]);
        var expiry = live[1].GetType().GetProperty("ExpiresAt")!;
        var original = (DateTimeOffset)expiry.GetValue(live[1])!;
        try
        {
            Assert.True(Same());
            rows[second] = live[0];
            Assert.False(Same());
            rows[second] = live[1];
            expiry.SetValue(live[1], original.AddTicks(1));
            Assert.False(Same());
            expiry.SetValue(live[1], DateTimeOffset.UtcNow.AddMinutes(-1));
            Assert.False(Same());
        }
        finally
        {
            rows[second] = live[1];
            expiry.SetValue(live[1], original);
        }
    }

    [Fact]
    public void SessionChangesShareOnlyProvenIndexesAndRevocationStillTakesEffect()
    {
        using var f = new RankedIdentityFixture();
        var user = f.CreateAccount("indexalpha");
        var before = Snapshot(f.Store);
        var login = f.Store.Login(user.Username, "Password123!");
        Assert.True(login.Success);
        var session = f.Store.AuthenticateTokenSession(login.Token!)!;
        var after = Snapshot(f.Store);
        Assert.NotSame(before, after);
        Assert.NotSame(Read(before, "Authentication"), Read(after, "Authentication"));
        Assert.Same(Ranked(before), Ranked(after));
        Assert.Same(Modes(before), Modes(after));
        Assert.Same(Tournament(before), Tournament(after));
        Assert.True(f.Store.RevokeOwnSession(session, session.SessionId).Found);
        Assert.Null(f.Store.AuthenticateTokenSession(login.Token!));
        Assert.Same(Ranked(after), Ranked(Snapshot(f.Store)));
    }

    [Fact]
    public void InPlaceEditsRebuildTheAffectedValuesAndDoNotChangeOlderViews()
    {
        using var f = new RankedIdentityFixture();
        var id = f.CreateAccount("indexbeta").Id;
        var before = Snapshot(f.Store);
        Change(f.Store, id, "ResponseMode", L12GameEngine.ValidOnlyResponseMode);
        var mode = Snapshot(f.Store);
        Assert.Same(Ranked(before), Ranked(mode));
        Assert.Same(Tournament(before), Tournament(mode));
        Assert.NotSame(Modes(before), Modes(mode));
        Assert.Equal(L12GameEngine.ValidOnlyResponseMode, Entry(Modes(mode), id));
        Assert.Equal(L12GameEngine.DefaultResponseMode, Entry(Modes(before), id));

        Change(f.Store, id, "Username", "测试官・方玩家");
        var renamed = Snapshot(f.Store);
        Assert.NotSame(Ranked(mode), Ranked(renamed));
        Assert.Equal("indexbeta", Read(Entry(Ranked(mode), id), "Username"));
        Assert.Equal("测试*・*玩家", Read(Entry(Ranked(renamed), id), "Username"));
        Assert.Equal(f.Store.Account(id)!.Username, Read(Entry(Ranked(renamed), id), "Username"));

        Change(f.Store, id, "Role", "admin");
        var elevated = Snapshot(f.Store);
        Assert.Same(Ranked(renamed), Ranked(elevated));
        Assert.NotSame(Tournament(renamed), Tournament(elevated));
        Assert.False((bool)Read(Entry(Tournament(renamed), id), "CanGloballyAccess"));
        Assert.True((bool)Read(Entry(Tournament(elevated), id), "CanGloballyAccess"));
        Change(f.Store, id, "Role", "player");
        Assert.False((bool)Read(Entry(Tournament(Snapshot(f.Store)), id), "CanGloballyAccess"));
    }

    [Theory]
    [InlineData("Disabled")]
    [InlineData("Deleted")]
    public void InactiveAccountsLoseAccessAndResponseMode(string field)
    {
        using var f = new RankedIdentityFixture();
        var id = f.CreateAccount("indexgamma").Id;
        var before = Snapshot(f.Store);
        Change(f.Store, id, field, true);
        var next = Snapshot(f.Store);
        Assert.True((bool)Read(Entry(Ranked(before), id), "Active"));
        Assert.False((bool)Read(Entry(Ranked(next), id), "Active"));
        Assert.False((bool)Read(Entry(Tournament(next), id), "Active"));
        Assert.False(((IReadOnlyDictionary<string, string>)Modes(next)).ContainsKey(id));
        Assert.DoesNotContain(id, (IEnumerable<string>)Read(Read(next, "RankedIdentity"), "ChampionEligibleAccountIds"));
        Assert.Contains(id, (IEnumerable<string>)Read(Read(next, "RankedIdentity"), "KnownInactiveAccountIds"));
    }

    [Fact]
    public void SameNameObjectNeverCarriesTheAdministratorExceptionAcrossRoles()
    {
        using var f = new RankedIdentityFixture();
        var admin = Accounts(f.Store).Cast<object>().Single(x => (string)Read(x, "Id") == f.Admin.Id);
        var role = admin.GetType().GetProperty("Role")!;
        var username = admin.GetType().GetProperty("Username")!;
        var oldName = username.GetValue(admin);
        var oldRole = role.GetValue(admin);
        var show = typeof(L12PlatformStore).GetMethod("PublicUsername", BindingFlags.NonPublic | BindingFlags.Static)!;
        try
        {
            username.SetValue(admin, "Admin");
            foreach (var value in new[] { "player", "admin", "player" })
            {
                role.SetValue(admin, value);
                Assert.Equal(value == "admin" ? "Admin" : "*****", show.Invoke(null, [admin]));
            }
        }
        finally { username.SetValue(admin, oldName); role.SetValue(admin, oldRole); }
    }

    [Fact]
    public void SameLengthDuplicateAndReorderedImportsCannotProveAnUnchangedKeySet()
    {
        using var f = new RankedIdentityFixture();
        f.CreateAccount("indexdelta");
        f.CreateAccount("indexecho");
        var prior = Snapshot(f.Store);
        var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.NonPublic | BindingFlags.Instance)!
            .GetValue(f.Store)!;
        var rows = Accounts(f.Store);
        var matches = typeof(L12PlatformStore).GetMethod("SameUniqueAccountOrder",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        bool Same() => (bool)matches.Invoke(null, [data, prior])!;
        var first = rows[0];
        var second = rows[1];
        try
        {
            Assert.True(Same());
            rows[0] = second;
            Assert.False(Same());
            rows[1] = first;
            Assert.False(Same());
        }
        finally { rows[0] = first; rows[1] = second; }
    }
}
