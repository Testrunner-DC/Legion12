using System.Reflection;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class L12VariantDecisionTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
    private static L12GameEngine Restore(L12GameEngine g)
        => L12GameEngine.RestoreCheckpoint(Catalog, g.SerializeFullState(), g.RandomState!.Value,
            g.CardFactSignalSequence, false, false);

    private static object? Invoke(L12GameEngine g, string method, params object?[] args)
        => typeof(L12GameEngine).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(g, args);

    private static L12GameEngine Attack(string variant, int actor = 0, int amount = 2)
    {
        var g = L12VariantOpeningTests.Open(variant);
        g.RevealVariantArmor();
        var state = g.State;
        var owner = state.Players[actor];
        var unit = owner.Library.First(c => c.CardType == "legion");
        owner.Library.Remove(unit);
        owner.Field[0][0] = unit;
        state.ActivePlayer = actor;
        state.Phase = L12Phase.Defense;
        state.PendingDefense = new()
        {
            Stage = L12CombatStage.DefenseChoice, AttackerPlayer = actor,
            AttackerInstanceId = unit.InstanceId, Target = new("master"),
            AttackValue = unit.Troops, MasterDamage = amount
        };
        return g;
    }

    [Theory]
    [InlineData(0, 3, 2, false, "甲甲", 0, 1, false, 2)]
    [InlineData(2, 3, 3, false, "血血甲", 0, 2, false, 3)]
    [InlineData(4, 0, 3, false, "血血血", 1, 0, false, 3)]
    [InlineData(8, 5, 6, false, "甲血甲血甲血", 5, 2, false, 6)]
    [InlineData(5, 1, 4, false, "甲血血血", 2, 0, false, 4)]
    [InlineData(5, 4, 0, false, "", 5, 4, false, 0)]
    [InlineData(2, 3, 4, true, "甲血甲血", 0, 1, false, 4)]
    [InlineData(2, 3, 5, true, "甲血甲血甲", 2, 3, false, 0)]
    [InlineData(1, 2, 6, true, "甲血甲", 1, 2, false, 0)]
    [InlineData(2, 2, 7, false, "血甲血甲", 0, 0, true, 4)]
    [InlineData(3, 2, 5, false, "甲血血甲血", 0, 0, true, 5)]
    [InlineData(1, 5, 5, false, "甲甲甲甲甲", 1, 0, false, 5)]
    public void ArmorNeverChangesPrintedHealthComparisons(int body, int armor, int incoming,
        bool nonLethal, string answers, int remainingHp, int remainingArmor, bool lost, int damage)
    {
        var g = Attack("fury");
        var player = g.State.Players[1];
        player.Hp = body;
        var pile = g.State.Variant!.CityArmors[1];
        pile.RemoveRange(armor, pile.Count - armor);
        var initialHand = player.Hand.Count;
        var beforeMax = player.MaxHp;
        List<string> queue = [];
        var hp = body;
        var index = 0;
        foreach (var step in answers)
        {
            if (index < armor && (hp > 0 || armor - index > 1))
                queue.Add(step == '甲' ? pile[index].InstanceId : "hp");
            if (step == '甲') index++;
            else hp--;
        }
        typeof(L12GameEngine).GetField("_variantAnswerCue", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(g, queue);
        if (nonLethal) Invoke(g, "DamageMasterNonLethal", 1, incoming, "测试", null, false);
        else Invoke(g, "DamageMasterWithDeclaredDisasterBonusCore", 1, incoming, "测试", 0, false, true, 0, null);
        Assert.Equal(remainingHp, player.Hp);
        Assert.Equal(beforeMax, player.MaxHp);
        Assert.Equal(remainingArmor, pile.Count);
        Assert.Equal(initialHand + armor - remainingArmor, player.Hand.Count);
        Assert.Equal(lost, g.State.Winner == 0);
        Assert.Equal(damage, body - player.Hp + armor - pile.Count);
        if (!lost)
        {
            Invoke(g, "HealMaster", 1, 1, "测试", false);
            Assert.Equal(Math.Min(beforeMax, remainingHp + 1), player.Hp);
            Assert.Equal(remainingArmor, pile.Count);
        }
    }

    [Theory]
    [InlineData("doubleDragon")]
    [InlineData("deity")]
    [InlineData("fury")]
    public void EverySeatProjectsACompleteBoard(string variant)
    {
        var g = L12VariantOpeningTests.Open(variant);
        g.RevealVariantArmor();
        g.State.Phase = L12Phase.Main;
        g.State.ActivePlayer = 0;
        var columns = variant == "fury" ? 3 : 4;
        foreach (var player in g.State.Players)
        {
            var slot = columns - 1 - player.PlayerIndex % 2;
            var unit = player.Library.First(c => c.CardType == "legion");
            player.Library.Remove(unit);
            unit.OwnerIndex = player.PlayerIndex;
            player.Field[0][slot] = unit;
        }
        foreach (var player in g.State.Players)
        {
            var view = g.SnapshotFor(player.PlayerIndex);
            Assert.Equal(player.PlayerIndex, view.You);
            Assert.Equal(g.State.Players.Length, view.Players.Length);
        }
        var publicView = JsonSerializer.Serialize(g.SnapshotForSpectator());
        foreach (var seat in g.State.Players)
            foreach (var card in seat.Hand)
                Assert.DoesNotContain("\"" + card.InstanceId + "\"", publicView);
        var gm = g.SnapshotForGm(0);
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        json.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
        var fixture = JsonSerializer.Serialize(gm, json);
        var publicVariant = JsonDocument.Parse(fixture).RootElement.GetProperty("variant");
        Assert.Equal(variant, publicVariant.GetProperty("variantId").GetString());
        Assert.Equal(g.State.Players.Length, publicVariant.GetProperty("seats").GetArrayLength());
        Assert.False(publicVariant.TryGetProperty("pendingChoice", out _));
    }

    [Theory]
    [InlineData(1, 4, "0")]
    [InlineData(2, 4, "0")]
    [InlineData(3, 4, "3")]
    [InlineData(4, 4, "3")]
    [InlineData(5, 4, "1,2")]
    [InlineData(6, 4, "1,2")]
    [InlineData(3, 3, "2")]
    [InlineData(6, 3, "1")]
    public void DragonFollowsWidthAndOriginalDice(int roll, int columns, string expected)
        => Assert.Equal(expected, string.Join(",", L12GameEngine.DragonColumns(roll, columns)));

    [Fact]
    public void DecisionsResumeOnlyOnceAndStayPrivate()
    {
        var g = Attack("fury");
        g.State.Players[1].Hp = 1;
        var before = g.State.Players[1].Hand.Count;
        var first = g.Handle(1, new("resolveDefense"));
        Assert.True(first.Accepted, first.Error);
        var decision = g.State.Variant!.PendingChoice!.Prompt;
        Assert.Equal(1, decision.PlayerIndex);
        Assert.Single(g.SnapshotFor(1).Prompts);
        Assert.Empty(g.SnapshotFor(0).Prompts);
        Assert.DoesNotContain(decision.PromptId, JsonSerializer.Serialize(g.SnapshotFor(0)));
        Assert.Contains("hp", decision.ValidChoices);
        var choice = new L12Command("resolvePrompt", PromptId: decision.PromptId, Choice: "hp");
        Assert.False(g.Handle(0, choice).Accepted);
        Assert.False(g.Handle(1, choice with { Choice = "invalid" }).Accepted);
        g = Restore(g);
        Assert.True(g.Handle(1, choice).Accepted);
        Assert.False(g.Handle(1, choice).Accepted);
        g = Restore(g);
        var next = g.State.Variant!.PendingChoice!.Prompt;
        Assert.DoesNotContain("hp", next.ValidChoices);
        Assert.NotEqual(next.PromptId, decision.PromptId);
        Assert.Equal(1, g.State.Players[1].Hp);
        var armorId = next.ValidChoices.Last();
        var last = choice with { PromptId = next.PromptId, Choice = armorId };
        var result = g.Handle(1, last);
        Assert.True(result.Accepted, result.Error);
        Assert.Null(g.State.Variant.PendingChoice);
        Assert.Equal(0, g.State.Players[1].Hp);
        Assert.Equal(2, g.State.Players[1].MasterDamageTakenThisTurn);
        Assert.Null(g.State.Winner);
        Assert.False(g.Handle(1, last).Accepted);
        Assert.Equal(before + 1, g.State.Players[1].Hand.Count);
        Assert.Single(g.State.Players[1].Hand, c => c.InstanceId == armorId);
    }

    [Fact]
    public void OnlyOpposingTeamMayDefendAndDamageIsSharedOnce()
    {
        var g = Attack("doubleDragon");
        Assert.False(g.Handle(1, new("resolveDefense")).Accepted);
        var before = g.State.Players[2].Hp;
        var result = g.Handle(3, new("resolveDefense"));
        Assert.True(result.Accepted, result.Error);
        Assert.Equal(before - 2, g.State.Players[2].Hp);
        Assert.Equal(before - 2, g.State.Players[3].Hp);
        Assert.False(g.Handle(2, new("resolveDefense")).Accepted);
    }

    private static L12GameEngine CityGame(string id)
    {
        var deck = Catalog.PresetDecks.First(d => L12DeckValidator.CityFor(Catalog, d.MasterId)?.Id == id);
        var g = new L12GameEngine(Catalog, "variant", "test", 58, ["我方", "对手"], [deck, deck],
            variantId: "fury", skipPreparation: true, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        g.State.Phase = L12Phase.Main;
        g.State.ActivePlayer = 0;
        g.State.Round = 2;
        g.State.TurnSerial = 3;
        g.RevealVariantArmor();
        return g;
    }

    [Theory]
    [InlineData("S01-01D1")]
    [InlineData("S01-02D1")]
    [InlineData("S01-03D1")]
    [InlineData("S01-04D1")]
    [InlineData("S02-05D1")]
    [InlineData("S02-06D1")]
    public void CityProjectsOnlyOwnerActionsAndStopsAfterRest(string cityId)
    {
        var g = CityGame(cityId);
        var city = g.State.Variant!.CityCards[0]!;
        Assert.Equal(cityId is "S01-01D1" or "S01-03D1" ? 5 : 6, g.State.Variant.CityArmors[0].Count);
        static JsonElement Abilities(L12GameSnapshot snapshot)
            => JsonSerializer.SerializeToElement(snapshot, new JsonSerializerOptions(JsonSerializerDefaults.Web))
                .GetProperty("variant").GetProperty("cityStates")[0].GetProperty("abilities");
        var own = Abilities(g.SnapshotFor(0));
        Assert.NotEmpty(own.EnumerateArray());
        Assert.Empty(Abilities(g.SnapshotFor(1)).EnumerateArray());
        Assert.Empty(Abilities(g.SnapshotForSpectator()).EnumerateArray());
        city.Tapped = true;
        Assert.False(g.State.Players[0].MasterTapped);
        foreach (var view in Abilities(g.SnapshotFor(0)).EnumerateArray())
        {
            Assert.False(view.GetProperty("enabled").GetBoolean());
            var cmd = new L12Command("activateAbility", CardInstanceId: city.InstanceId, Ability: view.GetProperty("id").GetString());
            Assert.False(g.Handle(0, cmd).Accepted);
        }
        Assert.True(Restore(g).State.Variant!.CityCards[0]!.Tapped);
        Invoke(g, "Untap", g.State.Players[0]);
        Assert.False(city.Tapped);
    }

    [Fact]
    public void AvalonAddsOneCompletedTrialPerOwnerAndKeepsTheOtherTrials()
    {
        var g = CityGame("S02-06D1");
        var previous = g.State.Players.Select(p => p.SpecialZones.Trials.Select(t => t.CardId).ToArray()).ToArray();
        Invoke(g, "StartMulliganAfterPreparation");
        Assert.Equal(2, g.State.PendingPrompts.Count);
        foreach (var i in new[] { 1, 0 })
        {
            g = Restore(g);
            var prompt = g.State.PendingPrompts.Single(p => p.PlayerIndex == i);
            Assert.DoesNotContain(prompt.ValidChoices[0], previous[i]);
            var result = g.Handle(i, new("resolvePrompt", PromptId: prompt.PromptId, Choice: prompt.ValidChoices[0]));
            Assert.True(result.Accepted, result.Error);
        }
        Assert.Empty(g.State.PendingPrompts);
        Assert.Equal(L12Phase.Mulligan, g.State.Phase);
        foreach (var p in g.State.Players)
        {
            var original = previous[p.PlayerIndex];
            Assert.Equal(original.Length + 1, p.SpecialZones.Trials.Count);
            Assert.Equal(original, p.SpecialZones.Trials.Take(original.Length).Select(t => t.CardId));
            Assert.True(p.SpecialZones.Trials.Last().TrialCompleted);
            Assert.Equal(8, p.SpecialZones.Trials.Last().TrialProgress);
            Assert.False(p.SpecialZones.Trials[0].TrialCompleted);
        }
    }

    [Fact]
    public void ArmorCanPayValhallaAndNeverSpendsTheBodyTwice()
    {
        var g = CityGame("S01-03D1");
        var city = g.State.Variant!.CityCards[0]!;
        var owner = g.State.Players[0];
        owner.Hp = 0;
        var count = g.State.Variant.CityArmors[0].Count;
        var result = g.Handle(0, new L12Command("activateAbility", CardInstanceId: city.InstanceId, Ability: "valhallaDiscount"));
        Assert.True(result.Accepted, result.Error);
        var ask = g.State.Variant.PendingChoice!.Prompt;
        Assert.DoesNotContain("hp", ask.ValidChoices);
        Assert.Equal(count, ask.ValidChoices.Length);
        var answer = new L12Command("resolvePrompt", PromptId: ask.PromptId, Choice: ask.ValidChoices[0]);
        var paid = g.Handle(0, answer);
        Assert.True(paid.Accepted, paid.Error);
        Assert.Equal(count - 1, g.State.Variant.CityArmors[0].Count);
        Assert.Equal(0, owner.Hp);
        Assert.Equal(1, owner.MasterDamageTakenThisTurn);
        Assert.Null(g.State.Winner);
        Assert.False(g.Handle(0, answer).Accepted);
    }

    [Theory]
    [InlineData("doubleDragon", 0, 2)]
    [InlineData("deity", 1, 0)]
    public void AnnihilationHitsEachMasterOncePerTurn(string variant, int team, int other)
    {
        var g = L12VariantOpeningTests.Open(variant);
        var state = g.State;
        state.ActiveDisaster = (L12CardInstance)Invoke(g, "CreateCard", "S01-DS10", "final")!;
        state.TurnSerial = 7;
        int original = state.Players[team].Hp;
        int second = state.Players[other].Hp;
        Invoke(g, "ResolveTurnStartDisasterEffectIfNeeded");
        Invoke(g, "ResolveTurnStartDisasterEffectIfNeeded");
        Assert.Equal(original - 2, state.Players[team].Hp);
        Assert.Equal(original - 2, state.Players[team + 1].Hp);
        if (variant == "doubleDragon") Assert.Equal(second - 2, state.Players[other].Hp);
    }

    [Fact]
    public void ThunderReturnsOneLegionByTheLowerTeamChosenSeat()
    {
        var g = L12VariantOpeningTests.Open("doubleDragon");
        var state = g.State;
        var chosen = state.Players[3];
        var unit = chosen.Library.First(c => c.CardType == "legion");
        chosen.Library.Remove(unit);
        chosen.Field[0][3] = unit;
        var item = new L12StackItem
        {
            StackItemId = "thunder", Controller = 0, SourceCardId = "test-thunder",
            SourceInstanceId = "thunder-1", SourceName = "雷霆天怒", Trigger = "disaster", Text = "最低队执行"
        };
        state.EffectStack.Add(item);
        typeof(L12GameEngine).GetField("_variantAnswerCue", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(g, new List<string> { "3" });
        Invoke(g, "ResolveThunderWrathRolls", item, 6, 1);
        var prompt = Assert.Single(state.PendingPrompts);
        Assert.Equal(3, prompt.PlayerIndex);
        Assert.Contains(unit.InstanceId, prompt.ValidChoices);
        Assert.Equal(string.Empty, item.Data["thunderLosers"]);
        Assert.Equal("我方前排右格", (string)Invoke(g, "PlayerBattlefieldSlotLabel", 3, 2, 0, 3)!);
        Assert.Equal("对手的后排右中格", (string)Invoke(g, "ResponseBattlefieldSlotLabel", 0, 3, 1, 2)!);
        Assert.DoesNotContain(unit.InstanceId, JsonSerializer.Serialize(g.SnapshotForSpectator().Prompts));
    }

    [Fact]
    public void OnlyFourthSeatMeetsDiscardCondition()
    {
        var g = L12VariantOpeningTests.Open("doubleDragon");
        var p = g.State.Players[3];
        g.State.Players[2].Hand.Clear();
        while (p.Hand.Count < 6)
        {
            p.Hand.Add(p.Library[0]);
            p.Library.RemoveAt(0);
        }
        var candidate = new L12TriggerCandidate
        {
            CandidateId = "discard", SourceCardId = "S01-0209", Controller = 1, SourceInstanceId = "test",
            SourceName = "纳芙蒂蒂", Trigger = "enter", Text = "对方手牌数量不低于6张"
        };
        Assert.True((bool)Invoke(g, "PrepareOpponentHandDiscardTriggerCandidate", candidate)!);
        Assert.Equal("3", candidate.Data["eligibleDiscardOpponents"]);
        var item = new L12StackItem
        {
            StackItemId = "discard", SourceCardId = candidate.SourceCardId, Controller = candidate.Controller,
            SourceInstanceId = candidate.SourceInstanceId, SourceName = candidate.SourceName,
            Trigger = candidate.Trigger, Text = candidate.Text
        };
        foreach (var entry in candidate.Data) item.Data[entry.Key] = entry.Value;
        g.State.EffectStack.Add(item);
        Assert.True((bool)Invoke(g, "TryResolveOpponentHandDiscardTrigger", item)!);
        Assert.Equal(3, Assert.Single(g.State.PendingPrompts).PlayerIndex);
    }

    [Fact]
    public void ChosenOpponentAloneDiscardsTheirCard()
    {
        var g = L12VariantOpeningTests.Open("doubleDragon");
        g.State.Phase = L12Phase.Main;
        var item = new L12StackItem
        {
            StackItemId = "discard", SourceCardId = "S01-0308", Controller = 1, SourceInstanceId = "test-axe",
            SourceName = "血斧艾瑞克", Trigger = "after-damage", Text = "对方弃置1张手牌"
        };
        g.State.EffectStack.Add(item);
        typeof(L12GameEngine).GetField("_variantAnswerCue", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(g, new List<string> { "3" });
        Assert.True((bool)Invoke(g, "TryResolveOpponentHandDiscardTrigger", item)!);
        var prompt = Assert.Single(g.State.PendingPrompts);
        Assert.Equal(3, prompt.PlayerIndex);
        var card = g.State.Players[3].Hand.First();
        Assert.Contains(card.InstanceId, prompt.ValidChoices);
        foreach (var viewer in new[] { 0, 1, 2 })
        {
            Assert.Empty(g.SnapshotFor(viewer).Prompts);
            Assert.DoesNotContain(card.InstanceId, JsonSerializer.Serialize(g.SnapshotFor(viewer)));
        }
        var resolve = new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: card.InstanceId);
        Assert.False(g.Handle(2, resolve).Accepted);
        var success = g.Handle(3, resolve);
        Assert.True(success.Accepted, success.Error);
        Assert.Contains(card, g.State.Players[3].Graveyard);
    }

    [Fact]
    public void ResponsePassKeepsOtherPromptAcrossRecovery()
    {
        var g = Restore(L12VariantOpeningTests.Open("doubleDragon"));
        var state = g.State;
        state.Phase = L12Phase.Main;
        var unit = state.Players[0].Hand.First();
        state.EffectStack.Add(new L12StackItem {
            StackItemId = "test-1", Controller = 0, SourceName = unit.Name, SourceInstanceId = unit.InstanceId,
            SourceCardId = unit.CardId, Trigger = "test", Text = "响应"
        });
        state.ResponseWindow = (L12ResponseWindow)Invoke(g, "CreateResponseWindow", 0)!;
        Invoke(g, "OfferResponse");
        var p2 = state.PendingPrompts.Single(p => p.PlayerIndex == 2);
        var p3 = state.PendingPrompts.Single(p => p.PlayerIndex == 3);
        Assert.Equal(2, state.PendingPrompts.Count);
        var result = g.Handle(3, new("resolvePrompt", PromptId: p3.PromptId, Choice: "pass"));
        Assert.True(result.Accepted, result.Error);
        Assert.Equal(p2.PromptId, Assert.Single(state.PendingPrompts).PromptId);
        g = Restore(g);
        Assert.False(g.Handle(3, new("resolvePrompt", PromptId: p3.PromptId, Choice: "pass")).Accepted);
        Assert.True(g.Handle(2, new("resolvePrompt", PromptId: p2.PromptId, Choice: "pass")).Accepted);
        Assert.Equal(new[] { 0, 1 }, g.State.PendingPrompts.Select(p => p.PlayerIndex).Order().ToArray());
    }
}
