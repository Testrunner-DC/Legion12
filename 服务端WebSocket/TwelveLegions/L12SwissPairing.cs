namespace TwelveLegions.Server;

public sealed partial class L12PlatformStore
{
    private TournamentRoundRow CreateSwissRound(TournamentRow tournament, int number)
    {
        var active = tournament.Participants.Where(item => !item.Dropped && !item.Removed && !item.Waitlisted
                && item.TournamentCheckedInAt is not null && !item.Eliminated)
            .OrderBy(item => item.Seed).ThenBy(item => item.AccountId, StringComparer.Ordinal).ToArray();
        if (active.Length < 2) throw new ArgumentException("至少需要两名未退赛选手");

        var roster = active.ToDictionary(p => p.AccountId, StringComparer.Ordinal);
        var standings = number == 1
            ? active.Select(p => new TournamentStandingRow { AccountId = p.AccountId }).ToArray()
            : ComputeStandings(tournament, number - 1).Where(p => roster.ContainsKey(p.AccountId))
                .OrderBy(p => p.Rank).ToArray();
        var index = standings.Select((p, i) => (p.AccountId, i))
            .ToDictionary(p => p.AccountId, p => p.i, StringComparer.Ordinal);
        var entries = standings.Select(p => new L12SwissPairing.Seat(p.Wins,
            tournament.SwissRankingVersion is null ? p.OpponentScore : -p.Rank, p.Byes > 0)).ToArray();
        var played = new List<(int, int)>();
        foreach (var round in tournament.Rounds.Where(r => r.Stage == "swiss"))
        foreach (var match in round.Matches)
            if (match.PlayerBAccountId is { } b && index.TryGetValue(match.PlayerAAccountId, out var i)
                && index.TryGetValue(b, out var j)) played.Add((i, j));

        var canWiden = tournament.SwissPairingVersion == 1 && tournament.Format is "swiss" or "swiss-cut";
        var draw = L12SwissPairing.Solve(entries, played, canWiden)
            ?? throw new L12TournamentPairingException("无法生成不重复交手的完整配对；本轮未创建",
                noMatching: canWiden);

        // Create rooms and record the exceptional limit only after the whole draw is known.
        var next = new TournamentRoundRow { Number = number, Stage = "swiss" };
        if (draw.WinGap > 1)
        {
            next.PairingWinGap = draw.WinGap;
            next.PairingReason = "win-gap";
        }
        TournamentParticipantRow Player(int seat) => roster[standings[seat].AccountId];
        foreach (var (a, b) in draw.Pairs)
            next.Matches.Add(NewTournamentMatch(tournament, Player(a), Player(b), next.Matches.Count + 1, []));
        if (draw.Bye is { } bye)
        {
            var match = NewTournamentMatch(tournament, Player(bye), null, next.Matches.Count + 1, []);
            match.Events.Add(NewMatchEvent("bye", "bye", null, "system", "按最低排名且优先无轮空记录的确定性规则轮空"));
            next.Matches.Add(match);
        }
        return next;
    }
}

// Vertices follow the official standings, so no account or registration order is used as a new tie-breaker.
internal sealed class L12SwissPairing
{
    internal readonly record struct Seat(int Wins, int OpponentScore, bool HadBye = false);
    internal sealed record Draw(int WinGap, (int A, int B)[] Pairs, int? Bye);

    private readonly int _count;
    private readonly int[][] _neighbors;
    private readonly int[,] _gap;
    private readonly int[] _order;
    private readonly int[] _mate;
    private readonly bool[] _fixed;
    private readonly int[] _parent;
    private readonly int[] _base;
    private readonly int[] _queue;
    private readonly bool[] _outer;
    private readonly bool[] _ancestors;
    private readonly bool[] _cycle;
    private int _work;
    private int _limit;

    internal static Draw? Solve(Seat[] players, IReadOnlyList<(int A, int B)> played,
        bool canWiden, int workLimit = 12_000_000)
    {
        if (players.Length is < 2 or > 256) throw new ArgumentOutOfRangeException(nameof(players));
        var graph = new L12SwissPairing(players, played, workLimit);
        int maxGap = canWiden ? Math.Max(1, players.Max(p => p.Wins) - players.Min(p => p.Wins)) : 1;
        for (int gap = 1; gap <= maxGap; gap++)
            if (graph.Match(gap)) return graph.FreezeDraw(players.Length);
        return null;
    }

    private L12SwissPairing(Seat[] players, IReadOnlyList<(int A, int B)> played, int workLimit)
    {
        _work = workLimit;
        var n = players.Length;
        _count = n + n % 2;
        _neighbors = new int[_count][];
        _gap = new int[_count, _count];
        _mate = new int[_count];
        _fixed = new bool[_count];
        _parent = new int[_count];
        _base = new int[_count];
        _queue = new int[_count];
        _outer = new bool[_count];
        _ancestors = new bool[_count];
        _cycle = new bool[_count];

        // A single extra vertex lets one search consider every possible bye at the current limit.
        // Fix it first, preserving the existing preference for no previous bye, then lower rank.
        var ranked = Enumerable.Range(0, n).ToArray();
        _order = n == _count ? ranked : [n, .. ranked];
        if (n != _count)
            _neighbors[n] = ranked.OrderBy(i => players[i].HadBye).ThenByDescending(i => i).ToArray();
        var blocked = new bool[n, n];
        foreach (var (a, b) in played) blocked[a, b] = blocked[b, a] = true;
        for (var i = 0; i < n; i++)
        {
            var wins = players[i].Wins;
            for (var j = 0; j < n; j++) _gap[i, j] = Math.Abs(wins - players[j].Wins);
            var candidates = ranked.Where(j => j != i && !blocked[i, j])
                .OrderBy(j => _gap[i, j])
                .ThenByDescending(j => players[j].Wins < wins ? players[j].OpponentScore : int.MinValue)
                .ThenBy(j => j);
            _neighbors[i] = n == _count ? candidates.ToArray() : [.. candidates, n];
        }
    }

