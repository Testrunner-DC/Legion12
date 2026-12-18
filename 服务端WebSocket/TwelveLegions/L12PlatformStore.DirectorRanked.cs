using System.Threading;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Automatic selection has its own admin boundary, independent of single-room rights.
    internal bool CanDirectRankedRelay(string viewer)
    {
        var reads = Volatile.Read(ref _committedSessionActivity);
        return reads.Available && reads.CommittedTournaments is { Available: true } tournaments
            && tournaments.Accounts.TryGetValue(viewer, out var account) && account.Active && account.Admin;
    }

    // Compare only seats from eligible tables against one committed snapshot. Keep
    // leaderboard tie-breaks server-side and preserve directory order for placements.
    internal int BestRankedDirectorTable(IEnumerable<(string Left, string Right)> tables)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        var identity = committed.RankedIdentity;
        if (!committed.Available || identity is not { Available: true, Config: { } config }) return 0;

        (bool Unplaced, RankSortKey Key) Seat(string accountId)
        {
            if (!identity.Profiles.TryGetValue(accountId, out var row)
                || !SeasonIdsEqual(row.SeasonId, identity.CurrentSeasonId)
                || row.PlacementPlayed < config.PlacementMatches || string.IsNullOrWhiteSpace(row.Faction)
                || !identity.Accounts.TryGetValue(accountId, out var account) || !account.Active)
                return (true, default);
            return (false, new RankSortKey(row.SevenValue, row.HiddenRating, account.Username, row.SourceOrder));
        }

        return tables.Select((table, index) =>
        {
            var left = Seat(table.Left);
            var right = Seat(table.Right);
            return (Index: index, Priority: left.CompareTo(right) <= 0 ? (left, right) : (right, left));
        }).MinBy(entry => entry.Priority).Index;
    }
}
