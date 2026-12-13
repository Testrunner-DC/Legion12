namespace TwelveLegions.Server;

// A bounded, permission-scoped aggregate. No account identifiers, even in the return cohort.
public sealed record L12TournamentRatio(int Count, int Total)
{
    public double? Rate => Total == 0 ? null : (double)Count / Total;
}
public sealed record L12TournamentWait(int Observed, int Missing, double? MedianSeconds, double? P90Seconds);
public sealed record L12TournamentParticipation(
    DateTimeOffset FromUtc, DateTimeOffset UntilUtc, int Started, int Canceled, int PendingStart,
    int MissingStartDateAllTime, int UnknownRoster, int AttendanceSampleEvents,
    L12TournamentRatio OriginalAttendance, int RegistrationWithdrawals, int RegistrationAbsences,
    int Supplemented, int Attended, L12TournamentRatio FirstGame, int StartedTableOnly,
    L12TournamentRatio Finished, int PendingFinish, int DisputedEvents, int Withdrawn, int Removed, int Absent,
    L12TournamentRatio RepeatWithin30Days, int ImmatureAccounts, L12TournamentWait FirstWait,
    L12TournamentWait BetweenGames, int ManualActions, double? ActionsPer100Events);

public sealed partial class L12PlatformStore
{
    public L12TournamentParticipation TournamentParticipation(L12AccountView actor, int offsetDays = 0)
        => TournamentParticipationAt(actor, DateTimeOffset.UtcNow, offsetDays);

