using System.Buffers;
using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    private static readonly ConditionalWeakTable<AdminAuditRow, VerifiedAuditImage> AuditImages = new();
    private static readonly ConditionalWeakTable<AdminAuditRow, AuditProof> IncompressibleAuditImages = new();
    private static int _compressedAuditImageBytes;

    private sealed class AuditImageReservation : IDisposable
    {
        private int _bytes;
        internal static AuditImageReservation? TryAcquire(int bytes, int limit)
        {
            // Allocate the finalizable owner before charging the shared budget.
            var lease = new AuditImageReservation();
            if (Interlocked.Add(ref _compressedAuditImageBytes, bytes) > limit)
            {
                Interlocked.Add(ref _compressedAuditImageBytes, -bytes);
                lease.Dispose();
                return null;
            }
            lease._bytes = bytes;
            return lease;
        }
        public void Dispose()
        {
            var released = Interlocked.Exchange(ref _bytes, 0);
            if (released != 0) Interlocked.Add(ref _compressedAuditImageBytes, -released);
            GC.SuppressFinalize(this);
        }
        ~AuditImageReservation() => Dispose();
    }

    // Only pure validation is reused. Append authority remains transaction-local.
    private sealed class VerifiedAuditImage(AuditContentIdentity identity, byte[] image,
        AuditImageReservation? reservation = null) : AuditProof(identity)
    {
        private readonly byte[]? _imageDigest = reservation is null ? null : SHA256.HashData(image);
        private const int Columns = 9;
        private const int Header = Columns * sizeof(short);
        private const int MaxBytes = 2048;
        private const int CompressedHeader = Columns * sizeof(int);
        private const int MaxExpandedBytes = 8 * 1024 * 1024;
        private const int MaxCompressedBytes = 64 * 1024;
        private const int ProcessBudgetBytes = 8 * 1024 * 1024;

        internal static void Remember(SqliteDataReader reader, AdminAuditRow row, bool allowCompression)
        {
            var statement = reader.Handle!;
            Span<short> lengths = stackalloc short[Columns];
            var size = Header;
            for (var i = 0; i < Columns; i++)
            {
                var type = raw.sqlite3_column_type(statement, i);
                if (type == raw.SQLITE_NULL) { lengths[i] = -1; continue; }
                if (type != raw.SQLITE_TEXT) return;
                var length = raw.sqlite3_column_bytes(statement, i);
                if (length < 0) return;
                if (length > MaxBytes - size)
                {
                    if (allowCompression) RememberCompressed(reader, row);
                    return;
                }
                lengths[i] = (short)length;
                size += length;
            }
            var bytes = new byte[size];
            var offset = Header;
            for (var i = 0; i < Columns; i++)
            {
                BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * sizeof(short)), lengths[i]);
                if (lengths[i] < 0) continue;
                var value = raw.sqlite3_column_blob(statement, i);
                if (value.Length != lengths[i]) return;
                value.CopyTo(bytes.AsSpan(offset));
                offset += value.Length;
            }
            AuditImages.AddOrUpdate(row, new(AuditContentIdentity.Capture(row), bytes));
        }

        private static void RememberCompressed(SqliteDataReader reader, AdminAuditRow row)
        {
            if (IncompressibleAuditImages.TryGetValue(row, out var rejected) && rejected.MatchesStaged(row)) return;
            Span<byte> header = stackalloc byte[CompressedHeader];
            var total = CompressedHeader;
            for (var i = 0; i < Columns; i++)
            {
                var type = raw.sqlite3_column_type(reader.Handle!, i);
                if (type != raw.SQLITE_NULL && type != raw.SQLITE_TEXT) return;
                var length = type == raw.SQLITE_NULL ? -1 : raw.sqlite3_column_blob(reader.Handle!, i).Length;
                if (length < -1 || length > MaxExpandedBytes - total) return;
                if (length > 0) total += length;
                BinaryPrimitives.WriteInt32LittleEndian(header.Slice(i * sizeof(int)), length);
            }
            var buffer = ArrayPool<byte>.Shared.Rent(MaxCompressedBytes);
            AuditImageReservation? lease = null;
            try
            {
                using var output = new SuffixBuffer(buffer, MaxCompressedBytes);
                try
                {
                    using var gzip = new GZipStream(output, CompressionLevel.Fastest, leaveOpen: true);
                    gzip.Write(header);
                    for (var i = 0; i < Columns; i++)
                        if (BinaryPrimitives.ReadInt32LittleEndian(header.Slice(i * sizeof(int))) >= 0)
                            gzip.Write(raw.sqlite3_column_blob(reader.Handle!, i));
                }
                catch (SuffixFullException)
                {
                    IncompressibleAuditImages.AddOrUpdate(row, new AuditProof(AuditContentIdentity.Capture(row)));
                    return;
                }
                var used = checked((int)output.Position);
                lease = AuditImageReservation.TryAcquire(used + 32, ProcessBudgetBytes);
                if (lease is null) return;
                AuditImages.AddOrUpdate(row, new(AuditContentIdentity.Capture(row), buffer.AsSpan(0, used).ToArray(), lease));
                lease = null; // The weak row image now owns the reservation.
            }
            finally
            {
                lease?.Dispose();
                ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
            }
        }

        internal bool Matches(SqliteDataReader reader, AdminAuditRow row)
        {
            if (!MatchesStaged(row)) return false;
            if (reservation is not null)
            {
                Span<byte> digest = stackalloc byte[32];
                SHA256.HashData(image, digest);
                if (!CryptographicOperations.FixedTimeEquals(digest, _imageDigest!)) return false;
                return MatchesCompressed(reader);
            }
            var statement = reader.Handle!;
            var offset = Header;
            for (var i = 0; i < Columns; i++)
            {
                var length = BinaryPrimitives.ReadInt16LittleEndian(image.AsSpan(i * sizeof(short)));
                var type = raw.sqlite3_column_type(statement, i);
                if (length < 0)
                {
                    if (type != raw.SQLITE_NULL) return false;
                    continue;
                }
                if (type != raw.SQLITE_TEXT ||
                    !raw.sqlite3_column_blob(statement, i).SequenceEqual(image.AsSpan(offset, length))) return false;
                offset += length;
            }
            return true;
        }

        private bool MatchesCompressed(SqliteDataReader reader)
        {
            var buffer = ArrayPool<byte>.Shared.Rent(64 * 1024);
            try
            {
                using var input = new MemoryStream(image, writable: false);
                using var gzip = new GZipStream(input, CompressionMode.Decompress);
                Span<byte> header = stackalloc byte[CompressedHeader];
                gzip.ReadExactly(header);
                var total = CompressedHeader;
                for (var i = 0; i < Columns; i++)
                {
                    var length = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(i * sizeof(int)));
                    var type = raw.sqlite3_column_type(reader.Handle!, i);
                    if (length == -1) { if (type != raw.SQLITE_NULL) return false; continue; }
                    if (length < 0 || length > MaxExpandedBytes - total || type != raw.SQLITE_TEXT) return false;
                    total += length;
                    var value = raw.sqlite3_column_blob(reader.Handle!, i);
                    if (value.Length != length) return false;
                    for (var pos = 0; pos < length;)
                    {
                        var block = buffer.AsSpan(0, Math.Min(buffer.Length, length - pos));
                        gzip.ReadExactly(block);
                        if (!block.SequenceEqual(value.Slice(pos, block.Length))) return false;
                        pos += block.Length;
                    }
                }
                return gzip.ReadByte() == -1;
            }
            catch (InvalidDataException) { return false; }
            catch (EndOfStreamException) { return false; }
            finally { ArrayPool<byte>.Shared.Return(buffer, clearArray: true); }
        }
    }
}
