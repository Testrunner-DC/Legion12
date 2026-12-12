using System.Collections;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;
using Xunit.Abstractions;
using static TwelveLegions.Server.L12SwissPairing;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class TournamentSwissPairingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(4, 3, 16, 8)]
    [InlineData(6, 3, 64, 0)]
    [InlineData(8, 3, 256, 0)]
    [InlineData(8, 4, 4096, 512)]
    public void ReplayE2ThroughActualStandingsAndRoundBuilder(int size, int target, int branches, int blocked)
    {
        // The E2 sample enumerates all A/B decisions. Use the actual standing and pairing methods,
        // but keep these synthetic branches outside the database and the command log.
        var temp = Directory.CreateTempSubdirectory("t07-");
        try
        {
            var store = new L12PlatformStore(Path.Combine(temp.FullName, "platform.json"));
            var builder = typeof(L12PlatformStore).GetMethod("CreateSwissRound",
                BindingFlags.Instance | BindingFlags.NonPublic)!;
            var rowType = builder.GetParameters()[0].ParameterType;
            var row = JsonSerializer.Deserialize(JsonSerializer.Serialize(new
            {
                Format = "swiss", SwissRounds = target,
                Participants = Enumerable.Range(1, size).Select(seed => new
                {
                    Seed = seed, AccountId = $"P{seed}", TournamentCheckedInAt = DateTimeOffset.UnixEpoch
                })
            }), rowType)!;
            var version = rowType.GetProperty("SwissPairingVersion")!;
            var rounds = (IList)rowType.GetProperty("Rounds")!.GetValue(row)!;
            var roundType = builder.ReturnType;
            var matches = roundType.GetProperty("Matches")!;
            var tableType = matches.PropertyType.GetGenericArguments()[0];
            var sideA = tableType.GetProperty("PlayerAAccountId")!;
            var sideB = tableType.GetProperty("PlayerBAccountId")!;
            var decision = tableType.GetProperty("Result")!;
            var state = tableType.GetProperty("Status")!;
            var stage = roundType.GetProperty("Status")!;
            var gap = roundType.GetProperty("PairingWinGap")!;
            var reason = roundType.GetProperty("PairingReason")!;
            var covered = 0;
            var wider = 0;
            var limits = new SortedDictionary<int, int>();

            object? Build(int number, int? policy)
            {
                version.SetValue(row, policy);
                try { return builder.Invoke(store, [row, number]); }
                catch (TargetInvocationException e) when (policy is null &&
                    e.InnerException is L12TournamentPairingException { NoMatching: false } failure &&
                    failure.Message.Contains("无法生成不重复交手的完整配对"))
                {
                    return null;
                }
            }

            (string A, string B)[] Pairs(object round) => ((IList)matches.GetValue(round)!).Cast<object>()
                .Select(t => ((string)sideA.GetValue(t)!, (string)sideB.GetValue(t)!)).ToArray();

            void Explore(int number)
            {
                var strict = Build(number, null);
                var current = Build(number, 1)!;
                var pairs = Pairs(current);
                Assert.Equal(size, pairs.SelectMany(p => new[] { p.A, p.B }).Distinct().Count());
                var prior = rounds.Cast<object>().SelectMany(Pairs).ToHashSet();
                Assert.All(pairs, p => Assert.False(prior.Contains(p) || prior.Contains((p.B, p.A))));
                if (strict is not null)
                {
                    Assert.Equal(Pairs(strict), pairs);
                    Assert.Null(gap.GetValue(current));
                    Assert.Null(reason.GetValue(current));
                }
                else
                {
                    Assert.Equal(target, number);
                    var limit = Assert.IsType<int>(gap.GetValue(current));
                    Assert.InRange(limit, 2, number - 1);
                    Assert.Equal("win-gap", reason.GetValue(current));
                    limits[limit] = limits.GetValueOrDefault(limit) + 1;
                    wider++;
                }
                if (number == target)
                {
                    covered++;
                    return;
                }
                stage.SetValue(current, "completed");
                var tables = (IList)matches.GetValue(current)!;
                rounds.Add(current);
                for (var mask = 0; mask < 1 << tables.Count; mask++)
                {
                    for (var i = 0; i < tables.Count; i++)
                    {
                        state.SetValue(tables[i], "completed");
                        decision.SetValue(tables[i], (mask & (1 << i)) == 0 ? "player-a" : "player-b");
                    }
                    Explore(number + 1);
                }
                rounds.RemoveAt(rounds.Count - 1);
            }

            Explore(1);
            Assert.Equal(branches, covered);
            Assert.Equal(blocked, wider);
            output.WriteLine($"T07 E2 size={size} round={target} cases={covered} strictBlocked={wider} " +
                $"remainingBlocked=0 widened={JsonSerializer.Serialize(limits)}");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            temp.Delete(true);
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    public void EverySmallGraphAgreesWithIndependentBacktrackingOracle(int size)
    {
        // Every possible edge subset, including disconnected odd cycles and dead-end greedy picks.
        Seat[] seats = size == 5
            ? [new(3, 1), new(2, 1, true), new(1, 7), new(1, 8), new(0, 9)]
            : Enumerable.Repeat(new Seat(1, 0), size).ToArray();
        var edgeCount = size * (size - 1) / 2;
        var blocked = new bool[size, size];
        for (int mask = 0; mask < 1 << edgeCount; mask++)
        {
            int bit = 0;
            var history = new List<(int, int)>();
            for (int a = 0; a < size; a++)
            for (int b = a + 1; b < size; b++)
            {
                blocked[a, b] = blocked[b, a] = (mask & (1 << bit++)) != 0;
                if (blocked[a, b]) history.Add((a, b));
            }
            var expected = Oracle(seats, blocked);
            var actual = Solve(seats, history, canWiden: true);
            if (expected is null) Assert.Null(actual);
            else
            {
                Assert.NotNull(actual);
                Assert.Equal(expected.WinGap, actual.WinGap);
                Assert.Equal(expected.Bye, actual.Bye);
                Assert.Equal(expected.Pairs, actual.Pairs);
            }
        }
        output.WriteLine($"T07 oracle size={size} graphs={1 << edgeCount}");
    }

    private static Draw? Oracle(Seat[] players, bool[,] blocked)
    {
        var n = players.Length;
        var all = Enumerable.Range(0, n).ToArray();
        int[] byes = n % 2 == 0 ? [-1] : all.OrderBy(i => players[i].HadBye).ThenByDescending(i => i).ToArray();
        var pairs = new List<(int, int)>();
        for (var limit = 1; limit <= Math.Max(1, players.Max(p => p.Wins)); limit++)
        foreach (var bye in byes)
        {
            if (TryFill(all.Where(i => i != bye).ToArray(), limit))
                return new Draw(limit, pairs.ToArray(), bye < 0 ? null : bye);
        }
        return null;

        bool TryFill(int[] remaining, int limit)
        {
            if (remaining.Length == 0) return true;
            var a = remaining[0];
            var wins = players[a].Wins;
            foreach (var b in remaining.Skip(1)
                         .Where(b => !blocked[a, b] && Math.Abs(players[b].Wins - wins) <= limit)
                         .OrderBy(b => Math.Abs(players[b].Wins - wins))
                         .ThenByDescending(b => players[b].Wins < wins ? players[b].OpponentScore : int.MinValue)
                         .ThenBy(b => b))
            {
                pairs.Add((a, b));
                if (TryFill(remaining.Where(i => i != a && i != b).ToArray(), limit)) return true;
                pairs.RemoveAt(pairs.Count - 1);
            }
            return false;
        }
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 0)]
    public void ExhaustAllSevenPlayerByesBeforeRelaxing(bool thirdSeedHadBye, int expectedBye)
    {
        Seat[] seats = [new(3, 0), new(2, 0), new(2, 0, thirdSeedHadBye), new(1, 0),
            new(1, 0), new(0, 0), new(0, 0)];
        var history = new List<(int, int)>();
        for (int a = 0; a < 7; a++)
        for (int b = a + 1; b < 7; b++)
            if ((a, b) is not ((0, 6) or (0, 1) or (1, 2) or (3, 4) or (5, 6))) history.Add((a, b));
        var draw = Solve(seats, history, canWiden: true)!;
        Assert.Equal(1, draw.WinGap);
        Assert.Equal(expectedBye, draw.Bye);
        Assert.Equal(3, draw.Pairs.Length);
        Assert.Contains((5, 6), draw.Pairs);
        history.Reverse();
        Assert.Equal(draw.Pairs, Solve(seats, history, canWiden: true)!.Pairs);
    }

    [Fact]
    public void ExhaustionIsDistinctFromNoPairingAndFromLegacyGapRestriction()
    {
        Seat[] players = [new(3, 0), new(1, 0), new(1, 0), new(0, 0)];
        (int, int)[] history = [(0, 1), (0, 2)];
        Assert.Null(Solve(players, history, canWiden: false));
        var draw = Solve(players, history, canWiden: true)!;
        Assert.Equal(3, draw.WinGap);
        Assert.Equal(new[] { (0, 3), (1, 2) }, draw.Pairs);
        var error = Assert.Throws<L12TournamentPairingException>(() =>
            Solve(players, history, canWiden: true, workLimit: 1));
        Assert.False(error.NoMatching);
        Assert.Contains("超时", error.Message);
        Assert.Null(Solve(players, [(1, 2), (1, 3), (2, 3)], canWiden: true));
    }

    [Theory]
    [InlineData(8)]
    [InlineData(16)]
    [InlineData(32)]
    [InlineData(64)]
    [InlineData(256)]
    public void MeasureWideningAndAvoidRepeats(int n)
    {
        var seats = Enumerable.Repeat(new Seat(0, 0), n).ToArray();
        seats[0] = new Seat(2, 0);
        var history = Enumerable.Range(0, n / 2).Select(i => (i * 2, i * 2 + 1)).ToArray();
        var example = Solve(seats, history, canWiden: true)!;
        Assert.Equal(2, example.WinGap);
        Assert.Equal(n / 2, example.Pairs.Length);
        Assert.All(example.Pairs, pair => Assert.DoesNotContain(pair, history));
        const int repetitions = 20;
        var start = Stopwatch.GetTimestamp();
        var memory = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < repetitions; i++) Solve(seats, history, canWiden: true);
        var bytes = (GC.GetAllocatedBytesForCurrentThread() - memory) / repetitions;
        var micros = Stopwatch.GetElapsedTime(start).TotalMicroseconds / repetitions;
        output.WriteLine($"T07 solver size={n} gap={example.WinGap} meanUs={micros:F2} alloc={bytes}");
    }
}
