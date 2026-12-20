using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class ValkyrieDrawPhaseLifecycleProfileTests
{
    private const string AbilityId = "S01-03M1:ability:static:794dd14bacd363d7";
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Fact]
    [L12AbilityEvidence(AbilityId, "normal", "reconnect", "presentation-consumers")]
    public void FirstTurnDrawPhaseMillsTwoSequentialCardsAndRestoresWithoutRepeating()
    {
        var game = Create(72480);
        game.State.FirstPlayer = 0;
        game.State.ActivePlayer = 0;
        game.State.Round = 1;
        var player = game.State.Players[0];
        var handBefore = player.Hand.Count;
        var libraryBefore = player.Library.Count;
        var graveBefore = player.Graveyard.Count;

        Assert.True(game.Handle(0, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
        Assert.True(game.Handle(1, new L12Command("mulligan", CardInstanceIds: [])).Accepted);

        Assert.Equal(handBefore, player.Hand.Count);
        Assert.Equal(libraryBefore - 2, player.Library.Count);
        Assert.Equal(graveBefore + 2, player.Graveyard.Count);
        Assert.Contains(game.State.Events, entry => entry.Type == "phase-detail"
            && entry.Text.Contains("弃置牌库顶部2张牌", StringComparison.Ordinal));
        Assert.DoesNotContain(game.State.Events, entry => entry.Type == "draw-skipped" && entry.PlayerIndex == 0);
        var visibleGraveCount = GraveyardProjection(game).GetArrayLength();
        Assert.Equal(player.Graveyard.Count, visibleGraveCount);

        game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        player = game.State.Players[0];
        Assert.Equal(handBefore, player.Hand.Count);
        Assert.Equal(libraryBefore - 2, player.Library.Count);
        Assert.Equal(graveBefore + 2, player.Graveyard.Count);
        Assert.Equal(visibleGraveCount, GraveyardProjection(game).GetArrayLength());
        Assert.Single(game.State.Events, entry => entry.Type == "phase-detail"
            && entry.Text.Contains("弃置牌库顶部2张牌", StringComparison.Ordinal));
    }

    [Fact]
    [L12AbilityEvidence(AbilityId, "short-library-sequential")]
    public void OneCardLibraryKeepsTheCompletedDiscardAndImmediatelyLosesBeforeAnyLaterEffect()
    {
        var game = Create(72481);
        game.State.FirstPlayer = 0;
        game.State.ActivePlayer = 0;
        game.State.Round = 1;
        var player = game.State.Players[0];
        Assert.True(game.Handle(0, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
        var onlyCard = player.Library[0];
        player.Library.Clear();
        player.Library.Add(onlyCard);
        var graveBefore = player.Graveyard.Count;

        Assert.True(game.Handle(1, new L12Command("mulligan", CardInstanceIds: [])).Accepted);

        Assert.Empty(player.Library);
        Assert.Contains(onlyCard, player.Graveyard);
        Assert.Equal(graveBefore + 1, player.Graveyard.Count);
        Assert.Equal(L12Phase.GameOver, game.State.Phase);
        Assert.Equal(1, game.State.Winner);
        Assert.Empty(game.State.PendingPrompts);
        Assert.Empty(game.State.EffectStack);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void AutomaticDrawReplacesOnlyValkyriesDrawOnBothSeatsAndAfterRestore(int seat)
    {
        var game = Create(72480, seat);
        Assert.True(game.Handle(0, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
        for (var round = 1; round <= 4; round++)
        {
            var before = game.State.Players.Select(p => (Hand: p.Hand.Count,
                Library: p.Library.Count, Grave: p.Graveyard.Count)).ToArray();
            var firstEvent = game.State.Events.Count;
            var result = round == 1
                ? game.Handle(1, new L12Command("mulligan", CardInstanceIds: []))
                : game.Handle(game.State.ActivePlayer, new L12Command("endTurn"));
            Assert.True(result.Accepted, result.Error);
            Assert.Equal(round, game.State.Round);
            Assert.Equal(L12Phase.Main, game.State.Phase);
            var active = game.State.ActivePlayer;
            var player = game.State.Players[active];
            var mill = active == seat ? 2 : 0;
            var draw = active != seat && round > 1 ? 1 : 0;
            Assert.Equal(before[active].Hand + draw, player.Hand.Count);
            Assert.Equal(before[active].Library - draw - mill, player.Library.Count);
            Assert.Equal(before[active].Grave + mill, player.Graveyard.Count);
            if (active == seat)
            {
                var events = game.State.Events.Skip(firstEvent).ToArray();
                Assert.Single(events, e => e.Type == "phase-detail" && e.Text.Contains("弃置牌库顶部2张牌"));
                Assert.DoesNotContain(events, e => e.Type is "draw" or "draw-skipped"
                    || (e.Type is "phase-detail" or "turn-begin" && e.Text.Contains("抽") && !e.Text.Contains("弃置")));
            }
            if (round == 2)
                game = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
                    game.RandomState ?? throw new InvalidOperationException(), game.CardFactSignalSequence,
                    autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);
        }
    }

    [Fact]
    public void ManualDrawAlsoReplacesTheNormalDraw()
    {
        var game = Create(72480);
        Assert.True(game.HandleGm(new L12GmCommand("setPhase", 0, Phase: "Reset")).Accepted);
        var player = game.State.Players[0];
        var hand = player.Hand.Count;
        var library = player.Library.Count;
        var grave = player.Graveyard.Count;

        Assert.True(game.HandleGm(new L12GmCommand("nextPhase", 0)).Accepted);
        Assert.Equal(L12Phase.Draw, game.State.Phase);
        Assert.Equal(hand, player.Hand.Count);
        Assert.Equal(library - 2, player.Library.Count);
        Assert.Equal(grave + 2, player.Graveyard.Count);
    }

    private static JsonElement GraveyardProjection(L12GameEngine game)
    {
        var snapshot = JsonSerializer.SerializeToElement(game.SnapshotFor(0),
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        return snapshot.GetProperty("players")[0].GetProperty("graveyard");
    }

    private static L12GameEngine Create(int seed, int seat = 0)
    {
        var baseDeck = Catalog.DeckAt(0);
        var deck = new L12PresetDeckDefinition
        {
            Name = "瓦尔基里抽牌阶段测试",
            MasterId = "S01-03M1",
            CardIds = [.. baseDeck.CardIds],
            MoraleIds = [.. baseDeck.MoraleIds],
            SpecialIds = [.. baseDeck.SpecialIds],
        };
        return new L12GameEngine(Catalog, "valkyrie-draw-phase", "VALKYRIE-DRAW", seed,
            ["甲", "乙"], seat == 0 ? [deck, baseDeck] : [baseDeck, deck], skipPreparation: true, disasterMode: "none",
            stateFormatVersion: 2);
    }
}
