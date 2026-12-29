using System.Buffers;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // One measurement can consume the state captured by a previous full write
    // or verified reopen. Never link generations or retain uncompressed bytes.
    private sealed class CommandPrefix(long start, byte[] before, long end, IncrementalHash after) : IDisposable
    {
        private IncrementalHash? _remaining = after;

        internal static byte[]? Digest(IncrementalHash hash)
        {
            try { return hash.GetCurrentHash(); }
            catch (Exception e) when (e is NotSupportedException or CryptographicException) { return null; }
        }

        internal static CommandPrefix? Capture(long start, byte[]? before, long end, IncrementalHash hash)
        {
            if (before is null) return null;
            try { return new(start, before, end, hash.Clone()); }
            catch (Exception e) when (e is NotSupportedException or CryptographicException) { return null; }
        }

        internal bool TryTake(ref IncrementalHash hash, ref long length)
        {
            if (length != start || Digest(hash) is not { } actual
                || !CryptographicOperations.FixedTimeEquals(before, actual)) return false;
            var next = Interlocked.Exchange(ref _remaining, null);
            if (next is null) return false;
            hash.Dispose();
            hash = next;
            length = end;
            return true;
        }

        public void Dispose() => Interlocked.Exchange(ref _remaining, null)?.Dispose();
    }

    // A ranked history append invalidates the whole history proof. It usually
    // leaves the very large command list untouched. Borrow its existing gzip
    // member from the verified rollback generation. No duplicate payload or chain.
    private sealed record CommandMember(string Metadata, (string? Payload, string? Result)[] Bodies,
        ArraySegment<byte> Bytes, byte[] Digest, CommandPrefix? Prefix)
    {
        internal bool Matches(List<AdminCommandRow> rows)
        {
            if (rows.Count != Bodies.Length) return false;
            for (int i = 0; i < rows.Count; ++i)
                if (Bodies[i].Payload != rows[i].PayloadJson || Bodies[i].Result != rows[i].ResultJson)
                    return false;
            return FixedEquals(Metadata, MetadataHash(rows))
                && CryptographicOperations.FixedTimeEquals(Digest, SHA256.HashData(Bytes.AsSpan()));
        }

        private static string MetadataHash(List<AdminCommandRow> rows)
        {
            using var hash = new CoreSnapshotHashStream();
            JsonSerializer.Serialize(hash, rows, ProofOptions);
            return hash.Checksum();
        }

        private static readonly ConditionalWeakTable<byte[], CommandMember> Members = new();

        internal static CommandMember? Find(byte[] history, List<AdminCommandRow> rows) =>
            Members.TryGetValue(history, out var cached) && cached.Matches(rows) ? cached : null;

        internal static void Attach(byte[] history, int offset, int count, List<AdminCommandRow> rows, CommandPrefix? prefix)
        {
            var bytes = new ArraySegment<byte>(history, offset, count);
            Members.Add(history, new CommandMember(MetadataHash(rows),
                rows.Select(r => ((string?)r.PayloadJson, r.ResultJson)).ToArray(),
                bytes, SHA256.HashData(bytes.AsSpan()), prefix));
        }

        internal void Replay(Stream writer)
        {
            using var input = new MemoryStream(Bytes.Array!, Bytes.Offset, Bytes.Count, writable: false);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            var buffer = ArrayPool<byte>.Shared.Rent(65536);
            try
            {
                int n;
                while ((n = gzip.Read(buffer, 0, 65536)) > 0) writer.Write(buffer, 0, n);
            }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
        }
    }

    // The rollback reader already consumes consecutive gzip members. Seal the
    // prefix and reuse the command member between it and the remaining fields.
    private sealed class HistoryCapture(L12SegmentedWriteBuffer bytes) : IDisposable
    {
        private GZipStream _gzip = new(bytes, CompressionLevel.Fastest, leaveOpen: true);
        internal void Write(ReadOnlySpan<byte> chunk) => _gzip.Write(chunk);
        private int _start, _count;
        internal CommandPrefix? Prefix { get; set; }
        internal void BeginCommands(bool reuse)
        {
            _gzip.Dispose();
            _start = checked((int)bytes.Length);
            if (!reuse) _gzip = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true);
        }
        internal void EndCommands(CommandMember? reused)
        {
            _gzip.Dispose();
            if (reused is not null) bytes.Write(reused.Bytes.AsSpan());
            _count = checked((int)bytes.Length - _start);
            _gzip = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true);
        }
        internal byte[] Finish(DataFile data)
        {
            _gzip.WriteByte((byte)'}');
            _gzip.Dispose();
            var history = bytes.ToArray(prefixLength: 32);
            if (_count > 0)
            {
                CommandMember.Attach(history, _start + 32, _count, data.AdminCommands, Prefix);
                Prefix = null;
            }
            return history;
        }
        public void Dispose()
        {
            Prefix?.Dispose();
            _gzip.Dispose();
        }
    }

    // Keep the exact stable property order and the normal suffix serializer,
    // including version padding and all exclusions. Never bypass the second
    // pass, full SHA, in-transaction comparison or suffix readback.
    private static void SerializeRankedCore(CoreSnapshotHashStream writer, DataFile data, CommandMember? commands)
    {
        TailOptions.MakeReadOnly();
        writer.Write("{"u8);
        var first = true;
        foreach (var field in TailOptions.GetTypeInfo(typeof(DataFile)).Properties)
        {
            if (field.Get is null || !HistoricalProperty(field.Name)) continue;
            var value = field.Get(data);
            if (field.ShouldSerialize?.Invoke(data, value) == false) continue;
            if (!first) writer.Write(","u8);
            first = false;
            JsonSerializer.Serialize(writer, field.Name, TailOptions);
            writer.Write(":"u8);
            if (field.Name == nameof(DataFile.AdminCommands)) writer.WriteCommands(data.AdminCommands, commands);
            else JsonSerializer.Serialize(writer, value, field.PropertyType, TailOptions);
        }
        writer.AppendSuffix(data);
    }
}
