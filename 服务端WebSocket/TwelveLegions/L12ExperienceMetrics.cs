using System.Diagnostics;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal enum ExperienceMode { None, Ordinary, Ranked, Tournament, Sandbox, Spectator, Recovery, Terminal }
internal enum ExperienceStage { Gate, Permission, Player, Spectator, Encode, Queue, Prepare, Send }
internal enum SaveEntry { Other, Registration, Login, LoginDenied, Logout, Settings, PrivateDeck, Friend, Ranked, Tournament, Admin, Maintenance }

internal enum MatchWriteKind { Start, Append, Complete, Maintenance, SiteActivity }

// One sample per operation, published after the writer is released.
// An exception before or during CommitAsync must not look like a fast commit.
internal struct MatchWriteTiming
{
    private long _queued, _acquired, _beginStart, _beginEnd, _commitStart, _commitEnd;

    internal void RequestingTransaction() { if (L12ExperienceMetrics.Enabled) _beginStart = Stopwatch.GetTimestamp(); }
    internal void TransactionStarted() { if (L12ExperienceMetrics.Enabled) _beginEnd = Stopwatch.GetTimestamp(); }

    internal static MatchWriteTiming Begin() => L12ExperienceMetrics.Enabled
        ? new MatchWriteTiming { _queued = Stopwatch.GetTimestamp() } : default;
    internal void Acquired() { if (L12ExperienceMetrics.Enabled) _acquired = Stopwatch.GetTimestamp(); }
    internal void Committing() { if (L12ExperienceMetrics.Enabled) _commitStart = Stopwatch.GetTimestamp(); }
    internal void Committed() { if (L12ExperienceMetrics.Enabled) _commitEnd = Stopwatch.GetTimestamp(); }

    internal readonly void Released(MatchWriteKind kind)
    {
        if (!L12ExperienceMetrics.Enabled) return;
        try
        {
            var end = Stopwatch.GetTimestamp();
            var metrics = L12ExperienceMetrics.Current;
            metrics.RecordWrite(kind,
                Stopwatch.GetElapsedTime(_queued, _acquired).TotalMilliseconds,
                Stopwatch.GetElapsedTime(_acquired, end).TotalMilliseconds,
                _commitEnd == 0 ? null : Stopwatch.GetElapsedTime(_commitStart, _commitEnd).TotalMilliseconds);
            metrics.RecordSlowWrite(kind, _queued, _acquired, _beginStart, _beginEnd, _commitStart, _commitEnd, end);
        }
        catch { } // Telemetry must never replace a business result or a storage exception.
    }
}

public sealed record L12MatchWritePeak(double WaitMs, double HoldMs, double? CommitMs);

// All offsets share the same operation start. Null durations distinguish
// an interrupted stage from a returned call, even when it finished instantly.
public sealed record L12SlowWrite(long Sequence, string Kind, DateTimeOffset StartedUtc, double WaitMs,
    double? BeginOffsetMs, double? BeginMs, double? CommitOffsetMs, double? CommitMs, double TotalMs);

public sealed record L12ExperienceView(DateTimeOffset Since, int[] UpperBoundsMs,
    Dictionary<string, long> Client, Dictionary<string, long[]> Timings,
    Dictionary<string, L12SaveTotals> Saves)
{
    // Slowest writer hold per operation, with its own wait and commit. Process lifetime only.
    public Dictionary<string, L12MatchWritePeak> MatchWritePeaks { get; init; } = new();
    public L12SlowWrite[] RecentSlowWrites { get; init; } = [];
}
public sealed record L12SaveTotals(long Attempts, long Failures, long Rows, long SnapshotBytes,
    long AllocatedBytes, long WalDeltaBytes, long MissingAllocation, long MissingWal, long MissingRows)
{
    // The slowest successful save per entry in this process. All fields are from one transaction.
    public L12SavePeak? Peak { get; init; }
    // Committed saves only. Counts application-level snapshot writes, not WAL pages.
    public long SuffixCommits { get; init; }
    public long ReusedHistories { get; init; }
    public long SuffixBytesWritten { get; init; }
    // Successful committed history corrections only. Equal-length counters
    // cover the verified comparison path, not full replacement fallbacks.
    // Bytes are canonical body bytes compared and changed chunks written to
    // SQLite's blob stream, not differing byte positions, WAL or disk pages.
    // Successful committed snapshot decisions only. A row-only save never
    // probes the suffix and must not dilute the denominator.
    public long SuffixDecisions { get; init; }
    public long SuffixIneligible { get; init; }
    public long SuffixMissingAnchor { get; init; }
    public long SuffixMissingProof { get; init; }
    public long SuffixNoSpace { get; init; }
    public long SuffixValidationFallbacks { get; init; }
    public long SuffixPatched { get; init; }
    public long HistoryCorrectionCommits { get; init; }
    public long CommandPrefixReuses { get; init; }
    public long EqualLengthHistoryCommits { get; init; }
    public long EqualLengthHistoryBytesCompared { get; init; }
    public long EqualLengthHistoryBytesWritten { get; init; }
}

