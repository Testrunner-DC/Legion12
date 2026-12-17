using System.Collections.Frozen;
using System.Collections.Immutable;

namespace TwelveLegions.Server;

internal sealed record L12TournamentRoomAccess(
    string TournamentId,
    string TournamentCode,
    string MatchId,
    string RoomCode,
    bool CanPlay,
    bool CanSpectate,
    bool CanRefereeView,
    bool CanDirect);

public sealed partial class L12PlatformStore
{
    internal Action<string>? TournamentDeckPayloadReadObserver { get; set; }

    private sealed record CommittedTournamentAccount(bool Active, bool CanGloballyAccess, bool Admin,
        bool DirectorEligible);

    // Global tournament management and referee permissions never follow from eligibility.
    // Preserve the host's existing local access. New cross-event access is public only.
    private static bool CanDirectTournament(bool admin, bool organizer, bool eligible, bool isPublic)
        => admin || organizer || (eligible && isPublic);

    private static bool DirectorEligible(AccountRow row)
        => TournamentEligibilityAllows(row.Role, row.TournamentEligibility?.Status);

    private sealed record CommittedTournamentLookup(
        int SourceOrder,
        string TournamentId,
        FrozenSet<string> MatchIds);

    private sealed record CommittedTournamentPlayer(
        string AccountId,
        string Username,
        string DeckName,
        string MasterId,
        NormalizedDeckPayload Payload,
        FrozenDictionary<string, string> AlternateArtSelections,
        string? PublicationId,
        int? PublicationVersion,
        string DeckHash);

    private sealed record CommittedTournamentPlayerPreparation(
        CommittedTournamentPlayer? Player,
        string? Failure);

    // Immutable decoded content only. Eligibility, identity, permissions and
    // assignments are always rebuilt from this preparation's current data.
    private sealed record CommittedTournamentPayload(CompactDeckPayloadFact Fact,
        NormalizedDeckPayload Payload, bool HasRequiredZones);

    private sealed record CommittedTournamentAssignment(
        string TournamentId,
        string TournamentCode,
        string MatchId,
        string RoomCode,
        string PlayerAAccountId,
        string? PlayerBAccountId,
        CommittedTournamentPlayer? PlayerA,
        CommittedTournamentPlayer? PlayerB,
        L12OperationsPolicySnapshot Policy,
        string DisasterMode,
        string RulesHash,
        L12RankedTimeControlConfig TimeControl,
        DateTimeOffset? Deadline,
        bool Paused,
        string? PauseReason,
        string? Failure)
    {
        public string Organizer { get; init; } = string.Empty;
        public string Name { get; init; } = string.Empty;
        public int Round { get; init; }
        public int Table { get; init; }
        public bool Completed { get; init; }
        public bool PublicSpectating { get; init; }
    }

    private sealed record CommittedRunningTournamentMatch(
        CommittedTournamentAssignment Assignment,
        FrozenSet<string> IneligibleParticipantIds,
        FrozenSet<string> StaffAccountIds);

    private sealed record CommittedTournamentReads(
        bool Available,
        FrozenDictionary<string, CommittedTournamentAccount> Accounts,
        FrozenDictionary<string, CommittedTournamentLookup> TournamentsById,
        FrozenDictionary<string, CommittedTournamentLookup> TournamentsByCode,
        FrozenDictionary<(string TournamentId, string MatchId), CommittedRunningTournamentMatch> RunningMatches,
        FrozenDictionary<string, CommittedTournamentAssignment> AssignmentsByRoom)
    {
        public FrozenDictionary<string, CommittedTournamentPayload> ValidatedPayloads { get; init; }
            = FrozenDictionary<string, CommittedTournamentPayload>.Empty;
    }

    private static readonly CommittedTournamentReads UnavailableTournamentReads = new(false,
        FrozenDictionary<string, CommittedTournamentAccount>.Empty,
        FrozenDictionary<string, CommittedTournamentLookup>.Empty,
        FrozenDictionary<string, CommittedTournamentLookup>.Empty,
        FrozenDictionary<(string, string), CommittedRunningTournamentMatch>.Empty,
        FrozenDictionary<string, CommittedTournamentAssignment>.Empty);

