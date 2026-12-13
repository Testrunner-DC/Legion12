using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentJointApprovalTests(ITestOutputHelper output)
{
    private static readonly L12AdminAuditContext Audit = new("joint-approval", Reason: "本机联测");

    [Fact]
    public void ConsultationAppealAndRulingUseTheSameGateAsPairing()
    {
        using var f = new ReputationProductionFixture();
        var s = f.Store;
        var t = TournamentRankingExplanationTests.Start(s, f.Host, f.Players, 2);
        t = TournamentRankingExplanationTests.PlayRound(s, f.Host, f.Players, t, 1, "AC");
        var m = t.Rounds[0].Matches[0];
        var a = f.Players.Single(p => p.Id == m.PlayerAAccountId);
        t = s.CreateTournamentJudgeCase(a, t.Id, new(m.Id, "rules", "normal", "需要解释"), t.Version, Audit, true);
        var id = t.JudgeCases.Single().Id;
        Assert.Throws<L12TournamentVersionConflictException>(() => s.CreateNextRound(f.Host, t.Id, t.Version, Audit, false));
        Assert.Throws<L12TournamentVersionConflictException>(() => s.DropTournament(a, t.Id, t.Version, Audit, true));
        t = s.ResolveTournamentJudgeCase(f.Host, t.Id, new(id,"consultation","仅询问规则",null), t.Version, Audit, true);
        Assert.False(t.JudgeCases.Single().BlocksProgress);
        Assert.Equal(2, s.CreateNextRound(f.Host,t.Id,t.Version,Audit,false).Rounds.Count);
        t = s.ResolveTournamentJudgeCase(f.Host,t.Id,new(id,"closed","已解释",null),t.Version,Audit,true);
        t = s.AppealTournamentJudgeCase(a,t.Id,new(id,"复核赛果"),t.Version,Audit,true);
        Assert.Throws<L12TournamentVersionConflictException>(() => s.CreateNextRound(f.Host,t.Id,t.Version,Audit,true));
        Assert.Throws<L12TournamentScopeException>(() => s.ResolveTournamentJudgeCase(f.Host,t.Id,
            new(id,"closed","原裁判不能结案",null),t.Version,Audit,true));
        Assert.Throws<L12TournamentVersionConflictException>(() => s.ResolveTournamentJudgeCase(f.Admin,t.Id,
            new(id,"consultation","不能降级",null),t.Version,Audit,true));
        t = s.ResolveTournamentJudgeCase(f.Admin,t.Id,new(id,"closed","独立复核",null),t.Version,Audit,true);
        Assert.Equal(2, s.CreateNextRound(f.Host,t.Id,t.Version,Audit,true).Rounds.Count);
    }

    [Fact]
    public void ActualExitIsOncePerSeatAndLeavesTheLastScoreIntact()
    {
        using var f = new ReputationProductionFixture();
        var s = f.Store;
        var a = f.Players[0];
        var t = TournamentRankingExplanationTests.Start(s, f.Host, f.Players, 2);
        Assert.Throws<L12TournamentVersionConflictException>(() => s.DropTournament(a,t.Id,t.Version,Audit,true));
        t = TournamentRankingExplanationTests.PlayRound(s,f.Host,f.Players,t,1,"AC");
        var before = t.Version;
        var ranks = t.Rounds.Single().Standings.Select(x => x.AccountId).ToArray();
        Assert.Equal(10, s.Tournament(a,t.Id)!.Progress!.WithdrawalCost);
        t = s.DropTournament(a,t.Id,t.Version,Audit,true);
        Assert.Equal(90, f.Score(a));
        Assert.Equal(t.Version,s.DropTournament(a,t.Id,t.Version,Audit,true).Version);
        Assert.Throws<L12TournamentVersionConflictException>(() => s.CreateNextRound(f.Host,t.Id,before,Audit,true));
        var next = s.CreateNextRound(f.Host,t.Id,t.Version,Audit,true);
        Assert.Equal(ranks,next.Rounds[0].Standings.Select(x => x.AccountId));
        Assert.DoesNotContain(next.Rounds.Last().Matches, m => m.PlayerAAccountId == a.Id || m.PlayerBAccountId == a.Id);
        Assert.Equal(90, f.Score(a));
    }

    [Fact]
    public void AutomaticPairingWaitsOneMinuteAndThenPreservesThePreparationPeriod()
    {
        using var f = new ReputationProductionFixture();
        var s = f.Store;
        var t = Prepare(s, f.Admin, f.Players, 2, true);
        t = TournamentRankingExplanationTests.PlayRound(s,f.Admin,f.Players,t,1,"AC");
        var until = t.Rounds[0].StandingsCapturedAt!.Value.AddMinutes(1);
        Assert.Equal(until,s.Tournament(f.Players[0],t.Id)!.Progress!.WithdrawalUntil);
        Assert.Equal(0,s.AdvanceAutomaticTournaments(until.AddTicks(-1)).Changed);
        Assert.Throws<L12TournamentVersionConflictException>(() => s.CreateNextRound(f.Admin,t.Id,t.Version,Audit,true));
        var restarted = f.Restart();
        Assert.Equal(1,restarted.AdvanceAutomaticTournaments(until).Changed);
        t = restarted.Tournament(f.Admin,t.Id)!;
        Assert.Equal(2,t.Rounds.Count);
        Assert.Equal(until.AddMinutes(3),t.NextAutomaticActionAt);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            restarted.DropTournament(f.Players[0],t.Id,t.Version,Audit,true));
    }

    internal static L12TournamentView Prepare(L12PlatformStore s,L12AccountView host,L12AccountView[] players,
        int rounds,bool automated = false,int missing = 0)
    {
        var t = s.CreateTournament(host,new("本地赛事联测","swiss","public",players.Length,
            DateTimeOffset.UtcNow.AddHours(1),"现行规则","","after","none","",50,5,SwissRounds:rounds,
            OperationMode: automated ? "automated" : "managed"),Audit,true);
        foreach (var p in players)
        {
            t = s.RegisterTournament(p,t.Id,new(),t.Version,Audit,true);
            if (Array.IndexOf(players,p) >= players.Length - missing) continue;
            var deck = s.Decks(p.Id)[0];
            t = s.PreCheckInTournament(p,t.Id,new(deck.Name,"",deck.Id),t.Version,Audit,true);
        }
        return missing == 0 ? s.StartTournament(host,t.Id,t.Version,Audit,true) : TournamentSupplementTests.Open(s,host,t);
    }

    [Fact]
    public void RealSupplementAndUnknownsRemainDistinctInAggregate()
    {
        using var f = new ReputationProductionFixture();
        var s = f.Store;
        var players = f.Players.Concat(Enumerable.Range(4,5).Select(i => s.Register("jointplay"+i,"password-123").Account!)).ToArray();
        var t = Prepare(s,f.Host,players[..8],3,missing:1);
        t = TournamentSupplementTests.Join(s,players[8],t);
        t = s.StartTournament(f.Host,t.Id,t.Version,Audit,true);
        t = TournamentRankingExplanationTests.PlayRound(s,f.Host,players[..7].Append(players[8]).ToArray(),t,1,"ACEG");
        var before = s.Version;
        var watch = Stopwatch.StartNew();
        var report = s.TournamentParticipationAt(f.Admin,DateTimeOffset.UtcNow.AddDays(1),0);
        watch.Stop();
        output.WriteLine($"T15 elapsedMs={watch.Elapsed.TotalMilliseconds:F2} {JsonSerializer.Serialize(report)}");
        Assert.Equal(.875,report.OriginalAttendance.Rate);
        Assert.Equal(1, report.Supplemented);
        Assert.Equal(8,report.Attended);
        Assert.Equal(8,report.FirstGame.Count);
        Assert.Null(report.Finished.Rate);
        Assert.Null(report.RepeatWithin30Days.Rate);
        Assert.Equal(before,s.Version);
        Assert.DoesNotContain(players[0].Id,JsonSerializer.Serialize(report));
    }

    [Fact]
    public async Task ReportRequiresManagerAndDoesNotExposeIdentities()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var player = f.Store.Register("jointuser","password-123");
        async Task<HttpResponseMessage> Read(string token)
        {
            var r = new HttpRequestMessage(HttpMethod.Get,"/api/tournaments/participation-report");
            r.Headers.Authorization = new AuthenticationHeaderValue("Bearer",token);
            return await f.Client.SendAsync(r);
        }
        using var denied = await Read(player.Token!);
        Assert.Equal(HttpStatusCode.Forbidden,denied.StatusCode);
        using var allowed = await Read(f.AdminToken);
        Assert.Equal(HttpStatusCode.OK,allowed.StatusCode);
        Assert.True(allowed.Headers.CacheControl?.NoStore);
        Assert.DoesNotContain(player.Account!.Id,await allowed.Content.ReadAsStringAsync());
    }
}
