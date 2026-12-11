using System.Linq;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 一次性"下次重置不能转为活跃"标记必须只消费一次：武则天/效果锁定的军团
/// 在下个对方重置阶段仍保持休整，不能被同一轮里的第二次判定清掉。
/// </summary>
public sealed class ResetLockRegressionTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12CardInstance Card(string cardId, string instanceId)
    {
        var definition = Catalog.Cards[cardId];
        return new L12CardInstance
        {
            InstanceId = instanceId, CardId = definition.Id, Name = definition.NameZh,
            CardType = definition.CardType, Faction = definition.Faction,
            Cost = definition.Cost ?? 0, BaseTroops = definition.Troops ?? 0,
            Troops = definition.Troops ?? 0, OwnerIndex = 1, SummonRound = -1,
        };
    }

    [Fact]
    public void LockedLegionStaysRestedThroughTheNextReset()
    {
        var game = new L12GameEngine(Catalog, "reset-lock", "RL", 9910, ["甲", "乙"],
            [Catalog.DeckAt(0), Catalog.DeckAt(0)], skipPreparation: true);
        game.State.ActivePlayer = 1;
        game.State.FirstPlayer = 0;
        game.State.Round = 2;
        game.State.TurnSerial = 3;
        game.State.Phase = L12Phase.Main;
        var owner = game.State.Players[1];
        owner.Field[0] = new L12CardInstance?[3];
        owner.Field[1] = new L12CardInstance?[3];
        var locked = Card("S01-0003", "lock-target");
        locked.Tapped = true;
        locked.CannotUntapAtNextReset = true;
        owner.Field[0][0] = locked;

        // 直接走权威重置：被锁定的军团必须保持休整，且标记被消费一次后清除。
        var method = typeof(L12GameEngine).GetMethod("Untap",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        Assert.NotNull(method);
        method.Invoke(game, [owner]);

        Assert.True(locked.Tapped, "被锁定的军团在下个重置阶段不能转为活跃");
        Assert.False(locked.CannotUntapAtNextReset, "锁定标记应已被消费一次");

        method.Invoke(game, [owner]);
        Assert.False(locked.Tapped, "锁定只生效一次，再下一次重置可以正常转活跃");
    }
}
