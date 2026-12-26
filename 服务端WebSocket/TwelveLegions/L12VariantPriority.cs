using System.Text.Json.Serialization;

namespace TwelveLegions.Server;
public sealed class L12VariantPriority
{
    private int[] _seatSides = [];

    [JsonInclude] public int[] SeatSides
    {
        get => (int[])_seatSides.Clone();
        private set => _seatSides = value is null ? throw new ArgumentNullException(nameof(value)) : (int[])value.Clone();
    }
    [JsonInclude] public int FirstSide { get; private set; }
    [JsonInclude] public int CurrentSide { get; private set; }
    [JsonInclude] public long Revision { get; private set; }
    [JsonInclude] public bool Complete { get; private set; }
    [JsonInclude] public int PassedMask { get; private set; }

    [JsonConstructor]
    public L12VariantPriority(int[] seatSides, int firstSide)
    {
        Validate(seatSides, firstSide);
        _seatSides = (int[])seatSides.Clone();
        FirstSide = firstSide;
        CurrentSide = firstSide;
    }
    internal bool CanAct(int player) => !Complete && InRange(player) && _seatSides[player] == CurrentSide && !IsPassed(player);
    internal bool Pass(int player, long revision)
    {
        if (!CanAct(player) || revision != Revision) return false;
        PassedMask |= 1 << player;
        Revision++;
        if (!SidePassed(CurrentSide)) return true;
        CurrentSide = 1 - CurrentSide;
        if (AllPassed()) Complete = true;
        return true;
    }
    internal bool Respond(int player, long revision)
    {
        if (!CanAct(player) || revision != Revision) return false;
        PassedMask = 0;
        CurrentSide = 1 - CurrentSide;
        Revision++;
        return true;
    }
    internal bool MayChoose(int player, int? requiredPlayer) => InRange(player) && (requiredPlayer is null || (InRange(requiredPlayer.Value) && player == requiredPlayer.Value));
    private bool InRange(int player) => (uint)player < (uint)_seatSides.Length;
    private bool IsPassed(int player) => (PassedMask & (1 << player)) != 0;
    private bool AllPassed() => PassedMask == (1 << _seatSides.Length) - 1;
    private bool SidePassed(int side)
    {
        for (int i = 0; i < _seatSides.Length; i++)
            if (_seatSides[i] == side && !IsPassed(i)) return false;
        return true;
    }
    private static void Validate(int[] seatSides, int firstSide)
    {
        ArgumentNullException.ThrowIfNull(seatSides);
        if (firstSide is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(firstSide));
        if (seatSides is not ([0, 1] or [0, 0, 1, 1] or [0, 1, 1]))
            throw new ArgumentException("Unsupported seat layout.", nameof(seatSides));
    }
}
