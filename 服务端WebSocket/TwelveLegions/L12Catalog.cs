using System.Text.Json;

namespace TwelveLegions.Server;

public sealed record L12OfficialAlternateArtDefinition(
    string Id,
    string ArtCode,
    string BaseCardId,
    string DisplayName,
    string CardImageId,
    IReadOnlyList<string> ProductNames,
    IReadOnlyList<string> RarityCodes)
{
    public string ProductName => ProductNames.FirstOrDefault() ?? string.Empty;
}

public sealed class L12Catalog
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    public IReadOnlyDictionary<string, L12CardDefinition> Cards { get; }
    public IReadOnlyList<L12PresetDeckDefinition> PresetDecks { get; }
    public L12MoraleIdentityCatalog MoraleIdentities { get; }
    public L12AtomicEffectCatalog AtomicEffects { get; }
    public IReadOnlyList<L12OfficialAlternateArtDefinition> OfficialAlternateArts { get; }
    public IReadOnlyDictionary<string, IReadOnlyList<string>> CardProducts { get; }
    public IReadOnlyDictionary<string, string?> CardPools { get; }

    private L12Catalog(
        IReadOnlyDictionary<string, L12CardDefinition> cards,
        IReadOnlyList<L12PresetDeckDefinition> presetDecks,
        L12MoraleIdentityCatalog moraleIdentities,
        IReadOnlyList<L12OfficialAlternateArtDefinition> officialAlternateArts,
        IReadOnlyDictionary<string, IReadOnlyList<string>> cardProducts,
        IReadOnlyDictionary<string, string?> cardPools)
    {
        Cards = cards;
        PresetDecks = presetDecks;
        MoraleIdentities = moraleIdentities;
        AtomicEffects = L12AtomicEffectCatalog.Build(cards.Values);
        OfficialAlternateArts = officialAlternateArts;
        CardProducts = cardProducts;
        CardPools = cardPools;
    }

    public static L12Catalog Load(string dataPath)
    {
        var cardFiles = Directory.GetFiles(dataPath, "cards.s*.json")
            .Concat(Directory.GetFiles(dataPath, "cards.ex*.json")).OrderBy(path => path).ToArray();
        var deckFiles = Directory.GetFiles(dataPath, "preset-decks.s*.json").OrderBy(path => path).ToArray();
        if (cardFiles.Length == 0 || deckFiles.Length == 0)
        {
            throw new FileNotFoundException($"十二军团数据缺失：{dataPath}");
        }

        var cards = cardFiles.SelectMany(path => JsonSerializer.Deserialize<List<L12CardDefinition>>(
            File.ReadAllText(path), JsonOptions) ?? []).ToList();
        var decks = deckFiles.SelectMany(path => JsonSerializer.Deserialize<List<L12PresetDeckDefinition>>(
            File.ReadAllText(path), JsonOptions) ?? []).ToList();

        if (cards.Count < 133)
        {
            throw new InvalidDataException($"卡牌数据不完整，至少应包含 133 张 S1 卡牌，实际 {cards.Count} 张。");
        }
        var duplicateIds = cards.GroupBy(card => card.Id, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
        if (duplicateIds.Length > 0)
            throw new InvalidDataException($"存在重复卡号：{string.Join(", ", duplicateIds)}");
        var invalidMasters = cards.Where(card => card.CardType == "master"
                && (card.Hp is null || card.Cost is not null || card.Troops is not null))
            .Select(card => card.Id).ToArray();
        if (invalidMasters.Length > 0)
            throw new InvalidDataException($"主宰必须登记血量且不得登记费用或兵力：{string.Join(", ", invalidMasters)}");
        var byId = cards.ToDictionary(card => card.Id, StringComparer.OrdinalIgnoreCase);
        var moraleIdentities = L12MoraleIdentityCatalog.Load(
            Path.Combine(dataPath, "morale-identities.json"), byId);
        if (decks.Count < 2) throw new InvalidDataException("至少需要两套官方预组。");
        foreach (var deck in decks)
        {
            var normalizedMorale = deck.MoraleIds.Select(moraleIdentities.CanonicalDeckCardId).ToArray();
            deck.MoraleIds.Clear();
            deck.MoraleIds.AddRange(normalizedMorale);
            var ids = deck.CardIds.Append(deck.MasterId).Concat(deck.MoraleIds).Concat(deck.SpecialIds);
            var missing = ids.Where(id => !byId.ContainsKey(id)).Distinct().ToArray();
            if (missing.Length > 0)
            {
                throw new InvalidDataException($"预组 {deck.Name} 引用了不存在的卡：{string.Join(", ", missing)}");
            }
            var master = byId[deck.MasterId];
            var countedMain = deck.CardIds.Count(id => !L12SpecialDeckRules.DoesNotCountTowardMainDeck(byId[id]));
            var requiredMorale = master.Faction == "taiyangcheng" ? 6 : 8;
            if (countedMain is < 40 or > 50 || deck.MoraleIds.Count != requiredMorale)
                throw new InvalidDataException($"预组 {deck.Name} 应为 40–50 张计入构筑的主牌 + {requiredMorale} 张士气。");
            if (deck.SpecialIds.Any(id => byId[id].CardType != "trial" || byId[id].Faction != master.Faction))
                throw new InvalidDataException($"预组 {deck.Name} 包含无效的特殊区卡牌。");
        }

        var officialAlternateArts = LoadOfficialAlternateArts(dataPath, byId);
        var cardProducts = LoadCardProducts(dataPath, out var cardPools);
        return new L12Catalog(byId, decks, moraleIdentities, officialAlternateArts, cardProducts, cardPools);
    }

    private static IReadOnlyDictionary<string, IReadOnlyList<string>> LoadCardProducts(string dataPath,
        out IReadOnlyDictionary<string, string?> cardPools)
    {
        var path = Path.Combine(dataPath, "card-product-inclusions.json");
        if (!File.Exists(path)) throw new FileNotFoundException("卡牌产品收录登记缺失", path);
        var catalog = JsonSerializer.Deserialize<CardProductInclusionCatalog>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("卡牌产品收录登记格式无效");
        var duplicates = catalog.Cards.GroupBy(row => row.CardId, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
        if (duplicates.Length > 0)
            throw new InvalidDataException($"卡牌产品收录登记存在重复卡号：{string.Join(", ", duplicates)}");
        cardPools = catalog.Cards.ToDictionary(row => row.CardId,
            row => row.CardPool.ValueKind == JsonValueKind.String ? row.CardPool.GetString() : null,
            StringComparer.OrdinalIgnoreCase);
        return catalog.Cards.ToDictionary(row => row.CardId,
            row => (IReadOnlyList<string>)row.Products.Distinct(StringComparer.Ordinal).ToArray(),
            StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<L12OfficialAlternateArtDefinition> LoadOfficialAlternateArts(
        string dataPath, IReadOnlyDictionary<string, L12CardDefinition> cards)
    {
        var path = Path.Combine(dataPath, "card-archive-assets.json");
        if (!File.Exists(path)) throw new FileNotFoundException("画廊异画登记缺失", path);
        var archive = JsonSerializer.Deserialize<ArchiveAlternateArtCatalog>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("画廊异画登记格式无效");
        var definitions = archive.Cards
            .Where(row => !row.Id.Equals("S02-05C1B", StringComparison.OrdinalIgnoreCase))
            .Select(row => OfficialAlternateArt(row.Id, row.BaseCardId,
                row.Products.Count > 0 ? row.Products : [row.Product],
                string.IsNullOrWhiteSpace(row.Rarity) ? [] : [row.Rarity], cards)).ToList();
        definitions.Add(OfficialAlternateArt("S02-05C1A", "S02-05C1", ["第2季|典藏版"], [], cards));
        var duplicateCodes = definitions.GroupBy(row => row.ArtCode, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
        if (duplicateCodes.Length > 0)
            throw new InvalidDataException($"画廊异画编号重复：{string.Join(", ", duplicateCodes)}");
        return definitions.OrderBy(row => row.ArtCode, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static L12OfficialAlternateArtDefinition OfficialAlternateArt(string cardImageId,
        string baseCardId, IReadOnlyList<string> productNames, IReadOnlyList<string> rarityCodes,
        IReadOnlyDictionary<string, L12CardDefinition> cards)
    {
        if (!cards.TryGetValue(baseCardId, out var baseCard))
            throw new InvalidDataException($"画廊异画 {cardImageId} 引用了不存在的原卡 {baseCardId}");
        return new L12OfficialAlternateArtDefinition($"catalog-alt:{cardImageId}", cardImageId,
            baseCardId, baseCard.NameZh, cardImageId,
            productNames.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.Ordinal).ToArray(),
            rarityCodes.Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    private sealed class ArchiveAlternateArtCatalog
    {
        public List<ArchiveAlternateArtRow> Cards { get; init; } = [];
    }

    private sealed class ArchiveAlternateArtRow
    {
        public string Id { get; init; } = string.Empty;
        public string BaseCardId { get; init; } = string.Empty;
        public string Product { get; init; } = string.Empty;
        public List<string> Products { get; init; } = [];
        public string Rarity { get; init; } = string.Empty;
    }

    private sealed class CardProductInclusionCatalog
    {
        public List<string> Products { get; init; } = [];
        public List<CardProductInclusionRow> Cards { get; init; } = [];
    }

    private sealed class CardProductInclusionRow
    {
        public string CardId { get; init; } = string.Empty;
        // Retain the same source without tightening the pre-existing loader:
        // absent/non-string metadata remains unconfigured for environment reads.
        public JsonElement CardPool { get; init; }
        public List<string> Products { get; init; } = [];
    }

    public L12PresetDeckDefinition DeckAt(int index)
        => PresetDecks[index % PresetDecks.Count];
}
