namespace TwelveLegions.Server;

public sealed record L12TournamentSupplementView(string State, int Minutes, int Vacancies,
    DateTimeOffset? ClosesAt, DateTimeOffset? ServerTime, bool CanJoin);

public sealed partial class L12PlatformStore
{
    // A non-null window freezes ordinary check-in, even when full or expired.
    private sealed record SupplementWindow(long? EndTicks, int Seats)
    {
        [System.Text.Json.Serialization.JsonIgnore]
        public DateTimeOffset? Until => EndTicks is { } ticks ? new DateTimeOffset(ticks, TimeSpan.Zero) : null;
    }
    private static int DefaultSupplementMinutes(TournamentRow row) => row.OperationMode == "automated" ? 3 : 0;
    private static int SupplementMinutes(TournamentRow row) => row.SupplementMinutes ?? DefaultSupplementMinutes(row);
    private static int? ValidateSupplementMinutes(TournamentRow row, int? minutes)
    {
        var value = minutes ?? DefaultSupplementMinutes(row);
        if (value is < 0 or > 60 || value == 0 && row.OperationMode == "automated")
            throw new ArgumentException("补录时长应为 1 至 60 分钟，手动赛可选 0 由主办者结束");
        return value == DefaultSupplementMinutes(row) ? null : value;
    }

    private static bool MissingAtCheckIn(TournamentParticipantRow p)
        => !p.Removed && !p.Dropped && !p.Waitlisted && p.TournamentCheckedInAt is null;
    private static int AvailableSupplementSeats(TournamentRow row)
        => Math.Min(row.Participants.Count(MissingAtCheckIn), Math.Max(0, row.MaxPlayers -
            row.Participants.Count(p => !p.Removed && !p.Dropped && !p.Waitlisted && p.TournamentCheckedInAt is not null)));
    private static bool IsSupplementOpen(TournamentRow row, DateTimeOffset now)
        => row.Status == "registration" && row.Phase == "pre-check-in"
            && row.Supplement is { Seats: > 0 } window && (window.Until is null || now < window.Until);

    private bool CanJoinSupplement(TournamentRow row, L12AccountView actor, DateTimeOffset now)
        => L12Authorization.HasPermission(actor, L12Permission.TournamentsRegister)
            && !row.RegistrationBans.Any(b => b.AccountId == actor.Id && b.LiftedAt is null)
            && !row.Participants.Any(p => p.AccountId == actor.Id && (!p.Waitlisted || p.Removed || p.Dropped))
            && (row.ReputationRuleVersion != TournamentReputationRuleVersion ||
                ProjectTournamentReputation(AccountById(actor.Id)?.TournamentReputation, now).Score >= 60);

    private L12TournamentSupplementView? SupplementView(TournamentRow row, L12AccountView? viewer)
    {
        if (row.Status != "registration") return null;
        var now = DateTimeOffset.UtcNow;
        var minutes = SupplementMinutes(row);
        if (row.Supplement is null)
            return viewer is null ? null : new("ready", minutes, AvailableSupplementSeats(row), null, null, false);
        if (!IsSupplementOpen(row, now)) return new("closed", minutes, 0, row.Supplement.Until, null, false);
        return new("open", minutes, row.Supplement.Seats, row.Supplement.Until, now,
            viewer is not null && CanJoinSupplement(row, viewer, now));
    }

    private static void BeginSupplement(TournamentRow row, int minutes, DateTimeOffset now)
    {
        if (row.Status != "registration" || row.Phase != "pre-check-in" || row.Rounds.Count != 0
            || row.Supplement is not null)
            throw new L12TournamentVersionConflictException("仅能在赛前签到结束时开放一次补录");
        var count = AvailableSupplementSeats(row);
        if (count == 0) throw new L12TournamentVersionConflictException("没有未出席者留下的空位");
        row.SupplementMinutes = ValidateSupplementMinutes(row, minutes);
        row.RegistrationOpen = false;
        foreach (var p in row.Participants.Where(MissingAtCheckIn))
        {
            p.Dropped = true;
            p.MissedCheckIn = true;
            p.CheckedIn = false;
        }
        row.Supplement = new(minutes == 0 ? null : now.AddMinutes(minutes).UtcTicks, count);
        if (row.OperationMode == "automated") row.NextAutomaticActionAt = row.Supplement.Until;
    }

