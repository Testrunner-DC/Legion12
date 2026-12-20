using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Fixture = TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests.Fixture;
using Response = TwelveLegions.Platform.Tests.TutorialResponseLessonTests;

namespace TwelveLegions.Platform.Tests;

// Prove that each proposed objective has a distinguishable command history.
// These checks do not assign a score or make ordinary tutorial rooms competitive.
[Collection("Platform environment")]
public sealed class SoloChallengeEvidenceTests
{
    [Theory]
    [InlineData("A1", "deploy", true)]
    [InlineData("A1", "deploy", false)]
    [InlineData("A2", "move", true)]
    [InlineData("A2", "move", false)]
    [InlineData("A3", "breach", true)]
    [InlineData("A3", "breach", false)]
    [InlineData("B1", "ambush", true)]
    [InlineData("B1", "ambush", false)]
    [InlineData("B2", "response", true)]
    [InlineData("B2", "response", false)]
    [InlineData("B3", "response", true)]
    [InlineData("B3", "response", false)]
    public async Task Evidence(string goal, string lesson, bool success)
    {
        await Verify(goal, lesson, success, false);
        await Verify(goal, lesson, success, true);
    }

    private static async Task Verify(string goal, string lesson, bool success, bool formal)
    {
        await using var f = await Fixture.Create();
        var start = formal ? await SoloChallengeTests.Start(f, goal) : await f.Start(lesson);
        var match = start.GetProperty("state").GetProperty("matchId").GetString()!;
        var own = f.RuntimeGame().State.Players[0];
        var initial = f.RuntimeGame().ComputeStateHash();
        var active = own.Morale.Where(c => !c.Tapped).Select(c => c.InstanceId).ToList();
        var accepted = true;
        switch (goal)
        {
            case "A1":
            {
                // The teaching hand may contain several copies. Follow the played instance.
                var unit = own.Hand.First(c => c.CardId == "ST01-05").InstanceId;
                var payment = active.Take(success ? 3 : 2).ToList();
                var reply = await f.Act(new("playCard", unit, 0, 0, CardInstanceIds: payment), goal);
                accepted = success;
                TutorialRoomLifecycleTests.Message(reply, success ? "gameState" : "actionRejected");
                if (success)
                {
                    var after = f.RuntimeGame().State.Players[0];
                    Assert.Equal(unit, after.Field[0][0]?.InstanceId);
                    Assert.Equal(3, payment.Count);
                    Assert.All(payment, id => Assert.Contains(after.Morale, c => c.InstanceId == id && c.Tapped));
                }
                break;
            }
            case "A2":
            {
                var unit = own.Field[1][1]!.InstanceId;
                var reply = await f.Act(new("move", unit, success ? 0 : 1, success ? 1 : 0,
                    CardInstanceIds: [active[0]]), goal);
                TutorialRoomLifecycleTests.Message(reply, "gameState");
                var after = f.RuntimeGame().State.Players[0];
                Assert.Equal(unit, after.Field[success ? 0 : 1][success ? 1 : 0]?.InstanceId);
                Assert.Equal(success, after.Field[0][1]?.InstanceId == unit);
                Assert.Contains(after.Morale, c => c.InstanceId == active[0] && c.Tapped);
                break;
            }
            case "A3":
            {
                var attacker = own.Field.SelectMany(row => row).OfType<L12CardInstance>().First(c => c.CardId == "ST01-05");
                var reply = await f.Act(new("attack", attacker.InstanceId,
                    Target: success ? new("master") : new("legion", "no-such-target")), goal);
                accepted = success;
                TutorialRoomLifecycleTests.Message(reply, success ? "gameState" : "actionRejected");
                Assert.Equal(success ? 1 : 2, f.RuntimeGame().State.Players[1].Hp);
                break;
            }
            case "B1":
            {
                var defender = own.Hand.Single(c => c.CardId == "ST01-08").InstanceId;
                var result = TutorialRoomLifecycleTests.Message(await f.Act(new("resolveDefense",
                    CardInstanceIds: success ? [] : [defender]), goal), "gameState");
                Assert.Equal(success ? 9 : 10, f.RuntimeGame().State.Players[0].Hp);
                Assert.Equal(success, result.GetProperty("tutorial").GetProperty("stepId").GetString() == "response-choose");
                break;
            }
            default:
                await VerifyResponse(f, start, goal, success);
                break;
        }
        var durable = (await f.Recorder.LoadJournalEngineAsync(match))!;
        Assert.Equal(f.RuntimeGame().ComputeStateHash(), durable.Engine.ComputeStateHash());
        if (!accepted) Assert.Equal(initial, durable.Engine.ComputeStateHash());
        Assert.Empty(await f.Recorder.ListMatchesForPlayerAsync("learner"));
        if (!formal)
        {
            Assert.False(start.GetProperty("tutorial").TryGetProperty("solo", out var solo)
                && solo.ValueKind == JsonValueKind.Object);
            return;
        }
        var receipt = SoloChallengeTests.View(await SoloChallengeTests.Start(f, goal));
        var status = success ? "achieved" : goal is "A2" or "B1" ? "missed" : "pending";
        Assert.Equal(status, receipt.GetProperty("status").GetString());
        if (status == "pending")
        {
            // A rejected or unfinished action can still be corrected. Ending now cannot award it.
            var end = TutorialRoomLifecycleTests.Message(await f.Act(new("surrender"), "stop"), "gameState");
            Assert.Equal("missed", SoloChallengeTests.View(end).GetProperty("status").GetString());
        }
        Assert.Equal(success ? 1 : 0, SoloChallengeTests.View(await SoloChallengeTests.Start(f, goal))
            .GetProperty("completed").GetInt32());
    }

