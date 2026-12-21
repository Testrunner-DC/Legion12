using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class SortieHandOriginTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    [InlineData(0, "play", false)]
    [InlineData(1, "play", true)]
    [InlineData(0, "hand", false)]
    [InlineData(1, "hand", false)]
    [Trait("L12Evidence", "card:S01-0012,S02-0403,S01-0414")]
    public void OkitaFreePlayKeepsChargeForTheNextPlayFromHand(int actor, string mode, bool restore)
    {
        var game = Create(actor);
        var player = game.State.Players[actor];
        player.Field[0][0] = Card("S02-0403", "okita", actor);
        player.Library.Insert(0, Card("S01-0414", "top", actor));
        player.Hand.Add(Card("S01-0414", "reserve", actor));
        PlaySortie(game, actor);
        Send(game, actor, new("attack", "okita", Target: new("master")));
        PassResponses(game);
        Assert.Equal("s2-okita-top", Assert.Single(game.State.PendingPrompts).Data["action"]);
        Choose(game, mode);
        if (mode == "play")
        {
            if (restore)
            {
                game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
                    game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
                    autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
                player = game.State.Players[actor];
            }
            Choose(game, "0:1");
        }
        PassResponses(game);
        if (game.State.PendingDefense is not null)
            Send(game, 1 - actor, new("resolveDefense"));
        PassResponses(game);
        Assert.Empty(game.State.PendingPrompts);
        Assert.DoesNotContain(player.Library, card => card.InstanceId == "top");
        if (mode == "play")
        {
            Assert.Equal("top", player.Field[0][1]?.InstanceId);
            Assert.False(player.Field[0][1]!.HasCharge);
        }
        else Assert.Contains(player.Hand, card => card.InstanceId == "top");
        Assert.Equal(6, player.NextLegionChargeMaxCost);

        var next = mode == "play" ? "reserve" : "top";
        Send(game, actor, new("playCard", next, Row: 0, Slot: 2));
        PassResponses(game);
        Assert.Equal(next, player.Field[0][2]?.InstanceId);
        Assert.True(player.Field[0][2]!.HasCharge);
        Assert.Null(player.NextLegionChargeMaxCost);
    }

    [Fact]
    public void GmPlacementAndFreePlayFromHandUseDifferentOrigins()
    {
        var game = Create(0);
        var player = game.State.Players[0];
        player.Hand.Add(Card("S01-0414", "in-hand", 0));
        PlaySortie(game, 0);
        var placed = game.HandleGm(new("placeCard", 0, "S01-0414", Row: 0, Slot: 0));
        Assert.True(placed.Accepted, placed.Error);
        Assert.False(player.Field[0][0]!.HasCharge);
        Assert.Equal(6, player.NextLegionChargeMaxCost);

        var played = game.HandleGm(new("playHandCard", 0, CardInstanceId: "in-hand", Row: 0, Slot: 1));
        Assert.True(played.Accepted, played.Error);
        Assert.True(player.Field[0][1]!.HasCharge);
        Assert.Null(player.NextLegionChargeMaxCost);
    }

    [Fact]
    public void PromotionFromHandStillConsumesCharge()
    {
        var game = Create(0);
        var player = game.State.Players[0];
        player.Field[0][0] = Card("S02-0508", "foundation", 0);
        player.Hand.Add(Card("S02-0507", "promotion", 0));
        PlaySortie(game, 0);
        player.Morale.Add(new() { InstanceId = "power", CardId = "S02-05C1", IsGodPower = true });
        Send(game, 0, new("playCard", "promotion", Choice: "promotion:foundation"));
        var promoted = player.Field[0][0]!;
        Assert.Equal("promotion", promoted.InstanceId);
        Assert.Equal("foundation", Assert.Single(promoted.AttachedCards).InstanceId);
        Assert.True(promoted.HasCharge);
        Assert.Null(player.NextLegionChargeMaxCost);
    }

    private static L12GameEngine Create(int actor)
    {
        var game = new L12GameEngine(Catalog, "sortie-origin", "LOCAL", 50218, ["甲", "乙"], [1, 1],
            skipPreparation: true, disasterMode: "none", autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion);
        game.State.FirstPlayer = game.State.ActivePlayer = actor;
        game.State.Round = 11;
        game.State.TurnSerial = 10;
        game.State.Phase = L12Phase.Main;
        foreach (var player in game.State.Players)
        {
            player.Hand.Clear();
            player.Library.Clear();
            player.Morale.Clear();
            player.MoraleDeck.Clear();
            for (var i = 0; i < 4; i++)
                player.Library.Add(Card("S02-0511", $"draw-{player.PlayerIndex}-{i}", player.PlayerIndex));
        }
        var owner = game.State.Players[actor];
        owner.Hand.Add(Card("S01-0012", "sortie", actor));
        for (var i = 0; i < 4; i++)
            owner.Morale.Add(new() { InstanceId = $"pay-{i}", CardId = "S01-01C1" });
        return game;
    }

    private static L12CardInstance Card(string id, string instance, int owner)
    {
        var card = Catalog.Cards[id];
        return new()
        {
            InstanceId = instance, CardId = id, Name = card.NameZh, Faction = card.Faction,
            CardType = card.CardType, Cost = card.Cost ?? 0, HasPrintedCost = card.Cost.HasValue,
            EffectText = card.Effect, Traits = [.. card.Traits], Profession = card.Profession,
            EffectiveProfession = card.Profession, BaseTroops = card.Troops ?? 0, Troops = card.Troops ?? 0,
            DisasterLevel = card.DisasterLevel ?? 0, OwnerIndex = owner, SummonRound = -1,
        };
    }

    private static void PlaySortie(L12GameEngine game, int actor)
    {
        Send(game, actor, new("playCard", "sortie", CardInstanceIds: ["pay-0"]));
        PassResponses(game);
        Assert.Equal(6, game.State.Players[actor].NextLegionChargeMaxCost);
    }

    private static void Send(L12GameEngine game, int actor, L12Command command)
    {
        var result = game.Handle(actor, command);
        Assert.True(result.Accepted, $"{command.Type}/{command.Choice} {result.Error}");
    }

    private static void Choose(L12GameEngine game, string choice)
    {
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Contains(choice, prompt.ValidChoices);
        Send(game, prompt.PlayerIndex, new("resolvePrompt", PromptId: prompt.PromptId, Choice: choice));
    }

    private static void PassResponses(L12GameEngine game)
    {
        for (var i = 0; i < 30 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; i++)
            Choose(game, "pass");
        Assert.DoesNotContain(game.State.PendingPrompts, prompt => prompt.Kind == "response");
    }
}
