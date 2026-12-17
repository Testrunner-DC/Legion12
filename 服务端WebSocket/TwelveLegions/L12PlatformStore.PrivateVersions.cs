using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

public sealed record L12PrivateVersionSummary(long Revision, string Name, DateTimeOffset UpdatedAt);

public sealed partial class L12PlatformStore
{
    // Capture the committed row BEFORE replacement, in the same transaction. Keep
    // compact bytes so payload compaction and public version retention stay independent.
    private static void ArchivePreviousVersion(SqliteConnection connection, SqliteTransaction transaction, DeckRow deck)
    {
        if (deck.Revision <= 1) return;
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO private_deck_history(account_id,deck_id,revision,name,updated_utc,master_id,
                payload_hash,payload_format,payload_json,bench,representatives,selections,copies)
            SELECT a.account_id,a.deck_id,a.revision,a.name,a.updated_utc,p.master_id,
                   p.payload_hash,p.payload_format,p.payload_json,a.bench_cards_json,a.representative_card_ids_json,
                   a.alternate_art_selections_json,a.alternate_art_copies_json
              FROM account_decks a JOIN deck_payloads p ON p.payload_hash=a.payload_hash
             WHERE a.account_id=$actor AND a.deck_id=$deck AND a.is_deleted=0 AND a.revision<$next
            ON CONFLICT(account_id,deck_id,revision) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$actor", deck.AccountId);
        command.Parameters.AddWithValue("$deck", deck.Id);
        command.Parameters.AddWithValue("$next", deck.Revision);
        command.ExecuteNonQuery();
    }

    private static void DeletePrivateVersions(SqliteConnection connection, SqliteTransaction transaction,
        string accountId, string id)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM private_deck_history WHERE account_id=$actor AND deck_id=$deck";
        command.Parameters.AddWithValue("$actor", accountId);
        command.Parameters.AddWithValue("$deck", id);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<L12PrivateVersionSummary>? PrivateVersions(L12AccountView actor, string id, long? before)
    {
        lock (_gate)
        {
            if (!IsCurrentDeckReader(actor) || !_data.Decks.Any(row => row.AccountId == actor.Id && row.Id == id)) return null;
            using var connection = OpenDatabase(_databasePath, readOnly: true);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT revision,name,updated_utc FROM private_deck_history
                WHERE account_id=$actor AND deck_id=$deck AND revision<$before
                ORDER BY revision DESC LIMIT 20;
                """;
            command.Parameters.AddWithValue("$actor", actor.Id);
            command.Parameters.AddWithValue("$deck", id);
            command.Parameters.AddWithValue("$before", before ?? long.MaxValue);
            using var reader = command.ExecuteReader();
            var versions = new List<L12PrivateVersionSummary>();
            while (reader.Read()) versions.Add(new(reader.GetInt64(0), reader.GetString(1), DateTimeOffset.Parse(reader.GetString(2))));
            return versions;
        }
    }

    public L12AccountDeckView? PrivateVersion(L12AccountView actor, string id, long revision)
    {
        lock (_gate)
        {
            if (!IsCurrentDeckReader(actor) || !_data.Decks.Any(row => row.AccountId == actor.Id && row.Id == id)) return null;
            using var connection = OpenDatabase(_databasePath, readOnly: true);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT name,updated_utc,master_id,payload_hash,payload_format,payload_json,
                       bench,representatives,selections,copies
                FROM private_deck_history WHERE account_id=$actor AND deck_id=$deck AND revision=$revision;
                """;
            command.Parameters.AddWithValue("$actor", actor.Id);
            command.Parameters.AddWithValue("$deck", id);
            command.Parameters.AddWithValue("$revision", revision);
            using var r = command.ExecuteReader();
            if (!r.Read()) return null;
            var payload = L12DeckPayloadCodec.Decode(r.GetInt32(4), r.GetString(5));
            L12DeckPayloadCodec.ValidateHash(r.GetString(3), r.GetString(2), payload);
            long total = 0;
            CheckOnlineDeckExpansionBudget(new(r.GetString(3), r.GetString(2), payload.MainJson,
                payload.MoraleJson, payload.SpecialJson, [], [], []), r.GetString(6), ref total);
            return new(r.GetString(0), r.GetString(2), ExpandCards(payload.MainJson), ExpandCards(payload.MoraleJson),
                ExpandCards(payload.SpecialJson), DateTimeOffset.Parse(r.GetString(1)),
                DeserializeDictionary(r.GetString(8)), DeserializeDictionaryOfLists(r.GetString(9))
                    .ToDictionary(x => x.Key, x => (IReadOnlyList<string>)x.Value),
                ExpandCards(r.GetString(6)), Id: id, Revision: revision, RepresentativeCardIds: ReadRepresentativeJson(r, 7));
        }
    }
}
