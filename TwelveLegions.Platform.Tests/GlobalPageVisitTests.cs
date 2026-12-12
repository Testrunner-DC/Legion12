using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class GlobalPageVisitTests
{
    [Theory]
    [InlineData(199)]
    [InlineData(200)]
    [InlineData(201)]
    public async Task RankOnlyAfterCombiningEverySubpath(int count)
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        await f.Execute($"""
            WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<{count})
            INSERT INTO analytics_page_views SELECT '2026-10-17','/cards/'||i,1,'2026' FROM n;
            INSERT INTO analytics_page_visitors SELECT activity_day,path,'private-member','2026' FROM analytics_page_views;
            INSERT INTO analytics_page_views VALUES ('2026-10-17','/news',200,'2026');
            """);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(new(2026,10,17), new(2026,10,17), []);
        Assert.Equal(count+200, Assert.Single(report.Days).PageViews);
        Assert.Equal(count+200, report.PageViews.Sum(x => x.Views));
        Assert.Equal(count >= 200 ? "cards" : "news", report.PageViews[0].Key);
        Assert.Equal(1, report.PageViews.Single(x => x.Key == "cards").UniqueVisitors);
        Assert.Null(report.PageViews.Single(x => x.Key == "news").UniqueVisitors);
        Assert.DoesNotContain("private-member", JsonSerializer.Serialize(report));
        Assert.DoesNotContain("/cards/", JsonSerializer.Serialize(report));
    }

    [Fact]
    public async Task NativeActivityCountsAnonymousAndDeduplicatesAccountsAcrossAliasesAndDays()
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        var r = f.Recorder;
        await r.RecordSiteActivityAsync("x", "/rooms/a", 1);
        await r.RecordSiteActivityAsync("x", "/game/b?private=yes", 1);
        await r.RecordSiteActivityAsync("x", "/news", 1);
        await r.RecordSiteActivityAsync(null, "/rules", 1);
        f.Now = f.Now.AddDays(1);
        await r.RecordSiteActivityAsync("x", "/battle", 1);
        await r.RecordSiteActivityAsync("y", "/rooms/c", 2);
        await r.RecordSiteActivityAsync(null, "/game", 2);
        var report = await r.ReadGlobalAnalyticsAsync(new(2026,10,17), new(2026,10,18), []);
        Assert.Equal("primary-account-v1", report.PageVisitMethod);
        Assert.Equal(7, report.Days.Sum(d => d.PageViews));
        Assert.Equal(1, report.Days[0].UniqueVisitors);
        Assert.Equal(2, report.Days[1].UniqueVisitors);
        Assert.Equal(5, report.PageViews[0].Views);
        Assert.Equal(2, report.PageViews[0].UniqueVisitors);
        Assert.Equal(1, report.PageViews.Single(p => p.Key == "news").UniqueVisitors);
        Assert.Null(report.PageViews.Single(p => p.Key == "rules").UniqueVisitors);
        var first = await r.ReadGlobalAnalyticsAsync(new(2026,10,17), new(2026,10,17), []);
        Assert.Equal(1, first.PageViews[0].UniqueVisitors);
        var empty = await r.ReadGlobalAnalyticsAsync(new(2026,10,16), new(2026,10,16), []);
        Assert.Null(Assert.Single(empty.Days).UniqueVisitors);
        Assert.Empty(empty.PageViews);
    }
}
