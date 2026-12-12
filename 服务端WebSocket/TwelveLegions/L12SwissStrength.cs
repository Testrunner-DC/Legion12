using System.Numerics;

namespace TwelveLegions.Server;

// Side-effect-free candidate metrics only. Supply the full roster (including drops)
// and one current result per table, never a viewer-filtered list or an event log.
internal static class L12SwissStrength
{
    internal readonly record struct Table(int Round, string Stage, string Status,
        string PlayerA, string? PlayerB, string? Result);

    internal readonly record struct Score(int Wins, int Played, Rate WinRate,
        Rate OpponentRate, Rate OpponentsOpponentRate);

    // Fractions are canonical so both equality and ordering are independent of
    // the summation order. The second average can have a large common denominator.
    internal readonly record struct Rate : IComparable<Rate>
    {
        public BigInteger Numerator { get; }
        public BigInteger Denominator { get; }

        internal Rate(BigInteger numerator, BigInteger denominator)
        {
            if (denominator <= 0) throw new ArgumentOutOfRangeException(nameof(denominator));
            var gcd = BigInteger.GreatestCommonDivisor(numerator, denominator);
            Numerator = numerator / gcd;
            Denominator = denominator / gcd;
        }

        public int CompareTo(Rate other)
            => (Numerator * other.Denominator).CompareTo(other.Numerator * Denominator);
    }

    private static readonly Rate Floor = new(1, 3);

    private sealed class Player
    {
        public int AwardedWins;
        public int PlayedWins;
        public readonly List<Player> Opponents = [];
        public Rate WinRate;
        public Rate OpponentRate;
    }

    internal static IReadOnlyDictionary<string, Score> Calculate(IEnumerable<string> participantIds,
        IEnumerable<Table> tables, int throughRound)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(throughRound);
        var players = participantIds.ToDictionary(id => id, _ => new Player(), StringComparer.Ordinal);
        foreach (var table in tables)
        {
            if (table.Stage != "swiss" || table.Round > throughRound || table.Status != "completed") continue;
            if (table.Round < 1 || !players.TryGetValue(table.PlayerA, out var a))
                throw new ArgumentException("Invalid Swiss round or player A.", nameof(tables));
            if (table.PlayerB is null && table.Result == "bye")
            {
                a.AwardedWins++;
                continue;
            }
            if (table.PlayerB is null || !players.TryGetValue(table.PlayerB, out var b) || a == b)
                throw new ArgumentException("Invalid Swiss opponent.", nameof(tables));

            // Preserve the standings win for a no-show without giving either
            // player an appearance or opponent in the strength calculation.
            switch (table.Result)
            {
                case "no-show-a": b.AwardedWins++; continue;
                case "no-show-b": a.AwardedWins++; continue;
                case "double-no-show": continue;
                case "player-a": a.PlayedWins++; break;
                case "player-b": b.PlayedWins++; break;
                case "draw": break;
                default: throw new ArgumentException("Unknown completed Swiss result.", nameof(tables));
            }
            a.Opponents.Add(b);
            b.Opponents.Add(a);
        }

        // Freeze each layer for everyone before any player consumes it.
        foreach (var player in players.Values)
        {
            int played = player.Opponents.Count;
            player.WinRate = player.PlayedWins * 3L <= played ? Floor : new Rate(player.PlayedWins, played);
        }
        foreach (var player in players.Values)
            player.OpponentRate = Average(player.Opponents, static p => p.WinRate);

        var result = new Dictionary<string, Score>(players.Count, StringComparer.Ordinal);
        foreach (var (id, player) in players)
            result.Add(id, new Score(player.PlayedWins + player.AwardedWins, player.Opponents.Count,
                player.WinRate, player.OpponentRate, Average(player.Opponents, static p => p.OpponentRate)));
        return result;
    }

    private static Rate Average(List<Player> opponents, Func<Player, Rate> select)
    {
        if (opponents.Count == 0) return Floor;
        var sum = new Rate(0, 1);
        foreach (var opponent in opponents)
        {
            var rate = select(opponent);
            sum = new Rate(sum.Numerator * rate.Denominator + rate.Numerator * sum.Denominator,
                sum.Denominator * rate.Denominator);
        }
        return new Rate(sum.Numerator, sum.Denominator * opponents.Count);
    }
}
