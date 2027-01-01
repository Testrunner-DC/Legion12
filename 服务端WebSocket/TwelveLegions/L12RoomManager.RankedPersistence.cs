using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TwelveLegions.Server;

internal sealed class L12RankedSeasonChangedException : InvalidOperationException
{
    public L12RankedSeasonChangedException() : base("排位房间所属赛季已结束，请重新加入排位匹配") { }
}

public sealed partial class L12RoomManager
{
    private static readonly JsonSerializerOptions RankedRecoveryJson = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    internal Func<Task>? RankedSeasonCutoverFinalCheckInjector { get; set; }
    internal Func<Task>? RankedMatchmakingBeforeFinalAdmissionInjector { get; set; }
    private int _rankedSeasonCutoverInProgress;

    private string? RankedAdmissionBlock(string accountId, DateTimeOffset now)
    {
        if (Volatile.Read(ref _rankedSeasonCutoverInProgress) > 0
            || (_platform?.IsRankedSeasonCutoverFenced(now) ?? false))
            return "赛季正在切换，暂不接受新的排位对局；已开始的对局仍可恢复并完成";
        return _platform?.RankedEntryBlock(accountId, now);
    }

    private (string? FirstBlock, string? SecondBlock) CommitRankedPairAdmission(
        string firstAccountId, string secondAccountId, Action publish)
    {
        if (Volatile.Read(ref _rankedSeasonCutoverInProgress) > 0)
        {
            const string blocked = "赛季正在切换，暂不接受新的排位对局；已开始的对局仍可恢复并完成";
            return (blocked, blocked);
        }
        if (_platform is not null)
            return _platform.TryCommitRankedPairAdmission(firstAccountId, secondAccountId, _utcNow(), publish);
        publish();
        return (null, null);
    }

    // Only the room gate owner can publish the pair (engine, clock). A live Room is
    // also read by lobby/observation code while SQLite may still be waiting for a writer.
    private async Task CommitRoomStartLockedAsync(Room room, L12GameEngine game,
        IReadOnlyList<Session> members, IReadOnlyList<L12PresetDeckDefinition> decks)
    {
        var candidate = new Room
        {
            Code = room.Code, OperationsPolicy = room.OperationsPolicy, Options = room.Options,
            TournamentTimeControl = room.TournamentTimeControl, TournamentClockPaused = room.TournamentClockPaused,
            TournamentClockPauseReason = room.TournamentClockPauseReason, Game = game,
            RankedCheckpointGeneration = room.RankedCheckpointGeneration
        };
        candidate.Sessions.AddRange(room.Sessions);
        try
        {
            InitializeRankedClock(candidate);
            await StartRecordedGameAsync(candidate, members, decks);
        }
        catch (L12StartOutcomeUnknownException)
        {
            room.UnconfirmedStart = candidate;
            throw;
        }
        catch
        {
            if (room.TournamentId is null) Array.Clear(room.Ready);
            throw;
        }
        PublishRoomStartLocked(room, candidate);
    }

    private async Task ResolveUnconfirmedStartLockedAsync(Room room)
    {
        if (room.UnconfirmedStart is not { } candidate) return;
        var game = candidate.Game!;
        if (!await _recorder.ConfirmInitialCommitAsync(game))
        {
            room.UnconfirmedStart = null;
            if (room.TournamentId is null) Array.Clear(room.Ready);
            return;
        }
        if (room.Closed || !candidate.Sessions.SequenceEqual(room.Sessions))
            throw new InvalidOperationException("建局复核时席位已变化，保留原始记录");
        _recorder.FinishInitialCommit(game);
        PublishRoomStartLocked(room, candidate);
    }

    private void PublishRoomStartLocked(Room room, Room candidate)
    {
        room.StartedAt = candidate.StartedAt;
        room.MeaningfulCommandCount = 0;
        room.CompletionRecorded = room.RankedResultReported = false;
        room.RankedCheckpointGeneration = candidate.RankedCheckpointGeneration;
        room.RankedClock = candidate.RankedClock;
        room.Game = candidate.Game;
        room.UnconfirmedStart = null;
        RefreshOpponentChatScopeLocked(room);
    }

