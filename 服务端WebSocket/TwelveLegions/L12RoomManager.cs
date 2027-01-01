using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record OutgoingMessage(Guid SessionId, object Payload, bool ReplaceableGameState = false,
    bool IsGameState = false, bool ForceFullGameState = false, bool IsPresenceSnapshot = false,
    bool ForceFullPresence = false,
    // Authoritative bytes materialized while the room gate still fences the state this payload
    // projects. Null means the frame has not been encoded yet and the sender must encode it.
    byte[]? PreparedWire = null)
{
    internal ExperienceMode Mode { get; init; }
    internal bool ShareSpectatorEncoding { get; init; }
}

public sealed record L12OnlinePresence(
    string AccountId,
    string Activity,
    string? RoomCode,
    bool CanInvite,
    bool CanSpectate,
    string? ActionReason);

public sealed record L12RoomRuntimeStats(
    int OnlineAccountCount,
    int ConnectedSessionCount,
    int RoomCount,
    int ActiveGameCount);

public sealed record L12SessionClaimResult(string Type, Guid SessionId, string Name, bool Recovered,
    string? RoomCode, long ConnectionGeneration, string ClaimDecision, long? PreviousConnectionGeneration,
    Guid? ReplacedSessionId, long? RecoveryRevision, string? RejectionReason = null);

public sealed partial class L12RoomManager
{
    internal const string MaintenanceSandboxFenceFileName = ".maintenance-sandbox-drain";

    private sealed class Session
    {
        public required Guid Id { get; init; }
        public string? AccountId { get; init; }
        public string? PlatformSessionId { get; init; }
        public required string Name { get; set; }
        public string? RoomCode { get; set; }
        public int? PlayerIndex { get; set; }
        public int SelectedDeckIndex { get; set; }
        public L12PresetDeckDefinition? CustomDeck { get; set; }
        public volatile WatchTicket[] WatchTickets = [];
        public bool IsSpectator { get; set; }
        public bool Director { get; set; }

        /// <summary>观战者选择的视角（被观战者的玩家索引）。0/1；默认 0 保持旧行为。</summary>
        public int SpectatorPerspective { get; set; }

        /// <summary>观战者想看的账号；进房后用它反解 playerIndex 写入 SpectatorPerspective。</summary>
        public string? SpectatorTargetAccountId { get; set; }
        public bool IsVirtual { get; init; }
        public bool Connected { get; set; } = true;
        public DateTimeOffset? DisconnectedAt { get; set; }
        public string IntegrityClientKey { get; set; } = string.Empty;
        public string RankedBrowserKey { get; set; } = string.Empty;
        public long ConnectionGeneration { get; set; }
        public Dictionary<string, TutorialCreateReceipt> TutorialRequests { get; init; } = new(StringComparer.Ordinal);
    }

    private sealed class FriendInvitation
    {
        public required string Id { get; init; }
        public required string RoomCode { get; init; }
        public required string FromAccountId { get; init; }
        public required string ToAccountId { get; init; }
        public required DateTimeOffset CreatedAt { get; init; }
    }

    private sealed record SpectatorView(string? accountId, string name);

    private sealed class Room
    {
        public BotTurn? BotTurnState;
        private const int MaximumProcessedActionRequests = 256;

        public required string Code { get; init; }
        public List<Guid> Sessions { get; } = [];
        public List<Guid> Spectators { get; } = [];
        public IReadOnlyList<SpectatorView> SpectatorViews { get; set; } = [];
        public L12RoomOptions Options { get; set; } = new();
        public required L12OperationsPolicySnapshot OperationsPolicy { get; set; }
        public L12VariantSeating? Seating { get; set; }
        public Dictionary<int, L12TeamCoordination>? Teams { get; set; }
        public bool[] Ready { get; set; } = [false, false];
        public L12GameEngine? Game { get; set; }
        // Detached until the initial transaction has been confirmed. Never used for projection.
        public Room? UnconfirmedStart { get; set; }
        public long CommandSequence { get; set; }
        public bool IsSandbox { get; init; }
        public bool TrustedSandboxFixture { get; init; }
        public TutorialContext? Tutorial { get; init; }
        public bool IsTraining => IsSandbox || Tutorial is not null;
        public Guid? GmControllerSessionId { get; set; }
        public string? TournamentId { get; init; }
        public string? TournamentCode { get; init; }
        public string? TournamentMatchId { get; init; }
        public string? TournamentRulesHash { get; init; }
        public L12RankedTimeControlConfig? TournamentTimeControl { get; init; }
        public bool TournamentClockPaused { get; init; }
        public string? TournamentClockPauseReason { get; init; }
        public bool TournamentResultReported { get; set; }
        public bool IsMatchmaking { get; init; }
        public bool RankedResultReported { get; set; }
        public bool CompletionRecorded { get; set; }
        public bool DrawGovernanceFinalized { get; set; }
        public DateTimeOffset? SettlementStartedAt { get; set; }
        public DateTimeOffset? BoardOpenedAt { get; set; }
        public int? BattleDurationSeconds { get; set; }
        public bool[] SettlementLeft { get; set; } = [false, false];
        public bool[] ResponsePreferenceSyncPending { get; set; } = [false, false];
        public long RankedCheckpointGeneration { get; set; }
        public RankedClockState? RankedClock { get; set; }
        public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
        public long LastGameplayActivityUtcTicks;
        public int MeaningfulCommandCount { get; set; }
        public bool Closed { get; set; }
        public bool InactivityRecoveryPending { get; set; }
        public int? LastMaintenanceWarningMinutes { get; set; }
        public bool MaintenanceAuthorityEventRecorded { get; set; }
        public SemaphoreSlim Gate { get; } = new(1, 1);
        public Dictionary<string, ProcessedActionRequest> ProcessedActionRequests { get; } =
            new(StringComparer.Ordinal);
        public Queue<string> ProcessedActionRequestOrder { get; } = new();

        public bool TryGetProcessedActionRequest(int actorIndex, string? requestId,
            out ProcessedActionRequest processed)
        {
            processed = null!;
            if (requestId is null
                || !ProcessedActionRequests.TryGetValue(ActionRequestKey(actorIndex, requestId), out var found))
                return false;
            processed = found;
            return true;
        }

        public void RememberProcessedActionRequest(int actorIndex, string? requestId,
            bool accepted, string? error, long revision)
        {
            if (requestId is null) return;
            var key = ActionRequestKey(actorIndex, requestId);
            if (ProcessedActionRequests.ContainsKey(key)) return;
            ProcessedActionRequests[key] = new ProcessedActionRequest(accepted, error, revision);
            ProcessedActionRequestOrder.Enqueue(key);
            while (ProcessedActionRequestOrder.Count > MaximumProcessedActionRequests)
            {
                var expired = ProcessedActionRequestOrder.Dequeue();
                ProcessedActionRequests.Remove(expired);
            }
        }

        private static string ActionRequestKey(int actorIndex, string requestId)
            => $"{actorIndex}:{requestId}";
    }

    private sealed record ProcessedActionRequest(bool Accepted, string? Error, long Revision);

    private sealed record MatchmakingEntry(Guid SessionId, string AccountId, string Mode,
        L12PresetDeckDefinition Deck, DateTimeOffset JoinedAt, double HiddenRating, DateTimeOffset? BotDueAt=null,
        L12RankedBots? ReservedPool = null);

    private sealed record MatchmakingObservation(Room Room, string RoomCode, string MatchId,
        L12PresetDeckDefinition? CustomDeck);

    private readonly L12Catalog _catalog;
    private readonly MatchRecorder _recorder;
    private readonly L12PlatformStore? _platform;
    private readonly ConcurrentDictionary<Guid, Session> _sessions = new();
    // Only real sessions can be reclaimed. Startup can restore several historical
    // placeholders; the next successful claim consolidates them into one occupant.
    private readonly ConcurrentDictionary<string, Guid[]> _accountSessionIds =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly L12AccountClaimGate _accountClaims = new();
    private readonly ConcurrentDictionary<string, long> _accountConnectionGenerations =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, L12ConnectionClaimDiagnosticView> _connectionClaimDiagnostics =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Room> _rooms = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, FriendInvitation> _friendInvitations = new(StringComparer.OrdinalIgnoreCase);
    private readonly object _friendInvitationGate = new();
    private static readonly TimeSpan FriendInvitationLifetime = TimeSpan.FromMinutes(10);
    private readonly object _tournamentRoomGate = new();
    private readonly object _matchmakingGate = new();
    private readonly SemaphoreSlim _sessionRecoveryGate = new(1, 1);
    private readonly SemaphoreSlim _rankedSeasonGate = new(1, 1);
    private readonly List<MatchmakingEntry> _matchmaking = [];
    private readonly Func<DateTimeOffset> _utcNow;
    private readonly Func<bool> _maintenanceSandboxFenceActive;

    public L12RoomManager(L12Catalog catalog, MatchRecorder recorder, L12PlatformStore? platform = null,
        Func<DateTimeOffset>? utcNow = null, Func<bool>? maintenanceSandboxFenceActive = null,
        bool? tutorialEnabled = null)
    {
        _catalog = catalog;
        BotPool = L12RankedBots.Configured(catalog);
        _recorder = recorder;
        _recorder.AttachCatalog(catalog);
        _platform = platform;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        _maintenanceSandboxFenceActive = maintenanceSandboxFenceActive ?? ReadMaintenanceSandboxFence;
        TutorialAvailable = tutorialEnabled ?? string.Equals(
            Environment.GetEnvironmentVariable("L12_TUTORIAL_ENABLED"), "true", StringComparison.OrdinalIgnoreCase);
    }

    public object Connect(Guid sessionId, string accountId, string? requestedName,
        string? integrityClientKey = null)
    {
        var claim = ConnectAsync(sessionId, accountId, requestedName, integrityClientKey).GetAwaiter().GetResult();
        // Keep the historical lower-camel wire shape for direct/legacy callers that serialize with default options.
        return new
        {
            type = claim.Type, sessionId = claim.SessionId, name = claim.Name, recovered = claim.Recovered,
            roomCode = claim.RoomCode, connectionGeneration = claim.ConnectionGeneration,
            claimDecision = claim.ClaimDecision, previousConnectionGeneration = claim.PreviousConnectionGeneration,
            replacedSessionId = claim.ReplacedSessionId, recoveryRevision = claim.RecoveryRevision,
            rejectionReason = claim.RejectionReason,
            tutorialAvailable = TutorialAvailable,
        };
    }

