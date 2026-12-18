using System.Threading;

namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    private const int WatchPageSize = 4;
    private const string WatchUnavailable = "该对局已不可观战或列表已过期，请刷新列表。";
    private sealed record WatchTicket(string Token, string RoomCode, string MatchId, DateTimeOffset Until, bool RankedRelay);
    private sealed record WatchSeat(string AccountId, string MasterId, string MasterName);
    private sealed record WatchCandidate(string Code, string MatchId, DateTimeOffset StartedAt, string Mode,
        WatchSeat Left, WatchSeat Right, int Round, int Spectators);
    private sealed record WatchDirectory(DateTimeOffset Until, WatchCandidate[] Entries);
    private readonly object _watchDirectoryGate = new();
    private WatchDirectory? _watchDirectory;

    private static bool IsPublicGame(Room room) =>
        !room.Closed && !room.IsTraining && room.TournamentId is null
        && room.Options.Spectating == "public" && room.Options.MatchModeId is "ranked" or "casual" or "friendly"
        && room.Game is { State.Phase: not L12Phase.GameOver };

    // A burst of readers shares one short-lived scan. Never queue behind a game command,
    // retain engines, prepare spectator snapshots or publish presence on a list request.
    private WatchCandidate[] WatchCandidates(DateTimeOffset now, bool relay)
    {
        lock (_watchDirectoryGate)
        {
            if (!relay && _watchDirectory is { } cached && cached.Until > now) return cached.Entries;
            var entries = new List<WatchCandidate>();
            foreach (var (_, room) in _rooms)
            {
                if ((relay && room.Options.MatchModeId != "ranked") || !IsPublicGame(room) || !room.Gate.Wait(0)) continue;
                try
                {
                    if (!IsPublicGame(room) || room.Sessions.Count != 2
                        || !_sessions.TryGetValue(room.Sessions[0], out var left) || left.AccountId is null
                        || !_sessions.TryGetValue(room.Sessions[1], out var right) || right.AccountId is null) continue;
                    var state = room.Game!.State;
                    var first = state.Players[0];
                    var second = state.Players[1];
                    int spectators;
                    lock (room.Spectators) spectators = room.Spectators.Count;
                    entries.Add(new(room.Code, state.MatchId, room.StartedAt, room.Options.MatchModeId,
                        new(left.AccountId, first.MasterId, first.MasterName),
                        new(right.AccountId, second.MasterId, second.MasterName), state.Round, spectators));
                }
                finally { room.Gate.Release(); }
            }
            var ordered = entries.OrderByDescending(x => x.StartedAt)
                .ThenBy(x => x.MatchId, StringComparer.Ordinal).ToArray();
            // Use the round observed under each room gate for this handover.
            // Never replace the shared public directory with the ranked subset.
            if (!relay) _watchDirectory = new(now.AddSeconds(1), ordered);
            return ordered;
        }
    }

    // Read committed account data only. Never take the platform writer gate under a room gate.
    private string? WatchPlayerName(string viewer, string player)
    {
        if (_platform is null || viewer == player) return null;
        var pair = _platform.ReadCommittedChatPair(viewer, player);
        return pair is { Available: true, BothAccountsActive: true, Unblocked: true } ? pair.RecipientName : null;
    }

    public IReadOnlyList<OutgoingMessage> ListSpectatableRooms(Guid sessionId, int requestId, string? mode, int page)
    {
        if (!_sessions.TryGetValue(sessionId, out var session) || !session.Connected || session.AccountId is not { } viewer
            || session.RoomCode is not null || mode is not ("all" or "ranked" or "casual" or "friendly" or "rankedDirector"))
            return Error(sessionId, "当前无法查看公开对局");
        var relay = mode == "rankedDirector";
        if (relay && _platform?.CanDirectRankedRelay(viewer) != true)
            return Error(sessionId, "当前无法使用排位连播");
        var filter = relay ? "ranked" : mode;
        var now = _utcNow();
        var visible = new List<(WatchCandidate Game, string LeftName, string RightName)>();
        foreach (var item in WatchCandidates(now, relay))
        {
            if ((filter != "all" && item.Mode != filter) || !_rooms.TryGetValue(item.Code, out var room)
                || !IsPublicGame(room) || room.Game?.State.MatchId != item.MatchId
                || WatchPlayerName(viewer, item.Left.AccountId) is not { } leftName
                || WatchPlayerName(viewer, item.Right.AccountId) is not { } rightName) continue;
            visible.Add((item, leftName, rightName));
        }

        if (relay && visible.Count > 1)
        {
            var firstRound = visible.Min(row => row.Game.Round);
            visible.RemoveAll(row => row.Game.Round != firstRound);
            var index = _platform!.BestRankedDirectorTable(visible.Select(row =>
                (row.Game.Left.AccountId, row.Game.Right.AccountId)));
            visible = [visible[index]];
        }

        var total = visible.Count;
        page = Math.Clamp(page, 1, Math.Max(1, (total + WatchPageSize - 1) / WatchPageSize));
        var rows = new List<object>(WatchPageSize);
        var tickets = new List<WatchTicket>(WatchPageSize);
        foreach (var (game, leftName, rightName) in visible.Skip((page - 1) * WatchPageSize).Take(WatchPageSize))
        {
            var ticket = Guid.NewGuid().ToString("N");
            tickets.Add(new(ticket, game.Code, game.MatchId, now.AddMinutes(2), relay));
            rows.Add(new
            {
                ticket, mode = game.Mode, round = game.Round, spectators = game.Spectators,
                players = new[]
                {
                    new { name = leftName, masterId = game.Left.MasterId, masterName = game.Left.MasterName },
                    new { name = rightName, masterId = game.Right.MasterId, masterName = game.Right.MasterName },
                },
            });
        }
        session.WatchTickets = tickets.ToArray();
        return [new OutgoingMessage(sessionId, new { type = "spectatableRooms", requestId, mode, page, total, rows })];
    }

    public IReadOnlyList<OutgoingMessage> SpectatePublicRoom(Guid sessionId, string? ticket, bool director = false)
    {
        if (!_sessions.TryGetValue(sessionId, out var session)
            || session.WatchTickets.FirstOrDefault(t => t.Token == ticket) is not { } entry || entry.Until <= _utcNow())
            return Error(sessionId, WatchUnavailable);
        return SpectateRoomCore(sessionId, entry.RoomCode, entry, director);
    }

    private bool CanRedeemWatchTicket(Session session, Room room, WatchTicket ticket)
    {
        if (!session.WatchTickets.Contains(ticket) || ticket.Until <= _utcNow() || !IsPublicGame(room)
            || room.Game?.State.MatchId != ticket.MatchId || room.Sessions.Count != 2
            || session.AccountId is not { } viewer
            || (ticket.RankedRelay && _platform?.CanDirectRankedRelay(viewer) != true)) return false;
        foreach (var id in room.Sessions)
            if (!_sessions.TryGetValue(id, out var seat) || seat.AccountId is null
                || WatchPlayerName(viewer, seat.AccountId) is null) return false;
        return true;
    }
}
