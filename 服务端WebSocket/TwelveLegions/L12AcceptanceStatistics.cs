namespace TwelveLegions.Server;

// Test-run rows supplement recorded history but never supply private deck names.
internal static class L12AcceptanceStatistics
{
    internal static L12PlayerStatisticsView Merge(string accountId, L12PlayerStatisticsView recorded,
        IReadOnlyList<L12RankingMatch> matches)
    {
        var source = matches.Where(match =>
                string.Equals(match.AccountId0, accountId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(match.AccountId1, accountId, StringComparison.OrdinalIgnoreCase))
            .Where(match => DateTimeOffset.TryParse(match.EndedUtc, out var ended)
                && (!recorded.FromUtc.HasValue || ended >= recorded.FromUtc.Value)
                && (!recorded.UntilUtc.HasValue || ended <= recorded.UntilUtc.Value))
            .ToArray();
        if (source.Length == 0) return recorded;

        var overall = recorded.Overall;
        var ranked = recorded.Ranked;
        var masters = recorded.Masters.ToDictionary(item => item.MasterId,
            item => item, StringComparer.OrdinalIgnoreCase);
        DateTimeOffset? updatedAt = recorded.UpdatedAt;
        foreach (var match in source)
        {
            var playerIndex = string.Equals(match.AccountId0, accountId,
                StringComparison.OrdinalIgnoreCase) ? 0 : 1;
            var masterId = playerIndex == 0 ? match.MasterId0 : match.MasterId1;
            var masterName = playerIndex == 0 ? match.Master0 : match.Master1;
            overall = AddStat(overall, playerIndex, match.Winner, match.FirstPlayer);
            ranked = AddStat(ranked, playerIndex, match.Winner, match.FirstPlayer);
            if (!string.IsNullOrWhiteSpace(masterId))
            {
                var existing = masters.TryGetValue(masterId, out var value)
                    ? value : new L12PlayerMasterStatistics(masterId,
                        string.IsNullOrWhiteSpace(masterName) ? masterId : masterName,
                        EmptyStat(), EmptyStat());
                masters[masterId] = existing with
                {
                    Overall = AddStat(existing.Overall, playerIndex, match.Winner, match.FirstPlayer),
                    Ranked = AddStat(existing.Ranked, playerIndex, match.Winner, match.FirstPlayer),
                };
            }
            if (DateTimeOffset.TryParse(match.EndedUtc, out var ended)
                && (!updatedAt.HasValue || ended > updatedAt)) updatedAt = ended;
        }
        return new L12PlayerStatisticsView(overall, ranked,
            masters.Values.OrderByDescending(item => item.Ranked.Games)
                .ThenByDescending(item => item.Overall.Games).ToArray(), updatedAt,
            recorded.Range, recorded.FromUtc, recorded.UntilUtc, recorded.SeasonId, recorded.Decks);
    }

    private static L12PlayerStatLine EmptyStat() => new(0, 0, 0, 0, 0, 0, 0, 0);

    private static L12PlayerStatLine AddStat(L12PlayerStatLine source, int playerIndex,
        int? winner, int firstPlayer)
        => new(source.Games + 1,
            source.Wins + (winner == playerIndex ? 1 : 0),
            source.Losses + (winner is 0 or 1 && winner != playerIndex ? 1 : 0),
            source.Draws + (winner is not (0 or 1) ? 1 : 0),
            source.FirstGames + (firstPlayer == playerIndex ? 1 : 0),
            source.FirstWins + (firstPlayer == playerIndex && winner == playerIndex ? 1 : 0),
            source.SecondGames + (firstPlayer is 0 or 1 && firstPlayer != playerIndex ? 1 : 0),
            source.SecondWins + (firstPlayer is 0 or 1 && firstPlayer != playerIndex
                && winner == playerIndex ? 1 : 0));
}
