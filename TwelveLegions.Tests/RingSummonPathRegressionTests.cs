using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class RingSummonPathRegressionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "戒指战场选择", MasterId = master ?? basis.MasterId,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "ring-zone", "LOCAL", 172166,
            ["甲", "乙"], [deck, deck], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2, disasterMode: "none", utcNow: () => Now);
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

    private static void Drain(ref L12GameEngine game, params string[] prefer)
    {
        for (int i = 0; !Idle(game); i++)
        {
            Assert.True(i < 60);
            var q = Assert.Single(game.State.PendingPrompts);
            var pick = prefer.FirstOrDefault(s => q.ValidChoices.Contains(s))
                ?? (q.Kind == "response" ? "pass" : q.ValidChoices.FirstOrDefault());
            var ids = q.ValidChoices.Where(s => s is not ("skip" or "cancel")).Take(q.MinChoose).ToList();
            var cmd = Resolve(q, pick ?? string.Empty);
            if (q.Data.GetValueOrDefault("placementMode") == "all-bottom")
                cmd = cmd with { Choice = null, TopCardInstanceIds = [], BottomCardInstanceIds = ids };
            else if (q.MinChoose > 1 || q.Kind == "order")
                cmd = cmd with { Choice = null, CardInstanceIds = ids };
            RejectWithoutMutation(game, 1 - q.PlayerIndex, cmd);
            Send(ref game, q.PlayerIndex, cmd, true);
            RejectWithoutMutation(game, q.PlayerIndex, cmd);
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void HorusWithRingCanSelectOpponentEvenWhenOwnersFieldIsFull(int actor, bool free)
    {
        var g = Create(actor, "ST02-M1");
        var p = g.State.Players[actor];
        p.Relic = Card("S02-0008", "ring", actor);
        p.Graveyard.Add(Card("S01-0004", "spy", actor));
        for (int i = 0; i < 6; i++) p.Field[i / 3][i % 3] = Card("ST02-09", $"filler-{i}", actor);
        if (free)
        {
            p.Field[0][0] = Card("ST03-07", "kane", actor);
            p.Library[0] = Card("S02-0006", "faith", actor);
            Send(ref g, actor, new("activateAbility", "kane", Ability: "kaneMillOne"), true);
        }
        else
        {
            p.Field[0][0] = Card("S01-0212", "guard1", actor);
            p.Field[0][1] = Card("S01-0212", "guard2", actor);
            Send(ref g, actor, new("activateAbility", $"master-{actor}", Ability: "horusRevive"), true);
        }
        Drain(ref g, "mode:use", "horusRevive", "mode:tomb-guards", "spy", $"battlefield:{1 - actor}", "0:1", "yes");
        AssertSpy(g, actor);
        p = g.State.Players[actor];
        if (free)
        {
            Assert.Single(p.Graveyard, c => c.InstanceId == "faith");
            Assert.Equal("filler-1", p.Field[0][1]?.InstanceId);
        }
        else Assert.Equal(2, p.Graveyard.Count(c => c.CardId == "S01-0212"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void HiddenPassUsesTheSelectedEnemyBattlefieldAndPaysOnce(int actor)
    {
        int enemy = 1 - actor;
        var g = Create(enemy, "S01-01M1");
        var p = g.State.Players[actor];
        p.Relic = Card("S02-0008", "ring", actor);
        p.Hand.Add(Card("S01-0004", "spy", actor));
        Fund(p, 1);
        SetCounter(g, actor, "ST01-10", "hidden-pass");
        g.State.Players[enemy].Field[0][0] = Card("ST01-05", "attacker", enemy);
        Send(ref g, enemy, new("attack", "attacker", Target: new("master")), true);
        for (int i = 0; i < 12 && g.State.PendingDefense is not null; i++)
        {
            if (g.State.PendingPrompts.Count == 0)
            {
                Send(ref g, actor, new("resolveDefense", CardInstanceIds: []), true);
                continue;
            }
            var prompt = Assert.Single(g.State.PendingPrompts);
            if (prompt.Kind != "response") break;
            Send(ref g, prompt.PlayerIndex, Resolve(prompt, "pass"), true);
        }
        Drain(ref g, "mode:use", "spy", $"battlefield:{enemy}", "0:1");
        AssertSpy(g, actor);
        Assert.Single(g.State.Players[actor].Graveyard, c => c.InstanceId == "hidden-pass");
        Assert.Equal(1, g.State.Players[actor].ReturnedMoraleThisTurn);
    }

    private static void AssertSpy(L12GameEngine g, int actor)
    {
        var spy = g.State.Players[1 - actor].Field[0][1];
        Assert.Equal("spy", spy?.InstanceId);
        Assert.Equal(actor, spy!.OwnerIndex);
        Assert.True(spy.Tapped);
        var p = g.State.Players[actor];
        Assert.DoesNotContain(p.Hand.Concat(p.Graveyard), c => c.InstanceId == "spy");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void DesertRuleCannotSummonAnUnprintedDisasterLevelForZeroDiscards(int actor)
    {
        var g = Create(actor, "ST02-M1");
        var p = g.State.Players[actor];
        p.Relic = Card("S02-0008", "ring", actor);
        p.Hand.Add(Card("S01-0004", "spy", actor));
        p.Hand.Add(Card("ST02-09", "cobra", actor));
        p.Hand.Add(Card("S02-0207", "desert", actor));
        Fund(p, 5);
        p.Field[0][0] = Card("ST02-09", "cost", actor);
        Send(ref g, actor, new("playCard", "desert"), true);
        var discard = Assert.Single(g.State.PendingPrompts);
        Assert.Equal(0, discard.MinChoose);
        Send(ref g, actor, Resolve(discard, "") with { Choice = null, CardInstanceIds = [] }, true);
        Assert.DoesNotContain(g.State.PendingPrompts, q => q.ValidChoices.Contains("spy") || q.ValidChoices.Contains("cobra"));
        Assert.True(Idle(g));
        p = g.State.Players[actor];
        Assert.Single(p.Hand, c => c.InstanceId == "spy");
        Assert.Single(p.Hand, c => c.InstanceId == "cobra");
        Assert.Equal("cost", p.Field[0][0]?.InstanceId);
    }

    private static void SetCounter(L12GameEngine game, int owner, string cardId, string instanceId)
    {
        var card = Card(cardId, instanceId, owner); card.Hidden = true; card.SetRound = 0;
        game.State.Players[owner].Field[1][0] = card;
    }

    private static L12CardInstance Card(string id, string instance, int owner, int? troops = null)
    {
        var d = Catalog.Cards[id];
        return new() { CardId = id, InstanceId = instance, OwnerIndex = owner, Name = d.NameZh, CardType = d.CardType,
            IsCounterTactic = d.IsCounterTactic, Faction = d.Faction, ImageUrl = d.ImageUrl,
            Cost = d.Cost ?? 0, HasPrintedCost = d.Cost.HasValue, EffectText = d.Effect, Traits = [.. d.Traits],
            Profession = d.Profession, EffectiveProfession = d.Profession, BaseTroops = troops ?? d.Troops ?? 0,
            Troops = troops ?? d.Troops ?? 0, DisasterLevel = d.DisasterLevel ?? 0, TrialValue = d.TrialValue ?? 0, SummonRound = -1 };
    }

    private static L12Command Resolve(L12Prompt p, string choice) => new("resolvePrompt", PromptId: p.PromptId,
        Choice: choice, ActivationId: p.ActivationId, SourceInstanceId: p.SourceInstanceId, SourceCardId: p.SourceCardId,
        Step: p.Step, CreatedRevision: p.CreatedRevision, Controller: p.Controller);

    private static void Send(ref L12GameEngine game, int player, L12Command command, bool restore)
    {
        var result = game.Handle(player, command); Assert.True(result.Accepted, result.Error);
        if (!restore) return;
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
