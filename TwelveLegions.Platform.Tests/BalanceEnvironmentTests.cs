using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class BalanceEnvironmentTests
{
    private const string First = "l12-engine/9c466bfdc16928a7eb55d6b0affd15c94c3e918a/6182d453ffa6504063843f02";
    private const string Second = "l12-engine/51205f89c640ae180f4032b6e04b0fbc2926b3c1/6182d453ffa6504063843f02";
    private const string Group = "env:2026-12-02";

    [Fact]
    public async Task MasterCardsRecomputeSignalsFromRankedSeatsBeforeGroupingAndPaging()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE x(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM x WHERE n<124)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version,season_id)
            SELECT 's'||n,'r',n,'a','b','a','b','2026-10-17T00:00:00Z','2026-10-17T00:10:00Z',
                iif(n<=45 OR n BETWEEN 61 AND 75,0,1),iif(n=121,'tournament','ranked'),0,
                iif(n=122,'old','build'),3,iif(n=123,'other','current') FROM x;
            INSERT INTO match_participants
            SELECT match_id,i,'owner-'||seed||'-'||i,'test','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,i,'main','Signal',2 FROM matches
                CROSS JOIN (SELECT 0 i UNION ALL SELECT 1) WHERE seed<=60;
            INSERT INTO match_deck_cards SELECT match_id,0,'main','Staple',3 FROM matches;
            INSERT INTO match_deck_cards SELECT match_id,1,'main','Other',3 FROM matches;
            WITH RECURSIVE ids(k) AS (VALUES(29) UNION ALL SELECT k+1 FROM ids WHERE k<42)
            INSERT INTO match_deck_cards SELECT match_id,0,'main','A'||k,1 FROM matches CROSS JOIN ids WHERE seed<=k;
            INSERT INTO match_card_fact_compactions(match_id,summary_schema_version,source_fact_count,
                source_fact_max_id,compacted_utc,hand_summary_json)
            SELECT match_id,1,0,0,ended_utc,json_object('v',1,'stage','complete','seats',
                json_array(json_object('Signal',iif(seed<=30,1,256)),json_object('Signal',iif(seed<=30,1,256))))
            FROM matches WHERE seed<=60;
            """);
        var q = new L12CardAnalyticsQuery(MasterId:"master0", MinimumSampleSize:10, SeasonId:"current",
            EffectVersion:"build", ExcludedMatchIds:["s124"]);
        async Task<JsonElement> Slice(L12CardAnalyticsQuery query, string group, int page=1) =>
            JsonSerializer.SerializeToElement(await f.Recorder.ReadBalanceAsync(query,default,new(),false,group,page));
        var all = await Slice(q with {MasterId=null},"agree");
        Assert.Equal(240,all.GetProperty("EligibleSamples").GetInt64());
        Assert.Equal(0,all.GetProperty("Total").GetInt32());
        var positive = await Slice(q,"agree");
        Assert.Equal("master0",positive.GetProperty("MasterId").GetString());
        Assert.Equal(120,positive.GetProperty("EligibleSamples").GetInt64());
        var card = Assert.Single(positive.GetProperty("Items").EnumerateArray());
        Assert.Equal("Signal",card.GetProperty("CardId").GetString());
        Assert.Equal(60,card.GetProperty("SampleSize").GetInt64());
        Assert.Equal(60,card.GetProperty("Compared").GetInt64());
        Assert.Equal(.25,card.GetProperty("ComparisonWinRate").GetDouble());
        Assert.Equal(.5,card.GetProperty("Delta").GetDouble());
        Assert.Equal(1d,card.GetProperty("GihWinRate").GetDouble());
        Assert.Equal(.5,card.GetProperty("GnsWinRate").GetDouble());
        Assert.Equal(2,card.GetProperty("Priority").GetInt32());
        var negative = await Slice(q with { MasterId="master1" },"hand-low");
        Assert.Equal(-.5,Assert.Single(negative.GetProperty("Items").EnumerateArray()).GetProperty("Delta").GetDouble());
        Assert.Equal(0,(await Slice(q with { MinimumSampleSize=31 },"agree")).GetProperty("Total").GetInt32());
        Assert.Equal(0,(await Slice(q with { MasterId="missing" },"all")).GetProperty("EligibleSamples").GetInt64());
        var common = Assert.Single((await Slice(q,"common")).GetProperty("Items").EnumerateArray());
        Assert.Equal("Staple",common.GetProperty("CardId").GetString());
        Assert.Equal(JsonValueKind.Null,common.GetProperty("Delta").ValueKind);
        var sorted = q with {Sort="samples",Direction="asc"};
        Assert.Equal(14,(await Slice(sorted,"alerts")).GetProperty("Total").GetInt32());
        Assert.Equal("A42",(await Slice(sorted,"alerts",2)).GetProperty("Items")[0].GetProperty("CardId").GetString());
        Assert.Equal("Signal",(await Slice(sorted with {Direction="desc"},"alerts")).GetProperty("Items")[0].GetProperty("CardId").GetString());
        await Assert.ThrowsAsync<ArgumentException>(()=>f.Recorder.ReadBalanceAsync(q,default,new(),false));
        await Assert.ThrowsAsync<ArgumentException>(()=>f.Recorder.ReadBalanceAsync(q,default,new(),true,"all",1,"global"));
        await Assert.ThrowsAsync<ArgumentException>(()=>Slice(q,"research"));
    }

    [Fact]
    public async Task GlobalSortPrecedesPagingAndKeepsUnreportableRatesLast()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE numbered(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM numbered WHERE n<46)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'sort-'||n,'r',n,'a','b','a','b',
                printf('2026-10-15T16:00:%02d.0000000+00:00',n),'2026-10-15T17:00:00Z',
                iif(n<=30,1,0),'ranked',0,'sort',2 FROM numbered;
            INSERT INTO match_participants
            SELECT match_id,i,'account-'||seed||'-'||i,'name','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            WITH RECURSIVE ids(k) AS (VALUES(28) UNION ALL SELECT k+1 FROM ids WHERE k<46)
            INSERT INTO match_deck_cards SELECT match_id,0,'main','A'||k,1 FROM matches CROSS JOIN ids WHERE seed<=k;
            INSERT INTO match_deck_cards SELECT match_id,1,'main','B',1 FROM matches;
            """);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize:1, EffectVersion:"sort");
        async Task<string[]> Ids(string sort, string direction, int page)
        {
            var result = await f.Recorder.ReadBalanceAsync(q with {Sort=sort,Direction=direction},
                default,new(),false,"all",page);
            return JsonSerializer.SerializeToElement(result).GetProperty("Items").EnumerateArray()
                .Select(x=>x.GetProperty("CardId").GetString()!).ToArray();
        }
        var first = await Ids("samples","asc",1);
        var last = await Ids("samples","asc",2);
        Assert.Equal(12,first.Length);
        Assert.Equal(8,last.Length);
        Assert.Equal(20,first.Concat(last).Distinct().Count());
        Assert.Equal("A28",first.First());
        Assert.Equal("A40",last.First());
        Assert.Equal("A30",(await Ids("win-rate","asc",1)).First());
        Assert.Equal("B",(await Ids("win-rate","desc",1)).First());
        foreach (var direction in new[]{"asc","desc"})
            Assert.Equal(new[]{"A29","A28"},(await Ids("win-rate",direction,2)).TakeLast(2));
        Assert.Equal(first,await Ids("samples","asc",1));
        var cards = await f.Recorder.ListCardAnalyticsAsync(q with {Sort="coverage",Direction="asc"},default,new());
        Assert.Equal("A28",cards.Items.First().CardId);
        var variants = q with {MasterId="master0", Direction="asc"};
        var a = await f.Recorder.ReadMasterStudyAsync(variants,null,null,null,default,new());
        var b = await f.Recorder.ReadMasterStudyAsync(variants with {Page=2},null,null,null,default,new());
        Assert.Equal(19,a.DeckCount);
        Assert.Equal(19,a.Variants.Concat(b.Variants).Select(x=>x.Signature).Distinct().Count());
        Assert.Equal(28,b.Variants.Last().Samples);
    }

    [Fact]
    public void ReleaseReviewIsOptionalPinnedPoolConsistentAndAtomic()
    {
        var a = $"l12-engine/{new string('a',40)}/6182d453ffa6504063843f02";
        var b = $"l12-engine/{new string('b',40)}/6182d453ffa6504063843f02";
        var c = $"l12-engine/{new string('c',40)}/6182d453ffa6504063843f02";
        var d = $"l12-engine/{new string('d',40)}/6182d453ffa6504063843f02";
        var key = "env:next-1";
        string Pair(string name, string x, string y) =>
            JsonSerializer.Serialize(new Dictionary<string,string[]> { [name]=[x,y] });
        var pair = Pair(key,a,b);
        var valid = BalanceEnvironments.ReviewedGroups(pair);
        Assert.Equal(new[]{a,b},valid[key]);
        Assert.Equal(new[]{First,Second},valid[Group]);
        foreach (var invalid in new[] { null, "{", "[]", new string(' ',8193)+"x", Pair("all",a,b),
            Pair(key,a,a), Pair(key,a,First), Pair(key,a,b+"0"), Pair(key,a,b[..^1]+"0"),
            Pair(Group,a,b), pair[..^1]+","+Pair(key,c,d)[1..], pair[..^1]+","+Pair("env:other",c,b)[1..] })
        {
            var safe = BalanceEnvironments.ReviewedGroups(invalid);
            Assert.Single(safe);
            Assert.Equal(new[]{First,Second},safe[Group]);
        }
    }

    [Fact]
    public async Task DirectoryAndReviewedGroupRespectExactIdentitiesExclusionsAndAllVersions()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute($"""
            WITH RECURSIVE numbered(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM numbered WHERE n<16)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'version-'||n,'r',n,'a','b','a','b',
                printf('2026-10-15T16:00:%02d.0000000+00:00',n),'2026-10-15T17:00:00Z',0,
                iif(n=16,'friendly','ranked'),0,
                CASE n WHEN 1 THEN '{First}' WHEN 2 THEN '{Second}' WHEN 3 THEN '{First}0'
                    WHEN 15 THEN '{First}' ELSE 'build-'||n END,2 FROM numbered;
            INSERT INTO match_participants
            SELECT match_id,i,'account-'||seed||'-'||i,'name','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','A',1 FROM match_participants;
            """);
        var q = new L12CardAnalyticsQuery(MinimumSampleSize:1, ExcludedMatchIds:["version-15"],
            ExcludedAccountIds:["account-14-0"], EffectVersion:Group);
        async Task<JsonElement> Summary(L12CardAnalyticsQuery scope, string? group = null, int page = 1) =>
            JsonSerializer.SerializeToElement(await f.Recorder.ReadBalanceAsync(scope,default,new(),false,group,page));
        var reviewed = await Summary(q);
        Assert.Equal(2,reviewed.GetProperty("Environment").GetProperty("Matches").GetInt32());
        Assert.Equal(Group,reviewed.GetProperty("VersionScope").GetProperty("AppliedEffectVersion").GetString());
        Assert.Equal(2,reviewed.GetProperty("VersionScope").GetProperty("Environment").GetProperty("Versions").GetInt32());
        var excluded = await Summary(q with { EffectVersion = First });
        Assert.Equal(1,excluded.GetProperty("Environment").GetProperty("Matches").GetInt32());
        var all = await Summary(q with { EffectVersion = f.Recorder.ResolveAnalyticsEffectVersion("all") });
        Assert.Equal(13,all.GetProperty("Environment").GetProperty("Matches").GetInt32());
        Assert.Equal(JsonValueKind.Null,all.GetProperty("VersionScope").GetProperty("AppliedEffectVersion").ValueKind);
        var page = await Summary(q,"versions",2);
        Assert.Equal(13,page.GetProperty("Total").GetInt32());
        Assert.Equal(3,page.GetProperty("Items").GetArrayLength());
        var rows = page.GetProperty("Items").EnumerateArray().ToArray();
        Assert.Equal(First+"0",rows[0].GetProperty("Environment").GetString());
        Assert.Equal(Group,rows[1].GetProperty("Environment").GetString());
        Assert.Equal(Group,rows[2].GetProperty("Environment").GetString());
        Assert.DoesNotContain("account-",page.GetRawText());
        var filtered = await Summary(q with { ExcludeOutcomes="unknown" },"versions");
        Assert.Equal(0,filtered.GetProperty("Total").GetInt32());
        await Assert.ThrowsAsync<ArgumentException>(() => Summary(q with { EffectVersion = "env:unreviewed" }));
        await Assert.ThrowsAsync<ArgumentException>(() => Summary(q, "versions", 3));
    }

    [Fact]
    public async Task LatestFallsBackOnlyOnTheAutomaticWindowAndPinsDrilldowns()
    {
        await using var f = await DisasterFactFixture.Create("ranked");
        await f.Prepare();
        await f.End();
        var platform = new L12PlatformStore(Path.Combine(f.Root,"platform.json"),f.Catalog.PresetDecks,
            officialCards:f.Catalog.Cards,officialAlternateArts:f.Catalog.OfficialAlternateArts);
        var recorder = f.Recorder;
        var slot = MatchRecorder.BalanceSlot(f.Now);
        var end = slot.AddHours(-5);
        var q = new L12CardAnalyticsQuery(FromUtc:end.AddDays(-7),ToUtc:end, MinimumSampleSize:10,
            ExcludedAccountIds:[],ExcludedMatchIds:[], EffectVersion:recorder.ResolveAnalyticsEffectVersion("environment"));
        await f.Execute($"UPDATE matches SET started_utc='{end.AddDays(-7):O}',effect_version='{First}'");
        await recorder.PrepareBalanceWindowsAsync(platform,f.Now,default);
        var frozen = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(q,default,new(),true,latest:true));
        Assert.Equal("2026-10-16",frozen.GetProperty("Through").GetString());
        Assert.Equal(q.EffectVersion,frozen.GetProperty("FallbackFrom").GetString());
        Assert.Equal(Group,frozen.GetProperty("VersionScope").GetProperty("AppliedEffectVersion").GetString());
        Assert.Equal(1,frozen.GetProperty("Environment").GetProperty("Matches").GetInt32());
        var stamp = frozen.GetProperty("Snapshot").GetString();
        var pinned = q with { EffectVersion=Group };
        var slice = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(pinned,default,new(),true,"all",1,stamp));
        Assert.Equal(stamp,slice.GetProperty("Snapshot").GetString());
        await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
            recorder.ReadBalanceAsync(q,default,new(),true,"all",1,stamp));
        await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
            recorder.ReadBalanceAsync(pinned with {ExcludedMatchIds=["extra"]},default,new(),true,"all",1,stamp));
        await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(() =>
            recorder.ReadBalanceAsync(pinned with {MinimumSampleSize=20},default,new(),true,"all",1,stamp));
        var exact = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(q,default,new(),false));
        Assert.Equal(0,exact.GetProperty("Environment").GetProperty("Matches").GetInt32());
        var next = JsonSerializer.SerializeToElement(await recorder.ReadBalanceAsync(pinned with
            {FromUtc=end.AddDays(-6),ToUtc=end.AddDays(1)},default,new(),false));
        Assert.Equal(0,next.GetProperty("Environment").GetProperty("Matches").GetInt32());
    }
}
