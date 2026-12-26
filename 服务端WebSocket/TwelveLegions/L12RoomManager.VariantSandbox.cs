namespace TwelveLegions.Server;

public sealed partial class L12RoomManager
{
    private async Task<IReadOnlyList<OutgoingMessage>> CreateVariantSandboxAsync(
        Session session, L12SandboxRequest request, L12OperationsPolicySnapshot policy)
    {
        var variantId = request.VariantId;
        if (string.IsNullOrWhiteSpace(variantId)
            || string.Equals(variantId, L12VariantPolicy.StandardVariant, StringComparison.Ordinal))
        {
            return Error(session.Id, L12VariantPolicy.InvalidVariantMessage, "sandboxRejected");
        }

        var rule = L12VariantPolicy.For("sandbox", variantId);
        if (rule is null)
            return Error(session.Id, L12VariantPolicy.InvalidVariantMessage, "sandboxRejected");

        if (request.PlayerDeck is not null || request.OpponentDeck is not null)
        {
            return Error(session.Id, "变体沙盒不能同时传入我方牌库或对手牌库，请使用席位牌库", "sandboxRejected");
        }

        var seatSubmissions = request.SeatDecks;
        if (seatSubmissions is null || seatSubmissions.Count != rule.Players)
        {
            return Error(session.Id, $"席位牌库数量必须等于规则人数（{rule.Players}）", "sandboxRejected");
        }

        for (var seat = 0; seat < rule.Players; seat++)
        {
            if (seatSubmissions[seat] is null)
                return Error(session.Id, $"第 {seat + 1} 席为空席，不能建立变体沙盒", "sandboxRejected");
        }

        var seating = L12VariantSeating.InSeatOrder(variantId);
        if (seating.Count != rule.Players || seating.Capacity != rule.Players)
            return Error(session.Id, "变体席位初始化失败", "sandboxRejected");

        // SeatDecks 按物理席位顺序提交；逐席校验并保持物理席位索引。
        var decksBySeat = new L12PresetDeckDefinition[rule.Players];
        for (var seat = 0; seat < rule.Players; seat++)
        {
            var side = seat < rule.FirstSeats ? 0 : 1;
            bool withCity = variantId == L12VariantPolicy.FuryVariant
                || (variantId == L12VariantPolicy.DeityVariant && side == 0);
            if (!L12DeckValidator.TryValidate(_catalog, seatSubmissions[seat], out var deck, out var error,
                    policy.CardRestrictions, withCity: withCity))
            {
                var prefix = variantId == L12VariantPolicy.DeityVariant ? "主宰牌库无效" : "席位牌库无效";
                return Error(session.Id, $"{prefix}（第 {seat + 1} 席）：{error}", "deckRejected");
            }
            decksBySeat[seat] = deck;
        }

        if (variantId is L12VariantPolicy.DoubleDragonVariant or L12VariantPolicy.DeityVariant)
        {
            for (var side = 0; side < 2; side++)
            {
                var cards = new List<L12VariantCardCount>();
                var start = side == 0 ? 0 : rule.FirstSeats;
                var end = side == 0 ? rule.FirstSeats : rule.Players;
                if (end - start < 2) continue;
                for (var seat = start; seat < end; seat++)
                {
                    foreach (var cardId in decksBySeat[seat].CardIds)
                    {
                        var card = _catalog.Cards[cardId];
                        if (!string.Equals(card.Faction, "universal", StringComparison.Ordinal)) continue;
                        cards.Add(new L12VariantCardCount(card.NameZh, 1));
                    }
                }

                var conflicts = L12VariantSeating.Conflicts(cards);
                if (conflicts.Count > 0)
                {
                    var summary = string.Join("、", conflicts.Select(c => $"{c.Name}×{c.Copies}"));
                    return Error(session.Id, $"双头龙每队同名通用卡合计上限为3张：{summary}", "deckRejected");
                }
            }
        }

        var playerDecks = new L12PresetDeckDefinition[rule.Players];
        for (var player = 0; player < rule.Players; player++)
        {
            var seat = seating.SeatOf(player);
            if (seat < 0 || seat >= rule.Players)
                return Error(session.Id, "变体席位顺序无效", "sandboxRejected");
            playerDecks[player] = decksBySeat[seat];
        }

        Room? room = null;
        var virtualSessionIds = new List<Guid>();
        try
        {
            do
            {
                room = new Room
                {
                    Code = GenerateRoomCode(),
                    IsSandbox = true,
                    TrustedSandboxFixture = false,
                    GmControllerSessionId = session.Id,
                    OperationsPolicy = policy,
                    Seating = seating,
                    Options = new L12RoomOptions
                    {
                        MatchModeId = "sandbox",
                        VariantId = variantId,
                        Spectating = "disabled",
                        HandVisibility = "public",
                        DisasterMode = "all",
                        UseCardRestrictions = false,
                    },
                };
            }
            while (!_rooms.TryAdd(room.Code, room));

            room.Sessions.Add(session.Id);
            session.RoomCode = room.Code;
            session.PlayerIndex = 0;
            session.CustomDeck = playerDecks[0];
            session.SelectedDeckIndex = -1;

            var sessionsInOrder = new List<Session> { session };
            for (var player = 1; player < rule.Players; player++)
            {
                var virtualId = Guid.NewGuid();
                var virtualSession = new Session
                {
                    Id = virtualId,
                    Name = $"测试席位 {player + 1}",
                    RoomCode = room.Code,
                    PlayerIndex = player,
                    SelectedDeckIndex = 0,
                    CustomDeck = playerDecks[player],
                    IsVirtual = true,
                };
                _sessions[virtualId] = virtualSession;
                virtualSessionIds.Add(virtualId);
                room.Sessions.Add(virtualId);
                sessionsInOrder.Add(virtualSession);
            }

            ResetRoster(room);
            for (var index = 0; index < room.Ready.Length; index++)
                room.Ready[index] = true;

            var sandboxPreference = await ResolveResponsePreferenceAsync(session.AccountId);
            if (room.ResponsePreferenceSyncPending.Length > 0)
                room.ResponsePreferenceSyncPending[0] = sandboxPreference.SyncPending;

            var responseModes = Enumerable.Repeat(L12GameEngine.DefaultResponseMode, rule.Players).ToArray();
            responseModes[0] = sandboxPreference.Mode;

            room.Game = new L12GameEngine(
                _catalog, Guid.NewGuid().ToString("N"), room.Code, Random.Shared.Next(),
                sessionsInOrder.Select(member => member.Name).ToArray(), playerDecks,
                skipPreparation: false,
                disasterMode: "all", operationsPolicy: room.OperationsPolicy,
                stateFormatVersion: L12PersistenceContract.CurrentStateFormatVersion,
                effectPresentationSnapshot: CaptureEffectPresentationSnapshot(),
                alternateArtUrls: ResolveAlternateArtUrls(sessionsInOrder), utcNow: _utcNow,
                responseModes: responseModes,
                variantId: variantId);


            await _recorder.StartAsync(room.Game, "sandbox", session.AccountId);
        }
        catch (Exception persistenceError)
        {
            if (room is not null)
            {
                room.Closed = true;
                _rooms.TryRemove(room.Code, out _);
                foreach (var virtualSessionId in virtualSessionIds)
                    _sessions.TryRemove(virtualSessionId, out _);
                ClearRoomMembership(session);
            }
            L12Log.Error("roommanager",
                $"Variant sandbox ({room?.Code ?? "-"}): {persistenceError.Message}");
            return Error(session.Id, "沙盒录像暂时不可用，未建立未记录的沙盒", "sandboxRejected");
        }

        RecordRoomGameplayActivity(room!);
        return BroadcastRoom(room!).Concat(BroadcastGame(room!, forceCritical: true)).ToArray();
    }
}
