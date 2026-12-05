using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

// User ruling 2026-12-05: every opening decision shares the 选择天灾 time budget, so the trial
// ordering prompt (安格斯 and every other master that orders trials) must time out instead of
// holding the room forever.
public sealed class RankedSetupOpeningTimerTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Arrange()
    {
        var game = new L12GameEngine(Catalog, "opening-timer", "OPENING-TIMER", 20261205,
            ["甲", "乙"], [0, 0], skipPreparation: true, autoPassEmptyResponses: false,
            concealHiddenResponseAvailability: false, stateFormatVersion: 2);
        game.State.Phase = L12Phase.DisasterPreparation;
        return game;
    }

    private static void AddPrompt(L12GameEngine game, int playerIndex, string continuation, params string[] choices)
        => game.State.PendingPrompts.Add(new L12Prompt
        {
            PromptId = $"prompt-{continuation}",
            PlayerIndex = playerIndex,
            Kind = continuation,
            Text = continuation,
            ValidChoices = [.. choices],
            MinChoose = 1,
            MaxChoose = Math.Max(1, choices.Length),
            Continuation = continuation,
        });

    [Fact]
    public void TrialOrderPromptIsTimedAndDefaultsToTheOrderAlreadyShown()
    {
        var game = Arrange();
        AddPrompt(game, 0, "setup-trial-order", "trial-b", "trial-a");

        Assert.True(game.HasTimedRankedSetupDecision(0));
        Assert.False(game.HasTimedRankedSetupDecision(1));

        Assert.True(game.TryCreateRankedSetupTimeoutCommand(0, out var command));
        Assert.Equal("resolvePrompt", command.Type);
        Assert.Equal("prompt-setup-trial-order", command.PromptId);
        Assert.Equal(new[] { "trial-b", "trial-a" }, command.CardInstanceIds);
    }

    [Fact]
    public void OptionalS2OpeningEffectTimesOutAsNotActivated()
    {
        var game = Arrange();
        AddPrompt(game, 1, "setup-s2-thor-hammer", "yes", "no");

        Assert.True(game.HasTimedRankedSetupDecision(1));
        Assert.True(game.TryCreateRankedSetupTimeoutCommand(1, out var command));
        Assert.Equal("resolvePrompt", command.Type);
        Assert.Equal(new[] { "no" }, command.CardInstanceIds);
    }

    [Fact]
    public void TimedRankedSetupDecisionStaysFalseOutsidePreparationPhases()
    {
        var game = Arrange();
        AddPrompt(game, 0, "setup-trial-order", "a", "b");
        game.State.Phase = L12Phase.Main;
        Assert.False(game.HasTimedRankedSetupDecision(0));
    }
}
