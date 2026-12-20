using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Fixture = TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests.Fixture;
using Response = TwelveLegions.Platform.Tests.TutorialResponseLessonTests;
using static TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class SoloChallengeTests
{
    internal static JsonElement View(JsonElement frame) => frame.GetProperty("tutorial").GetProperty("solo");
    internal static async Task<JsonElement> Start(Fixture f, string goal, string request = "solo")
        => Message(await f.Manager.CreateTutorialAsync(f.Student, L12RoomManager.SoloLesson(goal + ".v1")!,
            request, goal + ".v1"), "gameState");

    [Theory]
    [InlineData("trigger-1", "trigger-1", "cover", true)]
    [InlineData("trigger-1", "trigger-2", "cover", false)]
    [InlineData("trigger-1", "trigger-1", "other", false)]
    [InlineData(null, null, "cover", false)]
    public void PromptChainNeedsBothTheSameActivationAndSource(string? first, string? current, string source, bool expected)
        => Assert.Equal(expected, L12RoomManager.SameSoloActivation(first, current, "cover", source));

    [Fact]
    public async Task AnEffectCannotBeUsedForAnOrdinaryMoveObjective()
    {
        await using var f = await Fixture.Create();
        Message(await f.Manager.CreateTutorialAsync(f.Student, "response", "wrong", "A2.v1"), "tutorialRejected");
        await Start(f, "A2");
        Message(await f.Act(new("resolvePrompt", PromptId: "effect", CardInstanceIds: ["0:1"]), "effect"), "actionRejected");
        Assert.Equal("pending", View(await Start(f, "A2")).GetProperty("status").GetString());
        var end = View(Message(await f.Act(new("surrender"), "stop"), "gameState"));
        Assert.Equal("surrender", end.GetProperty("step").GetString());
        Assert.Equal(0, end.GetProperty("completed").GetInt32());
    }

    [Fact]
    public async Task StrictRequestDoesNotAcceptSubstitutedRecipesOrScores()
    {
        const string baseJson = "{\"type\":\"createTutorial\",\"lessonId\":\"move\",\"requestId\":\"q\",\"soloId\":\"A2.v1\"";
        static bool Read(string json) => L12WebSocketServer.TryReadSoloRequest(
            JsonDocument.Parse(json).RootElement, out _, out _, out _);
        Assert.True(Read(baseJson + "}"));
        foreach (var key in new[] { "soloId", "deck", "status", "completed", "player", "version" })
            Assert.False(Read(baseJson + ",\"" + key + "\":\"A2.v1\"}"));
        Assert.False(Read(baseJson.Replace("move", "deploy") + "}"));
        Assert.False(Read(baseJson.Replace("A2.v1", "A2.v2") + "}"));
        await using var f = await Fixture.Create();
        Message(await f.Manager.CreateTutorialAsync(f.Student, "move", "q", "B1.v1"), "tutorialRejected");
        await Start(f, "B2");
        Message(await f.Manager.CreateTutorialAsync(f.Student, "response", "solo", "B3.v1"), "tutorialRequestExpired");
        Message(await f.Manager.CreateTutorialAsync(f.Student, "response", "solo"), "tutorialRequestExpired");
    }

    private static L12Command Move(Fixture f, int row = 0)
    {
        var own = f.RuntimeGame().State.Players[0];
        return new("move", own.Field[1][1]!.InstanceId, row, 1,
            CardInstanceIds: [own.Morale.First(x => !x.Tapped).InstanceId]);
    }

    [Fact]
    public async Task OccupiedRejectedRetryRecoveryDuplicateJournalAndSeasonCannotMultiplyProgress()
    {
        await using var f = await Fixture.Create();
        await Start(f, "A2");
        Message(await f.Act(Move(f, 1), "occupied"), "actionRejected");
        var move = Move(f);
        var result = View(Message(await f.Act(move, "move"), "gameState"));
        Assert.Equal("achieved", result.GetProperty("status").GetString());
        Assert.Equal(1, result.GetProperty("completed").GetInt32());
        var match = f.RuntimeGame().State.MatchId;
        var journal = (await f.Recorder.LoadJournalEngineAsync(match))!;
        await f.Act(move, "move");
        Assert.Equal(journal.CommandSequence, (await f.Recorder.LoadJournalEngineAsync(match))!.CommandSequence);
        Assert.Equal(1, await f.Recorder.RecordSoloResultAsync(match, f.AccountId, "A2", 1, true, "move", journal.CommandSequence));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            f.Recorder.RecordSoloResultAsync(match, "other", "A2", 1, true, "move", journal.CommandSequence));
        f.Manager.Disconnect(f.Student);
        var replacement = Guid.NewGuid();
        Assert.True((await f.Manager.ConnectAsync(replacement, f.AccountId, "learner")).Recovered);
        var resumed = View(Message(await f.Manager.RecoveryStateAsync(replacement), "gameState"));
        Assert.Equal(result.GetRawText(), resumed.GetRawText());
        f.Manager.LeaveRoom(replacement);
        f.Now = f.Now.AddYears(1);
        f.Manager.Disconnect(replacement);
        await f.Manager.ConnectAsync(f.Student, f.AccountId, "learner");
        await f.Start("move");
        await f.Act(Move(f), "practice");
        f.Manager.LeaveRoom(f.Student);
        await Start(f, "A2", "second");
        var again = View(Message(await f.Act(Move(f), "move2"), "gameState"));
        Assert.Equal(1, again.GetProperty("completed").GetInt32());
    }

    [Fact]
    public async Task UncommittedResultDoesNotAnnounceAnAwardOrRollBackMove()
    {
        await using var f = await Fixture.Create();
        await Start(f, "A2");
        f.Recorder.StorageFailureInjector = stage =>
        {
            if (stage == "before-solo-commit") throw new IOException("test");
        };
        var result = View(Message(await f.Act(Move(f), "move"), "gameState"));
        Assert.Equal("unsaved", result.GetProperty("status").GetString());
        Assert.NotNull(f.RuntimeGame().State.Players[0].Field[0][1]);
        f.Recorder.StorageFailureInjector = null;
        f.Manager.LeaveRoom(f.Student);
        await Start(f, "A2", "second");
        var failed = View(Message(await f.Act(new("surrender"), "end"), "gameState"));
        Assert.Equal(0, failed.GetProperty("completed").GetInt32());
    }

    [Theory]
    [InlineData("B2")]
    [InlineData("B3")]
    public async Task CoverAndDeclineNeverCountAsActivation(string goal)
    {
        await using var f = await Fixture.Create();
        var start = await Start(f, goal);
        await Response.ReachCover(f, start);
        var counter = f.RuntimeGame().State.Players[0].Hand.Single(c => c.CardId == "ST01-10");
        await Response.Cover(f, counter.InstanceId, true);
        Assert.Equal("pending", View(await Start(f, goal)).GetProperty("status").GetString());
        var window = await Response.Window(f);
        var result = View(await Response.Choice(f, window, "mode:none", "decline"));
        Assert.Equal("missed", result.GetProperty("status").GetString());
        Assert.Equal("response-choose", result.GetProperty("step").GetString());
    }
}
