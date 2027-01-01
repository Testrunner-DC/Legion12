using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed record L12PlatformStorageStatusView(
    string Mode,
    string DatabasePath,
    string FallbackJsonPath,
    string? MigrationBackupPath,
    int SchemaVersion,
    bool DatabaseIntegrityValid,
    bool SnapshotChecksumValid,
    bool FallbackMirrorHealthy,
    long StorageRevision,
    long BusinessVersion,
    long RetainedAuditEvents,
    string? Issue,
    L12DeckStorageStatusView? DeckStorage = null,
    // Generation recorded when the compatibility mirror was last written. It always lags the
    // database: ordinary saves do not rewrite a 130 MB offline copy.
    long? FallbackMirrorVersion = null);

public sealed record L12DeckStorageStatusView(
    long Payloads,
    long ActiveAccountDecks,
    long RetainedDeletedAccountDecks,
    long ActivePublishedDecks,
    long PublishedVersions,
    long Likes,
    long TournamentReferences,
    long ContentPayloads,
    long ContentRevisions,
    long DatabaseBytes,
    long WalBytes);

public sealed record L12PlatformRecoveryRehearsalView(
    bool Success,
    string Mode,
    string Source,
    long StorageRevision,
    long BusinessVersion,
    long AuditEvents,
    string? Error,
    DateTimeOffset RehearsedAt);

public class L12PlatformStorageUnavailableException : IOException
{
    public L12PlatformStorageUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
}

public sealed class L12PlatformStorageConflictException : L12PlatformStorageUnavailableException
{
    public long? ExpectedStorageRevision { get; }
    public long? CurrentStorageRevision { get; }
    public L12PlatformStorageConflictException(long expectedRevision, long currentRevision)
        : base("数据已被其他操作更新，未覆盖最新内容；当前编辑已保留，可继续编辑后提交")
        => (ExpectedStorageRevision, CurrentStorageRevision) = (expectedRevision, currentRevision);
    internal L12PlatformStorageConflictException(Exception inner)
        : base("数据已被其他操作更新，未覆盖最新内容；当前编辑已保留，可继续编辑后提交", inner) { }
}

internal sealed class L12PlatformStorageRefreshException(string message, Exception inner)
    : L12PlatformStorageUnavailableException(message, inner);

internal sealed class L12PlatformStorageIncompatibleException(string message)
    : IOException(message);

internal sealed class L12SeasonFinalizationStaleWriteException : L12PlatformStorageUnavailableException
{
    public L12SeasonFinalizationStaleWriteException(string message) : base(message) { }
}

public sealed partial class L12PlatformStore
{
    // One layout per process. Never select it from a database or request.
    internal static int ParsePlatformStorageSchema(string? configured) => configured switch
    {
        null or "15" => 15,
        "16" => 16,
        _ => throw new InvalidOperationException("L12_PLATFORM_STORAGE_SCHEMA 只接受 15 或 16"),
    };

    private static readonly int PlatformStorageSchemaVersion = ParsePlatformStorageSchema(
        Environment.GetEnvironmentVariable("L12_PLATFORM_STORAGE_SCHEMA"));
    private static bool SeparateSnapshotBody => PlatformStorageSchemaVersion == 16;
    private static string CoreBodyTable => SeparateSnapshotBody ? "platform_body" : "platform_state";
    private static string SnapshotSource => SeparateSnapshotBody
        ? "platform_state JOIN platform_body USING(singleton_id)" : "platform_state";
    private const string SplitHeaderUpdate = """
        UPDATE platform_state SET schema_version=$schema, storage_revision=$revision,
            business_version=$business, snapshot_sha256=$checksum, updated_utc=$updated
        WHERE singleton_id=1
        """;

    private static readonly JsonSerializerOptions PlatformSnapshotJsonOptions =
        CreatePlatformJsonOptions(false, includeAuditLedger: false, includeSessions: false,
            includeLoginThrottles: false, includeAccountRelationships: false);
    private static readonly JsonSerializerOptions PlatformMirrorJsonOptions =
        CreatePlatformJsonOptions(true, includeAuditLedger: true, includeSessions: true,
            includeLoginThrottles: true, includeAccountRelationships: true);
    private static readonly JsonSerializerOptions PlatformMigrationJsonOptions = new()
    {
        // A cold process may enumerate the rollback members before any Serialize call.
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        PropertyNameCaseInsensitive = true,
    };

    private string _databasePath = string.Empty;
    private string? _migrationBackupPath;
    private byte[] _lastCommittedSnapshot = [];
    private string _storageMode = "sqlite";
    private string? _storageIssue;
    private bool _storageWritable = true;
    private bool _fallbackMirrorHealthy = true;
    private bool _databaseIntegrityValid = true;
    private bool _snapshotChecksumValid = true;
    internal Action<string>? StorageFailureInjector { get; set; }

    // Per-save audit accounting for the append path. Compared = staged rows that reached the
    // unchanged check (every row the merge read back plus every newly staged one), inserted =
    // rows actually written. Kept as guard assertions: a save that replays its own retained
    // ledger has to show it here.
    internal int LastAuditReusedRows { get; private set; }
    private long _auditComparedRows;
    private long _auditInsertedRows;
    internal (long Compared, long Inserted) LastAuditAppend => (_auditComparedRows, _auditInsertedRows);

    public string TransactionalStoragePath => _databasePath;

    public L12PlatformStorageStatusView StorageStatus()
    {
        lock (_gate)
        {
            var auditCount = _storageWritable ? CountRetainedAuditEvents() : _data.AdminAudit.Count;
            var deckStorage = _storageWritable ? ReadDeckStorageStatus() : null;
            return new L12PlatformStorageStatusView(_storageMode, _databasePath, _path, _migrationBackupPath,
                PlatformStorageSchemaVersion, _databaseIntegrityValid, _snapshotChecksumValid,
                _fallbackMirrorHealthy, _data.Version, _data.BusinessVersion ?? _data.Version, auditCount,
                _storageIssue, deckStorage, _storageWritable ? ReadFallbackMirrorGeneration() : null);
        }
    }

    public L12PlatformRecoveryRehearsalView RehearseStorageRecovery()
    {
        lock (_gate)
        {
            var now = DateTimeOffset.UtcNow;
            if (!_storageWritable)
                return new(false, _storageMode, _databasePath, _data.Version,
                    _data.BusinessVersion ?? _data.Version, _data.AdminAudit.Count,
                    _storageIssue ?? "事务存储当前只读", now);

            var rehearsalPath = _databasePath + $".rehearsal-{Guid.NewGuid():N}.tmp";
            try
            {
                using (var source = OpenDatabase(_databasePath, readOnly: true))
                using (var destination = OpenDatabase(rehearsalPath, readOnly: false, initialize: false))
                    source.BackupDatabase(destination);

                using var recovered = OpenDatabase(rehearsalPath, readOnly: true);
                AssertDatabaseIntegrity(recovered);
                if (SeparateSnapshotBody) RequireSplitLayout(recovered);
                using var transaction = recovered.BeginTransaction(deferred: true);
                var snapshot = ReadSnapshot(recovered, transaction)
                    ?? throw new InvalidDataException("恢复副本缺少平台快照");
                var recoveredData = DeserializeDataAndValidate(snapshot.Json);
                if (!FixedEquals(snapshot.Checksum, Sha256(snapshot.Json)))
                    throw new InvalidDataException("恢复副本快照校验和不匹配");
                ValidateSplitHeader(recovered, transaction, recoveredData);
                HydrateAudioRows(recovered, transaction, recoveredData);
                ValidateRecoveredDeckDomain(recovered, transaction, recoveredData);
                HydrateRankedBroadcastObjects(recovered, recoveredData, transaction);
                transaction.Commit();
                var audits = CountRetainedAuditEvents(recovered);
                return new(true, "sqlite-rehearsal", _databasePath, recoveredData.Version,
                    recoveredData.BusinessVersion ?? recoveredData.Version, audits, null, now);
            }
            catch (Exception error)
            {
                return new(false, "sqlite-rehearsal", _databasePath, _data.Version,
                    _data.BusinessVersion ?? _data.Version, 0, error.Message, now);
            }
            finally
            {
                TryDelete(rehearsalPath);
                TryDelete(rehearsalPath + "-wal");
                TryDelete(rehearsalPath + "-shm");
            }
        }
    }

    private DataFile LoadTransactionalState()
    {
        var databaseExisted = File.Exists(_databasePath);
        try
        {
            if (SeparateSnapshotBody && !databaseExisted)
                throw new L12PlatformStorageIncompatibleException("版本 16 只接受已离线转换的数据库");
            using var connection = OpenDatabase(_databasePath, readOnly: false);
            InitializeStorageSchema(connection);
            AssertDatabaseIntegrity(connection);
            // Keep the two independent reads. A migration, a changed mirror or
            // a concurrent commit can move the authoritative generation in between.
            string? untouchedChecksum = null;
            bool hasSnapshot;
            DataFile data;
            using (var read = connection.BeginTransaction(deferred: true))
            {
                using var input = ReadVerifiedSnapshotInput(connection, read, allowMissing: !SeparateSnapshotBody,
                    checksumFailed: () => _snapshotChecksumValid = false);
                hasSnapshot = input is not null;
                if (input is not null)
                {
                    _snapshotChecksumValid = true;
                    data = input.DeserializeAndValidate();
                    ValidateSplitHeader(connection, read, data);
                    var rawVersion = data.Version;
                    HydrateAudioRows(connection, read, data);
                    if (input.PhysicalUtf8Length >= LargeCoreBytes && rawVersion == data.Version)
                        untouchedChecksum = input.Checksum;
                }
                else data = LoadLegacyForMigration();
            }

            if (!hasSnapshot) PersistInitialSnapshot(connection, data);
            else if (SeparateSnapshotBody)
            {
                // The converted SQLite generation is authoritative. A leftover
                // v15 mirror cannot import over it or stand in for recovery.
                _fallbackMirrorHealthy = false;
            }
            else
            {
                var imported = ImportChangedLegacyMirrorIfNeeded(connection, data);
                if (!ReferenceEquals(imported, data)) untouchedChecksum = null;
                data = imported;
            }

            // The first read may predate a migration, mirror import or a concurrent
            // writer. Only the post-migration capture identifies this in-memory core.
            var captured = EnsureAndHydrateDeckDomainStorage(connection, data, untouchedChecksum,
                out var capturedCoreChecksum, out var capturedCoreBytes);
            data = captured;
            // All three domains share the same rollback generation and one schema transition.
            using (var split = connection.BeginTransaction(deferred: false))
            {
                data = EnsureAndHydrateAccountSessionStorage(connection, split, data);
                data = EnsureAndHydrateLoginThrottleStorage(connection, split, data);
                data = EnsureAndHydrateAccountRelationshipStorage(connection, split, data);
                SetStorageSchemaVersion(connection, split, PlatformStorageSchemaVersion);
                split.Commit();
            }
            HydrateRankedBroadcastObjects(connection, data);
            MergeIndependentAudit(connection, data);
            _lastCommittedSnapshot = capturedCoreBytes >= LargeCoreBytes && ReferenceEquals(captured, data)
                ? PreparePartitionedRollback(data, capturedCoreChecksum, default, capturedCoreBytes, null, out _)
                : SerializeRollbackState(data);
            // Only a candidate for low-priority delivery. The transaction must
            // still verify the revision, every core byte and the SQL delivery rows.
            if (ReferenceEquals(captured, data))
                _rankedBroadcastReadAnchor = new(capturedCoreChecksum, _lastCommittedSnapshot, new(data), FromStartup: true);
            _storageMode = "sqlite";
            _storageWritable = true;
            _databaseIntegrityValid = true;
            return data;
        }
        catch (Exception databaseError)
        {
            _databaseIntegrityValid = false;
            _storageWritable = false;
            _storageMode = databaseError is L12PlatformStorageIncompatibleException
                ? "unavailable"
                : databaseExisted ? "json-fallback-readonly" : "unavailable";
            _storageIssue = $"事务存储不可用：{databaseError.Message}";
            if (SeparateSnapshotBody || databaseError is L12PlatformStorageIncompatibleException)
                throw new L12PlatformStorageUnavailableException(_storageIssue, databaseError);
            if (!File.Exists(_path))
                throw new L12PlatformStorageUnavailableException(_storageIssue, databaseError);

            try
            {
                var fallbackJson = File.ReadAllText(_path);
                if (!HasCompleteLegacyDeckDomain(fallbackJson))
                    throw new InvalidDataException("紧凑 JSON 镜像不包含可独立恢复的完整牌库正文");
                var fallback = DeserializeDataAndValidate(fallbackJson);
                ValidateCompactRuntimeDeckDomain(fallback);
                // The offline copy is an older generation by design: ordinary saves never rewrite
                // a 130 MB mirror. Say so instead of letting a recovery read look current.
                _storageIssue += $"；正在使用 JSON 镜像代次 {fallback.Version}，其后的写入不在该恢复副本内";
                _lastCommittedSnapshot = SerializeRollbackState(fallback);
                return fallback;
            }
            catch (Exception fallbackError)
            {
                throw new L12PlatformStorageUnavailableException(
                    $"事务存储和 JSON 回退均不可用：{fallbackError.Message}", databaseError);
            }
        }
    }

