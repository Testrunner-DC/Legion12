using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentRankingExplanationTests(ITestOutputHelper output)
{
    private static readonly L12AdminAuditContext Audit = new("ranking-detail", "tournaments.manage");

    internal static L12TournamentView Start(L12PlatformStore store, L12AccountView host, L12AccountView[] players,
        int rounds, bool cut = false)
    {
        var t = store.CreateTournament(host, new("排名明细", cut ? "swiss-cut" : "swiss", "public", players.Length,
            DateTimeOffset.UtcNow.AddHours(1), "现行规则", "", "after", "none", "", 50, 5, SwissRounds: rounds,
            CutSize: cut ? 2 : null), Audit, true);
        foreach (var p in players)
        {
            t = store.RegisterTournament(p, t.Id, new(), t.Version, Audit, true);
            var deck = store.Decks(p.Id).First();
            t = store.PreCheckInTournament(p, t.Id, new(deck.Name, "", deck.Id), t.Version, Audit, true);
        }
        return store.StartTournament(host, t.Id, t.Version, Audit, true);
    }

    internal static L12TournamentView PlayRound(L12PlatformStore store, L12AccountView host, L12AccountView[] players,
        L12TournamentView t, int round, string winners)
    {
        if (round > 1) t = store.CreateNextRound(host, t.Id, t.Version, Audit, true);
        foreach (var p in players)
            t = store.CheckInTournament(p, t.Id, round, new(null, true), t.Version, Audit, true);
        t = store.StartTournamentRound(host, t.Id, round, t.Version, Audit, true);
        bool Wins(string id) => winners.Contains((char)('A' + Array.FindIndex(players, p => p.Id == id)));
        foreach (var m in t.Rounds.Last().Matches)
        {
            Assert.NotEqual(Wins(m.PlayerAAccountId), Wins(m.PlayerBAccountId!));
            t = store.RecordTournamentGameResult(t.Id, m.Id, Guid.NewGuid().ToString("N"), Wins(m.PlayerAAccountId) ? 0 : 1);
        }
        return t;
    }

    [Fact]
    public void TwoPlayerGroupUsesActualHeadToHeadAndCutRemainsUnchanged()
    {
        using var f = new ReputationProductionFixture();
        var t = Start(f.Store, f.Host, f.Players, 3, true);
        Assert.Null(f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 2));
        t = PlayRound(f.Store, f.Host, f.Players, t, 1, "AC");
        var pending = f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 2)!;
        Assert.False(pending.FinalSwiss);
        Assert.True(pending.OfficialRates);
        Assert.Equal("draw-order", pending.Trial.Basis);
        Assert.Equal("none", pending.Trial.Direct);
        Assert.Equal(1, pending.Trial.HigherRank);
        t = PlayRound(f.Store, f.Host, f.Players, t, 2, "AB");
        t = PlayRound(f.Store, f.Host, f.Players, t, 3, "BD");
        var detail = f.Store.TournamentRankingExplanation(null, t.Code, 3, 1, 2)!;
        Assert.Equal("direct", detail.OfficialBasis);
        Assert.Equal("direct", detail.Trial.Basis);
        Assert.Equal("decided", detail.Trial.Direct);
        Assert.Equal(2, detail.Trial.GroupSize);
        Assert.Equal(1, detail.Trial.HigherRank);
        Assert.Equal(f.Players[0].Username, detail.First.Name);
        Assert.Equal(f.Players[1].Username, detail.Second.Name);
        Assert.Equal("wins", f.Store.TournamentRankingExplanation(null, t.Code, 3, 1, 3)!.Trial.Basis);
        t = f.Store.CreateNextRound(f.Host, t.Id, t.Version, Audit, true);
        var final = t.Rounds.Last();
        Assert.Equal("elimination", final.Stage);
        Assert.Equal(t.FinalSwissStandings.Take(2).Select(p => p.AccountId).Order(),
            new[] { final.Matches.Single().PlayerAAccountId, final.Matches.Single().PlayerBAccountId }.Order());
        Assert.Null(f.Store.TournamentRankingExplanation(null, t.Code, final.Number, 1, 2));
        Assert.Equal(detail, f.Store.TournamentRankingExplanation(null, t.Code, 3, 1, 2));
    }

    [Fact]
    public void DrawOrderIsStableAcrossRestartAndReadsDoNotWriteOrDiscloseSeed()
    {
        using var f = new ReputationProductionFixture();
        var t = Start(f.Store, f.Host, f.Players, 1);
        t = PlayRound(f.Store, f.Host, f.Players, t, 1, "AC");
        var version = f.Store.Version;
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var view = f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 2)!;
        Assert.Equal("draw-order", view.OfficialBasis);
        Assert.Equal("draw-order", view.Trial.Basis);
        Assert.Equal("none", view.Trial.Direct);
        Assert.Contains(view.Trial.HigherRank!.Value, new[] { 1, 2 });
        for (int i = 0; i < 50; ++i)
            Assert.Equal(view, f.Store.TournamentRankingExplanation(f.Host, t.Code, 1, 1, 2));
        var io = scope.Complete();
        Assert.Equal(0, io.SelectStatements + io.SqlitePageWrites + io.MirrorBytes);
        Assert.Equal(version, f.Store.Version);
        Assert.Equal(view, f.Restart().TournamentRankingExplanation(null, t.Code, 1, 1, 2));
        Assert.DoesNotContain("SwissTie", JsonSerializer.Serialize(view));
        output.WriteLine("T08 reads=51 selects=0 writes=0 mirror=0 restart=true");
    }

    [Fact]
    public void PreGameAwardDoesNotInventAnOpponentOrDirectWin()
    {
        using var f = new ReputationProductionFixture();
        var t = Start(f.Store, f.Host, f.Players, 1);
        foreach (var m in t.Rounds[0].Matches)
            t = f.Store.ApplyTournamentRuling(f.Host, t.Id, m.Id,
                new("result", null, "player-a", "赛务裁决"), t.Version, Audit, true);
        var detail = f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 2)!;
        Assert.Equal("draw-order", detail.Trial.Basis);
        Assert.Equal("1/3", detail.Trial.First!.OpponentRate);
        Assert.Equal(1, detail.Trial.HigherRank);
        Assert.Null(f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 1));
        Assert.Null(f.Store.TournamentRankingExplanation(null, t.Code, 1, 1, 5));
    }

    [Fact]
    public async Task HttpProjectionFollowsCurrentVisibilityAndDoesNotReturnOtherIdentifiers()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var store = f.Store;
        var host = store.Accounts().Single(x => x.Username == "wbplayer");
        var registrations = Enumerable.Range(1, 4).Select(i => store.Register("ranke" + i, "password-123")).ToArray();
        var players = registrations.Select(r => r.Account!).ToArray();
        var t = Start(store, host, players, 1);
        t = PlayRound(store, host, players, t, 1, "AC");
        var path = $"/tournaments/code/{t.Code}/rank-comparison?round=1&first=1&second=2";
        async Task<string> Get(string? token, HttpStatusCode expected)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, (token is null ? "/api/public" : "/api") + path);
            if (token is not null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var response = await f.Client.SendAsync(req);
            Assert.Equal(expected, response.StatusCode);
            Assert.True(response.Headers.CacheControl?.NoStore);
            var bytes = await response.Content.ReadAsByteArrayAsync();
            var body = System.Text.Encoding.UTF8.GetString(bytes);
            foreach (var p in players) Assert.DoesNotContain(p.Id, body);
            Assert.DoesNotContain(t.Id, body);
            Assert.DoesNotContain("swissTie", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("deck", body, StringComparison.OrdinalIgnoreCase);
            if (expected == HttpStatusCode.OK)
            {
                Assert.Contains("draw-order", body);
                output.WriteLine($"T08 http={bytes.Length} private={token is not null}");
            }
            else foreach (var p in players) Assert.DoesNotContain(p.Username, body);
            return body;
        }
        string open = await Get(null, HttpStatusCode.OK);
        Assert.Equal(open, await Get(registrations[0].Token, HttpStatusCode.OK));
        t = store.SetTournamentVisibility(host, t.Id, new("public", "staff"), t.Version, Audit, true);
        await Get(null, HttpStatusCode.NotFound);
        await Get(registrations[0].Token, HttpStatusCode.NotFound);
        Assert.Equal(open, await Get(f.PlayerToken, HttpStatusCode.OK));
        t = store.SetTournamentVisibility(host, t.Id, new("code", "public"), t.Version, Audit, true);
        await Get(null, HttpStatusCode.NotFound);
        Assert.Equal(open, await Get(registrations[1].Token, HttpStatusCode.OK));
    }
}
