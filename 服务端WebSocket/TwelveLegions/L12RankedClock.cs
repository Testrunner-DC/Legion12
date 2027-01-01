using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record L12RankedClockPlayerView(
    int PlayerIndex,
    long TotalRemainingMs,
    long OperationRemainingMs,
    bool Acting,
    bool Connected,
    long? ReconnectRemainingMs);

public sealed record L12RankedClockView(
    long ServerUtcMs,
    long TotalLimitMs,
    long OperationLimitMs,
    long ReconnectLimitMs,
    IReadOnlyList<L12RankedClockPlayerView> Players,
    L12RankedTimeControlConfig TimeControl,
    bool Paused,
    string? PauseReason);

public sealed partial class L12RoomManager
{
    private static readonly JsonSerializerOptions RankedSetupCommandJson = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _rankedClockTickGate = new(1, 1);
    // Accessed only under _rankedClockTickGate. A missed ordinary sweep is
    // discarded, never resumed with its old snapshots.
    private bool _rankedCheckpointCatchUp;

    // Owned only by the non-overlapping watchdog sweep. An observed scheduled
    // invalidation must survive a busy gate and the end/cancellation of its window,
    // just as the original waiter retained its captured active policy. Exact Room
    // identity prevents carrying this fact to a later room reusing the same code.
    private readonly HashSet<Room> _deferredMaintenanceInvalidations = [];

    private sealed class RankedClockState
    {
        public required L12RankedTimeControlConfig TimeControl { get; set; }
        public required long[] TotalRemainingMs { get; init; }
        public required long[] OperationRemainingMs { get; init; }
        public bool[] Acting { get; } = [false, false];
        public DateTimeOffset LastSettledAt { get; set; }
        public string? ConclusionKind { get; set; }
        public bool AuthorityEventRecorded { get; set; }
        public bool NormalClockStarted { get; set; }
        public bool RestoreBaselinePending { get; set; }
        public bool SetupBroadcastPending { get; set; }
        public bool Paused { get; set; }
        public string? PauseReason { get; set; }
        public DateTimeOffset? PausedAt { get; set; }
    }

