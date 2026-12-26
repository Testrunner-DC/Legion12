namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    private string? CheckVariantDisasterPool(L12RoomOptions options, L12OperationsPolicySnapshot policy)
    {
        if (options.VariantId is null) return null;
        if (options.DisasterMode is "random" or "none") return "变体玩法需从全部天灾或赛季天灾中分配 5 张候选牌";
        if (options.DisasterMode == "season" && policy.DisasterCardIds
            .Where(id => !string.Equals(id, L12ActiveDisasterRules.AnnihilationCardId, StringComparison.OrdinalIgnoreCase)
                && _catalog.Cards.TryGetValue(id, out var card) && card.CardType == "destruction")
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(5).Count() < 5)
            return "赛季天灾不足 5 张不同的非最终天灾，请改用全部天灾";
        return null;
    }

    private async Task<IReadOnlyList<OutgoingMessage>> StartVariantRoomLockedAsync(Room room, Guid caller)
    {
        var before = room.Sessions.ToArray();
        var layout = room.Seating!;
        var ordered = Enumerable.Range(0, layout.Capacity).Select(seat => _sessions[before[layout.PlayerAt(seat)]]).ToArray();
        if (ordered.Any(member => !member.Connected))
        {
            Array.Clear(room.Ready);
            return Error(caller, "仍有成员离线，请等候重连").Concat(BroadcastRoom(room)).ToArray();
        }
        try
        {
            var prefs = await ResolveResponsePreferencesAsync(ordered);
            var decks = ordered.Select(SelectedDeck).ToArray();
            var game = new L12GameEngine(_catalog, Guid.NewGuid().ToString("N"), room.Code, Random.Shared.Next(),
                ordered.Select(s => s.Name).ToArray(), decks, disasterMode: room.Options.DisasterMode,
                operationsPolicy: room.OperationsPolicy, stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
                effectPresentationSnapshot: CaptureEffectPresentationSnapshot(), alternateArtUrls: ResolveAlternateArtUrls(ordered),
                utcNow: _utcNow, responseModes: prefs.Select(p => p.Mode).ToArray(), variantId: room.Options.VariantId);
            // Freeze logical seat order at game start. Account and spectator views stay server-authoritative.
            var other = Array.IndexOf(game.State.Variant!.SeatSides, 1);
            await _recorder.StartAsync(game, "friendly", ordered[0].AccountId, ordered[other].AccountId);
            room.Game = game;
            lock (room.Sessions)
            {
                for (var i = 0; i < ordered.Length; i++)
                {
                    room.Sessions[i] = ordered[i].Id;
                    ordered[i].PlayerIndex = i;
                    room.ResponsePreferenceSyncPending[i] = prefs[i].SyncPending;
                }
                room.Seating = L12VariantSeating.InSeatOrder(room.Options.VariantId!);
            }
            InitializeTeams(room);
        }
        catch (Exception error)
        {
            L12Log.Error("roommanager", $"Variant start ({room.Code}): {error.GetType().Name}");
            Array.Clear(room.Ready);
            return Error(caller, "对局准备失败，请核对可用天灾池和牌库").Concat(BroadcastRoom(room)).ToArray();
        }
        return BroadcastRoom(room).Concat(BroadcastGame(room, forceCritical: true)).Concat(TeamUpdates(room)).ToArray();
    }

    private static string? ConfigureSeating(Room room, string? variantId, long? expectedRevision)
    {
        if (variantId == room.Options.VariantId && room.Seating is not null) return null;
        if (variantId is null)
        {
            if (room.Seating is null) return null;
            if (room.Sessions.Count > 2) return "当前人数超过标准玩法上限";
            if (expectedRevision != room.Seating.Revision) return "队伍席位已变更，本次未保存。请核对最新席位后再选择玩法。";
            room.Seating = null;
        }
        else
        {
            if (L12VariantPolicy.For("friendly", variantId) is not { } rule)
                return L12VariantPolicy.InvalidVariantMessage;
            if (room.Sessions.Count > rule.Players) return "当前人数超过新玩法上限";
            if (room.Seating is null)
            {
                room.Seating = new L12VariantSeating(variantId);
                foreach (var _ in room.Sessions) room.Seating.Join();
            }
            else if (expectedRevision is null || !room.Seating.TryResize(variantId, expectedRevision.Value))
                return "队伍席位已变更，本次未保存。请核对最新席位后再选择玩法。";
        }
        ResetRoster(room);
        return null;
    }

    private static void ResetDeckReady(Room room, int player)
    {
        if (room.Seating is not { } seating) { room.Ready[player] = false; return; }
        for (var i = 0; i < seating.Count; i++)
            if (seating.SideOf(i) == seating.SideOf(player)) room.Ready[i] = false;
    }

    private static bool UsesCity(Room room, int player)
    {
        if (room.Seating is null || player < 0) return false;
        if (room.Options.VariantId == L12VariantPolicy.FuryVariant) return true;
        return room.Options.VariantId == L12VariantPolicy.DeityVariant
            && room.Seating.SideOf(player) == 0;
    }

    private static void ResetRoster(Room room)
    {
        var capacity = room.Seating?.Capacity ?? 2;
        room.Ready = new bool[capacity];
        room.SettlementLeft = new bool[capacity];
        room.ResponsePreferenceSyncPending = new bool[capacity];
    }

    internal IReadOnlyList<OutgoingMessage> MoveSeat(Guid sessionId, int seat, long revision)
    {
        if (!TryDeploymentGuard(admission: true, out var deploymentGuard))
            return DeploymentEntryRejected(sessionId);
        using var deployment = deploymentGuard;
        if (!TryGetMembership(sessionId, out var session, out var room, out var error))
            return Error(sessionId, error);
        if (!room.Gate.Wait(0)) return Error(sessionId, "房间正在更新，请稍后重试");
        try
        {
            IReadOnlyList<OutgoingMessage> Fail(string message)
                => Error(sessionId, message).Concat(new[] { RoomStateForViewer(room, session) }).ToArray();

            if (room.Closed || !IsCurrentPlayerMembership(sessionId, session, room))
                return Error(sessionId, "房间状态已变化，请重新进入");
            if (room.IsSandbox)
                return Fail("仅好友房支持调整席位");
            if (room.Seating is null || room.Options.VariantId is null
                || room.Options.VariantId == L12VariantPolicy.StandardVariant)
                return Fail("当前玩法不支持调整席位");
            if (room.TournamentId is not null)
                return Fail("赛事房间不支持调整席位");
            if (room.Game is not null)
                return Fail("对局已经开始");
            if (session.PlayerIndex is not int player || player < 0 || player >= room.Sessions.Count
                || player >= room.Seating.Count)
                return Fail("房间状态已变化，请重新进入");
            if (revision != room.Seating.Revision)
                return Fail("席位版本已变化，请重新进入");
            if (seat < 0 || seat >= room.Seating.Capacity)
                return Fail("目标席位无效");
            if (room.Seating.PlayerAt(seat) != -1)
                return Fail("目标席位已被占用");
            if (!room.Seating.Move(player, seat, revision))
                return Fail("无法移动席位，请重新进入");

            Array.Clear(room.Ready);
            RecordRoomGameplayActivity(room);
            return BroadcastRoom(room);
        }
        finally { room.Gate.Release(); }
    }

    private void RemoveVariantSeat(Room room, int player)
    {
        if (room.Seating is null) return;
        lock (room.Sessions)
        {
            room.Seating.Leave(player);
            for (int i = 0; i < room.Sessions.Count; i++)
            {
                if (_sessions.TryGetValue(room.Sessions[i], out var member))
                    member.PlayerIndex = i;
            }
        }
        ResetRoster(room);
    }

    private IReadOnlyList<OutgoingMessage> VariantReady(Room room, Session session, bool ready)
    {
        if (room.Game is not null)
            return Error(session.Id, "对局已经开始");
        if (room.Seating is null || room.Options.VariantId is null
            || room.Options.VariantId == L12VariantPolicy.StandardVariant)
            return Error(session.Id, "当前房间不是变体房间");
        if (room.Closed)
            return Error(session.Id, "房间状态已变化，请重新进入");
        if (session.PlayerIndex is not int player || player < 0
            || player >= room.Seating.Count || player >= room.Ready.Length)
            return Error(session.Id, "房间状态已变化，请重新进入");

        if (!ready)
        {
            var wasReady = room.Ready[player];
            room.Ready[player] = false;
            if (wasReady) RecordRoomGameplayActivity(room);
            return BroadcastRoom(room);
        }

        var deck = TrySelectedDeck(session);
        if (deck is null)
            return Error(session.Id, "请先选择一副符合房间规则的牌组", "deckRejected");
        if (!L12DeckValidator.TryValidatePreset(_catalog, deck, out var deckError,
                room.OperationsPolicy.CardRestrictions, UsesCity(room, player)))
            return Error(session.Id, $"牌库不符合房间规则：{deckError}", "deckRejected");

        if (!UsesCity(room, player))
        {
            var conflicts = TeamConflicts(room, player);
            if (conflicts.Count > 0)
            {
                var ownNames = new HashSet<string>(StringComparer.Ordinal);
                foreach (var cardId in deck.CardIds)
                {
                    if (_catalog.Cards.TryGetValue(cardId, out var card) && card is not null
                        && card.Faction == "universal" && card.NameZh is not null)
                        ownNames.Add(card.NameZh);
                }
                var visible = conflicts.Where(item => ownNames.Contains(item.Name)).ToArray();
                var detail = visible.Length == 0
                    ? "本队主牌库中同名通用卡牌合计超过 3 张"
                    : $"本队主牌库中同名通用卡牌合计不能超过 3 张：{string.Join("、", visible.Select(item => $"{item.Name}（合计 {item.Copies} 张）"))}";
                return Error(session.Id, detail, "deckRejected");
            }
        }

        var changed = !room.Ready[player];
        room.Ready[player] = true;
        if (changed) RecordRoomGameplayActivity(room);
        return BroadcastRoom(room);
    }

    private IReadOnlyList<L12VariantCardCount> TeamConflicts(Room room, int player)
    {
        if (room.Seating is null
            || UsesCity(room, player) || room.Options.VariantId is not (L12VariantPolicy.DoubleDragonVariant or L12VariantPolicy.DeityVariant))
            return Array.Empty<L12VariantCardCount>();
        int side = room.Seating.SideOf(player);
        if (side < 0) return Array.Empty<L12VariantCardCount>();

        var cards = new List<L12VariantCardCount>();
        foreach (var memberId in room.Sessions)
        {
            if (!_sessions.TryGetValue(memberId, out var member)) continue;
            if (member.PlayerIndex is not int memberIndex
                || room.Seating.SideOf(memberIndex) != side) continue;
            var deck = TrySelectedDeck(member);
            if (deck is null) continue;
            foreach (var cardId in deck.CardIds)
            {
                if (!_catalog.Cards.TryGetValue(cardId, out var card) || card is null
                    || card.Faction != "universal" || card.NameZh is null) continue;
                cards.Add(new L12VariantCardCount(card.NameZh, 1));
            }
        }
        return L12VariantSeating.Conflicts(cards);
    }

    private object VariantView(Room room, Session viewer)
    {
        var seating = room.Seating!;
        var variantId = room.Options.VariantId!;
        var capacity = seating.Capacity;
        var seats = Enumerable.Range(0, capacity).Select(seating.PlayerAt).ToArray();
        var first = L12VariantPolicy.For(room.IsSandbox ? "sandbox" : "friendly", variantId)!.FirstSeats;
        var sides = Enumerable.Range(0, capacity).Select(i => i < first ? 0 : 1).ToArray();

        IReadOnlyList<L12VariantCardCount> conflicts =
            viewer.IsSpectator || viewer.PlayerIndex is not int viewerIndex || viewerIndex < 0
                ? Array.Empty<L12VariantCardCount>()
                : TeamConflicts(room, viewerIndex);

        return new
        {
            variantId,
            capacity,
            revision = seating.Revision,
            seats,
            sides,
            conflicts,
        };
    }
}
