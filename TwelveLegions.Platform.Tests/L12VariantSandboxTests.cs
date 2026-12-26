using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using static TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class L12VariantSandboxTests
{
    private static L12CustomDeckSubmission Deck(L12Catalog catalog, bool unique)
    {
        var preset = catalog.PresetDecks[0];
        var replacements = new Queue<string>(catalog.Cards.Values
            .Where(c => c.CardType == "legion" && c.Faction == "universal"
                && c.Id.StartsWith("S02-") && !preset.CardIds.Contains(c.Id))
            .SelectMany(c => Enumerable.Repeat(c.Id, 3)));
        var deck = new L12CustomDeckSubmission
        {
            Name = unique ? "乙组" : "甲组", MasterId = preset.MasterId,
            CardIds = preset.CardIds.Select(id => unique && catalog.Cards[id].Faction == "universal"
                ? replacements.Dequeue() : id).ToList(),
            MoraleIds = [.. preset.MoraleIds], SpecialIds = [.. preset.SpecialIds]
        };
        Assert.True(L12DeckValidator.TryValidate(catalog, deck, out _, out var why), why);
        return deck;
    }

    [Theory]
    [InlineData("fury", 2)]
    [InlineData("doubleDragon", 4)]
    [InlineData("deity", 3)]
    public async Task AuthorisedPlayerGetsAllSandboxSeatsOnly(string mode, int count)
    {
        await using var f = await Fixture.Create();
        var decks = Enumerable.Range(0, count).Select(i => Deck(f.Catalog,
            mode == "doubleDragon" ? i % 2 == 1 : i == 2)).ToArray();
        if (count > 2)
        {
            var bad = await f.Manager.CreateSandboxAsync(f.Student,
                new(VariantId: mode, SeatDecks: Enumerable.Repeat(decks[0], count).ToArray()));
            Assert.DoesNotContain(bad, m => JsonSerializer.Serialize(m.Payload).Contains("gameState"));
        }
        var started = await f.Manager.CreateSandboxAsync(f.Student, new(VariantId: mode, SeatDecks: decks));
        var game = Message(started, "gameState");
        Assert.True(game.GetProperty("gmEnabled").GetBoolean());
        var state = game.GetProperty("state");
        Assert.Equal(mode, state.GetProperty("variant").GetProperty("variantId").GetString());
        Assert.Equal(count, state.GetProperty("players").GetArrayLength());
        foreach (var seat in state.GetProperty("players").EnumerateArray()) Assert.True(seat.TryGetProperty("hand", out _));
        Assert.Empty(await f.Recorder.ListMatchesForAccountAsync(f.AccountId, "learner"));
    }
}
