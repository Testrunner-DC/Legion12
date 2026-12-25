using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AnalyticsDirectionThresholdTests
{
    [Fact]
    public async Task DeckSignaturesStayScopedToEligibleSeatsAndSelectedMaster()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH x(n) AS (VALUES(1),(2),(3))
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'm'||n,'t',n,'a','b','a','b','2026-10-17T00:00:00Z','2026-10-17T00:10:00Z',
                   n%2,'ranked',0,'build',3 FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,'owner'||i,'test',CASE WHEN i=1 THEN 'OTHER' ELSE 'ONE' END,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','B',1 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','A',
                CASE WHEN match_id='m3' AND player_index=0 THEN 2 ELSE 1 END FROM match_participants;
            """);

        var query = new L12CardAnalyticsQuery(MinimumSampleSize: 1, MasterId: "ONE");
        var report = await f.Recorder.ReadMasterAnalyticsAsync(query);
        Assert.Equal(2, report.Items.Single(item => item.MasterId == "ONE").DistinctDecks);
        Assert.Equal(2, report.PopularDecks.Count);
        var top = report.PopularDecks[0];
        Assert.Equal("main:Ax1|main:Bx1", top.Signature);
        Assert.Equal(2, top.Samples);
        Assert.Equal(1, top.Wins);

        var other = await f.Recorder.ReadMasterAnalyticsAsync(query with { MasterId = "OTHER" });
        Assert.Equal(3, Assert.Single(other.PopularDecks).Samples);
        var filtered = await f.Recorder.ReadMasterAnalyticsAsync(query with { ExcludedMatchIds = ["m3"] });
        Assert.Equal(2, Assert.Single(filtered.PopularDecks).Samples);
        Assert.Equal(2, filtered.Items.Count);
        Assert.All(filtered.Items, item =>
        {
            Assert.Equal(1, item.DistinctDecks);
            Assert.Equal(0.5, item.DeckShare);
        });
    }

    [Fact]
    public async Task RatesAreQualifiedBeforePagingWithStableTiesAndIndependentHandGroups()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        // Seat 0 has 29 perfect, 30 winless, then 31 mixed games. Its hand groups
        // use the same 90 games, with 29/61, 30/60, 31/59 and 61/29 splits.
        await f.Execute("""
            WITH RECURSIVE x(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM x WHERE n<90)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'm'||n,'t',n,'a','b','a','b','2026-10-17T00:00:00Z','2026-10-17T00:10:00Z',
                   CASE WHEN n<=29 THEN 0 WHEN n<=59 THEN 1 ELSE n%2 END,'ranked',0,'build',3 FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,'owner'||i,'test',CASE WHEN i=1 THEN 'OTHER' WHEN seed<=29 THEN 'LOW'
                   WHEN seed<=59 THEN 'ZERO' ELSE 'MIX' END,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main',master_id,1 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,0,'main',key,1 FROM matches
            CROSS JOIN (SELECT 'A' key UNION ALL SELECT 'B' UNION ALL SELECT 'C' UNION ALL SELECT 'D' UNION ALL SELECT 'E');
            INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT match_id,1,0,0,ended_utc,json_object('v',1,'stage','complete','seats',
                json_array(json_object('A',iif(seed<=29,1,256),'B',iif(seed<=30,1,256),
                    'C',iif(seed<=31,1,256),'D',iif(seed<=61,1,256),'E',iif(seed<=30,1,256)),json_object()))
            FROM matches;
            """);
        var q = new L12CardAnalyticsQuery(Sort: "win-rate", MinimumSampleSize: 1,
            CandidateCardIds: ["LOW","ZERO","MIX"]);
        var hands = q with { CandidateCardIds = ["A","B","C","D","E"], Sort = "gih" };
        foreach (var direction in new[] { "asc", "desc" })
        {
            var ordered = direction == "asc" ? new[] { "ZERO","MIX","LOW" } : ["MIX","ZERO","LOW"];
            for (var page = 1; page <= ordered.Length; page++)
            {
                var result = await f.Recorder.ListCardAnalyticsAsync(q with { Direction = direction, Limit = 1, Page = page });
                Assert.Equal(3, result.Total);
                Assert.Equal(ordered[page-1], Assert.Single(result.Items).CardId);
            }
            var masters = await f.Recorder.ReadMasterAnalyticsAsync(q with { Direction = direction, CandidateCardIds = null });
            Assert.Equal(ordered, masters.Items.Select(m => m.MasterId).Where(id => id != "OTHER"));
            var gih = await f.Recorder.ListCardAnalyticsAsync(hands with { Direction = direction });
            Assert.Equal("A", gih.Items.Last().CardId);
            Assert.Equal(29, gih.Items.Last().GihSamples);
            var iwd = await f.Recorder.ListCardAnalyticsAsync(hands with { Sort = "iwd", Direction = direction });
            Assert.All(iwd.Items.Take(3), row => Assert.NotNull(row.InHandWinRateDelta));
            Assert.Equal(new[] { "A","D" }, iwd.Items.Skip(3).Select(row => row.CardId));
            Assert.Equal(new[] { "B","E" }, iwd.Items.Where(row => row.GihSamples == 30).Select(row => row.CardId));
        }
        var high = hands with { MinimumSampleSize = 31, Sort = "iwd" };
        var filtered = await f.Recorder.ListCardAnalyticsAsync(high);
        Assert.Equal("C", filtered.Items.First().CardId);
        Assert.All(filtered.Items.Skip(1), row => Assert.Null(row.InHandWinRateDelta));
        var detail = await f.Recorder.GetCardAnalyticsAsync("B", high with { CandidateCardIds = null }, false);
        Assert.Equal(30, detail!.Summary.GihSamples);
        Assert.Null(detail.Summary.InHandWinRateDeltaConfidence);
        Assert.Null(detail.Summary.InHandWinRateDelta);
        var master = await f.Recorder.ReadMasterAnalyticsAsync(q with { MinimumSampleSize = 31, CandidateCardIds = null });
        Assert.Null(master.Matchups.Single(m => m.MasterId == "ZERO").WinRate);
    }
}
