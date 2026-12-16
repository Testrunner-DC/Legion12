using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class TrialSegmentOutcomeTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SkyCityRecordsEachResponseWindowIndependently(int defendSegment)
    {
        var cards = Catalog.DeckAt(0);
        var decks = new[] { "ST06-M1", "S01-01M1" }.Select((master, i) => new L12PresetDeckDefinition
        {
            Name = "分段响应", MasterId = master, CardIds = [.. cards.CardIds],
            MoraleIds = [.. cards.MoraleIds], SpecialIds = i == 0 ? ["ST06-S1"] : [],
        }).ToArray();
        var game = new L12GameEngine(Catalog, "trial-outcome", "fixture", 123, ["甲", "乙"], decks,
            disasterMode: "none", autoPassEmptyResponses: true, concealHiddenResponseAvailability: true,
            stateFormatVersion: 2, effectPresentationSnapshot: L12EffectPresentationSceneCatalog.Freeze(Catalog.AtomicEffects.All));
        var state = game.State;
        var actor = state.Players[0];
        var opponent = state.Players[1];

        void Send(int seat, L12Command command)
        {
            var result = game.Handle(seat, command);
            Assert.True(result.Accepted, result.Error);
        }
        void Prepare(L12GmCommand command)
        {
            var result = game.HandleGm(command);
            Assert.True(result.Accepted, result.Error);
        }
        void Choose(string choice)
        {
            var p = state.PendingPrompts.First();
            Assert.Contains(choice, p.ValidChoices);
            Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: choice));
        }

        for (var i = 0; i < 16 && state.PendingPrompts.FirstOrDefault() is { } p; i++)
            Choose(p.Continuation == "setup-initiative" ? (p.PlayerIndex == 0 ? "first" : "second") : p.ValidChoices.First());
        for (var seat = 0; seat < 2; seat++) Send(seat, new("mulligan", CardInstanceIds: []));
        Prepare(new("setLife", Value: 4));
        Prepare(new("addMorale", 1, Value: 4));
        Prepare(new("addCard", 1, "S01-0016"));
        for (var i = 0; i < 4; i++)
            Prepare(new("placeCard", 0, "ST06-08", Row: i / 3, Slot: i % 3, TriggerEffects: false));
        Send(0, new("endTurn"));
        var defense = opponent.Hand.Last(c => c.CardId == "S01-0016");
        Send(1, new("playCard", defense.InstanceId, Row: 1, Slot: 0));
        Send(1, new("endTurn"));
        foreach (var card in actor.Field.SelectMany(row => row).OfType<L12CardInstance>())
            Send(0, new("activateAbility", card.InstanceId, Ability: "trialAdvance"));
        var trial = Assert.Single(actor.SpecialZones.Trials);
        var hand = actor.Hand.Count;
        Send(0, new("activateAbility", trial.InstanceId, Ability: "completeTrial"));
        for (var i = 0; i < 3; i++) Choose("mode:use");
        for (var segment = 1; segment <= 3; segment++)
        {
            // A concealed priority window may still ask the other seat to pass.
            if (Assert.Single(state.PendingPrompts).ValidChoices.SequenceEqual(["pass"])) Choose("pass");
            var prompt = Assert.Single(state.PendingPrompts);
            Assert.Equal("stack-response", prompt.Continuation);
            var segmentText = new[] { "获得2符文", "增加2点血量", "抽取1张牌" };
            Assert.Contains(segmentText[segment - 1], Assert.Single(state.EffectStack).Text);
            Assert.Contains(defense.InstanceId, prompt.ValidChoices);
            if (segment != defendSegment) { Choose("pass"); continue; }
            Choose(defense.InstanceId);
            var cost = Assert.Single(state.PendingPrompts);
            Assert.Equal("stack-response-discard", cost.Continuation);
            Assert.Contains("仅无效", cost.Presentation!.Instruction);
            Assert.Contains(segmentText[segment - 1], cost.Presentation.Instruction);
            Assert.Equal("返回重选", cost.ChoiceLabels["cancel"]);
            var unpaid = opponent.Hand.Select(c => c.InstanceId).ToArray();
            var discard = unpaid.First();
            var priority = state.ResponseWindow!.PriorityPlayer;
            var passed = state.ResponseWindow.ConsecutivePasses;
            Assert.False(game.Handle(1, new("resolvePrompt", PromptId: cost.PromptId,
                Choice: "cancel", CardInstanceIds: [discard])).Accepted);
            Choose("cancel");
            var renewed = Assert.Single(state.PendingPrompts);
            Assert.Equal("stack-response", renewed.Continuation);
            Assert.Equal(1, renewed.PlayerIndex);
            Assert.Equal(priority, state.ResponseWindow!.PriorityPlayer);
            Assert.Equal(passed, state.ResponseWindow.ConsecutivePasses);
            Assert.Equal(unpaid, opponent.Hand.Select(c => c.InstanceId));
            Assert.Same(defense, opponent.Field[1][0]);
            Assert.True(defense.Hidden);
            Assert.False(game.Handle(1, new("resolvePrompt", PromptId: cost.PromptId, Choice: discard)).Accepted);
            Choose(defense.InstanceId);
            var second = Assert.Single(state.PendingPrompts);
            Assert.Equal(cost.StackItemId, second.StackItemId);
            Choose(discard);
            Assert.Single(opponent.Graveyard, c => c.InstanceId == discard);
            Assert.False(game.Handle(1, new("resolvePrompt", PromptId: second.PromptId, Choice: "cancel")).Accepted);
            break;
        }
        if (state.PendingPrompts.Count == 1 && state.PendingPrompts[0].ValidChoices.SequenceEqual(["pass"]))
            Choose("pass");
        Assert.Empty(state.PendingPrompts);
        Assert.Empty(state.EffectStack);
        Assert.Equal(defendSegment == 1 ? 0 : 2, actor.SpecialZones.Runes);
        Assert.Equal(defendSegment == 2 ? 4 : 6, actor.Hp);
        Assert.Equal(defendSegment == 3 ? hand : hand + 1, actor.Hand.Count);
        var facts = game.CardFactSignals.Where(f => f.CardInstanceId == trial.InstanceId).ToArray();
        Assert.Equal(3, facts.Count(f => f.Kind == "push"));
        var terminals = facts.Where(f => f.Data?.GetValueOrDefault("trigger") == "trial-complete"
            && f.Kind is "resolve" or "negate" or "fizzle").ToArray();
        Assert.Equal(3, terminals.Select(f => f.Data!["stackItemId"]).Distinct().Count());
        Assert.Equal(Enumerable.Range(1, 3).Select(i => i == defendSegment ? "negate" : "resolve"),
            terminals.Select(f => f.Kind));
        var results = state.Events.Where(e => e.Type == "effect-result"
            && e.Cards.Any(c => c.InstanceId == trial.InstanceId));
        Assert.Equal(Enumerable.Range(1, 3).Select(i => i == defendSegment ? "negated" : "resolved"),
            results.Select(e => e.EffectResultStatus));
    }
}
