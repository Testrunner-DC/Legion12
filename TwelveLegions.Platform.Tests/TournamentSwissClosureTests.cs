using Microsoft.Data.Sqlite;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentSwissClosureTests(ITestOutputHelper output)
{
    private const string Reason = "确认剩余选手已全部交手";
    private static readonly L12AdminAuditContext Audit = new("swiss-close-test", Reason: Reason);
    private static L12TournamentView FirstRound(L12PlatformStore store, L12AccountView host,
        L12AccountView[] players, string format = "swiss", int cutSize = 2, bool automatic = false)
    {
        var t = store.CreateTournament(host, new("配对及提前结束", format, "public", 4,
            DateTimeOffset.UtcNow.AddHours(1), "现行规则", "", "after", "none", "", 50, 5, SwissRounds: 3,
            CutSize: format == "swiss-cut" ? cutSize : null, OperationMode: automatic ? "automated" : "managed"), Audit, true);
        foreach (var p in players)
        {
            t = store.RegisterTournament(p, t.Id, new(), t.Version, Audit, true);
            var d = store.Decks(p.Id)[0];
            t = store.PreCheckInTournament(p, t.Id, new(d.Name, "", d.Id), t.Version, Audit, true);
        }
        t = store.StartTournament(host, t.Id, t.Version, Audit, true);
        return FinishRound(store, host, t);
    }

    private static L12TournamentView FinishRound(L12PlatformStore store, L12AccountView host, L12TournamentView t)
    {
        foreach (var m in t.Rounds.Last().Matches.Where(m => m.PlayerBAccountId != null))
            t = store.ApplyTournamentRuling(host, t.Id, m.Id, new("result", null, "player-a", "确认赛果"),
                t.Version, Audit, true);
        return t;
    }

    private static L12TournamentView WithdrawLastTable(L12PlatformStore store, L12TournamentView t, L12AccountView[] players)
    {
        var m = t.Rounds.Last().Matches.Last();
        foreach (var p in players.Where(p => p.Id == m.PlayerAAccountId || p.Id == m.PlayerBAccountId))
            t = store.DropTournament(p, t.Id, t.Version, Audit, true);
        return t;
    }

    [Fact]
    public async Task HttpPreviewAndConfirmAreScopedVersionedAndIdempotent()
    {
        await using var f = await AdminWorkbenchTimingTests.Fixture.Create(false);
        var host = f.Store.Accounts().Single(a => a.Username == "wbplayer");
        var registrations = Enumerable.Range(0, 4).Select(i => f.Store.Register($"closep{i}", "password-123")).ToArray();
        Assert.All(registrations, r => Assert.True(r.Success, r.Message));
        var players = registrations.Select(r => r.Account!).ToArray();
        var t = FirstRound(f.Store, host, players);
        using var client = new HttpClient { BaseAddress = f.Client.BaseAddress };
        var path = $"/api/tournaments/{t.Id}/swiss-closure";
        Task<HttpResponseMessage> Preview() =>
            client.PostAsJsonAsync(path + "/preview", new { expectedVersion = t.Version, reason = Reason });
        using var anonymous = await Preview();
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.PlayerToken);
        using var possible = await Preview();
        Assert.Equal(HttpStatusCode.Conflict, possible.StatusCode);
        t = WithdrawLastTable(f.Store, t, players);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", registrations[0].Token);
        using var outsider = await Preview();
        Assert.Equal(HttpStatusCode.Forbidden, outsider.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", f.PlayerToken);
        using var response = await Preview();
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var preview = (await response.Content.ReadFromJsonAsync<L12SwissClosurePreview>())!;
        Assert.Equal(1, preview.CompletedRounds);
        Assert.Equal(3, preview.PlannedRounds);
        Assert.Equal(t.Version, f.Store.Tournament(host, t.Id)!.Version);
        var payload = new { expectedVersion = t.Version, reason = Reason, preview.Proof, idempotencyKey = "close-once" };
        var alternate = payload with { idempotencyKey = "close-other-key" };
        var replies = await Task.WhenAll(client.PostAsJsonAsync(path, payload), client.PostAsJsonAsync(path, alternate));
        using var left = replies[0];
        using var right = replies[1];
        var first = Assert.Single(replies, r => r.IsSuccessStatusCode);
        Assert.Single(replies, r => r.StatusCode == HttpStatusCode.Conflict);
        using var replay = await client.PostAsJsonAsync(path, first == left ? payload : alternate);
        Assert.True(replay.IsSuccessStatusCode && replay.Headers.Contains("X-Idempotent-Replay"));
        var closed = f.Store.Tournament(host, t.Id)!;
        Assert.Equal(t.Version + 1, closed.Version);
        Assert.Equal("completed", closed.Status);
        Assert.Equal(3, closed.SwissRounds);
        Assert.Equal(1, closed.PairingPolicy!.ClosedAfterRound);
        Assert.Equal(closed.Rounds.Single().Standings, closed.FinalSwissStandings);
        Assert.DoesNotContain(Reason, JsonSerializer.Serialize(f.Store.PublicTournamentByCode(t.Code)));
        output.WriteLine($"T07 http receipt={ (await first.Content.ReadAsByteArrayAsync()).Length } replayed=true");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void WidenOnlyWhenNecessaryAndKeepThePriorDrawOnRestart(int expectedGap)
    {
        using var f = new ReputationProductionFixture();
        var t = FirstRound(f.Store, f.Host, f.Players);
        var opening = t.Rounds.Single().Matches;

        // FirstRound gives both wins to side A. In round two the winners meet and the losers meet.
        // A1 faces B2 in round three. If B1 wins now, A1 and B2 are 2-0 and 0-2.
        // If B2 wins instead, both remaining pairs are one win apart.
        var undefeated = opening[0].PlayerAAccountId;
        var otherWinner = expectedGap == 2 ? opening[0].PlayerBAccountId : opening[1].PlayerBAccountId;
        bool Wins(string id) => id == undefeated || id == otherWinner;

        t = f.Store.CreateNextRound(f.Host, t.Id, t.Version, Audit, true);
        foreach (var match in t.Rounds.Last().Matches)
        {
            Assert.NotNull(match.PlayerBAccountId);
            var sideAWins = Wins(match.PlayerAAccountId);
            Assert.NotEqual(sideAWins, Wins(match.PlayerBAccountId));
            t = f.Store.ApplyTournamentRuling(f.Host, t.Id, match.Id,
                new("result", null, sideAWins ? "player-a" : "player-b", "确认赛果"), t.Version, Audit, true);
        }

        var wins = t.Rounds.Last().Standings.ToDictionary(p => p.AccountId, p => p.Wins);
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.PreviewSwissClosure(f.Host, t.Id, t.Version, Reason));
        t = f.Store.CreateNextRound(f.Host, t.Id, t.Version, Audit, true);
        var third = t.Rounds.Last().Matches;
        Assert.Equal(2, third.Count);
        Assert.Equal(expectedGap, third.Max(m => Math.Abs(wins[m.PlayerAAccountId] - wins[m.PlayerBAccountId!])));
        Assert.Equal(6, t.Rounds.SelectMany(r => r.Matches)
            .Select(m => string.Join("/", new[] { m.PlayerAAccountId, m.PlayerBAccountId }.Order())).Distinct().Count());

        L12SwissRelaxedRound[] expected = expectedGap == 2 ? [new(3, 2)] : [];
        var beforeRestart = f.Store.Tournament(f.Host, t.Id)!;
        var restored = f.Restart().Tournament(f.Host, t.Id)!;
        Assert.Equal(expected, beforeRestart.PairingPolicy!.RelaxedRounds);
        Assert.Equal(expected, restored.PairingPolicy!.RelaxedRounds);
        Assert.Equal(expected, f.Store.PublicTournamentByCode(t.Code)!.PairingPolicy!.RelaxedRounds);
        Assert.Equal(third.Select(m => (m.PlayerAAccountId, m.PlayerBAccountId)),
            restored.Rounds.Last().Matches.Select(m => (m.PlayerAAccountId, m.PlayerBAccountId)));
        if (expectedGap == 2) Measure(f, t.Id, "gap");
    }

    [Fact]
    public void CutPreservesPlanAndRejectsChangedReasonScopeVersionAndStaleProof()
    {
        using var f = new ReputationProductionFixture();
        var t = WithdrawLastTable(f.Store, FirstRound(f.Store, f.Host, f.Players, "swiss-cut"), f.Players);
        var failure = Assert.Throws<L12TournamentPairingException>(() =>
            f.Store.CreateNextRound(f.Host, t.Id, t.Version, Audit, true));
        Assert.True(failure.NoMatching);
        using var read = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var preview = f.Store.PreviewSwissClosure(f.Host, t.Id, t.Version, Reason);
        Assert.Equal(0, read.Complete().SqlitePageWrites);
        Assert.Equal(2, preview.Standings.Count);
        Assert.Throws<L12TournamentScopeException>(() =>
            f.Store.CloseSwissEarly(f.Players[0], t.Id, t.Version, Reason, preview.Proof, Audit, true));
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.CloseSwissEarly(f.Admin, t.Id, t.Version, Reason, preview.Proof, Audit, true));
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.CloseSwissEarly(f.Host, t.Id, t.Version, "changed", preview.Proof, Audit, true));
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Restart().CloseSwissEarly(f.Host, t.Id, t.Version, Reason, preview.Proof, Audit, true));
        Assert.Throws<ArgumentException>(() => f.Store.PreviewSwissClosure(f.Host, t.Id, t.Version, " "));
        var original = t;
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        t = f.Store.CloseSwissEarly(f.Host, t.Id, t.Version, Reason, preview.Proof, Audit, true);
        var io = scope.Complete();
        output.WriteLine($"T07 close pages={io.SqlitePagePayloadBytes} mirror={io.MirrorBytes}");
        Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.CloseSwissEarly(f.Host, t.Id, original.Version, Reason, preview.Proof, Audit, true));
        Assert.Equal(3, t.SwissRounds);
        Assert.Equal("elimination", t.Rounds[1].Stage);
        Assert.Equal(2, t.Rounds.Count);
        Assert.Null(t.PairingPolicy);
        var final = Assert.Single(t.Rounds.Last().Matches);
        Assert.Equal(preview.Standings.Select(p => p.AccountId), new[] { final.PlayerAAccountId, final.PlayerBAccountId });
        t = FinishRound(f.Store, f.Host, t);
        t = f.Store.CompleteTournament(f.Host, t.Id, t.Version, Audit, true);
        var restored = f.Restart().Tournament(f.Host, t.Id)!;
        Assert.Equal(1, restored.PairingPolicy!.ClosedAfterRound);
        Assert.Equal(1, restored.Participants.Single(p => p.AccountId == final.PlayerAAccountId).Finish!.FinalRank);
        Measure(f, t.Id, "cut");
    }

    [Fact]
    public void InsufficientCutAndOpenJudgeCasesDoNotAuthorizeClosure()
    {
        using var f = new ReputationProductionFixture();
        var t = WithdrawLastTable(f.Store, FirstRound(f.Store, f.Host, f.Players, "swiss-cut", 4), f.Players);
        var ex = Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.PreviewSwissClosure(f.Host, t.Id, t.Version, Reason));
        Assert.Contains("不足", ex.Message);
        var match = t.Rounds[0].Matches[0];
        t = f.Store.CreateTournamentJudgeCase(f.Players.Single(p => p.Id == match.PlayerAAccountId),
            t.Id, new(match.Id, "result", "normal", "核对"), t.Version, Audit, true);
        Assert.Contains("裁判", Assert.Throws<L12TournamentVersionConflictException>(() =>
            f.Store.PreviewSwissClosure(f.Host, t.Id, t.Version, Reason)).Message);
        Assert.Single(f.Store.Tournament(f.Host, t.Id)!.Rounds);
    }

    [Fact]
    public void AutomatedFailureStopsOnceWithoutAssigningAResult()
    {
        using var f = new ReputationProductionFixture();
        var t = WithdrawLastTable(f.Store, FirstRound(f.Store, f.Admin, f.Players, automatic: true), f.Players);
        Assert.Equal(1, f.Store.AdvanceAutomaticTournaments(DateTimeOffset.UtcNow.AddDays(1)).Changed);
        Assert.Equal(0, f.Store.AdvanceAutomaticTournaments(DateTimeOffset.UtcNow.AddDays(2)).Changed);
        var stopped = f.Store.Tournament(f.Admin, t.Id)!;
        Assert.Equal("attention-required", stopped.AutomationStatus);
        Assert.Empty(stopped.FinalSwissStandings);
        Assert.Single(stopped.Rounds);
        Assert.Equal(t.Participants.Select(p => p.CheckedIn), stopped.Participants.Select(p => p.CheckedIn));
    }

    private void Measure(ReputationProductionFixture f, string id, string label)
    {
        var path = Path.ChangeExtension(f.MirrorPath, ".db");
        using var db = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        db.Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1";
        var data = JsonNode.Parse((string)command.ExecuteScalar()!)!;
        var row = data["Tournaments"]!.AsArray().Single(n => n!["Id"]!.GetValue<string>() == id)!;
        var before = data.ToJsonString();
        Assert.Equal(1, row["SwissPairingVersion"]!.GetValue<int>());
        var gap = label == "gap";
        if (gap)
        {
            var round = row["Rounds"]!.AsArray().Last()!.AsObject();
            Assert.True(round.Remove("PairingWinGap") && round.Remove("PairingReason"));
        }
        else Assert.True(row.AsObject().Remove("SwissClosure"));
        var standard = data.ToJsonString();
        row.AsObject().Remove("SwissPairingVersion");
        var baseline = data.ToJsonString();
        static long Zip(string value)
        {
            using var bytes = new MemoryStream();
            using (var zip = new GZipStream(bytes, CompressionLevel.SmallestSize, true))
                zip.Write(Encoding.UTF8.GetBytes(value));
            return bytes.Length;
        }
        static int Size(string text) => Encoding.UTF8.GetByteCount(text);
        long FileSize(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;
        output.WriteLine($"T07 {label} version={Size(standard)-Size(baseline)} exception={Size(before)-Size(standard)} gzipDelta={Zip(before)-Zip(baseline)} db={FileSize(path)} wal={FileSize(path+"-wal")} mirror={FileSize(f.MirrorPath)}");
    }
}