// Non-overlapping portions of SqlWriteMs for a successful suffix patch.
// HistoryJoinMs measures only waiting after the SQL work, not parallel CPU time.
public sealed record L12SuffixTimings(long? MappingLimitBytes, double HeaderReadMs,
    double BodyValidationMs, double ChangedRangesMs, double HeaderUpdateMs, double? HistoryJoinMs);

public sealed record L12SavePeak(double TotalMs, double PrepareMs, double SqlWriteMs,
    double StreamMs, double RollbackImageMs, double IndexAndAnchorMs, double CommitMs,
    long SnapshotBytes, long? WalBeforeBytes, long? WalAfterBytes)
{
    public double OpenAndSchemaMs { get; init; }
    public double? ConnectionCloseMs { get; init; }
    public double AdmissionAndAuditMs { get; init; }
    // Both BEGIN (including any writer wait) and merge are included in admission.
    public double? BeginTransactionMs { get; init; }
    // SuffixAttemptMs counts
    // only an unsuccessful patch probe, separately from prepare and SQL write.
    public double MergeAuditMs { get; init; }
    public int AuditRows { get; init; }
    public int ReusedAuditRows { get; init; }
    public string? SuffixOutcome { get; init; }
    public double SuffixAttemptMs { get; init; }
    public double DomainSyncMs { get; init; }
    public double VerifyAndAppendMs { get; init; }
    public int SuffixBytesWritten { get; init; }
    public L12SuffixTimings? SuffixTimings { get; init; }
    public bool ReusedHistory { get; init; }
}

internal struct L12SavePhases
{
    internal double Prepare, SqlWrite, Stream, RollbackImage, IndexAndAnchor;
    internal double? BeginTransaction;
    internal bool BeginSucceeded;
    internal double? ConnectionClose;
    internal bool ConnectionCloseFailed;
    internal double OpenAndSchema, AdmissionAndAudit, DomainSync, VerifyAndAppend;
    internal int SuffixBytesWritten;
    internal long? MappingLimit;
    internal L12SuffixTimings? SuffixTimings;
    internal int HistoryBytesCompared, HistoryBytesWritten;
    internal double MergeAudit, SuffixAttempt;
    internal int AuditRows, ReusedAuditRows;
    internal string? SuffixOutcome;
    internal bool ReusedHistory, ReusedCommandPrefix;
    internal bool DirectRankedSettlement;
    private long _start;

    internal void Start()
    {
        if (L12ExperienceMetrics.Enabled) _start = Stopwatch.GetTimestamp();
    }

    internal readonly double ElapsedMs() =>
        L12ExperienceMetrics.Enabled ? Stopwatch.GetElapsedTime(_start).TotalMilliseconds : 0;
}

