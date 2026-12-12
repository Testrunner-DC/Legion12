using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class AnalyticsVersionScopeTests
{
    [Fact]
    public async Task EngineProducedVersionMatchesQueryAndCarriesMirrorOnlyOnce()
    {
        await using var f = await DisasterFactFixture.Create("ranked");
        await f.Prepare();
        await f.End();
        var id = f.Catalog.DeckAt(0).CardIds.First();
        var q = new L12CardAnalyticsQuery(EffectVersion: f.Recorder.ResolveAnalyticsEffectVersion("current"));
        var detail = await f.Recorder.GetCardAnalyticsAsync(id, q);
        var scope = Assert.IsType<L12VersionScope>(detail!.VersionScope);
        Assert.Equal("insufficient-sample", detail.Reason);
        Assert.Equal(f.Game.AnalyticsEffectVersion, scope.AppliedEffectVersion);
        Assert.Equal(scope.Environment, scope.Carrying);
        Assert.Equal(1, scope.Environment.Matches);
        Assert.Equal(2, scope.Environment.Samples);
        Assert.Equal(scope.AppliedEffectVersion, Assert.Single(scope.Groups).EffectVersion);
        Assert.Equal(0, (await f.Recorder.ListCardAnalyticsAsync(q with { ExcludeOutcomes = "unknown" }))
            .Summary.VersionScope!.Environment.Versions);
    }

    [Fact]
    public async Task VersionWindowsFollowActualEligibleSeatsAcrossPagesSeasonsAndMasterScopes()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<15)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,ended_utc,
                winner,mode_id,first_player,effect_version,analytics_version,season_id,rules_version)
            SELECT printf('m%02d',i),'f',1,'a','b','A','B',printf('2026-09-%02dT01:30:00.0000000+00:00',i),
                printf('2026-09-%02dT02:30:00.0000000+00:00',i),0,'ranked',0,
                'l12-engine/build-'||min(i,12)||'/same-pool',2,
                CASE WHEN i=13 THEN 's2' ELSE 's1' END,CASE WHEN i=13 THEN 'r2' ELSE 'r1' END FROM n;
            INSERT INTO match_participants
            SELECT match_id,i,'account-'||i,'test',CASE WHEN i=0 OR match_id='m12' THEN 'M' ELSE 'N' END,'m','d','exact'
                FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','ANY',1 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','FOCUS',1 FROM match_participants
                WHERE match_id='m12' OR (match_id='m13' AND player_index=1);
            """);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, ExcludedMatchIds: ["m15"]);
        var listing = await f.Recorder.ListCardAnalyticsAsync(q with { Search="missing", Page=3 });
        var all = listing.Summary.VersionScope!;
        Assert.Empty(listing.Items);
        Assert.Equal(14, all.Environment.Matches);
        Assert.Equal(28, all.Environment.Samples);
        Assert.Equal(12, all.Environment.Versions);
        Assert.Equal(10, all.Groups.Count);
        Assert.StartsWith("2026-09-01", all.Environment.FirstUtc);
        Assert.StartsWith("2026-09-14", all.Environment.LastUtc);
        Assert.Null(all.Groups[0].SeasonId);
        Assert.Null(all.Groups[0].RulesVersion);
        var detail = (await f.Recorder.GetCardAnalyticsAsync("FOCUS", q))!;
        var single = detail.VersionScope!;
        Assert.Equal(all.Environment, single.Environment);
        Assert.Equal(2, single.Carrying!.Matches);
        Assert.Equal(3, single.Carrying.Samples);
        Assert.Equal(detail.Summary.SampleSize, single.Carrying.Samples);
        Assert.StartsWith("2026-09-12", single.Carrying.FirstUtc);
        Assert.StartsWith("2026-09-13", single.Carrying.LastUtc);
        var exact = Assert.Single(single.Groups).EffectVersion;
        var byVersion = q with { EffectVersion=exact };
        var master = await f.Recorder.ReadMasterAnalyticsAsync(byVersion);
        Assert.Equal(3, master.VersionScope!.Environment.Matches);
        var selected = await f.Recorder.ReadMasterAnalyticsAsync(byVersion with { MasterId="M" });
        Assert.Null(selected.VersionScope);
        Assert.Equal(4, selected.Cards!.Summary.VersionScope!.Environment.Samples);
        var narrow = (await f.Recorder.GetCardAnalyticsAsync("FOCUS", byVersion with { SeasonId="s1", Initiative="first" }))!;
        Assert.Equal(1, narrow.VersionScope!.Carrying!.Samples);
        Assert.Equal("s1", Assert.Single(narrow.VersionScope.Groups).SeasonId);
        Assert.Equal("m12", Assert.Single(narrow.RecentMatches).MatchId);
        var empty = (await f.Recorder.ListCardAnalyticsAsync(q with { EffectVersion="missing" })).Summary.VersionScope!;
        Assert.Null(empty.Environment.FirstUtc);
        Assert.Empty(empty.Groups);
        Assert.Equal("missing", empty.AppliedEffectVersion);
        Assert.DoesNotContain("account-", JsonSerializer.Serialize(all));
        Assert.True(JsonSerializer.SerializeToUtf8Bytes(all).Length < 6144);
    }

    [Fact]
    public async Task UtcStartDayIsHalfOpenAcrossMidnightAndSeasonChange()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,ended_utc,
                winner,mode_id,first_player,effect_version,analytics_version,season_id,rules_version)
            SELECT id,'f',1,'a','b','A','B',t,'2026-10-01T00:02:00.0000000+00:00',0,'ranked',0,'build',2,s,'r'
            FROM (SELECT 'before' id,'2026-09-30T23:59:59.9999999+00:00' t,'s1' s
                UNION ALL SELECT 'exact','2026-10-01T00:00:00.0000000+00:00','s2');
            INSERT INTO match_participants SELECT match_id,i,'fixture-'||i,'test',CASE i WHEN 0 THEN 'M' ELSE 'N' END,'m','d','exact'
                FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','FOCUS',1 FROM match_participants;
            """);
        var boundary = DateTimeOffset.Parse("2026-10-01T08:00:00+08:00").ToUniversalTime();
        var q = new L12CardAnalyticsQuery(MinimumSampleSize: 1, MasterId: "M", FromUtc: boundary.AddDays(-1), ToUtc: boundary);
        foreach (var (query, date, key, season) in new[] {
            (q, "2026-09-30", "before", "s1"),
            (q with { FromUtc=boundary, ToUtc=boundary.AddDays(1) }, "2026-10-01", "exact", "s2") })
        {
            var result = await f.Recorder.ReadMasterAnalyticsAsync(query);
            Assert.Equal(date, Assert.Single(result.Trend).Date);
            var scope = result.Cards!.Summary.VersionScope!;
            Assert.Equal(1, scope.Environment.Matches);
            Assert.Equal(season, Assert.Single(scope.Groups).SeasonId);
            Assert.Equal(key, Assert.Single((await f.Recorder.GetCardAnalyticsAsync("FOCUS", query))!.RecentMatches).MatchId);
            Assert.Equal(1, (await f.Recorder.ListCardAnalyticsAsync(query with { SeasonId=season })).Summary.EligibleMatches);
        }
    }
}
