using TwelveLegions.Server;
using Xunit;
using Fixture = TwelveLegions.Platform.Tests.TutorialRoomLifecycleTests.Fixture;

namespace TwelveLegions.Platform.Tests;
public sealed class TutorialFormationTests
{
    [Theory]
    [InlineData("deploy", 3)]
    [InlineData("move", 1)]
    public async Task OnlyALegalFormationChangeSpendsTheActualCost(string lesson, int cost)
    {
        await using var f = await Fixture.Create();
        await f.Start(lesson);
        var engine = f.RuntimeGame();
        var player = engine.State.Players[0];
        var troop = lesson == "deploy" ? player.Hand.First(c => c.CardId == "ST01-05") : player.Field[1][1]!;
        var ready = player.Morale.Where(c => !c.Tapped).ToList();
        var before = engine.ComputeStateHash();
        var paid = ready.Take(cost).Select(c => c.InstanceId).ToList();
        var command = new L12Command(lesson == "deploy" ? "playCard" : "move", troop.InstanceId, 0, 1, CardInstanceIds: paid);
        var units = troop.CurrentTroops;
        TutorialRoomLifecycleTests.Message(await f.Act(command with { Slot = 9 }, "outside"), "actionRejected");
        if (lesson == "move")
            TutorialRoomLifecycleTests.Message(await f.Act(command with { Row = 1 }, "occupied"), "actionRejected");
        Assert.Equal(before, engine.ComputeStateHash());
        var result = TutorialRoomLifecycleTests.Message(await f.Act(command, "formation"), "gameState");
        Assert.Equal("completed", result.GetProperty("tutorial").GetProperty("status").GetString());
        Assert.Equal(troop.InstanceId, player.Field[0][1]!.InstanceId);
        Assert.Equal(units, player.Field[0][1]!.CurrentTroops);
        Assert.Equal(ready.Count - cost, player.Morale.Count(c => !c.Tapped));
        var targets = result.GetProperty("state").GetProperty("legalAttackTargets");
        bool canAttack = targets.TryGetProperty(troop.InstanceId, out var values) && values.GetArrayLength() != 0;
        Assert.Equal(lesson == "move", canAttack);
    }
}
