using System.Text.Json;
using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal sealed class L12ReadAuditDiagnostic(string phase)
{
    internal string Phase { get; } = phase;
    internal int Attempts { get; set; }
    internal long ElapsedMilliseconds { get; set; }
}

public sealed partial class L12PlatformStore
{
    private int _waitingReadAudits;

    // A page may already be reconstructed when a local business save takes
    // the SQLite writer. Suspend only the audit, never the whole HTTP read.
    internal async Task RecordAdminReadAsync(L12AccountView actor, L12Permission permission,
        string category, string action, string target, L12AdminAuditContext context,
        CancellationToken cancellationToken, TimeSpan? recoveryBudget = null)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            RecordAdminRead(actor, permission, category, action, target, context, cancellationToken);
        }
        catch (L12PlatformStorageUnavailableException error) when (
            error.InnerException is SqliteException { SqliteErrorCode: 5 or 6 } &&
            error.Data[nameof(L12ReadAuditDiagnostic)] is L12ReadAuditDiagnostic { Phase: "lock", Attempts: 1 } first)
        {
            // The synchronous path skips its retry when the local gate is held.
            // BEGIN failed: no row was inserted and no commit can be in doubt.
            // Do not retain a connection, deployment lease or monitor while waiting.
            // Match reads overlap multi-second snapshot writes. Leave time for
            // the append and response inside the client's 10 s attempt deadline.
            // Analytics must still fail fast when a writer stays blocked.
            // Its existing queue may shorten this allowance, never extend it.
            var limit = TimeSpan.FromSeconds(category == "match" ? 6.5 : 1.35);
            if (recoveryBudget is { } remainingBudget && remainingBudget < limit)
                limit = remainingBudget;
            var waiting = Interlocked.Increment(ref _waitingReadAudits);
            try
            {
                if (waiting > 16 || limit <= Stopwatch.GetElapsedTime(started)) throw;
                StorageFailureInjector?.Invoke("before-read-audit-local-wait");
                for (var delay = 50; ; delay = Math.Min(250, delay * 2))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var remaining = limit - Stopwatch.GetElapsedTime(started);
                    if (remaining <= TimeSpan.Zero) throw;
                    if (Monitor.TryEnter(_gate))
                    {
                        Monitor.Exit(_gate);
                        break;
                    }
                    await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(Math.Ceiling(remaining.TotalMilliseconds), delay)),
                        cancellationToken).ConfigureAwait(false);
                }

                // Gate availability is only a hint. Revalidate the current actor,
                // permission version, storage revision and generation in the transaction.
                try
                {
                    RecordAdminRead(actor, permission, category, action, target, context, cancellationToken);
                }
                catch (Exception retry) when (retry.Data[nameof(L12ReadAuditDiagnostic)] is L12ReadAuditDiagnostic last)
                {
                    last.Attempts += first.Attempts;
                    last.ElapsedMilliseconds = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                    throw;
                }
            }
            finally
            {
                first.ElapsedMilliseconds = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                Interlocked.Decrement(ref _waitingReadAudits);
            }
        }
    }

    // The existing audit ledger is authoritative. A pure read must not rebuild
    // the business snapshot, mirror, rollback cache, or committed read generation.
    private void AppendCommittedReadAudit(L12AccountView actor, L12Permission permission,
        string category, string action, string target, L12AdminAuditContext context,
        CancellationToken cancellationToken)
    {
        var started = Stopwatch.GetTimestamp();
        AdminAuditRow? row = null;
        // Only a rolled-back busy/locked append or a changed local authority may retry.
        // A stale instance, revoked permission, I/O failure or unknown commit outcome may not.
        for (var attempt = 0; ; attempt++)
        {
        cancellationToken.ThrowIfCancellationRequested();
        var committed = Volatile.Read(ref _committedSessionActivity);
        var current = RequireCommittedAuditActor(committed, actor, permission);
        row ??= new AdminAuditRow
        {
            ActorId = current.Id, ActorName = current.Username, Category = category,
            Action = action, Target = target, Comment = "read",
            CorrelationId = context.CorrelationId, Outcome = "succeeded",
            Permission = L12Authorization.Key(permission), Reason = "read",
            CommandId = context.CommandId, IdempotencyKey = context.IdempotencyKey,
            DryRun = context.DryRun, ExpectedVersion = context.ExpectedVersion,
            RequestMethod = context.RequestMethod, RequestPath = context.RequestPath,
        };
        try
        {
            AppendCommittedReadAuditRow(committed, actor, permission, row, cancellationToken);
            return;
        }
        catch (L12PlatformStorageUnavailableException error)
        {
            if (error.Data[nameof(L12ReadAuditDiagnostic)] is L12ReadAuditDiagnostic readError)
            {
                readError.Attempts = attempt + 1;
                readError.ElapsedMilliseconds = (long)Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            }
            var retryable = error.InnerException is SqliteException { SqliteErrorCode: 5 or 6 }
                || ((error is L12PlatformStorageConflictException || error.Data[nameof(L12ReadAuditDiagnostic)] is L12ReadAuditDiagnostic { Phase: "generation" })
                    && !ReferenceEquals(Volatile.Read(ref _committedSessionActivity), committed));
            if (attempt != 0 || !retryable) throw;
            if (error.InnerException is SqliteException { SqliteErrorCode: 5 or 6 })
            {
                // The local authority gate is still occupied after the first
                // busy result. Keep a single bounded SQLite attempt instead
                // of spending another timeout on that same local contention.
                // This is only a zero-wait retry hint, never commit permission;
                // a retry still rechecks authority, authorization and revision.
                if (!Monitor.TryEnter(_gate, 0)) throw;
                Monitor.Exit(_gate);
            }
            StorageFailureInjector?.Invoke("before-read-audit-retry");
            if (cancellationToken.WaitHandle.WaitOne(50)) cancellationToken.ThrowIfCancellationRequested();
        }
        }
    }

    private L12AccountView RequireCommittedAuditActor(CommittedSessionActivity committed,
        L12AccountView actor, L12Permission permission)
    {
        if (!committed.Available || !Volatile.Read(ref _storageWritable))
            throw new L12PlatformStorageUnavailableException("审计事务存储当前不可用");
        if (!committed.ActiveAccounts.TryGetValue(actor.Id, out var current)
            || current.PermissionVersion != actor.PermissionVersion || current.Role != actor.Role
            || !L12Authorization.HasPermission(current, permission))
        {
            var error = new UnauthorizedAccessException("管理读取权限已变化，请重新登录");
            error.Data[nameof(L12ReadAuditDiagnostic)] = new L12ReadAuditDiagnostic("permission");
            throw error;
        }
        return current;
    }

    private void AppendCommittedReadAuditRow(CommittedSessionActivity committed, L12AccountView actor,
        L12Permission permission, AdminAuditRow row, CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(row, PlatformSnapshotJsonOptions);
        var checksum = Sha256(payload);
        cancellationToken.ThrowIfCancellationRequested();
        using var deployment = EnterDeploymentMutation();
        var phase = "open";
        try
        {
            StorageFailureInjector?.Invoke("before-read-audit-attempt");
            using var connection = OpenReadAuditDatabase();
            phase = "lock";
            using var transaction = connection.BeginTransaction(deferred: false);
            phase = "authority";
            var revision = ReadStorageRevision(connection, transaction);
            if (revision != committed.Revision)
            {
                var error = new L12PlatformStorageConflictException(committed.Revision, revision);
                error.Data[nameof(L12ReadAuditDiagnostic)] = new L12ReadAuditDiagnostic(phase);
                throw error;
            }
            using (var schema = connection.CreateCommand())
            {
                schema.Transaction = transaction;
                schema.CommandText = "SELECT schema_version FROM platform_state WHERE singleton_id=1;";
                if (Convert.ToInt32(schema.ExecuteScalar()) != PlatformStorageSchemaVersion)
                    throw new InvalidDataException("只读审计需要当前存储结构");
            }
            cancellationToken.ThrowIfCancellationRequested();
            phase = "append";
            StorageFailureInjector?.Invoke("before-read-audit-append");
            using (var command = CreateAuditInsert(connection, transaction, row, payload, checksum, ignore: false))
                if (command.ExecuteNonQuery() != 1)
                    throw new InvalidDataException("审计追加未写入唯一事件");
            phase = "commit";
            StorageFailureInjector?.Invoke("before-read-audit-commit");
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReferenceEquals(Volatile.Read(ref _committedSessionActivity), committed))
                throw ReadAuditUnavailable("generation");
            RequireCommittedAuditActor(committed, actor, permission);
            transaction.Commit();
            // No allocation, publication, callbacks or fallible work after commit.
        }
        catch (OperationCanceledException) { throw; }
        catch (UnauthorizedAccessException) { throw; }
        catch (L12PlatformStorageUnavailableException) { throw; }
        catch (Exception error) when (error is SqliteException or IOException or InvalidDataException or JsonException)
        {
            // This independent transaction cannot invalidate the business generation.
            throw ReadAuditUnavailable(phase, error);
        }
    }

    private static L12PlatformStorageUnavailableException ReadAuditUnavailable(string phase, Exception? inner = null)
    {
        // Keep the existing public exception contract; diagnostics never enter the response.
        var error = new L12PlatformStorageUnavailableException("读取审计暂时无法保存，请稍后重试", inner);
        error.Data[nameof(L12ReadAuditDiagnostic)] = new L12ReadAuditDiagnostic(phase);
        return error;
    }

    private SqliteConnection OpenReadAuditDatabase()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = _databasePath, Mode = SqliteOpenMode.ReadWrite,
            Pooling = false, Cache = SqliteCacheMode.Private, ForeignKeys = true, DefaultTimeout = 1,
        }.ToString());
        try
        {
            connection.Open();
            AttachSyntheticStorageMeasurement(connection);
            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA busy_timeout=1000; PRAGMA synchronous=FULL;";
            command.ExecuteNonQuery();
            return connection;
        }
        catch { connection.Dispose(); throw; }
    }

    private static SqliteCommand CreateAuditInsert(SqliteConnection connection, SqliteTransaction transaction,
        AdminAuditRow row, string payload, string checksum, bool ignore)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT {(ignore ? "OR IGNORE " : "")}INTO admin_audit_events(
                id,created_utc,category,outcome,actor_id,command_id,correlation_id,payload_json,payload_sha256)
            VALUES($id,$created,$category,$outcome,$actor,$command,$correlation,$payload,$checksum);
            """;
        command.Parameters.AddWithValue("$id", row.Id);
        command.Parameters.AddWithValue("$created", row.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("$category", row.Category);
        command.Parameters.AddWithValue("$outcome", row.Outcome);
        command.Parameters.AddWithValue("$actor", row.ActorId);
        command.Parameters.AddWithValue("$command", (object?)row.CommandId ?? DBNull.Value);
        command.Parameters.AddWithValue("$correlation", (object?)row.CorrelationId ?? DBNull.Value);
        command.Parameters.AddWithValue("$payload", payload);
        command.Parameters.AddWithValue("$checksum", checksum);
        return command;
    }

    private static AdminAuditRow ReadValidatedAudit(SqliteDataReader reader, AdminAuditRow? cached = null)
    {
        var payload = reader.GetString(7);
        if (!FixedEquals(reader.GetString(8), Sha256(payload)))
            throw new InvalidDataException("独立审计事件校验和不匹配");
        var row = cached is not null && JsonSerializer.Serialize(cached, PlatformSnapshotJsonOptions) == payload
            ? cached : JsonSerializer.Deserialize<AdminAuditRow>(payload, PlatformSnapshotJsonOptions)
                ?? throw new InvalidDataException("独立审计事件无法反序列化");
        if (row.Id != reader.GetString(0) || row.CreatedAt.ToString("O") != reader.GetString(1)
            || row.Category != reader.GetString(2) || row.Outcome != reader.GetString(3)
            || row.ActorId != reader.GetString(4)
            || row.CommandId != (reader.IsDBNull(5) ? null : reader.GetString(5))
            || row.CorrelationId != (reader.IsDBNull(6) ? null : reader.GetString(6)))
            throw new InvalidDataException("独立审计事件元数据与正文不一致");
        return row;
    }
}
