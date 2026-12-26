using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed partial class AllCardInteractionTraversalTests
{
    public static IEnumerable<object[]> Round19RandomCases()
    {
        foreach (var item in LongChainAllCardHarness.Inventory())
        {
            var effect = Catalog.Cards[item.CardId].Effect ?? "";
            if (effect.Contains("重洗") || effect.Contains("洗牌") || effect.Contains("随机"))
                foreach (var seed in new[] { 122619, 20261226 })
                    yield return [item.CardId, seed];
        }
    }

    [Theory]
    [MemberData(nameof(Round19RandomCases))]
    public async Task Round19RandomCardJournalForks(string id, int seed)
    {
        var item = LongChainAllCardHarness.Inventory().Single(c => c.CardId == id);
        var evidence = await LongChainAllCardHarness.RunAsync(item with { Seed = seed }, journal:true, crossTurns:true);
        Assert.Contains(evidence.Cutpoints, c => c.StartsWith("journal-sequence-", StringComparison.Ordinal));
        Assert.True(evidence.AcceptedSteps > 0);
    }

    [Theory]
    [InlineData(0, 7)]
    [InlineData(1, 7)]
    [InlineData(0, 981)]
    [InlineData(1, 981)]
    [InlineData(0, 122619)]
    [InlineData(1, 122619)]
    [InlineData(0, 20261226)]
    [InlineData(1, 20261226)]
    [InlineData(0, 97)]
    [InlineData(1, 97)]
    [InlineData(0, 1024)]
    [InlineData(1, 1024)]
    public async Task Round19HunterShuffleIntoTwelveTurnsOfSecretAttachments(int actor, int seed)
    {
        var fixture = new OwnedMatchFixture();
        await VerifyRound19HunterJournalAsync(actor, seed, fixture.Database);
        // Leave failed scenarios intact. The recorder is already disposed on success.
        await fixture.CompleteAsync();
    }

    private async Task VerifyRound19HunterJournalAsync(int actor, int seed, string database)
    {
        var game = Round16Game(actor, seed:seed);
        foreach (var p in game.State.Players)
        {
            p.Library.Clear();
            for (int i = 0; i < 32; i++)
                p.Library.Add(OriginCard(game, "S01-0103", $"library-{p.PlayerIndex}-{i:D2}", p.PlayerIndex));
        }
        var owner = game.State.Players[actor];
        owner.Hand.Add(OriginCard(game, "EX02-0001", "hunter", actor));
        foreach (var key in new[] { "reward", "other-relic" })
            owner.Library.Add(OriginCard(game, "S02-0404", key, actor));
        await using var recorder = new MatchRecorder(database);
        await recorder.InitializeAsync();
        recorder.AttachCatalog(Catalog);
        await recorder.StartAsync(game, "round19");
        long sequence = 0;

        async Task VerifyJournal()
        {
            var restored = await recorder.LoadJournalEngineAsync(game.State.MatchId);
            Assert.NotNull(restored);
            Assert.Equal(sequence, restored.CommandSequence);
            Assert.Equal(sequence, restored.ProcessedRequests.Count);
            var other = restored.Engine;
            Assert.Equal(game.SerializeFullState(), other.SerializeFullState());
            Assert.Equal(game.ComputeStateHash(), other.ComputeStateHash());
            Assert.Equal(game.RandomState, other.RandomState);
            Assert.Equal(game.RandomDrawCount, other.RandomDrawCount);
            Assert.Equal(game.CardFactSignalSequence, other.CardFactSignalSequence);
            foreach (var seat in new[] { actor, 1 - actor })
                Assert.Equal(JsonSerializer.Serialize(game.SnapshotFor(seat)), JsonSerializer.Serialize(other.SnapshotFor(seat)));
            Assert.Equal(JsonSerializer.Serialize(game.SnapshotForSpectator()), JsonSerializer.Serialize(other.SnapshotForSpectator()));
            Assert.Equal(JsonSerializer.Serialize(game.SnapshotForReferee()), JsonSerializer.Serialize(other.SnapshotForReferee()));
        }

        async Task Step(int seat, L12Command command, bool valid = true)
        {
            var before = valid ? null : game.SerializeFullState();
            var result = game.Handle(seat, command);
            Assert.True(result.Accepted == valid, $"{sequence}: {command.Type} {result.Error}");
            if (!valid) Assert.Equal(before, game.SerializeFullState());
            await recorder.AppendAsync(game, ++sequence, seat, JsonSerializer.Serialize(command), result, $"r19-{sequence:D3}");
        }

        var token = "";
        async Task Resolve(int seat, L12Command command)
        {
            await Step(seat, command);
            for (int i = 0; game.State.PendingPrompts.FirstOrDefault() is { } p; i++)
            {
                Assert.True(i < 24);
                var action = p.Data.GetValueOrDefault("action");
                if (action is "treasure-hunter" or "nezha-attach")
                {
                    await VerifyJournal();
                    Assert.Equal(actor, p.PlayerIndex);
                    foreach (var view in new[] { game.SnapshotFor(1 - actor), game.SnapshotForSpectator() })
                        Assert.DoesNotContain(action == "treasure-hunter" ? "other-relic" : "nezha-attach", JsonSerializer.Serialize(view));
                }
                List<string> picks = action switch
                {
                    "treasure-hunter" => ["reward"],
                    "nezha-attach" => [token],
                    _ when p.ValidChoices.Contains("mode:use") => ["mode:use"],
                    _ => SelectChoices(game, p, "decline")
                };
                var reply = BuildPromptCommand(p, picks);
                await Step(1 - p.PlayerIndex, reply, false);
                await Step(p.PlayerIndex, reply);
                await Step(p.PlayerIndex, reply, false);
            }
            Assert.Empty(game.State.EffectStack);
            await VerifyJournal();
        }

        var start = game.State.EventSequence;
        await Resolve(actor, new("playCard", "hunter", Row:0, Slot:0));
        Assert.Single(owner.Hand, c => c.InstanceId == "reward");
        Assert.Single(game.State.Events, e => e.Sequence > start && e.Type == "shuffle");
        foreach (var view in new[] { game.SnapshotFor(actor), game.SnapshotFor(1 - actor), game.SnapshotForSpectator() })
        {
            var hit = Assert.Single(view.RecentEvents, e => e.EffectSceneId?.EndsWith(":search-hit") == true);
            Assert.Equal("reward", Assert.Single(hit.Cards).InstanceId);
            Assert.DoesNotContain("other-relic", JsonSerializer.Serialize(view));
        }
        var turn = game.State.TurnSerial;
        for (int cycle = 0; cycle < 6; cycle++)
        {
            token = $"S03-01S{1 + (cycle + seed) % 3}";
            await Resolve(actor, new("endTurn"));
            Assert.Equal(token, owner.SpecialZones.NezhaToken!.CardId);
            Assert.True(owner.SpecialZones.NezhaToken.Hidden);
            foreach (var view in new[] { game.SnapshotFor(1 - actor), game.SnapshotForSpectator() })
            {
                var back = JsonSerializer.SerializeToElement(view.Players[actor]).GetProperty("specialZones").GetProperty("nezha");
                Assert.True(back.GetProperty("attached").GetBoolean());
                Assert.False(back.GetProperty("revealed").GetBoolean());
                Assert.Equal(JsonValueKind.Null, back.GetProperty("cardId").ValueKind);
            }
            await Resolve(1 - actor, new("endTurn"));
            Assert.Equal(turn + 2 * (cycle + 1), game.State.TurnSerial);
            if (cycle % 2 == 0) continue;
            var reveal = new L12Command("activateAbility", $"master-{actor}", Ability:"nezhaReveal");
            await Resolve(actor, reveal);
            Assert.False(owner.SpecialZones.NezhaToken!.Hidden);
            Assert.Contains(token, JsonSerializer.Serialize(game.SnapshotFor(1 - actor)));
            await Step(actor, reveal, false);
            await VerifyJournal();
        }
    }
}
