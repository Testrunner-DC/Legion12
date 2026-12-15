using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // This is an explicit contract at the mutation site, never inferred from a
    // metric label. Nested operations only request the outer (full) transaction.
    private enum AccountWrite { None, Login, LoginDenied, Logout, Preferences }

    private void SaveAccountChange(AccountWrite change)
    {
        var entry = change switch
        {
            AccountWrite.Login => SaveEntry.Login,
            AccountWrite.LoginDenied => SaveEntry.LoginDenied,
            AccountWrite.Logout => SaveEntry.Logout,
            AccountWrite.Preferences => SaveEntry.Settings,
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        var businessChange = change != AccountWrite.LoginDenied;
        if (_adminTransactionDepth != 0 || _pendingChatAccountDeletions.Count != 0)
        {
            SaveFrom(entry, businessChange);
            return;
        }
        PersistTransactionalData(businessChange, null, false, entry, accountWrite: change);
    }

    private void SaveRevocation(bool self)
    {
        if (self) SaveAccountChange(AccountWrite.Logout);
        else SaveFrom(SaveEntry.Admin);
    }

    // The store already initialized the schema when it opened. Keep the same
    // connection durability settings. Never migrate tables during an account write.
    private static void ConfigureAccountWrite(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA synchronous=FULL; PRAGMA journal_mode;";
        if (!string.Equals(command.ExecuteScalar() as string, "wal", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("账号写入需要已初始化的 WAL 数据库");
    }

    private static void RequireAccountWriteSchema(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT schema_version, (SELECT value FROM storage_meta WHERE key='schema_version')
            FROM platform_state WHERE singleton_id=1;
            """;
        using var reader = command.ExecuteReader();
        if (!reader.Read() || reader.GetInt32(0) != PlatformStorageSchemaVersion || reader.IsDBNull(1)
            || reader.GetString(1) != PlatformStorageSchemaVersion.ToString(CultureInfo.InvariantCulture))
            throw new L12PlatformStorageIncompatibleException("账号保存时平台存储版本不匹配");
    }

    private static void SynchronizeAccountChange(SqliteConnection connection, SqliteTransaction transaction,
        DataFile data, AccountWrite change)
    {
        // Successful login prunes sessions and clears failed attempts. A rejection
        // changes only throttles. Preferences live in the core. All four cases
        // still pass through the common revision, audit and publication barriers.
        if (change is AccountWrite.Login or AccountWrite.Logout)
            SynchronizeAccountSessionRows(connection, transaction, data.Sessions);
        if (change is AccountWrite.Login or AccountWrite.LoginDenied)
            SynchronizeLoginThrottleRows(connection, transaction, data.LoginThrottles);
    }
}
