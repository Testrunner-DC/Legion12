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
    public void MedjedUsesVisibleGuardAfterDamageWithoutReadingHiddenCards()
    {
        var basis = _catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition { Name = "guard", MasterId = "S01-02M3",
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [] };
        var game = new L12GameEngine(_catalog,"guard","guard",46,["A","B"],[deck,deck],
            skipPreparation:true,stateFormatVersion:L12PersistenceContract.CurrentStateFormatVersion);
        var state = game.State;
        state.Phase = L12Phase.Main;
        state.Round = 2;
        state.TurnSerial = 4;
        state.ActivePlayer = 1;
        object? Call(string method, params object[] args) => typeof(L12GameEngine)
            .GetMethods(System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
            .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(game,args);
        var guard = state.Players[0].Graveyard.First(c => c.CardId == "S01-0212");
        Call("QueueS1MasterDamageReaction",0,1,true);
        var bot = Pool().For(L12RankedBots.Ids[0]);
        var memory = new L12RankedBotStrategy.Memory();
        var w = bot.Weights with { GuardPlan = 2 };
        L12Command Decide() => L12RankedBotStrategy.Decide(_catalog,game.SnapshotFor(0),bot.Model,w,memory);
        var command = Decide();
        Assert.Contains(guard.InstanceId, command.CardInstanceIds!);
        var other = state.Players[1];
        other.Hand.Clear();
        Assert.Equal(command.CardInstanceIds,Decide().CardInstanceIds);
        for (int step=0; step<12 && !state.Players[0].Field.Any(row=>row.Contains(guard)); step++)
        {
            var actor=state.PendingPrompts.FirstOrDefault()?.PlayerIndex ?? state.ActivePlayer;
            var snap=game.SnapshotFor(actor);
            var cmd=L12RankedBotStrategy.Decide(_catalog,snap,bot.Model,w,memory);
            memory.Record(cmd,snap);
            var applied=game.Handle(actor,cmd);
            Assert.True(applied.Accepted,applied.Error);
        }
        Assert.Contains(guard,state.Players[0].Field.SelectMany(row=>row));
        Assert.False(guard.Tapped);
    }

    [Fact]
    public void VerifyLocalCutoverBundle()
    {
        if (Environment.GetEnvironmentVariable("L12_BOT_CUTOVER_TEST") is not { } directory) return;
        var combined = Assert.IsType<L12RankedBots>(L12RankedBots.Load(_catalog,directory));
        var current = _store.CaptureOperationsPolicy();
        var future = JsonSerializer.Deserialize<PolicyInput>(File.ReadAllText(Path.Join(directory,"next","season.json")),Json)!;
        var active = current with
        {
            Season = new(future.SeasonId,future.SeasonId,"active",future.StartsAt,future.EndsAt),
            DisasterCardIds = future.Disasters, CardRestrictions = future.Restrictions
        };
        var before = combined.ForAdmission(current,Unlock.AddSeconds(-1));
        var unlocked = combined.ForAdmission(current,Unlock);
        var next = combined.ForAdmission(active,future.StartsAt);
        Assert.NotNull(before);
        Assert.NotNull(unlocked);
        Assert.NotNull(next);
        Assert.NotSame(before,unlocked);
        Assert.NotSame(unlocked,next);
        Assert.Null(combined.ForAdmission(active,future.StartsAt.AddTicks(-1)));
        Assert.Null(combined.ForAdmission(active,future.EndsAt));
        Assert.Null(combined.ForAdmission(active with { CardRestrictions = [] },future.StartsAt));
        foreach (var selected in new[]{before,unlocked,next})
            Assert.Equal(6,L12RankedBots.Ids.Select(id => selected.For(id).Deck.MasterId).Distinct().Count());
    }

    private sealed record PolicyInput(string SeasonId, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
        string[] Disasters, L12CardRestrictionConfig[] Restrictions);

    private static readonly DateTimeOffset Unlock = new(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(8));

    [Fact]
    public void ModelSelectionRequiresTheEffectivePolicyAndPinsStartedGames()
    {
        var policy = _store.CaptureOperationsPolicy();
        var locked = policy.ForRankedMatch(Unlock.AddTicks(-1));
        var released = policy.ForRankedMatch(Unlock);
        var upcoming = released with { Season = new("future","future","active",Unlock.AddHours(6),Unlock.AddDays(30)) };
        var entries = new[] { Pool().For(L12RankedBots.Ids[0]) };
        var unlocked = new L12RankedBots(released, entries);
        var next = new L12RankedBots(upcoming, entries);
        var all = new L12RankedBots(locked, entries, unlocked, next);
        Assert.Throws<InvalidDataException>(() => new L12RankedBots(locked, entries, unlocked, unlocked));
        Assert.Same(all, all.ForAdmission(policy,Unlock.AddTicks(-1)));
        Assert.Same(unlocked, all.ForAdmission(policy,Unlock));
        Assert.Null(all.ForAdmission(upcoming,Unlock.AddHours(6).AddTicks(-1)));
        Assert.Null(all.ForAdmission(upcoming with {Season = upcoming.Season with {Status="draft"}},Unlock.AddHours(6)));
        Assert.Same(next, all.ForAdmission(upcoming,Unlock.AddHours(6)));
        Assert.Null(all.ForAdmission(upcoming,Unlock.AddDays(30)));
        Assert.Null(all.ForAdmission(upcoming with { DisasterCardIds = upcoming.DisasterCardIds.Reverse().ToArray() },Unlock.AddDays(1)));
        Assert.Null(all.ForAdmission(upcoming with { CardRestrictions = [new("EX02-0001",0)] },Unlock.AddDays(1)));
        Assert.Same(all,all.Resolve(locked));
        Assert.Same(next,all.Resolve(upcoming));
    }

    [Fact]
    public async Task CrossingUnlockDuringReservationRequeuesWithoutConsumingQuota()
    {
        await _recorder.InitializeAsync();
        _now = Unlock.AddMinutes(-10);
        var before = Pool();
        var after = _store.CaptureOperationsPolicy().ForRankedMatch(Unlock);
        var all = new L12RankedBots(_store.CaptureOperationsPolicy().ForRankedMatch(_now),
            [before.For(L12RankedBots.Ids[0])], new L12RankedBots(after,[before.For(L12RankedBots.Ids[0])]));
        var manager = new L12RoomManager(_catalog,_recorder,_store,()=>_now) {BotPool=all};
        var human = Human(manager,"clockseat");
        await manager.JoinMatchmakingAsync(human.Session,"ranked",null);
        _now=Unlock.AddSeconds(-1);
        manager.RankedMatchmakingBeforeFinalAdmissionInjector = () => { _now=Unlock; return Task.CompletedTask; };
        Assert.Null(Match(await manager.PollMatchmakingAsync(human.Session),human.Session));
        Assert.Equal(Unlock,_now);
        Assert.Empty(await _recorder.BotStartsAsync(human.Id,_now));
        manager.RankedMatchmakingBeforeFinalAdmissionInjector = null;
        Assert.NotNull(Match(await manager.PollMatchmakingAsync(human.Session),human.Session));
        Assert.Single(await _recorder.BotStartsAsync(human.Id,_now));
        await manager.HandleActionAsync(human.Session,JsonSerializer.SerializeToElement(new {type="surrender"}));
    }

    [Fact]
    public void PlacedPlayersExchangeRankAndKeepTheirRatingsAcrossRestart()
    {
        const string name = "rankcheck";
        var human = _store.Register(name,"Password123!").Account!.Id;
        var bot = L12RankedBots.Ids[3];
        _store.SelectRankedFaction(human,"order");
        var hidden = _store.HiddenRating(human);
        for (int i=0; i<16; i++)
            _store.SettleRankedMatch($"placed-{i}",bot,human,i%2);
        var botHidden = _store.HiddenRating(bot);
        var db = Reopen();
        var transitions = new List<object>();
        var leaders = new HashSet<string>();
        foreach (int winner in new[]{1,1,1,0,0,0})
        {
            string id = "after-placement-" + transitions.Count;
            var a = db.RankedOverview(human).Profile;
            var b = db.RankedOverview(bot).Profile;
            Assert.True(a.Placed && b.Placed);
            db.SettleRankedMatch(id,bot,human,winner,"S01-01M2","S01-04M1");
            db = Reopen();
            db.SettleRankedMatch(id,bot,human,winner,"S01-01M2","S01-04M1");
            var board = db.RankedLeaderboard();
            var real = Assert.Single(board,x => x.Username==name);
            var ai = Assert.Single(board,x => x.Username==L12RankedBots.Name(bot));
            var ra = db.RankedOverview(human).Profile;
            var rb = db.RankedOverview(bot).Profile;
            Assert.Equal(ra.SevenValue,real.SevenValue);
            Assert.Equal(rb.SevenValue,ai.SevenValue);
            Assert.Equal(a.Wins+winner,real.Wins);
            Assert.Equal(b.Wins+1-winner,ai.Wins);
            Assert.Equal(a.Losses+1-winner,real.Losses);
            Assert.Equal(b.Losses+winner,ai.Losses);
            Assert.True(winner==1 ? real.SevenValue>a.SevenValue && ai.SevenValue<b.SevenValue
                : real.SevenValue<a.SevenValue && ai.SevenValue>b.SevenValue);
            Assert.Equal(hidden,db.HiddenRating(human));
            Assert.Equal(botHidden,db.HiddenRating(bot));
            Assert.Contains(id,db.ReadCommittedStatisticsExclusions().MatchIds);
            Assert.Contains(id,db.RankedIntegrityExcludedMatchIds());
            Assert.Null(ai.FavoriteMasterId);
            Assert.Null(real.FavoriteMasterId);
            if (real.SevenValue!=ai.SevenValue)
                Assert.Equal(real.SevenValue>ai.SevenValue,real.Rank<ai.Rank);
            leaders.Add(board.First().Username);
            transitions.Add(new {winner, humanBefore=a.SevenValue, botBefore=b.SevenValue,
                humanAfter=real.SevenValue, botAfter=ai.SevenValue, humanRank=real.Rank, botRank=ai.Rank});
        }
        Assert.Equal(2,leaders.Count);
        if (Environment.GetEnvironmentVariable("L12_RANKED_SCORE_PROOF") is { } path)
            File.WriteAllText(path,JsonSerializer.Serialize(transitions,Json));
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
        var placedProof = Environment.GetEnvironmentVariable("L12_PLACED_ROOM_PROOF");
        if (placedProof != null) Assert.Equal(1,count);
        Assert.Contains(count, new[] { 1, 3, 6 });
        var directory = Environment.GetEnvironmentVariable("L12_OFFLINE_MODEL_TEST");
        var pool = Assert.IsType<L12RankedBots>(L12RankedBots.Load(_catalog, directory));
        _now = placedProof == null ? Unlock.AddDays(-2).AddHours(11.5) : Unlock.AddHours(1);
        var selected = Assert.IsType<L12RankedBots>(pool.ForAdmission(_store.CaptureOperationsPolicy(),_now));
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
            // In a fresh test store seed only the selected pair's placement history
            // before the first command. The new match goes through normal room settlement.
            if (placedProof != null)
            {
                for (int n=0; n<16; n++) _store.SettleRankedMatch("fixture-"+n,bot,human.Id,n%2);
                Assert.True(_store.RankedOverview(human.Id).Profile.Placed && _store.RankedOverview(bot).Profile.Placed);
            }
            rooms.Add((human.Id, human.Session, match, game, selected.For(bot), new()));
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
        for (int tick = 0; tick < (placedProof == null ? 120 : 2400); tick++)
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
            if (placedProof != null)
            {
                Assert.Equal(L12Phase.GameOver,room.Game.State.Phase);
                var db = Reopen();
                var bot = bots.Single();
                var a = db.RankedSettlement(room.Match,room.Human)!;
                var b = db.RankedSettlement(room.Match,bot)!;
                Assert.False(a.Placement || b.Placement);
                Assert.NotEqual(a.Won,b.Won);
                Assert.Equal(a.After,db.RankedLeaderboard().Single(x=>x.Username=="probe000").SevenValue);
                Assert.Equal(b.After,db.RankedLeaderboard().Single(x=>x.Username==L12RankedBots.Name(bot)).SevenValue);
                Assert.DoesNotContain(room.Match,(await _recorder.ListRankedAnalyticsMatchesAsync()).Select(x=>x.MatchId));
                File.WriteAllText(placedProof,JsonSerializer.Serialize(new {room.Game.State.Round,room.Game.State.Winner,
                    room.Game.State.WinnerReason,botRevisions,humanRevisions,humanRejected,
                    human=new {a.Before,a.After,a.Delta},opponent=new {b.Before,b.After,b.Delta}},Json));
            }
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
