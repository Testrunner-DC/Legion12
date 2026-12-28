namespace TwelveLegions.Server;

// The SQL layer supplies newest rows first. Only the account-owned query can
// add a deck breakdown. A shared summary never reads usernames or deck names.
internal readonly record struct L12StatisticsWindow(string Range, DateTimeOffset? FromUtc,
    DateTimeOffset? UntilUtc, string? SeasonId)
{
    internal static L12StatisticsWindow ForPlayer(string range, L12SeasonConfig? currentSeason, DateTimeOffset now)
    {
        var normalized = string.IsNullOrWhiteSpace(range) ? "all" : range.Trim().ToLowerInvariant();
        if (normalized == "all") return new(normalized, null, null, null);
        if (normalized == "season" && string.IsNullOrWhiteSpace(currentSeason?.Id))
            throw new ArgumentException("当前赛季定义不可用", nameof(currentSeason));
        if (!SupportsHistory(normalized)) throw new ArgumentException(InvalidRange, nameof(range));
        return Bounded(normalized, currentSeason, now);
    }

    internal const string InvalidRange = "战绩时间范围只支持 7d、30d 或 season";
    internal static bool SupportsHistory(string range) => range is "7d" or "30d" or "season";

    internal static L12StatisticsWindow ForFriend(string range, L12SeasonConfig season, DateTimeOffset now)
    {
        if (!SupportsHistory(range)) throw new ArgumentException(InvalidRange);
        if (range == "season" && string.IsNullOrWhiteSpace(season.Id))
            throw new ArgumentException("当前赛季定义不可用");
        return Bounded(range, season, now);
    }

    private static L12StatisticsWindow Bounded(string range, L12SeasonConfig? season, DateTimeOffset now)
    {
        if (range == "7d") return new(range, now.AddDays(-7), now, null);
        if (range == "30d") return new(range, now.AddDays(-30), now, null);
        var end = season!.EndsAt?.ToUniversalTime();
        return new(range, season.StartsAt?.ToUniversalTime(), end.HasValue && end.Value < now ? end : now, season.Id);
    }
}

internal readonly record struct L12StatOutcome(int PlayerIndex, int? Winner, int? FirstPlayer, bool Ranked);

internal sealed class L12StatTotals
{
    private readonly MutableStatLine _overall = new();
    private readonly MutableStatLine _ranked = new();
    internal L12PlayerStatLine Overall => _overall.View();
    internal L12PlayerStatLine Ranked => _ranked.View();

    internal void Add(L12StatOutcome result)
    {
        _overall.Add(result.PlayerIndex, result.Winner, result.FirstPlayer);
        if (result.Ranked) _ranked.Add(result.PlayerIndex, result.Winner, result.FirstPlayer);
    }

    private sealed class MutableStatLine
    {
        public int Games;
        public int Wins;
        public int Losses;
        public int Draws;
        public int FirstGames;
        public int FirstWins;
        public int SecondGames;
        public int SecondWins;

        public void Add(int playerIndex, int? winner, int? firstPlayer)
        {
            Games++;
            if (winner == playerIndex) Wins++;
            else if (winner is 0 or 1) Losses++;
            else Draws++;
            if (firstPlayer == playerIndex) { FirstGames++; if (winner == playerIndex) FirstWins++; }
            else if (firstPlayer is 0 or 1) { SecondGames++; if (winner == playerIndex) SecondWins++; }
        }

        public L12PlayerStatLine View() => new(Games, Wins, Losses, Draws, FirstGames, FirstWins, SecondGames, SecondWins);
    }
}

internal sealed class L12StatisticsSummary
{
    private readonly L12StatTotals _totals = new();
    private readonly Dictionary<string, (string Name, L12StatTotals Totals)> _masters = new(StringComparer.OrdinalIgnoreCase);
    private DateTimeOffset? _updatedAt;

    // The readers are ordered newest first. Stop materializing this column
    // only after the first parseable timestamp has been seen.
    internal bool NeedsTimestamp => !_updatedAt.HasValue;

    internal string? Add(L12StatOutcome result, string? endedUtc, string masterId, string masterName)
    {
        if (!_updatedAt.HasValue && DateTimeOffset.TryParse(endedUtc, out var parsed)) _updatedAt = parsed;
        _totals.Add(result);
        if (string.IsNullOrWhiteSpace(masterId)) return null;
        if (!_masters.TryGetValue(masterId, out var master))
        {
            master = (string.IsNullOrWhiteSpace(masterName) ? masterId : masterName, new());
            _masters.Add(masterId, master);
        }
        master.Totals.Add(result);
        return master.Name;
    }

    internal L12PlayerStatisticsView View(L12StatisticsWindow window,
        IReadOnlyList<L12PlayerDeckStatistics>? decks = null) =>
        new(_totals.Overall, _totals.Ranked,
            _masters.Select(pair => new L12PlayerMasterStatistics(pair.Key, pair.Value.Name,
                    pair.Value.Totals.Overall, pair.Value.Totals.Ranked))
                .OrderByDescending(item => item.Ranked.Games).ThenByDescending(item => item.Overall.Games).ToArray(),
            _updatedAt, window.Range, window.FromUtc, window.UntilUtc, window.SeasonId, decks);
}
