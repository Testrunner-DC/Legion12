using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private const string PresenceResource = "presence";
    private const string FriendsResource = "friends";
    private const string IntegrityResource = "rankedIntegrity";
    private const string AlternateArtNotificationsResource = "alternateArtNotifications";
    private const string SeasonSummaryNotificationsResource = "seasonSummaryNotifications";
    private const string OperationsPolicyResource = "operationsPolicy";
    private const string RulesContentResource = "rulesContent";
    private const string TournamentsResource = "tournaments";

    private readonly string _resourceEpoch = Guid.NewGuid().ToString("N");
    private readonly ConcurrentDictionary<string, long> _accountResourceRevisions =
        new(StringComparer.OrdinalIgnoreCase);
    private long _presenceResourceRevision;
    private long _presenceInvalidationSequence;
    internal Func<long, CancellationToken, Task>? BeforePresenceCaptureForTests { get; set; }
    internal Func<TimeSpan, CancellationToken, Task>? PresenceDelayForTests { get; set; }
    private long _operationsResourceRevision;
    private long _rulesContentResourceRevision;
    private long _tournamentsResourceRevision;
    private readonly object _operationsTransitionGate = new();
    private CancellationTokenSource? _operationsTransitionCancellation;
    private Task? _operationsTransitionTask;
    private readonly object _rulesContentTransitionGate = new();
    private CancellationTokenSource? _rulesContentTransitionCancellation;
    private Task? _rulesContentTransitionTask;

    private string AccountResourceKey(string accountId, string resource)
        => $"{accountId.Trim().ToLowerInvariant()}:{resource}";

    private long AccountResourceRevision(string accountId, string resource)
        => _accountResourceRevisions.GetValueOrDefault(AccountResourceKey(accountId, resource));

    private long AdvanceAccountResource(string accountId, string resource)
        => _accountResourceRevisions.AddOrUpdate(AccountResourceKey(accountId, resource), 1, static (_, current) => current + 1);

    private object ResourceVersionsPayload(string accountId, long presenceRevision) => new
    {
        type = "resourceVersions",
        epoch = _resourceEpoch,
        revisions = new Dictionary<string, long>(StringComparer.Ordinal)
        {
            [PresenceResource] = presenceRevision,
            [FriendsResource] = AccountResourceRevision(accountId, FriendsResource),
            [IntegrityResource] = AccountResourceRevision(accountId, IntegrityResource),
            [AlternateArtNotificationsResource] = AccountResourceRevision(accountId, AlternateArtNotificationsResource),
            [SeasonSummaryNotificationsResource] = AccountResourceRevision(accountId, SeasonSummaryNotificationsResource),
            [OperationsPolicyResource] = Interlocked.Read(ref _operationsResourceRevision),
            [RulesContentResource] = Interlocked.Read(ref _rulesContentResourceRevision),
            [TournamentsResource] = Interlocked.Read(ref _tournamentsResourceRevision),
        },
    };

    private IReadOnlyList<object> PresenceFor(string accountId,
        IReadOnlyDictionary<string, L12RoomManager.OnlineParticipant>? online = null,
        L12RoomManager.PresencePolicy? presencePolicy = null, int? announcedCount = null)
    {
        var platform = _platform.ReadCommittedPresencePlatformView(accountId);
        online ??= _rooms.CaptureOnlineParticipants();
        var presence = _rooms.DescribeOnlinePresence(accountId, platform.AcceptedFriendIds, online, presencePolicy);
        return presence.Values
            .Where(state => platform.Usernames.ContainsKey(state.AccountId) && (state.AccountId == accountId
                || platform.Relationships.GetValueOrDefault(state.AccountId)?.Status == "accepted"))
            .OrderBy(state => platform.Usernames[state.AccountId])
            .ThenBy(state => state.AccountId, StringComparer.Ordinal)
            .Select(state =>
            {
                var relationship = platform.Relationships.GetValueOrDefault(state.AccountId);
                return (object)new
                {
                    accountId = state.AccountId,
                    Username = platform.Usernames[state.AccountId],
                    online = true,
                    // Keep the aggregate on self so a count change updates just one delta row.
                    onlineCount = state.AccountId == accountId ? announcedCount ?? (int?)online.Count : null,
                    state.Activity,
                    state.RoomCode,
                    state.CanInvite,
                    state.CanSpectate,
                    state.ActionReason,
                    friendStatus = state.AccountId == accountId ? "self" : relationship?.Status ?? "none",
                    friendDirection = relationship?.Direction ?? "none",
                };
            }).ToArray();
    }

    // A room change must not incidentally publish a new global count. Keep
    // one sample per binding, so a reconnect cannot inherit another login's
    // value and a forced full sync can still return the current count.
    private readonly ConditionalWeakTable<SocketPlatformBinding, OnlineCountSample> _onlineCountSamples = new();

    internal sealed class OnlineCountSample
    {
        private int _value = -1;

        internal int Read(int count, bool refresh)
        {
            if (refresh) Interlocked.Exchange(ref _value, count);
            else Interlocked.CompareExchange(ref _value, count, -1);
            return Volatile.Read(ref _value);
        }
    }

    private OutgoingMessage PresenceSnapshotMessage(Guid sessionId, string accountId, long revision,
        IReadOnlyDictionary<string, L12RoomManager.OnlineParticipant>? online = null,
        L12RoomManager.PresencePolicy? presencePolicy = null, bool refreshCount = true)
    {
        online ??= _rooms.CaptureOnlineParticipants();
        var count = _socketPlatformSessions.TryGetValue(sessionId, out var binding)
            && binding.AccountId == accountId
            ? _onlineCountSamples.GetValue(binding, static _ => new()).Read(online.Count, refreshCount)
            : online.Count;
        return new(sessionId, new
        {
            type = "presenceSnapshot",
            resource = PresenceResource,
            epoch = _resourceEpoch,
            revision,
            items = PresenceFor(accountId, online, presencePolicy, count),
        }, IsPresenceSnapshot: true);
    }

    private IReadOnlyList<OutgoingMessage> SyncPresence(Guid sessionId)
    {
        if (!_socketPlatformSessions.TryGetValue(sessionId, out var binding))
            return [new OutgoingMessage(sessionId, new { type = "authenticationRequired",
                reason = "platform-session-revoked", message = "当前连接已失效，请重新连接" })];
        var revision = Interlocked.Read(ref _presenceResourceRevision);
        var message = PresenceSnapshotMessage(sessionId, binding.AccountId, revision);
        return [message with { ForceFullPresence = true }];
    }

    private void NotifyPresenceChanged(IEnumerable<string>? accountIds = null, bool membershipChanged = true)
    {
        var invalidation = Interlocked.Increment(ref _presenceInvalidationSequence);
        _presenceRefreshCoalescer.Request(invalidation, accountIds, membershipChanged);
    }

    // The coalescer owns a single serialized emitter. Only compare two full
    // batches, never a partial send, a failed attempt, or a prior generation.
    private PresenceAudience? _lastAudience;
    internal sealed record PresenceAudience(WeakReference<object> Generation,
        L12RoomManager.PresencePolicy Policy, IReadOnlyDictionary<string, L12RoomManager.OnlineParticipant> Online)
    {
        internal IReadOnlyCollection<string>? ChangedViewers(L12PlatformStore platform,
            object? generation, L12RoomManager.PresencePolicy policy,
            IReadOnlyDictionary<string, L12RoomManager.OnlineParticipant> online)
        {
            if (generation is null || !Generation.TryGetTarget(out var before)
                || Policy != policy) return null;
            // Joins, departures (including equal-count swaps) and reconnects
            // affect the player and the relationship graph, not every viewer.
            var changed = new List<string>();
            foreach (var (id, current) in online)
                if (!Online.TryGetValue(id, out var previous) || current != previous) changed.Add(id);
            foreach (var id in Online.Keys)
                if (!online.ContainsKey(id)) changed.Add(id);
            return platform.PresenceViewersForChanges(before, generation, changed);
        }
    }

    private async Task FlushPresenceRefreshAsync(L12PresenceRefreshBatch batch,
        CancellationToken cancellationToken)
    {
        if (BeforePresenceCaptureForTests is { } beforeCapture)
            await beforeCapture(batch.Revision, cancellationToken);
        var before = _lastAudience;
        _lastAudience = null;
        var generation = _platform.PresenceGeneration();
        var online = _rooms.CaptureOnlineParticipants();
        var policy = _rooms.ReadPresencePolicy();
        IReadOnlyCollection<string> targets = batch.RefreshCount
            ? _activeAccountSockets.Keys.ToArray()
            : batch.AllAccounts
                ? before?.ChangedViewers(_platform, generation, policy, online) ?? _activeAccountSockets.Keys.ToArray()
                : batch.AccountIds;
        // Invalidations may wait in the coalescer while a forced sync has
        // already published the old state. This capture can include a newer
        // room change whose own batch then has no remaining targets. Assign
        // the wire revision here, never from the queued invalidation number.
        var revision = targets.Count == 0 ? 0 : Interlocked.Increment(ref _presenceResourceRevision);
        var messages = new List<OutgoingMessage>(targets.Count);
        foreach (var accountId in targets)
            if (_activeAccountSockets.TryGetValue(accountId, out var sessionId))
                messages.Add(PresenceSnapshotMessage(sessionId, accountId, revision, online, policy, batch.RefreshCount));
        await SendManyAsync(messages, cancellationToken);
        if (batch.AllAccounts && generation is not null && ReferenceEquals(generation, _platform.PresenceGeneration()))
            _lastAudience = new(new(generation), policy, online);
    }

    private void NotifyAccountResourceChanged(string resource, IEnumerable<string> accountIds)
    {
        var messages = new List<OutgoingMessage>();
        foreach (var accountId in accountIds.Where(value => !string.IsNullOrWhiteSpace(value))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var revision = AdvanceAccountResource(accountId, resource);
            if (!_activeAccountSockets.TryGetValue(accountId, out var sessionId)) continue;
            messages.Add(new OutgoingMessage(sessionId, new
            {
                type = "resourceChanged",
                resource,
                epoch = _resourceEpoch,
                revision,
            }));
        }
        _ = SendManyAsync(messages, CancellationToken.None);
    }

    private void NotifyFriendsChanged(params string[] accountIds)
    {
        NotifyAccountResourceChanged(FriendsResource, accountIds);
        NotifyPresenceChanged(accountIds);
    }

    private void NotifyIntegrityChanged(IEnumerable<string> accountIds)
        => NotifyAccountResourceChanged(IntegrityResource, accountIds);

    private void NotifyAlternateArtNotificationsChanged(IEnumerable<string> accountIds)
        => NotifyAccountResourceChanged(AlternateArtNotificationsResource, accountIds);

    private void NotifySeasonSummaryNotificationsChanged(IEnumerable<string> accountIds)
        => NotifyAccountResourceChanged(SeasonSummaryNotificationsResource, accountIds);

    private void NotifyOperationsPolicyChanged(bool reschedule = true)
    {
        var revision = Interlocked.Increment(ref _operationsResourceRevision);
        var policy = _platform.EffectiveOperationsPolicy();
        var messages = _activeAccountSockets.Values.Select(sessionId => new OutgoingMessage(sessionId, new
        {
            type = "effectiveOperationsPolicy",
            resource = OperationsPolicyResource,
            epoch = _resourceEpoch,
            revision,
            policy,
        })).ToArray();
        _ = SendManyAsync(messages, CancellationToken.None);
        if (reschedule) ScheduleNextOperationsTransition();
    }

    private void NotifyRulesContentChanged(bool reschedule = true)
    {
        var revision = Interlocked.Increment(ref _rulesContentResourceRevision);
        var messages = _activeAccountSockets.Values.Select(sessionId => new OutgoingMessage(sessionId, new
        {
            type = "resourceChanged",
            resource = RulesContentResource,
            epoch = _resourceEpoch,
            revision,
        })).ToArray();
        _ = SendManyAsync(messages, CancellationToken.None);
        if (reschedule) ScheduleNextRulesContentTransition();
    }

    private void NotifyTournamentsChanged()
    {
        var revision = Interlocked.Increment(ref _tournamentsResourceRevision);
        var messages = _activeAccountSockets.Values.Select(sessionId => new OutgoingMessage(sessionId, new
        {
            type = "resourceChanged",
            resource = TournamentsResource,
            epoch = _resourceEpoch,
            revision,
        })).ToArray();
        _ = SendManyAsync(messages, CancellationToken.None);
    }

    private void ScheduleNextRulesContentTransition()
    {
        if (IsStopping) return;
        var next = _platform.NextRuleContentTransition();
        lock (_lifecycleGate)
        lock (_rulesContentTransitionGate)
        {
            if (_stopTask is not null) return;
            _rulesContentTransitionCancellation?.Cancel();
            _rulesContentTransitionCancellation?.Dispose();
            _rulesContentTransitionCancellation = null;
            _rulesContentTransitionTask = null;
            if (!next.HasValue) return;
            var cancellation = new CancellationTokenSource();
            _rulesContentTransitionCancellation = cancellation;
            _rulesContentTransitionTask = RunRulesContentTransitionAsync(next.Value, cancellation.Token);
        }
    }

    private async Task RunRulesContentTransitionAsync(DateTimeOffset transitionAt, CancellationToken cancellationToken)
    {
        try
        {
            await WaitForResourceTransitionAsync(transitionAt, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            NotifyRulesContentChanged();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private async Task StopRulesContentTransitionAsync()
    {
        CancellationTokenSource? cancellation;
        Task? task;
        lock (_rulesContentTransitionGate)
        {
            cancellation = _rulesContentTransitionCancellation;
            task = _rulesContentTransitionTask;
            _rulesContentTransitionCancellation = null;
            _rulesContentTransitionTask = null;
        }
        if (cancellation is null) return;
        cancellation.Cancel();
        if (task is not null)
            try { await task; }
            catch (OperationCanceledException) { }
        cancellation.Dispose();
    }

    private void ScheduleNextOperationsTransition()
    {
        if (IsStopping) return;
        var snapshot = _platform.CaptureOperationsPolicy();
        var now = DateTimeOffset.UtcNow;
        var candidates = new List<DateTimeOffset>();
        if (snapshot.Maintenance.Enabled && snapshot.Maintenance.StartsAt is { } startsAt)
        {
            candidates.Add(startsAt.AddHours(-snapshot.Maintenance.AdvanceBroadcastHours));
            candidates.Add(startsAt);
        }
        if (snapshot.Maintenance.Enabled && snapshot.Maintenance.EndsAt is { } endsAt) candidates.Add(endsAt);
        if (snapshot.Season.StartsAt is { } seasonStartsAt) candidates.Add(seasonStartsAt);
        if (snapshot.Season.EndsAt is { } seasonEndsAt) candidates.Add(seasonEndsAt);
        foreach (var announcement in snapshot.Announcements ?? [])
        {
            if (!announcement.Enabled) continue;
            if (announcement.StartsAt is { } announcementStartsAt) candidates.Add(announcementStartsAt);
            if (announcement.EndsAt is { } announcementEndsAt) candidates.Add(announcementEndsAt);
        }
        var next = candidates.Where(value => value > now.AddMilliseconds(100)).OrderBy(value => value).FirstOrDefault();
        lock (_lifecycleGate)
        lock (_operationsTransitionGate)
        {
            if (_stopTask is not null) return;
            _operationsTransitionCancellation?.Cancel();
            _operationsTransitionCancellation?.Dispose();
            _operationsTransitionCancellation = null;
            _operationsTransitionTask = null;
            if (next == default) return;
            var cancellation = new CancellationTokenSource();
            _operationsTransitionCancellation = cancellation;
            _operationsTransitionTask = RunOperationsTransitionAsync(next, cancellation.Token);
        }
    }

    private async Task RunOperationsTransitionAsync(DateTimeOffset transitionAt, CancellationToken cancellationToken)
    {
        try
        {
            await WaitForResourceTransitionAsync(transitionAt, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            NotifyOperationsPolicyChanged();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
    }

    private static async Task WaitForResourceTransitionAsync(DateTimeOffset transitionAt,
        CancellationToken cancellationToken)
    {
        // Absolute schedules may be farther away than the system timer permits. Chunk only
        // the waiting, never the actual due time; a canceled long schedule must still join.
        while (true)
        {
            var remaining = transitionAt - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero) return;
            await Task.Delay(remaining > TimeSpan.FromDays(1) ? TimeSpan.FromDays(1) : remaining,
                cancellationToken);
        }
    }

    private async Task StopOperationsTransitionAsync()
    {
        CancellationTokenSource? cancellation;
        Task? task;
        lock (_operationsTransitionGate)
        {
            cancellation = _operationsTransitionCancellation;
            task = _operationsTransitionTask;
            _operationsTransitionCancellation = null;
            _operationsTransitionTask = null;
        }
        if (cancellation is null) return;
        cancellation.Cancel();
        if (task is not null)
            try { await task; }
            catch (OperationCanceledException) { }
        cancellation.Dispose();
    }
}