// Process lifetime only. No text from the wire, object IDs, paths or source addresses in the snapshot.
// A read can overlap updates. Histograms contain disjoint counts, with an open-ended last bin.
internal sealed class L12ExperienceMetrics
{
    internal static readonly bool Enabled = Environment.GetEnvironmentVariable("L12_EXPERIENCE_METRICS") != "0";
    internal static readonly L12ExperienceMetrics Current = new();
    internal const int ClientSampleMinimumIntervalSeconds = 10;
    private static readonly int[] Bounds = [16, 50, 100, 250, 350, 500, 1000, 1500, 3000, 5000];
    private static readonly string[] Steps = ["inputToSend", "inputToFeedbackFrame", "sendToAck",
        "ackHandler", "handlerToFrame", "frameToFree", "inputToFree"];
    private static readonly string[] Outcome = ["accepted", "actionRejected", "cancelled", "timeout", "reconnect"];
    private readonly DateTimeOffset _since = DateTimeOffset.UtcNow;
    private readonly long _sinceTicks = Stopwatch.GetTimestamp();
    private readonly L12SlowWrite?[] _recent = new L12SlowWrite?[32];
    private long _slowSequence;

    internal void RecordSlowWrite(MatchWriteKind kind, long start, long acquired, long begin, long began,
        long commit, long committed, long end)
    {
        if (!Enabled || Stopwatch.GetElapsedTime(start, end).TotalMilliseconds < Bounds[0]) return;
        static double Ms(long from, long to) => Stopwatch.GetElapsedTime(from, to).TotalMilliseconds;
        var sequence = Interlocked.Increment(ref _slowSequence);
        var sample = new L12SlowWrite(sequence, kind.ToString(), _since + Stopwatch.GetElapsedTime(_sinceTicks, start),
            Ms(start, acquired), begin == 0 ? null : Ms(start, begin), began == 0 ? null : Ms(begin, began),
            commit == 0 ? null : Ms(start, commit), committed == 0 ? null : Ms(commit, committed), Ms(start, end));
        // A delayed publisher must never replace a newer turn of the ring.
        ref var slot = ref _recent[(sequence - 1) % _recent.Length];
        var previous = Volatile.Read(ref slot);
        while (previous is null || previous.Sequence < sequence)
        {
            var observed = Interlocked.CompareExchange(ref slot, sample, previous);
            if (ReferenceEquals(observed, previous)) break;
            previous = observed;
        }
    }

    private L12SlowWrite[] RecentWrites()
    {
        var rows = new List<L12SlowWrite>();
        for (var i = 0; i < _recent.Length; ++i)
            if (Volatile.Read(ref _recent[i]) is { } sample) rows.Add(sample);
        return rows.OrderBy(row => row.Sequence).ToArray();
    }
    private readonly long[] _last = new long[4096];
    private readonly long[] _client = new long[22];
    private readonly Histogram[] _steps = Rows<Histogram>(7);
    private readonly Histogram _directSettlements = new();
    private readonly Histogram _otherRankedSaves = new();
    private readonly Histogram[] _rooms = Rows<Histogram>(Enum.GetValues<ExperienceMode>().Length * StageCount);
    private readonly SaveRow[] _saves = Rows<SaveRow>(Enum.GetValues<SaveEntry>().Length);
    private const int StageCount = (int)ExperienceStage.Send + 1;
    private static T[] Rows<T>(int n) where T : new() => Enumerable.Range(0, n).Select(_ => new T()).ToArray();

    private sealed class Histogram
    {
        internal readonly long[] Bins = new long[11];
        internal long Failures, Timeouts;
        internal void Add(double ms, bool failed = false, bool timeout = false)
        {
            var i = 0;
            while (i < Bounds.Length && ms > Bounds[i]) i++;
            Interlocked.Increment(ref Bins[i]);
            if (failed || timeout) Interlocked.Increment(ref Failures);
            if (timeout) Interlocked.Increment(ref Timeouts);
        }
        internal void Copy(Dictionary<string, long[]> to, string name)
        {
            var bins = (long[])Bins.Clone();
            // Last two fields are subsets of the preceding 11 bins, never extra observations.
            if (bins.Any(x => x != 0)) to[name] = [.. bins, Volatile.Read(ref Failures), Volatile.Read(ref Timeouts)];
        }
    }

    internal static void Elapsed(ExperienceMode mode, ExperienceStage stage, long start,
        bool failed = false, bool timeout = false)
    {
        if (!Enabled || mode == ExperienceMode.None || start == 0) return;
        Current._rooms[(int)mode * StageCount + (int)stage].Add(
            Stopwatch.GetElapsedTime(start).TotalMilliseconds, failed, timeout);
    }

