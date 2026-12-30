using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private const int MaximumAnalyticsBreakdowns = 200;
    private const int MaximumAnalyticsTimingBuckets = 200;
    private const int MaximumAnalyticsQuantityBuckets = 20;
    private const int MaximumAnalyticsMatchups = 200;

    private sealed record AnalyticsPopulation(long EligibleMatches, long SampleSize, long Wins)
    {
        public double? BaselineWinRate => RateOrNull(Wins, SampleSize);
    }

    private sealed record MetricCoverageCounts(long Exact, long Inferred, long Partial,
        long? PartialOrInferredOnlySamples = null);

    private sealed record CardAnalyticsRow(
        string CardId,
        long IncludedSamples,
        long IncludedMatches,
        long Wins,
        long DrawnMatches,
        long PlayedMatches,
        long DrawnSamples,
        long PlayedSamples,
        long ActivatedSamples,
        long SettledSamples,
        long ResolvedSamples,
        long NegatedSamples,
        long FizzledSamples,
        long ActivatedCount,
        long ResolvedCount,
        long NegatedCount,
        long FizzledCount,
        long ExactFacts,
        long InferredFacts,
        long PartialFacts,
        long TotalQuantity,
        long GihSamples,
        long GihWins,
        long GnsSamples,
        long GnsWins,
        long NotStartedSamples,
        MetricCoverageCounts DrawCoverage,
        MetricCoverageCounts PlayCoverage,
        MetricCoverageCounts ActivationCoverage,
        MetricCoverageCounts SettlementCoverage);

    public Task<L12CardAnalyticsPage> ListCardAnalyticsAsync(L12CardAnalyticsQuery query,
        CancellationToken cancellationToken = default)
        => ListCardAnalyticsAsync(query, cancellationToken, new CardAnalyticsRequestTiming());

    internal async Task<L12CardAnalyticsPage> ListCardAnalyticsAsync(L12CardAnalyticsQuery query,
        CancellationToken cancellationToken, CardAnalyticsRequestTiming timing)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var requestBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        requestBudget.CancelAfter(CardAnalyticsHardBudget);
        var epoch = AnalyticsCacheEpoch;
        try
        {
            var normalized = NormalizeAnalyticsQuery(query);
            return (await ExecuteCardAnalyticsAsync(AnalyticsResultCacheKey("list", normalized), epoch,
                requestBudget.Token, timing, execution => ComputeCardAnalyticsPage(execution, normalized)))!;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (AnalyticsCacheEpoch != epoch) throw CardAnalyticsUnavailableException.Changed();
            throw CardAnalyticsUnavailableException.TimedOut();
        }
        finally { timing.SetTotal(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }

    private static L12CardAnalyticsPage ComputeCardAnalyticsPage(CardAnalyticsExecution execution,
        L12CardAnalyticsQuery normalized)
    {
        var connection = execution.Connection;
        var outcomes = execution.Measure(CardAnalyticsStage.ScopeTotal, () =>
            PrepareAnalyticsScopeAsync(connection, normalized, includeFacts: true).GetAwaiter().GetResult());
        var population = execution.Measure(CardAnalyticsStage.Population, () =>
            ReadAnalyticsPopulationAsync(connection, normalized).GetAwaiter().GetResult());
        var pageRows = execution.Measure(CardAnalyticsStage.Rows, () =>
            ReadCardAnalyticsRowsAsync(connection, normalized, normalized.Limit).GetAwaiter().GetResult());
        var rows = pageRows.Rows;
        var cardIds = rows.Select(row => row.CardId).ToArray();
        var structures = execution.Measure(CardAnalyticsStage.Structures, () =>
            ReadAnalyticsSampleStructuresAsync(connection, cardIds).GetAwaiter().GetResult());
        var comparisons = execution.Measure(CardAnalyticsStage.Comparisons, () =>
            ReadStratifiedComparisonsAsync(connection, cardIds).GetAwaiter().GetResult());
        var items = rows.Select(row => ToAnalyticsItem(row, population,
            structures.GetValueOrDefault(row.CardId), comparisons.GetValueOrDefault(row.CardId),
            normalized.MinimumSampleSize, factsLoaded: false)).ToArray();
        // A page past the end has no row to carry the window count, so only then pay for the
        // separate count query. Every other page reuses the number the grouped pass already had.
        var total = rows.Count > 0
            ? pageRows.Total
            : execution.Measure(CardAnalyticsStage.Count, () =>
                CountCardAnalyticsRowsAsync(connection, normalized).GetAwaiter().GetResult());
        var coverage = execution.Measure(CardAnalyticsStage.Coverage, () =>
            ReadAnalyticsCoverageAsync(connection, normalized, population.SampleSize,
                factsLoaded: false).GetAwaiter().GetResult());
        var versions = execution.Measure(CardAnalyticsStage.Coverage, () => ReadVersionScope(connection, normalized));
        return new L12CardAnalyticsPage(items, total, null,
            new L12CardAnalyticsPageSummary(population.EligibleMatches, population.SampleSize,
                population.BaselineWinRate, normalized.MinimumSampleSize, "participant", coverage, outcomes, versions),
            normalized.Page, normalized.Limit);
    }

    public Task<L12CardAnalyticsDetail?> GetCardAnalyticsAsync(string cardId,
        L12CardAnalyticsQuery query, bool includeRecentMatches = true,
        CancellationToken cancellationToken = default)
        => GetCardAnalyticsAsync(cardId, query, includeRecentMatches, cancellationToken,
            new CardAnalyticsRequestTiming());

    internal async Task<L12CardAnalyticsDetail?> GetCardAnalyticsAsync(string cardId,
        L12CardAnalyticsQuery query, bool includeRecentMatches, CancellationToken cancellationToken,
        CardAnalyticsRequestTiming timing)
    {
        if (string.IsNullOrWhiteSpace(cardId)) return null;
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var requestBudget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        requestBudget.CancelAfter(CardAnalyticsHardBudget);
        var epoch = AnalyticsCacheEpoch;
        try
        {
            var normalizedCardId = cardId.Trim();
            var normalized = NormalizeAnalyticsQuery(query with { Cursor = null, Search = null });
            var cacheKey = AnalyticsResultCacheKey("detail-statistics", normalized, normalizedCardId);
            var cached = await ExecuteCardAnalyticsAsync(cacheKey, epoch, requestBudget.Token, timing,
                execution => ComputeScopedDetail(execution, normalizedCardId, normalized, epoch));
            if (cached is null) return null;
            var statistics = cached.Detail;
            if (!includeRecentMatches || statistics.Reason == "insufficient-sample") return statistics!;
            var recent = await ExecuteCardAnalyticsAsync<IReadOnlyList<L12AdminMatchSummary>>(
                AnalyticsResultCacheKey("detail-recent", normalized, normalizedCardId), epoch,
                requestBudget.Token, timing, execution => execution.Measure(CardAnalyticsStage.Recent,
                    () => ReadCardAnalyticsRecentMatches(execution, normalized, normalizedCardId)), cacheResult: false);
            requestBudget.Token.ThrowIfCancellationRequested();
            if (AnalyticsCacheEpoch != epoch) throw CardAnalyticsUnavailableException.Changed();
            return statistics! with
            {
                RecentMatches = recent!,
            };
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (AnalyticsCacheEpoch != epoch) throw CardAnalyticsUnavailableException.Changed();
            throw CardAnalyticsUnavailableException.TimedOut();
        }
        finally { timing.SetTotal(System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }

    private ScopedDetail? ComputeScopedDetail(CardAnalyticsExecution execution,
        string cardId, L12CardAnalyticsQuery query, long epoch)
    {
        // Outcome exclusions also remove rows from the temporary seat table.
        // Always run their original scan, even when a similar card is cached.
        var scope = query.ExcludeOutcomes is null ? AnalyticsResultCacheKey("detail-outcomes", query) : null;
        var shared = scope is null ? null : FindDetailOutcomes(scope, epoch);
        var detail = ComputeCardAnalyticsDetail(execution, cardId, query, shared?.Outcomes);
        return detail is null ? null : new ScopedDetail(detail, scope, shared?.ExpiresAt);
    }

    private static L12CardAnalyticsDetail? ComputeCardAnalyticsDetail(CardAnalyticsExecution execution,
        string cardId, L12CardAnalyticsQuery query, L12AnalyticsOutcomes? sharedOutcomes)
    {
        var connection = execution.Connection;
        var outcomes = execution.Measure(CardAnalyticsStage.ScopeTotal, () =>
            PrepareAnalyticsScopeAsync(connection, query, cardId, includeFacts: true, singleDetail: true,
                sharedOutcomes: sharedOutcomes).GetAwaiter().GetResult());
        if (outcomes is null) return null;
        var population = execution.Measure(CardAnalyticsStage.Population, () =>
            ReadAnalyticsPopulationAsync(connection, query).GetAwaiter().GetResult());
        var row = execution.Measure(CardAnalyticsStage.Rows, () =>
            ReadSingleCardAnalyticsRowAsync(connection, query, cardId).GetAwaiter().GetResult());
        if (row is null) return null;
        if (ReferenceEquals(outcomes, sharedOutcomes))
        {
            // Only decisive, finished seats enter this table. Without exclusions,
            // the before/after card counts both come from this card's own rows.
            outcomes = outcomes with
            {
                BeforeSamples = row.IncludedSamples, BeforeWins = row.Wins,
                AfterSamples = row.IncludedSamples, AfterWins = row.Wins,
            };
        }
        var versions = execution.Measure(CardAnalyticsStage.Coverage, () => ReadVersionScope(connection, query, cardId));
        var sources = ReadHandSources(connection, cardId);
        if (row.IncludedSamples < query.MinimumSampleSize)
        {
            // The card exists in scope but is below the threshold. Returning null here used to make
            // this indistinguishable from "no such card"; the caller could only answer 404.
            var insufficient = ToAnalyticsItem(row, population, null, null, query.MinimumSampleSize, factsLoaded: true);
            return new L12CardAnalyticsDetail(insufficient, [], [], [], [], [],
                insufficient.Coverage, "insufficient-sample", sources, outcomes, versions);
        }
        var target = new[] { cardId };
        var structures = execution.Measure(CardAnalyticsStage.Structures, () =>
            ReadAnalyticsSampleStructuresAsync(connection, target).GetAwaiter().GetResult());
        var comparisons = execution.Measure(CardAnalyticsStage.Comparisons, () =>
            ReadStratifiedComparisonsAsync(connection, target).GetAwaiter().GetResult());
        var summary = ToAnalyticsItem(row, population, structures.GetValueOrDefault(cardId),
            comparisons.GetValueOrDefault(cardId), query.MinimumSampleSize, factsLoaded: true);
        var breakdowns = execution.Measure(CardAnalyticsStage.Breakdowns, () =>
            ReadBreakdownsAsync(connection, query, cardId,
                sparse: row.IncludedSamples * 8 < population.SampleSize).GetAwaiter().GetResult());
        execution.Check();
        var quantities = execution.Measure(CardAnalyticsStage.Quantity, () =>
            ReadQuantityDistributionAsync(connection, query, cardId).GetAwaiter().GetResult());
        var turns = execution.Measure(CardAnalyticsStage.Turns, () =>
            ReadTurnDistributionAsync(connection, query, cardId).GetAwaiter().GetResult());
        var matchups = execution.Measure(CardAnalyticsStage.Matchups, () =>
            ReadMatchupsAsync(connection, query, cardId).GetAwaiter().GetResult());
        return new L12CardAnalyticsDetail(summary, breakdowns, quantities, turns, matchups, [],
            summary.Coverage, HandSources: sources, Outcomes: outcomes, VersionScope: versions);
    }

    private static L12HandSources? ReadHandSources(SqliteConnection connection, string cardId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT SUM((hand_flags & 1)<>0),SUM((hand_flags & 2)<>0),SUM((hand_flags & 64)<>0),
                   SUM((hand_flags & 4)<>0),SUM((hand_flags & 8)<>0),SUM((hand_flags & 16)<>0),
                   SUM((hand_flags & 32)<>0),SUM((hand_flags & 128)<>0)
            FROM temp.l12_analytics_inclusions WHERE card_id=$card AND hand_flags IS NOT NULL;
            """;
        command.Parameters.AddWithValue("$card", cardId);
        using var reader = command.ExecuteReader();
        return !reader.Read() || reader.IsDBNull(0) ? null : new L12HandSources(
            reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2), reader.GetInt64(3),
            reader.GetInt64(4), reader.GetInt64(5), reader.GetInt64(6), reader.GetInt64(7));
    }

    private static L12CardAnalyticsQuery NormalizeAnalyticsQuery(L12CardAnalyticsQuery query)
    {
        var initiative = string.IsNullOrWhiteSpace(query.Initiative)
            ? null : query.Initiative.Trim().ToLowerInvariant();
        if (initiative is not null and not ("first" or "second"))
            throw new ArgumentException("先后手筛选必须是 first 或 second", nameof(query));
        var disasterMode = string.IsNullOrWhiteSpace(query.DisasterMode) ? null : query.DisasterMode.Trim().ToLowerInvariant();
        var disasterOrigin = string.IsNullOrWhiteSpace(query.DisasterOrigin) ? null : query.DisasterOrigin.Trim().ToLowerInvariant();
        var disasterPool = string.IsNullOrWhiteSpace(query.DisasterPoolId) ? null : query.DisasterPoolId.Trim().ToUpperInvariant();
        if (disasterMode is not null and not ("all" or "season" or "random" or "none")
            || disasterOrigin is not null and not ("player" or "server-setup-timeout")
            || disasterPool is not null && (disasterPool.Length != 64 || !disasterPool.All(Uri.IsHexDigit)))
            throw new ArgumentException("天灾模式、卡池快照或选择来源筛选无效", nameof(query));
        var normalized = query with
        {
            Limit = Math.Clamp(query.Limit, 1, 200),
            Page = Math.Clamp(query.Page, 1, 100_000),
            Sort = (query.Sort ?? string.Empty).Trim().ToLowerInvariant() switch
            {
                "card" or "sample-size" or "inclusion-rate" or "win-rate" or "gih" or "iwd" or "coverage" => (query.Sort ?? string.Empty).Trim().ToLowerInvariant(),
                _ => "sample-size",
            },
            Direction = string.Equals(query.Direction, "asc", StringComparison.OrdinalIgnoreCase) ? "asc" : "desc",
            MinimumSampleSize = Math.Clamp(query.MinimumSampleSize, 1, 1000),
            ExcludedMatchIds = query.ExcludedMatchIds?.Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            ExcludedAccountIds = query.ExcludedAccountIds?.Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            Search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim(),
            CandidateCardIds = query.CandidateCardIds?.Where(cardId => !string.IsNullOrWhiteSpace(cardId))
                .Select(cardId => cardId.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            // 单卡仪表盘只描述排位环境。为了兼容旧调用方，即使传入其他模式也固定为 ranked。
            ModeId = "ranked",
            MasterId = string.IsNullOrWhiteSpace(query.MasterId) ? null : query.MasterId.Trim(),
            OpponentMasterId = string.IsNullOrWhiteSpace(query.OpponentMasterId)
                ? null : query.OpponentMasterId.Trim(),
            Initiative = initiative,
            ExcludeOutcomes = NormalizeOutcomeExclusions(query.ExcludeOutcomes),
            DisasterMode = disasterMode,
            DisasterPoolId = disasterPool,
            DisasterOrigin = disasterOrigin,
            RulesVersion = string.IsNullOrWhiteSpace(query.RulesVersion) ? null : query.RulesVersion.Trim(),
            SeasonId = string.IsNullOrWhiteSpace(query.SeasonId) ? null : query.SeasonId.Trim(),
            EffectVersion = string.IsNullOrWhiteSpace(query.EffectVersion) ? null : query.EffectVersion.Trim(),
        };
        if (normalized.FromUtc is { } from && normalized.ToUtc is { } to && from >= to)
            throw new ArgumentException("开始时间必须早于结束时间", nameof(query));
        return normalized;
    }

    private const string MaterializedAnalyticsCte = """
        WITH eligible AS (
            SELECT * FROM temp.l12_analytics_eligible
        ),
        inclusions AS (
            SELECT * FROM temp.l12_analytics_inclusions
        ),
        fact_stats AS (
            SELECT * FROM temp.l12_analytics_fact_stats
        )
        """;

    // Only legacy data uses indirect proof of gameplay. V3 requires its own versioned evidence.
    private const string HandStageSql = """
        ,CASE
           WHEN m.analytics_version>=3 THEN
             CASE WHEN m.analytics_version=3 AND json_valid(h.hand_summary_json) THEN
               CASE WHEN json_extract(h.hand_summary_json,'$.v')=1
                 THEN CASE json_extract(h.hand_summary_json,'$.stage')
                   WHEN 'complete' THEN 'complete' WHEN 'partial' THEN 'partial'
                   WHEN 'interrupted' THEN 'interrupted' END END END
           WHEN EXISTS(SELECT 1 FROM match_disaster_captures c
                       WHERE c.match_id=m.match_id AND c.source='native' AND c.capture_version=1
                         AND c.setup_status='interrupted') THEN 'interrupted'
           WHEN EXISTS(SELECT 1 FROM match_card_fact_summaries s
                       WHERE s.match_id=m.match_id AND (s.played=1 OR s.first_draw_turn>0))
             THEN 'started'
           WHEN EXISTS(SELECT 1 FROM match_card_facts a
                       WHERE a.match_id=m.match_id AND a.coverage='exact'
                         AND a.phase IN ('Disaster','Reset','Draw','Morale','Main','End','Defense'))
             THEN 'started'
           ELSE 'unknown'
         END AS hand_stage,
         CASE WHEN m.analytics_version=3 AND json_valid(h.hand_summary_json) THEN
           CASE WHEN json_extract(h.hand_summary_json,'$.v')=1
              AND json_extract(h.hand_summary_json,'$.stage') IN ('complete','partial')
              AND json_type(h.hand_summary_json,'$.seats['||p.player_index||']')='object'
             THEN json_extract(h.hand_summary_json,'$.seats['||p.player_index||']') END
         END AS hand_payload
        """;

    private static string AnalyticsEligibleSelect(L12CardAnalyticsQuery query, bool includeFacts,
        out Dictionary<string, object> parameters, out string visibleWhere)
    {
        parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var clauses = new List<string>
        {
            "m.mode_id='ranked' AND COALESCE(m.account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(m.account_1,'') NOT LIKE 'ranked-bot-%'",
        };
        if (query.ExcludedMatchIds is { Count: > 0 })
        {
            clauses.Add("NOT EXISTS(SELECT 1 FROM json_each($excludedMatches) excluded WHERE excluded.value=m.match_id)");
            parameters["$excludedMatches"] = System.Text.Json.JsonSerializer.Serialize(query.ExcludedMatchIds);
        }
        if (query.ExcludedAccountIds is { Count: > 0 })
        {
            clauses.Add("NOT EXISTS(SELECT 1 FROM match_participants excluded_participant "
                + "JOIN json_each($excludedAccounts) excluded ON excluded.value=excluded_participant.account_id "
                + "WHERE excluded_participant.match_id=m.match_id)");
            parameters["$excludedAccounts"] = System.Text.Json.JsonSerializer.Serialize(query.ExcludedAccountIds);
        }
        if (query.RulesVersion is not null)
        {
            clauses.Add("m.rules_version=$rulesVersion");
            parameters["$rulesVersion"] = query.RulesVersion;
        }
        if (query.EffectVersion is not null)
        {
            clauses.Add(BalanceEnvironments.Condition(query.EffectVersion, parameters));
        }
        if (query.SeasonId is not null)
        {
            clauses.Add("m.season_id=$seasonId");
            parameters["$seasonId"] = query.SeasonId;
        }
        if (query.FromUtc is { } from)
        {
            clauses.Add("m.started_utc >= $from");
            parameters["$from"] = from.ToUniversalTime().ToString("O");
        }
        if (query.ToUtc is { } to)
        {
            clauses.Add("m.started_utc < $to");
            parameters["$to"] = to.ToUniversalTime().ToString("O");
        }
        visibleWhere = string.Join(" AND ", clauses);
        var dimensions = new List<string>();
        if (query.MasterId is not null)
        {
            dimensions.Add("p.master_id=$master");
            parameters["$master"] = query.MasterId;
        }
        if (query.OpponentMasterId is not null)
        {
            dimensions.Add("opponent.master_id=$opponentMaster");
            parameters["$opponentMaster"] = query.OpponentMasterId;
        }
        if (query.Initiative is not null)
        {
            dimensions.Add(query.Initiative == "first"
                ? "m.first_player=p.player_index"
                : "m.first_player IS NOT NULL AND m.first_player<>p.player_index");
        }
        if (dimensions.Count != 0)
        {
            var seatWhere = string.Join(" AND ", dimensions);
            visibleWhere += $"""
                 AND EXISTS(SELECT 1 FROM match_participants p
                    JOIN match_participants opponent ON opponent.match_id=p.match_id
                        AND opponent.player_index<>p.player_index
                    WHERE p.match_id=m.match_id AND {seatWhere})
                """;
            clauses.Add(seatWhere);
        }
        clauses.AddRange([
            "m.analytics_version>=2",
            "m.effect_version IS NOT NULL",
            "trim(m.effect_version)<>''",
            "lower(trim(m.effect_version))<>'unknown'",
            "m.ended_utc IS NOT NULL",
            "m.error IS NULL",
            "m.winner IN (0,1)",
            "p.deck_snapshot_coverage='exact'",
            "EXISTS(SELECT 1 FROM match_deck_cards snapshot WHERE snapshot.match_id=p.match_id AND snapshot.player_index=p.player_index)",
        ]);
        return $"""
            SELECT m.match_id,m.mode_id,m.rules_version,m.effect_version,m.season_id,m.fact_schema_version,
                   m.winner,m.first_player,m.started_utc,p.player_index,p.account_id,p.master_id,
                   opponent.master_id AS opponent_master_id{(includeFacts ? HandStageSql : "")}
            FROM matches m
            JOIN match_participants p ON p.match_id=m.match_id
            JOIN match_participants opponent ON opponent.match_id=p.match_id
                AND opponent.player_index<>p.player_index
            {(includeFacts ? "LEFT JOIN match_card_fact_compactions h ON h.match_id=m.match_id AND m.analytics_version=3" : "")}
            WHERE {string.Join(" AND ", clauses)}
            """;
    }

    private static async Task<L12AnalyticsOutcomes?> PrepareAnalyticsScopeAsync(SqliteConnection connection,
        L12CardAnalyticsQuery query, string? targetCardId = null, bool includeFacts = true,
        SqliteTransaction? transaction = null, bool reportOutcomes = false, bool eligibleOnly = false, bool singleDetail = false,
        L12AnalyticsOutcomes? sharedOutcomes = null)
    {
        using var owned = transaction is null ? connection.BeginTransaction(deferred: true) : null;
        transaction ??= owned;
        var eligibleSelect = AnalyticsEligibleSelect(query, includeFacts && !singleDetail,
            out var parameters, out var visibleWhere);
        // The scope query can visit seats in time/index order. Cluster the
        // temporary rows by the exact key used by the subsequent fact joins.
        // This only controls physical insertion order, never result ranking.
        var seatOrder = includeFacts && !eligibleOnly ? "ORDER BY m.match_id,p.player_index" : string.Empty;
        var inclusionFilter = targetCardId is null ? string.Empty : "WHERE d.card_id=$targetCard";
        var factFilter = targetCardId is null ? string.Empty : " AND f.card_id=$targetCard";
        var summaryFilter = targetCardId is null ? string.Empty : " AND summary.card_id=$targetCard";

        var handFlags = includeFacts
            ? """
              ,CASE WHEN e.hand_payload IS NOT NULL AND d.section='main'
               THEN json_extract(e.hand_payload,'$."'||d.card_id||'"') END AS hand_flags
              """
            : string.Empty;
        var factStatsSql = includeFacts
            ? $"""
              CREATE TEMP TABLE l12_analytics_fact_stats AS
              SELECT f.match_id,f.player_index,f.card_id,
                     MAX(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN 1 ELSE 0 END) AS drawn,
                     MAX(CASE WHEN f.kind='play' AND f.coverage='exact' THEN 1 ELSE 0 END) AS played,
                     MAX(CASE WHEN f.kind='activate' AND f.coverage='exact' THEN 1 ELSE 0 END) AS activated_sample,
                     MAX(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='exact' THEN 1 ELSE 0 END) AS settled_sample,
                     MAX(CASE WHEN f.kind='resolve' AND f.coverage='exact' THEN 1 ELSE 0 END) AS resolved_sample,
                     MAX(CASE WHEN f.kind='negate' AND f.coverage='exact' THEN 1 ELSE 0 END) AS negated_sample,
                     MAX(CASE WHEN f.kind='fizzle' AND f.coverage='exact' THEN 1 ELSE 0 END) AS fizzled_sample,
                     MAX(CASE WHEN f.kind IN ('draw','play','activate','resolve','negate','fizzle') THEN 1 ELSE 0 END) AS observed_sample,
                     MIN(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN f.turn END) AS first_draw_turn,
                     MIN(CASE WHEN f.kind='play' AND f.coverage='exact' THEN f.turn END) AS first_play_turn,
                     SUM(CASE WHEN f.kind='activate' THEN 1 ELSE 0 END) AS activated,
                     SUM(CASE WHEN f.kind='resolve' THEN 1 ELSE 0 END) AS resolved,
                     SUM(CASE WHEN f.kind='negate' THEN 1 ELSE 0 END) AS negated,
                     SUM(CASE WHEN f.kind='fizzle' THEN 1 ELSE 0 END) AS fizzled,
                     SUM(CASE WHEN f.coverage='exact' THEN 1 ELSE 0 END) AS exact_facts,
                     SUM(CASE WHEN f.coverage='inferred' THEN 1 ELSE 0 END) AS inferred_facts,
                     SUM(CASE WHEN f.coverage='partial' THEN 1 ELSE 0 END) AS partial_facts,
                     SUM(CASE WHEN f.kind='draw' AND f.coverage='exact' THEN 1 ELSE 0 END) AS draw_exact,
                     SUM(CASE WHEN f.kind='draw' AND f.coverage='inferred' THEN 1 ELSE 0 END) AS draw_inferred,
                     SUM(CASE WHEN f.kind='draw' AND f.coverage='partial' THEN 1 ELSE 0 END) AS draw_partial,
                     SUM(CASE WHEN f.kind='play' AND f.coverage='exact' THEN 1 ELSE 0 END) AS play_exact,
                     SUM(CASE WHEN f.kind='play' AND f.coverage='inferred' THEN 1 ELSE 0 END) AS play_inferred,
                     SUM(CASE WHEN f.kind='play' AND f.coverage='partial' THEN 1 ELSE 0 END) AS play_partial,
                     SUM(CASE WHEN f.kind='activate' AND f.coverage='exact' THEN 1 ELSE 0 END) AS activation_exact,
                     SUM(CASE WHEN f.kind='activate' AND f.coverage='inferred' THEN 1 ELSE 0 END) AS activation_inferred,
                     SUM(CASE WHEN f.kind='activate' AND f.coverage='partial' THEN 1 ELSE 0 END) AS activation_partial,
                     SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='exact' THEN 1 ELSE 0 END) AS settlement_exact,
                     SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='inferred' THEN 1 ELSE 0 END) AS settlement_inferred,
                     SUM(CASE WHEN f.kind IN ('resolve','negate','fizzle') AND f.coverage='partial' THEN 1 ELSE 0 END) AS settlement_partial,
                     MAX(CASE WHEN f.kind='search-or-hand-add' AND f.coverage='exact'
                               AND f.destination_zone='hand' THEN 1 ELSE 0 END) AS hand_added
              FROM match_card_facts f
              -- Inclusions already contain only eligible seats, keyed by match, player and card.
              JOIN temp.l12_analytics_inclusions i
                ON i.match_id=f.match_id AND i.player_index=f.player_index AND i.card_id=f.card_id
              WHERE f.card_id IS NOT NULL AND f.kind<>'deck-included'{factFilter}
                AND NOT EXISTS(
                    SELECT 1 FROM match_card_fact_compactions compacted
                    WHERE compacted.match_id=f.match_id)
              GROUP BY f.match_id,f.player_index,f.card_id;
              INSERT INTO temp.l12_analytics_fact_stats
              -- A compacted draw is durable. For other acquisitions use only an indexed
              -- match/seat/card lookup while exact details still exist. No replay or backfill.
              SELECT summary.*,
                     CASE WHEN summary.drawn=0 AND summary.exact_facts>0 AND hand_stage='started'
                          THEN EXISTS(SELECT 1 FROM match_card_facts a
                                      WHERE a.match_id=summary.match_id AND a.player_index=summary.player_index
                                        AND a.card_id=summary.card_id AND a.kind='search-or-hand-add'
                                        AND a.coverage='exact' AND a.destination_zone='hand')
                          ELSE 0 END
              FROM match_card_fact_summaries summary
              JOIN temp.l12_analytics_eligible e
                ON e.match_id=summary.match_id AND e.player_index=summary.player_index
              JOIN temp.l12_analytics_inclusions i
                ON i.match_id=summary.match_id AND i.player_index=summary.player_index
               AND i.card_id=summary.card_id
              WHERE 1=1{summaryFilter};
              """
            : """
              CREATE TEMP TABLE l12_analytics_fact_stats AS
              SELECT * FROM match_card_fact_summaries WHERE 0;
              """;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            DROP TABLE IF EXISTS temp.l12_analytics_fact_stats;
            DROP TABLE IF EXISTS temp.l12_analytics_inclusions;
            DROP TABLE IF EXISTS temp.l12_analytics_eligible;

            CREATE TEMP TABLE l12_analytics_eligible AS
            {eligibleSelect} {seatOrder};
            CREATE UNIQUE INDEX temp.ix_l12_analytics_eligible_owner
                ON l12_analytics_eligible(match_id,player_index);
            -- Mode, time and master filters are already applied above. Subsequent
            -- seat lookups use the unique owner index, not a second mode/time sort.
            """;
        AddParameters(command, parameters);
        await command.ExecuteNonQueryAsync();
        // The single-card sample already has exactly one row per carrying seat.
        // Build it once in this transaction so outcome counts can use the same rows.
        // Exclusions must first prune eligibility, so retain the original order there.
        var reuseInclusions = targetCardId is not null && !eligibleOnly && string.IsNullOrEmpty(query.ExcludeOutcomes);
        // Detail queries need hand evidence only on seats carrying the card.
        // Apply the indexed card filter first and preserve every eligible seat
        // for population, outcome, and version counts.
        var inclusionSql = singleDetail ? $"""
            CREATE TEMP TABLE l12_analytics_inclusions AS
            WITH carriers AS (
                SELECT p.match_id,p.player_index,d.card_id,d.quantity,d.section{HandStageSql}
                FROM temp.l12_analytics_eligible p
                CROSS JOIN match_deck_cards d ON d.match_id=p.match_id AND d.player_index=p.player_index
                CROSS JOIN matches m ON m.match_id=p.match_id
                LEFT JOIN match_card_fact_compactions h ON h.match_id=m.match_id AND m.analytics_version=3
                WHERE d.card_id=$targetCard)
            SELECT match_id,player_index,card_id,SUM(quantity) AS quantity,hand_stage,
                   CASE WHEN section='main' THEN json_extract(hand_payload,'$."'||card_id||'"') END AS hand_flags
            FROM carriers GROUP BY match_id,player_index,card_id;
            """ : $"""
            CREATE TEMP TABLE l12_analytics_inclusions AS
            SELECT e.match_id,e.player_index,d.card_id,SUM(d.quantity) AS quantity{handFlags}
            -- Keep the filtered seats outermost even for a single target card.
            FROM temp.l12_analytics_eligible e
            CROSS JOIN match_deck_cards d ON d.match_id=e.match_id AND d.player_index=e.player_index
            {inclusionFilter}
            GROUP BY e.match_id,e.player_index,d.card_id;
            """;
        inclusionSql += """
            CREATE UNIQUE INDEX temp.ix_l12_analytics_inclusions_card
                ON l12_analytics_inclusions(card_id,match_id,player_index);
            """;
        if (reuseInclusions)
        {
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$targetCard", targetCardId!);
            command.CommandText = inclusionSql;
            await command.ExecuteNonQueryAsync();
            if (singleDetail)
            {
                // An empty inclusion set means no detail at all. A nonempty
                // sample below the threshold still needs full coverage and outcomes.
                command.Parameters.Clear();
                command.CommandText = "SELECT 1 FROM temp.l12_analytics_inclusions LIMIT 1;";
                if (await command.ExecuteScalarAsync() is null)
                {
                    owned?.Commit();
                    return null;
                }
            }
        }
        // Starting a ranked game can add a visible, unfinished match without
        // changing the settlement epoch. Check the same visibility predicate in
        // this read transaction before reusing another card's environment.
        if (sharedOutcomes is not null)
        {
            command.Parameters.Clear();
            AddParameters(command, parameters);
            command.CommandText = $"SELECT COUNT(*) FROM matches m WHERE {visibleWhere};";
            if (Convert.ToInt64(await command.ExecuteScalarAsync()) != sharedOutcomes.Visible)
                sharedOutcomes = null;
        }
        var outcomes = sharedOutcomes ?? (includeFacts || reportOutcomes || query.ExcludeOutcomes is not null
            ? ReadAndFilterOutcomes(connection, transaction!, query, visibleWhere, parameters, targetCardId, reuseInclusions)
            : null);
        if (eligibleOnly)
        {
            owned?.Commit();
            return outcomes;
        }
        command.Parameters.Clear();
        if (targetCardId is not null) command.Parameters.AddWithValue("$targetCard", targetCardId);
        command.CommandText = $"""
            {(reuseInclusions ? "" : inclusionSql)}

            {factStatsSql}
            CREATE UNIQUE INDEX temp.ix_l12_analytics_fact_stats_card
                ON l12_analytics_fact_stats(card_id,match_id,player_index);
            """;
        await command.ExecuteNonQueryAsync();
        owned?.Commit();
        return outcomes;
    }

    private static async Task<AnalyticsPopulation> ReadAnalyticsPopulationAsync(SqliteConnection connection,
        L12CardAnalyticsQuery query)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT COUNT(DISTINCT match_id),COUNT(*),
                   SUM(CASE WHEN winner=player_index THEN 1 ELSE 0 END)
            FROM eligible;
            """;
        AddParameters(command, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return new AnalyticsPopulation(0, 0, 0);
        return new AnalyticsPopulation(reader.GetInt64(0), reader.GetInt64(1),
            reader.IsDBNull(2) ? 0 : reader.GetInt64(2));
    }

    // A missing key never implies a negative. Never=256 can coexist with Generated=128.
    // hand_stage belongs to the carrier in detail reads, otherwise to the eligible seat.
    private const string InHandSql = """
        ((hand_stage='started' AND (f.drawn=1 OR f.hand_added=1))
          OR (hand_stage IN ('complete','partial') AND typeof(i.hand_flags)='integer'
              AND i.hand_flags BETWEEN 1 AND 255 AND (i.hand_flags & 63)<>0))
        """;
    private const string NeverInHandSql = "hand_stage='complete' AND i.hand_flags IN (256,384)";
    private const string HandTotalsSql = $"""
        SUM(CASE WHEN {InHandSql} THEN 1 ELSE 0 END) AS gih_samples,
        SUM(CASE WHEN {InHandSql} AND e.winner=e.player_index THEN 1 ELSE 0 END) AS gih_wins,
        SUM(CASE WHEN {NeverInHandSql} THEN 1 ELSE 0 END) AS gns_samples,
        SUM(CASE WHEN {NeverInHandSql} AND e.winner=e.player_index THEN 1 ELSE 0 END) AS gns_wins,
        SUM(CASE WHEN hand_stage='interrupted' THEN 1 ELSE 0 END) AS not_started
        """;

    // The window count rides on the same grouped pass, so total no longer needs its own GROUP BY.
    private static async Task<(List<CardAnalyticsRow> Rows, long Total)> ReadCardAnalyticsRowsAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, int take)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var filters = new List<string>();
        if (query.Search is not null || query.CandidateCardIds is not null)
            filters.Add(CardSearchPredicate("i", query, parameters));
        parameters["$minimum"] = query.MinimumSampleSize;
        parameters["$take"] = take;
        parameters["$offset"] = checked((query.Page - 1) * query.Limit);
        // Rank only reportable rates. Nulls follow valid zeroes in either direction, before paging.
        var sortExpression = query.Sort switch
        {
            "card" => "i.card_id",
            "inclusion-rate" or "sample-size" => "COUNT(*)",
            "win-rate" => "CASE WHEN COUNT(*)>=MAX(30,$minimum) THEN 1.0*SUM(CASE WHEN e.winner=e.player_index THEN 1 ELSE 0 END)/COUNT(*) END",
            "coverage" => "1.0*(gih_samples+gns_samples)/COUNT(*)",
            "gih" => "CASE WHEN gih_samples>=MAX(30,$minimum) THEN 1.0*gih_wins/gih_samples END",
            "iwd" => "CASE WHEN gih_samples>=MAX(30,$minimum) AND gns_samples>=MAX(30,$minimum) THEN 1.0*gih_wins/gih_samples - 1.0*gns_wins/gns_samples END",
            _ => "COUNT(*)",
        };
        var order = query.Direction == "asc" ? "ASC" : "DESC";
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT i.card_id,COUNT(*),COUNT(DISTINCT i.match_id),
                   SUM(CASE WHEN e.winner=e.player_index THEN 1 ELSE 0 END),
                   COUNT(DISTINCT CASE WHEN COALESCE(f.drawn,0)=1 THEN i.match_id END),
                   COUNT(DISTINCT CASE WHEN COALESCE(f.played,0)=1 THEN i.match_id END),
                   SUM(COALESCE(f.drawn,0)),SUM(COALESCE(f.played,0)),
                   SUM(COALESCE(f.activated_sample,0)),SUM(COALESCE(f.settled_sample,0)),
                   SUM(COALESCE(f.resolved_sample,0)),SUM(COALESCE(f.negated_sample,0)),
                   SUM(COALESCE(f.fizzled_sample,0)),SUM(COALESCE(f.activated,0)),
                   SUM(COALESCE(f.resolved,0)),SUM(COALESCE(f.negated,0)),
                   SUM(COALESCE(f.fizzled,0)),SUM(COALESCE(f.exact_facts,0)),
                   SUM(COALESCE(f.inferred_facts,0)),SUM(COALESCE(f.partial_facts,0)),
                   SUM(COALESCE(f.draw_exact,0)),SUM(COALESCE(f.draw_inferred,0)),SUM(COALESCE(f.draw_partial,0)),
                   SUM(COALESCE(f.play_exact,0)),SUM(COALESCE(f.play_inferred,0)),SUM(COALESCE(f.play_partial,0)),
                   SUM(COALESCE(f.activation_exact,0)),SUM(COALESCE(f.activation_inferred,0)),SUM(COALESCE(f.activation_partial,0)),
                   SUM(COALESCE(f.settlement_exact,0)),SUM(COALESCE(f.settlement_inferred,0)),SUM(COALESCE(f.settlement_partial,0)),
                   SUM(i.quantity),
                   {HandTotalsSql},
                   COUNT(*) OVER ()
            FROM inclusions i
            JOIN eligible e ON e.match_id=i.match_id AND e.player_index=i.player_index
            LEFT JOIN fact_stats f ON f.match_id=i.match_id AND f.player_index=i.player_index
                                  AND f.card_id=i.card_id
            {(filters.Count == 0 ? string.Empty : $"WHERE {string.Join(" AND ", filters)}")}
            GROUP BY i.card_id
            HAVING COUNT(*) >= $minimum
            ORDER BY ({sortExpression}) IS NULL, {sortExpression} {order},
                     {(query.Sort is "win-rate" or "gih" or "iwd" ? "COUNT(*) DESC," : "")} i.card_id
            LIMIT $take OFFSET $offset;
            """;
        AddParameters(command, parameters);
        var rows = new List<CardAnalyticsRow>();
        long total = 0;
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add(ReadCardAnalyticsRow(reader));
            // COUNT(*) OVER () counts every group that passed HAVING, i.e. the real total.
            total = reader.IsDBNull(reader.FieldCount - 1) ? 0 : reader.GetInt64(reader.FieldCount - 1);
        }
        return (rows, total);
    }

    private static async Task<long> CountCardAnalyticsRowsAsync(SqliteConnection connection,
        L12CardAnalyticsQuery query)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var search = string.Empty;
        if (query.Search is not null || query.CandidateCardIds is not null)
            search = $"WHERE {CardSearchPredicate("i", query, parameters)}";
        parameters["$minimum"] = query.MinimumSampleSize;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT COUNT(*) FROM (
                SELECT i.card_id FROM inclusions i {search}
                GROUP BY i.card_id HAVING COUNT(*) >= $minimum
            );
            """;
        AddParameters(command, parameters);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task<CardAnalyticsRow?> ReadSingleCardAnalyticsRowAsync(SqliteConnection connection,
        L12CardAnalyticsQuery query, string cardId)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        parameters["$card"] = cardId;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT i.card_id,COUNT(*),COUNT(DISTINCT i.match_id),
                   SUM(CASE WHEN e.winner=e.player_index THEN 1 ELSE 0 END),
                   COUNT(DISTINCT CASE WHEN COALESCE(f.drawn,0)=1 THEN i.match_id END),
                   COUNT(DISTINCT CASE WHEN COALESCE(f.played,0)=1 THEN i.match_id END),
                   SUM(COALESCE(f.drawn,0)),SUM(COALESCE(f.played,0)),
                   SUM(COALESCE(f.activated_sample,0)),SUM(COALESCE(f.settled_sample,0)),
                   SUM(COALESCE(f.resolved_sample,0)),SUM(COALESCE(f.negated_sample,0)),
                   SUM(COALESCE(f.fizzled_sample,0)),SUM(COALESCE(f.activated,0)),
                   SUM(COALESCE(f.resolved,0)),SUM(COALESCE(f.negated,0)),
                   SUM(COALESCE(f.fizzled,0)),SUM(COALESCE(f.exact_facts,0)),
                   SUM(COALESCE(f.inferred_facts,0)),SUM(COALESCE(f.partial_facts,0)),
                   SUM(COALESCE(f.draw_exact,0)),SUM(COALESCE(f.draw_inferred,0)),SUM(COALESCE(f.draw_partial,0)),
                   SUM(COALESCE(f.play_exact,0)),SUM(COALESCE(f.play_inferred,0)),SUM(COALESCE(f.play_partial,0)),
                   SUM(COALESCE(f.activation_exact,0)),SUM(COALESCE(f.activation_inferred,0)),SUM(COALESCE(f.activation_partial,0)),
                   SUM(COALESCE(f.settlement_exact,0)),SUM(COALESCE(f.settlement_inferred,0)),SUM(COALESCE(f.settlement_partial,0)),
                   SUM(i.quantity),
                   {HandTotalsSql},
                   -- Each joined row is one seat/card. Exact evidence wins over any number
                   -- of partial or inferred events from the same participant.
                   SUM(CASE WHEN f.activated_sample=0 AND (f.activation_partial>0 OR f.activation_inferred>0)
                            THEN 1 ELSE 0 END) AS activation_nonexact_only,
                   SUM(CASE WHEN f.settled_sample=0 AND (f.settlement_partial>0 OR f.settlement_inferred>0)
                            THEN 1 ELSE 0 END) AS settlement_nonexact_only
            FROM inclusions i
            JOIN eligible e ON e.match_id=i.match_id AND e.player_index=i.player_index
            LEFT JOIN fact_stats f ON f.match_id=i.match_id AND f.player_index=i.player_index
                                  AND f.card_id=i.card_id
            WHERE i.card_id=$card
            GROUP BY i.card_id;
            """;
        AddParameters(command, parameters);
        await using var reader = await command.ExecuteReaderAsync();
        return await reader.ReadAsync() ? ReadCardAnalyticsRow(reader, includeEffectGroups: true) : null;
    }

    private static CardAnalyticsRow ReadCardAnalyticsRow(SqliteDataReader reader, bool includeEffectGroups = false)
        => new(reader.GetString(0), reader.GetInt64(1), reader.GetInt64(2), ReadLong(reader, 3),
            ReadLong(reader, 4), ReadLong(reader, 5), ReadLong(reader, 6), ReadLong(reader, 7),
            ReadLong(reader, 8), ReadLong(reader, 9), ReadLong(reader, 10), ReadLong(reader, 11),
            ReadLong(reader, 12), ReadLong(reader, 13), ReadLong(reader, 14), ReadLong(reader, 15),
            ReadLong(reader, 16), ReadLong(reader, 17), ReadLong(reader, 18), ReadLong(reader, 19),
            ReadLong(reader, 32), ReadLong(reader, 33), ReadLong(reader, 34), ReadLong(reader, 35), ReadLong(reader, 36), ReadLong(reader, 37),
            new MetricCoverageCounts(ReadLong(reader, 20), ReadLong(reader, 21), ReadLong(reader, 22)),
            new MetricCoverageCounts(ReadLong(reader, 23), ReadLong(reader, 24), ReadLong(reader, 25)),
            new MetricCoverageCounts(ReadLong(reader, 26), ReadLong(reader, 27), ReadLong(reader, 28),
                includeEffectGroups ? reader.GetInt64(reader.GetOrdinal("activation_nonexact_only")) : null),
            new MetricCoverageCounts(ReadLong(reader, 29), ReadLong(reader, 30), ReadLong(reader, 31),
                includeEffectGroups ? reader.GetInt64(reader.GetOrdinal("settlement_nonexact_only")) : null));

    private static long ReadLong(SqliteDataReader reader, int ordinal)
        => reader.IsDBNull(ordinal) ? 0 : reader.GetInt64(ordinal);

    private static async Task<L12AnalyticsCoverage> ReadAnalyticsCoverageAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, long exactDeckSnapshots,
        bool factsLoaded)
    {
        if (!factsLoaded)
        {
            var inclusion = new L12AnalyticsMetricCoverage("inclusion", "participant",
                exactDeckSnapshots, exactDeckSnapshots, exactDeckSnapshots, 0, 0);
            return new L12AnalyticsCoverage(L12CardFactKinds.SchemaVersion, [], 0, 0, 0,
                exactDeckSnapshots, 0, false, [inclusion],
                AnalyticsLimitations.Concat([
                    "List results omit card-fact scans; usage coverage is unknown until detail is requested.",
                ]).ToArray());
        }
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT SUM(f.exact_facts),SUM(f.inferred_facts),SUM(f.partial_facts),
                   COUNT(DISTINCT CASE WHEN f.observed_sample=1
                         THEN printf('%s:%d',f.match_id,f.player_index) END)
            FROM fact_stats f;
            """;
        AddParameters(command, parameters);
        long exact = 0, inferred = 0, partial = 0, observed = 0;
        await using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            exact = ReadLong(reader, 0);
            inferred = ReadLong(reader, 1);
            partial = ReadLong(reader, 2);
            observed = ReadLong(reader, 3);
        }
        var metrics = new[]
        {
            new L12AnalyticsMetricCoverage("inclusion", "participant", exactDeckSnapshots,
                exactDeckSnapshots, exactDeckSnapshots, 0, 0),
            new L12AnalyticsMetricCoverage("all-card-facts", "fact", exactDeckSnapshots,
                observed, exact, inferred, partial),
        };
        return new L12AnalyticsCoverage(L12CardFactKinds.SchemaVersion, L12CardFactKinds.Supported,
            exact, inferred, partial, exactDeckSnapshots, 0, false, metrics, AnalyticsLimitations);
    }

    private static L12CardAnalyticsItem ToAnalyticsItem(CardAnalyticsRow row,
        AnalyticsPopulation population, AnalyticsSampleStructureCounts? structure,
        L12AnalyticsStratifiedComparison? comparison, int minimumSampleSize, bool factsLoaded)
    {
        var winRate = Rate(row.Wins, row.IncludedSamples);
        var winRateConfidence = WilsonInterval(row.Wins, row.IncludedSamples);
        var gihRate = RateOrNull(row.GihWins, row.GihSamples);
        var gnsRate = RateOrNull(row.GnsWins, row.GnsSamples);
        var gihConfidence = row.GihSamples > 0 ? WilsonInterval(row.GihWins, row.GihSamples) : null;
        var gnsConfidence = row.GnsSamples > 0 ? WilsonInterval(row.GnsWins, row.GnsSamples) : null;
        var threshold = Math.Max(30, minimumSampleSize);
        var comparable = row.GihSamples >= threshold && row.GnsSamples >= threshold;
        double? iwd = comparable && gihRate is not null && gnsRate is not null
            ? RoundRate(gihRate.Value - gnsRate.Value) : null;
        var iwdConfidence = comparable && gihConfidence is not null && gnsConfidence is not null
            ? new L12AnalyticsConfidenceInterval(RoundRate(gihConfidence.Low - gnsConfidence.High),
                RoundRate(gihConfidence.High - gnsConfidence.Low)) : null;
        var metrics = new List<L12AnalyticsMetricCoverage>
        {
            new L12AnalyticsMetricCoverage("inclusion", "participant", population.SampleSize,
                row.IncludedSamples, row.IncludedSamples, 0, 0),
        };
        var coverage = new L12AnalyticsCoverage(L12CardFactKinds.SchemaVersion, L12CardFactKinds.Supported,
            row.ExactFacts, row.InferredFacts, row.PartialFacts, row.IncludedSamples, 0, false,
            metrics, AnalyticsLimitations);
        return new L12CardAnalyticsItem(row.CardId, row.IncludedSamples, population.SampleSize,
            row.IncludedMatches, Rate(row.TotalQuantity, row.IncludedSamples),
            Rate(row.IncludedSamples, population.SampleSize), row.Wins, winRate, winRateConfidence,
            row.GihSamples + row.GnsSamples, row.GihSamples, row.GihWins, gihRate, gihConfidence,
            row.GnsSamples, row.GnsWins, gnsRate, gnsConfidence, iwd, iwdConfidence,
            comparison?.WinRate, null, comparison?.Delta, null,
            row.DrawnMatches, row.PlayedMatches, row.DrawnSamples, row.PlayedSamples,
            row.ActivatedSamples, row.SettledSamples, row.ResolvedSamples, row.NegatedSamples,
            row.FizzledSamples, row.ActivatedCount, row.ResolvedCount, row.NegatedCount,
            row.FizzledCount, coverage, ToSampleStructure(row, structure), comparison,
            factsLoaded ? ToUsage(row) : null, FactsLoaded: factsLoaded,
            UnknownHandSamples: row.IncludedSamples - row.GihSamples - row.GnsSamples - row.NotStartedSamples,
            NotStartedSamples: row.NotStartedSamples);
    }

    // Materialize the seat join once. Aggregate each narrow projection before UNION ALL
    // so only buckets, not six copies of the full population, reach the window sort.
    // Both arguments are fixed SQL fragments below, never request values.
    private static string BreakdownGroup(string dimension, string key, bool sparse)
    {
        // Sparse cards need distinct-match and win aggregates only for carriers.
        // Count the denominator over all eligible seats, including non-carriers.
        var populationKey = dimension == "initiative" ? InitiativeExpression("e") : key;
        if (sparse) return $"""
            SELECT '{dimension}' AS dimension, c.value, p.population, c.included, c.included_matches, c.wins
            FROM (SELECT {key} AS value, COUNT(*) AS included, COUNT(DISTINCT match_id) AS included_matches,
                         SUM(CASE WHEN winner=player_index THEN 1 ELSE 0 END) AS wins
                  FROM base GROUP BY {key} HAVING COUNT(*) >= $minimum) c
            JOIN (SELECT {populationKey} AS value, COUNT(*) AS population
                  FROM eligible e GROUP BY {populationKey}) p ON p.value=c.value
            """;
        return $"""
            SELECT '{dimension}' AS dimension,{key} AS value,COUNT(*) AS population,
                   COUNT(card_id) AS included,
                   COUNT(DISTINCT CASE WHEN card_id IS NOT NULL THEN match_id END) AS included_matches,
                   SUM(CASE WHEN card_id IS NOT NULL AND winner=player_index THEN 1 ELSE 0 END) AS wins
            FROM base GROUP BY {key} HAVING COUNT(card_id) >= $minimum
            """;
    }

    private static async Task<IReadOnlyList<L12CardAnalyticsBreakdown>> ReadBreakdownsAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, string cardId, bool sparse)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        parameters["$card"] = cardId;
        parameters["$minimum"] = query.MinimumSampleSize;
        parameters["$take"] = MaximumAnalyticsBreakdowns;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte},
            base AS MATERIALIZED (
                SELECT e.match_id AS match_id, e.player_index AS player_index, e.winner AS winner,
                       i.card_id AS card_id, e.master_id AS master_id,
                       e.opponent_master_id AS opponent_master_id, e.rules_version AS rules_version,
                       e.effect_version AS effect_version, e.season_id AS season_id,
                       {InitiativeExpression("e")} AS initiative
                FROM eligible e
                {(sparse ? "JOIN" : "LEFT JOIN")} inclusions i
                  ON i.match_id=e.match_id AND i.player_index=e.player_index AND i.card_id=$card
            ),
            grouped AS (
                {BreakdownGroup("master", "COALESCE(master_id,'unknown')", sparse)}
                UNION ALL {BreakdownGroup("opponent-master", "COALESCE(opponent_master_id,'unknown')", sparse)}
                UNION ALL {BreakdownGroup("initiative", "initiative", sparse)}
                UNION ALL {BreakdownGroup("rules-version", "COALESCE(rules_version,'legacy')", sparse)}
                UNION ALL {BreakdownGroup("effect-version", "effect_version", sparse)}
                UNION ALL {BreakdownGroup("season", "COALESCE(season_id,'unassigned')", sparse)}
            )
            SELECT dimension, value, population, included, included_matches, wins
            FROM (
                SELECT dimension, value, population, included, included_matches, wins,
                       ROW_NUMBER() OVER (PARTITION BY dimension ORDER BY value) AS bucket_rank,
                       CASE dimension WHEN 'master' THEN 1 WHEN 'opponent-master' THEN 2
                                      WHEN 'initiative' THEN 3 WHEN 'rules-version' THEN 4
                                      WHEN 'effect-version' THEN 5 ELSE 6 END AS dimension_rank
                FROM grouped
            )
            WHERE bucket_rank <= $take
            ORDER BY dimension_rank, value;
            """;
        AddParameters(command, parameters);
        var result = new List<L12CardAnalyticsBreakdown>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var populationSamples = ReadLong(reader, 2);
            var included = ReadLong(reader, 3);
            var includedMatches = ReadLong(reader, 4);
            var wins = ReadLong(reader, 5);
            var winRate = Rate(wins, included);
            var winRateConfidence = WilsonInterval(wins, included);
            result.Add(new L12CardAnalyticsBreakdown(reader.GetString(0), reader.GetString(1), included,
                populationSamples, includedMatches, wins, winRate, winRateConfidence, null,
                null, null, null));
        }
        return result;
    }

    private static async Task<IReadOnlyList<L12CardAnalyticsQuantityBucket>> ReadQuantityDistributionAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, string cardId)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        parameters["$card"] = cardId;
        parameters["$take"] = MaximumAnalyticsQuantityBuckets;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT CAST(i.quantity AS INTEGER),COUNT(*),
                   SUM(CASE WHEN e.winner=e.player_index THEN 1 ELSE 0 END)
            FROM inclusions i
            JOIN eligible e ON e.match_id=i.match_id AND e.player_index=i.player_index
            WHERE i.card_id=$card
            GROUP BY i.quantity
            ORDER BY i.quantity
            LIMIT $take;
            """;
        AddParameters(command, parameters);
        var result = new List<L12CardAnalyticsQuantityBucket>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var samples = reader.GetInt64(1);
            var wins = ReadLong(reader, 2);
            result.Add(new L12CardAnalyticsQuantityBucket(reader.GetInt32(0), samples, wins,
                Rate(wins, samples)));
        }
        return result;
    }

    private static async Task<IReadOnlyList<L12CardAnalyticsTurnBucket>> ReadTurnDistributionAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, string cardId)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        parameters["$card"] = cardId;
        parameters["$take"] = MaximumAnalyticsTimingBuckets;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte},
            first_occurrence AS (
                SELECT e.match_id,e.player_index,f.first_draw_turn,f.first_play_turn
                FROM eligible e
                JOIN inclusions i ON i.match_id=e.match_id AND i.player_index=e.player_index
                                  AND i.card_id=$card
                LEFT JOIN fact_stats f ON f.match_id=e.match_id AND f.player_index=e.player_index
                                      AND f.card_id=$card
            ),
            timing AS (
                SELECT first_draw_turn AS turn,1 AS drawn,0 AS played
                FROM first_occurrence WHERE first_draw_turn IS NOT NULL
                UNION ALL
                SELECT first_play_turn AS turn,0 AS drawn,1 AS played
                FROM first_occurrence WHERE first_play_turn IS NOT NULL
            )
            SELECT turn,SUM(drawn),SUM(played)
            FROM timing
            GROUP BY turn
            ORDER BY turn
            LIMIT $take;
            """;
        AddParameters(command, parameters);
        var result = new List<L12CardAnalyticsTurnBucket>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
            result.Add(new L12CardAnalyticsTurnBucket(reader.GetInt32(0), ReadLong(reader, 1),
                ReadLong(reader, 2)));
        return result;
    }

    private static async Task<IReadOnlyList<L12CardAnalyticsMatchup>> ReadMatchupsAsync(
        SqliteConnection connection, L12CardAnalyticsQuery query, string cardId)
    {
        var cte = MaterializedAnalyticsCte;
        var parameters = new Dictionary<string, object>(StringComparer.Ordinal);
        parameters["$card"] = cardId;
        parameters["$minimum"] = query.MinimumSampleSize;
        parameters["$take"] = MaximumAnalyticsMatchups;
        var command = connection.CreateCommand();
        command.CommandText = $"""
            {cte}
            SELECT COALESCE(e.master_id,'unknown'),COALESCE(e.opponent_master_id,'unknown'),
                   COUNT(*),SUM(CASE WHEN e.winner=e.player_index THEN 1 ELSE 0 END),
                   SUM(CASE WHEN i.card_id IS NOT NULL THEN 1 ELSE 0 END),
                   SUM(CASE WHEN i.card_id IS NOT NULL AND e.winner=e.player_index THEN 1 ELSE 0 END)
            FROM eligible e
            LEFT JOIN inclusions i ON i.match_id=e.match_id AND i.player_index=e.player_index
                                   AND i.card_id=$card
            GROUP BY e.master_id,e.opponent_master_id
            HAVING SUM(CASE WHEN i.card_id IS NOT NULL THEN 1 ELSE 0 END) >= $minimum
            ORDER BY e.master_id,e.opponent_master_id
            LIMIT $take;
            """;
        AddParameters(command, parameters);
        var result = new List<L12CardAnalyticsMatchup>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var eligible = reader.GetInt64(2);
            var included = ReadLong(reader, 4);
            var wins = ReadLong(reader, 5);
            var winRate = Rate(wins, included);
            var winRateConfidence = WilsonInterval(wins, included);
            result.Add(new L12CardAnalyticsMatchup(reader.GetString(0), reader.GetString(1),
                included, eligible, wins, winRate, winRateConfidence, null, null, null, null));
        }
        return result;
    }

    private static L12AdminMatchSummary SanitizeAnalyticsRecentMatch(L12AdminMatchSummary match)
        => match with
        {
            Players = match.Players.Select(player => player with
            {
                AccountId = null,
                DisplayName = $"参赛方{player.PlayerIndex + 1}",
                DeckName = null,
            }).ToArray(),
            Error = null,
        };

    private static string InitiativeExpression(string alias)
        => $"CASE WHEN {alias}.first_player IS NULL THEN 'unknown' "
           + $"WHEN {alias}.first_player={alias}.player_index THEN 'first' ELSE 'second' END";

    private static double Rate(long numerator, long denominator)
        => denominator <= 0 ? 0 : Math.Round((double)numerator / denominator, 6,
            MidpointRounding.AwayFromZero);

    private static double? RateOrNull(long numerator, long denominator)
        => denominator <= 0 ? null : Rate(numerator, denominator);

    private static L12AnalyticsConfidenceInterval WilsonInterval(long successes, long samples)
    {
        if (samples <= 0) return new L12AnalyticsConfidenceInterval(0, 1);
        const double z = 1.959963984540054;
        var proportion = Math.Clamp((double)successes / samples, 0, 1);
        var zSquared = z * z;
        var denominator = 1 + zSquared / samples;
        var center = (proportion + zSquared / (2d * samples)) / denominator;
        var margin = z * Math.Sqrt(proportion * (1 - proportion) / samples
                                   + zSquared / (4d * samples * samples)) / denominator;
        return new L12AnalyticsConfidenceInterval(RoundRate(Math.Max(0, center - margin)),
            RoundRate(Math.Min(1, center + margin)));
    }

    private static double RoundRate(double value)
        => Math.Round(value, 6, MidpointRounding.AwayFromZero);

    private static string CardSearchPredicate(string alias, L12CardAnalyticsQuery query,
        Dictionary<string, object> parameters)
    {
        var predicates = new List<string>();
        if (query.Search is not null)
        {
            parameters["$search"] = $"%{EscapeLike(query.Search)}%";
            predicates.Add($"{alias}.card_id LIKE $search ESCAPE '\\'");
        }
        var candidateIds = query.CandidateCardIds ?? [];
        if (candidateIds.Count > 0)
        {
            var names = new List<string>();
            for (var index = 0; index < candidateIds.Count; index++)
            {
                var name = $"$searchCard{index}";
                names.Add(name);
                parameters[name] = candidateIds[index];
            }
            predicates.Add($"{alias}.card_id IN ({string.Join(',', names)})");
        }
        return predicates.Count == 0 ? "0=1" : $"({string.Join(" OR ", predicates)})";
    }
}
