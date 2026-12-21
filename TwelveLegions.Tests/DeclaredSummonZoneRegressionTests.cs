using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class DeclaredSummonZoneRegressionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "反击后复核登场区域", MasterId = master ?? basis.MasterId,
            CardIds = [.. basis.CardIds], MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "declared-zone", "LOCAL", 172166,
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

    public static IEnumerable<object[]> Summons()
    {
        foreach (var actor in new[] { 0, 1 })
        {
            foreach (var discardTarget in new[] { true, false })
            {
                yield return [actor, "S01-0307", "S01-0303", discardTarget, false];
                yield return [actor, "ST01-03", "S01-0104", discardTarget, false];
                yield return [actor, "ST02-03", "ST02-09", discardTarget, false];
                yield return [actor, "ST05-03", "ST05-05", discardTarget, false];
            }
            yield return [actor, "ST02-03", "ST02-09", false, true];
        }
    }

    [Theory]
    [MemberData(nameof(Summons))]
    public void DoubleCounterCannotSummonTheDeclaredLegionFromTheDiscardPile(
        int actor, string sourceId, string targetId, bool discardTarget, bool fromLibrary)
    {
        var g = Create(actor, sourceId == "ST05-03" ? "ST05-M1" : null);
        var p = g.State.Players[actor];
        var foe = 1 - actor;
        int initialHp = p.Hp;
        Fund(p, 6);
        if (sourceId == "ST05-03")
            p.Morale.Add(new() { CardId = "ST05-C1", InstanceId = "power", IsGodPower = true });
        var source = Card(sourceId, "source", actor);
        if (sourceId == "S01-0307") p.Field[0][1] = source;
        else p.Hand.Add(source);
        (fromLibrary ? p.Library : p.Hand).Add(Card(targetId, "target", actor));
        p.Hand.Add(Card(targetId, "copy", actor));
        p.Hand.Add(Card("S01-0003", "other", actor));
        g.State.Players[foe].Hand.Add(Card("S01-0003", "payment", foe));
        SetCounter(g, foe, "S01-0016", "first");
        SetCounter(g, actor, "S01-0016", "second");
        Send(ref g, actor, sourceId == "S01-0307"
            ? new("activateAbility", "source", Ability: "alvidaSummon")
            : new("playCard", "source", Row: 0, Slot: 0), true);
        Drain(ref g, "mode:use", "first", "second", "payment", discardTarget ? "target" : "other",
            "target", "0:1");
        p = g.State.Players[actor];
        Assert.Single(g.State.Players[foe].Graveyard, c => c.InstanceId == "first");
        Assert.Single(p.Graveyard, c => c.InstanceId == "second");
        Assert.Single(p.Hand, c => c.InstanceId == "copy");
        if (sourceId == "S01-0307")
        {
            Assert.Single(p.Graveyard, c => c.InstanceId == "source");
            Assert.Equal(initialHp - 1, p.Hp);
        }
        if (sourceId == "ST01-03") Assert.Equal(1, p.ReturnedMoraleThisTurn);
        if (sourceId == "ST05-03") Assert.DoesNotContain(p.Morale, card => card.IsGodPower);
        if (discardTarget)
        {
            Assert.Null(p.Field[0][1]);
            Assert.Single(p.Graveyard, c => c.InstanceId == "target");
        }
        else
        {
            Assert.Equal("target", p.Field[0][1]?.InstanceId);
            Assert.False(p.Field[0][1]!.Tapped);
            Assert.DoesNotContain(p.Hand.Concat(p.Library).Concat(p.Graveyard), c => c.InstanceId == "target");
            Assert.Single(p.Graveyard, c => c.InstanceId == "other");
        }
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void PenelopeWithRingCanSummonInfiltratorAcrossTheField(int actor, bool ownFieldFull)
    {
        var g = Create(actor, "ST05-M1");
        var p = g.State.Players[actor];
        Fund(p, 4);
        p.Morale.Add(new() { CardId = "ST05-C1", InstanceId = "power", IsGodPower = true });
        p.Relic = Card("S02-0008", "ring", actor);
        p.Hand.Add(Card("ST05-03", "penelope", actor));
        p.Hand.Add(Card("S01-0004", "spy", actor));
        if (ownFieldFull)
            for (int i = 1; i < 6; i++)
                p.Field[i / 3][i % 3] = Card("ST05-05", $"ally-{i}", actor);
        Send(ref g, actor, new("playCard", "penelope", Row: 0, Slot: 0), true);
        Drain(ref g, "mode:use", "spy", $"battlefield:{1 - actor}", "0:1");
        var spy = g.State.Players[1 - actor].Field[0][1];
        Assert.Equal("spy", spy?.InstanceId);
        Assert.Equal(actor, spy!.OwnerIndex);
        Assert.True(spy.Tapped);
        Assert.DoesNotContain(g.State.Players[actor].Morale, card => card.IsGodPower);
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
