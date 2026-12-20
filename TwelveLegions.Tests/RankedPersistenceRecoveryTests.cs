using System.Text.Json;
using System.Text.Json.Nodes;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class RankedPersistenceRecoveryTests
{
    private static readonly JsonSerializerOptions WebJson = new(JsonSerializerDefaults.Web);

    private static string CommittedPlatformSnapshot(string databasePath)
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={databasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1;";
        return (string)command.ExecuteScalar()!;
    }

    [Theory]
    [InlineData("missing-runtime")]
    [InlineData("null-season")]
    [InlineData("blank-season")]
    [InlineData("other-season")]
    [InlineData("missing-match")]
    public async Task CutoverBlocksActiveInMemoryRankedGameWhenPersistenceOwnershipIsUnprovable(
        string corruption)
    {
        await using var fixture = await RankedFixture.CreateAsync($"cutover-{corruption}");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var command = connection.CreateCommand();
            command.CommandText = corruption switch
            {
                "missing-runtime" => "DELETE FROM ranked_match_runtime WHERE match_id=$match;",
                "null-season" => "UPDATE matches SET season_id=NULL WHERE match_id=$match;",
                "blank-season" => "UPDATE matches SET season_id='' WHERE match_id=$match;",
                "missing-match" => "DELETE FROM matches WHERE match_id=$match;",
                _ => "UPDATE matches SET season_id='other-season' WHERE match_id=$match;",
            };
            command.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        var readiness = await fixture.Manager.ExecuteRankedSeasonCutoverAsync(value => value);

        Assert.Equal(1, fixture.Manager.RuntimeStats().ActiveGameCount);
        Assert.True(readiness.ActiveMatches >= 1);
        Assert.False(readiness.Ready);
    }

    [Theory]
    [InlineData("healthy-tournament", 0)]
    [InlineData("tournament-missing-runtime", 0)]
    [InlineData("tournament-room-mismatch", 1)]
    [InlineData("unknown-mode", 1)]
    [InlineData("orphan-runtime", 1)]
    public async Task CutoverUsesAuthoritativeModeWithoutCouplingHealthyTournamentRuntime(
        string scenario, int expectedActive)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-cutover-mode-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        await using var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
        try
        {
            await recorder.InitializeAsync();
            await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                $"Data Source={Path.Combine(directory, "matches.db")}");
            await connection.OpenAsync();
            var orphan = scenario == "orphan-runtime";
            var missingRuntime = scenario == "tournament-missing-runtime";
            if (orphan)
            {
                var disableForeignKeys = connection.CreateCommand();
                disableForeignKeys.CommandText = "PRAGMA foreign_keys=OFF;";
                await disableForeignKeys.ExecuteNonQueryAsync();
            }
            if (!orphan)
            {
                var match = connection.CreateCommand();
                match.CommandText = """
                    INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                        started_utc,mode_id,season_id)
                    VALUES($match,'TOUR01',1,'a','b','a','b',$started,$mode,'S01');
                    """;
                match.Parameters.AddWithValue("$match", scenario);
                match.Parameters.AddWithValue("$started", DateTimeOffset.UtcNow.ToString("O"));
                match.Parameters.AddWithValue("$mode", scenario == "unknown-mode" ? "mystery" : "tournament");
                Assert.Equal(1, await match.ExecuteNonQueryAsync());
            }
            if (!missingRuntime)
            {
                var runtime = connection.CreateCommand();
                runtime.CommandText = """
                    INSERT INTO ranked_match_runtime(match_id,room_code,status,checkpoint_json,
                        checkpoint_hash,checkpoint_generation,updated_utc)
                    VALUES($match,$room,'active','{}','hash',1,$updated);
                    """;
                runtime.Parameters.AddWithValue("$match", scenario);
                runtime.Parameters.AddWithValue("$room",
                    scenario == "tournament-room-mismatch" ? "WRONG1" : "TOUR01");
                runtime.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
                Assert.Equal(1, await runtime.ExecuteNonQueryAsync());
            }

            var readiness = await recorder.RankedSeasonCutoverReadinessAsync("S01");

            Assert.Equal(expectedActive, readiness.ActiveMatches);
            Assert.Equal(expectedActive == 0, readiness.Ready);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await DeleteTestDirectoryAsync(directory);
        }
    }

    [Theory]
    [InlineData("mystery", false, 1)]
    [InlineData("", false, 1)]
    [InlineData("mystery", true, 0)]
    [InlineData("tournament", false, 0)]
    [InlineData("friendly", false, 0)]
    [InlineData("ranked", false, 1)]
    public async Task CutoverFailsClosedForUnknownUnfinishedModeWithoutRuntime(
        string mode, bool completed, int expectedActive)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-cutover-unknown-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        await using var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
        try
        {
            await recorder.InitializeAsync();
            await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                $"Data Source={Path.Combine(directory, "matches.db")}");
            await connection.OpenAsync();
            var match = connection.CreateCommand();
            match.CommandText = """
                INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                    started_utc,ended_utc,mode_id,season_id)
                VALUES('unknown-no-runtime','MODE01',1,'a','b','a','b',$started,$ended,$mode,'S01');
                """;
            match.Parameters.AddWithValue("$started", DateTimeOffset.UtcNow.ToString("O"));
            match.Parameters.AddWithValue("$ended", completed
                ? DateTimeOffset.UtcNow.ToString("O")
                : DBNull.Value);
            match.Parameters.AddWithValue("$mode", mode);
            Assert.Equal(1, await match.ExecuteNonQueryAsync());

            var readiness = await recorder.RankedSeasonCutoverReadinessAsync("S01");

            Assert.Equal(expectedActive, readiness.ActiveMatches);
            Assert.Equal(expectedActive == 0, readiness.Ready);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await DeleteTestDirectoryAsync(directory);
        }
    }

    [Fact]
    public async Task CutoverRechecksDurableStateImmediatelyBeforeActivation()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-cutover-recheck-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        MatchRecorder? recorder = null;
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
            var platform = new L12PlatformStore(Path.Combine(directory, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            var matchPath = Path.Combine(directory, "matches.db");
            recorder = new MatchRecorder(matchPath);
            await recorder.InitializeAsync();
            var manager = new L12RoomManager(catalog, recorder, platform);
            manager.RankedSeasonCutoverFinalCheckInjector = async () =>
            {
                await using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                    $"Data Source={matchPath}");
                await connection.OpenAsync();
                var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                        started_utc,mode_id,season_id)
                    VALUES('cutover-race','RACE01',1,'a','b','a','b',$started,'ranked',NULL);
                    """;
                command.Parameters.AddWithValue("$started", DateTimeOffset.UtcNow.ToString("O"));
                Assert.Equal(1, await command.ExecuteNonQueryAsync());
            };

            var activated = false;
            var readiness = await manager.ExecuteRankedSeasonCutoverAsync(value =>
            {
                activated = value.Ready;
                return value;
            });

            Assert.False(activated);
            Assert.Equal(1, readiness.ActiveMatches);
            Assert.False(readiness.Ready);
        }
        finally
        {
            if (recorder is not null) await recorder.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await DeleteTestDirectoryAsync(directory);
        }
    }

    [Fact]
    public async Task RestartRestoresRankedSeatPromptAndClockBeforeReconnectBoundary()
    {
        await using var fixture = await RankedFixture.CreateAsync("restart-before-boundary");
        var durableClock = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(59);

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);

        var result = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(1, result.Restored);
        Assert.Equal(0, result.Invalidated);

        var replacement = Guid.NewGuid();
        var promptOwner = fixture.InitialState.GetProperty("you").GetInt32();
        var promptAccount = promptOwner == 0 ? fixture.First : fixture.Second;
        var claim = JsonSerializer.SerializeToElement(await restored.ConnectAsync(replacement,
            promptAccount.Id, promptAccount.Username), WebJson);
        Assert.True(claim.GetProperty("recovered").GetBoolean());
        Assert.Equal(fixture.RoomCode, claim.GetProperty("roomCode").GetString());

        var recovery = await restored.RecoveryStateWithAckAsync(replacement, recovered: true);
        var payloads = recovery.Where(message => message.SessionId == replacement).Select(MessageJson).ToArray();
        var state = payloads.Single(payload => payload.GetProperty("type").GetString() == "gameState");
        Assert.Equal(fixture.MatchId, state.GetProperty("state").GetProperty("matchId").GetString());
        Assert.NotEmpty(state.GetProperty("state").GetProperty("prompts").EnumerateArray());
        var clock = state.GetProperty("rankedClock").GetProperty("players").EnumerateArray().ToArray();
        for (var player = 0; player < 2; player++)
        {
            var restoredPlayer = clock.Single(item => item.GetProperty("playerIndex").GetInt32() == player);
            Assert.Equal(durableClock.TotalRemainingMs[player],
                restoredPlayer.GetProperty("totalRemainingMs").GetInt64());
            Assert.Equal(durableClock.OperationRemainingMs[player],
                restoredPlayer.GetProperty("operationRemainingMs").GetInt64());
        }
        Assert.True(clock.Single(player => player.GetProperty("playerIndex").GetInt32() == promptOwner)
            .GetProperty("connected").GetBoolean());
        Assert.InRange(clock.Single(player => player.GetProperty("playerIndex").GetInt32() == 1 - promptOwner)
            .GetProperty("reconnectRemainingMs").GetInt64(), 1, 1_000);
        Assert.True(payloads.Single(payload => payload.GetProperty("type").GetString() == "recoveryComplete")
            .GetProperty("rankedClockRestored").GetBoolean());
    }

    [Fact]
    public async Task RestartAtReconnectBoundaryInvalidatesBothDisconnectedSeatsBeforeClaim()
    {
        await using var fixture = await RankedFixture.CreateAsync("restart-at-boundary");
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);

        var result = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(0, result.Restored);
        Assert.Equal(1, result.Invalidated);
        var match = Assert.IsType<L12MatchDetail>(await restoredRecorder.GetMatchAsync(fixture.MatchId));
        Assert.NotNull(match.Match.EndedUtc);
        Assert.Null(match.Match.Winner);
        Assert.Null(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        var admin = restoredPlatform.Login("Admin", "L12master").Account!;
        var audit = Assert.Single(restoredPlatform.RankedIntegrityAudits(admin, matchId: fixture.MatchId));
        Assert.Equal("both-disconnect-timeout", audit.ConclusionKind);
    }

    [Fact]
    public async Task RankedCommandAppendFailureDoesNotExposeUncommittedEngineMutation()
    {
        await using var fixture = await RankedFixture.CreateAsync("command-rollback");
        var prompt = fixture.InitialState.GetProperty("prompts").EnumerateArray().Single();
        var owner = prompt.GetProperty("playerIndex").GetInt32();
        var session = owner == 0 ? fixture.FirstSession : fixture.SecondSession;
        var failedOnce = false;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (!failedOnce && stage == "before-ranked-command-commit")
            {
                failedOnce = true;
                throw new IOException("injected command commit failure");
            }
        };
        var command = JsonSerializer.SerializeToElement(new
        {
            type = "resolvePrompt",
            promptId = prompt.GetProperty("promptId").GetString(),
            choice = "first",
        }, WebJson);

        var rejected = await fixture.Manager.HandleActionAsync(session, command);

        Assert.Contains(rejected.Select(MessageJson), payload =>
            payload.GetProperty("type").GetString() == "actionRejected");
        var recorded = Assert.IsType<L12MatchDetail>(await fixture.Recorder.GetMatchAsync(fixture.MatchId));
        Assert.Empty(recorded.Commands);
        var recovery = await fixture.Manager.RecoveryStateWithAckAsync(session);
        var state = recovery.Where(message => message.SessionId == session).Select(MessageJson)
            .Single(payload => payload.GetProperty("type").GetString() == "gameState")
            .GetProperty("state");
        Assert.Equal(fixture.InitialState.GetProperty("revision").GetInt64(),
            state.GetProperty("revision").GetInt64());
        Assert.Equal(prompt.GetProperty("promptId").GetString(),
            state.GetProperty("prompts").EnumerateArray().Single()
                .GetProperty("promptId").GetString());
    }

    [Fact]
    public async Task SimultaneousDeckExhaustionSettlesBothRankedSeatsAsDraw()
    {
        await using var fixture = await RankedFixture.CreateAsync("rule-draw");
        var room = RuntimeRoom(fixture.Manager, fixture.RoomCode);
        var game = Assert.IsType<L12GameEngine>(room.GetType().GetProperty("Game")!.GetValue(room));
        var state = game.State;
        state.PendingPrompts.Clear();
        state.Phase = L12Phase.Main;
        state.ActivePlayer = fixture.ActingPlayer;
        state.Round = 2;
        state.TurnSerial = 7;
        state.DisasterValue = 9;
        state.DisasterDeck.Clear();
        state.DisasterDeck.Add(new L12CardInstance
        {
            CardId = "S01-DS09", InstanceId = "ranked-ragnarok", Name = "诸神黄昏",
            CardType = "disaster", Faction = "neutral",
        });
        foreach (var player in state.Players)
        {
            player.Hand.Clear();
            player.Library.Clear();
        }

        var messages = await fixture.Manager.HandleActionAsync(fixture.SessionFor(fixture.ActingPlayer),
            JsonSerializer.SerializeToElement(new { type = "endTurn" }, WebJson));
        Assert.DoesNotContain(messages.Select(MessageJson), payload =>
            payload.GetProperty("type").GetString() == "actionRejected");
        Assert.True(state.EndedByRuleDraw);
        Assert.False(state.EndedByAgreedDraw);
        Assert.Equal(0, await fixture.Recorder.CountPendingRankedSettlementsAsync());
        foreach (var seat in new[] { fixture.First.Id, fixture.Second.Id })
        {
            var settlement = Assert.IsType<L12RankedSettlementView>(
                fixture.Platform.RankedSettlement(fixture.MatchId, seat));
            Assert.Equal("draw", settlement.Outcome);
            Assert.Equal(0, settlement.Delta);
            Assert.Equal(settlement.Before, settlement.After);
        }
        var analytics = await fixture.Recorder.ListCardAnalyticsAsync(new L12CardAnalyticsQuery(MinimumSampleSize: 1));
        Assert.Equal(1, analytics.Summary.Outcomes!.Draws);
        Assert.Equal(0, analytics.Summary.Outcomes.Invalid);
        var completed = await fixture.Recorder.ListAdminMatchesAsync(new L12AdminMatchQuery(Status: "completed"));
        var summary = Assert.Single(completed.Items);
        Assert.Equal("draw", summary.OutcomeReason);
        Assert.All(summary.Players, player => Assert.Equal("draw", player.Result));
        Assert.Empty((await fixture.Recorder.ListAdminMatchesAsync(new L12AdminMatchQuery(Status: "invalid"))).Items);
    }

    [Fact]
    public async Task GameOverEventFinalRecordRuntimeAndOutboxCommitAtomically()
    {
        await using var fixture = await RankedFixture.CreateAsync("atomic-gameover");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        var failedOnce = false;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (!failedOnce && stage == "before-ranked-final-commit")
            {
                failedOnce = true;
                throw new IOException("injected final commit failure");
            }
        };

        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        var notEnded = Assert.IsType<L12MatchDetail>(await fixture.Recorder.GetMatchAsync(fixture.MatchId));
        Assert.Null(notEnded.Match.EndedUtc);
        Assert.DoesNotContain(notEnded.Commands, item =>
            item.Command.GetProperty("type").GetString() == "authorityConclusion");
        Assert.Equal(0, await fixture.Recorder.CountPendingRankedSettlementsAsync());
        Assert.Null(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.First.Id));

        fixture.Recorder.StorageFailureInjector = null;
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        var ended = Assert.IsType<L12MatchDetail>(await fixture.Recorder.GetMatchAsync(fixture.MatchId));
        Assert.NotNull(ended.Match.EndedUtc);
        Assert.Single(ended.Commands, item =>
            item.Command.GetProperty("type").GetString() == "authorityConclusion");
        Assert.Equal(0, await fixture.Recorder.CountPendingRankedSettlementsAsync());
        Assert.NotNull(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.Second.Id));
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var read = connection.CreateCommand();
            read.CommandText = "SELECT payload_json FROM ranked_settlement_outbox WHERE match_id=$match;";
            read.Parameters.AddWithValue("$match", fixture.MatchId);
            var legacyPayload = JsonNode.Parse((string)(await read.ExecuteScalarAsync())!)!.AsObject();
            legacyPayload.Remove("FinalRound");
            legacyPayload.Remove("finalRound");
            var legacyJson = legacyPayload.ToJsonString();
            var legacyHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(legacyJson)))
                .ToLowerInvariant();
            var update = connection.CreateCommand();
            update.CommandText = "UPDATE ranked_settlement_outbox SET payload_json=$json,payload_hash=$hash WHERE match_id=$match;";
            update.Parameters.AddWithValue("$json", legacyJson);
            update.Parameters.AddWithValue("$hash", legacyHash);
            update.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }
        var titleFact = Assert.Single(await fixture.Recorder.ListRankedMasterTitleFactsAsync(
            fixture.Clock.UtcNow), item => item.MatchId == fixture.MatchId);
        Assert.Equal("disconnect-timeout", titleFact.ConclusionKind);
        Assert.Equal(fixture.InitialState.GetProperty("round").GetInt32(), titleFact.FinalRound);
        Assert.True(titleFact.FinalRound > 0);
        Assert.Equal(fixture.First.Id, titleFact.FirstAccountId);
        Assert.Equal(fixture.Second.Id, titleFact.SecondAccountId);
    }

    [Fact]
    public async Task PendingSettlementReplaysAfterPlatformCommitOrOutboxAckFailureExactlyOnce()
    {
        await using var fixture = await RankedFixture.CreateAsync("outbox-replay");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        var ackFailed = false;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (!ackFailed && stage == "before-ranked-outbox-ack")
            {
                ackFailed = true;
                throw new IOException("injected outbox ack failure");
            }
        };

        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        Assert.Equal(1, await fixture.Recorder.CountPendingRankedSettlementsAsync());
        Assert.NotNull(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.Second.Id));

        fixture.Recorder.StorageFailureInjector = null;
        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);
        var result = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, result.SettlementsApplied);
        Assert.Equal(0, result.Restored);
        Assert.Equal(0, await restoredRecorder.CountPendingRankedSettlementsAsync());
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.Second.Id));
    }

    [Fact]
    public async Task FriendlyMatchNeverCreatesRankedRuntimeOrOutbox()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-friendly-runtime-{Guid.NewGuid():N}");
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
            var game = new L12GameEngine(catalog, "friendly-no-runtime", "FRIEND", 991,
                ["甲", "乙"], [0, 1], skipPreparation: true);
            await using var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
            await recorder.InitializeAsync();
            await recorder.StartAsync(game, "friendly", decks: [catalog.DeckAt(0), catalog.DeckAt(1)]);
            Assert.Equal(0, await recorder.CountActiveRankedRuntimesAsync());
            Assert.Equal(0, await recorder.CountPendingRankedSettlementsAsync());
        }
        finally
        {
            await DeleteTestDirectoryAsync(directory);
        }
    }

    [Fact]
    public async Task RuntimeCheckpointIgnoresControlledOutOfOrderStaleWrite()
    {
        await using var fixture = await RankedFixture.CreateAsync("stale-checkpoint");
        var original = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId));
        var newerTotals = original.TotalRemainingMs.ToArray();
        newerTotals[0] -= 2_000;
        var newer = original with
        {
            CheckpointGeneration = original.CheckpointGeneration + 2,
            TotalRemainingMs = newerTotals,
            UpdatedAt = original.UpdatedAt.AddSeconds(2),
        };
        var staleTotals = original.TotalRemainingMs.ToArray();
        staleTotals[0] -= 1_000;
        var stale = original with
        {
            CheckpointGeneration = original.CheckpointGeneration + 1,
            TotalRemainingMs = staleTotals,
            UpdatedAt = original.UpdatedAt.AddSeconds(1),
        };

        await fixture.Recorder.PersistRankedRuntimeBatchAsync([newer]);
        await fixture.Recorder.PersistRankedRuntimeBatchAsync([stale]);

        var actual = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId));
        Assert.Equal(newer.CheckpointGeneration, actual.CheckpointGeneration);
        Assert.Equal(newerTotals[0], actual.TotalRemainingMs[0]);
    }

    [Fact]
    public async Task WatchdogPersistsMultipleRoomsInOneAtomicCheckpointBatch()
    {
        await using var fixture = await RankedFixture.CreateAsync("clock-batch");
        var second = await fixture.CreateAdditionalMatchAsync("clock-batch-second");
        var beforeFirst = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId));
        var beforeSecond = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(second.MatchId));
        fixture.Clock.UtcNow += TimeSpan.FromSeconds(1);
        var injected = 0;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-ranked-runtime-batch-commit")
            {
                injected++;
                throw new IOException("injected runtime batch failure");
            }
        };

        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        Assert.Equal(1, injected);
        Assert.Equal(beforeFirst.CheckpointGeneration,
            (await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId))!.CheckpointGeneration);
        Assert.Equal(beforeSecond.CheckpointGeneration,
            (await fixture.Recorder.GetRankedRuntimeCheckpointAsync(second.MatchId))!.CheckpointGeneration);

        fixture.Recorder.StorageFailureInjector = null;
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        Assert.True((await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId))!
            .CheckpointGeneration > beforeFirst.CheckpointGeneration);
        Assert.True((await fixture.Recorder.GetRankedRuntimeCheckpointAsync(second.MatchId))!
            .CheckpointGeneration > beforeSecond.CheckpointGeneration);
    }

    [Fact]
    public async Task PlatformCommitFailureRollsBackAndPendingOutboxReplaysOnceBeforeLegacyImport()
    {
        await using var fixture = await RankedFixture.CreateAsync("platform-rollback");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        fixture.Platform.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("injected platform commit failure");
        };

        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        Assert.Equal(1, await fixture.Recorder.CountPendingRankedSettlementsAsync());
        var pending = Assert.Single(await fixture.Recorder.ListPendingRankedSettlementsAsync());
        Assert.Equal(2, pending.Payload!.Version);
        Assert.Equal(fixture.Platform.CaptureOperationsPolicy().Season.Id, pending.Payload.SeasonId);
        Assert.Null(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.Null(fixture.Platform.RankedSettlement(fixture.MatchId, fixture.Second.Id));
        Assert.Empty(await fixture.Recorder.ListRankingMatchesAsync());

        fixture.Platform.StorageFailureInjector = null;
        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);
        var recovery = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, recovery.SettlementsApplied);
        Assert.Equal(0, await restoredRecorder.CountPendingRankedSettlementsAsync());
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.Second.Id));
        Assert.Empty(await restoredRecorder.ListRankingMatchesAsync());
        Assert.Equal(fixture.MatchId, Assert.Single(await restoredRecorder.ListRankedAnalyticsMatchesAsync()).MatchId);
        Assert.Equal(0, restoredPlatform.ImportRankedMasterHistory(
            await restoredRecorder.ListRankingMatchesAsync()));
    }

    [Fact]
    public async Task LegacyV1OutboxUsesRecordedMatchSeasonAsAuthoritativeFallback()
    {
        await using var fixture = await RankedFixture.CreateAsync("outbox-v1-season-fallback");
        fixture.Platform.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("hold settlement");
        };
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var read = connection.CreateCommand();
            read.CommandText = "SELECT payload_json FROM ranked_settlement_outbox WHERE match_id=$match;";
            read.Parameters.AddWithValue("$match", fixture.MatchId);
            var payload = JsonNode.Parse((string)(await read.ExecuteScalarAsync())!)!.AsObject();
            payload["Version"] = 1;
            payload.Remove("SeasonId");
            var json = payload.ToJsonString();
            var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
            var update = connection.CreateCommand();
            update.CommandText = """
                UPDATE ranked_settlement_outbox SET payload_json=$json,payload_hash=$hash
                WHERE match_id=$match;
                """;
            update.Parameters.AddWithValue("$json", json);
            update.Parameters.AddWithValue("$hash", hash);
            update.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        var loaded = Assert.Single(await fixture.Recorder.ListPendingRankedSettlementsAsync());
        Assert.Equal(1, loaded.Payload!.Version);
        Assert.Equal(fixture.Platform.CaptureOperationsPolicy().Season.Id, loaded.Payload.SeasonId);

        fixture.Platform.StorageFailureInjector = null;
        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);
        var recovery = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(1, recovery.SettlementsApplied);
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
    }

    [Fact]
    public async Task CorruptOutboxIsQuarantinedWithoutBlockingNextValidSettlement()
    {
        await using var fixture = await RankedFixture.CreateAsync("outbox-quarantine");
        var second = await fixture.CreateAdditionalMatchAsync("outbox-quarantine-second");
        fixture.Platform.StorageFailureInjector = stage =>
        {
            if (stage == "before-commit") throw new IOException("hold all settlement outboxes");
        };
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Manager.Disconnect(second.SessionFor(second.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        Assert.Equal(2, await fixture.Recorder.CountPendingRankedSettlementsAsync());

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var corrupt = connection.CreateCommand();
            corrupt.CommandText = """
                UPDATE ranked_settlement_outbox SET payload_json='{not-json'
                WHERE match_id=$match;
                """;
            corrupt.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await corrupt.ExecuteNonQueryAsync());
        }

        fixture.Platform.StorageFailureInjector = null;
        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);
        var recovery = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, recovery.SettlementsApplied);
        Assert.Equal(1, recovery.Failed);
        Assert.Equal(1, await restoredRecorder.CountQuarantinedRankedSettlementsAsync());
        Assert.Equal(0, await restoredRecorder.CountPendingRankedSettlementsAsync());
        var readiness = await restoredRecorder.RankedSeasonCutoverReadinessAsync(
            restoredPlatform.CaptureOperationsPolicy().Season.Id);
        Assert.Equal(1, readiness.QuarantinedSettlements);
        Assert.False(readiness.Ready);
        Assert.Null(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(restoredPlatform.RankedSettlement(second.MatchId, second.First.Id));
        Assert.NotNull(restoredPlatform.RankedSettlement(second.MatchId, second.Second.Id));
    }

    [Fact]
    public async Task AppliedOutboxRepairsOlderPlatformSnapshotWhenNoLaterSettlementDependsOnIt()
    {
        await using var fixture = await RankedFixture.CreateAsync("applied-reconcile");
        var oldPlatformJson = CommittedPlatformSnapshot(fixture.PlatformDbPath);
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        Assert.Equal(0, await fixture.Recorder.CountPendingRankedSettlementsAsync());

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { fixture.PlatformDbPath, fixture.PlatformDbPath + "-wal",
                     fixture.PlatformDbPath + "-shm" })
            if (File.Exists(path)) File.Delete(path);
        File.WriteAllText(fixture.PlatformPath, oldPlatformJson);
        var restoredPlatform = fixture.ReloadPlatform();
        Assert.Null(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);

        var recovery = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, recovery.SettlementsApplied);
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.First.Id));
        Assert.NotNull(restoredPlatform.RankedSettlement(fixture.MatchId, fixture.Second.Id));
    }

    [Fact]
    public async Task AppliedOutboxReconciliationFailureIsDurableAndSuccessfulVerifyClearsError()
    {
        await using var fixture = await RankedFixture.CreateAsync("applied-reconcile-diagnostic");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        await fixture.Recorder.RecordRankedSettlementFailureAsync(fixture.MatchId,
            "injected applied reconciliation conflict");

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var read = connection.CreateCommand();
            read.CommandText = """
                SELECT status,attempts,last_error FROM ranked_settlement_outbox WHERE match_id=$match;
                """;
            read.Parameters.AddWithValue("$match", fixture.MatchId);
            await using var row = await read.ExecuteReaderAsync();
            Assert.True(await row.ReadAsync());
            Assert.Equal("applied", row.GetString(0));
            Assert.Equal(1, row.GetInt32(1));
            Assert.Contains("injected applied", row.GetString(2));
        }

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder,
            fixture.ReloadPlatform(), () => fixture.Clock.UtcNow);
        var recovery = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(0, recovery.Failed);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var read = connection.CreateCommand();
            read.CommandText = """
                SELECT attempts,last_error FROM ranked_settlement_outbox WHERE match_id=$match;
                """;
            read.Parameters.AddWithValue("$match", fixture.MatchId);
            await using var row = await read.ExecuteReaderAsync();
            Assert.True(await row.ReadAsync());
            Assert.Equal(1, row.GetInt32(0));
            Assert.True(row.IsDBNull(1));
        }
    }

    [Fact]
    public async Task BlankAppliedOutboxErrorDoesNotBlockSeasonCutoverReadiness()
    {
        await using var fixture = await RankedFixture.CreateAsync("blank-applied-error-readiness");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        Assert.Equal(0, await fixture.Recorder.CountPendingRankedSettlementsAsync());

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var update = connection.CreateCommand();
            update.CommandText = "UPDATE ranked_settlement_outbox SET last_error='' WHERE match_id=$match;";
            update.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        var readiness = await fixture.Recorder.RankedSeasonCutoverReadinessAsync("S01");

        Assert.Equal(0, readiness.ActiveMatches);
        Assert.Equal(0, readiness.PendingSettlements);
        Assert.Equal(0, readiness.AppliedReconciliationFailures);
        Assert.Equal(0, readiness.QuarantinedSettlements);
        Assert.True(readiness.Ready);
    }

    [Fact]
    public async Task FrozenRoomRebuildsFromRecorderAndUnfreezesOnlyAfterReconnectCheckpointCommits()
    {
        await using var fixture = await RankedFixture.CreateAsync("frozen-reconnect");
        var prompt = fixture.InitialState.GetProperty("prompts").EnumerateArray().Single();
        var owner = prompt.GetProperty("playerIndex").GetInt32();
        var oldSession = fixture.SessionFor(owner);
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-ranked-runtime-batch-commit")
                throw new IOException("injected disconnect checkpoint failure");
        };
        fixture.Manager.Disconnect(oldSession);

        var account = owner == 0 ? fixture.First : fixture.Second;
        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Manager.ConnectAsync(
            Guid.NewGuid(), account.Id, account.Username));
        fixture.Recorder.StorageFailureInjector = null;
        var replacement = Guid.NewGuid();
        var claim = await fixture.Manager.ConnectAsync(replacement, account.Id, account.Username);
        Assert.True(claim.Recovered);
        var command = JsonSerializer.SerializeToElement(new
        {
            type = "resolvePrompt",
            promptId = prompt.GetProperty("promptId").GetString(),
            choice = "first",
        }, WebJson);

        var messages = await fixture.Manager.HandleActionAsync(replacement, command);

        Assert.DoesNotContain(messages.Select(MessageJson), payload =>
            payload.GetProperty("type").GetString() == "actionRejected");
        Assert.Single((await fixture.Recorder.GetMatchAsync(fixture.MatchId))!.Commands);
    }

    [Fact]
    public async Task CompletedRankedRoomKeepsSettlementAndReconnectsWithoutPersistingActiveRuntime()
    {
        await using var fixture = await RankedFixture.CreateAsync("completed-room-reconnect");
        var completed = await fixture.Manager.HandleActionAsync(fixture.FirstSession,
            JsonSerializer.SerializeToElement(new { type = "surrender" }, WebJson));
        Assert.Contains(completed.Select(MessageJson), payload => payload.GetProperty("type").GetString() == "gameState"
            && payload.GetProperty("state").GetProperty("phase").GetString() == "GameOver");
        Assert.NotNull((await fixture.Recorder.GetMatchAsync(fixture.MatchId))!.Match.EndedUtc);
        Assert.Equal(0, await fixture.Recorder.CountActiveRankedRuntimesAsync());

        var lobby = await fixture.Manager.SetReadyAsync(fixture.FirstSession, false);
        Assert.Contains(lobby.Select(MessageJson), payload => payload.GetProperty("type").GetString() == "error");
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-ranked-runtime-batch-commit")
                throw new IOException("completed room must not persist an active runtime");
        };

        fixture.Manager.Disconnect(fixture.FirstSession);
        var replacement = Guid.NewGuid();
        var claim = await fixture.Manager.ConnectAsync(replacement, fixture.First.Id, fixture.First.Username);

        Assert.True(claim.Recovered);
        Assert.Equal(fixture.RoomCode, claim.RoomCode);
        var recovery = (await fixture.Manager.RecoveryStateWithAckAsync(replacement))
            .Where(message => message.SessionId == replacement).Select(MessageJson).ToArray();
        Assert.Contains(recovery, payload => payload.GetProperty("type").GetString() == "roomState");
        Assert.Contains(recovery, payload => payload.GetProperty("type").GetString() == "gameState"
            && payload.GetProperty("state").GetProperty("phase").GetString() == "GameOver");
        Assert.Equal(0, await fixture.Recorder.CountActiveRankedRuntimesAsync());
    }

    [Fact]
    public async Task CompletedRankedRoomCanFenceItsOldSocketWithoutANullGameCheckpoint()
    {
        await using var fixture = await RankedFixture.CreateAsync("completed-room-fenced-reconnect");
        await fixture.Manager.HandleActionAsync(fixture.FirstSession,
            JsonSerializer.SerializeToElement(new { type = "surrender" }, WebJson));
        await fixture.Manager.SetReadyAsync(fixture.FirstSession, false);
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-ranked-runtime-batch-commit")
                throw new IOException("completed room must not persist an active runtime");
        };

        var replacement = Guid.NewGuid();
        var claim = await fixture.Manager.ConnectAsync(replacement, fixture.First.Id, fixture.First.Username);

        Assert.True(claim.Recovered);
        Assert.Equal(fixture.RoomCode, claim.RoomCode);
        Assert.Equal("fenced-active-room-session", claim.ClaimDecision);
    }

    [Fact]
    public async Task LegacyClosedCompletedRankedLobbyReopensOnlyAfterItsDurableMatchIsFinished()
    {
        await using var fixture = await RankedFixture.CreateAsync("legacy-completed-lobby");
        var room = RuntimeRoom(fixture.Manager, fixture.RoomCode);
        var roomType = room.GetType();
        var clockProperty = roomType.GetProperty("RankedClock")!;
        var closedProperty = roomType.GetProperty("Closed")!;
        var legacyClock = clockProperty.GetValue(room);
        Assert.NotNull(legacyClock);
        Assert.Equal(clockProperty.PropertyType, legacyClock.GetType());
        await fixture.Manager.HandleActionAsync(fixture.FirstSession,
            JsonSerializer.SerializeToElement(new { type = "surrender" }, WebJson));
        // New clients cannot reset a result room. Build the old engine-less residue explicitly.
        roomType.GetProperty("Game")!.SetValue(room, null);
        clockProperty.SetValue(room, null);
        Assert.Null(clockProperty.GetValue(room));

        // Recreate the exact legacy in-memory residue: completion was durably committed, but the
        // old process retained its ranked clock and froze the now engine-less lobby on disconnect.
        clockProperty.SetValue(room, legacyClock);
        closedProperty.SetValue(room, true);
        Assert.False(await fixture.Recorder.HasUnfinishedRankedMatchForRoomAsync(fixture.RoomCode));

        var replacement = Guid.NewGuid();
        var claim = await fixture.Manager.ConnectAsync(replacement, fixture.First.Id, fixture.First.Username);

        Assert.True(claim.Recovered);
        Assert.Equal(fixture.RoomCode, claim.RoomCode);
        Assert.False((bool)closedProperty.GetValue(room)!);
        Assert.Null(clockProperty.GetValue(room));
    }

    [Fact]
    public async Task LegacyCompletedLobbyRepairDoesNotBypassAnUnfinishedRankedRecord()
    {
        await using var fixture = await RankedFixture.CreateAsync("legacy-lobby-active-record");
        var room = RuntimeRoom(fixture.Manager, fixture.RoomCode);
        var roomType = room.GetType();
        var clockProperty = roomType.GetProperty("RankedClock")!;
        var closedProperty = roomType.GetProperty("Closed")!;
        var legacyClock = clockProperty.GetValue(room);
        Assert.NotNull(legacyClock);
        Assert.Equal(clockProperty.PropertyType, legacyClock.GetType());
        await fixture.Manager.HandleActionAsync(fixture.FirstSession,
            JsonSerializer.SerializeToElement(new { type = "surrender" }, WebJson));
        await fixture.Manager.SetReadyAsync(fixture.FirstSession, false);
        var unfinished = await fixture.CreateAdditionalMatchAsync("legacy-lobby-unfinished");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var move = connection.CreateCommand();
            move.CommandText = "UPDATE matches SET room_code=$room WHERE match_id=$match;";
            move.Parameters.AddWithValue("$room", fixture.RoomCode);
            move.Parameters.AddWithValue("$match", unfinished.MatchId);
            Assert.Equal(1, await move.ExecuteNonQueryAsync());
        }
        clockProperty.SetValue(room, legacyClock);
        closedProperty.SetValue(room, true);
        Assert.True(await fixture.Recorder.HasUnfinishedRankedMatchForRoomAsync(fixture.RoomCode));

        await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Manager.ConnectAsync(
            Guid.NewGuid(), fixture.First.Id, fixture.First.Username));

        Assert.True((bool)closedProperty.GetValue(room)!);
    }

    [Fact]
    public async Task TargetedRankedRecoveryDoesNotLoadAnUnrelatedActiveMatch()
    {
        await using var fixture = await RankedFixture.CreateAsync("targeted-recovery");
        var unrelated = await fixture.CreateAdditionalMatchAsync("targeted-recovery-unrelated");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var corrupt = connection.CreateCommand();
            corrupt.CommandText = "UPDATE matches SET initial_state_json=$invalid WHERE match_id=$match;";
            corrupt.Parameters.AddWithValue("$invalid", "{unrelated-invalid-state");
            corrupt.Parameters.AddWithValue("$match", unrelated.MatchId);
            Assert.Equal(1, await corrupt.ExecuteNonQueryAsync());
        }

        var source = Assert.IsType<L12RankedRecoverySource>(
            await fixture.Recorder.LoadActiveRankedMatchAsync(fixture.MatchId));

        Assert.Equal(fixture.MatchId, source.MatchId);
        Assert.Null(source.LoadError);
    }

    [Fact]
    public async Task RankedRecoveryReplaysOrdinaryCommandsWithoutMaterializingStoredFullStates()
    {
        await using var fixture = await RankedFixture.CreateAsync("lightweight-events");
        var prompt = fixture.InitialState.GetProperty("prompts").EnumerateArray().Single();
        var owner = prompt.GetProperty("playerIndex").GetInt32();
        var accepted = await fixture.Manager.HandleActionAsync(fixture.SessionFor(owner),
            JsonSerializer.SerializeToElement(new
            {
                type = "resolvePrompt",
                promptId = prompt.GetProperty("promptId").GetString(),
                choice = "first",
            }, WebJson));
        Assert.DoesNotContain(accepted.Select(MessageJson), payload =>
            payload.GetProperty("type").GetString() == "actionRejected");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var corrupt = connection.CreateCommand();
            corrupt.CommandText = "UPDATE match_events SET state_json=$invalid WHERE match_id=$match AND sequence=1;";
            corrupt.Parameters.AddWithValue("$invalid", "{ordinary-state-is-not-a-recovery-input");
            corrupt.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await corrupt.ExecuteNonQueryAsync());
        }

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder,
            fixture.ReloadPlatform(), () => fixture.Clock.UtcNow);
        var summary = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, summary.Restored);
        Assert.Equal(0, summary.Invalidated);
        var replacement = Guid.NewGuid();
        var account = owner == 0 ? fixture.First : fixture.Second;
        var claim = await restored.ConnectAsync(replacement, account.Id, account.Username);
        Assert.True(claim.Recovered);
        var recoveredState = (await restored.RecoveryStateWithAckAsync(replacement))
            .Where(message => message.SessionId == replacement).Select(MessageJson)
            .Single(payload => payload.GetProperty("type").GetString() == "gameState")
            .GetProperty("state");
        Assert.Equal(fixture.MatchId, recoveredState.GetProperty("matchId").GetString());
        Assert.True(recoveredState.GetProperty("revision").GetInt64()
                    > fixture.InitialState.GetProperty("revision").GetInt64());
    }

    [Fact]
    public async Task V2RankedRecoveryReadsSequenceZeroCheckpointAndNeverFallsBackToLegacyInitialColumn()
    {
        await using var fixture = await RankedFixture.CreateAsync("sequence-zero-initial");
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var inspect = connection.CreateCommand();
            inspect.CommandText = """
                SELECT initial_state_json,
                       (SELECT COUNT(*) FROM match_state_checkpoints
                        WHERE match_id=m.match_id AND sequence=0)
                FROM matches m WHERE match_id=$match;
                """;
            inspect.Parameters.AddWithValue("$match", fixture.MatchId);
            await using var reader = await inspect.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.True(reader.IsDBNull(0));
            Assert.Equal(1, reader.GetInt32(1));
        }

        var source = Assert.IsType<L12RankedRecoverySource>(
            await fixture.Recorder.LoadActiveRankedMatchAsync(fixture.MatchId));
        Assert.Null(source.LoadError);
        Assert.False(string.IsNullOrWhiteSpace(source.InitialStateJson));
        Assert.Equal(2, source.Decks.Length);

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var removeInitialCheckpoint = connection.CreateCommand();
            removeInitialCheckpoint.CommandText = """
                UPDATE matches SET initial_state_json=$legacyFallback WHERE match_id=$match;
                DELETE FROM match_state_checkpoints WHERE match_id=$match AND sequence=0;
                """;
            removeInitialCheckpoint.Parameters.AddWithValue("$legacyFallback", source.InitialStateJson);
            removeInitialCheckpoint.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(2, await removeInitialCheckpoint.ExecuteNonQueryAsync());
        }

        var missing = Assert.IsType<L12RankedRecoverySource>(
            await fixture.Recorder.LoadActiveRankedMatchAsync(fixture.MatchId));
        Assert.Contains("sequence=0", Assert.IsType<string>(missing.LoadError), StringComparison.Ordinal);
        Assert.Empty(missing.InitialStateJson);
        Assert.Empty(missing.Decks);
    }

    [Fact]
    public async Task LightweightRecoveryStillReadsAuthorityConclusionWinnerAndReason()
    {
        await using var fixture = await RankedFixture.CreateAsync("lightweight-authority");
        fixture.Manager.Disconnect(fixture.SessionFor(fixture.ActingPlayer));
        fixture.Clock.UtcNow += TimeSpan.FromMinutes(4);
        await fixture.Manager.TickRankedClocksAsync(fixture.Clock.UtcNow);
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var exposeCompletedBoundary = connection.CreateCommand();
            exposeCompletedBoundary.CommandText = """
                UPDATE matches SET ended_utc=NULL WHERE match_id=$match;
                UPDATE ranked_match_runtime SET status='active' WHERE match_id=$match;
                """;
            exposeCompletedBoundary.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(2, await exposeCompletedBoundary.ExecuteNonQueryAsync());
        }

        var source = Assert.IsType<L12RankedRecoverySource>(
            await fixture.Recorder.LoadActiveRankedMatchAsync(fixture.MatchId));
        Assert.Null(source.LoadError);
        var authority = Assert.Single(source.Commands, command =>
            command.CommandType.Equals("authorityConclusion", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1 - fixture.ActingPlayer, authority.AuthorityWinner);
        Assert.Contains("超过4分钟", authority.AuthorityWinnerReason);
    }

    [Fact]
    public async Task DuplicateRoomCodeQuarantinesOnlyConflictingMatchAndKeepsFirstRecoveryClaimable()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-ranked-duplicate-room-{Guid.NewGuid():N}");
        try
        {
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
            var platformPath = Path.Combine(directory, "platform.json");
            var platform = new L12PlatformStore(platformPath, catalog.PresetDecks,
                officialCards: catalog.Cards);
            var identity = Guid.NewGuid().ToString("N")[..8];
            var accounts = Enumerable.Range(0, 4)
                .Select(index => platform.Register($"dr{index}{identity}", "Password123!").Account!)
                .ToArray();
            for (var index = 0; index < accounts.Length; index++)
                platform.SelectRankedFaction(accounts[index].Id, index % 2 == 0 ? "order" : "chaos");
            var matchPath = Path.Combine(directory, "matches.db");
            await using var recorder = new MatchRecorder(matchPath);
            await recorder.InitializeAsync();
            var clock = new TestClock(DateTimeOffset.UtcNow);
            const string roomCode = "DUP777";
            var decks = new[] { catalog.DeckAt(0), catalog.DeckAt(1) };

            static L12RankedRuntimeCheckpoint Runtime(L12GameEngine game, DateTimeOffset at)
                => new(1, game.State.MatchId, game.State.RoomCode, "active", 1, 0,
                    game.State.Revision, game.ComputeStateHash(), at, 0,
                    [(long)TimeSpan.FromMinutes(25).TotalMilliseconds,
                        (long)TimeSpan.FromMinutes(25).TotalMilliseconds],
                    [(long)TimeSpan.FromMinutes(4).TotalMilliseconds,
                        (long)TimeSpan.FromMinutes(4).TotalMilliseconds],
                    [true, false], at, null, false, [false, false], [at, at], ["", ""], [0, 0], at);

            var firstGame = new L12GameEngine(catalog, "duplicate-room-first", roomCode, 101,
                [accounts[0].Username, accounts[1].Username], decks);
            await recorder.StartRankedAsync(firstGame, accounts[0].Id, accounts[1].Id,
                decks, Runtime(firstGame, clock.UtcNow));
            await Task.Delay(20);
            var secondGame = new L12GameEngine(catalog, "duplicate-room-second", roomCode, 102,
                [accounts[2].Username, accounts[3].Username], decks);
            await recorder.StartRankedAsync(secondGame, accounts[2].Id, accounts[3].Id,
                decks, Runtime(secondGame, clock.UtcNow));

            var restoredPlatform = new L12PlatformStore(platformPath, catalog.PresetDecks,
                officialCards: catalog.Cards);
            var manager = new L12RoomManager(catalog, recorder, restoredPlatform, () => clock.UtcNow);
            var recovery = await manager.RestoreRankedRoomsAsync();

            Assert.Equal(1, recovery.Restored);
            Assert.Equal(1, recovery.Invalidated);
            var replacement = Guid.NewGuid();
            var claim = JsonSerializer.SerializeToElement(await manager.ConnectAsync(replacement,
                accounts[0].Id, accounts[0].Username), WebJson);
            Assert.True(claim.GetProperty("recovered").GetBoolean());
            Assert.Equal(roomCode, claim.GetProperty("roomCode").GetString());
            Assert.Equal("duplicate-room-first",
                (await recorder.GetMatchAsync("duplicate-room-first"))!.Match.MatchId);
            Assert.NotNull((await recorder.GetMatchAsync("duplicate-room-second"))!.Match.EndedUtc);
        }
        finally
        {
            await DeleteTestDirectoryAsync(directory);
        }
    }

    [Fact]
    public async Task CorruptRuntimeAndInitialCheckpointAreIsolatedPerRowWithoutBlockingHealthyRecovery()
    {
        await using var fixture = await RankedFixture.CreateAsync("corrupt-runtime-row");
        var badInitial = await fixture.CreateAdditionalMatchAsync("corrupt-initial-row");
        var healthy = await fixture.CreateAdditionalMatchAsync("healthy-row");
        var persistedRuntime = Assert.IsType<L12RankedRuntimeCheckpoint>(
            await fixture.Recorder.GetRankedRuntimeCheckpointAsync(fixture.MatchId));
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var readRuntime = connection.CreateCommand();
            readRuntime.CommandText = "SELECT checkpoint_json FROM ranked_match_runtime WHERE match_id=$match;";
            readRuntime.Parameters.AddWithValue("$match", fixture.MatchId);
            var runtime = JsonNode.Parse((string)(await readRuntime.ExecuteScalarAsync())!)!.AsObject();
            runtime["TotalRemainingMs"] = null;
            var runtimeJson = runtime.ToJsonString();
            var runtimeHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(runtimeJson))).ToLowerInvariant();
            var corruptRuntime = connection.CreateCommand();
            corruptRuntime.CommandText = """
                UPDATE ranked_match_runtime SET checkpoint_json=$json,checkpoint_hash=$hash
                WHERE match_id=$match;
                """;
            corruptRuntime.Parameters.AddWithValue("$json", runtimeJson);
            corruptRuntime.Parameters.AddWithValue("$hash", runtimeHash);
            corruptRuntime.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await corruptRuntime.ExecuteNonQueryAsync());

            byte[] initialBlob;
            int initialBytes;
            var readInitial = connection.CreateCommand();
            readInitial.CommandText = """
                SELECT state_blob,uncompressed_bytes FROM match_state_checkpoints
                WHERE match_id=$match AND sequence=0;
                """;
            readInitial.Parameters.AddWithValue("$match", badInitial.MatchId);
            await using (var reader = await readInitial.ExecuteReaderAsync())
            {
                Assert.True(await reader.ReadAsync());
                initialBlob = (byte[])reader[0];
                initialBytes = reader.GetInt32(1);
            }
            await using var initialInput = new MemoryStream(initialBlob, writable: false);
            await using var initialBrotli = new System.IO.Compression.BrotliStream(
                initialInput, System.IO.Compression.CompressionMode.Decompress);
            using var initialOutput = new MemoryStream(initialBytes);
            await initialBrotli.CopyToAsync(initialOutput);
            var initial = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(initialOutput.ToArray()))!.AsObject();
            initial["Players"]!.AsArray()[0]!.AsObject().Remove("MoraleDeck");
            var corruptJson = initial.ToJsonString();
            var corruptRaw = System.Text.Encoding.UTF8.GetBytes(corruptJson);
            byte[] corruptBlob;
            using (var output = new MemoryStream())
            {
                using (var brotli = new System.IO.Compression.BrotliStream(output,
                           System.IO.Compression.CompressionLevel.Fastest, leaveOpen: true))
                    await brotli.WriteAsync(corruptRaw);
                corruptBlob = output.ToArray();
            }
            var corruptHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(corruptRaw))
                .ToLowerInvariant();
            var corruptInitial = connection.CreateCommand();
            corruptInitial.CommandText = """
                UPDATE match_state_checkpoints
                SET state_blob=$state,uncompressed_bytes=$bytes,state_hash=$hash
                WHERE match_id=$match AND sequence=0;
                """;
            corruptInitial.Parameters.AddWithValue("$state", corruptBlob);
            corruptInitial.Parameters.AddWithValue("$bytes", corruptRaw.Length);
            corruptInitial.Parameters.AddWithValue("$hash", corruptHash);
            corruptInitial.Parameters.AddWithValue("$match", badInitial.MatchId);
            Assert.Equal(1, await corruptInitial.ExecuteNonQueryAsync());
        }

        // Explicitly simulate a wall-clock rollback after all three rows were persisted. The two
        // incompatible rows must still produce valid outboxes, while the healthy row remains recoverable.
        fixture.Clock.UtcNow = persistedRuntime.StartedAt - TimeSpan.FromMinutes(1);

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restoredPlatform = fixture.ReloadPlatform();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, restoredPlatform,
            () => fixture.Clock.UtcNow);
        var recovery = await restored.RestoreRankedRoomsAsync();

        Assert.Equal(1, recovery.Restored);
        Assert.Equal(2, recovery.Invalidated);
        Assert.Equal(2, recovery.SettlementsApplied);
        Assert.Equal(0, recovery.Failed);
        Assert.Equal(0, await restoredRecorder.CountPendingRankedSettlementsAsync());
        Assert.Equal(1, await restoredRecorder.CountActiveRankedRuntimesAsync());
        var claimSession = Guid.NewGuid();
        var claim = JsonSerializer.SerializeToElement(await restored.ConnectAsync(claimSession,
            healthy.First.Id, healthy.First.Username), WebJson);
        Assert.True(claim.GetProperty("recovered").GetBoolean());
        Assert.Equal(healthy.MatchId,
            (await restoredRecorder.GetMatchAsync(healthy.MatchId))!.Match.MatchId);
    }

    [Fact]
    public async Task LegacyRuntimeWithoutTimeControlRestoresHistoricalDefaultInsteadOfCurrentAdminValue()
    {
        await using var fixture = await RankedFixture.CreateAsync("legacy-time-control");
        var admin = fixture.Platform.Login("Admin", "L12master").Account!;
        var config = fixture.Platform.RankedConfig(admin);
        fixture.Platform.UpdateRankedConfig(admin, config with
        {
            TimeControl = new L12RankedTimeControlConfig(2100, 360, 210, 80, 100),
        }, "模拟旧快照后的新配置", new L12AdminAuditContext("legacy-time-control"));

        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                         $"Data Source={fixture.MatchPath}"))
        {
            await connection.OpenAsync();
            var read = connection.CreateCommand();
            read.CommandText = "SELECT checkpoint_json FROM ranked_match_runtime WHERE match_id=$match;";
            read.Parameters.AddWithValue("$match", fixture.MatchId);
            var runtime = JsonNode.Parse((string)(await read.ExecuteScalarAsync())!)!.AsObject();
            Assert.True(runtime.Remove("TimeControl"));
            var runtimeJson = runtime.ToJsonString();
            var runtimeHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(runtimeJson))).ToLowerInvariant();
            var update = connection.CreateCommand();
            update.CommandText = "UPDATE ranked_match_runtime SET checkpoint_json=$json,checkpoint_hash=$hash WHERE match_id=$match;";
            update.Parameters.AddWithValue("$json", runtimeJson);
            update.Parameters.AddWithValue("$hash", runtimeHash);
            update.Parameters.AddWithValue("$match", fixture.MatchId);
            Assert.Equal(1, await update.ExecuteNonQueryAsync());
        }

        await using var restoredRecorder = new MatchRecorder(fixture.MatchPath);
        await restoredRecorder.InitializeAsync();
        var restored = new L12RoomManager(fixture.Catalog, restoredRecorder, fixture.ReloadPlatform(),
            () => fixture.Clock.UtcNow);
        var summary = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(1, summary.Restored);
        var replacement = Guid.NewGuid();
        await restored.ConnectAsync(replacement, fixture.First.Id, fixture.First.Username);
        var message = (await restored.RecoveryStateWithAckAsync(replacement, recovered: true))
            .Where(item => item.SessionId == replacement).Select(MessageJson)
            .Single(payload => payload.GetProperty("type").GetString() == "gameState");
        var clock = message.GetProperty("rankedClock");
        Assert.Equal(1_500_000, clock.GetProperty("totalLimitMs").GetInt64());
        Assert.Equal(240_000, clock.GetProperty("reconnectLimitMs").GetInt64());
        Assert.Equal(60, clock.GetProperty("timeControl").GetProperty("disasterDecisionSeconds").GetInt32());
        Assert.Equal(60, clock.GetProperty("timeControl").GetProperty("mulliganDecisionSeconds").GetInt32());
    }

    private static JsonElement MessageJson(OutgoingMessage message)
        => JsonSerializer.SerializeToElement(message.Payload, WebJson);

    private static object RuntimeRoom(L12RoomManager manager, string roomCode)
    {
        var rooms = (System.Collections.IEnumerable)typeof(L12RoomManager)
            .GetField("_rooms", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(manager)!;
        foreach (var entry in rooms)
        {
            var entryType = entry!.GetType();
            if (string.Equals((string?)entryType.GetProperty("Key")!.GetValue(entry), roomCode,
                    StringComparison.OrdinalIgnoreCase))
                return entryType.GetProperty("Value")!.GetValue(entry)!;
        }
        throw new InvalidOperationException($"Missing runtime room {roomCode}");
    }

    [Fact]
    public async Task AutoAdjudicationVoidsAnUnreplayableRankedRecoveryAndUnblocksCutover()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"l12-recovery-adjudication-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        var database = Path.Combine(directory, "matches.db");
        await using var recorder = new MatchRecorder(database);
        try
        {
            await recorder.InitializeAsync();
            var ended = DateTimeOffset.UtcNow;
            await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection(
                $"Data Source={database};Pooling=False"))
            {
                await connection.OpenAsync();
                var seed = connection.CreateCommand();
                seed.CommandText = """
                    INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                        started_utc,ended_utc,winner,mode_id,season_id)
                    VALUES('voided-ranked','VOID01',1,'a','b','a','b',$started,$ended,NULL,'ranked','S01');
                    INSERT INTO ranked_recovery_quarantine(match_id,reason,created_utc)
                    VALUES('voided-ranked','排位恢复不兼容：排位命令重放校验失败：7',$ended);
                    """;
                seed.Parameters.AddWithValue("$started", ended.AddMinutes(-30).ToString("O"));
                seed.Parameters.AddWithValue("$ended", ended.ToString("O"));
                Assert.Equal(2, await seed.ExecuteNonQueryAsync());
            }

            var blocked = await recorder.RankedSeasonCutoverReadinessAsync("S01");
            Assert.Equal(1, blocked.QuarantinedSettlements);
            Assert.False(blocked.Ready);

            await recorder.ApplyRecoveryAutoAdjudicationForTestsAsync("voided-ranked",
                "排位恢复不兼容：排位命令重放校验失败：7", ended);
            // Idempotent: a repeated attempt must not create a second adjudication row.
            await recorder.ApplyRecoveryAutoAdjudicationForTestsAsync("voided-ranked",
                "排位恢复不兼容：排位命令重放校验失败：7", ended);

            var unblocked = await recorder.RankedSeasonCutoverReadinessAsync("S01");
            Assert.Equal(0, unblocked.QuarantinedSettlements);
            Assert.True(unblocked.Ready);

            await using var verify = new Microsoft.Data.Sqlite.SqliteConnection(
                $"Data Source={database};Pooling=False");
            await verify.OpenAsync();
            var rows = verify.CreateCommand();
            rows.CommandText = """
                SELECT decision,source,policy_version,COUNT(*) FROM ranked_recovery_adjudications
                WHERE match_id='voided-ranked' GROUP BY decision,source,policy_version;
                """;
            await using var reader = await rows.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("voided", reader.GetString(0));
            Assert.Equal("auto", reader.GetString(1));
            Assert.Equal(1, reader.GetInt32(2));
            Assert.Equal(1, reader.GetInt32(3));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            await DeleteTestDirectoryAsync(directory);
        }
    }

    private static async Task DeleteTestDirectoryAsync(string directory)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            try
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
                return;
            }
            catch (IOException) when (attempt < 9)
            {
                await Task.Delay(50 * (attempt + 1));
            }
        }
    }

    private sealed class TestClock(DateTimeOffset utcNow)
    {
        public DateTimeOffset UtcNow { get; set; } = utcNow;
    }

    private sealed class RankedFixture : IAsyncDisposable
    {
        private readonly string _directory;
        public required TestClock Clock { get; init; }
        public required L12Catalog Catalog { get; init; }
        public required L12PlatformStore Platform { get; init; }
        public required MatchRecorder Recorder { get; init; }
        public required L12RoomManager Manager { get; init; }
        public required L12AccountView First { get; init; }
        public required L12AccountView Second { get; init; }
        public required Guid FirstSession { get; init; }
        public required Guid SecondSession { get; init; }
        public required string MatchId { get; init; }
        public required string RoomCode { get; init; }
        public required int ActingPlayer { get; init; }
        public required JsonElement InitialState { get; init; }
        public string MatchPath => Path.Combine(_directory, "matches.db");
        public string PlatformPath => Path.Combine(_directory, "platform.json");
        public string PlatformDbPath => Path.Combine(_directory, "platform.db");

        private RankedFixture(string directory) => _directory = directory;

        public static async Task<RankedFixture> CreateAsync(string suffix)
        {
            var directory = Path.Combine(Path.GetTempPath(), $"l12-ranked-persistence-{suffix}-{Guid.NewGuid():N}");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
            var platform = new L12PlatformStore(Path.Combine(directory, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var identity = Guid.NewGuid().ToString("N")[..8];
            var first = platform.Register($"pf{identity}", "Password123!").Account!;
            var second = platform.Register($"ps{identity}", "Password123!").Account!;
            platform.SelectRankedFaction(first.Id, "order");
            platform.SelectRankedFaction(second.Id, "chaos");
            var clock = new TestClock(DateTimeOffset.UtcNow);
            var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
            await recorder.InitializeAsync();
            var manager = new L12RoomManager(catalog, recorder, platform, () => clock.UtcNow);
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            manager.Connect(firstSession, first.Id, first.Username);
            manager.Connect(secondSession, second.Id, second.Username);
            await manager.JoinMatchmakingAsync(firstSession, "ranked", null);
            var matched = await manager.JoinMatchmakingAsync(secondSession, "ranked", null);
            var games = matched.Select(message => (message.SessionId, Payload: MessageJson(message)))
                .Where(item => item.Payload.GetProperty("type").GetString() == "gameState").ToArray();
            var game = games.Single(item => item.SessionId == firstSession).Payload;
            var promptOwnerGame = games.Single(item => item.Payload.GetProperty("state")
                .GetProperty("prompts").GetArrayLength() > 0).Payload;
            var clockPlayers = game.GetProperty("rankedClock").GetProperty("players").EnumerateArray().ToArray();
            return new RankedFixture(directory)
            {
                Clock = clock,
                Catalog = catalog,
                Platform = platform,
                Recorder = recorder,
                Manager = manager,
                First = first,
                Second = second,
                FirstSession = firstSession,
                SecondSession = secondSession,
                MatchId = game.GetProperty("state").GetProperty("matchId").GetString()!,
                RoomCode = game.GetProperty("state").GetProperty("roomCode").GetString()!,
                ActingPlayer = clockPlayers.Single(player => player.GetProperty("acting").GetBoolean())
                    .GetProperty("playerIndex").GetInt32(),
                InitialState = promptOwnerGame.GetProperty("state").Clone(),
            };
        }

        public Guid SessionFor(int playerIndex) => playerIndex == 0 ? FirstSession : SecondSession;

        public async Task<AdditionalRankedMatch> CreateAdditionalMatchAsync(string label)
        {
            var identity = Guid.NewGuid().ToString("N")[..8];
            var first = Platform.Register($"af{identity}", "Password123!").Account!;
            var second = Platform.Register($"as{identity}", "Password123!").Account!;
            Platform.SelectRankedFaction(first.Id, "order");
            Platform.SelectRankedFaction(second.Id, "chaos");
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            Manager.Connect(firstSession, first.Id, first.Username);
            Manager.Connect(secondSession, second.Id, second.Username);
            await Manager.JoinMatchmakingAsync(firstSession, "ranked", null);
            var matched = await Manager.JoinMatchmakingAsync(secondSession, "ranked", null);
            var game = matched.Select(message => (message.SessionId, Payload: MessageJson(message)))
                .Where(item => item.Payload.GetProperty("type").GetString() == "gameState")
                .Single(item => item.SessionId == firstSession).Payload;
            var players = game.GetProperty("rankedClock").GetProperty("players")
                .EnumerateArray().ToArray();
            return new AdditionalRankedMatch(
                label,
                first,
                second,
                firstSession,
                secondSession,
                game.GetProperty("state").GetProperty("matchId").GetString()!,
                players.Single(player => player.GetProperty("acting").GetBoolean())
                    .GetProperty("playerIndex").GetInt32());
        }

        public L12PlatformStore ReloadPlatform()
            => new(Path.Combine(_directory, "platform.json"), Catalog.PresetDecks, officialCards: Catalog.Cards);

        public async ValueTask DisposeAsync()
        {
            await Recorder.DisposeAsync();
            await DeleteTestDirectoryAsync(_directory);
        }

        public sealed record AdditionalRankedMatch(
            string Label,
            L12AccountView First,
            L12AccountView Second,
            Guid FirstSession,
            Guid SecondSession,
            string MatchId,
            int ActingPlayer)
        {
            public Guid SessionFor(int playerIndex) => playerIndex == 0 ? FirstSession : SecondSession;
        }
    }
}