    private sealed class WriteRow
    {
        internal readonly Histogram Wait = new(), Hold = new(), Commit = new();
        internal L12MatchWritePeak? Peak;
    }

    private readonly WriteRow[] _writes = Rows<WriteRow>(Enum.GetValues<MatchWriteKind>().Length);

    internal void RecordWrite(MatchWriteKind kind, double waitMs, double holdMs, double? commitMs)
    {
        if (!Enabled) return;
        var row = _writes[(int)kind];
        row.Wait.Add(waitMs, !commitMs.HasValue);
        row.Hold.Add(holdMs, !commitMs.HasValue);
        if (commitMs is { } ms) row.Commit.Add(ms);
        var peak = Volatile.Read(ref row.Peak);
        if (peak is not null && peak.HoldMs >= holdMs) return;
        var candidate = new L12MatchWritePeak(waitMs, holdMs, commitMs);
        while (peak is null || peak.HoldMs < holdMs)
        {
            var previous = Interlocked.CompareExchange(ref row.Peak, candidate, peak);
            if (ReferenceEquals(previous, peak)) break;
            peak = previous;
        }
    }

    private sealed class SaveRow
    {
        internal readonly Histogram Total = new(), Begin = new(), Commit = new(), Close = new();
        internal long Decisions, Ineligible, MissingAnchor, MissingProof, NoSpace, ValidationFallbacks, Patched;
        internal L12SavePeak? Peak;
        internal long SuffixCommits, ReusedHistories, SuffixBytesWritten;
        internal long HistoryCorrectionCommits, EqualLengthHistoryCommits, CommandPrefixReuses;
        internal long EqualLengthHistoryBytesCompared, EqualLengthHistoryBytesWritten;
        internal long Rows, Snapshot, Allocated, Wal, MissingAllocation, MissingWal, MissingRows, Attempts;
    }

    internal static long WalSize(string path)
    {
        if (!Enabled) return -1;
        try { return new FileInfo(path + "-wal").Length; }
        catch (FileNotFoundException) { return 0; }
        catch { return -1; }
    }

    internal static long Changes(SqliteConnection connection)
    {
        if (!Enabled) return -1;
        try { return SQLitePCL.raw.sqlite3_total_changes(connection.Handle); }
        catch { return -1; }
    }

