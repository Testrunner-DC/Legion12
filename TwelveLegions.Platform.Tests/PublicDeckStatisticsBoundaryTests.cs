using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PublicDeckStatisticsBoundaryTests
{
    [Theory]
    [InlineData(true, "revoke", "unauthorized")]
    [InlineData(false, "revoke", "unauthorized")]
    [InlineData(true, "exclusions", "read_conflict")]
    [InlineData(false, "exclusions", "read_conflict")]
    public async Task BothReadsDiscardResultsAfterContextChange(bool disasters, string change, string expected)
    {
        await using var fixture = await PublicDeckStatisticsFixture.Start();
        using var cancellation = new CancellationTokenSource();
        var code = fixture.Published.PublicCode;
        var calls = 0;

        async Task ChangeDuringRead(string id, L12StatisticsExclusions exclusions, CancellationToken token)
        {
            Assert.Equal(fixture.Published.Id, id);
            Assert.Equal(cancellation.Token, token);
            Assert.NotNull(exclusions.Matches);
            Assert.NotNull(exclusions.Accounts);
            calls++;
            await Task.Yield();
            fixture.ChangeProcessingContext(change);
        }

        var reads = new L12PublicDeckStatisticsReads(fixture.Store, fixture.Catalog,
            (_, _) => throw new InvalidOperationException("Unexpected details read"),
            async (id, page, size, exclusions, token) =>
            {
                Assert.False(disasters);
                Assert.Equal((2, 17), (page, size));
                await ChangeDuringRead(id, exclusions, token);
                return new(fixture.Now.AddDays(-90), fixture.Now, 90, 5, "available", [], 0, page, size);
            },
            async (id, exclusions, token) =>
            {
                Assert.True(disasters);
                await ChangeDuringRead(id, exclusions, token);
                return new("available", 5, []);
            });

        async Task<(string Status, object? Value)> Read(string? pin)
        {
            if (disasters)
                return await reads.DisastersAsync(code, pin, fixture.Viewer, cancellation.Token);
            return await reads.PageAsync(code, new(2, 17, pin), fixture.Viewer, cancellation.Token);
        }

        var rejected = await Read(new string('a', 64));
        Assert.Equal("read_conflict", rejected.Status);
        Assert.Null(rejected.Value);
        Assert.Equal(0, calls);
        var changed = await Read(null);
        Assert.Equal(expected, changed.Status);
        Assert.Null(changed.Value);
        Assert.Equal(1, calls);
        fixture.Complete();
    }
}
