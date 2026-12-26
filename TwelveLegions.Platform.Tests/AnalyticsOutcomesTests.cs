using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AnalyticsOutcomesTests
{
    [Fact]
    public async Task RankedSurrenderBecomesVisibleOnlyAfterCommittedAcknowledgement()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        var game = f.Game;
        var deck = f.Catalog.DeckAt(0);
        var start = f.Now;
        L12RankedRuntimeCheckpoint Runtime(int n) => new(2, game.State.MatchId, game.State.RoomCode,
            n == 0 ? "active" : "completed", n + 1, n, game.State.Revision, game.ComputeStateHash(), start, 0,
            [600000,600000], [60000,60000], [false,false], f.Now, n == 0 ? null : "surrender",
            false, [true,true], [null,null], ["synthetic-a","synthetic-b"], [1,1], f.Now);
        await f.Recorder.StartRankedAsync(game, "aa", "bb", [deck,deck], Runtime(0));
        f.Now = f.Now.AddSeconds(15);
        var command = new L12Command("surrender");
        var result = game.Handle(0, command);
        Assert.True(result.Accepted, result.Error);
        var envelope = new L12RankedSettlementEnvelope(2, game.State.MatchId, "aa","bb",
            deck.MasterId, deck.MasterId, 1, start, f.Now, 0, "surrender", "private-a", "private-b",
            SeasonId: game.State.OperationsPolicy.Season.Id);
        await f.Recorder.AppendRankedAsync(game, 1, 0, JsonSerializer.Serialize(command), result, Runtime(1), envelope);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1);
        var before = (await f.Recorder.ListCardAnalyticsAsync(q)).Summary.Outcomes!;
        Assert.Equal(1, before.Reasons["unknown"]);
        var pending = Assert.Single(await f.Recorder.ListPendingRankedSettlementsAsync());
        await f.Recorder.MarkRankedSettlementAppliedAsync(pending.MatchId, pending.PayloadHash);
        var applied = (await f.Recorder.ListCardAnalyticsAsync(q)).Summary.Outcomes!;
        Assert.Equal(1, applied.Reasons["surrender"]);
        Assert.Equal(1, applied.Interrupted);
        Assert.Equal(2, applied.AfterSamples);
        var after = await f.Recorder.ListCardAnalyticsAsync(q with { ExcludeOutcomes = "surrender,interrupted" });
        Assert.Equal(0, after.Summary.Outcomes!.Selected);
        Assert.Empty(after.Items);
    }

    [Fact]
    public async Task MutuallyExclusiveGamesOverlappingTagsAndMirrorSeatsReconcileAcrossConsumers()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await Seed(f);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, ExcludedMatchIds: ["held"],
            ExcludedAccountIds: ["disabled"], EffectVersion: "v1", SeasonId: "s");
        var page = await f.Recorder.ListCardAnalyticsAsync(q);
        var all = page.Summary.Outcomes!;
        Assert.Equal(23, all.Visible);
        Assert.Equal(1, all.Draws);
        Assert.Equal(4, all.Invalid);
        Assert.Equal(1, all.Unfinished);
        Assert.Equal(2, all.Insufficient);
        Assert.Equal(15, all.Eligible);
        Assert.Equal(15, all.Selected);
        Assert.Equal(9, all.Reasons["unknown"]);
        Assert.Equal(1, all.Interrupted);
        Assert.Equal(all.Eligible, all.Reasons.Values.Sum());
        Assert.Equal(30, page.Summary.SampleSize);
        var filtered = q with { ExcludeOutcomes = "operation-timeout,interrupted,total-timeout,disconnect-timeout,unknown" };
        var detail = (await f.Recorder.GetCardAnalyticsAsync("A", filtered))!;
        Assert.Equal(3, detail.Outcomes!.Selected);
        Assert.Equal(0, detail.Outcomes.SelectedInterrupted);
        Assert.Equal(30, detail.Outcomes.BeforeSamples);
        Assert.Equal(6, detail.Outcomes.AfterSamples);
        Assert.Equal(3, detail.Outcomes.AfterWins);
        Assert.Equal(6, detail.Summary.SampleSize);
        Assert.Equal(new[] {"normal","other","surrender"}, detail.RecentMatches.Select(m => m.MatchId).Order());
        Assert.DoesNotContain("private", JsonSerializer.Serialize(detail));
        Assert.Empty((await f.Recorder.GetCardAnalyticsAsync("A", filtered, false))!.RecentMatches);
        var report = await f.Recorder.ReadMasterAnalyticsAsync(filtered with { MasterId = "M" });
        Assert.Equal(3, report.Outcomes!.Selected);
        Assert.Equal(6, Assert.Single(report.Items).ParticipantSamples);
        Assert.Equal(3, report.Cards!.Summary.EligibleMatches);
        Assert.Equal(3, report.Disasters!.Coverage.DistinctMatches);
        var seats = await f.Recorder.ListCardAnalyticsAsync(filtered with
            { MasterId = "M", OpponentMasterId = "M", Initiative = "first" });
        Assert.Equal(3, seats.Summary.SampleSize);
        Assert.Equal(3, seats.Summary.Outcomes!.AfterSamples);
        Assert.Equal(3, seats.Summary.Outcomes.AfterWins);
        var oneCard = (await f.Recorder.GetCardAnalyticsAsync("B", filtered))!;
        Assert.Equal(3, oneCard.Outcomes!.AfterSamples);
        Assert.Equal(0, oneCard.Outcomes.AfterWins);
        var small = (await f.Recorder.GetCardAnalyticsAsync("B", filtered with { MinimumSampleSize = 4 }))!;
        Assert.Equal("insufficient-sample", small.Reason);
        Assert.Empty(small.RecentMatches);
        var a = await f.Recorder.ListCardAnalyticsAsync(filtered);
        var b = await f.Recorder.ListCardAnalyticsAsync(filtered with
            { ExcludeOutcomes = "unknown,total-timeout,operation-timeout,interrupted,disconnect-timeout,unknown" });
        Assert.Same(a, b);
        Assert.Same(page, await f.Recorder.ListCardAnalyticsAsync(q));
        Assert.Equal(14, (await f.Recorder.ListCardAnalyticsAsync(q with { ExcludeOutcomes = "interrupted" })).Summary.EligibleMatches);
        await Assert.ThrowsAsync<ArgumentException>(() => f.Recorder.ListCardAnalyticsAsync(q with { ExcludeOutcomes = "early" }));
    }

    [Fact]
    public async Task SingleCardOutcomesCountEachCarryingSeatOnceAcrossDeckSections()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await Seed(f);
        await using (var connection = await f.Recorder.OpenWriteConnectionAsync())
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = """
                INSERT INTO match_deck_cards(match_id,player_index,section,card_id,quantity)
                SELECT match_id,player_index,'special',card_id,1 FROM match_deck_cards
                WHERE section='main' AND card_id='A' AND player_index=0;
                """;
            await cmd.ExecuteNonQueryAsync();
        }
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, ExcludedMatchIds: ["held"],
            ExcludedAccountIds: ["disabled"], EffectVersion: "v1", SeasonId: "s");
        var both = (await f.Recorder.GetCardAnalyticsAsync("A", q, false))!;
        Assert.Equal(15, both.Outcomes!.Eligible);
        Assert.Equal(30, both.Outcomes.BeforeSamples);
        Assert.Equal(30, both.Outcomes.AfterSamples);
        Assert.Equal(15, both.Outcomes.BeforeWins);
        Assert.Equal(15, both.Outcomes.AfterWins);
        Assert.Equal(30, both.Summary.SampleSize);
        Assert.Empty(both.RecentMatches);
        var first = (await f.Recorder.GetCardAnalyticsAsync("A", q with { Initiative = "first" }))!;
        Assert.Equal(15, first.Outcomes!.AfterSamples);
        Assert.Equal(15, first.Outcomes.AfterWins);
        var other = (await f.Recorder.GetCardAnalyticsAsync("B", q, false))!;
        Assert.Equal(15, other.Outcomes!.BeforeSamples);
        Assert.Equal(0, other.Outcomes.AfterWins);
        Assert.Empty(other.RecentMatches);
    }

    [Fact]
    public async Task SharedDetailOutcomesKeepCardCountsAndOriginalExpiration()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await Seed(f);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, ExcludedMatchIds: ["held"],
            ExcludedAccountIds: ["disabled"], EffectVersion: "v1", SeasonId: "s");
        async Task<L12AnalyticsOutcomes> Read(string card, L12CardAnalyticsQuery query)
            => (await f.Recorder.GetCardAnalyticsAsync(card, query, false))!.Outcomes!;

        var a = await Read("A", q);
        f.Now = f.Now.AddSeconds(25);
        var b = await Read("B", q);
        Assert.Same(a.Reasons, b.Reasons);
        Assert.Equal(30, a.BeforeSamples);
        Assert.Equal(15, b.BeforeSamples);
        Assert.Equal(0, b.BeforeWins);
        Assert.Equal(0, b.AfterWins);
        Assert.Equal(15, b.AfterSamples);
        Assert.Equal(2, f.Recorder.AnalyticsResultCacheCount);
        var restricted = await Read("B", q with { ExcludedMatchIds = ["held", "normal"] });
        Assert.NotSame(a.Reasons, restricted.Reasons);
        Assert.Equal(14, restricted.Eligible);
        var filtered = await Read("B", q with { ExcludeOutcomes = "unknown" });
        Assert.Equal(15, filtered.BeforeSamples);
        Assert.Equal(6, filtered.AfterSamples);

        f.Now = f.Now.AddSeconds(6);
        var refreshed = await Read("B", q);
        Assert.NotSame(b.Reasons, refreshed.Reasons);
        f.Recorder.InvalidateLiveAnalyticsCache();
        Assert.NotSame(refreshed.Reasons, (await Read("A", q)).Reasons);
    }

    [Fact]
    public async Task NewUnfinishedMatchChangesVisibilityBetweenCards()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await Seed(f);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1);
        var a = (await f.Recorder.GetCardAnalyticsAsync("A", q, false))!.Outcomes!;
        await f.Execute("""
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,mode_id)
            VALUES ('new','t',1,'x','y','d','d','2026-10-17T00:00:00Z','ranked');
            """);
        var b = (await f.Recorder.GetCardAnalyticsAsync("B", q, false))!.Outcomes!;
        Assert.Equal(a.Visible + 1, b.Visible);
        Assert.Equal(a.Unfinished + 1, b.Unfinished);
        Assert.Equal(a.Eligible, b.Eligible);
    }

    private static async Task Seed(DisasterFactFixture f)
    {
        using var c = new SqliteConnection($"Data Source={f.Database};Pooling=False");
        await c.OpenAsync();
        using var tx = c.BeginTransaction();
        foreach (var id in new[] { "normal","surrender","other","operation-timeout","total-timeout","disconnect-timeout",
            "missing","bad-hash","wrong-id","wrong-season","wrong-winner","wrong-time","malformed","pending","conflict",
            "agreed-draw","both-operation-timeout","both-total-timeout","both-disconnect-timeout","error","active","no-snapshot",
            "unclassified","held","banned","different-version","different-season","friendly" })
        {
            int? winner = id.StartsWith("both-") || id is "agreed-draw" or "unclassified" or "active" ? null : 0;
            var payload = new L12RankedSettlementEnvelope(2, id == "wrong-id" ? "else" : id, "x","y","M","M",
                id == "wrong-winner" ? 1 : winner, f.Now, f.Now.AddMinutes(id == "wrong-time" ? 2 : 1), 0,
                id switch { "other" => "future-ending", "conflict" => "agreed-draw", _ => id },
                "private-a","private-b", SeasonId: id == "wrong-season" ? "else" : "s");
            var json = id == "malformed" ? "{" : JsonSerializer.Serialize(payload);
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
            using var cmd = c.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = """
                INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,ended_utc,
                    winner,mode_id,first_player,effect_version,analytics_version,season_id,error)
                VALUES($id,'fixture',1,'x','y','d','d',$start,CASE WHEN $id<>'active' THEN $end END,$winner,
                    CASE WHEN $id='friendly' THEN 'friendly' ELSE 'ranked' END,0,
                    CASE WHEN $id='different-version' THEN 'v2' ELSE 'v1' END,2,
                    CASE WHEN $id='different-season' THEN 's2' ELSE 's' END,CASE WHEN $id='error' THEN 'err' END);
                INSERT INTO match_participants SELECT $id,i,CASE WHEN $id='banned' AND i=1 THEN 'disabled' ELSE $id||i END,
                    'x','M','m','d','exact' FROM (SELECT 0 i UNION ALL SELECT 1);
                INSERT INTO match_deck_cards SELECT $id,player_index,'main','A',2 FROM match_participants
                    WHERE match_id=$id AND $id<>'no-snapshot';
                INSERT INTO match_deck_cards SELECT $id,1,'main','B',1 WHERE $id<>'no-snapshot';
                INSERT INTO ranked_settlement_outbox(match_id,payload_json,payload_hash,status,created_utc,applied_utc)
                    SELECT $id,$json,$hash,CASE WHEN $id='pending' THEN 'pending' ELSE 'applied' END,$end,$end
                    WHERE $id NOT IN ('missing','unclassified','active');
                INSERT INTO match_disaster_captures(match_id,capture_version,source,effect_version,disaster_mode,
                    pool_json,seed_hash,setup_status,coverage)
                    SELECT $id,1,'native','v1','all','[]','hash','interrupted','partial' WHERE $id='operation-timeout';
                """;
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$start", f.Now.ToString("O"));
            cmd.Parameters.AddWithValue("$end", f.Now.AddMinutes(1).ToString("O"));
            cmd.Parameters.AddWithValue("$winner", (object?)winner ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$json", json);
            cmd.Parameters.AddWithValue("$hash", id == "bad-hash" ? "bad" : hash);
            await cmd.ExecuteNonQueryAsync();
        }
        tx.Commit();
    }
}
