using static TwelveLegions.Server.L12SwissRanking;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    private static readonly string ReviewRanking = "瑞士排名待复核，请核查实际交手、赛果和开赛抽签记录";

    private static Match SwissTable(TournamentRoundRow round, TournamentMatchRow m, bool official)
    {
        var evidence = PlayEvidence(m);
        // A pre-game award cannot be used to invent an opponent or a head-to-head win.
        if (official && evidence == Play.Unknown && m.StartedAt is null &&
            m.Events.LastOrDefault(e => e.Kind is "result" or "rematch") is { Kind: "result" } award &&
            award.Result == m.Result) evidence = Play.NotPlayed;
        return new Match(m.Id, new(round.Number, round.Stage, m.Status, m.PlayerAAccountId,
            m.PlayerBAccountId, m.Result), evidence, m.ReplayNumber);
    }

    private static List<TournamentStandingRow> OfficialSwissOrder(TournamentRow row, int through,
        List<TournamentStandingRow> totals)
    {
        if (row.SwissRankingVersion != 1) return [];
        var rounds = row.Rounds.Where(r => r.Stage == "swiss" && r.Number <= through).ToArray();
        if (rounds.Length != through || rounds.Where((r,i) => r.Number != i+1 || r.Status != "completed" ||
            r.Matches.Count == 0 || r.Matches.Any(m => m.Status != "completed" || m.Result is null)).Any())
            return [];
        var games = rounds.SelectMany(r => r.Matches.Select(m => SwissTable(r, m, true))).ToArray();
        var seated = new HashSet<string>(StringComparer.Ordinal);
        foreach (var match in games)
        {
            seated.Add(match.Game.PlayerA);
            if (match.Game.PlayerB is { } b) seated.Add(b);
        }
        var byId = totals.ToDictionary(t => t.AccountId, StringComparer.Ordinal);
        if (!seated.IsSubsetOf(byId.Keys)) return [];
        try
        {
            var ranking = Rank(seated, games, through, out var scores);
            var outcome = L12SwissTieBreaker.Resolve(ranking, row.Id, row.SwissTieVersion, row.SwissTieSeed);
            if (outcome.Status != L12SwissTieBreaker.Status.Resolved || scores is null) return [];
            var ordered = new List<TournamentStandingRow>(seated.Count);
            foreach (var group in outcome.Ranking.Groups)
            {
                if (group.Players.Count != 1 || group.Rank != ordered.Count + 1) return [];
                var standing = byId[group.Players.Single()];
                if (scores[standing.AccountId].Wins != standing.Wins) return [];
                standing.Rank = group.Rank;
                ordered.Add(standing);
            }
            return ordered;
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException) { return []; }
    }

    private static void RequireConfirmedSwiss(TournamentRow row)
    {
        if (row.SwissRankingVersion is null) return;
        var last = row.Rounds.LastOrDefault(r => r.Stage == "swiss" && r.Status == "completed");
        if (last is null) return;
        var expected = ComputeStandings(row, last.Number);
        bool Matches(IReadOnlyList<TournamentStandingRow> saved) => expected.Count > 0 &&
            saved.Count == expected.Count && saved.Zip(expected).All(pair =>
                pair.First.AccountId == pair.Second.AccountId && pair.First.Rank == pair.Second.Rank &&
                pair.First.Wins == pair.Second.Wins && pair.First.RoundNumber == pair.Second.RoundNumber);
        if (last.StandingsCapturedAt is null || !Matches(last.Standings) ||
            (row.FinalSwissStandings.Count > 0 || last.Number >= row.SwissRounds) && !Matches(row.FinalSwissStandings))
            throw new L12TournamentVersionConflictException(ReviewRanking);
    }
}
