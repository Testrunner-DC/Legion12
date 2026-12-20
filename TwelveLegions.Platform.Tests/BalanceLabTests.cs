using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class BalanceLabTests
{
    private static async Task<JsonElement> Project(DisasterFactFixture f,LabFilter filter,L12CardAnalyticsQuery? q=null)
        => JsonSerializer.SerializeToElement(await f.Recorder.ReadBalanceLabAsync(q??new(),null,filter,default,new()),JsonSerializerOptions.Web);

    [Fact]
    public async Task RealCompletedRankedMatchUsesOnlyAggregates()
    {
        await using var f=await DisasterFactFixture.Create("ranked");
        await f.Prepare();
        await f.End();
        var result=await Project(f,new(Mirrors:true,Details:true));
        Assert.Equal(2,result.GetProperty("selected").GetInt32());
        Assert.Equal(1,result.GetProperty("matches").GetInt32());
        Assert.NotEmpty(result.GetProperty("cards").EnumerateArray());
        Assert.DoesNotContain(f.Game.State.MatchId,result.GetRawText());
        Assert.DoesNotContain("synthetic-account",result.GetRawText());
        var empty=await Project(f,new(),new(ExcludedMatchIds:[f.Game.State.MatchId]));
        Assert.Equal(0,empty.GetProperty("scope").GetInt32());
    }

    [Fact]
    public async Task VariantsRulesUsageTierAndOriginStayScoped()
    {
        await using var f=new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE x(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM x WHERE n<7)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'private'||n,'t',n,'a','b','a','b','2026-12-10T00:00:00.0000000+00:00','2026-12-10T00:03:00Z',
                iif(n=2,1,0),iif(n=7,'tournament','ranked'),0,'build',3 FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,'owner'||i,'test',iif(seed=5,'M','M'||i),'m','d','exact'
                FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','B',2 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,0,'main','A',seed FROM matches WHERE seed<=3;
            INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT match_id,1,2,2,ended_utc,json_object('v',1,'stage','complete',
                'seats',json_array(json_object('A',1),json_object('B',256))) FROM matches WHERE seed=3;
            INSERT INTO match_card_facts(match_id,fact_key,command_sequence,revision,round,turn,phase,occurred_utc,
                kind,player_index,card_id,coverage,card_instance_id)
            SELECT match_id,'play'||k,k,1,1,k,'Main',ended_utc,'play',0,'A','exact','a'
            FROM matches CROSS JOIN (SELECT 1 k UNION ALL SELECT 2) WHERE seed=3;
            """);
        var filter=LabFilter.Parse("""
            {"master":"M0","details":true,"focus":["A","B"],"plans":[
              [{"master":"","card":"B","copies":1},{"master":"M0","card":"B","copies":3}],
              [{"master":"M0","card":"B","copies":1},{"master":"","card":"A","copies":2}]]}
            """);
        var concurrent=await Task.WhenAll(Project(f,new(Master:"M0")),Project(f,new(Master:"M1")));
        Assert.Equal("M0",concurrent[0].GetProperty("masters")[0].GetProperty("master").GetString());
        Assert.Equal("M1",concurrent[1].GetProperty("masters")[0].GetProperty("master").GetString());
        var report=await Project(f,filter,new(ExcludedMatchIds:["private6"]));
        Assert.DoesNotContain("owner",report.GetRawText());
        Assert.DoesNotContain("private",report.GetRawText());
        Assert.Equal(4,report.GetProperty("selected").GetInt32());
        var card=report.GetProperty("cards").EnumerateArray().Single(x=>x.GetProperty("id").GetString()=="A");
        Assert.All(card.GetProperty("buckets").EnumerateArray(),x=>Assert.Equal(1,x.GetProperty("n").GetInt32()));
        Assert.Equal(1,card.GetProperty("third").GetProperty("players").GetInt32());
        var plans=report.GetProperty("plans");
        Assert.Equal(0,plans[0].GetProperty("total").GetProperty("n").GetInt32());
        Assert.Equal(4,plans[1].GetProperty("total").GetProperty("n").GetInt32());
        Assert.Equal(5,plans[1].GetProperty("replacements").GetInt32());
        Assert.Equal(3,report.GetProperty("combos").EnumerateArray().Count(x=>x.GetProperty("key").GetString()!="0/2"));
        var usage=report.GetProperty("details").GetProperty("usage")[0];
        Assert.Equal(1,usage.GetProperty("opening").GetProperty("n").GetInt32());
        Assert.Equal(1,usage.GetProperty("twice").GetProperty("n").GetInt32());
        Assert.Equal(0,usage.GetProperty("twoInstances").GetProperty("n").GetInt32());
        Assert.Equal(0,(await Project(f,new(SameTier:true))).GetProperty("selected").GetInt32());
        Assert.Equal(0,(await Project(f,new(Master:"M0",Exclude:["M1"]))).GetProperty("selected").GetInt32());
        Assert.Equal(3,(await Project(f,new(Master:"M0",Experience:2))).GetProperty("selected").GetInt32());
    }

    [Fact]
    public void RejectsInvalidAndSeparatesUnavailableData()
    {
        Assert.Throws<ArgumentException>(()=>LabFilter.Parse("""{"focus":["a","a"]}"""));
        Assert.Throws<ArgumentException>(()=>LabFilter.Parse("""{"plans":[[{"master":"","card":"X","copies":4}]]}"""));
        Assert.Null(MatchRecorder.LabSign(0,0));
        Assert.Equal(.03125,MatchRecorder.LabSign(6,0)!.Value,12);
        MatchRecorder.LabTest[] rows=[new(6,6,0,12,1,.03125),new(3,1,2,6,0,1),new(0,0,0,0,null,null)];
        MatchRecorder.LabAdjust(rows);
        Assert.Equal(.0625,rows[0].Q);
        Assert.Null(rows[2].Q);
        Assert.Empty(MatchRecorder.ClosedLabRounds([1,2]));
        var bytes=JsonSerializer.SerializeToUtf8Bytes(new L12ReportRound[]{new(1,[new(Hp:4),new(Hp:3)]),new(2,[new(),new()])});
        Assert.Equal(4,Assert.Single(MatchRecorder.ClosedLabRounds(bytes)).Sides[0].Hp);
    }
}