    // Bound work across all limits and preference tests while the platform gate is held.
    // A deterministic exhaustion never returns null (the proof required for early closure).
    private void Charge(int steps)
    {
        if (_work < steps)
            throw new L12TournamentPairingException("配对计算超时，本轮未创建，请重试或联系主办者复核");
        _work -= steps;
    }

    private bool Match(int limit)
    {
        _limit = limit;
        Array.Fill(_mate, -1);
        foreach (var a in _order)
        {
            if (_mate[a] >= 0) continue;
            Charge(_neighbors[a].Length + 1);
            foreach (var b in _neighbors[a])
            {
                if (_gap[a, b] > limit || _mate[b] >= 0) continue;
                _mate[a] = b;
                _mate[b] = a;
                break;
            }
        }
        // If a perfect matching exists, its symmetric difference with any current matching
        // contains an augmenting path from every exposed vertex.
        foreach (var a in _order)
            if (_mate[a] < 0 && !Augment(a)) return false;
        return true;
    }

    private Draw FreezeDraw(int playerCount)
    {
        // Recover the first feasible choice in the old depth-first preference order. Forcing
        // a different edge leaves only two exposed partners, so a single repair search suffices.
        var pairs = new List<(int, int)>(playerCount / 2);
        int? bye = null;
        foreach (var a in _order)
        {
            if (_fixed[a]) continue;
            Charge(_neighbors[a].Length + 1);
            _fixed[a] = true;
            foreach (var b in _neighbors[a])
            {
                if (_fixed[b] || _gap[a, b] > _limit) continue;
                _fixed[b] = true;
                if (_mate[a] != b)
                {
                    var x = _mate[a];
                    var y = _mate[b];
                    _mate[x] = _mate[y] = -1;
                    if (!Augment(x))
                    {
                        _mate[x] = a;
                        _mate[y] = b;
                        _fixed[b] = false;
                        continue;
                    }
                    _mate[a] = b;
                    _mate[b] = a;
                }
                if (a == playerCount) bye = b;
                else pairs.Add((a, b));
                break;
            }
        }
        if (pairs.Count * 2 + (bye.HasValue ? 1 : 0) != playerCount)
            throw new InvalidOperationException("配对结果不完整，本轮未创建");
        return new Draw(_limit, pairs.ToArray(), bye);
    }

    // Edmonds' alternating forest on the remaining general graph. An edge joining two outer
    // vertices in this tree closes an odd cycle. Contract it and retain the route for expansion.
    private bool Augment(int root)
    {
        Charge(_count);
        Array.Fill(_parent, -1);
        Array.Clear(_outer);
        for (var i = 0; i < _count; i++) _base[i] = i;
        _outer[root] = true;
        _queue[0] = root;
        int end = 1;
        for (var pos = 0; pos < end; pos++)
        {
            var a = _queue[pos];
            Charge(_neighbors[a].Length);
            foreach (var b in _neighbors[a])
            {
                if (_fixed[b] || _gap[a, b] > _limit || _base[a] == _base[b] || _mate[a] == b) continue;
                if (_outer[b])
                {
                    var common = CommonBase(a, b);
                    Array.Clear(_cycle);
                    TraceCycle(a, b, common);
                    TraceCycle(b, a, common);
                    for (var v = 0; v < _count; v++)
                    {
                        if (!_cycle[_base[v]]) continue;
                        _base[v] = common;
                        if (_outer[v]) continue;
                        _outer[v] = true;
                        _queue[end++] = v;
                    }
                }
                else if (_parent[b] < 0)
                {
                    _parent[b] = a;
                    if (_mate[b] < 0)
                    {
                        FlipPath(b);
                        return true;
                    }
                    _outer[_mate[b]] = true;
                    _queue[end++] = _mate[b];
                }
            }
        }
        return false;
    }

    private int CommonBase(int a, int b)
    {
        Charge(5 * _count);
        Array.Clear(_ancestors);
        for (a = _base[a]; ; a = _base[_parent[_mate[a]]])
        {
            _ancestors[a] = true;
            if (_mate[a] < 0) break;
        }
        b = _base[b];
        while (!_ancestors[b]) b = _base[_parent[_mate[b]]];
        return b;
    }

    private void TraceCycle(int a, int child, int common)
    {
        while (_base[a] != common)
        {
            _cycle[_base[a]] = _cycle[_base[_mate[a]]] = true;
            _parent[a] = child;
            child = _mate[a];
            a = _parent[child];
        }
    }

    private void FlipPath(int b)
    {
        while (b >= 0)
        {
            var a = _parent[b];
            var next = _mate[a];
            _mate[a] = b;
            _mate[b] = a;
            b = next;
        }
    }
}
