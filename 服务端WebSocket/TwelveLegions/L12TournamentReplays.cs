using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;

namespace TwelveLegions.Server;

internal sealed record TournamentReplaySeat(string MatchId, string TableId, int Round, int Table, int Game,
    string A, string B, string NameA, string NameB, bool Current);
internal sealed record TournamentReplayScope(string TournamentId, long Version, TournamentReplaySeat[] Seats);

public sealed partial class L12PlatformStore
{
    internal TournamentReplayScope? TournamentReplayAccess(string code, L12AccountView viewer, string? only = null)
    {
        if (code.Length is 0 or > 64 || viewer.Disabled || viewer.Deleted
            || !L12Authorization.HasPermission(viewer, L12Permission.TournamentsRead)) return null;
        lock (_gate)
        {
            var row = _data.Tournaments.FirstOrDefault(t => string.Equals(t.Code, code, StringComparison.OrdinalIgnoreCase));
            if (row?.Status != "completed") return null;
            // Match the account detail's round visibility, including staff-only registrations.
            var all = row.Visibility == "public" && row.RegistrationVisibility == "public"
                || IsConfiguredStaff(row, viewer.Id) || CanGloballyAccessTournaments(viewer);
            var seats = new List<TournamentReplaySeat>();
            foreach (var round in row.Rounds)
            foreach (var match in round.Matches)
            {
                var a = match.PlayerAAccountId;
                var b = match.PlayerBAccountId;
                if (match.Status != "completed" || string.IsNullOrWhiteSpace(b) || match.Result == "bye"
                    || !all && a != viewer.Id && b != viewer.Id) continue;
                // Rematch resets RecordedMatchId. Preserve the earlier played games in order.
                var game = 1;
                foreach (var e in match.Events.Where(e => e.Kind == "rematch"))
                    Add(e.RecordedMatchId, game++, false);
                Add(match.RecordedMatchId, Math.Max(game, match.ReplayNumber + 1), true);

                void Add(string? id, int number, bool current)
                {
                    if (string.IsNullOrWhiteSpace(id) || only != null && id != only) return;
                    seats.Add(new(id, match.Id, round.Number, match.Table, number, a, b,
                        AccountById(a) is { } first ? PublicUsername(first) : "已删除账号",
                        AccountById(b) is { } second ? PublicUsername(second) : "已删除账号", current));
                }
            }
            return new(row.Id, row.Version, seats.ToArray());
        }
    }
}

public sealed partial class MatchRecorder
{
    // One bounded metadata lookup for a whole tournament, no command bodies until a viewer selects a game.
    internal async Task<HashSet<string>> PlayableTournamentGamesAsync(TournamentReplayScope scope, CancellationToken token)
    {
        var states = await TournamentGameAvailabilityAsync(scope, token);
        return states.Where(pair => pair.Value == "playable").Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal);
    }

    internal async Task<Dictionary<string, string>> TournamentGameAvailabilityAsync(TournamentReplayScope scope, CancellationToken token)
    {
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        if (scope.Seats.Length == 0) return ids;
        await using var db = new SqliteConnection(_connectionString);
        await db.OpenAsync(token);
        await using var query = db.CreateCommand();
        // A manually linked personal replay, even between the same accounts, must never become public.
        query.CommandText = $"""
            SELECT m.match_id, CASE
                WHEN EXISTS (SELECT 1 FROM player_replay_payload_expirations x WHERE x.match_id=m.match_id) THEN 'expired'
                WHEN EXISTS (SELECT 1 FROM match_events e WHERE e.match_id=m.match_id) THEN 'playable'
                ELSE 'unavailable' END
            FROM json_each($seats) s
            JOIN matches m ON m.match_id=json_extract(s.value,'$[0]')
            JOIN tournament_result_outbox o ON o.match_id=m.match_id
            WHERE m.mode_id='tournament' AND m.ended_utc IS NOT NULL
              AND o.tournament_id=$id AND o.tournament_match_id=json_extract(s.value,'$[1]')
              AND {PlayerReplayOwner0Sql}=json_extract(s.value,'$[2]')
              AND {PlayerReplayOwner1Sql}=json_extract(s.value,'$[3]')
            """;
        query.Parameters.AddWithValue("$id", scope.TournamentId);
        query.Parameters.AddWithValue("$seats", JsonSerializer.Serialize(scope.Seats.Select(s =>
            new[] { s.MatchId, s.TableId, s.A, s.B })));
        await using var reader = await query.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) ids[reader.GetString(0)] = reader.GetString(1);
        return ids;
    }

    internal async Task<L12PlayerReplayPage?> TournamentReplayPageAsync(TournamentReplayScope scope,
        string? cursor, int limit, CancellationToken token)
    {
        if (scope.Seats.Length != 1) return null;
        var seat = scope.Seats[0];
        if (!(await PlayableTournamentGamesAsync(scope, token)).Contains(seat.MatchId)) return null;
        return await ReadProjectedReplayPageAsync(seat.MatchId, -1, seat, cursor, limit, token, true);
    }

    private static L12RecordedCommand TournamentFrame(L12RecordedCommand raw, TournamentReplaySeat seat)
    {
        // Use the existing recipient rules, then allow-list only fields consumed by replayModel.
        // No seat is the viewer. Never serialize private queues, response choices, raw hashes or errors.
        var state = SanitizeRecordedState(raw.State, -1);
        if (!state.TryGetProperty("MatchId", out var id) || id.GetString() != seat.MatchId
            || !state.TryGetProperty("Players", out var players) || players.GetArrayLength() != 2)
            throw new InvalidDataException("Invalid tournament replay frame");
        static JsonObject Pick(JsonElement element, string keys)
        {
            var result = new JsonObject();
            foreach (var key in keys.Split(' '))
                if (element.TryGetProperty(key, out var value)) result[key] = JsonNode.Parse(value.GetRawText());
            return result;
        }
        var frame = Pick(state, "MatchId ActivePlayer FirstPlayer DiceWinner InitiativeRolls Phase Round DisasterMode DisasterValue ActiveDisaster DisasterDeck BannedDisasters RemovedDisasters RevealedDisasters ChosenDisasters DisasterPreparationStep Winner Events");
        var sides = new JsonArray();
        for (var i = 0; i < 2; i++)
        {
            var p = players[i];
            var side = Pick(p, "PlayerIndex Faction MasterId MasterName MasterImageUrl MasterEffectText Hp MaxHp MasterTapped FactionEffect Library Hand Morale Field Relic ExtraRelics Graveyard Resolving TemporaryMorale MulliganDone");
            side["Name"] = i == 0 ? seat.NameA : seat.NameB;
            if (p.TryGetProperty("SpecialZones", out var zones) && zones.ValueKind == JsonValueKind.Object)
                side["SpecialZones"] = Pick(zones, "Runes TrialLevel GodPower Trials NezhaToken");
            sides.Add(side);
        }
        frame["Players"] = sides;
        if (state.TryGetProperty("PendingDefense", out var defense) && defense.ValueKind == JsonValueKind.Object)
            frame["PendingDefense"] = Pick(defense, "AttackerPlayer AttackerInstanceId Stage AttackValue Target");
        return raw with { State = JsonSerializer.SerializeToElement(frame), Error = null, StateHash = "",
            Command = JsonSerializer.SerializeToElement(new { type = "authorityProgress" }) };
    }
}

