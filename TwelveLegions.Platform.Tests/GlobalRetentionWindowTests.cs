using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class GlobalRetentionWindowTests
{
    [Fact]
    public async Task SingleHistoricalDayUsesTwoDifferentCohortsAndOnlyTheExactReturnDates()
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        var start = f.Now;
        var day = new DateOnly(2026, 10, 17);
        var accounts = new[] {
            new L12AccountView("a", "one", "player", start, true),
            new L12AccountView("b", "two", "player", start.AddMinutes(5), true),
            new L12AccountView("c", "three", "player", start.AddHours(10), true),
            new L12AccountView("old", "old", "player", start.AddDays(-2), true),
        };
        await f.Recorder.RecordSiteActivityAsync("a", "/cards/one", 1);
        await f.Recorder.RecordSiteActivityAsync("a", "/cards/two", 1);
        await f.Recorder.RecordSiteActivityAsync("old", null, 2);
        f.Now = start.AddDays(1);
        await f.Recorder.RecordSiteActivityAsync("a", "/news", 9);
        await f.Recorder.RecordSiteActivityAsync("b", "/news", 9);
        await f.Recorder.RecordSiteActivityAsync("b", "/news", 9);
        f.Now = start.AddDays(6);
        await f.Recorder.RecordSiteActivityAsync("a", "/news", 3);
        f.Now = start.AddDays(7);
        await f.Recorder.RecordSiteActivityAsync("old", "/news", 4);
        f.Now = start.AddDays(8).AddTicks(-1);
        var pending = await f.Recorder.ReadGlobalAnalyticsAsync(day, day, accounts);
        Assert.Equal("2026-10-23", pending.RetentionThrough);
        Assert.Null(Assert.Single(pending.Retention!).Day7Retained);
        Assert.Null(Assert.Single(pending.RegistrationRetention!).Day7Rate);
        f.Now = start.AddDays(8);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(day, day, accounts);
        var d = Assert.Single(report.Days);
        Assert.Equal(2, d.DailyActiveUsers);
        Assert.Equal(2, d.PageViews);
        Assert.Equal(2, d.PeakOnline);
        Assert.Equal("cards", Assert.Single(report.PageViews).Key);
        Assert.Equal(new L12GlobalRetentionDay("2026-10-17", 2, 1, 50, 1, 50), Assert.Single(report.Retention!));
        Assert.Equal(new L12GlobalRetentionDay("2026-10-17", 3, 2, 66.7, 0, 0), Assert.Single(report.RegistrationRetention!));
        var withoutRemoved = await f.Recorder.ReadGlobalAnalyticsAsync(day, day, accounts[..1]);
        Assert.Equal(1, Assert.Single(withoutRemoved.RegistrationRetention!).Cohort);
        Assert.Equal(2, Assert.Single(withoutRemoved.Retention!).Cohort);
        var longer = await f.Recorder.ReadGlobalAnalyticsAsync(day, day.AddDays(7), accounts);
        Assert.Equal(report.Retention!.Single(), longer.Retention!.First());
        Assert.Equal(report.RegistrationRetention!.Single(), longer.RegistrationRetention!.First());
    }

    [Fact]
    public async Task NoActivityRecordsCannotStandForZeroReturnsAndNoAccountIsDisclosed()
    {
        await using var f = new DisasterFactFixture();
        await f.Recorder.InitializeAsync();
        var q = new DateOnly(2026, 10, 17);
        var created = f.Now;
        await f.Recorder.RecordSiteActivityAsync("private-a", null, 2);
        f.Now = created.AddDays(1);
        await f.Recorder.RecordSiteActivityAsync(null, "/news", 2);
        f.Now = created.AddDays(7);
        await f.Recorder.RecordSiteActivityAsync("private-other", null, 3);
        f.Now = created.AddDays(8);
        var report = await f.Recorder.ReadGlobalAnalyticsAsync(q, q, []);
        var row = Assert.Single(report.Retention!);
        Assert.Null(row.NextDayRetained);
        Assert.Null(row.NextDayRate);
        Assert.Equal(0, row.Day7Rate);
        Assert.Empty(report.RegistrationRetention!);
        Assert.DoesNotContain("private-", JsonSerializer.Serialize(report));
        var dormant = await f.Recorder.ReadGlobalAnalyticsAsync(q.AddDays(1), q.AddDays(1),
            [new L12AccountView("inactive", "fixture", "player", created.AddDays(1), true)]);
        Assert.Empty(dormant.Retention!);
        Assert.Null(Assert.Single(dormant.RegistrationRetention!).NextDayRate);
    }
}
