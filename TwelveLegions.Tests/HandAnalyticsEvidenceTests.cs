using Microsoft.Data.Sqlite;
using System.Reflection;
using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class HandAnalyticsEvidenceTests
{
    [Theory]
    [InlineData("recover")]
    [InlineData("missing-signal")]
    [InlineData("missing-command")]
    [InlineData("partial")]
    [InlineData("bad-origin")]
    [InlineData("legacy")]
    [InlineData("search")]
    [InlineData("generated")]
    [InlineData("malformed")]
    [InlineData("return")]
    [InlineData("ring")]
    public async Task AcquisitionEvidenceSurvivesCompactionWithoutInventingNegatives(string scenario)
    {
        const string hammer = "S02-0301", ring = "S02-0305";
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        var basis = catalog.DeckAt(0);
        var path = Path.Combine(Path.GetTempPath(), $"hand-{Guid.NewGuid():N}.db");
        var id = "hand-" + scenario;
        var now = DateTimeOffset.Parse("2026-12-12T00:00:00Z");
        var thor = new L12PresetDeckDefinition
        {
            Name = "hand", MasterId = "S02-03M1",
            CardIds = [hammer, .. basis.CardIds, .. scenario == "ring" ? new[] { ring } : Array.Empty<string>()],
            MoraleIds = [.. basis.MoraleIds], SpecialIds = [.. basis.SpecialIds],
        };
        var decks = new[] { thor, thor };
        var game = new L12GameEngine(catalog, id, "HANDSIM", 93301, ["left", "right"], decks,
            skipPreparation: false, disasterMode: "none", stateFormatVersion: 2, utcNow: () => now);
        await using var recorder = new MatchRecorder(path, () => now);
        await recorder.InitializeAsync();
        await recorder.StartAsync(game, "ranked", "left", "right", decks);
        var sequence = 0;
        async Task Send(int seat, L12Command command)
        {
            var result = game.Handle(seat, command);
            Assert.True(result.Accepted, result.Error);
            await recorder.AppendAsync(game, ++sequence, seat, JsonSerializer.Serialize(command), result);
        }
        async Task Resolve(string choice)
        {
            var p = game.State.PendingPrompts.First();
            await Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId, Choice: choice));
        }
        void Change(string sql)
        {
            using var db = new SqliteConnection($"Data Source={path};Pooling=False");
            db.Open();
            using var command = db.CreateCommand();
            command.CommandText = sql;
            Assert.True(command.ExecuteNonQuery() > 0);
        }

        if (scenario == "legacy") Change("UPDATE matches SET analytics_version=2");
        await Resolve("first");
        for (var j = 0; j < 4 && game.State.Phase != L12Phase.Mulligan; j++) await Resolve("yes");
        var opening = game.State.Players[0].Hand;
        Assert.Equal(scenario == "ring" ? 4 : 6, opening.Count);
        var returned = Assert.Single(opening, c => c.CardId == hammer);
        await Send(0, new("mulligan", CardInstanceIds: [returned.InstanceId]));
        var redrawn = opening.Last().CardId;
        if (scenario == "recover")
        {
            var restored = Assert.IsType<L12JournalRecoveryState>(await recorder.LoadJournalEngineAsync(id));
            Assert.Equal(sequence, restored.CommandSequence);
            Assert.Equal(game.ComputeStateHash(), restored.Engine.ComputeStateHash());
            game = restored.Engine;
        }
        await Send(1, new("mulligan", CardInstanceIds: []));
        var active = game.State.ActivePlayer;
        var player = game.State.Players[active];
        var unseen = player.Library.First(c => c.CardId != hammer && !player.Hand.Any(h => h.CardId == c.CardId));
        string? searched = null;
        object? Call(string name, params object?[] args)
            => typeof(L12GameEngine).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(game, args);
        if (scenario == "generated")
        {
            var copy = (L12CardInstance)Call("CreateCard", unseen.CardId, "generated-test-copy")!;
            Call("AddTrackedHandCard", player, copy, "field");
        }
        if (scenario == "return")
        {
            player.Library.Remove(unseen);
            player.Field[0][0] = unseen;
            Assert.True((bool)Call("MoveFieldCardToZone", player, unseen, "hand", "return", false)!);
            Assert.Contains(unseen, player.Hand);
        }
        if (scenario == "search")
        {
            // Set up only the field and cost, then submit the real ability and response commands.
            var liuBei = (L12CardInstance)Call("CreateCard", "S01-0105", "fixture-liubei")!;
            player.Field[0][0] = liuBei;
            player.Morale.Add(new L12MoraleCard { CardId = "S01-01C1", InstanceId = "cost" });
            var target = player.Library.First(c => c.CardId is "S01-0106" or "S01-0107");
            await Send(active, new("activateAbility", liuBei.InstanceId, Ability: "searchBrothers"));
            for (var j = 0; j < 10 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; j++)
                await Resolve("pass");
            await Resolve(target.InstanceId);
            Assert.Contains(target, player.Hand);
            searched = target.CardId;
            for (var j = 0; j < 10 && game.State.PendingPrompts.FirstOrDefault()?.Kind == "response"; j++)
                await Resolve("pass");
        }
        await Send(active, new("endTurn"));
        game.ConcludeByAuthority(0, "done");
        await recorder.AppendAuthorityAsync(game, ++sequence, "done");
        switch (scenario)
        {
            case "missing-signal": Change("DELETE FROM match_card_facts WHERE fact_key='signal:1'"); break;
            case "missing-command": Change("DELETE FROM match_events WHERE sequence=1"); break;
            case "partial": Change("UPDATE match_card_facts SET coverage='partial' WHERE kind='draw'"); break;
            case "bad-origin": Change("UPDATE match_state_checkpoints SET state_blob=zeroblob(5) WHERE sequence=0"); break;
        }
        Assert.True(await recorder.CompleteAsync(game));
        if (scenario == "malformed") Change("UPDATE match_card_fact_compactions SET hand_summary_json='{broken'");
        var query = new L12CardAnalyticsQuery(MinimumSampleSize: 1, Limit: 100, Sort: "iwd");
        var page = await recorder.ListCardAnalyticsAsync(query);
        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, item =>
        {
            Assert.Equal(2, item.SampleSize);
            Assert.Equal(2, item.GihSamples + item.GnsSamples + item.UnknownHandSamples + item.NotStartedSamples);
            Assert.Null(item.InHandWinRateDelta);
        });
        var valid = scenario is "recover" or "search" or "generated" or "ring" or "return";
        if (valid)
        {
            Assert.Contains(page.Items, i => i.GnsSamples > 0);
            var detail = (await recorder.GetCardAnalyticsAsync(hammer, query, false))!;
            Assert.Equal(2, detail.Summary.GihSamples);
            Assert.Equal(2, detail.HandSources!.OpeningDirect);
            Assert.Equal(1, detail.HandSources.Exchanged);
            Assert.Equal(1, (await recorder.GetCardAnalyticsAsync(redrawn, query, false))!.HandSources!.Redrawn);
            if (searched is not null)
                Assert.Equal(1, (await recorder.GetCardAnalyticsAsync(searched, query, false))!.HandSources!.Searched);
            if (scenario == "return")
                Assert.Equal(1, (await recorder.GetCardAnalyticsAsync(unseen.CardId, query, false))!.HandSources!.Returned);
            if (scenario == "generated")
            {
                var generated = (await recorder.GetCardAnalyticsAsync(unseen.CardId, query, false))!;
                Assert.Equal(1, generated.HandSources!.Generated);
                Assert.True(generated.Summary.GnsSamples > 0);
            }
        }
        else Assert.All(page.Items, item => Assert.Equal(0, item.GnsSamples));
        if (scenario is "bad-origin" or "malformed")
            Assert.All(page.Items, item => Assert.Equal(2, item.UnknownHandSamples));

        Assert.Equal(1, await recorder.PruneCompactedCardFactDetailsAsync(now.AddDays(8), 5));
        await using var fresh = new MatchRecorder(path, () => now);
        await fresh.InitializeAsync();
        var pruned = await fresh.ListCardAnalyticsAsync(query);
        if (scenario == "legacy") Assert.All(pruned.Items, i => Assert.Equal(0, i.GnsSamples));
        else
        {
            static object Counts(L12CardAnalyticsItem i) => (i.CardId, i.GihSamples, i.GnsSamples, i.UnknownHandSamples, i.NotStartedSamples);
            Assert.Equal(page.Items.Select(Counts), pruned.Items.Select(Counts));
            Assert.Equal((await recorder.GetCardAnalyticsAsync(hammer, query, false))!.HandSources,
                (await fresh.GetCardAnalyticsAsync(hammer, query, false))!.HandSources);
        }
    }

    [Fact]
    public async Task DifferenceRequiresThirtySamplesPerGroupAndSortsBeforeUnavailableCards()
    {
        const string hammer = "S02-0301";
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));
        var basis = catalog.DeckAt(0);
        var thor = new L12PresetDeckDefinition
        {
            Name = "compare", MasterId = "S02-03M1", CardIds = [hammer, .. basis.CardIds],
            MoraleIds = [.. basis.MoraleIds], SpecialIds = [.. basis.SpecialIds],
        };
        var decks = new[] { thor, thor };
        var path = Path.Combine(Path.GetTempPath(), $"hand-sort-{Guid.NewGuid():N}.db");
        await using var recorder = new MatchRecorder(path);
        await recorder.InitializeAsync();
        var query = new L12CardAnalyticsQuery(MinimumSampleSize: 1, Limit: 100, Sort: "iwd", Direction: "desc");
        // Same seed throughout so one seat always chooses the hammer, the other never draws it.
        for (var n = 1; n <= 30; n++)
        {
            var game = new L12GameEngine(catalog, $"compare-{n}", "CAPTURE", 93301, ["A", "B"], decks,
                skipPreparation: false, disasterMode: "none", stateFormatVersion: 2);
            await recorder.StartAsync(game, "ranked", "a", "b", decks);
            var sequence = 0;
            async Task Send(int seat, L12Command command)
            {
                var result = game.Handle(seat, command);
                Assert.True(result.Accepted, result.Error);
                await recorder.AppendAsync(game, ++sequence, seat, JsonSerializer.Serialize(command), result);
            }
            for (var i = 0; i < 3; i++)
            {
                var p = game.State.PendingPrompts.First();
                await Send(p.PlayerIndex, new("resolvePrompt", PromptId: p.PromptId,
                    Choice: i == 0 ? "first" : p.PlayerIndex == 0 ? "yes" : "no"));
            }
            for (var seat = 0; seat < 2; seat++) await Send(seat, new("mulligan", CardInstanceIds: []));
            Assert.DoesNotContain(game.State.Players[1].Hand, c => c.CardId == hammer);
            game.ConcludeByAuthority(0, "done");
            await recorder.AppendAuthorityAsync(game, ++sequence, "done");
            await recorder.CompleteAsync(game);
            if (n == 29)
            {
                var small = (await recorder.GetCardAnalyticsAsync(hammer, query, false))!.Summary;
                Assert.Equal(29, small.GnsSamples);
                Assert.Null(small.InHandWinRateDelta);
                Assert.Null(small.InHandWinRateDeltaConfidence);
            }
        }
        var page = await recorder.ListCardAnalyticsAsync(query);
        var result = Assert.Single(page.Items, item => item.CardId == hammer);
        Assert.Equal(30, result.GihSamples);
        Assert.Equal(30, result.GnsSamples);
        Assert.Equal(1d, result.InHandWinRateDelta);
        Assert.NotNull(result.InHandWinRateDeltaConfidence);
        // Several cards share the same opening in this fixed-seed mirror and can tie for first.
        var deltas = page.Items.Select(item => item.InHandWinRateDelta).ToArray();
        Assert.Contains(null, deltas);
        Assert.Equal(1d, deltas[0]);
        Assert.Equal(deltas.OrderByDescending(value => value), deltas);
        var ascending = await recorder.ListCardAnalyticsAsync(query with { Direction = "asc" });
        Assert.Equal(-1d, ascending.Items.First().InHandWinRateDelta);
        Assert.Null(ascending.Items.Last().InHandWinRateDelta);
    }
}