public sealed partial class L12WebSocketServer
{
    private async Task<IResult> TournamentReplays(HttpRequest request, string code, string? matchId)
    {
        request.HttpContext.Response.Headers.CacheControl = "no-store";
        var auth = request.Headers.Authorization;
        var account = _platform.Authenticate(auth);
        if (account == null) return Results.Unauthorized();
        var scope = _platform.TournamentReplayAccess(code, account, matchId);
        if (scope == null) return Results.NotFound();
        var token = request.HttpContext.RequestAborted;
        IResult result;
        if (matchId == null)
        {
            var available = await _recorder.TournamentGameAvailabilityAsync(scope, token);
            result = Results.Ok(scope.Seats.Select(s => new {
                s.Round, s.Table, s.Game, s.Current,
                availability = available.GetValueOrDefault(s.MatchId, "unavailable"),
                matchId = available.GetValueOrDefault(s.MatchId) == "playable" ? s.MatchId : null
            }).ToArray());
        }
        else
        {
            try
            {
                var page = await _recorder.TournamentReplayPageAsync(scope, QueryValue(request, "cursor"),
                    int.TryParse(QueryValue(request, "limit"), out var limit) ? limit : 50, token);
                if (page is not null) result = Results.Ok(page);
                else if (scope.Seats.Length == 1
                    && (await _recorder.TournamentGameAvailabilityAsync(scope, token)).GetValueOrDefault(matchId) == "expired")
                    result = Results.StatusCode(410);
                else result = Results.NotFound();
            }
            catch (L12ReplayPayloadTooLargeException)
            {
                return ApiError(request, "replay_page_too_large", "这场回放暂时无法读取。", 413);
            }
            catch (Exception ex) when (ex is InvalidDataException or JsonException)
            {
                return ApiError(request, "replay_incompatible", "这场回放暂时无法还原，仍可查看赛果。", 409);
            }
            catch (ArgumentException)
            {
                return ApiError(request, "invalid_replay_cursor", "回放分页游标无效", 400);
            }
        }
        token.ThrowIfCancellationRequested();
        var current = _platform.Authenticate(auth);
        if (current?.Id != account.Id) return Results.Unauthorized();
        var check = _platform.TournamentReplayAccess(code, current, matchId);
        if (check == null || check.TournamentId != scope.TournamentId || check.Version != scope.Version
            || !check.Seats.SequenceEqual(scope.Seats)) return Results.StatusCode(403);
        return result;
    }
}
