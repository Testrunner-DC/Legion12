using static TwelveLegions.Server.L12SwissStrength;

namespace TwelveLegions.Server;

// Candidate only. Supply the complete roster and authoritative table snapshots.
// The position within a shared rank has no meaning. Never cut a flattened list.
internal static class L12SwissRanking
{
    internal enum Play { Unknown, Confirmed, NotPlayed }
    internal enum Decision { Primary, HeadToHead, LossSquares, Tied, RandomDraw }
    internal readonly record struct Match(string Id, Table Game, Play Evidence, int Replay = 0);
    internal sealed record Group(int Rank, IReadOnlySet<string> Players, Decision Decision);
    internal sealed record Qualification(IReadOnlySet<string> Confirmed, IReadOnlySet<string> Pending,
        int OpenPlaces);

    internal sealed record Result(IReadOnlyList<Group> Groups, IReadOnlyDictionary<string, int> LossSquares,
        IReadOnlySet<string> NeedsReview)
    {
        internal Qualification Cut(int places)
        {
            if (places < 0 || places > LossSquares.Count)
                throw new ArgumentOutOfRangeException(nameof(places));
            var confirmed = new HashSet<string>(StringComparer.Ordinal);
            if (places > 0 && NeedsReview.Count != 0)
                return new(confirmed, LossSquares.Keys.ToHashSet(StringComparer.Ordinal), places);

            foreach (var group in Groups)
            {
                if (confirmed.Count == places) break;
                if (confirmed.Count + group.Players.Count > places)
                    return new(confirmed, group.Players, places - confirmed.Count);
                confirmed.UnionWith(group.Players);
            }
            return new(confirmed, new HashSet<string>(StringComparer.Ordinal), 0);
        }
    }

    internal static Result Rank(IEnumerable<string> participantIds, IEnumerable<Match> snapshots, int throughRound)
        => Rank(participantIds, snapshots, throughRound, out _);

