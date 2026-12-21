using System.Text.Json;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
using System.Diagnostics;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class BalancePeakTests(ITestOutputHelper output)
{
    [Fact]
    public async Task FinishedWindowCoalescesButCannotCrossExclusionsCorrectionsOrLiveReads()
    {
        await using var f = new DisasterFactFixture("ranked");
        await f.Recorder.InitializeAsync();
        await f.Execute("""
            WITH RECURSIVE nums(n) AS (VALUES(1) UNION ALL SELECT n+1 FROM nums WHERE n<500)
            INSERT INTO matches(match_id,room_code,seed,player_0,player_1,deck_0,deck_1,
                started_utc,ended_utc,winner,mode_id,first_player,effect_version,analytics_version)
            SELECT 'm'||n,'r',n,'a','b','a','b','2026-10-15T16:00:00.0000000+00:00','2026-10-15T17:00:00Z',
                n%2,'ranked',0,iif(n%2=0,'a','b'),2 FROM nums;
            INSERT INTO match_participants
            SELECT match_id,i,'account-'||(seed%20)||'-'||i,'name','master'||i,'m','d','exact'
            FROM matches CROSS JOIN (SELECT 0 i UNION ALL SELECT 1);
            WITH RECURSIVE ids(k) AS (VALUES(1) UNION ALL SELECT k+1 FROM ids WHERE k<20)
            INSERT INTO match_deck_cards SELECT match_id,player_index,'main','A'||k,2 FROM match_participants CROSS JOIN ids;
            """);
        var end=DateTimeOffset.Parse("2026-10-16T16:00:00Z");
        var q=new L12CardAnalyticsQuery(MinimumSampleSize:10,FromUtc:end.AddDays(-7),ToUtc:end);
        async Task<JsonElement> Read(L12CardAnalyticsQuery query,CardAnalyticsRequestTiming timing,bool closed=true)
            => JsonSerializer.SerializeToElement(await f.Recorder.ReadBalanceAsync(query,default,timing,false,closed:closed));
        var reads=await Task.WhenAll(Enumerable.Range(0,6).Select(_=>Read(q,new())));
        var stamp=Assert.Single(reads.Select(r=>r.GetProperty("Snapshot").GetString()).Distinct());
        Assert.Equal(500,reads[0].GetProperty("Environment").GetProperty("Matches").GetInt32());
        f.Recorder.InvalidateLiveAnalyticsCache();
        var hit=new CardAnalyticsRequestTiming();
        var same=await Read(q,hit);
        Assert.True(hit.CacheHit);
        Assert.Equal(stamp,same.GetProperty("Snapshot").GetString());
        var slice=await f.Recorder.ReadBalanceAsync(q,default,new(),false,"all",1,stamp,closed:true);
        Assert.Equal(stamp,JsonSerializer.SerializeToElement(slice).GetProperty("Snapshot").GetString());
        // An unrelated live settlement between clicks used to invalidate the entire range.
        // Compare the same records and DTO serialization on both paths; no timing assertions.
        for(int i=0;i<3;i++)
        {
            f.Recorder.InvalidateLiveAnalyticsCache();
            var timer=Stopwatch.StartNew();
            var live=await Read(q,new(),false);
            var elapsed=timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            var reused=await Read(q,new());
            output.WriteLine("500 matches / 20000 inclusions, live {0:F2} ms, reused {1:F2} ms",elapsed,timer.Elapsed.TotalMilliseconds);
            Assert.NotEqual(stamp,live.GetProperty("Snapshot").GetString());
            Assert.Equal(stamp,reused.GetProperty("Snapshot").GetString());
            foreach(var key in new[]{"Environment","Masters","Matchups","Cards","Quality","Daily","Outcomes","VersionScope"})
                Assert.Equal(live.GetProperty(key).GetRawText(),reused.GetProperty(key).GetRawText());
        }
        var restricted=await Read(q with {ExcludedMatchIds=["m2"]},new());
        Assert.Equal(499,restricted.GetProperty("Environment").GetProperty("Matches").GetInt32());
        await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(()=>f.Recorder.ReadBalanceAsync(q,default,new(),false,"all",1,stamp,closed:true));
        f.Recorder.InvalidateAnalyticsCache();
        var cold=new CardAnalyticsRequestTiming();
        Assert.NotEqual(stamp,(await Read(q,cold)).GetProperty("Snapshot").GetString());
        Assert.False(cold.CacheHit);
        await Assert.ThrowsAsync<ArgumentException>(()=>Read(q with {EffectVersion="a"},new()));
        await Assert.ThrowsAsync<ArgumentException>(()=>Read(q with {ToUtc=end.AddHours(1)},new()));
    }

    [Fact]
    public void AuditWaitUsesTheRemainingRequestBudget()
    {
        Assert.Equal(TimeSpan.FromSeconds(3),CardAnalyticsRequestTiming.RemainingAuditWait(TimeSpan.Zero));
        Assert.Equal(TimeSpan.FromMilliseconds(500),CardAnalyticsRequestTiming.RemainingAuditWait(TimeSpan.FromSeconds(7)));
        Assert.Equal(TimeSpan.Zero,CardAnalyticsRequestTiming.RemainingAuditWait(TimeSpan.FromSeconds(8)));
    }

    [Fact]
    public async Task SimultaneousReadersQueueWithoutDroppingAuditsAndCancellationSkipsAppend()
    {
        using var f=new RankedIdentityFixture();
        var reached=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release=new ManualResetEventSlim();
        int attempts=0;
        f.Store.StorageFailureInjector=stage=>{
            if (stage!="before-read-audit-attempt" || Interlocked.Increment(ref attempts)!=1) return;
            reached.SetResult();
            if(!release.Wait(TimeSpan.FromSeconds(5)))throw new TimeoutException();
        };
        Task Read(int n,CancellationToken token=default)=>f.Store.RecordAnalyticsReadAsync(f.Admin,
            L12Permission.AdminAnalyticsRead,"read-card-balance","test-"+n,new("fixture-"+n,"admin.analytics.read"),token,new());
        var first=Task.Run(()=>Read(0));
        try
        {
            await reached.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cts=new CancellationTokenSource();
            var cancelled=Read(1,cts.Token);
            cts.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(()=>cancelled);
            var pending=Enumerable.Range(2,15).Select(n=>Read(n)).ToArray();
            Assert.Equal(1,attempts);
            var full=await Assert.ThrowsAsync<CardAnalyticsUnavailableException>(()=>Read(17));
            Assert.Equal("analytics_busy",full.Code);
            release.Set();
            await Task.WhenAll(pending.Append(first));
            Assert.Equal(16,attempts);
            var rows=f.Store.AdminAudit(category:"analytics").Where(r=>r.Target.StartsWith("test-")).ToArray();
            Assert.Equal(16,rows.Select(r=>r.Target).Distinct().Count());
            Assert.DoesNotContain(rows,r=>r.Target=="test-1");
        }
        finally {release.Set();f.Store.StorageFailureInjector=null;}
    }
}
