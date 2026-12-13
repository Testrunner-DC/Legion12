using System.Globalization;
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
        if (ReadMeta(connection, "audio_v1_revision", transaction) is not { } text)
        {
            if (ReadMeta(connection, "audio_v1_count", transaction) is not null)
                throw new InvalidDataException("偏好版本丢失");
            return;
        }
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT storage_revision FROM platform_state WHERE singleton_id=1;";
        if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var head)
            || head <= data.Version || Convert.ToInt64(command.ExecuteScalar()) != data.Version
            || !int.TryParse(ReadMeta(connection, "audio_v1_count", transaction), out var count) || count < 1)
            throw new InvalidDataException("偏好代次与平台快照不一致");
        var accounts = data.Accounts.ToDictionary(a => a.Id, StringComparer.Ordinal);
        command.CommandText = "SELECT account_id,revision,payload,checksum FROM account_audio_changes;";
        using var rows = command.ExecuteReader();
        var latest = data.Version;
        while (rows.Read())
        {
            var id = rows.GetString(0);
            var revision = rows.GetInt64(1);
            var payload = rows.GetString(2);
            if (revision <= data.Version || revision > head || !accounts.TryGetValue(id, out var account)
                || !FixedEquals(rows.GetString(3), AudioChecksum(id, revision, payload)))
                throw new InvalidDataException("偏好行与账号或版本不符");
            SetAudio(account, JsonSerializer.Deserialize<L12AudioPreferencesView>(payload)
                ?? throw new InvalidDataException("空偏好行"));
            latest = Math.Max(latest, revision);
            count--;
        }
        if (count != 0 || latest != head) throw new InvalidDataException("偏好行缺失");
        data.BusinessVersion = checked((data.BusinessVersion ?? data.Version) + (head - data.Version));
        data.Version = head;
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
