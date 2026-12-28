namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    internal static readonly TimeSpan BugReplayEvidenceMaximumAge = TimeSpan.FromDays(7);

    internal bool TournamentReplayMayExpire(string tournamentId, DateTimeOffset now)
    {
        var pins = Environment.GetEnvironmentVariable("L12_PINNED_TOURNAMENT_IDS");
        if (pins?.Split(',', StringSplitOptions.TrimEntries).Contains(tournamentId, StringComparer.OrdinalIgnoreCase) == true)
            return false;
        lock (_gate)
        {
            var row = _data.Tournaments.SingleOrDefault(t => t.Id == tournamentId);
            return row is { Status: "completed", CompletedAt: { } completed }
                && completed > DateTimeOffset.UnixEpoch && completed < now.AddDays(-30)
                && !row.JudgeCases.Any(BlocksProgress);
        }
    }

    // Only identifiers are copied: no report text, histories or player data in maintenance caches.
    internal L12ReplayEvidenceReferences UnresolvedReplayEvidence()
        => ReplayEvidenceAt(DateTimeOffset.UtcNow);

    internal L12ReplayEvidenceReferences ReplayEvidenceAt(DateTimeOffset utcNow)
    {
        lock (_gate)
        {
            var cutoff = utcNow.ToUniversalTime().Subtract(BugReplayEvidenceMaximumAge);
            var matches = new HashSet<string>(StringComparer.Ordinal);
            var rooms = new HashSet<string>(StringComparer.Ordinal);
            foreach (var matchId in RankedIntegrityProtectedMatchIds()) Add(matches, matchId);
            foreach (var report in _data.BugReports)
            {
                // Only explicit top-level bindings are trustworthy. Keep them through the
                // investigation and for the following two weeks, including a reopened case.
                if (report.Status is "closed" or "resolved"
                    && report.UpdatedAt > DateTimeOffset.UnixEpoch
                    && report.UpdatedAt < utcNow.AddDays(-14)) continue;
                Add(matches, report.MatchId);
                Add(rooms, report.RoomCode);
            }
            foreach (var report in _data.PlayerMatchReports.Where(row => row.Status == "reviewing"
                         && row.CreatedAt.ToUniversalTime() >= cutoff))
            {
                Add(matches, report.MatchId);
                Add(rooms, report.RoomCode);
            }
            foreach (var request in _data.MatchDrawRequests.Where(row => row.AdminStatus == "reviewing"
                         && row.RequestedAt.ToUniversalTime() >= cutoff))
            {
                Add(matches, request.MatchId);
                Add(rooms, request.RoomCode);
            }
            return new L12ReplayEvidenceReferences(matches.ToArray(), rooms.ToArray());
        }

        static void Add(HashSet<string> target, params string?[] values)
        {
            foreach (var value in values)
                if (!string.IsNullOrWhiteSpace(value)) target.Add(value.Trim());
        }
    }
}
