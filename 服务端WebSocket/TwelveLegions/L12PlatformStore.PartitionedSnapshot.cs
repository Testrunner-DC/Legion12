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
    // No alternate durable format. The canonical SQL payload must be byte-identical
    // to this transaction's normal serializer output, including both counters.
    private const int LargeCoreBytes = 4 * 1024 * 1024;
    // The byte[] is still the generation token used by the committed read indexes.
    // Each token owns its own hot bytes and a strong reference to an immutable
    // history member. There is no chain of previous snapshots or dependency on SQL.
    private sealed record HistoryMember(string CoreHash, int CoreBytes, byte[] Compressed, CoreProof? Proof);
    private static readonly ConditionalWeakTable<byte[], HistoryMember> RollbackHistory = new();
    private sealed record CoreProof(string RemainingHash, (string? Payload, string? Result)[] Commands);
    private static readonly JsonSerializerOptions ProofOptions = CreatePlatformJsonOptions(
        false, false, false, false, false, coreProof: true);
    internal bool LastSaveSkippedCoreEncoding { get; private set; }

    // PayloadJson and ResultJson are immutable strings. Compare their values
    // in row order, and hash every remaining canonical field except the two
    // counters whose exact encoding is checked against the SQL header below.
    private static string RemainingCoreHash(DataFile data)
    {
        using var measured = new CoreSnapshotHashStream();
        JsonSerializer.Serialize(measured, data, ProofOptions);
        return measured.Checksum();
    }

    // The hot counters finish a large UTF-8 snapshot. Standard JSON whitespace
    // reserves room for any Int64. Old readers still get the same numeric fields,
    // and old snapshots are read unchanged until the next complete write.
    private static readonly JsonSerializerOptions TailOptions = CreatePlatformJsonOptions(
        false, false, false, false, false, versionTail: true);
    private static string VersionDigits(long value) => value.ToString(CultureInfo.InvariantCulture).PadLeft(20);
    private static byte[] VersionTail(long revision, long business)
        => Encoding.UTF8.GetBytes($",\"Version\":{VersionDigits(revision)},\"BusinessVersion\":{VersionDigits(business)}}}");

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

    private static CoreProof? CaptureCoreProof(DataFile data)
    {
        if (!HasLargeCommandHistory(data)) return null;
        return new(RemainingCoreHash(data), data.AdminCommands
            .Select(row => ((string?)row.PayloadJson, row.ResultJson)).ToArray());
    }

    private static bool MatchesCoreProof(DataFile data, CoreProof proof)
    {
        if (proof.Commands.Length != data.AdminCommands.Count) return false;
        for (int i = 0; i < proof.Commands.Length; i++)
        {
            var row = data.AdminCommands[i];
            if (proof.Commands[i].Payload != row.PayloadJson || proof.Commands[i].Result != row.ResultJson)
                return false;
        }
        return FixedEquals(proof.RemainingHash, RemainingCoreHash(data));
    }

    private CoreSnapshot PrepareSmallMutation(SqliteConnection connection, SqliteTransaction transaction,
        long expected, bool eligible, ref L12SavePhases phases, out bool patched, out bool skipped,
        out string? verifiedBase)
    {
        patched = skipped = false;
        verifiedBase = null;
        phases.Start();
        if (eligible && RollbackHistory.TryGetValue(_lastCommittedSnapshot, out var anchor)
            && anchor.Proof is { } proof && MatchesCoreProof(_data, proof))
        {
            phases.Prepare = phases.ElapsedMs();
            phases.Start();
            var candidate = new StreamedCoreSnapshot(_data, anchor.CoreBytes);
            if (TryPatchCoreVersions(connection, transaction, candidate, expected, null, anchor.CoreHash,
                    out verifiedBase, out var next))
            {
                phases.SqlWrite = phases.ElapsedMs();
                patched = skipped = true;
                return new(candidate, next!);
            }
        }
        var snapshot = PrepareCoreSnapshot(_data, connection, transaction);
        phases.Prepare = phases.ElapsedMs();
        if (eligible && snapshot.JsonValue is StreamedCoreSnapshot { ByteLength: >= LargeCoreBytes } large)
        {
            phases.Start();
            patched = TryPatchCoreVersions(connection, transaction, large, expected, snapshot.Checksum, null,
                out verifiedBase, out _);
            phases.SqlWrite = phases.ElapsedMs();
        }
        return snapshot;
    }
    internal bool LastSaveReusedHistory { get; private set; }
    internal bool LastSavePatchedCore { get; private set; }

    private static byte[] VersionPrefix(long revision, long business)
        => Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
            $"{{\"Version\":{revision},\"BusinessVersion\":{business},"));

    private static bool TryPatchCoreVersions(SqliteConnection connection, SqliteTransaction transaction,
        StreamedCoreSnapshot streamed, long expected, string? candidateChecksum, string? verifiedAnchor,
        out string? oldChecksum, out string? checksum)
    {
        checksum = oldChecksum = null;
        if (candidateChecksum is null && verifiedAnchor is null) return false;
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotWrite);
        using var header = connection.CreateCommand();
        header.Transaction = transaction;
        header.CommandText = """
            SELECT schema_version,storage_revision,business_version,snapshot_sha256
            FROM platform_state WHERE singleton_id=1;
            """;
        long business;
        using (var reader = header.ExecuteReader())
        {
            // Pending preference rows, a migrated database, or a missing base
            // must take the normal full snapshot/fold path.
            if (!reader.Read() || reader.GetInt32(0) != PlatformStorageSchemaVersion
                || reader.GetInt64(1) != expected) return false;
            business = reader.GetInt64(2);
            oldChecksum = reader.GetString(3);
            if (verifiedAnchor is not null && !FixedEquals(oldChecksum, verifiedAnchor)) return false;
        }
        var data = streamed.Data;
        if (ReferenceEquals(CoreWriteOptions(data), TailOptions))
        {
            var priorTail = VersionTail(expected, business);
            var nextTail = VersionTail(data.Version, data.BusinessVersion ?? data.Version);
            using var body = new SqliteBlob(connection, "platform_state", "snapshot_json", 1);
            if (body.Length != streamed.ByteLength || body.Length <= priorTail.Length) return false;
            var offset = body.Length - priorTail.Length;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                while (body.Position < offset)
                {
                    var span = buffer.AsSpan(0, (int)Math.Min(buffer.Length, offset - body.Position));
                    body.ReadExactly(span);
                    hash.AppendData(span);
                }
                var tail = buffer.AsSpan(0, priorTail.Length);
                body.ReadExactly(tail);
                if (!tail.SequenceEqual(priorTail)) return false;
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }

            // Verify both exact byte strings. Only the short suffix differs.
            // No hash state is shared with any other transaction.
            try
            {
                using var original = hash.Clone();
                original.AppendData(priorTail);
                if (!FixedEquals(oldChecksum, Convert.ToHexStringLower(original.GetHashAndReset()))) return false;
            }
            catch (PlatformNotSupportedException) { return false; }
            hash.AppendData(nextTail);
            checksum = Convert.ToHexStringLower(hash.GetHashAndReset());
            if (candidateChecksum is not null && !FixedEquals(checksum, candidateChecksum)) return false;
            body.Position = offset;
            body.Write(nextTail);
        }
        else
        {
            var prior = VersionPrefix(expected, business);
            var next = VersionPrefix(data.Version, data.BusinessVersion ?? data.Version);
            if (prior.Length != next.Length) return false;
            using (var blob = new SqliteBlob(connection, "platform_state", "snapshot_json", 1))
            {
                if (blob.Length != streamed.ByteLength) return false;
                Span<byte> prefix = stackalloc byte[prior.Length];
                blob.ReadExactly(prefix);
                if (!prefix.SequenceEqual(prior)) return false;
                // The caller measured the canonical candidate under the write lock. Verify
                // the ENTIRE resulting body, not just the entry name or its byte length.
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(next);
                using var original = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                original.AppendData(prior);
                var buffer = ArrayPool<byte>.Shared.Rent(65536);
                try
                {
                    int read;
                    while ((read = blob.Read(buffer)) > 0)
                    {
                        hash.AppendData(buffer.AsSpan(0, read));
                        original.AppendData(buffer.AsSpan(0, read));
                    }
                }
                finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
                checksum = Convert.ToHexStringLower(hash.GetHashAndReset());
                if ((candidateChecksum is not null && !FixedEquals(checksum, candidateChecksum))
                    || !FixedEquals(oldChecksum, Convert.ToHexStringLower(original.GetHashAndReset()))) return false;
                blob.Position = 0;
                blob.Write(next);
            }
        }
        header.CommandText = """
            UPDATE platform_state SET storage_revision=$revision,business_version=$business,
                snapshot_sha256=$checksum,updated_utc=$updated
            WHERE singleton_id=1 AND storage_revision=$expected AND snapshot_sha256=$prior;
            """;
        header.Parameters.AddWithValue("$revision", data.Version);
        header.Parameters.AddWithValue("$business", data.BusinessVersion ?? data.Version);
        header.Parameters.AddWithValue("$checksum", checksum);
        header.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        header.Parameters.AddWithValue("$expected", expected);
        header.Parameters.AddWithValue("$prior", oldChecksum);
        if (header.ExecuteNonQuery() != 1)
            throw new L12PlatformStorageConflictException(expected, ReadStorageRevision(connection, transaction));
        return true;
    }

    // These domains occur in full in the SQL core. Never cache sessions, audit rows,
    // deck bodies, preferences or any member omitted by PlatformSnapshotJsonOptions.
    private static bool HistoricalProperty(string name) => name is nameof(DataFile.AdminCommands)
        or nameof(DataFile.RankedSettlements) or nameof(DataFile.RankedSettlementProfileFacts)
        or nameof(DataFile.RankedIntegrityAudits) or nameof(DataFile.RankedMasterRecords);

    private byte[] PreparePartitionedRollback(string checksum, string? verifiedBase, int coreBytes,
        out bool reused)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.RollbackGzip);
        CompactRuntimeDeckDomain(_data);
        var first = true;
        void WriteMember(L12SegmentedWriteBuffer bytes, bool history)
        {
            // RFC 1952 concatenated members decompress to a single complete JSON
            // object. An older cache is never needed to restore the new generation.
            using var output = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true);
            if (!history) output.WriteByte((byte)'{');
            foreach (var property in PlatformMigrationJsonOptions.GetTypeInfo(typeof(DataFile)).Properties)
            {
                if (property.Get is null || HistoricalProperty(property.Name) != history) continue;
                if (!first) output.WriteByte((byte)',');
                first = false;
                JsonSerializer.Serialize(output, property.Name, PlatformMigrationJsonOptions);
                output.WriteByte((byte)':');
                JsonSerializer.Serialize(output, property.Get(_data), property.PropertyType, PlatformMigrationJsonOptions);
            }
            if (history) output.WriteByte((byte)'}');
        }
        using var hot = new L12SegmentedWriteBuffer();
        WriteMember(hot, false);
        var prior = _lastCommittedSnapshot;
        reused = RollbackHistory.TryGetValue(prior, out var anchor) && verifiedBase == anchor.CoreHash
            && ValidMember(prior) && ValidMember(anchor.Compressed)
            && CryptographicOperations.FixedTimeEquals(prior.AsSpan(32, 32), anchor.Compressed.AsSpan(0, 32));
        byte[] cold;
        if (reused) cold = anchor!.Compressed;
        else
        {
            using var history = new L12SegmentedWriteBuffer();
            WriteMember(history, true);
            cold = history.ToArray(prefixLength: 32);
            SHA256.HashData(cold.AsSpan(32), cold.AsSpan(0, 32));
        }
        var snapshot = hot.ToArray(prefixLength: 64);
        cold.AsSpan(0, 32).CopyTo(snapshot.AsSpan(32));
        SHA256.HashData(snapshot.AsSpan(32), snapshot.AsSpan(0, 32));
        RollbackHistory.Add(snapshot, new HistoryMember(checksum, coreBytes, cold,
            reused ? anchor!.Proof : CaptureCoreProof(_data)));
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