    private static async Task VerifyResponse(Fixture f, JsonElement start, string goal, bool success)
    {
        static JsonElement Prompt(JsonElement msg) => msg.GetProperty("state").GetProperty("prompts")[0];
        await Response.ReachCover(f, start);
        var source = f.RuntimeGame().State.Players[0].Hand.Single(c => c.CardId == "ST01-10").InstanceId;
        await Response.Cover(f, source, true);
        var window = await Response.Window(f);
        var payment = await Response.Choice(f, window, "mode:use", "activate");
        var before = f.RuntimeGame().State.Players[0];
        var resource = Prompt(payment).GetProperty("validChoices").EnumerateArray().Select(v => v.GetString()!)
            .First(id => before.Morale.Any(c => c.InstanceId == id && !c.Tapped));
        var pick = await Response.Choice(f, payment, resource, "resource");
        Assert.Contains(f.RuntimeGame().State.Players[0].Morale, c => c.InstanceId == resource);
        if (goal == "B2" && !success)
        {
            Assert.DoesNotContain(f.RuntimeGame().State.Players[0].MoraleDeck, c => c.InstanceId == resource);
            return;
        }
        var unit = pick.GetProperty("tutorial").GetProperty("focus").GetProperty("legionInstanceId").GetString()!;
        var position = await Response.Choice(f, pick, unit, "pick");
        var activation = Prompt(pick).GetProperty("activationId").GetString();
        Assert.False(string.IsNullOrEmpty(activation));
        Assert.Equal(activation, Prompt(position).GetProperty("activationId").GetString());
        Assert.Equal(source, Prompt(position).GetProperty("sourceInstanceId").GetString());
        if (!success)
        {
            var hash = f.RuntimeGame().ComputeStateHash();
            var stale = new L12Command("resolvePrompt", PromptId: Prompt(pick).GetProperty("promptId").GetString(),
                CardInstanceIds: ["0:0"]);
            TutorialRoomLifecycleTests.Message(await f.Act(stale, "stale"), "actionRejected");
            Assert.Equal(hash, f.RuntimeGame().ComputeStateHash());
            Assert.Null(f.RuntimeGame().State.Players[0].Field[0][0]);
            return;
        }
        await Response.Choice(f, position, "0:0", "position");
        var after = f.RuntimeGame().State.Players[0];
        Assert.Equal(9, after.Hp);
        Assert.Single(after.MoraleDeck.Where(c => c.InstanceId == resource));
        Assert.DoesNotContain(after.Morale, c => c.InstanceId == resource);
        Assert.Equal(unit, after.Field[0][0]?.InstanceId);
        Assert.False(after.Field[0][0]!.Tapped);
    }
}
