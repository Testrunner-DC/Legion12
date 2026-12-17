using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace TwelveLegions.Server;

// This manifest only affects the admin read model. Never change journal identities.
// Each review pins complete engine + pool identities, not a commit prefix, dates or
// the pool alone. Add a group/member only after a rules and operation review.
internal static class BalanceEnvironments
{
    private const string T03Pool = "6182d453ffa6504063843f02";
    private static readonly IReadOnlyDictionary<string, string[]> BuiltIn =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            // Media resizing and analytics only. Review evidence in docs/l12/BAL-1217.md.
            ["env:2026-12-02"] =
            [
                $"l12-engine/9c466bfdc16928a7eb55d6b0affd15c94c3e918a/{T03Pool}",
                $"l12-engine/51205f89c640ae180f4032b6e04b0fbc2926b3c1/{T03Pool}"
            ]
        };

    // Publishing a new commit changes its own hash. A release can therefore add
    // reviewed, fully pinned pairs after building, without rebuilding the executable.
    // Only process configuration is accepted, never an HTTP-supplied list of builds.
    private static readonly IReadOnlyDictionary<string, string[]> Groups =
        ReviewedGroups(Environment.GetEnvironmentVariable("L12_BALANCE_REVIEWED_GROUPS"));

    internal static IReadOnlyDictionary<string, string[]> ReviewedGroups(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return BuiltIn;
        if (json.Length > 8192) return Rejected();
        var groups = new Dictionary<string, string[]>(BuiltIn, StringComparer.Ordinal);
        var used = BuiltIn.Values.SelectMany(value => value).ToHashSet(StringComparer.Ordinal);
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 3 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return Rejected();
            foreach (var group in doc.RootElement.EnumerateObject())
            {
                var name = group.Name;
                if (!name.StartsWith("env:",StringComparison.Ordinal) || name.Length is < 5 or > 36 ||
                    name.Skip(4).Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-') ||
                    group.Value.ValueKind != JsonValueKind.Array || group.Value.GetArrayLength() is < 2 or > 32)
                    return Rejected();
                List<string> versions = [];
                string? pool = null;
                foreach (var item in group.Value.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String) return Rejected();
                    var id = item.GetString()!;
                    var parts = id.Split('/');
                    if (parts.Length != 3 || parts[0] != "l12-engine" || parts[1].Length != 40 ||
                        parts[2].Length != 24 || !parts[1].All(char.IsAsciiHexDigitLower) ||
                        !parts[2].All(char.IsAsciiHexDigitLower) || !used.Add(id)) return Rejected();
                    pool ??= parts[2];
                    if (parts[2] != pool) return Rejected();
                    versions.Add(id);
                }
                if (!groups.TryAdd(name,versions.ToArray())) return Rejected();
            }
            return groups;
        }
        catch (JsonException) { return Rejected(); }

        static IReadOnlyDictionary<string, string[]> Rejected()
        {
            L12Log.Error("analytics", "忽略无效的 L12_BALANCE_REVIEWED_GROUPS，仅使用内置平衡环境。");
            return BuiltIn;
        }
    }

    private static readonly IReadOnlyDictionary<string, string> Membership =
        Groups.SelectMany(g => g.Value.Select(key => (Version: key, Group: g.Key)))
              .ToDictionary(x => x.Version, x => x.Group, StringComparer.Ordinal);

    internal static string For(string exact) => Membership.GetValueOrDefault(exact) ?? exact;

    internal static string Condition(string version, Dictionary<string, object> parameters)
    {
        if (version.StartsWith("env:", StringComparison.Ordinal))
        {
            if (!Groups.TryGetValue(version, out var members))
                throw new ArgumentException("平衡环境未归组或已撤销，请重新选择");
            parameters["$balanceVersions"] = JsonSerializer.Serialize(members);
            return "m.effect_version IN (SELECT value FROM json_each($balanceVersions))";
        }
        parameters["$effectVersion"] = version;
        return "m.effect_version=$effectVersion";
    }
}

