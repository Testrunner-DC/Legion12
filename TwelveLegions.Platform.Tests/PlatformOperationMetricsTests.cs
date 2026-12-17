using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Platform.Tests;

[Collection("Platform environment")]
public sealed class PlatformPhaseCatalogTests
{
    [Fact]
    public void AllocationSamplingMatchesTheRegisteredPhaseKinds()
    {
        foreach (var phase in Enum.GetValues<L12PlatformOperationPhase>())
        {
            var name = L12PlatformOperationMetrics.PhaseStage(phase);
            var hasBytes = PerformanceMetricWindow.FixedStageNames.Contains("bytes." + name);
            Assert.Equal(hasBytes, L12PlatformOperationMetrics.TracksAllocation(phase));
            var sample = L12PlatformMetricMeasurement.Start(hasBytes).Stop();
            Assert.True(sample.Available);
            Assert.Equal(hasBytes, sample.AllocationAvailable);
            if (!hasBytes) Assert.Equal(0, sample.AllocatedBytes);
        }
    }

    [Fact]
    public void EveryPhaseEmitsOnlyRegisteredSeriesEvenWithAnAllocationSample()
    {
        static long UnknownCount()
        {
            PerformanceMetricBatch? batch = null;
            Assert.True(SpinWait.SpinUntil(() => L12PerformanceMetrics.TrySnapshot(out batch),
                TimeSpan.FromSeconds(3)));
            return Assert.IsType<PerformanceMetricBatch>(batch).Diagnostics.UnknownStages;
        }

        var before = UnknownCount();
        foreach (var phase in Enum.GetValues<L12PlatformOperationPhase>())
        {
            var name = L12PlatformOperationMetrics.PhaseStage(phase);
            Assert.Contains("duration." + name, PerformanceMetricWindow.FixedStageNames);
            L12PlatformOperationMetrics.RecordPhase(new(true, 1, true, 64), phase);
        }
        Assert.Equal(before, UnknownCount());
    }
}

public sealed class PlatformOperationMetricsTests
{
    [Fact]
    public void PlatformCatalogIsFixedTypedAndContainsNoDynamicLabels()
    {
        Assert.Equal("platform.operation.admin-transaction",
            L12PlatformOperationMetrics.OperationStage(L12PlatformOperationKind.AdminTransaction));
        Assert.Equal("platform.operation.transactional-save",
            L12PlatformOperationMetrics.OperationStage(L12PlatformOperationKind.TransactionalSave));
        Assert.Equal("platform.operation.season-finalization",
            L12PlatformOperationMetrics.OperationStage(L12PlatformOperationKind.SeasonFinalization));
        Assert.Equal("platform.operation.recovery",
            L12PlatformOperationMetrics.OperationStage(L12PlatformOperationKind.Recovery));

        Assert.Equal("platform.phase.snapshot-serialize",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.SnapshotSerialize));
        Assert.Equal("platform.phase.mirror-serialize",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.MirrorSerialize));
        Assert.Equal("platform.phase.rollback-gzip",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.RollbackGzip));
        Assert.Equal("platform.phase.hydration",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.Hydration));
        Assert.Equal("platform.phase.index-prepare",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.CommittedIndexPrepare));
        Assert.Equal("platform.phase.deck-domain",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.DeckDomainSnapshot));
        Assert.Equal("platform.phase.ranked-broadcast-sync",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.RankedBroadcastSync));
        Assert.Equal("platform.phase.snapshot-write",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.SnapshotWrite));
        Assert.Equal("platform.phase.sqlite-commit",
            L12PlatformOperationMetrics.PhaseStage(L12PlatformOperationPhase.SqliteCommit));

        Assert.Equal(43, PerformanceMetricWindow.FixedStageCount);
        Assert.Equal(43, PerformanceMetricWindow.FixedStageNames.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(39, PerformanceMetricWindow.V2FixedStageCount);
        Assert.DoesNotContain(PerformanceMetricWindow.FixedStageNames, stage =>
            stage.Contains('{') || stage.Contains('/') || stage.Contains('\\'));
    }

    [Fact]
    public void SynchronousMeasurementReportsThreadAllocationWithoutClaimingNetAllocation()
    {
        var measurement = L12PlatformOperationMetrics.Begin();
        var payload = GC.AllocateUninitializedArray<byte>(64 * 1024);
        var sample = measurement.Stop();
        GC.KeepAlive(payload);

        Assert.True(sample.Available);
        Assert.True(sample.AllocationAvailable);
        Assert.True(sample.DurationMilliseconds >= 0);
        Assert.True(sample.AllocatedBytes >= payload.Length);
    }

    [Fact]
    public async Task CrossThreadStopKeepsDurationButRejectsAllocationDelta()
    {
        var measurement = L12PlatformOperationMetrics.Begin();
        var sample = await Task.Factory.StartNew(measurement.Stop, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);

        Assert.True(sample.Available);
        Assert.True(sample.DurationMilliseconds >= 0);
        Assert.False(sample.AllocationAvailable);
        Assert.Equal(0, sample.AllocatedBytes);
    }

    [Fact]
    public void InvalidTypedLabelsAndScopeDisposalNeverEscapeIntoBusinessCode()
    {
        var sample = new L12PlatformMetricSample(true, 1, true, 1);
        Assert.Null(Record.Exception(() => L12PlatformOperationMetrics.RecordOperation(sample,
            (L12PlatformOperationKind)int.MaxValue, failed: true)));
        Assert.Null(Record.Exception(() => L12PlatformOperationMetrics.RecordPhase(sample,
            (L12PlatformOperationPhase)int.MaxValue)));

        var scope = new L12PlatformPhaseScope(L12PlatformOperationMetrics.Begin(),
            (L12PlatformOperationPhase)int.MaxValue);
        Assert.Null(Record.Exception(scope.Dispose));
    }
}
