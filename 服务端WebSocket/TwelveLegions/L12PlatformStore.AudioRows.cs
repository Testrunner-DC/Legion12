using System.Globalization;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // The isolated test host opts in after its runtime and public URL checks. Every
    // host understands pending rows so disabling new writes never discards them.
    internal bool TestRunAudioRowWrites { get; set; }

    // Keep the effective revision separate from the large SQLite record. Even a header-only
    // UPDATE can rewrite all its overflow pages at an integer-width transition.
    private const string CurrentRevisionSql =
        "COALESCE((SELECT CAST(value AS INTEGER) FROM storage_meta WHERE key='audio_v1_revision'),storage_revision)";

    private static void SetAudio(AccountRow row, L12AudioPreferencesView value)
    {
        row.MusicEnabled = value.MusicEnabled;
        row.MusicVolume = value.MusicVolume;
        row.SfxEnabled = value.SfxEnabled;
        row.SfxVolume = value.SfxVolume;
        row.CardSize = value.CardSize;
        row.Animation = value.Animation;
        row.MobileLayout = value.MobileLayout;
        row.FontSize = value.FontSize!;
        row.Language = NormalizeLanguage(value.Language ?? row.Language);
    }

    // One bounded overlay for the current in-memory generation. The SQLite rows and
    // durable core format are unchanged. Tokens never reference an earlier audio token.
    private const int AudioRollbackAccountLimit = 64;
    private sealed record AudioRollback(long BaseRevision, long Revision,
        Dictionary<string, L12AudioPreferencesView> Values);
    private static readonly ConditionalWeakTable<byte[], byte[]> AudioRollbackBases = new();

    private static AudioRollback ReadAudioRollback(byte[] token, byte[] original)
    {
        if (token.Length <= 64 || original.Length <= 32
            || !CryptographicOperations.FixedTimeEquals(token.AsSpan(0, 32), SHA256.HashData(token.AsSpan(32)))
            || !CryptographicOperations.FixedTimeEquals(token.AsSpan(32, 32), original.AsSpan(0, 32)))
            throw new InvalidDataException("偏好回滚摘要不一致");
        var overlay = JsonSerializer.Deserialize<AudioRollback>(token.AsSpan(64));
        if (overlay?.Values is not { Count: > 0 and <= AudioRollbackAccountLimit }
            || overlay.BaseRevision < 0 || overlay.Revision - overlay.BaseRevision < overlay.Values.Count
            || overlay.Revision <= overlay.BaseRevision)
            throw new InvalidDataException("偏好回滚版本或数量无效");
        return overlay;
    }

    private byte[] PrepareAudioRollback(AccountRow row, long expected)
    {
        var current = _lastCommittedSnapshot;
        var committed = Volatile.Read(ref _committedSessionActivity);
        // Flatten a mixed delivery/audio sequence via the original full path. Never
        // stack alternating deltas or reuse an unverified session generation.
        if (!committed.Available || committed.Revision != expected
            || !ReferenceEquals(committed.RollbackSnapshot, current)
            || DeliveryBases.TryGetValue(current, out _) || current.Length <= 32)
            return SerializeRollbackState(_data);

        var original = current;
        var baseRevision = expected;
        Dictionary<string, L12AudioPreferencesView> values;
        if (AudioRollbackBases.TryGetValue(current, out var priorBase))
        {
            var prior = ReadAudioRollback(current, priorBase);
            if (prior.Revision != expected)
                throw new InvalidDataException("偏好回滚代次不同步");
            original = priorBase;
            baseRevision = prior.BaseRevision;
            values = prior.Values;
            if (values.Count == AudioRollbackAccountLimit && !values.ContainsKey(row.Id))
                return SerializeRollbackState(_data);
        }
        else values = new(StringComparer.Ordinal);

        // Only mutate a fresh dictionary. A failed commit must leave the old token intact.
        values[row.Id] = AudioView(row);
        var payload = JsonSerializer.SerializeToUtf8Bytes(new AudioRollback(baseRevision, _data.Version, values));
        var token = new byte[64 + payload.Length];
        original.AsSpan(0, 32).CopyTo(token.AsSpan(32));
        payload.CopyTo(token, 64);
        SHA256.HashData(token.AsSpan(32), token.AsSpan(0, 32));
        AudioRollbackBases.Add(token, original);
        return token;
    }

    private static DataFile RestoreAudioRollback(byte[] token, byte[] original)
    {
        var overlay = ReadAudioRollback(token, original);
        var data = DeserializeCompleteInMemoryState(original);
        if (data.Version != overlay.BaseRevision)
            throw new InvalidDataException("偏好回滚基线版本不一致");
        foreach (var account in data.Accounts)
            if (overlay.Values.Remove(account.Id, out var value))
                SetAudio(account, value ?? throw new InvalidDataException("偏好回滚记录为空"));
        if (overlay.Values.Count != 0)
            throw new InvalidDataException("偏好回滚账号缺失");
        data.BusinessVersion = checked((data.BusinessVersion ?? data.Version) + (overlay.Revision - data.Version));
        data.Version = overlay.Revision;
        return data;
    }

    private static string AudioChecksum(string id, long revision, string payload)
        => Sha256(JsonSerializer.Serialize(new { id, revision, payload }));

    private static void WriteAudioRow(SqliteConnection connection, SqliteTransaction transaction,
        long expected, string accountId, L12AudioPreferencesView value)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var head = ReadMeta(connection, "audio_v1_revision", transaction);
        if (head is null)
        {
            if (ReadMeta(connection, "audio_v1_count", transaction) is not null)
                throw new InvalidDataException("偏好行版本缺失");
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS account_audio_changes(
                    account_id TEXT PRIMARY KEY, revision INTEGER NOT NULL,
                    payload TEXT NOT NULL, checksum TEXT NOT NULL
                ) WITHOUT ROWID;
                CREATE TRIGGER IF NOT EXISTS prevent_stale_audio_fold BEFORE UPDATE ON platform_state
                WHEN EXISTS(SELECT 1 FROM storage_meta WHERE key='audio_v1_revision')
                BEGIN SELECT RAISE(ABORT,'unfolded account audio rows'); END;
                SELECT COUNT(*) FROM account_audio_changes;
                """;
            if (Convert.ToInt64(command.ExecuteScalar()) != 0)
                throw new InvalidDataException("残留偏好行缺少版本");
        }
        else
        {
            command.CommandText = "SELECT COUNT(*) FROM account_audio_changes;";
            if (head != expected.ToString(CultureInfo.InvariantCulture)
                || ReadMeta(connection, "audio_v1_count", transaction) != Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture))
                throw new InvalidDataException("偏好行计数与已提交代次不一致");
        }
        var revision = checked(expected + 1);
        var json = JsonSerializer.Serialize(value);
        command.CommandText = """
            INSERT INTO account_audio_changes(account_id,revision,payload,checksum)
            VALUES($id,$revision,$json,$checksum)
            ON CONFLICT(account_id) DO UPDATE SET revision=excluded.revision,
                payload=excluded.payload,checksum=excluded.checksum;
            SELECT COUNT(*) FROM account_audio_changes;
            """;
        command.Parameters.AddWithValue("$id", accountId);
        command.Parameters.AddWithValue("$revision", revision);
        command.Parameters.AddWithValue("$json", json);
        command.Parameters.AddWithValue("$checksum", AudioChecksum(accountId, revision, json));
        var count = Convert.ToInt64(command.ExecuteScalar());
        SetStorageMeta(connection, transaction, "audio_v1_count", count.ToString(CultureInfo.InvariantCulture));
        SetStorageMeta(connection, transaction, "audio_v1_revision", revision.ToString(CultureInfo.InvariantCulture));
    }

    // Caller holds a single SQL read/write transaction. The core hash covers the unchanged
    // base. Each sparse row checks its key, version and complete value.
    private static void HydrateAudioRows(SqliteConnection connection, SqliteTransaction transaction, DataFile data)
    {
        Dictionary<string, AccountRow>? accounts = null;
        var head = ReadAudioRows(connection, transaction, data.Version, (id, value) =>
        {
            accounts ??= data.Accounts.ToDictionary(a => a.Id, StringComparer.Ordinal);
            if (!accounts.TryGetValue(id, out var account)) throw new InvalidDataException("偏好行与账号或版本不符");
            SetAudio(account, value);
        });
        if (head == data.Version) return;
        data.BusinessVersion = checked((data.BusinessVersion ?? data.Version) + (head - data.Version));
        data.Version = head;
    }

    private long VerifyPendingAudio(SqliteConnection connection, SqliteTransaction transaction, long expected)
    {
        if (!AudioRollbackBases.TryGetValue(_lastCommittedSnapshot, out var original)) return expected;
        var overlay = ReadAudioRollback(_lastCommittedSnapshot, original);
        if (overlay.Revision != expected) throw new InvalidDataException("偏好回滚代次不同步");
        // Compare the durable rows to the committed token, not the mutable
        // account objects which may already contain this transaction's edits.
        var head = ReadAudioRows(connection, transaction, overlay.BaseRevision, (id, value) =>
        {
            if (!overlay.Values.Remove(id, out var prior) || prior != value)
                throw new InvalidDataException("偏好行与已提交回滚记录不符");
        });
        if (head != expected || overlay.Values.Count != 0)
            throw new InvalidDataException("偏好行与已提交回滚版本不符");
        return overlay.BaseRevision;
    }

    private static long ReadAudioRows(SqliteConnection connection, SqliteTransaction transaction,
        long baseRevision, Action<string, L12AudioPreferencesView> accept)
    {
        if (ReadMeta(connection, "audio_v1_revision", transaction) is not { } text)
        {
            if (ReadMeta(connection, "audio_v1_count", transaction) is not null)
                throw new InvalidDataException("偏好版本丢失");
            return baseRevision;
        }
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT storage_revision FROM platform_state WHERE singleton_id=1;";
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var head)
            || head <= baseRevision || Convert.ToInt64(command.ExecuteScalar()) != baseRevision
            || !int.TryParse(ReadMeta(connection, "audio_v1_count", transaction), out var count) || count < 1)
            throw new InvalidDataException("偏好代次与平台快照不一致");
        command.CommandText = "SELECT account_id,revision,payload,checksum FROM account_audio_changes;";
        using var rows = command.ExecuteReader();
        var latest = baseRevision;
        while (rows.Read())
        {
            var id = rows.GetString(0);
            var revision = rows.GetInt64(1);
            var payload = rows.GetString(2);
            if (revision <= baseRevision || revision > head
                || !FixedEquals(rows.GetString(3), AudioChecksum(id, revision, payload)))
                throw new InvalidDataException("偏好行与账号或版本不符");
            accept(id, JsonSerializer.Deserialize<L12AudioPreferencesView>(payload)
                ?? throw new InvalidDataException("空偏好行"));
            latest = Math.Max(latest, revision);
            count--;
        }
        if (count != 0 || latest != head) throw new InvalidDataException("偏好行缺失");
        return head;
    }

    // The enclosing transaction writes the complete hydrated state or rolls back both steps.
    private static long FoldAudioRows(SqliteConnection connection, SqliteTransaction transaction, long expected)
    {
        if (ReadMeta(connection, "audio_v1_revision", transaction) is not { } text)
        {
            if (ReadMeta(connection, "audio_v1_count", transaction) is not null)
                throw new InvalidDataException("偏好行版本缺失");
            return expected;
        }
        if (text != expected.ToString(CultureInfo.InvariantCulture))
            throw new L12PlatformStorageConflictException(expected, ReadStorageRevision(connection, transaction));
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM account_audio_changes;";
        if (ReadMeta(connection, "audio_v1_count", transaction) != Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture))
            throw new InvalidDataException("偏好回填前行数异常");
        command.CommandText = """
            DELETE FROM account_audio_changes;
            DELETE FROM storage_meta WHERE key IN ('audio_v1_revision','audio_v1_count');
            """;
        command.ExecuteNonQuery();
        return ReadStorageRevision(connection, transaction);
    }
}
