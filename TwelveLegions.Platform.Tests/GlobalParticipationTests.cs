using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class GlobalParticipationTests
{
    [Fact]
    public async Task OnlyRankedAndTournamentUseEndedDayAndIntersectActivityWithoutDoubleCountingAccounts()
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        var day = new DateOnly(2026, 10, 17);
        await f.Recorder.RecordSiteActivityAsync("private-a", "/cards", 1);
        await f.Recorder.RecordSiteActivityAsync("private-b", "/news", 2);
        await f.Execute("""
            WITH games(id,mode,offset,a,b,err) AS (VALUES
                ('rank','ranked',0,'private-a','private-c',NULL),
                ('rank2','ranked',0,'private-a','private-c',NULL),
                ('cup','tournament',0,'PRIVATE-A','private-c',NULL),
                ('casual','casual',0,'private-b','private-c',NULL),
                ('friendly','friendly',0,'private-b','private-c',NULL),
                ('sandbox','sandbox',0,'private-b','private-c',NULL),
                ('legacy','legacy',0,'private-b','private-c',NULL),
                ('test','test',0,'private-b','private-c',NULL),
                ('error','tournament',0,'private-b','private-c','failure'),
                ('open','ranked',NULL,'private-b','private-c',NULL),
                ('week','tournament',-6,'a','b',NULL),
                ('beforeWeek','ranked',-7,'a','b',NULL),
                ('month','ranked',-29,'a','b',NULL),
                ('beforeMonth','tournament',-30,'a','b',NULL),
                ('tomorrow','ranked',1,'a','b',NULL))
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                                started_utc,ended_utc,mode_id,account_0,account_1,error)
            SELECT id,'t',1,'a','b','d','d',date('2026-10-16',coalesce(offset,0)||' days')||'T23:55:00Z',
                   date('2026-10-17',offset||' days')||'T00:00:00Z',mode,a,b,err FROM games;
            """);
        var result = await f.Recorder.ReadGlobalAnalyticsAsync(day, day, []);
        var d = Assert.Single(result.Days);
        Assert.Equal(2, d.DailyActiveUsers);
        Assert.Equal(3, d.DailyMatches);
        Assert.Equal(4, d.WeeklyMatches);
        Assert.Equal(6, d.MonthlyMatches);
        Assert.Equal(2, d.MatchParticipants);
        var p = Assert.IsType<L12DailyParticipation>(d.Participation);
        Assert.Equal(new L12ParticipationCounts(3,6,2,1,3), p.Total);
        Assert.Equal(new L12ParticipationCounts(2,4,2,1,2), p.Ranked);
        Assert.Equal(new L12ParticipationCounts(1,2,2,1,1), p.Tournament);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(result), StringComparison.OrdinalIgnoreCase);
        var extended = await f.Recorder.ReadGlobalAnalyticsAsync(day, day.AddDays(365), []);
        Assert.Equal(366, extended.Days.Count);
        Assert.Equal(d, extended.Days.First());
        Assert.Equal(0, extended.Days[1].DailyActiveUsers);
        Assert.Equal(new L12ParticipationCounts(1,2,2,0,0), extended.Days[1].Participation!.Total);
        Assert.Equal(new L12ParticipationCounts(0,0,0,0,0), extended.Days.Last().Participation!.Total);
    }

    [Fact]
    public async Task MissingSeatAffectsOnlyTheRelevantModeAndSameAccountCountsOncePerGame()
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        var day = new DateOnly(2026, 10, 17);
        await f.Recorder.RecordSiteActivityAsync("a", "/cards", 1);
        await f.Execute("""
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                                started_utc,ended_utc,mode_id,account_0,account_1)
            VALUES('r','t',1,'p','q','d','d','2026-10-17','2026-10-17T01:00:00Z','ranked','a',' A '),
                  ('t','t',1,'p','q','d','d','2026-10-17','2026-10-17T02:00:00Z','tournament','a',NULL);
            """);
        var d = Assert.Single((await f.Recorder.ReadGlobalAnalyticsAsync(day, day, [])).Days);
        Assert.Equal(2, d.DailyMatches);
        Assert.Null(d.MatchParticipants);
        Assert.Equal(new L12ParticipationCounts(1,1,1,1,1), d.Participation!.Ranked);
        Assert.Equal(new L12ParticipationCounts(1,null,null,null,null), d.Participation.Tournament);
        Assert.Equal(new L12ParticipationCounts(2,null,null,null,null), d.Participation.Total);
    }
}
