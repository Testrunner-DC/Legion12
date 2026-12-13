using static TwelveLegions.Server.L12SwissRanking;

namespace TwelveLegions.Server;

// This projection is deliberately absent from persisted views, command receipts and list reads.
public sealed record L12RankingMetrics(string OpponentRate, string OpponentsOpponentRate, int LossSquares);
public sealed record L12RankingTrial(string Basis, int? HigherRank = null, string? Direct = null, int? GroupSize = null,
    L12RankingMetrics? First = null, L12RankingMetrics? Second = null);
public sealed record L12RankingExplanation(int RoundNumber, bool FinalSwiss, L12PublicTournamentStandingView First,
    L12PublicTournamentStandingView Second, string OfficialBasis, L12RankingTrial Trial, bool OfficialRates = false);

public sealed partial class L12PlatformStore
{
    // Only copy the fields required by the calculation under the platform lock. A trial
    // must neither sort a persisted collection nor block platform writes while comparing rates.
    private sealed record TrialInput(string Tournament, int? Version, string? Seed, bool FinalSwiss,
        int Round, string First, string Second, Match[] Tables, bool Disputed, bool OfficialRates);

    public L12RankingExplanation? TournamentRankingExplanation(L12AccountView? viewer, string code,
        int round, int first, int second)
    {
        if (round < 1 || first < 1 || second <= first || string.IsNullOrWhiteSpace(code) || code.Length > 64)
            return null;
        L12PublicTournamentStandingView a, b;
        TrialInput input;
        string official;
        lock (_gate)
        {
            if (viewer is not null) EnsurePermission(viewer, L12Permission.TournamentsRead);
            var row = _data.Tournaments.FirstOrDefault(t => string.Equals(t.Code, code.Trim(), StringComparison.OrdinalIgnoreCase)
                && (viewer is not null || t.Visibility == "public"));
            if (row is null || row.Format is not ("swiss" or "swiss-cut")) return null;
            if (row.RegistrationVisibility != "public" && (viewer is null ||
                !(IsConfiguredStaff(row, viewer.Id) || CanGloballyAccessTournaments(viewer)))) return null;

            var snapshot = row.Rounds.FirstOrDefault(r => r.Stage == "swiss" && r.Number == round &&
                r.Status == "completed" && r.StandingsCapturedAt is not null);
            if (snapshot is null) return null;
            bool final = row.FinalSwissStandings.Count > 0 && row.FinalSwissStandings[0].RoundNumber == round;
            var standings = final ? row.FinalSwissStandings : snapshot.Standings;
            var left = standings.FirstOrDefault(x => x.Rank == first);
            var right = standings.FirstOrDefault(x => x.Rank == second);
            if (left is null || right is null || left.AccountId == right.AccountId) return null;
            a = ToPublicTournamentStanding(left);
            b = ToPublicTournamentStanding(right);
            var rounds = row.Rounds.Where(r => r.Stage == "swiss" && r.Number <= round).ToArray();
            var matches = rounds.SelectMany(r => r.Matches).ToArray();
            var disputed = row.JudgeCases.Where(BlocksProgress)
                .Select(c => c.MatchId).ToHashSet(StringComparer.Ordinal);
            bool pending = rounds.Length != round || rounds.Any(r => r.Status != "completed") ||
                matches.Any(m => m.Status != "completed" || disputed.Contains(m.Id));
            official = pending ? "review" : OfficialBasis(standings, matches, left, right);
            input = new(row.Id, row.SwissTieVersion, row.SwissTieSeed, final, round, left.AccountId, right.AccountId,
                rounds.SelectMany(r => r.Matches.Select(m => SwissTable(r, m, row.SwissRankingVersion == 1)))
                    .ToArray(), pending, row.SwissRankingVersion == 1);
        }
        var trial = ExplainTrial(input, a, b);
        if (input.OfficialRates) official = trial.HigherRank == first ? trial.Basis : "review";
        return new(round, input.FinalSwiss, a, b, official, trial, input.OfficialRates);
    }

    private static Play PlayEvidence(TournamentMatchRow match)
    {
        // Rematches reuse the table. A prior game's event, a manual reference or the
        // start of a timer alone cannot establish play for the current attempt.
        for (int i = match.Events.Count - 1; i >= 0; i--)
        {
            var e = match.Events[i];
            if (e.Kind == "rematch") break;
            if (e.Kind is "game-result" or "game-result-after-ruling" && e.ActorId == "game-engine"
                && !string.IsNullOrWhiteSpace(e.RecordedMatchId) && e.RecordedMatchId == match.RecordedMatchId)
                return Play.Confirmed;
            if (e.Kind == "participant-removed" && match.StartedAt is null && e.Result == match.Result)
                return Play.NotPlayed;
        }
        return Play.Unknown;
    }

