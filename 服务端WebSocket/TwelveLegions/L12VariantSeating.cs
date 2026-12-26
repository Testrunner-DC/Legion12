namespace TwelveLegions.Server;

internal sealed record L12VariantCardCount(string Name, int Copies);

internal sealed class L12VariantSeating
{
    private int _firstSeats, _secondSeats;
    private int[] _seats = Array.Empty<int>();
    private long _revision;

    public L12VariantSeating(string variantId)
    {
        var rule = L12VariantPolicy.For("friendly", variantId)
            ?? throw new ArgumentException("Unknown or standard variant.", nameof(variantId));
        _firstSeats = rule.FirstSeats;
        _secondSeats = rule.SecondSeats;
    }
    internal static L12VariantSeating InSeatOrder(string variantId)
    {
        var layout = new L12VariantSeating(variantId);
        layout._seats = Enumerable.Range(0, layout.Capacity).ToArray();
        layout._revision = layout.Capacity;
        return layout;
    }

    public int Capacity => _firstSeats + _secondSeats;
    public int Count => _seats.Length;
    public long Revision => _revision;
    public int SeatOf(int player) => player >= 0 && player < _seats.Length ? _seats[player] : -1;
    public int SideOf(int player) => player >= 0 && player < _seats.Length ? Side(_seats[player]) : -1;
    public int PlayerAt(int seat)
    {
        if (seat < 0 || seat >= Capacity) return -1;
        for (int i = 0; i < _seats.Length; i++)
            if (_seats[i] == seat) return i;
        return -1;
    }
    public int Join()
    {
        if (_seats.Length >= Capacity) return -1;
        int side = ChooseSide();
        int start = side == 0 ? 0 : _firstSeats;
        int end = side == 0 ? _firstSeats : Capacity;
        Array.Resize(ref _seats, _seats.Length + 1);
        _seats[^1] = FirstFree(_seats, _seats.Length - 1, start, end);
        _revision++;
        return _seats.Length - 1;
    }
    public bool Leave(int player)
    {
        if (player <= 0 || player >= _seats.Length) return false;
        for (int i = player + 1; i < _seats.Length; i++)
            _seats[i - 1] = _seats[i];
        Array.Resize(ref _seats, _seats.Length - 1);
        _revision++;
        return true;
    }
    public bool Move(int player, int seat, long expectedRevision)
    {
        if (expectedRevision != _revision) return false;
        if (player < 0 || player >= _seats.Length) return false;
        if (seat < 0 || seat >= Capacity) return false;
        if (_seats[player] == seat) return false;
        if (PlayerAt(seat) != -1) return false;
        _seats[player] = seat;
        _revision++;
        return true;
    }
    public bool TryResize(string variantId, long expectedRevision)
    {
        var rule = L12VariantPolicy.For("friendly", variantId);
        if (rule is null || expectedRevision != _revision) return false;
        if (rule.FirstSeats == _firstSeats && rule.SecondSeats == _secondSeats) return false;
        if (_seats.Length > rule.Players) return false;
        var next = new int[_seats.Length];
        var sideCount = new int[2];
        for (int p = 0; p < _seats.Length; p++)
        {
            int side = Side(_seats[p]);
            if (sideCount[side] >= (side == 0 ? rule.FirstSeats : rule.SecondSeats)) side = 1 - side;
            int start = side == 0 ? 0 : rule.FirstSeats;
            int end = side == 0 ? rule.FirstSeats : rule.FirstSeats + rule.SecondSeats;
            next[p] = _seats[p] >= start && _seats[p] < end && !Occupied(next, p, _seats[p])
                ? _seats[p] : FirstFree(next, p, start, end);
            sideCount[side]++;
        }
        _firstSeats = rule.FirstSeats;
        _secondSeats = rule.SecondSeats;
        _seats = next;
        _revision++;
        return true;
    }
    public int[] Seats()
    {
        var copy = new int[_seats.Length];
        Array.Copy(_seats, copy, _seats.Length);
        return copy;
    }
    internal static IReadOnlyList<L12VariantCardCount> Conflicts(IEnumerable<L12VariantCardCount> cards)
    {
        var totals = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var c in cards)
        {
            if (c.Copies < 0)
                throw new ArgumentOutOfRangeException(nameof(cards), "Copies must be non-negative.");
            if (!totals.TryGetValue(c.Name, out int total)) order.Add(c.Name);
            totals[c.Name] = checked(total + c.Copies);
        }
        var result = new List<L12VariantCardCount>();
        foreach (var name in order)
            if (totals[name] > 3) result.Add(new L12VariantCardCount(name, totals[name]));
        return result.OrderBy(x => x.Name, StringComparer.Ordinal).ToList();
    }

    private int Side(int seat) => seat < _firstSeats ? 0 : 1;
    private int SideCount(int side)
    {
        int count = 0;
        for (int i = 0; i < _seats.Length; i++)
            if (Side(_seats[i]) == side) count++;
        return count;
    }
    private int ChooseSide()
    {
        int side0 = SideCount(0), side1 = SideCount(1);
        if (side0 >= _firstSeats) return 1;
        if (side1 >= _secondSeats) return 0;
        return side0 <= side1 ? 0 : 1;
    }
    private static bool Occupied(int[] seats, int count, int seat)
    {
        for (int i = 0; i < count; i++)
            if (seats[i] == seat) return true;
        return false;
    }
    private static int FirstFree(int[] seats, int count, int start, int end)
    {
        for (int s = start; s < end; s++)
            if (!Occupied(seats, count, s)) return s;
        return -1;
    }
}
