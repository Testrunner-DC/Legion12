using System.Collections;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentSupplementTests(ITestOutputHelper output)
{
    internal static readonly L12AdminAuditContext Reason = new("supplement-test", Reason: "核对未到名单");
    internal static L12TournamentView Open(L12PlatformStore store, L12AccountView host, L12TournamentView t, int minutes = 0)
    {
        t = store.SetTournamentPhase(host, t.Id, new("pre-check-in", "签到"), t.Version, Reason, true);
        return store.SetTournamentSupplement(host, t.Id, true, minutes, t.Version, Reason, true);
    }

    internal static L12TournamentView Join(L12PlatformStore store, L12AccountView player, L12TournamentView t, bool apply = true)
    {
        var deck = store.Decks(player.Id)[0];
        return store.JoinTournamentSupplement(player, t.Id, new(deck.Name, "", deck.Id), t.Version, Reason, apply);
    }

    // Only for backward-compatibility tests. The current public command deliberately cannot
    // create a waitlisted participant. Import one legacy flag, then exercise ordinary commands.
    internal static void MarkLegacy(L12PlatformStore store, string id, string account)
    {
        var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(store)!;
        static object Field(object obj, string name) => obj.GetType().GetProperty(name)!.GetValue(obj)!;
        var tournament = ((IEnumerable)Field(data, "Tournaments")).Cast<object>().Single(t => (string)Field(t, "Id") == id);
        var p = ((IEnumerable)Field(tournament, "Participants")).Cast<object>().Single(x => (string)Field(x, "AccountId") == account);
        p.GetType().GetProperty("Waitlisted")!.SetValue(p, true);
        p.GetType().GetProperty("WaitlistPosition")!.SetValue(p, 1);
    }

    private static L12TournamentView Roster(ReputationProductionFixture f, bool automatic = false, int minutes = 0, int limit = 4)
    {
        var host = automatic ? f.Admin : f.Host;
        var t = f.Store.CreateTournament(host, new("赛前补录", "swiss", "public", limit,
            DateTimeOffset.UtcNow.AddHours(1), "现行规则", "", "after", "none", "", 50, 5,
            OperationMode: automatic ? "automated" : "managed", SupplementMinutes: minutes), Reason, true);
        foreach (var p in f.Players.Take(3)) t = f.Register(t, p);
        foreach (var p in f.Players.Take(2)) t = f.Lock(t, p);
        return t;
    }

    [Fact]
    public void ManualWindowDoesNotExpandToNeverBookedSeatsOrPayAPenaltyBeforeStart()
    {
        using var f = new ReputationProductionFixture();
        var t = Roster(f);
        t = Open(f.Store, f.Host, t);
        var view = f.Store.Tournament(f.Host, t.Id)!;
        Assert.Equal("open", view.Supplement!.State);
        Assert.Equal(1, view.Supplement.Vacancies);
        Assert.Equal(2, view.Counts.Registered);
        Assert.Null(view.Supplement.ClosesAt);
        Assert.True(f.Store.Tournament(f.Players[3], t.Id)!.Supplement!.CanJoin);
        Assert.False(f.Store.PublicTournamentByCode(t.Code)!.Supplement!.CanJoin);
        Assert.False(f.Store.TournamentStartCheck(f.Host, t.Id).CanStart);
        Assert.Throws<ArgumentException>(() => f.Store.StartTournament(f.Host, t.Id, t.Version, Reason, true));
        Assert.Throws<L12TournamentScopeException>(() => Join(f.Store, f.Players[2], t));
        var ownDeck = f.Store.Decks(f.Players[3].Id)[0];
        Assert.Throws<ArgumentException>(() => f.Store.JoinTournamentSupplement(f.Players[3], t.Id,
            new(ownDeck.Name, "", null), t.Version, Reason, true));
        Assert.Equal(t.Version, f.Store.Tournament(f.Host, t.Id)!.Version);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Lock(t, f.Players[2]));
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Store.SetTournamentPhase(f.Host, t.Id,
            new("registration-open", "绕过补录"), t.Version, Reason, true));
        Assert.Throws<L12TournamentScopeException>(() => f.Store.SetTournamentSupplement(f.Players[3], t.Id, false, null, t.Version, Reason, true));
        Assert.Equal(100, f.Score(f.Players[2]));
        var reopened = f.Restart();
        Assert.Equal("open", reopened.Tournament(f.Host, t.Id)!.Supplement!.State);
        t = reopened.SetTournamentSupplement(f.Host, t.Id, false, null, t.Version, Reason, true);
        Assert.Throws<L12TournamentVersionConflictException>(() => Join(reopened, f.Players[3], t));
        Assert.Throws<L12TournamentVersionConflictException>(() => reopened.SetTournamentSupplement(f.Host, t.Id, true, 2, t.Version, Reason, true));
        Assert.True(reopened.TournamentStartCheck(f.Host, t.Id).CanStart);
        var started = reopened.StartTournament(f.Host, t.Id, t.Version, Reason, true);
        Assert.Equal(2, started.Counts.Registered);
        Assert.Equal(80, f.Restart().TournamentReputationProjection(f.Players[2], f.Players[2].Id, DateTimeOffset.UtcNow).Score);
    }

    [Fact]
    public void OrdinaryDropReopensOnlyTheFreedSeatAndFullAttendanceCannotStartSupplement()
    {
        using var f = new ReputationProductionFixture();
        var t = Roster(f, limit: 3);
        Assert.False(t.RegistrationOpen);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Register(t, f.Players[3]));
        t = f.Store.DropTournament(f.Players[2], t.Id, t.Version, Reason, true);
        Assert.True(t.RegistrationOpen);
        t = f.Register(t, f.Players[3]);
        Assert.False(t.RegistrationOpen);
        Assert.Equal(3, t.Counts.Registered);
        Assert.Equal(0, t.Counts.Waitlisted);
        t = f.Lock(t, f.Players[3]);
        t = f.Store.SetTournamentPhase(f.Host, t.Id, new("pre-check-in", "确认签到"), t.Version, Reason, true);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.SetTournamentSupplement(f.Host, t.Id, true, 0, t.Version, Reason, true));
        Assert.Equal(t.Version, f.Store.Tournament(f.Host, t.Id)!.Version);
    }

    [Fact]
    public void DefaultAutomatedWindowStopsForInsufficientAttendanceAndDoesNotReopen()
    {
        using var f = new ReputationProductionFixture();
        var t = f.Store.CreateTournament(f.Admin, new("缺席后人数不足", "single", "public", 2,
            DateTimeOffset.UtcNow.AddHours(1), "现行规则", "", "after", "none", "", 50, 5,
            OperationMode: "automated"), Reason, true);
        t = f.Lock(f.Register(t, f.Players[0]), f.Players[0]);
        t = f.Register(t, f.Players[1]);
        var at = t.StartAt!.Value;
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(at.AddMinutes(-5)).Changed);
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(at).Changed);
        var window = f.Store.Tournament(f.Admin, t.Id)!.Supplement!;
        Assert.Equal(3, window.Minutes);
        Assert.Equal(at.AddMinutes(3), window.ClosesAt);
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(at.AddMinutes(3)).Changed);
        var saved = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.Equal("attention-required", saved.AutomationStatus);
        Assert.Empty(saved.Rounds);
        Assert.Equal(0, f.Store.AdvanceAutomaticTournaments(at.AddMinutes(4)).Changed);
        Assert.Equal(100, f.Score(f.Players[1]));
    }

    [Fact]
    public void ConfigurableManualDeadlineCanBeClosedEarlyAndCancellationDoesNotPenalizeAbsence()
    {
        using var f = new ReputationProductionFixture();
        var t = Roster(f, minutes: 8);
        Assert.Equal(8, f.Store.Tournament(f.Host, t.Id)!.Supplement!.Minutes);
        t = f.Store.SetTournamentSchedule(f.Host, t.Id, new(null, null, 11), t.Version, Reason, true);
        Assert.Equal(11, f.Store.Tournament(f.Host, t.Id)!.Supplement!.Minutes);
        t = Open(f.Store, f.Host, t, 7);
        var actual = f.Store.Tournament(f.Host, t.Id)!.Supplement!;
        Assert.InRange((actual.ClosesAt!.Value-actual.ServerTime!.Value).TotalSeconds, 400, 420);
        Measure(f.Store, t.Id, "manual");
        t = f.Store.SetTournamentSupplement(f.Host, t.Id, false, null, t.Version, Reason, true);
        Assert.Equal("closed", f.Store.Tournament(f.Host, t.Id)!.Supplement!.State);
        f.Store.CancelTournament(f.Host, t.Id, new("赛务取消"), t.Version, Reason, true);
        Assert.Equal(100, f.Score(f.Players[2]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AutomaticWaitsExactlyForConfiguredTimeOrFilledSeatThenStartsOnlyOnce(bool fill)
    {
        using var f = new ReputationProductionFixture();
        Assert.Throws<ArgumentException>(() => Roster(f, true, 0));
        Assert.Throws<ArgumentException>(() => Roster(f, true, 61));
        var t = Roster(f, true, 9);
        var start = t.StartAt!.Value;
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(start.AddMinutes(-5)).Changed);
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(start).Changed);
        t = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.Equal(start.AddMinutes(9), t.Supplement!.ClosesAt);
        Assert.Empty(t.Rounds);
        Assert.Equal(0, f.Store.AdvanceAutomaticTournaments(start.AddMinutes(9).AddTicks(-1)).Changed);
        Assert.Equal(100, f.Score(f.Players[2]));
        if (fill) t = Join(f.Store, f.Players[3], t);
        var store = f.Restart();
        var at = fill ? start.AddSeconds(5) : start.AddMinutes(9);
        Assert.Equal(1, store.AdvanceAutomaticTournaments(at).Changed);
        var active = store.Tournament(f.Admin, t.Id)!;
        Assert.Equal("running", active.Status);
        Assert.Single(active.Rounds);
        Assert.Equal(fill ? 3 : 2, active.Counts.Registered);
        Assert.Equal(0, store.AdvanceAutomaticTournaments(at).Changed);
        Assert.Equal(80, store.TournamentReputationProjection(f.Players[2], f.Players[2].Id, at).Score);
    }

    [Fact]
    public void LegacyWaitlistCannotAutoPromoteButMayRequestAvailableSeat()
    {
        using var f = new ReputationProductionFixture();
        var t = Roster(f);
        t = f.Lock(f.Register(t, f.Players[3]), f.Players[3]);
        MarkLegacy(f.Store, t.Id, f.Players[3].Id);
        var check = f.Store.TournamentStartCheck(f.Host, t.Id);
        Assert.Equal(0, check.PromotedWaitlistedPlayers);
        Assert.Equal(2, check.ProjectedEligiblePlayers);
        t = Open(f.Store, f.Host, t);
        var store = f.Restart();
        Assert.True(store.Tournament(f.Host, t.Id)!.Participants.Single(x => x.AccountId == f.Players[3].Id).Waitlisted);
        t = Join(store, f.Players[3], t);
        Assert.Equal(3, t.Counts.Registered);
        Assert.Equal(0, t.Counts.Waitlisted);
        Assert.Equal("closed", store.Tournament(f.Host, t.Id)!.Supplement!.State);
    }

    [Fact]
    public async Task SimultaneousLastSeatApplicationsHaveOneWinnerAndOneReplay()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var host = f.Store.Accounts().Single(a => a.Username == "wbplayer");
        var actors = Enumerable.Range(0, 4).Select(i => f.Store.Register("suptest" + i, "password-123")).ToArray();
        Assert.All(actors, a => Assert.True(a.Success, a.Message));
        var t = f.Store.CreateTournament(host, new("最后补录席位", "single", "public", 2,
            DateTimeOffset.UtcNow.AddHours(1), "现行规则", "", "after", "none", "", 50, 5), Reason, true);
        foreach (var a in actors.Take(2)) t = f.Store.RegisterTournament(a.Account!, t.Id, new(), t.Version, Reason, true);
        var a0 = actors[0].Account!;
        var d = f.Store.Decks(a0.Id)[0];
        t = f.Store.PreCheckInTournament(a0, t.Id, new(d.Name, "", d.Id), t.Version, Reason, true);
        t = Open(f.Store, host, t, 5);
        var path = $"/api/tournaments/{t.Id}/supplement/join";
        async Task<HttpResponseMessage> Send(int i)
        {
            var actor = actors[i];
            var deck = f.Store.Decks(actor.Account!.Id)[0];
            using var message = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = JsonContent.Create(new { deckId = deck.Id, deckName = deck.Name, deckCode = "",
                    expectedVersion = t.Version, idempotencyKey = "last-seat-" + i })
            };
            message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", actor.Token);
            return await f.Client.SendAsync(message);
        }
        var replies = await Task.WhenAll(Send(2), Send(3));
        using var left = replies[0];
        using var right = replies[1];
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        var success = Assert.Single(replies, r => r.StatusCode == HttpStatusCode.OK);
        using var replay = await Send(success == left ? 2 : 3);
        Assert.True(replay.Headers.Contains("X-Idempotent-Replay"));
        var final = f.Store.Tournament(host, t.Id)!;
        Assert.Equal(t.Version + 1, final.Version);
        Assert.Equal(2, final.Counts.Registered);
        Assert.Equal(2, final.Counts.CheckedIn);
        Assert.Equal(0, final.Counts.Waitlisted);
        var response = await success.Content.ReadAsByteArrayAsync();
        output.WriteLine($"T06 joinHttp={response.Length} replay=true");
        Measure(f.Store, t.Id, "filled");
    }

    private void Measure(L12PlatformStore store, string id, string sample)
    {
        using var db = new SqliteConnection($"Data Source={store.TransactionalStoragePath};Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1";
        var root = JsonNode.Parse((string)cmd.ExecuteScalar()!)!;
        var row = root["Tournaments"]!.AsArray().Single(n => n!["Id"]!.GetValue<string>() == id)!.AsObject();
        int Size() => Encoding.UTF8.GetByteCount(root.ToJsonString());
        var full = Size();
        Assert.True(row.Remove("SupplementMinutes"));
        var config = Size();
        Assert.True(row.Remove("Supplement"));
        var window = Size();
        Assert.Single(row["Participants"]!.AsArray(), p => p!.AsObject().Remove("MissedCheckIn"));
        output.WriteLine($"T06 {sample} custom={full-config} window={config-window} oneMissing={window-Size()} total={full-Size()}");
    }
}
