using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Fixture = TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests.Fixture;

namespace TwelveLegions.Platform.Tests;

public sealed class TutorialCommandLessonTests
{
    private static JsonElement Frame(IReadOnlyList<OutgoingMessage> messages)
        => TutorialRoomLifecycleTests.Message(messages, "gameState");
    private static string Step(JsonElement msg) => msg.GetProperty("tutorial").GetProperty("stepId").GetString()!;
    private static async Task<JsonElement> Act(Fixture f, L12Command action, string request)
        => Frame(await f.Act(action, request));
    private static async Task AssertDurable(Fixture f, string expected)
    {
        var game = f.RuntimeGame();
        var loaded = await f.Recorder.LoadJournalEngineAsync(game.State.MatchId);
        Assert.NotNull(loaded);
        Assert.Equal(game.ComputeStateHash(), loaded!.Engine.ComputeStateHash());
        Assert.Equal(expected, Step(Frame(await f.Manager.RecoveryStateAsync(f.Student))));
    }

    private static async Task<JsonElement> Start(Fixture f, bool first, bool exchange = false)
    {
        var frame = await f.Start("command");
        Assert.Equal("preparation-initiative", Step(frame));
        var state = f.RuntimeGame().State;
        Assert.Equal("all", state.DisasterMode);
        for (var i = 0; state.Phase != L12Phase.Mulligan && i < 10; i++)
        {
            Assert.Equal("active", frame.GetProperty("tutorial").GetProperty("status").GetString());
            var p = Assert.Single(state.PendingPrompts.Where(item => item.PlayerIndex == 0));
            frame = await Act(f, new("resolvePrompt", PromptId: p.PromptId, CardInstanceIds:
                p.Continuation == "setup-initiative" ? [first ? "first" : "second"] :
                p.ValidChoices.Take(p.MinChoose).ToList()), "setup-" + i);
        }
        Assert.Equal("preparation-mulligan", Step(frame));
        Assert.Equal(3, state.BannedDisasters.Count);
        await AssertDurable(f, "preparation-mulligan");
        var id = state.Players[0].Hand.First(c => c.CardId is not ("ST01-05" or "ST01-09")).InstanceId;
        frame = await Act(f, new("mulligan", CardInstanceIds: exchange ? [id] : []), "set-hand");
        frame = await f.PassOwnResponses(frame);
        if (exchange) Assert.DoesNotContain(state.Players[0].Hand, c => c.InstanceId == id);
        Assert.Equal("command-open", Step(frame));
        Assert.Equal(first ? 0 : 1, state.TurnSerial);
        Assert.Equal(0, state.ActivePlayer);
        return frame;
    }

    private static L12Command Deploy(Fixture f, string id, int row, int slot)
    {
        var owner = f.RuntimeGame().State.Players[0];
        var card = owner.Hand.First(c => c.CardId == id);
        return new("playCard", card.InstanceId, row, slot,
            CardInstanceIds: owner.Morale.Where(c => !c.Tapped).Take(card.CurrentCost).Select(c => c.InstanceId).ToList());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task SetupOpponentAndNextDecisionAreOneRecoverableGame(bool first, bool exchange)
    {
        await using var f = await Fixture.Create();
        var frame = await Start(f, first, exchange);
        var state = f.RuntimeGame().State;
        var matchId = state.MatchId;
        if (first)
        {
            Assert.Single(state.Players[0].Morale);
            TutorialRoomLifecycleTests.Message(await f.Act(Deploy(f, "ST01-05", 0, 0), "short"), "actionRejected");
        }
        else
        {
            Assert.Contains(state.Players[1].Field[0], c => c?.CardId == "ST04-09");
            frame = await Act(f, Deploy(f, "ST01-09", 1, 1), "early");
            var ability = Assert.Single(state.PendingPrompts.Where(p => p.PlayerIndex == 0));
            Assert.Equal("command-resolve", Step(frame));
            Assert.Contains("mode:none", ability.ValidChoices);
            frame = await f.PassOwnResponses(await Act(f, new("resolvePrompt", PromptId: ability.PromptId,
                CardInstanceIds: ["mode:none"]), "decline-draw"));
            Assert.Equal("command-open", Step(frame));
        }
        frame = await f.PassOwnResponses(await Act(f, new("endTurn"), "first-end"));
        Assert.Equal("command-decide", Step(frame));
        Assert.Equal(first ? 2 : 3, state.TurnSerial);
        Assert.Equal(0, state.ActivePlayer);
        Assert.Contains(state.Players[1].Field[0], c => c?.CardId == (first ? "ST04-09" : "ST04-08"));
        await AssertDurable(f, "command-decide");
        var decision = first ? Deploy(f, "ST01-05", 0, 0) :
            new L12Command("move", state.Players[0].Field[1][1]!.InstanceId, 0, 1,
                CardInstanceIds: [state.Players[0].Morale.First(c => !c.Tapped).InstanceId]);
        frame = await f.PassOwnResponses(await Act(f, decision, "judge"));
        Assert.Equal("completed", Step(frame));
        Assert.Equal(matchId, state.MatchId);
        Assert.Equal(L12Phase.Main, state.Phase);
        Assert.NotNull(state.Players[0].Field[0][first ? 0 : 1]);
        var hash = f.RuntimeGame().ComputeStateHash();
        await f.Act(decision, "judge");
        Assert.Equal(hash, f.RuntimeGame().ComputeStateHash());
        TutorialRoomLifecycleTests.Message(await f.Act(new("endTurn"), "after"), "actionRejected");
        await AssertDurable(f, "completed");
    }

    [Fact]
    public async Task SetupAlonePassingAndSurrenderDoNotGraduate()
    {
        await using var f = await Fixture.Create();
        await Start(f, true);
        for (var i = 0; i < 2; i++)
            Assert.Equal("command-decide", Step(await f.PassOwnResponses(await Act(f, new("endTurn"), "wait-" + i))));
        var result = await Act(f, new("surrender"), "stop");
        Assert.Equal("command-retry", Step(result));
        Assert.Equal("active", result.GetProperty("tutorial").GetProperty("status").GetString());
    }

    [Fact]
    public void WireAcceptsOnlyLessonIdentity()
    {
        Assert.True(L12WebSocketServer.TryReadTutorialRequest(JsonSerializer.SerializeToElement(
            new { type = "createTutorial", lessonId = "command", requestId = "fifth" }), out _, out _));
        Assert.False(L12WebSocketServer.TryReadTutorialRequest(JsonSerializer.SerializeToElement(
            new { type = "createTutorial", lessonId = "command", requestId = "fifth", turnSerial = 2 }), out _, out _));
    }
}
