using System.Buffers;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed partial class MatchRecorder
{
    // Version 1 of hand_summary_json. Bits are per seat/card presence, never event counts.
    // Only the first six bits attest that an original main-deck instance entered hand.
    [Flags]
    private enum HandRoute
    {
        OpeningDirect = 1, OpeningDraw = 2, Redrawn = 4, Drawn = 8, Searched = 16, Returned = 32,
        Exchanged = 64, Generated = 128, Never = 256,
    }

    private static bool CanTrackHandOrigins(L12GameState state, IReadOnlyList<L12PresetDeckDefinition> decks)
    {
        if (state.Phase != L12Phase.Initiative) return false;
        foreach (var player in state.Players)
        {
            if (player.Hand.Count != 0 || player.MulliganDone) return false;
            var seat = player.PlayerIndex;
            var ids = decks[seat].CardIds;
            var cards = player.Library.Concat(player.Graveyard).ToLookup(card => card.InstanceId);
            if (ids.Count == 0) return false;
            for (var n = 0; n < ids.Count; n++)
            {
                var slot = cards[$"p{seat}-c{n + 1}"];
                if (slot.Count() != 1 || slot.First().CardId != ids[n]) return false;
            }
        }
        return true;
    }

    // Read only the existing sequence-zero snapshot. No copy of the private deck order is retained.
    private static async Task<Dictionary<string, CardLocation>?> ReadHandOriginsAsync(
        SqliteConnection connection, SqliteTransaction transaction, string matchId)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT state_blob,uncompressed_bytes
            FROM match_state_checkpoints
            WHERE match_id=$match AND sequence=0 AND state_encoding='json-br-v1'
              AND length(state_blob) BETWEEN 1 AND 4194304 AND uncompressed_bytes BETWEEN 1 AND 4194304;
            """;
        command.Parameters.AddWithValue("$match", matchId);
        using var reader = await command.ExecuteReaderAsync();
        if (!await reader.ReadAsync()) return null;
        // Bound scratch space and avoid materializing a UTF-16 copy of the entire game on settlement.
        var size = reader.GetInt32(1);
        var buffer = ArrayPool<byte>.Shared.Rent(size);
        try
        {
            if (!BrotliDecoder.TryDecompress((byte[])reader[0], buffer.AsSpan(0, size), out var written)
                || written != size) return null;
            using var document = JsonDocument.Parse(buffer.AsMemory(0, size));
            if (!TryProperty(document.RootElement, "Players", "players", out var players)
                || players.ValueKind != JsonValueKind.Array || players.GetArrayLength() != 2) return null;
            var origins = new Dictionary<string, CardLocation>(StringComparer.Ordinal);
            var seat = 0;
            foreach (var player in players.EnumerateArray())
            {
                AddJsonArray(origins, seat, player, "Library", "library", "library");
                AddJsonArray(origins, seat, player, "Graveyard", "graveyard", "graveyard");
                seat++;
            }
            return origins;
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or FormatException)
        {
            // A malformed origin never authorizes a negative or blocks settlement.
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer, clearArray: true);
        }
    }

    private static async Task<string?> BuildHandSummaryAsync(SqliteConnection connection,
        SqliteTransaction transaction, L12GameEngine engine)
    {
        var id = engine.State.MatchId;
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = """
            SELECT m.last_fact_signal_sequence=$last AND m.final_hash=(
                       SELECT state_hash FROM match_events WHERE match_id=m.match_id ORDER BY sequence DESC LIMIT 1)
                   AND (SELECT MIN(sequence)=1 AND MAX(sequence)=COUNT(*) FROM match_events WHERE match_id=m.match_id)
            FROM matches m WHERE m.match_id=$match AND m.analytics_version=3 AND m.mode_id='ranked'
                AND m.winner IN (0,1) AND m.ended_utc IS NOT NULL AND m.error IS NULL;
            """;
        check.Parameters.AddWithValue("$match", id);
        check.Parameters.AddWithValue("$last", engine.CardFactSignalSequence);
        var integrity = await check.ExecuteScalarAsync();
        if (integrity is null or DBNull) return null;
        if (engine.State.Players.Any(p => !p.MulliganDone))
            return """{"v":1,"stage":"interrupted"}""";

        var origins = await ReadHandOriginsAsync(connection, transaction, id);
        if (origins is null) return null;
        Dictionary<string, HandRoute>[] seats = [new(), new()];
        var main = new Dictionary<string, CardLocation>(StringComparer.Ordinal);
        var quantities = new Dictionary<(int Seat, string Card), int>();
        foreach (var origin in origins.Values)
        {
            if (!origin.InstanceId.StartsWith(origin.PlayerIndex == 0 ? "p0-c" : "p1-c", StringComparison.Ordinal))
                continue;
            main[origin.InstanceId] = origin;
            var key = (origin.PlayerIndex, origin.CardId);
            quantities[key] = quantities.GetValueOrDefault(key) + 1;
        }
        using var deck = connection.CreateCommand();
        deck.Transaction = transaction;
        deck.CommandText = """
            SELECT player_index,card_id,quantity FROM match_deck_cards
            WHERE match_id=$match AND section='main';
            """;
        deck.Parameters.AddWithValue("$match", id);
        using (var reader = await deck.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var seat = reader.GetInt32(0);
                var card = reader.GetString(1);
                if (seat is < 0 or > 1 || !quantities.Remove((seat, card), out var count)
                    || count != reader.GetInt64(2)) return null;
                seats[seat][card] = 0;
            }
        }
        if (quantities.Count != 0 || seats.Any(s => s.Count == 0)) return null;

        var complete = Convert.ToInt64(integrity) == 1;
        var handMoves = new HashSet<(long Command, string Instance)>();
        long sequence = 0;
        var acquired = new HashSet<string>(StringComparer.Ordinal);
        var exchanged = new HashSet<string>(StringComparer.Ordinal);
        var generated = new HashSet<string>(StringComparer.Ordinal);
        var opening = new int[2];
        using var facts = connection.CreateCommand();
        facts.Transaction = transaction;
        facts.CommandText = """
            SELECT fact_key,kind,player_index,card_id,card_instance_id,phase,source_zone,destination_zone,coverage,
                   CASE WHEN phase='Mulligan' AND kind='draw' AND json_valid(metadata_json) THEN json_extract(metadata_json,'$.exchangedInstanceId') END,
                   CASE WHEN kind='zone-move' AND source_zone IS NULL AND json_valid(metadata_json) THEN json_extract(metadata_json,'$.origin') END,
                   command_sequence
            FROM match_card_facts WHERE match_id=$match ORDER BY command_sequence,id;
            """;
        facts.Parameters.AddWithValue("$match", id);
        using (var reader = await facts.ExecuteReaderAsync())
        {
            while (await reader.ReadAsync())
            {
                var key = reader.GetString(0);
                var signal = key.StartsWith("signal:", StringComparison.Ordinal);
                if (signal && key != $"signal:{++sequence}") complete = false;
                var kind = reader.GetString(1);
                var instance = reader[4] as string;
                if (kind == "zone-move" && instance is not null && reader[7] as string == "hand")
                    handMoves.Add((reader.GetInt64(11), instance));
                if (kind == "zone-move" && instance is not null && reader[10] as string == "generated")
                    generated.Add(instance);
                if (kind == "play" && (instance is null || !acquired.Contains(instance) && !generated.Contains(instance)))
                    complete = false;
                if (kind is not ("draw" or "search-or-hand-add")) continue;
                if (!signal || reader[8] as string != "exact" || reader[7] as string != "hand"
                    || reader.IsDBNull(2) || reader.GetInt64(2) is < 0 or > 1
                    || instance is null || reader[3] is not string card)
                {
                    complete = false;
                    continue;
                }
                handMoves.Remove((reader.GetInt64(11), instance));
                var seat = reader.GetInt32(2);
                if (!main.TryGetValue(instance, out var original))
                {
                    if (generated.Contains(instance) && !origins.ContainsKey(instance))
                    {
                        if (seats[seat].ContainsKey(card)) seats[seat][card] |= HandRoute.Generated;
                    }
                    else complete = false;
                    continue;
                }
                if (original.PlayerIndex != seat || original.CardId != card)
                {
                    complete = false;
                    continue;
                }
                var phase = reader.GetString(5);
                var source = reader[6] as string;
                HandRoute route = (kind, phase, source) switch
                {
                    ("draw", "Initiative" or "DisasterPreparation", "library") => HandRoute.OpeningDraw,
                    ("search-or-hand-add", "Initiative" or "DisasterPreparation", "library") => HandRoute.OpeningDirect,
                    ("draw", "Mulligan", "library") => HandRoute.Redrawn,
                    ("draw", _, "library") => HandRoute.Drawn,
                    ("search-or-hand-add", _, "library") => HandRoute.Searched,
                    ("search-or-hand-add", _, "field" or "graveyard" or "removed" or "relic") => HandRoute.Returned,
                    _ => 0,
                };
                if (route == 0) { complete = false; continue; }
                if (route is HandRoute.OpeningDraw or HandRoute.OpeningDirect) opening[seat]++;
                if (route == HandRoute.Redrawn)
                {
                    if (reader[9] is string old && main.TryGetValue(old, out var previous)
                        && previous.PlayerIndex == seat && acquired.Contains(old) && exchanged.Add(old))
                        seats[seat][previous.CardId] |= HandRoute.Exchanged;
                    else complete = false;
                }
                acquired.Add(instance);
                seats[seat][card] |= route;
            }
        }
        complete &= handMoves.Count == 0 && sequence == engine.CardFactSignalSequence && opening.All(n => n is 4 or 6);
        foreach (var player in engine.State.Players)
            if (player.Hand.Any(c => main.ContainsKey(c.InstanceId) && !acquired.Contains(c.InstanceId)))
                complete = false;
        if (complete)
            foreach (var cards in seats)
                foreach (var key in cards.Keys.ToArray())
                    if ((cards[key] & ~HandRoute.Generated) == 0) cards[key] |= HandRoute.Never;
        return JsonSerializer.Serialize(new { v = 1, stage = complete ? "complete" : "partial", seats });
    }
}