    private DataFile LoadLegacyForMigration()
    {
        if (!File.Exists(_path)) return new DataFile { BusinessVersion = 0 };
        var legacyJson = File.ReadAllText(_path);
        var data = DeserializeDataAndValidate(legacyJson);
        _migrationBackupPath = _path + ".pre-sqlite.bak";
        if (!File.Exists(_migrationBackupPath)) File.Copy(_path, _migrationBackupPath, false);
        return data;
    }

    private DataFile ImportChangedLegacyMirrorIfNeeded(SqliteConnection connection, DataFile databaseData)
    {
        if (!File.Exists(_path))
        {
            _fallbackMirrorHealthy = false;
            return databaseData;
        }

        var legacyJson = File.ReadAllText(_path);
        var currentHash = Sha256(legacyJson);
        var recordedHash = ReadMeta(connection, "fallback_json_sha256");
        if (FixedEquals(currentHash, recordedHash)) return databaseData;

        if (!HasCompleteLegacyDeckDomain(legacyJson))
        {
            _fallbackMirrorHealthy = false;
            return databaseData;
        }

        DataFile legacyData;
        try
        {
            legacyData = DeserializeDataAndValidate(legacyJson);
        }
        catch
        {
            _fallbackMirrorHealthy = false;
            return databaseData;
        }

        if (legacyData.Version <= databaseData.Version)
        {
            _fallbackMirrorHealthy = false;
            return databaseData;
        }

        _migrationBackupPath = _path + ".external-import.bak";
        if (!File.Exists(_migrationBackupPath)) File.Copy(_path, _migrationBackupPath, false);
        PersistInitialSnapshot(connection, legacyData);
        return legacyData;
    }

    // This writer is unpooled. Its synchronous disposal can outlast COMMIT;
    // keep that interval distinct from transaction disposal and publication.
    private readonly ref struct SaveConnection
    {
        internal readonly SqliteConnection Connection;
        private readonly ref L12SavePhases _phases;

        internal SaveConnection(SqliteConnection connection, ref L12SavePhases phases)
        {
            Connection = connection;
            _phases = ref phases;
        }

        public void Dispose()
        {
            if (!L12ExperienceMetrics.Enabled) { Connection.Dispose(); return; }
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try { Connection.Dispose(); }
            catch { _phases.ConnectionCloseFailed = true; throw; }
            finally { _phases.ConnectionClose = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds; }
        }
    }

