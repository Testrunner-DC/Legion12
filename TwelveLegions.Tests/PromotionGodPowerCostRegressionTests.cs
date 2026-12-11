using System.Linq;
using System.Reflection;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 晋升登场"消耗并翻转N神力"必须与卡面一致：赫拉克勒斯/阿喀琉斯/埃涅阿斯为2，
/// 珀尔修斯/阿塔兰忒为1。判定依据是每张晋升卡自己的效果文本，而不是统一常量。
/// </summary>
public sealed class PromotionGodPowerCostRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static int Cost(string cardId)
    {
        var definition = Catalog.Cards[cardId];
        var card = new L12CardInstance
        {
            InstanceId = "cost-" + cardId, CardId = definition.Id, Name = definition.NameZh,
            CardType = definition.CardType, Faction = definition.Faction,
            Cost = definition.Cost ?? 0, BaseTroops = definition.Troops ?? 0,
            Troops = definition.Troops ?? 0, EffectText = definition.Effect,
        };
        var method = typeof(L12GameEngine).GetMethod("S2PromotionGodPowerCost",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        Assert.NotNull(method);
        return (int)method!.Invoke(null, [card])!;
    }

    [Theory]
    [InlineData("S02-0501", 2)]
    [InlineData("S02-0503", 2)]
    [InlineData("S02-0505", 1)]
    [InlineData("S02-0507", 1)]
    [InlineData("ST05-01", 2)]
    public void PromotionCostMatchesTheCardText(string cardId, int expected)
        => Assert.Equal(expected, Cost(cardId));
}
