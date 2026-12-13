using System.Collections;
using System.Reflection;
using TwelveLegions.Server;

// Old aggregates only. These states must still be readable, but cannot be created
// through the new self-service commands. Never bypass the production command guard.
internal static class TournamentCompatibilitySample
{
    public static object Row(L12PlatformStore store, string id)
    {
        var data = typeof(L12PlatformStore).GetProperty("_data", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(store)!;
        return Find(data, "Tournaments", "Id", id);
    }
    private static object Find(object data, string list, string field, string value)
        => ((IEnumerable)data.GetType().GetProperty(list)!.GetValue(data)!).Cast<object>()
            .Single(r => (string)r.GetType().GetProperty(field)!.GetValue(r)! == value);

    public static void Legacy(L12PlatformStore store, string id)
    {
        var row = Row(store, id);
        row.GetType().GetProperty("SwissRankingVersion")!.SetValue(row, null);
        row.GetType().GetProperty("BetweenRoundDrop")!.SetValue(row, false);
    }

    public static void HistoricalDrop(L12PlatformStore store, string id, string player)
    {
        var seat = Find(Row(store, id), "Participants", "AccountId", player);
        seat.GetType().GetProperty("Dropped")!.SetValue(seat, true);
        seat.GetType().GetProperty("AutomaticDropMatchId")!.SetValue(seat, null);
    }
}
