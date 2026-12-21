using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class TriggeredMasterWaiver14Tests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    // 座位、初始士气、甲斐姬、傲慢之罪、是否能够跟移、结算后活跃士气。
    [InlineData(0, 4, true, false, true, 0)]
    [InlineData(1, 4, true, false, true, 0)]
    [InlineData(0, 6, true, false, true, 2)]
    [InlineData(1, 6, true, false, true, 2)]
    [InlineData(0, 6, true, true, true, 0)]
    [InlineData(1, 5, true, true, false, 0)]
    [InlineData(0, 4, false, false, false, 0)]
    [InlineData(1, 6, false, false, true, 1)]
    [InlineData(0, 7, false, true, true, 0)]
    public void TsukuyomiFollowMoveWaivesOnlyThePrintedMoraleAfterKaiEnters(
        int seat, int initial, bool kai, bool pride, bool canFollow, int remaining)
    {
        var game = Create(seat, initial);
        var owner = game.State.Players[seat];
        var opponent = game.State.Players[1 - seat];
        if (pride)
        {
            // 双方空场时翻开天灾，消除军团数量差引起的弃置。
            game.InitializeGmDisasters();
            var deck = game.State.DisasterDeck;
            var disaster = Assert.Single(deck, card => card.CardId == "S02-DS06");
            deck.Remove(disaster);
            deck.Insert(0, disaster);
            Accept(game.HandleGm(new L12GmCommand("triggerDisaster")));
            PassResponses(game);
            Assert.Equal("S02-DS06", game.State.ActiveDisaster?.CardId);
        }

        // 对照组也从手牌打出同为3费的军团，随后进行一次横向位移。
        Accept(game.HandleGm(new L12GmCommand("placeCard", 1 - seat, "S01-0003",
            Row: 0, Slot: 2, TriggerEffects: false)));
        var target = Assert.IsType<L12CardInstance>(opponent.Field[0][2]);
        Assert.Equal(3, target.CurrentCost);
        Accept(game.HandleGm(new L12GmCommand("addCard", seat, kai ? "ST04-04" : "S01-0003")));
        var mover = Assert.Single(owner.Hand);
        Accept(game.Handle(seat, new L12Command("playCard", mover.InstanceId, Row: 0, Slot: 0)));
        PassResponses(game);
        Assert.Same(mover, owner.Field[0][0]);
        Assert.Equal(kai, owner.MasterMoraleWaiverUntilTurn >= game.State.TurnSerial);
        Assert.Equal(pride ? 4 : 3, owner.Morale.Count(card => card.Tapped));

        Accept(game.Handle(seat, new L12Command("move", mover.InstanceId, Row: 0, Slot: 1)));
        PassResponses(game);
        Assert.Same(mover, owner.Field[0][1]);
        Assert.Equal(pride ? 5 : 4, owner.Morale.Count(card => card.Tapped));
        var once = $"active:master-{seat}:tsukuyomiFollowMove";
        if (canFollow)
        {
            Choose(game, "mode:use");
            // 同时支付印刷费用和附加费时需指定第一份资源。
            if (!kai && pride)
                Choose(game, owner.Morale.First(card => !card.Tapped).InstanceId);
            Choose(game, target.InstanceId);
            Choose(game, "0:1");
            PassResponses(game);
            Assert.Contains(once, owner.UsedAbilities);
            Assert.Same(target, opponent.Field[0][1]);
            Assert.Null(opponent.Field[0][2]);
            Assert.Equal(2, target.CurrentCost);
        }
        else
        {
            if (game.State.PendingPrompts.Count > 0)
            {
                Assert.DoesNotContain("mode:use", Assert.Single(game.State.PendingPrompts).ValidChoices);
                Choose(game, "mode:none");
            }
            Assert.DoesNotContain(once, owner.UsedAbilities);
            Assert.Same(target, opponent.Field[0][2]);
            Assert.Equal(3, target.CurrentCost);
        }
        Assert.Equal(remaining, owner.Morale.Count(card => !card.Tapped));
        Assert.Equal(pride && canFollow ? 1 : 0, game.State.Events.Count(entry =>
            entry.Type == "cost" && entry.Text.Contains("傲慢之罪", StringComparison.Ordinal)));
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.PendingActivations);
        Assert.Empty(game.State.EffectStack);
    }

    private static L12GameEngine Create(int seat, int initial)
    {
        var original = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            MasterId = "S02-04M1", Name = "月读",
            CardIds = [.. original.CardIds], MoraleIds = [.. original.MoraleIds], SpecialIds = [],
        };
        var game = new L12GameEngine(Catalog, "triggered-master-waiver", "WAIVER14", 122214,
            ["甲", "乙"], seat == 0 ? [deck, original] : [original, deck], skipPreparation: true,
            disasterMode: "all", autoPassEmptyResponses: false, concealHiddenResponseAvailability: false,
            stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        game.State.ActivePlayer = game.State.FirstPlayer = seat;
        game.State.Round = 3;
        game.State.TurnSerial = 5;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Hand.Clear();
            player.Morale.Clear();
            foreach (var row in player.Field) Array.Clear(row);
        }
        for (var i = 0; i < initial; i++)
            game.State.Players[seat].Morale.Add(new L12MoraleCard
                { CardId = "S01-04C1", InstanceId = $"morale-{seat}-{i}" });
        return game;
    }

    private static void PassResponses(L12GameEngine game)
    {
        for (var i = 0; i < 20 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; i++)
            Choose(game, "pass");
        Assert.NotEqual("response", game.State.PendingPrompts.FirstOrDefault()?.Kind);
    }

    private static void Choose(L12GameEngine game, string choice)
    {
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(choice, prompt.ValidChoices);
        Accept(game.Handle(prompt.PlayerIndex, new L12Command("resolvePrompt",
            PromptId: prompt.PromptId, Choice: choice)));
    }

    private static void Accept(CommandResult result) => Assert.True(result.Accepted, result.Error);
}