public sealed partial class MatchRecorder
{
    internal string CurrentBalanceEnvironment => BalanceEnvironments.For(CurrentAnalyticsEffectVersion);

    private sealed record BalanceVersionRow(string EffectVersion, string Environment, long Matches,
        long Samples, string FirstUtc, string LastUtc, string? RulesVersion, string? SeasonId);
    private sealed record BalanceVersionPage(int Page, long Total, List<BalanceVersionRow> Items);

    // Drill down independently of the ten-version summary limit. Apply the same
    // account, match, ranked, date, season and outcome exclusions, before grouping.
    private Task<BalanceVersionPage> ReadBalanceVersionsAsync(L12CardAnalyticsQuery scope, int page,
        CancellationToken token, CardAnalyticsRequestTiming timing)
    {
        if (page < 1 || page > 100_000) throw new ArgumentException("版本页码无效");
        return ReadStudyProjectionAsync("balance-versions-" + page, scope with { EffectVersion = null },
            token, timing, (db, tx, _, _) =>
            {
                using var cmd = db.CreateCommand();
                cmd.Transaction = tx;
                cmd.CommandText = """
                    SELECT effect_version,COUNT(DISTINCT match_id),COUNT(*),MIN(started_utc),MAX(started_utc),
                        CASE WHEN MIN(coalesce(rules_version,''))=MAX(coalesce(rules_version,'')) THEN MIN(rules_version) END,
                        CASE WHEN MIN(coalesce(season_id,''))=MAX(coalesce(season_id,'')) THEN MIN(season_id) END,
                        COUNT(*) OVER()
                    FROM temp.l12_analytics_eligible
                    GROUP BY effect_version
                    ORDER BY MAX(started_utc) DESC,effect_version LIMIT 10 OFFSET $offset;
                    """;
                cmd.Parameters.AddWithValue("$offset", (page - 1) * 10);
                List<BalanceVersionRow> rows = [];
                long total = 0;
                using var reader = cmd.ExecuteReader();
                while (reader.Read())
                {
                    var exact = reader.GetString(0);
                    rows.Add(new(exact, BalanceEnvironments.For(exact), reader.GetInt64(1), reader.GetInt64(2),
                        reader.GetString(3), reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5),
                        reader.IsDBNull(6) ? null : reader.GetString(6)));
                    total = reader.GetInt64(7);
                }
                if (page > 1 && rows.Count == 0) throw new ArgumentException("版本范围已变化，请从第一页重新选择");
                return new BalanceVersionPage(page, total, rows);
            });
    }

    // Only the automatic precomputed windows may fall back. Reuse the eligibility
    // predicate and the admin exclusion lists, then compute a full single environment
    // report. A zero-sample explicit query must remain empty.
    private static string? FindBalanceFallback(SqliteConnection db, SqliteTransaction tx, L12CardAnalyticsQuery scope)
    {
        if (scope.ExcludeOutcomes != null || scope.EffectVersion == null) return null;
        var select = AnalyticsEligibleSelect(scope with { EffectVersion = null }, false, out var args, out _);
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = $"""
            SELECT effect_version FROM ({select})
            WHERE length(effect_version)<=160 AND trim(effect_version)=effect_version
              AND effect_version NOT IN ('all','current','environment') AND effect_version NOT LIKE 'env:%'
            ORDER BY started_utc DESC, effect_version LIMIT 1;
            """;
        AddParameters(cmd, args);
        return cmd.ExecuteScalar() is string version ? BalanceEnvironments.For(version) : null;
    }

    private static bool BeijingWindow(L12CardAnalyticsQuery scope)
        => scope.FromUtc?.UtcDateTime.TimeOfDay == TimeSpan.FromHours(16)
            && scope.ToUtc?.UtcDateTime.TimeOfDay == TimeSpan.FromHours(16);
}