    internal void Saved(SaveEntry entry, L12PlatformMetricSample metric, bool success,
        long rows, long snapshot, long before, long after, double commitMs, bool committed, in L12SavePhases phases)
    {
        if (!Enabled) return;
        var row = _saves[(int)entry];
        Interlocked.Increment(ref row.Attempts);
        if (metric.Available)
        {
            row.Total.Add(metric.DurationMilliseconds, !success);
            if (entry == SaveEntry.Ranked)
                (phases.DirectRankedSettlement ? _directSettlements : _otherRankedSaves)
                    .Add(metric.DurationMilliseconds, !success);
        }
        else if (!success) Interlocked.Increment(ref row.Total.Failures);
        if (phases.BeginTransaction is { } beginMs) row.Begin.Add(beginMs, !phases.BeginSucceeded);
        if (commitMs >= 0) row.Commit.Add(commitMs, !committed);
        if (phases.ConnectionClose is { } closeMs) row.Close.Add(closeMs, phases.ConnectionCloseFailed);
        if (metric.AllocationAvailable) Interlocked.Add(ref row.Allocated, metric.AllocatedBytes);
        else Interlocked.Increment(ref row.MissingAllocation);
        if (before >= 0 && after >= 0) Interlocked.Add(ref row.Wal, after - before);
        else Interlocked.Increment(ref row.MissingWal);
        if (!committed) return;
        Interlocked.Add(ref row.Snapshot, snapshot);
        if (success && phases.SuffixOutcome is { } outcome)
        {
            Interlocked.Increment(ref row.Decisions);
            switch (outcome)
            {
                case "ineligible": Interlocked.Increment(ref row.Ineligible); break;
                case "no-anchor": Interlocked.Increment(ref row.MissingAnchor); break;
                case "no-proof": Interlocked.Increment(ref row.MissingProof); break;
                case "no-space": Interlocked.Increment(ref row.NoSpace); break;
                case "patched": Interlocked.Increment(ref row.Patched); break;
                case "history-changed": break; // counted with the byte totals below
                default: Interlocked.Increment(ref row.ValidationFallbacks); break;
            }
        }
        if (success && phases.SuffixOutcome == "history-changed")
        {
            Interlocked.Increment(ref row.HistoryCorrectionCommits);
            if (phases.ReusedCommandPrefix) Interlocked.Increment(ref row.CommandPrefixReuses);
            if (phases.HistoryBytesCompared > 0)
            {
                Interlocked.Increment(ref row.EqualLengthHistoryCommits);
                Interlocked.Add(ref row.EqualLengthHistoryBytesCompared, phases.HistoryBytesCompared);
                Interlocked.Add(ref row.EqualLengthHistoryBytesWritten, phases.HistoryBytesWritten);
            }
        }
        if (phases.SuffixBytesWritten > 0)
        {
            Interlocked.Increment(ref row.SuffixCommits);
            Interlocked.Add(ref row.SuffixBytesWritten, phases.SuffixBytesWritten);
        }
        if (phases.ReusedHistory) Interlocked.Increment(ref row.ReusedHistories);
        if (rows >= 0) Interlocked.Add(ref row.Rows, rows);
        else Interlocked.Increment(ref row.MissingRows);

        if (!success || !metric.Available || commitMs < 0) return;
        var peak = Volatile.Read(ref row.Peak);
        if (peak is not null && peak.TotalMs >= metric.DurationMilliseconds) return;
        // Only a new maximum allocates. A concurrent reader never sees phases from another save.
        var candidate = new L12SavePeak(metric.DurationMilliseconds, phases.Prepare, phases.SqlWrite,
            phases.Stream, phases.RollbackImage, phases.IndexAndAnchor, commitMs, snapshot,
            before < 0 ? null : before, after < 0 ? null : after)
        {
            OpenAndSchemaMs = phases.OpenAndSchema, AdmissionAndAuditMs = phases.AdmissionAndAudit,
            BeginTransactionMs = phases.BeginTransaction,
            ConnectionCloseMs = phases.ConnectionClose,
            DomainSyncMs = phases.DomainSync, VerifyAndAppendMs = phases.VerifyAndAppend,
            MergeAuditMs = phases.MergeAudit, AuditRows = phases.AuditRows, ReusedAuditRows = phases.ReusedAuditRows,
            SuffixOutcome = phases.SuffixOutcome, SuffixAttemptMs = phases.SuffixAttempt,
            SuffixBytesWritten = phases.SuffixBytesWritten, ReusedHistory = phases.ReusedHistory,
            SuffixTimings = phases.SuffixTimings,
        };
        while (peak is null || peak.TotalMs < candidate.TotalMs)
        {
            var previous = Interlocked.CompareExchange(ref row.Peak, candidate, peak);
            if (ReferenceEquals(previous, peak)) break;
            peak = previous;
        }
    }

    internal int Reject(int status) { Interlocked.Increment(ref _client[1]); return status; }
    internal int Drop() { Interlocked.Increment(ref _client[2]); return 204; }

