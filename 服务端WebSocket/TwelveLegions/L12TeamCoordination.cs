namespace TwelveLegions.Server;

internal sealed record L12TeamNotice(int Sender, string Code, DateTimeOffset Until);

internal sealed class L12TeamCoordination
{
    private static readonly TimeSpan ActionWindow = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan OfferWindow = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan NoticeWindow = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SignalInterval = TimeSpan.FromMilliseconds(800);
    private static readonly HashSet<string> SignalCodes = new(StringComparer.Ordinal)
    {
        "signal:wait", "signal:go", "signal:defend", "signal:pass", "signal:thanks"
    };

    private readonly int _first;
    private readonly int _second;
    private readonly DateTimeOffset?[] _lastSignal = new DateTimeOffset?[4];
    private long _revision;
    private int? _owner;
    private DateTimeOffset? _ownerUntil;
    private int? _offerBy;
    private DateTimeOffset? _offerUntil;
    private int? _confirmedBy;
    private L12TeamNotice? _notice;

    public L12TeamCoordination(int first, int second)
    {
        if (first is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(first));
        if (second is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(second));
        if (first == second) throw new ArgumentException("队友索引必须不同", nameof(second));
        _first = first;
        _second = second;
    }

    public long Revision => _revision;
    public int? Owner => _owner;
    public int? OfferBy => _offerBy;
    public int? ConfirmedBy => _confirmedBy;
    public L12TeamNotice? Notice => _notice;
    public DateTimeOffset? OwnerUntil => _ownerUntil;
    public DateTimeOffset? OfferUntil => _offerUntil;

    public void Expire(DateTimeOffset now)
    {
        bool concurrencyChanged = false;
        if (_owner is not null && _ownerUntil is not null && now >= _ownerUntil.Value)
        {
            _owner = null;
            _ownerUntil = null;
            concurrencyChanged = true;
        }
        if (_offerBy is not null && _offerUntil is not null && now >= _offerUntil.Value)
        {
            _offerBy = null;
            _offerUntil = null;
            concurrencyChanged = true;
        }
        if (_notice is not null && now >= _notice.Until)
            _notice = null;
        if (concurrencyChanged)
            _revision++;
    }

    public bool Allows(int player, DateTimeOffset now)
    {
        Expire(now);
        return IsMember(player) && (_owner is null || _owner == player);
    }

    public void Disconnect(int player)
    {
        if (!IsMember(player))
            return;
        bool changed = false;
        if (_owner == player)
        {
            _owner = null;
            _ownerUntil = null;
            changed = true;
        }
        if (_offerBy is not null)
        {
            _offerBy = null;
            _offerUntil = null;
            changed = true;
        }
        if (changed)
            _revision++;
    }

    public void Release()
    {
        if (_owner is null)
            return;
        _owner = null;
        _ownerUntil = null;
        _revision++;
    }

    public int? TakeConfirmation()
    {
        int? confirmed = _confirmedBy;
        if (confirmed is null)
            return null;
        _confirmedBy = null;
        _revision++;
        return confirmed;
    }

    public string? Apply(int player, string operation, long expectedRevision, DateTimeOffset now)
    {
        Expire(now);
        if (expectedRevision != _revision)
            return "版本已过期";
        if (!IsMember(player))
            return "非本队成员";
        if (operation is null)
            return "不支持的操作";
        if (operation.StartsWith("signal:", StringComparison.Ordinal))
        {
            if (!SignalCodes.Contains(operation))
                return "不支持的操作";
            return SendSignal(player, operation, now);
        }

        switch (operation)
        {
            case "claim":
                if (_owner is not null)
                    return _owner == player ? "已获得行动权" : "队友正在行动";
                _owner = player;
                _ownerUntil = now + ActionWindow;
                _revision++;
                return null;
            case "free":
                if (_owner != player)
                    return "未持有行动";
                _owner = null;
                _ownerUntil = null;
                _revision++;
                return null;
            case "offer":
                if (_confirmedBy is not null)
                    return "已有待处理投降";
                if (_offerBy is not null)
                    return "已有未决提议";
                _offerBy = player;
                _offerUntil = now + OfferWindow;
                _revision++;
                return null;
            case "accept":
            case "decline":
                if (_offerBy is null)
                    return "没有未决提议";
                if (_offerBy == player)
                    return "只有另一队友可以处理";
                if (operation == "accept")
                {
                    _confirmedBy = _offerBy;
                    _offerBy = null;
                    _offerUntil = null;
                    _owner = null;
                    _ownerUntil = null;
                    _revision++;
                    return null;
                }
                _offerBy = null;
                _offerUntil = null;
                _revision++;
                return null;
            default:
                return "不支持的操作";
        }
    }

    private string? SendSignal(int player, string operation, DateTimeOffset now)
    {
        DateTimeOffset? last = _lastSignal[player];
        if (last is not null && now - last.Value < SignalInterval)
            return "发送过于频繁";
        _lastSignal[player] = now;
        _notice = new L12TeamNotice(player, operation, now + NoticeWindow);
        return null;
    }

    private bool IsMember(int player) => player == _first || player == _second;
}
