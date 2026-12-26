namespace TwelveLegions.Server;

internal sealed class L12VariantDraft
{
    private readonly int _firstPicks;
    private readonly int _secondPicks;
    private readonly int _minRandom;
    private readonly int _maxRandom;
    private readonly bool _firstSideAlwaysStarts;
    private readonly bool _firstSideChoosesExtra;
    private readonly int _firstSide;
    private readonly int _secondSide;
    private readonly string[] _five;
    private readonly string _final;
    private readonly string[][] _candidates = new string[2][];
    private readonly string[]?[] _picked = new string[]?[2];
    private int? _randomCount;
    private string[]? _result;

    public L12VariantDraft(string variantId, int firstSide, string[] five, string final)
    {
        if (string.IsNullOrWhiteSpace(variantId))
            throw new ArgumentException("变体编号不能为空", nameof(variantId));
        var policy = L12VariantPolicy.For("friendly", variantId)
            ?? throw new ArgumentException("未知变体", nameof(variantId));
        _firstPicks = policy.FirstPicks;
        _secondPicks = policy.SecondPicks;
        _minRandom = policy.MinRandom;
        _maxRandom = policy.MaxRandom;
        _firstSideAlwaysStarts = policy.FirstSideAlwaysStarts;
        _firstSideChoosesExtra = policy.FirstSideChoosesExtra;

        if (firstSide is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(firstSide));
        if (_firstSideAlwaysStarts && firstSide != 0)
            throw new ArgumentException("主神模式先攻方必须为0", nameof(firstSide));
        if (five is null)
            throw new ArgumentNullException(nameof(five));
        if (five.Length != 5)
            throw new ArgumentException("必须恰好五张候选牌", nameof(five));
        if (string.IsNullOrWhiteSpace(final))
            throw new ArgumentException("最终天灾不能为空", nameof(final));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string card in five)
        {
            if (string.IsNullOrWhiteSpace(card))
                throw new ArgumentException("牌号不能为空", nameof(five));
            if (card == final)
                throw new ArgumentException("最终天灾不能与候选牌相同", nameof(final));
            if (!seen.Add(card))
                throw new ArgumentException("候选牌不能重复", nameof(five));
        }

        _five = (string[])five.Clone();
        _final = final;
        _firstSide = firstSide;
        _secondSide = 1 - firstSide;
        _candidates[_firstSide] = new[] { _five[0], _five[1], _five[2] };
        _candidates[_secondSide] = new[] { _five[3], _five[4] };
        if (!_firstSideChoosesExtra)
            _randomCount = _minRandom;
    }

    public int Need(int side)
    {
        RequireSide(side);
        return side == _firstSide ? _firstPicks : _secondPicks;
    }

    public string[] Candidates(int side)
    {
        RequireSide(side);
        return (string[])_candidates[side].Clone();
    }

    public bool Complete => _picked[0] is not null && _picked[1] is not null;

    public bool Pick(int side, IReadOnlyList<string> picks, bool? extra)
    {
        RequireSide(side);
        if (_picked[side] is not null)
            return false;
        if (picks is null || picks.Count != Need(side))
            return false;

        bool choosesExtra = _firstSideChoosesExtra && side == _firstSide;
        if (choosesExtra ? extra is null : extra is not null)
            return false;

        string[] candidates = _candidates[side];
        var chosen = new HashSet<string>(StringComparer.Ordinal);
        var copy = new string[picks.Count];
        for (int i = 0; i < picks.Count; i++)
        {
            string? card = picks[i];
            if (string.IsNullOrWhiteSpace(card))
                return false;
            if (Array.IndexOf(candidates, card) < 0 || !chosen.Add(card))
                return false;
            copy[i] = card;
        }

        if (choosesExtra)
            _randomCount = extra!.Value ? _maxRandom : _minRandom;
        _picked[side] = copy;
        return true;
    }

    public string[] Finish(Func<int, int> next)
    {
        if (_result is not null)
            return (string[])_result.Clone();
        if (!Complete || _randomCount is null)
            throw new InvalidOperationException("双方尚未完成选择");
        if (next is null)
            throw new ArgumentNullException(nameof(next));

        int randomCount = _randomCount.Value;
        var selected = new HashSet<string>(StringComparer.Ordinal);
        for (int side = 0; side < 2; side++)
            foreach (string card in _picked[side]!)
                selected.Add(card);

        var remaining = new List<string>(5 - selected.Count);
        foreach (string card in _five)
            if (!selected.Contains(card))
                remaining.Add(card);
        if (randomCount < 0 || randomCount > remaining.Count)
            throw new InvalidOperationException("随机牌数量超出范围");

        var extras = new List<string>(randomCount);
        int available = remaining.Count;
        for (int i = 0; i < randomCount; i++)
        {
            int j = i + Draw(next, available--);
            (remaining[i], remaining[j]) = (remaining[j], remaining[i]);
            extras.Add(remaining[i]);
        }

        var deck = new List<string>(selected.Count + randomCount);
        for (int side = 0; side < 2; side++)
            deck.AddRange(_picked[side]!);
        deck.AddRange(extras);
        for (int i = deck.Count - 1; i > 0; i--)
        {
            int j = Draw(next, i + 1);
            (deck[i], deck[j]) = (deck[j], deck[i]);
        }
        deck.Add(_final);
        _result = deck.ToArray();
        return (string[])_result.Clone();
    }

    private static int Draw(Func<int, int> next, int exclusiveMax)
    {
        int value = next(exclusiveMax);
        if (value < 0 || value >= exclusiveMax)
            throw new InvalidOperationException("随机回调返回值越界");
        return value;
    }

    private static void RequireSide(int side)
    {
        if (side is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(side));
    }
}
