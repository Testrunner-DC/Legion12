using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using Microsoft.Data.Sqlite;
using SQLitePCL;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Only the expensive pure validation result can be reused. Membership, conflict
    // checks and the permission to append remain local to the current transaction.
    private static readonly ConditionalWeakTable<AdminAuditRow, VerifiedAuditImage> AuditImages = new();

    private sealed class VerifiedAuditImage(AuditContentIdentity identity, byte[] image)
    {
        // Bounded per live row. Large records and non-TEXT storage classes always
        // take the ordinary validator. Keep field boundaries, NULL and empty distinct.
        private const int Columns = 9;
        private const int Header = Columns * sizeof(short);
        private const int MaxBytes = 2048;

        internal static void Remember(SqliteDataReader reader, AdminAuditRow row)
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
                if (length < 0 || length > MaxBytes - size) return;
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

        internal bool Matches(SqliteDataReader reader, AdminAuditRow row)
        {
            if (AuditContentIdentity.Capture(row) != identity) return false;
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
                    !raw.sqlite3_column_blob(statement, i).SequenceEqual(image.AsSpan(offset, length)))
                    return false;
                offset += length;
            }
            return true;
        }
    }
}
