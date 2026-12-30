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
