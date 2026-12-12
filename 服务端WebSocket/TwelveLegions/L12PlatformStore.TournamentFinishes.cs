using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

// A read model shared with anonymous viewers. It must never contain identifiers or ruling details.
public sealed record L12TournamentFinishView(
    string Stage,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SwissRank = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? SwissRound = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? FinalRank = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Round = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? FieldSize = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Exit = null);

public sealed partial class L12PlatformStore
{
    // Never repeat the ranking calculation. A cutoff seed is not evidence of an elimination result.
    private static Dictionary<string, L12TournamentFinishView> TournamentFinishes(
        TournamentRow row, string? onlyAccount = null)
    {
        var results = new Dictionary<string, L12TournamentFinishView>(StringComparer.Ordinal);
        if (row.Status is not ("running" or "completed") || row.Format is not ("swiss" or "swiss-cut" or "single"))
            return results;

        bool Wanted(string id) => onlyAccount is null || id == onlyAccount;
        var disputed = row.JudgeCases.Where(c => c.Status is not ("closed" or "rejected"))
            .Select(c => c.MatchId).ToHashSet(StringComparer.Ordinal);
        var swiss = row.Rounds.LastOrDefault(r => r.Stage == "swiss" && r.Status == "completed"
            && r.StandingsCapturedAt is not null && r.Standings.Count > 0);
        var bracket = row.Rounds.Where(r => r.Stage == "elimination").ToArray();
        var finalSwiss = row.FinalSwissStandings.Count > 0;
        var seats = new HashSet<string>(StringComparer.Ordinal);
        var swissDisputed = false;
        if (row.Format != "single")
        {
            // Snapshots can also contain unseated reserves. Only display ranks for actual players.
            foreach (var round in row.Rounds.Where(r => r.Stage == "swiss"))
            foreach (var match in round.Matches)
            {
                if (Wanted(match.PlayerAAccountId)) seats.Add(match.PlayerAAccountId);
                if (match.PlayerBAccountId is { } b && Wanted(b)) seats.Add(b);
                swissDisputed |= disputed.Contains(match.Id);
            }
            foreach (var entry in finalSwiss ? row.FinalSwissStandings : swiss?.Standings ?? [])
            {
                if (!Wanted(entry.AccountId) || entry.Rank < 1 || !seats.Contains(entry.AccountId)) continue;
                var locked = finalSwiss && !swissDisputed;
                var stage = locked ? "swiss" : "provisional";
                if (locked && row.Format == "swiss-cut")
                    stage = bracket.Length > 0 ? "not-qualified" : row.Status == "completed" ? "unknown" : "pending";
                results[entry.AccountId] = new(stage, entry.Rank,
                    locked ? null : entry.RoundNumber, locked && row.Format == "swiss" ? entry.Rank : null);
            }
        }

        // Count bracket slots, including byes. A missing branch must not turn a semi-final into a final.
        var expectedTables = bracket.FirstOrDefault()?.Matches.Count ?? 0;
        var validTree = expectedTables > 0 && (expectedTables & (expectedTables - 1)) == 0
            && (row.Format == "single" || row.CutSize == bracket[0].Matches.Sum(m => m.PlayerBAccountId is null ? 1 : 2));
        var expectedNumber = row.Format == "single" ? 1 : (row.SwissClosure?.CompletedRounds ?? row.SwissRounds) + 1;
        foreach (var round in bracket)
        {
            validTree &= round.Number == expectedNumber++ && round.Matches.Count == expectedTables;
            foreach (var match in round.Matches)
            {
                var confirmed = round.Status == "completed" && match.Status == "completed"
                    && !disputed.Contains(match.Id) && match.PlayerBAccountId is not null
                    && match.PlayerAAccountId != match.PlayerBAccountId && match.Result != "bye";
                var winner = confirmed ? WinnerAccountId(match) : null;
                var final = validTree && expectedTables == 1 && round == bracket[^1];
                void Record(string id)
                {
                    if (!Wanted(id)) return;
                    var prior = results.GetValueOrDefault(id);
                    int? rank = final && winner is not null && disputed.Count == 0 ? (winner == id ? 1 : 2) : null;
                    var stage = rank.HasValue ? "final"
                        : !final && winner is not null && winner != id ? "eliminated" : "pending";
                    results[id] = new(stage, prior?.SwissRank, prior?.SwissRound, rank,
                        round.Number, validTree ? expectedTables * 2 : null);
                }
                Record(match.PlayerAAccountId);
                if (match.PlayerBAccountId is { } b) Record(b);
            }
            validTree &= round.Status == "completed" && round.Matches.All(m =>
                m.Status == "completed" && WinnerAccountId(m) is not null);
            expectedTables /= 2;
        }

        foreach (var player in row.Participants)
        {
            var id = player.AccountId;
            if (!Wanted(id)) continue;
            if (player.Waitlisted) { results.Remove(id); continue; }
            var exit = player.Removed ? "removed" : player.Dropped ? "dropped" : null;
            var result = results.GetValueOrDefault(id);
            if (result is null)
            {
                if (exit is null && row.Status != "completed" && !seats.Contains(id)) continue;
                result = new(row.Status == "completed" ? "unknown" : "pending");
            }
            if (exit is not null)
                result = result with { Exit = exit, Stage = result.Stage == "not-qualified" ? "swiss" : result.Stage };
            results[id] = result;
        }
        return results;
    }
}
