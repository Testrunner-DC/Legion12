using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class RankingReadTests
{
    [Theory]
    [InlineData(19999, null, false)]
    [InlineData(20000, null, true)]
    [InlineData(20000, -1, false)]
    [InlineData(20000, 0, true)]
    [InlineData(20000, 1, true)]
    public void CandidateCapRequiresStrictCoverageByRecordedStart(int count, int? ticks, bool limited)
    {
        var now = DateTimeOffset.UnixEpoch.AddYears(50);
        var started = ticks.HasValue ? now.AddDays(-7).AddTicks(ticks.Value).ToString("O") : "invalid";
        var match = new L12RankingMatch("m", "p0", "p1", started, now.ToString("O"), 0, "a", "b", 0);
        var rows = Enumerable.Repeat(match, count).ToArray();
        var window = L12RankingWindow.Measure("7d", now, rows);
        Assert.Equal(limited, window.IsLimited(true));
        Assert.True(window.IsLimited(false));
        Assert.False(L12RankingWindow.Measure("season", now, rows).IsLimited(false));
    }

    [Fact]
    public async Task OnlyRollingRangesCheckRawCoverageAndUseOneObservationPerRead()
    {
        await using var fixture = await PublicDeckStatisticsFixture.Start();
        var starts = new List<DateTimeOffset>();
        int observations = 0;
        var reads = new L12RankingReads(fixture.Store, limit =>
        {
            Assert.Equal(20_000, limit);
            return Task.FromResult<IReadOnlyList<L12RankingMatch>>([]);
        }, start =>
        {
            starts.Add(start);
            return Task.FromResult(false);
        }, () => { observations++; return fixture.Now; });
        foreach (var range in new string?[] { null, "season", "other", "7d", "30d" })
        {
            var result = await reads.ReadAsync(null, range, fixture.Owner.Id);
            Assert.Equal(range is "7d" or "30d", result.RangeLimited);
            if (!result.RangeLimited) continue;
            Assert.Empty(result.Players);
            Assert.Empty(result.Analytics.Masters);
            Assert.Empty(result.Analytics.Matchups);
        }
        Assert.Equal(5, observations);
        Assert.Equal(new[] { fixture.Now.AddDays(-7), fixture.Now.AddDays(-30) }, starts);
        using var json = JsonDocument.Parse(await fixture.Client.GetStringAsync("/api/rankings?range=7d"));
        Assert.Equal(JsonValueKind.Array, json.RootElement.GetProperty("players").ValueKind);
        Assert.Equal("7d", json.RootElement.GetProperty("analytics").GetProperty("range").GetString());
        Assert.False(json.RootElement.GetProperty("rangeLimited").GetBoolean());
        fixture.Complete();
    }
}
