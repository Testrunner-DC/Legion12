using System.Collections.Frozen;

namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    // Never publish a mutable DeckRow. The compact body strings can be shared;
    // card expansion and hash validation belong to the requested read only.
    private sealed record CommittedPrivateDeck(string Owner, PrivateDeckSummaryInput Input,
        Dictionary<string, string> Selections);

    private sealed record CommittedPrivateDecks(CommittedPrivateDeck[] Ordered,
        FrozenDictionary<string, int[]> ByOwner)
    {
        // The summary cache needs a generation key, not a strong reference
        // to old compact bodies or an account's entire private directory.
        internal object CacheIdentity { get; } = new();

        internal CommittedPrivateDeck? Find(string owner, string id)
        {
            if (ByOwner.TryGetValue(owner, out var offsets))
                foreach (var offset in offsets)
                    if (Ordered[offset].Input.Id == id) return Ordered[offset];
            return null;
        }

        internal PrivateDeckSummaryInput[] Summaries(string owner)
            => ByOwner.TryGetValue(owner, out var offsets)
                ? Array.ConvertAll(offsets, offset => Ordered[offset].Input) : [];
    }

    private static bool MatchesPrivateDeck(CommittedPrivateDeck prior, DeckRow row, CompactDeckPayloadFact fact)
    {
        var input = prior.Input;
        if (prior.Owner != row.AccountId || input.Id != row.Id || input.Revision != row.Revision
            || input.Name != row.Name || input.MasterId != row.MasterId || !input.UpdatedAt.EqualsExact(row.UpdatedAt)
            || input.PublicationId != row.PublicationId || input.PublicationVersion != row.PublicationVersion
            || input.PayloadHash != row.PayloadHash || input.PayloadFormat != fact.Format
            || input.PayloadJson != fact.PayloadJson || input.BenchJson != row.BenchJson
            || (input.RepresentativeCardIds is null) != (row.RepresentativeCardIds is null)
            || row.RepresentativeCardIds is { } cover && !cover.SequenceEqual(input.RepresentativeCardIds!)
            || prior.Selections.Count != row.AlternateArtSelections.Count
            || input.AlternateArtCopies.Count != row.AlternateArtCopies.Count) return false;
        if (prior.Selections.Count != 0 && !prior.Selections.SequenceEqual(row.AlternateArtSelections)) return false;
        if (input.AlternateArtCopies.Count == 0) return true;
        using var copies = input.AlternateArtCopies.GetEnumerator();
        foreach (var (key, cards) in row.AlternateArtCopies)
            if (!copies.MoveNext() || copies.Current.Key != key || cards is null
                || !cards.SequenceEqual(copies.Current.Value!)) return false;
        return true;
    }

    private static CommittedPrivateDecks? PreparePrivateDecks(DataFile data, CommittedPrivateDecks? prior)
    {
        // Compare before allocating. Unrelated commits retain the entire index.
        // Missing legacy facts keep the existing locked reader, not a partial index.
        var previous = prior?.Ordered;
        var sameOwners = previous?.Length == data.Decks.Count;
        CommittedPrivateDeck[]? next = sameOwners ? null : new CommittedPrivateDeck[data.Decks.Count];
        for (var i = 0; i < data.Decks.Count; i++)
        {
            var row = data.Decks[i];
            if (row.AccountId is null || string.IsNullOrWhiteSpace(row.PayloadHash)
                || row.CardIds is not { Count: 0 } || row.MoraleIds is not { Count: 0 }
                || row.SpecialIds is not { Count: 0 } || row.BenchIds is not { Count: 0 }
                || row.AlternateArtSelections is null || row.AlternateArtCopies is null
                || !data.DeckPayloads.TryGetValue(row.PayloadHash, out var fact) || fact is null
                || fact.MasterId != row.MasterId || fact.Format != L12DeckPayloadCodec.CurrentFormat) return null;
            if (previous is not null && i < previous.Length && MatchesPrivateDeck(previous[i], row, fact))
            {
                if (next is not null) next[i] = previous[i];
                continue;
            }
            sameOwners = sameOwners && previous![i].Owner == row.AccountId;
            next ??= (CommittedPrivateDeck[])previous!.Clone();
            var selections = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in row.AlternateArtSelections)
                if (!selections.TryAdd(key, value)) return null;
            var copies = new Dictionary<string, IReadOnlyList<string>?>(StringComparer.OrdinalIgnoreCase);
            foreach (var (key, value) in row.AlternateArtCopies)
                if (value is null || !copies.TryAdd(key, value.ToArray())) return null;
            next[i] = new(row.AccountId, new(row.Id, row.Revision, row.Name, row.MasterId,
                row.UpdatedAt, row.PublicationId, row.PublicationVersion, row.PayloadHash,
                fact.Format, fact.PayloadJson, row.BenchJson, row.RepresentativeCardIds?.ToArray(), copies), selections);
        }
        if (next is null) return prior;
        // Changing a name, revision or body does not move other players' rows.
        var offsets = sameOwners ? prior!.ByOwner : Enumerable.Range(0, next.Length)
            .GroupBy(i => next[i].Owner, StringComparer.Ordinal)
            .ToFrozenDictionary(group => group.Key, group => group.ToArray(), StringComparer.Ordinal);
        return new(next, offsets);
    }

    // The lock owner must see its own staged edits. Idle reads retain the
    // original validation path. A competing reader uses one published view,
    // including the policy and account authority from that same commit.
    private readonly ref struct PrivateDeckReadScope
    {
        private readonly object? _held;
        public CommittedSessionActivity? Published { get; }

        public PrivateDeckReadScope(L12PlatformStore store)
        {
            if (!Monitor.TryEnter(store._gate))
            {
                var current = Volatile.Read(ref store._committedSessionActivity);
                if (!current.Available)
                    throw new L12PlatformStorageUnavailableException("平台已提交状态不可恢复");
                if (current.PrivateDecks is not null && current.GameplayReads is { Available: true, Policy: not null })
                {
                    Published = current;
                    return;
                }
                Monitor.Enter(store._gate);
            }
            _held = store._gate;
        }

        public void Dispose()
        {
            if (_held is not null) Monitor.Exit(_held);
        }
    }

    private static bool CanReadPrivateDeck(CommittedSessionActivity published, L12AccountView actor)
        => published.Available && published.ActiveAccounts.TryGetValue(actor.Id, out var account)
            && actor.PermissionVersion == account.PermissionVersion;

    private L12PrivateDeckReadResult ReadCommittedPrivateDeck(CommittedPrivateDeck? deck, long? expectedRevision)
    {
        if (deck is null) return new("not_found");
        var input = deck.Input;
        if (expectedRevision is not null && input.Revision != expectedRevision)
            return new("revision_conflict", CurrentRevision: input.Revision);
        var decoded = L12DeckPayloadCodec.Decode(input.PayloadFormat, input.PayloadJson);
        L12DeckPayloadCodec.ValidateHash(input.PayloadHash, input.MasterId, decoded);
        var payload = ExpandRuntimeDeckPayload(new NormalizedDeckPayload(input.PayloadHash, input.MasterId,
            decoded.MainJson, decoded.MoraleJson, decoded.SpecialJson, [], [], []), input.BenchJson);
        return new("ok", new(input.Name, input.MasterId, payload.MainCards, payload.MoraleCards,
            payload.SpecialCards, input.UpdatedAt, new Dictionary<string, string>(deck.Selections, StringComparer.OrdinalIgnoreCase),
            input.AlternateArtCopies.ToDictionary(entry => entry.Key,
                entry => (IReadOnlyList<string>)entry.Value!.ToArray(), StringComparer.OrdinalIgnoreCase),
            ExpandCards(input.BenchJson), input.PublicationId, input.PublicationVersion, input.Id, input.Revision,
            input.RepresentativeCardIds?.ToArray()));
    }
}
