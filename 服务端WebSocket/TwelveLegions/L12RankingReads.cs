namespace TwelveLegions.Server;

internal sealed record L12RankingsResult(IReadOnlyList<L12RankedLeaderboardEntry> Players,
    L12RankedAnalyticsView Analytics, bool RangeLimited);

// A full candidate page is usable only when the last recorded row starts
// strictly before the boundary. Test-run rows are never coverage evidence.
internal readonly record struct L12RankingWindow(bool Rolling, DateTimeOffset Start, bool CapComplete)
{
    internal const int Limit = 20_000;

    internal static L12RankingWindow Measure(string? range, DateTimeOffset observedAt,
        IReadOnlyList<L12RankingMatch> recordedMatches)
    {
        var windowStart = observedAt.AddDays(range == "7d" ? -7 : -30);
        var capComplete = recordedMatches.Count < Limit
            || DateTimeOffset.TryParse(recordedMatches.LastOrDefault()?.StartedUtc, out var oldestStarted)
                && oldestStarted < windowStart;
        return new(range is "7d" or "30d", windowStart, capComplete);
    }

    internal bool IsLimited(bool rawWindowComplete) => Rolling && (!rawWindowComplete || !CapComplete);
}

internal sealed class L12RankingReads(L12PlatformStore platform,
    Func<int, Task<IReadOnlyList<L12RankingMatch>>> readMatches,
    Func<DateTimeOffset, Task<bool>> checkRawWindow, Func<DateTimeOffset> utcNow)
{
    internal async Task<L12RankingsResult> ReadAsync(string? faction, string? range, string? viewerId)
    {
        var recordedMatches = await readMatches(L12RankingWindow.Limit);
        var matches = recordedMatches.Concat(platform.TestRunAcceptanceRankedMatches())
            .DistinctBy(item => item.MatchId, StringComparer.OrdinalIgnoreCase).ToArray();
        var observedAt = utcNow();
        var window = L12RankingWindow.Measure(range, observedAt, recordedMatches);
        var rawWindowComplete = !window.Rolling || await checkRawWindow(window.Start);
        var rangeLimited = window.IsLimited(rawWindowComplete);
        var players = rangeLimited ? Array.Empty<L12RankedLeaderboardEntry>()
            : window.Rolling ? platform.RankedIntervalLeaderboard(matches, range!, faction, 50, viewerId, observedAt)
            : platform.RankedLeaderboard(faction, 50, viewerId);
        var analytics = platform.RankedAnalytics(rangeLimited ? [] : matches, range, observedAt);
        return new(players, analytics, rangeLimited);
    }
}
