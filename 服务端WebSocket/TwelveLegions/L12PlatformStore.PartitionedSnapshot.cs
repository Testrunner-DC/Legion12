using System.Buffers;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // No alternate durable format. The canonical SQL payload must be byte-identical
    // to this transaction's normal serializer output, including both counters.
    private const int LargeCoreBytes = 4 * 1024 * 1024;
    private sealed record HistoryMember(WeakReference<byte[]> Snapshot, string CoreHash, int Offset);
    private HistoryMember? _historyMember;
    internal bool LastSaveReusedHistory { get; private set; }
    internal bool LastSavePatchedCore { get; private set; }

    private static byte[] VersionPrefix(long revision, long business)
        => Encoding.UTF8.GetBytes(string.Create(CultureInfo.InvariantCulture,
            $"{{\"Version\":{revision},\"BusinessVersion\":{business},"));

    private static bool TryPatchCoreVersions(SqliteConnection connection, SqliteTransaction transaction,
        StreamedCoreSnapshot streamed, long expected, string checksum, out string? oldChecksum)
    {
        oldChecksum = null;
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
        }
        var data = streamed.Data;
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
            if (!FixedEquals(checksum, Convert.ToHexStringLower(hash.GetHashAndReset()))
                || !FixedEquals(oldChecksum, Convert.ToHexStringLower(original.GetHashAndReset()))) return false;
            blob.Position = 0;
            blob.Write(next);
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

    private byte[] PreparePartitionedRollback(string checksum, string? verifiedBase,
        out HistoryMember member, out bool reused)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.RollbackGzip);
        CompactRuntimeDeckDomain(_data);
        using var bytes = new L12SegmentedWriteBuffer();
        var first = true;
        void WriteMember(bool history)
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
        WriteMember(false);
        int offset = checked(32 + (int)bytes.Length);
        var anchor = _historyMember;
        var prior = _lastCommittedSnapshot;
        reused = anchor is not null && verifiedBase == anchor.CoreHash
            && anchor.Snapshot.TryGetTarget(out var original) && ReferenceEquals(original, prior)
            && prior.Length > anchor.Offset && CryptographicOperations.FixedTimeEquals(
                prior.AsSpan(0, 32), SHA256.HashData(prior.AsSpan(32)));
        if (!reused) WriteMember(true);
        // Copy cached compressed history straight to the independent rollback
        // image without renting a second history-sized set of segments.
        var snapshot = bytes.ToArrayWithSuffix(32, reused ? prior.AsSpan(anchor!.Offset) : default);
        SHA256.HashData(snapshot.AsSpan(32), snapshot.AsSpan(0, 32));
        member = new(new(snapshot), checksum, offset);
        return snapshot;
    }
}
