using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    [Theory]
    [InlineData("decline")]
    [InlineData("miss")]
    [InlineData("skip")]
    [InlineData("take")]
    [InlineData("negate")]
    public void Round15HunterSearchHonorsDeclarationVisibilityAndShuffle(string mode)
    {
        var game = OriginGame("S03-01M1");
        var player = game.State.Players[0];
        player.Hand.Add(OriginCard(game, "EX02-0001", "hunter"));
        player.Library.RemoveAll(c => c.CardType == "artifact");
        player.Library.Add(OriginCard(game, "S01-0103", "private-unit"));
        if (mode != "miss")
            foreach (var id in new[] { "rare-first", "rare-other" })
                player.Library.Add(OriginCard(game, "S02-0404", id));
        if (mode == "negate") SetNezhaCounter(game);
        var searched = false;
        var original = player.Library.Select(c => c.InstanceId).ToArray();
        var initial = game.State.EventSequence;
        ResolveOriginCommand(game, 0, new("playCard", "hunter", Row:0, Slot:0), prompt =>
        {
            if (prompt.ValidChoices.Contains("mode:use")) return [mode == "decline" ? "mode:none" : "mode:use"];
            if (prompt.ValidChoices.Contains("counter")) return ["counter"];
            if (prompt.ValidChoices.Contains("counter-payment")) return ["counter-payment"];
            if (prompt.Data.GetValueOrDefault("action") != "treasure-hunter") return null;
            searched = true;
            Assert.DoesNotContain("private-unit", prompt.ValidChoices);
            Assert.DoesNotContain("rare-other", JsonSerializer.Serialize(game.SnapshotFor(1)));
            Assert.DoesNotContain("rare-other", JsonSerializer.Serialize(game.SnapshotForSpectator()));
            Assert.Equal("宝藏猎人", prompt.Presentation?.Title);
            Assert.Contains("圣物", prompt.Presentation!.Instruction);
            Assert.DoesNotContain("骑兵", prompt.Presentation.Situation);
            return [mode == "take" ? "rare-first" : "skip"];
        });
        var events = game.State.Events.Where(e => e.Sequence > initial).ToArray();
        Assert.Equal(mode == "take" ? 1 : 0, player.Hand.Count(c => c.InstanceId == "rare-first"));
        Assert.Equal(mode == "take" ? 1 : 0, events.Count(e => e.EffectSceneId?.EndsWith(":search-hit") == true));
        foreach (var view in new[] { game.SnapshotFor(0), game.SnapshotFor(1), game.SnapshotForSpectator() })
        {
            var hits = view.RecentEvents.Where(e => e.EffectSceneId?.EndsWith(":search-hit") == true).ToArray();
            if (mode == "take")
            {
                var hit = Assert.Single(hits);
                Assert.Equal("reveal", hit.Type);
                var shown = Assert.Single(hit.Cards);
                Assert.Equal("rare-first", shown.InstanceId);
                Assert.Equal("S02-0404", shown.CardId);
                Assert.False(shown.Hidden);
            }
            else Assert.Empty(hits);
        }
        Assert.DoesNotContain("rare-other", JsonSerializer.Serialize(game.SnapshotFor(1)));
        Assert.DoesNotContain("rare-other", JsonSerializer.Serialize(game.SnapshotForSpectator()));
        if (mode is "decline" or "negate")
        {
            Assert.False(searched);
            Assert.Equal(original, player.Library.Select(c => c.InstanceId));
            Assert.DoesNotContain(events, e => e.Type == "shuffle");
        }
        else
        {
            Assert.Single(events, e => e.Type == "shuffle");
            Assert.Equal(original.Where(id => mode != "take" || id != "rare-first").Order(),
                player.Library.Select(c => c.InstanceId).Order());
        }
    }

    [Theory]
    [InlineData("left", "unit", "right", false)]
    [InlineData("left", "right", "unit", true)]
    [InlineData("right", "unit", "left", true)]
    [InlineData("right", "left", "unit", false)]
    [InlineData("unit", "left", "right", false)]
    [InlineData("unit", "right", "left", true)]
    public void Round15SashRestoredCostCannotBeUndoneOrRetargeted(string first, string second, string last, bool negate)
    {
        var game = NezhaGame("S03-01S2");
        var player = game.State.Players[0];
        var tactic = Catalog.Cards.Values.First(c => c.CardType == "tactic" && c.Faction == "tianting");
        player.Graveyard.Add(OriginCard(game, "S01-0103", "unit"));
        foreach (var id in new[] { "left", "right" }) player.Graveyard.Add(OriginCard(game, tactic.Id, id));
        var enemy = game.State.Players[1];
        var target = enemy.Field[0][0] = OriginCard(game, "S01-0003", "target", 1);
        target.Tapped = true;
        SetNezhaCounter(game);
        var use = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSash");
        Assert.True(game.Handle(0, use).Accepted);
        var old = BuildPromptCommand(Assert.Single(game.State.PendingPrompts), [first, second, last]);
        Assert.True(game.Handle(0, old).Accepted);
        Assert.Equal(3, player.Graveyard.Count);
        var pick = BuildPromptCommand(Assert.Single(game.State.PendingPrompts), ["target"]);
        Assert.True(game.Handle(0, pick).Accepted);
        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses:true, concealHiddenResponseAvailability:false);
        player = game.State.Players[0];
        enemy = game.State.Players[1];
        var response = Assert.Single(game.State.PendingPrompts);
        Assert.False(game.Handle(0, old with { Choice = "skip", CardInstanceIds = null }).Accepted);
        Assert.False(game.Handle(0, pick).Accepted);
        Assert.Equal(response.PromptId, Assert.Single(game.State.PendingPrompts).PromptId);
        if (!negate)
        {
            enemy.Hand.Add(enemy.Field[0][0]!);
            enemy.Field[0][0] = OriginCard(game, "S01-0003", "replacement", 1);
            enemy.Field[0][0]!.Tapped = true;
        }
        ResolveOriginCommand(game, response.PlayerIndex, BuildPromptCommand(response, [negate ? "counter" : "pass"]),
            p => p.ValidChoices.Contains("counter-payment") ? ["counter-payment"] : null);
        Assert.Empty(player.Graveyard);
        Assert.Equal(new[] { first, second, last }, player.Library.TakeLast(3).Select(c => c.InstanceId));
        Assert.False(game.Handle(0, use).Accepted);
        ResolveOriginCommand(game, 0, new("endTurn"), p => p.Data.GetValueOrDefault("action") == "nezha-attach" ? ["skip"] : null);
        Assert.False(enemy.Field[0][0]!.Tapped);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void Round15RingAlternatingCountersPayOnceAndResolveInReverse(int layers)
    {
        var game = NezhaGame("S03-01S3");
        var player = game.State.Players[0];
        var target = game.State.Players[1].Field[0][0] = OriginCard(game, "S01-0101", "target", 1);
        var before = target.Troops;
        player.Hand.Clear();
        player.Hand.Add(OriginCard(game, "S01-0103", "ring-discard"));
        for (var n = 0; n < layers; n++)
        {
            var actor = 1 - n%2;
            var owner = game.State.Players[actor];
            var counter = owner.Field[1][n/2] = OriginCard(game, "S01-0016", $"defense-{n}", actor);
            counter.Hidden = true;
            counter.SetRound = 0;
            owner.Hand.Add(OriginCard(game, "S01-0003", $"cost-{n}", actor));
        }
        var used = 0;
        ResolveOriginCommand(game, 0, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), prompt =>
        {
            if (prompt.Kind == "response-target") return [game.State.EffectStack[^1].StackItemId];
            if (prompt.Continuation == "stack-response-discard") return [$"cost-{used++}"];
            if (used < layers && prompt.ValidChoices.Contains($"defense-{used}")) return [$"defense-{used}"];
            if (prompt.Data.GetValueOrDefault("action") == "nezha-discard") return ["ring-discard"];
            if (prompt.Data.GetValueOrDefault("action") == "nezha-allocate") return ["target"];
            return null;
        });
        Assert.Equal(layers, used);
        Assert.Equal(layers, game.State.Players.SelectMany(p => p.Graveyard).Count(c => c.InstanceId.StartsWith("cost-")));
        Assert.Equal(layers % 2 == 1, player.Hand.Any(c => c.InstanceId == "ring-discard"));
        Assert.Equal(before - (layers % 2 == 0 ? 4000 : 0), target.Troops);
    }

    [Theory]
    [InlineData("S03-01S1")]
    [InlineData("S03-01S2")]
    [InlineData("S03-01S3")]
    public void Round15NezhaKeepsIdentityPrivateUntilRevealAndAllowsSameName(string id)
    {
        var game = OriginGame("S03-01M1");
        var player = game.State.Players[0];
        ResolveOriginCommand(game, 0, new("endTurn"), p =>
        {
            if (p.Data.GetValueOrDefault("action") != "nezha-attach") return null;
            return [id];
        });
        ResolveOriginCommand(game, 1, new("endTurn"));
        var attached = player.SpecialZones.NezhaToken!;
        var resources = player.Morale.ToArray();
        player.Morale.RemoveRange(2, resources.Length - 2);
        var flip = new L12Command("activateAbility", "master-0", Ability:"nezhaReveal");
        Assert.False(game.Handle(0, flip).Accepted);
        Assert.True(attached.Hidden);
        player.Morale.AddRange(resources.Skip(2));
        ResolveOriginCommand(game, 0, flip);
        Assert.False(attached.Hidden);
        Assert.Equal(resources.Length - 3, player.Morale.Count);
        Assert.Contains(id, JsonSerializer.Serialize(game.SnapshotForSpectator()));
        ResolveOriginCommand(game, 0, new("endTurn"), p => p.Data.GetValueOrDefault("action") == "nezha-attach" ? [id] : null);
        Assert.Equal(id, player.SpecialZones.NezhaToken?.CardId);
        Assert.True(player.SpecialZones.NezhaToken!.Hidden);
        Assert.NotEqual(attached.InstanceId, player.SpecialZones.NezhaToken.InstanceId);
        var back = JsonSerializer.SerializeToElement(game.SnapshotFor(1).Players[0], JsonSerializerOptions.Web)
            .GetProperty("specialZones").GetProperty("nezha");
        Assert.Equal(JsonValueKind.Null, back.GetProperty("cardId").ValueKind);
        Assert.Equal(JsonValueKind.Null, back.GetProperty("instanceId").ValueKind);
    }

    [Theory]
    [InlineData("S03-01S1")]
    [InlineData("S03-01S2")]
    [InlineData("S03-01S3")]
    public void Round15NewDeckRejectsTokensInEverySubmittedZone(string token)
    {
        var preset = Catalog.PresetDecks.First(d => Catalog.Cards[d.MasterId].Faction == "tianting");
        L12CustomDeckSubmission Deck() => new()
        {
            Name = "哪吒和宝藏猎人", MasterId = "S03-01M1", CardIds = [.. preset.CardIds.Skip(1), "EX02-0001"],
            MoraleIds = [.. preset.MoraleIds], SpecialIds = [.. preset.SpecialIds]
        };
        Assert.True(L12DeckValidator.TryValidate(Catalog, Deck(), out _, out var error), error);
        var deck = Deck();
        deck.CardIds[0] = token;
        Assert.False(L12DeckValidator.TryValidate(Catalog, deck, out _, out _));
        deck = Deck();
        deck.MoraleIds[0] = token;
        Assert.False(L12DeckValidator.TryValidate(Catalog, deck, out _, out _));
        deck = Deck();
        deck.SpecialIds.Add(token);
        Assert.False(L12DeckValidator.TryValidate(Catalog, deck, out _, out _));
        deck = Deck();
        deck.BenchIds.Add(token);
        Assert.False(L12DeckValidator.TryValidate(Catalog, deck, out _, out _));
    }

    [Fact]
    public void Round15NezhaAndEndDiscardBothResolveOnceAfterRestore()
    {
        var game = OriginGame("S03-01M1");
        var player = game.State.Players[0];
        player.Relic = OriginCard(game, "S02-0305", "end-ring");
        for (var n = 0; n < 7; n++) player.Hand.Add(OriginCard(game, "EX02-0001", $"hunter-{n}"));
        Assert.True(game.Handle(0, new("endTurn")).Accepted);
        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses:true, concealHiddenResponseAvailability:false);
        var discard = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-ring-end-discard", discard.Continuation);
        var offers = 0;
        ResolveOriginCommand(game, 0, BuildPromptCommand(discard, ["hunter-4"]), p =>
        {
            if (p.Data.GetValueOrDefault("action") != "nezha-attach") return null;
            offers++;
            return ["S03-01S1"];
        });
        player = game.State.Players[0];
        Assert.Equal(6, player.Hand.Count);
        Assert.Equal("hunter-4", Assert.Single(player.Graveyard).InstanceId);
        Assert.Equal(1, offers);
        Assert.True(player.SpecialZones.NezhaToken!.Hidden);
        Assert.Equal(1, game.State.ActivePlayer);
    }
}
