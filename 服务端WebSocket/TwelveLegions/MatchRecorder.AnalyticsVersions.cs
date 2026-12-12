using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // A version is an exact recorded identity, not a design ruling about equivalent balance.
    // Run on the post-exclusion temp tables before search, page size or a card sample threshold.
    private static L12VersionScope ReadVersionScope(SqliteConnection connection, L12CardAnalyticsQuery query,
        string? cardId = null, SqliteTransaction? transaction = null)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        var join = cardId is null ? "" : """
            LEFT JOIN temp.l12_analytics_inclusions i
                ON i.card_id=$card AND i.match_id=e.match_id AND i.player_index=e.player_index
            """;
        var focus = cardId is null ? "1" : "i.match_id IS NOT NULL";
        if (cardId is not null) cmd.Parameters.AddWithValue("$card", cardId);
        // All recorded starts use the canonical UTC "O" form. Missing dimensions are
        // counted explicitly so a mixed group cannot be labelled with one known value.
        cmd.CommandText = $"""
            WITH seats AS (
              SELECT e.match_id,e.effect_version,e.started_utc,
                     coalesce(e.season_id,'') season_id,coalesce(e.rules_version,'') rules_version,
                     {focus} AS focused
              FROM temp.l12_analytics_eligible e {join})
            SELECT effect_version,COUNT(DISTINCT match_id),COUNT(*),MIN(started_utc),MAX(started_utc),
                   COUNT(DISTINCT match_id) FILTER (WHERE focused),SUM(focused),
                   MIN(started_utc) FILTER (WHERE focused),MAX(started_utc) FILTER (WHERE focused) AS last_seen,
                   CASE WHEN MIN(season_id) FILTER (WHERE focused)=MAX(season_id) FILTER (WHERE focused)
                        THEN MIN(season_id) FILTER (WHERE focused) END,
                   CASE WHEN MIN(rules_version) FILTER (WHERE focused)=MAX(rules_version) FILTER (WHERE focused)
                        THEN MIN(rules_version) FILTER (WHERE focused) END
            FROM seats GROUP BY effect_version ORDER BY last_seen DESC, effect_version;
            """;
        using var reader = cmd.ExecuteReader();
        var environment = new VersionTotals();
        var included = new VersionTotals();
        var rows = new List<L12VersionGroup>(10);
        // Keep the complete counts even for a long history or unusually large legacy labels.
        var remaining = 4800;
        while (reader.Read())
        {
            environment.Add(reader, 1);
            if (reader.GetInt64(5) == 0) continue;
            included.Add(reader, 5);
            if (rows.Count == 10 || remaining <= 0) continue;
            var group = new L12VersionGroup(reader.GetString(0), reader.GetInt64(5), reader.GetInt64(6),
                reader.GetString(7), reader.GetString(8), reader.IsDBNull(9) ? null : reader.GetString(9),
                reader.IsDBNull(10) ? null : reader.GetString(10));
            remaining -= JsonSerializer.SerializeToUtf8Bytes(group).Length + 1;
            if (remaining >= 0) rows.Add(group);
        }
        return new(query.EffectVersion, environment.Span(), cardId is null ? null : included.Span(), rows);
    }

    private sealed class VersionTotals
    {
        private long _matches, _samples, _versions;
        private string? _first, _last;

        internal void Add(SqliteDataReader reader, int start)
        {
            _matches += reader.GetInt64(start);
            _samples += reader.GetInt64(start + 1);
            _versions++;
            var first = reader.GetString(start + 2);
            var last = reader.GetString(start + 3);
            if (_first is null || string.CompareOrdinal(first, _first) < 0) _first = first;
            if (_last is null || string.CompareOrdinal(last, _last) > 0) _last = last;
        }

        internal L12VersionSpan Span() => new(_matches, _samples, _versions, _first, _last);
    }
}
