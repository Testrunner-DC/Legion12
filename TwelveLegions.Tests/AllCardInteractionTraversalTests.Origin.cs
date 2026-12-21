using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    private static L12GameEngine OriginGame(string master = "S01-04M2")
    {
        var game = CreateGame(Catalog.Cards[master], 122214);
        foreach (var player in game.State.Players)
        {
            foreach (var row in player.Field) Array.Clear(row);
            player.Hand.Clear();
            player.Graveyard.Clear();
            foreach (var card in player.Library) card.OwnerIndex = player.PlayerIndex;
        }
        return game;
    }

    private static L12CardInstance OriginCard(L12GameEngine game, string id, string key, int owner = 0)
    {
        var card = Invoke<L12CardInstance>(game, "CreateCard", id, key);
        card.OwnerIndex = owner;
        card.SummonRound = -1;
        return card;
    }

    private static void ResolveOriginCommand(L12GameEngine game, int player, L12Command command,
        Func<L12Prompt, List<string>?>? select = null)
    {
        for (var step = 0; step < 40; step++)
        {
            var result = game.Handle(player, command);
            Assert.True(result.Accepted, result.Error);
            if (game.State.PendingPrompts.FirstOrDefault() is { } prompt)
            {
                player = prompt.PlayerIndex;
                var choices = select?.Invoke(prompt) ?? (prompt.ValidChoices.Contains("pass")
                    ? ["pass"] : SelectChoices(game, prompt, "minimum"));
                command = BuildPromptCommand(prompt, choices);
            }
            else if (game.State.PendingDefense is { } defense)
            {
                player = 1 - defense.AttackerPlayer;
                command = new("resolveDefense");
            }
            else
            {
                Assert.Empty(game.State.EffectStack);
                Assert.Empty(game.State.PendingActivations);
                return;
            }
        }
        Assert.Fail("命令未完成结算");
    }

    [Theory]
    [InlineData("S01-0101", 2)]
    [InlineData("S01-0102", 1)]
    [InlineData("S01-0108", 1)]
    [InlineData("S01-0110", 1)]
    [InlineData("S01-0112", 1)]
    public void Origin_ReturnGodPowerForEnterCost(string id, int cost)
    {
        var game = OriginGame();
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        player.Morale.RemoveAll(m => !m.IsGodPower);
        var payment = player.Morale.Take(cost).Select(m => m.InstanceId).ToList();
        var unit = OriginCard(game, id, "unit");
        player.Hand.Add(unit);
        var target = OriginCard(game, "S02-0611", "target", 1);
        target.Tapped = true;
        enemy.Field[0][1] = target;
        ResolveOriginCommand(game, 0, new("playCard", "unit", Row: 0, Slot: 1), prompt =>
        {
            if (prompt.ValidChoices.Contains("mode:use")) return ["mode:use"];
            if (prompt.Kind == "target-morale") return payment;
            if (prompt.ValidChoices.Contains("target")) return ["target"];
            if (prompt.ValidChoices.Contains("unit")) return ["unit"];
            return null;
        });
        Assert.Equal(8 - cost, player.Morale.Count);
        Assert.DoesNotContain(player.Morale, m => payment.Contains(m.InstanceId));
        switch (id)
        {
            case "S01-0101": Assert.Contains(target, enemy.Graveyard); break;
            case "S01-0102": Assert.True(target.CannotUntapAtNextReset); break;
            case "S01-0108": Assert.True(unit.HasCharge); break;
            case "S01-0110": Assert.Equal(1, unit.ImmortalUses); break;
            case "S01-0112": Assert.Equal(1, player.FreeTacticCount); break;
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Origin_MageFindsTransferredCounterInEitherRow(int row)
    {
        var game = OriginGame();
        var owner = game.State.Players[0];
        var enemy = game.State.Players[1];
        var horse = OriginCard(game, "S02-0523", "horse");
        owner.Hand.Add(horse);
        owner.Field[0][0] = OriginCard(game, "S02-0514", "defender");
        enemy.Field[0][0] = OriginCard(game, "S01-0001", "attacker", 1);
        enemy.Hand.Add(OriginCard(game, "S02-0003", "mage", 1));
        ResolveOriginCommand(game, 0, new("playCard", "horse", Row: 1, Slot: 0));
        Assert.True(horse.Hidden);
        ResolveOriginCommand(game, 0, new("endTurn"));
        ResolveOriginCommand(game, 1, new("attack", "attacker", Target: new L12AttackTarget("legion", "defender")),
            prompt => prompt.ValidChoices.Contains("mode:use") ? ["mode:use"]
                : prompt.ValidChoices.Contains($"{row}:1") ? [$"{row}:1"] : null);
        Assert.Same(horse, enemy.Field[row][1]);
        Assert.False(horse.Hidden);
        ResolveOriginCommand(game, 1, new("playCard", "mage", Row: 0, Slot: 2),
            prompt => prompt.ValidChoices.Contains("mode:use") ? ["mode:use"]
                : prompt.ValidChoices.Contains("horse") ? ["horse"] : null);
        Assert.Null(enemy.Field[row][1]);
        Assert.Contains(horse, owner.Graveyard);
        Assert.DoesNotContain(horse, enemy.Graveyard);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(8)]
    public void Origin_WukongKeepsPaidStrengthUntilReturn(int count)
    {
        var game = OriginGame("S02-01M1");
        var player = game.State.Players[0];
        player.Hand.Add(OriginCard(game, "S01-0411", "grant"));
        var payment = player.Morale.Take(count).Select(m => m.InstanceId).ToList();
        ResolveOriginCommand(game, 0, new("activateAbility", "master-0", Ability: "wukongTransform"),
            prompt => prompt.Kind == "active-target" ? payment
                : prompt.ValidChoices.Contains("0:0") ? ["0:0"] : null);
        var ward = Assert.IsType<L12CardInstance>(player.Field[0][0]);
        Assert.Equal(count * 1000, ward.CurrentTroops);
        ResolveOriginCommand(game, 0, new("playCard", "grant", Row: 1, Slot: 1),
            prompt => prompt.ValidChoices.Contains(ward.InstanceId) ? [ward.InstanceId] : null);
        Assert.Equal(1, ward.ImmortalUses);
        var lethal = game.HandleGm(new L12GmCommand("destroyCard", TargetPlayer: 0, CardInstanceId: ward.InstanceId));
        Assert.False(lethal.Accepted);
        Assert.Equal(0, ward.ImmortalUses);
        Assert.Equal(1000, ward.CurrentTroops);
        Assert.Equal(count * 1000, ward.OriginalTroops);
        ResolveOriginCommand(game, 0, new("endTurn"));
        Assert.Same(ward, player.MasterLegionState);
        Assert.Null(ward.PersistentTroopsBeforeOverride);
        Assert.Null(ward.SetTroopsValue);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Origin_ImmortalChangesOnlyCurrentTroops(bool sword)
    {
        var game = OriginGame();
        var owner = game.State.Players[0];
        var enemy = game.State.Players[1];
        var ward = OriginCard(game, sword ? "S01-0417" : "S02-0611", "ward");
        enemy.Field[0][0] = OriginCard(game, "S01-0001", "attacker", 1);
        enemy.Hand.Add(OriginCard(game, "S02-0011", "arrows", 1));
        owner.Hand.Add(OriginCard(game, "S01-0411", "grant"));
        if (sword)
        {
            owner.Hand.Add(ward);
            ResolveOriginCommand(game, 0, new("playCard", "ward", Row: 0, Slot: 0));
            ResolveOriginCommand(game, 0, new("activateAbility", "S01-04M2", Ability: "kusanagi"),
                prompt => prompt.ValidChoices.Contains("0:0") ? ["0:0"] : null);
        }
        else owner.Field[0][0] = ward;
        Assert.Equal(5000, ward.Troops);
        ResolveOriginCommand(game, 0, new("playCard", "grant", Row: 1, Slot: 1),
            prompt => prompt.ValidChoices.Contains("ward") ? ["ward"] : null);
        Assert.Equal(1, ward.ImmortalUses);
        ResolveOriginCommand(game, 0, new("endTurn"));
        ResolveOriginCommand(game, 1, new("attack", "attacker", Target: new L12AttackTarget("legion", "ward")));
        Assert.Equal(1000, ward.CurrentTroops);
        Assert.Equal(5000, ward.OriginalTroops);
        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            Assert.IsType<L12RandomState>(game.RandomState), game.CardFactSignalSequence,
            game.AutoPassEmptyResponses, game.ConcealHiddenResponseAvailability);
        var offered = false;
        ResolveOriginCommand(game, 1, new("playCard", "arrows"), prompt =>
        {
            if (prompt.SourceCardId != "S02-0011" || !prompt.ValidChoices.Contains("grant")) return null;
            offered = true;
            Assert.DoesNotContain("ward", prompt.ValidChoices);
            return ["grant"];
        });
        Assert.True(offered);
        ResolveOriginCommand(game, 1, new("endTurn"));
        var restored = Assert.IsType<L12CardInstance>(game.State.Players[0].Field[0][0]);
        Assert.Equal("ward", restored.InstanceId);
        Assert.Equal(5000, restored.CurrentTroops);
        Assert.Null(restored.PersistentTroopsBeforeOverride);
    }
}
