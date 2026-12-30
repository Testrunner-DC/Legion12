using Microsoft.Data.Sqlite;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Numeric-only test observation of the actual SQL scalar; never sent to clients.
    internal Action<long>? RankedWindowCandidateCountObserver { get; set; }
    // Count raw candidates only up to the threshold, before payload validation removes
    // damaged records. Reaching the limit is already enough to fail closed.
    public async Task<bool> IsRankedAnalyticsWindowCompleteAsync(DateTimeOffset windowStart,
        int limit = 20_000)
    {
        limit = Math.Clamp(limit, 1, 20_000);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT COUNT(*) FROM (
               SELECT 1 FROM matches m
               WHERE m.ended_utc IS NOT NULL AND m.mode_id='ranked' AND COALESCE(m.account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(m.account_1,'') NOT LIKE 'ranked-bot-%'
                 AND m.winner IN (0,1) AND COALESCE(m.error,'')=''
                 AND NOT EXISTS (SELECT 1 FROM ranked_settlement_outbox o WHERE o.match_id=m.match_id)
                 AND julianday(m.started_utc) >= julianday($window_start)
               UNION ALL
               SELECT 1 FROM matches m
               JOIN ranked_settlement_outbox o ON o.match_id=m.match_id
               JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
               JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
               WHERE m.mode_id='ranked' AND COALESCE(m.account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(m.account_1,'') NOT LIKE 'ranked-bot-%' AND m.ended_utc IS NOT NULL AND m.winner IN (0,1)
                 AND COALESCE(m.error,'')='' AND o.status='applied' AND COALESCE(o.last_error,'')=''
                 AND NOT EXISTS (SELECT 1 FROM ranked_recovery_quarantine q WHERE q.match_id=m.match_id)
                 AND julianday(m.started_utc) >= julianday($window_start)
               LIMIT $limit);
            """;
        command.Parameters.AddWithValue("$window_start", windowStart.ToUniversalTime().ToString("O"));
        command.Parameters.AddWithValue("$limit", limit);
        var count = (long)(await command.ExecuteScalarAsync() ?? long.MaxValue);
        RankedWindowCandidateCountObserver?.Invoke(count);
        return count < limit;
    }

    // This memo holds only immutable facts derived from a verified payload.
    // Never keep the envelope (fingerprints), names, eligibility or viewer data.
    private sealed record RankedSettlementFacts(string MatchId, string FirstAccountId, string SecondAccountId,
        string FirstMasterId, string SecondMasterId, int? Winner, string StartedUtc, DateTimeOffset EndedAt);

    // Published dictionaries are never mutated. Concurrent reads may replace the
    // memo without changing results. Each query returns at most 20,000 settlements.
    private Dictionary<string, RankedSettlementFacts> _rankedSettlementFacts = new(StringComparer.Ordinal);

    private static bool MatchesRankedPayloadHash(string json, string expected)
    {
        if (expected.Length != 64) return false;
        if (json.Length > 1024) return string.Equals(PersistenceHash(json), expected, StringComparison.Ordinal);
        Span<byte> utf8 = stackalloc byte[Encoding.UTF8.GetMaxByteCount(json.Length)];
        int written = Encoding.UTF8.GetBytes(json, utf8);
        Span<byte> digest = stackalloc byte[32];
        SHA256.HashData(utf8[..written], digest);
        Span<char> hex = stackalloc char[64];
        return Convert.TryToHexStringLower(digest, hex, out _) && hex.SequenceEqual(expected);
    }

    // A ranking request may join the next scan only until it starts. In particular,
    // it must never reuse a scan that predates a rename, quarantine or settlement.
    private readonly SemaphoreSlim _rankedScan = new(2, 2);
    private volatile bool _rankedScanExpensive;
    private readonly object _rankedScanLock = new();
    private TaskCompletionSource<IReadOnlyList<L12RankingMatch>>? _nextRankedScan;
    internal Func<Task>? RankedScanCompletedObserver { get; set; }

    public Task<IReadOnlyList<L12RankingMatch>> ListRankedAnalyticsMatchesAsync(int limit = 20_000)
    {
        limit = Math.Clamp(limit, 1, 20_000);
        if (limit != 20_000) return ReadRankedAnalyticsMatchesAsync(limit);

        TaskCompletionSource<IReadOnlyList<L12RankingMatch>> batch;
        lock (_rankedScanLock)
        {
            if (_nextRankedScan is not null) return _nextRankedScan.Task;
            _nextRankedScan = batch = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        _ = RunRankedScanAsync(batch);
        return batch.Task;
    }

    private async Task RunRankedScanAsync(TaskCompletionSource<IReadOnlyList<L12RankingMatch>> batch)
    {
        // Keep a second lane for independent arrivals. Only collect bursts after
        // a costly scan, and never extend the window for a later arrival.
        if (_rankedScanExpensive) await Task.Delay(2).ConfigureAwait(false);
        await _rankedScan.WaitAsync().ConfigureAwait(false);
        lock (_rankedScanLock) _nextRankedScan = null;
        try
        {
            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            var rows = await ReadRankedAnalyticsMatchesAsync(20_000).ConfigureAwait(false);
            _rankedScanExpensive = System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds >= 50;
            if (RankedScanCompletedObserver is { } observe) await observe().ConfigureAwait(false);
            batch.SetResult(rows);
        }
        catch (OperationCanceledException error) { batch.SetCanceled(error.CancellationToken); }
        catch (Exception error) { batch.SetException(error); }
        finally { _rankedScan.Release(); }
    }

    // The legacy-import query deliberately excludes outboxes. Analytics must not share that filter.
    private async Task<IReadOnlyList<L12RankingMatch>> ReadRankedAnalyticsMatchesAsync(int limit)
    {
        var result = (await ListRankingMatchesAsync(limit))
            .Where(item => DateTimeOffset.TryParse(item.StartedUtc, out _)
                && DateTimeOffset.TryParse(item.EndedUtc, out _))
            .DistinctBy(item => item.MatchId, StringComparer.OrdinalIgnoreCase).ToDictionary(item => item.MatchId,
            StringComparer.OrdinalIgnoreCase);
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.match_id,m.player_0,m.player_1,m.started_utc,m.ended_utc,m.winner,m.first_player,
                   p0.master_id,p0.master_name,p1.master_id,p1.master_name,
                   m.account_0,m.account_1,o.payload_json,o.payload_hash
            FROM matches m
            JOIN ranked_settlement_outbox o ON o.match_id=m.match_id
            JOIN match_participants p0 ON p0.match_id=m.match_id AND p0.player_index=0
            JOIN match_participants p1 ON p1.match_id=m.match_id AND p1.player_index=1
            WHERE m.mode_id='ranked' AND COALESCE(m.account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(m.account_1,'') NOT LIKE 'ranked-bot-%' AND m.ended_utc IS NOT NULL AND m.winner IN (0,1)
              AND COALESCE(m.error,'')='' AND o.status='applied' AND COALESCE(o.last_error,'')=''
              AND NOT EXISTS (SELECT 1 FROM ranked_recovery_quarantine q WHERE q.match_id=m.match_id)
            ORDER BY m.started_utc DESC LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", limit);
        var previous = Volatile.Read(ref _rankedSettlementFacts);
        var current = new Dictionary<string, RankedSettlementFacts>(Math.Min(previous.Count, limit), StringComparer.Ordinal);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            try
            {
                var json = reader.GetString(13);
                var hash = reader.GetString(14);
                if (!MatchesRankedPayloadHash(json, hash)) continue;
                if (!previous.TryGetValue(hash, out var payload))
                {
                    var envelope = JsonSerializer.Deserialize<L12RankedSettlementEnvelope>(json, RankedPersistenceJson);
                    if (envelope is null) continue;
                    ValidateSettlement(envelope);
                    if (envelope.ConclusionKind.Contains("invalid", StringComparison.OrdinalIgnoreCase)) continue;
                    payload = new RankedSettlementFacts(envelope.MatchId, envelope.FirstAccountId, envelope.SecondAccountId,
                        envelope.FirstMasterId, envelope.SecondMasterId, envelope.Winner,
                        envelope.StartedAt.ToString("O"), envelope.EndedAt);
                }
                // Recheck the current row even on a hit. The hash covers only the envelope.
                if (payload.MatchId != reader.GetString(0) || payload.Winner != reader.GetInt32(5)
                    || payload.FirstAccountId != reader.GetString(11) || payload.SecondAccountId != reader.GetString(12)
                    || payload.FirstMasterId != reader.GetString(7) || payload.SecondMasterId != reader.GetString(9)
                    || !DateTimeOffset.TryParse(reader.GetString(3), out var started)
                    || !DateTimeOffset.TryParse(reader.GetString(4), out var ended)
                    || started > ended || payload.EndedAt != ended
                    || reader.IsDBNull(6) || reader.GetInt32(6) is not (0 or 1)) continue;
                if (payload.MatchId.Length + payload.FirstAccountId.Length + payload.SecondAccountId.Length
                    + payload.FirstMasterId.Length + payload.SecondMasterId.Length <= 256)
                    current[hash] = payload;
                result[payload.MatchId] = new L12RankingMatch(payload.MatchId, reader.GetString(1), reader.GetString(2),
                    payload.StartedUtc, reader.GetString(4), payload.Winner,
                    reader.IsDBNull(8) ? "" : reader.GetString(8), reader.IsDBNull(10) ? "" : reader.GetString(10),
                    reader.GetInt32(6), payload.FirstMasterId, payload.SecondMasterId,
                    payload.FirstAccountId, payload.SecondAccountId);
            }
            catch (Exception error) when (error is JsonException or InvalidDataException or InvalidOperationException
                                          or FormatException)
            {
                // Isolate one damaged row; do not reinterpret it as an eligible legacy result.
            }
        }
        Volatile.Write(ref _rankedSettlementFacts, current);
        // The two individually sorted streams can interleave. Take on an ordered
        // sequence can then trigger quadratic partial sorting. Each stream is
        // already bounded by limit, so sort at most 40,000 rows stably first.
        var ordered = result.Values.OrderByDescending(item => DateTimeOffset.Parse(item.StartedUtc)).ToArray();
        return Array.AsReadOnly(ordered.Length <= limit ? ordered : ordered[..limit]);
    }
}
