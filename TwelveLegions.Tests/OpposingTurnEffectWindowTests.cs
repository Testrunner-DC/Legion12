using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class OpposingTurnEffectWindowTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string master)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "陆瑛加费窗口", MasterId = master,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "exorcist-turn-window", "LOCAL", 172166,
            ["甲", "乙"], [deck, deck], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, disasterMode: "all", utcNow: () => Now);
        game.State.PendingPrompts.Clear();
        game.State.ActivePlayer = actor;
        game.State.FirstPlayer = actor;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        foreach (var p in game.State.Players)
        {
            foreach (var row in p.Field) Array.Clear(row);
            p.Hand.Clear();
            p.Graveyard.Clear();
            p.Library.Clear();
            p.Morale.Clear();
            p.MoraleDeck.Clear();
            for (int i = 0; i < 14; i++)
                p.Library.Add(Card("S01-0003", $"library-{p.PlayerIndex}-{i}", p.PlayerIndex));
        }
        return game;
    }

    private static void Fund(L12PlayerState player, int n)
    {
        for (int i = 0; i < n; i++)
            player.Morale.Add(new() { InstanceId = $"pay-{player.PlayerIndex}-{i}", CardId = "S01-01C1" });
    }

    public static IEnumerable<object[]> Timings()
    {
        foreach (var seat in new[] { 0, 1 })
        {
            yield return [seat, 0, false, false, 3];
            yield return [seat, 1, false, false, 4];
            yield return [seat, 2, false, false, 3];
            yield return [seat, 1, true, false, 4];
            yield return [seat, 2, true, false, 3];
            yield return [seat, 1, false, true, 5];
            yield return [seat, 2, false, true, 3];
        }
    }

    [Theory]
    [MemberData(nameof(Timings))]
    public void RegencyEntrySurchargesOnlyTheNextActualTurn(int actor, int turns, bool extraTurn,
        bool secondEntry, int expectedCost)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var owner = game.State.Players[defender];
        var regency = Card("S01-0021", "regency", defender);
        regency.Hidden = true;
        regency.SetRound = 1;
        owner.Field[1][0] = regency;
        owner.Hand.Add(Card("S02-0001", "exorcist", defender));
        if (secondEntry)
        {
            owner.Hand.Add(Card("S02-0001", "second", defender));
            Fund(owner, 3);
        }
        var attacker = game.State.Players[actor];
        attacker.Hand.Add(Card("S02-0014", "idea", actor));
        attacker.Hand.Add(Card("S01-0016", "counter", actor));
        Fund(attacker, 11);
        Resolve(ref game, actor, new("activateAbility", $"master-{actor}", Ability: "nonLethal"));
        Assert.Contains(game.State.Players[defender].Field.SelectMany(row => row),
            card => card?.InstanceId == "exorcist");
        for (var i = 0; i < turns; i++)
        {
            if (i == 0 && extraTurn)
            {
                var serial = game.State.TurnSerial;
                game.State.DisasterDeck.Clear();
                game.State.DisasterDeck.Add(Card("S01-DS09", "ragnarok", actor));
                Assert.True(game.HandleGm(new L12GmCommand("triggerDisaster")).Accepted);
                Drain(ref game);
                Assert.Equal(serial + 1, game.State.TurnSerial);
                Assert.Equal(actor, game.State.ActivePlayer);
                Assert.Contains(game.State.Events, e => e.Type == "extra-turn" && e.PlayerIndex == actor);
            }
            else
            {
                Resolve(ref game, actor, new("endTurn"));
                Assert.Equal(defender, game.State.ActivePlayer);
                if (i == 0 && secondEntry) Resolve(ref game, defender, new("playCard", "second", Row: 0, Slot: 1));
                Resolve(ref game, defender, new("endTurn"));
            }
        }
        Assert.Equal(actor, game.State.ActivePlayer);
        Assert.Equal(L12Phase.Main, game.State.Phase);
        // A counter tactic is never subject to the active tactic surcharge.
        var ready = Ready(game, actor);
        Resolve(ref game, actor, new("playCard", "counter", Row: 1, Slot: 0));
        Assert.Equal(2, ready - Ready(game, actor));
        ready = Ready(game, actor);
        Resolve(ref game, actor, new("playCard", "idea"));
        Assert.Equal(expectedCost, ready - Ready(game, actor));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AnExistingSurchargeAndADeferredOneAffectSeparateTurns(int actor)
    {
        var defender = 1 - actor;
        var game = Create(defender, "S01-01M1");
        var owner = game.State.Players[defender];
        var attacker = game.State.Players[actor];
        Fund(owner, 5);
        Fund(attacker, 9);
        owner.Hand.Add(Card("S02-0001", "first", defender));
        owner.Hand.Add(Card("S02-0001", "exorcist", defender));
        owner.Hand.Add(Card("S01-0021", "regency", defender));
        attacker.Hand.Add(Card("S02-0014", "first-idea", actor));
        attacker.Hand.Add(Card("S02-0014", "next-idea", actor));
        Resolve(ref game, defender, new("playCard", "first", Row: 0, Slot: 1));
        Resolve(ref game, defender, new("playCard", "regency", Row: 1, Slot: 0));
        Resolve(ref game, defender, new("endTurn"));
        Resolve(ref game, actor, new("activateAbility", $"master-{actor}", Ability: "nonLethal"));
        Assert.Contains(game.State.Players[defender].Field.SelectMany(row => row),
            card => card?.InstanceId == "exorcist");
        var before = Ready(game, actor);
        Resolve(ref game, actor, new("playCard", "first-idea"));
        Assert.Equal(4, before - Ready(game, actor));
        Resolve(ref game, actor, new("endTurn"));
        Resolve(ref game, defender, new("endTurn"));
        before = Ready(game, actor);
        Resolve(ref game, actor, new("playCard", "next-idea"));
        Assert.Equal(4, before - Ready(game, actor));
    }

    [Theory]
    [InlineData(0, "ST01-06")]
    [InlineData(1, "ST01-06")]
    [InlineData(0, "S01-0112")]
    [InlineData(1, "S01-0112")]
    public void OpposingRegencyEntryGrantExpiresAtThisTurnEnd(int actor, string cardId)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var owner = game.State.Players[defender];
        var regency = Card("S01-0021", "regency", defender);
        regency.Hidden = true;
        regency.SetRound = 1;
        owner.Field[1][0] = regency;
        owner.Hand.Add(Card(cardId, "entrant", defender));
        var legion = cardId == "ST01-06";
        owner.Hand.Add(Card(legion ? "S01-0002" : "S02-0014", "payment", defender));
        Fund(owner, 6);
        Fund(game.State.Players[actor], 5);
        Resolve(ref game, actor, new("activateAbility", $"master-{actor}", Ability: "nonLethal"));
        var granted = game.State.Players[defender];
        Assert.Contains(granted.Field.SelectMany(row => row), c => c?.InstanceId == "entrant");
        Assert.Equal(1, legion ? granted.NextLegionEntryDiscount : granted.FreeTacticCount);
        Resolve(ref game, actor, new("endTurn"));
        var before = Ready(game, defender);
        Resolve(ref game, defender, new("playCard", "payment", Row: 0, Slot: 2));
        Assert.Equal(legion ? 4 : 3, before - Ready(game, defender));
        Assert.Equal(0, game.State.Players[defender].ReturnedMoraleThisTurn);
    }

    [Theory]
    [InlineData(0, "S01-0218")]
    [InlineData(1, "S01-0218")]
    [InlineData(0, "S01-0219")]
    [InlineData(1, "S01-0219")]
    public void OpposingZhugeArtifactDoesNotFundTheFollowingTurn(int actor, string artifact)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        var owner = game.State.Players[defender];
        owner.Field[0][0] = Card("S01-0111", "zhuge", defender);
        owner.Library.Insert(0, Card(artifact, "jar", defender));
        owner.Hand.Add(Card("S02-0014", "payment", defender));
        game.State.Players[actor].Hand.Add(Card("S02-0011", "arrows", actor));
        Fund(owner, 5);
        Fund(game.State.Players[actor], 3);
        Resolve(ref game, actor, new("playCard", "arrows"));
        var granted = game.State.Players[defender];
        Assert.Contains(granted.Graveyard, card => card.InstanceId == "zhuge");
        Assert.Contains(granted.Graveyard, card => card.InstanceId == "jar");
        Assert.Equal(1, granted.ReturnedMoraleThisTurn);
        if (artifact == "S01-0218") Assert.Equal(1, granted.FreeTacticCount);
        else Assert.Equal(2, granted.TemporaryMorale);
        Resolve(ref game, actor, new("endTurn"));
        var before = Ready(game, defender);
        Resolve(ref game, defender, new("playCard", "payment"));
        Assert.Equal(3, before - Ready(game, defender));
        Assert.Equal(0, game.State.Players[defender].ReturnedMoraleThisTurn);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SiegeDisablesEnemyRearSupportOnlyForTheTurnOfPlay(int actor)
    {
        var game = Create(actor, "S01-01M1");
        var defender = 1 - actor;
        game.State.Players[defender].Field[0][0] = Card("S01-0002", "front", defender);
        game.State.Players[defender].Field[1][0] = Card("S01-0002", "rear", defender);
        game.State.Players[actor].Hand.Add(Card("S01-0008", "siege", actor));
        Fund(game.State.Players[actor], 2);
        Resolve(ref game, actor, new("playCard", "siege"));
        Assert.True(game.State.Players[defender].BackRowCannotSupport);
        Resolve(ref game, actor, new("endTurn"));
        Assert.False(game.State.Players[defender].BackRowCannotSupport);
    }

    private static int Ready(L12GameEngine game, int seat)
        => game.State.Players[seat].Morale.Count(card => !card.Tapped);

    private static void Resolve(ref L12GameEngine game, int seat, L12Command command)
    {
        Send(ref game, seat, command);
        Drain(ref game);
    }

    private static void Drain(ref L12GameEngine game)
    {
        for (var i = 0; !Idle(game); i++)
        {
            Assert.True(i < 60);
            var q = Assert.Single(game.State.PendingPrompts);
            string[] priority = ["pass", "exorcist", "entrant", "zhuge", "mode:use", "play", "yes", "skip", "mode:none", "0:0"];
            var pick = priority.FirstOrDefault(key => q.ValidChoices.Contains(key)) ?? q.ValidChoices.FirstOrDefault();
            if (q.Kind == "target-morale") pick = q.ValidChoices.First(key => key != "skip");
            var multi = q.Kind == "order" || q.MinChoose > 1;
            var command = new L12Command("resolvePrompt", PromptId: q.PromptId,
                Choice: multi || q.MaxChoose == 0 ? null : pick,
                CardInstanceIds: multi ? [.. q.ValidChoices.Take(q.MaxChoose)] : null);
            RejectWithoutMutation(game, 1 - q.PlayerIndex, command);
            Send(ref game, q.PlayerIndex, command);
            RejectWithoutMutation(game, q.PlayerIndex, command);
        }
    }

    private static L12CardInstance Card(string id, string instance, int owner)
    {
        var d = Catalog.Cards[id];
        return new() { CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = d.Troops ?? 0,
            Troops = d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, TrialValue = d.TrialValue ?? 0, SummonRound = -1 };
    }

    private static void Send(ref L12GameEngine game, int player, L12Command command)
    {
        var result = game.Handle(player, command); Assert.True(result.Accepted, result.Error);
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash(); var revision = game.State.Revision;
        game = L12GameEngine.RestoreCheckpoint(Catalog, raw, game.RandomState!.Value, game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false, utcNow: () => Now);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash()); Assert.Equal(revision, game.State.Revision);
    }

    private static void RejectWithoutMutation(L12GameEngine game, int actor, L12Command command)
    {
        var raw = game.SerializeFullState(); var hash = game.ComputeStateHash();
        var random = game.RandomState; var sequence = game.CardFactSignalSequence;
        Assert.False(game.Handle(actor, command).Accepted);
        Assert.Equal(raw, game.SerializeFullState()); Assert.Equal(hash, game.ComputeStateHash());
        Assert.Equal(random, game.RandomState); Assert.Equal(sequence, game.CardFactSignalSequence);
    }

    private static bool Idle(L12GameEngine game) => game.State.PendingPrompts.Count == 0 && game.State.PendingDefense is null
        && game.State.EffectStack.Count == 0 && game.State.DeferredEffectStack.Count == 0 && game.State.PendingActivations.Count == 0
        && game.State.PendingTriggerBatches.Count == 0 && game.State.PendingTriggerStackCandidates.Count == 0
        && game.State.ResponseWindow is null && !game.State.IsResolvingStack;
}
