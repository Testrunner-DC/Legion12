# Use the same Roslyn inventory as the server type report. This policy concerns
# internal type references, not external packages or dynamic dispatch.
function Assert-L12HistoryDependencies {
    param([Parameter(Mandatory)]$Graph)
    $prefix = 'global::TwelveLegions.Server.'
    $pure = @(
        'L12StatisticsSummary', 'L12StatOutcome', 'L12StatTotals', 'L12StatTotals.MutableStatLine',
        'L12StatisticsWindow', 'L12StatisticsScope', 'L12AcceptanceStatistics', 'L12RankingMatch',
        'L12SeasonConfig', 'L12PlayerStatisticsQuery', 'L12PlayerStatisticsView', 'L12PlayerStatLine',
        'L12PlayerDeckStatistics', 'L12PlayerMasterStatistics', 'L12FriendHistoryQuery',
        'L12FriendHistoryView', 'L12FriendHistoryMatch'
    )
    $allowed = @($pure | ForEach-Object { $prefix + $_ })
    foreach ($owner in $allowed) {
        if (!$Graph.ContainsKey($owner)) { throw "Missing history type $owner" }
        foreach ($to in $Graph[$owner]) {
            if ($to -cnotin $allowed) { throw "History boundary violated: $owner -> $to" }
        }
    }
    # An otherwise pure type can still disclose identity by importing a self query.
    $friend = $prefix + 'L12FriendHistoryQuery'
    $visited = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $queue = [Collections.Generic.Queue[string]]::new()
    $queue.Enqueue($friend)
    while ($queue.Count) {
        $current = $queue.Dequeue()
        if (!$visited.Add($current)) { continue }
        if ($current -cnotin @($friend, ($prefix + 'L12StatisticsScope'), ($prefix + 'L12SeasonConfig'))) {
            throw "Friend query boundary violated: $current"
        }
        foreach ($next in $Graph[$current]) { $queue.Enqueue($next) }
    }
    $service = $prefix + 'L12HistoryReads'
    if (!$Graph.ContainsKey($service)) { throw "Missing history type $service" }
    $ports = $allowed + @(($prefix + 'L12PlatformStore'), ($prefix + 'L12FriendHistoryReadLease'))
    foreach ($to in $Graph[$service]) {
        if ($to -cnotin $ports) { throw "History orchestration boundary violated: $service -> $to" }
    }
    # Keep the pure inputs separate from each other. An access lease must not
    # gain a dependency on the viewer/session object or the recorder.
    $contracts = @{
        L12StatisticsExclusions = @()
        L12PublicDeckStatisticsReadLease = @('L12StatisticsExclusions')
        L12RankingWindow = @('L12RankingMatch')
        L12RankingsResult = @('L12RankedAnalyticsView', 'L12RankedLeaderboardEntry')
        L12RankingReads = @(
            'L12PlatformStore', 'L12RankedAnalyticsView', 'L12RankedLeaderboardEntry',
            'L12RankingMatch', 'L12RankingWindow', 'L12RankingsResult'
        )
        L12PublicDeckStatisticsReads = @(
            'L12AuthenticatedSession', 'L12Catalog', 'L12PlatformStore', 'L12PublishedDeckView',
            'L12PublicDeckDetailsView', 'L12PublicDeckMatchStatisticsPageSnapshot',
            'L12PublicDeckMatchStatisticsView', 'L12PublicDeckReadQuery', 'L12PublicDeckStatisticsPage',
            'L12PublicDeckVersionStatisticView', # Page.Groups contains anonymous version aggregates.
            'L12PublicDeckStatisticsReadCapture', 'L12PublicDeckStatisticsReadLease',
            'L12PublicDisasterStatistics', 'L12StatisticsExclusions'
        )
    }
    foreach ($name in $contracts.Keys) {
        $owner = $prefix + $name
        if (!$Graph.ContainsKey($owner)) { throw "Missing statistics type $owner" }
        $ports = @($contracts[$name] | ForEach-Object { $prefix + $_ })
        foreach ($to in $Graph[$owner]) {
            if ($to -cnotin $ports) { throw "Statistics boundary violated: $owner -> $to" }
        }
    }
}

function Test-L12HistoryDependencies {
    param([Parameter(Mandatory)]$Graph)
    Assert-L12HistoryDependencies $Graph
    $prefix = 'global::TwelveLegions.Server.'
    # Mutate copies, leaving the measured graph intact. Check both direct and
    # indirect violations, including an accidental return to the recorder.
    $cases = @(
        @('L12StatTotals', 'L12PlatformStore', 'History boundary violated'),
        @('L12StatisticsScope', 'L12PlayerStatisticsQuery', 'Friend query boundary violated'),
        @('L12HistoryReads', 'MatchRecorder', 'History orchestration boundary violated'),
        @('L12StatisticsExclusions', 'L12AuthenticatedSession', 'Statistics boundary violated'),
        @('L12PublicDeckStatisticsReadLease', 'L12AuthenticatedSession', 'Statistics boundary violated'),
        @('L12RankingWindow', 'L12PlatformStore', 'Statistics boundary violated'),
        @('L12RankingsResult', 'L12WebSocketServer', 'Statistics boundary violated'),
        @('L12RankingReads', 'MatchRecorder', 'Statistics boundary violated'),
        @('L12PublicDeckStatisticsReads', 'L12WebSocketServer', 'Statistics boundary violated')
    )
    foreach ($case in $cases) {
        $copy = @{}
        foreach ($key in $Graph.Keys) { $copy[$key] = @($Graph[$key]) }
        $copy[$prefix + $case[0]] += $prefix + $case[1]
        try { Assert-L12HistoryDependencies $copy }
        catch {
            if (!$_.Exception.Message.StartsWith($case[2], [StringComparison]::Ordinal)) { throw }
            continue
        }
        throw "Violation not detected: $($case[0]) -> $($case[1])"
    }
}
