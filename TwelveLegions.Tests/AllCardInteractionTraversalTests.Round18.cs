using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    public static IEnumerable<object[]> Round18Departures()
    {
        foreach (var card in Catalog.Cards.Values.Where(c => c.CardType == "legion"
            && (c.Effect?.Contains("阵亡时") == true || c.Effect?.Contains("离场时") == true)))
            foreach (var actor in new[] { 0, 1 })
                foreach (var slot in new[] { 0, 2 })
                    yield return [card.Id, actor, slot];
    }

    [Theory]
    [MemberData(nameof(Round18Departures))]
    public void Round18SimultaneousVolleyPreservesForeignOwnerAndDrainsTriggers(string id, int actor, int slot)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        var focus = enemy.Field[0][slot] = OriginCard(game, id, "focus", 1 - actor);
        focus.Troops = Math.Min(2000, focus.Troops);
        enemy.Field[0][1] = OriginCard(game, "S01-0110", "mozi", 1 - actor);
        enemy.Field[0][2 - slot] = OriginCard(game, "S01-0004", "foreign", actor);
        player.Hand.Add(OriginCard(game, "S01-0005", "volley", actor));
        var before = player.Library.Count;
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "volley"), p =>
        {
            AssertPromptContract(p, id);
            if (p.ValidChoices.Contains("mode:front")) return ["mode:front"];
            return SelectChoices(game, p, "decline");
        });
        Assert.Single(player.Graveyard, c => c.InstanceId == "foreign");
        Assert.Equal(before - 1, player.Library.Count);
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "mozi");
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Empty(game.State.DeferredEffectStack);
        Assert.Null(game.State.ResponseWindow);
        Assert.Null(game.State.PendingDefense);
        var cards = game.State.Players.SelectMany(Round17PhysicalCards).ToArray();
        foreach (var key in new[] { "foreign", "mozi", "volley" })
            Assert.Single(cards, c => c.InstanceId == key);
        if (id == "S02-01S1") // A token can cease to exist on departure.
            Assert.True(cards.Count(c => c.InstanceId == "focus") <= 1);
        else Assert.Single(cards, c => c.InstanceId == "focus");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Round18ReturnedSpyCanDieTwiceWithoutKeepingItsOldControllerOrAura(int actor)
    {
        var game = Round16Game(actor, "S02-05D1");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Graveyard.Add(OriginCard(game, "S02-0522", "recover", actor));
        player.Hand.Add(OriginCard(game, "S01-0004", "spy", actor));
        enemy.Field[0][1] = OriginCard(game, "S02-0516", "aura", 1 - actor);
        var before = player.Library.Count;
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "spy", Row:0, Slot:0, TargetPlayerIndex:1 - actor));
        Assert.Single(enemy.Field[0][0]!.ContinuousTroopsBonusLayers);
        pair.Resolve(actor, new("activateAbility", "spy", Ability:"destroyInfiltrator"));
        Assert.Single(player.Graveyard, c => c.InstanceId == "spy");
        Assert.Equal(before - 1, player.Library.Count);
        pair.Resolve(actor, new("activateAbility", $"master-{actor}", Ability:"divinityPower"), p =>
        {
            var pick = new[] { "mode:recover", "recover", "spy", $"battlefield:{actor}", "0:0" }
                .FirstOrDefault(p.ValidChoices.Contains);
            return pick == null ? null : [pick];
        });
        var again = player.Field[0][0]!;
        Assert.Equal("spy", again.InstanceId);
        Assert.Equal(again.BaseTroops, again.Troops);
        Assert.Empty(again.ContinuousTroopsBonusLayers);
        Assert.Null(enemy.Field[0][0]);
        pair.Resolve(actor, new("activateAbility", "spy", Ability:"destroyInfiltrator"));
        Assert.Equal(before - 2, player.Library.Count);
        Assert.Single(player.Graveyard, c => c.InstanceId == "spy");
        Assert.Single(game.State.Players.SelectMany(Round17PhysicalCards), c => c.InstanceId == "spy");
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    public void Round18AuraSourceDiesBetweenTwoDrawTriggers(int actor, int slot)
    {
        var game = Round16Game(actor);
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        enemy.Field[0][slot] = OriginCard(game, "S01-0110", "mozi", 1 - actor);
        enemy.Field[0][1] = OriginCard(game, "S02-0516", "aura", 1 - actor);
        enemy.Field[0][1]!.Troops = 2000;
        enemy.Field[0][2-slot] = OriginCard(game, "S01-0004", "spy", actor);
        player.Hand.Add(OriginCard(game, "EX02-0001", "scout", actor));
        player.Hand.Add(OriginCard(game, "S01-0005", "volley", actor));
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("playCard", "scout", Row:0, Slot:0),
            p => p.ValidChoices.Contains("mode:none") ? ["mode:none"] : null);
        Assert.All(enemy.Field[0], c => Assert.Equal(2000, c!.Troops));
        var before = game.State.Players.Select(p => p.Library.Count).ToArray();
        pair.Resolve(actor, new("playCard", "volley"), p => p.ValidChoices.Contains("mode:front") ? ["mode:front"] : null);
        Assert.All(enemy.Field[0], c => Assert.Null(c));
        foreach (var p in game.State.Players)
            Assert.Equal(before[p.PlayerIndex] - 1, p.Library.Count);
        Assert.Single(player.Graveyard, c => c.InstanceId == "spy");
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "mozi");
        Assert.Single(enemy.Graveyard, c => c.InstanceId == "aura");
    }

    [Theory]
    [InlineData(0, "immortal")]
    [InlineData(1, "immortal")]
    [InlineData(0, "substitute")]
    [InlineData(1, "substitute")]
    public void Round18RingReplacementResumesBothOwnersDraws(int actor, string replacement)
    {
        var game = Round16Game(actor);
        Round16Attach(game, actor, "S03-01S3");
        var player = game.State.Players[actor];
        var enemy = game.State.Players[1 - actor];
        player.Hand.Clear();
        enemy.Hand.Clear();
        player.Hand.Add(OriginCard(game, "S01-0103", "cost", actor));
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "substitute", 1 - actor));
        enemy.Field[0][0] = OriginCard(game, "S01-0110", "mozi", 1 - actor);
        enemy.Field[0][2] = OriginCard(game, "S01-0004", "spy", actor);
        var helen = enemy.Field[0][1] = OriginCard(game, "S02-0515", "helen", 1 - actor);
        helen.ImmortalUses = 1;
        helen.ImmortalUntilTurn = game.State.TurnSerial;
        var before = game.State.Players.Select(p => p.Library.Count).ToArray();
        var parts = new Queue<string>(["helen", "mozi", "spy", "helen"]);
        var pair = new ReconnectingPair(game);
        pair.Resolve(actor, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), p =>
        {
            if (p.ValidChoices.Contains("cost")) return ["cost"];
            if (p.Data.GetValueOrDefault("action") == "nezha-allocate") return [parts.Dequeue()];
            if (!p.ValidChoices.Contains("immortal")) return null;
            Assert.Contains("substitute", p.ValidChoices);
            return [replacement];
        });
        Assert.Empty(parts);
        Assert.Equal(replacement == "immortal" ? 1000 : 2000, enemy.Field[0][1]!.Troops);
        Assert.Equal(replacement == "immortal" ? 0 : 1, helen.ImmortalUses);
        Assert.Equal(replacement == "substitute", enemy.Graveyard.Any(c => c.InstanceId == "substitute"));
        foreach (var p in game.State.Players)
            Assert.Equal(before[p.PlayerIndex] - 1, p.Library.Count);
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.DeferredEffectStack);
    }
}
