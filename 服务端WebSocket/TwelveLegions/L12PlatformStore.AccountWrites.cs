using System.Globalization;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // This is an explicit contract at the mutation site, never inferred from a
    // metric label. Nested operations only request the outer (full) transaction.
    private enum AccountWrite { None, Login, LoginDenied, Logout, Preferences, Password }

    private void SaveAccountChange(AccountWrite change)
    {
        var entry = change switch
        {
            AccountWrite.Login => SaveEntry.Login,
            AccountWrite.LoginDenied => SaveEntry.LoginDenied,
            AccountWrite.Logout => SaveEntry.Logout,
            AccountWrite.Preferences => SaveEntry.Settings,
            AccountWrite.Password => SaveEntry.Other, // Preserve the historical metrics category.
            _ => throw new ArgumentOutOfRangeException(nameof(change)),
        };
        SaveScopedChange(entry, (db, tx) => SynchronizeAccountChange(db, tx, _data, change),
            businessChange: change != AccountWrite.LoginDenied);
    }

    // Block and unblock also remove accepted or suppressed friendship rows.
    // Persist both sides atomically without reconciling unrelated object stores.
    private void SaveRelationships(bool blocksChanged = false) => SaveScopedChange(SaveEntry.Friend,
        (db, tx) =>
        {
            SynchronizeFriendRows(db, tx, _data.Friends);
            if (blocksChanged) SynchronizeBlockedAccountRows(db, tx, _data.BlockedAccounts);
        });

    private void SaveRegistration(string accountId, int firstPreset)
    {
        SaveScopedChange(SaveEntry.Registration, (db, tx) =>
        {
            // Only this new account's presets were appended while the caller held _gate.
            // The default-off recovery path must reconcile the entire deck domain,
            // even when this store was reopened without preset definitions.
            if (!PrivateDeckObjectPersistenceEnabled)
                PersistDeckDomainSnapshot(db, tx, _data);
            else
            {
                for (int i = firstPreset; i < _data.Decks.Count; i++)
                {
                    var deck = _data.Decks[i];
                    if (deck.AccountId != accountId)
                        throw new InvalidDataException("注册预组归属错误");
                    EnsurePrivateDeckIdentity(deck);
                    try
                    {
                        PersistPrivateDeckObject(db, tx, new(PrivateDeckMutationKind.Create,
                            accountId, deck.Id, null, deck));
                    }
                    catch (L12PrivateDeckMutationConflictException conflict)
                    {
                        // Preset conflicts are configuration errors, not an editable deck conflict.
                        throw new InvalidDataException("注册预组写入冲突", conflict);
                    }
                }
            }
            SynchronizeRankedBroadcastObjectsForFullSave(db, tx, _data);
            // IssueToken can also prune expired sessions owned by other accounts.
            SynchronizeAccountSessionRows(db, tx, _data.Sessions);
        });
    }

    // Only newly settled matches call this. Replays, repairs, held matches and
    // composite administrator transactions retain their original save paths.
    private void SaveRankedSettlement() => SaveScopedChange(SaveEntry.Ranked,
        (db, tx) => SynchronizeRankedBroadcastObjectsForFullSave(db, tx, _data));

    private void SaveScopedChange(SaveEntry entry, Action<SqliteConnection, SqliteTransaction> synchronize,
        bool businessChange = true)
    {
        if (_adminTransactionDepth != 0 || _pendingChatAccountDeletions.Count != 0)
        {
            SaveFrom(entry, businessChange);
            return;
        }
        PersistTransactionalData(businessChange, null, false, entry, scopedSync: synchronize);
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
        // changes only throttles. Self-service password changes can revoke sessions.
        // All changes retain the common revision, audit and publication barriers.
        if (change is AccountWrite.Login or AccountWrite.Logout or AccountWrite.Password)
            SynchronizeAccountSessionRows(connection, transaction, data.Sessions);
        if (change is AccountWrite.Login or AccountWrite.LoginDenied)
            SynchronizeLoginThrottleRows(connection, transaction, data.LoginThrottles);
    }
}
