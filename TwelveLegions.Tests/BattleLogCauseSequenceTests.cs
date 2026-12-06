using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>玩家战报分组：意图事件指向自身序号，结算事件继承最近一次意图的序号。</summary>
public sealed class BattleLogCauseSequenceTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static readonly string[] IntentTypes =
    [
        "play", "attack", "defense", "support", "response", "counter-set", "activation-declare",
        "prompt-resolved", "initiative-choice", "mulligan", "disaster-selected", "disaster-banned",
        "game-over",
    ];

    private static L12GameEngine Create()
        => new(Catalog, "log-group-match", "LOG001", 1206, ["甲", "乙"], [0, 1], skipPreparation: true);

    private static L12CardInstance ReadyCard(L12GameEngine game, int playerIndex)
    {
        var player = game.State.Players[playerIndex];
        var card = player.Hand.OrderBy(candidate => candidate.Cost).First();
        while (player.MoraleDeck.Count > 0)
        {
            var morale = player.MoraleDeck[0];
            player.MoraleDeck.RemoveAt(0);
            morale.Tapped = false;
            player.Morale.Add(morale);
        }
        game.State.ActivePlayer = playerIndex;
        game.State.Phase = L12Phase.Main;
        return card;
    }

    [Fact]
    public void 战报分组_意图事件指向自身且结算事件继承意图序号()
    {
        var game = Create();
        var card = ReadyCard(game, 0);
        var result = game.Handle(0, new L12Command("playCard", card.InstanceId, Row: 0, Slot: 0));
        Assert.True(result.Accepted, result.Error);

        var events = game.State.Events;
        Assert.NotEmpty(events);

        foreach (var entry in events)
        {
            var isIntent = IntentTypes.Contains(entry.Type);
            if (isIntent)
            {
                Assert.Equal(entry.Sequence, entry.CauseSequence);
                continue;
            }
            if (entry.CauseSequence is not { } cause) continue;
            var head = events.FirstOrDefault(candidate => candidate.Sequence == cause);
            Assert.NotNull(head);
            Assert.Contains(head!.Type, IntentTypes);
            Assert.True(cause < entry.Sequence, "结算事件必须指向更早的意图事件");
        }

        var play = events.Last(entry => entry.Type == "play");
        Assert.Equal(play.Sequence, play.CauseSequence);

        var settled = events
            .Where(entry => entry.Sequence > play.Sequence && !IntentTypes.Contains(entry.Type))
            .ToArray();
        Assert.NotEmpty(settled);
        Assert.All(settled, entry => Assert.Equal(play.Sequence, entry.CauseSequence));
    }

    [Fact]
    public void 战报分组_无前序意图时结算事件留空()
    {
        var game = Create();
        var firstSettled = game.State.Events.FirstOrDefault(entry => !IntentTypes.Contains(entry.Type));
        if (firstSettled is null) return;
        var index = game.State.Events.IndexOf(firstSettled);
        var hasEarlierIntent = game.State.Events.Take(index).Any(entry => IntentTypes.Contains(entry.Type));
        if (hasEarlierIntent) return;
        Assert.Null(firstSettled.CauseSequence);
    }
}