    // One fixed hash slot per source. A collision is counted as a drop, never stored as an identity.
    internal int Receive(ReadOnlyMemory<byte> body, int sourceHash)
    {
        if (body.Length > L12PerformanceMetrics.ClientSampleMaxBytes) return Reject(413);
        try
        {
            using var document = JsonDocument.Parse(body, new JsonDocumentOptions { MaxDepth = 4 });
            var root = document.RootElement;
            int version;
            bool lossOnly;
            try
            {
                if (!Valid(root, out version, out lossOnly)) return Reject(400);
            }
            // JsonDocument can defer property name decoding until enumeration.
            catch (InvalidOperationException) { return Reject(400); }
            ref var slot = ref _last[sourceHash & (_last.Length - 1)];
            var now = Stopwatch.GetTimestamp();
            var previous = Volatile.Read(ref slot);
            if ((previous != 0 && now - previous < Stopwatch.Frequency * ClientSampleMinimumIntervalSeconds)
                || Interlocked.CompareExchange(ref slot, now, previous) != previous) return Drop();
            Interlocked.Increment(ref _client[0]);
            if (version == 2) Interlocked.Add(ref _client[4], root.GetProperty("lost").GetInt32());
            if (lossOnly) return 204;
            if (version == 1) Interlocked.Increment(ref _client[3]);
            else
            {
                var i = 0;
                foreach (var stage in root.GetProperty("stages").EnumerateArray())
                {
                    var bins = _steps[i++].Bins;
                    var j = 0;
                    foreach (var n in stage.EnumerateArray()) Interlocked.Add(ref bins[j++], n.GetInt32());
                }
                i = 5;
                foreach (var n in root.GetProperty("outcomes").EnumerateArray()) Interlocked.Add(ref _client[i++], n.GetInt32());
                foreach (var n in root.GetProperty("visibility").EnumerateArray()) Interlocked.Add(ref _client[i++], n.GetInt32());
                Interlocked.Add(ref _client[12], root.GetProperty("long").GetInt32());
            }
            Interlocked.Add(ref _client[13], root.GetProperty("msg").GetInt32());
            Interlocked.Add(ref _client[14], (long)Math.Round(root.GetProperty("parse")[0].GetDouble() * 10));
            Interlocked.Add(ref _client[15], (long)Math.Round(root.GetProperty("handler")[0].GetDouble() * 10));
            Maximum(16, root.GetProperty("bytes").GetInt32());
            if (version == 2) Maximum(17, (long)Math.Ceiling(root.GetProperty("frameMax").GetDouble()));
            Maximum(18, (long)Math.Ceiling(root.GetProperty("ready").GetDouble()));
            Maximum(19, (long)Math.Ceiling(root.GetProperty("parse")[1].GetDouble()));
            Maximum(20, (long)Math.Ceiling(root.GetProperty("handler")[1].GetDouble()));
            if (version == 1) Interlocked.Add(ref _client[21], root.GetProperty("pending")[0].GetInt32());
            return 204;
        }
        catch (JsonException) { return Reject(400); }
    }

    private void Maximum(int key, long value)
    {
        long current;
        while ((current = Volatile.Read(ref _client[key])) < value)
            if (Interlocked.CompareExchange(ref _client[key], value, current) == current) return;
    }

