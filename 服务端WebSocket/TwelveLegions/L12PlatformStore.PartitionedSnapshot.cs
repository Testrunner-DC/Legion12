using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // The SQL payload stays a single JSON object. New large UTF-8 saves order
    // its stable fields first and reserve bounded whitespace after the object.
    private const int LargeCoreBytes = 4 * 1024 * 1024;

    // The blob may live well past page 32768. mmap_size caps the file offset,
    // not the bytes allocated. Leave small saves and pressured hosts unchanged.
    internal static int SnapshotMappingLimit(int coreBytes, long available, long threshold, long load)
    {
        const int mib = 1024 * 1024;
        return coreBytes >= 128 * mib && available >= 2048L * mib && load > 0
            && threshold - load >= 512L * mib ? 512 * mib : 128 * mib;
    }
    // The byte[] is still the generation token used by the committed read indexes.
    // Each token owns its own hot bytes and a strong reference to an immutable
    // history member. There is no chain of previous snapshots or dependency on SQL.
    private sealed record HistoryMember(string CoreHash, int CoreBytes, byte[] Compressed, CoreProof? Proof,
        AuditBlock[]? AuditBlocks);
    private static readonly ConditionalWeakTable<byte[], HistoryMember> RollbackHistory = new();
    // The durable representation is still one JSON object. Stable fields first,
    // then the mutable fields, then JSON whitespace for bounded growth. The
    // capacity lives only on the verified in-memory generation, never in SQL.
    private const int MaximumSuffixBytes = 8 * 1024 * 1024;
    private static readonly byte[] SuffixReserve = Encoding.ASCII.GetBytes(new string(' ', 32 * 1024));
    private sealed record CoreProof(int Capacity, string HistoryHash,
        (string? Payload, string? Result)[] Commands, string?[] Content, string?[] Effects,
        KeyValuePair<string, string>[] SiteContent, string?[] SiteBodies);
    private static readonly JsonSerializerOptions ProofOptions = CreateProofOptions();

    private static JsonSerializerOptions CreateProofOptions()
    {
        var options = CreatePlatformJsonOptions(false, false, false, false, false, coreProof: true);
        options.Converters.Add(new ProfileProofWriter());
        return options;
    }

    // Each settlement embeds four snapshots. Use a fixed field order for
    // the ephemeral change check only. Persisted and rollback JSON keep
    // their field names. The coverage test varies every property in turn.
    private sealed class ProfileProofWriter : JsonConverter<RankedProfileSnapshotRow>
    {
        public override RankedProfileSnapshotRow Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, RankedProfileSnapshotRow row, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteStringValue(row.AccountId);
            writer.WriteStringValue(row.SeasonId);
            writer.WriteStringValue(row.Faction);
            writer.WriteNumberValue(BitConverter.DoubleToInt64Bits(row.HiddenRating));
            writer.WriteNumberValue(row.SevenValue);
            writer.WriteNumberValue(row.PlacementPlayed);
            writer.WriteNumberValue(row.PlacementWins);
            writer.WriteNumberValue(row.Wins);
            writer.WriteNumberValue(row.Losses);
            writer.WriteNumberValue(row.WinStreak);
            writer.WriteNumberValue(row.LossStreak);
            writer.WriteNumberValue(row.HighestFloor);
            writer.WriteBooleanValue(row.ReachedHighestTier);
            writer.WriteStringValue(row.SelectedMasterTitle);
            writer.WriteEndArray();
        }
    }
    private static readonly JsonSerializerOptions TailOptions = CreatePlatformJsonOptions(
        false, false, false, false, false, versionTail: true);
    private static readonly JsonSerializerOptions SuffixOptions = CreatePlatformJsonOptions(
        false, false, false, false, false, versionTail: true, suffixOnly: true);

    // Large strings are immutable. Check their exact values in row order.
    // Hash every other serialized field of every history row, including ids.
    private static string HistoryHash(DataFile data)
    {
        using var measured = new CoreSnapshotHashStream();
        JsonSerializer.Serialize(measured, data, ProofOptions);
        return measured.Checksum();
    }

    private static string VersionDigits(long value) => value.ToString(CultureInfo.InvariantCulture).PadLeft(20);

    private sealed class VersionNumber : JsonConverter<long>
    {
        public override long Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => reader.GetInt64();
        public override void Write(Utf8JsonWriter writer, long value, JsonSerializerOptions options)
            => writer.WriteRawValue(VersionDigits(value));
    }

    private sealed class NullableVersionNumber : JsonConverter<long?>
    {
        public override long? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
            => reader.GetInt64();
        public override void Write(Utf8JsonWriter writer, long? value, JsonSerializerOptions options)
        {
            if (value.HasValue) writer.WriteRawValue(VersionDigits(value.Value));
            else writer.WriteNullValue();
        }
    }

    private static JsonSerializerOptions CoreWriteOptions(DataFile data)
        => data.BusinessVersion.HasValue && HasLargeCommandHistory(data) ? TailOptions : PlatformSnapshotJsonOptions;

    private static bool HasLargeCommandHistory(DataFile data)
    {
        long chars = 0;
        foreach (var row in data.AdminCommands)
        {
            chars += (long)(row.PayloadJson?.Length ?? 0) + (row.ResultJson?.Length ?? 0);
            if (chars >= 2 * 1024 * 1024) return true;
        }
        return false;
    }

    // HistoryHash still covers the row structure, revision counts and all metadata.
    // Store immutable text references in the same order, without copying long bodies.
    private static IEnumerable<string?> SiteBodies(DataFile data)
    {
        // Keep immutable bodies by value and order. The structural hash still
        // covers every row, including draft status and report ownership.
        foreach (var draft in data.EffectWorkbenchDrafts) yield return draft.DraftJson;
        foreach (var report in data.BugReports) yield return report.Description;
        foreach (var entry in data.ContentEntries)
        {
            yield return entry.DraftValue;
            yield return entry.PublishedValue;
        }
        foreach (var article in data.Articles)
        {
            yield return article.Body;
            yield return article.Published?.Body;
            if (article.Revisions is null) continue;
            foreach (var revision in article.Revisions)
                yield return revision.Body;
        }
    }

    private static CoreProof? CaptureCoreProof(DataFile data, int capacity)
    {
        if (capacity <= 0) return null;
        return new(capacity, HistoryHash(data),
            data.AdminCommands.Select(row => ((string?)row.PayloadJson, row.ResultJson)).ToArray(),
            data.ContentVersions.Select(row => (string?)row.Value).ToArray(),
            data.EffectWorkbenchVersions.Select(row => (string?)row.DraftJson).ToArray(),
            data.Content.ToArray(), SiteBodies(data).ToArray());
    }

    private static bool MatchesCoreProof(DataFile data, CoreProof proof)
    {
        if (proof.Commands.Length != data.AdminCommands.Count || proof.Content.Length != data.ContentVersions.Count
            || proof.Effects.Length != data.EffectWorkbenchVersions.Count) return false;
        for (int i = 0; i < proof.Commands.Length; i++)
        {
            var row = data.AdminCommands[i];
            if (proof.Commands[i].Payload != row.PayloadJson || proof.Commands[i].Result != row.ResultJson)
                return false;
        }
        for (int i = 0; i < proof.Content.Length; i++)
            if (proof.Content[i] != data.ContentVersions[i].Value) return false;
        for (int i = 0; i < proof.Effects.Length; i++)
            if (proof.Effects[i] != data.EffectWorkbenchVersions[i].DraftJson) return false;
        // Dictionary lookups ignore case and cannot prove the serialized key order.
        if (proof.SiteContent.Length != data.Content.Count) return false;
        int index = 0;
        foreach (var pair in data.Content)
        {
            var expected = proof.SiteContent[index++];
            if (expected.Key != pair.Key || expected.Value != pair.Value) return false;
        }
        return SiteBodies(data).SequenceEqual(proof.SiteBodies, StringComparer.Ordinal)
            && FixedEquals(proof.HistoryHash, HistoryHash(data));
    }

    // A single write transaction may lend the exact account array it already
    // encoded for the SQL tail to its in-memory rollback member. Never keep a
    // plaintext copy in a generation, or use this lease after a failed patch.
    private sealed class RollbackAccounts : IDisposable
    {
        internal const int MinimumRows = 256;
        internal static ReadOnlySpan<byte> Prefix => "{\"Accounts\":"u8;
        internal static readonly JsonSerializerOptions Remaining = CreatePlatformJsonOptions(
            false, false, false, false, false, versionTail: true, suffixOnly: true, omitAccounts: true);
        private byte[]? _bytes;
        private int _length;
        internal void Take(byte[] bytes, int length) => (_bytes, _length) = (bytes, length);
        internal ReadOnlyMemory<byte> Json => _bytes is null ? default : _bytes.AsMemory(Prefix.Length, _length);
        public void Dispose()
        {
            if (_bytes is not null) ArrayPool<byte>.Shared.Return(_bytes, clearArray: true);
            _bytes = null;
        }
    }

    private sealed class SuffixFullException : Exception { }

    private sealed class SuffixBuffer(byte[] bytes, int size) : MemoryStream(bytes, 0, size, writable: true)
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (count > Length - Position) throw new SuffixFullException();
            base.Write(buffer, offset, count);
        }
        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (buffer.Length > Length - Position) throw new SuffixFullException();
            base.Write(buffer);
        }
    }

    // A non-expandable buffer caps peak memory even for a very large new property.
    // Replacing the opening brace with a comma yields the exact JSON continuation.
    private static bool WriteSuffix(DataFile data, byte[] destination, int capacity, out int used)
        => WriteSuffix(data, destination, capacity, out used, false, out _);

    private static bool WriteSuffix(DataFile data, byte[] destination, int capacity, out int used,
        bool splitAccounts, out int accountLength)
    {
        used = accountLength = 0;
        using var output = new SuffixBuffer(destination, capacity);
        try
        {
            if (!splitAccounts) JsonSerializer.Serialize(output, data, SuffixOptions);
            else
            {
                // Accounts is the first non-historical field in the canonical tail.
                // Use serializer boundaries only. No marker search in user content.
                output.Write(RollbackAccounts.Prefix);
                JsonSerializer.Serialize(output, data.Accounts, PlatformMigrationJsonOptions);
                var boundary = checked((int)output.Position);
                accountLength = boundary - RollbackAccounts.Prefix.Length;
                JsonSerializer.Serialize(output, data, RollbackAccounts.Remaining);
                if (boundary >= output.Position || destination[boundary] != (byte)'{') return false;
                destination[boundary] = (byte)',';
            }
        }
        catch (SuffixFullException) { return false; }
        used = checked((int)output.Position);
        if (used < 3 || destination[0] != (byte)'{' || destination[used - 1] != (byte)'}') return false;
        destination[0] = (byte)',';
        destination.AsSpan(used, capacity - used).Fill((byte)' ');
        return true;
    }

    // On full writes, confirm the suffix against the real blob. Reopening
    // requires a separate canonical proof of the entire original document.
    private static int MeasureSuffixCapacity(StreamedCoreSnapshot snapshot)
    {
        using var measured = new CoreSnapshotHashStream();
        JsonSerializer.Serialize(measured, snapshot.Data, SuffixOptions);
        var length = measured.Length + snapshot.PaddingBytes;
        if (length >= snapshot.ByteLength || length > MaximumSuffixBytes) return 0;
        return (int)length;
    }

    private static int VerifySuffix(SqliteConnection connection, StreamedCoreSnapshot snapshot)
    {
        var capacity = snapshot.SuffixCapacity;
        if (capacity <= 0) return 0;
        var expected = ArrayPool<byte>.Shared.Rent(capacity);
        var buffer = ArrayPool<byte>.Shared.Rent(65536);
        try
        {
            if (!WriteSuffix(snapshot.Data, expected, capacity, out var used)
                || used + snapshot.PaddingBytes != capacity) return 0;
            using var blob = new SqliteBlob(connection, CoreBodyTable, "snapshot_json", 1, readOnly: true);
            if (blob.Length != snapshot.ByteLength) return 0;
            blob.Position = blob.Length - capacity;
            for (int pos = 0; pos < capacity;)
            {
                var block = buffer.AsSpan(0, Math.Min(buffer.Length, capacity - pos));
                blob.ReadExactly(block);
                if (!block.SequenceEqual(expected.AsSpan(pos, block.Length))) return 0;
                pos += block.Length;
            }
            return capacity;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(expected, clearArray: true);
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    // History belongs to the underlying full generation. Resolving it here
    // must never remove the overlay when actually restoring a failed write.
    private static byte[] HistoryBase(byte[] snapshot)
        => AudioRollbackBases.TryGetValue(snapshot, out var original) ? original : PlatformRollbackBase(snapshot);

    private CoreSnapshot PrepareSmallMutation(SqliteConnection connection, SqliteTransaction transaction,
        long expected, bool eligible, SaveEntry entry, ref L12SavePhases phases, out bool patched, out bool skipped,
        out HistoryCheck historyCheck, out int capacity, RollbackAccounts? accounts)
    {
        patched = skipped = false;
        historyCheck = default;
        capacity = 0;
        var rankedExtent = 0;
        CommandMember? commands = null;
        phases.Start();
        if (!eligible) phases.SuffixOutcome = "ineligible";
        else if (!RollbackHistory.TryGetValue(HistoryBase(_lastCommittedSnapshot), out var anchor))
            phases.SuffixOutcome = "no-anchor";
        else if (anchor.Proof is not { } proof) phases.SuffixOutcome = "no-proof";
        else if (!MatchesCoreProof(_data, proof))
        {
            phases.SuffixOutcome = "history-changed";
            if (entry == SaveEntry.Ranked && !SeparateSnapshotBody)
            {
                rankedExtent = anchor.CoreBytes;
                commands = CommandMember.Find(anchor.Compressed, _data.AdminCommands);
            }
        }
        else
        {
            var suffix = ArrayPool<byte>.Shared.Rent(proof.Capacity);
            try
            {
                if (WriteSuffix(_data, suffix, proof.Capacity, out _, accounts is not null, out var accountLength))
                {
                    phases.Prepare = phases.ElapsedMs();
                    phases.Start();
                    var physicalRevision = VerifyPendingAudio(connection, transaction, expected);
                    var concurrent = StartHistoryVerification(anchor.Compressed);
                    bool applied;
                    bool? verified;
                    double? joinMs = null;
                    string? next;
                    try
                    {
                        applied = TryPatchCoreSuffix(connection, transaction, _data, expected, physicalRevision, anchor,
                            suffix.AsSpan(0, proof.Capacity), out next, out phases.SuffixBytesWritten,
                            out phases.SuffixOutcome, ref phases);
                    }
                    finally
                    {
                        // Never let a worker outlive this attempt, including on SQL failure.
                        var waitStart = phases.ElapsedMs();
                        verified = concurrent?.GetAwaiter().GetResult();
                        if (concurrent is not null) joinMs = phases.ElapsedMs() - waitStart;
                    }
                    if (applied)
                    {
                        phases.SqlWrite = phases.ElapsedMs();
                        if (phases.SuffixTimings is { } timings && joinMs.HasValue)
                            phases.SuffixTimings = timings with { HistoryJoinMs = joinMs };
                        patched = skipped = true;
                        historyCheck = new HistoryCheck(anchor, verified);
                        capacity = proof.Capacity;
                        if (accounts is not null)
                        {
                            accounts.Take(suffix, accountLength);
                            suffix = null;
                        }
                        return new(new StreamedCoreSnapshot(_data, anchor.CoreBytes, true), next!);
                    }
                    // Keep the failed SQL probe separate from both preparation passes.
                    phases.SuffixAttempt = phases.ElapsedMs();
                    phases.Start();
                }
                else phases.SuffixOutcome = "no-space";
            }
            finally { if (suffix is not null) ArrayPool<byte>.Shared.Return(suffix, clearArray: true); }
        }
        var snapshot = MeasureCoreSnapshotForWrite(_data, connection, transaction, reserveSuffix: true, rankedExtent, commands);
        phases.ReusedCommandPrefix = snapshot.JsonValue is StreamedCoreSnapshot { ReusedCommandPrefix: true };
        phases.Prepare += phases.ElapsedMs();
        return snapshot;
    }

    // A null result means no worker ran. Validate synchronously at the original
    // rollback stage in that case. A negative result always forces a rebuild.
    private readonly record struct HistoryCheck(HistoryMember? Member, bool? Verified)
    {
        public bool Matches(HistoryMember anchor) =>
            ReferenceEquals(Member, anchor) && (Verified ?? ValidMember(anchor.Compressed));
    }

    // Only the immutable compressed bytes may leave the writer. Limit the entire
    // process to one additional SHA worker. Busy and single-core hosts stay serial.
    private static int _historyVerificationBusy;

    private static Task<bool>? StartHistoryVerification(byte[] compressed)
    {
        if (compressed.Length < 8 * 1024 * 1024 || Environment.ProcessorCount < 2
            || Interlocked.CompareExchange(ref _historyVerificationBusy, 1, 0) != 0) return null;
        try
        {
            return Task.Factory.StartNew(static bytes =>
            {
                try { return ValidMember((byte[])bytes!); }
                finally { Volatile.Write(ref _historyVerificationBusy, 0); }
            }, compressed, CancellationToken.None, TaskCreationOptions.DenyChildAttach, TaskScheduler.Default);
        }
        catch
        {
            Volatile.Write(ref _historyVerificationBusy, 0);
            throw;
        }
    }

    internal bool LastSaveReusedHistory { get; private set; }
    internal bool LastSaveCapturedHistory { get; private set; }
    internal bool LastSaveSkippedCoreEncoding { get; private set; }
    internal bool LastSavePatchedCore { get; private set; }
    internal string? LastSuffixOutcome { get; private set; }
    internal double LastSuffixAttemptMs { get; private set; }
    internal L12SuffixTimings? LastSuffixTimings { get; private set; }

    private static bool TryPatchCoreSuffix(SqliteConnection connection, SqliteTransaction transaction,
        DataFile data, long expected, long physicalRevision, HistoryMember anchor,
        ReadOnlySpan<byte> suffix, out string? checksum,
        out int written, out string outcome, ref L12SavePhases phases)
    {
        var headerStart = phases.ElapsedMs();
        outcome = "header";
        written = 0;
        checksum = null;
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotWrite);
        using var header = connection.CreateCommand();
        header.Transaction = transaction;
        header.CommandText = """
            SELECT schema_version,storage_revision,snapshot_sha256
            FROM platform_state WHERE singleton_id=1;
            """;
        using (var reader = header.ExecuteReader())
        {
            // A verified overlay can advance the logical head beyond the stored body.
            if (!reader.Read() || reader.GetInt32(0) != PlatformStorageSchemaVersion
                || reader.GetInt64(1) != physicalRevision || !FixedEquals(reader.GetString(2), anchor.CoreHash)) return false;
        }
        var read = phases.ElapsedMs();
        double write, update;
        using (var body = new SqliteBlob(connection, CoreBodyTable, "snapshot_json", 1))
        {
            if (body.Length != anchor.CoreBytes || body.Length <= suffix.Length)
            {
                outcome = "length";
                return false;
            }
            long offset = body.Length - suffix.Length;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            const int blockSize = 64 * 1024;
            // Keep large sequential reads, but do not join a settings edit to
            // the version fields just because both fall in the same read.
            const int comparisonSize = 4096;
            var changes = ArrayPool<(int Start, int End)>.Shared.Rent((suffix.Length + comparisonSize - 1) / comparisonSize);
            var buffer = ArrayPool<byte>.Shared.Rent(blockSize);
            try
            {
                while (body.Position < offset)
                {
                    var block = buffer.AsSpan(0, (int)Math.Min(buffer.Length, offset - body.Position));
                    body.ReadExactly(block);
                    hash.AppendData(block);
                }
                // Check every byte, including obsolete whitespace. The candidate
                // shares only this transaction's already-hashed prefix.
                using var original = hash.Clone();
                int count = 0;
                for (int pos = 0; pos < suffix.Length;)
                {
                    var block = buffer.AsSpan(0, Math.Min(blockSize, suffix.Length - pos));
                    body.ReadExactly(block);
                    original.AppendData(block);
                    for (int i = 0; i < block.Length; i += comparisonSize)
                    {
                        var prior = block.Slice(i, Math.Min(comparisonSize, block.Length - i));
                        var next = suffix.Slice(pos + i, prior.Length);
                        int first = prior.CommonPrefixLength(next);
                        if (first == prior.Length) continue;
                        int start = pos + i + first;
                        int last = prior.Length;
                        while (prior[last - 1] == next[last - 1]) last--;
                        int end = pos + i + last;
                        if (count > 0 && start - changes[count - 1].End < comparisonSize)
                            changes[count - 1].End = end;
                        else
                            changes[count++] = (start, end);
                    }
                    pos += block.Length;
                }
                if (!FixedEquals(anchor.CoreHash, Convert.ToHexStringLower(original.GetHashAndReset())))
                {
                    outcome = "checksum";
                    return false;
                }
                hash.AppendData(suffix);
                checksum = Convert.ToHexStringLower(hash.GetHashAndReset());
                write = phases.ElapsedMs();
                // Write only after verifying the entire old blob, within the same transaction.
                foreach (var (start, end) in changes.AsSpan(0, count))
                {
                    body.Position = offset + start;
                    body.Write(suffix[start..end]);
                    written += end - start;
                }
            }
            catch (PlatformNotSupportedException) when (checksum is null)
            {
                outcome = "unsupported";
                return false;
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
                ArrayPool<(int, int)>.Shared.Return(changes);
            }
        }
        update = phases.ElapsedMs();
        // Only fold after proving the old body. The blob, overlay and header
        // commit together. The full-write fallback still owns its own fold.
        if (physicalRevision != expected && FoldAudioRows(connection, transaction, expected) != physicalRevision)
            throw new L12PlatformStorageConflictException(expected, ReadStorageRevision(connection, transaction));
        header.CommandText = """
            UPDATE platform_state SET storage_revision=$revision,business_version=$business,
                snapshot_sha256=$checksum,updated_utc=$updated
            WHERE singleton_id=1 AND storage_revision=$expected AND snapshot_sha256=$prior;
            """;
        header.Parameters.AddWithValue("$revision", data.Version);
        header.Parameters.AddWithValue("$business", data.BusinessVersion ?? data.Version);
        header.Parameters.AddWithValue("$checksum", checksum);
        header.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        header.Parameters.AddWithValue("$expected", physicalRevision);
        header.Parameters.AddWithValue("$prior", anchor.CoreHash);
        if (header.ExecuteNonQuery() != 1)
            throw new L12PlatformStorageConflictException(expected, ReadStorageRevision(connection, transaction));
        if (L12ExperienceMetrics.Enabled)
            phases.SuffixTimings = new(phases.MappingLimit, read - headerStart, write - read,
                update - write, phases.ElapsedMs() - update, null);
        outcome = "patched";
        return true;
    }

    // Only domains persisted in full in both the SQL core and the rollback
    // image are allowed here. Active ranking facts stay in the mutable suffix.
    private static bool HistoricalProperty(string name) => name is nameof(DataFile.AdminCommands)
        or nameof(DataFile.ContentVersions) or nameof(DataFile.EffectWorkbenchVersions)
        or nameof(DataFile.EffectWorkbenchDrafts)
        or nameof(DataFile.OperationsConfigHistory) or nameof(DataFile.SeasonArchives)
        or nameof(DataFile.BugReports) or nameof(DataFile.Articles) or nameof(DataFile.SiteMedia)
        or nameof(DataFile.Content) or nameof(DataFile.ContentEntries) or nameof(DataFile.AlternateArts)
        // These collections grow with finished matches and publication history.
        // Keep them out of the bounded hot suffix. HistoryHash covers their
        // complete values, so a correction or settlement forces a full write.
        or nameof(DataFile.ContentBatches) or nameof(DataFile.RankedSettlements)
        or nameof(DataFile.RankedMasterRecords) or nameof(DataFile.RankedMasterRecordedMatchIds)
        or nameof(DataFile.RankedIntegrityAudits) or nameof(DataFile.RankedSettlementProfileFacts);

    // The suffix can grow or shrink between saves. Derive its actual capacity
    // from the trusted byte count, never from a fixed padding length or a JSON
    // text search. Only the exact canonical prefix + suffix + padding may match.
    private static int RecoverSuffixCapacity(DataFile data, CoreSnapshotHashStream prefix, int coreBytes,
        string checksum)
    {
        var available = coreBytes - prefix.Length;
        if (available is < 3 or > MaximumSuffixBytes || !data.BusinessVersion.HasValue) return 0;
        var capacity = (int)available;
        var buffer = ArrayPool<byte>.Shared.Rent(capacity);
        try
        {
            if (!WriteSuffix(data, buffer, capacity, out _)) return 0;
            prefix.AppendDigestOnly(buffer.AsSpan(0, capacity));
            return FixedEquals(checksum, prefix.Checksum()) ? capacity : 0;
        }
        finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
    }

    // A null capacity is only used on open, when the instance has no _data
    // yet. Build the rollback and the proof from the same hydrated generation.
    private byte[] PreparePartitionedRollback(DataFile data, string checksum, HistoryCheck historyCheck,
        int coreBytes, int? capacity, out bool reused, ReadOnlyMemory<byte> accounts = default,
        byte[]? capturedHistory = null)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.RollbackGzip);
        CompactRuntimeDeckDomain(data);
        var splitAudit = PartitionAudit(data.AdminAudit);
        void WriteMember(L12SegmentedWriteBuffer bytes, bool history)
        {
            // The rollback JSON is {hot,history}; the SQL core is {history,tail}.
            // Hash the shared history as it is compressed, without serializing
            // it twice. A mismatch leaves a valid rollback but no patch proof.
            using var output = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true);
            output.WriteByte(history ? (byte)',' : (byte)'{');
            using var prefix = history && capacity is null ? new CoreSnapshotHashStream(output) : null;
            prefix?.AppendDigestOnly("{"u8);
            WriteFields(prefix is null ? output : prefix, history);
            if (history) output.WriteByte((byte)'}');
            if (prefix is not null) capacity = RecoverSuffixCapacity(data, prefix, coreBytes, checksum);
        }

        void WriteFields(Stream fields, bool history, bool splitCommands = false)
        {
            var first = true;
            foreach (var property in PlatformMigrationJsonOptions.GetTypeInfo(typeof(DataFile)).Properties)
            {
                if (property.Get is null || HistoricalProperty(property.Name) != history) continue;
                // Append the window as consecutive gzip members at the end of the hot object.
                if (splitAudit && property.Name == nameof(DataFile.AdminAudit)) continue;
                if (!first) fields.WriteByte((byte)',');
                first = false;
                JsonSerializer.Serialize(fields, property.Name, PlatformMigrationJsonOptions);
                fields.WriteByte((byte)':');
                if (splitCommands && fields is CoreSnapshotHashStream writer && property.Name == nameof(DataFile.AdminCommands))
                    writer.WriteCommands(data.AdminCommands, null, PlatformMigrationJsonOptions);
                else if (!history && property.Name == nameof(DataFile.Accounts) && !accounts.IsEmpty)
                    fields.Write(accounts.Span);
                else
                    JsonSerializer.Serialize(fields, property.Get(data), property.PropertyType, PlatformMigrationJsonOptions);
            }
        }
        using var hot = new L12SegmentedWriteBuffer();
        WriteMember(hot, false);
        var prior = HistoryBase(_lastCommittedSnapshot);
        var priorValid = RollbackHistory.TryGetValue(prior, out var anchor) && ValidMember(prior);
        var auditBlocks = splitAudit
            ? WriteRollbackAudit(hot, data.AdminAudit, prior, priorValid ? anchor!.AuditBlocks : null) : null;
        reused = priorValid && anchor is not null
            && historyCheck.Matches(anchor)
            && CryptographicOperations.FixedTimeEquals(prior.AsSpan(32, 32), anchor.Compressed.AsSpan(0, 32));
        byte[] cold;
        if (reused) cold = anchor!.Compressed;
        else
        {
            if (capturedHistory is not null) cold = capturedHistory;
            else
            {
                using var history = new L12SegmentedWriteBuffer();
                if (capacity is null && HasLargeCommandHistory(data))
                {
                    // On open there is no streamed SQL write to seed the command member.
                    // Keep rollback serialization and require the original SQL prefix proof.
                    using var capture = new HistoryCapture(history);
                    capture.Write(","u8);
                    using var prefix = new CoreSnapshotHashStream(history: capture, historyEnd: int.MaxValue);
                    prefix.Write("{"u8);
                    WriteFields(prefix, history: true, splitCommands: true);
                    capacity = RecoverSuffixCapacity(data, prefix, coreBytes, checksum);
                    cold = capture.Finish(data);
                }
                else
                {
                    WriteMember(history, true);
                    cold = history.ToArray(prefixLength: 32);
                }
            }
            SHA256.HashData(cold.AsSpan(32), cold.AsSpan(0, 32));
        }
        var snapshot = hot.ToArray(prefixLength: 64);
        cold.AsSpan(0, 32).CopyTo(snapshot.AsSpan(32));
        SHA256.HashData(snapshot.AsSpan(32), snapshot.AsSpan(0, 32));
        RollbackHistory.Add(snapshot, new HistoryMember(checksum, coreBytes, cold,
            reused ? anchor!.Proof : CaptureCoreProof(data, capacity.GetValueOrDefault()), auditBlocks));
        return snapshot;
    }

    private static bool ValidMember(byte[] member) => member.Length > 32
        && CryptographicOperations.FixedTimeEquals(member.AsSpan(0, 32), SHA256.HashData(member.AsSpan(32)));

    private static Stream OpenRollbackMembers(byte[] snapshot)
    {
        if (!RollbackHistory.TryGetValue(snapshot, out var history))
            return new MemoryStream(snapshot, 32, snapshot.Length - 32, writable: false);
        var cold = history.Compressed;
        if (snapshot.Length <= 64 || !ValidMember(cold)
            || !CryptographicOperations.FixedTimeEquals(snapshot.AsSpan(32, 32), cold.AsSpan(0, 32)))
            throw new InvalidDataException("历史回滚缓存校验失败");
        // Present both verified gzip members as one stream. Each segment holds
        // its own generation alive, without copying all historical bytes on rollback.
        var first = new RollbackSegment(snapshot.AsMemory(64));
        var last = first.Append(cold.AsMemory(32));
        var bytes = new ReadOnlySequence<byte>(first, 0, last, last.Memory.Length);
        return System.IO.Pipelines.PipeReader.Create(bytes).AsStream();
    }

    private sealed class RollbackSegment : ReadOnlySequenceSegment<byte>
    {
        internal RollbackSegment(ReadOnlyMemory<byte> memory) => Memory = memory;

        internal RollbackSegment Append(ReadOnlyMemory<byte> memory)
        {
            var segment = new RollbackSegment(memory) { RunningIndex = RunningIndex + Memory.Length };
            Next = segment;
            return segment;
        }
    }
}
