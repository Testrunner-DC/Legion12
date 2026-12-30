using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class PrivateReturnReplayBoundaryTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task ReturnChoiceRemainsPrivateBetweenSelectingTheHandAndItsDestination(int actor)
    {
        const string secret = "ma10-private-return-in-hand";
        var game = new L12GameEngine(Catalog, "ma10-return-" + actor, "MA10", 68002,
            ["甲", "乙"], [0, 0], skipPreparation: true, stateFormatVersion: 2);
        game.State.ActivePlayer = actor;
        game.State.Phase = L12Phase.Main;
        game.State.ActiveDisaster = null;
        var player = game.State.Players[actor];
        var card = Catalog.Cards["S01-0003"];
        player.Hand.Add(new L12CardInstance
        {
            InstanceId = secret, CardId = card.Id, OwnerIndex = actor, Name = card.NameZh,
            CardType = card.CardType, Faction = card.Faction, Cost = card.Cost ?? 0,
            EffectText = card.Effect, ImageUrl = card.ImageUrl,
        });
        if (!player.Morale.Any(m => !m.Tapped))
        {
            var ready = player.MoraleDeck[0];
            player.MoraleDeck.RemoveAt(0);
            ready.Tapped = false;
            player.Morale.Add(ready);
        }

        void Apply(int controller, L12Command command)
        {
            var result = game.Handle(controller, command);
            Assert.True(result.Accepted, result.Error);
        }
        Apply(actor, new L12Command("activateAbility", $"master-{actor}", Ability: "drawCycle"));
        for (var n = 0; n < 20 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; n++)
        {
            var response = game.State.PendingPrompts[0];
            Apply(response.PlayerIndex, new L12Command("resolvePrompt", PromptId: response.PromptId, Choice: "pass"));
        }
        var prompt = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("yangjian-return-card", prompt.Data["action"]);
        Assert.Contains(secret, prompt.ValidChoices);
        var directory = Path.Combine(Path.GetTempPath(), "l12-tests", Guid.NewGuid().ToString("N"));
        await using var recorder = new MatchRecorder(Path.Combine(directory, "matches.db"));
        await recorder.InitializeAsync();
        await recorder.StartAsync(game, account0: "p0", account1: "p1");

        async Task Submit(int sequence, L12Command command)
        {
            var result = game.Handle(actor, command);
            Assert.True(result.Accepted, result.Error);
            await recorder.AppendAsync(game, sequence, actor, JsonSerializer.Serialize(command), result);
        }
        await Submit(1, new L12Command("resolvePrompt", PromptId: prompt.PromptId, Choice: secret));
        var place = Assert.Single(game.State.PendingPrompts);
        Assert.Equal("yangjian-return-place", place.Data["action"]);
        Assert.Contains(secret, JsonSerializer.Serialize(game.SnapshotFor(actor)));
        Assert.DoesNotContain(secret, JsonSerializer.Serialize(game.SnapshotFor(1 - actor)));
        foreach (var side in new[] { 0, 1 })
        {
            game.SpectatorPerspective = side;
            Assert.DoesNotContain(secret, JsonSerializer.Serialize(game.SnapshotForSpectator()));
        }
        await Submit(2, new L12Command("resolvePrompt", PromptId: place.PromptId, Choice: "bottom"));
        Assert.Equal(secret, player.Library[^1].InstanceId);
        game.ConcludeByAuthority(actor, "私有回库选择测试结束");
        Assert.True(await recorder.CompleteAsync(game));

        var match = game.State.MatchId;
        var authority = Assert.IsType<L12MatchDetail>(await recorder.GetMatchAsync(match));
        Assert.Contains(secret, authority.Commands[0].State.GetProperty("EffectStack").GetRawText());
        var ownerName = actor == 0 ? "甲" : "乙";
        var otherName = actor == 0 ? "乙" : "甲";
        var owner = Assert.IsType<L12MatchDetail>(await recorder.GetMatchForPlayerAsync(match, ownerName));
        Assert.Contains(secret, owner.Commands[0].Command.GetRawText());
        var opponent = Assert.IsType<L12MatchDetail>(await recorder.GetMatchForPlayerAsync(match, otherName));
        var page = Assert.IsType<L12PlayerReplayPage>(
            await recorder.GetPlayerReplayPageAsync(match, $"p{1 - actor}", otherName, null, 1));
        Assert.Null(await recorder.GetPlayerReplayPageAsync(match, "outsider", ownerName, null, 1));
        foreach (var frame in new[] { opponent.Commands[0], Assert.Single(page.Items) })
        {
            Assert.NotEmpty(frame.State.GetProperty("EffectStack").EnumerateArray());
            Assert.DoesNotContain(secret, frame.Command.GetRawText());
            Assert.DoesNotContain(secret, frame.State.GetRawText());
        }
        Assert.DoesNotContain(secret, opponent.Commands[1].State.GetRawText());
    }
}