    // The comparison view consumes the exact same, already normalized scores.
    internal static Result Rank(IEnumerable<string> participantIds, IEnumerable<Match> snapshots, int throughRound,
        out IReadOnlyDictionary<string, Score>? metrics)
    {
        metrics = null;
        ArgumentOutOfRangeException.ThrowIfNegative(throughRound);
        var losses = participantIds.ToDictionary(id => id, _ => 0, StringComparer.Ordinal);
        var rows = snapshots as IReadOnlyList<Match> ?? snapshots.ToArray();
        var games = new List<Table>(rows.Count);
        var seen = new HashSet<(int Round, string Id)>(2 * rows.Count);
        var encounters = new Dictionary<(string, string), string?>(rows.Count);
        var review = new HashSet<string>(StringComparer.Ordinal);
        foreach (var match in CurrentMatches(rows, throughRound))
        {
            var game = match.Game;
            var (round, _, _, a, b, result) = game;
            if (round < 1 || !losses.ContainsKey(a) || !seen.Add((round, a)) ||
                (b != null && (!losses.ContainsKey(b) || !seen.Add((round, b)))))
                throw new ArgumentException("Invalid Swiss participant or duplicate round appearance.", nameof(snapshots));

            if (b != null)
            {
                string? winner = result switch
                {
                    "player-a" or "no-show-b" => a,
                    "player-b" or "no-show-a" => b,
                    "double-no-show" or "draw" => null,
                    _ => throw new ArgumentException("Invalid Swiss result.", nameof(snapshots))
                };
                if (winner != null) checked { losses[winner == a ? b : a] += round * round; }

                // A pre-game removal may use the same winner code as a played game.
                // Count the award and loss, but do not create a fictitious opponent.
                string? direct = null;
                if (result is "player-a" or "player-b")
                {
                    switch (match.Evidence)
                    {
                        case Play.Confirmed: direct = winner; break;
                        case Play.NotPlayed:
                            game = game with { Result = winner == a ? "no-show-b" : "no-show-a" };
                            break;
                        default: review.Add(match.Id); break;
                    }
                }
                if (!encounters.TryAdd(Pair(a, b), direct))
                    throw new ArgumentException("Repeated Swiss pairing outside a replay.", nameof(snapshots));
            }
            else if (result != "bye")
                throw new ArgumentException("Only a bye can omit an opponent.", nameof(snapshots));
            games.Add(game);
        }

        // Unknown play changes the denominators of both layers. Do not infer an order.
        if (review.Count != 0) return new([], losses, review);
        var scores = Calculate(losses.Keys, games, throughRound);
        metrics = scores;
        var tiers = scores.GroupBy(x => (x.Value.Wins, x.Value.OpponentRate, x.Value.OpponentsOpponentRate),
                x => x.Key)
            .OrderByDescending(g => g.Key.Wins)
            .ThenByDescending(g => g.Key.OpponentRate)
            .ThenByDescending(g => g.Key.OpponentsOpponentRate);

        var groups = new List<Group>();
        int next = 1;
        void Add(IReadOnlySet<string> members, Decision reason)
        {
            groups.Add(new Group(next, members, reason));
            next += members.Count;
        }

        foreach (var tier in tiers)
        {
            var members = tier.ToArray();
            if (members.Length == 1)
            {
                Add(new HashSet<string> { members[0] }, Decision.Primary);
                continue;
            }
            // Decide this once per original tier. Never revisit direct play after splitting.
            if (members.Length == 2 &&
                encounters.GetValueOrDefault(Pair(members[0], members[1])) is { } winner)
            {
                Add(new HashSet<string> { winner }, Decision.HeadToHead);
                Add(new HashSet<string> { winner == members[0] ? members[1] : members[0] }, Decision.HeadToHead);
                continue;
            }
            foreach (var bucket in members.GroupBy(id => losses[id]).OrderByDescending(g => g.Key))
            {
                var tied = bucket.ToHashSet(StringComparer.Ordinal);
                Add(tied, tied.Count > 1 ? Decision.Tied : Decision.LossSquares);
            }
        }
        return new(groups, losses, review);
    }

    // Ordering the pair is only for symmetric lookup, never a ranking criterion.
    private static (string, string) Pair(string a, string b) => string.CompareOrdinal(a, b) < 0 ? (a, b) : (b, a);

    private static IEnumerable<Match> CurrentMatches(IReadOnlyList<Match> snapshots, int throughRound)
    {
        // A replay retains the match id. Index the newest attempt BEFORE filtering
        // out unfinished games so a waiting replay cancels the old loss immediately.
        var latest = new Dictionary<string, int>(snapshots.Count, StringComparer.Ordinal);
        for (int i = 0; i < snapshots.Count; ++i)
        {
            var row = snapshots[i];
            if (row.Game.Stage != "swiss" || row.Game.Round > throughRound) continue;
            if (string.IsNullOrWhiteSpace(row.Id) || row.Replay < 0)
                throw new ArgumentException("Invalid table id or replay number.", nameof(snapshots));
            if (!latest.TryGetValue(row.Id, out int previous) || row.Replay > snapshots[previous].Replay)
                latest[row.Id] = i;
        }

        // Validate against the final attempt, independent of which row appeared first.
        foreach (var row in snapshots)
        {
            if (row.Game.Stage != "swiss" || row.Game.Round > throughRound) continue;
            var current = snapshots[latest[row.Id]];
            if (row.Game.Round != current.Game.Round || row.Game.PlayerA != current.Game.PlayerA ||
                row.Game.PlayerB != current.Game.PlayerB || (row.Replay == current.Replay && row != current))
                throw new ArgumentException("Conflicting Swiss table snapshots.", nameof(snapshots));
        }
        foreach (var index in latest.Values)
            if (snapshots[index].Game.Status == "completed") yield return snapshots[index];
    }
}
