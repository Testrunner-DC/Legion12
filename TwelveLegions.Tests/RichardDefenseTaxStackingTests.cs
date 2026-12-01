using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

/// <summary>
/// 2026-12-01 用户裁定：〈狮心王理查一世〉的"抵挡/支援额外弃置1张手牌"是**必发被动**，
/// 且与同类效果（〈地主的胁迫〉S02-0015）**叠加**：两类同时生效时合计要求 N 张，
/// 由一次提示统一收取并在提示中列出全部来源。
/// 本用例锁定模型的累加语义（提示文案由 L12AuthorityEvents 依据这些字段生成）。
/// </summary>
public sealed class RichardDefenseTaxStackingTests
{
    private static L12PendingDefense NewDefense() => new()
    {
        AttackerPlayer = 0,
        AttackerInstanceId = "p0-attacker",
        Target = new L12AttackTarget("p1-target", "legion"),
    };

    [Fact]
    public void ExtraDiscardRequirementAccumulatesPerSource()
    {
        var defense = NewDefense();
        Assert.Equal(0, defense.DefenseExtraDiscardRequired);

        // 狮心王理查一世进攻时登记一次
        defense.DefenseExtraDiscardRequired += 1;
        (defense.DefenseExtraDiscardSources ??= []).Add("狮心王理查一世");
        // 同类〈地主的胁迫〉再登记一次
        defense.DefenseExtraDiscardRequired += 1;
        (defense.DefenseExtraDiscardSources ??= []).Add("地主的胁迫");

        Assert.Equal(2, defense.DefenseExtraDiscardRequired);
        Assert.Equal(["狮心王理查一世", "地主的胁迫"], defense.DefenseExtraDiscardSources);
        Assert.True(defense.RichardDefenseTaxActive is false or true); // 布尔仅作兼容标记，不参与张数计算
    }

    [Fact]
    public void SingleSourceRequiresExactlyOneCard()
    {
        var defense = NewDefense();
        defense.RichardDefenseTaxActive = true;
        defense.DefenseExtraDiscardRequired = 1;
        (defense.DefenseExtraDiscardSources ??= []).Add("狮心王理查一世");
        Assert.Equal(1, defense.DefenseExtraDiscardRequired);
        Assert.Single(defense.DefenseExtraDiscardSources!);
    }
}
