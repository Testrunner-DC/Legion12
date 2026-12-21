using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class DeathSummonBattlefieldTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-21T01:00:00Z");

    private static L12GameEngine Create(int actor, string? master = null)
    {
        var basis = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "阵亡效果指定登场战场", MasterId = master ?? basis.MasterId,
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

    public static IEnumerable<object[]> Cases()
    {
        foreach (int owner in new[] { 0, 1 })
        foreach (string source in new[] { "S01-0407", "S01-0210", "S01-0308" })
        {
            yield return [owner, source, true, true];
            yield return [owner, source, true, false];
            yield return [owner, source, false, false];
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void DeathSummonSeparatesEligibleZoneOwnerFromDeclaredBattlefield(
        int owner, string sourceId, bool ring, bool cross)
    {
        var actor = 1 - owner;
        var (master, ordinary) = sourceId switch
        {
            "S01-0210" => ("S01-02M1", "S01-0212"),
            "S01-0308" => ("S01-03M1", "S01-0312"),
            _ => ("S01-04M2", "S01-0416"),
        };
        var game = Create(actor, master);
        var p = game.State.Players[owner];
        var fromHand = sourceId == "S01-0407";
        p.Field[0][0] = Card(sourceId, "source", owner);
        if (ring) p.Relic = Card("S02-0008", "ring", owner);
        var zone = fromHand ? p.Hand : p.Graveyard;
        zone.Add(Card("S01-0004", "infiltrator", owner));
        zone.Add(Card(ordinary, "ordinary", owner));
        var entry = ring ? "infiltrator" : "ordinary";
        var destination = cross ? actor : owner;
        var enemy = game.State.Players[actor];
        enemy.Field[0][1] = Card("S01-0002", "occupied", actor);
        enemy.Hand.Add(Card("S01-0418", "kill", actor));
        Fund(enemy, 4);
        Send(ref game, actor, new("playCard", "kill"), true);
        bool picked = false, selectedBoard = false, selectedSlot = false;
        for (int i = 0; !Idle(game); i++)
        {
            Assert.True(i < 20);
            var prompt = Assert.Single(game.State.PendingPrompts);
            string choice;
            if (prompt.ValidChoices.Contains("ordinary"))
            {
                Assert.Equal(owner, prompt.PlayerIndex);
                Assert.Equal(ring, prompt.ValidChoices.Contains("infiltrator"));
                choice = entry;
                picked = true;
            }
            else if (prompt.ValidChoices.Contains("battlefield:0"))
            {
                Assert.True(ring);
                Assert.Contains("battlefield:1", prompt.ValidChoices);
                selectedBoard = true;
                choice = $"battlefield:{destination}";
            }
            else if (prompt.Kind == "slot")
            {
                Assert.Equal(ring, selectedBoard);
                Assert.Equal(!cross, prompt.ValidChoices.Contains("0:1"));
                choice = "0:2";
                selectedSlot = true;
            }
            else choice = prompt.Kind == "response" ? "pass" : "source";
            Assert.Contains(choice, prompt.ValidChoices);
            var command = Resolve(prompt, choice);
            Send(ref game, prompt.PlayerIndex, command, true);
            RejectWithoutMutation(game, prompt.PlayerIndex, command);
        }
        Assert.True(picked && selectedSlot);
        var placed = Assert.IsType<L12CardInstance>(game.State.Players[destination].Field[0][2]);
        Assert.Equal(entry, placed.InstanceId);
        Assert.Equal(owner, placed.OwnerIndex);
        // 两种墓地召唤先活跃登场，渗透者自身的登场效果随后使它休整。
        Assert.Equal(fromHand || entry == "infiltrator", placed.Tapped);
        if (entry == "infiltrator")
        {
            Assert.True(placed.CannotSupport);
            Assert.True(placed.CannotAttack);
        }
        Assert.Null(game.State.Players[1 - destination].Field[0][2]);
        var after = game.State.Players[owner];
        Assert.DoesNotContain(fromHand ? after.Hand : after.Graveyard, c => c.InstanceId == entry);
        Assert.Contains(after.Graveyard, c => c.InstanceId == "source");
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
