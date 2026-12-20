namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    // 同一效果要求双方各抽牌。保留双方实际抽到的牌，再统一判断是否败北。
    private bool DrawForBoth(L12StackItem item, int count, Action<int>? onSuccess = null)
        => DrawForBothInOrder(item, 0, count, count, onSuccess);

    private bool DrawForBothInOrder(L12StackItem item, int firstSeat, int firstCount,
        int secondCount, Action<int>? onSuccess = null)
    {
        if (State.Phase == L12Phase.GameOver) return false;
        bool DrawSeat(int seat, int count)
        {
            var result = PerformDraw(State.Players[seat], count, onSuccess is null, null, item);
            if (result.Success) onSuccess?.Invoke(seat);
            return result.Success;
        }

        var first = DrawSeat(firstSeat, firstCount);
        var second = DrawSeat(1 - firstSeat, secondCount);
        if (first && second) return true;
        item.Data["effectResultStatus"] = "failed";
        if (!first && !second)
            SetDraw($"〈{item.SourceName}〉双方均无法完成抽牌，平局", agreed: false, byRule: true);
        else
            SetWinner(first ? firstSeat : 1 - firstSeat, $"{item.SourceName}操作牌库时牌库为空");
        return false;
    }

    private bool CompleteLibrarySequence(L12PlayerState player, L12LibraryResult result,
        int requested, L12StackItem? origin, string source)
    {
        if (result.Success) return true;
        if (origin is not null) origin.Data["effectResultStatus"] = "failed";
        if (requested > 0) SetWinner(1 - player.PlayerIndex, $"{source}操作牌库时牌库为空");
        return false;
    }
}
