using System.Collections;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class RoomWorkIsolationTests : IAsyncLifetime
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"isolation-{Guid.NewGuid():N}.db");
    private MatchRecorder _recorder = null!;
    private L12RoomManager _manager = null!;

    public async Task InitializeAsync()
    {
        _recorder = new MatchRecorder(_path);
        await _recorder.InitializeAsync();
        _manager = new L12RoomManager(Catalog, _recorder);
    }

    public async Task DisposeAsync()
    {
        await _recorder.DisposeAsync();
        using var connection = new SqliteConnection($"Data Source={_path}");
        SqliteConnection.ClearPool(connection);
        foreach (var suffix in new[] { "", "-wal", "-shm" })
            await TestInfrastructure.TestStorageIsolationTests.DeleteFixtureAsync(() => File.Delete(_path + suffix), waitForMatchDatabase: true);
    }

    private static L12GameEngine Game(string id, string roomCode) => new(Catalog, id, roomCode, 83125,
        ["甲", "乙"], [0, 1], skipPreparation: true,
        stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);

    private async Task AppendAsync(L12GameEngine game, int sequence)
    {
        var command = new L12GmCommand("setLife", 0, Value: 10 + sequence % 7);
        var result = game.HandleGm(command);
        Assert.True(result.Accepted);
        await _recorder.AppendAsync(game, sequence, -1, JsonSerializer.Serialize(command), result, $"gm-{sequence}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OnlyOverlappingSuccessfulAppendsHandOffTheWriter(bool failFirst)
    {
        var first = Game("first", "FIRSTA");
        var next = Game("next", "NEXTAA");
        await _recorder.StartAsync(first);
        await _recorder.StartAsync(next);
        var original = first.ComputeStateHash();
        var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var inherited = 0;
        var handoff = typeof(MatchRecorder).GetField("_queuedWriter",
            BindingFlags.NonPublic | BindingFlags.Instance)!;
        var boundaries = new System.Collections.Concurrent.ConcurrentQueue<int>();
        using var observe = L12SyntheticRecorderObservation.Begin((operation, stage, _) =>
        {
            if (operation != L12SyntheticRecorderObservation.Append) return;
            boundaries.Enqueue(stage);
            if (stage == L12SyntheticRecorderObservation.Acquired && handoff.GetValue(_recorder) is not null)
                Interlocked.Increment(ref inherited);
        });
        _recorder.StorageFailureInjector = stage =>
        {
            if (stage != "before-match-command-commit" || !blocked.TrySetResult()) return;
            if (!release.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException();
            if (failFirst) throw new IOException("rollback first");
        };
        var one = Task.Run(() => AppendAsync(first, 1));
        Task two;
        try
        {
            await blocked.Task.WaitAsync(TimeSpan.FromSeconds(10));
            two = AppendAsync(next, 1);
            Assert.False(two.IsCompleted);
        }
        finally { release.Set(); }
        if (failFirst) await Assert.ThrowsAsync<IOException>(() => one);
        else await one;
        await two.WaitAsync(TimeSpan.FromSeconds(10));
        _recorder.StorageFailureInjector = null;
        Assert.Equal(failFirst ? 0 : 1, inherited);
        await AppendAsync(next, 2);
        Assert.Equal(failFirst ? 0 : 1, inherited);
        Assert.True(_recorder.InactivityWriteAvailable);
        Assert.Null(handoff.GetValue(_recorder));
        Assert.Equal(9, boundaries.Count);
        foreach (int boundary in new[] { L12SyntheticRecorderObservation.WaitStarted,
            L12SyntheticRecorderObservation.Acquired, L12SyntheticRecorderObservation.HoldEnded })
            Assert.Equal(3, boundaries.Count(value => value == boundary));
        Assert.Equal(failFirst ? original : first.ComputeStateHash(),
            (await _recorder.LoadJournalEngineAsync("first"))!.Engine.ComputeStateHash());
        Assert.Equal(next.ComputeStateHash(),
            (await _recorder.LoadJournalEngineAsync("next"))!.Engine.ComputeStateHash());
    }

    [Fact]
    public async Task OrdinaryAppendRepairsMissingFirstPlayerWithoutRewritingUnchangedMatchMetadata()
    {
        var game = Game("metadata", "METAAA");
        await _recorder.StartAsync(game);
        await using var db = await _recorder.OpenWriteConnectionAsync();
        using var command = db.CreateCommand();
        command.CommandText = """
            UPDATE matches SET first_player=NULL WHERE match_id='metadata';
            CREATE TABLE observed_updates(first_player INTEGER);
            CREATE TRIGGER observe_metadata AFTER UPDATE OF first_player,last_fact_signal_sequence ON matches
              WHEN NEW.match_id='metadata'
              BEGIN INSERT INTO observed_updates VALUES(NEW.first_player); END;
            """;
        await command.ExecuteNonQueryAsync();
        await AppendAsync(game, 1);
        await AppendAsync(game, 2);
        command.CommandText = "SELECT COUNT(*) FROM observed_updates";
        Assert.Equal(1L, (long)(await command.ExecuteScalarAsync())!);
        command.CommandText = "SELECT first_player FROM observed_updates";
        Assert.Equal(game.State.FirstPlayer, Convert.ToInt32(await command.ExecuteScalarAsync()));
        Assert.Equal(game.ComputeStateHash(), (await _recorder.LoadJournalEngineAsync("metadata"))!.Engine.ComputeStateHash());
    }

    [Fact]
    public async Task SaturatedCheckpointSlotsLeaveTheWriterAvailableToNonCheckpointRooms()
    {
        var busy = Game("saturating", "SATURA");
        var other = Game("ordinary", "ORDINA");
        await _recorder.StartAsync(busy);
        await _recorder.StartAsync(other);
        for (var i = 1; i < MatchRecorder.CheckpointInterval; i++) await AppendAsync(busy, i);
        var slots = (SemaphoreSlim)typeof(MatchRecorder).GetField("_checkpointPreparationSlots",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_recorder)!;
        var reserved = slots.CurrentCount;
        for (int i = 0; i < reserved; i++) Assert.True(slots.Wait(0));
        Task waiting;
        try
        {
            waiting = AppendAsync(busy, MatchRecorder.CheckpointInterval);
            await AppendAsync(other, 1).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.False(waiting.IsCompleted);
            Assert.Equal(other.ComputeStateHash(),
                (await _recorder.LoadJournalEngineAsync("ordinary"))!.Engine.ComputeStateHash());
        }
        finally { slots.Release(reserved); }
        await waiting.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(reserved, slots.CurrentCount);
        Assert.Equal(busy.ComputeStateHash(),
            (await _recorder.LoadJournalEngineAsync("saturating"))!.Engine.ComputeStateHash());
    }

    [Fact]
    public void SpectatorsShareOnlyMatchingCapabilityAndBaselineWithoutSharingCommit()
    {
        static byte[] Frame(int revision) => JsonSerializer.SerializeToUtf8Bytes(new
        {
            type = "gameState", spectating = true,
            state = new { matchId = "same-view", revision, stable = new string('a', 2048) }
        });
        static L12QueuedPayload Message(int revision)
        {
            var bytes = Frame(revision);
            return new(bytes, true, false) { SpectatorEncoding = new(bytes) };
        }
        var a = new L12SnapshotWireCodec();
        var b = new L12SnapshotWireCodec();
        a.SetDeltaEnabled(true); b.SetDeltaEnabled(true);
        var one = Message(1);
        a.Prepare(one).Commit(); b.Prepare(one).Commit();
        var two = Message(2);
        var left = a.Prepare(two);
        var right = b.Prepare(two);
        Assert.True(left.IsDelta);
        Assert.Same(left.Payload, right.Payload);
        left.Commit();
        var three = Message(3);
        var a3 = a.Prepare(three);
        var b3 = b.Prepare(three);
        Assert.NotSame(a3.Payload, b3.Payload);
        Assert.Equal(2, JsonSerializer.Deserialize<JsonElement>(a3.Payload).GetProperty("baseRevision").GetInt32());
        Assert.Equal(1, JsonSerializer.Deserialize<JsonElement>(b3.Payload).GetProperty("baseRevision").GetInt32());
        Assert.False(b.Prepare(three with { ForceFullGameState = true }).IsDelta);
        b.SetDeltaEnabled(false);
        right.Commit();
        Assert.Same(three.FullPayload, b.Prepare(three).Payload);
        b.SetDeltaEnabled(true, true);
        Assert.False(b.Prepare(three).IsDelta);
        var different = three with { FullPayload = Frame(4) };
        var differentWire = a.Prepare(different);
        Assert.Equal(4, JsonSerializer.Deserialize<JsonElement>(differentWire.Payload).GetProperty("revision").GetInt32());
    }

    [Fact]
    public async Task CheckpointPreparationDoesNotOccupyAnotherRoomsWriterAndFailureIsNotAcknowledged()
    {
        var busy = Game("busy", "BUSYAA");
        var healthy = Game("free", "FREEAA");
        await _recorder.StartAsync(busy);
        await _recorder.StartAsync(healthy);
        for (var i = 1; i < MatchRecorder.CheckpointInterval; i++) await AppendAsync(busy, i);
        var before = busy.ComputeStateHash();
        var reached = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        _recorder.StorageFailureInjector = stage =>
        {
            if (stage == "after-foreground-checkpoint-preparation")
            {
                reached.TrySetResult();
                if (!release.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("stalled checkpoint");
            }
            if (stage == "after-match-checkpoint-write") throw new IOException("checkpoint rollback");
        };
        var blocked = Task.Run(() => AppendAsync(busy, MatchRecorder.CheckpointInterval));
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await AppendAsync(healthy, 1).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.False(blocked.IsCompleted);
        }
        finally { release.Set(); }
        await Assert.ThrowsAsync<IOException>(() => blocked);
        _recorder.StorageFailureInjector = null;
        Assert.Equal(before, (await _recorder.LoadJournalEngineAsync("busy"))!.Engine.ComputeStateHash());
        Assert.Equal(healthy.ComputeStateHash(), (await _recorder.LoadJournalEngineAsync("free"))!.Engine.ComputeStateHash());
    }

    [Fact]
    public async Task IdentityScrubAfterPreparationDiscardsTheUnredactedCheckpoint()
    {
        var game = Game("scrub", "SCRUBA");
        await _recorder.StartAsync(game, account0: "p0", account1: "p1");
        for (var i = 1; i < MatchRecorder.CheckpointInterval; i++) await AppendAsync(game, i);
        await using var db = await _recorder.OpenWriteConnectionAsync();
        _recorder.StorageFailureInjector = stage =>
        {
            if (stage != "after-foreground-checkpoint-preparation") return;
            using var erase = db.CreateCommand();
            erase.CommandText = """
                UPDATE matches SET player_0='匿名用户', account_0=NULL, identity_scrubbed=1 WHERE match_id='scrub';
                """;
            Assert.Equal(1, erase.ExecuteNonQuery());
        };
        await AppendAsync(game, MatchRecorder.CheckpointInterval);
        var checkpoint = (await _recorder.LoadLatestCheckpointAsync("scrub"))!;
        Assert.Equal(MatchRecorder.CheckpointInterval, checkpoint.Sequence);
        using var state = JsonDocument.Parse(checkpoint.StateJson);
        Assert.Equal("匿名用户", state.RootElement.GetProperty("Players")[0].GetProperty("Name").GetString());
    }

    private async Task<(Guid Player, string Code)> StartRoomAsync(string prefix)
    {
        var (first, second, code) = await PrepareRoomAsync(prefix);
        Assert.Contains(await _manager.SetReadyAsync(second, true), m => m.IsGameState);
        return (first, code);
    }

    private async Task<(Guid Host, Guid Guest, string Code)> PrepareRoomAsync(string prefix)
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        await _manager.ConnectAsync(first, prefix + "-host", "甲");
        await _manager.ConnectAsync(second, prefix + "-guest", "乙");
        var room = Assert.Single(_manager.CreateRoom(first, new L12RoomOptions { Spectating = "public" }));
        var code = JsonSerializer.SerializeToElement(room.Payload).GetProperty("roomCode").GetString()!;
        _manager.JoinRoom(second, code);
        await _manager.SetReadyAsync(first, true);
        return (first, second, code);
    }

    [Fact]
    public async Task PreparedStartsShareTheWriterWithoutBlockingAnActiveRoomsMoveBehindTheWholeBurst()
    {
        var active = await PrepareRoomAsync("active");
        Assert.Contains(await _manager.SetReadyAsync(active.Guest, true), m => m.IsGameState);
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var rooms = (IDictionary)typeof(L12RoomManager).GetField("_rooms", flags)!.GetValue(_manager)!;
        L12GameEngine Engine(string code)
        {
            var room = rooms[code]!;
            return (L12GameEngine)room.GetType().GetProperty("Game")!.GetValue(room)!;
        }
        var prompt = Assert.Single(Engine(active.Code).State.PendingPrompts);
        var actor = prompt.PlayerIndex == 0 ? active.Host : active.Guest;
        var move = JsonSerializer.SerializeToElement(new
            { type = "resolvePrompt", promptId = prompt.PromptId, choice = "first" });
        var starts = new List<(Guid Host, Guid Guest, string Code)>();
        for (int i = 0; i < 4; i++) starts.Add(await PrepareRoomAsync("new-" + i));
        var writer = (SemaphoreSlim)typeof(MatchRecorder).GetField("_appendWriteGate", flags)!.GetValue(_recorder)!;
        int opened = 0, startsAhead = -1;
        _recorder.StorageFailureInjector = stage =>
        {
            // Both hooks run while holding the same writer. Count order, not wall clock.
            if (stage == "before-match-start-commit") opened++;
            if (stage == "before-match-command-commit") startsAhead = opened;
        };
        Task<IReadOnlyList<OutgoingMessage>> action;
        Task<IReadOnlyList<OutgoingMessage>>[] opening;
        await writer.WaitAsync();
        try
        {
            opening = starts.Select(room => _manager.SetReadyAsync(room.Guest, true)).ToArray();
            action = _manager.HandleActionAsync(actor, move, "active-command");
            Assert.False(action.IsCompleted);
            Assert.False(_recorder.InactivityWriteAvailable);
        }
        finally { writer.Release(); }

        var responses = await Task.WhenAll(opening.Append(action)).WaitAsync(TimeSpan.FromSeconds(15));
        _recorder.StorageFailureInjector = null;
        Assert.Equal(1, startsAhead);
        Assert.Equal(starts.Count, opened);
        Assert.True(_recorder.InactivityWriteAvailable);
        Assert.All(responses, messages => Assert.Contains(messages, item => item.IsGameState));
        foreach (var room in starts.Append(active))
        {
            var game = Engine(room.Code);
            Assert.Equal(game.ComputeStateHash(),
                (await _recorder.LoadJournalEngineAsync(game.State.MatchId))!.Engine.ComputeStateHash());
        }
    }

    [Fact]
    public async Task BusyRoomAllowsOtherClaimsAndSerializesSuccessiveOwners()
    {
        var busy = await StartRoomAsync("busy");
        var other = await StartRoomAsync("other");
        var rooms = (IDictionary)typeof(L12RoomManager).GetField("_rooms",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_manager)!;
        var room = rooms[busy.Code]!;
        var gate = (SemaphoreSlim)room.GetType().GetProperty("Gate")!.GetValue(room)!;
        var middle = Guid.NewGuid();
        var last = Guid.NewGuid();
        await gate.WaitAsync();
        Task<L12SessionClaimResult> firstClaim;
        Task<L12SessionClaimResult> nextClaim;
        try
        {
            firstClaim = _manager.ConnectAsync(middle, "BUSY-host", "甲");
            nextClaim = _manager.ConnectAsync(last, "busy-host", "甲");
            var healthy = await _manager.ConnectAsync(Guid.NewGuid(), "other-host", "甲")
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(other.Code, healthy.RoomCode);
            Assert.Equal(other.Player, healthy.ReplacedSessionId);
            Assert.False(firstClaim.IsCompleted);
            Assert.False(nextClaim.IsCompleted);
        }
        finally { gate.Release(); }
        var first = await firstClaim.WaitAsync(TimeSpan.FromSeconds(5));
        var next = await nextClaim.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(busy.Player, first.ReplacedSessionId);
        Assert.Equal(middle, next.ReplacedSessionId);
        Assert.Equal(first.ConnectionGeneration + 1, next.ConnectionGeneration);
        Assert.False(_manager.IsCurrentConnection(middle, "busy-host", first.ConnectionGeneration));
        Assert.True(_manager.IsCurrentConnection(last, "busy-host", next.ConnectionGeneration));
        Assert.Equal(busy.Code, next.RoomCode);
    }

    [Fact]
    public async Task ActiveSeatClaimStaysAheadOfOldReadsWhenUnrelatedAdmissionStartsDuringWait()
    {
        var active = await StartRoomAsync("occupied");
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var admission = (SemaphoreSlim)typeof(L12RoomManager).GetField("_sessionRecoveryGate", flags)!
            .GetValue(_manager)!;
        var rooms = (IDictionary)typeof(L12RoomManager).GetField("_rooms", flags)!.GetValue(_manager)!;
        var room = rooms[active.Code]!;
        var gate = (SemaphoreSlim)room.GetType().GetProperty("Gate")!.GetValue(room)!;
        var replacement = Guid.NewGuid();
        Task<L12SessionClaimResult> claim;
        Task<IReadOnlyList<OutgoingMessage>> oldRead;
        await gate.WaitAsync();
        try
        {
            claim = _manager.ConnectAsync(replacement, "occupied-host", "甲");
            oldRead = _manager.GetResponsePreferenceAsync(active.Player);
            Assert.False(claim.IsCompleted);
            Assert.False(oldRead.IsCompleted);
            Assert.True(admission.Wait(0));
        }
        finally { gate.Release(); }
        try
        {
            var reply = await oldRead.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.DoesNotContain(reply, item => JsonSerializer.SerializeToElement(item.Payload)
                .GetProperty("type").GetString() is "gameState" or "responsePreferenceState");
            Assert.Equal(active.Player, (await claim.WaitAsync(TimeSpan.FromSeconds(5))).ReplacedSessionId);
        }
        finally { admission.Release(); }
    }

    [Fact]
    public async Task AccountClaimCancellationCannotReleaseAnotherOwner()
    {
        var claims = new L12AccountClaimGate();
        var owner = await claims.EnterAsync("user");
        using var other = await claims.EnterAsync("other");
        using var cancellation = new CancellationTokenSource();
        var cancelled = claims.EnterAsync("USER", cancellation.Token).AsTask();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        var waiting = claims.EnterAsync("User").AsTask();
        Assert.False(waiting.IsCompleted);
        owner.Dispose();
        owner.Dispose();
        using var replacement = await waiting.WaitAsync(TimeSpan.FromSeconds(2));
    }

    [Fact]
    public async Task UnchangedRosterIsReusedButRenameAndDepartureCannotMutatePreviousFrames()
    {
        var room = await StartRoomAsync("watch");
        var watcher = Guid.NewGuid();
        await _manager.ConnectAsync(watcher, "spectator", "旁观甲");
        Assert.Contains(_manager.SpectateRoom(watcher, room.Code), m => m.IsGameState);
        async Task<object> Roster()
        {
            var frame = Assert.Single(await _manager.RecoveryStateAsync(room.Player),
                message => message.SessionId == room.Player && message.IsGameState);
            return frame.Payload.GetType().GetProperty("spectators")!.GetValue(frame.Payload)!;
        }
        var original = await Roster();
        Assert.Same(original, await Roster());
        _manager.SyncAccountName("spectator", "旁观乙");
        var changed = await Roster();
        Assert.NotSame(original, changed);
        Assert.Equal("旁观乙", JsonSerializer.SerializeToElement(changed)[0].GetProperty("name").GetString());
        _manager.LeaveRoom(watcher);
        Assert.Equal(0, JsonSerializer.SerializeToElement(await Roster()).GetArrayLength());
        Assert.Equal("旁观甲", JsonSerializer.SerializeToElement(original)[0].GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AlignedReplayPagesPreserveEveryPlayerFrameWithoutRepeatedPrefixes(bool delayed)
    {
        Assert.Equal(32, MatchRecorder.CheckpointInterval);
        var game = Game("longpage", "PAGEBB");
        await _recorder.StartAsync(game, account0: "p0", account1: "p1");
        var prepared = new List<int>();
        var current = 0;
        _recorder.StorageFailureInjector = stage =>
        {
            if (stage == "after-foreground-checkpoint-preparation") prepared.Add(current);
        };
        for (var i = 1; i <= 128; i++)
        {
            current = i;
            if (!delayed || i != 32) { await AppendAsync(game, i); continue; }
            var rejected = new L12Command("invalid");
            var result = game.Handle(0, rejected);
            Assert.False(result.Accepted);
            await _recorder.AppendAsync(game, i, 0, JsonSerializer.Serialize(rejected), result, "invalid");
        }
        _recorder.StorageFailureInjector = null;
        Assert.Equal(delayed ? new[] { 33, 65, 97 } : new[] { 32, 64, 96, 128 }, prepared);
        var command = new L12Command("surrender");
        var end = game.Handle(0, command);
        Assert.True(end.Accepted);
        await _recorder.AppendAsync(game, 129, 0, JsonSerializer.Serialize(command), end, "end");
        await _recorder.CompleteAsync(game);
        await using var connection = new SqliteConnection($"Data Source={_path};Pooling=False");
        await connection.OpenAsync();

        async Task<(List<string> Digests, long Repeated)> Read(bool aligned)
        {
            var digests = new List<string>();
            string? cursor = null;
            long after = 0, repeated = 0;
            do
            {
                using var query = connection.CreateCommand();
                query.CommandText = "SELECT MAX(sequence) FROM match_state_checkpoints WHERE match_id='longpage' AND sequence<=$after";
                query.Parameters.AddWithValue("$after", after);
                repeated += after - Convert.ToInt64(await query.ExecuteScalarAsync());
                var limit = !aligned ? 50 : after == 0 ? 40 : 64;
                var page = (await _recorder.GetPlayerReplayPageAsync("longpage", "p0", "甲", cursor, limit,
                    alignCheckpoints: aligned))!;
                if (aligned && after == 0)
                {
                    Assert.Equal(delayed ? 33 : 32, page.Items.Count);
                    Assert.Null(await _recorder.GetPlayerReplayPageAsync("longpage", "outsider", "乙丙", null,
                        limit, alignCheckpoints: true));
                }
                Assert.NotEmpty(page.Items);
                foreach (var item in page.Items)
                {
                    Assert.Equal(++after, item.Sequence);
                    digests.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                        JsonSerializer.SerializeToUtf8Bytes(item))));
                }
                cursor = page.NextCursor;
            } while (cursor is not null);
            Assert.Equal(129, digests.Count);
            return (digests, repeated);
        }
        var baseline = await Read(false);
        var optimized = await Read(true);
        Assert.Equal(baseline.Digests, optimized.Digests);
        Assert.True(baseline.Repeated > 0);
        Assert.Equal(0, optimized.Repeated);

        // Admin frames include full state. The byte ceiling can cut a page
        // earlier than the corresponding player page, even with the same limit.
        async Task<List<string>> AdminDigests(bool aligned)
        {
            string? cursor = null;
            var hashes = new List<string>();
            do
            {
                var page = (await _recorder.GetAdminReplayPageAsync("longpage", cursor, 40,
                    alignCheckpoints: aligned))!;
                Assert.InRange(page.Items.Count, 1, 40);
                Assert.InRange(page.PageBytes, 1, MatchRecorder.MaximumReplayPageBytes);
                static long Bytes(string? value) => System.Text.Encoding.UTF8.GetByteCount(value ?? "");
                Assert.Equal(page.Items.Sum(item => Bytes(item.Command.GetRawText()) + Bytes(item.State.GetRawText())
                    + Bytes(item.StateHash) + Bytes(item.ReceivedUtc) + Bytes(item.Error)), page.PageBytes);
                foreach (var item in page.Items)
                {
                    Assert.Equal(hashes.Count + 1L, item.Sequence);
                    hashes.Add(item.StateHash);
                }
                cursor = page.NextCursor;
            } while (cursor is not null);
            Assert.Equal(129, hashes.Count);
            return hashes;
        }
        Assert.Equal(await AdminDigests(false), await AdminDigests(true));
    }

    [Fact]
    public async Task MidCheckpointPageStillValidatesHiddenPrefixAndBothOwnershipBoundaries()
    {
        var game = Game("paged", "PAGEAA");
        await _recorder.StartAsync(game, account0: "p0", account1: "p1");
        for (var i = 1; i <= 12; i++) await AppendAsync(game, i);
        var surrender = new L12Command("surrender");
        var result = game.Handle(0, surrender);
        Assert.True(result.Accepted);
        await _recorder.AppendAsync(game, 13, 0, JsonSerializer.Serialize(surrender), result, "end");
        await _recorder.CompleteAsync(game);

        var first = (await _recorder.GetPlayerReplayPageAsync("paged", "p0", "甲", null, 7))!;
        var cursor = Assert.IsType<string>(first.NextCursor);
        var next = (await _recorder.GetPlayerReplayPageAsync("paged", "p0", "甲", cursor, 7))!;
        var admin = (await _recorder.GetAdminReplayPageAsync("paged", cursor, 7))!;
        Assert.Equal(8L, next.Items[0].Sequence);
        Assert.Equal(admin.Items.Select(item => item.StateHash), next.Items.Select(item => item.StateHash));
        Assert.Null(await _recorder.GetPlayerReplayPageAsync("paged", "outsider", "甲", cursor));
        await using var db = await _recorder.OpenWriteConnectionAsync();
        var damage = db.CreateCommand();
        damage.CommandText = """
            UPDATE match_events SET error=printf('%*s',$size,'') WHERE match_id='paged' AND sequence=4;
            """;
        damage.Parameters.AddWithValue("$size", MatchRecorder.MaximumReplayPageBytes - 16);
        Assert.Equal(1, await damage.ExecuteNonQueryAsync());
        await Assert.ThrowsAsync<L12ReplayPayloadTooLargeException>(() =>
            _recorder.GetPlayerReplayPageAsync("paged", "p0", "甲", cursor));
        damage.Parameters.Clear();
        damage.CommandText = "UPDATE match_events SET error=NULL,state_hash='bad' WHERE match_id='paged' AND sequence=4;";
        Assert.Equal(1, await damage.ExecuteNonQueryAsync());
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            _recorder.GetPlayerReplayPageAsync("paged", "p0", "甲", cursor));
        await Assert.ThrowsAsync<InvalidDataException>(() => _recorder.GetAdminReplayPageAsync("paged", cursor));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    [InlineData(1000)]
    public async Task OnePendingMatchKeepsHashValidationLegacyCaseAndGlobalReconciliation(int count)
    {
        await using var db = await _recorder.OpenWriteConnectionAsync();
        var seed = db.CreateCommand();
        seed.CommandText = """
            WITH RECURSIVE n(x) AS (SELECT 1 UNION ALL SELECT x+1 FROM n WHERE x<$count)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,mode_id,season_id)
            SELECT printf('%032x',x),'ROOMAA',42,'甲','乙','a','b','2026-01-01','ranked','season' FROM n;
            INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc)
            SELECT match_id,'{}','broken','pending',started_utc FROM matches;
            """;
        seed.Parameters.AddWithValue("$count", count);
        await seed.ExecuteNonQueryAsync();
        var id = count.ToString("x32");
        var item = Assert.Single(await _recorder.PendingRankedSettlementForMatchAsync(id));
        Assert.Equal(id, item.MatchId);
        Assert.NotNull(item.LoadError);
        Assert.Equal(id, Assert.Single(await _recorder.PendingRankedSettlementForMatchAsync(
            id.ToUpperInvariant())).MatchId);
        Assert.Equal(count, (await _recorder.ListRankedSettlementReconciliationAsync()).Count);
    }
}
