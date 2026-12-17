using System.Net;
using System.Net.Http.Json;
using TwelveLegions.Server;
using System.Text.Json;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AdminAccountQueryTests
{
    [Theory]
    [InlineData("page=not-an-integer")]
    [InlineData("pageSize=not-an-integer")]
    [InlineData("deleted=invalid")]
    [InlineData("search=too-long")]
    [InlineData("role=super")]
    [InlineData("permission=not-a-permission")]
    [InlineData("qualification=invalid")]
    [InlineData("status=unknown")]
    [InlineData("source=unrecognized")]
    public async Task RealQueryRejectsMalformedParametersWithoutEchoingSearch(string query)
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        if (query == "search=too-long") query = "search=" + new string('x', 201);
        using var request = f.Request(f.AdminToken);
        request.RequestUri = new Uri("/api/admin/accounts/query?" + query, UriKind.Relative);
        using var response = await f.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(new string('x', 201), await response.Content.ReadAsStringAsync());
        Assert.Equal(0, f.StorageCalls);
    }

    [Fact]
    public async Task CancelledQueryDoesNotChangeCoreOrMirror()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var mirror = File.ReadAllBytes(f.MirrorPath);
        var version = f.Store.Version;
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => f.Store.QueryAccounts(cancellationToken: cancellation.Token));
        Assert.Equal(version, f.Store.Version);
        Assert.Equal(mirror, File.ReadAllBytes(f.MirrorPath));
    }

    [Fact]
    public async Task RealQueryUsesBoundedStablePagesSearchAndClampsWhileLegacyStaysComplete()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        for (var i = 0; i < 17; i++) Assert.True(f.Store.Register($"pageuser{i:D2}", "Password123!").Success);
        var all = f.Store.Accounts().Where(a => !a.Deleted).OrderBy(a => a.CreatedAt).ThenBy(a => a.Id).Select(a => a.Id).ToArray();
        var found = new List<string>();
        for (var page = 1; page <= (int)Math.Ceiling(all.Length / 10d); page++)
        {
            using var result = await Get(f, $"/api/admin/accounts/query?page={page}&pageSize=10");
            var root = result.RootElement;
            Assert.Equal(page, root.GetProperty("page").GetInt32());
            Assert.Equal(all.Length, root.GetProperty("total").GetInt32());
            var items = root.GetProperty("items"); Assert.InRange(items.GetArrayLength(), 1, 10);
            found.AddRange(items.EnumerateArray().Select(a => a.GetProperty("id").GetString()!));
        }
        Assert.Equal(all, found);
        using var searched = await Get(f, "/api/admin/accounts/query?page=2147483647&pageSize=10&search=PAGEUSER");
        Assert.Equal(17, searched.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, searched.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(7, searched.RootElement.GetProperty("items").GetArrayLength());
        using var cap = await Get(f, "/api/admin/accounts/query?page=-1&pageSize=2147483647");
        Assert.Equal(1, cap.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(100, cap.RootElement.GetProperty("pageSize").GetInt32());
        using var empty = await Get(f, "/api/admin/accounts/query?search=not-found-synthetic");
        Assert.Equal(0, empty.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(0, empty.RootElement.GetProperty("items").GetArrayLength());
        using var legacy = await Get(f, "/api/admin/accounts");
        Assert.Equal(all.Length, legacy.RootElement.GetArrayLength());
        Assert.Equal(0, f.StorageCalls);
    }

    [Fact]
    public async Task RealDeletedPageIsSeparateAndReturnsGlobalCounts()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var created = f.Store.Register("pagegone", "Password123!"); Assert.True(created.Success);
        f.Store.DeleteAccountPersonalData(f.Store.AuthenticateTokenSession(f.AdminToken)!.Account, created.Account!.Id,
            "synthetic query deletion", new TwelveLegions.Server.L12AdminAuditContext("synthetic-query-delete", "admin.accounts.status.write"), true);
        using var active = await Get(f, "/api/admin/accounts/query");
        Assert.Equal(1, active.RootElement.GetProperty("deletedCount").GetInt32());
        Assert.DoesNotContain(active.RootElement.GetProperty("items").EnumerateArray(), item => item.GetProperty("deleted").GetBoolean());
        using var deleted = await Get(f, "/api/admin/accounts/query?deleted=true");
        Assert.Equal(1, deleted.RootElement.GetProperty("total").GetInt32());
        Assert.True(deleted.RootElement.GetProperty("items")[0].GetProperty("deleted").GetBoolean());
        Assert.Equal(active.RootElement.GetProperty("activeCount").GetInt32(), deleted.RootElement.GetProperty("activeCount").GetInt32());
    }

    [Theory]
    [InlineData("anonymous", 401)]
    [InlineData("player", 403)]
    [InlineData("revoked", 401)]
    public async Task RealQueryRetainsAuthenticationAndPermission(string identity, int status)
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        using var request = f.Request(identity switch { "player" => f.PlayerToken, "revoked" => f.RevokedToken, _ => null });
        request.RequestUri = new Uri("/api/admin/accounts/query", UriKind.Relative);
        using var response = await f.Client.SendAsync(request);
        Assert.Equal(status, (int)response.StatusCode);
    }

    [Fact]
    public async Task DirectorGrantIsIndependentVersionedAuditedAndSurvivesReload()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var player = f.Store.AuthenticateTokenSession(f.PlayerToken)!.Account;
        var admin = f.Store.AuthenticateTokenSession(f.AdminToken)!.Account;
        Task<JsonElement> Post(object body, int expected, string? token = null, string? target = null) =>
            ChangeDirector(f, target ?? player.Id, body, expected, token ?? f.AdminToken);
        var payload = new {granted = true, expectedPermissionVersion = player.PermissionVersion, reason = "本周直播"};
        await Post(payload, 403, f.PlayerToken);
        await Post(payload, 401, f.RevokedToken);
        await Post(payload, 403, target: admin.Id);
        await Post(payload, 404, target: "missing-account");
        await Post(new {granted = true, reason = "缺少版本"}, 400);
        await Post(new {payload.expectedPermissionVersion, payload.reason}, 400);
        await Post(new {granted = true, payload.expectedPermissionVersion, reason = "  "}, 400);
        Assert.False(f.Store.Account(player.Id)!.DirectorGranted);
        var result = await Post(payload, 200);
        Assert.True(result.GetProperty("directorGranted").GetBoolean());
        var version = result.GetProperty("permissionVersion").GetInt32();
        Assert.Equal(player.PermissionVersion + 1, version);
        await Post(payload, 409);
        await Post(new {granted = false, payload.expectedPermissionVersion, reason = "旧版本"}, 409);
        var current = f.Store.Account(player.Id)!;
        Assert.Equal(player.Role,current.Role);
        Assert.Equal(player.Permissions,current.Permissions);
        Assert.Equal(player.TournamentEligibilityStatus,current.TournamentEligibilityStatus);
        Assert.True(f.Store.CanDirectPublicGame(player.Id, "casual"));
        var grant = Assert.Single(f.Store.AdminAudit("account"), x => x.Action=="director-grant" && x.Target==player.Id);
        Assert.Equal("本周直播", grant.Comment);
        Assert.Equal(admin.Id,grant.ActorId);
        Assert.Equal("admin.accounts.roles.write",grant.Permission);
        Assert.Equal(player.PermissionVersion,grant.ExpectedVersion);
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        L12PlatformStore Reopen() => new(f.MirrorPath,catalog.PresetDecks,officialCards:catalog.Cards,
            officialAlternateArts:catalog.OfficialAlternateArts);
        Assert.True(Reopen().CanDirectPublicGame(player.Id,"ranked"));
        await Post(new {granted=false,expectedPermissionVersion=version,reason="结束直播"},200);
        Assert.False(Reopen().Account(player.Id)!.DirectorGranted);
        Assert.False(f.Store.CanDirectPublicGame(player.Id,"ranked"));
        Assert.Single(f.Store.AdminAudit("account"), x => x.Action=="director-revoke" && x.Target==player.Id);
        using var audit = await Get(f, "/api/admin/audit?paged=true&category=account&targetAccountId=" + player.Id);
        var actions = audit.RootElement.GetProperty("items").EnumerateArray().ToArray();
        Assert.Single(actions, x => x.GetProperty("action").GetString()=="director-grant" &&
            x.GetProperty("reason").GetString()=="本周直播");
        Assert.Single(actions, x => x.GetProperty("action").GetString()=="director-revoke" &&
            x.GetProperty("reason").GetString()=="结束直播");
        using var other = await Get(f, "/api/admin/audit?paged=true&category=account&targetAccountId=" + admin.Id);
        Assert.DoesNotContain(other.RootElement.GetProperty("items").EnumerateArray(),
            x => x.GetProperty("action").GetString() is "director-grant" or "director-revoke");
    }

    [Fact]
    public async Task DirectorFiltersRunBeforePagingAndPreserveRoleAndEligibilitySeparation()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var admin = f.Store.AuthenticateTokenSession(f.AdminToken)!.Account;
        var a = f.Store.Register("viewfinder1","password-123").Account!;
        var b = f.Store.Register("viewfinder2","password-123").Account!;
        var c = f.Store.Register("viewfinder3","password-123").Account!;
        var d = f.Store.Register("viewfinder4","password-123").Account!;
        foreach (var target in new[] {a,b})
            f.Store.GrantTournamentEligibility(admin,target.Id,new("办赛"),null,new("test"));
        foreach (var target in new[] {b,c})
            f.Store.SetDirectorGrant(admin,target.Id,new(true,"直播", f.Store.Account(target.Id)!.PermissionVersion),new("test"));
        f.Store.SetAccountDisabled(admin,c.Id,true,"测试停用",new("test"),true);
        async Task<JsonElement> Query(string query)
        {
            using var result = await Get(f, "/api/admin/accounts/query?"+query);
            return result.RootElement.Clone();
        }
        string[] Names(JsonElement result) => result.GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("username").GetString()!).ToArray();
        var page = await Query("qualification=director&pageSize=1&page=2&role=player&search=VIEWfinder");
        Assert.Equal(2, page.GetProperty("total").GetInt32());
        Assert.Single(Names(page));
        Assert.Contains("admin.accounts.roles.write",page.GetProperty("permissionKeys").EnumerateArray().Select(x=>x.GetString()));
        Assert.Equal(new[]{a.Username}, Names(await Query("qualification=organizer&search=viewfinder")));
        Assert.Equal(new[]{b.Username}, Names(await Query("qualification=tournament&source=granted")));
        Assert.Equal(new[]{c.Username}, Names(await Query("qualification=director&status=disabled")));
        Assert.Equal(new[]{admin.Username}, Names(await Query("source=admin&permission=admin.accounts.roles.write")));
        Assert.Empty(Names(await Query("role=player&permission=admin.accounts.roles.write")));
        Assert.Equal(2,Names(await Query("qualification=director&status=active")).Length);
        Assert.DoesNotContain(d.Username,Names(await Query("source=organizer")));
        var disabled = f.Store.Account(c.Id)!;
        var revoked = f.Store.SetDirectorGrant(admin,c.Id,new(false,"撤销",disabled.PermissionVersion),new("test"));
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Store.SetDirectorGrant(admin,c.Id,
            new(true,"已停用",revoked.PermissionVersion),new("test")));
    }

    [Fact]
    public async Task DirectorRejectedCommitDoesNotPublishOrRetainGrant()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var player = f.Store.AuthenticateTokenSession(f.PlayerToken)!.Account;
        var admin = f.Store.AuthenticateTokenSession(f.AdminToken)!.Account;
        f.Store.StorageFailureInjector = stage =>
        {
            if (stage=="before-commit") throw new IOException("simulated rejection");
        };
        try
        {
            Assert.Throws<L12PlatformStorageUnavailableException>(() => f.Store.SetDirectorGrant(admin,player.Id,
                new(true,"试播",player.PermissionVersion),new("test")));
        }
        finally { f.Store.StorageFailureInjector = null; }
        Assert.False(f.Store.CanDirectPublicGame(player.Id,"ranked"));
        Assert.False(f.Store.Account(player.Id)!.DirectorGranted);
        Assert.Equal(player.PermissionVersion, f.Store.Account(player.Id)!.PermissionVersion);
        Assert.DoesNotContain(f.Store.AdminAudit("account"), x => x.Action=="director-grant");
    }

    private static async Task<JsonElement> ChangeDirector(AdminWorkbenchTimingTests.Fixture f, string accountId,
        object payload, int expected, string token)
    {
        using var request = f.Request(token);
        request.Method = HttpMethod.Post;
        request.RequestUri = new Uri($"/api/admin/accounts/{accountId}/director", UriKind.Relative);
        request.Content = JsonContent.Create(payload);
        using var result = await f.Client.SendAsync(request);
        Assert.Equal(expected,(int)result.StatusCode);
        return expected == 200 ? await result.Content.ReadFromJsonAsync<JsonElement>() : default;
    }

    private static async Task<JsonDocument> Get(AdminWorkbenchTimingTests.Fixture f, string path)
    {
        using var request = f.Request(f.AdminToken); request.RequestUri = new Uri(path, UriKind.Relative);
        using var response = await f.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }
}