    private CommittedTournamentReads PrepareCommittedTournamentReads(DataFile data)
    {
        StorageFailureInjector?.Invoke("before-tournament-read-index-build");
        if (data.OperationsConfig is not
            {
                Season: not null, DisasterPool: { CardIds: not null }, CardRestrictions: not null,
                DefaultPresetDeckIds: not null, DefaultRoomConfig: not null, MatchModes: not null,
                FeatureFlags: not null, Maintenance: not null, ImmediateMaintenance: not null,
                Announcements: not null,
            })
        {
            StorageFailureInjector?.Invoke("after-tournament-read-index-build");
            return UnavailableTournamentReads;
        }

        // Preparation is a projection of the supplied commit candidate only. In particular, it
        // never reaches _data through the legacy deck or operations helpers.
        var basePolicy = FreezeOperationsPolicy(ToPolicySnapshot(data.OperationsConfig));
        var accountRows = new Dictionary<string, AccountRow>(data.Accounts.Count, StringComparer.Ordinal);
        foreach (var account in data.Accounts) accountRows.TryAdd(account.Id, account);
        static bool GlobalAccess(AccountRow account)
            => L12Authorization.HasPermission(account.Role, L12Permission.TournamentsManage)
                || L12Authorization.HasPermission(account.Role, L12Permission.TournamentRulingsWrite);
        var previous = Volatile.Read(ref _committedSessionActivity);
        var priorAccounts = previous.Available && previous.CommittedTournaments?.Available == true
            ? previous.CommittedTournaments.Accounts : null;
        // Always evaluate the current role. The dictionary above preserves the
        // first imported account even when the source contains duplicate ids.
        var sameAccess = priorAccounts?.Count == accountRows.Count;
        if (sameAccess)
            foreach (var account in accountRows.Values)
            {
                if (priorAccounts!.TryGetValue(account.Id, out var old)
                    && old.Active == (!account.Disabled && !account.Deleted)
                    && old.Admin == (account.Role == "admin")
                    && old.DirectorEligible == DirectorEligible(account)
                    && old.CanGloballyAccess == GlobalAccess(account)) continue;
                sameAccess = false;
                break;
            }
        var accounts = sameAccess ? priorAccounts! : accountRows.Values.ToFrozenDictionary(account => account.Id,
            account => new CommittedTournamentAccount(!account.Disabled && !account.Deleted, GlobalAccess(account),
                account.Role == "admin", DirectorEligible(account)),
            StringComparer.Ordinal);

        var byId = new Dictionary<string, CommittedTournamentLookup>(StringComparer.Ordinal);
        var byCode = new Dictionary<string, CommittedTournamentLookup>(StringComparer.OrdinalIgnoreCase);
        var running = new Dictionary<(string, string), CommittedRunningTournamentMatch>();
        var byRoom = new Dictionary<string, CommittedTournamentAssignment>(StringComparer.OrdinalIgnoreCase);
        var playerCache = new Dictionary<(TournamentRow Tournament, string AccountId, string? ExpectedDeckHash),
            CommittedTournamentPlayerPreparation>();
        var payloadReadObserver = TournamentDeckPayloadReadObserver;
        var previousPayloads = previous.Available && previous.CommittedTournaments?.Available == true
            ? previous.CommittedTournaments.ValidatedPayloads
            : FrozenDictionary<string, CommittedTournamentPayload>.Empty;
        // Only content actually used by this candidate generation is retained.
        // A failed prepare never publishes this local dictionary.
        var payloads = new Dictionary<string, CommittedTournamentPayload>(StringComparer.Ordinal);

        foreach (var (tournament, tournamentOrder) in data.Tournaments.Select((row, index) => (row, index)))
        {
            var matchIds = new HashSet<string>(StringComparer.Ordinal);
            var tournamentPolicy = FreezeOperationsPolicy(basePolicy with
            {
                Version = tournament.Version,
                VersionId = $"tournament:{tournament.Id}:{tournament.Rules.Hash}",
                DisasterCardIds = tournament.Rules.DisasterCardIds.ToImmutableArray(),
                CardRestrictions = tournament.Rules.CardRestrictions.ToImmutableArray(),
                DefaultPresetDeckIds = ImmutableArray<string>.Empty,
                DefaultRoomConfig = new L12DefaultRoomConfig("tournament", "disabled", "request",
                    tournament.Rules.DisasterMode),
                MatchModes = ImmutableArray.Create(new L12MatchModeConfig("tournament", "赛事对局", true)),
                Maintenance = new L12MaintenanceConfig(false, string.Empty, null, null),
            });
            var staff = new[] { tournament.OrganizerAccountId }.Concat(tournament.RefereeAccountIds)
                .ToFrozenSet(StringComparer.Ordinal);
            var ineligible = tournament.Participants.Where(row => row.Removed || row.Dropped)
                .Select(row => row.AccountId).ToFrozenSet(StringComparer.Ordinal);

            foreach (var round in tournament.Rounds)
            foreach (var match in round.Matches)
            {
                // RequireMatch and the historical room resolver both use the first source item.
                // Keep the same winner for duplicate ids/codes instead of overwriting with the last.
                var firstMatchById = matchIds.Add(match.Id);
                var assignment = PrepareCommittedTournamentAssignment(data, accountRows, tournament,
                    match, tournamentPolicy, playerCache, previousPayloads, payloads, payloadReadObserver) with
                {
                    Organizer = tournament.OrganizerAccountId, Name = tournament.Name,
                    PublicSpectating = tournament.Visibility == "public",
                    Round = round.Number, Table = match.Table, Completed = match.Status == "completed",
                };
                if (!string.IsNullOrWhiteSpace(assignment.RoomCode))
                    byRoom.TryAdd(assignment.RoomCode, assignment);
                if (!firstMatchById || tournament.Status != "running" || round.Status != "running"
                    || match.Status != "running"
                    || match.PlayerBAccountId is null) continue;
                running.TryAdd((tournament.Id, match.Id), new CommittedRunningTournamentMatch(
                    assignment, ineligible, staff));
            }

            var lookup = new CommittedTournamentLookup(tournamentOrder, tournament.Id,
                matchIds.ToFrozenSet(StringComparer.Ordinal));
            byId.TryAdd(tournament.Id, lookup);
            byCode.TryAdd(tournament.Code, lookup);
        }

        var prepared = new CommittedTournamentReads(true,
            accounts,
            byId.ToFrozenDictionary(StringComparer.Ordinal),
            byCode.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase),
            running.ToFrozenDictionary(), byRoom.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase))
        {
            ValidatedPayloads = payloads.ToFrozenDictionary(StringComparer.Ordinal),
        };
        StorageFailureInjector?.Invoke("after-tournament-read-index-build");
        return prepared;
    }

    private static CommittedTournamentAssignment PrepareCommittedTournamentAssignment(DataFile data,
        IReadOnlyDictionary<string, AccountRow> accounts, TournamentRow tournament, TournamentMatchRow match,
        L12OperationsPolicySnapshot policy,
        Dictionary<(TournamentRow Tournament, string AccountId, string? ExpectedDeckHash),
            CommittedTournamentPlayerPreparation> playerCache,
        IReadOnlyDictionary<string, CommittedTournamentPayload> previousPayloads,
        Dictionary<string, CommittedTournamentPayload> payloads,
        Action<string>? payloadReadObserver)
    {
        var timeControl = NormalizeRankedTimeControl(tournament.TimeControl);
        if (!tournament.UsesLegacyRoundClock && match.TimeExtensionMinutes > 0)
            timeControl = timeControl with
            {
                TotalTimeSeconds = Math.Min(7200,
                    timeControl.TotalTimeSeconds + match.TimeExtensionMinutes * 60),
            };

        var roomCode = match.RoomCode ?? string.Empty;
        CommittedTournamentPlayer? playerA = null;
        CommittedTournamentPlayer? playerB = null;
        string? failure = string.IsNullOrWhiteSpace(roomCode) ? "赛事房间绑定缺少房间编码" : null;
        if (failure is null)
        {
            var prepared = PrepareCommittedTournamentPlayer(data, accounts, tournament,
                match.PlayerAAccountId, match.PlayerADeckHash, playerCache, previousPayloads, payloads, payloadReadObserver);
            playerA = prepared.Player;
            failure = prepared.Failure;
        }
        if (failure is null && match.PlayerBAccountId is null)
            failure = "赛事房间绑定缺少第二席玩家";
        if (failure is null)
        {
            var prepared = PrepareCommittedTournamentPlayer(data, accounts, tournament,
                match.PlayerBAccountId!, match.PlayerBDeckHash, playerCache, previousPayloads, payloads, payloadReadObserver);
            playerB = prepared.Player;
            failure = prepared.Failure;
        }

        return new CommittedTournamentAssignment(tournament.Id, tournament.Code, match.Id,
            roomCode, match.PlayerAAccountId, match.PlayerBAccountId, playerA, playerB, policy, tournament.Rules.DisasterMode,
            tournament.Rules.Hash, timeControl, match.Deadline, match.Paused, match.PauseReason, failure);
    }

    private static CommittedTournamentPlayerPreparation PrepareCommittedTournamentPlayer(DataFile data,
        IReadOnlyDictionary<string, AccountRow> accounts, TournamentRow tournament, string accountId,
        string? expectedDeckHash,
        Dictionary<(TournamentRow Tournament, string AccountId, string? ExpectedDeckHash),
            CommittedTournamentPlayerPreparation> playerCache,
        IReadOnlyDictionary<string, CommittedTournamentPayload> previousPayloads,
        Dictionary<string, CommittedTournamentPayload> payloads,
        Action<string>? payloadReadObserver)
    {
        var key = (tournament, accountId, expectedDeckHash);
        if (playerCache.TryGetValue(key, out var cached)) return cached;

        CommittedTournamentPlayerPreparation Complete(CommittedTournamentPlayer? player, string? failure)
        {
            var prepared = new CommittedTournamentPlayerPreparation(player, failure);
            playerCache.Add(key, prepared);
            return prepared;
        }

        var participant = tournament.Participants.FirstOrDefault(item => item.AccountId == accountId);
        if (participant is null) return Complete(null, "赛事房间玩家不在报名快照中");
        if (participant.Dropped || participant.Eliminated) return Complete(null, "该玩家已退赛或被淘汰");
        if (string.IsNullOrWhiteSpace(participant.Deck.MasterId))
            return Complete(null, "该报名使用旧版牌库快照，需在开赛前重新选择账号牌库");
        if (!string.Equals(participant.Deck.Hash, expectedDeckHash, StringComparison.Ordinal))
            return Complete(null, "桌次绑定的牌库快照与报名快照不一致");
        if (!accounts.TryGetValue(accountId, out var account)) return Complete(null, "参赛账号不存在");

        var (payload, hasRequiredZones) = ReadCommittedTournamentPayload(data, participant.Deck,
            previousPayloads, payloads, payloadReadObserver);
        if (!hasRequiredZones)
            return Complete(null, "该报名使用旧版牌库快照，需在开赛前重新选择账号牌库");
        var player = new CommittedTournamentPlayer(participant.AccountId, PublicUsername(account),
            participant.Deck.Name, participant.Deck.MasterId, payload,
            participant.Deck.AlternateArtSelections.ToFrozenDictionary(StringComparer.Ordinal),
            participant.Deck.PublicationId, participant.Deck.PublicationVersion, participant.Deck.Hash);
        return Complete(player, null);
    }

    private static (NormalizedDeckPayload Payload, bool HasRequiredZones) ReadCommittedTournamentPayload(
        DataFile data, TournamentDeckSnapshotRow deck,
        IReadOnlyDictionary<string, CommittedTournamentPayload> previousPayloads,
        Dictionary<string, CommittedTournamentPayload> payloads, Action<string>? payloadReadObserver)
    {
        // Inline/legacy bodies still follow the original normalization, hash
        // validation and required-zone checks on every preparation.
        var fact = !string.IsNullOrWhiteSpace(deck.PayloadHash) && deck.CardIds.Count == 0
            && deck.MoraleIds.Count == 0 && deck.SpecialIds.Count == 0
            ? RequireDeckPayload(data, deck.PayloadHash, deck.MasterId) : null;
        if (fact is not null)
        {
            // Record equality checks MasterId, Format and every PayloadJson
            // character, not just a hash/revision/reference/count shortcut.
            if (payloads.TryGetValue(deck.PayloadHash, out var current) && current.Fact == fact)
                return (current.Payload, current.HasRequiredZones);
            if (previousPayloads.TryGetValue(deck.PayloadHash, out var prior) && prior.Fact == fact)
            {
                payloads[deck.PayloadHash] = prior;
                return (prior.Payload, prior.HasRequiredZones);
            }
        }

        var payload = ReadExportDeckPayload(data, deck.MasterId, deck.PayloadHash,
            deck.CardIds, deck.MoraleIds, deck.SpecialIds);
        payloadReadObserver?.Invoke(payload.Hash);
        var hasRequiredZones = CountRecoveryCards(ReadRecoveryCardCounts(payload.MainJson)) != 0
            && CountRecoveryCards(ReadRecoveryCardCounts(payload.MoraleJson)) != 0;
        if (fact is not null)
            payloads[deck.PayloadHash] = new(fact, payload, hasRequiredZones);
        return (payload, hasRequiredZones);
    }

    // A result can be committed before the last animation frame. Never admit a new
    // observer on this path. Only the already-bound director may finish that game.
    internal bool CanFinishDirectorGame(string? viewer, string tournament, string match, string room)
    {
        var reads = ReadCommittedTournamentReads();
        return viewer is not null && reads.Accounts.TryGetValue(viewer, out var account) && account.Active
            && reads.AssignmentsByRoom.TryGetValue(room, out var entry) && entry.Completed
            && entry.TournamentId == tournament && entry.MatchId == match
            // Elimination can invalidate a deck snapshot before the last frame. The
            // committed pairing still identifies both seats independently of deck access.
            && !string.IsNullOrWhiteSpace(entry.PlayerAAccountId) && !string.IsNullOrWhiteSpace(entry.PlayerBAccountId)
            && entry.PlayerAAccountId != entry.PlayerBAccountId
            && viewer != entry.PlayerAAccountId && viewer != entry.PlayerBAccountId
            && CanDirectTournament(account.Admin, viewer == entry.Organizer, account.DirectorEligible, entry.PublicSpectating);
    }

    internal object? DirectorTable(string room)
    {
        var reads = Volatile.Read(ref _committedSessionActivity);
        if (reads.Available && reads.CommittedTournaments is { Available: true } tournaments
            && tournaments.AssignmentsByRoom.TryGetValue(room, out var entry))
            return new { name = entry.Name, round = entry.Round, table = entry.Table };
        return null;
    }

    internal bool CanDirectPublicGame(string? viewer, string mode)
    {
        var reads = Volatile.Read(ref _committedSessionActivity);
        return viewer is not null && reads.Available && reads.CommittedTournaments is { Available: true } tournaments
            && tournaments.Accounts.TryGetValue(viewer, out var account) && account.Active
            && (account.Admin || (mode == "ranked" && account.DirectorEligible));
    }

    private CommittedTournamentReads ReadCommittedTournamentReads()
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available || committed.CommittedTournaments?.Available != true)
            throw new L12PlatformStorageUnavailableException("平台已提交赛事读取状态不可恢复");
        return committed.CommittedTournaments;
    }

    private static CommittedTournamentLookup ResolveCommittedTournament(CommittedTournamentReads reads,
        string idOrCode)
    {
        reads.TournamentsById.TryGetValue(idOrCode, out var byId);
        reads.TournamentsByCode.TryGetValue(idOrCode, out var byCode);
        var selected = byId is null ? byCode : byCode is null || byId.SourceOrder <= byCode.SourceOrder
            ? byId : byCode;
        return selected ?? throw new KeyNotFoundException("赛事不存在");
    }

    private static (CommittedRunningTournamentMatch Match, L12TournamentRoomAccess Access)
        ResolveCommittedTournamentAccess(CommittedTournamentReads reads, string accountId,
            string tournamentId, string matchId, bool spectate)
    {
        if (!reads.Accounts.TryGetValue(accountId, out var account))
            throw new L12TournamentScopeException("账号不存在");
        if (!account.Active) throw new L12TournamentScopeException("账号已禁用或删除");
        var tournament = ResolveCommittedTournament(reads, tournamentId);
        if (!tournament.MatchIds.Contains(matchId)) throw new KeyNotFoundException("赛事桌次不存在");
        if (!reads.RunningMatches.TryGetValue((tournament.TournamentId, matchId), out var match))
            throw new L12TournamentVersionConflictException("本桌赛事房间尚未启动或已结束");

        var canPlay = match.Assignment.PlayerAAccountId == accountId || match.Assignment.PlayerBAccountId == accountId;
        var canRefereeView = match.StaffAccountIds.Contains(accountId) || account.CanGloballyAccess;
        var canSpectate = canRefereeView || match.Assignment.PublicSpectating;
        if (spectate ? !canSpectate : !canPlay)
            throw new L12TournamentScopeException(spectate
                ? "该桌当前不可观战"
                : "仅本桌配对玩家可进入专属房间");
        if (canPlay && match.IneligibleParticipantIds.Contains(accountId))
            throw new L12TournamentScopeException("参赛资格已失效，不能进入或恢复本桌");
        if (match.Assignment.Failure is not null)
            throw new L12TournamentVersionConflictException(match.Assignment.Failure);
        return (match, new L12TournamentRoomAccess(match.Assignment.TournamentId,
            match.Assignment.TournamentCode, match.Assignment.MatchId, match.Assignment.RoomCode,
            canPlay, canSpectate, canRefereeView,
            canSpectate && !canPlay && CanDirectTournament(account.Admin, match.Assignment.Organizer == accountId,
                account.DirectorEligible, match.Assignment.PublicSpectating)));
    }

    private L12TournamentRoomAssignment ReadCommittedTournamentRoomAssignment(string accountId,
        string tournamentId, string matchId, bool spectate)
    {
        var reads = ReadCommittedTournamentReads();
        var resolved = ResolveCommittedTournamentAccess(reads, accountId, tournamentId, matchId, spectate);
        return MaterializeCommittedTournamentAssignment(resolved.Match.Assignment,
            resolved.Access.CanPlay, resolved.Access.CanSpectate, resolved.Access.CanRefereeView);
    }

    private L12TournamentRoomAssignment ReadCommittedTournamentRoomAssignmentByRoom(string roomCode)
    {
        var reads = ReadCommittedTournamentReads();
        if (!reads.AssignmentsByRoom.TryGetValue(roomCode, out var assignment))
            throw new KeyNotFoundException("赛事房间绑定不存在");
        return MaterializeCommittedTournamentAssignment(assignment, false, false, false);
    }

    private L12TournamentRoomAccess ReadCommittedTournamentRoomAccess(string accountId,
        string tournamentId, string matchId, bool spectate)
    {
        var reads = ReadCommittedTournamentReads();
        return ResolveCommittedTournamentAccess(reads, accountId, tournamentId, matchId, spectate).Access;
    }

    private L12TournamentRoomAssignment MaterializeCommittedTournamentAssignment(
        CommittedTournamentAssignment assignment, bool canPlay, bool canSpectate, bool canRefereeView)
    {
        if (assignment.Failure is not null || assignment.PlayerA is null || assignment.PlayerB is null)
            throw new L12TournamentVersionConflictException(assignment.Failure ?? "赛事房间绑定无法恢复");
        var total = 0L;
        CheckOnlineDeckExpansionBudget(assignment.PlayerA.Payload, null, ref total);
        CheckOnlineDeckExpansionBudget(assignment.PlayerB.Payload, null, ref total);
        var first = MaterializeCommittedTournamentPlayer(assignment.PlayerA);
        var second = MaterializeCommittedTournamentPlayer(assignment.PlayerB);
        return new L12TournamentRoomAssignment(assignment.TournamentId, assignment.TournamentCode,
            assignment.MatchId, assignment.RoomCode, first, second,
            MaterializeCommittedTournamentPolicy(assignment.Policy), assignment.DisasterMode,
            assignment.RulesHash, assignment.TimeControl with { }, assignment.Deadline,
            canPlay, canSpectate, assignment.Paused, assignment.PauseReason, canRefereeView);
    }

    private L12TournamentRoomPlayer MaterializeCommittedTournamentPlayer(CommittedTournamentPlayer player)
    {
        DeckPayloadExpansionObserver?.Invoke(player.Payload.Hash);
        return new L12TournamentRoomPlayer(player.AccountId, player.Username, new L12PresetDeckDefinition
        {
            Name = player.DeckName,
            MasterId = player.MasterId,
            CardIds = ExpandCards(player.Payload.MainJson).ToList(),
            MoraleIds = ExpandCards(player.Payload.MoraleJson).ToList(),
            SpecialIds = ExpandCards(player.Payload.SpecialJson).ToList(),
            AlternateArtSelections = new Dictionary<string, string>(player.AlternateArtSelections,
                StringComparer.OrdinalIgnoreCase),
            PublicationId = player.PublicationId,
            PublicationVersion = player.PublicationVersion,
        }, player.DeckHash);
    }

    private static L12OperationsPolicySnapshot MaterializeCommittedTournamentPolicy(
        L12OperationsPolicySnapshot policy)
        => policy with
        {
            DisasterCardIds = policy.DisasterCardIds.ToImmutableArray(),
            CardRestrictions = policy.CardRestrictions.ToImmutableArray(),
            DefaultPresetDeckIds = policy.DefaultPresetDeckIds.ToImmutableArray(),
            MatchModes = policy.MatchModes.ToImmutableArray(),
            FeatureFlags = policy.FeatureFlags.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase),
            Announcements = (policy.Announcements ?? []).ToImmutableArray(),
        };
}
