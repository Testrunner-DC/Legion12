using System.Threading.Channels;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    private static async Task InitializeGlobalAnalyticsSchemaAsync(SqliteConnection connection)
    {
        var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS analytics_daily_accounts(
                activity_day TEXT NOT NULL,
                account_id TEXT NOT NULL,
                first_seen_utc TEXT NOT NULL,
                last_seen_utc TEXT NOT NULL,
                PRIMARY KEY(activity_day,account_id));
            CREATE TABLE IF NOT EXISTS analytics_page_views(
                activity_day TEXT NOT NULL,
                path TEXT NOT NULL,
                views INTEGER NOT NULL,
                last_seen_utc TEXT NOT NULL,
                PRIMARY KEY(activity_day,path));
            CREATE TABLE IF NOT EXISTS analytics_online_samples(
                sample_minute TEXT PRIMARY KEY,
                activity_day TEXT NOT NULL,
                online_count INTEGER NOT NULL,
                observed_utc TEXT NOT NULL);
            CREATE INDEX IF NOT EXISTS ix_analytics_daily_accounts_account
                ON analytics_daily_accounts(account_id,activity_day);
            CREATE TABLE IF NOT EXISTS analytics_page_visitors(
                activity_day TEXT NOT NULL,
                path TEXT NOT NULL,
                account_id TEXT NOT NULL,
                first_seen_utc TEXT NOT NULL,
                PRIMARY KEY(activity_day,path,account_id));
            CREATE INDEX IF NOT EXISTS ix_analytics_page_views_day
                ON analytics_page_views(activity_day,path);
            CREATE INDEX IF NOT EXISTS ix_analytics_page_visitors_day
                ON analytics_page_visitors(activity_day,path);
            CREATE INDEX IF NOT EXISTS ix_analytics_online_samples_day
                ON analytics_online_samples(activity_day,sample_minute);
            """;
        await command.ExecuteNonQueryAsync();
    }

    // One reader can queue at the shared SQLite gate. Limit both the channel
    // and each individual turn so an analytics burst cannot fill the gate.
    private const int SiteBatchLimit = 8;
    private readonly Channel<SiteVisit> _siteVisits = Channel.CreateBounded<SiteVisit>(
        new BoundedChannelOptions(128) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait });
    private readonly object _siteLifecycle = new();
    private Task? _siteDrain;
    private bool _siteStopped;

    private sealed class SiteVisit(DateTimeOffset at, string? path, string? account, int online)
    {
        internal readonly DateTimeOffset At = at;
        internal readonly string? Path = path;
        internal readonly string? Account = account;
        internal readonly int Online = online;
        internal readonly MatchWriteTiming Timing = MatchWriteTiming.Begin();
        internal readonly TaskCompletionSource Done = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _claimed;

        // Once claimed, an individual disconnect cannot undo a neighbour's write.
        internal bool Claim() => Interlocked.Exchange(ref _claimed, 1) == 0;
        internal void Cancel(CancellationToken token)
        {
            if (Claim()) Done.TrySetCanceled(token);
        }
    }

    public async Task RecordSiteActivityAsync(string? accountId, string? path, int onlineCount,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var visit = new SiteVisit(_utcNow().ToUniversalTime(), NormalizeTelemetryPath(path), accountId, onlineCount);
        lock (_siteLifecycle)
        {
            ObjectDisposedException.ThrowIf(_siteStopped, this);
            if (_siteDrain is null)
            {
                // The reader first waits on the empty channel. Do not retain
                // the first HTTP request's execution context for its lifetime.
                using var flow = ExecutionContext.SuppressFlow();
                _siteDrain = DrainSiteActivityAsync();
            }
        }
        using var registration = cancellationToken.UnsafeRegister(
            static (state, token) => ((SiteVisit)state!).Cancel(token), visit);
        await _siteVisits.Writer.WriteAsync(visit, cancellationToken).ConfigureAwait(false);
        await visit.Done.Task.ConfigureAwait(false);
    }

    private ValueTask StopSiteActivityAsync()
    {
        lock (_siteLifecycle)
        {
            _siteStopped = true;
            _siteVisits.Writer.TryComplete();
            return new ValueTask(_siteDrain ?? Task.CompletedTask);
        }
    }

    private async Task DrainSiteActivityAsync()
    {
        var batch = new List<SiteVisit>(SiteBatchLimit);
        var reader = _siteVisits.Reader;
        while (await reader.WaitToReadAsync().ConfigureAwait(false))
        {
            // Collect only what is already pending after admission. No timer
            // or intentional delay on an idle database.
            await _appendWriteGate.WaitAsync().ConfigureAwait(false);
            Exception? failure = null;
            MatchWriteTiming timing = default;
            try
            {
                for (int i = 0; i < SiteBatchLimit && reader.TryRead(out var item); i++)
                    if (item.Claim()) batch.Add(item);
                if (batch.Count == 0) continue;

                // One timing per transaction, starting at its oldest live request.
                timing = batch[0].Timing;
                timing.Acquired();
                await using var connection = await OpenWriteConnectionAsync();
                timing.RequestingTransaction();
                await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync();
                timing.TransactionStarted();
                foreach (var visit in batch)
                    await WriteSiteActivityAsync(connection, transaction, visit.At, visit.At.ToString("yyyy-MM-dd"),
                        visit.At.ToString("yyyy-MM-ddTHH:mm"), visit.Path, visit.Account, visit.Online, CancellationToken.None);
                StorageFailureInjector?.Invoke("before-site-commit");
                timing.Committing();
                await transaction.CommitAsync();
                timing.Committed();
            }
            catch (Exception error) { failure = error; }
            finally { _appendWriteGate.Release(); }

            timing.Released(MatchWriteKind.SiteActivity);
            foreach (var visit in batch)
            {
                if (failure is null) visit.Done.TrySetResult();
                else visit.Done.TrySetException(failure);
            }
            batch.Clear();
        }
    }

    private static async Task WriteSiteActivityAsync(SqliteConnection connection, SqliteTransaction transaction,
        DateTimeOffset now, string day, string minute, string? normalizedPath, string? accountId, int onlineCount,
        CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO analytics_online_samples(sample_minute,activity_day,online_count,observed_utc)
            VALUES($minute,$day,$online,$now)
            ON CONFLICT(sample_minute) DO UPDATE SET
                observed_utc=CASE WHEN excluded.online_count > analytics_online_samples.online_count
                    THEN excluded.observed_utc ELSE analytics_online_samples.observed_utc END,
                online_count=MAX(online_count,excluded.online_count);
            """;
        command.Parameters.AddWithValue("$minute", minute);
        command.Parameters.AddWithValue("$day", day);
        command.Parameters.AddWithValue("$online", Math.Max(0, onlineCount));
        command.Parameters.AddWithValue("$now", now.ToString("O"));
        await command.ExecuteNonQueryAsync(cancellationToken);
        if (!string.IsNullOrWhiteSpace(accountId))
        {
            command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO analytics_daily_accounts(activity_day,account_id,first_seen_utc,last_seen_utc)
                VALUES($day,$account,$now,$now)
                ON CONFLICT(activity_day,account_id) DO UPDATE SET last_seen_utc=excluded.last_seen_utc;
                """;
            command.Parameters.AddWithValue("$day", day);
            command.Parameters.AddWithValue("$account", accountId.Trim());
            command.Parameters.AddWithValue("$now", now.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
        if (normalizedPath is not null)
        {
            command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO analytics_page_views(activity_day,path,views,last_seen_utc)
                VALUES($day,$path,1,$now)
                ON CONFLICT(activity_day,path) DO UPDATE SET
                    views=views+1,last_seen_utc=excluded.last_seen_utc;
                """;
            command.Parameters.AddWithValue("$day", day);
            command.Parameters.AddWithValue("$path", normalizedPath);
            command.Parameters.AddWithValue("$now", now.ToString("O"));
            await command.ExecuteNonQueryAsync(cancellationToken);
            // 独立访客：同一账号同一天同一页面只记一次，用于把浏览量(PV)与访客数(UV)分开。
            // 历史数据没有账号维度，无法回填；从本版本起开始累积。
            if (!string.IsNullOrWhiteSpace(accountId))
            {
                command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = """
                    INSERT INTO analytics_page_visitors(activity_day,path,account_id,first_seen_utc)
                    VALUES($day,$path,$account,$now)
                    ON CONFLICT(activity_day,path,account_id) DO NOTHING;
                    """;
                command.Parameters.AddWithValue("$day", day);
                command.Parameters.AddWithValue("$path", normalizedPath);
                command.Parameters.AddWithValue("$account", accountId.Trim());
                command.Parameters.AddWithValue("$now", now.ToString("O"));
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }
    }

    public async Task<L12GlobalAnalyticsReport> ReadGlobalAnalyticsAsync(DateOnly from, DateOnly to,
        IReadOnlyList<L12AccountView> accounts, CancellationToken cancellationToken = default)
    {
        if (from > to) throw new ArgumentException("开始日期必须早于结束日期");
        if (to.DayNumber - from.DayNumber > 365) throw new ArgumentException("单次最多查询366天");
        var historyFrom = from.AddDays(-29);
        // Extend only the activity lookup. PV, online samples, matches and displayed days
        // keep the original bounds, even for a single historical cohort.
        var closedThrough = DateOnly.FromDateTime(_utcNow().UtcDateTime).AddDays(-1);
        var activityTo = to.AddDays(Math.Clamp(closedThrough.DayNumber - to.DayNumber, 0, 7));
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        var activities = new Dictionary<DateOnly, HashSet<string>>();
        var command = connection.CreateCommand();
        command.CommandText = """
            SELECT activity_day,account_id FROM analytics_daily_accounts
            WHERE activity_day >= $from AND activity_day <= $to;
            """;
        command.Parameters.AddWithValue("$from", historyFrom.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$to", activityTo.ToString("yyyy-MM-dd"));
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var day = DateOnly.Parse(reader.GetString(0));
                if (!activities.TryGetValue(day, out var set)) activities[day] = set = new(StringComparer.OrdinalIgnoreCase);
                set.Add(reader.GetString(1));
            }

        // The rolling totals and both participation cohorts must use exactly the same matches.
        var matchCounts = new Dictionary<DateOnly, long>();
        var participation = new Dictionary<DateOnly, ParticipationDay>();
        command = connection.CreateCommand();
        command.CommandText = """
            -- Bound the read by the UTC window first. A mode-first index scans all historical games.
            SELECT substr(ended_utc,1,10),mode_id='tournament',account_0,account_1
            FROM matches INDEXED BY ix_matches_admin_status
            WHERE mode_id IN ('ranked','tournament') AND error IS NULL AND COALESCE(account_0,'') NOT LIKE 'ranked-bot-%' AND COALESCE(account_1,'') NOT LIKE 'ranked-bot-%'
              AND ended_utc >= $from AND ended_utc < $until;
            """;
        command.Parameters.AddWithValue("$from", historyFrom.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$until", to.AddDays(1).ToString("yyyy-MM-dd"));
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                if (!DateOnly.TryParse(reader.GetString(0), out var day)) continue;
                matchCounts[day] = matchCounts.GetValueOrDefault(day) + 1;
                if (day < from) continue; // Only counts are needed for the preceding 29 days.
                if (!participation.TryGetValue(day, out var counts))
                    participation[day] = counts = new ParticipationDay(activities.GetValueOrDefault(day));
                counts.Add(reader.GetBoolean(1), reader.IsDBNull(2) ? null : reader.GetString(2).Trim(),
                    reader.IsDBNull(3) ? null : reader.GetString(3).Trim());
            }

        var (pvCounts, uvCounts, pages) = await ReadGlobalVisitsAsync(connection, from, to, cancellationToken);
        var online = new Dictionary<DateOnly, List<(int Count, string At)>>();
        command = connection.CreateCommand();
        command.CommandText = """
            SELECT activity_day,online_count,observed_utc FROM analytics_online_samples
            WHERE activity_day >= $from AND activity_day <= $to ORDER BY observed_utc;
            """;
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var day = DateOnly.Parse(reader.GetString(0));
                if (!online.TryGetValue(day, out var list)) online[day] = list = [];
                list.Add((reader.GetInt32(1), reader.GetString(2)));
            }

        var createdByDay = accounts.GroupBy(account => DateOnly.FromDateTime(account.CreatedAt.UtcDateTime))
            .ToDictionary(group => group.Key, group => group.Select(account => account.Id)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));
        var days = new List<L12GlobalAnalyticsDay>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            var daily = activities.GetValueOrDefault(day) ?? [];
            var weekly = UnionAccounts(activities, day.AddDays(-6), day);
            var monthly = UnionAccounts(activities, day.AddDays(-29), day);
            var newUsers = daily.Count(account => createdByDay.GetValueOrDefault(day)?.Contains(account) == true);
            var samples = online.GetValueOrDefault(day) ?? [];
            var peak = samples.OrderByDescending(sample => sample.Count).ThenBy(sample => sample.At).FirstOrDefault();
            var participationDay = participation.GetValueOrDefault(day)?.Snapshot() ?? ParticipationDay.Empty;
            days.Add(new L12GlobalAnalyticsDay(day.ToString("yyyy-MM-dd"), daily.Count, weekly.Count, monthly.Count,
                participationDay.Total.Matches, SumDaily(matchCounts, day.AddDays(-6), day),
                SumDaily(matchCounts, day.AddDays(-29), day),
                samples.Count == 0 ? 0 : Math.Round(samples.Average(sample => sample.Count), 2),
                peak.Count, peak.At, newUsers, Math.Max(0, daily.Count - newUsers), pvCounts.GetValueOrDefault(day),
                samples.Count, createdByDay.GetValueOrDefault(day)?.Count ?? 0, participationDay.Total.Accounts,
                uvCounts.TryGetValue(day, out var knownVisitors) ? knownVisitors : null, participationDay));
        }
        // D+1 and D+7 are exact UTC calendar days. Never coerce an unobserved day
        // to an empty set. Only an observed set with no intersection yields zero.
        var retention = new List<L12GlobalRetentionDay>();
        var registration = new List<L12GlobalRetentionDay>();
        for (var day = from; day <= to; day = day.AddDays(1))
        {
            AddRow(retention, day, activities.GetValueOrDefault(day));
            AddRow(registration, day, createdByDay.GetValueOrDefault(day));
        }
        return new(from.ToString("yyyy-MM-dd"), to.ToString("yyyy-MM-dd"), days, pages, "UTC", retention,
            "浏览次数包含匿名访问。账号数按主页面在所选时段内去重，仅统计有账号记录的访问。", "primary-account-v1",
            registration, closedThrough.ToString("yyyy-MM-dd"));

        void AddRow(List<L12GlobalRetentionDay> rows, DateOnly day, HashSet<string>? cohort)
        {
            if (cohort is not { Count: > 0 }) return;
            int? Retained(int offset)
            {
                if (day.DayNumber + offset > closedThrough.DayNumber) return null;
                return activities.TryGetValue(day.AddDays(offset), out var observed) ? cohort.Count(observed.Contains) : null;
            }
            double? Rate(int? n) => n is int count ? Math.Round(count * 100d / cohort.Count, 1) : null;
            var next = Retained(1);
            var week = Retained(7);
            rows.Add(new(day.ToString("yyyy-MM-dd"), cohort.Count, next, Rate(next), week, Rate(week)));
        }
    }

    // Paths have already had query and fragment stripped at ingestion. Use the same
    // mapping for both metrics before aggregating, including historical path aliases.
    private const string PrimaryPageSql = """
        CASE lower(substr(route,1,instr(route||'/','/')-1))
            WHEN '' THEN 'home' WHEN 'news' THEN 'news' WHEN 'cards' THEN 'cards'
            WHEN 'decks' THEN 'decks' WHEN 'rules' THEN 'rules' WHEN 'admin' THEN 'admin'
            WHEN 'battle' THEN 'battle' WHEN 'game' THEN 'battle' WHEN 'rooms' THEN 'battle'
            WHEN 'tournament' THEN 'tournaments' WHEN 'tournaments' THEN 'tournaments'
            WHEN 'replays' THEN 'replays' WHEN 'replay' THEN 'replays'
            WHEN 'me' THEN 'account' WHEN 'profile' THEN 'account' WHEN 'accounts' THEN 'account'
            ELSE 'other' END
        """;

    private static async Task<(Dictionary<DateOnly, long> Views, Dictionary<DateOnly, long> Visitors,
        IReadOnlyList<L12GlobalPageView> Pages)> ReadGlobalVisitsAsync(SqliteConnection connection,
        DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        // Use one read snapshot so visits arriving during a refresh cannot change the denominator.
        using var tx = connection.BeginTransaction(deferred: true);
        using var command = connection.CreateCommand();
        command.Transaction = tx;
        command.Parameters.AddWithValue("$from", from.ToString("yyyy-MM-dd"));
        command.Parameters.AddWithValue("$to", to.ToString("yyyy-MM-dd"));
        var views = new Dictionary<DateOnly, long>();
        var visitors = new Dictionary<DateOnly, long>();
        var totals = new Dictionary<string, long>(StringComparer.Ordinal);
        var byPage = new Dictionary<string, long>(StringComparer.Ordinal);
        command.CommandText = $"""
            WITH paths AS (
                SELECT activity_day,views,ltrim(trim(path),'/') AS route FROM analytics_page_views
                WHERE activity_day BETWEEN $from AND $to)
            SELECT activity_day,{PrimaryPageSql} AS page,SUM(views)
            FROM paths GROUP BY activity_day,page;
            """;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
            {
                var day = DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
                var key = reader.GetString(1);
                var count = reader.GetInt64(2);
                views[day] = views.GetValueOrDefault(day) + count;
                totals[key] = totals.GetValueOrDefault(key) + count;
            }

        command.CommandText = """
            SELECT activity_day,COUNT(DISTINCT account_id) FROM analytics_page_visitors
            WHERE activity_day BETWEEN $from AND $to GROUP BY activity_day;
            """;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                visitors[DateOnly.ParseExact(reader.GetString(0), "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)]
                    = reader.GetInt64(1);

        command.CommandText = $"""
            WITH paths AS (
                SELECT account_id,ltrim(trim(path),'/') AS route FROM analytics_page_visitors
                WHERE activity_day BETWEEN $from AND $to)
            SELECT {PrimaryPageSql} AS page,COUNT(DISTINCT account_id)
            FROM paths GROUP BY page;
            """;
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            while (await reader.ReadAsync(cancellationToken))
                byPage[reader.GetString(0)] = reader.GetInt64(1);
        tx.Commit();
        // No historical coverage watermark exists. Absence can mean anonymous-only or missing data.
        var pages = totals.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new L12GlobalPageView(pair.Key, PrimaryPageName(pair.Key), pair.Value,
                byPage.TryGetValue(pair.Key, out var known) ? known : null)).ToArray();
        return (views, visitors, pages);
    }

    private static string PrimaryPageName(string key) => key switch
    {
        "home" => "主页",
        "news" => "资讯",
        "cards" => "图鉴",
        "decks" => "牌库",
        "battle" => "对战",
        "tournaments" => "赛事",
        "replays" => "对局记录",
        "account" => "我的账号",
        "rules" => "规则",
        "admin" => "后台管理",
        _ => "其他",
    };

    private static string? NormalizeTelemetryPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var value = path.Trim().Split('?', '#')[0];
        if (!value.StartsWith('/')) return null;
        return value.Length > 120 ? value[..120] : value;
    }

    private static HashSet<string> UnionAccounts(Dictionary<DateOnly, HashSet<string>> source, DateOnly from, DateOnly to)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var day = from; day <= to; day = day.AddDays(1)) result.UnionWith(source.GetValueOrDefault(day) ?? []);
        return result;
    }

    private static long SumDaily(Dictionary<DateOnly, long> source, DateOnly from, DateOnly to)
    {
        long result = 0;
        for (var day = from; day <= to; day = day.AddDays(1)) result += source.GetValueOrDefault(day);
        return result;
    }

    private sealed class ParticipationDay(HashSet<string>? active)
    {
        private const byte Ranked = 1, Tournament = 2;
        // One entry per account, regardless of how many games or modes it played.
        private readonly Dictionary<string, byte> _modes = new(StringComparer.OrdinalIgnoreCase);
        private readonly Counts _total = new(), _ranked = new(), _tournament = new();
        public static readonly L12DailyParticipation Empty = new ParticipationDay(null).Snapshot();

        public void Add(bool tournament, string? first, string? second)
        {
            var mode = tournament ? Tournament : Ranked;
            var counts = tournament ? _tournament : _ranked;
            _total.Matches++;
            counts.Matches++;
            if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(second))
            {
                // A scrubbed seat makes person-based measures unreliable for this mode and the union.
                _total.Incomplete = counts.Incomplete = true;
                return;
            }
            AddSeat(first);
            if (!string.Equals(first, second, StringComparison.OrdinalIgnoreCase)) AddSeat(second);

            void AddSeat(string id)
            {
                var seen = _modes.GetValueOrDefault(id);
                var isActive = active?.Contains(id) == true;
                _total.Add(seen == 0, isActive);
                counts.Add((seen & mode) == 0, isActive);
                _modes[id] = (byte)(seen | mode);
            }
        }

        public L12DailyParticipation Snapshot() => new(_total.Snapshot(), _ranked.Snapshot(), _tournament.Snapshot());

        private sealed class Counts
        {
            public long Matches;
            public bool Incomplete;
            private long _entries, _accounts, _activeAccounts, _activeEntries;

            public void Add(bool firstToday, bool isActive)
            {
                _entries++;
                if (firstToday) _accounts++;
                if (!isActive) return;
                _activeEntries++;
                if (firstToday) _activeAccounts++;
            }

            public L12ParticipationCounts Snapshot() => Incomplete
                ? new(Matches, null, null, null, null)
                : new(Matches, _entries, _accounts, _activeAccounts, _activeEntries);
        }
    }
}
