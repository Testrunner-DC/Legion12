using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class MengPoFirstTurnTriggerTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    [InlineData(0, true, false)]
    [InlineData(1, false, false)]
    [InlineData(0, false, true)]
    [InlineData(1, true, true)]
    public void LastMoraleWithNoTargetMustOfferRecoveryBeforeTurnHandoff(int actor, bool accept, bool interrupted)
    {
        var game = OpenGame(actor);
        Play(game, actor, new("activateAbility", $"master-{actor}", Ability: "mengpoSilence"));
        var target = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("active-target", target.Kind);
        void Pay() => Play(game, actor, new("resolvePrompt", PromptId: target.PromptId, CardInstanceIds: []));
        if (interrupted)
        {
            // Capture real queued work before the outer dispatch drains its in-memory wakeup.
            // No private match data, fabricated candidates, or direct writes to game state.
            var dispatch = typeof(L12GameEngine).GetMethod("WithinEffectWorkDispatch",
                BindingFlags.Instance | BindingFlags.NonPublic)!.MakeGenericMethod(typeof(bool));
            L12GameEngine? checkpoint = null;
            dispatch.Invoke(game, [new Func<bool>(() =>
            {
                Pay();
                checkpoint = Restore(game);
                return true;
            })]);
            game = Assert.IsType<L12GameEngine>(checkpoint);
            Assert.Empty(game.State.EffectStack);
            Assert.Empty(game.State.PendingPrompts);
            Assert.Single(game.State.PendingTriggerBatches);
            Assert.Contains("queued:factionZeroRecovery", game.State.Players[actor].UsedAbilities);
            var before = game.State.Revision;
            Assert.False(game.Handle(actor, new("endTurn")).Accepted);
            Assert.Equal(before + 1, game.State.Revision);
        }
        else Pay();

        Assert.Equal(L12Phase.Main, game.State.Phase);
        Assert.Equal(0, game.State.TurnSerial);
        Assert.Empty(game.State.Players[actor].Morale);
        var offer = Assert.Single(game.State.PendingPrompts);
        Assert.Equal(actor, offer.PlayerIndex);
        Assert.Equal("S01-01C1", offer.SourceCardId);
        Assert.Contains("mode:use", offer.ValidChoices);
        Assert.Contains("mode:none", offer.ValidChoices);
        var revision = game.State.Revision;
        Assert.False(game.Handle(actor, new("endTurn")).Accepted);
        Assert.Equal(revision, game.State.Revision);
        game = Restore(game);
        Assert.Equal(offer.PromptId, Assert.Single(game.State.PendingPrompts).PromptId);
        Play(game, actor, new("resolvePrompt", PromptId: offer.PromptId, Choice: accept ? "mode:use" : "mode:none"));
        var player = game.State.Players[actor];
        Assert.Equal(accept ? 2 : 0, player.Morale.Count);
        Assert.All(player.Morale, card => Assert.True(card.Tapped));
        Assert.DoesNotContain("queued:factionZeroRecovery", player.UsedAbilities);
        Assert.Equal(accept, player.UsedAbilities.Contains("trigger:factionZeroRecovery"));
        Assert.Empty(game.State.PendingTriggerBatches);
        Assert.Empty(game.State.PendingTriggerStackCandidates);
        Assert.Empty(game.State.PendingPrompts);
        Play(game, actor, new("endTurn"));
        Assert.Equal(1, game.State.TurnSerial);
        Assert.Equal(1 - actor, game.State.ActivePlayer);
    }

    private static L12GameEngine Restore(L12GameEngine game) =>
        L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), game.RandomState!.Value,
            game.CardFactSignalSequence, autoPassEmptyResponses: true, concealHiddenResponseAvailability: true);

    private static L12GameEngine OpenGame(int actor)
    {
        var deck = Catalog.DeckAt(0);
        var decks = Enumerable.Range(0, 2).Select(i => new L12PresetDeckDefinition
        {
            Name = "追费回归", MasterId = actor == i ? "S01-01M2" : "S01-01M1",
            CardIds = [.. deck.CardIds], MoraleIds = [.. deck.MoraleIds], SpecialIds = [.. deck.SpecialIds],
        }).ToArray();
        var game = new L12GameEngine(Catalog, "mengpo-turn", "fixture", 123, ["甲", "乙"], decks,
            disasterMode: "season", autoPassEmptyResponses: true, concealHiddenResponseAvailability: true,
            stateFormatVersion: 2, effectPresentationSnapshot: L12EffectPresentationSceneCatalog.Freeze(Catalog.AtomicEffects.All));
        for (var i = 0; i < 16 && game.State.PendingPrompts.FirstOrDefault() is { } p; i++)
        {
            var choice = p.Continuation == "setup-initiative"
                ? (p.PlayerIndex == actor ? "first" : "second") : p.ValidChoices.FirstOrDefault();
            Play(game, p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: choice));
        }
        for (var seat = 0; seat < 2; seat++)
            Play(game, seat, new("mulligan", CardInstanceIds: game.State.Players[seat].Hand.Take(5)
                .Select(card => card.InstanceId).ToList()));
        Assert.Equal(actor, game.State.ActivePlayer);
        Assert.Single(game.State.Players[actor].Morale);
        return game;
    }

    private static void Play(L12GameEngine game, int actor, L12Command command)
    {
        var result = game.Handle(actor, command);
        Assert.True(result.Accepted, result.Error);
    }
}
