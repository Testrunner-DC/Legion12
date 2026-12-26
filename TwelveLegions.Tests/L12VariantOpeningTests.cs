using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class L12VariantOpeningTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    internal static L12GameEngine Open(string variant, bool skip = true)
    {
        var rule = L12VariantPolicy.For("sandbox", variant)!;
        var decks = Catalog.PresetDecks.Where(d => L12DeckValidator.CityFor(Catalog, d.MasterId) != null).ToArray();
        Assert.NotEmpty(decks);
        return new L12GameEngine(Catalog, "variant", "test", 47,
            Enumerable.Range(0, rule.Players).Select(i => $"玩家{i}").ToArray(),
            Enumerable.Range(0, rule.Players).Select(i => decks[i % decks.Length]).ToArray(),
            skipPreparation: skip, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion, variantId: variant);
    }

    [Theory]
    [InlineData("doubleDragon", 4, 0, 4)]
    [InlineData("fury", 2, 2, 3)]
    [InlineData("deity", 3, 1, 4)]
    public void BoardsAndCityZonesFollowPublishedRule(string variant, int players, int cities, int columns)
    {
        var engine = Open(variant);
        var state = engine.State;
        var setup = Assert.IsType<L12VariantSetup>(state.Variant);
        Assert.Equal(players, state.Players.Length);
        Assert.Equal(cities, setup.CityCards.Count(c => c is not null));
        Assert.False(setup.ArmorRevealed);
        Assert.Throws<InvalidOperationException>(() => engine.InitializeVariantSetup(variant));
        Assert.All(state.Players, p => Assert.All(p.Field, row => Assert.Equal(columns, row.Length)));
        var original = state.Players.Select(p => p.Library.ToArray()).ToArray();
        engine.RevealVariantArmor();
        engine.RevealVariantArmor();
        for (var i = 0; i < players; i++)
        {
            var player = state.Players[i];
            var armor = setup.CityArmors[i];
            var expected = setup.CityCards[i] is { } city ? L12DeckValidator.ArmorCount(Catalog.Cards[city.CardId]) : 0;
            Assert.Equal(expected, armor.Count);
            Assert.Equal(original[i].Take(expected), armor);
            Assert.Equal(original[i].Skip(expected), player.Library);
            Assert.Equal(expected > 0 ? 2 : 0, player.Morale.Count);
            Assert.All(player.Morale, m => Assert.False(m.Tapped));
            if (armor.Count == 0) continue;
            var target = armor[^1];
            Assert.False(engine.TakeVariantArmor((i + 1) % players, target.InstanceId));
            Assert.True(engine.TakeVariantArmor(i, target.InstanceId));
            Assert.False(engine.TakeVariantArmor(i, target.InstanceId));
            Assert.Contains(target, player.Hand);
            Assert.DoesNotContain(target, armor);
        }
        Assert.NotSame(state.Players[0].Field, state.Players[^1].Field);
        if (players > 2)
        {
            var first = state.Players[^2];
            var second = state.Players[^1];
            Assert.Same(first.Field, second.Field);
            Assert.InRange(first.MaxHp, 1, 16);
            first.Hp--;
            Assert.Equal(first.Hp, second.Hp);
            second.Hp--;
            Assert.Equal(first.Hp, second.Hp);
        }
    }

    [Theory]
    [InlineData("fury", "first", 4)]
    [InlineData("doubleDragon", "second", 5)]
    [InlineData("deity", "yes", 5)]
    [InlineData("deity", "no", 4)]
    public void PromptCommandsCompleteDraft(string variant, string choice, int count)
    {
        var game = Open(variant, skip: false);
        var state = game.State;
        for (int i = 0; i < 3; i++)
        {
            var prompt = Assert.Single(state.PendingPrompts);
            Assert.Equal(i == 0 ? (variant == "deity" ? "variant-extra" : "setup-initiative")
                : "variant-pick", prompt.Continuation);
            var selected = i == 0 ? new List<string> { choice } : prompt.ValidChoices.Take(prompt.MinChoose).ToList();
            var command = new L12Command("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: selected);
            Assert.False(game.Handle((prompt.PlayerIndex + 1) % state.Players.Length, command).Accepted);
            var result = game.Handle(prompt.PlayerIndex, command);
            Assert.True(result.Accepted, result.Error);
        }
        Assert.Equal(count, state.DisasterDeck.Count);
        Assert.Equal(count, state.DisasterDeck.Select(c => c.CardId).Distinct().Count());
        Assert.Equal("S01-DS10", state.DisasterDeck[^1].CardId);
        Assert.Empty(state.DisasterPool);
        Assert.Empty(state.Variant!.Candidates);
    }

    [Theory]
    [InlineData("doubleDragon")]
    [InlineData("deity")]
    [InlineData("fury")]
    public void EachSeatMulligansAndTeamConsentAdvancesOnlyOnce(string variant)
    {
        var game = Open(variant);
        var state = game.State;
        foreach (var player in state.Players)
        {
            var action = game.Handle(player.PlayerIndex, new L12Command("mulligan", CardInstanceIds: []));
            Assert.True(action.Accepted, action.Error);
        }
        Assert.True(state.Variant!.ArmorRevealed);
        Assert.Equal(L12Phase.Main, state.Phase);
        for (var round = 1; round <= 2; round++)
        {
            var side = state.Variant.SeatSides[state.ActivePlayer];
            var actors = state.Players.Where(p => state.Variant.SeatSides[p.PlayerIndex] == side).Reverse().ToArray();
            foreach (var actor in actors)
            {
                int extra = state.Variant.CityCards[actor.PlayerIndex] is null ? 0 : 2;
                Assert.Equal(extra + round, actor.Morale.Count);
            }
            var turn = state.TurnSerial;
            if (actors.Length > 1)
            {
                var member = actors[0].PlayerIndex;
                Assert.True(game.Handle(member, new L12Command("endTurn")).Accepted);
                Assert.NotEqual(0, state.Variant.EndMask);
                Assert.True(game.Handle(member, new L12Command("endTurn")).Accepted);
                Assert.Equal(0, state.Variant.EndMask);
            }
            foreach (var actor in actors)
            {
                Assert.Equal(turn, state.TurnSerial);
                var result = game.Handle(actor.PlayerIndex, new L12Command("endTurn"));
                Assert.True(result.Accepted, result.Error);
            }
            Assert.Equal(turn + 1, state.TurnSerial);
            Assert.NotEqual(side, state.Variant.SeatSides[state.ActivePlayer]);
        }
    }

    [Fact]
    public void OnlyOneSharedPaymentPerTeamReset()
    {
        var state = Open("deity").State;
        var setup = state.Variant!;
        Assert.Equal(0, state.FirstPlayer);
        Assert.Equal(0, state.ActivePlayer);
        Assert.False(setup.CanSpendShared(0));
        Assert.True(setup.TrySpendShared(2));
        Assert.False(setup.TrySpendShared(1));
        setup.ResetShared(0, 1);
        Assert.False(setup.CanSpendShared(2));
        setup.ResetShared(1, 2);
        Assert.True(setup.TrySpendShared(1));
        setup.ResetShared(2, 2);
        setup.ResetShared(2, 1);
        Assert.False(setup.CanSpendShared(2));
        setup.ResetShared(2, 4);
        Assert.True(setup.CanSpendShared(1));
        Assert.True(setup.CanSpendShared(2));
        foreach (var player in state.Players.Skip(1))
        {
            Assert.Empty(player.Morale);
            Assert.Equal(player.Faction == "taiyangcheng" ? 5 : 7, player.MoraleDeck.Count);
        }
    }
}
