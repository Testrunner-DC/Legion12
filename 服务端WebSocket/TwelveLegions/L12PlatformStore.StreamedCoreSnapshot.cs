using System.Buffers;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Prepared and consumed synchronously under the existing write lock/SQLite transaction.
    // The first pass measures exact canonical bytes/hash; the second streams the same bytes
    // into the existing TEXT column. No file, schema change or whole-document managed buffer.
    private sealed record StreamedCoreSnapshot(DataFile Data, int ByteLength, bool ReservedSuffix = false)
    {
        // Transient, scoped to one full write. Never published before verification.
        internal int PaddingBytes { get; init; }
        internal CommandMember? Commands { get; init; }
        internal bool ReusedCommandPrefix { get; init; }
        internal int SuffixCapacity { get; set; }
        internal byte[]? CompressedHistory { get; set; }
    }

    private static string CoreSnapshotSqlValue(CoreSnapshot snapshot)
        => snapshot.JsonValue is StreamedCoreSnapshot ? "CAST(zeroblob($json) AS TEXT)" : "CAST($json AS TEXT)";

    private static object CoreSnapshotParameter(CoreSnapshot snapshot)
        => snapshot.JsonValue is StreamedCoreSnapshot streamed ? streamed.ByteLength : snapshot.JsonValue;

    private static (int Compared, int Written) WriteCoreSnapshotPayload(SqliteConnection connection, SqliteTransaction transaction,
        CoreSnapshot snapshot, bool compareExisting = false)
    {
        // Full replacement follows the header CAS in the same transaction. For
        // the standard layout the header already contains the value/reservation.
        if (SeparateSnapshotBody && !compareExisting)
        {
            using var body = connection.CreateCommand();
            body.Transaction = transaction;
            body.CommandText = $"UPDATE platform_body SET snapshot_json={CoreSnapshotSqlValue(snapshot)} WHERE singleton_id=1;";
            body.Parameters.AddWithValue("$json", CoreSnapshotParameter(snapshot));
            if (body.ExecuteNonQuery() != 1) throw new InvalidDataException("分表演练缺少平台正文");
        }
        if (snapshot.JsonValue is not StreamedCoreSnapshot streamed) return default;
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotSerialize);
        using var blob = new SqliteBlob(connection, CoreBodyTable, "snapshot_json", 1);
        if (blob.Length != streamed.ByteLength)
            throw new InvalidDataException("平台流式快照预留长度不一致");
        // The same history fields start the SQL body and end the rollback
        // document. Compress that exact range while streaming the SQL bytes.
        // A verified suffix is required before using the captured member.
        var capacity = streamed.ReservedSuffix ? MeasureSuffixCapacity(streamed) : 0;
        using var history = capacity > 0 ? new L12SegmentedWriteBuffer() : null;
        using var gzip = history is null ? null : new HistoryCapture(history);
        gzip?.Write(","u8);
        using var writer = new CoreSnapshotHashStream(blob, gzip, streamed.ByteLength - capacity, compareExisting);
        if (streamed.Commands is not null || (capacity > 0 && HasLargeCommandHistory(streamed.Data)))
        {
            if (streamed.Commands is { } commands && !commands.Matches(streamed.Data.AdminCommands))
                throw new InvalidDataException("平台命令记录在准备后发生变化");
            SerializeRankedCore(writer, streamed.Data, streamed.Commands);
        }
        else JsonSerializer.Serialize(writer, streamed.Data,
            streamed.ReservedSuffix ? TailOptions : CoreWriteOptions(streamed.Data));
        if (streamed.ReservedSuffix) writer.Write(SuffixReserve.AsSpan(0, streamed.PaddingBytes));
        if (writer.Length != streamed.ByteLength || !FixedEquals(writer.Checksum(), snapshot.Checksum))
            throw new InvalidDataException("平台流式快照内容在准备后发生变化");
        if (gzip is not null)
        {
            streamed.CompressedHistory = gzip.Finish(streamed.Data);
            streamed.SuffixCapacity = capacity;
        }
        // A verified comparison covered the complete body. Count only changed
        // chunks submitted to the blob, independently of SQLite page/WAL traffic.
        return compareExisting ? (streamed.ByteLength, writer.ChangedBytesWritten) : default;
    }

    private sealed class LargeCoreDetectedException : Exception { }

    private sealed class CoreSnapshotHashStream(Stream? target = null, HistoryCapture? history = null,
        int historyEnd = 0, bool compareExisting = false) : Stream
    {
        internal bool ReusedCommandPrefix { get; private set; }
        private IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private byte[]? _prior = compareExisting ? ArrayPool<byte>.Shared.Rent(64 * 1024) : null;
        private long _length;
        private string? _checksum;
        internal bool StopAtLargeCore { get; init; }
        internal int ChangedBytesWritten { get; private set; }
        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => _checksum is null;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() => target?.Flush();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));
        private bool _opening, _inline;
        internal void AppendSuffix(DataFile data)
        {
            _opening = true;
            JsonSerializer.Serialize(this, data, SuffixOptions);
            if (_opening) throw new InvalidDataException("平台快照尾部为空");
        }

        internal void WriteCommands(List<AdminCommandRow> rows, CommandMember? commands,
            JsonSerializerOptions? options = null)
        {
            // Measurement only. The SQL writer must still replay every byte,
            // compare existing data and independently verify length and digest.
            if (target is null && history is null && !StopAtLargeCore
                && commands?.Prefix?.TryTake(ref _hash, ref _length) == true)
            {
                ReusedCommandPrefix = true;
                return;
            }
            var start = _length;
            var before = history is null ? null : CommandPrefix.Digest(_hash);
            history?.BeginCommands(commands is not null);
            if (commands is null) JsonSerializer.Serialize(this, rows, options ?? TailOptions);
            else
            {
                _inline = true;
                try { commands.Replay(this); }
                finally { _inline = false; }
            }
            if (history is not null)
            {
                history.EndCommands(commands);
                history.Prefix = CommandPrefix.Capture(start, before, _length, _hash);
            }
        }

        public override void Write(ReadOnlySpan<byte> buffer)
        {
            if (_opening && !buffer.IsEmpty)
            {
                if (buffer[0] != (byte)'{') throw new InvalidDataException("平台快照尾部格式错误");
                _opening = false;
                Write(","u8);
                buffer = buffer[1..];
            }
            if (_checksum is not null) throw new InvalidOperationException("流式快照哈希已结束");
            if (StopAtLargeCore && _length + buffer.Length >= LargeCoreBytes)
                throw new LargeCoreDetectedException();
            if (_prior is not null && target is not null) WriteChanges(target, buffer, _prior);
            else target?.Write(buffer);
            if (!_inline && history is not null && _length < historyEnd && !buffer.IsEmpty)
            {
                // Skip the outer opening brace. The comma before the mutable
                // suffix is outside this half-open range, even across chunks.
                var start = _length == 0 ? 1 : 0;
                var end = Math.Min(buffer.Length, historyEnd - (int)_length);
                history.Write(buffer[start..end]);
            }
            AppendDigestOnly(buffer);
        }

        // Skip only identical bytes. The hash and gzip member above always
        // include the complete canonical stream, even if no page is dirtied.
        private void WriteChanges(Stream storage, ReadOnlySpan<byte> remaining, byte[] prior)
        {
            while (!remaining.IsEmpty)
            {
                var count = Math.Min(prior.Length, remaining.Length);
                var previous = prior.AsSpan(0, count);
                storage.ReadExactly(previous);
                var next = remaining[..count];
                if (!previous.SequenceEqual(next))
                {
                    storage.Position -= count;
                    storage.Write(next);
                    ChangedBytesWritten += count;
                }
                remaining = remaining[count..];
            }
        }

        // At startup SQL and the gzip member share fields, but not their delimiters.
        internal void AppendDigestOnly(ReadOnlySpan<byte> buffer)
        {
            if (_checksum is not null) throw new InvalidOperationException("流式快照哈希已结束");
            _hash.AppendData(buffer);
            _length = checked(_length + buffer.Length);
        }
        internal string Checksum()
            => _checksum ??= Convert.ToHexString(_hash.GetHashAndReset()).ToLowerInvariant();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_prior is not null)
                {
                    ArrayPool<byte>.Shared.Return(_prior, clearArray: true);
                    _prior = null;
                }
                _hash.Dispose();
            }
            base.Dispose(disposing); // Do not dispose caller-owned SQLite handles.
        }
    }
}
