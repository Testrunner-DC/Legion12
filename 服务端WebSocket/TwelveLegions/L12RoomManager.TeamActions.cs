using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    private static void InitializeTeams(Room room)
    {
        if (room.IsTraining || room.Game?.State.Variant is not { } variant) return;
        room.Teams = [];
        for (var side = 0; side < 2; side++)
            if (TryGetTeamPair(variant.SeatSides, side, out var first, out var second))
                room.Teams.Add(side, new L12TeamCoordination(first, second));
    }

    private async Task<IReadOnlyList<OutgoingMessage>> ConfirmTeamSurrenderLockedAsync(Room room, int player)
    {
        var game = room.Game!;
        var result = game.Handle(player, new L12Command("surrender"));
        if (!result.Accepted) return Error(room.Sessions[player], result.Error ?? "不能投降");
        try
        {
            await _recorder.AppendAsync(game, ++room.CommandSequence, player, """{"type":"surrender"}""", result, null, false);
        }
        catch (Exception)
        {
            if (!await ReloadJournalRoomFromRecorderAsync(room)) room.InactivityRecoveryPending = true;
            return Error(room.Sessions[player], "投降记录保存失败，请重新同步");
        }
        await CompleteTournamentRoomGameAsync(room);
        room.Teams = null;
        return BroadcastGame(room, forceCritical: true);
    }

    private static L12TeamCoordination? TeamOf(Room room, int player)
    {
        if (room.Teams is null)
            return null;
        if (room.Game?.State?.Variant?.SeatSides is not { } seatSides)
            return null;
        if (player < 0 || player >= seatSides.Length)
            return null;
        int side = seatSides[player];
        if (side < 0)
            return null;
        return room.Teams.TryGetValue(side, out var coordination) ? coordination : null;
    }

    private IReadOnlyList<OutgoingMessage> TeamUpdates(Room room, int? side = null)
    {
        if (room.Game is null || room.Teams is null)
            return [];
        if (room.Game.State?.Variant?.SeatSides is not { } seatSides)
            return [];

        var now = _utcNow();
        var messages = new List<OutgoingMessage>();
        foreach (var (teamSide, coordination) in room.Teams)
        {
            if (side is not null && teamSide != side.Value)
                continue;
            coordination.Expire(now);
            if (!TryGetTeamPair(seatSides, teamSide, out int first, out int second))
                continue;
            if (TryGetOnlineSession(room, first, out var firstSession))
                messages.Add(BuildTeamState(room, firstSession, first, second, coordination, now));
            if (TryGetOnlineSession(room, second, out var secondSession))
                messages.Add(BuildTeamState(room, secondSession, second, first, coordination, now));
        }
        return messages;
    }

    internal async Task<IReadOnlyList<OutgoingMessage>> TeamActionAsync(Guid sessionId, string? matchId,
        string? operation, long revision)
    {
        if (!TryDeploymentGuard(admission: false, out var deploymentGuard))
            return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error);

        await room.Gate.WaitAsync();
        try
        {
            if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room, requireConnected: true))
                return Error(sessionId, "房间成员身份已变化，请重新连接");
            var game = room.Game;
            if (game is null)
                return Error(sessionId, "对局尚未开始");
            if (room.IsTraining || room.TournamentId is not null || room.IsMatchmaking || game.State.Phase == L12Phase.GameOver)
                return Error(sessionId, "当前对局不支持队伍操作");
            if (room.Teams is null)
                return Error(sessionId, "当前对局没有队伍");
            if (session.PlayerIndex is not { } player)
                return Error(sessionId, "非队伍成员");
            var coordination = TeamOf(room, player);
            if (coordination is null)
                return Error(sessionId, "非队伍成员");
            if (game.State?.Variant?.SeatSides is not { } seatSides
                || player < 0 || player >= seatSides.Length)
                return Error(sessionId, "非队伍成员");
            int side = seatSides[player];
            if (!TryGetTeamPair(seatSides, side, out int first, out int second))
                return Error(sessionId, "非队伍成员");
            int teammate = player == first ? second : first;

            if (!string.Equals(matchId, game.State.MatchId, StringComparison.Ordinal))
                return TeamFailure(room, sessionId, session, player, teammate, coordination, "对局标识不匹配");

            if (string.Equals(operation, "refresh", StringComparison.Ordinal))
            {
                var now = _utcNow();
                coordination.Expire(now);
                return [BuildTeamState(room, session, player, teammate, coordination, now)];
            }

            if (operation == "offer" && !IsOnlineMember(room, teammate))
                return TeamFailure(room, sessionId, session, player, teammate, coordination, "队友不在线，无法提议投降");
            if (operation == "claim" && !game.MayClaimAction(player))
                return TeamFailure(room, sessionId, session, player, teammate, coordination, "当前无法取得行动权");

            var applyNow = _utcNow();
            string? applyError = coordination.Apply(player, operation ?? string.Empty, revision, applyNow);
            if (applyError is not null)
                return TeamFailure(room, sessionId, session, player, teammate, coordination, applyError);

            if (operation == "accept" && coordination.TakeConfirmation() is { } confirmedBy)
            {
                var updates = TeamUpdates(room, side);
                var confirmation = await ConfirmTeamSurrenderLockedAsync(room, confirmedBy);
                var combined = new List<OutgoingMessage>(updates.Count + (confirmation?.Count ?? 0));
                combined.AddRange(updates);
                if (confirmation is not null)
                    combined.AddRange(confirmation);
                return combined;
            }
            return TeamUpdates(room, side);
        }
        finally
        {
            room.Gate.Release();
        }
    }

    private IReadOnlyList<OutgoingMessage> TeamFailure(Room room, Guid sessionId, Session session,
        int player, int teammate, L12TeamCoordination coordination, string message)
    {
        var now = _utcNow();
        coordination.Expire(now);
        var messages = new List<OutgoingMessage>(2);
        messages.AddRange(Error(sessionId, message));
        messages.Add(BuildTeamState(room, session, player, teammate, coordination, now));
        return messages;
    }

    private OutgoingMessage BuildTeamState(Room room, Session session, int player, int teammate,
        L12TeamCoordination coordination, DateTimeOffset now)
    {
        var notice = coordination.Notice;
        object? noticePayload = notice is null
            ? null
            : new
            {
                sender = notice.Sender,
                code = notice.Code,
                until = notice.Until
            };
        return new OutgoingMessage(session.Id, new
        {
            type = "teamState",
            roomCode = room.Code,
            matchId = room.Game!.State.MatchId,
            me = player,
            teammate = PlayerName(room, teammate),
            serverUtcMs = now.ToUnixTimeMilliseconds(),
            state = new
            {
                revision = coordination.Revision,
                owner = coordination.Owner,
                ownerUntil = coordination.OwnerUntil,
                offerBy = coordination.OfferBy,
                offerUntil = coordination.OfferUntil,
                notice = noticePayload
            }
        });
    }

    private string PlayerName(Room room, int player)
    {
        if (player < 0 || player >= room.Sessions.Count)
            return string.Empty;
        return _sessions.TryGetValue(room.Sessions[player], out var session) ? session.Name : string.Empty;
    }

    private static bool TryGetTeamPair(int[] seatSides, int side, out int first, out int second)
    {
        first = -1;
        second = -1;
        int count = 0;
        for (int player = 0; player < seatSides.Length && player < 4; player++)
        {
            if (seatSides[player] != side)
                continue;
            if (count == 0)
                first = player;
            else if (count == 1)
                second = player;
            else
            {
                first = -1;
                second = -1;
                return false;
            }
            count++;
        }
        return count == 2 && first >= 0 && second >= 0;
    }

    private bool IsOnlineMember(Room room, int player)
        => TryGetOnlineSession(room, player, out _);

    private bool TryGetOnlineSession(Room room, int player, out Session session)
    {
        session = null!;
        if (player < 0 || player >= room.Sessions.Count)
            return false;
        if (!_rooms.TryGetValue(room.Code, out var currentRoom) || !ReferenceEquals(currentRoom, room))
            return false;
        Guid id = room.Sessions[player];
        if (!_sessions.TryGetValue(id, out var current))
            return false;
        if (current.IsSpectator || current.IsVirtual || current.Director || !current.Connected)
            return false;
        if (current.PlayerIndex != player || current.RoomCode != room.Code)
            return false;
        session = current;
        return true;
    }
}