    private static string OfficialBasis(List<TournamentStandingRow> rows, TournamentMatchRow[] matches,
        TournamentStandingRow a, TournamentStandingRow b)
    {
        if (a.Wins != b.Wins) return a.Wins > b.Wins ? "wins" : "review";
        if (a.OpponentScore != b.OpponentScore) return a.OpponentScore > b.OpponentScore ? "opponent-sum" : "review";
        if (a.OpponentsOpponentScore != b.OpponentsOpponentScore)
            return a.OpponentsOpponentScore > b.OpponentsOpponentScore ? "second-sum" : "review";
        // The historical comparator is pairwise, not transitive. Never invent
        // a single deciding comparison for a three-way cycle.
        if (rows.Count(x => x.Wins == a.Wins && x.OpponentScore == a.OpponentScore &&
                x.OpponentsOpponentScore == a.OpponentsOpponentScore) > 2) return "multi";
        var direct = matches.LastOrDefault(m => (m.PlayerAAccountId == a.AccountId && m.PlayerBAccountId == b.AccountId)
            || (m.PlayerAAccountId == b.AccountId && m.PlayerBAccountId == a.AccountId));
        if (direct is not null && WinnerAccountId(direct) is { } winner)
            return winner == a.AccountId ? "direct" : "review";
        if (a.Seed != b.Seed) return a.Seed < b.Seed ? "seed" : "review";
        return string.CompareOrdinal(a.AccountId, b.AccountId) < 0 ? "fixed" : "review";
    }

    private static L12RankingTrial ExplainTrial(TrialInput input, L12PublicTournamentStandingView a,
        L12PublicTournamentStandingView b)
    {
        if (input.Disputed) return new("review");
        var players = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in input.Tables)
        {
            players.Add(row.Game.PlayerA);
            if (row.Game.PlayerB is { } other) players.Add(other);
        }
        if (!players.Contains(input.First) || !players.Contains(input.Second)) return new("unseated");
        Result result;
        IReadOnlyDictionary<string, L12SwissStrength.Score>? scores;
        try { result = Rank(players, input.Tables, input.Round, out scores); }
        catch (Exception e) when (e is ArgumentException or OverflowException) { return new("review"); }
        if (scores is null || result.NeedsReview.Count != 0) return new("review");
        var x = scores[input.First];
        var y = scores[input.Second];
        if (x.Wins != a.Wins || y.Wins != b.Wins) return new("review");
        static string Fraction(L12SwissStrength.Rate rate) => $"{rate.Numerator}/{rate.Denominator}";
        L12RankingMetrics Metrics(string id, L12SwissStrength.Score val)
            => new(Fraction(val.OpponentRate), Fraction(val.OpponentsOpponentRate), result.LossSquares[id]);
        var left = Metrics(input.First, x);
        var right = Metrics(input.Second, y);
        string direct = "earlier";
        int? count = null;
        L12RankingTrial Decided(string basis, int comparison)
            => new(basis, comparison > 0 ? a.Rank : b.Rank, direct, count, left, right);
        if (x.Wins != y.Wins) return Decided("wins", x.Wins.CompareTo(y.Wins));
        if (x.OpponentRate != y.OpponentRate) return Decided("opponent-rate", x.OpponentRate.CompareTo(y.OpponentRate));
        if (x.OpponentsOpponentRate != y.OpponentsOpponentRate)
            return Decided("second-rate", x.OpponentsOpponentRate.CompareTo(y.OpponentsOpponentRate));

        count = scores.Values.Count(v => v.Wins == x.Wins && v.OpponentRate == x.OpponentRate &&
            v.OpponentsOpponentRate == x.OpponentsOpponentRate);
        var group = result.Groups.Single(g => g.Players.Contains(input.First));
        if (group.Decision == Decision.HeadToHead)
        {
            direct = "decided";
            return Decided("direct", result.Groups.Single(g => g.Players.Contains(input.Second)).Rank.CompareTo(group.Rank));
        }
        var encounter = input.Tables.FirstOrDefault(m =>
            m.Game.PlayerA == input.First && m.Game.PlayerB == input.Second ||
            m.Game.PlayerA == input.Second && m.Game.PlayerB == input.First);
        direct = count > 2 ? "multi" : encounter.Id is null ? "none" :
            encounter.Game.Result == "draw" ? "draw" : "not-played";
        if (left.LossSquares != right.LossSquares)
            return Decided("loss-squares", left.LossSquares.CompareTo(right.LossSquares));
        if (!input.FinalSwiss && !input.OfficialRates) return new("pending", null, direct, count, left, right);
        var outcome = L12SwissTieBreaker.Resolve(result, input.Tournament, input.Version, input.Seed);
        if (outcome.Status != L12SwissTieBreaker.Status.Resolved)
            return new(outcome.Status == L12SwissTieBreaker.Status.Legacy ? "legacy" : "unresolved",
                null, direct, count, left, right);
        int Place(string id) => outcome.Ranking.Groups.Single(g => g.Players.Contains(id)).Rank;
        return Decided("draw-order", Place(input.Second).CompareTo(Place(input.First)));
    }
}
