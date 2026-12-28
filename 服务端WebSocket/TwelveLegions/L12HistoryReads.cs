namespace TwelveLegions.Server;

// The read delegates are bound once at the composition root. Neither the
// recorder nor its test doubles receive an authorization string or a session.
internal sealed class L12HistoryReads(L12PlatformStore platform,
    Func<L12PlayerStatisticsQuery, CancellationToken, Task<L12PlayerStatisticsView>> readPlayer,
    Func<L12FriendHistoryQuery, string, CancellationToken, Task<L12FriendHistoryView>> readFriend)
{
    internal async Task<L12PlayerStatisticsView> OwnAsync(string accountId, string username,
        string? range, CancellationToken cancellationToken)
    {
        var query = new L12PlayerStatisticsQuery(accountId, username, range ?? "season",
            platform.CaptureStatisticsScope());
        var recorded = await readPlayer(query, cancellationToken);
        return platform.MergeTestRunAcceptanceStatistics(accountId, recorded);
    }

    internal async Task<(string Status, L12FriendHistoryView? Value)> FriendAsync(
        string authorization, L12FriendHistoryReadLease lease, string range, CancellationToken cancellationToken)
    {
        var history = await readFriend(lease.Query, range, cancellationToken);
        var stats = platform.MergeTestRunAcceptanceStatistics(lease.Query.TargetId, history.Statistics);
        var status = platform.RevalidateFriendHistoryRead(authorization, lease);
        if (status != "available") return (status, null);
        // The friend projection never exposes even an empty personal deck list.
        if (stats.Decks is not null) stats = stats with { Decks = null };
        return (status, history with { Statistics = stats });
    }
}