    internal L12TournamentParticipation TournamentParticipationAt(L12AccountView actor, DateTimeOffset now, int offsetDays)
    {
        if (offsetDays is < 0 or > 365) throw new ArgumentOutOfRangeException(nameof(offsetDays));
        var until = new DateTimeOffset(now.UtcDateTime.Date, TimeSpan.Zero).AddDays(-offsetDays);
        var from = until.AddDays(-30);
        bool InPeriod(DateTimeOffset? time) => time >= from && time < until;
        int started = 0, canceled = 0, pendingStart = 0, missingDate = 0, unknown = 0,
            original = 0, checkIns = 0, beforeStart = 0, missed = 0, joined = 0, attendees = 0,
            played = 0, onlyTable = 0, finished = 0, pending = 0, disputed = 0, withdrawals = 0,
            removed = 0, absent = 0, actions = 0, missingFirst = 0, missingBetween = 0;
        var first = new List<double>();
        var between = new List<double>();
        var visits = new Dictionary<string, List<DateTimeOffset>>(StringComparer.Ordinal);
        static void Wait(List<double> samples, ref int missing, DateTimeOffset? a, DateTimeOffset? b)
        {
            if (a is null || b is null || a > b) { missing++; return; }
            samples.Add((b.Value - a.Value).TotalSeconds);
        }
        static L12TournamentWait Summary(List<double> samples, int missing)
        {
            samples.Sort();
            var n = samples.Count;
            if (n == 0) return new(0, missing, null, null);
            return new(n, missing, (samples[(n - 1) / 2] + samples[n / 2]) / 2, samples[(int)Math.Ceiling(n * .9) - 1]);
        }

        lock (_gate)
        {
            EnsurePermission(actor, L12Permission.TournamentsManage);
            foreach (var row in _data.Tournaments)
            {
                if (row.Status == "canceled") { if (InPeriod(row.CanceledAt)) canceled++; continue; }
                var round = row.Rounds.FirstOrDefault();
                if (row.Status == "registration" || round?.Status == "checkin" && round.StartedAt is null)
                {
                    if (InPeriod(row.StartAt ?? row.CreatedAt)) pendingStart++;
                    continue;
                }
                if (round?.StartedAt is not { } start) { missingDate++; continue; }
                if (start < from || start >= until.AddDays(30) || start > now) continue;
                var seated = round.Matches.SelectMany(m => new[] { m.PlayerAAccountId, m.PlayerBAccountId })
                    .Where(id => !string.IsNullOrEmpty(id)).Select(id => id!).ToHashSet(StringComparer.Ordinal);
                foreach (var id in seated)
                {
                    if (!visits.TryGetValue(id, out var dates)) visits.Add(id, dates = []);
                    dates.Add(start);
                }
                if (!InPeriod(start)) continue;
                started++;
                var cases = row.JudgeCases.Any(BlocksProgress);
                if (cases) disputed++;
                var missingRoster = row.LegacySourceId is not null || row.ReputationRuleVersion != TournamentReputationRuleVersion ||
                    seated.Count == 0 || row.Supplement is not null && row.Supplement.Seats == 0 &&
                    row.OperationMode == "managed" && row.Supplement.EndTicks.HasValue && !row.BetweenRoundDrop;
                var noShows = 0;
                var registrationExits = 0;
                foreach (var p in row.Participants.Where(p => !p.Waitlisted && !seated.Contains(p.AccountId)))
                {
                    if (p.MissedCheckIn) { noShows++; continue; }
                    if (p.Removed) continue;
                    var facts = AccountById(p.AccountId)?.TournamentReputation?.Events
                        .Where(e => e.TournamentId == row.Id && e.EffectiveAt <= start).ToArray() ?? [];
                    if (facts.Any(e => e.Source?.Kind == "registration-no-show")) noShows++;
                    else if (facts.Any(e => e.Kind == "withdrawal")) registrationExits++;
                    else missingRoster = true;
                }
                var filled = row.Supplement is null ? 0 : row.Participants.Count(p => p.MissedCheckIn) - row.Supplement.Seats;
                if (missingRoster || filled < 0 || filled > seated.Count) unknown++;
                else
                {
                    original += seated.Count - filled + noShows;
                    checkIns += seated.Count - filled;
                    joined += filled;
                    missed += noShows;
                    beforeStart += registrationExits;
                }
                attendees += seated.Count;
                var games = new Dictionary<string, List<TournamentMatchRow>>(StringComparer.Ordinal);
                var tableStarts = new HashSet<string>(StringComparer.Ordinal);
                foreach (var r in row.Rounds)
                foreach (var m in r.Matches)
                {
                    actions += m.Rulings.Count(a => a.ActorId != "tournament-automation" &&
                        a.Kind is "result" or "penalty" or "no-show" or "resume" or "time-extension");
                    actions += m.Events.Count(e => e.Kind == "rematch");
                    if (m.PlayerBAccountId is not { } b) continue;
                    var confirmed = PlayEvidence(m) == L12SwissRanking.Play.Confirmed;
                    foreach (var id in new[] { m.PlayerAAccountId, b })
                    {
                        if (m.StartedAt != null) tableStarts.Add(id);
                        if (!confirmed) continue;
                        if (!games.TryGetValue(id, out var list)) games.Add(id, list = []);
                        list.Add(m);
                    }
                }
                foreach (var p in row.Participants.Where(p => seated.Contains(p.AccountId)))
                {
                    if (p.Removed) removed++;
                    else if (p.AutomaticDropMatchId is not null) absent++;
                    else if (p.Dropped) withdrawals++;
                    if (!games.TryGetValue(p.AccountId, out var list))
                    {
                        if (tableStarts.Contains(p.AccountId)) onlyTable++;
                        continue;
                    }
                    played++;
                    if (cases || row.Status != "completed") pending++;
                    else if (!p.Dropped && !p.Removed) finished++;
                    Wait(first, ref missingFirst, p.TournamentCheckedInAt, list[0].StartedAt);
                    for (var i = 1; i < list.Count; i++)
                    {
                        var previous = list[i-1];
                        var last = previous.Events.LastOrDefault(e => e.ActorId == "game-engine" &&
                            e.RecordedMatchId == previous.RecordedMatchId && e.Kind is "game-result" or "game-result-after-ruling");
                        Wait(between, ref missingBetween, last?.CreatedAt, list[i].StartedAt);
                    }
                }
            }
        }

        int mature = 0, returned = 0, immature = 0;
        foreach (var dates in visits.Values)
        {
            var firstDate = dates.Min();
            if (!InPeriod(firstDate)) continue;
            var deadline = firstDate.AddDays(30);
            if (deadline > now) { immature++; continue; }
            mature++;
            if (dates.Any(d => d > firstDate && d <= deadline)) returned++;
        }
        return new(from, until, started, canceled, pendingStart, missingDate, unknown, started - unknown,
            new(checkIns, original), beforeStart, missed, joined, attendees, new(played, attendees), onlyTable,
            new(finished, played - pending), pending, disputed, withdrawals, removed, absent,
            new(returned, mature), immature, Summary(first, missingFirst), Summary(between, missingBetween),
            actions, started == 0 ? null : actions * 100d / started);
    }
}
