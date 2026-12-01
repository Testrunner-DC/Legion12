using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 2026-12-01：异画在演出层偶发闪现原画。根因是经效果工厂 `CreateCard`（而非 `CreatePlayerCard`）
/// 重建的卡实例没有携带异画 URL，而演出层直接渲染事件卡/快照卡的 imageUrl。
/// 修复放在快照边界（`ProjectTroopsCard` → `ApplyAlternateArtToProjection`），本用例锁定该行为：
/// 裸工厂创建的实例，只要尚未解析异画，投影时必须按所属玩家补上；已解析的保持原样。
/// </summary>
public sealed class EffectCreatedCardAlternateArtTests
{
    private const string CardId = "S01-0208";
    private const string AlternateArtUrl = "/cards/alternate/effect-created.png";

    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine NewGame()
    {
        var catalog = Catalog;
        var alternateArtUrls = new[]
        {
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [CardId] = AlternateArtUrl },
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase),
        };
        var deck = new L12PresetDeckDefinition
        {
            Name = "效果建卡异画",
            MasterId = "S01-01M1",
            CardIds = [],
            MoraleIds = [],
            SpecialIds = [],
        };
        return new L12GameEngine(catalog, "effect-created-alt-art", "EFFECTALT", 20261201,
            ["甲", "乙"], [deck, catalog.DeckAt(0)], skipPreparation: true,
            concealHiddenResponseAvailability: false, alternateArtUrls: alternateArtUrls);
    }

    [Fact]
    public void FactoryCreatedCardGetsTheOwnersAlternateArtInProjection()
    {
        var game = NewGame();
        var catalog = Catalog;
        Assert.Contains(CardId, catalog.Cards.Keys);

        // 走裸工厂：模拟效果代码重建卡实例（召唤、变身、复活、试炼注入等路径）。
        var create = typeof(L12GameEngine).GetMethod("CreateCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var instance = (L12CardInstance)create.Invoke(game, [CardId, "p0-effect-created"])!;
        instance.OwnerIndex = 0;
        Assert.Equal(catalog.Cards[CardId].ImageUrl, instance.ImageUrl);

        var project = typeof(L12GameEngine).GetMethod("ProjectTroopsCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var projected = (L12CardInstance)project.Invoke(game, [instance])!;
        Assert.Equal(AlternateArtUrl, projected.ImageUrl);
        // 投影不应污染原始实例，避免影响后续按实例身份做判定的逻辑。
        Assert.Equal(catalog.Cards[CardId].ImageUrl, instance.ImageUrl);
    }

    [Fact]
    public void AlreadyResolvedAlternateArtIsNotRewritten()
    {
        var game = NewGame();
        var create = typeof(L12GameEngine).GetMethod("CreateCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var instance = (L12CardInstance)create.Invoke(game, [CardId, "p0-appearance-copy"])!;
        instance.OwnerIndex = 0;
        // 外观序号副本走的是 cardId#n 键，投影必须原样保留而不是改写回基础异画。
        instance.ImageUrl = "/cards/alternate/appearance-2.png";

        var project = typeof(L12GameEngine).GetMethod("ProjectTroopsCard", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var projected = (L12CardInstance)project.Invoke(game, [instance])!;
        Assert.Equal("/cards/alternate/appearance-2.png", projected.ImageUrl);
    }
}