    public async Task<L12SessionClaimResult> ConnectAsync(Guid sessionId, string accountId, string? requestedName,
        string? integrityClientKey = null, string? rankedBrowserKey = null, string? platformSessionId = null)
    {
        if (!TryDeploymentMixedGuard(out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (L12RankedBots.IsBot(accountId)) throw new InvalidOperationException("虚拟席位不可登录");
        var name = NormalizeName(requestedName);
        using var accountClaim = await _accountClaims.EnterAsync(accountId);
        KeyValuePair<Guid, Session>[] existing;
        Room? recoveredRoom = null;
        var admissionHeld = false;
        long generation = 0;
        try
        {
            while (true)
            {
                if (!admissionHeld)
                {
                    await _sessionRecoveryGate.WaitAsync();
                    admissionHeld = true;
                }
                existing = (_accountSessionIds.GetValueOrDefault(accountId) ?? [])
                    .Where(id => id != sessionId)
                    .Select(id => _sessions.GetValueOrDefault(id))
                    .OfType<Session>()
                    .Where(member => !member.IsVirtual && string.Equals(member.AccountId, accountId,
                        StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(member => member.RoomCode is not null && _rooms.ContainsKey(member.RoomCode))
                    .ThenByDescending(member => member.ConnectionGeneration)
                    .Select(member => new KeyValuePair<Guid, Session>(member.Id, member))
                    .ToArray();
                // Reserve once, before waiting on the room, just like a non-contended
                // claim. Only a successful recovery publishes the new session.
                if (generation == 0)
                {
                    var latest = existing.Length == 0 ? 0 : existing.Max(pair => pair.Value.ConnectionGeneration);
                    generation = Math.Max(_accountConnectionGenerations.GetValueOrDefault(accountId), latest) + 1;
                    _accountConnectionGenerations[accountId] = generation;
                }
                if (existing.FirstOrDefault().Value is not { RoomCode: { } code } source
                    || !_rooms.TryGetValue(code, out var candidate)
                    || !CanRecoverTournamentRoom(candidate, accountId, source.IsSpectator, source.Director))
                {
                    recoveredRoom?.Gate.Release();
                    recoveredRoom = null;
                    break;
                }
                if (recoveredRoom is not null && !ReferenceEquals(recoveredRoom, candidate))
                {
                    recoveredRoom.Gate.Release();
                    recoveredRoom = null;
                }

                // Never wait for a busy room under the cross-account admission fence.
                // Re-read membership after waiting: the previous owner may have exited,
                // changed its matchmaking observation, or been retired by maintenance.
                if (recoveredRoom is null && !candidate.Gate.Wait(0))
                {
                    admissionHeld = false;
                    _sessionRecoveryGate.Release();
                    await candidate.Gate.WaitAsync();
                    recoveredRoom = candidate;
                    // An unrelated admission may have started while we were queued.
                    // A single active seat is protected by both the account and room.
                    // Keep its place ahead of old socket commands even in that case.
                    if (existing.Length == 1 && candidate.Game is not null
                        && IsCurrentPlayerMembership(source.Id, source, candidate, requireConnected: false)
                        && CanRecoverTournamentRoom(candidate, accountId, spectator: false)) break;

                    // A transfer or queued observer must re-read under admission.
                    // Never wait on the admission fence while holding a room.
                    if (_sessionRecoveryGate.Wait(0)) admissionHeld = true;
                    else
                    {
                        candidate.Gate.Release();
                        recoveredRoom = null;
                    }
                    continue;
                }
                recoveredRoom = candidate;
                // Queued spectators can transfer rooms under the admission fence.
                // A seated player in a running game is fully fenced by the room and
                // account gates, including through a failed durable reconnect.
                if (candidate.Game is not null
                    && IsCurrentPlayerMembership(source.Id, source, candidate, requireConnected: false))
                {
                    admissionHeld = false;
                    _sessionRecoveryGate.Release();
                }
                break;
            }
            var previous = existing.FirstOrDefault();
            var hasPrevious = previous.Value is not null;
            var previousGeneration = existing.Length == 0 ? (long?)null
                : existing.Max(pair => pair.Value.ConnectionGeneration);

            string? roomCode = null;
            string? matchId = null;
            long? recoveryRevision = null;
            var recovered = false;
            var decision = "new-session";
            Session replacement;
            if (hasPrevious)
            {
                var source = previous.Value!;
                replacement = new Session
                {
                    Id = sessionId,
                    AccountId = source.AccountId,
                    PlatformSessionId = platformSessionId,
                    Name = name,
                    RoomCode = source.RoomCode,
                    PlayerIndex = source.PlayerIndex,
                    SelectedDeckIndex = source.SelectedDeckIndex,
                    CustomDeck = source.CustomDeck,
                    TutorialRequests = source.TutorialRequests,
                    IsSpectator = source.IsSpectator,
                    Director = source.Director,
                    SpectatorPerspective = source.SpectatorPerspective,
                    IsVirtual = false,
                    Connected = true,
                    DisconnectedAt = null,
                    IntegrityClientKey = string.IsNullOrWhiteSpace(integrityClientKey)
                        ? source.IntegrityClientKey : integrityClientKey,
                    RankedBrowserKey = string.IsNullOrWhiteSpace(rankedBrowserKey)
                        ? source.RankedBrowserKey : rankedBrowserKey,
                    ConnectionGeneration = generation,
                };
                if (recoveredRoom is not null)
                {
                        var sourceStillMember = _sessions.TryGetValue(previous.Key, out var currentSource)
                            && ReferenceEquals(source, currentSource) && source.RoomCode == recoveredRoom.Code
                            && source.IsSpectator == replacement.IsSpectator
                            && source.PlayerIndex == replacement.PlayerIndex
                            && _rooms.TryGetValue(recoveredRoom.Code, out var currentRecoveredRoom)
                            && ReferenceEquals(recoveredRoom, currentRecoveredRoom);
                        lock (recoveredRoom.Spectators)
                            sourceStillMember &= replacement.IsSpectator
                                ? recoveredRoom.Spectators.Contains(previous.Key)
                                : recoveredRoom.Sessions.Contains(previous.Key);
                        if (!sourceStillMember)
                        {
                            ClearRoomMembership(replacement);
                            _sessions[sessionId] = replacement;
                            decision = "replaced-after-room-exit";
                        }
                        else
                        {
                        // Resolve against the original seat IDs before replacing the socket.
                        if (recoveredRoom.UnconfirmedStart is not null)
                        {
                            if (admissionHeld)
                            {
                                admissionHeld = false;
                                _sessionRecoveryGate.Release();
                            }
                            await ResolveUnconfirmedStartLockedAsync(recoveredRoom);
                        }
                        var reopeningClosedRoom = recoveredRoom.Closed;
                        if (reopeningClosedRoom
                            && await TryReleasePersistedCompletedRankedRoomAsync(recoveredRoom))
                            reopeningClosedRoom = false;
                        if (reopeningClosedRoom)
                        {
                            try
                            {
                                if (!(recoveredRoom.InactivityRecoveryPending
                                    ? await RecoverInactivityCommitLockedAsync(recoveredRoom)
                                    : recoveredRoom.Tutorial is not null
                                    ? await ReloadJournalRoomFromRecorderAsync(recoveredRoom)
                                    : await ReloadRankedRoomFromRecorderAsync(recoveredRoom)))
                                    throw new InvalidDataException("缺少可重建的权威排位快照");
                                // 重建只恢复可信基线；在本次连接 checkpoint 落盘前仍保持冻结。
                                recoveredRoom.Closed = true;
                            }
                            catch (Exception recoveryError)
                            {
                                recoveredRoom.Closed = true;
                                RecordConnectionClaimRejection(accountId,
                                    recoveredRoom.Tutorial is null ? "ranked-closed-room-rebuild-failed"
                                        : "tutorial-closed-room-rebuild-failed");
                                throw new InvalidOperationException(recoveredRoom.Tutorial is null
                                        ? "排位房间仍处于安全冻结，无法恢复认领" : "教学房间记录仍不可用，暂时无法恢复",
                                    recoveryError);
                            }
                        }
                        var now = _utcNow();
                        // 超过重连截止时间的连接不能抢在周期看门狗前清除掉线证据。
                        await ApplyRankedClockConclusionLockedAsync(recoveredRoom, now);
                        var playerSlot = recoveredRoom.Sessions.IndexOf(previous.Key);
                        int spectatorSlot;
                        lock (recoveredRoom.Spectators)
                        {
                            spectatorSlot = recoveredRoom.Spectators.IndexOf(previous.Key);
                            if (spectatorSlot >= 0) recoveredRoom.Spectators[spectatorSlot] = sessionId;
                        }
                        var replacedGm = recoveredRoom.GmControllerSessionId == previous.Key;
                        if (playerSlot >= 0) recoveredRoom.Sessions[playerSlot] = sessionId;
                        if (replacedGm) recoveredRoom.GmControllerSessionId = sessionId;
                        roomCode = recoveredRoom.Code;
                        matchId = recoveredRoom.Game?.State.MatchId;
                        recoveryRevision = recoveredRoom.Game?.State.Revision;
                        recovered = true;
                        decision = source.Connected
                            ? "fenced-active-room-session" : "reclaimed-disconnected-room";
                        _sessions[sessionId] = replacement;
                        RefreshRankedClockActorsLocked(recoveredRoom, now);
                        if (recoveredRoom.RankedClock is not null && recoveredRoom.Game is not null
                            && recoveredRoom.Game.State.Phase != L12Phase.GameOver)
                        {
                            try
                            {
                                await _recorder.PersistRankedRuntimeBatchAsync(
                                    [CaptureRankedRuntime(recoveredRoom, now)]);
                            }
                            catch (Exception persistenceError)
                            {
                                if (playerSlot >= 0) recoveredRoom.Sessions[playerSlot] = previous.Key;
                                if (spectatorSlot >= 0)
                                    lock (recoveredRoom.Spectators) recoveredRoom.Spectators[spectatorSlot] = previous.Key;
                                if (replacedGm) recoveredRoom.GmControllerSessionId = previous.Key;
                                _sessions.TryRemove(sessionId, out _);
                                var rollbackRestored = false;
                                try { rollbackRestored = await ReloadRankedRoomFromRecorderAsync(recoveredRoom); }
                                catch (Exception rollbackError)
                                {
                                    L12Log.Error("roommanager", $"Ranked claim rollback ({recoveredRoom.Code}): "
                                                            + rollbackError.Message);
                                }
                                recoveredRoom.Closed = reopeningClosedRoom || !rollbackRestored;
                                RecordConnectionClaimRejection(accountId, "ranked-recovery-persistence-failed");
                                throw new InvalidOperationException("排位重连状态无法持久化，已拒绝认领",
                                    persistenceError);
                            }
                        }
                        // 冻结房间只有在权威重建和本次连接边界均已落盘后才能重新接收命令。
                        recoveredRoom.Closed = false;
                        RefreshOpponentChatScopeLocked(recoveredRoom);
                        }
                }
                else
                {
                    if (source.IsSpectator && source.RoomCode is not null
                        && _rooms.TryGetValue(source.RoomCode, out var formerRoom))
                    {
                        lock (formerRoom.Spectators) formerRoom.Spectators.Remove(previous.Key);
                    }
                    replacement.RoomCode = null;
                    replacement.PlayerIndex = null;
                    replacement.IsSpectator = false;
                    replacement.Director = false;
                    decision = source.Connected ? "fenced-active-session" : "reclaimed-disconnected-session";
                    _sessions[sessionId] = replacement;
                }
                foreach (var candidate in existing) _sessions.TryRemove(candidate.Key, out _);
            }
            else
            {
                replacement = new Session
                {
                    Id = sessionId, AccountId = accountId, Name = name,
                    PlatformSessionId = platformSessionId,
                    IntegrityClientKey = integrityClientKey ?? string.Empty,
                    RankedBrowserKey = rankedBrowserKey ?? string.Empty,
                    ConnectionGeneration = generation,
                };
                _sessions[sessionId] = replacement;
            }

            _accountSessionIds[accountId] = [sessionId];
            var capturedAt = _utcNow();
            _connectionClaimDiagnostics[accountId] = new L12ConnectionClaimDiagnosticView(capturedAt,
                decision, generation, previousGeneration, roomCode, matchId, recoveryRevision, null);
            return new L12SessionClaimResult("session", sessionId, name, recovered, roomCode, generation,
                decision, previousGeneration, hasPrevious ? previous.Key : null, recoveryRevision);
        }
        finally
        {
            recoveredRoom?.Gate.Release();
            if (admissionHeld) _sessionRecoveryGate.Release();
        }
    }

    public object Connect(Guid sessionId, string? requestedName)
        => Connect(sessionId, $"legacy:{NormalizeName(requestedName).ToLowerInvariant()}", requestedName);

    public bool IsCurrentConnection(Guid sessionId, string accountId, long generation)
        => _sessions.TryGetValue(sessionId, out var session) && session.Connected
            && session.ConnectionGeneration == generation
            && string.Equals(session.AccountId, accountId, StringComparison.OrdinalIgnoreCase);

    public L12ConnectionClaimDiagnosticView? CaptureConnectionClaimDiagnostic(string? accountId)
        => string.IsNullOrWhiteSpace(accountId) ? null
            : _connectionClaimDiagnostics.GetValueOrDefault(accountId);

    public void RecordConnectionClaimRejection(string? accountId, string reason)
    {
        if (string.IsNullOrWhiteSpace(accountId)) return;
        var previous = _connectionClaimDiagnostics.GetValueOrDefault(accountId);
        _connectionClaimDiagnostics[accountId] = new L12ConnectionClaimDiagnosticView(_utcNow(),
            previous?.Decision ?? "rejected",
            previous?.ConnectionGeneration ?? _accountConnectionGenerations.GetValueOrDefault(accountId),
            previous?.PreviousConnectionGeneration, previous?.RoomCode, previous?.MatchId,
            previous?.RecoveryRevision, NormalizeDiagnosticReason(reason));
    }

    public bool IsAccountOnline(string accountId)
        => _sessions.Values.Any(session => session.Connected && !session.IsVirtual && session.AccountId == accountId);

    public IReadOnlySet<string> OnlineAccountIds()
        => _sessions.Values
            .Where(session => session.Connected && !session.IsVirtual && !string.IsNullOrWhiteSpace(session.AccountId))
            .Select(session => session.AccountId!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public bool CanChangeRankedFaction(string accountId)
    {
        // 用户裁定（2026-12-11，方案 A）：只把"真实的房间/对局"和"仍然有效的匹配条目"算作阻塞。
        // 结算占位会话、已被移除房间的残留 RoomCode、失效的队列条目都不应把大厅玩家挡住
        // （BUG-20261201-1521536b：曾因占位残留整场/30 分钟误报"匹配、房间、观战或对局期间不能更换派系"）。
        lock (_matchmakingGate)
        {
            var inLiveRoom = _sessions.Values.Any(session =>
                string.Equals(session.AccountId, accountId, StringComparison.OrdinalIgnoreCase)
                && session.RoomCode is { } roomCode
                && _rooms.TryGetValue(roomCode, out var room) && room.SettlementStartedAt is null);
            if (inLiveRoom) return false;
            return !_matchmaking.Any(entry =>
                string.Equals(entry.AccountId, accountId, StringComparison.OrdinalIgnoreCase)
                && IsQueueEntryValid(entry));
        }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> JoinMatchmakingAsync(Guid sessionId, string? mode,
        L12CustomDeckSubmission? submission)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        // Cover admission, pair removal and durable room creation, not merely the list edit.
        // Also fence connection replacement while these memberships are being assigned.
        await _sessionRecoveryGate.WaitAsync();
        try { return await JoinMatchmakingCoreAsync(sessionId, mode, submission); }
        finally { _sessionRecoveryGate.Release(); }
    }

    private async Task<IReadOnlyList<OutgoingMessage>> JoinMatchmakingCoreAsync(Guid sessionId, string? mode,
        L12CustomDeckSubmission? submission)
    {
        if (!_sessions.TryGetValue(sessionId, out var session) || session.AccountId is null)
            return Error(sessionId, "请先登录账号", "matchmakingRejected");
        var normalizedMode = (mode ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedMode is not ("ranked" or "casual"))
            return Error(sessionId, "匹配模式无效", "matchmakingRejected");
        if (!TryGetMatchmakingObservation(session, out _))
        {
            if (IsDepartingMatchmakingObservation(session))
            {
                lock (_matchmakingGate)
                {
                    var retained = _matchmaking.FirstOrDefault(item => item.SessionId == sessionId
                        && IsQueueEntryValid(item));
                    if (retained is not null) return [MatchmakingQueueState(retained, true)];
                }
            }
            var message = session.IsSpectator && session.RoomCode is not null
                          && _rooms.TryGetValue(session.RoomCode, out var observedRoom)
                          && observedRoom.TournamentId is not null
                ? "赛事观战期间不能加入匹配，请先退出赛事观战"
                : "请先离开当前房间";
            return Error(sessionId, message, "matchmakingRejected");
        }
        if (_platform is null) return Error(sessionId, "匹配服务不可用", "matchmakingRejected");
        if (!session.Connected) return Error(sessionId, "连接已失效，请重新连接", "matchmakingRejected");
        if (normalizedMode == "ranked")
        {
            var entryBlock = RankedAdmissionBlock(session.AccountId, _utcNow());
            if (entryBlock is not null) return MatchmakingError(sessionId, entryBlock);
            if (HasOtherRankedBrowserOccupant(session))
                return MatchmakingError(sessionId, "此浏览器已有其他账号正在排位匹配或对局中，请先结束后再试。此限制不代表违规判定。");
        }
        var current = CaptureOperationsPolicy();
        if (TryOperationsEntryBlock(sessionId, current, normalizedMode, out var blocked)) return blocked;
        var policy = normalizedMode == "ranked" ? current.ForRankedMatch(_utcNow()) : current.ForCasualMatch();
        if (normalizedMode == "ranked" && string.IsNullOrWhiteSpace(_platform.RankedProfile(session.AccountId).Faction))
            return Error(sessionId, "请先选择本赛季派系", "matchmakingRejected");
        L12PresetDeckDefinition deck;
        if (submission is not null)
        {
            if (!L12DeckValidator.TryValidate(_catalog, submission, out deck!, out var error,
                    policy.CardRestrictions)) return Error(sessionId, error, "matchmakingRejected");
        }
        else
        {
            if (!TryDefaultPresetIndexes(policy, out var preset, out _))
                return Error(sessionId, "当前规则下没有可用牌库", "matchmakingRejected");
            deck = _catalog.DeckAt(preset);
        }

        MatchmakingEntry? opponent = null;
        MatchmakingEntry entry;
        lock (_matchmakingGate)
        {
            var existing = _matchmaking.FirstOrDefault(item => item.AccountId == session.AccountId
                && item.Mode == normalizedMode && IsQueueEntryValid(item));
            entry = new MatchmakingEntry(sessionId, session.AccountId, normalizedMode, deck,
                existing?.JoinedAt ?? DateTimeOffset.UtcNow, _platform.HiddenRating(session.AccountId),
                existing?.BotDueAt ?? (normalizedMode=="ranked" && BotPool is not null
                    ? _utcNow().AddSeconds(L12RankedBots.WaitSeconds(_platform.BotWaitTier(session.AccountId),Random.Shared)) : null));
            _matchmaking.RemoveAll(item => item.AccountId == entry.AccountId || !IsQueueEntryValid(item));
            opponent = _matchmaking.Where(item => item.Mode == normalizedMode && item.AccountId != entry.AccountId
                    && IsQueueEntryReadyToPair(item) && IsRatingCompatible(entry, item))
                .OrderBy(item => normalizedMode == "ranked"
                    ? _platform.RankedPairPriority(entry.AccountId, item.AccountId, _utcNow()) : 0)
                .ThenBy(item => item.JoinedAt).FirstOrDefault();
            if (opponent is null) _matchmaking.Add(entry);
            else _matchmaking.Remove(opponent);
        }
        if (opponent is null && normalizedMode=="ranked" && BotPool is not null)
            opponent=await ReserveRankedBotAsync(entry,policy);
        if (opponent is null)
            return [new OutgoingMessage(sessionId, new { type = "matchmakingState", queued = true,
                mode = normalizedMode, joinedAt = entry.JoinedAt, message = "已进入匹配队列" })];

        try
        {
            return await PairMatchmakingAsync(sessionId,normalizedMode,submission,session,entry,opponent);
        }
        finally
        {
            if (L12RankedBots.IsBot(opponent.AccountId) && _sessions.TryGetValue(opponent.SessionId,out var bot)
                && bot.RoomCode is null) _sessions.TryRemove(bot.Id,out _);
        }
    }

    private async Task<IReadOnlyList<OutgoingMessage>> PairMatchmakingAsync(Guid sessionId,string normalizedMode,
        L12CustomDeckSubmission? submission,Session session,MatchmakingEntry entry,MatchmakingEntry opponent)
    {
        if (!_sessions.TryGetValue(opponent.SessionId, out var other) || !IsQueueEntryValid(opponent))
            return await JoinMatchmakingCoreAsync(sessionId, normalizedMode, submission);
        if (normalizedMode == "ranked")
        {
            var firstBlock = RankedAdmissionBlock(entry.AccountId, _utcNow());
            var secondBlock = RankedAdmissionBlock(other.AccountId!, _utcNow());
            if (firstBlock is not null || secondBlock is not null)
                return MatchmakingError(sessionId, firstBlock ?? "匹配对象暂不可进行排位，请重新匹配")
                    .Concat(MatchmakingError(other.Id, secondBlock ?? "匹配对象暂不可进行排位，请重新匹配")).ToArray();
        }
        var current = CaptureOperationsPolicy();
        if (TryOperationsEntryBlock(sessionId, current, normalizedMode, out var pairingBlocked))
            return pairingBlocked.Concat(MatchmakingError(opponent.SessionId, "匹配期间运营规则已变更，请重新加入队列")).ToArray();
        var policy = normalizedMode == "ranked" ? current.ForRankedMatch(_utcNow()) : current.ForCasualMatch();
        bool ReservationExpired(L12OperationsPolicySnapshot active) => other.IsVirtual &&
            (opponent.ReservedPool is null || BotPool?.ForAdmission(active, _utcNow()) != opponent.ReservedPool);
        if (ReservationExpired(policy)) return RequeueMatchmakingPair(opponent,entry);
        var firstDeckValid = L12DeckValidator.TryValidatePreset(_catalog, entry.Deck, out var firstError,
            policy.CardRestrictions);
        var secondDeckValid = L12DeckValidator.TryValidatePreset(_catalog, opponent.Deck, out var secondError,
            policy.CardRestrictions);
        if (!firstDeckValid || !secondDeckValid)
        {
            var message = string.IsNullOrWhiteSpace(firstError) ? secondError : firstError;
            return [new OutgoingMessage(sessionId, new { type = "matchmakingRejected", message }),
                new OutgoingMessage(opponent.SessionId, new { type = "matchmakingRejected", message })];
        }

        var room = new Room
        {
            Code = GenerateAvailableRoomCode(), IsMatchmaking = true, OperationsPolicy = policy,
            Options = new L12RoomOptions { MatchModeId = normalizedMode, Spectating = "public",
                HandVisibility = "request", DisasterMode = normalizedMode == "ranked" ? "season" : "all",
                UseCardRestrictions = normalizedMode == "ranked" },
        };
        room.Sessions.Add(opponent.SessionId);
        room.Sessions.Add(sessionId);
        room.Ready[0] = room.Ready[1] = true;
        try
        {
            // Prepare slow inputs without touching either currently observed room.
            var responsePreferences = await ResolveResponsePreferencesAsync([other, session]);
            room.ResponsePreferenceSyncPending[0] = responsePreferences[0].SyncPending;
            room.ResponsePreferenceSyncPending[1] = responsePreferences[1].SyncPending;
            room.Game = new L12GameEngine(_catalog, Guid.NewGuid().ToString("N"), room.Code, Random.Shared.Next(),
                [other.Name, session.Name], [opponent.Deck, entry.Deck], disasterMode: room.Options.DisasterMode,
                operationsPolicy: policy,
                stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
                effectPresentationSnapshot: CaptureEffectPresentationSnapshot(),
                alternateArtUrls: ResolveAlternateArtUrls(
                    [(other, opponent.Deck), (session, entry.Deck)]), utcNow: _utcNow,
                responseModes: responsePreferences.Select(item => item.Mode).ToArray());
        }
        catch { return RequeueMatchmakingPair(opponent, entry, "建立匹配房间失败"); }
        if (normalizedMode == "ranked" && RankedMatchmakingBeforeFinalAdmissionInjector is { } beforeAdmission)
            await beforeAdmission(); // Test seam before any Room/platform gate or membership mutation.
        if (other.IsVirtual && ReservationExpired(CaptureOperationsPolicy()))
            return RequeueMatchmakingPair(opponent,entry);
        _ = TryGetMatchmakingObservation(other, out var tentativeOtherObservation);
        _ = TryGetMatchmakingObservation(session, out var tentativeSessionObservation);
        var observationRooms = new[] { tentativeOtherObservation?.Room, tentativeSessionObservation?.Room }
            .Where(candidate => candidate is not null).Cast<Room>().Distinct()
            .OrderBy(candidate => candidate.Code, StringComparer.OrdinalIgnoreCase).ToArray();
        var acquiredObservationRooms = new List<Room>();
        foreach (var observedRoom in observationRooms)
        {
            if (!observedRoom.Gate.Wait(0))
            {
                for (var index = acquiredObservationRooms.Count - 1; index >= 0; index--)
                    acquiredObservationRooms[index].Gate.Release();
                return RequeueMatchmakingPair(opponent, entry);
            }
            acquiredObservationRooms.Add(observedRoom);
        }

        MatchmakingObservation? otherObservation = null;
        MatchmakingObservation? sessionObservation = null;
        room.Gate.Wait(); // Unpublished room; fence its own lifecycle during durable start.
        try
        {
            if (!TryGetMatchmakingObservation(other, out otherObservation)
                || !TryGetMatchmakingObservation(session, out sessionObservation)
                || !SameMatchmakingObservation(otherObservation, tentativeOtherObservation)
                || !SameMatchmakingObservation(sessionObservation, tentativeSessionObservation))
            {
                return RequeueMatchmakingPair(opponent, entry, "匹配期间房间状态已变化");
            }

            void PublishPreparedRoom()
            {
                // Only existing in-memory membership/clock publication. The
                // observation and room gates are already held; time-control
                // reads may reenter the same platform Monitor, never await.
                RetireMatchmakingObservation(other, otherObservation);
                RetireMatchmakingObservation(session, sessionObservation);
                other.RoomCode = room.Code; other.PlayerIndex = 0; other.CustomDeck = opponent.Deck;
                other.IsSpectator = false;
                session.RoomCode = room.Code; session.PlayerIndex = 1; session.CustomDeck = entry.Deck;
                session.IsSpectator = false;
                InitializeRankedClock(room);
                if (!_rooms.TryAdd(room.Code, room)) throw new InvalidOperationException("匹配房间码冲突");
            }
            if (normalizedMode == "ranked")
            {
                var admission = CommitRankedPairAdmission(entry.AccountId, opponent.AccountId, PublishPreparedRoom);
                if (admission.FirstBlock is not null || admission.SecondBlock is not null)
                    return MatchmakingError(sessionId, admission.FirstBlock ?? "匹配对象暂不可进行排位，请重新匹配")
                        .Concat(MatchmakingError(other.Id, admission.SecondBlock ?? "匹配对象暂不可进行排位，请重新匹配")).ToArray();
            }
            else PublishPreparedRoom();
            for (var index = acquiredObservationRooms.Count - 1; index >= 0; index--)
                acquiredObservationRooms[index].Gate.Release();
            acquiredObservationRooms.Clear();
            // Persistence/await stays outside the platform admission gate.
            await StartRecordedGameAsync(room, [other, session], [opponent.Deck, entry.Deck]);
            RefreshOpponentChatScopeLocked(room);
            RecordRoomGameplayActivity(room);
        }
        catch
        {
            _rooms.TryRemove(new KeyValuePair<string, Room>(room.Code, room));
            RestoreMatchmakingObservation(other, otherObservation);
            RestoreMatchmakingObservation(session, sessionObservation);
            var retry = RequeueMatchmakingPair(opponent, entry, "建立匹配房间失败");
            return retry.Concat(new[] { (other, otherObservation), (session, sessionObservation) }
                .Where(item => item.Item2 is not null && item.Item1.RoomCode is null)
                .Select(item => new OutgoingMessage(item.Item1.Id, new { type = "roomLeft",
                    roomCode = item.Item2!.RoomCode, message = "原观战房间已关闭，匹配队列已保留" }))).ToArray();
        }
        finally
        {
            for (var index = acquiredObservationRooms.Count - 1; index >= 0; index--)
                acquiredObservationRooms[index].Gate.Release();
            room.Gate.Release();
        }
        var found = room.Sessions.Select(id =>
        {
            var retired = id == other.Id ? otherObservation : sessionObservation;
            return new OutgoingMessage(id, new
            {
                type = "matchmakingFound",
                mode = normalizedMode,
                roomCode = room.Code,
                matchId = room.Game!.State.MatchId,
                retiredObservationRoomCode = retired?.RoomCode,
                retiredObservationMatchId = retired?.MatchId,
                message = "匹配成功，正在建立对局",
            });
        });
        return found.Concat(BroadcastRoom(room))
            .Concat(BroadcastGame(room, forceCritical: true)).ToArray();
    }

    public IReadOnlyList<OutgoingMessage> CancelMatchmaking(Guid sessionId)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        _sessionRecoveryGate.Wait();
        try
        {
            if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
            lock (_matchmakingGate) _matchmaking.RemoveAll(entry => entry.SessionId == sessionId
                || (!string.IsNullOrWhiteSpace(session.AccountId) && entry.AccountId == session.AccountId));
            return [new OutgoingMessage(sessionId, new { type = "matchmakingState", queued = false,
                message = "已取消匹配" })];
        }
        finally { _sessionRecoveryGate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> PollMatchmakingAsync(Guid sessionId)
    {
        if (!TryDeploymentMixedGuard(out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (_sessions.TryGetValue(sessionId, out var session) && session.RoomCode is not null
            && !IsDepartingMatchmakingObservation(session) && !TryGetMatchmakingObservation(session, out _))
            return await RecoveryStateAsync(sessionId);
        MatchmakingEntry? existing;
        lock (_matchmakingGate)
            existing = _matchmaking.FirstOrDefault(entry => entry.SessionId == sessionId && IsQueueEntryValid(entry));
        if (existing is null)
            return
                [new OutgoingMessage(sessionId, new { type = "matchmakingState", queued = false,
                    message = "当前不在匹配队列" })];
        return await JoinMatchmakingAsync(sessionId, existing.Mode, RebuildQueuedDeck(existing.Deck));
    }

    // 重建队列提交体必须原样保留牌库的全部展示字段：漏一个字段，轮询（客户端每 5 秒一次）
    // 就会把只带 AlternateArtCopies 的牌库静默洗成纯原画（BUG-20261120-2e7ce237）。
    // 以后新增展示字段只改这里，不要在调用点再拼一份。
    internal static L12CustomDeckSubmission RebuildQueuedDeck(L12PresetDeckDefinition existing) => new()
    {
        PublicationId = existing.PublicationId,
        PublicationVersion = existing.PublicationVersion,
        RepresentativeCardIds = existing.RepresentativeCardIds is null ? null : [.. existing.RepresentativeCardIds],
        Name = existing.Name,
        MasterId = existing.MasterId,
        CardIds = [.. existing.CardIds],
        MoraleIds = [.. existing.MoraleIds],
        SpecialIds = [.. existing.SpecialIds],
        BenchIds = [.. existing.BenchIds],
        AlternateArtSelections = new Dictionary<string, string>(existing.AlternateArtSelections, StringComparer.OrdinalIgnoreCase),
        AlternateArtCopies = existing.AlternateArtCopies.ToDictionary(item => item.Key,
            item => new List<string>(item.Value), StringComparer.OrdinalIgnoreCase),
    };

    private bool IsQueueEntryValid(MatchmakingEntry entry)
        => _sessions.TryGetValue(entry.SessionId, out var session) && session.Connected
            && session.AccountId == entry.AccountId
            && (TryGetMatchmakingObservation(session, out _) || session.RoomCode is null
                || IsDepartingMatchmakingObservation(session));

    private bool IsQueueEntryReadyToPair(MatchmakingEntry entry)
        => _sessions.TryGetValue(entry.SessionId, out var session) && session.AccountId == entry.AccountId
            && TryGetMatchmakingObservation(session, out _);

    private bool IsDepartingMatchmakingObservation(Session session)
        => session.IsSpectator && (session.RoomCode is not { } code
            || !_rooms.TryGetValue(code, out var room) || (room.TournamentId is null && room.Closed));

    private static bool SameMatchmakingObservation(MatchmakingObservation? current,
        MatchmakingObservation? captured)
        => current is null || (captured is not null && ReferenceEquals(current.Room, captured.Room)
            && current.RoomCode == captured.RoomCode && current.MatchId == captured.MatchId);

    private bool TryGetMatchmakingObservation(Session session,
        out MatchmakingObservation? observation)
    {
        observation = null;
        if (!session.Connected) return false;
        if (session.Director) return false;
        if (session.RoomCode is null) return !session.IsSpectator && session.PlayerIndex is null;
        if (!session.IsSpectator || !_rooms.TryGetValue(session.RoomCode, out var room)
            || room.TournamentId is not null || room.Game is null)
            return false;
        lock (room.Spectators)
        {
            if (session.RoomCode is null) return !session.IsSpectator && session.PlayerIndex is null;
            if (room.Closed || !_rooms.TryGetValue(room.Code, out var currentRoom)
                || !ReferenceEquals(room, currentRoom) || !session.IsSpectator
                || session.RoomCode != room.Code || !room.Spectators.Contains(session.Id))
                return false;
            observation = new MatchmakingObservation(room, room.Code, room.Game.State.MatchId,
                session.CustomDeck);
            return true;
        }
    }

    private static void RetireMatchmakingObservation(Session session,
        MatchmakingObservation? observation)
    {
        if (observation is null) return;
        lock (observation.Room.Spectators) observation.Room.Spectators.Remove(session.Id);
    }

    private void RestoreMatchmakingObservation(Session session,
        MatchmakingObservation? observation)
    {
        if (observation is not null)
        {
            lock (observation.Room.Spectators)
            {
                if (!observation.Room.Closed
                    && _rooms.TryGetValue(observation.RoomCode, out var currentRoom)
                    && ReferenceEquals(observation.Room, currentRoom)
                    && currentRoom.Game?.State.MatchId == observation.MatchId)
                {
                    if (!observation.Room.Spectators.Contains(session.Id))
                        observation.Room.Spectators.Add(session.Id);
                    session.RoomCode = observation.RoomCode;
                    session.PlayerIndex = null;
                    session.CustomDeck = observation.CustomDeck;
                    session.IsSpectator = true;
                    // 恢复/重连回到观战席位时同样纳入本桌频道（P4 切片③）。
                    RefreshOpponentChatScopeLocked(observation.Room);
                    return;
                }
            }
        }
        ClearRoomMembership(session);
    }

    private static OutgoingMessage MatchmakingQueueState(MatchmakingEntry entry, bool queued,
        bool observationResyncRequired = false)
        => new(entry.SessionId, new { type = "matchmakingState", queued, mode = entry.Mode,
            observationResyncRequired,
            joinedAt = entry.JoinedAt, message = queued ? "仍在匹配队列中" : "当前匹配状态已变化，请重新匹配" });

    private IReadOnlyList<OutgoingMessage> RequeueMatchmakingPair(MatchmakingEntry opponent,
        MatchmakingEntry entry, string? rejection = null)
    {
        var entries = new[] { opponent, entry }.Where(e=>!L12RankedBots.IsBot(e.AccountId)).ToArray();
        var messages = rejection is null ? new List<OutgoingMessage>()
            : entries.Select(item => new OutgoingMessage(item.SessionId,
                new { type = "matchmakingRejected", message = rejection })).ToList();
        lock (_matchmakingGate)
        {
            _matchmaking.RemoveAll(item => item.AccountId == opponent.AccountId
                || item.AccountId == entry.AccountId);
            foreach (var candidate in entries)
            {
                var queued = IsQueueEntryValid(candidate);
                if (queued) _matchmaking.Add(candidate);
                messages.Add(MatchmakingQueueState(candidate, queued, rejection is not null
                    && _sessions.TryGetValue(candidate.SessionId, out var current) && current.IsSpectator));
            }
        }
        return messages;
    }

    private bool HasOtherRankedBrowserOccupant(Session joining)
    {
        if (string.IsNullOrEmpty(joining.RankedBrowserKey)) return false;
        lock (_matchmakingGate)
            return _sessions.Values.Any(other => other.AccountId != joining.AccountId
                && !other.IsVirtual && other.RankedBrowserKey == joining.RankedBrowserKey
                && (_matchmaking.Any(entry => entry.SessionId == other.Id && entry.Mode == "ranked"
                        && IsQueueEntryValid(entry))
                    || (other.RoomCode is not null && !other.IsSpectator
                        && _rooms.TryGetValue(other.RoomCode, out var room)
                        && room.Options.MatchModeId == "ranked" && room.Game is not null
                        && room.Game.State.Phase != L12Phase.GameOver)));
    }

    private static bool IsRatingCompatible(MatchmakingEntry first, MatchmakingEntry second)
    {
        if (first.Mode != "ranked") return true;
        var now = DateTimeOffset.UtcNow;
        var sharedSeconds = Math.Min((now - first.JoinedAt).TotalSeconds, (now - second.JoinedAt).TotalSeconds);
        var allowed = sharedSeconds < 15 ? 100 : sharedSeconds < 30 ? 175 : sharedSeconds < 60 ? 275
            : sharedSeconds < 90 ? 400 : 500;
        return Math.Abs(first.HiddenRating - second.HiddenRating) <= allowed;
    }

    public L12RoomRuntimeStats RuntimeStats()
    {
        var connected = _sessions.Values.Where(session => session.Connected && !session.IsVirtual).ToArray();
        return new L12RoomRuntimeStats(
            connected.Where(session => !string.IsNullOrWhiteSpace(session.AccountId))
                .Select(session => session.AccountId!).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            connected.Length,
            _rooms.Count,
            _rooms.Values.Count(room => room.Game is not null && room.Game.State.Phase != L12Phase.GameOver));
    }

    internal readonly record struct OnlineParticipant(string? RoomCode, bool IsSpectator, bool InRoom,
        bool Playing, string? Spectating, Guid SessionId);
    internal readonly record struct PresencePolicy(bool Maintenance, string? Message);
    internal PresencePolicy ReadPresencePolicy()
    {
        var policy = CaptureOperationsPolicy();
        var blocked = policy.IsNewGameEntryBlocked(DateTimeOffset.UtcNow);
        return new(blocked, blocked ? policy.Maintenance.Message : null);
    }

    // Reuse only connected session facts within one refresh. Relationships, room access
    // and the resulting wire view must still be evaluated separately for every viewer.
    internal IReadOnlyDictionary<string, OnlineParticipant> CaptureOnlineParticipants()
        => _sessions.Values
            .Where(session => session.Connected && !session.IsVirtual && !string.IsNullOrWhiteSpace(session.AccountId))
            .GroupBy(session => session.AccountId!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group =>
            {
                var chosen = group.OrderByDescending(candidate => candidate.RoomCode is not null && !candidate.IsSpectator
                        && _rooms.TryGetValue(candidate.RoomCode, out var candidateRoom) && candidateRoom.Game is not null)
                    .ThenByDescending(candidate => candidate.RoomCode is not null)
                    .First();
                var room = chosen.RoomCode is { } code ? _rooms.GetValueOrDefault(code) : null;
                return new OnlineParticipant(room?.Code, chosen.IsSpectator,
                    group.Any(session => session.RoomCode is not null), room?.Game is not null,
                    room?.Options.Spectating, chosen.Id);
            }, StringComparer.OrdinalIgnoreCase);

    public IReadOnlyDictionary<string, L12OnlinePresence> DescribeOnlinePresence(string viewerAccountId,
        IReadOnlySet<string>? committedFriendIds = null)
        => DescribeOnlinePresence(viewerAccountId, committedFriendIds, CaptureOnlineParticipants());

    internal IReadOnlyDictionary<string, L12OnlinePresence> DescribeOnlinePresence(string viewerAccountId,
        IReadOnlySet<string>? committedFriendIds, IReadOnlyDictionary<string, OnlineParticipant> online,
        PresencePolicy? capturedPolicy = null)
    {
        var viewerInRoom = online.TryGetValue(viewerAccountId, out var viewer) && viewer.InRoom;
        var currentPolicy = capturedPolicy ?? ReadPresencePolicy();
        var maintenanceActive = currentPolicy.Maintenance;
        // Trusted in-process callers without a relationship projection retain their room view.
        // Player endpoints always supply a committed set, including the empty set.
        var ids = committedFriendIds is null ? online.Keys
            : committedFriendIds.Append(viewerAccountId).Distinct(StringComparer.OrdinalIgnoreCase);
        return ids.Where(online.ContainsKey)
            .ToDictionary(id => id, id =>
            {
                var session = online[id];
                var isSelf = string.Equals(id, viewerAccountId, StringComparison.OrdinalIgnoreCase);
                var friends = !isSelf && (committedFriendIds is not null
                    ? committedFriendIds.Contains(id) : _platform?.AreFriends(viewerAccountId, id) == true);
                if (session.RoomCode is null)
                    return new L12OnlinePresence(id, "idle", null,
                        !maintenanceActive && !isSelf && friends && !viewerInRoom, false,
                        isSelf ? "当前账号" : maintenanceActive ? currentPolicy.Message
                            : !friends ? "成为好友后可邀请对战" : viewerInRoom ? "请先离开当前房间" : null);

                if (session.IsSpectator)
                    return new L12OnlinePresence(id, "spectating", null, false, false,
                        isSelf ? "当前账号" : "该玩家正在观战");
                if (!session.Playing)
                    return new L12OnlinePresence(id, "inRoom", null, false, false,
                        isSelf ? "当前账号" : "该玩家正在房间中");

                var canSpectate = !maintenanceActive && !isSelf && !viewerInRoom
                    && session.Spectating != "disabled"
                    && (session.Spectating != "friends" || friends);
                var reason = isSelf ? "当前账号"
                    : maintenanceActive ? currentPolicy.Message
                    : viewerInRoom ? "请先离开当前房间"
                    : session.Spectating == "disabled" ? "该房间禁止观战"
                    : session.Spectating == "friends" && !friends ? "该房间仅限好友观战"
                    : null;
                return new L12OnlinePresence(id, "playing", canSpectate ? session.RoomCode : null,
                    false, canSpectate, reason);
            }, StringComparer.OrdinalIgnoreCase);
    }

    public IReadOnlyList<OutgoingMessage> InviteFriend(Guid sessionId, string? targetAccountId)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        lock (_friendInvitationGate) return InviteFriendCore(sessionId, targetAccountId);
    }

    private IReadOnlyList<OutgoingMessage> InviteFriendCore(Guid sessionId, string? targetAccountId)
    {
        if (!_sessions.TryGetValue(sessionId, out var sender) || sender.AccountId is null)
            return Error(sessionId, "会话不存在");
        var policy = CaptureOperationsPolicy();
        if (TryOperationsEntryBlock(sessionId, policy, "friendly", out var blocked))
            return blocked;
        if (sender.RoomCode is not null) return Error(sessionId, "请先离开当前房间再邀请好友");
        var targetId = (targetAccountId ?? string.Empty).Trim();
        if (_platform is null || !_platform.AreFriends(sender.AccountId, targetId)) return Error(sessionId, "只能邀请已成为好友的玩家");
        var recipients = _sessions.Values.Where(session => session.Connected && session.AccountId == targetId).ToArray();
        if (recipients.Length == 0) return Error(sessionId, "该好友当前不在线");
        if (recipients.Any(session => session.RoomCode is not null)) return Error(sessionId, "该好友已在房间或对局中");

        var now = _utcNow();
        RemoveExpiredFriendInvitationsLocked(now);
        var invitation = new FriendInvitation
        {
            Id = Guid.NewGuid().ToString("N"),
            RoomCode = GenerateAvailableRoomCode(),
            FromAccountId = sender.AccountId,
            ToAccountId = targetId,
            CreatedAt = now,
        };
        _friendInvitations[invitation.Id] = invitation;
        var payload = new
        {
            type = "friendInvitation", invitationId = invitation.Id, invitation.RoomCode,
            fromAccountId = sender.AccountId, fromName = sender.Name,
        };
        return recipients.Select(recipient => new OutgoingMessage(recipient.Id, payload))
            .Append(new OutgoingMessage(sessionId, new
            {
                type = "friendInvitationSent", invitationId = invitation.Id, invitation.RoomCode,
                targetAccountId = targetId, message = $"邀请已发送，预留房间码 {invitation.RoomCode}",
            })).ToArray();
    }

    // All invitation writers and readiness share this gate. Remove only the same
    // expired entry; at exactly ten minutes the original acceptance boundary remains valid.
    private void RemoveExpiredFriendInvitationsLocked(DateTimeOffset now)
    {
        var cutoff = now - FriendInvitationLifetime;
        foreach (var entry in _friendInvitations)
            if (entry.Value.CreatedAt < cutoff)
                _friendInvitations.TryRemove(entry);
    }

    public IReadOnlyList<OutgoingMessage> ResolveFriendInvitation(Guid sessionId, string? invitationId, bool accept)
    {
        if (!TryDeploymentGuard(admission: accept, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        lock (_friendInvitationGate) return ResolveFriendInvitationCore(sessionId, invitationId, accept);
    }

    public IReadOnlyList<OutgoingMessage> CancelFriendInvitation(Guid sessionId, string? invitationId)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        lock (_friendInvitationGate)
        {
            if (!_sessions.TryGetValue(sessionId, out var sender) || sender.AccountId is null)
                return Error(sessionId, "会话不存在");
            var id = (invitationId ?? string.Empty).Trim();
            if (!_friendInvitations.TryGetValue(id, out var invitation)
                || invitation.FromAccountId != sender.AccountId)
                return Error(sessionId, "邀请不存在或已失效");
            _friendInvitations.TryRemove(id, out _);
            return _sessions.Values.Where(session => session.Connected
                    && (session.AccountId == invitation.FromAccountId || session.AccountId == invitation.ToAccountId))
                .Select(session => new OutgoingMessage(session.Id,
                    new { type = "friendInvitationRevoked", invitationId = id, message = "邀请已撤回" })).ToArray();
        }
    }

    private IReadOnlyList<OutgoingMessage> ResolveFriendInvitationCore(Guid sessionId, string? invitationId, bool accept)
    {
        if (!_sessions.TryGetValue(sessionId, out var recipient) || recipient.AccountId is null)
            return Error(sessionId, "会话不存在");
        RemoveExpiredFriendInvitationsLocked(_utcNow());
        L12OperationsPolicySnapshot? policy = null;
        if (accept)
        {
            var currentPolicy = CaptureOperationsPolicy();
            if (TryOperationsEntryBlock(sessionId, currentPolicy, "friendly", out var blocked))
                return blocked;
            policy = currentPolicy.ForFriendlyRoom(useCardRestrictions: false, disasterMode: "all");
        }
        var id = (invitationId ?? string.Empty).Trim();
        if (!_friendInvitations.TryGetValue(id, out var invitation)
            || invitation.ToAccountId != recipient.AccountId)
            return Error(sessionId, "邀请不存在或已失效");
        _friendInvitations.TryRemove(id, out _);
        var senders = _sessions.Values.Where(session => session.Connected
            && session.AccountId == invitation.FromAccountId).ToArray();
        if (!accept)
            return senders.Select(sender => new OutgoingMessage(sender.Id,
                    new { type = "friendInvitationRejected", invitationId = id, message = $"{recipient.Name} 拒绝了对战邀请" }))
                .Append(new OutgoingMessage(sessionId, new { type = "friendInvitationResolved", invitationId = id }))
                .ToArray();
        var host = senders.FirstOrDefault(session => session.RoomCode is null);
        if (host is null) return Error(sessionId, "发起方已离线或进入其他房间");
        if (recipient.RoomCode is not null) return Error(sessionId, "你已在其他房间");

        var room = new Room
        {
            Code = invitation.RoomCode,
            OperationsPolicy = policy!,
            Options = NormalizeFriendlyOptions(null, policy!.DefaultRoomConfig),
        };
        if (!_rooms.TryAdd(room.Code, room)) return Error(sessionId, "预留房间码已失效，请重新邀请");
        room.Sessions.Add(host.Id);
        room.Sessions.Add(sessionId);
        host.RoomCode = recipient.RoomCode = room.Code;
        host.PlayerIndex = 0;
        recipient.PlayerIndex = 1;
        var inviteHasPreset = TryDefaultPresetIndexes(policy!, out var invitedHostDeck, out var invitedGuestDeck);
        var hostDeckIndex = inviteHasPreset ? invitedHostDeck : -1;
        var recipientDeckIndex = inviteHasPreset ? invitedGuestDeck : -1;
        host.SelectedDeckIndex = hostDeckIndex;
        recipient.SelectedDeckIndex = recipientDeckIndex;
        RecordRoomGameplayActivity(room);
        var created = room.Sessions.Select(memberId => new OutgoingMessage(memberId, new
        {
            type = "friendRoomCreated", invitationId = id, roomCode = room.Code, hostAccountId = host.AccountId,
            message = "好友已接受邀请，已直接创建房间",
        }));
        return created.Concat(BroadcastRoom(room)).ToArray();
    }

    /// <summary>
    /// 同账号重新握手后立即恢复房间、完整对局快照、待处理 Prompt 与可见信息。
    /// WebSocket 只负责连接；权威状态仍由房间和 L12GameEngine 持有。
    /// </summary>
    public IReadOnlyList<OutgoingMessage> RecoveryState(Guid sessionId)
        => RecoveryStateAsync(sessionId).GetAwaiter().GetResult();

    /// <summary>
    /// 为后台 Bug 记录附加最小权威快照。只记录流程标识和计数，不记录手牌、
    /// 牌库内容或私有选择，既可定位断线/卡死，也不会向反馈接口泄露隐藏信息。
    /// </summary>
    public async Task<L12BugDiagnosticView?> CaptureBugDiagnosticAsync(string? matchId, string? roomCode)
    {
        if (string.IsNullOrWhiteSpace(matchId) && string.IsNullOrWhiteSpace(roomCode)) return null;
        var room = _rooms.Values.FirstOrDefault(candidate =>
            (!string.IsNullOrWhiteSpace(matchId)
                && string.Equals(candidate.Game?.State.MatchId, matchId, StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrWhiteSpace(roomCode)
                && string.Equals(candidate.Code, roomCode, StringComparison.OrdinalIgnoreCase)));
        if (room?.Game is null) return null;

        await room.Gate.WaitAsync();
        try
        {
            var state = room.Game.State;
            return new L12BugDiagnosticView(_utcNow(), state.MatchId, room.Code, state.Phase.ToString(), state.Round,
                state.TurnSerial, state.ActivePlayer, state.Revision, room.CommandSequence,
                state.EffectStack.Concat(state.DeferredEffectStack).Select(item =>
                    $"{item.Trigger}:{item.SourceCardId}:{item.Data.GetValueOrDefault("atomicFlow", "-")}").ToArray(),
                state.PendingPrompts.Select(prompt =>
                    $"{prompt.Kind}:{prompt.Continuation}:{prompt.Data.GetValueOrDefault("action", "-")}").ToArray(),
                state.Events.TakeLast(20).Select(entry => entry.Type).ToArray());
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> RecoveryStateAsync(Guid sessionId)
    {
        if (!TryDeploymentMixedGuard(out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)
            || session.RoomCode is null
            || !_rooms.TryGetValue(session.RoomCode, out var room)) return [];
        var gateStart = Stopwatch.GetTimestamp();
        await room.Gate.WaitAsync();
        L12ExperienceMetrics.Elapsed(ExperienceMode.Recovery, ExperienceStage.Gate, gateStart);
        try
        {
            if (room.Tutorial is not null && room.Closed)
                return Error(sessionId, "本关记录不可用，请恢复后退出重开", "tutorialRestartRequired");
            await ResolveUnconfirmedStartLockedAsync(room);
            var tournamentStartBlocked = false;
            if (room.Game is not null)
            {
                await ApplyRankedClockConclusionLockedAsync(room, _utcNow());
                await ExpireResponseWindowLockedAsync(room, _utcNow());
                await RefreshRoomResponsePreferencesAsync(room);
            }
            if (room.TournamentId is not null)
            {
                tournamentStartBlocked = await StartTournamentGameIfReadyLockedAsync(room);
                if (room.Game?.State.Phase == L12Phase.GameOver)
                    await CompleteTournamentRoomGameAsync(room);
            }
            if (room.TournamentId is null && room.Game?.State.Phase == L12Phase.GameOver
                && room.Game.State.EndedByAgreedDraw)
                await CompleteTournamentRoomGameAsync(room);
            var messages = BroadcastRoom(room).ToList();
            if (room.Teams is not null) messages.AddRange(TeamUpdates(room));
            if (session.IsSpectator) messages.Add(RoomStateForViewer(room, session));
            if (room.Game is not null) messages.AddRange(BroadcastGame(room, forceCritical: true,
                forceFullSessionId: sessionId));
            if (room.Tutorial is { Frozen: true })
                messages.AddRange(Error(sessionId, "本关记录未能完成，请退出后重开本关", "tutorialRestartRequired"));
            return tournamentStartBlocked
                ? messages.Concat(MaintenanceBlocked(sessionId, CaptureOperationsPolicy())).ToArray()
                : messages.ToArray();
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> RecoveryStateWithAckAsync(Guid sessionId,
        bool recovered = false)
    {
        if (!TryDeploymentMixedGuard(out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
        if (session.RoomCode is null || !_rooms.TryGetValue(session.RoomCode, out var room))
            return [RecoveryComplete(session, recovered, null)];
        var gateStart = Stopwatch.GetTimestamp();
        await room.Gate.WaitAsync();
        L12ExperienceMetrics.Elapsed(ExperienceMode.Recovery, ExperienceStage.Gate, gateStart);
        try
        {
            if (room.Tutorial is not null && room.Closed)
                return Error(sessionId, "本关记录不可用，请恢复后退出重开", "tutorialRestartRequired");
            await ResolveUnconfirmedStartLockedAsync(room);
            var tournamentStartBlocked = false;
            if (room.Game is not null)
            {
                await ApplyRankedClockConclusionLockedAsync(room, _utcNow());
                await ExpireResponseWindowLockedAsync(room, _utcNow());
                await RefreshRoomResponsePreferencesAsync(room);
            }
            if (room.TournamentId is not null)
            {
                tournamentStartBlocked = await StartTournamentGameIfReadyLockedAsync(room);
                if (room.Game?.State.Phase == L12Phase.GameOver)
                    await CompleteTournamentRoomGameAsync(room);
            }
            if (room.TournamentId is null && room.Game?.State.Phase == L12Phase.GameOver
                && room.Game.State.EndedByAgreedDraw)
                await CompleteTournamentRoomGameAsync(room);
            var messages = BroadcastRoom(room).ToList();
            if (room.Teams is not null) messages.AddRange(TeamUpdates(room));
            if (session.IsSpectator) messages.Add(RoomStateForViewer(room, session));
            if (room.Game is not null) messages.AddRange(BroadcastGame(room, forceCritical: true,
                forceFullSessionId: sessionId));
            if (tournamentStartBlocked)
                messages.AddRange(MaintenanceBlocked(sessionId, CaptureOperationsPolicy()));
            if (room.Tutorial is { Frozen: true })
                messages.AddRange(Error(sessionId, "本关记录未能完成，请退出后重开本关", "tutorialRestartRequired"));
            messages.Add(RecoveryComplete(session, recovered, room));
            return messages;
        }
        finally { room.Gate.Release(); }
    }

    private OutgoingMessage RecoveryComplete(Session session, bool recovered, Room? room)
        => new(session.Id, new
        {
            type = "recoveryComplete",
            connectionGeneration = session.ConnectionGeneration,
            recovered,
            roomCode = room?.Code,
            matchId = room?.Game?.State.MatchId,
            recoveryRevision = room?.Game?.State.Revision,
            pendingPrompt = room?.Game?.State.PendingPrompts.Any(prompt => prompt.PlayerIndex == session.PlayerIndex) == true,
            rankedClockRestored = room?.RankedClock is not null,
        });

    private static string NormalizeDiagnosticReason(string reason)
    {
        var value = string.IsNullOrWhiteSpace(reason) ? "unspecified" : reason.Trim();
        return value[..Math.Min(value.Length, 160)];
    }

    public IReadOnlyList<OutgoingMessage> CreateRoom(Guid sessionId, L12RoomOptions? options = null)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
        if (session.RoomCode is not null) return Error(sessionId, "已经加入房间");
        var currentPolicy = CaptureOperationsPolicy();
        var normalizedOptions = NormalizeFriendlyOptions(options, currentPolicy.DefaultRoomConfig);
        if (TryOperationsEntryBlock(sessionId, currentPolicy, normalizedOptions.MatchModeId, out var blocked))
            return blocked;
        var policy = currentPolicy.ForFriendlyRoom(normalizedOptions.UseCardRestrictions,
            normalizedOptions.DisasterMode);
        if (CheckVariantDisasterPool(normalizedOptions, policy) is { } problem) return Error(sessionId, problem);
        // 没有合规预组不再拒绝建房：预组只是默认值，玩家可以自选合法牌组（EFF/房间死锁修复）。
        var hostDeckIndex = TryDefaultPresetIndexes(policy, out var defaultHostDeck, out _) ? defaultHostDeck : -1;
        Room room;
        do
        {
            room = new Room
            {
                Code = GenerateRoomCode(),
                Options = normalizedOptions,
                OperationsPolicy = policy,
            };
            room.Sessions.Add(sessionId);
            if (ConfigureSeating(room, normalizedOptions.VariantId, null) is { } issue)
                return Error(sessionId, issue);
        }
        while (!_rooms.TryAdd(room.Code, room));
        session.RoomCode = room.Code;
        session.PlayerIndex = 0;
        session.SelectedDeckIndex = hostDeckIndex;
        RecordRoomGameplayActivity(room);
        return BroadcastRoom(room);
    }

    public IReadOnlyList<OutgoingMessage> UpdateRoomOptions(Guid sessionId, L12RoomOptions? options)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error);
        if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请稍后重试");
        try
        {
        if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room))
            return Error(sessionId, "房间状态已变化，请重新进入");
        if (room.TournamentId is not null)
            return Error(sessionId, "赛事房间已绑定规则快照，不能通过普通房间命令修改");
        if (room.Game is not null) return Error(sessionId, "对局开始后不能修改房间规则");
        if (session.PlayerIndex != 0 || room.Sessions.FirstOrDefault() != sessionId)
            return Error(sessionId, "只有房主可以修改房间规则");

        var currentPolicy = CaptureOperationsPolicy();
        var normalized = NormalizeFriendlyOptions(options, currentPolicy.DefaultRoomConfig);
        if (TryOperationsEntryBlock(sessionId, currentPolicy, normalized.MatchModeId, out var blocked))
            return blocked;
        var scopedPolicy = currentPolicy.ForFriendlyRoom(normalized.UseCardRestrictions, normalized.DisasterMode);
        if (CheckVariantDisasterPool(normalized, scopedPolicy) is { } problem) return Error(sessionId, problem);

        if (ConfigureSeating(room, normalized.VariantId, options?.SeatRevision) is { } issue)
            return Error(sessionId, issue);
        var gameplayChanged = room.Options.VariantId != normalized.VariantId
            || !SameGameplayRoomOptions(room.Options, normalized) || room.Ready.Any(value => value);
        room.Options = normalized;
        room.OperationsPolicy = scopedPolicy;
        // 规则收紧后把已不合规的预组选择清掉（自建牌组不动），成员才不会指着一个非法预组卡住。
        var scopedFallbackPreset = TryDefaultPresetIndexes(scopedPolicy, out var scopedFirstPreset, out _) ? scopedFirstPreset : -1;
        foreach (var memberId in room.Sessions)
        {
            var member = _sessions[memberId];
            if (member.CustomDeck is not null) continue;
            if (!IsPresetAllowed(scopedPolicy, member.SelectedDeckIndex, out _))
                member.SelectedDeckIndex = scopedFallbackPreset;
        }
        for (var index = 0; index < room.Ready.Length; index++) room.Ready[index] = false;
        if (gameplayChanged) RecordRoomGameplayActivity(room);
        return BroadcastRoom(room);
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> CreateSandboxAsync(Guid sessionId, L12SandboxRequest? request)
        => await CreateSandboxCoreAsync(sessionId, request, trustedFixture: false);

    private async Task<IReadOnlyList<OutgoingMessage>> CreateSandboxCoreAsync(Guid sessionId,
        L12SandboxRequest? request, bool trustedFixture)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
        if (session.RoomCode is not null) return Error(sessionId, "已经加入房间");
        request ??= new L12SandboxRequest();
        var currentPolicy = CaptureOperationsPolicy();
        if (MaintenanceSandboxFenceActive())
            return OperationsBlocked(sessionId, "sandbox_deployment_fenced",
                "版本切换准备中，暂时不能建立新的测试沙盒。");
        if (currentPolicy.IsNewGameEntryBlocked(_utcNow())
            && !HasMaintenanceSandboxPermission(session))
            return MaintenanceBlocked(sessionId, currentPolicy);
        if (!trustedFixture && !HasPlayerSandboxPermission(session))
            return Error(sessionId, "请使用有效登录账号建立测试沙盒", "sandboxForbidden");
        if (request.VariantId is not (null or "standard"))
        {
            if (trustedFixture) return Error(sessionId, "预置场景不支持变体", "sandboxRejected");
            return await CreateVariantSandboxAsync(session, request, currentPolicy.ForSandbox("all"));
        }
        if (request.SeatDecks is not null) return Error(sessionId, "标准沙盒不使用多人席位", "sandboxRejected");
        var disasterMode = (request.DisasterMode ?? string.Empty).Trim().ToLowerInvariant();
        if (disasterMode is not ("all" or "random" or "custom" or "none"))
            return Error(sessionId, "沙盒天灾模式仅支持全部、随机、自定或不使用天灾", "sandboxRejected");
        var policy = currentPolicy.ForSandbox(disasterMode);
        if (!TryDefaultPresetIndexes(policy, out var playerDeckIndex, out var opponentDeckIndex))
            return OperationsBlocked(sessionId, "no_legal_default_preset", "当前没有可用于新沙盒的合法官方预组");

        L12PresetDeckDefinition playerDeck;
        L12PresetDeckDefinition opponentDeck;
        if (request.PlayerDeck is not null)
        {
            if (!L12DeckValidator.TryValidate(_catalog, request.PlayerDeck, out playerDeck!, out var playerError,
                    policy.CardRestrictions))
                return Error(sessionId, $"我方牌库无效：{playerError}", "deckRejected");
        }
        else playerDeck = _catalog.DeckAt(playerDeckIndex);
        if (request.OpponentDeck is not null)
        {
            if (!L12DeckValidator.TryValidate(_catalog, request.OpponentDeck, out opponentDeck!, out var opponentError,
                    policy.CardRestrictions))
                return Error(sessionId, $"对手牌库无效：{opponentError}", "deckRejected");
        }
        else opponentDeck = _catalog.DeckAt(opponentDeckIndex);

        Room room;
        do
        {
            room = new Room
            {
                Code = GenerateRoomCode(),
                IsSandbox = true,
                TrustedSandboxFixture = trustedFixture,
                GmControllerSessionId = sessionId,
                OperationsPolicy = policy,
                Options = new L12RoomOptions
                {
                    MatchModeId = "sandbox",
                    Spectating = "disabled",
                    HandVisibility = "public",
                    DisasterMode = disasterMode,
                    UseCardRestrictions = false,
                },
            };
        }
        while (!_rooms.TryAdd(room.Code, room));

        var opponentId = Guid.NewGuid();
        var opponent = new Session
        {
            Id = opponentId,
            Name = "测试对手",
            RoomCode = room.Code,
            PlayerIndex = 1,
            SelectedDeckIndex = opponentDeckIndex,
            CustomDeck = opponentDeck,
            IsVirtual = true,
        };
        _sessions[opponentId] = opponent;
        room.Sessions.Add(sessionId);
        room.Sessions.Add(opponentId);
        room.Ready[0] = room.Ready[1] = true;
        session.RoomCode = room.Code;
        session.PlayerIndex = 0;
        session.SelectedDeckIndex = playerDeckIndex;
        session.CustomDeck = playerDeck;

        var sandboxPreference = await ResolveResponsePreferenceAsync(session.AccountId);
        room.ResponsePreferenceSyncPending[0] = sandboxPreference.SyncPending;
        room.Game = new L12GameEngine(
            _catalog, Guid.NewGuid().ToString("N"), room.Code, Random.Shared.Next(),
            [session.Name, opponent.Name], [playerDeck, opponentDeck], skipPreparation: true,
            disasterMode: room.Options.DisasterMode, operationsPolicy: room.OperationsPolicy,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
            effectPresentationSnapshot: CaptureEffectPresentationSnapshot(),
            alternateArtUrls: ResolveAlternateArtUrls([session, opponent]), utcNow: _utcNow,
            responseModes: [sandboxPreference.Mode, L12GameEngine.DefaultResponseMode]);
        room.Game.InitializeGmDisasters();
        foreach (var playerIndex in new[] { 0, 1 })
        {
            var bootstrap = new L12Command("mulligan", CardInstanceIds: []);
            var result = room.Game.Handle(playerIndex, bootstrap);
            room.CommandSequence++;
            _ = result;
        }
        // 启动换牌是建立可操作沙盒的内部步骤，不冒充 GM 命令；将其完成后的
        // 权威状态作为录像起点，后续所有合法命令从序号 1 连续记录。
        room.CommandSequence = 0;
        try
        {
            await _recorder.StartAsync(room.Game, "sandbox", session.AccountId, null,
                [playerDeck, opponentDeck]);
        }
        catch (Exception persistenceError)
        {
            room.Closed = true;
            _rooms.TryRemove(room.Code, out _);
            _sessions.TryRemove(opponentId, out _);
            ClearRoomMembership(session);
            L12Log.Error("roommanager", $"Sandbox recording start ({room.Code}): {persistenceError.Message}");
            return Error(sessionId, "沙盒录像暂时不可用，未建立未记录的沙盒", "sandboxRejected");
        }
        RecordRoomGameplayActivity(room);
        return BroadcastRoom(room).Concat(BroadcastGame(room, forceCritical: true)).ToArray();
    }

    /// <summary>
    /// 观战视角通过引擎属性传递：内核端口签名被架构契约冻结，不能加参数。
    /// </summary>
    private static L12GameEngine SpectatorProjection(L12GameEngine game, int perspective)
    {
        game.SpectatorPerspective = perspective is 0 or 1 ? perspective : 0;
        return game;
    }

    public IReadOnlyList<OutgoingMessage> SpectateRoom(Guid sessionId, string? roomCode,
        int viewerPerspective = 0, string? targetAccountId = null)
        => SpectateRoomCore(sessionId, roomCode, null);

    private IReadOnlyList<OutgoingMessage> SpectateRoomCore(Guid sessionId, string? roomCode, WatchTicket? ticket, bool director = false)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
        if (session.RoomCode is not null) return Error(sessionId, "已经加入房间");
        var code = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(code, out var room)) return Error(sessionId, "房间不存在");
        if (room.Tutorial is not null) return Error(sessionId, "教学房间仅限本人进入");
        if (room.Game is null) return Error(sessionId, "对局尚未开始");
        // 用"被观战者账号"反解出该玩家在局内的索引：前端拿不到这个索引，
        // 只有服务端能从房间玩家表里查。查不到就保持默认 0，绝不因此拒绝观战。
        if (session.SpectatorTargetAccountId is { Length: > 0 } targetAccount)
        {
            // 房间的 Sessions 按座位顺序排列，用会话账号反解座位号即为该玩家在局内的索引。
            for (var seat = 0; seat < room.Sessions.Count && seat < 2; seat++)
            {
                if (_sessions.TryGetValue(room.Sessions[seat], out var playerSession)
                    && string.Equals(playerSession.AccountId, targetAccount, StringComparison.OrdinalIgnoreCase))
                {
                    session.SpectatorPerspective = seat;
                    break;
                }
            }
        }
        if (ticket is not null && !IsPublicGame(room)) return Error(sessionId, WatchUnavailable);
        var spectatingRule = room.Options.Spectating;
        if (spectatingRule == "disabled") return Error(sessionId, "该房间禁止观战");
        Guid[]? friendRoster = null;
        if (spectatingRule == "friends")
        {
            if (session.AccountId is null) return Error(sessionId, "请先登录账号");
            string?[] playerAccounts;
            room.Gate.Wait();
            try
            {
                friendRoster = room.Sessions.ToArray();
                playerAccounts = friendRoster.Select(id => _sessions.TryGetValue(id, out var player)
                    ? player.AccountId : null).ToArray();
                if (playerAccounts.Any(accountId => accountId is null))
                    return Error(sessionId, "房间成员已变化，请重新申请观战");
            }
            finally { room.Gate.Release(); }
            // A platform read must not hold the global membership/admission gate.
            if (_platform is null || !playerAccounts.Any(accountId => _platform.AreFriends(session.AccountId, accountId!)))
                return Error(sessionId, "该房间仅限参赛玩家的好友观战");
        }
        _sessionRecoveryGate.Wait();
        try
        {
            if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请重新申请观战");
            try
            {
            if (!_sessions.TryGetValue(sessionId, out var currentSession) || !ReferenceEquals(session, currentSession)
                || !session.Connected) return Error(sessionId, "连接已失效，请重新连接");
            if (session.RoomCode is not null) return Error(sessionId, "已经加入房间");
            var currentPolicy = CaptureOperationsPolicy();
            if (currentPolicy.IsNewGameEntryBlocked(DateTimeOffset.UtcNow))
                return MaintenanceBlocked(sessionId, currentPolicy);
            if (director && (ticket is null || room.IsSandbox || _platform?.CanDirectPublicGame(session.AccountId, room.Options.MatchModeId) != true))
                return Error(sessionId, "该对局不可导播");
            if (ticket is not null && !CanRedeemWatchTicket(session, room, ticket))
                return Error(sessionId, WatchUnavailable);
            if (room.Options.Spectating != spectatingRule) return Error(sessionId, "观战规则已变化，请重新申请观战");
            if (friendRoster is not null && !friendRoster.SequenceEqual(room.Sessions))
                return Error(sessionId, "房间成员已变化，请重新申请观战");
            if (room.TournamentId is not null && session.AccountId is not null)
            {
                lock (_matchmakingGate)
                    if (_matchmaking.Any(entry => entry.AccountId == session.AccountId
                                                  && IsQueueEntryValid(entry)))
                        return Error(sessionId, "请先取消匹配再进入赛事观战", "tournamentRoomRejected");
            }
            lock (room.Spectators)
            {
                if (room.Closed || room.Game is null || !_rooms.TryGetValue(code, out var currentRoom)
                    || !ReferenceEquals(room, currentRoom))
                    return Error(sessionId, "房间已经关闭");
                session.WatchTickets = [];
                room.Spectators.Add(sessionId);
                session.RoomCode = room.Code;
                session.PlayerIndex = null;
                session.IsSpectator = true;
                session.Director = director;
            }
            // 观战者/裁判中途加入要立刻纳入本桌频道受众（P4 切片③），否则要等下一次房间变更。
            RefreshOpponentChatScopeLocked(room);
            var roomState = RoomStateForViewer(room, session);
            var started = Stopwatch.GetTimestamp();
            var observerGame = SpectatorProjection(ProjectionGame(room), session.SpectatorPerspective);
            var snapshot = director ? WithBattleDuration(room, L12KernelProjection.ForDirectorBroadcast(observerGame))
                : L12KernelProjection.ForSpectator(observerGame);
            L12ExperienceMetrics.Elapsed(ExperienceMode.Spectator, ExperienceStage.Spectator, started);
            return [roomState, new OutgoingMessage(sessionId, new
            {
                type = "gameState",
                spectating = true,
                observerView = director ? "director" : "public",
                state = snapshot,
            }, IsGameState: true, ForceFullGameState: true) { Mode = ExperienceMode.Spectator }];
            }
            finally { room.Gate.Release(); }
        }
        finally { _sessionRecoveryGate.Release(); }
    }

    public IReadOnlyList<OutgoingMessage> JoinRoom(Guid sessionId, string? roomCode)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session)) return Error(sessionId, "会话不存在");
        if (session.RoomCode is not null) return Error(sessionId, "已经加入房间");
        var code = (roomCode ?? string.Empty).Trim().ToUpperInvariant();
        if (!_rooms.TryGetValue(code, out var room)) return Error(sessionId, "房间不存在");
        if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请稍后重试");
        try
        {
        if (room.Closed || !_rooms.TryGetValue(code, out var currentRoom) || !ReferenceEquals(room, currentRoom)
            || !_sessions.TryGetValue(sessionId, out var currentSession) || !ReferenceEquals(session, currentSession)
            || session.RoomCode is not null) return Error(sessionId, "房间状态已变化，请重新进入");
        if (room.Tutorial is not null) return Error(sessionId, "教学房间仅限本人进入");
        var currentPolicy = CaptureOperationsPolicy();
        if (TryOperationsEntryBlock(sessionId, currentPolicy, room.Options.MatchModeId, out var blocked,
                room.OperationsPolicy))
            return blocked;
        var joiningDeckIndex = TryDefaultPresetIndexes(room.OperationsPolicy, out _, out var defaultJoiningDeck)
            ? defaultJoiningDeck : -1;
        lock (room.Sessions)
        {
            if (room.Sessions.Count >= (room.Seating?.Capacity ?? 2)) return Error(sessionId, "房间已满");
            if (room.Seating is { } seating)
            {
                if (room.Game is not null || room.IsTraining) return Error(sessionId, "无法加入此房间");
                if (session.AccountId is not null && room.Sessions.Any(id => _sessions[id].AccountId == session.AccountId))
                    return Error(sessionId, "该账号已在房间内");
                if (seating.Join() < 0) return Error(sessionId, "房间已满");
                ResetDeckReady(room, room.Sessions.Count);
            }
            room.Sessions.Add(sessionId);
            session.RoomCode = room.Code;
            session.PlayerIndex = room.Sessions.Count - 1;
            session.SelectedDeckIndex = joiningDeckIndex;
            RecordRoomGameplayActivity(room);
        }
        return BroadcastRoom(room);
        }
        finally { room.Gate.Release(); }
    }

    /// <summary>
    /// 赛事玩家不输入房间码；服务端按已登录账号与权威配对直接放入固定席位。
    /// 房间首次进入时由赛事快照创建，牌库和规则不再接受客户端选择。
    /// </summary>
    public async Task<IReadOnlyList<OutgoingMessage>> EnterTournamentMatchAsync(Guid sessionId,
        string? tournamentId, string? matchId)
    {
        if (!TryDeploymentMixedGuard(out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!_sessions.TryGetValue(sessionId, out var session) || session.AccountId is null)
            return Error(sessionId, "请先登录账号");
        if (_platform is null) return Error(sessionId, "赛事房间编排服务不可用");
        L12TournamentRoomAssignment assignment;
        try
        {
            assignment = _platform.TournamentRoomAssignment(session.AccountId,
                tournamentId?.Trim() ?? string.Empty, matchId?.Trim() ?? string.Empty, spectate: false);
        }
        catch (Exception error) when (error is L12TournamentScopeException or L12TournamentVersionConflictException
                                      or KeyNotFoundException or ArgumentException)
        {
            return Error(sessionId, error.Message, "tournamentRoomRejected");
        }
        if (!L12DeckValidator.TryValidatePreset(_catalog, assignment.PlayerA.Deck, out var deckError,
                assignment.OperationsPolicy.CardRestrictions)
            || !L12DeckValidator.TryValidatePreset(_catalog, assignment.PlayerB.Deck, out deckError,
                assignment.OperationsPolicy.CardRestrictions))
            return Error(sessionId, $"赛事牌库快照无效：{deckError}", "tournamentRoomRejected");
        if (session.RoomCode is not null)
        {
            if (string.Equals(session.RoomCode, assignment.RoomCode, StringComparison.OrdinalIgnoreCase)
                && _rooms.TryGetValue(session.RoomCode, out var current))
            {
                await current.Gate.WaitAsync();
                try
                {
                    if (current.Game is null && DeploymentDrain is not null && deploymentGuard?.HasAdmission != true)
                        return DeploymentEntryRejected(sessionId);
                    if (await StartTournamentGameIfReadyLockedAsync(current))
                        return MaintenanceBlocked(sessionId, CaptureOperationsPolicy());
                    if (current.Game?.State.Phase == L12Phase.GameOver)
                        await CompleteTournamentRoomGameAsync(current);
                    return current.Game is null ? BroadcastRoom(current)
                        : BroadcastRoom(current).Concat(BroadcastGame(current, forceCritical: true)).ToArray();
                }
                finally { current.Gate.Release(); }
            }
            return Error(sessionId, "请先离开当前房间", "tournamentRoomRejected");
        }

        Room room;
        lock (_tournamentRoomGate)
        {
            if (!_rooms.TryGetValue(assignment.RoomCode, out room!))
            {
                if (DeploymentDrain is not null && deploymentGuard?.HasAdmission != true)
                    return DeploymentEntryRejected(sessionId);
                room = CreateTournamentRoom(assignment);
                if (!_rooms.TryAdd(room.Code, room)) room = _rooms[room.Code];
            }
            if (room.TournamentId != assignment.TournamentId
                || room.TournamentMatchId != assignment.MatchId
                || room.TournamentRulesHash != assignment.RulesHash)
                return Error(sessionId, "赛事房间绑定冲突", "tournamentRoomRejected");
        }

        await room.Gate.WaitAsync();
        try
        {
            var currentPolicy = CaptureOperationsPolicy();
            if (room.Game is null && currentPolicy.IsNewGameEntryBlocked(DateTimeOffset.UtcNow))
                return MaintenanceBlocked(sessionId, currentPolicy);
            if (room.Game is null && DeploymentDrain is not null && deploymentGuard?.HasAdmission != true)
                return DeploymentEntryRejected(sessionId);
            var playerIndex = assignment.PlayerA.AccountId == session.AccountId ? 0 : 1;
            var occupiedId = room.Sessions[playerIndex];
            if (_sessions.TryGetValue(occupiedId, out var occupied) && !occupied.IsVirtual
                && occupied.Connected && occupiedId != sessionId)
                return Error(sessionId, "该账号已在本桌连接", "tournamentRoomRejected");
            if (occupiedId != sessionId)
            {
                room.Sessions[playerIndex] = sessionId;
                if (occupied is not null) ClearRoomMembership(occupied);
                if (occupied?.IsVirtual == true) _sessions.TryRemove(occupiedId, out _);
            }
            var player = playerIndex == 0 ? assignment.PlayerA : assignment.PlayerB;
            session.RoomCode = room.Code;
            session.PlayerIndex = playerIndex;
            session.IsSpectator = false;
            session.CustomDeck = player.Deck;
            room.Ready[playerIndex] = true;
            if (await StartTournamentGameIfReadyLockedAsync(room))
                return MaintenanceBlocked(sessionId, CaptureOperationsPolicy());
            return room.Game is null ? BroadcastRoom(room)
                : BroadcastRoom(room).Concat(BroadcastGame(room, forceCritical: true)).ToArray();
        }
        finally { room.Gate.Release(); }
    }

    public IReadOnlyList<OutgoingMessage> SpectateTournamentMatch(Guid sessionId, string? tournamentId,
        string? matchId, bool director = false)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        _sessionRecoveryGate.Wait();
        try
        {
            if (!_sessions.TryGetValue(sessionId, out var session) || session.AccountId is null)
                return Error(sessionId, "请先登录账号");
            if (session.RoomCode is not null) return Error(sessionId, "请先离开当前房间");
            lock (_matchmakingGate)
                if (_matchmaking.Any(entry => entry.AccountId == session.AccountId
                                              && IsQueueEntryValid(entry)))
                    return Error(sessionId, "请先取消匹配再进入赛事观战", "tournamentRoomRejected");
            if (_platform is null) return Error(sessionId, "赛事房间编排服务不可用");
            L12TournamentRoomAccess access;
            try
            {
                access = _platform.TournamentRoomAccess(session.AccountId,
                    tournamentId?.Trim() ?? string.Empty, matchId?.Trim() ?? string.Empty, spectate: true);
            }
            catch (Exception error) when (error is L12TournamentScopeException
                                          or L12TournamentVersionConflictException
                                          or KeyNotFoundException or ArgumentException)
            {
                return Error(sessionId, error.Message, "tournamentRoomRejected");
            }
            if (director && !access.CanDirect)
                return Error(sessionId, "本桌不可导播，请核对赛事资质、公开范围和参赛身份", "tournamentRoomRejected");
            if (!_rooms.TryGetValue(access.RoomCode, out var room) || room.Game is null)
                return Error(sessionId, "本桌对局尚未开始", "tournamentRoomRejected");
            if (room.TournamentId != access.TournamentId || room.TournamentMatchId != access.MatchId)
                return Error(sessionId, "赛事房间绑定冲突", "tournamentRoomRejected");
            lock (room.Spectators)
            {
                if (!room.Spectators.Contains(sessionId)) room.Spectators.Add(sessionId);
                session.RoomCode = room.Code;
                session.PlayerIndex = null;
                session.IsSpectator = true;
                session.Director = director;
            }
            // 赛事裁判加入本桌观战即刻纳入本桌频道（P4 切片③）。
            RefreshOpponentChatScopeLocked(room);
            return [RoomStateForViewer(room, session), new OutgoingMessage(sessionId, new
            {
                type = "gameState", spectating = true, gmEnabled = false,
                refereeControlsEnabled = !director && access.CanRefereeView && !access.CanPlay,
                rankedClock = RankedClockView(room),
                directorTable = director ? _platform.DirectorTable(room.Code) : null,
                observerView = director ? "director" : access.CanRefereeView ? "referee" : "public",
                tournamentId = room.TournamentId, tournamentCode = room.TournamentCode,
                tournamentMatchId = room.TournamentMatchId,
                state = director ? WithBattleDuration(room, L12KernelProjection.ForDirectorBroadcast(
                        SpectatorProjection(ProjectionGame(room), session.SpectatorPerspective)))
                    : access.CanRefereeView
                    ? L12KernelProjection.ForReferee(
                        SpectatorProjection(ProjectionGame(room), session.SpectatorPerspective))
                    : L12KernelProjection.ForSpectator(
                        SpectatorProjection(room.Game, session.SpectatorPerspective)),
            }, IsGameState: true, ForceFullGameState: true)];
        }
        finally { _sessionRecoveryGate.Release(); }
    }

    // A reconnect must never fail because the tournament table behind this room already ended.
    // The access check is the authority; when it refuses, the room is no longer this account's to
    // re-enter, so recovery continues into the lobby instead of failing the whole handshake
    // (2026-11-24: a finished table used to surface as a bare "commandFailed" on hello).
    private bool CanRecoverTournamentRoom(Room room, string accountId, bool spectator, bool director = false)
    {
        if (room.TournamentId is null || room.TournamentMatchId is null || _platform is null)
            return !director || (room.TournamentId is null && !room.IsSandbox && IsPublicGame(room)
                && _platform?.CanDirectPublicGame(accountId, room.Options.MatchModeId) == true);
        try
        {
            var access = _platform.TournamentRoomAccess(accountId, room.TournamentId,
                room.TournamentMatchId, spectator);
            if (!spectator || (director ? access.CanDirect && access.RoomCode == room.Code : access.CanSpectate)) return true;
            RecordConnectionClaimRejection(accountId, "tournament-spectate-no-longer-permitted");
            return false;
        }
        catch (Exception error) when (error is L12TournamentScopeException
                                      or L12TournamentVersionConflictException
                                      or KeyNotFoundException or ArgumentException)
        {
            RecordConnectionClaimRejection(accountId, "tournament-room-no-longer-enterable");
            return false;
        }
    }

    private Room CreateTournamentRoom(L12TournamentRoomAssignment assignment)
    {
        var room = new Room
        {
            Code = assignment.RoomCode,
            TournamentId = assignment.TournamentId,
            TournamentCode = assignment.TournamentCode,
            TournamentMatchId = assignment.MatchId,
            TournamentRulesHash = assignment.RulesHash,
            TournamentTimeControl = assignment.TimeControl,
            TournamentClockPaused = assignment.Paused,
            TournamentClockPauseReason = assignment.PauseReason,
            OperationsPolicy = assignment.OperationsPolicy,
            Options = new L12RoomOptions
            {
                MatchModeId = "tournament",
                Spectating = "disabled",
                HandVisibility = "request",
                DisasterMode = assignment.DisasterMode,
                UseCardRestrictions = true,
            },
        };
        foreach (var item in new[] { assignment.PlayerA, assignment.PlayerB }.Select((player, index) => (player, index)))
        {
            var virtualId = Guid.NewGuid();
            _sessions[virtualId] = new Session
            {
                Id = virtualId,
                AccountId = item.player.AccountId,
                Name = item.player.Username,
                RoomCode = room.Code,
                PlayerIndex = item.index,
                CustomDeck = item.player.Deck,
                IsVirtual = true,
                Connected = false,
            };
            room.Sessions.Add(virtualId);
            room.Ready[item.index] = true;
        }
        return room;
    }

    private async Task<bool> StartTournamentGameIfReadyLockedAsync(Room room)
    {
        await ResolveUnconfirmedStartLockedAsync(room);
        if (room.Game is not null || room.TournamentId is null
            || !room.Sessions.All(id => _sessions.TryGetValue(id, out var member)
                && !member.IsVirtual && member.Connected)) return false;
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (CaptureOperationsPolicy().IsNewGameEntryBlocked(DateTimeOffset.UtcNow)) return true;
        var members = room.Sessions.Select(id => _sessions[id]).ToArray();
        var responsePreferences = await ResolveResponsePreferencesAsync(members);
        room.ResponsePreferenceSyncPending[0] = responsePreferences[0].SyncPending;
        room.ResponsePreferenceSyncPending[1] = responsePreferences[1].SyncPending;
        var game = new L12GameEngine(_catalog, Guid.NewGuid().ToString("N"), room.Code,
            Random.Shared.Next(), members.Select(member => member.Name).ToArray(),
            members.Select(SelectedDeck).ToArray(), disasterMode: room.Options.DisasterMode,
            operationsPolicy: room.OperationsPolicy,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
            effectPresentationSnapshot: CaptureEffectPresentationSnapshot(), alternateArtUrls: ResolveAlternateArtUrls(members),
            utcNow: _utcNow, responseModes: responsePreferences.Select(item => item.Mode).ToArray());
        await CommitRoomStartLockedAsync(room, game, members, members.Select(SelectedDeck).ToArray());
        return false;
    }

    public IReadOnlyList<OutgoingMessage> SelectDeck(Guid sessionId, int deckIndex)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error)) return Error(sessionId, error);
        if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请稍后重试");
        try
        {
        if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room))
            return Error(sessionId, "房间状态已变化，请重新进入");
        if (room.TournamentId is not null) return Error(sessionId, "赛事房间已锁定报名牌库", "deckRejected");
        if (room.Game is not null) return Error(sessionId, "对局已经开始");
        if (deckIndex < 0 || deckIndex >= _catalog.PresetDecks.Count) return Error(sessionId, "无效的预组");
        if (!IsPresetAllowed(room.OperationsPolicy, deckIndex, out error))
            return Error(sessionId, error, "deckRejected");
        var previousPresetDeck = TrySelectedDeck(session);
        var gameplayChanged = previousPresetDeck is null || !SameGameplayDeck(previousPresetDeck, _catalog.DeckAt(deckIndex))
                              || room.Ready[session.PlayerIndex!.Value];
        session.SelectedDeckIndex = deckIndex;
        session.CustomDeck = null;
        ResetDeckReady(room, session.PlayerIndex!.Value);
        if (gameplayChanged) RecordRoomGameplayActivity(room);
        return BroadcastRoom(room);
        }
        finally { room.Gate.Release(); }
    }

    public IReadOnlyList<OutgoingMessage> SelectCustomDeck(Guid sessionId, L12CustomDeckSubmission submission)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error)) return Error(sessionId, error);
        if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请稍后重试");
        try
        {
        if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room))
            return Error(sessionId, "房间状态已变化，请重新进入");
        if (room.TournamentId is not null) return Error(sessionId, "赛事房间已锁定报名牌库", "deckRejected");
        if (room.Game is not null) return Error(sessionId, "对局已经开始");
        if (!L12DeckValidator.TryValidate(_catalog, submission, out var deck, out error,
                room.OperationsPolicy.CardRestrictions, UsesCity(room, session.PlayerIndex!.Value)))
            return Error(sessionId, error, "deckRejected");
        // 没有合规预组时成员可能还没选牌组；"上一副牌"缺失就等于算作发生变化，不能抛异常。
        var previousDeck = TrySelectedDeck(session);
        var gameplayChanged = previousDeck is null || !SameGameplayDeck(previousDeck, deck)
                              || room.Ready[session.PlayerIndex!.Value];
        session.CustomDeck = deck;
        ResetDeckReady(room, session.PlayerIndex!.Value);
        if (gameplayChanged) RecordRoomGameplayActivity(room);
        return BroadcastRoom(room);
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> SetReadyAsync(Guid sessionId, bool ready)
    {
        if (!TryDeploymentGuard(admission: ready, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error)) return Error(sessionId, error);
        if (room.TournamentId is not null)
            return Error(sessionId, "赛事房间由轮次签到与进入身份自动准备");
        await room.Gate.WaitAsync();
        try
        {
            if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room))
                return Error(sessionId, "房间状态已变化，请重新进入");
            await ResolveUnconfirmedStartLockedAsync(room);
            if (room.Game?.State.Phase == L12Phase.GameOver)
            {
                return Error(sessionId, "请先离开结算页面返回大厅，再开启新对局");
            }
            else if (room.Game is not null) return Error(sessionId, "对局已经开始");
            if (room.Seating is not null)
            {
                if (ready && TryOperationsEntryBlock(sessionId, CaptureOperationsPolicy(),
                        room.Options.MatchModeId, out var denied, room.OperationsPolicy)) return denied;
                var changes = VariantReady(room, session, ready);
                if (!ready || !room.Ready.All(value => value)) return changes;
                return await StartVariantRoomLockedAsync(room, sessionId);
            }
            if (ready)
            {
                var currentPolicy = CaptureOperationsPolicy();
                if (TryOperationsEntryBlock(sessionId, currentPolicy, room.Options.MatchModeId, out var blocked,
                        room.OperationsPolicy))
                    return blocked;
                foreach (var memberId in room.Sessions)
                {
                    var member = _sessions[memberId];
                    var memberDeck = TrySelectedDeck(member);
                    if (memberDeck is null)
                        return Error(sessionId, $"{member.Name} 还没有选择牌组，请先选择一副符合房间规则的牌组",
                            "deckRejected");
                    if (!L12DeckValidator.TryValidatePreset(_catalog, memberDeck, out var deckError,
                            room.OperationsPolicy.CardRestrictions))
                        return Error(sessionId, $"{member.Name} 的牌库不符合该房间固定规则：{deckError}",
                            "deckRejected");
                }
            }
            var gameplayChanged = room.Ready[session.PlayerIndex!.Value] != ready;
            room.Ready[session.PlayerIndex!.Value] = ready;
            if (room.Sessions.Count == 2 && room.Ready.All(value => value))
            {
                var playerNames = room.Sessions.Select(id => _sessions[id].Name).ToArray();
                // 建局前必须有牌组；准备阶段已经校验，这里再兜一层，避免未选牌组的房间抛异常。
                var missingDeck = room.Sessions.Select(id => _sessions[id]).FirstOrDefault(member => TrySelectedDeck(member) is null);
                if (missingDeck is not null)
                    return Error(sessionId, $"{missingDeck.Name} 还没有选择牌组，无法开始对局", "deckRejected");
                var selectedDecks = room.Sessions.Select(id => SelectedDeck(_sessions[id])).ToArray();
                var startedMembers = room.Sessions.Select(id => _sessions[id]).ToArray();
                var responsePreferences = await ResolveResponsePreferencesAsync(startedMembers);
                room.ResponsePreferenceSyncPending[0] = responsePreferences[0].SyncPending;
                room.ResponsePreferenceSyncPending[1] = responsePreferences[1].SyncPending;
                var game = new L12GameEngine(
                    _catalog, Guid.NewGuid().ToString("N"), room.Code, Random.Shared.Next(),
                    playerNames, selectedDecks,
                    disasterMode: room.Options.DisasterMode, operationsPolicy: room.OperationsPolicy,
                    stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
                    effectPresentationSnapshot: CaptureEffectPresentationSnapshot(),
                    alternateArtUrls: ResolveAlternateArtUrls(room.Sessions.Select(id => _sessions[id])),
                    utcNow: _utcNow, responseModes: responsePreferences.Select(item => item.Mode).ToArray());
                try
                {
                    await CommitRoomStartLockedAsync(room, game, startedMembers, selectedDecks);
                }
                catch (L12RankedSeasonChangedException seasonError)
                {
                    return Error(sessionId, seasonError.Message, "roomSeasonExpired");
                }
            }
            if (gameplayChanged) RecordRoomGameplayActivity(room);
            return room.Game is null ? BroadcastRoom(room) : BroadcastGame(room, forceCritical: true);
        }
        finally { room.Gate.Release(); }
    }

    public Task<IReadOnlyList<OutgoingMessage>> HandleActionAsync(Guid sessionId,
        JsonElement commandElement, string? requestId = null)
        => HandleActionAsync(sessionId, commandElement, requestId, null);

    internal async Task<IReadOnlyList<OutgoingMessage>> HandleActionAsync(Guid sessionId,
        JsonElement commandElement, string? requestId,
        L12SyntheticTransportSample? transportDiagnostic, long? expectedBotRevision=null)
    {
        requestId = NormalizeActionRequestId(requestId);
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId, requestId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error, requestId: requestId);
        transportDiagnostic?.GateWaitStarted(Stopwatch.GetTimestamp());
        var gateStart = Stopwatch.GetTimestamp();
        await room.Gate.WaitAsync();
        L12ExperienceMetrics.Elapsed(ModeOf(room), ExperienceStage.Gate, gateStart);
        transportDiagnostic?.GateAcquired(Stopwatch.GetTimestamp());
        using var recorderObservation = L12SyntheticRecorderObservation.Begin(
            transportDiagnostic?.RecorderObserver);
        try
        {
            // Ordinary matches may finish an already admitted packet after a disconnect so
            // their existing deadline/rejected-command journal boundary remains authoritative.
            // A replaced session still fails every exact owner/seat/room check below.
            if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room,
                    requireConnected: room.IsTraining))
                return Error(sessionId, "房间成员身份已变化，请重新连接", requestId: requestId);
            if (room.Game is null) return Error(sessionId, "对局尚未开始", requestId: requestId);
            if (L12RankedBots.IsBot(session.AccountId) && (!session.IsVirtual || room.Game.State.Revision!=expectedBotRevision))
                return [];
            // Numeric test-only observation binds the two authority-owned player transports,
            // never an arbitrary first non-requester (which might be a spectator).
            transportDiagnostic?.BindRecipients(room.Sessions);
            if (room.IsSandbox && !CanControlSandbox(room, session))
                return Error(sessionId, "沙盒权限已失效", "sandboxForbidden", requestId);
            if (room.Tutorial is { Frozen: true })
                return Error(sessionId, "本关记录未能完成，请退出后重开本关", "tutorialRestartRequired", requestId);
            if (room.TournamentId is not null && room.TournamentMatchId is not null
                && session.AccountId is not null)
            {
                try
                {
                    _ = _platform?.TournamentRoomAccess(session.AccountId, room.TournamentId,
                        room.TournamentMatchId, spectate: false);
                }
                catch (Exception eligibilityError) when (eligibilityError is L12TournamentScopeException
                                                         or L12TournamentVersionConflictException
                                                         or KeyNotFoundException)
                {
                    return Error(sessionId, eligibilityError.Message, "tournamentRoomRejected", requestId);
                }
            }
            if (room.RankedClock is { Paused: true } pausedClock)
                return Error(sessionId, pausedClock.PauseReason ?? "裁判已暂停本桌对局",
                    "tournamentMatchPaused", requestId);
            var actorIndex = session.PlayerIndex!.Value;
            if (room.TryGetProcessedActionRequest(actorIndex, requestId, out var duplicate))
            {
                return duplicate.Accepted
                    ? BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                        requestId: requestId, allowCriticalDelta: true)
                    : Error(sessionId, duplicate.Error ?? "操作被拒绝", "actionRejected", requestId);
            }
            var clockConcluded = await ApplyRankedClockConclusionLockedAsync(room, _utcNow());
            var responseExpired = await ExpireResponseWindowLockedAsync(room, _utcNow());
            if (room.RankedClock is { SetupBroadcastPending: true } setupClock)
            {
                setupClock.SetupBroadcastPending = false;
                return BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                    requestId: requestId);
            }
            if (clockConcluded || responseExpired)
                return BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                    requestId: requestId,
                    allowCriticalDelta: responseExpired && !clockConcluded);
            if (room.Game.State.Phase == L12Phase.GameOver)
            {
                var reportError = await CompleteTournamentRoomGameAsync(room);
                var completed = BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                    requestId: requestId).ToList();
                if (reportError is not null)
                    completed.AddRange(Error(sessionId, reportError, "tournamentResultPending", requestId));
                return completed;
            }
            L12Command? command;
            try
            {
                command = commandElement.Deserialize<L12Command>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException) { return Error(sessionId, "操作格式错误", requestId: requestId); }
            if (command is null || string.IsNullOrWhiteSpace(command.Type))
                return Error(sessionId, "缺少操作类型", requestId: requestId);
            if (TutorialCommandError(room, command) is { } tutorialError)
                return Error(sessionId, tutorialError, "actionRejected", requestId);
            var team = TeamOf(room, actorIndex);
            if (team is not null)
            {
                if (command.Type == "surrender")
                    return Error(sessionId, "请先向队友发起投降提议", "actionRejected", requestId);
                if (!session.Connected || (!team.Allows(actorIndex, _utcNow())
                    && !(command.Type == "resolvePrompt" && room.Game.State.Variant?.PendingChoice?.Prompt is { } forced
                        && forced.PlayerIndex == actorIndex && forced.PromptId == command.PromptId)
                    && !room.Game.State.PendingPrompts.Any(p => p.PlayerIndex == actorIndex && p.Continuation != "stack-response"
                        && p.PromptId == command.PromptId && command.Type == "resolvePrompt")))
                    return Error(sessionId, "队友正在行动", "actionRejected", requestId);
            }
            var soloStep = room.Tutorial?.Solo is null ? null : CaptureSoloStep(room, command);
            var meaningful = IsMeaningfulRankedCommand(room.Game, command);
            var revisionBefore = room.Game.State.Revision;
            var activityBefore = CaptureGameplayCommandActivity(room.Game);
            var engineStartedAt = L12PerformanceMetrics.Start();
            var result = room.Game.Handle(session.PlayerIndex!.Value, command);
            L12PerformanceMetrics.Duration("action.engine", engineStartedAt);
            room.CommandSequence++;
            var timed = room.RankedClock is not null;
            var ranked = string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase);
            try
            {
                if (timed)
                {
                    if (result.Accepted && meaningful) room.MeaningfulCommandCount++;
                    if (result.Accepted)
                        RefreshRankedClockActorsLocked(room, _utcNow(), session.PlayerIndex.Value);
                    var settlement = ranked && room.Game.State.Phase == L12Phase.GameOver
                        ? BuildRankedSettlementEnvelope(room, _utcNow()) : null;
                    await _recorder.AppendRankedAsync(room.Game, room.CommandSequence,
                        session.PlayerIndex.Value, commandElement.GetRawText(), result,
                        CaptureRankedRuntime(room, _utcNow()), settlement, requestId,
                        !result.Accepted && room.Game.State.Revision != revisionBefore);
                    if (settlement is not null) room.CompletionRecorded = true;
                }
                else
                {
                    await _recorder.AppendAsync(room.Game, room.CommandSequence, session.PlayerIndex.Value,
                        commandElement.GetRawText(), result, requestId,
                        !result.Accepted && room.Game.State.Revision != revisionBefore);
                }
            }
            catch (Exception)
            {
                var restored = timed
                    ? await ReloadRankedRoomFromRecorderAsync(room)
                    : room.Tutorial is not null ? await TryRestoreTutorialJournalAsync(room)
                        : await ReloadJournalRoomFromRecorderAsync(room);
                if (!restored) room.Closed = true;
                return Error(sessionId, restored
                        ? "操作未完成持久化，已恢复到最后确认状态，请重试"
                        : "对局持久化不可用，房间已安全冻结",
                    "actionRejected", requestId);
            }
            if (!result.Accepted)
            {
                room.RememberProcessedActionRequest(actorIndex, requestId, false, result.Error,
                    room.Game.State.Revision);
                var rejected = Error(sessionId, result.Error ?? "操作被拒绝", "actionRejected",
                    requestId).ToList();
                // 陈旧提交可能同时触发服务端安全清理孤儿事务；拒绝原命令，但仍须把
                // 新的权威快照广播给双方，避免客户端继续展示已经清理的 Prompt。
                if (room.Game.State.Revision != revisionBefore)
                    rejected.AddRange(BroadcastGame(room, forceCritical: true,
                        requestSessionId: sessionId, requestId: requestId));
                return rejected;
            }
            room.RememberProcessedActionRequest(actorIndex, requestId, true, null,
                room.Game.State.Revision);
            if (CaptureGameplayCommandActivity(room.Game) != activityBefore) RecordRoomGameplayActivity(room);
            if (!timed)
            {
                if (meaningful) room.MeaningfulCommandCount++;
                RefreshRankedClockActorsLocked(room, _utcNow(), session.PlayerIndex.Value);
            }
            if (room.Tutorial is not null && !await AdvanceTutorialAsync(room))
                return (room.Closed ? Array.Empty<OutgoingMessage>()
                    : BroadcastGame(room, forceCritical: true, requestSessionId: sessionId, requestId: requestId))
                    .Concat(Error(sessionId, "本关记录未能完成，请退出后重开本关",
                        "tutorialRestartRequired", requestId)).ToArray();
            if (soloStep is not null)
                await ConfirmSoloStepAsync(room, soloStep);
            if (room.Game.State.Phase != L12Phase.GameOver)
            {
                var frames = BroadcastGame(room, requestSessionId: sessionId, requestId: requestId);
                if (room.Teams is null) return frames;
                foreach (var coordination in room.Teams.Values)
                    if (coordination.Owner is { } owner && (owner == actorIndex || !room.Game.MayClaimAction(owner)))
                        coordination.Release();
                return frames.Concat(TeamUpdates(room)).ToArray();
            }
            room.Teams = null;
            var errorMessage = await CompleteTournamentRoomGameAsync(room);
            var messages = BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                requestId: requestId).ToList();
            if (errorMessage is not null)
                messages.AddRange(Error(sessionId, errorMessage, "tournamentResultPending", requestId));
            return messages;
        }
        finally
        {
            room.Gate.Release();
            transportDiagnostic?.GateReleased(Stopwatch.GetTimestamp());
        }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> HandleGmActionAsync(Guid sessionId,
        JsonElement commandElement, string? requestId = null)
    {
        requestId = NormalizeActionRequestId(requestId);
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId, requestId);
        using var deployment = deploymentGuard;
        if (requestId is not null && commandElement.ValueKind == JsonValueKind.Object
            && commandElement.TryGetProperty("refereeMatchId", out var recordedMatch)
            && recordedMatch.ValueKind == JsonValueKind.String
            && recordedMatch.GetString() is { Length: > 0 and <= 64 } recordedMatchId
            && recordedMatchId.All(value => char.IsAsciiLetterOrDigit(value) || value == '-')
            && _sessions.TryGetValue(sessionId, out var receiptViewer)
            && receiptViewer.Connected && receiptViewer.AccountId is { } receiptAccount)
        {
            var revision = await _recorder.ReadAcceptedRefereeReceiptAsync(recordedMatchId, receiptAccount, requestId);
            if (revision is not null)
                return [new OutgoingMessage(sessionId, new { type = "refereeActionReceipt", requestId,
                    accepted = true, revision = revision.Value })];
        }
        if (_sessions.TryGetValue(sessionId, out var observer) && observer.IsSpectator)
            return await HandleRefereeGmActionAsync(sessionId, commandElement, requestId);
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error, requestId: requestId);
        if (!CanControlSandbox(room, session))
            return Error(sessionId, "GM 指令只允许由单人测试沙盒的创建者执行", "actionRejected", requestId);
        var gateStart = Stopwatch.GetTimestamp();
        await room.Gate.WaitAsync();
        L12ExperienceMetrics.Elapsed(ExperienceMode.Sandbox, ExperienceStage.Gate, gateStart);
        try
        {
            if (!CanControlSandbox(room, session))
                return Error(sessionId, "沙盒权限已失效", "sandboxForbidden", requestId);
            if (room.Game is null) return Error(sessionId, "沙盒对局尚未开始", requestId: requestId);
            if (room.TryGetProcessedActionRequest(-1, requestId, out var duplicate))
                return duplicate.Accepted
                    ? BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                        requestId: requestId, allowCriticalDelta: true)
                    : Error(sessionId, duplicate.Error ?? "GM 操作被拒绝", "actionRejected", requestId);
            L12GmCommand? command;
            try
            {
                command = commandElement.Deserialize<L12GmCommand>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (command is not null) command = command with
                {
                    RefereeName = null, RefereeReason = null, RefereeAccountId = null,
                };
            }
            catch (JsonException) { return Error(sessionId, "GM 操作格式错误", "actionRejected", requestId); }
            if (command is null || string.IsNullOrWhiteSpace(command.Type))
                return Error(sessionId, "缺少 GM 操作类型", "actionRejected", requestId);
            var revisionBefore = room.Game.State.Revision;
            var activityBefore = CaptureGmGameplayActivity(room.Game, command);
            var result = room.Game.HandleGm(command);
            room.CommandSequence++;
            try
            {
                await _recorder.AppendAsync(room.Game, room.CommandSequence, -1,
                    JsonSerializer.Serialize(command, GmRecordedCommandJson), result, requestId,
                    !result.Accepted && room.Game.State.Revision != revisionBefore);
            }
            catch (Exception persistenceError)
            {
                var restored = await ReloadJournalRoomFromRecorderAsync(room);
                if (!restored) room.Closed = true;
                L12Log.Error("roommanager", $"Sandbox GM recording ({room.Code}): {persistenceError.Message}");
                return Error(sessionId, restored
                    ? "沙盒命令未能持久化，已恢复到最后确认状态，请重试"
                    : "沙盒命令未能持久化，房间已安全冻结", "actionRejected", requestId);
            }
            room.RememberProcessedActionRequest(-1, requestId, result.Accepted, result.Error,
                room.Game.State.Revision);
            if (!result.Accepted)
            {
                var rejected = Error(sessionId, result.Error ?? "GM 操作被拒绝", "actionRejected",
                    requestId).ToList();
                if (room.Game.State.Revision != revisionBefore)
                    rejected.AddRange(BroadcastGame(room, forceCritical: true,
                        requestSessionId: sessionId, requestId: requestId));
                return rejected;
            }
            if (CaptureGmGameplayActivity(room.Game, command) != activityBefore) RecordRoomGameplayActivity(room);
            var messages = BroadcastGame(room, requestSessionId: sessionId, requestId: requestId).ToList();
            if (room.Game.State.Phase == L12Phase.GameOver)
            {
                var completionError = await CompleteTournamentRoomGameAsync(room);
                if (completionError is not null)
                    messages.AddRange(Error(sessionId, completionError, "sandboxRecordingPending", requestId));
            }
            return messages;
        }
        finally { room.Gate.Release(); }
    }

    /// <summary>
    /// 单人测试沙盒的规则内操作通道。沙盒创建者可以明确指定由哪一方执行普通
    /// L12Command；正式房间、观战者和虚拟对手均不能使用，避免把 GM 权限混入
    /// 普通 gameAction 或复制一套结算规则。
    /// </summary>
    public async Task<IReadOnlyList<OutgoingMessage>> HandleSandboxActionAsync(
        Guid sessionId, int actingPlayerIndex, JsonElement commandElement, string? requestId = null)
    {
        requestId = NormalizeActionRequestId(requestId);
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId, requestId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error, requestId: requestId);
        if (!CanControlSandbox(room, session))
            return Error(sessionId, "沙盒代行操作只允许由单人测试沙盒的创建者执行", "actionRejected", requestId);
        if ((uint)actingPlayerIndex >= (uint)(room.Seating?.Count ?? 2))
            return Error(sessionId, "沙盒代行玩家无效", "actionRejected", requestId);

        var gateStart = Stopwatch.GetTimestamp();
        await room.Gate.WaitAsync();
        L12ExperienceMetrics.Elapsed(ExperienceMode.Sandbox, ExperienceStage.Gate, gateStart);
        try
        {
            if (!CanControlSandbox(room, session))
                return Error(sessionId, "沙盒权限已失效", "sandboxForbidden", requestId);
            if (room.Game is null) return Error(sessionId, "沙盒对局尚未开始", requestId: requestId);
            if (room.TryGetProcessedActionRequest(actingPlayerIndex, requestId, out var duplicate))
                return duplicate.Accepted
                    ? BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                        requestId: requestId, allowCriticalDelta: true)
                    : Error(sessionId, duplicate.Error ?? "沙盒操作被拒绝", "actionRejected", requestId);
            L12Command? command;
            try
            {
                command = commandElement.Deserialize<L12Command>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException) { return Error(sessionId, "沙盒操作格式错误", "actionRejected", requestId); }
            if (command is null || string.IsNullOrWhiteSpace(command.Type))
                return Error(sessionId, "缺少沙盒操作类型", "actionRejected", requestId);

            var revisionBefore = room.Game.State.Revision;
            var activityBefore = CaptureGameplayCommandActivity(room.Game);
            var result = room.Game.Handle(actingPlayerIndex, command);
            room.CommandSequence++;
            try
            {
                await _recorder.AppendAsync(room.Game, room.CommandSequence, actingPlayerIndex,
                    commandElement.GetRawText(), result, requestId,
                    !result.Accepted && room.Game.State.Revision != revisionBefore);
            }
            catch (Exception persistenceError)
            {
                var restored = await ReloadJournalRoomFromRecorderAsync(room);
                if (!restored) room.Closed = true;
                L12Log.Error("roommanager", $"Sandbox action recording ({room.Code}): {persistenceError.Message}");
                return Error(sessionId, restored
                    ? "沙盒命令未能持久化，已恢复到最后确认状态，请重试"
                    : "沙盒命令未能持久化，房间已安全冻结", "actionRejected", requestId);
            }
            room.RememberProcessedActionRequest(actingPlayerIndex, requestId, result.Accepted,
                result.Error, room.Game.State.Revision);
            if (!result.Accepted)
            {
                var rejected = Error(sessionId, result.Error ?? "沙盒操作被拒绝", "actionRejected",
                    requestId).ToList();
                if (room.Game.State.Revision != revisionBefore)
                    rejected.AddRange(BroadcastGame(room, forceCritical: true,
                        requestSessionId: sessionId, requestId: requestId));
                return rejected;
            }
            if (CaptureGameplayCommandActivity(room.Game) != activityBefore) RecordRoomGameplayActivity(room);
            if (room.Game.State.Phase != L12Phase.GameOver)
                return BroadcastGame(room, requestSessionId: sessionId, requestId: requestId);
            var errorMessage = await CompleteTournamentRoomGameAsync(room);
            var messages = BroadcastGame(room, forceCritical: true, requestSessionId: sessionId,
                requestId: requestId).ToList();
            if (errorMessage is not null)
                messages.AddRange(Error(sessionId, errorMessage, "sandboxRecordingPending", requestId));
            return messages;
        }
        finally { room.Gate.Release(); }
    }

    public IReadOnlyList<OutgoingMessage> Disconnect(Guid sessionId)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return [];
        using var deployment = deploymentGuard;
        while (true)
        {
            if (!_sessions.TryGetValue(sessionId, out var session)) return [];
            if (session.RoomCode is not { } code || !_rooms.TryGetValue(code, out var room))
            {
                // Only the memory-only no-room transition shares the global admission gate.
                _sessionRecoveryGate.Wait();
                try
                {
                    if (!_sessions.TryGetValue(sessionId, out session)) return [];
                    if (session.RoomCode is { } currentCode && _rooms.ContainsKey(currentCode)) continue;
                    lock (_matchmakingGate) _matchmaking.RemoveAll(entry => entry.SessionId == sessionId);
                    session.Connected = false;
                    session.DisconnectedAt ??= _utcNow();
                    return [];
                }
                finally { _sessionRecoveryGate.Release(); }
            }
            room.Gate.Wait();
            try
            {
                if (!_sessions.TryGetValue(sessionId, out var currentSession)) return [];
                if (!ReferenceEquals(session, currentSession) || session.RoomCode != room.Code
                    || !_rooms.TryGetValue(room.Code, out var currentRoom) || !ReferenceEquals(room, currentRoom)) continue;
                lock (_matchmakingGate) _matchmaking.RemoveAll(entry => entry.SessionId == sessionId);
                if (!session.Connected) return [];
                var now = _utcNow();
                SettleRankedClockLocked(room, now);
                session.Connected = false;
                session.DisconnectedAt ??= now;
                if (session.PlayerIndex is { } member)
                {
                    TeamOf(room, member)?.Disconnect(member);
                    if (room.Seating is not null && room.Game is null) room.Ready[member] = false;
                }
                RefreshRankedClockActorsLocked(room, now);
                if (room.RankedClock is not null && room.Game is not null
                    && room.Game.State.Phase != L12Phase.GameOver)
                {
                    try
                    {
                        _recorder.PersistRankedRuntimeBatchAsync([CaptureRankedRuntime(room, now)])
                            .GetAwaiter().GetResult();
                    }
                    catch (Exception persistenceError)
                    {
                        // The transport is already gone; retain fail-closed room persistence semantics.
                        room.Closed = true;
                        WithdrawOpponentChatScopeLocked(room);
                        L12Log.Error("roommanager", $"Ranked disconnect persistence ({room.Code}): {persistenceError.Message}");
                        return Error(sessionId, "排位断线状态无法持久化，房间已安全冻结");
                    }
                }
                return BroadcastRoom(room).Concat(room.Game is null ? [] : BroadcastGame(room))
                    .Concat(TeamUpdates(room)).ToArray();
            }
            finally { room.Gate.Release(); }
        }
    }

    public IReadOnlyList<OutgoingMessage> LeaveRoom(Guid sessionId)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        while (true)
        {
            if (!_sessions.TryGetValue(sessionId, out var member) || member.RoomCode is not { } code
                || !_rooms.TryGetValue(code, out var room))
            {
                _sessionRecoveryGate.Wait();
                try
                {
                    if (_sessions.TryGetValue(sessionId, out var current) && current.RoomCode is { } currentCode
                        && _rooms.ContainsKey(currentCode)) continue;
                    return LeaveRoomLocked(sessionId);
                }
                finally { _sessionRecoveryGate.Release(); }
            }
            room.Gate.Wait();
            try
            {
                if (!_sessions.TryGetValue(sessionId, out var current)) return Error(sessionId, "会话不存在");
                if (!ReferenceEquals(member, current) || current.RoomCode != room.Code
                    || !_rooms.TryGetValue(room.Code, out var currentRoom) || !ReferenceEquals(room, currentRoom)) continue;
                return LeaveRoomLocked(sessionId);
            }
            finally { room.Gate.Release(); }
        }
    }

    private IReadOnlyList<OutgoingMessage> LeaveRoomLocked(Guid sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var currentSession)) return Error(sessionId, "会话不存在");
        // A failed read must never close the mutated, uncommitted scripted state. Retry the
        // existing journal restore under this gate before allowing the frozen lesson to retire.
        if (currentSession.RoomCode is { } lessonCode && _rooms.TryGetValue(lessonCode, out var lessonRoom)
            && lessonRoom.Tutorial is not null && lessonRoom.Closed
            && !TryRestoreTutorialJournalAsync(lessonRoom).GetAwaiter().GetResult())
            return Error(sessionId, "本关记录仍不可用，暂时无法安全退出", "tutorialRestartRequired");
        if (currentSession.IsSpectator)
        {
            var spectatorRoomCode = currentSession.RoomCode;
            if (spectatorRoomCode is not null
                && _rooms.TryGetValue(spectatorRoomCode, out var spectatorRoom))
            {
                lock (spectatorRoom.Spectators)
                {
                    spectatorRoom.Spectators.Remove(sessionId);
                    ClearRoomMembership(currentSession);
                }
            }
            else ClearRoomMembership(currentSession);
            return [new OutgoingMessage(sessionId, new
            {
                type = "roomLeft",
                roomCode = spectatorRoomCode,
                message = "已退出观战并返回大厅",
            })];
        }
        lock (_matchmakingGate) _matchmaking.RemoveAll(entry => entry.SessionId == sessionId);
        if (!TryGetMembership(sessionId, out var session, out var room, out var error)) return Error(sessionId, error);
        if (!room.IsTraining && room.Game is not null && room.Game.State.Phase != L12Phase.GameOver)
            return Error(sessionId, "对局已开始，请在对局内投降后离开");
        if (room.Game?.State.Phase == L12Phase.GameOver)
            return LeaveSettlementLocked(session, room);
        if (room.IsTraining && room.Game is not null && !room.CompletionRecorded)
        {
            try
            {
                _recorder.CloseSandboxAsync(room.Game).GetAwaiter().GetResult();
                room.CompletionRecorded = true;
            }
            catch (Exception persistenceError)
            {
                L12Log.Error("roommanager", $"Sandbox recording close ({room.Code}): {persistenceError.Message}");
                return Error(sessionId, "沙盒录像结束状态未能持久化，请稍后重试");
            }
        }

        if (room.TournamentId is not null)
        {
            var tournamentPlayerIndex = session.PlayerIndex!.Value;
            var virtualId = Guid.NewGuid();
            _sessions[virtualId] = new Session
            {
                Id = virtualId,
                AccountId = session.AccountId,
                Name = session.Name,
                RoomCode = room.Code,
                PlayerIndex = tournamentPlayerIndex,
                CustomDeck = session.CustomDeck,
                IsVirtual = true,
                Connected = false,
            };
            room.Sessions[tournamentPlayerIndex] = virtualId;
            ClearRoomMembership(session);
            return [new OutgoingMessage(sessionId, new
            {
                type = "roomLeft", message = "已离开赛事房间，可在赛事中重新进入",
            })];
        }

        var playerIndex = session.PlayerIndex!.Value;
        if (playerIndex == 0)
        {
            var messages = new List<OutgoingMessage>();
            Guid[] spectators;
            lock (room.Spectators)
            {
                room.Closed = true;
                spectators = [.. room.Spectators];
                room.Spectators.Clear();
                _rooms.TryRemove(room.Code, out _);
            }
            foreach (var id in room.Sessions.ToArray())
            {
                if (!_sessions.TryGetValue(id, out var member)) continue;
                ClearRoomMembership(member);
                messages.Add(new OutgoingMessage(id, new
                {
                    type = id == sessionId ? "roomLeft" : "roomClosed",
                    message = id == sessionId ? "房间已关闭" : "房主已关闭房间",
                }));
                if (member.IsVirtual) _sessions.TryRemove(id, out _);
            }
            foreach (var id in spectators)
            {
                if (!_sessions.TryGetValue(id, out var spectator)) continue;
                ClearRoomMembership(spectator);
                if (spectator.Connected)
                    messages.Add(new OutgoingMessage(id, new
                    {
                        type = "roomClosed",
                        roomCode = room.Code,
                        message = "所观战的房间已关闭",
                    }));
            }
            return messages;
        }

        room.Sessions.Remove(sessionId);
        if (room.Seating is not null) RemoveVariantSeat(room, playerIndex);
        else room.Ready[playerIndex] = false;
        ClearRoomMembership(session);
        return new[] { new OutgoingMessage(sessionId, new { type = "roomLeft", message = "已离开房间" }) }
            .Concat(BroadcastRoom(room)).ToArray();
    }

    private static void ClearRoomMembership(Session session)
    {
        session.RoomCode = null;
        session.PlayerIndex = null;
        session.CustomDeck = null;
        session.IsSpectator = false;
        session.Director = false;
    }

    private OutgoingMessage RoomStateForViewer(Room room, Session viewer)
    {
        var decks = _catalog.PresetDecks.Select((deck, index) => (deck, index))
            .Where(item => IsPresetAllowed(room.OperationsPolicy, item.index, out _))
            .Select(item => new
            {
                item.index, item.deck.Name, item.deck.MasterId,
                masterName = _catalog.Cards[item.deck.MasterId].NameZh,
                faction = _catalog.Cards[item.deck.MasterId].Faction,
            }).ToArray();
        var canViewDeckSelections = !viewer.IsSpectator && viewer.PlayerIndex is not null;
        var players = room.Sessions.Select(memberId =>
        {
            var member = _sessions[memberId];
            // 没有合规预组时成员可能还没选牌组（SelectedDeckIndex = -1）；房间状态照常广播，
            // 由玩家自选合法牌组后再准备，不能因为"暂无牌组"让整个房间视图报错。
            var deck = TrySelectedDeck(member);
            var master = deck is null ? null : _catalog.Cards[deck.MasterId];
            var showSelection = canViewDeckSelections && (room.Seating is null || viewer.Id == memberId);
            return new
            {
                member.Name, playerIndex = member.PlayerIndex, member.Connected,
                ready = room.Ready[member.PlayerIndex!.Value],
                deckIndex = showSelection && member.CustomDeck is null ? member.SelectedDeckIndex : -1,
                customDeck = showSelection && member.CustomDeck is not null,
                deckName = canViewDeckSelections && member.PlayerIndex == viewer.PlayerIndex ? deck?.Name ?? string.Empty : string.Empty,
                masterName = master?.NameZh ?? string.Empty, faction = master?.Faction ?? string.Empty,
            };
        }).ToArray();
        if (room.Seating is not null)
            return new OutgoingMessage(viewer.Id, new
            {
                type = "roomState", roomCode = room.Code, yourPlayerIndex = viewer.PlayerIndex,
                players, decks, options = room.Options, started = room.Game is not null, sandbox = room.IsSandbox,
                variant = VariantView(room, viewer), operationsPolicyVersion = room.OperationsPolicy.Version,
            });
        return new OutgoingMessage(viewer.Id, new
        {
            type = "roomState", roomCode = room.Code, yourPlayerIndex = viewer.PlayerIndex,
            players, decks, options = room.Options, started = room.Game is not null, sandbox = room.IsSandbox,
            tutorial = TutorialView(room),
            tournamentId = room.TournamentId, tournamentCode = room.TournamentCode,
            tournamentMatchId = room.TournamentMatchId,
            operationsPolicyVersion = room.OperationsPolicy.Version,
        });
    }

    private IReadOnlyList<OutgoingMessage> BroadcastRoom(Room room)
        => room.Sessions.Select(id => RoomStateForViewer(room, _sessions[id])).ToArray();

    /// <summary>账号改名后把新名同步进房间会话；下一次投影即用新名（用户 2026-11-26：显示名跟随改名）。</summary>
    public void SyncAccountName(string accountId, string username)
    {
        foreach (var room in _rooms.Values)
        {
            foreach (var id in room.Sessions.Concat(room.Spectators).ToArray())
            {
                if (_sessions.TryGetValue(id, out var session)
                    && string.Equals(session.AccountId, accountId, StringComparison.Ordinal))
                    session.Name = username;
            }
        }
    }

    /// <summary>投影前同步房间里的实时展示名；改名后不必等下一次入房快照。</summary>
    private L12GameEngine ProjectionGame(Room room)
    {
        room.Game!.SetDisplayNameOverrides(PlayerDisplayNames(room));
        return room.Game!;
    }

    private string?[] PlayerDisplayNames(Room room)
    {
        var names = new string?[2];
        foreach (var id in room.Sessions)
        {
            if (_sessions.TryGetValue(id, out var session) && session.PlayerIndex is { } index
                && index is >= 0 and < 2)
                names[index] = session.Name;
        }
        return names;
    }

    private static ExperienceMode ModeOf(Room room)
        => room.TournamentId is not null ? ExperienceMode.Tournament
            : room.IsTraining ? ExperienceMode.Sandbox
            : room.Options.MatchModeId == "ranked" ? ExperienceMode.Ranked : ExperienceMode.Ordinary;

    // Recheck every membership and name. Only the immutable display list can survive
    // a broadcast, never permissions, a request envelope or a connection baseline.
    private IReadOnlyList<SpectatorView> CaptureSpectatorViews(Room room, Guid[] spectators)
    {
        var previous = room.SpectatorViews;
        List<SpectatorView>? changed = null;
        var count = 0;
        foreach (var spectatorId in spectators)
        {
            if (!_sessions.TryGetValue(spectatorId, out var spectator)
                || !spectator.IsSpectator || spectator.IsVirtual || !spectator.Connected
                || spectator.RoomCode != room.Code) continue;
            var name = spectator.Name;
            if (changed is null && count < previous.Count && previous[count].accountId == spectator.AccountId
                && previous[count].name == name)
            {
                count++;
                continue;
            }
            if (changed is null)
            {
                changed = new List<SpectatorView>(spectators.Length);
                for (var i = 0; i < count; i++) changed.Add(previous[i]);
            }
            changed.Add(new SpectatorView(spectator.AccountId, name));
        }
        if (changed is null && count == previous.Count) return previous;
        return room.SpectatorViews = (changed ?? previous.Take(count).ToList()).AsReadOnly();
    }

    private static L12GameSnapshot WithBattleDuration(Room room, L12GameSnapshot snapshot)
        => snapshot.BattleReport is null ? snapshot : snapshot with { BattleDurationSeconds = room.BattleDurationSeconds };

    private IReadOnlyList<OutgoingMessage> BroadcastGame(Room room, bool forceCritical = false,
        Guid? requestSessionId = null, string? requestId = null, Guid? forceFullSessionId = null,
        bool allowCriticalDelta = false)
    {
        var snapshotStartedAt = L12PerformanceMetrics.Start();
        Guid[] spectators;
        lock (room.Spectators) spectators = [.. room.Spectators];
        var spectatorViews = CaptureSpectatorViews(room, spectators);
        var rankedClock = RankedClockView(room);
        var mode = !L12ExperienceMetrics.Enabled ? ExperienceMode.None
            : forceFullSessionId.HasValue ? ExperienceMode.Recovery
            : room.Game!.State.Phase == L12Phase.GameOver ? ExperienceMode.Terminal : ModeOf(room);
        var permissionStart = Stopwatch.GetTimestamp();
        var platformView = GamePlatformView(room);
        L12ExperienceMetrics.Elapsed(mode, ExperienceStage.Permission, permissionStart);
        var playerBadges = platformView?.Badges ?? [];
        var state = room.Game!.State;
        var replaceable = !forceCritical && state.Phase != L12Phase.GameOver;
        // The room gate protects this broadcast. Bind display names once for this revision.
        var projectionGame = ProjectionGame(room);
        // Keep elapsed wall time out of the deterministic kernel and freeze it for repeated deliveries.
        if (state.Phase != L12Phase.GameOver)
            room.BoardOpenedAt ??= state.Revision > 0 && room.RankedClock is not null ? room.StartedAt : _utcNow();
        else if (room.BoardOpenedAt is { } opened)
            room.BattleDurationSeconds ??= Math.Max(0, (int)((room.SettlementStartedAt ?? _utcNow()) - opened).TotalSeconds);
        var messages = room.Sessions.Select(id =>
        {
            var viewer = _sessions[id];
            var accessStart = Stopwatch.GetTimestamp();
            var reveal = CanControlSandbox(room, viewer);
            L12ExperienceMetrics.Elapsed(mode, ExperienceStage.Permission, accessStart);
            var projectionStart = Stopwatch.GetTimestamp();
            var snapshot = WithBattleDuration(room, L12KernelProjection.ForPlayer(projectionGame,
                viewer.PlayerIndex!.Value, revealAllForGm: reveal));
            L12ExperienceMetrics.Elapsed(mode, ExperienceStage.Player, projectionStart);
            var matchGovernance = MatchGovernanceForClient(room, viewer, platformView);
            var immediateInteraction = SnapshotRequiresCriticalDelivery(snapshot)
                                       || matchGovernance.DrawRequest?.ViewerCanRespond == true;
            var payload = new
            {
                type = "gameState", state = snapshot,
                requestId = id == requestSessionId ? requestId : null,
                gmEnabled = reveal,
                tutorial = TutorialView(room),
                tournamentId = room.TournamentId, tournamentCode = room.TournamentCode,
                tournamentMatchId = room.TournamentMatchId,
                playerBadges,
                spectators = spectatorViews,
                rankedClock,
                matchGovernance,
                responsePreference = viewer.IsSpectator || viewer.PlayerIndex is null ? null : new
                {
                    confirmedMode = room.Game.ResponseModeFor(viewer.PlayerIndex.Value),
                    syncPending = room.ResponsePreferenceSyncPending[viewer.PlayerIndex.Value],
                },
                rankedSettlement = platformView?.Settlements.GetValueOrDefault(viewer.AccountId ?? string.Empty),
            };
            return new OutgoingMessage(id, payload,
                replaceable && id != requestSessionId && !immediateInteraction,
                IsGameState: true,
                // Reliable queue delivery and wire encoding are independent. An actionable
                // state must not be merged/dropped, but its receiver can reconstruct a delta
                // from its own last successfully sent baseline. Recovery is reliable for the
                // whole room, but only its requester has an explicit full-snapshot boundary.
                ForceFullGameState: RequiresFull(id)) { Mode = mode };
        })
            .Concat(SpectatorMessages()).ToArray();
        L12PerformanceMetrics.Duration("snapshot.build", snapshotStartedAt);
        return MaterializeWirePayloads(messages);

        bool RequiresFull(Guid id) => state.Phase == L12Phase.GameOver
            // Accepted retries must still reliably acknowledge the request to its owner
            // and notify the whole room, but do not themselves invalidate a sent baseline.
            // An explicit recovery target and terminal snapshots remain full boundaries.
            || forceCritical && (forceFullSessionId == id
                || forceFullSessionId is null && !allowCriticalDelta);

        IEnumerable<OutgoingMessage> SpectatorMessages()
        {
            if (spectators.Length == 0) yield break;
            // One broadcast only. A private receipt uses a new envelope but the same
            // projection as observers with the exact same permissions and perspective.
            var views = new Dictionary<(bool Director, bool Referee, bool Controls, int Perspective),
                (L12GameSnapshot State, object? Shared)>();
            object SpectatorPayload(bool referee, bool controls, int perspective, string? ack, bool director)
            {
                var key = (director, referee, controls, perspective);
                if (!views.TryGetValue(key, out var view))
                {
                    var game = SpectatorProjection(projectionGame, perspective);
                    view = (director ? WithBattleDuration(room, L12KernelProjection.ForDirectorBroadcast(game))
                        : referee ? L12KernelProjection.ForReferee(game)
                        : L12KernelProjection.ForSpectator(game), null);
                    views.Add(key, view);
                }
                if (director || ack is not null) return Envelope(referee, controls, view.State, ack, director);
                if (view.Shared is null)
                {
                    view.Shared = Envelope(referee, controls, view.State, null);
                    views[key] = view;
                }
                return view.Shared;
            }
            object Envelope(bool referee, bool controls, L12GameSnapshot snapshot,
                string? acknowledgedRequestId, bool director = false) => new
            {
                type = "gameState", spectating = true, gmEnabled = false,
                requestId = acknowledgedRequestId,
                refereeControlsEnabled = controls,
                directorTable = director && room.TournamentId is not null ? _platform?.DirectorTable(room.Code) : null,
                observerView = director ? "director" : referee ? "referee" : "public",
                tournamentId = room.TournamentId, tournamentCode = room.TournamentCode,
                tournamentMatchId = room.TournamentMatchId, playerBadges, rankedClock,
                spectators = spectatorViews,
                state = snapshot,
            };
            foreach (var id in spectators)
            {
                if (!_sessions.TryGetValue(id, out var spectator) || !spectator.IsSpectator
                    || spectator.RoomCode != room.Code) continue;
                var referee = false;
                var controls = false;
                var authorized = true;
                if (room.TournamentId is not null && room.TournamentMatchId is not null)
                {
                    try
                    {
                        if (spectator.AccountId is null)
                            throw new L12TournamentScopeException("赛事观战账号缺失");
                        var access = _platform?.TournamentRoomAccess(spectator.AccountId,
                            room.TournamentId, room.TournamentMatchId, spectate: true);
                        authorized = !spectator.Director || (access?.CanDirect == true && access.RoomCode == room.Code);
                        referee = !spectator.Director && access?.CanRefereeView == true;
                        controls = referee && access?.CanPlay == false;
                    }
                    catch (Exception error) when (error is L12TournamentScopeException
                                                  or L12TournamentVersionConflictException
                                                  or KeyNotFoundException or ArgumentException)
                    {
                        authorized = spectator.Director && state.Phase == L12Phase.GameOver
                            && _platform?.CanFinishDirectorGame(spectator.AccountId, room.TournamentId,
                                room.TournamentMatchId, room.Code) == true;
                    }
                }
                else if (spectator.Director)
                    authorized = room.TournamentId is null && !room.IsSandbox && room.Options.Spectating == "public"
                        && _platform?.CanDirectPublicGame(spectator.AccountId, room.Options.MatchModeId) == true;
                if (!authorized)
                {
                    lock (room.Spectators) room.Spectators.Remove(id);
                    ClearRoomMembership(spectator);
                    yield return new OutgoingMessage(id, new
                    {
                        type = "roomLeft", roomCode = room.Code,
                        message = "赛事观战资格已失效",
                    });
                    continue;
                }
                var projectionStart = Stopwatch.GetTimestamp();
                var payload = SpectatorPayload(referee, controls, spectator.SpectatorPerspective,
                    id == requestSessionId ? requestId : null, spectator.Director);
                L12ExperienceMetrics.Elapsed(mode, ExperienceStage.Spectator, projectionStart);
                // A referee receipt is a delivery boundary just like a player's confirmation.
                yield return new OutgoingMessage(id, payload, replaceable && id != requestSessionId,
                    IsGameState: true, ForceFullGameState: RequiresFull(id)
                        || room.TournamentId is not null && room.TournamentMatchId is not null)
                {
                    Mode = L12ExperienceMetrics.Enabled ? ExperienceMode.Spectator : ExperienceMode.None,
                    ShareSpectatorEncoding = !spectator.Director && id != requestSessionId,
                };
            }
        }
    }

    // gameState 载荷是活权威对象的投影（士气牌库、牌库顶、圣物/解析中数组、待决防御与灾厄），
    // 若留到出站循环再编码，读到的就是已经前进的状态——客户端 revision>= 门槛会把这种撕裂帧
    // 当成新帧接受。因此在本房间闸门（调用方持有）内编码，并让发送侧直接复用字节。
    private static OutgoingMessage[] MaterializeWirePayloads(OutgoingMessage[] messages)
    {
        Dictionary<object, byte[]>? encoded = null;
        for (var index = 0; index < messages.Length; index++)
        {
            var message = messages[index];
            if (!message.IsGameState || message.PreparedWire is not null) continue;
            encoded ??= new Dictionary<object, byte[]>(ReferenceEqualityComparer.Instance);
            if (!encoded.TryGetValue(message.Payload, out var wire))
            {
                var serializationStartedAt = L12PerformanceMetrics.Start();
                wire = L12SnapshotJson.SerializeToUtf8Bytes(message.Payload);
                L12ExperienceMetrics.Elapsed(message.Mode, ExperienceStage.Encode, serializationStartedAt);
                L12PerformanceMetrics.Duration("websocket.serialize", serializationStartedAt);
                encoded[message.Payload] = wire;
                L12PerformanceMetrics.Bytes("websocket.full-payload", wire.Length);
            }
            messages[index] = message with { PreparedWire = wire };
        }
        return messages;
    }

    internal static bool SnapshotRequiresCriticalDelivery(L12GameSnapshot snapshot)
    {
        if (snapshot.Prompts.Length > 0) return true;
        if (snapshot.Phase == L12Phase.Mulligan) return true;
        if (snapshot.Phase == L12Phase.Main && snapshot.ActivePlayer == snapshot.You) return true;
        return snapshot.Phase == L12Phase.Defense
               && snapshot.PendingDefense is L12PendingDefense
               {
                   Stage: L12CombatStage.DefenseChoice,
               } defense
               && defense.AttackerPlayer != snapshot.You;
    }

    private async Task<bool> ReloadJournalRoomFromRecorderAsync(Room room)
    {
        var matchId = room.Game?.State.MatchId;
        if (string.IsNullOrWhiteSpace(matchId))
        {
            WithdrawOpponentChatScopeLocked(room);
            return false;
        }
        var recovered = await _recorder.LoadJournalEngineAsync(matchId);
        if (recovered is null)
        {
            WithdrawOpponentChatScopeLocked(room);
            return false;
        }
        room.Game = recovered.Engine;
        room.CommandSequence = recovered.CommandSequence;
        room.ProcessedActionRequests.Clear();
        room.ProcessedActionRequestOrder.Clear();
        foreach (var request in recovered.ProcessedRequests)
            room.RememberProcessedActionRequest(request.PlayerIndex, request.RequestId,
                request.Accepted, request.Error, request.Revision);
        room.Closed = false;
        RefreshOpponentChatScopeLocked(room);
        return true;
    }

    private IReadOnlyList<L12RankedBattleIdentityView> RankedPlayerBadges(Room room)
        => GamePlatformView(room)?.Badges ?? [];

    private L12CommittedGamePlatformView? GamePlatformView(Room room)
    {
        if (_platform is null) return null;
        var viewers = new List<(string AccountId, int PlayerIndex)>();
        foreach (var id in room.Sessions)
        {
            if (!_sessions.TryGetValue(id, out var session) || session.PlayerIndex is null
                || string.IsNullOrWhiteSpace(session.AccountId)) continue;
            viewers.Add((session.AccountId, session.PlayerIndex.Value));
        }
        return _platform.ReadCommittedGamePlatformView(room.Game?.State.MatchId ?? string.Empty,
            viewers, _utcNow(), room.Options.MatchModeId == "ranked");
    }

    private async Task<string?> CompleteTournamentRoomGameAsync(Room room)
    {
        if (room.Game is null || room.Game.State.Phase != L12Phase.GameOver) return null;
        WithdrawOpponentChatScopeLocked(room);
        room.SettlementStartedAt ??= _utcNow();
        if (!room.Game.State.EndedByAgreedDraw)
        {
            try
            {
                _platform?.CancelOpenMatchDrawRequests(room.Game.State.MatchId, _utcNow(),
                    "对局已由其他赛果结束");
            }
            catch (Exception error)
            {
                // Governance is an auxiliary ledger. Its retryable storage failure must never
                // prevent the authoritative game result from completing.
                L12Log.Error("roommanager", $"Match draw cancellation ({room.Code}): {error.Message}");
            }
        }
        if (room.IsTraining && !room.CompletionRecorded)
        {
            try
            {
                await _recorder.CompleteSandboxAsync(room.Game);
                room.CompletionRecorded = true;
            }
            catch (Exception error)
            {
                return $"沙盒录像结束写入待重试：{error.Message}";
            }
        }
        var ranked = string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase);
        if (!room.IsTraining && !room.CompletionRecorded)
        {
            if (ranked)
                return "排位最终事件尚未原子写入，已冻结结算并等待重试";
            try
            {
                await _recorder.CompleteAsync(room.Game, room.TournamentId, room.TournamentMatchId);
                room.CompletionRecorded = true;
            }
            catch (Exception error)
            {
                return $"对局记录结束写入待重试：{error.Message}";
            }
        }
        if (ranked && !room.RankedResultReported)
        {
            if (_platform is null) return "排位结算服务不可用，已保留对局记录待重试";
            try
            {
                var drained = await DrainRankedSettlementOutboxAsync(room.Game.State.MatchId);
                if (drained.Failed != 0) return "排位结算待重试：持久化 outbox 尚未完成";
                room.RankedResultReported = true;
            }
            catch (Exception error)
            {
                return $"排位结算待重试：{error.Message}";
            }
        }
        // Lifecycle reconciliation, never snapshot projection. Retry a transient governance
        // failure only after the authoritative conclusion is durable, including friendly recovery.
        if (room.Game.State.EndedByAgreedDraw)
        {
            try
            {
                _platform?.FinalizeAgreedDrawFromSettlement(room.Game.State.MatchId, _utcNow());
                room.DrawGovernanceFinalized = true;
            }
            catch (Exception error) { return $"平局记录同步待重试：{error.Message}"; }
        }
        if (room.TournamentId is null || room.TournamentMatchId is null || room.TournamentResultReported)
            return null;
        if (_platform is null) return "赛事赛果回写服务不可用，已保留对局记录待重试";
        if (room.Game.State.Winner is not { } winner) return "对局已结束但缺少胜者，已保留记录待裁决";
        try
        {
            var drained = await DrainTournamentResultOutboxAsync(room.Game.State.MatchId);
            if (drained.Failed != 0) return "赛果回写待重试：持久化 outbox 尚未完成";
            room.TournamentResultReported = true;
            return null;
        }
        catch (Exception error)
        {
            return $"赛果回写待重试：{error.Message}";
        }
    }

    private static bool IsMeaningfulRankedCommand(L12GameEngine game, L12Command command)
    {
        if (command.Type is "playCard" or "attack" or "resolveDefense" or "move" or "cavalryMove"
            or "activateAbility" or "flipHidden") return true;
        if (command.Type != "resolvePrompt" || string.IsNullOrWhiteSpace(command.PromptId)) return false;
        var prompt = game.State.PendingPrompts.FirstOrDefault(item => item.PromptId == command.PromptId);
        return prompt is not null && !prompt.Continuation.StartsWith("setup-", StringComparison.OrdinalIgnoreCase);
    }

    private static string RankedConclusionKind(Room room)
    {
        if (room.Game?.State.EndedByRuleDraw == true) return L12GameEngine.RuleDrawConclusionKind;
        if (!string.IsNullOrWhiteSpace(room.RankedClock?.ConclusionKind))
            return room.RankedClock.ConclusionKind!;
        var reason = room.Game?.State.WinnerReason ?? string.Empty;
        if (reason.Contains("投降", StringComparison.OrdinalIgnoreCase)) return "surrender";
        return "normal";
    }

    // 官方预组只是默认值：运营禁限卡可能让全部预组都不合规（实测 v188 下 6 套全不合规）。
    // 此时房间仍然合法存在，由玩家自选合法牌组；只有真正开局时才按各自牌组校验。
    private L12PresetDeckDefinition? TrySelectedDeck(Session session)
        => session.CustomDeck
           ?? (session.SelectedDeckIndex >= 0 && session.SelectedDeckIndex < _catalog.PresetDecks.Count
               ? _catalog.DeckAt(session.SelectedDeckIndex)
               : null);

    private L12PresetDeckDefinition SelectedDeck(Session session)
        => TrySelectedDeck(session) ?? throw new InvalidOperationException("玩家尚未选择牌组");

    private IReadOnlyDictionary<string, string>[] ResolveAlternateArtUrls(IEnumerable<Session> sessions)
        => ResolveAlternateArtUrls(sessions.Select(session => (session, TrySelectedDeck(session)))
            .Where(item => item.Item2 is not null)
            .Select(item => (item.Item1, item.Item2!)));

    private IReadOnlyDictionary<string, string>[] ResolveAlternateArtUrls(
        IEnumerable<(Session Session, L12PresetDeckDefinition Deck)> players)
        => players.Select(player => _platform?.ResolveOwnedAlternateArtUrls(player.Session.AccountId,
            player.Deck.AlternateArtSelections, player.Deck.AlternateArtCopies)
            ?? new Dictionary<string, string>()).ToArray();

    // Called only while holding this exact room's gate, after any membership captured before an await.
    private bool IsCurrentPlayerMembership(Guid sessionId, Session session, Room room, bool requireConnected = true)
        => _sessions.TryGetValue(sessionId, out var current) && ReferenceEquals(session, current)
           && (!requireConnected || session.Connected) && !session.IsSpectator && session.PlayerIndex is { } player
           && player >= 0 && player < room.Sessions.Count && room.Sessions[player] == sessionId
           && session.RoomCode == room.Code && _rooms.TryGetValue(room.Code, out var currentRoom)
           && ReferenceEquals(room, currentRoom);

    private bool TryGetMembership(Guid sessionId, out Session session, out Room room, out string error)
    {
        room = null!;
        if (!_sessions.TryGetValue(sessionId, out session!)) { error = "会话不存在"; return false; }
        if (session.IsSpectator || session.PlayerIndex is null) { error = "观战者不能执行对局操作"; return false; }
        if (session.RoomCode is null || !_rooms.TryGetValue(session.RoomCode, out room!))
        { error = "尚未加入房间"; return false; }
        if (room.Closed) { error = "房间已安全冻结，请重新连接恢复"; return false; }
        error = string.Empty;
        return true;
    }

    private static IReadOnlyList<OutgoingMessage> Error(Guid sessionId, string message,
        string type = "error", string? requestId = null)
        => [new OutgoingMessage(sessionId, new { type, message, requestId })];

    private static string? NormalizeActionRequestId(string? requestId)
    {
        requestId = requestId?.Trim();
        return string.IsNullOrEmpty(requestId) || requestId.Length > 128 ? null : requestId;
    }

    private static IReadOnlyList<OutgoingMessage> MatchmakingError(Guid sessionId, string message)
        => Error(sessionId, message, "matchmakingRejected");

    private static IReadOnlyList<OutgoingMessage> OperationsBlocked(Guid sessionId, string code, string message)
        => [new OutgoingMessage(sessionId, new { type = "operationsBlocked", code, message })];

    private static IReadOnlyList<OutgoingMessage> MaintenanceBlocked(Guid sessionId,
        L12OperationsPolicySnapshot policy)
        => OperationsBlocked(sessionId, "maintenance_active", "维护即将开始/维护中，对局功能已关闭。");

    private bool HasPlayerSandboxPermission(Session session, bool requireAdmin = false,
        DateTimeOffset? checkMaintenanceAt = null)
        => _platform is not null && session.Connected && !session.IsVirtual
           && _sessions.TryGetValue(session.Id, out var current) && ReferenceEquals(session, current)
           && !string.IsNullOrWhiteSpace(session.AccountId)
           && _platform.CanUseCommittedSandbox(session.AccountId, session.PlatformSessionId,
               requireAdmin, checkMaintenanceAt);

    private bool HasMaintenanceSandboxPermission(Session session)
        => HasPlayerSandboxPermission(session, requireAdmin: true);

    private bool MaintenanceSandboxFenceActive()
    {
        try
        {
            return _maintenanceSandboxFenceActive();
        }
        catch
        {
            // Deployment coordination is fail-closed: an unreadable fence must never permit a new sandbox.
            return true;
        }
    }

    private static bool ReadMaintenanceSandboxFence()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "runtime", MaintenanceSandboxFenceFileName);
        try
        {
            _ = File.GetAttributes(path);
            return true;
        }
        catch (FileNotFoundException)
        {
            return false;
        }
        catch (DirectoryNotFoundException)
        {
            return false;
        }
        catch
        {
            return true;
        }
    }

    private bool IsAuthorizedMaintenanceSandbox(Room room)
        => room.IsSandbox
           && room.GmControllerSessionId is { } controllerId
           && _sessions.TryGetValue(controllerId, out var controller)
           && HasMaintenanceSandboxPermission(controller);

    private bool TryOperationsEntryBlock(Guid sessionId, L12OperationsPolicySnapshot policy,
        string? matchModeId, out IReadOnlyList<OutgoingMessage> blocked,
        L12OperationsPolicySnapshot? pinnedRoomPolicy = null)
    {
        if (policy.IsNewGameEntryBlocked(DateTimeOffset.UtcNow))
        {
            blocked = MaintenanceBlocked(sessionId, policy);
            return true;
        }
        if (!string.Equals(matchModeId, "friendly", StringComparison.OrdinalIgnoreCase)
            && !(pinnedRoomPolicy ?? policy).IsMatchModeEnabled(matchModeId))
        {
            blocked = OperationsBlocked(sessionId, "match_mode_disabled", "所选对战模式当前未开放");
            return true;
        }
        blocked = [];
        return false;
    }

    private L12OperationsPolicySnapshot CaptureOperationsPolicy()
        => _platform?.CaptureOperationsPolicy() ?? L12OperationsPolicyDefaults.FromCatalog(_catalog);

    private bool TryDefaultPresetIndexes(L12OperationsPolicySnapshot policy, out int first, out int second)
    {
        var indexes = Enumerable.Range(0, _catalog.PresetDecks.Count)
            .Where(index => IsPresetAllowed(policy, index, out _)).ToArray();
        if (indexes.Length == 0)
        {
            first = second = -1;
            return false;
        }
        first = indexes[0];
        second = indexes[Math.Min(1, indexes.Length - 1)];
        return true;
    }

    private bool IsPresetAllowed(L12OperationsPolicySnapshot policy, int deckIndex, out string error)
    {
        if (deckIndex < 0 || deckIndex >= _catalog.PresetDecks.Count)
        {
            error = "无效的预组";
            return false;
        }
        var deck = _catalog.DeckAt(deckIndex);
        if (!L12DeckValidator.TryValidatePreset(_catalog, deck, out error, policy.CardRestrictions))
            return false;
        error = string.Empty;
        return true;
    }

    private static string NormalizeName(string? name)
    {
        var value = string.IsNullOrWhiteSpace(name) ? $"旅人{Random.Shared.Next(1000, 9999)}" : name.Trim();
        return value.Length > 16 ? value[..16] : value;
    }

    private static string GenerateRoomCode()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, 6).Select(_ => alphabet[Random.Shared.Next(alphabet.Length)]).ToArray());
    }

    private string GenerateAvailableRoomCode()
    {
        string code;
        do { code = GenerateRoomCode(); }
        while (_rooms.ContainsKey(code) || _friendInvitations.Values.Any(invitation => invitation.RoomCode == code));
        return code;
    }

    private static L12RoomOptions NormalizeFriendlyOptions(L12RoomOptions? options, L12DefaultRoomConfig defaults)
    {
        var spectating = options?.Spectating is "public" or "friends" or "disabled"
            ? options.Spectating : defaults.Spectating;
        var handVisibility = options?.HandVisibility is "request" or "public"
            ? options.HandVisibility : defaults.HandVisibility;
        var configuredDisasterMode = options?.DisasterMode?.Trim().ToLowerInvariant();
        var disasterMode = configuredDisasterMode is "all" or "random" or "season" or "none"
            ? configuredDisasterMode
            : defaults.DisasterMode is "all" or "random" or "season" or "none" ? defaults.DisasterMode : "all";
        if (options?.VariantId is not (null or "standard") && string.IsNullOrWhiteSpace(configuredDisasterMode))
            disasterMode = "all";
        return new L12RoomOptions
        {
            MatchModeId = "friendly",
            VariantId = options?.VariantId is null or "standard" ? null : options.VariantId,
            Spectating = spectating,
            HandVisibility = handVisibility,
            DisasterMode = disasterMode,
            UseCardRestrictions = options?.UseCardRestrictions == true,
        };
    }
}
