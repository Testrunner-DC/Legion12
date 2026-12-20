namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    internal const string AgreedDrawConclusionKind = "agreed-draw";
    internal const string RuleDrawConclusionKind = "rule-draw";

    internal static bool IsRankedDrawConclusion(string? kind)
        => string.Equals(kind, AgreedDrawConclusionKind, StringComparison.OrdinalIgnoreCase)
            || string.Equals(kind, RuleDrawConclusionKind, StringComparison.OrdinalIgnoreCase);

    internal void ConcludeAgreedDrawByAuthority(string reason)
        => ConcludeDrawByAuthority(reason, agreed: true);

    internal void ConcludeInactivityDrawByAuthority(string reason)
        => ConcludeDrawByAuthority(reason, agreed: false);

    private void ConcludeDrawByAuthority(string reason, bool agreed)
    {
        if (State.Phase == L12Phase.GameOver) return;
        reason = string.IsNullOrWhiteSpace(reason)
            ? agreed ? "双方同意平局" : "对局超过40分钟无活动，按平局结束" : reason.Trim();
        SetDraw(reason, agreed, byRule: false);
        State.Revision++;
    }

    private void SetDraw(string reason, bool agreed, bool byRule)
    {
        if (State.Phase == L12Phase.GameOver) return;
        State.Winner = null;
        State.WinnerReason = reason;
        State.EndedByAgreedDraw = agreed;
        State.EndedByRuleDraw = byRule;
        CloseTerminalFlow();
        AddEvent("game-draw", null, reason);
    }
}
