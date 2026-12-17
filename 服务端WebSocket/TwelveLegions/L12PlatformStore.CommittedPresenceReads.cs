using System.Collections.Frozen;
using System.Collections.Immutable;

namespace TwelveLegions.Server;

internal sealed record L12CommittedPresencePlatformView(
    IReadOnlyDictionary<string, string> Usernames,
    IReadOnlyDictionary<string, L12FriendView> Relationships,
    IReadOnlySet<string> AcceptedFriendIds);

// A relationship snapshot only: not session authentication or permission to start a send.
internal readonly record struct L12CommittedChatRelationshipView(
    long Revision, bool Available, bool AcceptedAndUnblocked);

internal readonly record struct L12CommittedChatPairView(
    long Revision,
    bool Available,
    bool BothAccountsActive,
    bool Unblocked,
    bool AcceptedAndUnblocked,
    string SenderName,
    string RecipientName);

public sealed partial class L12PlatformStore
{
    private sealed record CommittedPresenceFriend(string RequesterId, string AddresseeId,
        string Status, DateTimeOffset CreatedAt);
    private readonly record struct CommittedBlock(string AccountId, string BlockedAccountId, DateTimeOffset CreatedAt);
    private sealed record CommittedPresenceReads(FrozenDictionary<string, string> Usernames,
        ImmutableArray<string> AccountOrder,
        ImmutableArray<CommittedPresenceFriend> Friends,
        FrozenSet<(string AccountId, string BlockedAccountId)> Blocked,
        ImmutableArray<CommittedBlock> BlockRows,
        FrozenDictionary<string, ImmutableArray<string>> BlockedByAccount,
        FrozenDictionary<(string FirstId, string SecondId), bool> ChatRelationships,
        FrozenDictionary<string, ImmutableArray<int>>? Positions);

    private CommittedPresenceReads PrepareCommittedPresenceReads(DataFile data, bool prepareChatIndex = true,
        IReadOnlyDictionary<string, L12AccountView>? activeViews = null)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        var previous = committed.PresenceReads;
        var reuse = prepareChatIndex && committed.Available && previous is not null;
        // Check ordered inputs before allocating new frozen maps. Account order matters
        // for the leaderboard's first-match semantics on imported case variants.
        // ToView already normalized the first active account's public name.
        // Duplicate imports and staged reads still use the original row.
        string Name(AccountRow account) => activeViews is not null && activeViews.TryGetValue(account.Id, out var view)
            ? view.Username : PublicUsername(account);
        var sameAccounts = reuse && data.Accounts.Count == previous!.Usernames.Count
            && data.Accounts.Count == previous.AccountOrder.Length;
        for (int i = 0; sameAccounts && i < data.Accounts.Count; i++)
        {
            var account = data.Accounts[i];
            sameAccounts = previous!.AccountOrder[i] == account.Id
                && previous.Usernames[account.Id] == Name(account)
                && committed.ActiveAccounts.ContainsKey(account.Id) == (!account.Disabled && !account.Deleted);
        }
        var sameEndpoints = reuse && data.Friends.Count == previous!.Friends.Length;
        var samePairs = sameEndpoints;
        var sameFriends = sameEndpoints;
        for (int i = 0; sameEndpoints && i < data.Friends.Count; i++)
        {
            var current = data.Friends[i];
            var old = previous!.Friends[i];
            sameEndpoints = current.RequesterId == old.RequesterId && current.AddresseeId == old.AddresseeId;
            samePairs = samePairs && sameEndpoints && current.Status == old.Status;
            sameFriends = sameFriends && samePairs && current.CreatedAt.EqualsExact(old.CreatedAt);
        }
        // Overview preserves descending block time and source order on ties.
        // Membership alone cannot prove that the prior ordered view still matches.
        var sameBlocks = reuse && data.BlockedAccounts.Count == previous!.BlockRows.Length;
        for (int i = 0; sameBlocks && i < data.BlockedAccounts.Count; i++)
        {
            var current = data.BlockedAccounts[i];
            var old = previous!.BlockRows[i];
            sameBlocks = current.AccountId == old.AccountId && current.BlockedAccountId == old.BlockedAccountId
                && current.CreatedAt.EqualsExact(old.CreatedAt);
        }
        if (sameAccounts && sameFriends && sameBlocks) return previous!;

