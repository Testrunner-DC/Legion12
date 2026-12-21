using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class BalanceMetricsTests
{
    [Fact]
    public async Task RetiringCardFirstIndexPreservesRankedDecksAndAnalyticsAcrossReopen()
    {
        await using var f = await DisasterFactFixture.Create("ranked");
        await f.Prepare();
        await f.End();
        const string legacy = "CREATE INDEX ix_match_deck_cards_card ON match_deck_cards(card_id,match_id,player_index)";
        const string oldCount = "SELECT COUNT(*) FROM pragma_index_list('match_deck_cards') WHERE name='ix_match_deck_cards_card'";
        Assert.Equal(0, await f.Scalar(oldCount));
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, Limit: 200);
        var deckRows = await f.Scalar("SELECT COUNT(*) FROM match_deck_cards");
        Assert.True(deckRows > 0);
        await f.Execute(legacy);
        var before = (await f.Recorder.ListCardAnalyticsAsync(q)).Items;
        var card = before.First().CardId;
        var detail = await f.Recorder.GetCardAnalyticsAsync(card, q);
        Assert.NotNull(detail);

        for (int pass = 0; pass < 3; pass++)
        {
            // A previous binary can recreate the index on rollback.
            if (pass == 2) await f.Execute(legacy);
            await f.Recorder.DisposeAsync();
            f.Recorder = new MatchRecorder(f.Database, () => f.Now);
            f.Recorder.AttachCatalog(f.Catalog);
            await f.Recorder.InitializeAsync();
            Assert.Equal(0, await f.Scalar(oldCount));
            Assert.Equal(1, await f.Scalar("SELECT COUNT(*) FROM pragma_index_list('match_deck_cards') WHERE name='ix_match_deck_cards_analytics_owner'"));
            Assert.Equal(deckRows, await f.Scalar("SELECT COUNT(*) FROM match_deck_cards"));
            Assert.Equal(0, await f.Scalar("SELECT COUNT(*) FROM pragma_foreign_key_check"));
            var after = (await f.Recorder.ListCardAnalyticsAsync(q)).Items;
            Assert.Equal(before.Select(x => (x.CardId, x.SampleSize)), after.Select(x => (x.CardId, x.SampleSize)));
            Assert.Equal(JsonSerializer.Serialize(detail), JsonSerializer.Serialize(await f.Recorder.GetCardAnalyticsAsync(card, q)));
            await f.Restore();
        }
    }

    private static async Task<JsonElement> Report(DisasterFactFixture fixture, L12CardAnalyticsQuery query)
        => JsonSerializer.SerializeToElement(await fixture.Recorder.ReadBalanceAsync(query, default, new(), false));

    [Fact]
    public async Task RealRankedCompletionIsAuditedBeforeTheCardListThreshold()
    {
        await using var f = await DisasterFactFixture.Create("ranked");
        await f.Prepare();
        await f.End();
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, Limit: 200);
        var page = await f.Recorder.ListCardAnalyticsAsync(q);
        Assert.NotEmpty(page.Items);
        Assert.Equal(page.Total, page.Items.Count);
        var report = await Report(f, q with { MinimumSampleSize = 10 });
        Assert.Equal(0, report.GetProperty("Total").GetInt32());
        var quality = report.GetProperty("Quality");
        Assert.Equal(page.Items.Sum(c => c.SampleSize), quality.GetProperty("Inclusions").GetInt64());
        Assert.Equal(page.Items.Sum(c => c.HandCoverageSamples), quality.GetProperty("HandKnown").GetInt64());
        Assert.Equal(page.Items.Sum(c => c.UnknownHandSamples), quality.GetProperty("HandUnknown").GetInt64());
        Assert.Equal(page.Items.Sum(c => c.NotStartedSamples), quality.GetProperty("NotStarted").GetInt64());
        Assert.Equal(1, Assert.Single(report.GetProperty("Daily").EnumerateArray()).GetProperty("Matches").GetInt32());
        Assert.DoesNotContain("synthetic-account", report.GetRawText());
        Assert.DoesNotContain(f.Game.State.MatchId, report.GetRawText());
    }

    [Fact]
    public async Task CoverageRespectsExclusionsLegacyUnknownHandsAndBeijingBoundary()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE x(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM x WHERE n<5)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'm'||n,'t',n,'a','b','a','b',
                CASE WHEN n=1 THEN '2026-12-10T15:59:59.9999999+00:00' ELSE '2026-12-10T16:00:00.0000000+00:00' END,
                '2026-12-10T16:10:00Z',0,iif(n=4,'friendly','ranked'),0,'build',iif(n=2,2,3) FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,'owner'||i,'test','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','A',3 FROM match_participants;
            INSERT INTO match_deck_cards VALUES('m1',0,'main','missing',1);
            INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT match_id,1,0,0,ended_utc,json_object('v',1,'stage',iif(seed=3,'interrupted','complete'),
                'seats',json_array(json_object('A',1),json_object('A',256))) FROM matches WHERE seed<>2;
            INSERT INTO match_card_facts(match_id,fact_key,command_sequence,revision,round,turn,phase,occurred_utc,
                kind,player_index,card_id,coverage)
            SELECT match_id,kind,1,1,1,1,'Main',ended_utc,kind,0,'A',coverage FROM matches CROSS JOIN
                (SELECT 'draw' kind,'exact' coverage UNION ALL SELECT 'activate','partial'
                 UNION ALL SELECT 'play','inferred' UNION ALL SELECT 'negate','exact');
            """);
        var report = await Report(f, new L12CardAnalyticsQuery(MinimumSampleSize: 1, ExcludedMatchIds: ["m5"]));
        var audit = report.GetProperty("Quality");
        Assert.Equal(7, audit.GetProperty("Inclusions").GetInt32());
        Assert.Equal(3, audit.GetProperty("HandKnown").GetInt32());
        Assert.Equal(2, audit.GetProperty("HandUnknown").GetInt32());
        Assert.Equal(2, audit.GetProperty("NotStarted").GetInt32());
        Assert.Equal(3, audit.GetProperty("Peak").GetInt32());
        Assert.Equal(1, audit.GetProperty("Draw").GetProperty("Exact").GetInt32());
        Assert.Equal(0, audit.GetProperty("Play").GetProperty("Exact").GetInt32());
        Assert.Equal(1, audit.GetProperty("Play").GetProperty("Inferred").GetInt32());
        Assert.Equal(1, audit.GetProperty("Activation").GetProperty("Partial").GetInt32());
        Assert.Equal(1, audit.GetProperty("Settlement").GetProperty("Exact").GetInt32());
        var days = report.GetProperty("Daily");
        Assert.Equal(2, days.GetArrayLength());
        Assert.Equal("2026-12-10", days[0].GetProperty("Day").GetString());
        Assert.Equal(1, days[0].GetProperty("Matches").GetInt32());
        Assert.Equal("2026-12-11", days[1].GetProperty("Day").GetString());
        Assert.Equal(2, days[1].GetProperty("FirstSamples").GetInt32());
        Assert.Equal(2, days[1].GetProperty("FirstWins").GetInt32());
    }

    [Fact]
    public async Task BothGroupsMustQualifyAndPartialDailyChartsAreSuppressed()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE x(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM x WHERE n<90)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'm'||n,'t',n,'a','b','a','b',date('2026-08-01',n||' days')||'T00:00:00Z',
                date('2026-08-01',n||' days')||'T00:10:00Z',iif(n<=30,0,1),'ranked',0,'build',3 FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,match_id||'-owner'||i,'test','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','B',1 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,0,'main','A',1 FROM matches WHERE seed<=60;
            INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT match_id,1,0,0,ended_utc,json_object('v',1,'stage','complete','seats',
                json_array(json_object('A',iif(seed<=30,1,256)),json_object())) FROM matches;
            """);
        var query = new L12CardAnalyticsQuery(MinimumSampleSize: 30);
        var report = await Report(f, query);
        Assert.Equal(JsonValueKind.Null, report.GetProperty("Daily").ValueKind);
        Assert.Equal(1, report.GetProperty("Quality").GetProperty("BothCount").GetInt32());
        Assert.Equal(1, report.GetProperty("Quality").GetProperty("StrongCount").GetInt32());
        var stricter = await Report(f, query with { MinimumSampleSize = 31 });
        Assert.Equal(0, stricter.GetProperty("Quality").GetProperty("BothCount").GetInt32());
        Assert.Equal(0, stricter.GetProperty("Quality").GetProperty("StrongCount").GetInt32());
    }
}
