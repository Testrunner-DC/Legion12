using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    private static L12GameEngine NezhaGame(string id)
    {
        var game = OriginGame("S03-01M1");
        ResolveOriginCommand(game, 0, new("endTurn"), p =>
        {
            if (p.Data.GetValueOrDefault("action") != "nezha-attach") return null;
            foreach (var key in new[] { "S03-01S1", "S03-01S2", "S03-01S3" })
            {
                Assert.Equal("token", p.Data[$"{key}:cardType"]);
                Assert.Equal("false", p.Data[$"{key}:hasPrintedCost"]);
                Assert.False(string.IsNullOrWhiteSpace(p.Data[$"{key}:effect"]));
            }
            return [id];
        });
        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses:true, concealHiddenResponseAvailability:false);
        var player = game.State.Players[0];
        Assert.Equal(id, player.SpecialZones.NezhaToken?.CardId);
        Assert.Contains(id, JsonSerializer.Serialize(game.SnapshotFor(0)));
        Assert.DoesNotContain(id, JsonSerializer.Serialize(game.SnapshotFor(1)));
        Assert.DoesNotContain(id, JsonSerializer.Serialize(game.SnapshotForSpectator()));
        var back = JsonSerializer.SerializeToElement(game.SnapshotFor(1).Players[0])
            .GetProperty("specialZones").GetProperty("nezha");
        Assert.True(back.GetProperty("attached").GetBoolean());
        Assert.False(back.GetProperty("revealed").GetBoolean());
        Assert.Equal(JsonValueKind.Null, back.GetProperty("cardId").ValueKind);
        var sanitize = typeof(MatchRecorder).GetMethod("SanitizeRecordedState",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!;
        var replay = (JsonElement)sanitize.Invoke(null, [JsonSerializer.SerializeToElement(game.State), 1])!;
        Assert.DoesNotContain(id, replay.GetRawText());
        Assert.True(replay.GetProperty("Players")[0].GetProperty("SpecialZones").GetProperty("NezhaToken").GetProperty("Hidden").GetBoolean());
        ResolveOriginCommand(game, 1, new("endTurn"));
        var before = player.Morale.Count;
        Assert.False(game.Handle(0, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSpear")).Accepted);
        ResolveOriginCommand(game, 0, new("activateAbility", "master-0", Ability:"nezhaReveal"));
        Assert.Equal(before-3, player.Morale.Count);
        Assert.False(player.SpecialZones.NezhaToken.Hidden);
        Assert.Contains(id, JsonSerializer.Serialize(game.SnapshotFor(1)));
        if (id == "S03-01S1")
            Assert.True(JsonSerializer.SerializeToElement(game.SnapshotFor(0).Players[0], JsonSerializerOptions.Web)
                .GetProperty("specialZones").GetProperty("nezha").GetProperty("ability").GetProperty("enabled").GetBoolean());
        Assert.False(game.Handle(0, new("activateAbility", "master-0", Ability:"nezhaReveal")).Accepted);
        return game;
    }

    private static void SetNezhaCounter(L12GameEngine game)
    {
        var enemy = game.State.Players[1];
        var counter = enemy.Field[1][2] = OriginCard(game, "S01-0016", "counter", 1);
        counter.Hidden = true;
        counter.SetRound = 0;
        enemy.Hand.Add(OriginCard(game, "S01-0003", "counter-payment", 1));
    }

    [Fact]
    public void NezhaRingNegatedKeepsHand()
    {
        var game = NezhaGame("S03-01S3");
        var player = game.State.Players[0];
        player.Hand.Clear();
        player.Hand.Add(OriginCard(game, "S01-0103", "pay"));
        SetNezhaCounter(game);
        var target = game.State.Players[1].Field[0][0] = OriginCard(game, "S01-0101", "target", 1);
        var before = target.Troops;
        ResolveOriginCommand(game, 0, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), prompt =>
        {
            Assert.NotEqual("nezha-discard", prompt.Data.GetValueOrDefault("action"));
            return prompt.ValidChoices.Contains("counter") ? ["counter"] :
                prompt.ValidChoices.Contains("counter-payment") ? ["counter-payment"] : null;
        });
        Assert.Equal("pay", Assert.Single(player.Hand).InstanceId);
        Assert.Equal(before, target.Troops);
        Assert.Contains(game.State.Players[1].Graveyard, c => c.InstanceId == "counter-payment");
    }

    [Fact]
    public void NezhaSpearCanBeBlockedAfterResponseToToken()
    {
        var game = NezhaGame("S03-01S1");
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var hp = enemy.Hp;
        SetNezhaCounter(game);
        var windows = new List<bool>();
        ResolveOriginCommand(game, 0, new("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSpear"), prompt =>
        {
            if (prompt.ValidChoices.Contains("counter"))
            {
                windows.Add(game.State.PendingDefense != null);
                return game.State.PendingDefense == null ? ["pass"] : ["counter"];
            }
            return prompt.ValidChoices.Contains("counter-payment") ? ["counter-payment"] : null;
        });
        Assert.Equal(new[] { false, true }, windows);
        Assert.Equal(hp, enemy.Hp);
        Assert.Null(game.State.PendingDefense);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void NezhaSpearChecksTauntAfterResponsesAndKeepsPingyang(bool before, bool atResolution)
    {
        var game = NezhaGame("S03-01S1");
        var player = game.State.Players[0];
        var enemy = game.State.Players[1];
        var hp = enemy.Hp;
        var guard = OriginCard(game, "ST01-04", "guard", 1);
        if (before) enemy.Field[0][0] = guard;
        player.NextMasterDamageToOpponentBecomesTwoUntilTurn = game.State.TurnSerial;
        SetNezhaCounter(game);
        var zone = JsonSerializer.SerializeToElement(game.SnapshotFor(0).Players[0])
            .GetProperty("specialZones").GetProperty("nezha");
        Assert.Equal(before, zone.TryGetProperty("attackWarning", out var warning)
            && warning.GetString()?.Contains("挑衅") == true);
        Assert.DoesNotContain("仍会消耗", JsonSerializer.Serialize(game.SnapshotFor(1)));
        var command = new L12Command("activateAbility", player.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSpear");
        var windows = new List<bool>();
        ResolveOriginCommand(game, 0, command, prompt =>
        {
            if (!prompt.ValidChoices.Contains("counter")) return null;
            windows.Add(game.State.PendingDefense != null);
            if (game.State.PendingDefense == null)
                enemy.Field[0][0] = atResolution ? guard : null;
            return ["pass"];
        });
        Assert.Equal(atResolution ? new[] { false } : new[] { false, true }, windows);
        Assert.Equal(atResolution ? hp : hp - 1, enemy.Hp);
        Assert.Equal(atResolution, game.State.Events.Any(e => e.Type == "effect-failed" && e.Text.Contains("挑衅")));
        Assert.Equal(game.State.TurnSerial, player.NextMasterDamageToOpponentBecomesTwoUntilTurn);
        Assert.Null(game.State.PendingDefense);
        Assert.False(game.Handle(0, command).Accepted);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("back")]
    [InlineData("fog")]
    [InlineData("disabled")]
    public void NezhaSpearIgnoresInactiveTaunt(string scenario)
    {
        var game = NezhaGame("S03-01S1");
        var enemy = game.State.Players[1];
        var hp = enemy.Hp;
        var guard = OriginCard(game, "ST01-04", "guard", 1);
        enemy.Field[scenario == "back" ? 1 : 0][0] = guard;
        guard.Hidden = scenario == "hidden";
        if (scenario == "fog") game.State.ActiveDisaster = OriginCard(game, "S02-DS02", "fog", -1);
        if (scenario == "disabled") enemy.UsedAbilities.Add($"starter-taunt-disabled:{game.State.TurnSerial}");
        var zone = JsonSerializer.SerializeToElement(game.SnapshotFor(0).Players[0])
            .GetProperty("specialZones").GetProperty("nezha");
        Assert.False(zone.TryGetProperty("attackWarning", out var warning) && warning.GetString() != null);
        ResolveOriginCommand(game, 0, new("activateAbility", game.State.Players[0].SpecialZones.NezhaToken!.InstanceId,
            Ability: "nezhaSpear"));
        Assert.Equal(hp - 1, enemy.Hp);
    }

    [Fact]
    public void NezhaSpearAndReselect()
    {
        var game = NezhaGame("S03-01S1");
        var player = game.State.Players[0];
        var hp = game.State.Players[1].Hp;
        var old = player.SpecialZones.NezhaToken!;
        var command = new L12Command("activateAbility", old.InstanceId, Ability:"nezhaSpear");
        ResolveOriginCommand(game, 0, command);
        Assert.Equal(hp-1, game.State.Players[1].Hp);
        Assert.False(game.Handle(0, command).Accepted);
        ResolveOriginCommand(game, 0, new("endTurn"), p => p.Data.GetValueOrDefault("action") == "nezha-attach" ? ["S03-01S1"] : null);
        Assert.NotSame(old, player.SpecialZones.NezhaToken);
        Assert.True(player.SpecialZones.NezhaToken!.Hidden);
    }

    [Fact]
    public void NezhaRingDistributesAfterDiscard()
    {
        var game = NezhaGame("S03-01S3");
        var p = game.State.Players[0];
        p.Hand.Clear();
        p.Hand.Add(OriginCard(game, "S01-0103", "pay"));
        p.Hand.Add(OriginCard(game, "S01-0003", "invalid"));
        var enemy = game.State.Players[1];
        var a = enemy.Field[0][0] = OriginCard(game, "S01-0101", "a", 1);
        var b = enemy.Field[0][1] = OriginCard(game, "S01-0101", "b", 1);
        var before = a.Troops;
        var hits = 0;
        ResolveOriginCommand(game, 0, new("activateAbility", p.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaRing"), prompt =>
        {
            if (prompt.Data.GetValueOrDefault("action") == "nezha-discard")
            {
                Assert.DoesNotContain("invalid", prompt.ValidChoices);
                return ["pay"];
            }
            if (prompt.Data.GetValueOrDefault("action") == "nezha-allocate")
            {
                Assert.Equal("1000", prompt.Data["damagePerPortion"]);
                Assert.Equal("board-target", prompt.Data["choiceMode"]);
                Assert.Equal("4", prompt.Data["portions"]);
                Assert.Equal(string.Join('|', Enumerable.Repeat("a", hits)), prompt.Data["allocations"]);
                Assert.Equal(before, a.Troops);
                return [++hits <= 3 ? "a" : "b"];
            }
            return null;
        });
        Assert.Equal(4, hits);
        Assert.Equal(before-3000, a.Troops);
        Assert.Equal(before-1000, b.Troops);
        Assert.Contains(p.Graveyard, c => c.InstanceId == "pay");
    }

    [Fact]
    public void NezhaSashOrderAndNextReset()
    {
        var game = NezhaGame("S03-01S2");
        var p = game.State.Players[0];
        p.Graveyard.Add(OriginCard(game, "S01-0103", "unit"));
        var tactic = Catalog.Cards.Values.First(c => c.CardType=="tactic" && c.Faction=="tianting");
        p.Graveyard.Add(OriginCard(game, tactic.Id, "first"));
        p.Graveyard.Add(OriginCard(game, tactic.Id, "last"));
        var target = game.State.Players[1].Field[0][0] = OriginCard(game, "S01-0003", "target", 1);
        target.Tapped = true;
        string[] order = ["first","unit","last"];
        p.Graveyard.Add(OriginCard(game, "S01-0103", "extra"));
        var command = new L12Command("activateAbility", p.SpecialZones.NezhaToken!.InstanceId, Ability:"nezhaSash");
        Assert.True(game.Handle(0, command).Accepted);
        var cost = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("nezha-sash-cost", cost.Continuation);
        Assert.Equal((3,3), (cost.MinChoose, cost.MaxChoose));
        L12Command Pay(params string[] choices) => new("resolvePrompt", PromptId: cost.PromptId,
            ActivationId: cost.ActivationId, CardInstanceIds: [.. choices]);
        Assert.False(game.Handle(0, Pay("first")).Accepted);
        Assert.False(game.Handle(0, Pay("first", "unit", "extra")).Accepted);
        Assert.False(game.Handle(0, Pay("first", "unit", "first", "last")).Accepted);
        Assert.False(game.Handle(0, Pay("unit", "last", "skip")).Accepted);
        Assert.Equal(cost.PromptId, Assert.Single(game.State.PendingPrompts).PromptId);
        Assert.True(game.Handle(0, Pay("skip")).Accepted);
        Assert.Equal(4, p.Graveyard.Count);
        var prompts = 0;
        ResolveOriginCommand(game, 0, command, prompt =>
        {
            if (prompt.Continuation == "nezha-sash-cost") { prompts++; return [.. order]; }
            return prompt.Continuation == "nezha-sash-target" ? ["target"] : null;
        });
        Assert.Equal(1, prompts);
        Assert.Equal(order,p.Library.TakeLast(3).Select(c=>c.InstanceId));
        ResolveOriginCommand(game, 0, new("endTurn"), prompt => prompt.Data.GetValueOrDefault("action") == "nezha-attach" ? ["skip"] : null);
        Assert.Null(p.SpecialZones.NezhaToken);
        Assert.True(target.Tapped);
    }

    [Fact]
    public void NezhaSpearAcceptsExactlyFourThousandInNormalHandDefense()
    {
        var game = NezhaGame("S03-01S1");
        var enemy = game.State.Players[1];
        enemy.Hand.Clear();
        enemy.Hand.Add(OriginCard(game, "EX02-0001", "block", 1));
        var hp = enemy.Hp;
        var source = game.State.Players[0].SpecialZones.NezhaToken!;
        Assert.True(game.Handle(0, new("activateAbility", source.InstanceId, Ability: "nezhaSpear")).Accepted);
        Assert.NotNull(game.State.PendingDefense);
        ResolveOriginCommand(game, 1, new("resolveDefense", CardInstanceIds: ["block"]));
        Assert.Equal(hp, enemy.Hp);
        Assert.Contains(enemy.Graveyard, c => c.InstanceId == "block");
        Assert.Null(game.State.PendingDefense);
    }

    [Fact]
    public void NezhaRingCanConcentrateEveryPortionAfterRecovery()
    {
        var game = NezhaGame("S03-01S3");
        var p = game.State.Players[0];
        p.Hand.Clear();
        p.Hand.Add(OriginCard(game, "S01-0103", "discard"));
        var enemy = game.State.Players[1];
        enemy.Field[0][0] = OriginCard(game, "S01-0101", "target", 1);
        enemy.Field[0][1] = OriginCard(game, "S01-0101", "other", 1);
        Assert.True(game.Handle(0, new("activateAbility", p.SpecialZones.NezhaToken!.InstanceId, Ability: "nezhaRing")).Accepted);
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("nezha-discard", prompt.Data["action"]);
        Assert.True(game.Handle(0, BuildPromptCommand(prompt, ["discard"])).Accepted);
        prompt = Assert.Single(game.State.PendingPrompts);
        Assert.True(game.Handle(0, BuildPromptCommand(prompt, ["target"])).Accepted);
        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses: true, concealHiddenResponseAvailability: false);
        prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("target", prompt.Data["allocations"]);
        ResolveOriginCommand(game, 0, BuildPromptCommand(prompt, ["target"]),
            next => next.Data.GetValueOrDefault("action") == "nezha-allocate" ? ["target"] : null);
        enemy = game.State.Players[1];
        Assert.Equal(5000, enemy.Field[0][0]!.Troops);
        Assert.Equal(9000, enemy.Field[0][1]!.Troops);
        Assert.Single(game.State.Players[0].Graveyard, c => c.InstanceId == "discard");
    }

    [Fact]
    public void NezhaRevealNegationKeepsTheTokenSecretAndSpendsThreeMorale()
    {
        var game = OriginGame("S03-01M1");
        ResolveOriginCommand(game, 0, new("endTurn"), p =>
            p.Data.GetValueOrDefault("action") == "nezha-attach" ? ["S03-01S2"] : null);
        ResolveOriginCommand(game, 1, new("endTurn"));
        var player = game.State.Players[0];
        var before = player.Morale.Count;
        SetNezhaCounter(game);
        ResolveOriginCommand(game, 0, new("activateAbility", "master-0", Ability: "nezhaReveal"), prompt =>
        {
            Assert.DoesNotContain("S03-01S2", JsonSerializer.Serialize(game.SnapshotFor(1)));
            return prompt.ValidChoices.Contains("counter") ? ["counter"] :
                prompt.ValidChoices.Contains("counter-payment") ? ["counter-payment"] : null;
        });
        Assert.Equal(before - 3, player.Morale.Count);
        Assert.True(player.SpecialZones.NezhaToken!.Hidden);
        Assert.DoesNotContain("S03-01S2", JsonSerializer.Serialize(game.SnapshotFor(1)));
    }

    [Fact]
    public void NezhaBatchTreasureHunter()
    {
        var game = OriginGame();
        var player = game.State.Players[0];
        player.Hand.Add(OriginCard(game,"EX02-0001","hunter"));
        player.Library.Add(OriginCard(game,"S02-0404","relic"));
        ResolveOriginCommand(game,0,new("playCard","hunter",Row:0,Slot:0),p =>
            p.ValidChoices.Contains("relic") ? ["relic"] : p.ValidChoices.Contains("mode:use") ? ["mode:use"] : null);
        Assert.Contains(player.Hand, c => c.InstanceId == "relic");
        var reveal = Assert.Single(game.State.Events, e => e.Type == "reveal" && e.EffectSceneId?.EndsWith(":search-hit") == true);
        Assert.Contains(game.State.Events, e => e.Type == "shuffle" && e.Sequence > reveal.Sequence);
    }
}