    private void InitializeRankedClock(Room room)
    {
        room.StartedAt = _utcNow();
        room.MeaningfulCommandCount = 0;
        room.CompletionRecorded = false;
        room.RankedResultReported = false;
        var ranked = string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase);
        var tournament = string.Equals(room.Options.MatchModeId, "tournament", StringComparison.OrdinalIgnoreCase);
        if (!ranked && !tournament)
        {
            room.RankedClock = null;
            return;
        }
        var timeControl = tournament
            ? L12PlatformStore.NormalizeRankedTimeControl(room.TournamentTimeControl)
            : _platform?.RankedTimeControl() ?? L12PlatformStore.DefaultRankedTimeControl();
        room.RankedClock = new RankedClockState
        {
            TimeControl = timeControl,
            TotalRemainingMs = [timeControl.TotalTimeSeconds * 1000L, timeControl.TotalTimeSeconds * 1000L],
            OperationRemainingMs =
            [
                SetupDecisionLimit(room.Game!, timeControl).TotalMillisecondsAsLong(),
                SetupDecisionLimit(room.Game!, timeControl).TotalMillisecondsAsLong(),
            ],
            LastSettledAt = room.StartedAt,
            Paused = room.TournamentClockPaused,
            PauseReason = room.TournamentClockPauseReason,
            PausedAt = room.TournamentClockPaused ? room.StartedAt : null,
        };
        RefreshRankedClockActorsLocked(room, room.StartedAt);
    }

    private L12RankedRuntimeCheckpoint CaptureRankedRuntime(Room room, DateTimeOffset now,
        string? status = null)
    {
        if (room.Game is null || room.RankedClock is not { } clock)
            throw new InvalidOperationException("排位运行快照缺少对局或计时状态");
        var players = Enumerable.Range(0, 2).Select(index => PlayerSession(room, index)
            ?? throw new InvalidOperationException("排位运行快照缺少玩家席位")).ToArray();
        var generation = checked(++room.RankedCheckpointGeneration);
        return new L12RankedRuntimeCheckpoint(L12PersistenceContract.CurrentRankedRuntimeVersion, room.Game.State.MatchId, room.Code,
            status ?? (room.Game.State.Phase == L12Phase.GameOver ? "completed" : "active"),
            generation, room.CommandSequence, room.Game.State.Revision, room.Game.ComputeStateHash(),
            room.StartedAt, room.MeaningfulCommandCount,
            [.. clock.TotalRemainingMs], [.. clock.OperationRemainingMs], [.. clock.Acting],
            clock.LastSettledAt, clock.ConclusionKind, clock.AuthorityEventRecorded,
            players.Select(player => player.Connected).ToArray(),
            players.Select(player => player.DisconnectedAt).ToArray(),
            players.Select(player => player.IntegrityClientKey).ToArray(),
            players.Select(player => player.ConnectionGeneration).ToArray(), now, clock.TimeControl,
            players.Select(player => player.RankedBrowserKey).ToArray(), clock.Paused,
            clock.PauseReason, clock.PausedAt);
    }

    private static void RestoreRankedClock(Room room, L12RankedRuntimeCheckpoint runtime)
    {
        var timeControl = L12PlatformStore.NormalizeRankedTimeControl(runtime.TimeControl);
        var clock = new RankedClockState
        {
            TimeControl = timeControl,
            TotalRemainingMs = [.. runtime.TotalRemainingMs],
            OperationRemainingMs = [.. runtime.OperationRemainingMs],
            LastSettledAt = runtime.LastSettledAt,
            ConclusionKind = runtime.ConclusionKind,
            AuthorityEventRecorded = runtime.AuthorityEventRecorded,
            NormalClockStarted = room.Game is not null && !IsRankedPreparationPhase(room.Game),
            // A durable checkpoint stores remaining time, not a wall-clock deadline. The first
            // settlement after reconstruction establishes a fresh process baseline so service
            // downtime is never charged and the persisted remainder is never reset to 60 seconds.
            RestoreBaselinePending = true,
            Paused = runtime.Paused,
            PauseReason = runtime.PauseReason,
            PausedAt = runtime.PausedAt,
        };
        Array.Copy(runtime.Acting, clock.Acting, 2);
        if (runtime.Version == 1 && room.Game is { State.Phase: L12Phase.DisasterPreparation } game)
        {
            // V1 marked public-confirmation players as acting but never timed them, so its
            // remainder belongs to an earlier step. Initialize only still-pending acknowledgements;
            // the next durable capture is V2 and all subsequent recovery keeps the actual remainder.
            foreach (var prompt in game.State.PendingPrompts.Where(prompt => prompt.Continuation == "setup-public-confirm"))
                clock.OperationRemainingMs[prompt.PlayerIndex] = timeControl.DisasterDecisionSeconds * 1000L;
        }
        room.RankedClock = clock;
        room.RankedCheckpointGeneration = runtime.CheckpointGeneration;
    }

    private void SettleRankedClockLocked(Room room, DateTimeOffset now)
    {
        if (room.RankedClock is not { } clock || room.Game is not { } game
            || game.State.Phase == L12Phase.GameOver) return;
        if (clock.Paused)
        {
            clock.LastSettledAt = now;
            return;
        }
        if (clock.RestoreBaselinePending)
        {
            clock.RestoreBaselinePending = false;
            clock.LastSettledAt = now;
            return;
        }
        if (now <= clock.LastSettledAt) return;
        var elapsed = (long)(now - clock.LastSettledAt).TotalMilliseconds;
        var preparation = IsRankedPreparationPhase(game);
        for (var index = 0; index < 2; index++)
        {
            if (!clock.Acting[index]) continue;
            if (preparation)
            {
                if (!game.HasTimedRankedSetupDecision(index)) continue;
                // Preparation decisions are server-authoritative and keep running while the
                // player's network is down. The independent four-minute reconnect window still
                // decides the match if the player remains disconnected.
                clock.OperationRemainingMs[index] = Math.Max(0,
                    clock.OperationRemainingMs[index] - elapsed);
                continue;
            }
            if (!PlayerConnected(room, index)) continue;
            clock.TotalRemainingMs[index] = Math.Max(0, clock.TotalRemainingMs[index] - elapsed);
            clock.OperationRemainingMs[index] = Math.Max(0, clock.OperationRemainingMs[index] - elapsed);
        }
        clock.LastSettledAt = now;
    }

    private void RefreshRankedClockActorsLocked(Room room, DateTimeOffset now, int? completedActor = null)
    {
        if (room.RankedClock is not { } clock || room.Game is null) return;
        var preparation = IsRankedPreparationPhase(room.Game);
        var required = RequiredDecisionPlayers(room.Game);
        if (!preparation && !clock.NormalClockStarted)
        {
            // The command that leaves setup was settled against the preparation state before it
            // ran. Establish the normal-clock baseline only now, so command processing latency is
            // not charged to whichever player happened to complete the last setup decision.
            clock.NormalClockStarted = true;
            Array.Fill(clock.OperationRemainingMs, clock.TimeControl.OperationTimeSeconds * 1000L);
            clock.LastSettledAt = now;
        }
        else SettleRankedClockLocked(room, now);
        for (var index = 0; index < 2; index++)
        {
            var wasActing = clock.Acting[index];
            clock.Acting[index] = required.Contains(index);
            if (clock.Acting[index] && (!preparation || room.Game.HasTimedRankedSetupDecision(index))
                && (!wasActing || completedActor == index))
                clock.OperationRemainingMs[index] = preparation
                    ? SetupDecisionLimit(room.Game, clock.TimeControl).TotalMillisecondsAsLong()
                    : clock.TimeControl.OperationTimeSeconds * 1000L;
        }
        if (now > clock.LastSettledAt) clock.LastSettledAt = now;
    }

    private static bool IsRankedPreparationPhase(L12GameEngine game)
        => game.State.Phase is L12Phase.Initiative or L12Phase.DisasterPreparation or L12Phase.Mulligan;

    private static TimeSpan SetupDecisionLimit(L12GameEngine game, L12RankedTimeControlConfig timeControl)
        => TimeSpan.FromSeconds(game.State.Phase switch
        {
            L12Phase.Initiative => timeControl.DisasterDecisionSeconds,
            L12Phase.DisasterPreparation => timeControl.DisasterDecisionSeconds,
            L12Phase.Mulligan => timeControl.MulliganDecisionSeconds,
            _ => 0,
        });

    private static HashSet<int> RequiredDecisionPlayers(L12GameEngine game)
    {
        var state = game.State;
        if (state.Phase == L12Phase.GameOver) return [];
        if (state.PendingPrompts.Count > 0)
            return state.PendingPrompts.Select(prompt => prompt.PlayerIndex).ToHashSet();
        if (state.ResponseWindow is { } response) return [response.PriorityPlayer];
        if (state.Phase == L12Phase.Mulligan)
            return state.Players.Where(player => !player.MulliganDone).Select(player => player.PlayerIndex).ToHashSet();
        if (state.PendingDefense is { Stage: L12CombatStage.DefenseChoice } defense)
            return [1 - defense.AttackerPlayer];
        return state.Phase == L12Phase.Main ? [state.ActivePlayer] : [];
    }

    private bool PlayerConnected(Room room, int playerIndex)
        => PlayerSession(room, playerIndex)?.Connected == true;

    private Session? PlayerSession(Room room, int playerIndex)
        => room.Sessions.Select(id => _sessions.TryGetValue(id, out var session) ? session : null)
            .FirstOrDefault(session => session?.PlayerIndex == playerIndex);

    private async Task<bool> ApplyRankedSetupTimeoutsLockedAsync(Room room, DateTimeOffset now)
    {
        if (room.RankedClock is not { } clock || room.Game is null
            || !IsRankedPreparationPhase(room.Game)) return false;
        var applied = false;
        // At most two players can expire together (mulligan or public confirmation). Recompute after
        // every accepted default because it can create the next preparation step and a fresh clock.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var playerIndex = Enumerable.Range(0, 2).FirstOrDefault(index => clock.Acting[index]
                && clock.OperationRemainingMs[index] <= 0
                && room.Game.HasTimedRankedSetupDecision(index), -1);
            if (playerIndex < 0) break;
            if (!room.Game.TryCreateRankedSetupTimeoutCommand(playerIndex, out var command))
                throw new InvalidOperationException("排位准备超时没有当前合法默认操作");

            var result = room.Game.Handle(playerIndex, command);
            if (!result.Accepted)
                throw new InvalidOperationException($"排位准备超时默认操作被拒绝：{result.Error}");
            room.CommandSequence++;
            RefreshRankedClockActorsLocked(room, now, playerIndex);
            try
            {
                await _recorder.AppendRankedAsync(room.Game, room.CommandSequence, playerIndex,
                    JsonSerializer.Serialize(command, RankedSetupCommandJson), result,
                    CaptureRankedRuntime(room, now), settlement: null,
                    disasterOrigin: L12DisasterDecisionOrigin.ServerSetupTimeout);
            }
            catch (Exception error)
            {
                // The synthetic timeout command follows the same transaction/replay boundary as a
                // player command. Never expose an uncommitted automatic choice.
                if (!await ReloadRankedRoomFromRecorderAsync(room)) room.Closed = true;
                throw new InvalidOperationException("排位准备超时操作持久化失败，已回退到最后确认状态", error);
            }
            applied = true;
            if (room.RankedClock is { } current) current.SetupBroadcastPending = true;
            clock = room.RankedClock!;
        }
        return applied;
    }

    private async Task<bool> ApplyRankedClockConclusionLockedAsync(Room room, DateTimeOffset now)
    {
        if (room.RankedClock is not { } clock || room.Game is null) return false;
        if (clock.Paused) return false;
        var concluded = false;
        if (room.Game.State.Phase != L12Phase.GameOver)
        {
            SettleRankedClockLocked(room, now);
            var disconnectedExpired = Enumerable.Range(0, 2).Select(index =>
            {
                var session = PlayerSession(room, index);
                return session is { Connected: false, DisconnectedAt: not null }
                    && now - session.DisconnectedAt.Value >= TimeSpan.FromSeconds(clock.TimeControl.ReconnectGraceSeconds);
            }).ToArray();
            if (disconnectedExpired[0] && disconnectedExpired[1])
            {
                clock.ConclusionKind = "both-disconnect-timeout";
                room.Game.ConcludeByAuthority(null,
                    $"双方掉线超过{RankedDurationLabel(clock.TimeControl.ReconnectGraceSeconds)}且均未能恢复，对局无效");
                concluded = true;
            }
            else if (disconnectedExpired[0] || disconnectedExpired[1])
            {
                var loser = disconnectedExpired[0] ? 0 : 1;
                clock.ConclusionKind = "disconnect-timeout";
                room.Game.ConcludeByAuthority(1 - loser,
                    $"{room.Game.State.Players[loser].Name}掉线超过{RankedDurationLabel(clock.TimeControl.ReconnectGraceSeconds)}未能重连");
                concluded = true;
            }
            else if (await ApplyRankedSetupTimeoutsLockedAsync(room, now))
            {
                clock = room.RankedClock!;
            }
            if (!concluded && room.Game.State.Phase != L12Phase.GameOver
                && !IsRankedPreparationPhase(room.Game))
            {
                var totalExpired = Enumerable.Range(0, 2)
                    .Where(index => clock.TotalRemainingMs[index] <= 0).ToArray();
                var operationExpired = Enumerable.Range(0, 2).Where(index => clock.Acting[index]
                    && PlayerConnected(room, index) && clock.OperationRemainingMs[index] <= 0).ToArray();
                var expired = totalExpired.Length > 0 ? totalExpired : operationExpired;
                if (expired.Length > 0)
                {
                    if (expired.Length == 2)
                    {
                        clock.ConclusionKind = totalExpired.Length > 0
                            ? "both-total-timeout" : "both-operation-timeout";
                        room.Game.ConcludeByAuthority(null, totalExpired.Length > 0
                            ? $"双方{RankedDurationLabel(clock.TimeControl.TotalTimeSeconds)}总操作时间同时耗尽，对局无效"
                            : $"双方单次操作时间同时超过{RankedDurationLabel(clock.TimeControl.OperationTimeSeconds)}，对局无效");
                    }
                    else
                    {
                        var loser = expired[0];
                        clock.ConclusionKind = totalExpired.Length > 0 ? "total-timeout" : "operation-timeout";
                        var reason = totalExpired.Length > 0
                            ? $"{RankedDurationLabel(clock.TimeControl.TotalTimeSeconds)}总操作时间耗尽"
                            : $"单次操作超过{RankedDurationLabel(clock.TimeControl.OperationTimeSeconds)}";
                        room.Game.ConcludeByAuthority(1 - loser, $"{room.Game.State.Players[loser].Name}{reason}");
                    }
                    concluded = true;
                }
            }
        }
        if (room.Game.State.Phase != L12Phase.GameOver) return false;
        if (clock.ConclusionKind is not null && !clock.AuthorityEventRecorded)
        {
            try
            {
                room.CommandSequence++;
                clock.AuthorityEventRecorded = true;
                var settlement = string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase)
                    ? BuildRankedSettlementEnvelope(room, now) : null;
                await _recorder.AppendRankedAuthorityAsync(room.Game, room.CommandSequence,
                    room.Game.State.WinnerReason ?? "排位权威裁决",
                    CaptureRankedRuntime(room, now, "completed"), settlement);
                room.CompletionRecorded = settlement is not null;
            }
            catch (Exception error)
            {
                // 命令事件、最终 matches 行、runtime 与 outbox 是同一事务。失败后必须
                // 从最后提交边界重建，绝不继续广播未落盘的 GameOver。
                if (!await ReloadRankedRoomFromRecorderAsync(room)) room.Closed = true;
                L12Log.Error("rankedclock", $"Ranked authority event persistence ({room.Code}): {error.Message}");
                throw new InvalidOperationException("排位权威结论持久化失败，房间已回退到最后提交状态", error);
            }
        }
        await CompleteTournamentRoomGameAsync(room);
        return concluded;
    }

    private static string RankedDurationLabel(int seconds)
        => seconds % 60 == 0 ? $"{seconds / 60}分钟" : $"{seconds}秒";

    public async Task<IReadOnlyList<OutgoingMessage>> TickRankedClocksAsync(DateTimeOffset? utcNow = null)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) return [];
        using var deployment = deploymentGuard;
        // Do not queue overlapping watchdog sweeps or mix their checkpoint cohorts.
        if (!_rankedClockTickGate.Wait(0)) return [];
        try { return await TickRankedClocksCoreAsync(utcNow); }
        finally { _rankedClockTickGate.Release(); }
    }

    private async Task<IReadOnlyList<OutgoingMessage>> TickRankedClocksCoreAsync(DateTimeOffset? utcNow)
    {
        var messages = new List<OutgoingMessage>();
        var checkpoints = new List<L12RankedRuntimeCheckpoint>();
        // Decide the admission policy before sampling any room. After a busy
        // sweep, form a fresh catch-up cohort from rooms we can actually lock.
        var catchUp = _rankedCheckpointCatchUp;
        var deferred = false;
        var captureFailed = false;
        var now = utcNow ?? _utcNow();
        foreach (var room in _rooms.Values.Where(room => room.RankedClock is not null && room.Game is not null
                     && (room.Game.State.Phase != L12Phase.GameOver || !room.CompletionRecorded
                         || !room.RankedResultReported)).ToArray())
        {
            // Busy rooms keep their existing baseline/deadlines; the next sweep charges
            // accumulated UTC time under the same authoritative per-room write gate.
            if (!room.Gate.Wait(0)) { deferred = true; continue; }
            try
            {
                if (room.Closed || room.RankedClock is null || room.Game is null) continue;
                var broadcast = await ApplyRankedClockConclusionLockedAsync(room, now);
                if (room.RankedClock is { SetupBroadcastPending: true } clock)
                {
                    clock.SetupBroadcastPending = false;
                    broadcast = true;
                }
                if (broadcast)
                    messages.AddRange(BroadcastGame(room));
                if (room.Game?.State.Phase != L12Phase.GameOver && !room.Closed)
                    checkpoints.Add(CaptureRankedRuntime(room, now));
            }
            catch (Exception error)
            {
                captureFailed = true;
                // 一个房间的暂时性存储故障不能阻止其他排位房间的权威计时。
                L12Log.Error("rankedclock", $"Ranked clock room ({room.Code}): {error.Message}");
            }
            finally { room.Gate.Release(); }
        }
        _rankedCheckpointCatchUp = deferred;
        try
        {
            // Never publish part of an ordinary batch. During catch-up the
            // admitted rooms still share one atomic transaction. A capture
            // error vetoes the whole transaction in either mode. No synthetic
            // heartbeat or change to a busy room's UTC/disconnect baseline.
            if (!captureFailed && (!deferred || catchUp))
                await _recorder.PersistRankedRuntimeBatchAsync(checkpoints);
        }
        catch (Exception error)
        {
            L12Log.Error("rankedclock", $"Ranked clock checkpoint batch: {error.Message}");
        }
        await TickMaintenanceLockedRoomsAsync(now, messages);
        await TickSettlementRoomsAsync(now, messages);
        await TickRankedBotsAsync(now,messages);
        await DrainTournamentResultOutboxAsync();
        var roomCommands = await DrainTournamentRoomCommandsAsync();
        messages.AddRange(roomCommands.Messages);
        return messages;
    }

    private async Task TickMaintenanceLockedRoomsAsync(DateTimeOffset now, List<OutgoingMessage> messages)
    {
        var policy = CaptureOperationsPolicy();
        // Immediate maintenance closes only new-game entry. It deliberately shields already-running games
        // from the scheduled-maintenance invalidation path while the manual override is active.
        var scheduledAllowed = policy.ImmediateMaintenance?.Enabled != true && policy.Maintenance.Enabled;
        var starts = policy.Maintenance.StartsAt;
        var remaining = starts is { } scheduledStart ? scheduledStart - now : TimeSpan.Zero;
        var active = scheduledAllowed && policy.IsMaintenanceActive(now);
        var warningMinutes = scheduledAllowed && starts is not null && remaining.TotalMinutes is >= 0 and <= 30
            ? Math.Max(0, (int)Math.Ceiling(remaining.TotalMinutes / 5d) * 5) : -1;
        var currentRooms = _rooms.Values.ToArray();
        var liveIdentities = currentRooms.ToHashSet();
        _deferredMaintenanceInvalidations.RemoveWhere(room => !liveIdentities.Contains(room));
        var eligible = currentRooms.Where(candidate => candidate.Game is not null
            && !IsAuthorizedMaintenanceSandbox(candidate)
            && (candidate.Game.State.Phase != L12Phase.GameOver || !candidate.CompletionRecorded)).ToArray();
        if (active)
            foreach (var room in eligible) _deferredMaintenanceInvalidations.Add(room);
        if (_deferredMaintenanceInvalidations.Count == 0 && warningMinutes < 0) return;

        foreach (var room in _deferredMaintenanceInvalidations.Concat(warningMinutes >= 0 ? eligible : [])
                     .Distinct().ToArray())
        {
            if (!room.Gate.Wait(0)) continue;
            try
            {
                if (room.Closed || room.Game is null || room.Tutorial is { Frozen: true })
                {
                    // Closed can mean temporarily frozen after an unprovable
                    // recovery, not retired. Keep the observed fact until this
                    // exact room recovers/completes or leaves _rooms entirely.
                    continue;
                }
                if (_deferredMaintenanceInvalidations.Contains(room))
                {
                    if (room.Game!.State.Phase != L12Phase.GameOver)
                    {
                        if (room.RankedClock is { } clock) clock.ConclusionKind = "maintenance-invalidated";
                        room.Game.ConcludeByAuthority(null, "服务器维护开始，当前对局无效");
                    }
                    if (room.RankedClock is not null)
                    {
                        await ApplyRankedClockConclusionLockedAsync(room, now);
                    }
                    else if (!room.CompletionRecorded)
                    {
                        try
                        {
                            if (!room.MaintenanceAuthorityEventRecorded)
                            {
                                room.CommandSequence++;
                                await _recorder.AppendAuthorityAsync(room.Game, room.CommandSequence,
                                    room.Game.State.WinnerReason ?? "服务器维护开始，当前对局无效");
                                room.MaintenanceAuthorityEventRecorded = true;
                            }
                            var completionError = await CompleteTournamentRoomGameAsync(room);
                            if (completionError is not null)
                                L12Log.Error("rankedclock", $"Maintenance completion ({room.Code}): {completionError}");
                        }
                        catch (Exception error) when (room.Tutorial is not null)
                        {
                            L12Log.Error("rankedclock", $"Tutorial frozen stage=maintenance-authority exception={error.GetType().Name}");
                            room.Tutorial.Frozen = true;
                            await TryRestoreTutorialJournalAsync(room);
                            // Neither a failed write nor a failed reload may publish/finalize the
                            // speculative GameOver. The durable lesson can only be safely retired.
                            foreach (var audience in room.Sessions.Where(id => _sessions.TryGetValue(id, out var member)
                                         && !member.IsVirtual))
                                messages.AddRange(Error(audience, "本关记录未能完成，请退出后重开本关", "tutorialRestartRequired"));
                            continue;
                        }
                    }
                    if (room.CompletionRecorded) _deferredMaintenanceInvalidations.Remove(room);
                    messages.AddRange(BroadcastGame(room));
                    continue;
                }
                if (room.LastMaintenanceWarningMinutes == warningMinutes) continue;
                room.LastMaintenanceWarningMinutes = warningMinutes;
                var text = $"服务器将于北京时间{starts!.Value.ToOffset(TimeSpan.FromHours(8)):HH:mm}开始维护，距离维护还有{warningMinutes}分钟，维护开始当前对局将会被废弃，请尽快结束。";
                foreach (var audience in room.Sessions.Concat(room.Spectators).Distinct())
                    messages.Add(new OutgoingMessage(audience, new { type = "maintenanceWarning", message = text,
                        startsAt = starts, minutesRemaining = warningMinutes }));
            }
            finally { room.Gate.Release(); }
        }
    }

    private L12RankedClockView? RankedClockView(Room room)
    {
        if (room.RankedClock is not { } clock) return null;
        var now = _utcNow();
        var preparation = room.Game is not null && IsRankedPreparationPhase(room.Game);
        var timedPreparation = preparation && Enumerable.Range(0, 2)
            .Any(index => room.Game!.HasTimedRankedSetupDecision(index));
        var clockNow = clock.Paused && clock.PausedAt is { } pausedAt ? pausedAt : now;
        var elapsed = clockNow > clock.LastSettledAt
            ? (long)(clockNow - clock.LastSettledAt).TotalMilliseconds : 0L;
        var players = Enumerable.Range(0, 2).Select(index =>
        {
            var session = PlayerSession(room, index);
            long? reconnect = session is { Connected: false, DisconnectedAt: not null }
                ? Math.Max(0L, (long)(TimeSpan.FromSeconds(clock.TimeControl.ReconnectGraceSeconds)
                    - (clockNow - session.DisconnectedAt.Value)).TotalMilliseconds)
                : null;
            var setupRunning = elapsed > 0 && preparation && timedPreparation && clock.Acting[index]
                && room.Game!.HasTimedRankedSetupDecision(index)
                && room.Game.State.Phase != L12Phase.GameOver;
            var normalRunning = elapsed > 0 && !preparation && clock.Acting[index]
                && session?.Connected == true
                && room.Game?.State.Phase != L12Phase.GameOver;
            return new L12RankedClockPlayerView(index,
                normalRunning ? Math.Max(0, clock.TotalRemainingMs[index] - elapsed) : clock.TotalRemainingMs[index],
                setupRunning || normalRunning
                    ? Math.Max(0, clock.OperationRemainingMs[index] - elapsed)
                    : clock.OperationRemainingMs[index],
                clock.Acting[index], session?.Connected == true, reconnect);
        }).ToArray();
        return new L12RankedClockView(now.ToUnixTimeMilliseconds(), clock.TimeControl.TotalTimeSeconds * 1000L,
            preparation ? (timedPreparation ? SetupDecisionLimit(room.Game!, clock.TimeControl).TotalMillisecondsAsLong() : 0L)
                : clock.TimeControl.OperationTimeSeconds * 1000L,
            clock.TimeControl.ReconnectGraceSeconds * 1000L, players, clock.TimeControl,
            clock.Paused, clock.PauseReason);
    }

    public async Task<IReadOnlyList<OutgoingMessage>> ExtendTournamentClockAsync(string tournamentId, string matchId, int minutes)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        var room = _rooms.Values.FirstOrDefault(item => item.TournamentId == tournamentId
            && item.TournamentMatchId == matchId);
        if (room?.RankedClock is null || room.Game is null || room.Game.State.Phase == L12Phase.GameOver) return [];
        await room.Gate.WaitAsync();
        try
        {
            var now = _utcNow();
            SettleRankedClockLocked(room, now);
            // Reconcile the committed absolute table configuration, not a retryable delta.
            // Both direct HTTP completion and the durable room outbox may call this safely.
            var targetSeconds = _platform?.TournamentRoomAssignmentByRoom(room.Code)
                .TimeControl.TotalTimeSeconds ?? throw new InvalidOperationException("赛事计时配置不可用");
            var addedSeconds = targetSeconds - room.RankedClock.TimeControl.TotalTimeSeconds;
            if (addedSeconds <= 0) return BroadcastGame(room, forceCritical: true);
            room.RankedClock.TimeControl = room.RankedClock.TimeControl with
            {
                TotalTimeSeconds = checked(room.RankedClock.TimeControl.TotalTimeSeconds + addedSeconds),
            };
            for (var index = 0; index < 2; index++)
                room.RankedClock.TotalRemainingMs[index] = checked(room.RankedClock.TotalRemainingMs[index]
                    + addedSeconds * 1000L);
            await _recorder.PersistRankedRuntimeBatchAsync([CaptureRankedRuntime(room, now)]);
            return BroadcastGame(room, forceCritical: true);
        }
        catch
        {
            if (!await ReloadRankedRoomFromRecorderAsync(room)) room.Closed = true;
            throw;
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> PauseTournamentClockAsync(string tournamentId,
        string matchId, bool paused, string reason)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        var room = _rooms.Values.FirstOrDefault(item => item.TournamentId == tournamentId
            && item.TournamentMatchId == matchId);
        if (room?.RankedClock is null || room.Game is null || room.Game.State.Phase == L12Phase.GameOver) return [];
        await room.Gate.WaitAsync();
        try
        {
            var clock = room.RankedClock;
            if (clock.Paused == paused) return BroadcastGame(room, forceCritical: true);
            var now = _utcNow();
            SettleRankedClockLocked(room, now);
            DateTimeOffset? resumedPauseAt = null;
            if (paused)
            {
                clock.Paused = true;
                clock.PauseReason = reason;
                clock.PausedAt = now;
            }
            else
            {
                resumedPauseAt = clock.PausedAt;
                var duration = clock.PausedAt is { } pausedAt ? now - pausedAt : TimeSpan.Zero;
                if (duration > TimeSpan.Zero)
                    foreach (var session in room.Sessions.Select(id => _sessions.TryGetValue(id, out var value)
                                 ? value : null).Where(value => value?.DisconnectedAt is not null))
                        session!.DisconnectedAt = session.DisconnectedAt!.Value.Add(duration);
                clock.Paused = false;
                clock.PauseReason = reason;
                clock.PausedAt = null;
                clock.LastSettledAt = now;
            }
            if (resumedPauseAt is { } pauseAt && room.Game.CaptureResponseAutoCloseLease() is not null)
            {
                var result = room.Game.ResumeTournamentResponseClock(pauseAt, now);
                if (!result.Accepted) throw new InvalidOperationException(result.Error);
                room.CommandSequence++;
                await _recorder.AppendRankedAsync(room.Game, room.CommandSequence, -1,
                    System.Text.Json.JsonSerializer.Serialize(new
                    {
                        type = "tournamentResumeResponse", pausedAtUtc = pauseAt, resumedAtUtc = now,
                    }), result, CaptureRankedRuntime(room, now), null);
            }
            else await _recorder.PersistRankedRuntimeBatchAsync([CaptureRankedRuntime(room, now)]);
            return BroadcastGame(room, forceCritical: true);
        }
        catch
        {
            if (!await ReloadRankedRoomFromRecorderAsync(room)) room.Closed = true;
            throw;
        }
        finally { room.Gate.Release(); }
    }

    public async Task<IReadOnlyList<OutgoingMessage>> CancelTournamentRoomsAsync(string tournamentId,
        string reason)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        var messages = new List<OutgoingMessage>();
        foreach (var room in _rooms.Values.Where(item => item.TournamentId == tournamentId
                     && item.Game is not null).ToArray())
            messages.AddRange(await CancelTournamentMatchRoomAsync(room, reason));
        return messages;
    }

    private async Task<IReadOnlyList<OutgoingMessage>> CancelTournamentMatchRoomAsync(Room room, string reason)
    {
        await room.Gate.WaitAsync();
        try
        {
            if (room.Game is null) return [];
            if (room.Game.State.Phase != L12Phase.GameOver)
            {
                room.Game!.ConcludeByAuthority(null, $"赛事取消：{reason}");
                if (room.RankedClock is { } clock) clock.ConclusionKind = "tournament-canceled";
                room.CommandSequence++;
                if (room.RankedClock is not null)
                    await _recorder.AppendRankedAuthorityAsync(room.Game, room.CommandSequence,
                        room.Game.State.WinnerReason ?? "赛事取消", CaptureRankedRuntime(room, _utcNow(), "completed"), null);
                else
                    await _recorder.AppendAuthorityAsync(room.Game, room.CommandSequence,
                        room.Game.State.WinnerReason ?? "赛事取消");
            }
            var completionError = await CompleteTournamentRoomGameAsync(room);
            if (completionError is not null && !completionError.Contains("缺少胜者", StringComparison.Ordinal))
                throw new InvalidOperationException(completionError);
            return BroadcastGame(room, forceCritical: true);
        }
        catch
        {
            if (!await ReloadRankedRoomFromRecorderAsync(room)) room.Closed = true;
            throw;
        }
        finally { room.Gate.Release(); }
    }
}

file static class L12RankedClockTimeSpanExtensions
{
    public static long TotalMillisecondsAsLong(this TimeSpan value) => (long)value.TotalMilliseconds;
}