    public L12TournamentView SetTournamentSupplement(L12AccountView actor, string id, bool open,
        int? minutes, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(id, expectedVersion);
            RequireOrganizerOrGlobalManager(actor, row);
            if (row.OperationMode != "managed")
                throw new L12TournamentVersionConflictException("自动赛按设定的补录时长推进");
            var reason = RequireText(context.Reason, "补录操作理由", 200);
            return Mutate(actor, row, open ? "supplement-open" : "supplement-close", id,
                context with { Reason = reason }, apply, working =>
                {
                    var now = DateTimeOffset.UtcNow;
                    if (open) BeginSupplement(working, minutes ?? SupplementMinutes(working), now);
                    else
                    {
                        if (!IsSupplementOpen(working, now))
                            throw new L12TournamentVersionConflictException("当前没有开放中的补录");
                        // Closing the clock does not fill an unclaimed seat. Preserve the unused count for reporting.
                        working.Supplement = new(now.UtcTicks, working.Supplement!.Seats);
                    }
                });
        }
    }

    public L12TournamentView JoinTournamentSupplement(L12AccountView actor, string id,
        L12TournamentPreCheckInPayload payload, long expectedVersion, L12AdminAuditContext context, bool apply)
    {
        lock (_gate)
        {
            var row = RequireTournament(id, expectedVersion);
            EnsurePermission(actor, L12Permission.TournamentsRegister);
            RequireActiveTournamentAccount(actor);
            var now = DateTimeOffset.UtcNow;
            if (!IsSupplementOpen(row, now)) throw new L12TournamentVersionConflictException("补录尚未开始、已满或已截止");
            if (!CanJoinSupplement(row, actor, now)) throw new L12TournamentScopeException("当前账号不符合本场补录条件");
            // Supplementary entries always select a saved deck. Never fall back to legacy code-only check-in.
            if (string.IsNullOrWhiteSpace(payload.DeckId)) throw new ArgumentException("补录时请选择本人已保存的牌库");
            var prior = row.Participants.FirstOrDefault(p => p.AccountId == actor.Id);
            var snapshot = prior?.Deck.LockedAt is not null ? prior.Deck : ResolveTournamentDeckSnapshot(actor.Id, row.Rules, payload);
            if (prior?.Deck.LockedAt is not null && snapshot.SourceDeckId != payload.DeckId)
                throw new L12TournamentVersionConflictException("请使用此前已锁定的参赛牌库");
            if (string.IsNullOrWhiteSpace(snapshot.Hash)) throw new ArgumentException("补录需要有效的参赛牌库");
            return Mutate(actor, row, "supplement-join", actor.Id, context, apply, working =>
            {
                var accepted = DateTimeOffset.UtcNow;
                if (!IsSupplementOpen(working, accepted) ||
                    working.Participants.Count(p => !p.Removed && !p.Dropped && !p.Waitlisted) >= working.MaxPlayers)
                    throw new L12TournamentVersionConflictException("补录已满或已截止");
                var seat = working.Participants.FirstOrDefault(p => p.AccountId == actor.Id);
                if (seat is null)
                {
                    seat = new() { AccountId = actor.Id, Seed = working.Participants.Count + 1 };
                    working.Participants.Add(seat);
                }
                if (seat.Deck.LockedAt is null)
                {
                    snapshot.LockedAt = accepted;
                    seat.Deck = snapshot;
                }
                seat.Waitlisted = false;
                seat.WaitlistPosition = null;
                seat.TournamentCheckedInAt = accepted;
                var window = working.Supplement!;
                working.Supplement = window with { Seats = window.Seats - 1 };
                if (window.Seats == 1 && working.OperationMode == "automated") working.NextAutomaticActionAt = accepted;
            });
        }
    }
}
