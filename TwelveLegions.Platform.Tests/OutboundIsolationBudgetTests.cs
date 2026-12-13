using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

public sealed class OutboundIsolationBudgetTests
{
    private static L12QueuedPayload Packet(int bytes) => new(new byte[bytes], true, false);

    [Fact]
    public async Task BlockedObserverCannotDelayPlayersOrMergeAcrossReliableFrames()
    {
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var received = new List<int>();
        await using var slow = new L12OutboundConnection(async (payload, token) =>
        {
            ready.TrySetResult();
            await release.Task.WaitAsync(token);
            received.Add(((L12QueuedPayload)payload).FullPayload.Length);
        });
        var first = new List<object>();
        var second = new List<object>();
        await using var a = new L12OutboundConnection((value, _) => { first.Add(value); return Task.CompletedTask; });
        await using var b = new L12OutboundConnection((value, _) => { second.Add(value); return Task.CompletedTask; });
        Assert.True(slow.TryEnqueue(Packet(1)));
        await ready.Task.WaitAsync(time.Token);
        for (var i = 1; i <= 100; i++) Assert.True(slow.TryEnqueue(Packet(i * 1024), true));
        Assert.Equal(99, slow.MergedCount);
        Assert.True(slow.TryEnqueue(Packet(20))); // referee receipt
        Assert.True(slow.TryEnqueue(Packet(4096), true));
        Assert.True(slow.TryEnqueue(Packet(32), true));
        Assert.True(slow.TryEnqueue(Packet(21))); // refusal
        Assert.True(slow.TryEnqueue(Packet(22))); // prompt
        Assert.True(slow.TryEnqueue(Packet(23))); // game over
        Assert.Equal((102518L, 106516L), slow.QueuedWireBytes);
        object[] critical = ["ack", "rejected", "prompt", "terminal"];
        foreach (var frame in critical)
            Assert.All(await Task.WhenAll(a.EnqueueAndWaitAsync(frame, time.Token),
                b.EnqueueAndWaitAsync(frame, time.Token)), sent => Assert.True(sent));
        Assert.Equal(critical, first);
        Assert.Equal(critical, second);
        Assert.Empty(received);
        release.TrySetResult();
        await slow.CompleteAsync().WaitAsync(time.Token);
        Assert.Equal(new[] { 1, 102400, 20, 32, 21, 22, 23 }, received);
        Assert.Equal((0L, 106516L), slow.QueuedWireBytes);
    }

    [Fact]
    public async Task EvictionAndShutdownReleaseOnlyWaitingBytes()
    {
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var lane = new L12OutboundConnection(async (_, token) =>
        {
            ready.TrySetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
        });
        Assert.True(lane.TryEnqueue(Packet(1)));
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(lane.TryEnqueue(Packet(500), true));
        var limit = L12OutboundConnection.MaximumQueuedMessages;
        for (var i = 1; i < limit; i++) Assert.True(lane.TryEnqueue(Packet(1)));
        Assert.True(lane.TryEnqueue(Packet(10)));
        Assert.False(lane.TryEnqueue(Packet(11)));
        Assert.Equal((limit + 9L, limit + 499L), lane.QueuedWireBytes);
        await lane.CompleteAsync(drain: false);
        Assert.Equal((0L, limit + 499L), lane.QueuedWireBytes);
    }

    [Fact]
    public async Task SendTimeoutClosesOnlyThisQueueAndReleasesPendingFrames()
    {
        var fault = new TaskCompletionSource<Exception>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var lane = new L12OutboundConnection((_, token) => Task.Delay(Timeout.InfiniteTimeSpan, token),
            e => fault.TrySetResult(e), TimeSpan.FromMilliseconds(500));
        Assert.True(lane.TryEnqueue(Packet(1)));
        Assert.True(lane.TryEnqueue(Packet(1000)));
        Assert.IsAssignableFrom<OperationCanceledException>(await fault.Task.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(0L, lane.QueuedWireBytes.Current);
        Assert.False(lane.TryEnqueue(Packet(10)));
    }
}