    private async Task StartRecordedGameAsync(Room room, IReadOnlyList<Session> members,
        IReadOnlyList<L12PresetDeckDefinition> decks)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (room.Game is null) throw new InvalidOperationException("对局尚未建立");
        var ranked = string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase);
        if (ranked) await _rankedSeasonGate.WaitAsync();
        try
        {
            if (ranked)
            {
                if (_platform?.IsRankedSeasonCutoverFenced(_utcNow()) == true
                    || !string.Equals(room.OperationsPolicy.Season.Id,
                        CaptureOperationsPolicy().Season.Id, StringComparison.OrdinalIgnoreCase))
                    throw new L12RankedSeasonChangedException();
            }
            var bindings = decks.Select((deck, index) => _platform?.ResolvePublicDeckBinding(
                members[index].AccountId, deck, deck.PublicationId, deck.PublicationVersion)).ToArray();
            if (room.RankedClock is null)
            {
                await _recorder.StartAsync(room.Game, room.Options.MatchModeId,
                    members[0].AccountId, members[1].AccountId, decks, bindings);
                return;
            }
            if (members.Count != 2 || decks.Count != 2
                || members.Any(member => string.IsNullOrWhiteSpace(member.AccountId)))
                throw new InvalidOperationException("权威计时持久化缺少双席账号或牌库");
            if (ranked)
                await _recorder.StartRankedAsync(room.Game, members[0].AccountId!, members[1].AccountId!,
                    decks, CaptureRankedRuntime(room, _utcNow()), bindings);
            else
                await _recorder.StartTimedAsync(room.Game, room.Options.MatchModeId,
                    members[0].AccountId!, members[1].AccountId!, decks,
                    CaptureRankedRuntime(room, _utcNow()), bindings);
        }
        finally
        {
            if (ranked) _rankedSeasonGate.Release();
        }
    }

    internal async Task<T> ExecuteRankedSeasonCutoverAsync<T>(
        Func<L12RankedSeasonCutoverReadiness, T> activate)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (_platform is null) throw new InvalidOperationException("排位平台服务不可用");
        Interlocked.Increment(ref _rankedSeasonCutoverInProgress);
        await _rankedSeasonGate.WaitAsync();
        try
        {
            var seasonId = CaptureOperationsPolicy().Season.Id;
            await DrainRankedSettlementOutboxAsync(includeApplied: true);
            // 用户 2026-11-30 裁示：历史隔离记录不得阻塞赛季切换，切换前自动排除（有裁定记录、不删隔离事实）。
            var autoExcluded = await _recorder.AutoExcludeStaleQuarantinesAsync(_utcNow());
            if (autoExcluded > 0)
                L12Log.Info("ranked-cutover", $"赛季切换自动排除 {autoExcluded} 条历史隔离记录");
            _ = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            if (RankedSeasonCutoverFinalCheckInjector is not null)
                await RankedSeasonCutoverFinalCheckInjector();
            var readiness = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            return activate(readiness);
        }
        finally
        {
            _rankedSeasonGate.Release();
            Interlocked.Decrement(ref _rankedSeasonCutoverInProgress);
        }
    }

    private async Task<L12RankedSeasonCutoverReadiness> CaptureRankedSeasonCutoverReadinessAsync(
        string seasonId)
    {
        var persisted = await _recorder.RankedSeasonCutoverReadinessAsync(seasonId);
        var inMemory = _rooms.Values.Count(room =>
            string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase)
            && room.Game is not null && room.Game.State.Phase != L12Phase.GameOver);
        return persisted with { ActiveMatches = Math.Max(persisted.ActiveMatches, inMemory) };
    }

    internal async Task<T> InspectRankedSeasonCutoverSnapshotAsync<T>(string seasonId,
        Func<L12RankedSeasonCutoverReadiness, T> inspect)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        await _rankedSeasonGate.WaitAsync();
        try
        {
            return inspect(await CaptureRankedSeasonCutoverReadinessAsync(seasonId));
        }
        finally { _rankedSeasonGate.Release(); }
    }

    internal async Task<L12SeasonIdentityMigrationPreview> PreviewSeasonIdentityNormalizationAsync(
        L12AccountView actor, DateTimeOffset observedAt)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (_platform is null) throw new InvalidOperationException("排位平台服务不可用");
        await _rankedSeasonGate.WaitAsync();
        try
        {
            var seasonId = CaptureOperationsPolicy().Season.Id;
            var readiness = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            var recorder = await _recorder.PreviewSeasonIdentityNormalizationAsync();
            return _platform.PreviewSeasonIdentityNormalization(actor, recorder, readiness, observedAt);
        }
        finally { _rankedSeasonGate.Release(); }
    }

    internal async Task<L12SeasonIdentityMigrationResult> ExecuteSeasonIdentityNormalizationAsync(
        L12AccountView actor, string expectedPlatformFingerprint, string expectedRecorderFingerprint,
        string owner, string reason, DateTimeOffset observedAt, L12AdminAuditContext context)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        if (_platform is null) throw new InvalidOperationException("排位平台服务不可用");
        Interlocked.Increment(ref _rankedSeasonCutoverInProgress);
        await _rankedSeasonGate.WaitAsync();
        try
        {
            var seasonId = CaptureOperationsPolicy().Season.Id;
            await DrainRankedSettlementOutboxAsync(includeApplied: true);
            _ = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            if (RankedSeasonCutoverFinalCheckInjector is not null)
                await RankedSeasonCutoverFinalCheckInjector();
            var readiness = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            var recorderPreview = await _recorder.PreviewSeasonIdentityNormalizationAsync();
            var claim = _platform.ClaimSeasonIdentityNormalization(actor, recorderPreview, readiness,
                expectedPlatformFingerprint, expectedRecorderFingerprint, owner,
                TimeSpan.FromMinutes(2), observedAt, context);
            var recorderResult = await _recorder.ApplySeasonIdentityNormalizationAsync(
                recorderPreview.Fingerprint, owner, TimeSpan.FromMinutes(2));
            var finalReadiness = await CaptureRankedSeasonCutoverReadinessAsync(seasonId);
            _platform.CommitSeasonIdentityNormalization(actor, claim, recorderResult, finalReadiness,
                reason, observedAt, context);
            return _platform.VerifySeasonIdentityNormalization(actor, recorderResult,
                observedAt, context);
        }
        finally
        {
            _rankedSeasonGate.Release();
            Interlocked.Decrement(ref _rankedSeasonCutoverInProgress);
        }
    }

    private L12RankedSettlementEnvelope BuildRankedSettlementEnvelope(Room room, DateTimeOffset endedAt)
    {
        if (room.Game is null || room.Game.State.Phase != L12Phase.GameOver)
            throw new InvalidOperationException("只能为已结束排位建立结算载荷");
        var members = room.Sessions.Select(id => _sessions[id]).OrderBy(member => member.PlayerIndex).ToArray();
        if (members.Length != 2 || members.Any(member => string.IsNullOrWhiteSpace(member.AccountId)))
            throw new InvalidOperationException("排位结算缺少双席账号");
        return new L12RankedSettlementEnvelope(2, room.Game.State.MatchId,
            members[0].AccountId!, members[1].AccountId!, SelectedDeck(members[0]).MasterId,
            SelectedDeck(members[1]).MasterId, room.Game.State.Winner, room.StartedAt, endedAt,
            room.MeaningfulCommandCount, RankedConclusionKind(room),
            members[0].IntegrityClientKey, members[1].IntegrityClientKey, room.Game.State.Round,
            members[0].RankedBrowserKey, members[1].RankedBrowserKey,
            room.OperationsPolicy.Season.Id);
    }

    public async Task<L12RankedRecoverySummary> RestoreRankedRoomsAsync()
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard)) throw new L12DeploymentBarrierClosedException();
        using var deployment = deploymentGuard;
        await DrainTournamentResultOutboxAsync();
        var settlementResult = await DrainRankedSettlementOutboxAsync(includeApplied: true);
        var restored = 0;
        var invalidated = 0;
        var failed = settlementResult.Failed;
        foreach (var matchId in await _recorder.ListActiveRankedMatchIdsAsync())
        {
            var source = await _recorder.LoadActiveRankedMatchAsync(matchId);
            if (source is null) continue;
            Room? room = null;
            try
            {
                if (source.LoadError is not null)
                    throw new InvalidDataException(source.LoadError);
                room = BuildRestoredRankedRoom(source);
                if (!_rooms.TryAdd(room.Code, room))
                    throw new InvalidOperationException("恢复房间码与当前房间冲突");
                if (await ApplyRankedClockConclusionLockedAsync(room, _utcNow()))
                {
                    invalidated += room.Game?.State.Winner is null ? 1 : 0;
                    RemoveRestoredRankedRoom(room);
                }
                else
                {
                    RefreshOpponentChatScopeLocked(room);
                    restored++;
                }
            }
            catch (Exception error) when (error is InvalidDataException or InvalidOperationException
                                                 or JsonException or KeyNotFoundException)
            {
                L12Log.Error("roommanager-rankedpersistence", $"Ranked restore incompatible ({source.MatchId}): {error.Message}");
                if (room is not null) RemoveRestoredRankedRoom(room);
                try
                {
                    if (string.Equals(source.ModeId, "ranked", StringComparison.OrdinalIgnoreCase))
                    {
                        await FinalizeIncompatibleRankedAsync(source, error.Message);
                        invalidated++;
                    }
                    else failed++;
                }
                catch (Exception finalizeError)
                {
                    failed++;
                    L12Log.Error("roommanager-rankedpersistence", $"Ranked restore invalidation ({source.MatchId}): {finalizeError.Message}");
                }
            }
        }
        var afterRestore = await DrainRankedSettlementOutboxAsync();
        var tournamentRoomCommands = await DrainTournamentRoomCommandsAsync();
        return new L12RankedRecoverySummary(settlementResult.Applied + afterRestore.Applied,
            restored, invalidated, failed + afterRestore.Failed + tournamentRoomCommands.Failed);
    }

    private Room BuildRestoredRankedRoom(L12RankedRecoverySource source)
    {
        var runtime = source.Runtime ?? throw new InvalidDataException("缺少排位运行快照");
        var game = ReplayRankedEngine(source);
        if (game.State.Phase == L12Phase.GameOver)
            throw new InvalidDataException("未完成记录已包含 GameOver，拒绝恢复为活局");
        var tournament = string.Equals(source.ModeId, "tournament", StringComparison.OrdinalIgnoreCase)
            ? _platform?.TournamentRoomAssignmentByRoom(source.RoomCode) : null;
        var room = new Room
        {
            Code = source.RoomCode,
            IsMatchmaking = tournament is null,
            TournamentId = tournament?.TournamentId,
            TournamentCode = tournament?.TournamentCode,
            TournamentMatchId = tournament?.MatchId,
            TournamentRulesHash = tournament?.RulesHash,
            TournamentTimeControl = tournament?.TimeControl,
            OperationsPolicy = game.State.OperationsPolicy,
            Options = new L12RoomOptions
            {
                MatchModeId = source.ModeId,
                Spectating = tournament is null ? "public" : "disabled", HandVisibility = "request",
                DisasterMode = game.State.DisasterMode, UseCardRestrictions = true,
            },
            Game = game,
            CommandSequence = runtime.CommandSequence,
            StartedAt = runtime.StartedAt,
            MeaningfulCommandCount = runtime.MeaningfulCommandCount,
            CompletionRecorded = false,
            RankedResultReported = false,
        };
        foreach (var request in source.ProcessedRequests ?? [])
            room.RememberProcessedActionRequest(request.PlayerIndex, request.RequestId,
                request.Accepted, request.Error, request.Revision);
        _recorder.RegisterRecoveredEngine(game);
        room.Ready[0] = room.Ready[1] = true;
        RestoreRankedClock(room, runtime);
        var addedPlaceholders = new List<Guid>();
        try
        {
            for (var player = 0; player < 2; player++)
            {
                var placeholderId = Guid.NewGuid();
                var generation = Math.Max(0, runtime.ConnectionGenerations[player]);
                var disconnectedAt = runtime.Connected[player]
                    ? runtime.UpdatedAt
                    : runtime.DisconnectedAt[player] ?? runtime.UpdatedAt;
                var session = new Session
                {
                    Id = placeholderId,
                    AccountId = source.AccountIds[player],
                    Name = source.PlayerNames[player],
                    RoomCode = room.Code,
                    PlayerIndex = player,
                    CustomDeck = source.Decks[player],
                    IsVirtual = L12RankedBots.IsBot(source.AccountIds[player]),
                    Connected = L12RankedBots.IsBot(source.AccountIds[player]),
                    DisconnectedAt = L12RankedBots.IsBot(source.AccountIds[player]) ? null : disconnectedAt,
                    IntegrityClientKey = runtime.IntegrityClientKeys[player],
                    RankedBrowserKey = runtime.RankedBrowserKeys?[player] ?? string.Empty,
                    ConnectionGeneration = generation,
                };
                if (!_sessions.TryAdd(placeholderId, session))
                    throw new InvalidOperationException("恢复会话占位符冲突");
                _accountSessionIds.AddOrUpdate(source.AccountIds[player], [placeholderId],
                    (_, ids) => [.. ids, placeholderId]);
                addedPlaceholders.Add(placeholderId);
                room.Sessions.Add(placeholderId);
                _accountConnectionGenerations.AddOrUpdate(source.AccountIds[player], generation,
                    (_, current) => Math.Max(current, generation));
            }
        }
        catch
        {
            foreach (var placeholder in addedPlaceholders) _sessions.TryRemove(placeholder, out _);
            throw;
        }
        return room;
    }

    private L12GameEngine ReplayRankedEngine(L12RankedRecoverySource source)
    {
        L12GameEngine engine;
        long expectedSequence;
        if (source.StorageVersion >= MatchRecorder.JournalStorageVersion)
        {
            var checkpoint = source.StateCheckpoint
                ?? throw new InvalidDataException("v2 排位缺少状态检查点");
            engine = L12GameEngine.RestoreCheckpointWithAlternateArt(_catalog, checkpoint.StateJson,
                checkpoint.RandomState, checkpoint.CardFactSignalSequence,
                checkpoint.AutoPassEmptyResponses, checkpoint.ConcealHiddenResponseAvailability,
                _utcNow, source.Decks.Select((deck, index) => _platform?.ResolveOwnedAlternateArtUrls(
                    source.AccountIds[index], deck.AlternateArtSelections, deck.AlternateArtCopies)
                    ?? new Dictionary<string, string>()).ToArray());
            engine.RestoreReport(checkpoint.Report);
            if (engine.State.Revision != checkpoint.Revision
                || !string.Equals(engine.ComputeStateHash(), checkpoint.StateHash,
                    StringComparison.Ordinal))
                throw new InvalidDataException("v2 排位检查点哈希校验失败");
            expectedSequence = checkpoint.Sequence;
        }
        else
        {
            using var initialDocument = JsonDocument.Parse(source.InitialStateJson);
            var initial = initialDocument.RootElement;
            var policyElement = Property(initial, "OperationsPolicy", "operationsPolicy");
            var policy = policyElement.Deserialize<L12OperationsPolicySnapshot>(RankedRecoveryJson)
                ?? throw new InvalidDataException("初始状态缺少运营规则快照");
            var disasterMode = Property(initial, "DisasterMode", "disasterMode").GetString() ?? "season";
            var presentationElement = PropertyOrNull(initial, "EffectPresentationSnapshot",
                "effectPresentationSnapshot");
            var presentationSnapshot = presentationElement?.ValueKind == JsonValueKind.Array
                ? presentationElement.Value.Deserialize<List<L12FrozenEffectPresentation>>(RankedRecoveryJson)
                : null;
            engine = new L12GameEngine(_catalog, source.MatchId, source.RoomCode, source.Seed,
                source.PlayerNames, source.Decks, disasterMode: disasterMode, operationsPolicy: policy,
                effectPresentationSnapshot: presentationSnapshot, utcNow: _utcNow);
            if (!string.Equals(engine.ComputeStateHash(), HashStateJson(source.InitialStateJson),
                    StringComparison.Ordinal))
                throw new InvalidDataException("初始状态重放校验失败");
            expectedSequence = 0;
        }
        foreach (var recorded in source.Commands)
        {
            if (recorded.Sequence == expectedSequence)
            {
                if (engine.State.Revision != recorded.Revision
                    || !string.Equals(engine.ComputeStateHash(), recorded.StateHash,
                        StringComparison.Ordinal))
                    throw new InvalidDataException("排位检查点与边界命令不一致");
                continue;
            }
            if (recorded.Sequence != ++expectedSequence)
                throw new InvalidDataException("排位命令序号不连续");
            var type = recorded.CommandType;
            var receivedUtc = DateTimeOffset.Parse(recorded.ReceivedUtc);
            var internalCommand = L12RecordedCommandOrigin.AllowsInternalReplay(type,
                recorded.PlayerIndex, recorded.Accepted);
            CommandResult outcome;
            if (internalCommand && string.Equals(type, "authorityConclusion", StringComparison.OrdinalIgnoreCase))
            {
                outcome = engine.ReplayRecordedCommand(receivedUtc, () =>
                {
                    var winner = recorded.AuthorityWinner;
                    var reason = recorded.AuthorityWinnerReason ?? "排位权威裁决";
                    if (winner is null && string.Equals(source.Runtime?.ConclusionKind,
                            L12GameEngine.AgreedDrawConclusionKind, StringComparison.OrdinalIgnoreCase))
                        engine.ConcludeAgreedDrawByAuthority(reason);
                    else
                        engine.ConcludeByAuthority(winner, reason);
                    return CommandResult.Ok();
                });
            }
            else if (internalCommand && string.Equals(type, "setResponsePreference", StringComparison.OrdinalIgnoreCase))
            {
                using var document = JsonDocument.Parse(recorded.CommandJson);
                outcome = engine.ReplayRecordedCommand(receivedUtc,
                    () => engine.ApplyResponsePreference(recorded.PlayerIndex,
                        document.RootElement.GetProperty("responseMode").GetString()));
            }
            else if (internalCommand && string.Equals(type, "responseAutoClose", StringComparison.OrdinalIgnoreCase))
            {
                using var document = JsonDocument.Parse(recorded.CommandJson);
                var autoClose = L12ResponseAutoCloseRecordedCommand.Parse(document.RootElement);
                outcome = engine.ReplayRecordedCommand(autoClose.ObservedAtUtc, () =>
                {
                    engine.TryExpireResponseAutoClose(autoClose.PromptId, autoClose.StackItemId,
                        autoClose.PriorityPlayer, autoClose.DeadlineUtc, autoClose.ObservedAtUtc);
                    return CommandResult.Ok();
                });
            }
            else if (internalCommand && string.Equals(type, "tournamentResumeResponse", StringComparison.Ordinal))
            {
                using var document = JsonDocument.Parse(recorded.CommandJson);
                outcome = engine.ReplayRecordedCommand(receivedUtc, () => engine.ResumeTournamentResponseClock(
                    document.RootElement.GetProperty("pausedAtUtc").GetDateTimeOffset(),
                    document.RootElement.GetProperty("resumedAtUtc").GetDateTimeOffset()));
            }
            else if (recorded.PlayerIndex == -1)
            {
                var gm = JsonSerializer.Deserialize<L12GmCommand>(recorded.CommandJson, RankedRecoveryJson)
                    ?? throw new InvalidDataException("赛事 GM 命令载荷为空");
                outcome = engine.ReplayRecordedCommand(receivedUtc, () => engine.HandleGm(gm));
            }
            else
            {
                var command = JsonSerializer.Deserialize<L12Command>(recorded.CommandJson, RankedRecoveryJson)
                    ?? throw new InvalidDataException("排位命令载荷为空");
                outcome = engine.ReplayRecordedCommand(receivedUtc,
                    () => engine.Handle(recorded.PlayerIndex, command));
            }
            if (outcome.Accepted != recorded.Accepted
                || engine.State.Revision != recorded.Revision
                || !string.Equals(engine.ComputeStateHash(), recorded.StateHash, StringComparison.Ordinal))
                throw new InvalidDataException($"排位命令重放校验失败：{recorded.Sequence}");
        }
        var runtime = source.Runtime!;
        if (runtime.CommandSequence != expectedSequence
            || runtime.StateRevision != engine.State.Revision
            || !string.Equals(runtime.StateHash, engine.ComputeStateHash(), StringComparison.Ordinal))
            throw new InvalidDataException("排位运行快照与最后命令边界不一致");
        return engine;
    }

    private async Task FinalizeIncompatibleRankedAsync(L12RankedRecoverySource source, string reason)
    {
        var now = _utcNow();
        var runtime = source.Runtime;
        var reportedStarted = runtime?.StartedAt
            ?? (DateTimeOffset.TryParse(source.StartedUtc, out var parsed) ? parsed : now);
        // Recovery must still emit a deliverable invalidation when the wall clock moved backwards.
        // Keep the corrupt source untouched for audit, but do not manufacture a negative duration.
        var started = reportedStarted > now ? now : reportedStarted;
        var envelope = new L12RankedSettlementEnvelope(2, source.MatchId,
            source.AccountIds.ElementAtOrDefault(0) ?? string.Empty,
            source.AccountIds.ElementAtOrDefault(1) ?? string.Empty,
            source.Decks.ElementAtOrDefault(0)?.MasterId ?? string.Empty,
            source.Decks.ElementAtOrDefault(1)?.MasterId ?? string.Empty,
            null, started, now, runtime?.MeaningfulCommandCount ?? 0,
            "restore-incompatible", runtime?.IntegrityClientKeys.ElementAtOrDefault(0) ?? string.Empty,
            runtime?.IntegrityClientKeys.ElementAtOrDefault(1) ?? string.Empty, 0,
            runtime?.RankedBrowserKeys?.ElementAtOrDefault(0) ?? string.Empty,
            runtime?.RankedBrowserKeys?.ElementAtOrDefault(1) ?? string.Empty,
            source.SeasonId);
        await _recorder.FinalizeIncompatibleRankedAsync(source, envelope,
            $"排位恢复不兼容：{reason}");
    }

    private void RemoveRestoredRankedRoom(Room room)
    {
        WithdrawOpponentChatScopeLocked(room);
        ((ICollection<KeyValuePair<string, Room>>)_rooms)
            .Remove(new KeyValuePair<string, Room>(room.Code, room));
        foreach (var id in room.Sessions) _sessions.TryRemove(id, out _);
    }

    private async Task<(int Applied, int Failed)> DrainRankedSettlementOutboxAsync(string? matchId = null,
        bool includeApplied = false)
    {
        if (_platform is null) return (0, 0);
        var applied = 0;
        var failed = 0;
        var entries = includeApplied
            ? await _recorder.ListRankedSettlementReconciliationAsync()
            : matchId is not null ? await _recorder.PendingRankedSettlementForMatchAsync(matchId)
                : await _recorder.ListPendingRankedSettlementsAsync();
        var verified = includeApplied && matchId is null ? _platform.VerifyCleanRankedHistory(entries) : null;
        foreach (var item in entries
                     .Where(item => matchId is null || string.Equals(item.MatchId, matchId,
                         StringComparison.OrdinalIgnoreCase)))
        {
            // Avoid opening a separate SQLite writer to clear an already-null error.
            // Late errors remain visible to the final readiness check.
            if (verified?.Contains(item) == true) continue;
            if (item.LoadError is not null || item.Payload is null)
            {
                failed++;
                try
                {
                    await _recorder.QuarantineRankedSettlementAsync(item.MatchId, item.PayloadHash,
                        $"outbox-payload-invalid:{item.LoadError ?? "unknown"}");
                }
                catch (Exception quarantineError)
                {
                    L12Log.Error("roommanager-rankedpersistence", $"Ranked outbox quarantine ({item.MatchId}): {quarantineError.Message}");
                }
                continue;
            }
            try
            {
                var payload = item.Payload;
                if (item.Status == "applied")
                {
                    try
                    {
                        _platform.VerifyRankedSettlementApplied(payload);
                        await _recorder.ClearAppliedRankedSettlementErrorAsync(item.MatchId,
                            item.PayloadHash);
                        continue;
                    }
                    catch (Exception verificationError)
                    {
                        if (!_platform.CanReplayMissingRankedSettlement(payload, out var reason))
                            throw new InvalidOperationException(
                                $"已确认 outbox 与平台账本冲突：{reason}", verificationError);
                    }
                }
                var context = new L12RankedIntegrityContext(payload.StartedAt, payload.EndedAt,
                    payload.MeaningfulCommandCount, payload.ConclusionKind,
                    payload.FirstNetworkFingerprint, payload.SecondNetworkFingerprint,
                    payload.FinalRound, payload.FirstBrowserFingerprint,
                    payload.SecondBrowserFingerprint);
                if (payload.Winner is { } winner)
                    _platform.SettleRankedMatch(payload.MatchId, payload.FirstAccountId,
                        payload.SecondAccountId, winner, payload.FirstMasterId,
                        payload.SecondMasterId, context, payload.SeasonId);
                else if (L12GameEngine.IsRankedDrawConclusion(payload.ConclusionKind))
                    _platform.SettleRankedDrawMatch(payload.MatchId, payload.FirstAccountId,
                        payload.SecondAccountId, payload.FirstMasterId,
                        payload.SecondMasterId, context, payload.SeasonId);
                else
                    _platform.RecordInvalidRankedMatch(payload.MatchId, payload.FirstAccountId,
                        payload.SecondAccountId, payload.FirstMasterId, payload.SecondMasterId, context,
                        payload.SeasonId);
                _platform.VerifyRankedSettlementApplied(payload);
                if (string.Equals(payload.ConclusionKind, L12GameEngine.AgreedDrawConclusionKind,
                        StringComparison.OrdinalIgnoreCase))
                    _platform.FinalizeAgreedDrawFromSettlement(payload.MatchId, payload.EndedAt);
                if (item.Status == "pending")
                    await _recorder.MarkRankedSettlementAppliedAsync(item.MatchId, item.PayloadHash);
                else
                    await _recorder.ClearAppliedRankedSettlementErrorAsync(item.MatchId,
                        item.PayloadHash);
                applied++;
            }
            catch (Exception error)
            {
                failed++;
                try { await _recorder.RecordRankedSettlementFailureAsync(item.MatchId, error.Message); }
                catch (Exception recordError)
                {
                    L12Log.Error("roommanager-rankedpersistence", $"Ranked outbox failure record ({item.MatchId}): {recordError.Message}");
                }
                L12Log.Error("roommanager-rankedpersistence", $"Ranked outbox replay ({item.MatchId}): {error.Message}");
            }
        }
        return (applied, failed);
    }

    private async Task<(int Applied, int Failed)> DrainTournamentResultOutboxAsync(string? matchId = null)
    {
        if (_platform is null) return (0, 0);
        var applied = 0;
        var failed = 0;
        foreach (var item in (await _recorder.ListPendingTournamentResultsAsync())
                     .Where(item => matchId is null || item.MatchId == matchId))
        {
            try
            {
                _platform.RecordTournamentGameResult(item.TournamentId, item.TournamentMatchId,
                    item.MatchId, item.Winner);
                await _recorder.MarkTournamentResultAppliedAsync(item.MatchId);
                applied++;
            }
            catch (Exception error)
            {
                failed++;
                await _recorder.RecordTournamentResultFailureAsync(item.MatchId, error.Message);
            }
        }
        return (applied, failed);
    }

    private async Task<bool> ReloadRankedRoomFromRecorderAsync(Room room)
    {
        var matchId = room.Game?.State.MatchId;
        if (string.IsNullOrWhiteSpace(matchId))
        {
            WithdrawOpponentChatScopeLocked(room);
            return false;
        }
        var source = await _recorder.LoadActiveRankedMatchAsync(matchId);
        if (source is null || source.LoadError is not null || source.Runtime is null)
        {
            WithdrawOpponentChatScopeLocked(room);
            return false;
        }
        var engine = ReplayRankedEngine(source);
        _recorder.RegisterRecoveredEngine(engine);
        room.Game = engine;
        room.CommandSequence = source.Runtime.CommandSequence;
        room.StartedAt = source.Runtime.StartedAt;
        room.MeaningfulCommandCount = source.Runtime.MeaningfulCommandCount;
        room.CompletionRecorded = false;
        room.RankedResultReported = false;
        room.ProcessedActionRequests.Clear();
        room.ProcessedActionRequestOrder.Clear();
        foreach (var request in source.ProcessedRequests ?? [])
            room.RememberProcessedActionRequest(request.PlayerIndex, request.RequestId,
                request.Accepted, request.Error, request.Revision);
        room.Closed = false;
        RestoreRankedClock(room, source.Runtime);
        RefreshOpponentChatScopeLocked(room);
        return true;
    }

    private async Task<bool> TryReleasePersistedCompletedRankedRoomAsync(Room room)
    {
        if (!room.Closed || room.Game is not null || !room.CompletionRecorded
            || !string.Equals(room.Options.MatchModeId, "ranked", StringComparison.OrdinalIgnoreCase))
            return false;
        // A legacy process may already have detached the completed engine but retained its clock,
        // then frozen the lobby while trying to checkpoint a null game. Only repair that state when
        // the recorder confirms this room has no unfinished ranked match awaiting reconstruction.
        if (await _recorder.HasUnfinishedRankedMatchForRoomAsync(room.Code)) return false;
        room.RankedClock = null;
        room.Closed = false;
        return true;
    }

    private static JsonElement Property(JsonElement element, string pascal, string camel)
        => PropertyOrNull(element, pascal, camel)
           ?? throw new InvalidDataException($"缺少权威状态字段：{pascal}");

    private static JsonElement? PropertyOrNull(JsonElement element, string pascal, string camel)
        => element.TryGetProperty(pascal, out var value) || element.TryGetProperty(camel, out value)
            ? value : null;

    private static string HashStateJson(string json)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
}
