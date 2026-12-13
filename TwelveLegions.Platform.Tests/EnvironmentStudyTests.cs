using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class EnvironmentStudyTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset End = DateTimeOffset.Parse("2026-09-08T00:00:00Z");
    private static readonly L12CardAnalyticsQuery Window = new(FromUtc: End.AddDays(-7), ToUtc: End);

    private static async Task Seed(DisasterFactFixture f, int count)
    {
        await f.Recorder.InitializeAsync();
        await f.Execute($"""
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<{count})
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,started_utc,ended_utc,
                winner,mode_id,first_player,effect_version,analytics_version,season_id,rules_version)
            SELECT 'm'||i,'f',1,'a','b','A','B',printf('2026-09-%02dT01:30:00.0000000+00:00',1+i%7),
                printf('2026-09-%02dT01:%02d:00.0000000+00:00',1+i%7,30+i%3+1),0,'ranked',0,
                'l12-engine/build-1/same-pool',2,'s','r' FROM n;
            INSERT INTO match_participants
            SELECT match_id,i,'account-'||i,'test',CASE WHEN i=0 OR match_id='m1' THEN 'M' ELSE 'N' END,'m','d','exact'
                FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','A',1 FROM match_participants;
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','B',2 FROM match_participants
                WHERE match_id='m1';
            """);
    }

    [Fact]
    public async Task UnknownInitiativeMissingAccountOneSidedMirrorAndAggregationAreIndependent()
    {
        await using var f = new DisasterFactFixture("ranked");
        await Seed(f, 6);
        await f.Execute("""
            UPDATE matches SET mode_id='friendly' WHERE match_id='m4';
            UPDATE matches SET mode_id='tournament' WHERE match_id='m5';
            UPDATE matches SET first_player=NULL WHERE match_id='m2';
            UPDATE match_participants SET account_id=' ' WHERE match_id='m1' AND player_index=1;
            DELETE FROM match_deck_cards WHERE match_id='m2' AND player_index=1;
            INSERT INTO match_card_facts(match_id,fact_key,command_sequence,revision,round,turn,phase,occurred_utc,kind,player_index,card_id,coverage)
            VALUES ('m1','first',1,1,1,3,'x','t','play',0,'A','exact'),
                   ('m1','second',2,1,1,1,'x','t','play',0,'A','inferred');
            """);
        var query = Window with { ExcludedMatchIds=["m6"] };
        var masters = await f.Recorder.ReadMasterAnalyticsAsync(query);
        var env = masters.Environment!;
        Assert.Equal(3, env.Matches);
        Assert.Equal(5, env.Samples);
        Assert.Equal(4, env.KnownPlayerSamples);
        Assert.Equal(2, env.DistinctPlayers);
        Assert.Equal(120d, env.AverageSeconds);
        Assert.Equal(2, env.FirstSamples);
        Assert.Equal(2, env.FirstWins);
        Assert.Equal(2, env.SecondSamples);
        Assert.Equal(0, env.SecondWins);
        var m = masters.Items.Single(i => i.MasterId=="M");
        Assert.Equal(1, m.DistinctPlayers);
        Assert.Equal(3, m.TopPlayerSamples);
        Assert.Equal(3, m.KnownPlayerSamples);
        var previous = await f.Recorder.ReadPreviousEnvironmentAsync(query, default, new());
        Assert.Equal(env, previous.Environment);
        Assert.Equal(5, previous.Shares.Sum(i => i.ParticipantSamples));
        var study = await f.Recorder.ReadMasterStudyAsync(query with { MasterId="M" }, "A", "B", null, default, new());
        Assert.Equal(2, study.DeckCount);
        Assert.Equal(4, study.Variants.Sum(d => d.Samples));
        Assert.Equal(4, study.All.Samples);
        Assert.Equal(1d, study.All.PlayerRate);
        Assert.Equal(2, study.Opponents.Single(x => x.Key=="非镜像").Samples);
        Assert.Equal("未知", Assert.Single(study.Tiers).Key);
        var group = study.Combinations.Single(x => x.Key=="AB");
        Assert.Equal(2, group.Samples);
        Assert.Equal(1, group.Plays);
        Assert.Equal(3d, group.FirstPlayTurn);
        Assert.Equal(1d, group.FirstPlayRound);
        Assert.Equal(1, group.RoundSamples);
        Assert.DoesNotContain("account-0", JsonSerializer.Serialize(study));
        await Assert.ThrowsAsync<ArgumentException>(() => f.Recorder.ReadPreviousEnvironmentAsync(
            query with { ToUtc=End.AddHours(1) }, default, new()));
        await Assert.ThrowsAsync<ArgumentException>(() => f.Recorder.ReadMasterStudyAsync(
            query with { MasterId="M" }, "A", "A", null, default, new()));
    }

    [Fact]
    public async Task SummaryProjectionIsReadOnlyAndBoundedAtTenThousandGames()
    {
        await using var f = new DisasterFactFixture("ranked");
        await Seed(f, 10000);
        long Size(string file) => File.Exists(file) ? new FileInfo(file).Length : 0;
        var before = Size(f.Database);
        var wal = Size(f.Database+"-wal");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var allocated = GC.GetTotalAllocatedBytes();
        var cpu = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
        var previous = await f.Recorder.ReadPreviousEnvironmentAsync(Window, default, new());
        var bytes = GC.GetTotalAllocatedBytes() - allocated;
        var response = JsonSerializer.SerializeToUtf8Bytes(previous).Length;
        output.WriteLine($"10000 games {watch.ElapsedMilliseconds} ms, process CPU {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime-cpu).TotalMilliseconds} ms, allocated {bytes} B, response {response} B, db {before}->{Size(f.Database)}, wal {wal}->{Size(f.Database+"-wal")}");
        Assert.Equal(10000, previous.Environment.Matches);
        Assert.Equal(20000, previous.Environment.Samples);
        Assert.Equal(7, previous.Environment.ActiveDays);
        Assert.True(response < 32768);
        Assert.Equal(before, Size(f.Database));
        Assert.True(Size(f.Database+"-wal") <= wal);
    }
}