    private void PersistTransactionalData(bool businessChange,
        Action<SqliteConnection, SqliteTransaction>? objectWrite,
        bool privateDeckObjectWrite, SaveEntry entry, AccountRow? audioOnly = null,
        Action<SqliteConnection, SqliteTransaction>? scopedSync = null, bool auditOutcome = false)
    {
        var operationMetric = L12PlatformOperationMetrics.Begin();
        var walBefore = L12ExperienceMetrics.WalSize(_databasePath);
        long changes = -1, snapshotBytes = 0;
        double commitMs = -1;
        var phases = new L12SavePhases { DirectRankedSettlement = entry == SaveEntry.Ranked && scopedSync is not null };
        var committed = false;
        var operationSucceeded = false;
        LastAuditReusedRows = 0;
        _auditComparedRows = 0;
        _auditInsertedRows = 0;
        var chatAccountDeletions = _pendingChatAccountDeletions.ToArray();
        try
        {
        IDisposable? deployment;
        try { deployment = EnterDeploymentMutation(); }
        catch (L12DeploymentBarrierClosedException)
        {
            // Legacy direct mutators call Save after staging in-memory changes.
            // Reject before opening SQLite and restore the last committed generation.
            RestoreLastCommittedSnapshot();
            throw;
        }
        using var deploymentGuard = deployment;
        if (!_storageWritable)
        {
            RestoreLastCommittedSnapshot();
            throw new L12PlatformStorageUnavailableException(_storageIssue ?? "事务存储处于只读回退模式");
        }

        try
        {
            phases.Start();
            using var writer = new SaveConnection(OpenDatabase(_databasePath, readOnly: false), ref phases);
            var connection = writer.Connection;
            if (audioOnly is null)
            {
                if (SeparateSnapshotBody || scopedSync is not null) ConfigureAccountWrite(connection);
                else if (objectWrite is null) InitializeStorageSchema(connection);
            }
            var expectedRevision = _data.Version;
            // Deck objects, session rows and hot profile changes share the same
            // core proof. Their transaction-specific writes and CAS still run first.
            // A standalone audit outcome still performs the normal domain sync and
            // independent audit append. Changed command history fails the core proof.
            var eligible = (entry is SaveEntry.Registration or SaveEntry.Login or SaveEntry.LoginDenied or SaveEntry.Friend
                    or SaveEntry.Logout or SaveEntry.PrivateDeck or SaveEntry.Settings or SaveEntry.Ranked
                    // Standalone audit outcomes retain their full fold for pending preferences.
                    || (auditOutcome && entry == SaveEntry.Admin && !businessChange
                        && !AudioRollbackBases.TryGetValue(_lastCommittedSnapshot, out _)))
                && (objectWrite is null || privateDeckObjectWrite) && chatAccountDeletions.Length == 0
                && audioOnly is null;
            if (eligible && Environment.Is64BitProcess
                && RollbackHistory.TryGetValue(HistoryBase(_lastCommittedSnapshot), out var priorCore)
                && priorCore.CoreBytes >= LargeCoreBytes && priorCore.Proof is not null)
            {
                // Read the immutable part of a large snapshot through SQLite's bounded
                // read-only mapping. This private, unpooled connection closes after the
                // save. SQLite can cap/disable mapping and still uses its pager for WAL.
                // Never skip checking the original bytes, even on a history hit.
                using var mapping = connection.CreateCommand();
                var memory = GC.GetGCMemoryInfo();
                var limit = SnapshotMappingLimit(priorCore.CoreBytes, memory.TotalAvailableMemoryBytes,
                    memory.HighMemoryLoadThresholdBytes, memory.MemoryLoadBytes);
                mapping.CommandText = FormattableString.Invariant($"PRAGMA mmap_size={limit};");
                phases.MappingLimit = mapping.ExecuteScalar() is long applied ? applied : null;
            }
            _data.BusinessVersion ??= _data.Version;
            _data.Version++;
            if (businessChange) _data.BusinessVersion++;
            phases.OpenAndSchema = phases.ElapsedMs();
            phases.Start();
            using var transaction = BeginSaveTransaction(connection, ref phases);
            if (SeparateSnapshotBody || scopedSync is not null) RequireAccountWriteSchema(connection, transaction);
            var initialChanges = L12ExperienceMetrics.Changes(connection);
            // Filter migrated identities once, inside this transaction.
            var beforeMerge = phases.ElapsedMs();
            var validatedAudit = audioOnly is null
                ? MergeIndependentAudit(connection, _data, transaction, prepareAppend: true) : null;
            if (validatedAudit is not null)
            {
                phases.MergeAudit = phases.ElapsedMs() - beforeMerge;
                phases.AuditRows = validatedAudit.CheckedRows;
                phases.ReusedAuditRows = validatedAudit.ReusedRows;
            }
            LastAuditReusedRows = phases.ReusedAuditRows;
            var completedFinalizationRevision = ReadLatestSeasonFinalizationRevision(connection, transaction);
            if (expectedRevision < completedFinalizationRevision)
                throw new L12SeasonFinalizationStaleWriteException(
                    $"平台状态版本 {expectedRevision} 早于已完成赛季结算版本 {completedFinalizationRevision}，请重试原操作");
            if (!privateDeckObjectWrite)
            {
                var currentRevision = ReadStorageRevision(connection, transaction);
                if (currentRevision != expectedRevision)
                    throw new L12PlatformStorageConflictException(expectedRevision, currentRevision);
            }
            string? snapshotChecksum = null;
            phases.AdmissionAndAudit = phases.ElapsedMs();
            phases.Start();
            HistoryCheck historyCheck = default;
            byte[]? capturedHistory = null;
            using var encodedAccounts = eligible && _data.Accounts.Count >= RollbackAccounts.MinimumRows
                ? new RollbackAccounts() : null;
            var suffixCapacity = 0;
            bool patched = false, skipped = false;
            if (audioOnly is not null)
            {
                WriteAudioRow(connection, transaction, expectedRevision, audioOnly.Id, AudioView(audioOnly));
                phases.DomainSync = phases.ElapsedMs();
            }
            else
            {
                if (scopedSync is not null)
                    scopedSync(connection, transaction);
                else
                {
                    if (objectWrite is null) PersistDeckDomainSnapshot(connection, transaction, _data);
                    else objectWrite(connection, transaction);
                    if (privateDeckObjectWrite)
                    {
                        var currentStorageRevision = ReadStorageRevision(connection, transaction);
                        if (currentStorageRevision != expectedRevision)
                            throw new L12PrivateDeckStorageConflictException(expectedRevision, currentStorageRevision);
                    }
                    SynchronizeRankedBroadcastObjectsForFullSave(connection, transaction, _data);
                    if (objectWrite is null && chatAccountDeletions.Length != 0)
                        SynchronizeChatAccountDeletions(connection, transaction, _data, chatAccountDeletions);
                    SynchronizeAccountSessionRows(connection, transaction, _data.Sessions);
                    SynchronizeLoginThrottleRows(connection, transaction, _data.LoginThrottles);
                    SynchronizeFriendRows(connection, transaction, _data.Friends);
                    SynchronizeBlockedAccountRows(connection, transaction, _data.BlockedAccounts);
                }
                StorageFailureInjector?.Invoke("before-snapshot-write");
                phases.DomainSync = phases.ElapsedMs();
                var snapshot = PrepareSmallMutation(connection, transaction, expectedRevision, eligible, entry,
                    ref phases, out patched, out skipped, out historyCheck, out suffixCapacity, encodedAccounts);
                if (privateDeckObjectWrite) StorageFailureInjector?.Invoke("before-private-deck-snapshot");
                // Reuse the size already computed by the serializer. Never walk the snapshot again.
                snapshotBytes = snapshot.JsonValue switch
                {
                    StreamedCoreSnapshot streamed => streamed.ByteLength,
                    byte[] bytes => bytes.Length,
                    string legacy => (long)legacy.Length * sizeof(char),
                    _ => 0,
                };
                snapshotChecksum = snapshot.Checksum;
                if (!patched)
                {
                    UpsertSnapshotCas(connection, transaction, snapshot, snapshotChecksum,
                        _data, expectedRevision, privateDeckObjectWrite, ref phases);
                }
                phases.Start();
                if (!patched && snapshot.JsonValue is StreamedCoreSnapshot { ReservedSuffix: true } complete)
                {
                    suffixCapacity = VerifySuffix(connection, complete);
                    if (suffixCapacity > 0) capturedHistory = complete.CompressedHistory;
                }
                StorageFailureInjector?.Invoke("before-audit-append");
                AppendIndependentAudit(connection, transaction, _data.AdminAudit, validatedAudit);
                StorageFailureInjector?.Invoke("after-audit-append");
                phases.VerifyAndAppend = phases.ElapsedMs();
            }
            StorageFailureInjector?.Invoke("before-commit");
            phases.Start();
            var reusedHistory = false;
            var rollbackSnapshot = audioOnly is not null && businessChange && chatAccountDeletions.Length == 0
                ? PrepareAudioRollback(audioOnly, expectedRevision)
                : snapshotBytes >= LargeCoreBytes && snapshotChecksum is not null
                ? PreparePartitionedRollback(_data, snapshotChecksum, historyCheck, checked((int)snapshotBytes),
                    suffixCapacity, out reusedHistory, encodedAccounts?.Json ?? default, capturedHistory)
                : SerializeRollbackState(_data);
            phases.RollbackImage = phases.ElapsedMs();
            phases.Start();
            phases.ReusedHistory = reusedHistory;
            var sessionActivity = PrepareCommittedSessionActivityMeasured(_data, rollbackSnapshot);
            // Account-only saves do not synchronize deliveries. This is a candidate:
            // every reader compares the actual SQL rows before using the generation.
            var broadcastReadAnchor = snapshotChecksum is null ? null
                : PrepareRankedBroadcastReadAnchor(_data, rollbackSnapshot, snapshotChecksum);
            phases.IndexAndAnchor = phases.ElapsedMs();
            StorageFailureInjector?.Invoke("after-rollback-serialize");
            var commitAt = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SqliteCommit))
                    transaction.Commit();
                committed = true;
            }
            finally { commitMs = System.Diagnostics.Stopwatch.GetElapsedTime(commitAt).TotalMilliseconds; }
            _lastCommittedSnapshot = rollbackSnapshot;
            LastSaveSkippedCoreEncoding = skipped;
            LastSavePatchedCore = patched;
            LastSuffixOutcome = phases.SuffixOutcome;
            LastSuffixAttemptMs = phases.SuffixAttempt;
            LastSuffixTimings = phases.SuffixTimings;
            LastSaveReusedHistory = reusedHistory;
            LastSaveCapturedHistory = capturedHistory is not null;
            PublishCommittedSessionActivity(sessionActivity);
            _rankedBroadcastReadAnchor = broadcastReadAnchor;
            var finalChanges = L12ExperienceMetrics.Changes(connection);
            if (initialChanges >= 0 && finalChanges >= initialChanges) changes = finalChanges - initialChanges;
            _storageIssue = null;
        }
        catch (L12PrivateDeckMutationConflictException)
        {
            RefreshTransactionalStateAfterConflict();
            throw;
        }
        catch (L12PlatformStorageConflictException)
        {
            RefreshTransactionalStateAfterConflict();
            throw;
        }
        catch (L12SeasonFinalizationStaleWriteException error)
        {
            RefreshTransactionalStateAfterConflict();
            _storageIssue = error.Message;
            throw;
        }
        catch (Exception error)
        {
            ReportStorageFailure("平台事务提交", error);
            RestoreLastCommittedSnapshot();
            _storageIssue = $"平台事务提交失败：{error.Message}";
            throw new L12PlatformStorageUnavailableException(_storageIssue, error);
        }

        operationSucceeded = true;
        }
        finally
        {
            foreach (var accountId in chatAccountDeletions)
                _pendingChatAccountDeletions.Remove(accountId);
            var sample = operationMetric.Stop();
            L12PlatformOperationMetrics.RecordOperation(sample,
                L12PlatformOperationKind.TransactionalSave, !operationSucceeded);
            L12ExperienceMetrics.Current.Saved(entry, sample, operationSucceeded, changes, snapshotBytes,
                walBefore, L12ExperienceMetrics.WalSize(_databasePath), commitMs, committed, phases);
        }
    }

    // The caller starts the admission clock immediately before this call.
    // A failed BEGIN also consumes time, but failures before it have no sample.
    private static SqliteTransaction BeginSaveTransaction(SqliteConnection connection, ref L12SavePhases phases)
    {
        try
        {
            var transaction = connection.BeginTransaction(deferred: false);
            phases.BeginSucceeded = true;
            return transaction;
        }
        finally { phases.BeginTransaction = phases.ElapsedMs(); }
    }

    private void RefreshTransactionalStateAfterConflict()
    {
        var operationMetric = L12PlatformOperationMetrics.Begin();
        var operationSucceeded = false;
        try
        {
        try
        {
            // Conflict recovery is a read of one committed database generation, not
            // startup migration or a legacy JSON import. Never claim a fallback is fresh.
            StorageFailureInjector?.Invoke("before-conflict-refresh");
            using var connection = OpenDatabase(_databasePath, readOnly: true);
            using var transaction = connection.BeginTransaction(deferred: true);
            using var stored = PrepareVerifiedSnapshotInput(connection, transaction);
            DataFile latest;
            using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.Hydration))
            {
                latest = stored.DeserializeAndValidate();
                HydrateAudioRows(connection, transaction, latest);
                if (latest.Version != ReadStorageRevision(connection, transaction))
                    throw new InvalidDataException("冲突刷新平台版本不一致");
                StorageFailureInjector?.Invoke("after-conflict-snapshot-read");
                HydrateDeckDomain(connection, latest, transaction);
                HydrateRankedBroadcastObjects(connection, latest, transaction);
                MergeIndependentAudit(connection, latest, transaction);
            }
            var rollbackSnapshot = SerializeRollbackState(latest);
            var sessionActivity = PrepareCommittedSessionActivityMeasured(latest, rollbackSnapshot);
            transaction.Commit();
            _data = latest;
            _lastCommittedSnapshot = rollbackSnapshot;
            PublishCommittedSessionActivity(sessionActivity);
            _storageIssue = null;
            operationSucceeded = true;
        }
        catch (Exception refreshError)
        {
            // No further writes until a successful explicit recovery/restart. Do not
            // erase the failure merely because the (possibly stale) JSON is readable.
            _storageWritable = false;
            _storageMode = "unavailable";
            _databaseIntegrityValid = false;
            // A healthy old rollback cache is not proof of the latest database authority.
            PublishCommittedSessionActivity(UnavailableSessionActivity);
            RestoreLastCommittedSnapshot();
            _storageIssue = $"平台保存冲突后数据库刷新失败：{refreshError.Message}";
            throw new L12PlatformStorageRefreshException(_storageIssue, refreshError);
        }
        }
        finally
        {
            L12PlatformOperationMetrics.RecordOperation(operationMetric.Stop(),
                L12PlatformOperationKind.Recovery, !operationSucceeded);
        }
    }

    private sealed record SeasonFinalizationStorageMutation<T>(
        bool Changed,
        T Result,
        Action<long>? BeforeCommit = null);

    private T ExecuteSeasonFinalizationStorageMutation<T>(
        Func<SqliteConnection, SqliteTransaction, SeasonFinalizationStorageMutation<T>> action,
        Func<DataFile, SeasonFinalizationStorageMutation<T>?>? unchangedCoreRead = null)
    {
        var operationMetric = L12PlatformOperationMetrics.Begin();
        var waitMetric = default(L12PlatformMetricMeasurement);
        var waitSample = default(L12PlatformMetricSample);
        var holdSample = default(L12PlatformMetricSample);
        var lockMeasured = false;
        var operationSucceeded = false;
        try
        {
        using var deployment = EnterDeploymentMutation();
        waitMetric = L12PlatformOperationMetrics.Begin();
        lock (_gate)
        {
            lockMeasured = true;
            waitSample = waitMetric.Stop();
            var holdMetric = L12PlatformOperationMetrics.Begin();
            try
            {
            if (!_storageWritable)
                throw new L12PlatformStorageUnavailableException(
                    _storageIssue ?? "事务存储处于只读回退模式");

            var previous = _data;
            var sessionAuthorityRequiresRefresh = true;
            try
            {
                using var connection = OpenDatabase(_databasePath, readOnly: false);
                InitializeStorageSchema(connection);
                using var transaction = connection.BeginTransaction(deferred: false);
                // Only a pure core-state no-op may reuse the existing authority. The
                // shared anchor verifies every core byte in this held SQL transaction;
                // it does not turn a revision match into permission to use stale auth.
                // Do not run the general mutation callback against the live cache.
                if (unchangedCoreRead is not null
                    // This is only a negative prefilter: stale data can choose the
                    // full path, never authorize a return. Due work must not pay
                    // for a second whole-core scan before its ordinary refresh.
                    && unchangedCoreRead(previous) is { Changed: false }
                    && TryReadUnchangedRankedBroadcastProjection(connection, transaction, out var unchanged)
                    && unchangedCoreRead(unchanged) is { Changed: false } noOp)
                {
                    transaction.Rollback();
                    _storageIssue = null;
                    operationSucceeded = true;
                    return noOp.Result;
                }
                using var stored = PrepareVerifiedSnapshotInput(connection, transaction);
                DataFile latest;
                using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.Hydration))
                {
                    latest = stored.DeserializeAndValidate();
                    HydrateAudioRows(connection, transaction, latest);
                    var committedSessionActivity = Volatile.Read(ref _committedSessionActivity);
                    sessionAuthorityRequiresRefresh = !committedSessionActivity.Available
                        || committedSessionActivity.Revision != latest.Version;
                    // The new platform revision and normalized decks must be read from
                    // the same database generation, even for a no-op claim/preview.
                    HydrateDeckDomain(connection, latest, transaction);
                    HydrateAccountSessions(connection, latest, transaction);
        HydrateLoginThrottles(connection, latest, transaction);
        HydrateAccountRelationshipStorage(connection, latest, transaction);
                    HydrateRankedBroadcastObjects(connection, latest, transaction);
                }
                var validatedAudit = MergeIndependentAudit(connection, latest, transaction, prepareAppend: true);
                _data = latest;
                var mutation = action(connection, transaction);
                if (!mutation.Changed)
                {
                    var unchangedRollbackSnapshot = SerializeRollbackState(_data);
                    var unchangedSessionActivity = PrepareCommittedSessionActivityMeasured(
                        _data, unchangedRollbackSnapshot);
                    var unchangedReadAnchor = PrepareRankedBroadcastReadAnchor(
                        _data, unchangedRollbackSnapshot, stored.Checksum);
                    transaction.Rollback();
                    _lastCommittedSnapshot = unchangedRollbackSnapshot;
                    PublishCommittedSessionActivity(unchangedSessionActivity);
                    _rankedBroadcastReadAnchor = unchangedReadAnchor;
                    _storageIssue = null;
                    operationSucceeded = true;
                    return mutation.Result;
                }

                _data.BusinessVersion ??= _data.Version;
                _data.Version++;
                _data.BusinessVersion++;
                SynchronizeRankedBroadcastObjectsForFullSave(connection, transaction, _data);
                var snapshot = PrepareCoreSnapshot(_data, connection, transaction);
                var preparedMirror = PrepareFallbackMirror(_data);
                UpsertSnapshot(connection, transaction, snapshot, snapshot.Checksum,
                    preparedMirror.Checksum, _data);
                AppendIndependentAudit(connection, transaction, _data.AdminAudit, validatedAudit);
                mutation.BeforeCommit?.Invoke(_data.Version);
                StorageFailureInjector?.Invoke("before-season-finalization-commit");
                var rollbackSnapshot = SerializeRollbackState(_data);
                var sessionActivity = PrepareCommittedSessionActivityMeasured(_data, rollbackSnapshot);
                StorageFailureInjector?.Invoke("after-season-rollback-serialize");
                transaction.Commit();
                _lastCommittedSnapshot = rollbackSnapshot;
                PublishCommittedSessionActivity(sessionActivity);
                _storageIssue = null;
                try
                {
                    WriteFallbackMirror(preparedMirror);
                    _fallbackMirrorHealthy = true;
                }
                catch (Exception mirrorError)
                {
                    _fallbackMirrorHealthy = false;
                    _storageIssue = $"SQLite 已提交，但 JSON 兼容镜像更新失败：{mirrorError.Message}";
                }
                operationSucceeded = true;
                return mutation.Result;
            }
            catch (L12OperationsConfigException)
            {
                _data = previous;
                if (sessionAuthorityRequiresRefresh) PublishCommittedSessionActivity(UnavailableSessionActivity);
                throw;
            }
            catch (L12PlatformStorageUnavailableException)
            {
                _data = previous;
                if (sessionAuthorityRequiresRefresh) PublishCommittedSessionActivity(UnavailableSessionActivity);
                throw;
            }
            catch (Exception error)
            {
                _data = previous;
                if (sessionAuthorityRequiresRefresh) PublishCommittedSessionActivity(UnavailableSessionActivity);
                _storageIssue = $"赛季结算事务提交失败：{error.Message}";
                throw new L12PlatformStorageUnavailableException(_storageIssue, error);
            }
            }
            finally { holdSample = holdMetric.Stop(); }
        }
        }
        finally
        {
            if (lockMeasured)
            {
                L12PlatformOperationMetrics.RecordLockWait(waitSample);
                L12PlatformOperationMetrics.RecordLockHold(holdSample);
            }
            L12PlatformOperationMetrics.RecordOperation(operationMetric.Stop(),
                L12PlatformOperationKind.SeasonFinalization, !operationSucceeded);
        }
    }

    private T ExecuteSeasonIdentityStorageMutation<T>(
        Func<SqliteConnection, SqliteTransaction, SeasonFinalizationStorageMutation<T>> action)
        => ExecuteSeasonFinalizationStorageMutation(action);

    private void PersistInitialSnapshot(SqliteConnection connection, DataFile data)
    {
        FilterMigratedAuditSnapshot(connection, data);
        WriteDeckMigrationBackup(data);
        using var transaction = connection.BeginTransaction();
        var initialLegacyProjection = ReadSnapshot(connection, transaction) is null;
        PersistDeckDomainSnapshot(connection, transaction, data);
        VerifyDeckDomainSnapshot(connection, transaction, data);
        SetStorageMeta(connection, transaction, DeckDomainStateKey, DeckDomainActiveState);
        SynchronizeAccountSessionRows(connection, transaction, data.Sessions);
        SynchronizeLoginThrottleRows(connection, transaction, data.LoginThrottles);
        SynchronizeFriendRows(connection, transaction, data.Friends);
        SynchronizeBlockedAccountRows(connection, transaction, data.BlockedAccounts);
        SynchronizeRankedBroadcastObjectsForFullSave(connection, transaction, data,
            allowLegacyDeliveryImport: initialLegacyProjection);
        var snapshot = PrepareCoreSnapshot(data, connection, transaction);
        var preparedMirror = PrepareFallbackMirror(data);
        UpsertSnapshot(connection, transaction, snapshot, snapshot.Checksum, preparedMirror.Checksum, data);
        AppendIndependentAudit(connection, transaction, data.AdminAudit);
        var rollbackSnapshot = SerializeRollbackState(data);
        var sessionActivity = PrepareCommittedSessionActivityMeasured(data, rollbackSnapshot);
        transaction.Commit();
        _lastCommittedSnapshot = rollbackSnapshot;
        PublishCommittedSessionActivity(sessionActivity);
        try
        {
            WriteFallbackMirror(preparedMirror);
            _fallbackMirrorHealthy = true;
        }
        catch (Exception error)
        {
            _fallbackMirrorHealthy = false;
            _storageIssue = $"事务存储已建立，但 JSON 兼容镜像更新失败：{error.Message}";
        }
    }

    private static void UpsertSnapshot(SqliteConnection connection, SqliteTransaction transaction,
        CoreSnapshot snapshot, string snapshotChecksum, string mirrorChecksum, DataFile data)
    {
        FoldAudioRows(connection, transaction, data.Version - 1);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var stateSql = SeparateSnapshotBody ? SplitHeaderUpdate + ";" : $"""
            INSERT INTO platform_state(singleton_id, schema_version, storage_revision, business_version,
                                       snapshot_json, snapshot_sha256, updated_utc)
            VALUES(1,$schema,$revision,$business,{CoreSnapshotSqlValue(snapshot)},$checksum,$updated)
            ON CONFLICT(singleton_id) DO UPDATE SET
                schema_version=excluded.schema_version,
                storage_revision=excluded.storage_revision,
                business_version=excluded.business_version,
                snapshot_json=excluded.snapshot_json,
                snapshot_sha256=excluded.snapshot_sha256,
                updated_utc=excluded.updated_utc;
            """;
        command.CommandText = stateSql + """
            INSERT INTO storage_meta(key,value) VALUES('fallback_json_sha256',$mirror)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value;
            -- The generation the mirror on disk belongs to. Ordinary saves do not rewrite the
            -- mirror, so this lags storage_revision by design; keeping it lets the status view
            -- and the JSON fallback report how much history a recovery copy is missing.
            INSERT INTO storage_meta(key,value) VALUES('fallback_json_generation',$revision)
            ON CONFLICT(key) DO UPDATE SET value=excluded.value;
            """;
        command.Parameters.AddWithValue("$schema", PlatformStorageSchemaVersion);
        command.Parameters.AddWithValue("$revision", data.Version);
        command.Parameters.AddWithValue("$business", data.BusinessVersion ?? data.Version);
        if (!SeparateSnapshotBody) command.Parameters.AddWithValue("$json", CoreSnapshotParameter(snapshot));
        command.Parameters.AddWithValue("$checksum", snapshotChecksum);
        command.Parameters.AddWithValue("$updated", DateTimeOffset.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$mirror", mirrorChecksum);
        command.ExecuteNonQuery();
        WriteCoreSnapshotPayload(connection, transaction, snapshot);
    }

    private void AppendIndependentAudit(SqliteConnection connection, SqliteTransaction transaction,
        IEnumerable<AdminAuditRow> audits, ValidatedAuditAppend? validatedAudit = null)
    {
        var pending = audits.ToDictionary(row => row.Id, StringComparer.Ordinal);
        validatedAudit?.RequireScope(connection, transaction);
        var present = validatedAudit is null ? ValidateExistingAuditRows(connection, transaction, pending) : null;
        foreach (var audit in pending.Values)
        {
            _auditComparedRows++;
            if (validatedAudit?.ContainsUnchanged(audit) ?? present!.Contains(audit.Id)) continue;
            var payload = JsonSerializer.Serialize(audit, PlatformSnapshotJsonOptions);
            using var command = CreateAuditInsert(connection, transaction, audit, payload, Sha256(payload), ignore: false);
            if (command.ExecuteNonQuery() != 1)
                throw new InvalidDataException("审计追加未写入唯一事件");
            _auditInsertedRows++;
        }
    }

    private static HashSet<string> ValidateExistingAuditRows(SqliteConnection connection,
        SqliteTransaction? transaction, IReadOnlyDictionary<string, AdminAuditRow> pending)
    {
        var present = new HashSet<string>(StringComparer.Ordinal);
        using (var existing = connection.CreateCommand())
        {
            existing.Transaction = transaction;
            existing.CommandText = """
                SELECT id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256
                FROM admin_audit_events WHERE id IN (SELECT value FROM json_each($ids));
                """;
            existing.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(pending.Keys));
            using var reader = existing.ExecuteReader();
            while (reader.Read())
            {
                var previous = pending[reader.GetString(0)];
                var row = ReadValidatedAudit(reader, previous);
                if (!ReferenceEquals(row, previous)
                    && JsonSerializer.Serialize(previous, PlatformSnapshotJsonOptions)
                        != JsonSerializer.Serialize(row, PlatformSnapshotJsonOptions))
                    throw new InvalidDataException("独立审计事件同一标识存在冲突正文");
                present.Add(row.Id);
            }
        }
        return present;
    }

    private IReadOnlyList<L12AdminAuditView> QueryAdminAudit(string? category, int limit, string? outcome,
        string? actorId, string? commandId, string? correlationId)
        => ReadAuditWindow(category, Math.Clamp(limit, 1, 1000), outcome, actorId, commandId,
            correlationId, null, null, null, false).Items;

    internal L12HistoryPage<L12AdminAuditView> AuditPage(string? category, int limit, string? outcome,
        string? actorId, string? commandId, string? correlationId, string? eventId, string? targetAccountId,
        L12HistoryKey? after, DateTimeOffset? fromUtc = null, DateTimeOffset? untilUtc = null)
    {
        try
        {
            return ReadAuditWindow(category, limit, outcome, actorId, commandId, correlationId,
                eventId, targetAccountId, after, true, fromUtc, untilUtc);
        }
        catch (SqliteException error)
        { throw new L12PlatformStorageUnavailableException("完整审计账本当前不可读", error); }
    }

    private L12HistoryPage<L12AdminAuditView> ReadAuditWindow(string? category, int limit, string? outcome,
        string? actorId, string? commandId, string? correlationId, string? eventId, string? targetAccountId,
        L12HistoryKey? after, bool paged, DateTimeOffset? fromUtc = null, DateTimeOffset? untilUtc = null)
    {
        if (!Volatile.Read(ref _storageWritable) || !Volatile.Read(ref _committedSessionActivity).Available)
            throw new L12PlatformStorageUnavailableException("完整审计账本当前不可读");

        using var connection = OpenDatabase(_databasePath, readOnly: true);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256
            FROM admin_audit_events
            WHERE (id != json_extract(payload_json,'$.Id')
                OR NOT EXISTS(SELECT 1 FROM admin_audit_migrations WHERE event_id=json_extract(payload_json,'$.Id')))
              AND ($category IS NULL OR category=$category OR json_extract(payload_json,'$.Category')=$category)
              AND ($outcome IS NULL OR outcome=$outcome OR json_extract(payload_json,'$.Outcome')=$outcome)
              AND ($actor IS NULL OR actor_id=$actor OR json_extract(payload_json,'$.ActorId')=$actor)
              AND ($command IS NULL OR command_id=$command OR json_extract(payload_json,'$.CommandId')=$command)
              AND ($correlation IS NULL OR correlation_id=$correlation OR json_extract(payload_json,'$.CorrelationId')=$correlation)
              AND ($event IS NULL OR id=$event)
              AND ($target IS NULL OR
                  (category='account' AND (
                     (json_extract(payload_json,'$.Action') IN ('username-changed','username-self-change',
                         'username-request-approved','logical-delete','director-grant','director-revoke')
                      AND json_extract(payload_json,'$.Target')=$target)
                     OR (json_extract(payload_json,'$.Action') IN ('ranked-ban-set','ranked-ban-clear',
                         'tournament-reputation-fact') AND json_extract(payload_json,'$.Target')='account:'||$target)))
                  OR (category='command' AND (
                     (json_extract(payload_json,'$.Action') IN ('account.role.set','account.status.set',
                          'account.password-admin-reset','account.logical-delete','reputation.account-revoke')
                          AND json_extract(payload_json,'$.Target')='account:'||$target)
                     OR (json_extract(payload_json,'$.Action')='account.sessions.revoke-all'
                          AND json_extract(payload_json,'$.Target')='account:'||$target||'/sessions')
                     OR (json_extract(payload_json,'$.Action')='account.session.revoke'
                          AND instr(json_extract(payload_json,'$.Target'),'account:'||$target||'/session:')=1))))
            """ + (paged
                ? "\nAND created_utc >= $from AND created_utc < $until AND (created_utc,id) < ($time,$id) ORDER BY created_utc DESC,id DESC LIMIT $limit"
                : "\nORDER BY json_extract(payload_json,'$.CreatedAt') DESC, json_extract(payload_json,'$.Id') DESC LIMIT $limit");
        command.Parameters.AddWithValue("$event", (object?)eventId ?? DBNull.Value);
        command.Parameters.AddWithValue("$target", (object?)targetAccountId ?? DBNull.Value);
        if (paged)
        {
            command.Parameters.AddWithValue("$from", fromUtc?.ToUniversalTime().ToString("O") ?? "");
            command.Parameters.AddWithValue("$until", untilUtc?.ToUniversalTime().ToString("O") ?? "~");
            command.Parameters.AddWithValue("$time", after?.Time.ToString("O") ?? "~");
            command.Parameters.AddWithValue("$id", after?.Id ?? "");
        }
        command.Parameters.AddWithValue("$category", string.IsNullOrWhiteSpace(category) ? DBNull.Value : category);
        command.Parameters.AddWithValue("$outcome", string.IsNullOrWhiteSpace(outcome) ? DBNull.Value : outcome);
        command.Parameters.AddWithValue("$actor", string.IsNullOrWhiteSpace(actorId) ? DBNull.Value : actorId);
        command.Parameters.AddWithValue("$command", string.IsNullOrWhiteSpace(commandId) ? DBNull.Value : commandId);
        command.Parameters.AddWithValue("$correlation", string.IsNullOrWhiteSpace(correlationId) ? DBNull.Value : correlationId);
        command.Parameters.AddWithValue("$limit", paged ? limit + 1 : limit);
        using var reader = command.ExecuteReader();
        var result = new List<L12AdminAuditView>();
        while (reader.Read())
        {
            var row = ReadValidatedAudit(reader);
            result.Add(ToView(row));
        }
        string? next = null;
        if (result.Count > limit)
        {
            result.RemoveAt(limit);
            next = new L12HistoryKey(result[^1].CreatedAt, result[^1].Id).Encode();
        }
        return new(ResolveAuditActorNames(result), next);
    }

    private static ValidatedAuditAppend? MergeIndependentAudit(SqliteConnection connection, DataFile data,
        SqliteTransaction? transaction = null, bool prepareAppend = false)
    {
        FilterMigratedAuditSnapshot(connection, data, transaction);
        // The audit ledger and the sessions are both independently committed domains: whoever
        // hydrates a stored snapshot back into memory re-reads them from their own table. A save
        // keeps its staged in-memory sessions, so the append path never re-reads them.
        if (!prepareAppend) HydrateAccountSessions(connection, data, transaction);
        if (!prepareAppend) HydrateLoginThrottles(connection, data, transaction);
        if (!prepareAppend) HydrateAccountRelationshipStorage(connection, data, transaction);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var existing = data.AdminAudit.ToDictionary(row => row.Id, StringComparer.Ordinal);
        var present = new Dictionary<string, VerifiedAuditImage?>(existing.Count, StringComparer.Ordinal);
        var reused = 0;
        void MergeRows()
        {
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                // Distinct SQLite storage classes can decode to the same string.
                // Refuse ambiguous identities before relying on the window count.
                if (SQLitePCL.raw.sqlite3_column_type(reader.Handle!, 0) != SQLitePCL.raw.SQLITE_TEXT)
                    throw new InvalidDataException("独立审计事件标识必须为文本");
                var id = reader.GetString(0);
                if (!present.TryAdd(id, null)) throw new InvalidDataException("独立审计事件标识重复");
                existing.TryGetValue(id, out var previous);
                if (previous is not null && AuditImages.TryGetValue(previous, out var proof)
                    && proof.Matches(reader, previous))
                {
                    if (prepareAppend) present[id] = proof;
                    reused++;
                    continue;
                }
                var row = ReadValidatedAudit(reader, previous);
                if (previous is not null && !ReferenceEquals(previous, row)
                    && JsonSerializer.Serialize(previous, PlatformSnapshotJsonOptions)
                        != JsonSerializer.Serialize(row, PlatformSnapshotJsonOptions))
                    throw new InvalidDataException("独立审计事件同一标识存在冲突正文");
                // Startup already validated the retained window. Keep only small images then;
                // a later save still compares every column and obtains its own append proof.
                if (prepareAppend || (transaction is null && present.Count <= 5000))
                    VerifiedAuditImage.Remember(reader, row, allowCompression: prepareAppend);
                existing[row.Id] = row;
            }
        }

        const string auditColumns = """
            SELECT id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256
            FROM admin_audit_events
            """;
        if (transaction is null)
        {
            // Hydration without a pinned snapshot needs one statement for both domains.
            command.CommandText = auditColumns + " " + """
                WHERE id IN (SELECT value FROM json_each($ids)
                    UNION SELECT id FROM (SELECT id FROM admin_audit_events ORDER BY created_utc DESC,id DESC LIMIT 5000))
                ORDER BY created_utc DESC,id DESC;
                """;
            command.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(existing.Keys));
            MergeRows();
        }
        else
        {
            // The latest window usually covers every staged identity. Only an overflowing
            // ledger can hide an old conflicting id. Query the difference in this same
            // transaction before applying retention, including staged rows older than it.
            command.CommandText = auditColumns + " ORDER BY created_utc DESC,id DESC LIMIT 5000;";
            MergeRows();
            if (present.Count == 5000 && existing.Count > present.Count)
            {
                command.CommandText = auditColumns + " WHERE id IN (SELECT value FROM json_each($ids));";
                command.Parameters.AddWithValue("$ids", JsonSerializer.Serialize(existing.Keys.Where(id => !present.ContainsKey(id))));
                MergeRows();
            }
        }
        data.AdminAudit = existing.Values.OrderByDescending(row => row.CreatedAt).Take(5000).ToList();
        return prepareAppend
            ? new ValidatedAuditAppend(connection, transaction
                ?? throw new InvalidOperationException("审计验证复用必须在同一事务内"), data.AdminAudit, present)
                { ReusedRows = reused, CheckedRows = present.Count }
            : null;
    }

    // Compare the raw snapshot before applying the independently versioned audio rows.
    private static void ValidateSplitHeader(SqliteConnection connection, SqliteTransaction read, DataFile data)
    {
        if (!SeparateSnapshotBody) return;
        RequireAccountWriteSchema(connection, read);
        using var header = connection.CreateCommand();
        header.Transaction = read;
        header.CommandText = """
            SELECT 1 FROM platform_state WHERE singleton_id=1
                AND storage_revision=$revision AND business_version=$business;
            """;
        header.Parameters.AddWithValue("$revision", data.Version);
        header.Parameters.AddWithValue("$business", data.BusinessVersion ?? data.Version);
        if (header.ExecuteScalar() is not 1L) throw new InvalidDataException("分表副本版本与正文不一致");
    }

    private static void RequireSplitLayout(SqliteConnection connection)
    {
        // Never let a partial copy enter initialization or legacy import.
        using var layout = connection.CreateCommand();
        layout.CommandText = """
            SELECT (SELECT count(*) FROM platform_state)=1
                AND (SELECT count(*) FROM platform_body)=1
                AND (SELECT count(*) FROM sqlite_schema WHERE type='table'
                    AND name IN ('platform_state','platform_body','storage_meta',
                        'account_sessions','account_friends','account_blocks','login_throttles',
                        'account_decks','deck_payloads','admin_audit_events',
                        'ranked_broadcast_definitions','ranked_broadcast_deliveries',
                        'private_deck_history','published_decks','published_deck_versions',
                        'published_deck_likes','tournament_deck_refs','published_deck_content_payloads',
                        'published_deck_content_heads','published_deck_content_revisions',
                        'season_finalization_coordination','platform_season_identity_migrations',
                        'audit_archive_segments','audit_lifecycle_segments','admin_audit_migrations',
                        'audit_legacy_expiration_intents','chat_conversations','chat_schema_meta','chat_messages',
                        'chat_request_receipts','chat_read_cursors','chat_storage_usage',
                        'chat_conversation_usage','chat_receipt_usage'))=34
                AND (SELECT encoding FROM pragma_encoding)='UTF-8'
                AND (SELECT group_concat(name, ',') FROM
                    (SELECT name FROM pragma_table_xinfo('platform_state') ORDER BY cid))
                    ='singleton_id,schema_version,storage_revision,business_version,snapshot_sha256,updated_utc'
                AND (SELECT group_concat(name, ',') FROM
                    (SELECT name FROM pragma_table_xinfo('platform_body') ORDER BY cid))='singleton_id,snapshot_json'
                AND (SELECT count(*) FROM storage_meta WHERE key='schema_version' AND value='16')=1
                AND (SELECT count(*) FROM storage_meta WHERE key='schema_version')=1
                AND (SELECT count(*) FROM pragma_table_xinfo('platform_body')
                    WHERE name='singleton_id' AND pk=1 AND upper(type)='INTEGER')=1
                AND EXISTS (SELECT 1 FROM platform_state JOIN platform_body USING(singleton_id)
                            WHERE singleton_id=1 AND platform_body.rowid=1
                              AND schema_version=16 AND typeof(snapshot_json)='text');
            """;
        if (ReadExistingStorageSchemaVersion(connection) != PlatformStorageSchemaVersion
            || layout.ExecuteScalar() is not 1L
            || ReadMeta(connection, DeckDomainStateKey) != DeckDomainActiveState
            || ReadMeta(connection, DeckIdentityStateKey) != DeckIdentityActiveState
            || HasInvalidActiveDeckIdentity(connection))
            throw new L12PlatformStorageIncompatibleException("分表需要完整的版本 16 数据库");
    }

    private static void InitializeStorageSchema(SqliteConnection connection)
    {
        if (!SeparateSnapshotBody)
        {
            // A partially converted database may have conflicting markers.
            // Reject it before legacy initialization or read-only JSON fallback.
            using var probe = connection.CreateCommand();
            probe.CommandText = "SELECT 1 FROM sqlite_schema WHERE name='platform_body' COLLATE NOCASE;";
            if (probe.ExecuteScalar() is not null)
                throw new L12PlatformStorageIncompatibleException("版本 15 不接受含分表正文的数据库");
        }
        // Initialization must reject a newer marker before the legacy JSON fallback.
        // Offline readers retain their own range checks and exception contracts.
        var existingSchemaVersion = ReadExistingStorageSchemaVersion(connection, rejectNewer: true);
        if (SeparateSnapshotBody) RequireSplitLayout(connection);
        using var command = connection.CreateCommand();
        command.CommandText = """
            PRAGMA journal_mode=WAL;
            PRAGMA synchronous=FULL;
            PRAGMA foreign_keys=ON;
            PRAGMA busy_timeout=5000;
            CREATE TABLE IF NOT EXISTS platform_state (
                singleton_id INTEGER PRIMARY KEY CHECK(singleton_id=1),
                schema_version INTEGER NOT NULL,
                storage_revision INTEGER NOT NULL,
                business_version INTEGER NOT NULL,
                snapshot_json TEXT NOT NULL,
                snapshot_sha256 TEXT NOT NULL,
                updated_utc TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS storage_meta (
                key TEXT PRIMARY KEY,
                value TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS admin_audit_events (
                id TEXT PRIMARY KEY,
                created_utc TEXT NOT NULL,
                category TEXT NOT NULL,
                outcome TEXT NOT NULL,
                actor_id TEXT NOT NULL,
                command_id TEXT,
                correlation_id TEXT,
                payload_json TEXT NOT NULL,
                payload_sha256 TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_admin_audit_created_id ON admin_audit_events(created_utc DESC,id DESC);
            DROP INDEX IF EXISTS ix_admin_audit_created;
            CREATE INDEX IF NOT EXISTS ix_admin_audit_filters
                ON admin_audit_events(category,outcome,actor_id,command_id,correlation_id);
            CREATE TABLE IF NOT EXISTS season_finalization_coordination (
                definition_id TEXT NOT NULL,
                season_id TEXT NOT NULL,
                status TEXT NOT NULL CHECK(status IN ('executing','waiting','finalized')),
                lease_owner TEXT,
                lease_expires_utc TEXT,
                completed_utc TEXT,
                completed_storage_revision INTEGER,
                updated_utc TEXT NOT NULL,
                PRIMARY KEY(definition_id,season_id),
                CHECK((status='executing' AND lease_owner IS NOT NULL AND lease_expires_utc IS NOT NULL
                       AND completed_utc IS NULL AND completed_storage_revision IS NULL)
                   OR (status='waiting' AND lease_owner IS NULL AND lease_expires_utc IS NULL
                       AND completed_utc IS NULL AND completed_storage_revision IS NULL)
                   OR (status='finalized' AND lease_owner IS NULL AND lease_expires_utc IS NULL
                       AND completed_utc IS NOT NULL AND completed_storage_revision IS NOT NULL))
            );
            CREATE INDEX IF NOT EXISTS ix_season_finalization_status
                ON season_finalization_coordination(status,lease_expires_utc);
            CREATE TABLE IF NOT EXISTS platform_season_identity_migrations (
                migration_id TEXT PRIMARY KEY,
                status TEXT NOT NULL CHECK(status IN ('executing','platform_committed','verified')),
                owner TEXT,
                lease_expires_utc TEXT,
                source_platform_fingerprint TEXT NOT NULL,
                result_platform_fingerprint TEXT,
                source_recorder_fingerprint TEXT NOT NULL,
                result_recorder_fingerprint TEXT,
                season_zero_definition_id TEXT NOT NULL,
                season_one_definition_id TEXT NOT NULL,
                b0_evidence_fingerprint TEXT NOT NULL,
                completed_storage_revision INTEGER,
                started_utc TEXT NOT NULL,
                completed_utc TEXT,
                verified_utc TEXT,
                CHECK((status='executing' AND owner IS NOT NULL AND lease_expires_utc IS NOT NULL
                       AND completed_storage_revision IS NULL AND completed_utc IS NULL)
                   OR (status='platform_committed' AND owner IS NULL AND lease_expires_utc IS NULL
                       AND completed_storage_revision IS NOT NULL AND completed_utc IS NOT NULL)
                   OR (status='verified' AND owner IS NULL AND lease_expires_utc IS NULL
                       AND completed_storage_revision IS NOT NULL AND completed_utc IS NOT NULL
                       AND verified_utc IS NOT NULL))
            );
            CREATE TABLE IF NOT EXISTS audit_archive_segments (
                id TEXT PRIMARY KEY,
                from_utc TEXT NOT NULL,
                until_utc TEXT NOT NULL,
                event_count INTEGER NOT NULL,
                file_name TEXT NOT NULL UNIQUE,
                file_sha256 TEXT NOT NULL,
                created_utc TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS ix_audit_archive_until ON audit_archive_segments(until_utc DESC);
            """;
        command.ExecuteNonQuery();
        InitializeChatStorageSchema(connection);
        InitializeAuditLifecycleSchema(connection);
        try
        {
            InitializeDeckDomainSchema(connection, existingSchemaVersion);
            InitializeAccountSessionSchema(connection);
            InitializeLoginThrottleSchema(connection);
            InitializeAccountRelationshipSchema(connection);
            InitializeRankedBroadcastObjectStorage(connection, ReadExistingStorageSchemaVersion(connection));
            InitializeAccountRankedRestrictionSchema(connection);
            // One ladder step per stored version: each initializer runs for exactly the marker it
            // upgrades, so a database one version behind is not rejected by a step it already took.
            if (ReadExistingStorageSchemaVersion(connection) is < TournamentReputationSchemaVersion)
                InitializeTournamentReputationSchema(connection);
            if (ReadExistingStorageSchemaVersion(connection) is 11)
                InitializeRepresentativeSchema(connection);
        }
        catch (L12PlatformStorageIncompatibleException)
        {
            throw;
        }
        catch (Exception error) when (existingSchemaVersion is >= LegacyDeckPayloadSchemaVersion
                                      && existingSchemaVersion < PlatformStorageSchemaVersion)
        {
            // A failed version transition must not be hidden by a rich JSON
            // fallback: doing so would allow the old arrays to become authority
            // after a partially attempted object/deck migration.
            throw new L12PlatformStorageIncompatibleException(
                $"平台存储版本迁移失败，保留原版本：{error.Message}");
        }
    }

    private static int? ReadExistingStorageSchemaVersion(SqliteConnection connection, bool rejectNewer = false)
    {
        var versions = new List<int>();
        if (TableExists(connection, "storage_meta"))
        {
            using var meta = connection.CreateCommand();
            meta.CommandText = "SELECT value FROM storage_meta WHERE key='schema_version';";
            var value = meta.ExecuteScalar();
            if (value is not null && value is not DBNull)
            {
                if (!int.TryParse(Convert.ToString(value), out var parsed) || parsed < 1)
                    throw new InvalidDataException("存储元数据版本无效");
                versions.Add(parsed);
            }
        }
        if (TableExists(connection, "platform_state"))
        {
            using var state = connection.CreateCommand();
            state.CommandText = "SELECT schema_version FROM platform_state WHERE singleton_id=1;";
            var value = state.ExecuteScalar();
            if (value is not null && value is not DBNull)
            {
                var parsed = Convert.ToInt32(value);
                if (parsed < 1) throw new InvalidDataException("平台状态存储版本无效");
                versions.Add(parsed);
            }
        }
        if (rejectNewer && versions.Any(version => version > PlatformStorageSchemaVersion))
            throw new L12PlatformStorageIncompatibleException($"不支持的平台存储版本：{versions.Max()} > {PlatformStorageSchemaVersion}");
        if (versions.Distinct().Skip(1).Any())
            throw new InvalidDataException("存储元数据与平台状态版本不一致");
        return versions.Count == 0 ? null : versions[0];
    }

    private static bool TableExists(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM sqlite_schema WHERE type='table' AND name=$name);";
        command.Parameters.AddWithValue("$name", table);
        return Convert.ToInt32(command.ExecuteScalar()) != 0;
    }

    private static bool HasCompleteLegacyDeckDomain(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !TryGetJsonProperty(root, nameof(DataFile.Decks), out var decks) || decks.ValueKind != JsonValueKind.Array
                || !TryGetJsonProperty(root, nameof(DataFile.PublishedDecks), out var published)
                || published.ValueKind != JsonValueKind.Array
                || !TryGetJsonProperty(root, nameof(DataFile.Tournaments), out var tournaments)
                || tournaments.ValueKind != JsonValueKind.Array)
                return false;
            if (decks.EnumerateArray().Any(deck => !HasCompleteLegacyDeckBody(deck))
                || published.EnumerateArray().Any(deck => !HasCompleteLegacyDeckBody(deck)))
                return false;
            foreach (var tournament in tournaments.EnumerateArray())
            {
                if (!TryGetJsonProperty(tournament, "Participants", out var participants)
                    || participants.ValueKind != JsonValueKind.Array)
                    return false;
                foreach (var participant in participants.EnumerateArray())
                {
                    if (!TryGetJsonProperty(participant, "Deck", out var deck) || deck.ValueKind != JsonValueKind.Object
                        || !HasCompleteLegacyDeckBody(deck))
                        return false;
                }
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool HasCompleteLegacyDeckBody(JsonElement deck)
        => deck.ValueKind == JsonValueKind.Object
           && TryGetJsonProperty(deck, "MasterId", out var master) && master.ValueKind == JsonValueKind.String
           && TryGetJsonProperty(deck, "CardIds", out var main) && main.ValueKind == JsonValueKind.Array
           && TryGetJsonProperty(deck, "MoraleIds", out var morale) && morale.ValueKind == JsonValueKind.Array
           && TryGetJsonProperty(deck, "SpecialIds", out var special) && special.ValueKind == JsonValueKind.Array;

    private static bool TryGetJsonProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            value = property.Value;
            return true;
        }
        value = default;
        return false;
    }

    private static JsonSerializerOptions CreatePlatformJsonOptions(bool writeIndented, bool includeAuditLedger,
        bool includeSessions, bool includeLoginThrottles, bool includeAccountRelationships, bool coreProof = false,
        bool versionTail = false, bool suffixOnly = false, bool omitAccounts = false)
    {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(typeInfo =>
        {
            if (versionTail && typeInfo.Type == typeof(DataFile))
            {
                foreach (var field in typeInfo.Properties)
                {
                    // Explicit order makes the serialized suffix independent of
                    // the declaration order, including future DataFile properties.
                    if (HistoricalProperty(field.Name))
                    {
                        field.Order = -1;
                        if (suffixOnly) field.ShouldSerialize = static (_, _) => false;
                    }
                    else if (omitAccounts && field.Name == nameof(DataFile.Accounts))
                        field.ShouldSerialize = static (_, _) => false;
                    else if (field.Name == nameof(DataFile.Version))
                    {
                        field.Order = int.MaxValue - 1;
                        field.CustomConverter = new VersionNumber();
                    }
                    else if (field.Name == nameof(DataFile.BusinessVersion))
                    {
                        field.Order = int.MaxValue;
                        field.CustomConverter = new NullableVersionNumber();
                    }
                }
            }
            if (coreProof)
                foreach (var field in typeInfo.Properties)
                    if ((typeInfo.Type == typeof(DataFile) && (!HistoricalProperty(field.Name) || field.Name == nameof(DataFile.Content)))
                        || (typeInfo.Type == typeof(ContentRow) && field.Name is nameof(ContentRow.DraftValue) or nameof(ContentRow.PublishedValue))
                        || (typeInfo.Type == typeof(EffectWorkbenchRow) && field.Name == nameof(EffectWorkbenchRow.DraftJson))
                        || (typeInfo.Type == typeof(BugRow) && field.Name == nameof(BugRow.Description))
                        || (typeInfo.Type == typeof(ArticleRow) && field.Name == nameof(ArticleRow.Body))
                        || (typeInfo.Type == typeof(ArticlePublishedRow) && field.Name == nameof(ArticlePublishedRow.Body))
                        || (typeInfo.Type == typeof(ArticleRevisionRow) && field.Name == nameof(ArticleRevisionRow.Body))
                        || (typeInfo.Type == typeof(AdminCommandRow) && field.Name is nameof(AdminCommandRow.PayloadJson) or nameof(AdminCommandRow.ResultJson))
                        || (typeInfo.Type == typeof(ContentVersionRow) && field.Name == nameof(ContentVersionRow.Value))
                        || (typeInfo.Type == typeof(EffectWorkbenchVersionRow) && field.Name == nameof(EffectWorkbenchVersionRow.DraftJson)))
                        field.ShouldSerialize = static (_, _) => false;
            if (typeInfo.Type == typeof(DataFile))
            {
                // The audit ledger lives in admin_audit_events and the sessions live in
                // account_sessions; both are merged back from their table on load, so the core
                // snapshot must not carry a second copy of either. The compatibility mirror still
                // does: it stays a complete offline copy of the platform, which is what the JSON
                // fallback reads.
                foreach (var property in typeInfo.Properties.Where(property => property.Name is nameof(DataFile.Decks)
                             or nameof(DataFile.PublishedDecks) or nameof(DataFile.DeckPayloads)
                             || (!includeAuditLedger && property.Name is nameof(DataFile.AdminAudit))
                             || (!includeSessions && property.Name is nameof(DataFile.Sessions))
                             || (!includeLoginThrottles && property.Name is nameof(DataFile.LoginThrottles))
                             || (!includeAccountRelationships && property.Name is nameof(DataFile.Friends))
                             || (!includeAccountRelationships && property.Name is nameof(DataFile.BlockedAccounts))))
                    property.ShouldSerialize = static (_, _) => false;
            }
            else if (typeInfo.Type == typeof(TournamentDeckSnapshotRow))
            {
                foreach (var property in typeInfo.Properties.Where(property => property.Name is
                             nameof(TournamentDeckSnapshotRow.CardIds) or nameof(TournamentDeckSnapshotRow.MoraleIds)
                             or nameof(TournamentDeckSnapshotRow.SpecialIds)))
                    property.ShouldSerialize = static (_, _) => false;
            }
        });
        return new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            WriteIndented = writeIndented,
            TypeInfoResolver = resolver,
        };
    }

    private static SqliteConnection OpenDatabase(string path, bool readOnly, bool initialize = true)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = readOnly ? SqliteOpenMode.ReadOnly
                : SeparateSnapshotBody && initialize ? SqliteOpenMode.ReadWrite : SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Private,
            Pooling = false,
            ForeignKeys = true,
        };
        var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        AttachSyntheticStorageMeasurement(connection);
        if (initialize)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout=5000; PRAGMA foreign_keys=ON;";
            command.ExecuteNonQuery();
        }
        return connection;
    }

    private static void AssertDatabaseIntegrity(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA quick_check;";
        var result = Convert.ToString(command.ExecuteScalar());
        if (!string.Equals(result, "ok", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"SQLite quick_check 失败：{result}");
    }

    private static (string Json, string Checksum)? ReadSnapshot(SqliteConnection connection,
        SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"SELECT snapshot_json,snapshot_sha256 FROM {SnapshotSource} WHERE singleton_id=1;";
        using var reader = command.ExecuteReader();
        if (reader.Read()) return (reader.GetString(0), reader.GetString(1));
        if (SeparateSnapshotBody) throw new InvalidDataException("分表演练缺少平台快照");
        return null;
    }

    // Full refreshes share a transaction-local, single-use input. Verify every
    // byte before hydration and release it before loading any independent rows.
    private sealed class VerifiedSnapshotInput(string checksum, byte[]? utf8 = null, string? json = null) : IDisposable
    {
        private byte[]? _utf8 = utf8;
        private string? _json = json;
        private bool _disposed;
        public string Checksum { get; } = checksum;
        public int PhysicalUtf8Length { get; } = utf8?.Length ?? 0;

        public DataFile DeserializeAndValidate()
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            try
            {
                if (_utf8 is null) return DeserializeDataAndValidate(_json!);
                ReadOnlySpan<byte> remaining = _utf8;
                while (!remaining.IsEmpty
                    && Rune.DecodeFromUtf8(remaining, out var rune, out var consumed) == System.Buffers.OperationStatus.Done
                    && Rune.IsWhiteSpace(rune)) remaining = remaining[consumed..];
                if (remaining.IsEmpty) throw new InvalidDataException("平台快照为空");
                return ValidateDeserializedData(NormalizeDeserializedData(
                    JsonSerializer.Deserialize<DataFile>(_utf8.AsSpan(), PlatformSnapshotJsonOptions) ?? new DataFile()));
            }
            finally { Dispose(); } // Clear before deck/broadcast hydration, Save or rollback.
        }

        public void Dispose()
        {
            if (_utf8 is { } bytes) CryptographicOperations.ZeroMemory(bytes);
            _utf8 = null;
            _json = null;
            _disposed = true;
        }
    }

    private static VerifiedSnapshotInput PrepareVerifiedSnapshotInput(SqliteConnection connection,
        SqliteTransaction transaction)
        => ReadVerifiedSnapshotInput(connection, transaction, allowMissing: false)!;

    private static VerifiedSnapshotInput? ReadVerifiedSnapshotInput(SqliteConnection connection,
        SqliteTransaction transaction, bool allowMissing, Action? checksumFailed = null)
    {
        using var header = connection.CreateCommand();
        header.Transaction = transaction;
        header.CommandText = "PRAGMA encoding;";
        var encoding = header.ExecuteScalar() as string;
        if (string.Equals(encoding, "UTF-8", StringComparison.Ordinal))
        {
            header.CommandText = $"SELECT snapshot_sha256,typeof(snapshot_json) FROM {SnapshotSource} WHERE singleton_id=1;";
            string checksum;
            bool text;
            using (var row = header.ExecuteReader())
            {
                if (!row.Read())
                {
                    if (allowMissing) return null;
                    throw new InvalidDataException("事务存储缺少平台快照");
                }
                checksum = row.GetString(0);
                text = row.GetString(1) == "text";
            }
            if (text)
            {
                byte[]? bytes = null;
                try
                {
                    using (var blob = new SqliteBlob(connection, CoreBodyTable, "snapshot_json", 1, readOnly: true))
                    {
                        bytes = new byte[checked((int)blob.Length)];
                        blob.ReadExactly(bytes);
                    }
                    if (!FixedEquals(checksum, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()))
                    {
                        checksumFailed?.Invoke();
                        throw new InvalidDataException("SQLite 平台快照校验和不匹配");
                    }
                    return new VerifiedSnapshotInput(checksum, utf8: bytes);
                }
                catch
                {
                    if (bytes is not null) CryptographicOperations.ZeroMemory(bytes);
                    throw;
                }
            }
        }
        // Preserve SQLite's original TEXT decoding and UTF-8 checksum semantics
        // for UTF-16 databases and unsupported storage representations.
        if (ReadSnapshot(connection, transaction) is not { } stored)
        {
            if (allowMissing) return null;
            throw new InvalidDataException("事务存储缺少平台快照");
        }
        if (!FixedEquals(stored.Checksum, Sha256(stored.Json)))
        {
            checksumFailed?.Invoke();
            throw new InvalidDataException("SQLite 平台快照校验和不匹配");
        }
        return new VerifiedSnapshotInput(stored.Checksum, json: stored.Json);
    }

    private static long ReadLatestSeasonFinalizationRevision(SqliteConnection connection,
        SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT COALESCE(MAX(completed_storage_revision),-1)
            FROM season_finalization_coordination
            WHERE status='finalized';
            """;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static string? ReadMeta(SqliteConnection connection, string key, SqliteTransaction? transaction = null)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT value FROM storage_meta WHERE key=$key;";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string;
    }

    private long CountRetainedAuditEvents()
    {
        using var connection = OpenDatabase(_databasePath, readOnly: true);
        return CountRetainedAuditEvents(connection);
    }

    private long? ReadFallbackMirrorGeneration()
    {
        try
        {
            using var connection = OpenDatabase(_databasePath, readOnly: true);
            return long.TryParse(ReadMeta(connection, "fallback_json_generation"), out var generation)
                ? generation
                : null;
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static long CountRetainedAuditEvents(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM admin_audit_events;";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static DataFile DeserializeData(string json)
        => NormalizeDeserializedData(JsonSerializer.Deserialize<DataFile>(json, PlatformSnapshotJsonOptions) ?? new DataFile());

    private static DataFile NormalizeDeserializedData(DataFile data)
    {
        data.Accounts ??= [];
        foreach (var account in data.Accounts)
        {
            if (account.PermissionVersion < 1) account.PermissionVersion = 1;
            if (account.EmailVerifiedAt is not null && string.IsNullOrWhiteSpace(account.NormalizedEmail))
                account.NormalizedEmail = NormalizeEmail(account.Email);
        }
        data.Sessions ??= [];
        foreach (var session in data.Sessions)
        {
            if (string.IsNullOrWhiteSpace(session.Id)) session.Id = Guid.NewGuid().ToString("N");
            if (session.ExpiresAt == default) session.ExpiresAt = session.CreatedAt.AddDays(30);
            if (string.IsNullOrWhiteSpace(session.AuthStrength)) session.AuthStrength = "password";
            if (session.PermissionVersion < 1)
                session.PermissionVersion = data.Accounts.FirstOrDefault(row => row.Id == session.AccountId)?.PermissionVersion ?? 1;
        }
        data.DeckPayloads ??= new(StringComparer.Ordinal);
        data.Decks ??= [];
        data.PublishedDecks ??= [];
        var publicDeckCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var deck in data.PublishedDecks)
        {
            deck.LikedByAccountIds ??= [];
            deck.Views = Math.Max(0, deck.Views);
            var normalizedCode = deck.PublicCode?.Trim().Replace("-", string.Empty,
                StringComparison.Ordinal).ToUpperInvariant() ?? string.Empty;
            deck.PublicCode = normalizedCode.Length == PublicDeckCodeLength
                              && normalizedCode.All(PublicDeckCodeAlphabet.Contains)
                              && publicDeckCodes.Add(normalizedCode)
                ? normalizedCode
                : CreateUniquePublicDeckCode(publicDeckCodes);
            publicDeckCodes.Add(deck.PublicCode);
        }
        data.Friends ??= [];
        data.BlockedAccounts ??= [];
        data.BugReports ??= [];
        foreach (var bug in data.BugReports) bug.History ??= [];
        data.MatchDrawRequests ??= [];
        foreach (var request in data.MatchDrawRequests) request.History ??= [];
        data.PlayerMatchReports ??= [];
        foreach (var report in data.PlayerMatchReports) report.History ??= [];
        data.Content ??= new(StringComparer.OrdinalIgnoreCase);
        data.ContentEntries ??= [];
        foreach (var entry in data.ContentEntries)
            if (entry.Version < 0) entry.Version = 0;
        data.Articles ??= [];
        foreach (var article in data.Articles) NormalizeArticle(article);
        data.SiteMedia ??= [];
        foreach (var media in data.SiteMedia) NormalizeSiteMedia(media);
        data.SiteCategories ??= [];
        foreach (var category in data.SiteCategories) NormalizeSiteCategory(category);
        data.EffectReviews ??= [];
        data.EffectPresentationOverrides ??= [];
        data.EffectWorkbenchDrafts ??= [];
        data.EffectWorkbenchVersions ??= [];
        data.AdminAudit ??= [];
        foreach (var audit in data.AdminAudit)
            if (string.IsNullOrWhiteSpace(audit.Outcome)) audit.Outcome = "succeeded";
        data.AdminCommands ??= [];
        data.AdminApprovals ??= [];
        data.ContentVersions ??= [];
        data.ContentBatches ??= [];
        data.Tournaments ??= [];
        foreach (var tournament in data.Tournaments) NormalizeTournament(tournament);
        data.ReleaseEnvironments ??= [];
        foreach (var environment in data.ReleaseEnvironments) NormalizeReleaseEnvironment(environment);
        data.ReleaseRuns ??= [];
        foreach (var run in data.ReleaseRuns) NormalizeReleaseRun(run);
        data.LoginThrottles ??= [];
        foreach (var throttle in data.LoginThrottles) NormalizeLoginThrottle(throttle);
        data.EmailAuthTokens ??= [];
        data.AuthActionThrottles ??= [];
        data.Security ??= new SecurityStateRow();
        NormalizeSecurityState(data.Security);
        data.RankedProfiles ??= [];
        data.RankedProfileHistory ??= [];
        foreach (var history in data.RankedProfileHistory)
        {
            history.Titles ??= [];
            history.MasterTitles ??= [];
        }
        data.RankedSettlements ??= [];
        foreach (var settlement in data.RankedSettlements)
            settlement.Outcome = string.IsNullOrWhiteSpace(settlement.Outcome)
                ? (settlement.Won ? "win" : "loss")
                : settlement.Outcome.Trim().ToLowerInvariant();
        data.RankedBroadcasts ??= [];
        data.RankedBroadcastDeliveries ??= [];
        data.RankedIntegrityAudits ??= [];
        foreach (var audit in data.RankedIntegrityAudits)
        {
            audit.Signals ??= [];
            if (string.IsNullOrWhiteSpace(audit.Enforcement)) audit.Enforcement = "none";
            if (string.IsNullOrWhiteSpace(audit.ConclusionKind)) audit.ConclusionKind = "unknown";
            if (audit.EndedAt == default) audit.EndedAt = audit.CreatedAt;
        }
        data.RankedHeldRewards ??= [];
        data.RankedSettlementProfileFacts ??= [];
        data.RankedIntegrityDecisions ??= [];
        foreach (var decision in data.RankedIntegrityDecisions)
        {
            decision.MatchIds ??= [];
            decision.TargetAccountIds ??= [];
            decision.RestrictedAccountIds ??= [];
            decision.AccountEffects ??= [];
        }
        data.RankedIntegrityCorrections ??= [];
        foreach (var correction in data.RankedIntegrityCorrections)
            correction.MatchIds ??= [];
        data.RankedIntegrityNotifications ??= [];
        foreach (var notification in data.RankedIntegrityNotifications)
        {
            notification.MatchIds ??= [];
            if (string.IsNullOrWhiteSpace(notification.AppealGuidance))
                notification.AppealGuidance = RankedAppealGuidance;
        }
        data.RankedIntegrityAppeals ??= [];
        foreach (var appeal in data.RankedIntegrityAppeals) appeal.Events ??= [];
        data.BusinessVersion ??= data.Version;
        return data;
    }

    private static DataFile DeserializeDataAndValidate(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) throw new InvalidDataException("平台快照为空");
        var data = DeserializeData(json);
        return ValidateDeserializedData(data);
    }

    // Bot IDs are seats, never accounts. Accept them only on the specific match whose
    // audit, settlement and before/after facts agree. Administrative identities stay human.
    private static void ValidateRankedParticipants(DataFile data)
    {
        var accounts = data.Accounts.Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        var botAudits = new Dictionary<string, RankedIntegrityAuditRow>(StringComparer.Ordinal);
        foreach (var row in data.RankedIntegrityAudits)
        {
            var firstBot = L12RankedBots.IsBot(row.FirstAccountId);
            var secondBot = L12RankedBots.IsBot(row.SecondAccountId);
            if (firstBot && secondBot
                || !firstBot && !accounts.Contains(row.FirstAccountId)
                || !secondBot && !accounts.Contains(row.SecondAccountId))
                throw new InvalidDataException("排位审计席位缺少有效玩家");
            if (firstBot || secondBot)
            {
                if (row.RewardHeld || row.Enforcement != "none" || !botAudits.TryAdd(row.MatchId, row))
                    throw new InvalidDataException("陪练审计状态异常");
            }
        }

        var settlements = new Dictionary<string, List<RankedSettlementRow>>(StringComparer.Ordinal);
        foreach (var row in data.RankedSettlements)
        {
            if (!botAudits.ContainsKey(row.MatchId))
            {
                if (L12RankedBots.IsBot(row.AccountId))
                    throw new InvalidDataException("陪练结算缺少对应审计");
                continue;
            }
            if (!settlements.TryGetValue(row.MatchId, out var pair))
                settlements.Add(row.MatchId, pair = new(2));
            pair.Add(row);
        }

        var facts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in data.RankedSettlementProfileFacts)
        {
            if (!botAudits.TryGetValue(row.MatchId, out var audit))
            {
                if (L12RankedBots.ContainsBot(row.FirstAccountId, row.SecondAccountId))
                    throw new InvalidDataException("陪练档案缺少对应审计");
                continue;
            }
            if (row.FirstAccountId != audit.FirstAccountId || row.SecondAccountId != audit.SecondAccountId
                || !row.AppliedInitially || !facts.Add(row.MatchId))
                throw new InvalidDataException("陪练档案与审计席位不一致");
        }
        foreach (var (matchId, audit) in botAudits)
        {
            // A non-scoring invalidation has an audit only. A draw has two unchanged scores.
            if (!settlements.TryGetValue(matchId, out var pair))
            {
                if (audit.Winner is null && !facts.Contains(matchId)
                    && audit.ConclusionKind is "maintenance-invalidated" or "both-disconnect-timeout"
                        or "both-operation-timeout" or "both-total-timeout") continue;
                throw new InvalidDataException("陪练对局缺少结算");
            }
            bool Matches(string id, int seat) => pair.Any(row => row.AccountId == id
                && row.SeasonId == audit.SeasonId && row.Won == (audit.Winner == seat)
                && (audit.Winner is null
                    ? row.Outcome == "draw" && row.Delta == 0 && row.Before == row.After
                    : row.Outcome == (row.Won ? "win" : "loss")));
            if (pair.Count != 2 || facts.Contains(matchId) != audit.Winner.HasValue
                || !Matches(audit.FirstAccountId, 0) || !Matches(audit.SecondAccountId, 1))
                throw new InvalidDataException("陪练结算与审计不一致");
        }
    }

    private static DataFile ValidateDeserializedData(DataFile data)
    {
        if (data.Version < 0 || data.BusinessVersion < 0 || data.BusinessVersion > data.Version)
            throw new InvalidDataException("平台版本字段无效");
        if (data.Accounts.GroupBy(row => row.Id).Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("账号 ID 为空或重复");
        ValidateAccountRankedRestrictions(data);
        ValidateTournamentReputation(data);
        if (data.Accounts.GroupBy(row => row.Username, StringComparer.OrdinalIgnoreCase)
            .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("账号名为空或重复");
        if (data.Accounts.Where(row => !row.Deleted && row.EmailVerifiedAt is not null)
            .Any(row => NormalizeEmail(row.NormalizedEmail) is null)
            || data.Accounts.Where(row => !row.Deleted && row.EmailVerifiedAt is not null)
                .GroupBy(row => row.NormalizedEmail, StringComparer.Ordinal)
                .Any(group => group.Count() > 1))
            throw new InvalidDataException("已验证邮箱为空、无效或重复");
        if (data.Sessions.GroupBy(row => row.Id).Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("会话 ID 为空或重复");
        if (data.LoginThrottles.GroupBy(row => row.Key, StringComparer.Ordinal)
            .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("登录限流键为空或重复");
        if (data.EmailAuthTokens.GroupBy(row => row.Id, StringComparer.Ordinal)
            .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.EmailAuthTokens.Any(row => string.IsNullOrWhiteSpace(row.TokenHash)
                || row.TokenHash.Length != 64
                || row.TokenHash.Any(character => !Uri.IsHexDigit(character))
                || NormalizeEmail(row.TargetEmail) is null
                || row.Purpose is not ("email-verify" or "password-reset")
                || !data.Accounts.Any(account => account.Id == row.AccountId)))
            throw new InvalidDataException("邮箱认证令牌 ID、hash 或用途无效");
        if (data.AuthActionThrottles.GroupBy(row => row.Key, StringComparer.Ordinal)
            .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("认证操作限流键为空或重复");
        if (data.AdminCommands.GroupBy(row => row.Id).Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("管理命令 ID 为空或重复");
        if (data.Tournaments.GroupBy(row => row.Id).Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.Tournaments.GroupBy(row => row.Code, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("赛事 ID 或赛事代码为空/重复");
        if (data.ReleaseEnvironments.GroupBy(row => row.Environment, StringComparer.OrdinalIgnoreCase)
                .Any(group => !IsReleaseEnvironment(group.Key) || group.Count() > 1)
            || data.ReleaseRuns.GroupBy(row => row.Id)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
            throw new InvalidDataException("发布环境或发布记录 ID 无效/重复");
        if (data.RankedProfiles.GroupBy(row => row.AccountId, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedProfileHistory.GroupBy(row => row.Id, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedSettlements.GroupBy(row => $"{row.MatchId}|{row.AccountId}", StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedSettlements.GroupBy(row => row.MatchId, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() != 2)
            || data.RankedBroadcasts.GroupBy(row => row.Id, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedBroadcastDeliveries.GroupBy(row => $"{row.AccountId}|{row.BroadcastId}", StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedBroadcastDeliveries.Any(row => string.IsNullOrWhiteSpace(row.AccountId)
                || string.IsNullOrWhiteSpace(row.BroadcastId)
                || !data.Accounts.Any(account => account.Id == row.AccountId)
                || !data.RankedBroadcasts.Any(broadcast => broadcast.Id == row.BroadcastId))
            || data.RankedIntegrityAudits.GroupBy(row => row.MatchId, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedIntegrityAudits.GroupBy(row => row.Id, StringComparer.OrdinalIgnoreCase)
                .Any(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1)
            || data.RankedIntegrityAudits.Any(row => string.IsNullOrWhiteSpace(row.Id)
                || row.EvidenceVersion is < 0 or > 2
                || string.IsNullOrWhiteSpace(row.FirstAccountId)
                || string.IsNullOrWhiteSpace(row.SecondAccountId)
                || string.Equals(row.FirstAccountId, row.SecondAccountId, StringComparison.OrdinalIgnoreCase)
                || row.Winner is not null and not (0 or 1)
                || row.DurationMs < 0 || row.MeaningfulCommandCount < 0 || row.FinalRound < 0
                || row.Enforcement is not ("none" or "reward-held")
                || (!string.IsNullOrEmpty(row.FirstNetworkFingerprint)
                    && NormalizeNetworkFingerprint(row.FirstNetworkFingerprint) != row.FirstNetworkFingerprint)
                || (!string.IsNullOrEmpty(row.SecondNetworkFingerprint)
                    && NormalizeNetworkFingerprint(row.SecondNetworkFingerprint) != row.SecondNetworkFingerprint)
                || (!string.IsNullOrEmpty(row.FirstBrowserFingerprint)
                    && NormalizeBrowserFingerprint(row.FirstBrowserFingerprint) != row.FirstBrowserFingerprint)
                || (!string.IsNullOrEmpty(row.SecondBrowserFingerprint)
                    && NormalizeBrowserFingerprint(row.SecondBrowserFingerprint) != row.SecondBrowserFingerprint))
            || HasInvalidRankedIntegrityActionState(data))
            throw new InvalidDataException("排位档案、结算或广播标识为空/重复");
        ValidateRankedParticipants(data);
        return data;
    }

    private void RestoreLastCommittedSnapshot()
    {
        var operationMetric = L12PlatformOperationMetrics.Begin();
        var operationSucceeded = false;
        try
        {
        var sessionActivityWasAvailable = Volatile.Read(ref _committedSessionActivity).Available;
        try
        {
            var snapshot = _lastCommittedSnapshot;
            DataFile restored;
            using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.Hydration))
            {
                restored = DeserializeCompleteInMemoryState(snapshot);
                restored = NormalizeDeserializedData(restored);
                ValidateCompactRuntimeDeckDomain(restored);
            }
            var replacement = snapshot;
            // Most failures must remain a pure memory rollback: this preserves the
            // exact committed cache even if the database is temporarily missing or
            // another platform generation has advanced. A full-save transaction
            // that actually observed a different broadcast generation is the sole
            // case that needs to rehydrate that independently committed domain.
            if (_storageWritable
                && restored.RankedBroadcastGeneration != _data.RankedBroadcastGeneration)
            {
                using var connection = OpenDatabase(_databasePath, readOnly: true);
                using var transaction = connection.BeginTransaction(deferred: true);
                if (ReadStorageRevision(connection, transaction) != restored.Version)
                    throw new InvalidDataException("回滚缓存平台版本已过期");
                using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.Hydration))
                    HydrateRankedBroadcastObjects(connection, restored, transaction);
                transaction.Commit();
                replacement = SerializeRollbackState(restored);
            }
            var sessionActivity = SessionActivityForRollbackMeasured(restored, replacement);
            _data = restored;
            _lastCommittedSnapshot = replacement;
            PublishCommittedSessionActivity(sessionActivity);
            // The platform/deck generation remains the committed cache generation;
            // only the independently committed broadcast projection is refreshed,
            // and only while the database platform revision still matches.
        }
        catch (Exception cacheError)
        {
            try
            {
                // Exceptional corruption recovery only. Read all authoritative
                // domains from one strictly verified read transaction; no mirror
                // import, migration, repair or database write is allowed here.
                using var connection = OpenDatabase(_databasePath, readOnly: true);
                AssertDatabaseIntegrity(connection);
                using var transaction = connection.BeginTransaction(deferred: true);
                var stored = ReadSnapshot(connection, transaction)
                    ?? throw new InvalidDataException("回滚恢复缺少平台快照");
                if (!FixedEquals(stored.Checksum, Sha256(stored.Json)))
                    throw new InvalidDataException("回滚恢复快照校验失败");
                DataFile restored;
                using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.Hydration))
                {
                    restored = DeserializeDataAndValidate(stored.Json);
                    HydrateAudioRows(connection, transaction, restored);
                    ValidateRecoveredDeckDomain(connection, transaction, restored);
                    HydrateRankedBroadcastObjects(connection, restored, transaction);
                    MergeIndependentAudit(connection, restored, transaction);
                }
                var replacement = SerializeRollbackState(restored);
                var sessionActivity = sessionActivityWasAvailable
                    ? PrepareCommittedSessionActivityMeasured(restored, replacement) : UnavailableSessionActivity;
                transaction.Commit();
                _data = restored;
                _lastCommittedSnapshot = replacement;
                PublishCommittedSessionActivity(sessionActivity);
            }
            catch (Exception databaseError)
            {
                MarkRollbackViewUnavailable();
                ReportStorageFailure("完整回滚缓存", cacheError);
                ReportStorageFailure("权威数据库恢复", databaseError);
                throw new L12PlatformStorageUnavailableException("完整回滚缓存恢复失败",
                    new AggregateException(cacheError, databaseError));
            }
        }
        operationSucceeded = true;
        }
        finally
        {
            L12PlatformOperationMetrics.RecordOperation(operationMetric.Stop(),
                L12PlatformOperationKind.Recovery, !operationSucceeded);
        }
    }

    // Scoped write preparation only; on disk the exact existing JSON TEXT and UTF-8 SHA remain.
    // Do not pool these bytes: the parameter must own them through ExecuteNonQuery.
    private sealed record CoreSnapshot(object JsonValue, string Checksum);

    // Independent snapshot writers (migration, recovery, season finalization)
    // retain their exact three-argument canonical encoding path.
    private static CoreSnapshot PrepareCoreSnapshot(DataFile data, SqliteConnection connection,
        SqliteTransaction transaction) => MeasureCoreSnapshot(data, connection, transaction, reserveSuffix: false);

    // In the full UTF-8 core each of these strings costs at least one byte
    // per UTF-16 code unit. When their lower bound alone proves a large save,
    // measure the final ordering once. The actual byte length still decides.
    private static bool LargeVersionHistory(DataFile data)
    {
        long chars = 0;
        foreach (var row in data.ContentVersions)
        {
            chars += row.Value?.Length ?? 0;
            if (chars >= LargeCoreBytes) return true;
        }
        foreach (var row in data.EffectWorkbenchVersions)
        {
            chars += row.DraftJson?.Length ?? 0;
            if (chars >= LargeCoreBytes) return true;
        }
        return false;
    }

    private static CoreSnapshot MeasureCoreSnapshot(DataFile data, SqliteConnection connection,
        SqliteTransaction transaction, bool reserveSuffix)
        => MeasureCoreSnapshotForWrite(data, connection, transaction, reserveSuffix, 0);

    private static CoreSnapshot MeasureCoreSnapshotForWrite(DataFile data, SqliteConnection connection,
        SqliteTransaction transaction, bool reserveSuffix, int rankedExtent, CommandMember? commands = null)
    {
        using var encodingQuery = connection.CreateCommand();
        encodingQuery.Transaction = transaction;
        encodingQuery.CommandText = "PRAGMA encoding;";
        var encoding = encodingQuery.ExecuteScalar() as string;
        if (string.Equals(encoding, "UTF-8", StringComparison.Ordinal))
        {
            using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotSerialize);
            var options = CoreWriteOptions(data);
            var canReserve = reserveSuffix && data.BusinessVersion.HasValue;
            if (canReserve && !ReferenceEquals(options, TailOptions) && LargeVersionHistory(data))
                options = TailOptions;

            // Only the tentative ordinary layout may be discarded. The final
            // layout is always measured and checked again during the SQL write.
            var probe = canReserve && !ReferenceEquals(options, TailOptions);
            using var measured = new CoreSnapshotHashStream { StopAtLargeCore = probe };
            try
            {
                if (!canReserve || !ReferenceEquals(options, TailOptions)) commands = null;
                if (commands is not null) SerializeRankedCore(measured, data, commands);
                else JsonSerializer.Serialize(measured, data, options);
            }
            catch (LargeCoreDetectedException) when (probe)
            {
                using var ordered = new CoreSnapshotHashStream();
                JsonSerializer.Serialize(ordered, data, TailOptions);
                return Finish(ordered, reserve: true);
            }
            return Finish(measured, canReserve && measured.Length >= LargeCoreBytes);
        }
        return SerializeCoreSnapshot(data, encoding ?? string.Empty);

        CoreSnapshot Finish(CoreSnapshotHashStream body, bool reserve)
        {
            // Small ranked appends may consume part of the existing trailing JSON
            // whitespace. Leave headroom for the next hot write. On overflow or
            // contraction use the usual full reserve, never extend the prior extent
            // just to make it reusable. The CAS still checks the actual SQL length.
            var padding = 0;
            if (reserve)
            {
                var remaining = rankedExtent - body.Length;
                padding = remaining >= 8 * 1024 && remaining <= SuffixReserve.Length
                    ? (int)remaining : SuffixReserve.Length;
                body.Write(SuffixReserve.AsSpan(0, padding));
            }
            return new(new StreamedCoreSnapshot(data, checked((int)body.Length), reserve)
                { PaddingBytes = padding, Commands = commands, ReusedCommandPrefix = body.ReusedCommandPrefix }, body.Checksum());
        }
    }

    private static CoreSnapshot SerializeCoreSnapshot(DataFile data, string databaseEncoding)
    {
        // CAST(BLOB AS TEXT) interprets bytes in the database encoding, not always UTF-8.
        // Select the legacy string path before serialization for UTF-16 or unknown encoding.
        if (!string.Equals(databaseEncoding, "UTF-8", StringComparison.Ordinal))
        {
            var legacy = SerializeSnapshot(data);
            return new(legacy, Sha256(legacy));
        }
        byte[] jsonUtf8;
        using (L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotSerialize))
            jsonUtf8 = JsonSerializer.SerializeToUtf8Bytes(data, PlatformSnapshotJsonOptions);
        return new(jsonUtf8, Convert.ToHexString(SHA256.HashData(jsonUtf8)).ToLowerInvariant());
    }

    // Retained for old reader/checksum and schema-9 -> schema-8 recovery contracts.
    private static string SerializeSnapshot(DataFile data)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.SnapshotSerialize);
        return JsonSerializer.Serialize(data, PlatformSnapshotJsonOptions);
    }


    private CommittedSessionActivity PrepareCommittedSessionActivityMeasured(DataFile data,
        byte[] rollbackSnapshot)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.CommittedIndexPrepare);
        return PrepareCommittedSessionActivity(data, rollbackSnapshot);
    }

    private CommittedSessionActivity SessionActivityForRollbackMeasured(DataFile data, byte[] rollbackSnapshot)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.CommittedIndexPrepare);
        return SessionActivityForRollback(data, rollbackSnapshot);
    }

    // Memory-only rollback state includes the normalized deck domain. The on-disk
    // snapshot/mirror remain compact; a failed database refresh cannot erase the
    // last known committed decks just because writable recovery is unavailable.
    private static byte[] SerializeRollbackState(DataFile data)
    {
        using var metric = L12PlatformOperationMetrics.Measure(L12PlatformOperationPhase.RollbackGzip);
        CompactRuntimeDeckDomain(data);
        return SerializeCompleteInMemoryState(data);
    }

    private static byte[] SerializeCompleteInMemoryState(DataFile data)
    {
        using var bytes = new L12SegmentedWriteBuffer();
        using (var compressed = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true))
            JsonSerializer.Serialize(compressed, data, PlatformMigrationJsonOptions);
        var snapshot = bytes.ToArray(prefixLength: 32);
        SHA256.HashData(snapshot.AsSpan(32), snapshot.AsSpan(0, 32));
        return snapshot;
    }

    private static DataFile DeserializeCompleteInMemoryState(byte[] snapshot)
    {
        if (snapshot.Length <= 32 || !CryptographicOperations.FixedTimeEquals(
                snapshot.AsSpan(0, 32), SHA256.HashData(snapshot.AsSpan(32))))
            throw new InvalidDataException("完整回滚缓存校验失败");
        if (AudioRollbackBases.TryGetValue(snapshot, out var audioBase))
            return RestoreAudioRollback(snapshot, audioBase);
        if (DeliveryBases.TryGetValue(snapshot, out var original))
            return RestoreDeliveryRollback(snapshot, original);
        using var bytes = OpenRollbackMembers(snapshot);
        using var compressed = new GZipStream(bytes, CompressionMode.Decompress);
        return JsonSerializer.Deserialize<DataFile>(compressed, PlatformMigrationJsonOptions)
            ?? throw new InvalidDataException("完整回滚缓存为空");
    }

    private void MarkRollbackViewUnavailable()
    {
        _rollbackViewUnavailable = true;
        PublishCommittedSessionActivity(UnavailableSessionActivity);
        _storageWritable = false;
        _storageMode = "unavailable";
        _storageIssue = "完整回滚缓存恢复失败";
    }

    internal static string StorageFailureSummary(string stage, Exception error)
    {
        // 只记录类型和调用位置，不输出可能含账号、令牌或业务正文的异常消息。
        var result = new StringBuilder("[平台存储故障] ").Append(stage);
        var pending = new Queue<Exception>();
        pending.Enqueue(error);
        for (var count = 0; pending.Count > 0 && count < 8; count++)
        {
            var current = pending.Dequeue();
            result.AppendLine().Append(current.GetType().FullName);
            if (current.StackTrace is { } trace)
                foreach (var line in trace.Split('\n').Take(16)) result.AppendLine().Append(line.TrimEnd());
            if (current is AggregateException aggregate)
                foreach (var inner in aggregate.InnerExceptions.Take(8)) pending.Enqueue(inner);
            else if (current.InnerException is { } inner) pending.Enqueue(inner);
        }
        return result.ToString();
    }

    private static void ReportStorageFailure(string stage, Exception error)
    {
        try { L12Log.Error("platformstore-transactionalstorage", StorageFailureSummary(stage, error)); }
        catch { /* 诊断失败不能替换原异常，也不能改变失败关闭状态。 */ }
    }

    private static string PlatformDatabasePath(string legacyPath)
        => Path.Combine(Path.GetDirectoryName(legacyPath)!, Path.GetFileNameWithoutExtension(legacyPath) + ".db");

    private static string Sha256(string value)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var encoder = Encoding.UTF8.GetEncoder();
        ReadOnlySpan<char> remaining = value.AsSpan();
        Span<byte> buffer = stackalloc byte[4096];
        bool completed;
        do
        {
            // Encoder state preserves pairs/replacement fallback at buffer edges,
            // exactly matching Encoding.UTF8.GetBytes without a whole-value buffer.
            encoder.Convert(remaining, buffer, flush: true, out var consumed, out var written, out completed);
            hash.AppendData(buffer[..written]);
            remaining = remaining[consumed..];
        } while (!completed);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static bool FixedEquals(string? left, string? right)
    {
        if (string.IsNullOrWhiteSpace(left) || string.IsNullOrWhiteSpace(right)) return false;
        var leftBytes = Encoding.UTF8.GetBytes(left);
        var rightBytes = Encoding.UTF8.GetBytes(right);
        return leftBytes.Length == rightBytes.Length && CryptographicOperations.FixedTimeEquals(leftBytes, rightBytes);
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch { }
    }
}