    private static bool Valid(JsonElement root, out int version, out bool lossOnly)
    {
        version = 0;
        lossOnly = false;
        static bool Count(JsonElement x) => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var n) && n is >= 0 and <= 1_000_000;
        static bool Time(JsonElement x) => x.ValueKind == JsonValueKind.Number && x.TryGetDouble(out var n) && n is >= 0 and <= 2_147_483_647;
        static bool ArrayOf(JsonElement a, int length, Func<JsonElement, bool> valid)
            => a.ValueKind == JsonValueKind.Array && a.GetArrayLength() == length && a.EnumerateArray().All(valid);
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("v", out var v) || !Count(v)) return false;
        version = v.GetInt32();
        if (version is not (1 or 2)) return false;
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var p in root.EnumerateObject())
        {
            var x = p.Value;
            var name = p.Name;
            if (!names.Add(name)) return false;
            var valid = name switch
            {
                "v" => true,
                "msg" or "long" => Count(x),
                "bytes" => x.ValueKind == JsonValueKind.Number && x.TryGetInt32(out var n) && n >= 0,
                "frameMax" or "elapsed" or "ready" => Time(x),
                "parse" or "handler" => ArrayOf(x, 2, Time),
                "pending" => ArrayOf(x, 3, Time) && Count(x[0]),
                "lost" => version == 2 && Count(x),
                "outcomes" => version == 2 && ArrayOf(x, 5, Count),
                "visibility" => version == 2 && ArrayOf(x, 2, Count),
                "stages" => version == 2 && ArrayOf(x, 7, row => ArrayOf(row, 11, Count)),
                _ => false,
            };
            if (!valid) return false;
        }
        lossOnly = version == 2 && names.Count == 2 && names.Contains("lost") && root.GetProperty("lost").GetInt32() > 0;
        return lossOnly || names.Count == (version == 1 ? 10 : 14);
    }

    internal L12ExperienceView Snapshot()
    {
        string[] keys = ["received", "rejected", "dropped", "legacy", "reportedLost", .. Outcome,
            "hidden", "resumed", "longFramesV2", "messages", "parseTenthsMs", "handlerTenthsMs",
            "maxBytes", "maxFrameMsV2", "maxReadyMs", "maxParseMs", "maxHandlerMs", "legacyPending"];
        var client = new Dictionary<string, long>();
        for (var i = 0; i < keys.Length; i++) client.Add(keys[i], Volatile.Read(ref _client[i]));
        var timings = new Dictionary<string, long[]>();
        for (var i = 0; i < Steps.Length; i++) _steps[i].Copy(timings, "client." + Steps[i]);
        foreach (var mode in Enum.GetValues<ExperienceMode>())
            foreach (var stage in Enum.GetValues<ExperienceStage>())
                _rooms[(int)mode * StageCount + (int)stage].Copy(timings, $"{mode}.{stage}");
        // Diagnostic subsets of save.Ranked. Never count them as additional saves.
        _directSettlements.Copy(timings, "rankedSave.DirectSettlement");
        _otherRankedSaves.Copy(timings, "rankedSave.Other");
        var saves = new Dictionary<string, L12SaveTotals>();
        foreach (var entry in Enum.GetValues<SaveEntry>())
        {
            var row = _saves[(int)entry];
            if (row.Attempts == 0) continue;
            saves[entry.ToString()] = new(row.Attempts, row.Total.Failures, row.Rows, row.Snapshot,
                row.Allocated, row.Wal, row.MissingAllocation, row.MissingWal, row.MissingRows)
            {
                Peak = Volatile.Read(ref row.Peak),
                SuffixCommits = Volatile.Read(ref row.SuffixCommits),
                ReusedHistories = Volatile.Read(ref row.ReusedHistories),
                SuffixBytesWritten = Volatile.Read(ref row.SuffixBytesWritten),
                SuffixDecisions = Volatile.Read(ref row.Decisions),
                SuffixIneligible = Volatile.Read(ref row.Ineligible),
                SuffixMissingAnchor = Volatile.Read(ref row.MissingAnchor),
                SuffixMissingProof = Volatile.Read(ref row.MissingProof),
                SuffixNoSpace = Volatile.Read(ref row.NoSpace),
                SuffixValidationFallbacks = Volatile.Read(ref row.ValidationFallbacks),
                SuffixPatched = Volatile.Read(ref row.Patched),
                HistoryCorrectionCommits = Volatile.Read(ref row.HistoryCorrectionCommits),
                CommandPrefixReuses = Volatile.Read(ref row.CommandPrefixReuses),
                EqualLengthHistoryCommits = Volatile.Read(ref row.EqualLengthHistoryCommits),
                EqualLengthHistoryBytesCompared = Volatile.Read(ref row.EqualLengthHistoryBytesCompared),
                EqualLengthHistoryBytesWritten = Volatile.Read(ref row.EqualLengthHistoryBytesWritten),
            };
            row.Total.Copy(timings, $"save.{entry}");
            row.Begin.Copy(timings, $"begin.{entry}");
            row.Commit.Copy(timings, $"commit.{entry}");
            row.Close.Copy(timings, $"close.{entry}");
        }
        var view = new L12ExperienceView(_since, [.. Bounds], client, timings, saves)
            { RecentSlowWrites = RecentWrites() };
        foreach (var kind in Enum.GetValues<MatchWriteKind>())
        {
            var row = _writes[(int)kind];
            row.Wait.Copy(timings, $"write.{kind}.wait");
            row.Hold.Copy(timings, $"write.{kind}.hold");
            row.Commit.Copy(timings, $"write.{kind}.commit");
            if (Volatile.Read(ref row.Peak) is { } peak) view.MatchWritePeaks.Add(kind.ToString(), peak);
        }
        return view;
    }
}
