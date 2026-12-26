using System.Text.Json;

namespace TwelveLegions.Server;

// Stored only on new checkpoint-capable games. No clock, identity, card or private hand information.
public readonly record struct L12RoundSide(int MasterDamage = 0, long LegionDamage = 0, int Played = 0,
    int Hp = 0, int Legions = 0);

public sealed record L12ReportRound(int Round, L12RoundSide[] Sides);

public sealed partial class L12GameEngine
{
    // Only the existing checkpoint write stores this optional display payload.
    // State JSON and its hash must be byte-identical with or without battle statistics.
    internal byte[]? EncodeReport() => State.ReportRounds is { } rows ? JsonSerializer.SerializeToUtf8Bytes(rows) : null;

    internal void RestoreReport(byte[]? data)
    {
        State.ReportRounds = null;
        if (data is null) return;
        try
        {
            var rows = JsonSerializer.Deserialize<List<L12ReportRound>>(data);
            if (rows is null || rows.Count > State.Round) return;
            var last = 0;
            foreach (var row in rows)
            {
                if (row is null || row.Sides is not { Length: 2 } || row.Round <= last || row.Round > State.Round) return;
                last = row.Round;
            }
            State.ReportRounds = rows;
        }
        catch (JsonException) { /* A damaged optional report must not prevent resuming a match. */ }
    }

    private L12ReportRound CaptureReportRound()
    {
        var previous = State.ReportRounds?.LastOrDefault();
        var sides = new L12RoundSide[2];
        for (var i = 0; i < 2; i++)
        {
            var player = State.Players[i == 0 ? 0 : OpposingLeader(0)];
            var totals = previous?.Round == State.Round ? previous.Sides[i] : new L12RoundSide();
            sides[i] = totals with
            {
                Hp = Math.Max(0, player.Hp),
                Legions = player.Field.Sum(row => row.Count(card => card?.CardType == "legion"))
            };
        }
        return new(State.Round, sides);
    }

    private void RecordReportValue(int side, int master = 0, int legion = 0, int played = 0)
    {
        if (State.Variant is { } variant && (uint)side < (uint)variant.SeatSides.Length) side = variant.SeatSides[side];
        if (State.ReportRounds is not { } rows || side is not (0 or 1)) return;
        if (rows.Count == 0 || rows[^1].Round != State.Round)
            rows.Add(new(State.Round, [new(), new()]));
        var sides = rows[^1].Sides;
        var before = sides[side];
        sides[side] = before with
        {
            MasterDamage = before.MasterDamage + master,
            LegionDamage = before.LegionDamage + legion,
            Played = before.Played + played
        };
    }

    private void RecordMasterHit(int target, int? source, int actual)
    {
        if (actual > 0 && source is { } actor && (uint)actor < (uint)State.Players.Length && !SameSide(actor, target))
            RecordReportValue(actor, master: actual);
    }

    private void CompleteReportRound()
    {
        if (State.ReportRounds is not { } rows) return;
        var end = CaptureReportRound();
        if (rows.Count > 0 && rows[^1].Round == State.Round) rows[^1] = end;
        else rows.Add(end);
    }

    private L12ReportRound[]? FinalReport()
    {
        if (State.Phase != L12Phase.GameOver || State.ReportRounds is not { } rows) return null;
        // Projection is read-only. Reconnecting or minimizing never closes a second round.
        return [.. rows.Where(row => row.Round < State.Round), CaptureReportRound()];
    }
}
