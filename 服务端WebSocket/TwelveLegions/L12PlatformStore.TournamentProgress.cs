namespace TwelveLegions.Server;

// Query projection only. Never serialize a clock, a player's eligibility or a new
// ranking copy into a shared notice, a list response or a command receipt.
public sealed record L12TournamentProgress(bool OfficialRates, bool BetweenRoundDrop, bool Automatic,
    int Round, int Remaining, int Paused, int UnderReview, bool RankingReview,
    DateTimeOffset? WithdrawalUntil, DateTimeOffset? PreparationUntil, DateTimeOffset? ServerNow,
    int? WithdrawalCost);

public sealed partial class L12PlatformStore
{
    private static bool HasNextSwissPairing(TournamentRow row, TournamentRoundRow round) =>
        row.Status == "running" && row.BetweenRoundDrop && round.Stage == "swiss" &&
        row.SwissClosure is null && (round.Number < row.SwissRounds || row.Format == "swiss-cut");

    private static DateTimeOffset? WithdrawalDeadline(TournamentRow row, TournamentRoundRow round) =>
        row.OperationMode == "automated" && HasNextSwissPairing(row, round) && round.Status == "completed"
            ? round.StandingsCapturedAt?.AddMinutes(1) : null;

    private static bool MayWithdraw(TournamentRow row, TournamentParticipantRow p, DateTimeOffset now)
    {
        var round = row.Rounds.LastOrDefault();
        if (round is null || !HasNextSwissPairing(row, round) || p.Dropped || p.Removed || p.Waitlisted ||
            p.Eliminated || p.TournamentCheckedInAt is null || round.Status is not ("running" or "completed") ||
            round.Status == "completed" && round.StandingsCapturedAt is null ||
            WithdrawalDeadline(row, round) is { } deadline && now >= deadline) return false;
        bool MyTable(TournamentMatchRow match) => match.PlayerAAccountId == p.AccountId || match.PlayerBAccountId == p.AccountId;
        return round.Matches.Any(m => MyTable(m) && m.Status == "completed" && m.Result is not null)
            && !row.JudgeCases.Any(c => BlocksProgress(c) &&
                row.Rounds.Any(r => r.Matches.Any(m => m.Id == c.MatchId && MyTable(m))));
    }

    private int WithdrawalCost(TournamentRow row, string accountId, DateTimeOffset now)
    {
        if (row.ReputationRuleVersion != TournamentReputationRuleVersion ||
            row.CheckInStart is not { } start || now < start.EffectiveAt ||
            row.Postponements.Any(p => p.CreatedAt >= start.EffectiveAt && p.CreatedAt <= now && now < p.NewStartAt))
            return 0;
        var state = AccountById(accountId)?.TournamentReputation;
        var prior = state?.Events.Where(e => e.TournamentId == row.Id && e.RecordedAt <= now).ToArray() ?? [];
        var revoked = prior.Where(e => e.Kind == "revoke").Select(e => e.RevokesEventId).ToHashSet();
        var penalty = prior.Where(e => !revoked.Contains(e.Id)).Select(e => e.Penalty).DefaultIfEmpty().Max();
        return Math.Min(ProjectTournamentReputation(state, now).Score, Math.Max(0, 10 - penalty));
    }

    private L12TournamentProgress Progress(TournamentRow row, string? viewer)
    {
        var now = DateTimeOffset.UtcNow;
        var round = row.Rounds.LastOrDefault();
        var player = viewer is null ? null : row.Participants.FirstOrDefault(p => p.AccountId == viewer);
        var disputes = row.JudgeCases.Where(BlocksProgress).Select(c => c.MatchId).ToHashSet();
        var withdrawal = round is null ? null : WithdrawalDeadline(row, round);
        var preparation = row.OperationMode == "automated" && row.Status == "running" &&
            round?.Status == "checkin" && disputes.Count == 0 ? row.NextAutomaticActionAt : null;
        return new(row.SwissRankingVersion == 1, row.BetweenRoundDrop, row.OperationMode == "automated",
            round?.Number ?? 0, round?.Matches.Count(m => m.Status != "completed" && m.PlayerBAccountId != null) ?? 0,
            round?.Matches.Count(m => (round.Paused || m.Paused) && m.Status != "completed" && m.PlayerBAccountId != null) ?? 0,
            disputes.Count, row.SwissRankingVersion is not null && row.Rounds.Any(r => r.Stage == "swiss" &&
                r.Status == "completed" && (r.StandingsCapturedAt is null || r.Standings.Count == 0)),
            withdrawal, preparation, withdrawal is not null || preparation is not null ? now : null,
            player is not null && MayWithdraw(row, player, now) ? WithdrawalCost(row, player.AccountId, now) : null);
    }
}
