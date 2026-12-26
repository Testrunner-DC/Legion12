namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private const string VariantFinalDisasterId = "S01-DS10";

    private void BeginVariantDisasters()
    {
        var setup = State.Variant
            ?? throw new InvalidOperationException("当前对局未启用玩法变体");
        var rule = L12VariantPolicy.For("friendly", setup.VariantId)
            ?? throw new InvalidOperationException($"未知玩法变体：{setup.VariantId}");

        var candidates = State.DisasterPool
            .Where(card => card.CardId != VariantFinalDisasterId)
            .GroupBy(card => card.CardId, StringComparer.Ordinal)
            .Select(group => group.First())
            .ToList();
        if (candidates.Count < 5)
        {
            throw new InvalidOperationException(
                $"变体天灾候选牌不足：需要 5 张不同的非最终天灾，当前只有 {candidates.Count} 张");
        }

        Shuffle(candidates);
        string[] five = candidates.Take(5).Select(card => card.CardId).ToArray();
        int firstSide = VariantDisasterFirstSide(setup, rule);
        var draft = new L12VariantDraft(setup.VariantId, firstSide, five, VariantFinalDisasterId);

        setup.Candidates = five;
        setup.FirstPicks = Array.Empty<string>();
        setup.SecondPicks = Array.Empty<string>();
        setup.RandomExtra = null;

        State.Phase = L12Phase.DisasterPreparation;

        if (rule.FirstSideChoosesExtra)
        {
            int playerIndex = VariantDisasterRepresentative(firstSide);
            CreatePrompt(playerIndex, "optional",
                "主神是否增加随机一张天灾？", new[] { "yes", "no" }, 1, 1,
                "variant-extra", isPrivate: true);
            return;
        }

        PromptVariantDisasterPick(draft, firstSide, firstSide);
    }

    private void ResolveVariantDisaster(L12Prompt prompt, List<string> chosen)
    {
        if (prompt is null) throw new ArgumentNullException(nameof(prompt));
        if (chosen is null) throw new ArgumentNullException(nameof(chosen));

        var setup = State.Variant
            ?? throw new InvalidOperationException("当前对局未启用玩法变体");
        var rule = L12VariantPolicy.For("friendly", setup.VariantId)
            ?? throw new InvalidOperationException($"未知玩法变体：{setup.VariantId}");
        int firstSide = VariantDisasterFirstSide(setup, rule);
        int secondSide = 1 - firstSide;

        if (setup.Candidates is null || setup.Candidates.Length != 5)
            throw new InvalidOperationException("变体天灾候选牌状态无效");

        var draft = new L12VariantDraft(setup.VariantId, firstSide, setup.Candidates, VariantFinalDisasterId);
        string[] firstPicks = setup.FirstPicks ?? Array.Empty<string>();
        string[] secondPicks = setup.SecondPicks ?? Array.Empty<string>();
        if (firstPicks.Length > 0)
        {
            bool? extra = rule.FirstSideChoosesExtra ? setup.RandomExtra : null;
            if (!draft.Pick(firstSide, firstPicks, extra))
                throw new InvalidOperationException("变体先手天灾未决状态无效");
        }
        if (secondPicks.Length > 0)
        {
            if (!draft.Pick(secondSide, secondPicks, null))
                throw new InvalidOperationException("变体后手天灾未决状态无效");
        }

        if (prompt.Continuation == "variant-extra")
        {
            if (!rule.FirstSideChoosesExtra)
                throw new InvalidOperationException("当前变体不需要选择随机天灾");
            if (setup.RandomExtra is not null)
                throw new InvalidOperationException("随机天灾选择已经完成");
            int side = VariantDisasterSideOfPlayer(prompt.PlayerIndex);
            if (side != firstSide)
                throw new InvalidOperationException("只有先手方可以决定是否增加随机天灾");
            if (chosen.Count != 1)
                throw new InvalidOperationException("是否增加随机天灾的选择无效");
            bool extra = chosen[0] switch
            {
                "yes" => true,
                "no" => false,
                _ => throw new InvalidOperationException("是否增加随机天灾的选择无效")
            };
            setup.RandomExtra = extra;
            PromptVariantDisasterPick(draft, firstSide, firstSide);
            return;
        }

        if (prompt.Continuation != "variant-pick")
            throw new InvalidOperationException($"未知变体天灾续接类型：{prompt.Continuation}");

        int pickSide = VariantDisasterSideOfPlayer(prompt.PlayerIndex);
        if (rule.FirstSideChoosesExtra && pickSide == firstSide && setup.RandomExtra is null)
            throw new InvalidOperationException("先手方尚未决定是否增加随机天灾");
        if (pickSide == firstSide && firstPicks.Length > 0)
            throw new InvalidOperationException("先手方已经完成天灾选择");
        if (pickSide == secondSide && secondPicks.Length > 0)
            throw new InvalidOperationException("后手方已经完成天灾选择");
        if (pickSide == secondSide && firstPicks.Length == 0)
            throw new InvalidOperationException("先手方尚未完成天灾选择");

        var chosenIds = new List<string>(chosen.Count);
        foreach (string instanceId in chosen)
        {
            var card = State.DisasterPool.FirstOrDefault(item => item.InstanceId == instanceId)
                ?? throw new InvalidOperationException("所选天灾不在候选牌池中");
            chosenIds.Add(card.CardId);
        }

        bool? extraChoice = rule.FirstSideChoosesExtra && pickSide == firstSide ? setup.RandomExtra : null;
        if (!draft.Pick(pickSide, chosenIds, extraChoice))
            throw new InvalidOperationException("变体天灾选择无效或重复");

        if (pickSide == firstSide)
            setup.FirstPicks = chosenIds.ToArray();
        else
            setup.SecondPicks = chosenIds.ToArray();

        if (!draft.Complete)
        {
            if (pickSide == firstSide)
            {
                PromptVariantDisasterPick(draft, secondSide, firstSide);
                return;
            }
            throw new InvalidOperationException("无法确定下一位选择天灾的玩家");
        }

        FinishVariantDisasters(draft);
    }

    private void PromptVariantDisasterPick(L12VariantDraft draft, int side, int firstSide)
    {
        string[] candidateIds = draft.Candidates(side);
        var choices = new List<string>(candidateIds.Length);
        foreach (string cardId in candidateIds)
        {
            var card = State.DisasterPool.FirstOrDefault(item => item.CardId == cardId)
                ?? throw new InvalidOperationException($"找不到变体天灾候选牌：{cardId}");
            choices.Add(card.InstanceId);
        }

        int need = draft.Need(side);
        int playerIndex = VariantDisasterRepresentative(side);
        string role = side == firstSide ? "先手" : "后手";
        string text = $"{role}玩家从 {choices.Count} 张候选天灾中选择 {need} 张";
        CreatePrompt(playerIndex, "disaster-pick", text, choices, need, need,
            "variant-pick", isPrivate: true);
    }

    private void FinishVariantDisasters(L12VariantDraft draft)
    {
        string[] deckOrder = draft.Finish(max => _random.Next(max));
        State.DisasterDeck.Clear();
        foreach (string cardId in deckOrder)
        {
            if (cardId == VariantFinalDisasterId)
            {
                State.DisasterDeck.Add(CreateCard("S01-DS10", "disaster-final"));
                continue;
            }
            var card = State.DisasterPool.FirstOrDefault(item => item.CardId == cardId)
                ?? throw new InvalidOperationException($"找不到已选天灾牌：{cardId}");
            State.DisasterDeck.Add(card);
        }

        AddEvent("shuffle", null, "变体模式洗切双方选定的天灾，〈湮灭〉固定置于最底部");
        State.DisasterPool.Clear();
        var setup = State.Variant!;
        setup.Candidates = setup.FirstPicks = setup.SecondPicks = [];
        setup.RandomExtra = null;
        PrepareAfterDisasterSelection(
            $"本局 {State.DisasterDeck.Count} 张天灾牌库已组成，〈湮灭〉位于牌库底部");
    }

    private int VariantDisasterFirstSide(L12VariantSetup setup, L12VariantRule rule)
    {
        if (rule.FirstSideAlwaysStarts)
            return 0;
        if (setup.SeatSides is null
            || State.FirstPlayer < 0
            || State.FirstPlayer >= setup.SeatSides.Length)
        {
            throw new InvalidOperationException("先攻代表逻辑席无效");
        }
        int side = setup.SeatSides[State.FirstPlayer];
        if (side is not (0 or 1))
            throw new InvalidOperationException("先攻代表逻辑席的阵营无效");
        return side;
    }

    private int VariantDisasterRepresentative(int side)
    {
        var setup = State.Variant
            ?? throw new InvalidOperationException("当前对局未启用玩法变体");
        if (setup.SeatSides is null || side is not (0 or 1))
            throw new InvalidOperationException("变体席位配置无效");
        for (int i = 0; i < setup.SeatSides.Length; i++)
        {
            if (setup.SeatSides[i] == side)
                return i;
        }
        throw new InvalidOperationException($"找不到阵营 {side} 的代表席位");
    }

    private int VariantDisasterSideOfPlayer(int playerIndex)
    {
        var setup = State.Variant
            ?? throw new InvalidOperationException("当前对局未启用玩法变体");
        if (setup.SeatSides is null
            || playerIndex < 0
            || playerIndex >= setup.SeatSides.Length)
        {
            throw new InvalidOperationException("玩家席位无效");
        }
        int side = setup.SeatSides[playerIndex];
        if (side is not (0 or 1))
            throw new InvalidOperationException("玩家阵营无效");
        return side;
    }
}
