using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class MatchRecorderAppendConcurrencyTests
{
    [Theory]
    [InlineData("friendly", false)]
    [InlineData("sandbox", false)]
    [InlineData(" Ranked ", true)]
    public async Task DeckGroupsAndSignalWatermarkSurviveModeFiltering(string mode, bool ranked)
    {
        await using var fixture = await Fixture.CreateAsync();
        var game = fixture.NewEngine(912);
        var first = game.CardFactSignals.First();
        var last = game.CardFactSignals.Max(signal => signal.Sequence);
        var count = game.CardFactSignals.Count;
        await fixture.Recorder.StartAsync(game, mode, decks: [
            new() { Name = "a", MasterId = "m", CardIds = ["A", "a", "B", " "],
                MoraleIds = ["A"], SpecialIds = ["C", "C"] },
            new() { Name = "b", MasterId = "m", CardIds = ["B", "B"],
                MoraleIds = ["A", "A"], SpecialIds = [] }
        ]);
        var signals = Assert.IsAssignableFrom<IList<L12CardFactSignal>>(game.CardFactSignals);
        signals.Add(first with { Sequence = last + 1 });
        game.ConcludeByAuthority(0, Fixture.Reason(912));
        var match = new PreparedMatch(game, 912);
        await fixture.AppendAsync(match);
        await fixture.AssertRecoveredOnceAsync(match);

        await using var connection = await fixture.Recorder.OpenWriteConnectionAsync();
        using var query = connection.CreateCommand();
        query.Parameters.AddWithValue("$id", game.State.MatchId);
        query.CommandText = """
            SELECT player_index,section,card_id,quantity FROM match_deck_cards
            WHERE match_id=$id ORDER BY player_index,section,card_id;
            """;
        var actual = new List<string>();
        await using (var rows = await query.ExecuteReaderAsync())
            while (await rows.ReadAsync())
                actual.Add($"{rows[0]}-{rows[1]}-{rows[2]}-{rows[3]}");
        Assert.Equal(new[] { "0-main-A-2", "0-main-B-1", "0-morale-A-1", "0-special-C-2",
            "1-main-B-2", "1-morale-A-2" }, actual);
        query.CommandText = "SELECT last_fact_signal_sequence FROM matches WHERE match_id=$id";
        Assert.Equal(last + 1, (long)(await query.ExecuteScalarAsync())!);
        query.CommandText = "SELECT count(*) FROM match_card_facts WHERE match_id=$id AND fact_key LIKE 'signal:%'";
        Assert.Equal(ranked ? count + 1L : 0L, (long)(await query.ExecuteScalarAsync())!);
    }

    [Fact]
    public async Task RankedSignalBatchRebindsNullsAndRejectsInvalidTailAtomically()
    {
        await using var fixture = await Fixture.CreateAsync();
        var game = fixture.NewEngine(914);
        var signals = Assert.IsAssignableFrom<IList<L12CardFactSignal>>(game.CardFactSignals);
        var first = signals[0];
        var last = signals.Max(row => row.Sequence);
        signals.Add(first with { Sequence = last + 1, PlayerIndex = 1, CardId = "X", CardInstanceId = "Y",
            SourceZone = "hand", DestinationZone = "field", Amount = 3, Data = new Dictionary<string, string> { ["n"] = "3" } });
        signals.Add(first with { Sequence = last + 2, PlayerIndex = null, CardId = null, CardInstanceId = null,
            SourceZone = null, DestinationZone = null, Amount = null, Data = null });
        signals.Add(first with { Sequence = last + 3, Kind = "unregistered" });
        await Assert.ThrowsAsync<InvalidDataException>(() => fixture.Recorder.StartAsync(game, "ranked"));
        Assert.Null(await fixture.Recorder.LoadLatestCheckpointAsync(game.State.MatchId));
        signals.RemoveAt(signals.Count - 1);
        await fixture.Recorder.StartAsync(game, "ranked");

        await using var db = await fixture.Recorder.OpenWriteConnectionAsync();
        using var query = db.CreateCommand();
        query.CommandText = """
            SELECT player_index,card_id,card_instance_id,source_zone,destination_zone,amount,metadata_json
            FROM match_card_facts WHERE match_id=$match AND fact_key IN ($before,$after) ORDER BY id;
            """;
        query.Parameters.AddWithValue("$match", game.State.MatchId);
        query.Parameters.AddWithValue("$before", $"signal:{last + 1}");
        query.Parameters.AddWithValue("$after", $"signal:{last + 2}");
        await using var reader = await query.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());
        Assert.Equal(1, reader.GetInt32(0));
        Assert.Equal("X", reader.GetString(1));
        Assert.Equal("Y", reader.GetString(2));
        Assert.Equal("hand", reader.GetString(3));
        Assert.Equal("field", reader.GetString(4));
        Assert.Equal(3, reader.GetInt32(5));
        Assert.Equal("{\"n\":\"3\"}", reader.GetString(6));
        Assert.True(await reader.ReadAsync());
        for (var column = 0; column < 6; column++) Assert.True(reader.IsDBNull(column));
        Assert.Equal("{}", reader.GetString(6));
        Assert.False(await reader.ReadAsync());
    }

    [Fact]
    public async Task UnregisteredSignalStillRollsBackFriendlyStart()
    {
        await using var fixture = await Fixture.CreateAsync();
        var game = fixture.NewEngine(913);
        var signals = Assert.IsAssignableFrom<IList<L12CardFactSignal>>(game.CardFactSignals);
        signals[0] = signals[0] with { Kind = "unregistered" };
        await Assert.ThrowsAsync<InvalidDataException>(() => fixture.Recorder.StartAsync(game));
        Assert.Null(await fixture.Recorder.LoadLatestCheckpointAsync(game.State.MatchId));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task InitialCheckpointMatchesCanonicalStateAndFailedStartCanRetry(bool cached, bool retry)
    {
        await using var fixture = await Fixture.CreateAsync();
        var game = fixture.NewEngine(911);
        var recorder = fixture.Recorder;
        var id = game.State.MatchId;
        if (cached) game.ComputeStateHash();
        if (retry)
        {
            recorder.StorageFailureInjector = stage =>
            {
                if (stage != "before-match-start-commit") return;
                Assert.False(recorder.InactivityWriteAvailable);
                throw new IOException("rollback start");
            };
            await Assert.ThrowsAsync<IOException>(() => recorder.StartAsync(game));
            recorder.StorageFailureInjector = null;
            Assert.True(recorder.InactivityWriteAvailable);
            Assert.Null(await recorder.LoadLatestCheckpointAsync(id));
        }

        await recorder.StartAsync(game);
        Assert.True(recorder.InactivityWriteAvailable);
        var checkpoint = Assert.IsType<L12PersistedCheckpoint>(await recorder.LoadLatestCheckpointAsync(id));
        Assert.Equal(0, checkpoint.Sequence);
        Assert.Equal(game.SerializeFullState(), checkpoint.StateJson);
        Assert.Equal(game.ComputeStateHash(), checkpoint.StateHash);
        Assert.Equal(checkpoint.StateHash, (await recorder.LoadJournalEngineAsync(id))!.Engine.ComputeStateHash());
    }

    [Fact]
    public async Task CheckpointHashEmitsCanonicalBytesOnceThenCachedAppendRecovers()
    {
        await using var fixture = await Fixture.CreateAsync();
        var match = await fixture.CreateConcludedMatchAsync(901);
        using var captured = new MatchRecorder.CheckpointCapture();
        var hash = match.Engine.ComputeStateHashTo(captured);
        var canonical = System.Text.Encoding.UTF8.GetBytes(match.Engine.SerializeFullState());
        Assert.Equal(canonical, captured.Bytes.ToArray());
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(canonical)), hash);
        using var cached = new MatchRecorder.CheckpointCapture();
        Assert.Equal(hash, match.Engine.ComputeStateHashTo(cached));
        Assert.True(cached.Bytes.IsEmpty);
        await fixture.AppendAsync(match);
        await fixture.AssertRecoveredOnceAsync(match);
    }

    [Fact]
    public void OversizedCaptureDropsTheEntirePrefixAndCannotRestartMidDocument()
    {
        using var capture = new MatchRecorder.CheckpointCapture();
        var bytes = new byte[MatchRecorder.CheckpointCapture.CapacityBytes];
        capture.Write(bytes, 0, bytes.Length);
        Assert.Equal(bytes.Length, capture.Bytes.Length);
        capture.Write("x"u8);
        Assert.True(capture.Bytes.IsEmpty);
        capture.Write(bytes, 0, 1);
        Assert.True(capture.Bytes.IsEmpty);
    }

    [Fact]
    public async Task SaturatedCaptureDoesNotBlockPersistenceOrTruncateCheckpoints()
    {
        await using var fixture = await Fixture.CreateAsync();
        var match = await fixture.CreateConcludedMatchAsync(902);
        var held = new List<MatchRecorder.CheckpointCapture>();
        try
        {
            for (var i = 0; i < 32; i++)
            {
                var slot = new MatchRecorder.CheckpointCapture();
                held.Add(slot);
                slot.Write("x"u8);
            }
            using var extra = new MatchRecorder.CheckpointCapture();
            extra.Write("y"u8);
            Assert.True(extra.Bytes.IsEmpty);
            await fixture.AppendAsync(match).WaitAsync(TimeSpan.FromSeconds(5));
            await fixture.AssertRecoveredOnceAsync(match);
        }
        finally
        {
            foreach (var capture in held) capture.Dispose();
        }
        using var next = new MatchRecorder.CheckpointCapture();
        next.Write("z"u8);
        Assert.True(next.Bytes.Span.SequenceEqual("z"u8));
    }

    [Fact]
    public async Task ExistingDisposeContractDoesNotTurnDurableHolderOrWaiterIntoFailure()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = await fixture.CreateConcludedMatchAsync(301);
        var next = await fixture.CreateConcludedMatchAsync(302);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (stage != "before-match-command-commit") return;
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("synthetic dispose barrier");
        };
        var holder = Task.Run(() => fixture.AppendAsync(first));
        Assert.True(entered.Wait(TimeSpan.FromSeconds(3)));
        var waiter = fixture.AppendAsync(next);
        try
        {
            Assert.False(waiter.IsCompleted);
            await fixture.Recorder.DisposeAsync();
        }
        finally { release.Set(); }
        await Task.WhenAll(holder, waiter).WaitAsync(TimeSpan.FromSeconds(5));
        fixture.Recorder.StorageFailureInjector = null;
        await fixture.AssertRecoveredOnceAsync(first);
        await fixture.AssertRecoveredOnceAsync(next);
    }

    [Fact]
    public async Task ContendedAppendAndCompletionReturnIncompleteTasksWithoutBlockingCaller()
    {
        await using var fixture = await Fixture.CreateAsync();
        var first = await fixture.CreateConcludedMatchAsync(1);
        var second = await fixture.CreateConcludedMatchAsync(2);
        var completionTarget = await fixture.CreateConcludedMatchAsync(3);
        await fixture.AppendAsync(completionTarget);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        using var cancelFailsafe = new ManualResetEventSlim();
        var held = 0;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (!string.Equals(stage, "before-match-command-commit", StringComparison.Ordinal)
                || Interlocked.CompareExchange(ref held, 1, 0) != 0)
                return;
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("synthetic append holder was not released");
        };

        var firstAppend = Task.Run(() => fixture.AppendAsync(first));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var failsafe = new Thread(() =>
        {
            if (!cancelFailsafe.Wait(TimeSpan.FromSeconds(2))) release.Set();
        })
        {
            IsBackground = true,
            Name = "match-recorder-append-test-failsafe",
        };
        failsafe.Start();

        Task<bool> completion;
        Task secondAppend;
        TimeSpan callElapsed;
        bool completionFinishedBeforeRelease;
        bool appendFinishedBeforeRelease;
        try
        {
            var stopwatch = Stopwatch.StartNew();
            completion = fixture.Recorder.CompleteAsync(completionTarget.Engine);
            secondAppend = fixture.AppendAsync(second);
            stopwatch.Stop();
            callElapsed = stopwatch.Elapsed;
            completionFinishedBeforeRelease = completion.IsCompleted;
            appendFinishedBeforeRelease = secondAppend.IsCompleted;
            release.Set();
            await Task.WhenAll(firstAppend, completion, secondAppend).WaitAsync(TimeSpan.FromSeconds(10));
        }
        finally
        {
            release.Set();
            cancelFailsafe.Set();
            failsafe.Join();
            fixture.Recorder.StorageFailureInjector = null;
        }

        Assert.True(callElapsed < TimeSpan.FromSeconds(1),
            $"contended persistence blocked its caller for {callElapsed.TotalMilliseconds:F0} ms");
        Assert.False(completionFinishedBeforeRelease);
        Assert.False(appendFinishedBeforeRelease);
        Assert.True(await completion);
        await fixture.AssertRecoveredOnceAsync(first);
        await fixture.AssertRecoveredOnceAsync(second);
        await fixture.AssertCompletedAsync(completionTarget);
    }

    [Fact]
    public async Task ThirtyFriendlyRoomsAppendRecoverAndDeduplicateIndependently()
    {
        await using var fixture = await Fixture.CreateAsync();
        var matches = new List<PreparedMatch>();
        for (var index = 0; index < 30; index++)
            matches.Add(await fixture.CreateConcludedMatchAsync(100 + index));

        await RunTogetherAsync(matches.Select(match => (Func<Task>)(async () =>
        {
            await fixture.AppendAsync(match);
            await Task.Yield();
            Assert.True(await fixture.Recorder.CompleteAsync(match.Engine));
        }))).WaitAsync(TimeSpan.FromSeconds(30));
        await RunTogetherAsync(matches.Select(match => (Func<Task>)(async () =>
        {
            await fixture.AppendAsync(match);
            Assert.False(await fixture.Recorder.CompleteAsync(match.Engine));
        })))
            .WaitAsync(TimeSpan.FromSeconds(30));

        foreach (var match in matches)
        {
            await fixture.AssertRecoveredOnceAsync(match);
            await fixture.AssertCompletedAsync(match);
        }
    }

    [Fact]
    public async Task FailedAppendOrCompletionReleasesGateAndLeavesOtherRoomWritable()
    {
        await using var fixture = await Fixture.CreateAsync();
        var failed = await fixture.CreateConcludedMatchAsync(201);
        var next = await fixture.CreateConcludedMatchAsync(202);
        var injected = 0;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (string.Equals(stage, "before-match-command-commit", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref injected, 1, 0) == 0)
                throw new IOException("synthetic append commit failure");
        };

        await Assert.ThrowsAsync<IOException>(() => fixture.AppendAsync(failed));
        Assert.Empty((await fixture.Recorder.GetMatchAsync(failed.Engine.State.MatchId))!.Commands);

        fixture.Recorder.StorageFailureInjector = null;
        await fixture.AppendAsync(next).WaitAsync(TimeSpan.FromSeconds(5));
        await fixture.AppendAsync(failed).WaitAsync(TimeSpan.FromSeconds(5));

        var completionInjected = 0;
        fixture.Recorder.StorageFailureInjector = stage =>
        {
            if (string.Equals(stage, "before-match-complete-commit", StringComparison.Ordinal)
                && Interlocked.CompareExchange(ref completionInjected, 1, 0) == 0)
                throw new IOException("synthetic match completion failure");
        };
        await Assert.ThrowsAsync<IOException>(() => fixture.Recorder.CompleteAsync(failed.Engine));
        Assert.Null((await fixture.Recorder.GetMatchAsync(failed.Engine.State.MatchId))!.Match.EndedUtc);

        fixture.Recorder.StorageFailureInjector = null;
        Assert.True(await fixture.Recorder.CompleteAsync(next.Engine).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.True(await fixture.Recorder.CompleteAsync(failed.Engine).WaitAsync(TimeSpan.FromSeconds(5)));

        await fixture.AssertRecoveredOnceAsync(next);
        await fixture.AssertRecoveredOnceAsync(failed);
        await fixture.AssertCompletedAsync(next);
        await fixture.AssertCompletedAsync(failed);
    }

    [Fact]
    public async Task QueuedRoomsKeepTheirOwnRequestErrorAndCommitWhenMiddleWriteFails()
    {
        await using var fixture = await Fixture.CreateAsync();
        var recorder = fixture.Recorder;
        var rooms = new List<L12GameEngine>();
        for (int i = 0; i < 5; i++)
            rooms.Add(await fixture.CreateRunningMatchAsync(500 + i));

        // All five appends must be queued before the first one can commit.
        var gate = (SemaphoreSlim)typeof(MatchRecorder).GetField("_appendWriteGate",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.GetValue(recorder)!;
        var attempts = 0;
        recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-match-command-commit" && Interlocked.Increment(ref attempts) == 3)
                throw new IOException("synthetic third transaction failure");
        };
        var writes = new List<Task>();
        await gate.WaitAsync();
        try
        {
            for (int i = 0; i < rooms.Count; i++)
            {
                var game = rooms[i];
                if (i == 0 || i == 3)
                {
                    var command = new L12Command("invalid");
                    var rejected = game.Handle(0, command);
                    Assert.False(rejected.Accepted);
                    writes.Add(recorder.AppendAsync(game, 1, 0, JsonSerializer.Serialize(command),
                        rejected, $"rejected-{i}"));
                }
                else
                {
                    var command = new L12GmCommand("setLife", 0, Value: 10 + i);
                    var result = game.HandleGm(command);
                    Assert.True(result.Accepted);
                    writes.Add(recorder.AppendAsync(game, 1, -1, JsonSerializer.Serialize(command),
                        result, i == 1 ? null : $"accepted-{i}"));
                }
            }
            Assert.All(writes, task => Assert.False(task.IsCompleted));
        }
        finally { gate.Release(); }
        await Assert.ThrowsAsync<IOException>(() => Task.WhenAll(writes).WaitAsync(TimeSpan.FromSeconds(10)));
        recorder.StorageFailureInjector = null;
        Assert.Equal(5, attempts);
        for (int i = 0; i < rooms.Count; i++)
        {
            var game = rooms[i];
            var detail = Assert.IsType<L12MatchDetail>(await recorder.GetMatchAsync(game.State.MatchId));
            var recovery = Assert.IsType<L12JournalRecoveryState>(
                await recorder.LoadJournalEngineAsync(game.State.MatchId));
            if (i == 2)
            {
                Assert.True(writes[i].IsFaulted);
                Assert.Empty(detail.Commands);
                Assert.Empty(recovery.ProcessedRequests);
                Assert.Equal(0, recovery.CommandSequence);
                continue;
            }
            Assert.True(writes[i].IsCompletedSuccessfully);
            var row = Assert.Single(detail.Commands);
            var rejected = i == 0 || i == 3;
            Assert.Equal(!rejected, row.Accepted);
            Assert.Equal(rejected, row.Error is not null);
            Assert.Equal(game.ComputeStateHash(), recovery.Engine.ComputeStateHash());
            if (i == 1) Assert.Empty(recovery.ProcessedRequests);
            else Assert.Equal(rejected ? $"rejected-{i}" : $"accepted-{i}",
                Assert.Single(recovery.ProcessedRequests).RequestId);
        }
    }

    private static Task RunTogetherAsync(IEnumerable<Func<Task>> operations)
    {
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var tasks = operations.Select(async operation =>
        {
            await start.Task;
            await operation();
        }).ToArray();
        start.SetResult();
        return Task.WhenAll(tasks);
    }

    internal sealed record PreparedMatch(L12GameEngine Engine, int Index);

    private sealed class Fixture : IAsyncDisposable
    {
        private readonly string _root;
        private readonly L12Catalog _catalog;

        private Fixture(string root, L12Catalog catalog, MatchRecorder recorder)
        {
            _root = root;
            _catalog = catalog;
            Recorder = recorder;
        }

        internal MatchRecorder Recorder { get; }

        internal static async Task<Fixture> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(),
                "l12-recorder-append-concurrency-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var catalog = L12Catalog.Load(
                Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            recorder.AttachCatalog(catalog);
            await recorder.InitializeAsync();
            return new Fixture(root, catalog, recorder);
        }

        internal L12GameEngine NewEngine(int index)
            => new L12GameEngine(_catalog,
                $"append-room-{index}-{Guid.NewGuid():N}", $"A{index:000}", 720900 + index,
                [$"player-{index}-a", $"player-{index}-b"], [0, 1], skipPreparation: true,
                stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);

        internal async Task<L12GameEngine> CreateRunningMatchAsync(int index)
        {
            var engine = NewEngine(index);
            await Recorder.StartAsync(engine, "friendly", $"account-{index}-a", $"account-{index}-b");
            return engine;
        }

        internal async Task<PreparedMatch> CreateConcludedMatchAsync(int index)
        {
            var engine = await CreateRunningMatchAsync(index);
            engine.ConcludeByAuthority(0, Reason(index));
            return new PreparedMatch(engine, index);
        }

        internal Task AppendAsync(PreparedMatch match)
            => Recorder.AppendAsync(match.Engine, 1, -1,
                JsonSerializer.Serialize(new
                {
                    type = "authorityConclusion",
                    reason = Reason(match.Index),
                    winner = match.Engine.State.Winner,
                    agreedDraw = match.Engine.State.EndedByAgreedDraw,
                }), CommandResult.Ok(), RequestId(match.Index));

        internal async Task AssertRecoveredOnceAsync(PreparedMatch match)
        {
            var expectedHash = match.Engine.ComputeStateHash();
            var detail = Assert.IsType<L12MatchDetail>(
                await Recorder.GetMatchAsync(match.Engine.State.MatchId));
            var command = Assert.Single(detail.Commands);
            Assert.Equal(1, command.Sequence);
            Assert.Equal(expectedHash, command.StateHash);

            var recovered = Assert.IsType<L12JournalRecoveryState>(
                await Recorder.LoadJournalEngineAsync(match.Engine.State.MatchId));
            Assert.Equal(1, recovered.CommandSequence);
            Assert.Equal(expectedHash, recovered.Engine.ComputeStateHash());
            var request = Assert.Single(recovered.ProcessedRequests);
            Assert.Equal(-1, request.PlayerIndex);
            Assert.Equal(RequestId(match.Index), request.RequestId);
            Assert.True(request.Accepted);
        }

        internal async Task AssertCompletedAsync(PreparedMatch match)
        {
            var detail = Assert.IsType<L12MatchDetail>(
                await Recorder.GetMatchAsync(match.Engine.State.MatchId));
            Assert.NotNull(detail.Match.EndedUtc);
            Assert.Equal(0, detail.Match.Winner!.Value);
            Assert.Equal(match.Engine.ComputeStateHash(), detail.Match.FinalHash);
        }

        public async ValueTask DisposeAsync()
        {
            Recorder.StorageFailureInjector = null;
            await Recorder.DisposeAsync();
            SqliteConnection.ClearAllPools();
            try
            {
                Directory.Delete(_root, recursive: true);
            }
            catch (IOException)
            {
                // A failed cleanup must not hide persistence assertions on Windows.
            }
        }

        internal static string Reason(int index) => $"synthetic append gate conclusion {index}";
        private static string RequestId(int index) => $"append-gate-request-{index}";
    }
}
