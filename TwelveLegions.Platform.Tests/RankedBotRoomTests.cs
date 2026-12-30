using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class RankedBotRoomTests : IAsyncDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "ranked-bot-tests-" + Guid.NewGuid().ToString("N"));
    private readonly L12Catalog _catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
    private readonly MatchRecorder _recorder;
    private readonly L12PlatformStore _store;
    private DateTimeOffset _now = DateTimeOffset.UtcNow;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public RankedBotRoomTests()
    {
        Directory.CreateDirectory(_root);
        _store = new(Path.Combine(_root, "platform.json"), _catalog.PresetDecks, officialCards: _catalog.Cards);
        _recorder = new(Path.Combine(_root, "matches.db"), () => _now);
    }
    public async ValueTask DisposeAsync()
    {
        await _recorder.DisposeAsync();
        try { Directory.Delete(_root, true); } catch (IOException) { }
    }
    private L12PlatformStore Reopen()
        => new(Path.Combine(_root, "platform.json"), _catalog.PresetDecks, officialCards: _catalog.Cards);

    private L12RankedBots Pool()
    {
        var policy = _store.CaptureOperationsPolicy().ForRankedMatch(_now);
        var deck = _catalog.PresetDecks.First(d => L12DeckValidator.TryValidatePreset(_catalog, d, out _, policy.CardRestrictions));
        var model = new L12RankedBotStrategy.Model([], [], [], [], [], [], 50, 30, 20);
        return new(policy, [new(deck, model, new(50, 5, 0))]);
    }
    private (string Id, Guid Session) Human(L12RoomManager manager, string name)
    {
        var human = _store.Register(name, "Password123!").Account!;
        _store.SelectRankedFaction(human.Id, "order");
        var session = Guid.NewGuid();
        manager.Connect(session, human.Id, name);
        return (human.Id, session);
    }
    private static string? Match(IEnumerable<OutgoingMessage> messages, Guid session)
        => messages.Where(m => m.SessionId == session).Select(m => JsonSerializer.SerializeToElement(m.Payload, Json))
            .FirstOrDefault(p => p.GetProperty("type").GetString() == "matchmakingFound") is { ValueKind: JsonValueKind.Object } found
            ? found.GetProperty("matchId").GetString() : null;

    [Fact]
    public async Task WaitForHumansThenJoinRestoreAndSettle()
    {
        await _recorder.InitializeAsync();
        var manager = new L12RoomManager(_catalog, _recorder, _store, () => _now) { BotPool = Pool() };
        Assert.Throws<InvalidOperationException>(() => manager.Connect(Guid.NewGuid(), L12RankedBots.Ids[0], "bot"));
        var human = Human(manager, "human01");
        var rating = _store.HiddenRating(human.Id);
        Assert.Null(Match(await manager.JoinMatchmakingAsync(human.Session, "ranked", null), human.Session));
        _now = _now.AddSeconds(299);
        Assert.Null(Match(await manager.PollMatchmakingAsync(human.Session), human.Session));
        _now = _now.AddSeconds(202);
        var messages = await manager.PollMatchmakingAsync(human.Session);
        var match = Match(messages, human.Session);
        Assert.True(match != null, JsonSerializer.Serialize(messages.Select(m => m.Payload), Json));
        var bot = Assert.Single(await _recorder.BotStartsAsync(human.Id, _now));
        Assert.True(L12RankedBots.IsBot(bot));
        var restored = new L12RoomManager(_catalog, _recorder, _store, () => _now) { BotPool = Pool() };
        var restore = await restored.RestoreRankedRoomsAsync();
        Assert.Equal(1, restore.Restored);
        restored.Connect(human.Session, human.Id, "human01");
        await restored.TickRankedClocksAsync(_now);
        Assert.Equal(0, (await _recorder.GetRankedRuntimeCheckpointAsync(match))!.CommandSequence);
        var memory = new L12RankedBotStrategy.Memory();
        var decision = Pool().For(bot);
        int actions = 0;
        for (int step = 0; step < 20 && actions < 3; step++)
        {
            var state = Assert.IsType<L12JournalRecoveryState>(await _recorder.LoadJournalEngineAsync(match)).Engine;
            var clock = (await _recorder.GetRankedRuntimeCheckpointAsync(match))!;
            if (clock.Acting[0])
            {
                await restored.TickRankedClocksAsync(_now);
                Assert.Equal(clock.CommandSequence, (await _recorder.GetRankedRuntimeCheckpointAsync(match))!.CommandSequence);
                _now = _now.AddSeconds(5);
                await restored.TickRankedClocksAsync(_now);
                var after = (await _recorder.GetRankedRuntimeCheckpointAsync(match))!;
                Assert.Equal(clock.CommandSequence + 1, after.CommandSequence);
                if (after.StateRevision > clock.StateRevision) actions++;
            }
            else
            {
                Assert.True(clock.Acting[1]);
                var view = state.SnapshotFor(1);
                var cmd = L12RankedBotStrategy.Decide(_catalog, view, decision.Model, decision.Weights, memory);
                memory.Record(cmd, view);
                await restored.HandleActionAsync(human.Session, JsonSerializer.SerializeToElement(cmd, Json));
            }
        }
        Assert.Equal(3, actions);
        await restored.HandleActionAsync(human.Session, JsonSerializer.SerializeToElement(new { type = "surrender" }));
        await restored.TickRankedClocksAsync(_now);
        Assert.NotNull(_store.RankedSettlement(match, human.Id));
        Assert.NotNull(_store.RankedSettlement(match, bot));
        Assert.Equal(rating, _store.HiddenRating(human.Id));
        Assert.Contains(match, _store.ReadCommittedStatisticsExclusions().MatchIds);
        Assert.Contains(match, _store.RankedIntegrityExcludedMatchIds());
        Assert.DoesNotContain(match, (await _recorder.ListRankedAnalyticsMatchesAsync()).Select(r => r.MatchId));

        // The room recovery above uses the live store. Start a fresh store after settlement too.
        var reopened = Reopen();
        Assert.NotNull(reopened.RankedSettlement(match, human.Id));
        Assert.NotNull(reopened.RankedSettlement(match, bot));
        Assert.Equal(rating, reopened.HiddenRating(human.Id));
        Assert.Contains(match, reopened.RankedIntegrityExcludedMatchIds());
    }

    [Fact]
    public void ReopenKeepsBothSeatOrdersDrawsAndInvalidations()
    {
        var human = _store.Register("reloadHuman", "Password123!").Account!.Id;
        _store.SelectRankedFaction(human, "order");
        var bot = L12RankedBots.Ids[^1];
        L12RankedIntegrityContext Context(string kind) => new(_now.AddMinutes(-2), _now, 10, kind, null, null);
        _store.SettleRankedMatch("human-first", human, bot, 1);
        _store.SettleRankedDrawMatch("draw", bot, human, integrity: Context("agreed-draw"));
        string[] invalid = ["maintenance-invalidated", "both-operation-timeout",
            "both-total-timeout", "both-disconnect-timeout"];
        foreach (var kind in invalid)
            _store.RecordInvalidRankedMatch(kind, human, bot, null, null, Context(kind));

        var reopened = Reopen();
        var wins = reopened.RankedOverview(bot).Profile.Wins;
        reopened.SettleRankedMatch("human-first", human, bot, 1);
        Assert.Equal(wins, reopened.RankedOverview(bot).Profile.Wins);
        foreach (var id in new[] { human, bot })
        {
            Assert.NotNull(reopened.RankedSettlement("human-first", id));
            Assert.NotNull(reopened.RankedSettlement("draw", id));
            foreach (var kind in invalid) Assert.Null(reopened.RankedSettlement(kind, id));
        }
    }

    [Fact]
    public void BotIdentityIsBoundToOneRealPlayerAndTheSameMatch()
    {
        var human = _store.Register("caseHuman", "Password123!").Account!.Id;
        _store.SelectRankedFaction(human, "order");
        var bot = L12RankedBots.Ids[0];
        _store.SettleRankedMatch("first", bot, human, 1);
        _store.SettleRankedMatch("second", human, L12RankedBots.Ids[1], 0);

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(_root, "platform.db"), Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        using var query = db.CreateCommand();
        query.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1";
        var snapshot = Assert.IsType<string>(query.ExecuteScalar());
        var validate = typeof(L12PlatformStore).GetMethod("DeserializeDataAndValidate",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        Assert.NotNull(validate.Invoke(null, [snapshot]));
        void Reject(Action<JsonNode> edit)
        {
            var data = JsonNode.Parse(snapshot)!;
            edit(data);
            var error = Assert.Throws<TargetInvocationException>(() => validate.Invoke(null, [data.ToJsonString()]));
            Assert.IsType<InvalidDataException>(error.InnerException);
        }
        void RejectReplacement(string id, string replacement)
        {
            // Change all references together, otherwise a seat mismatch could mask an invalid identity.
            Reject(data =>
            {
                foreach (var field in new[] { "RankedIntegrityAudits", "RankedSettlements", "RankedSettlementProfileFacts" })
                {
                    var encoded = data[field]!.ToJsonString();
                    var changed = encoded.Replace(id, replacement, StringComparison.Ordinal);
                    Assert.NotEqual(encoded, changed);
                    data[field] = JsonNode.Parse(changed);
                }
            });
        }
        RejectReplacement(bot, "ranked-bot-21");
        RejectReplacement(bot, "RANKED-BOT-01");
        RejectReplacement(human, "missing-player");
        RejectReplacement(human, L12RankedBots.Ids[2]);
        Reject(d => d["RankedIntegrityAudits"]![0]!["FirstAccountId"] = L12RankedBots.Ids[1]);
        Reject(d => d["RankedIntegrityAudits"]![0]!["Winner"] = 0);
        Reject(d => d["RankedIntegrityAudits"]![0]!["RewardHeld"] = true);
        Reject(d => d["RankedIntegrityAudits"]!.AsArray().RemoveAt(0));
        Reject(d => d["RankedSettlements"]![0]!["AccountId"] = L12RankedBots.Ids[1]);
        Reject(d => d["RankedSettlements"]![0]!["SeasonId"] = "other-season");
        Reject(d => d["RankedSettlements"]!.AsArray().Clear());
        Reject(d => d["RankedSettlementProfileFacts"]![0]!["MatchId"] = "unrelated");
        Reject(d => d["RankedSettlementProfileFacts"]![0]!["FirstAfter"]!["AccountId"] = human);
        Reject(d => d["RankedSettlementProfileFacts"]!.AsArray().RemoveAt(0));
    }

    [Fact]
    public void ModelDirectoryIsPrivateAndBoundToSeason()
    {
        Assert.Null(L12RankedBots.Load(_catalog, null));
        Assert.Throws<InvalidDataException>(() => L12RankedBots.Load(_catalog, "relative"));
        if (Environment.GetEnvironmentVariable("L12_OFFLINE_MODEL_TEST") is not { } folder) return;
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(_catalog, folder));
        var entries = L12RankedBots.Ids.Select(pool.For).ToArray();
        Assert.Equal(6, entries.Select(e => e.Deck.MasterId).Distinct().Count());
        Assert.All(entries, e => Assert.NotEmpty(e.Model.Keep));
    }

    // Opt-in only. Each test owns a fresh store, recorder and simulated clock.
    // No production listener, remote database, external credentials or live queue.
    [Fact]
    public async Task MeasureIsolatedRooms()
    {
        if (Environment.GetEnvironmentVariable("L12_BOT_BENCHMARK") is not { } input) return;
        int count = int.Parse(input);
        Assert.Contains(count, new[] { 1, 3, 6 });
        var directory = Environment.GetEnvironmentVariable("L12_OFFLINE_MODEL_TEST");
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(_catalog, directory));
        _now = new DateTimeOffset(2026, 12, 30, 11, 30, 0, TimeSpan.FromHours(8));
        Assert.True(pool.Matches(_store.CaptureOperationsPolicy().ForRankedMatch(_now)));
        await _recorder.InitializeAsync();
        var manager = new L12RoomManager(_catalog, _recorder, _store, () => _now)
            { BotPool = pool, RankedBotRoomLimit = count };
        var origin = _now;
        var rooms = new List<(string Human, Guid Session, string Match, L12GameEngine Game,
            L12RankedBots.Entry Brain, L12RankedBotStrategy.Memory Memory)>();
        var bots = new HashSet<string>();
        for (int i = 0; i < count; i++)
        {
            var human = Human(manager, $"probe{i:D3}");
            // Queue serially with equal simulated start times. No tick runs until all have paired.
            _now = origin;
            await manager.JoinMatchmakingAsync(human.Session, "ranked", null);
            _now = origin.AddSeconds(501);
            var match = Match(await manager.PollMatchmakingAsync(human.Session), human.Session);
            Assert.NotNull(match);
            var bot = Assert.Single(await _recorder.BotStartsAsync(human.Id, _now));
            Assert.True(bots.Add(bot));
            var map = (System.Collections.IEnumerable)typeof(L12RoomManager)
                .GetField("_rooms", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                .GetValue(manager)!;
            var game = map.Cast<object>().Select(pair => pair.GetType().GetProperty("Value")!.GetValue(pair)!)
                .Select(room => (L12GameEngine)room.GetType().GetProperty("Game")!.GetValue(room)!)
                .Single(g => g.State.MatchId == match);
            rooms.Add((human.Id, human.Session, match, game, pool.For(bot), new()));
        }

        var times = new List<double>();
        int botRevisions = 0, humanRevisions = 0, activeSeconds = 0, humanRejected = 0;
        var process = System.Diagnostics.Process.GetCurrentProcess();
        process.Refresh();
        var cpuStart = process.TotalProcessorTime;
        var memoryAtStart = process.WorkingSet64;
        var maxResident = memoryAtStart;
        var allocated = GC.GetTotalAllocatedBytes(true);
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        for (int tick = 0; tick < 120; tick++)
        {
            _now = _now.AddSeconds(1);
            var active = rooms.Where(r => r.Game.State.Phase != L12Phase.GameOver).ToArray();
            if (active.Length == 0) break;
            activeSeconds += active.Length;
            long before = active.Sum(r => (long)r.Game.State.Revision);
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            await manager.TickRankedClocksAsync(_now);
            times.Add(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            botRevisions += (int)(active.Sum(r => (long)r.Game.State.Revision) - before);
            foreach (var room in active)
            {
                var s = room.Game.State;
                if (s.Phase == L12Phase.GameOver) continue;
                int actor = s.PendingPrompts.FirstOrDefault()?.PlayerIndex ?? s.ResponseWindow?.PriorityPlayer ??
                    (s.Phase == L12Phase.Mulligan ? (s.Players[1].MulliganDone ? 0 : 1)
                    : s.PendingDefense is {Stage:L12CombatStage.DefenseChoice} defense ? 1-defense.AttackerPlayer : s.ActivePlayer);
                if (actor != 1) continue;
                var snap = room.Game.SnapshotFor(1);
                var cmd = L12RankedBotStrategy.Decide(_catalog, snap, room.Brain.Model, room.Brain.Weights, room.Memory);
                room.Memory.Record(cmd, snap);
                await manager.HandleActionAsync(room.Session, JsonSerializer.SerializeToElement(cmd, Json));
                if (s.Revision != snap.Revision) humanRevisions++;
                else humanRejected++;
            }
            process.Refresh();
            maxResident = Math.Max(maxResident, process.WorkingSet64);
        }
        process.Refresh();
        var cpu = (process.TotalProcessorTime - cpuStart).TotalMilliseconds;
        times.Sort();
        var result = new { count, ticks = times.Count, activeSeconds, botRevisions, humanRevisions, humanRejected,
            elapsedMs = elapsed.ElapsedMilliseconds, cpuMs = cpu, residentStart = memoryAtStart, maxResident,
            allocatedBytes = GC.GetTotalAllocatedBytes(true) - allocated,
            tickP95 = times[(times.Count - 1) * 95 / 100], tickMax = times[^1] };
        Assert.True(botRevisions >= count * 3 && humanRevisions >= count * 3);
        foreach (var room in rooms)
        {
            if (room.Game.State.Phase != L12Phase.GameOver)
                await manager.HandleActionAsync(room.Session, JsonSerializer.SerializeToElement(new { type = "surrender" }));
            Assert.NotNull(_store.RankedSettlement(room.Match, room.Human));
            Assert.Contains(room.Match, _store.ReadCommittedStatisticsExclusions().MatchIds);
        }
        Console.WriteLine("LOAD " + JsonSerializer.Serialize(result));
    }

    [Fact]
    public async Task HumanPriorityAndDefaultOff()
    {
        await _recorder.InitializeAsync();
        var manager = new L12RoomManager(_catalog, _recorder, _store, () => _now) { BotPool = null };
        var human = Human(manager, "human11");
        await manager.JoinMatchmakingAsync(human.Session, "ranked", null);
        _now = _now.AddSeconds(501);
        Assert.Null(Match(await manager.PollMatchmakingAsync(human.Session), human.Session));
        manager.BotPool = Pool();
        await manager.PollMatchmakingAsync(human.Session);
        _now = _now.AddSeconds(501);
        var rival = Human(manager, "human12");
        Assert.NotNull(Match(await manager.JoinMatchmakingAsync(rival.Session, "ranked", null), human.Session));
        Assert.Empty(await _recorder.BotStartsAsync(human.Id, _now));
    }

    [Fact]
    public async Task QuotasSurviveReopenAndResetAtBeijingMidnight()
    {
        _now = new DateTimeOffset(2027, 1, 3, 15, 59, 59, TimeSpan.Zero);
        await _recorder.InitializeAsync();
        Task Start(int bot)
        {
            var game = new L12GameEngine(_catalog, Guid.NewGuid().ToString("N"), "TEST", 42, ["A", "B"],
                [_catalog.PresetDecks.First(), _catalog.PresetDecks.First()]);
            return _recorder.StartAsync(game, "ranked", L12RankedBots.Ids[bot], "human");
        }
        await Start(0);
        await Start(0);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(0));
        for (int i = 1; i <= 8; i++) await Start(i);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Start(9));
        await using var other = new MatchRecorder(Path.Combine(_root, "matches.db"), () => _now);
        Assert.Equal(10, (await other.BotStartsAsync("human", _now)).Count);
        _now = _now.AddSeconds(1);
        await Start(0);
        Assert.Single(await other.BotStartsAsync("human", _now));
    }

    [Fact]
    public void VisibleScoresOnlyWithIndependentLeaderboardAndStableReplay()
    {
        var human = _store.Register("human02", "Password123!").Account!.Id;
        _store.SelectRankedFaction(human, "order");
        string bot = L12RankedBots.Ids[0];
        var rating = _store.HiddenRating(human);
        for (int i = 0; i < 16; i++)
            _store.SettleRankedMatch("botcase" + i, bot, human, i % 2, "ST03-M1", "S01-04M1");
        var before = _store.RankedOverview(human).Profile;
        var botBefore = _store.RankedOverview(bot).Profile;
        Assert.True(before.Placed && botBefore.Placed);
        _store.SettleRankedMatch("botcase16", bot, human, 1);
        _store.SettleRankedMatch("botcase16", bot, human, 1);
        Assert.Equal(before.Wins + 1, _store.RankedOverview(human).Profile.Wins);
        Assert.True(_store.RankedOverview(human).Profile.SevenValue > before.SevenValue);
        Assert.Equal(botBefore.Losses + 1, _store.RankedOverview(bot).Profile.Losses);
        Assert.Equal(rating, _store.HiddenRating(human));
        var board = _store.RankedLeaderboard();
        Assert.Contains(board, e => e.Username == L12RankedBots.Name(bot) && e.FavoriteMasterId == null);
        Assert.Contains(board, e => e.Username == "human02" && e.FavoriteMasterId == null);
        Assert.Equal(20, L12RankedBots.Ids.Distinct().Count());
        Assert.False(Pool().Matches(_store.CaptureOperationsPolicy() with { DisasterCardIds = [] }));
        var rng = new Random(5);
        var waits = Enumerable.Range(0, 5).Select(t => Enumerable.Range(0, 100).Select(_ => L12RankedBots.WaitSeconds(t, rng)).ToArray()).ToArray();
        Assert.All(waits, row => { Assert.True(row.Distinct().Count() > 10); Assert.All(row, x => Assert.InRange(x, 300, 500)); });
        Assert.Equal(waits.Select(row => row.Average()).Order(), waits.Select(row => row.Average()));
    }
}
