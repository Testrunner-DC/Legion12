using System.Collections.Frozen;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // One in-memory projection of the existing committed authority; never a token/role cache.
    private sealed record CommittedSessionActivity(long Revision, byte[] RollbackSnapshot,
        FrozenDictionary<string, CommittedAuthentication> Sessions, bool Available,
        L12DeploymentPlatformReadiness DeploymentReadiness,
        CommittedRankedIdentity? RankedIdentity,
        CommittedGameplayReads? GameplayReads)
    {
        public FrozenDictionary<string, CommittedAuthentication> Authentication { get; init; }
            = FrozenDictionary<string, CommittedAuthentication>.Empty;
        public FrozenDictionary<string, L12AccountView> ActiveAccounts { get; init; }
            = FrozenDictionary<string, L12AccountView>.Empty;
        public CommittedTournamentReads? CommittedTournaments { get; init; }
        public L12RankedBroadcastConfig? BroadcastSettings { get; init; }
        public object SeasonOrderVersion { get; init; } = new();
        public CommittedPresenceReads? PresenceReads { get; init; }
        public CommittedPrivateDecks? PrivateDecks { get; init; }
        public L12CommittedStatisticsExclusions? StatisticsExclusions { get; init; }
    }

    private sealed record CommittedAuthentication(L12AuthenticatedSession Session, DateTimeOffset ExpiresAt);

    private static readonly CommittedSessionActivity UnavailableSessionActivity = new(-1, [],
        FrozenDictionary<string, CommittedAuthentication>.Empty, false,
        L12DeploymentPlatformReadiness.Unknown("committed_generation_unavailable"), null, null);
    private CommittedSessionActivity _committedSessionActivity = UnavailableSessionActivity;
    private readonly List<string> _pendingSessionRevocations = [];

    // A set membership check alone misses a replaced row with a duplicate id.
    // The committed presence projection already has the full order and unique ids.
    // This only proves the keys. Each consumer must check its own values.
    private static bool SameUniqueAccountOrder(DataFile data, CommittedSessionActivity prior)
    {
        if (!prior.Available || prior.PresenceReads is not { } presence
            || presence.AccountOrder.Length != data.Accounts.Count
            || presence.Usernames.Count != data.Accounts.Count) return false;
        for (int i = 0; i < data.Accounts.Count; i++)
            if (presence.AccountOrder[i] != data.Accounts[i].Id) return false;
        return true;
    }

    // An unrelated save can share the three immutable maps as a unit. Recheck
    // their entire input, never infer unchanged authority from a save category.
    private static bool SameAuthenticationInputs(DataFile data, CommittedSessionActivity prior, DateTimeOffset now)
    {
        if (!SameUniqueAccountOrder(data, prior)) return false;
        // Every distinct live token must identify the same binding in both maps.
        // Fall through to the original validator on duplicate or orphan rows.
        var seen = new HashSet<string>(prior.Authentication.Count, StringComparer.Ordinal);
        foreach (var row in data.Sessions)
        {
            if (row.RevokedAt is not null || row.ExpiresAt <= now) continue;
            if (string.IsNullOrWhiteSpace(row.TokenHash) || !seen.Add(row.TokenHash)
                || !prior.Authentication.TryGetValue(row.TokenHash, out var binding)
                || binding.Session.Account.Id != row.AccountId || binding.Session.SessionId != row.Id
                || !binding.ExpiresAt.EqualsExact(row.ExpiresAt)
                || !prior.Sessions.TryGetValue(row.Id, out var byId) || !ReferenceEquals(byId, binding)) return false;
        }
        if (seen.Count != prior.Authentication.Count || seen.Count != prior.Sessions.Count) return false;

        // Check sessions first. A login, revocation or expiry must rebuild;
        // avoid allocating all account views twice in that common case.
        foreach (var account in data.Accounts)
        {
            var active = !account.Disabled && !account.Deleted;
            if (prior.ActiveAccounts.TryGetValue(account.Id, out var old) != active) return false;
            if (!active) continue;
            var view = ToView(account);
            // Record equality ignores timestamp offsets and signed zero.
            if (old is null || view != old || view.CreatedAt.Offset != old.CreatedAt.Offset
                || view.DisabledAt?.Offset != old.DisabledAt?.Offset || view.DeletedAt?.Offset != old.DeletedAt?.Offset
                || view.AudioPreferences is { } audio && old.AudioPreferences is { } previous
                    && (BitConverter.DoubleToInt64Bits(audio.SfxVolume) != BitConverter.DoubleToInt64Bits(previous.SfxVolume)
                        || BitConverter.DoubleToInt64Bits(audio.MusicVolume) != BitConverter.DoubleToInt64Bits(previous.MusicVolume)))
                return false;
        }
        return true;
    }

    private static (FrozenDictionary<string, CommittedAuthentication> Sessions,
        FrozenDictionary<string, CommittedAuthentication> Authentication,
        FrozenDictionary<string, L12AccountView> Accounts) PrepareAuthenticationIndexes(
        DataFile data, CommittedSessionActivity prior, DateTimeOffset now)
    {
        if (SameAuthenticationInputs(data, prior, now))
            return (prior.Sessions, prior.Authentication, prior.ActiveAccounts);
        var accounts = data.Accounts.Where(row => !row.Disabled && !row.Deleted)
            .Select(row => row.Id).ToHashSet(StringComparer.Ordinal);
        // Preserve the authority's original FirstOrDefault account/token ordering.
        // Views contain only immutable public account metadata, never credentials.
        var firstAccounts = new Dictionary<string, AccountRow>(data.Accounts.Count, StringComparer.Ordinal);
        foreach (var account in data.Accounts) firstAccounts.TryAdd(account.Id, account);
        var authentication = new Dictionary<string, CommittedAuthentication>(StringComparer.Ordinal);
        var accountViews = new Dictionary<string, L12AccountView>(accounts.Count, StringComparer.Ordinal);
        foreach (var account in firstAccounts.Values)
            if (!account.Disabled && !account.Deleted) accountViews.Add(account.Id, ToView(account));
        var tokenAuthorities = new HashSet<string>(StringComparer.Ordinal);
        var sessions = new Dictionary<string, CommittedAuthentication>(StringComparer.Ordinal);
        foreach (var row in data.Sessions)
        {
            if (row.RevokedAt is not null || row.ExpiresAt <= now) continue;
            // A corrupt earlier authority must never fall through to a later account.
            if (string.IsNullOrWhiteSpace(row.TokenHash) || !tokenAuthorities.Add(row.TokenHash))
                throw new InvalidDataException("已提交会话凭据标识为空或重复");
            if (!accounts.Contains(row.AccountId)) continue;
            if (string.IsNullOrWhiteSpace(row.Id) || sessions.ContainsKey(row.Id))
                throw new InvalidDataException("已提交会话标识为空或重复");
            if (!firstAccounts.TryGetValue(row.AccountId, out var account)
                || account.Disabled || account.Deleted) continue;
            var binding = new CommittedAuthentication(new(accountViews[account.Id], row.Id), row.ExpiresAt);
            sessions.Add(row.Id, binding);
            authentication.Add(row.TokenHash, binding);
        }
        return (sessions.ToFrozenDictionary(StringComparer.Ordinal), authentication.ToFrozenDictionary(StringComparer.Ordinal),
            accountViews.ToFrozenDictionary(StringComparer.Ordinal));
    }

    private CommittedSessionActivity PrepareCommittedSessionActivity(DataFile data, byte[] rollbackSnapshot)
    {
        StorageFailureInjector?.Invoke("before-session-index-build");
        var prior = Volatile.Read(ref _committedSessionActivity);
        var indexes = PrepareAuthenticationIndexes(data, prior, DateTimeOffset.UtcNow);
        var prepared = new CommittedSessionActivity(data.Version, rollbackSnapshot,
            indexes.Sessions, true,
            PrepareCommittedDeploymentReadiness(data), PrepareCommittedRankedIdentity(data),
            PrepareCommittedGameplayReads(data))
        {
            Authentication = indexes.Authentication,
            ActiveAccounts = indexes.Accounts,
            CommittedTournaments = PrepareCommittedTournamentReads(data),
            BroadcastSettings = data.RankedConfig?.Broadcast,
            PresenceReads = PrepareCommittedPresenceReads(data, activeViews: indexes.Accounts),
            PrivateDecks = PreparePrivateDecks(data, prior.PrivateDecks),
            StatisticsExclusions = PrepareCommittedStatisticsExclusions(data),
        };
        // Only the sort positions survive unrelated commits. Current titles,
        // eligibility and authentication still come from this commit.
        if (prior.Available && prior.RankedIdentity is { Available: true } oldRank
            && prepared.RankedIdentity is { Available: true } nextRank
            && ReferenceEquals(oldRank.Profiles, nextRank.Profiles)
            && ReferenceEquals(prior.PresenceReads?.Usernames, prepared.PresenceReads.Usernames))
            prepared = prepared with { SeasonOrderVersion = prior.SeasonOrderVersion };
        StorageFailureInjector?.Invoke("after-session-index-build");
        return prepared;
    }

    // All allocation, validation and injectable code must precede the database commit.
    private void PublishCommittedSessionActivity(CommittedSessionActivity prepared)
        => Volatile.Write(ref _committedSessionActivity, prepared);

    private bool ReadCommittedSessionActivity(string sessionId)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available)
            throw new L12PlatformStorageUnavailableException("平台已提交状态不可恢复");
        if (string.IsNullOrEmpty(sessionId)) return false;
        return committed.Sessions.TryGetValue(sessionId, out var binding)
            && binding.ExpiresAt > DateTimeOffset.UtcNow;
    }

    // Account, socket and maintenance policy must all belong to this one durable publication.
    internal bool CanUseCommittedSandbox(string accountId, string? sessionId, bool requireAdmin,
        DateTimeOffset? checkMaintenanceAt = null)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available || !committed.ActiveAccounts.TryGetValue(accountId, out var account)
            || account.Disabled || account.Deleted || account.MustChangePassword || account.MustChangeUsername)
            return false;
        // Only direct in-process room callers lack a platform session. Network hello always binds one.
        if (sessionId is not null
            && (!committed.Sessions.TryGetValue(sessionId, out var binding)
                || binding.ExpiresAt <= DateTimeOffset.UtcNow || binding.Session.Account.Id != accountId))
            return false;
        if (checkMaintenanceAt is { } now)
        {
            if (committed.GameplayReads?.Policy is not { } policy) return false;
            requireAdmin |= policy.IsNewGameEntryBlocked(now);
        }
        return !requireAdmin || (account.Role == "admin"
            && L12Authorization.HasPermission(account, L12Permission.AdminOperationsWrite));
    }

    private L12AuthenticatedSession? ReadCommittedAuthentication(string tokenHash)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available)
            throw new L12PlatformStorageUnavailableException("平台已提交状态不可恢复");
        return committed.Authentication.TryGetValue(tokenHash, out var authentication)
            && authentication.ExpiresAt > DateTimeOffset.UtcNow ? authentication.Session : null;
    }

    private CommittedSessionActivity SessionActivityForRollback(DataFile restored, byte[] snapshot)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available) return UnavailableSessionActivity;
        return ReferenceEquals(committed.RollbackSnapshot, snapshot)
            ? committed : PrepareCommittedSessionActivity(restored, snapshot);
    }

    private bool DeferSessionRevocations(IReadOnlyList<string> sessionIds)
    {
        // Only the thread owning this synchronous transaction can append to its queue.
        // A concurrent post-commit notifier must not join an unrelated transaction.
        if (!Monitor.IsEntered(_gate) || _adminTransactionDepth == 0) return false;
        _pendingSessionRevocations.AddRange(sessionIds);
        return true;
    }

    private IReadOnlyList<string> PreparePendingSessionRevocations()
    {
        // A nested authority refresh can replace an earlier pending revocation.
        // Prepare against the final synchronous outer write input, not merely its queue.
        // PersistData subsequently changes revisions/audit/decks, not account/session facts.
        var ordered = _pendingSessionRevocations.Distinct(StringComparer.Ordinal).ToArray();
        if (ordered.Length == 0) return Array.Empty<string>();
        var revoked = ordered.ToHashSet(StringComparer.Ordinal);
        var now = DateTimeOffset.UtcNow;
        foreach (var session in _data.Sessions)
        {
            if (!revoked.Contains(session.Id) || session.RevokedAt is not null || session.ExpiresAt <= now) continue;
            if (_data.Accounts.Any(account => account.Id == session.AccountId && !account.Disabled && !account.Deleted))
                revoked.Remove(session.Id);
        }
        return Array.AsReadOnly(ordered.Where(revoked.Contains).ToArray());
    }

    private void TrimPendingSessionRevocations(int count)
    {
        if (_pendingSessionRevocations.Count > count)
            _pendingSessionRevocations.RemoveRange(count, _pendingSessionRevocations.Count - count);
    }

    private void DispatchCommittedSessionRevocations(IReadOnlyList<string> sessionIds)
    {
        if (sessionIds.Count == 0) return;
        try
        {
            var handlers = SessionsRevoked;
            if (handlers is null) return;
            foreach (Action<IReadOnlyList<string>> handler in handlers.GetInvocationList())
            {
                try { handler(sessionIds); }
                catch { } // Notification failures never reverse an already durable commit.
            }
        }
        catch { }
    }
}
