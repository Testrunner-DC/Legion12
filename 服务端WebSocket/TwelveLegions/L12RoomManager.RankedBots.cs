using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    // If a restart disables new bot matches, finish admitted rooms using the pinned game deck.
    private static readonly L12RankedBotStrategy.Model RecoveryModel = new([], [], [], [], [], [], 50, 30, 20);
    private static readonly L12RankedBotStrategy.Weights RecoveryWeights = new(50, 5, 0);
    internal int RankedBotRoomLimit { get; init; } = 2;
    internal L12RankedBots? BotPool { get; set; }
    private sealed class BotTurn
    {
        public readonly L12RankedBotStrategy.Memory Memory = new();
        public long Revision = -1;
        public DateTimeOffset Due;
        public bool Busy;
    }

    // Called after human pairing under the same session recovery gate. Never queue virtual sessions.
    private async Task<MatchmakingEntry?> ReserveRankedBotAsync(MatchmakingEntry entry, L12OperationsPolicySnapshot policy)
    {
        var now = _utcNow();
        if (entry.BotDueAt is not { } due || due > now || BotPool?.ForAdmission(policy, now) is not { } pool)
            return null;
        var occupied = _sessions.Values.Where(s => s.IsVirtual && L12RankedBots.IsBot(s.AccountId)
            && s.RoomCode is { } code && _rooms.TryGetValue(code, out var room)
            && !room.Closed && room.Game?.State.Phase != L12Phase.GameOver).Select(s => s.AccountId).ToHashSet();
        if (occupied.Count >= RankedBotRoomLimit) return null;
        var starts = await _recorder.BotStartsAsync(entry.AccountId, _utcNow());
        if (starts.Count >= 10) return null;
        var id = L12RankedBots.Ids.Where(id => !occupied.Contains(id) && starts.Count(other => other == id) < 2)
            .OrderBy(_ => Random.Shared.Next()).FirstOrDefault();
        if (id is null) return null;
        var session = new Session { Id = Guid.NewGuid(), AccountId = id, Name = L12RankedBots.Name(id), IsVirtual = true };
        lock (_matchmakingGate)
        {
            if (!IsQueueEntryValid(entry) || !_matchmaking.Remove(entry)) return null;
            if (!_sessions.TryAdd(session.Id, session)) throw new InvalidOperationException("排位陪练席位冲突");
        }
        return new(session.Id, id, "ranked", pool.For(id).Deck, entry.JoinedAt, 1500, ReservedPool: pool);
    }

    private async Task TickRankedBotsAsync(DateTimeOffset now, List<OutgoingMessage> messages)
    {
        var pool = BotPool;
        foreach (var bot in _sessions.Values.Where(s => s.IsVirtual && L12RankedBots.IsBot(s.AccountId)))
        {
            if (bot.RoomCode is not { } code || !_rooms.TryGetValue(code, out var room) || !room.Gate.Wait(0)) continue;
            BotTurn? flight = null;
            try
            {
                L12Command command;
                long revision;
                try
                {
                    if (room.Closed || room.Game is not { } game || game.State.Phase == L12Phase.GameOver
                        || !IsCurrentPlayerMembership(bot.Id, bot, room) || bot.PlayerIndex != 0) continue;
                    var s = game.State;
                    var turn = room.BotTurnState ??= new();
                    if (turn.Busy) continue;
                    if (room.RankedClock is not { Paused: false } || !RequiredDecisionPlayers(game).Contains(0)) continue;
                    revision = s.Revision;
                    if (turn.Revision != revision)
                    {
                        turn.Revision = revision;
                        turn.Due = now.AddMilliseconds(Random.Shared.Next(1000, 4001));
                    }
                    if (now < turn.Due) continue;
                    var snapshot = game.SnapshotFor(0);
                    // Existing games retain the admission policy even after a season boundary.
                    var model = pool?.Resolve(room.OperationsPolicy!)?.For(bot.AccountId!);
                    command = L12RankedBotStrategy.Decide(_catalog, snapshot, model?.Model ?? RecoveryModel, model?.Weights ?? RecoveryWeights, turn.Memory);
                    turn.Memory.Record(command, snapshot);
                    turn.Busy = true;
                    flight = turn;
                    // Do not repeat a rejected prompt forever. The ranked timer still owns timeouts.
                    if (command.Type is "playCard" or "activateAbility") turn.Revision = -1;
                    else turn.Due = DateTimeOffset.MaxValue;
                }
                finally { room.Gate.Release(); }

                var result = await HandleActionAsync(bot.Id, JsonSerializer.SerializeToElement(command),
                    Guid.NewGuid().ToString("N"), null, revision);
                messages.AddRange(result.Where(m => m.SessionId != bot.Id));
            }
            catch (Exception ex) { L12Log.Error("rankedbot", $"Ranked bot decision: {ex.GetType().Name}"); }
            finally
            {
                if (flight is not null)
                {
                    await room.Gate.WaitAsync();
                    try { flight.Busy = false; }
                    finally { room.Gate.Release(); }
                }
            }
        }
    }
}
