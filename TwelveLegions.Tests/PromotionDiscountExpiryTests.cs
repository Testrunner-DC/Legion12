using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class PromotionDiscountExpiryTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12CardInstance Card(string id, string instance, int owner = 0)
    {
        var card = Catalog.Cards[id];
        return new L12CardInstance
        {
            InstanceId = instance, CardId = id, Name = card.NameZh, Faction = card.Faction,
            CardType = card.CardType, ImageUrl = card.ImageUrl, Cost = card.Cost ?? 0,
            EffectText = card.Effect, Traits = [.. card.Traits], Profession = card.Profession,
            EffectiveProfession = card.Profession, BaseTroops = card.Troops ?? 0, Troops = card.Troops ?? 0,
            OwnerIndex = owner, SummonRound = -1,
        };
    }

    private static void Send(L12GameEngine game, int seat, L12Command command)
    {
        var result = game.Handle(seat, command);
        Assert.True(result.Accepted, $"{command.Type} / {command.Choice}: {result.Error}");
    }

    private static void Drain(L12GameEngine game)
    {
        for (var i = 0; i < 30 && game.State.PendingPrompts.FirstOrDefault() is { } prompt; i++)
        {
            var choices = prompt.ValidChoices;
            if (prompt.Continuation == "play-morale-choice")
            {
                var payment = game.State.Players[prompt.PlayerIndex].Morale
                    .Where(m => !m.Tapped && choices.Contains(m.InstanceId)).Take(prompt.MaxChoose)
                    .Select(m => m.InstanceId).ToList();
                Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: payment));
            }
            else if (prompt.Kind == "trigger-order")
                Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: [.. choices]));
            else
            {
                var pass = new[] { "skip", "mode:none", "pass", "no" }.FirstOrDefault(c => choices.Contains(c));
                Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, Choice: pass ?? choices[0]));
            }
        }
        Assert.Empty(game.State.PendingPrompts);
    }

    private static void EndTurn(L12GameEngine game, int seat)
    {
        Send(game, seat, new("endTurn"));
        Drain(game);
        Assert.Equal(L12Phase.Main, game.State.Phase);
    }

    // Seed zones and resources only. The foundation enters, discounts resolve and turns end through commands.
    private static L12GameEngine Prepare(string id, string foundation, string source, int power)
    {
        var basis = Catalog.PresetDecks.First(deck => deck.MasterId == "S02-05M2");
        var ids = basis.CardIds.ToList();
        ids.Remove("S02-0005");
        ids.Remove("S02-0517");
        ids.AddRange(["S01-0016", "ST05-01"]);
        var deck = new L12PresetDeckDefinition
        {
            Name = "Olympus", MasterId = "S02-05D1", CardIds = ids, MoraleIds = [.. basis.MoraleIds], SpecialIds = [],
        };
        Assert.True(L12DeckValidator.TryValidatePreset(Catalog, deck, out var reason), reason);
        var game = new L12GameEngine(Catalog, "promotion-discount", "PROMO", 50101, ["甲", "乙"], [deck, deck],
            skipPreparation: true, disasterMode: "none", autoPassEmptyResponses: true,
            concealHiddenResponseAvailability: false, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        game.State.ActivePlayer = game.State.FirstPlayer = 0;
        game.State.Round = 11;
        game.State.TurnSerial = 10;
        game.State.Phase = L12Phase.Main;
        foreach (var p in game.State.Players)
        {
            p.Hand.Clear();
            p.Library.Clear();
            p.Morale.Clear();
            p.MoraleDeck.Clear();
            for (var i = 0; i < 7; i++)
                p.Library.Add(Card("S02-0511", $"draw-{p.PlayerIndex}-{i}", p.PlayerIndex));
        }
        var player = game.State.Players[0];
        for (var i = 0; i < 8; i++)
            player.Morale.Add(new L12MoraleCard { InstanceId = $"m-{i}", CardId = "S02-05C1", IsGodPower = i >= 8 - power });
        player.Hand.Add(Card(foundation, "base"));
        player.Hand.Add(Card(id, "promoted"));
        Send(game, 0, new("playCard", "base", Row: 0, Slot: 1));
        Drain(game);
        if (source == "forge")
        {
            player.Hand.Add(Card("S02-0520", "forge"));
            Send(game, 0, new("playCard", "forge"));
            Drain(game);
        }
        EndTurn(game, 0);
        EndTurn(game, 1);
        if (source == "forge")
            Send(game, 0, new("activateAbility", "forge", Ability: "forgePromotionDiscount"));
        if (source == "divinity")
            Send(game, 0, new("activateAbility", "master-0", Ability: "divinityFreePromotion"));
        Drain(game);
        Assert.Equal(source != "plain", player.NextS2PromotionGodPowerDiscount > 0);
        Assert.Equal(power, ActivePower(player));
        return game;
    }

    private static int ActivePower(L12PlayerState player) => player.Morale.Count(m => m.IsGodPower && !m.Tapped);

    private static L12GameEngine Restore(L12GameEngine game)
        => L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: true, concealHiddenResponseAvailability: false);

    public static IEnumerable<object[]> Cases()
    {
        foreach (var (id, basis, price) in new[]
        {
            ("S02-0501", "S02-0502", 2), ("S02-0503", "S02-0504", 2), ("S02-0505", "S02-0506", 1),
            ("S02-0507", "S02-0508", 1), ("ST05-01", "S02-0512", 2),
        })
        foreach (var source in new[] { "plain", "forge", "divinity" })
        foreach (var later in new[] { false, true })
        {
            var cost = later || source == "plain" ? price : source == "forge" ? price - 1 : 0;
            yield return [id, basis, price, source, later, price, cost];
            if (cost > 0) yield return [id, basis, price, source, later, cost - 1, cost];
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void OffersAndActualPaymentsAgreeAcrossTurns(string id, string basis, int price,
        string source, bool later, int power, int cost)
    {
        var game = Prepare(id, basis, source, power);
        if (later)
        {
            EndTurn(game, 0);
            Assert.Equal(0, game.State.Players[0].NextS2PromotionGodPowerDiscount);
            game = Restore(game);
            EndTurn(game, 1);
        }
        var player = game.State.Players[0];
        var view = JsonSerializer.SerializeToElement(game.SnapshotFor(0)).GetProperty("Players")[0];
        Assert.Equal(power >= cost, view.GetProperty("promotionOptions").TryGetProperty("promoted", out _));
        var direct = new L12Command("playCard", "promoted", Choice: "promotion:base");
        var hand = view.GetProperty("hand").EnumerateArray().Single(c => c.GetProperty("InstanceId").GetString() == "promoted");
        Assert.Equal(power >= cost, hand.TryGetProperty("PromotionCost", out var quote));
        if (power < cost)
        {
            var before = game.SerializeFullState();
            foreach (var cmd in new[] { direct, new L12Command("playCard", "promoted"),
                         new L12Command("playCard", "promoted", Choice: "promotion-mode") })
            {
                Assert.False(game.Handle(0, cmd).Accepted);
                Assert.Equal(before, game.SerializeFullState());
            }
            return;
        }

        Assert.Equal(price, quote.GetProperty("Printed").GetInt32());
        Assert.Equal(cost, quote.GetProperty("Paid").GetInt32());
        var expectedSource = later || source == "plain" ? null : source == "forge" ? "匠神锻造炉" : "奥林匹斯 诸神巅";
        Assert.Equal(expectedSource, quote.GetProperty("Source").GetString());
        foreach (var other in new[] { game.SnapshotFor(1), game.SnapshotForSpectator() })
        {
            var json = JsonSerializer.SerializeToElement(other);
            Assert.DoesNotContain("PromotionCost", json.GetRawText());
            Assert.DoesNotContain("\"promoted\"", json.GetRawText());
        }
        var copy = Restore(game);
        Send(copy, 0, direct);
        Send(game, 0, new("playCard", "promoted"));
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains($"原价{price}", prompt.Presentation!.Situation);
        Assert.Contains($"实付{cost}", prompt.Presentation.Situation);
        if (expectedSource is not null) Assert.Contains(expectedSource, prompt.Presentation.Situation);
        Assert.Empty(game.SnapshotFor(1).Prompts);
        Assert.Empty(game.SnapshotForSpectator().Prompts);
        var cmdPay = new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: "base");
        var resumed = Restore(game);
        Send(resumed, 0, cmdPay);
        Send(game, 0, cmdPay);
        Assert.Equal(game.SerializeFullState(), resumed.SerializeFullState());
        foreach (var engine in new[] { game, copy })
        {
            var owner = engine.State.Players[0];
            Assert.Equal(id, owner.Field[0][1]!.CardId);
            Assert.Equal("base", Assert.Single(owner.Field[0][1]!.AttachedCards).InstanceId);
            Assert.Equal(power - cost, ActivePower(owner));
            Assert.Equal(power - cost, owner.Morale.Count(m => m.IsGodPower));
            Assert.Equal(0, owner.NextS2PromotionGodPowerDiscount);
            var entry = Assert.Single(engine.State.Events, e => e.Type == "promotion");
            Assert.EndsWith(expectedSource is null ? $"神力实付{cost}" : $"神力{price}→{cost} {expectedSource}", entry.Text);
            Assert.DoesNotContain("PromotionCost", engine.SerializeFullState());
        }
        var committed = game.SerializeFullState();
        Assert.False(game.Handle(0, cmdPay).Accepted);
        Assert.Equal(committed, game.SerializeFullState());
    }

    [Theory]
    [InlineData("forge", 1)]
    [InlineData("divinity", 0)]
    public void CancelAndRetryOnlyConsumeTheNextPromotion(string source, int firstCost)
    {
        var game = Prepare("S02-0503", "S02-0504", source, 4);
        var player = game.State.Players[0];
        player.Hand.Add(Card("S02-0503", "second"));
        player.Field[0][2] = Card("S02-0504", "second-base");
        var offer = player.NextS2PromotionGodPowerDiscount;
        Send(game, 0, new("playCard", "promoted", Row: 0, Slot: 0));
        // Forge has already spent one morale. Only the other case can afford the eight-morale normal entry.
        if (source == "divinity")
        {
            var mode = Assert.Single(game.State.PendingPrompts);
            Assert.Equal("s2-promotion-mode", mode.Continuation);
            Assert.Contains($"实付{firstCost}", mode.Presentation!.Situation);
            Assert.DoesNotContain("实付", mode.Presentation.ChoiceConsequences["promotion"]);
            Assert.Contains("取消不扣费", mode.Presentation.Instruction);
            Send(game, 0, new("resolvePrompt", PromptId: mode.PromptId, Choice: "promotion"));
        }
        var root = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("s2-promotion-foundation", root.Continuation);
        Send(game, 0, new("resolvePrompt", PromptId: root.PromptId, Choice: "cancel"));
        Assert.Equal(offer, player.NextS2PromotionGodPowerDiscount);
        Assert.Equal(4, ActivePower(player));
        Assert.False(game.Handle(0, new("playCard", "promoted", Choice: "promotion:gone")).Accepted);
        Assert.Equal(offer, player.NextS2PromotionGodPowerDiscount);
        Assert.DoesNotContain(game.State.Events, e => e.Type == "promotion");
        Send(game, 0, new("playCard", "promoted", Choice: "promotion:base"));
        Drain(game);
        Assert.Equal(4 - firstCost, ActivePower(player));
        Send(game, 0, new("playCard", "second", Choice: "promotion:second-base"));
        Assert.Equal(2 - firstCost, ActivePower(player));
        var receipts = game.State.Events.Where(e => e.Type == "promotion").ToArray();
        Assert.Equal(2, receipts.Length);
        Assert.DoesNotContain("减", receipts[1].Text);
        Assert.DoesNotContain("免付", receipts[1].Text);
        Assert.Contains("实付2", receipts[1].Text);
    }

    [Fact]
    public void CancellingTheModeAndPayingForNormalEntryKeepTheOffer()
    {
        var game = Prepare("S02-0503", "S02-0504", "divinity", 2);
        var player = game.State.Players[0];
        var original = player.NextS2PromotionGodPowerDiscount;
        foreach (var choice in new[] { "cancel", "normal" })
        {
            Send(game, 0, new("playCard", "promoted", Row: 0, Slot: 0));
            var mode = Assert.Single(game.State.PendingPrompts);
            Send(game, 0, new("resolvePrompt", PromptId: mode.PromptId, Choice: choice));
            Drain(game);
            Assert.Equal(original, player.NextS2PromotionGodPowerDiscount);
            Assert.Equal(choice == "cancel" ? 0 : 8, player.Morale.Count(m => m.Tapped));
            Assert.DoesNotContain(game.State.Events, e => e.Type == "promotion");
        }
        Assert.Equal("promoted", player.Field[0][0]!.InstanceId);
        Assert.Equal("base", player.Field[0][1]!.InstanceId);
    }

    [Fact]
    public void ExtraTurnStartsAtFullPrice()
    {
        var game = Prepare("S02-0503", "S02-0504", "divinity", 1);
        game.State.ExtraTurnsForPlayer = 0;
        EndTurn(game, 0);
        Assert.Equal(0, game.State.ActivePlayer);
        Assert.Equal(0, game.State.Players[0].NextS2PromotionGodPowerDiscount);
        Assert.False(game.Handle(0, new("playCard", "promoted", Choice: "promotion:base")).Accepted);
    }
}
