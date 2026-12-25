using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    public static IEnumerable<object[]> Round17Tactics()
    {
        foreach (var card in Catalog.Cards.Values.Where(c => c.CardType == "tactic" && !c.IsCounterTactic))
            foreach (var actor in new[] { 0, 1 })
                foreach (var branch in new[] { "minimum", "decline" })
                    yield return [card.Id, actor, branch];
    }

    private static IEnumerable<L12CardInstance> Round17PhysicalCards(L12PlayerState player)
    {
        foreach (var card in player.Hand.Concat(player.Graveyard).Concat(player.Library)
            .Concat(player.Resolving).Concat(player.Removed).Concat(player.ExtraRelics)
            .Concat(player.Field.SelectMany(row => row).OfType<L12CardInstance>()))
        {
            yield return card;
            foreach (var attached in card.AttachedCards) yield return attached;
        }
        if (player.Relic != null) yield return player.Relic;
    }

    [Theory]
    [MemberData(nameof(Round17Tactics))]
    public void Round17RepeatNeverCreatesAPhysicalCopy(string id, int actor, string branch)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        PreparePlayer(player, actor);
        PreparePlayer(enemy, 1 - actor);
        foreach (var seat in game.State.Players)
            foreach (var card in Round17PhysicalCards(seat)) card.OwnerIndex = seat.PlayerIndex;
        player.Field[0][0] = null;
        enemy.Field[1][2] = null;
        // Seed history independently of the original tactic's cost and faction requirements.
        player.LastActiveTacticCardId = id;
        player.LastActiveTacticTurnSerial = game.State.TurnSerial;
        player.Graveyard.Add(OriginCard(game, id, "original", actor));
        player.Hand.Add(OriginCard(game, "S01-0211", "repeat", actor));
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "repeat", Row:0, Slot:0), p =>
        {
            AssertPromptContract(p, id);
            return SelectChoices(game, p, branch);
        });
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.DeferredEffectStack);
        Assert.Null(game.State.PendingDefense);
        var physical = game.State.Players.SelectMany(Round17PhysicalCards).ToArray();
        Assert.DoesNotContain(physical, c => c.InstanceId.StartsWith("repeat-effect-", StringComparison.Ordinal));
        Assert.Single(physical, c => c.InstanceId == "original");
        Assert.Single(physical, c => c.InstanceId == "repeat");
        Assert.Equal(id, player.LastActiveTacticCardId);
        Assert.Equal(game.State.TurnSerial, player.LastActiveTacticTurnSerial);
        Assert.Contains(game.State.Events, e => e.Cards.Any(c => c.InstanceId.StartsWith("repeat-effect-", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(0, false, true)]
    [InlineData(1, false, true)]
    public void Round17SpyOwnerAndRepeatAfterRealTransfer(int owner, bool negate, bool same = false)
    {
        int actor = 1 - owner;
        var game = Round16Game(owner);
        var player = game.State.Players[actor];
        var sender = game.State.Players[owner];
        sender.Hand.Add(OriginCard(game, "S01-0004", "spy", owner));
        sender.Hand.Add(OriginCard(game, "EX02-0001", "payment", owner));
        var defense = sender.Field[1][1] = OriginCard(game, "S01-0016", "defense", owner);
        defense.Hidden = true;
        defense.SetRound = 0;
        var target = player.Field[0][1] = OriginCard(game, "EX02-0001", "buff", actor);
        player.Hand.Add(OriginCard(game, "S01-0009", "transfer", actor));
        player.Hand.Add(OriginCard(game, "S01-0211", "ptolemy", actor));
        var pair = new ReconnectingPair(game);
        pair.Resolve(owner, new("playCard", "spy", Row:0, Slot:0, TargetPlayerIndex:actor));
        Assert.Equal(owner, player.Field[0][0]!.OwnerIndex);
        pair.Resolve(owner, new("endTurn"), p => p.ValidChoices.Contains("skip") ? ["skip"] : null);
        int selection = 0;
        pair.Resolve(actor, new("playCard", "transfer"), p =>
        {
            if (p.Kind == "response") return negate && p.ValidChoices.Contains("defense") ? ["defense"] : ["pass"];
            if (p.Continuation == "stack-response-discard") return ["payment"];
            if (p.ValidChoices.Contains("spy") && (selection++ == 0 || same)) return ["spy"];
            return p.ValidChoices.Contains("buff") ? ["buff"] : null;
        });
        Assert.Null(player.Field[0][0]);
        Assert.Single(sender.Hand, c => c.InstanceId == "spy");
        Assert.Equal(negate || same ? 4000 : 6000, target.Troops);
        pair.Resolve(actor, new("playCard", "ptolemy", Row:0, Slot:0), p =>
            p.ValidChoices.Contains("buff") ? ["buff"] : null);
        Assert.Equal(negate || same ? 6000 : 8000, target.Troops);
        Assert.Single(sender.Hand, c => c.InstanceId == "spy");
        Assert.Single(player.Graveyard, c => c.CardId == "S01-0009");
        Assert.Equal("ptolemy", player.Field[0][0]?.InstanceId);
        pair.Step(actor, new("activateAbility", "spy", Ability:"destroyInfiltrator"), false);
        pair.Resolve(actor, new("endTurn"));
        Assert.Equal(4000, target.Troops);
    }

    private static void AssertRound17Terminal(L12GameEngine game, int? winner)
    {
        Assert.Equal(L12Phase.GameOver, game.State.Phase);
        Assert.Equal(winner, game.State.Winner);
        Assert.Equal(winner == null, game.State.EndedByRuleDraw);
        Assert.Single(game.State.Events, e => e.Type is "game-over" or "game-draw" or "game-invalid");
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Empty(game.State.DeferredEffectStack);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Empty(game.State.SuspendedCombatContexts);
        Assert.Null(game.State.PendingDefense);
        Assert.Null(game.State.ResponseWindow);
        Assert.False(game.State.IsResolvingStack);
        var restored = RestoreInteraction(game);
        Assert.Equal(game.ComputeStateHash(), restored.ComputeStateHash());
        foreach (var actor in new[] { 0, 1 })
            AssertRejectedSubmissionIsAtomic(restored, actor, new("endTurn"), "终局后换座");
    }

    [Theory]
    [InlineData(0, true, 0)]
    [InlineData(1, true, 0)]
    [InlineData(0, false, 0)]
    [InlineData(1, false, 0)]
    [InlineData(0, true, 1)]
    [InlineData(1, true, 1)]
    [InlineData(0, false, 1)]
    [InlineData(1, false, 1)]
    public void Round17InfiltratorDeathChecksOnlyOwnerLibrary(int owner, bool enemySide, int remaining)
    {
        var game = Round16Game(owner);
        var player = game.State.Players[owner];
        var enemy = game.State.Players[1 - owner];
        var controller = enemySide ? 1 - owner : owner;
        player.Hand.Add(OriginCard(game, "S01-0004", "spy", owner));
        player.Library.Clear();
        if (remaining == 1) player.Library.Add(OriginCard(game, "EX02-0001", "secret", owner));
        var pair = new ReconnectingPair(game);
        pair.Resolve(owner, new("playCard", "spy", Row:0, Slot:0, TargetPlayerIndex:controller));
        Assert.Equal(owner, game.State.Players[controller].Field[0][0]!.OwnerIndex);
        var before = enemy.Library.Count;
        pair.Resolve(owner, new("activateAbility", "spy", Ability:"destroyInfiltrator"));
        Assert.Null(game.State.Players[controller].Field[0][0]);
        Assert.Single(player.Graveyard, c => c.InstanceId == "spy");
        Assert.Equal(before, enemy.Library.Count);
        Assert.Empty(enemy.Hand);
        if (remaining == 0) AssertRound17Terminal(game, 1 - owner);
        else
        {
            Assert.Equal("secret", Assert.Single(player.Hand).InstanceId);
            Assert.Equal(L12Phase.Main, game.State.Phase);
            Assert.DoesNotContain("secret", JsonSerializer.Serialize(game.SnapshotFor(1 - owner)));
            Assert.DoesNotContain("secret", JsonSerializer.Serialize(game.SnapshotForSpectator()));
        }
    }

    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 0, 0)]
    [InlineData(0, 1, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 1, 1)]
    [InlineData(1, 1, 1)]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 0)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 2, 1)]
    public void Round17PtolemyPeaceDrawsAtExactlyOneBoundary(int actor, int mine, int theirs)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Library.RemoveRange(mine, player.Library.Count - mine);
        enemy.Library.RemoveRange(theirs, enemy.Library.Count - theirs);
        player.LastActiveTacticCardId = "S01-0015";
        player.LastActiveTacticTurnSerial = game.State.TurnSerial;
        player.Hand.Add(OriginCard(game, "S01-0211", "copy", actor));
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "copy", Row:0, Slot:0), p =>
            p.ValidChoices.Contains("yes") ? ["yes"] : null);
        Assert.Equal(mine, player.Hand.Count);
        Assert.Equal(mine == 0 ? 0 : theirs, enemy.Hand.Count);
        if (mine == 2 && theirs == 1)
        {
            Assert.Equal(L12Phase.Main, game.State.Phase);
            Assert.Null(game.State.Winner);
            Assert.Empty(enemy.Library);
            Assert.Empty(player.Library);
        }
        else AssertRound17Terminal(game, mine == 0 || theirs == 1 ? 1 - actor : mine == 1 ? null : actor);
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Round17WukongResetsBetweenTwoAuraPositions(int actor, bool nearAgain)
    {
        var game = Round16Game(actor, "S02-01M1");
        var player = game.State.Players[actor];
        player.Relic = OriginCard(game, "S02-0104", "reset", actor);
        player.Field[0][0] = OriginCard(game, "S02-0516", "aura", actor);
        player.Hand.Add(OriginCard(game, "S01-0009", "shift", actor));
        var pair = new ReconnectingPair(game);
        var transform = new L12Command("activateAbility", $"master-{actor}", Ability:"wukongTransform");
        void Enter(int count, int slot)
        {
            var payment = player.Morale.Take(count).Select(m => m.InstanceId).ToList();
            pair.Resolve(actor, transform, p => p.Kind == "active-target" ? payment
                : p.ValidChoices.Contains($"0:{slot}") ? [$"0:{slot}"]
                : p.ValidChoices.Contains("mode:none") ? ["mode:none"] : null);
        }
        Enter(2, 1);
        var first = player.Field[0][1]!;
        Assert.Equal(3000, first.Troops);
        pair.Resolve(actor, new("attack", first.InstanceId, Target:new L12AttackTarget("master")));
        if (game.State.PendingDefense != null) pair.Resolve(1 - actor, new("resolveDefense"));
        Assert.Same(first, player.MasterLegionState);
        Assert.Empty(first.ContinuousTroopsBonusLayers);
        Assert.Empty(first.TimedModifiers);
        pair.Resolve(actor, new("activateAbility", "reset", Ability:"shennongReset"), p =>
            p.ValidChoices.Contains("wukongTransform") ? ["wukongTransform"] : null);
        Enter(3, nearAgain ? 1 : 2);
        var second = player.Field[0][nearAgain ? 1 : 2]!;
        Assert.Equal(first.InstanceId, second.InstanceId);
        Assert.Equal(nearAgain ? 4000 : 3000, second.Troops);
        int pick = 0;
        pair.Resolve(actor, new("playCard", "shift"), p =>
            p.Kind == "field-legion" ? [pick++ == 0 ? "aura" : second.InstanceId] : null);
        Assert.Single(player.Hand, c => c.InstanceId == "aura");
        Assert.Empty(second.ContinuousTroopsBonusLayers);
        Assert.Equal(5000, second.Troops);
        pair.Resolve(actor, new("endTurn"));
        Assert.Empty(second.TimedModifiers);
        Assert.Empty(second.ContinuousTroopsBonusLayers);
        Assert.Same(second, player.MasterLegionState);
    }

    public static IEnumerable<object[]> Round17SharedReplacements()
    {
        foreach (var actor in new[] { 0, 1 })
        foreach (var first in new[] { 0, 1 })
        foreach (var reverse in new[] { false, true })
        foreach (var immortalFirst in new[] { false, true })
            yield return [actor, first, reverse, immortalFirst];
    }

    [Theory]
    [MemberData(nameof(Round17SharedReplacements))]
    public void Round17RingSplitsIntoCompetingHelenReplacements(int actor, int first, bool reverse, bool immortalFirst)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Hand.Clear();
        enemy.Hand.Clear();
        player.Hand.Add(OriginCard(game, "S01-0103", "cost", actor));
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "substitute", 1 - actor));
        for (var i = 0; i < 2; i++)
        {
            var ward = enemy.Field[0][i] = OriginCard(game, "S02-0515", $"helen-{i}", 1 - actor);
            ward.ImmortalUses = 1;
            ward.ImmortalUntilTurn = game.State.TurnSerial;
        }
        var pair = new ReconnectingPair(game);
        pair.Step(actor, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"));
        var discard = Assert.Single(game.State.PendingPrompts);
        pair.Step(actor, BuildPromptCommand(discard, ["cost"]));
        for (var i = 0; i < 4; i++)
        {
            var allocation = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("nezha-allocate", allocation.Data["action"]);
            pair.Step(actor, BuildPromptCommand(allocation, [$"helen-{(i + (reverse ? 1 : 0)) % 2}"]));
        }
        var prompts = game.State.PendingPrompts;
        Assert.Equal(2, prompts.Count);
        Assert.All(prompts, p =>
        {
            Assert.Contains("immortal", p.ValidChoices);
            Assert.Contains("substitute", p.ValidChoices);
        });
        Assert.DoesNotContain("substitute", JsonSerializer.Serialize(game.SnapshotFor(actor)));
        Assert.DoesNotContain("substitute", JsonSerializer.Serialize(game.SnapshotForSpectator()));
        var selected = Assert.Single(prompts, p => p.Data["cardInstanceId"] == $"helen-{first}");
        var other = Assert.Single(prompts, p => p != selected);
        var use = BuildPromptCommand(selected, [immortalFirst ? "immortal" : "substitute"]);
        var stale = BuildPromptCommand(other, ["substitute"]);
        pair.Step(1 - actor, BuildPromptCommand(selected, ["decline"]), false);
        pair.Step(actor, use, false);
        pair.Step(1 - actor, use);
        pair.Step(1 - actor, use, false);
        if (immortalFirst)
        {
            var remaining = Assert.Single(game.State.PendingPrompts);
            Assert.Equal(other.Data["cardInstanceId"], remaining.Data["cardInstanceId"]);
            pair.Step(1 - actor, BuildPromptCommand(remaining, ["substitute"]));
        }
        pair.Step(1 - actor, stale, false);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "substitute");
        Assert.Single(player.Graveyard, c => c.InstanceId == "cost");
        var saved = immortalFirst ? 1 - first : first;
        Assert.Equal(2000, enemy.Field[0][saved]!.Troops);
        Assert.Equal(1, enemy.Field[0][saved]!.ImmortalUses);
        Assert.Equal(1000, enemy.Field[0][1 - saved]!.Troops);
        Assert.Equal(0, enemy.Field[0][1 - saved]!.ImmortalUses);
    }

    public static IEnumerable<object[]> Round17AllocationCases()
    {
        foreach (var actor in new[] { 0, 1 })
        foreach (var ring in new[] { true, false })
        foreach (var previous in new[] { false, true })
        foreach (var portions in new[] { 2, 3, 6 })
            yield return [actor, ring, previous, portions];
    }

    [Theory]
    [MemberData(nameof(Round17AllocationCases))]
    public void Round17ReplacementCancelsWholeAllocationOnly(int actor, bool ring, bool previous, int portions)
    {
        var game = Round16Game(actor, ring ? "S03-01M1" : "S02-05D1");
        if (ring) Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Hand.Clear();
        enemy.Hand.Clear();
        if (ring) player.Hand.Add(OriginCard(game, "S01-0101", "cost", actor));
        if (previous) player.Hand.Add(OriginCard(game, "S01-0008", "siege", actor));
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "fuel", 1 - actor));
        var helen = enemy.Field[0][0] = OriginCard(game, "S02-0515", "ward", 1 - actor);
        var other = enemy.Field[1][1] = OriginCard(game, "S01-0101", "other", 1 - actor);
        var pair = new ReconnectingPair(game);
        if (previous) pair.Resolve(actor, new("playCard", "siege"));
        var prior = previous ? 1000 : 2000;
        Assert.Equal(prior, helen.Troops);
        var before = other.Troops;
        var source = ring ? player.SpecialZones.NezhaToken!.InstanceId : $"master-{actor}";
        pair.Step(actor, new("activateAbility", source, Ability:ring ? "nezhaRing" : "divinityPower"));
        pair.Step(actor, BuildPromptCommand(Assert.Single(game.State.PendingPrompts), [ring ? "cost" : "mode:damage"]));
        for (var i = 0; i < 6; i++)
        {
            var prompt = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("1000", prompt.Data["damagePerPortion"]);
            Assert.Equal(prior, helen.Troops);
            Assert.Equal(before, other.Troops);
            pair.Step(actor, BuildPromptCommand(prompt, [i == 0 || i >= 7 - portions ? "ward" : "other"]));
        }
        var choice = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("effect-lethal-replacement", choice.Continuation);
        var save = BuildPromptCommand(choice, ["fuel"]);
        pair.Resolve(1 - actor, save);
        pair.Step(1 - actor, save, false);
        Assert.Equal(prior, helen.Troops);
        Assert.Equal(previous ? 1 : 0, helen.TimedModifiers.Count);
        Assert.Equal(before - (6 - portions) * 1000, other.Troops);
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "fuel");
        Assert.Same(helen, enemy.Field[0][0]);
        pair.Resolve(actor, new("endTurn"), p => p.ValidChoices.Contains("skip") ? ["skip"] : null);
        Assert.Equal(2000, helen.Troops);
        Assert.Equal(before, other.Troops);
    }

    public static IEnumerable<object[]> Round17OtherReplacements()
    {
        foreach (var actor in new[] { 0, 1 })
        foreach (var ward in new[] { "S01-0410", "S01-0205", "S02-0504", "S02-0601" })
        foreach (var immortal in new[] { false, true })
            yield return [actor, ward, immortal];
    }

    [Theory]
    [MemberData(nameof(Round17OtherReplacements))]
    public void Round17ConcentratedRingSpendsJustOneReplacement(int actor, string id, bool immortal)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Hand.Add(OriginCard(game, "S01-0101", "cost", actor));
        var ward = enemy.Field[0][1] = OriginCard(game, id, "ward", 1 - actor);
        ward.ImmortalUses = 1;
        ward.ImmortalUntilTurn = game.State.TurnSerial;
        var choice = "sub";
        switch (id)
        {
            case "S01-0410":
                enemy.Field[1][0] = OriginCard(game, "ST04-05", "sub", 1 - actor);
                break;
            case "S01-0205":
                enemy.Field[1][0] = OriginCard(game, "S01-0212", "sub", 1 - actor);
                break;
            case "S02-0504":
                choice = "yes";
                break;
            case "S02-0601":
                choice = "sword";
                var trial = OriginCard(game, "S02-06S3", "trial", 1 - actor);
                trial.TrialCompleted = true;
                enemy.SpecialZones.Trials.Add(trial);
                ward.AttachedCards.Add(OriginCard(game, "S02-06S2", "sword", 1 - actor));
                break;
        }
        var powers = enemy.Morale.Count(m => m.IsGodPower && !m.Tapped);
        var pair = new ReconnectingPair(game);
        int offers = 0, hits = 0;
        pair.Resolve(actor, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), p =>
        {
            if (p.Data.GetValueOrDefault("action") == "nezha-discard") return ["cost"];
            if (p.Data.GetValueOrDefault("action") == "nezha-allocate")
            {
                hits++;
                return ["ward"];
            }
            if (!p.ValidChoices.Contains("immortal")) return null;
            offers++;
            Assert.Equal(2, p.ValidChoices.Count);
            Assert.Contains(choice, p.ValidChoices);
            return [immortal ? "immortal" : choice];
        });
        Assert.Equal(6, hits);
        Assert.Equal(1, offers);
        Assert.Same(ward, enemy.Field[0][1]);
        Assert.Equal(immortal ? 0 : 1, ward.ImmortalUses);
        Assert.Equal(immortal ? 1000 : ward.BaseTroops, ward.Troops);
        if (id == "S02-0504")
            Assert.Equal(powers - (immortal ? 0 : 1), enemy.Morale.Count(m => m.IsGodPower && !m.Tapped));
        else if (id == "S02-0601") Assert.Equal(immortal ? 1 : 0, ward.AttachedCards.Count);
        else Assert.Equal(immortal, enemy.Field[1][0]?.InstanceId == "sub");
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Round17SpearLethalDefenseAtOneLife(int actor, bool block)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S1");
        var enemy = game.State.Players[1 - actor];
        enemy.Hp = 1;
        enemy.Hand.Clear();
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "hunter", 1 - actor));
        var pair = new ReconnectingPair(game);
        var attack = new L12Command("activateAbility",
            game.State.Players[actor].SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSpear");
        pair.Resolve(actor, attack);
        Assert.NotNull(game.State.PendingDefense);
        var answer = new L12Command("resolveDefense", CardInstanceIds:block ? ["hunter"] : []);
        pair.Step(actor, answer, false);
        pair.Resolve(1 - actor, answer);
        pair.Step(1 - actor, answer, false);
        pair.Step(actor, attack, false);
        if (!block) AssertRound17Terminal(game, actor);
        else
        {
            Assert.Equal(1, enemy.Hp);
            Assert.Equal("hunter", Assert.Single(enemy.Graveyard).InstanceId);
            Assert.Equal(L12Phase.Main, game.State.Phase);
        }
    }
}
