using System.Text;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class TournamentGraceCheckInTests(ITestOutputHelper output)
{
    [Fact]
    public void ExactDeadlineIsClosed()
    {
        var end = DateTimeOffset.UnixEpoch;
        Assert.True(L12PlatformStore.IsTournamentGraceOpen(end, end.AddTicks(-1)));
        Assert.False(L12PlatformStore.IsTournamentGraceOpen(end, end));
        Assert.False(L12PlatformStore.IsTournamentGraceOpen(end, end.AddTicks(1)));
        Assert.False(L12PlatformStore.IsTournamentGraceOpen(null, end));
    }

    [Fact]
    public async Task ResumedLateArrivalStartsOneTableWithoutPenaltiesOrExtraReceiptFields()
    {
        using var f = new ReputationProductionFixture();
        var t = f.Create(lateGrace: 3);
        foreach (var p in f.Players.Take(2)) t = f.Lock(f.Register(t, p), p);
        t = f.Store.StartTournament(f.Host, t.Id, t.Version, f.Audit, true);
        var a = f.Players[0];
        var b = f.Players[1];
        t = f.Store.CheckInTournament(a, t.Id, 1, new(null, true), t.Version, f.Audit, true);
        t = f.Store.StartTournamentRound(f.Host, t.Id, 1, t.Version, f.Audit, true);
        Assert.NotNull(f.Store.TournamentByCode(b, t.Code)!.ServerTime);
        Assert.Null(f.Store.TournamentByCode(f.Players[2], t.Code)!.ServerTime);
        Assert.Throws<L12TournamentScopeException>(() => f.Store.CheckInTournament(a, t.Id, 1,
            new(b.Id, true), t.Version, f.Audit, true));
        t = f.Store.PauseTournamentRound(f.Host, t.Id, 1, new(true, "freeze grace"), t.Version, f.Audit, true);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Store.CheckInTournament(b, t.Id, 1,
            new(null, true), t.Version, f.Audit, true));
        t = f.Store.PauseTournamentRound(f.Host, t.Id, 1, new(false, "resume grace"), t.Version, f.Audit, true);
        var id = Guid.NewGuid().ToString("N");
        var cmd = new L12AdminCommandEnvelope<L12TournamentCheckInPayload>(id, id, "tournament.check-in", b,
            DateTimeOffset.UtcNow, $"tournament:{t.Id}/round:1", "checkin", false, t.Version, new(null, true),
            f.Audit with { CommandId = id, IdempotencyKey = id, ExpectedVersion = t.Version });
        var bus = new L12AdminCommandBus(f.Store);
        L12AdminCommandResult<L12TournamentView> Submit() => bus.Execute(cmd, L12Permission.TournamentsRegister,
            x => L12AdminCommandResult<L12TournamentView>.Ok(f.Store.CheckInTournament(x.Actor, t.Id, 1,
                x.Payload, t.Version, x.AuditContext, true)));
        using var scope = L12PlatformStore.BeginSyntheticStorageMeasurement();
        var first = Submit();
        Assert.True(first.Success, first.Message);
        var io = scope.Complete();
        var replay = Submit();
        Assert.True(replay.Replayed && replay.Success);
        var raw = first.Command!.Result!.Value.GetRawText();
        Assert.DoesNotContain("\"serverTime\"", raw);
        Assert.DoesNotContain("\"pairingPolicy\"", raw);
        output.WriteLine($"T05 receipt={Encoding.UTF8.GetByteCount(raw)} escaped={JsonSerializer.SerializeToUtf8Bytes(raw).Length} writes={io.SqlitePagePayloadBytes} mirror={io.MirrorBytes}");
        var restarted = f.Restart();
        var detail = restarted.TournamentByCode(b, t.Code)!;
        Assert.Null(detail.ServerTime);
        Assert.Equal(t.Version + 1, detail.Version);
        var match = Assert.Single(Assert.Single(detail.Rounds).Matches);
        Assert.True(match.CanEnter && match.ReadyA && match.ReadyB);
        Assert.Null(match.GraceDeadline);
        Assert.Single(match.Events, e => e.Kind == "late-table-start");
        foreach (var p in f.Players.Take(2))
            Assert.Equal(100, restarted.TournamentReputationProjection(p, p.Id, DateTimeOffset.UtcNow).Score);
        try
        {
            await using var recorder = new MatchRecorder(Path.Combine(f.Root, "matches.db"));
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(f.Catalog, recorder, restarted);
            var sessionA = Guid.NewGuid();
            var sessionB = Guid.NewGuid();
            rooms.Connect(sessionA, a.Id, a.Username);
            rooms.Connect(sessionB, b.Id, b.Username);
            await rooms.EnterTournamentMatchAsync(sessionA, t.Id, match.Id);
            await rooms.EnterTournamentMatchAsync(sessionB, t.Id, match.Id);
            using var surrender = JsonDocument.Parse("""{"type":"surrender"}""");
            await rooms.HandleActionAsync(sessionA, surrender.RootElement);
            var result = restarted.Tournament(f.Host, t.Id)!.Rounds[0].Matches[0];
            Assert.False(string.IsNullOrEmpty(result.RecordedMatchId));
            output.WriteLine($"T05 game={result.RecordedMatchId}");
        }
        finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); }
    }

    [Fact]
    public void ZeroGraceNeverAllowsLateArrival()
    {
        using var f = new ReputationProductionFixture();
        var t = f.Create(lateGrace: 0);
        foreach (var p in f.Players.Take(2)) t = f.Lock(f.Register(t, p), p);
        t = f.Store.StartTournament(f.Host, t.Id, t.Version, f.Audit, true);
        t = f.Store.StartTournamentRound(f.Host, t.Id, 1, t.Version, f.Audit, true);
        Assert.Throws<L12TournamentVersionConflictException>(() => f.Store.CheckInTournament(f.Players[0],
            t.Id, 1, new(null, true), t.Version, f.Audit, true));
        Assert.Equal(t.Version, f.Store.Tournament(f.Host, t.Id)!.Version);
    }
}
