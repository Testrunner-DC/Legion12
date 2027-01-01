using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // The caller holds the startup write transaction. A separate reader sees exactly
    // the last committed generation, even if an earlier domain has staged inserts.
    private void EnsureSplitBackup(string suffix)
    {
        var target = _databasePath + suffix;
        using var source = OpenDatabase(_databasePath, readOnly: true);
        if (File.Exists(target))
        {
            VerifySplitBackup(source, target);
        }
        else
        {
            RejectSplitSidecars(target);
            var temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var copy = OpenDatabase(temporary, readOnly: false, initialize: false))
                {
                    source.BackupDatabase(copy);
                    using var journal = copy.CreateCommand();
                    journal.CommandText = "PRAGMA journal_mode=DELETE;";
                    if (!string.Equals((string?)journal.ExecuteScalar(), "delete", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("迁移备份未独立完成");
                }
                VerifySplitBackup(source, temporary);
                RejectSplitSidecars(target);
                File.Move(temporary, target, overwrite: false);
            }
            finally
            {
                // Only this attempt's uncommitted temporary output may be removed.
                if (File.Exists(temporary)) File.Delete(temporary);
            }
        }
        _migrationBackupPath = target;
    }

    private static void RejectSplitSidecars(string path)
    {
        if (File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal"))
            throw new InvalidDataException("迁移备份存在附属文件，请保留并核查");
    }

    private static void VerifySplitBackup(SqliteConnection source, string path)
    {
        var file = new FileInfo(path);
        if (file.Length == 0 || (file.Attributes & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException("迁移备份必须是独立的有效数据库");
        RejectSplitSidecars(path);
        using var copy = OpenDatabase(path, readOnly: true);
        AssertDatabaseIntegrity(copy);
        using (var read = copy.BeginTransaction(deferred: true))
        using (var snapshot = PrepareVerifiedSnapshotInput(copy, read))
        {
            // Read and validate the complete body rather than trusting the stored checksum.
        }

        // Comparing database files byte for byte would reject a retry after a failed
        // migration trigger is removed. Check the logical generation and domain rows.
        Compare("SELECT schema_version,storage_revision,business_version,snapshot_sha256 FROM platform_state WHERE singleton_id=1");
        Compare("SELECT value FROM storage_meta WHERE key='schema_version'");
        Compare($"SELECT {AccountSessionColumns} FROM account_sessions ORDER BY id");
        Compare($"SELECT {LoginThrottleColumns} FROM login_throttles ORDER BY key");
        Compare($"SELECT {FriendColumns} FROM account_friends ORDER BY ordinal,requester_id,addressee_id");
        Compare($"SELECT {BlockedAccountColumns} FROM account_blocks ORDER BY account_id,blocked_account_id");

        void Compare(string query)
        {
            using var from = source.CreateCommand();
            using var to = copy.CreateCommand();
            from.CommandText = to.CommandText = query;
            using var left = from.ExecuteReader();
            using var right = to.ExecuteReader();
            while (left.Read())
            {
                if (!right.Read()) throw new InvalidDataException("迁移备份缺少记录");
                for (var i = 0; i < left.FieldCount; i++)
                    if (!Equals(left.GetValue(i), right.GetValue(i)))
                        throw new InvalidDataException("迁移备份与待拆分的数据库不一致");
            }
            if (right.Read()) throw new InvalidDataException("迁移备份存在其他代次的记录");
        }
    }
}