        FrozenDictionary<string, string> Names()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var account in data.Accounts) map.TryAdd(account.Id, Name(account));
            return map.ToFrozenDictionary(StringComparer.Ordinal);
        }
        var names = sameAccounts ? previous!.Usernames : Names();
        var order = sameAccounts ? previous!.AccountOrder : data.Accounts.Select(a => a.Id).ToImmutableArray();
        var friends = sameFriends ? previous!.Friends : data.Friends.Select(row => new CommittedPresenceFriend(
            row.RequesterId, row.AddresseeId, row.Status, row.CreatedAt)).ToImmutableArray();
        // Chat depends only on endpoints and status. Pass the proven prior array
        // for timestamp-only edits, while presence retains the new timestamps.
        var pairFacts = samePairs ? previous!.Friends : friends;
        var pairs = !prepareChatIndex ? FrozenDictionary<(string, string), bool>.Empty
            : PrepareCommittedChatPairs(pairFacts, previous);
        // A staged admin read runs once against unpublished facts. Never reuse committed
        // positions there. Published generations share only the immutable row offsets,
        // so a timestamp or block change can never return the previous row's values.
        var positions = !prepareChatIndex ? null
            : sameEndpoints ? previous!.Positions : IndexPresencePositions(friends);
        var blocks = sameBlocks ? previous!.BlockRows : data.BlockedAccounts.Select(row =>
            new CommittedBlock(row.AccountId, row.BlockedAccountId, row.CreatedAt)).ToImmutableArray();
        var byOwner = sameBlocks ? previous!.BlockedByAccount
            : !prepareChatIndex || blocks.IsEmpty ? FrozenDictionary<string, ImmutableArray<string>>.Empty
            : blocks.Where(row => row.AccountId is not null).GroupBy(row => row.AccountId, StringComparer.Ordinal)
                .ToFrozenDictionary(group => group.Key, group => group.OrderByDescending(row => row.CreatedAt)
                    .Select(row => row.BlockedAccountId).ToImmutableArray(), StringComparer.Ordinal);
        return new(names, order, friends,
            sameBlocks ? previous!.Blocked : blocks.Select(row => (row.AccountId, row.BlockedAccountId)).ToFrozenSet(),
            blocks, byOwner, pairs, positions);
    }

    private static FrozenDictionary<string, ImmutableArray<int>> IndexPresencePositions(
        ImmutableArray<CommittedPresenceFriend> friends)
    {
        if (friends.IsEmpty) return FrozenDictionary<string, ImmutableArray<int>>.Empty;
        var byAccount = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        void Add(string? id, int index)
        {
            if (id is null) return;
            if (!byAccount.TryGetValue(id, out var rows)) byAccount.Add(id, rows = []);
            rows.Add(index);
        }
        for (var index = 0; index < friends.Length; index++)
        {
            var row = friends[index];
            Add(row.RequesterId, index);
            if (row.AddresseeId != row.RequesterId) Add(row.AddresseeId, index);
        }
        return byAccount.ToFrozenDictionary(pair => pair.Key, pair => pair.Value.ToImmutableArray(),
            StringComparer.Ordinal);
    }

    private static CommittedPresenceFriend[] PresenceRows(CommittedPresenceReads reads, string viewerId)
    {
        if (reads.Positions is null)
            return reads.Friends.Where(row => row.RequesterId == viewerId || row.AddresseeId == viewerId).ToArray();
        if (!reads.Positions.TryGetValue(viewerId, out var offsets)) return [];
        var rows = new CommittedPresenceFriend[offsets.Length];
        for (var index = 0; index < offsets.Length; index++) rows[index] = reads.Friends[offsets[index]];
        return rows;
    }

    private static FrozenDictionary<(string FirstId, string SecondId), bool> PrepareCommittedChatPairs(
        ImmutableArray<CommittedPresenceFriend> friends, CommittedPresenceReads? previous)
    {
        if (previous is not null && friends == previous.Friends) return previous.ChatRelationships;
        if (friends.IsEmpty) return FrozenDictionary<(string, string), bool>.Empty;

        var first = new Dictionary<(string, string), bool>(friends.Length);
        foreach (var row in friends)
        {
            // Historical malformed/unknown rows remain saveable, but never authorize chat.
            if (string.IsNullOrWhiteSpace(row.RequesterId) || string.IsNullOrWhiteSpace(row.AddresseeId)
                || row.RequesterId == row.AddresseeId) continue;
            first.TryAdd(ChatPair(row.RequesterId, row.AddresseeId), row.Status == "accepted");
        }
        return first.ToFrozenDictionary();
    }

    private static (string FirstId, string SecondId) ChatPair(string firstId, string secondId)
        => string.CompareOrdinal(firstId, secondId) <= 0 ? (firstId, secondId) : (secondId, firstId);

    internal L12CommittedChatRelationshipView ReadCommittedChatRelationship(string senderId, string recipientId)
    {
        // Never take the public reader's staged _data branch, even if this caller owns _gate.
        var committed = Volatile.Read(ref _committedSessionActivity);
        var pair = ReadCommittedChatPair(committed, senderId, recipientId);
        return new(pair.Revision, pair.Available, pair.AcceptedAndUnblocked);
    }

    internal L12CommittedChatPairView ReadCommittedChatPair(string senderId, string recipientId)
        => ReadCommittedChatPair(Volatile.Read(ref _committedSessionActivity), senderId, recipientId);

    internal bool ReadCommittedChatAccountActive(string accountId)
    {
        var committed = Volatile.Read(ref _committedSessionActivity);
        return committed.Available && !string.IsNullOrWhiteSpace(accountId)
            && committed.ActiveAccounts.ContainsKey(accountId);
    }

    private static L12CommittedChatPairView ReadCommittedChatPair(CommittedSessionActivity committed,
        string senderId, string recipientId)
    {
        var reads = committed.PresenceReads;
        if (!committed.Available || reads is null)
            return new(committed.Revision, false, false, false, false, string.Empty, string.Empty);
        var distinct = !string.IsNullOrWhiteSpace(senderId) && !string.IsNullOrWhiteSpace(recipientId)
            && senderId != recipientId;
        L12AccountView? sender = null;
        L12AccountView? recipient = null;
        var senderActive = distinct && committed.ActiveAccounts.TryGetValue(senderId, out sender);
        var recipientActive = distinct && committed.ActiveAccounts.TryGetValue(recipientId, out recipient);
        var both = senderActive && recipientActive;
        var unblocked = both && !reads.Blocked.Contains((senderId, recipientId))
            && !reads.Blocked.Contains((recipientId, senderId));
        var accepted = unblocked
            && reads.ChatRelationships.TryGetValue(ChatPair(senderId, recipientId), out var related) && related;
        return new(committed.Revision, true, both, unblocked, accepted,
            senderActive ? sender!.Username : string.Empty,
            recipientActive ? recipient!.Username : string.Empty);
    }

    // A weak identity prevents an obsolete fan-out plan retaining account data.
    // An expired generation or changed accounts require a complete refresh.
    internal object? PresenceGeneration()
    {
        var view = Volatile.Read(ref _committedSessionActivity);
        return view.Available ? view.PresenceReads : null;
    }

    internal IReadOnlyCollection<string>? PresenceViewersForChanges(object? before, object? generation,
        IEnumerable<string> changed)
    {
        if (generation is not CommittedPresenceReads { Positions: not null } reads
            || !ReferenceEquals(generation, PresenceGeneration())) return null;
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!ReferenceEquals(before, generation))
        {
            if (before is not CommittedPresenceReads old || !ReferenceEquals(old.Usernames, reads.Usernames))
                return null;
            // A removed relation no longer exists in the new position index. Cover
            // both endpoints in *both* snapshots, even if several commits coalesced.
            if (old.Friends != reads.Friends)
            {
                var left = old.Friends.AsSpan();
                var right = reads.Friends.AsSpan();
                while (!left.IsEmpty && !right.IsEmpty && left[0] == right[0])
                    { left = left[1..]; right = right[1..]; }
                while (!left.IsEmpty && !right.IsEmpty && left[^1] == right[^1])
                    { left = left[..^1]; right = right[..^1]; }
                // Several distant status changes can be coalesced into one push.
                // Unchanged rows between them do not require a fresh projection.
                for (int i = 0; i < Math.Max(left.Length, right.Length); i++)
                {
                    if (i < left.Length && i < right.Length && left[i] == right[i]) continue;
                    if (i < left.Length) { targets.Add(left[i].RequesterId); targets.Add(left[i].AddresseeId); }
                    if (i < right.Length) { targets.Add(right[i].RequesterId); targets.Add(right[i].AddresseeId); }
                }
            }
            if (!ReferenceEquals(old.Blocked, reads.Blocked))
            {
                foreach (var row in old.Blocked)
                    if (!reads.Blocked.Contains(row)) { targets.Add(row.AccountId); targets.Add(row.BlockedAccountId); }
                foreach (var row in reads.Blocked)
                    if (!old.Blocked.Contains(row)) { targets.Add(row.AccountId); targets.Add(row.BlockedAccountId); }
            }
            if (targets.Any(id => string.IsNullOrWhiteSpace(id) || !reads.Usernames.ContainsKey(id)))
                return null;
        }
        foreach (var id in changed)
        {
            if (!reads.Usernames.ContainsKey(id)) return null;
            targets.Add(id);
            if (!reads.Positions.TryGetValue(id, out var rows)) continue;
            // Include pending, blocked and duplicate rows here. The regular
            // projection alone decides which facts that viewer may see.
            foreach (var index in rows)
            {
                var row = reads.Friends[index];
                var other = row.RequesterId == id ? row.AddresseeId : row.RequesterId;
                if (string.IsNullOrWhiteSpace(other)) return null;
                targets.Add(other);
            }
        }
        return targets;
    }

    // An overview is one read, even while another account is saving. Unlike
    // presence, the HTTP lists retain pending direction and block ordering.
    internal (IReadOnlyList<L12FriendView> Friends, IReadOnlyList<L12FriendView> Requests,
        IReadOnlyList<L12FriendView> Blocked) FriendOverview(string accountId)
    {
        (IReadOnlyList<L12FriendView>, IReadOnlyList<L12FriendView>, IReadOnlyList<L12FriendView>) FromStore()
        {
            lock (_gate) return (Friends(accountId), FriendRequests(accountId), BlockedAccounts(accountId));
        }

        if (Monitor.IsEntered(_gate)) return FromStore();
        var committed = Volatile.Read(ref _committedSessionActivity);
        if (!committed.Available || committed.PresenceReads is not { } reads)
            throw new L12PlatformStorageUnavailableException("平台已提交在线读取状态不可恢复");
        if (reads.AccountOrder.Length != reads.Usernames.Count) return FromStore();

        var friends = new List<L12FriendView>();
        var requests = new List<L12FriendView>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in PresenceRows(reads, accountId))
        {
            var other = row.RequesterId == accountId ? row.AddresseeId : row.RequesterId;
            // Legacy duplicate pairs use the first relation for the accepted
            // list, but preserve each request. Keep those rules in one place.
            if (!seen.Add(other) || !reads.Usernames.TryGetValue(other, out var name)) return FromStore();
            var direction = row.AddresseeId == accountId ? "incoming" : "outgoing";
            if (row.Status == "accepted")
            {
                if (reads.Blocked.Contains((accountId, other))) return FromStore();
                friends.Add(new(other, name, "accepted", direction, row.CreatedAt));
            }
            else if (row.Status == "pending" || row.Status == "suppressed" && row.RequesterId == accountId)
                requests.Add(new(other, name, "pending", direction, row.CreatedAt));
        }
        var blocked = new List<L12FriendView>();
        if (reads.BlockedByAccount.TryGetValue(accountId, out var ids))
            foreach (var id in ids)
                if (reads.Usernames.TryGetValue(id, out var name))
                    blocked.Add(new(id, name, "blocked", "none", DateTimeOffset.UtcNow));
        return (friends.OrderBy(row => row.Username).ToArray(),
            requests.OrderByDescending(row => row.CreatedAt).ToArray(), blocked);
    }

    internal L12CommittedPresencePlatformView ReadCommittedPresencePlatformView(string viewerId)
    {
        CommittedPresenceReads reads;
        if (Monitor.IsEntered(_gate)) reads = PrepareCommittedPresenceReads(_data, prepareChatIndex: false);
        else
        {
            var committed = Volatile.Read(ref _committedSessionActivity);
            if (!committed.Available || committed.PresenceReads is null)
                throw new L12PlatformStorageUnavailableException("平台已提交在线读取状态不可恢复");
            reads = committed.PresenceReads;
        }
        var rows = PresenceRows(reads, viewerId);
        var first = new Dictionary<string, CommittedPresenceFriend>(StringComparer.Ordinal);
        foreach (var row in rows)
            first.TryAdd(row.RequesterId == viewerId ? row.AddresseeId : row.RequesterId, row);
        var accepted = first.Where(pair => pair.Value.Status == "accepted"
                && !reads.Blocked.Contains((viewerId, pair.Key)) && !reads.Blocked.Contains((pair.Key, viewerId)))
            .Select(pair => pair.Key).ToFrozenSet(StringComparer.Ordinal);
        var friends = new Dictionary<string, L12FriendView>(StringComparer.OrdinalIgnoreCase);
        foreach (var other in rows.Where(row => row.Status == "accepted")
            .Select(row => row.RequesterId == viewerId ? row.AddresseeId : row.RequesterId)
            .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!reads.Usernames.TryGetValue(other, out var name)) continue;
            var relation = first[other];
            var hidden = relation.Status == "suppressed" && relation.RequesterId != viewerId;
            var blocked = reads.Blocked.Contains((viewerId, other));
            friends.Add(other, new(other, name, blocked ? "blocked" : hidden ? "none"
                : relation.Status == "suppressed" ? "pending" : relation.Status,
                blocked || hidden ? "none" : relation.AddresseeId == viewerId ? "incoming" : "outgoing",
                relation.CreatedAt));
        }
        // Preserve request ordering and duplicate/missing-authority rejection rather than
        // allowing a malformed pending row to change an accepted relationship silently.
        var pending = rows.Where(row => row.Status == "pending"
                || row.Status == "suppressed" && row.RequesterId == viewerId)
            .OrderByDescending(row => row.CreatedAt).ToDictionary(
                row => row.RequesterId == viewerId ? row.AddresseeId : row.RequesterId,
                row => new L12FriendView(row.RequesterId == viewerId ? row.AddresseeId : row.RequesterId,
                    reads.Usernames[row.RequesterId == viewerId ? row.AddresseeId : row.RequesterId],
                    "pending", row.AddresseeId == viewerId ? "incoming" : "outgoing", row.CreatedAt),
                StringComparer.OrdinalIgnoreCase);
        foreach (var (other, relation) in pending) friends.TryAdd(other, relation);
        return new(reads.Usernames, friends.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase), accepted);
    }
}
