using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Fixture = TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests.Fixture;

namespace TwelveLegions.Platform.Tests;

public sealed class TutorialTrialTests
{
    private static async Task<JsonElement> Act(Fixture f, L12Command command, string id)
        => TutorialRoomLifecycleTests.Message(await f.Act(command, id), "gameState");
    private static string Step(JsonElement message)
        => message.GetProperty("tutorial").GetProperty("stepId").GetString()!;
    private static async Task Checkpoint(Fixture f)
    {
        var game = f.RuntimeGame();
        var loaded = await f.Recorder.LoadJournalEngineAsync(game.State.MatchId);
        Assert.NotNull(loaded);
        Assert.Equal(game.ComputeStateHash(), loaded!.Engine.ComputeStateHash());
    }

    [Theory]
    [InlineData("breach")]
    [InlineData("ambush")]
    [InlineData("last-stand")]
    public void TrialWireHasNoHealthOrCardOverride(string lessonId)
    {
        Assert.True(L12WebSocketServer.TryReadTutorialRequest(JsonSerializer.SerializeToElement(new
            { type = "createTutorial", lessonId, requestId = "trial" }), out var parsed, out _));
        Assert.Equal(lessonId, parsed);
        Assert.False(L12WebSocketServer.TryReadTutorialRequest(JsonSerializer.SerializeToElement(new
            { type = "createTutorial", lessonId, requestId = "trial", hp = 1 }), out _, out _));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BreachAcceptsEitherOrderWithoutAwardingFinale(bool reverse)
    {
        await using var f = await Fixture.Create();
        var msg = await f.Start("breach");
        Assert.Equal("finale-attack", Step(msg));
        await Checkpoint(f);
        var state = f.RuntimeGame().State;
        var attackers = state.Players[0].Field.SelectMany(row => row).OfType<L12CardInstance>()
            .Where(c => c.CardId == "ST01-05" && !c.Tapped).ToArray();
        Assert.Equal(2, attackers.Length);
        if (reverse) Array.Reverse(attackers);
        var first = new L12Command("attack", attackers[0].InstanceId, Target: new("master"));
        await Act(f, first, "one");
        await Act(f, first, "one");
        Assert.Equal(1, state.Players[1].Hp);
        TutorialRoomLifecycleTests.Message(await f.Act(first, "repeat"), "actionRejected");
        msg = await Act(f, new("attack", attackers[1].InstanceId, Target: new("master")), "two");
        Assert.Equal("completed", Step(msg));
        Assert.Equal("breach", msg.GetProperty("tutorial").GetProperty("lessonId").GetString());
        Assert.Equal(0, state.Winner);
        await Checkpoint(f);
    }

    [Theory]
    [InlineData("ambush", true, false)]
    [InlineData("ambush", false, false)]
    [InlineData("ambush", false, true)]
    [InlineData("last-stand", true, false)]
    [InlineData("last-stand", false, false)]
    public async Task NightDefenseAndConsequencesAreReal(string lesson, bool block, bool counter)
    {
        await using var f = await Fixture.Create();
        var msg = await f.Start(lesson);
        var state = f.RuntimeGame().State;
        var own = state.Players[0];
        var initial = lesson == "ambush" ? 10 : 1;
        Assert.Equal(initial, own.Hp);
        Assert.Equal("response-defend", Step(msg));
        Assert.NotNull(state.PendingDefense);
        var nie = Assert.Single(own.Hand);
        Assert.Equal("ST01-08", nie.CardId);
        Assert.Equal("ST01-10", own.Field[1][1]!.CardId);
        Assert.True(own.Field[1][1]!.Hidden);
        var morale = own.Morale.Count;
        await Checkpoint(f);
        TutorialRoomLifecycleTests.Message(await f.Act(new("endTurn"), "skip"), "actionRejected");
        msg = await Act(f, new("resolveDefense", CardInstanceIds: block ? [nie.InstanceId] : []), "defense");
        Assert.Equal(initial - (block ? 0 : 1), own.Hp);
        if (own.Hp == 0)
        {
            Assert.Equal(1, state.Winner);
            Assert.Equal("ambush-lost", Step(msg));
            Assert.Empty(state.PendingPrompts);
            await Checkpoint(f);
            return;
        }
        for (var i = 0; i < 12 && Step(msg) != "completed"; i++)
        {
            var prompt = Assert.Single(state.PendingPrompts.Where(p => p.PlayerIndex == 0));
            var choice = Step(msg) switch
            {
                "response-choose" => counter ? "mode:use" : "mode:none",
                "response-return" => prompt.ValidChoices.First(id => own.Morale.Any(card => card.InstanceId == id)),
                "response-summon" => nie.InstanceId,
                "response-position" => "0:0",
                "response-pass" => "pass",
                _ => throw new InvalidOperationException(Step(msg)),
            };
            Assert.Contains(choice, prompt.ValidChoices);
            msg = await Act(f, new("resolvePrompt", PromptId: prompt.PromptId, CardInstanceIds: [choice]), $"react-{i}");
        }
        Assert.Equal("completed", Step(msg));
        Assert.Equal(morale - (counter ? 1 : 0), own.Morale.Count);
        if (block) Assert.Contains(own.Graveyard, c => c.InstanceId == nie.InstanceId);
        else if (counter)
        {
            Assert.Equal(nie.InstanceId, own.Field[0][0]!.InstanceId);
            Assert.False(own.Field[0][0]!.Tapped);
        }
        else Assert.Contains(own.Hand, c => c.InstanceId == nie.InstanceId);
        Assert.Null(state.PendingDefense);
        Assert.Empty(state.PendingPrompts);
        await Checkpoint(f);
    }
}
