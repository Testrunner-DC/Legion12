using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TwelveLegions.Server;

public sealed partial class L12GameEngine : IL12MatchKernel
{
    internal const int MaximumSnapshotEvents = 128;

    /// <summary>玩家主动作出的决定。命中此集合的事件成为战报里的一行；其后的结算事件按 CauseSequence 折叠进该行。</summary>
    private static readonly HashSet<string> IntentEventTypes = new(StringComparer.Ordinal)
    {
        "play", "attack", "defense", "support", "response", "counter-set", "activation-declare",
        "prompt-resolved", "initiative-choice", "mulligan", "disaster-selected", "disaster-banned",
        "game-over",
    };

    private long? LastIntentSequence()
    {
        for (var index = State.Events.Count - 1; index >= 0; index--)
        {
            if (IntentEventTypes.Contains(State.Events[index].Type)) return State.Events[index].Sequence;
        }
        return null;
    }

    private void GrantStrongAttack(L12CardInstance card)
    {
        var alreadyAppliedToCurrentAttack = L12StructuredCardSemantics.HasEffectiveStrongAttack(card);
        card.HasStrongAttack = true;

        var pending = State.PendingDefense;
        if (!alreadyAppliedToCurrentAttack
            && pending is not null
            && pending.AttackerInstanceId == card.InstanceId
            && pending.Target.Type == "master")
        {
            pending.MasterDamage += 1;
        }
    }
    private readonly L12Catalog _catalog;
    private readonly Random _random;
    private readonly bool _autoPassEmptyResponses;
    private readonly bool _concealHiddenResponseAvailability;
    // Deck appearance selections are runtime input, so keep them beside the
    // engine for cards that are generated after the initial deck is built.
    private readonly IReadOnlyDictionary<string, string>[] _alternateArtUrls;
    private readonly Func<DateTimeOffset> _utcNow;
    private long _cachedHashRevision = long.MinValue;
    private int _cachedHashEventCount = -1;
    private string? _cachedStateHash;
    private long _preparedProjectionRevision = long.MinValue;
    private readonly List<L12ActionEvent> _unpersistedEvents = [];

    internal long RandomDrawCount => _random switch
    {
        L12DeterministicRandom stable => stable.DrawCount,
        _ => 0,
    };
    internal L12RandomState? RandomState => (_random as L12DeterministicRandom)?.CaptureState();
    internal long CardFactSignalSequence => _cardFactSignalSequence;
    internal IReadOnlyList<L12ActionEvent> UnpersistedEvents => _unpersistedEvents;
    internal bool AutoPassEmptyResponses => _autoPassEmptyResponses;
    internal bool ConcealHiddenResponseAvailability => _concealHiddenResponseAvailability;

    /// <summary>
    /// 没有理论合法响应时，正式对局自动让过优先权。
    /// 响应窗口是否出现另由主宰可用卡池与公开场面决定，不能读取隐藏卡牌身份。
    /// 个别协议测试仍可显式传入 false，以覆盖始终建立匿名窗口的底层协议。
    /// </summary>
    public static bool AutoPassEmptyResponsesByDefault { get; set; } = true;

    public L12GameState State { get; }

    // 展示名覆盖：房间投影前用账号当前名覆盖开局快照名；对局历史、日志与结算仍保留开局名。
    private string?[]? displayNameOverrides;

    /// <summary>房间投影前同步账号当前名；传 null 恢复开局快照名。仅投影用，不进内核公开面。</summary>
    internal void SetDisplayNameOverrides(string?[]? names) => displayNameOverrides = names;

    private string ProjectedName(L12PlayerState player)
    {
        var names = displayNameOverrides;
        if (names is null || player.PlayerIndex < 0 || player.PlayerIndex >= names.Length) return player.Name;
        var overridden = names[player.PlayerIndex];
        return string.IsNullOrWhiteSpace(overridden) ? player.Name : overridden!;
    }

    public L12GameEngine(
        L12Catalog catalog,
        string matchId,
        string roomCode,
        int seed,
        string[] playerNames,
        int[] deckIndexes,
        bool skipPreparation = false,
        string disasterMode = "all",
        bool? autoPassEmptyResponses = null,
        bool? concealHiddenResponseAvailability = null,
        L12OperationsPolicySnapshot? operationsPolicy = null,
        int stateFormatVersion = 0,
        IReadOnlyList<L12FrozenEffectPresentation>? effectPresentationSnapshot = null,
        IReadOnlyDictionary<string, string>[]? alternateArtUrls = null,
        Func<DateTimeOffset>? utcNow = null,
        IReadOnlyList<string>? responseModes = null)
        : this(catalog, matchId, roomCode, seed, playerNames,
            deckIndexes.Select(catalog.DeckAt).ToArray(), skipPreparation, disasterMode, autoPassEmptyResponses,
            concealHiddenResponseAvailability, operationsPolicy, stateFormatVersion, effectPresentationSnapshot,
            alternateArtUrls, utcNow, responseModes)
    {
    }

    public L12GameEngine(
        L12Catalog catalog,
        string matchId,
        string roomCode,
        int seed,
        string[] playerNames,
        L12PresetDeckDefinition[] decks,
        bool skipPreparation = false,
        string disasterMode = "all",
        bool? autoPassEmptyResponses = null,
        bool? concealHiddenResponseAvailability = null,
        L12OperationsPolicySnapshot? operationsPolicy = null,
        int stateFormatVersion = 0,
        IReadOnlyList<L12FrozenEffectPresentation>? effectPresentationSnapshot = null,
        IReadOnlyDictionary<string, string>[]? alternateArtUrls = null,
        Func<DateTimeOffset>? utcNow = null,
        IReadOnlyList<string>? responseModes = null)
        : this(catalog, matchId, roomCode, seed, playerNames, decks, null, skipPreparation, disasterMode,
            autoPassEmptyResponses, concealHiddenResponseAvailability, operationsPolicy, stateFormatVersion,
            effectPresentationSnapshot, alternateArtUrls, utcNow, responseModes) { }

    internal L12GameEngine(
        L12Catalog catalog,
        string matchId,
        string roomCode,
        int seed,
        string[] playerNames,
        L12PresetDeckDefinition[] decks,
        string? variantId,
        bool skipPreparation = false,
        string disasterMode = "all",
        bool? autoPassEmptyResponses = null,
        bool? concealHiddenResponseAvailability = null,
        L12OperationsPolicySnapshot? operationsPolicy = null,
        int stateFormatVersion = 0,
        IReadOnlyList<L12FrozenEffectPresentation>? effectPresentationSnapshot = null,
        IReadOnlyDictionary<string, string>[]? alternateArtUrls = null,
        Func<DateTimeOffset>? utcNow = null,
        IReadOnlyList<string>? responseModes = null)
    {
        var variant = variantId is null ? null : L12VariantPolicy.For("friendly", variantId)
            ?? throw new ArgumentException(L12VariantPolicy.InvalidVariantMessage, nameof(variantId));
        int playerCount = variant?.Players ?? 2;
        if (variant is not null && (playerNames.Length != playerCount || decks.Length != playerCount))
            throw new ArgumentException("玩家人数或牌库数量与玩法不符");
        if (playerNames.Length != playerCount || decks.Length != playerCount)
            throw new ArgumentException("十二军团对战需要两名玩家和两副牌库");
        _catalog = catalog;
        _random = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion
            ? new L12DeterministicRandom(seed)
            : new Random(seed);
        _autoPassEmptyResponses = autoPassEmptyResponses ?? AutoPassEmptyResponsesByDefault;
        _concealHiddenResponseAvailability = concealHiddenResponseAvailability ?? !skipPreparation;
        _alternateArtUrls = alternateArtUrls?.Length == playerCount
            ? alternateArtUrls.Select(urls => urls ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)).ToArray()
            : Enumerable.Range(0, playerCount).Select(_ => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)).ToArray();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        State = new L12GameState
        {
            StateFormatVersion = stateFormatVersion,
            ReportRounds = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion ? [] : null,
            PresentationFactProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            MovementOriginProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            OwnerTurnEndModifierProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            // Human's latest local scope: deployment drains all live games, so
            // every newly created V2 game uses the qualified reduction ledger.
            // No old-game migration, worker or resident legacy engine is added.
            // Existing checkpoint restore still reads its persisted flag verbatim.
            TimedTroopsReductionAbsorptionProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            AttackBuffLogProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            SourceVacatedEntrySlotProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            LibraryReturnFactsProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            TachibanaDeathFieldCostProtocolEnabled = stateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion,
            MatchId = matchId,
            RoomCode = roomCode,
            Seed = seed,
            DisasterMode = NormalizeDisasterMode(disasterMode),
            OperationsPolicy = operationsPolicy ?? L12OperationsPolicyDefaults.FromCatalog(catalog),
            EffectPresentationSnapshot = effectPresentationSnapshot is { Count: > 0 }
                ? effectPresentationSnapshot.ToList()
                : null,
            ActivePlayer = 0,
            FirstPlayer = 0,
            Players = Enumerable.Range(0, playerCount).Select(i =>
                BuildPlayer(i, playerNames[i], decks[i], alternateArtUrls?.ElementAtOrDefault(i))).ToArray(),
            PlayerResponseModes = responseModes?.Count == playerCount
                && responseModes.Any(mode => mode != DefaultResponseMode)
                ? responseModes.Select(mode => IsValidResponseMode(mode) ? mode : DefaultResponseMode).ToArray()
                : null,
        };

        if (variant is not null) InitializeVariantSetup(variantId!);
        if (variant?.FirstSideAlwaysStarts == true) State.DiceWinner = 0;
        else RollInitiative();
        if (variant is not null && State.DiceWinner == 1) State.DiceWinner = variant.FirstSeats;
        if (skipPreparation)
        {
            State.FirstPlayer = State.DiceWinner;
            State.ActivePlayer = State.FirstPlayer;
            PrepareLibrariesAndHands(applyOptionalSetupDefaults: true);
            State.Phase = L12Phase.Mulligan;
            AddEvent("match-created", null, $"对局创建，玩家 {State.FirstPlayer + 1} 先手（测试准备捷径）");
        }
        else
        {
            if (variant is not null || State.DisasterMode != "none") BuildDisasterPool();
            if (variant?.FirstSideAlwaysStarts == true)
            {
                AddEvent("initiative", 0, "主神先攻");
                BeginVariantDisasters();
                return;
            }
            State.Phase = L12Phase.Initiative;
            AddEvent("initiative", State.DiceWinner,
                $"掷骰结果：{State.Players[0].Name} {State.InitiativeRolls[0]}，{State.Players[variant?.FirstSeats ?? 1].Name} {State.InitiativeRolls[1]}；{State.Players[State.DiceWinner].Name} 选择先后手");
            CreatePrompt(State.DiceWinner, "initiative", "选择先攻或后攻", ["first", "second"], 1, 1,
                "setup-initiative", isPrivate: false);
        }
    }

    private L12GameEngine(L12Catalog catalog, L12GameState state, L12RandomState randomState,
        long cardFactSignalSequence, bool autoPassEmptyResponses,
        bool concealHiddenResponseAvailability, Func<DateTimeOffset>? utcNow,
        IReadOnlyDictionary<string, string>[]? alternateArtUrls)
    {
        _catalog = catalog;
        State = state;
        _random = new L12DeterministicRandom(randomState);
        _cardFactSignalSequence = cardFactSignalSequence;
        _autoPassEmptyResponses = autoPassEmptyResponses;
        _concealHiddenResponseAvailability = concealHiddenResponseAvailability;
        _alternateArtUrls = alternateArtUrls?.Length == state.Players.Length
            ? alternateArtUrls.Select(urls => urls ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)).ToArray()
            : Enumerable.Range(0, state.Players.Length).Select(_ => (IReadOnlyDictionary<string, string>)new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)).ToArray();
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    // Keep the historical reflection/test contract at seven parameters. The
    // alternate-art-aware recovery path has a distinct name so reflection
    // callers do not become ambiguous when optional parameters are added.
    internal static L12GameEngine RestoreCheckpoint(L12Catalog catalog, string stateJson,
        L12RandomState randomState, long cardFactSignalSequence,
        bool autoPassEmptyResponses = true, bool concealHiddenResponseAvailability = true,
        Func<DateTimeOffset>? utcNow = null)
        => RestoreCheckpointWithAlternateArt(catalog, stateJson, randomState, cardFactSignalSequence,
            autoPassEmptyResponses, concealHiddenResponseAvailability, utcNow, null);

    internal static L12GameEngine RestoreCheckpointWithAlternateArt(L12Catalog catalog, string stateJson,
        L12RandomState randomState, long cardFactSignalSequence,
        bool autoPassEmptyResponses = true, bool concealHiddenResponseAvailability = true,
        Func<DateTimeOffset>? utcNow = null,
        IReadOnlyDictionary<string, string>[]? alternateArtUrls = null)
    {
        var state = JsonSerializer.Deserialize<L12GameState>(stateJson, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        }) ?? throw new InvalidDataException("对局检查点状态为空");
        L12PersistenceContract.EnsureCheckpointRecoverySupported(state.StateFormatVersion);
        if (state.Variant is not null) RestoreVariantLinks(catalog, state);
        else if (state.Players is null || state.Players.Length != 2 || state.Players.Any(player => player is null
            || player.Field is null || player.Field.Length != 2
            || player.Field.Any(row => row is null || row.Length != 3)))
            throw new InvalidDataException("对局检查点战场结构无效，不能以空战场恢复");
        ValidateCheckpointCardInstances(state);
        return new L12GameEngine(catalog, state, randomState, cardFactSignalSequence,
            autoPassEmptyResponses, concealHiddenResponseAvailability, utcNow, alternateArtUrls);
    }

    private static void ValidateCheckpointCardInstances(L12GameState state)
    {
        ValidateTroopsReductionCombats(state);
        var locations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(L12CardInstance card, string zone)
        {
            ValidateTroopsReductionCard(state, card);
            foreach (var modifier in card.TimedModifiers)
                if (modifier.OwnerTurnEndExpiry is { } expiry
                    && (!state.OwnerTurnEndModifierProtocolEnabled || (uint)expiry.Controller >= (uint)state.Players.Length
                        || expiry.GrantedTurnSerial < 0 || expiry.GrantedTurnSerial > state.TurnSerial))
                    throw new InvalidDataException("对局检查点的所属回合期限无效");
            if (!locations.TryAdd(card.InstanceId, zone))
                throw new InvalidDataException(
                    $"对局检查点存在重复卡牌实例 {card.InstanceId}（{locations[card.InstanceId]} / {zone}）");
            foreach (var attached in card.AttachedCards)
                Add(attached, $"{zone}:attached:{card.InstanceId}");
        }

        foreach (var player in state.Players)
        {
            if (player.TachibanaDeathFieldCostGrantedTurns is { } grants
                && (!state.TachibanaDeathFieldCostProtocolEnabled || grants.Count == 0
                    || grants.Any(turn => turn < 0 || turn > state.TurnSerial)))
                throw new InvalidDataException("对局检查点的立花誾千代阵亡期限无效");
            var prefix = $"player:{player.PlayerIndex}";
            foreach (var card in player.Library) Add(card, $"{prefix}:library");
            foreach (var card in player.Hand) Add(card, $"{prefix}:hand");
            if (state.Variant is { } setup)
            {
                if (setup.CityCards[player.PlayerIndex] is { } city) Add(city, $"{prefix}:city");
                foreach (var armor in setup.CityArmors[player.PlayerIndex]) Add(armor, $"{prefix}:armor");
            }
            if (state.Variant is not { } v || Array.IndexOf(v.SeatSides, v.SeatSides[player.PlayerIndex]) == player.PlayerIndex)
            {
                for (var row = 0; row < player.Field.Length; row++)
                for (var slot = 0; slot < player.Field[row].Length; slot++)
                    if (player.Field[row][slot] is { } card) Add(card, $"{prefix}:field:{row}:{slot}");
            }
            if (player.Relic is { } relic) Add(relic, $"{prefix}:relic");
            if (player.MasterLegionState is { } master) Add(master, $"{prefix}:master");
            foreach (var card in player.ExtraRelics) Add(card, $"{prefix}:extra-relic");
            foreach (var card in player.Resolving) Add(card, $"{prefix}:resolving");
            foreach (var card in player.Graveyard) Add(card, $"{prefix}:graveyard");
            foreach (var card in player.Removed) Add(card, $"{prefix}:removed");
            foreach (var card in player.SpecialZones.GodPower) Add(card, $"{prefix}:god-power");
            foreach (var card in player.SpecialZones.Trials) Add(card, $"{prefix}:trials");
            foreach (var card in player.SpecialZones.CanopicProgress) Add(card, $"{prefix}:canopic");
        }
    }

    public const string DefaultResponseMode = "default";
    public const string ValidOnlyResponseMode = "valid-only";
    public const string InvalidFiveSecondsResponseMode = "invalid-five-seconds";

    public static bool IsValidResponseMode(string? mode)
        => mode is DefaultResponseMode or ValidOnlyResponseMode or InvalidFiveSecondsResponseMode;

    public string ResponseModeFor(int playerIndex)
    {
        if ((uint)playerIndex >= (uint)State.Players.Length) throw new ArgumentOutOfRangeException(nameof(playerIndex));
        return State.PlayerResponseModes?.ElementAtOrDefault(playerIndex) is { } mode
               && IsValidResponseMode(mode) ? mode : DefaultResponseMode;
    }

    internal CommandResult ApplyResponsePreference(int playerIndex, string? mode)
        => ExecuteRecordedCommand(() => ApplyResponsePreferenceCore(playerIndex, mode));

    private CommandResult ApplyResponsePreferenceCore(int playerIndex, string? mode)
    {
        if ((uint)playerIndex >= (uint)State.Players.Length || !IsValidResponseMode(mode))
            return CommandResult.Reject("响应设置无效");
        if (ResponseModeFor(playerIndex) == mode) return CommandResult.Ok();
        var modes = State.PlayerResponseModes?.Length == State.Players.Length
            ? [.. State.PlayerResponseModes]
            : Enumerable.Repeat(DefaultResponseMode, State.Players.Length).ToArray();
        modes[playerIndex] = mode!;
        State.PlayerResponseModes = modes.All(item => item == DefaultResponseMode) ? null : modes;
        State.Revision++;
        return CommandResult.Ok();
    }

    internal void RestoreResponsePreference(string[]? playerResponseModes, long revision)
    {
        State.PlayerResponseModes = playerResponseModes is null ? null : [.. playerResponseModes];
        State.Revision = revision;
    }

    internal void MarkEventsPersisted(long throughSequence)
        => _unpersistedEvents.RemoveAll(item => item.Sequence <= throughSequence);

    internal void MarkCardFactsPersisted(long throughSequence)
    {
        if (State.StateFormatVersion < L12PersistenceContract.MinimumCheckpointRecoveryVersion) return;
        _cardFactSignals.RemoveAll(item => item.Sequence <= throughSequence);
    }

    public CommandResult Handle(int playerIndex, L12Command command)
        => ExecuteRecordedCommand(() => State.Variant is null ? HandleCore(playerIndex, command) : HandleVariantCommand(playerIndex, command));

    private CommandResult HandleCore(int playerIndex, L12Command command)
    {
        if ((uint)playerIndex >= (uint)State.Players.Length) return CommandResult.Reject("无效玩家");
        if (State.Phase == L12Phase.GameOver) return CommandResult.Reject("对局已经结束");
        var ownedPromptBeforeReconcile = command.Type == "resolvePrompt"
            && !string.IsNullOrWhiteSpace(command.PromptId)
            && State.PendingPrompts.Any(prompt => prompt.PromptId == command.PromptId
                && prompt.PlayerIndex == playerIndex);
        var reconciledPendingTransactions = WithinEffectWorkDispatch(ReconcilePendingActivationTransactions);
        // The queues are checkpointed, but the dispatch wakeup is process-local.
        // Recover before considering the next player's action, never in a viewer projection.
        if (playerIndex == State.ActivePlayer && command.Type != "surrender" && HasStrandedMainTriggers())
        {
            RequestStackProgress();
            State.Revision++;
            CheckWinner();
            return CommandResult.Reject("已恢复待结算的触发效果，请先完成结算");
        }
        if (reconciledPendingTransactions) State.Revision++;

        // Capture this before resolving the command: a disaster prompt/stack item may be
        // removed during resolution, but deaths caused by that disaster must still not
        // create death/leave triggers.
        var suppressStateDeathTriggers = State.Phase == L12Phase.Disaster
            || State.EffectStack.Any(item => item.Trigger == "disaster")
            || (command.Type == "resolvePrompt"
                && State.PendingPrompts.Any(prompt => prompt.PromptId == command.PromptId
                    && prompt.Continuation == "disaster-effect"));

        // State-based deaths and resource triggers caused by this command are
        // still current effect work. Publish the next stack/disaster boundary
        // only after these producers have registered all of their successors,
        // and before the command revision is incremented.
        var result = WithinEffectWorkDispatch(() =>
        {
            var dispatched = command.Type switch
            {
                // If authoritative reconciliation invalidated the exact prompt that this
                // player was submitting, the requested choice can no longer have an effect.
                // Treat that stale acknowledgement as idempotently accepted: the orphan was
                // already removed and its combat/stack continuation was safely resumed.
                "resolvePrompt" when ownedPromptBeforeReconcile
                    && State.PendingPrompts.All(prompt => prompt.PromptId != command.PromptId) => CommandResult.Ok(),
                "resolvePrompt" => ResolvePrompt(playerIndex, command),
                "mulligan" => Mulligan(playerIndex, command.CardInstanceIds ?? []),
                "advancePhase" => CommandResult.Reject("触发天灾至主要阶段由服务器自动结算"),
                // Only a completed activation or its saved payment prompt can carry
                // a composite declaration. Player commands must use the selection flow.
                "playCard" when command.Choice?.StartsWith(CompositePlanChoicePrefix, StringComparison.Ordinal) == true
                    => CommandResult.Reject("请通过当前询问完成复合效果声明"),
                "playCard" => PlayCard(playerIndex, command),
                "attack" => Attack(playerIndex, command),
                "resolveDefense" => ResolveDefense(playerIndex, command),
                "move" => Move(playerIndex, command),
                "cavalryMove" => CavalryMove(playerIndex, command),
                "activateAbility" => ActivateAbility(playerIndex, command),
                "flipHidden" => FlipHidden(playerIndex, command.CardInstanceId),
                "endTurn" => EndTurn(playerIndex),
                "surrender" => Surrender(playerIndex),
                _ => CommandResult.Reject("未知操作"),
            };

            if (dispatched.Accepted)
            {
                if (State.Phase != L12Phase.GameOver)
                {
                    ResolveStateBasedLegionDeaths(suppressStateDeathTriggers);
                    FlushStarterResourceTriggerBatches();
                }
            }
            return dispatched;
        });
        if (result.Accepted)
        {
            if (State.Variant is { } variant && command.Type != "endTurn") variant.EndMask = 0;
            // Do not publish a main-phase boundary with no decision owner while
            // the last stack item has left trigger work behind.
            if (HasStrandedMainTriggers()) RequestStackProgress();
            State.Revision++;
            CheckWinner();
        }
        foreach (var player in State.Players) player.MasterMoraleWaiverCredit = 0;
        return result;
    }

    public L12GameSnapshot SnapshotFor(int viewer) => SnapshotForInternal(viewer, spectator: false, L12RecipientVisibility.Policy.Player);

    public L12GameSnapshot SnapshotForGm(int viewer) => SnapshotForInternal(viewer, spectator: false, L12RecipientVisibility.Policy.Gm);

    /// <summary>
    /// 观战视角（被观战者的玩家索引）。内核端口签名被架构契约冻结，因此不通过参数传递，
    /// 由房间层在投影前设置该属性；默认 0 与旧行为一致。
    /// </summary>
    internal int SpectatorPerspective { get; set; }

    public L12GameSnapshot SnapshotForSpectator()
        => SnapshotForInternal(-1, spectator: true, L12RecipientVisibility.Policy.PublicSpectator, SpectatorPerspective);

    public L12GameSnapshot SnapshotForReferee()
        => SnapshotForInternal(-1, spectator: true, L12RecipientVisibility.Policy.Referee, SpectatorPerspective);

    private L12GameSnapshot SnapshotForInternal(int viewer, bool spectator, L12RecipientVisibility.Policy visibility,
        int viewerPerspective = 0)
    {
        if (WithinEffectWorkDispatch(ReconcilePendingActivationTransactions)) State.Revision++;
        if (State.StateFormatVersion < L12PersistenceContract.MinimumCheckpointRecoveryVersion)
            RecalculateContinuousTroops();
        else PrepareV2ProjectionState();
        var actingSeat = visibility.DeckOrder ? State.ActivePlayer : viewer;
        Dictionary<string, int>? masterAttackPreview = null;
        Dictionary<string, string[]> attacks = spectator || !visibility.LegalActions
            ? [] : BuildLegalAttackTargets(actingSeat, out masterAttackPreview);
        var players = State.Players.Select((player, index) => !spectator && (index == viewer || visibility.DeckOrder)
            ? (object)new
            {
                player.PlayerIndex, Name = ProjectedName(player), DeckName = State.Variant is null ? player.DeckName : string.Empty, player.Faction,
                master = MasterSnapshot(player),
                factionEffect = FactionEffectSnapshot(player),
                libraryCount = player.Library.Count, libraryTop = L12ActiveDisasterRules.LibraryFlipped(State.ActiveDisaster?.CardId) ? player.Library.FirstOrDefault() : null,
                hand = SnapshotPlayableHand(index, out var promotionOptions), promotionOptions, player.MoraleDeck,
                morale = SnapshotMorale(player),
                field = SnapshotField(player, viewer, visibility.CoveredBattlefieldIdentity), Relic = ProjectTroopsCard(player.Relic), ExtraRelics = player.ExtraRelics.Select(card => ProjectTroopsCard(card)).ToArray(), Resolving = player.Resolving.Select(card => ProjectTroopsCard(card)).ToArray(), Graveyard = SnapshotGraveyard(player), Removed = player.Removed.Select(card => ProjectTroopsCard(card)).ToArray(), specialZones = SpecialZonesSnapshot(player, index, viewer, visibility.AllDisasters),
                player.TemporaryMorale, spendableResourceCount = ActiveResourceCount(player), player.NextLegionChargeMaxCost, player.NextLegionEntryDiscount, player.NextS2PromotionGodPowerDiscount, player.MulliganDone,
            }
            : visibility.BothHands ? (object)new
            {
                player.PlayerIndex, Name = ProjectedName(player), player.DeckName, player.Faction,
                master = MasterSnapshotCore(player, includeActions: false), factionEffect = FactionEffectSnapshotCore(player, includeActions: false),
                libraryCount = player.Library.Count, libraryTop = L12ActiveDisasterRules.LibraryFlipped(State.ActiveDisaster?.CardId) && player.Library.FirstOrDefault() is { } visibleTop ? SnapshotDisplayOnlyCard(visibleTop) : null,
                hand = SnapshotObserverHand(index), handCount = player.Hand.Count,
                moraleDeckCount = player.MoraleDeck.Count, morale = SnapshotMorale(player),
                field = SnapshotFieldCore(player, viewer, visibility.CoveredBattlefieldIdentity, includeActions: false),
                Relic = player.Relic is null ? null : SnapshotDisplayOnlyCard(player.Relic),
                ExtraRelics = player.ExtraRelics.Select(SnapshotDisplayOnlyCard).ToArray(),
                Resolving = player.Resolving.Select(SnapshotDisplayOnlyCard).ToArray(),
                Graveyard = SnapshotGraveyardCore(player, includeActions: false),
                graveyardCount = player.Graveyard.Count, removedCount = player.Removed.Count,
                specialZones = SpecialZonesSnapshotCore(player, index, viewer, visibility.AllDisasters, includeActions: false),
                player.TemporaryMorale, player.MulliganDone,
            }
            : new
            {
                player.PlayerIndex, Name = ProjectedName(player), player.DeckName, player.Faction,
                master = MasterSnapshot(player),
                factionEffect = FactionEffectSnapshot(player),
                libraryCount = player.Library.Count, libraryTop = L12ActiveDisasterRules.LibraryFlipped(State.ActiveDisaster?.CardId) ? player.Library.FirstOrDefault() : null,
                handCount = player.Hand.Count,
                moraleDeckCount = player.MoraleDeck.Count, morale = SnapshotMorale(player),
                field = SnapshotField(player, viewer, visibility.CoveredBattlefieldIdentity), Relic = ProjectTroopsCard(player.Relic), ExtraRelics = player.ExtraRelics.Select(card => ProjectTroopsCard(card)).ToArray(), Resolving = player.Resolving.Select(card => ProjectTroopsCard(card)).ToArray(), Graveyard = SnapshotGraveyard(player), graveyardCount = player.Graveyard.Count,
                removedCount = player.Removed.Count, specialZones = SpecialZonesSnapshot(player, index, viewer, visibility.AllDisasters), player.TemporaryMorale, spendableResourceCount = ActiveResourceCount(player), player.NextLegionChargeMaxCost, player.NextLegionEntryDiscount, player.NextS2PromotionGodPowerDiscount, player.MulliganDone,
            }).ToArray();

        var projectionNow = _utcNow().ToUniversalTime();
        var prompts = State.PendingPrompts
            .Where(prompt => !spectator && (prompt.PlayerIndex == viewer || visibility.PrivatePrompts))
            .Select(prompt => (object)new
            {
                prompt.PromptId, prompt.PlayerIndex, prompt.Kind, prompt.Text, prompt.ValidChoices,
                prompt.MinChoose, prompt.MaxChoose, Data = ProjectTargetPromptData(prompt, viewer), prompt.ChoiceLabels,
                prompt.Presentation,
                autoClose = ResponseAutoCloseView(prompt, projectionNow),
                prompt.ActivationId, prompt.SourceInstanceId, prompt.SourceCardId,
                prompt.Step, prompt.CreatedRevision, prompt.Controller,
            }).ToArray();
        // 对手正在处理任何选择时都给出不泄露私密候选内容的等待状态。
        var waitingPromptSource = visibility.PrivatePrompts
            ? null
            : State.PendingPrompts.FirstOrDefault(prompt => (spectator || prompt.PlayerIndex != viewer)
                && !prompt.Data.ContainsKey(PrivateTriggerDeclaration));
        object? waitingPrompt = waitingPromptSource is null ? null : new
        {
            waitingPromptSource.PlayerIndex,
            playerName = State.Players[waitingPromptSource.PlayerIndex].Name,
            waitingPromptSource.Kind,
            waitingSummary = waitingPromptSource.Presentation?.WaitingSummary,
        };
        if (State.Variant?.PendingChoice?.Prompt is { } required)
        {
            var visible = !spectator && (required.PlayerIndex == viewer || visibility.PrivatePrompts);
            prompts = visible ? [new
            {
                required.PromptId, required.PlayerIndex, Kind = "choice", required.Text, required.ValidChoices,
                MinChoose = 1, MaxChoose = 1, Data = new { choiceMode = "instant" }, ChoiceLabels = required.Labels
            }] : [];
            waitingPrompt = visible ? null : new
            {
                required.PlayerIndex, playerName = State.Players[required.PlayerIndex].Name,
                Kind = "choice", waitingSummary = "正在选择"
            };
        }
        var stack = State.EffectStack.Select(item =>
        {
            var privateHandCard = item.Data.GetValueOrDefault("eventType") == "effect-hand-add";
            var publicTargets = PublicResponseTargets(item, spectator ? -1 : viewer).ToArray();
            return (object)new
            {
                item.StackItemId, item.Controller,
                SourceInstanceId = privateHandCard ? string.Empty : item.SourceInstanceId,
                SourceCardId = privateHandCard ? string.Empty : item.SourceCardId,
                SourceName = item.SourceName,
                item.Trigger,
                Text = item.Text,
                item.Negated, Targets = privateHandCard ? [] : item.Targets,
                publicTargetLabels = publicTargets.Select(target => target.Label).ToArray(),
                publicTargetIds = publicTargets.Where(target => target.OnField
                        && IsCurrentPublicResponseTarget(target.Id))
                    .Select(target => target.Id).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
            };
        }).ToArray();

        var recentEvents = State.Events
            .TakeLast(MaximumSnapshotEvents)
            .Where(actionEvent => L12RecipientVisibility.CanSeeActionEvent(actionEvent, viewer, visibility.PrivateHandEvents))
            .Select(actionEvent => FilterDisasterEvent(actionEvent, viewer, visibility.AllDisasters, visibility.PrivateHandEvents))
            .ToArray();
        var recipientEvents = recentEvents.ToDictionary(actionEvent => actionEvent.Sequence);
        recentEvents = recentEvents
            .Select(actionEvent => L12RecipientVisibility.ProjectPresentationFactReferences(actionEvent, recipientEvents))
            .ToArray();
        var lastAction = State.LastAction is null
            || !L12RecipientVisibility.CanSeeActionEvent(State.LastAction, viewer, visibility.PrivateHandEvents)
            ? null
            : FilterDisasterEvent(State.LastAction, viewer, visibility.AllDisasters, visibility.PrivateHandEvents);
        if (lastAction is not null)
            lastAction = L12RecipientVisibility.ProjectPresentationFactReferences(lastAction, recipientEvents);

        var displayOnlyCards = spectator && visibility.BothHands;
        return new L12GameSnapshot(
            State.MatchId, State.RoomCode, State.OperationsPolicy.Version,
            spectator ? Math.Clamp(viewerPerspective, 0, 1) : viewer,
            State.Revision, State.ActivePlayer,
            State.FirstPlayer, State.DiceWinner, State.InitiativeRolls, State.Phase, State.Round, State.TurnSerial,
            State.DisasterMode, State.DisasterValue,
            displayOnlyCards && State.ActiveDisaster is { } active ? SnapshotDisplayOnlyCard(active) : State.ActiveDisaster,
            State.DisasterDeck.Select(CardBackSnapshot).ToArray(),
            State.BannedDisasters.Select(card => (object)(displayOnlyCards ? SnapshotDisplayOnlyCard(card) : card)).ToArray(),
            State.RemovedDisasters.Select(card => (object)(displayOnlyCards ? SnapshotDisplayOnlyCard(card) : card)).ToArray(),
            State.RevealedDisasters.Select(card => (object)(displayOnlyCards ? SnapshotDisplayOnlyCard(card) : card)).ToArray(),
            BuildChosenDisasterSnapshot(viewer, visibility.AllDisasters, displayOnlyCards),
            BuildSessionDisasterSnapshot(viewer, visibility.AllDisasters, displayOnlyCards),
            State.DisasterPreparationStep,
            waitingPrompt, prompts, stack, State.PendingDefense?.ForSnapshot(viewer, visibility.BothHands), State.Winner, State.WinnerReason, players, lastAction,
            recentEvents, attacks, ComputeStateHash())
        {
            Variant = State.Variant is not { } variant ? null : new
            {
                variant.VariantId, variant.EndMask,
                seats = variant.SeatSides.ToArray(),
                cities = variant.CityCards.Select(card => card?.CardId).ToArray(),
                cityStates = variant.CityCards.Select((card, seat) => card is null ? null : new
                {
                    card.InstanceId, card.Name, card.Tapped, card.EffectText,
                    abilities = !spectator && (viewer == seat || visibility.PrivatePrompts)
                        ? BuildAbilityViews(State.Players[seat], card.CardId, card.InstanceId)
                        : []
                }).ToArray(),
                armor = variant.CityArmors.Select(list => list.Select(card =>
                    new { card.InstanceId, card.CardId }).ToArray()).ToArray(),
                sharedAvailable = variant.VariantId == "deity" && !variant.SharedTapped,
            },
            BattleReport = spectator ? null : FinalReport(),
            MasterAttackPreview = masterAttackPreview,
            LegionPlacementRows = L12ActiveDisasterRules.ForbidsBackRowLegionPlacement(State.ActiveDisaster?.CardId)
                ? [0] : [0, 1],
        };
    }

    private L12PromptAutoCloseView? ResponseAutoCloseView(L12Prompt prompt, DateTimeOffset serverNowUtc)
    {
        var window = State.ResponseWindow;
        if (window?.AutoCloseDeadlineUtc is not { } deadline
            || window.AutoClosePromptId != prompt.PromptId
            || window.AutoCloseStackItemId != prompt.StackItemId
            || window.AutoClosePriorityPlayer != prompt.PlayerIndex
            || window.PriorityPlayer != prompt.PlayerIndex)
            return null;
        return new L12PromptAutoCloseView("no-valid-response", deadline, serverNowUtc);
    }

    private object[] BuildChosenDisasterSnapshot(int viewer, bool revealAll, bool displayOnlyCards = false)
        => State.ChosenDisasters.Select(card => DisasterVisibilitySnapshot(card, viewer, revealAll, displayOnlyCards)).ToArray();

    private object[] BuildSessionDisasterSnapshot(int viewer, bool revealAll, bool displayOnlyCards = false)
    {
        if (State.DisasterMode == "custom" && State.CustomDisasters.Count == 4)
            return State.CustomDisasters.Select(card => (object)(displayOnlyCards ? SnapshotDisplayOnlyCard(card) : card)).ToArray();

        // 这一区域只表达“玩家目前知道哪些牌”，绝不能用亮/暗位置泄露洗混后的牌序。
        // 前三格先紧凑排列已知的非最终天灾，再补未知牌背；公开的最终天灾固定在第四格。
        var all = State.RevealedDisasters.Concat(State.ChosenDisasters)
            .Concat(State.DisasterDeck).Concat(State.RemovedDisasters)
            .Append(State.ActiveDisaster)
            .Where(card => card is not null)
            .Cast<L12CardInstance>()
            .DistinctBy(card => card.InstanceId)
            .ToArray();
        var visible = all.Where(card => card.CardId != "S01-DS10")
            .Select(card => DisasterVisibilitySnapshot(card, viewer, revealAll, displayOnlyCards))
            .Where(IsVisibleDisasterSnapshot)
            .Take(3)
            .ToList();
        while (visible.Count < 3)
            visible.Add(new { instanceId = $"unknown-disaster-{visible.Count}", hidden = true });

        var final = all.FirstOrDefault(card => card.CardId == "S01-DS10")
            ?? (_catalog.Cards.ContainsKey("S01-DS10") ? CreateCard("S01-DS10", "session-final-disaster") : null);
        if (final is not null) visible.Add(displayOnlyCards ? SnapshotDisplayOnlyCard(final) : final);
        return visible.ToArray();
    }

    private static bool IsVisibleDisasterSnapshot(object snapshot) => snapshot is L12CardInstance;

    private object DisasterVisibilitySnapshot(L12CardInstance card, int viewer, bool revealAll,
        bool displayOnlyCards = false)
    {
        var owner = State.ChosenDisasterOwners.GetValueOrDefault(card.InstanceId, card.OwnerIndex ?? -1);
        if (L12RecipientVisibility.CanSeeDisaster(State, card, viewer, revealAll))
            return displayOnlyCards ? SnapshotDisplayOnlyCard(card) : card;
        return new { card.InstanceId, hidden = true, ownerIndex = owner };
    }

    private L12ActionEvent FilterDisasterEvent(L12ActionEvent actionEvent, int viewer, bool revealAll,
        bool revealAllHands = false)
        => L12RecipientVisibility.ProjectActionEvent(State, actionEvent, viewer, revealAll, revealAllHands);

    // Show only the declared modifier against current visible troops. Responses
    // and subsequent settlement can still change the outcome. Never modify the
    // pending prompt, its checkpoint, or another recipient's projection.
    private Dictionary<string, string> ProjectTargetPromptData(L12Prompt prompt, int viewer)
    {
        if (viewer != prompt.PlayerIndex || prompt.ActivationId is null || prompt.Step is not int index
            || prompt.MinChoose != 1 || prompt.MaxChoose != 1) return prompt.Data;
        var activation = State.PendingActivations.FirstOrDefault(item => item.ActivationId == prompt.ActivationId
            && item.Controller == viewer && item.CurrentStep == index);
        if (activation is null || index < 0 || index >= activation.SelectionSteps.Count
            || activation.SelectionSteps[index] is not { Kind: "enemy-legion", DeclarationKey: "singleTarget",
                RequiredDeclaredChoice: "mode:single" }
            || activation.DeclaredValues.GetValueOrDefault("volleyMode") is not ["mode:single"]) return prompt.Data;

        var result = new Dictionary<string, string>(prompt.Data, StringComparer.OrdinalIgnoreCase);
        foreach (var row in State.Players[OpposingLeader(viewer)].Field)
        foreach (var card in row)
        {
            if (card is null || card.Hidden || !prompt.ValidChoices.Contains(card.InstanceId)) continue;
            var projected = Math.Max(0, card.CurrentTroops + VolleySingleTroopsDelta);
            result[$"{card.InstanceId}:previewTroops"] = projected.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        return result;
    }

    private L12CardInstance? ProjectTroopsCard(L12CardInstance? card)
    {
        if (card is null) return null;
        var copy = card.Clone();
        L12DerivedStats.ClearTroopsReductionState(copy);
        ApplyAlternateArtToProjection(copy);
        return copy;
    }

    /// <summary>
    /// 快照边界兜底：任何进入玩家区域的卡，只要还没被异画解析过，就在这里按所属玩家补上异画 URL。
    /// 历史上经效果工厂 CreateCard 重建的卡（召唤、变身、复活、试炼注入等）不走 CreatePlayerCard，
    /// 演出层会闪现图鉴原画。只改写"仍是印刷原画"的实例，已解析异画与外观序号副本保持不变。
    /// </summary>
    private void ApplyAlternateArtToProjection(L12CardInstance card)
    {
        if (card.OwnerIndex is not { } owner || (uint)owner >= (uint)_alternateArtUrls.Length) return;
        var map = _alternateArtUrls[owner];
        if (map is null || map.Count == 0) return;
        if (!_catalog.Cards.TryGetValue(card.CardId, out var definition)) return;
        if (string.IsNullOrWhiteSpace(card.ImageUrl)
            || !string.Equals(card.ImageUrl, definition.ImageUrl, StringComparison.Ordinal)) return;
        card.ImageUrl = ResolveAlternateArtUrl(card.CardId, card.ImageUrl, map);
    }

    private Dictionary<string, string[]> BuildLegalAttackTargets(int viewer, out Dictionary<string, int>? masterPreview)
    {
        masterPreview = null;
        var result = new Dictionary<string, string[]>();
        if (!CanAct(viewer)) return result;
        var player = State.Players[viewer];
        var defender = State.Players[OpposingLeader(viewer)];
        for (var row = 0; row < 2; row++)
        for (var slot = 0; slot < player.Field[row].Length; slot++)
        {
            var attacker = player.Field[row][slot];
            if (attacker is null || !ControlsFieldCard(viewer, attacker) || L12StructuredCardRules.CannotAttack(attacker, row)
                || attacker.Tapped || attacker.Hidden
                || !CanAttackFromRow(attacker, row)) continue;
            var targets = new List<string>();
            for (var targetRow = 0; targetRow < 2; targetRow++)
            for (var targetSlot = 0; targetSlot < defender.Field[targetRow].Length; targetSlot++)
            {
                var target = defender.Field[targetRow][targetSlot];
                if (target is null) continue;
                var declared = new L12AttackTarget("legion", target.InstanceId);
                if (TryValidateAttackTarget(viewer, attacker, row, declared, out _, out _, out _))
                    targets.Add(target.InstanceId);
            }
            if (TryValidateAttackTarget(viewer, attacker, row, new L12AttackTarget("master"),
                    out _, out _, out _))
            {
                targets.Add("master");
                // Only current public modifiers. Never execute a combat, consume a use or inspect responses.
                var (damage, bonus) = CalculateMasterAttackDamage(attacker);
                if (MasterDamageReplacementSource(defender.PlayerIndex, viewer, false, null, attacker) is not null)
                    damage = 2;
                (masterPreview ??= new())[attacker.InstanceId] =
                    Math.Max(0, AdjustAnderstorpRingDamage(defender, damage, bonus));
            }
            if (targets.Count > 0) result[attacker.InstanceId] = targets.ToArray();
        }
        return result;
    }

    private static object CardBackSnapshot(L12CardInstance _) => new { hidden = true };

    private object MasterSnapshot(L12PlayerState player) => MasterSnapshotCore(player, includeActions: true);

    private object MasterSnapshotCore(L12PlayerState player, bool includeActions)
    {
        _catalog.Cards.TryGetValue(player.MasterId, out var card);
        var deployedAsLegion = PublicLegions(player)
            .Any(legion => legion.IsMasterLegion && legion.CardId == player.MasterId);
        return new
        {
            player.MasterId,
            player.MasterName,
            masterImageUrl = deployedAsLegion ? null : player.MasterImageUrl,
            deployedAsLegion,
            effectText = card?.Effect,
            // 孙悟空军团返回主宰区后仍保留同一公开实例的休整状态；再次按卡文
            // “活跃登场”时会在成功落场边界转为活跃。这里不公开实例本身。
            tapped = player.MasterLegionState?.Tapped ?? player.MasterTapped,
            Hp = Math.Max(0, player.Hp),
            player.MaxHp,
            statusIcons = player.MasterCannotBeAttackedUntilTurn >= State.TurnSerial ? new[] { "shield" } : Array.Empty<string>(),
            statusEffects = player.MasterCannotBeAttackedUntilTurn >= State.TurnSerial
                ? new[] { new L12StatusEffectView("shield", "主宰暂时不可被进攻") }
                : Array.Empty<L12StatusEffectView>(),
            abilities = includeActions ? BuildAbilityViews(player, player.MasterId, $"master-{player.PlayerIndex}") : [],
        };
    }

    private object FactionEffectSnapshot(L12PlayerState player)
        => FactionEffectSnapshotCore(player, includeActions: true);

    private object FactionEffectSnapshotCore(L12PlayerState player, bool includeActions)
    {
        var identity = _catalog.MoraleIdentities.ForFaction(player.Faction);
        if (identity.GodPowerCardId is { Length: > 0 } godPowerCardId
            && _catalog.Cards.TryGetValue(identity.CanonicalCardId, out var moraleFace)
            && _catalog.Cards.TryGetValue(godPowerCardId, out var godPowerFace))
        {
            var samePrintedCard = moraleFace.Id.Equals(godPowerFace.Id, StringComparison.OrdinalIgnoreCase);
            var abilities = !includeActions ? [] : samePrintedCard
                ? BuildAbilityViews(player, moraleFace.Id, $"faction-{player.PlayerIndex}").ToArray()
                : BuildAbilityViews(player, moraleFace.Id, $"faction-{player.PlayerIndex}")
                    .Concat(BuildAbilityViews(player, godPowerFace.Id, $"faction-{player.PlayerIndex}"))
                    .ToArray();
            return new
            {
                cardId = moraleFace.Id,
                name = $"{identity.DisplayName} / {identity.GodPowerDisplayName}",
                imageUrl = moraleFace.ImageUrl,
                effectText = samePrintedCard
                    ? $"{moraleFace.Effect}\n{identity.GodPowerEffectText}"
                    : $"{moraleFace.Effect}\n{godPowerFace.Effect}",
                abilities,
            };
        }
        var moraleId = identity.CanonicalCardId;
        if (moraleId is null || !_catalog.Cards.TryGetValue(moraleId, out var card))
            return new { cardId = string.Empty, name = "阵营效果", imageUrl = (string?)null, effectText = string.Empty, abilities = Array.Empty<L12AbilityView>() };
        return new { cardId = card.Id, name = card.NameZh, imageUrl = card.ImageUrl, effectText = card.Effect, abilities = includeActions ? BuildAbilityViews(player, card.Id, $"faction-{player.PlayerIndex}") : [] };
    }

    private object SpecialZonesSnapshot(L12PlayerState player, int ownerIndex, int viewer, bool revealAll)
        => SpecialZonesSnapshotCore(player, ownerIndex, viewer, revealAll, includeActions: true);

    private object SpecialZonesSnapshotCore(L12PlayerState player, int ownerIndex, int viewer, bool revealAll,
        bool includeActions)
    {
        string[] canopicIds = ["S01-0216", "S01-0217", "S01-0218", "S01-0219", "S01-0220"];
        var completedCanopicIds = CanopicRelicIdsInRelicZone(player);
        var canopicTrack = player.MasterId == "S01-02M1"
            ? canopicIds.Select(cardId =>
            {
                var card = CreateCard(cardId, $"canopic-track-{ownerIndex}-{cardId}");
                return new
                {
                    card.InstanceId, card.CardId, card.Name, card.CardType, card.Faction, card.ImageUrl,
                    card.EffectText, card.Cost, card.BaseTroops, card.Troops, card.DisasterLevel,
                    completed = completedCanopicIds.Contains(cardId),
                };
            }).ToArray()
            : [];
        var trials = player.SpecialZones.Trials.Select(card =>
        {
            if (revealAll || viewer == ownerIndex || card.TrialCompleted)
            {
                var snapshot = includeActions ? ProjectTroopsCard(card)! : SnapshotDisplayOnlyCard(card);
                if (includeActions) snapshot.Abilities = BuildAbilityViews(player, card.CardId, card.InstanceId);
                return (object)snapshot;
            }
            return new { card.InstanceId, cardId = "hidden-trial", name = "未揭示试炼", cardType = "trial", hidden = true,
                imageUrl = "/assets/l12/trial-back-v3.webp", card.TrialProgress, card.TrialCompleted };
        }).ToArray();
        var godPower = player.Morale.Where(card => card.IsGodPower).Select(card => new
        {
            card.InstanceId,
            cardId = _catalog.MoraleIdentities.ForFaction("olympus").GodPowerCardId,
            number = _catalog.MoraleIdentities.ForFaction("olympus").GodPowerDisplayNumber,
            name = _catalog.MoraleIdentities.ForFaction("olympus").GodPowerDisplayName,
            cardType = "rune",
            faction = "olympus",
            imageUrl = _catalog.Cards.GetValueOrDefault(
                _catalog.MoraleIdentities.ForFaction("olympus").GodPowerCardId ?? string.Empty)?.ImageUrl,
            tapped = card.Tapped,
        }).ToArray();
        var canopicProgress = includeActions ? CanopicRelicsInRelicZone(player).ToList()
            : CanopicRelicsInRelicZone(player).Select(SnapshotDisplayOnlyCard).ToList();
        if (player.MasterId == Nezha)
            return new
            {
                player.SpecialZones.Runes, player.SpecialZones.TrialLevel, player.SpecialZones.TrialCapacity,
                nezha = NezhaProjection(player, includeActions && viewer == ownerIndex),
                godPower, trials, canopicProgress, canopicTrack,
            };
        return new
        {
            player.SpecialZones.Runes, player.SpecialZones.TrialLevel, player.SpecialZones.TrialCapacity,
            godPower, trials, canopicProgress, canopicTrack,
        };
    }

    private List<L12AbilityView> BuildAbilityViews(L12PlayerState player, string cardId, string sourceInstanceId)
    {
        var views = GetAbilities(cardId);
        var masterZoneSource = sourceInstanceId == $"master-{player.PlayerIndex}" || sourceInstanceId == player.MasterId
            ? CreateCard(player.MasterId, $"master-{player.PlayerIndex}")
            : null;
        if (masterZoneSource is not null)
            masterZoneSource.Tapped = player.MasterTapped;
        var availabilitySource = FindOnField(player, sourceInstanceId, out _, out _)
            ?? (player.Relic?.InstanceId == sourceInstanceId ? player.Relic : null)
            ?? player.ExtraRelics.FirstOrDefault(card => card.InstanceId == sourceInstanceId)
            ?? player.SpecialZones.Trials.FirstOrDefault(card => card.InstanceId == sourceInstanceId)
            ?? player.Graveyard.FirstOrDefault(card => card.InstanceId == sourceInstanceId)
            ?? OpenNezhaToken(player, sourceInstanceId)
            ?? City(player.PlayerIndex, sourceInstanceId)
            ?? masterZoneSource
            ?? (sourceInstanceId == $"faction-{player.PlayerIndex}" ? CreateCard(cardId, sourceInstanceId) : null);
        if (cardId == "ST06-S1" && availabilitySource is { CardType: "trial" } skyCity)
            views = views.Where(view => skyCity.TrialCompleted
                    ? view.Id == "skyCityDiscount"
                    : view.Id == "completeTrial")
                .ToList();
        if (_catalog.Cards.GetValueOrDefault(cardId) is { } definition
            && L12StructuredCardRules.IsTrialLegion(definition)
            && views.All(view => view.Id != "trialAdvance"))
        {
            views.Insert(0, new L12AbilityView("trialAdvance",
                $"试炼 休整此军团：增加{definition.TrialValue.GetValueOrDefault()}点试炼进度。"));
        }

        return views.Select(view =>
        {
            if (City(player.PlayerIndex, sourceInstanceId)?.Tapped == true)
                return view with { Enabled = false, DisabledReason = "主城已休整" };
            if (view.TriggerOnly)
                return view with { Enabled = false, DisabledReason = view.DisabledReason ?? "仅在符合触发时点时发动" };
            if (L12StructuredCardRules.RequiresReadySourceForActiveChoice(cardId)
                && player.Relic?.InstanceId == sourceInstanceId && player.Relic.Tapped)
                return view with { Enabled = false, DisabledReason = "安卡神碑已经休整" };
            if (!CanAct(player.PlayerIndex))
                return view with { Enabled = false, DisabledReason = "仅在我方主要阶段可以发动" };
            if (view.Id == "trialAdvance")
            {
                var source = FindOnField(player, sourceInstanceId, out _, out _);
                if (source is null)
                    return view with { Enabled = false, DisabledReason = "试炼军团必须位于我方战场" };
                if (source.Tapped)
                    return view with { Enabled = false, DisabledReason = "试炼军团必须为活跃状态" };
                if (source.SummonRound >= State.Round)
                    return view with { Enabled = false, DisabledReason = "登场回合不能发动试炼" };
                if (player.SpecialZones.Trials.All(card => card.TrialCompleted))
                    return view with { Enabled = false, DisabledReason = "没有尚未完成的试炼" };
                if (player.UsedAbilities.Contains($"trial-card-lock:{source.InstanceId}:{State.TurnSerial}"))
                    return view with { Enabled = false, DisabledReason = "该军团因卡牌效果本回合无法再次发动试炼" };
            }
            if (L12StructuredCardRules.IsActiveRestAbility(cardId, view.Id)
                && availabilitySource is not null
                && IsActiveRestSourceRested(player, availabilitySource))
                return view with { Enabled = false, DisabledReason = $"{_catalog.Cards.GetValueOrDefault(cardId)?.NameZh ?? "该卡牌"}必须为活跃状态" };
            if (HasUsedLimitedActiveAbility(player, cardId, sourceInstanceId, view.Id))
                return view with { Enabled = false, DisabledReason = "该效果本回合已经发动" };
            if (availabilitySource is not null
                && ActiveAbilityUnavailableReason(player, availabilitySource, view.Id) is { } availabilityReason)
                return view with { Enabled = false, DisabledReason = availabilityReason };
            if (view.Id == "factionZeroRecovery")
                return view with { Enabled = false, DisabledReason = "我方士气为0张时触发", TriggerOnly = true };
            if (view.Id == "godPowerDraw" && !player.Morale.Any(card => card.IsGodPower && !card.Tapped))
                return view with { Enabled = false, DisabledReason = "需要1张活跃神力" };
            if (view.Id == "olympusMoraleFlip" && !player.Morale.Any(card => CanFlipMoraleToGodPower(card)))
                return view with { Enabled = false, DisabledReason = "没有可翻转为神力的士气" };
            if (view.Id == "isisVictory")
            {
                if (!TryGetIsisVictorySource(player, out _, out var error))
                    return view with { Enabled = false, DisabledReason = error };
            }
            if (availabilitySource is not null
                && L12StructuredCardSemantics.MasterAbilityGateFailureReason(
                    player, availabilitySource.CardId, view.Id) is { } masterGateReason)
                return view with { Enabled = false, DisabledReason = masterGateReason };
            if (view.Id == "thorHammerRevive")
            {
                if (!player.Graveyard.Any(card => card.InstanceId == sourceInstanceId))
                    return view with { Enabled = false, DisabledReason = "〈雷神之锤〉必须位于我方墓地" };
                if (player.Graveyard.Where(card => card.InstanceId != sourceInstanceId && CanEnterHandOrLibrary(card))
                    .Sum(L12StructuredCardRules.StarterGraveCardCopies) < 3)
                    return view with { Enabled = false, DisabledReason = "墓地中其他可返回牌库的卡牌需合计能视为3张" };
                if (!EmptySlots(player).Any())
                    return view with { Enabled = false, DisabledReason = "战场没有空位" };
            }
            if (view.Id == "galahadGrailReward"
                && !player.SpecialZones.Trials.Any(card => card.CardId == "S02-06S4" && card.TrialCompleted))
                return view with { Enabled = false, DisabledReason = "试炼《寻找圣杯之旅》尚未完成" };
            // Horus has alternative payments; its dedicated availability check owns
            // that choice. Other mapped morale costs use the submission quote.
            if (availabilitySource is not null && view.Id != "horusRevive")
            {
                var quote = QuoteActiveMorale(player, availabilitySource, view.Id);
                if (quote.BaseCost > 0)
                    return ActiveResourceCount(player) < quote.Total
                        ? view with { Enabled = false, DisabledReason = $"需要{quote.Total}张活跃士气" }
                        : view;
            }
            // Unmigrated ability-specific payments retain the existing fallback.
            var match = System.Text.RegularExpressions.Regex.Match(view.Label, @"消耗\s*(\d+)\s*士气");
            if (view.Id != "horusRevive" && match.Success
                && int.TryParse(match.Groups[1].Value, out var cost) && ActiveResourceCount(player) < cost)
                return view with { Enabled = false, DisabledReason = $"需要{cost}张活跃士气" };
            return view;
        }).ToList();
    }

    /// <summary>
    /// 主动效果按钮与权威发动入口共用同一场面事实。这里不支付费用、不建立 Prompt，
    /// 只回答“当前是否存在一条可能完成的合法发动路径”，避免玩家点击一个看似可用的
    /// 按钮后才得到“没有目标/状态不符”的拒绝。
    /// </summary>
    private string? ActiveAbilityUnavailableReason(L12PlayerState player, L12CardInstance source, string ability)
    {
        if (NezhaUnavailable(player, source, ability) is { } unavailable) return unavailable;
        if (EvaluateSingleActiveSelection(player, source, ability) is { } selection)
            return selection.UnavailableReason;
        var enemy = State.Players[OpposingLeader(player.PlayerIndex)];
        var emptySlotExists = EmptySlots(player).Any();
        var ownLegions = PublicLegions(player).ToArray();

        if (ability == "sunDraw" && player.Hand.Count > 3)
            return "我方手牌需不高于3张";
        if (ability == "extendedRange" && L12StructuredCardSemantics.HasBackRowExtendedRangeActive(source.CardId)
            && ExtendedRangeSourceUnavailableReason(player, source) is { } rangeError)
            return rangeError;
        if (ability == "gramReady" && L12StructuredCardSemantics.IsGram(source.CardId) && !source.Tapped)
            return "神剑格拉墨需为休整";
        if (ability == "revealHidden" && L12StructuredCardSemantics.IsHattoriHanzo(source.CardId) && !source.Hidden)
            return "服部半藏当前已经为正面";
        if (ability == "kusanagi" && !L12StructuredCardSemantics.IsKusanagi(player.Relic?.CardId))
            return "圣物区没有〈草薙剑〉";
        if (ability == "thorCharge" && player.Hp > 3)
            return "我方主宰血量需要不高于3";
        if (ability == "runeUse" && player.SpecialZones.Runes < 1)
            return "需要消耗1符文";
        if (ability == "completeTrial" && source.CardType == "trial"
            && (source.TrialCompleted || source.TrialProgress < 8))
            return "试炼进度达到8后才可完成试炼";
        if (source.CardType == "trial" && ability != "completeTrial" && !source.TrialCompleted)
            return "该试炼尚未完成";
        if (ability == "palaceReward" && player.ReturnedMoraleThisTurn <= 1)
            return "本回合返还士气需高于1张";
        if (ability == "mengpoMorale"
            && (player.Morale.Count >= enemy.Morale.Count || player.Hand.Count == 0))
            return "士气需少于对方，且需弃置1张手牌";
        if (ability == "shennongReset")
        {
            var hasUsedMasterAbility = UsedMasterUsageResetChoices(player).Length > 0;
            if (!hasUsedMasterAbility) return "我方主宰没有已使用的效果次数";
        }
        if (ability == "sunGuard" || ability == "cleopatraGuard")
        {
            if (!player.Graveyard.Any(card => L12StructuredCardSemantics.IsTombGuard(card.CardId)) || !emptySlotExists)
                return "墓地需要1张陵墓守卫且战场需要空位";
        }
        if (ability == "ankhReady"
            && !ownLegions.Any(card => L12StructuredCardSemantics.IsTombGuard(card.CardId) && card.Tapped))
            return "需要我方存在休整的陵墓守卫";
        if (ability == "ankhDraw"
            && !ownLegions.Any(card => L12StructuredCardSemantics.IsTombGuard(card.CardId) && !card.Tapped))
            return "需要我方存在活跃的陵墓守卫";
        if (ability == "scarabSummon"
            && (!player.Graveyard.Any(card => L12StructuredCardSemantics.IsProliferatingScarab(card.CardId)) || !emptySlotExists))
            return "墓地没有可登场的〈增殖的甲虫〉或没有空位";
        if (ability == "alvidaSummon"
            && !player.Hand.Any(card => card.CardType == "legion" && card.DisasterLevel == 2))
            return "手牌需要1张天灾等级2的军团";
        if (ability == "isisCanopic")
        {
            if (ownLegions.Count(card => L12StructuredCardSemantics.IsTombGuard(card.CardId)) < 3)
                return "战场需要3张陵墓守卫";
            var completed = CanopicRelicIdsInRelicZone(player);
            if (!player.Graveyard.Any(card => card.CardType == "artifact"
                    && card.Name.Contains("卡诺匹斯", StringComparison.Ordinal) && !completed.Contains(card.CardId)))
                return "墓地没有可置入圣物区的卡诺匹斯圣物";
        }
        if (ability == "gramDamage")
        {
            var grave = player.Graveyard.Where(card => card.CardType == "legion"
                    && L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && CanEnterHandOrLibrary(card)).ToArray();
            if (grave.Sum(card => L12StructuredCardRules.StarterGraveFactionLegionCopies(player, card, "asgard")) < 4)
                return "墓地没有可合法返回牌库底部、合计视为4张的【阿斯加德】军团";
        }
        if (ability == "sifCycle"
            && player.Graveyard.Where(card => L12StructuredCardRules.HasFaction(player, card, "asgard")
                    && CanEnterHandOrLibrary(card))
                .Sum(card => L12StructuredCardRules.StarterGraveFactionCardCopies(player, card, "asgard")) < 3)
            return "墓地需要至少3张阿斯加德卡牌";
        if (ability == "magatamaImmortal" && !ownLegions.Any(card => card.LastMovedTurn == State.TurnSerial))
            return "我方没有本回合位移过的军团";
        if (ability == "forgeReadyOnKill" && !ownLegions.Any(card =>
                L12StructuredCardRules.HasFaction(player, card, "olympus") && !card.HasTrait("晋升者")))
            return "我方战场没有【晋升者】以外的【奥林匹斯】军团";
        if (ability == "morriganReadyOnKill" && !ownLegions.Any(card =>
                L12StructuredCardRules.HasFaction(player, card, "otherworld")))
            return "我方战场没有可选择的【彼界】军团";
        if (ability == "artemisBuff")
        {
            if (!ownLegions.Any(card => L12StructuredCardRules.HasFaction(player, card, "olympus")))
                return "没有【奥林匹斯】军团";
            if (!player.Morale.Any(card => card.IsGodPower && !card.Tapped) && player.Hand.Count == 0)
                return "没有可支付的神力或手牌";
        }
        if (ability == "hippolytaRevive"
            && (player.Hand.Count == 0 || !HippolytaReviveCandidates(player).Any()))
            return "需要手牌、墓地中费用不高于4的【奥林匹斯】军团和空战场位置";
        if (ability == "horusRevive")
        {
            var field = ownLegions.ToArray();
            var graveTarget = player.Graveyard.Any(card => card.CardType == "legion" && card.CurrentTroops <= 2000
                && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"));
            var prospectiveTarget = graveTarget || field.Any(card => card.CurrentTroops <= 2000
                && L12StructuredCardRules.HasFaction(player, card, "taiyangcheng"));
            var guardCost = QuoteActiveMorale(player, source, ability, "mode:tomb-guards").Total;
            var visibleCost = QuoteActiveMorale(player, source, ability, "mode:morale-legions").Total;
            var resources = player.TemporaryMorale + player.Morale.Count(card => !card.Tapped)
                + SpendableFieldMoraleResources(player).Count();
            var canUseTombGuardCost = resources >= guardCost && field.Count(card =>
                L12StructuredCardSemantics.IsTombGuard(card.CardId)) >= 2;
            var canUseMoraleLegionCost = field.Length >= 2 && resources >= visibleCost;
            if ((!canUseTombGuardCost && !canUseMoraleLegionCost) || !prospectiveTarget)
                return "需要2张〈陵墓守卫〉，或可用士气资源与战场2张军团；支付后还需有兵力不高于2000的【太阳城】军团可从墓地登场";
        }
        return null;
    }

    private L12CardInstance[] SnapshotGraveyard(L12PlayerState player)
        => SnapshotGraveyardCore(player, includeActions: true);

    private L12CardInstance[] SnapshotGraveyardCore(L12PlayerState player, bool includeActions)
        => player.Graveyard.Select(card =>
        {
            var snapshot = includeActions ? ProjectTroopsCard(card)! : SnapshotDisplayOnlyCard(card);
            snapshot.Troops = snapshot.CurrentTroops;
            if (includeActions) snapshot.Abilities = BuildAbilityViews(player, card.CardId, card.InstanceId);
            return snapshot;
        }).ToArray();

    private object?[][] SnapshotField(L12PlayerState player, int viewer, bool revealAllHidden)
        => SnapshotFieldCore(player, viewer, revealAllHidden, includeActions: true);

    private object?[][] SnapshotFieldCore(L12PlayerState player, int viewer, bool revealAllHidden,
        bool includeActions)
        => player.Field.Select((row, rowIndex) => row.Select(card =>
        {
            if (card is null) return null;
            var owner = card.OwnerIndex ?? player.PlayerIndex;
            var identityKnown = !card.Hidden || revealAllHidden || viewer >= 0 && owner == viewer;
            if (identityKnown)
            {
                var snapshot = ProjectTroopsCard(card)!;
                snapshot.IdentityKnown = card.Hidden;
                // Battlefield abilities must be rebuilt for every viewer snapshot.  The
                // enabled state can depend on live trial/resource state and therefore
                // cannot safely reuse the ability list captured when the card instance
                // was created.
                snapshot.Troops = snapshot.CurrentTroops;
                snapshot.SpendableResourceType = includeActions && CanUseFieldMoraleResource(player, card)
                    ? L12StructuredCardSemantics.FieldMoraleResourceRule(card.CardId)?.ResourceType
                    : null;
                if (!includeActions) StripDisplayOnlyActions(snapshot);
                snapshot.Abilities = includeActions ? BuildAbilityViews(player, card.CardId, card.InstanceId) : [];
                snapshot.RuleActions = includeActions ? BuildRuleActionViews(player, card, rowIndex) : [];
                snapshot.ActiveKeywords = BuildActiveKeywords(player, card, rowIndex);
                snapshot.StatusEffects = BuildStatusEffects(player, card, rowIndex);
                snapshot.StatusIcons = snapshot.StatusEffects.Select(effect => effect.Kind)
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                return (object)snapshot;
            }
            return new
            {
                card.InstanceId,
                cardId = "hidden-card",
                name = "覆盖的卡牌",
                cardType = "covered",
                faction = "hidden",
                imageUrl = "/assets/l12/card-back-official-v3.webp",
                effectText = (string?)null,
                cost = 0,
                baseTroops = 0,
                troops = 0,
                disasterLevel = 0,
                hidden = true,
                identityKnown = false,
                tapped = false,
                summonRound = card.SummonRound,
            };
        }).ToArray()).ToArray();

    private List<string> BuildActiveKeywords(L12PlayerState controller, L12CardInstance card, int row)
    {
        if (card.Hidden) return [];
        var keywords = new List<string>();
        if (L12StructuredCardSemantics.HasEffectiveStrongAttack(card)) keywords.Add("强攻");
        if (HasActiveImmortal(card, row)) keywords.Add("免死");
        if (HasActiveSureHitKeyword(card)) keywords.Add("必中");
        if (L12StructuredCardRules.HasTaunt(card, row) && !IsTauntSuppressed(controller)) keywords.Add("挑衅");
        if (L12StructuredCardRules.HasCooperativeSupport(card, row)) keywords.Add("协防");
        if (card.HasCharge && card.SummonRound >= State.Round) keywords.Add("冲锋");
        if (card.HasShock) keywords.Add("震击");
        if (controller.UsedAbilities.Contains($"crusade-piercing:{card.InstanceId}:{State.TurnSerial}")) keywords.Add("贯穿");
        return keywords;
    }

    private bool HasActiveSureHitKeyword(L12CardInstance card)
        => card.HasSureHit || card.SureHitAgainstLegionsUntilTurn >= State.TurnSerial;

    private List<L12StatusEffectView> BuildStatusEffects(L12PlayerState controller, L12CardInstance card, int row)
    {
        if (card.Hidden) return [];
        var effects = new List<L12StatusEffectView>();
        var activeTimed = card.TimedModifiers.Where(modifier => modifier.OwnerTurnEndExpiry is not null
            || modifier.ExpiresAfterTurn >= State.TurnSerial).ToArray();
        var positive = activeTimed.Where(modifier => modifier.TroopsDelta > 0).Sum(modifier => modifier.TroopsDelta);
        var negative = activeTimed.Where(modifier => modifier.TroopsDelta < 0).Sum(modifier => modifier.TroopsDelta);
        if (positive > 0)
            effects.Add(new("power-up", $"临时兵力+{positive}", string.Join('、', activeTimed.Where(item => item.TroopsDelta > 0).Select(item => item.Source).Distinct())));
        if (negative < 0)
            effects.Add(new("power-down", $"临时兵力{negative}", string.Join('、', activeTimed.Where(item => item.TroopsDelta < 0).Select(item => item.Source).Distinct())));
        if (card.TsukuyomiFrontMoveBonusTurn == State.TurnSerial && card.TsukuyomiFrontMoveBonusCount > 0)
            effects.Add(new("conditional-attack", $"本回合每次进攻兵力＋{card.TsukuyomiFrontMoveBonusCount * 1000}", "月读"));
        int susanoBonus = SusanoAttackBonus(controller, card, row);
        if (susanoBonus > 0)
            effects.Add(new("conditional-attack", $"本回合位于前排进攻时兵力＋{susanoBonus}", "须佐之男"));
        int tenkaBonus = TenkaAttackBonus(controller, card, row);
        if (tenkaBonus > 0)
            effects.Add(new("conditional-attack", $"本回合位于前排进攻时兵力＋{tenkaBonus}", "天下布武"));
        if (card.AttackOnlyTroopsBonusUntilTurn == State.TurnSerial && card.AttackOnlyTroopsBonus != 0)
            // This legacy authority field has no recorded granting source. Do
            // not infer a card name or materialize the bonus into standing troops.
            effects.Add(new("conditional-attack", $"本回合每次进攻兵力{(card.AttackOnlyTroopsBonus > 0 ? "＋" : "")}{card.AttackOnlyTroopsBonus}"));
        if (card.CannotUntapAtNextReset)
            effects.Add(new("lock", "下个重置阶段无法转为活跃"));
        else if (card.CannotUntapUntilRound >= State.Round)
            effects.Add(new("lock", "重置阶段无法转为活跃"));
        if (card.CannotReadyByEffectUntilTurn >= State.TurnSerial)
            effects.Add(new("lock", "本回合无法因效果转为活跃"));
        if (L12StructuredCardRules.CannotAttack(card, row)) effects.Add(new("disabled", "无法进攻"));
        if (L12StructuredCardRules.CannotSupport(card, row)) effects.Add(new("disabled", "无法支援"));
        if (row == 1 && controller.BackRowCannotSupport) effects.Add(new("disabled", "后排军团无法支援"));
        if (card.CannotRespondUntilRound >= State.Round) effects.Add(new("disabled", "无法响应或发动效果"));
        if (HasActiveImmortal(card, row))
            effects.Add(new("shield", "免死或致命伤害保护"));
        if (card.AttachedCards.Any(attached => L12StructuredCardSemantics.IsKingsSword(attached.CardId)))
            effects.Add(new("shield", "〈王者之剑〉可代替承受致命进攻或效果", "湖中仙女的馈赠"));
        if (IsProtectedByRestedAmakine(controller, card))
            effects.Add(new("shield", "暂时不可被进攻", "阿麦金"));
        if (L12StructuredCardRules.CannotBeAttacked(card, row))
            effects.Add(new("shield", "活跃时不可被进攻", card.Name));
        // The serial is the earliest eligible end. Extra turns can delay the owner's end.
        if (card.DiscardAtEndOfTurnUntilTurn >= 0)
            effects.Add(new("discard-end", "所有者回合结束时弃置"));
        if (card.CanAttackBackAndMasterUntilTurn >= State.TurnSerial
            || card.CanAttackBackUntilTurn >= State.TurnSerial
            || card.CanAttackMasterOnSummonUntilTurn >= State.TurnSerial
            || card.CanAttackLegionsOnSummonUntilTurn >= State.TurnSerial)
            effects.Add(new("extra-attack", "本回合获得额外进攻对象权限"));
        if (card.ReadyAfterNextKillUntilTurn >= State.TurnSerial)
            effects.Add(new("extra-attack", "下次击杀对方军团后转为活跃", card.ReadyAfterNextKillSourceName));
        if (L12StructuredCardRules.HasTaunt(card, row) && IsTauntSuppressed(controller))
            effects.Add(new("keyword-disabled", "挑衅",
                State.ActiveDisaster?.CardId == "S02-DS02" ? State.ActiveDisaster.Name : "聂隐娘"));
        return effects;
    }

    private bool IsTauntSuppressed(L12PlayerState controller)
        => L12ActiveDisasterRules.TauntSuppressed(State.ActiveDisaster?.CardId)
            || controller.UsedAbilities.Contains($"starter-taunt-disabled:{State.TurnSerial}");

    public string SerializeFullState()
    {
        PrepareV2ProjectionState();
        return JsonSerializer.Serialize(State);
    }

    public string ComputeStateHash() => ComputeStateHashTo(Stream.Null);

    // Only a freshly computed hash emits bytes. A cache hit must leave the
    // optional checkpoint sink empty so the recorder can use its normal path.
    internal string ComputeStateHashTo(Stream destination)
    {
        PrepareV2ProjectionState();
        if (_cachedStateHash is not null
            && _cachedHashRevision == State.Revision
            && _cachedHashEventCount == State.Events.Count)
            return _cachedStateHash;
        // Hash the exact canonical JSON bytes without keeping both a full UTF-16
        // string and UTF-8 array for every player/spectator/checkpoint snapshot.
        using var hash = SHA256.Create();
        using (var stream = new CryptoStream(destination, hash, CryptoStreamMode.Write, leaveOpen: true))
            JsonSerializer.Serialize(stream, State);
        _cachedHashRevision = State.Revision;
        _cachedHashEventCount = State.Events.Count;
        return _cachedStateHash = Convert.ToHexString(hash.Hash!).ToLowerInvariant();
    }

    private void PrepareV2ProjectionState()
    {
        if (State.StateFormatVersion < L12PersistenceContract.MinimumCheckpointRecoveryVersion
            || _preparedProjectionRevision == State.Revision) return;
        RecalculateContinuousTroops();
        _preparedProjectionRevision = State.Revision;
        // 持续修正可能在该 revision 第一次序列化前才物化；之后的持久化和所有视角复用同一哈希。
        _cachedStateHash = null;
    }
    private L12PlayerState BuildPlayer(int index, string name, L12PresetDeckDefinition deck,
        IReadOnlyDictionary<string, string>? alternateArtUrls = null)
    {
        var master = _catalog.Cards[deck.MasterId];
        // 正式主宰必须消费目录中的权威血量；少量规则单元测试会临时把普通卡
        // 放进主宰位以隔离某项效果，继续为这种非主宰测试夹具保留10血。
        var masterHp = master.CardType == "master"
            ? master.Hp ?? throw new InvalidDataException($"主宰 {master.Id} 未登记血量，无法建立对局。")
            : 10;
        var player = new L12PlayerState
        {
            PlayerIndex = index,
            Name = name,
            DeckName = deck.Name,
            Faction = master.Faction,
            MasterId = master.Id,
            MasterName = master.NameZh,
            MasterImageUrl = ResolveAlternateArtUrl(master.Id, master.ImageUrl, alternateArtUrls),
            Hp = masterHp,
            MaxHp = masterHp,
        };
        player.SpecialZones.TrialCapacity = L12SpecialDeckRules.TrialCapacity(master);
        var mainDeckIndex = 0;
        var cardAppearanceIndexes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var startingGraveyardCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var cardId in deck.CardIds)
        {
            var definition = _catalog.Cards[cardId];
            var card = CreateCard(cardId, $"p{index}-c{++mainDeckIndex}");
            var appearanceIndex = cardAppearanceIndexes.GetValueOrDefault(cardId) + 1;
            cardAppearanceIndexes[cardId] = appearanceIndex;
            card.ImageUrl = ResolveAlternateArtUrl($"{card.CardId}#{appearanceIndex}",
                ResolveAlternateArtUrl(card.CardId, card.ImageUrl, alternateArtUrls), alternateArtUrls);
            if (L12SpecialDeckRules.StartsInGraveyard(definition))
            {
                player.Graveyard.Add(card);
                startingGraveyardCounts[cardId] = startingGraveyardCounts.GetValueOrDefault(cardId) + 1;
            }
            else player.Library.Add(card);
        }
        for (var i = 0; i < deck.MoraleIds.Count; i++)
            player.MoraleDeck.Add(new L12MoraleCard
            {
                InstanceId = $"p{index}-m{i + 1}",
                CardId = _catalog.MoraleIdentities.CanonicalDeckCardId(deck.MoraleIds[i]),
            });
        for (var i = 0; i < deck.SpecialIds.Count; i++)
        {
            var card = CreateCard(deck.SpecialIds[i], $"p{index}-special-{i + 1}");
            card.ImageUrl = ResolveAlternateArtUrl(card.CardId, card.ImageUrl, alternateArtUrls);
            if (L12SpecialDeckRules.StartsTrialsCompleted(master))
            {
                card.TrialProgress = Math.Max(card.TrialProgress, 8);
                card.TrialCompleted = true;
            }
            player.SpecialZones.Trials.Add(card);
        }
        player.TrialOrderDone = player.SpecialZones.Trials.Count <= 1;
        if (player.Faction == "taiyangcheng" && _catalog.Cards.ContainsKey("S01-0212"))
        {
            var configuredGuards = startingGraveyardCounts.GetValueOrDefault("S01-0212");
            var guardCount = configuredGuards == 0 ? 3 : Math.Min(3, configuredGuards);
            for (var i = configuredGuards; i < guardCount; i++)
            {
                var guard = CreateCard("S01-0212", $"p{index}-guard-{i + 1}");
                // 补建的陵墓守卫与牌库里的同型卡一致，必须落玩家异画而不是目录原画
                // （2026-11-26 清单P5：异画同型残差）。
                var guardAppearance = cardAppearanceIndexes.GetValueOrDefault("S01-0212") + 1;
                cardAppearanceIndexes["S01-0212"] = guardAppearance;
                guard.ImageUrl = ResolveAlternateArtUrl($"S01-0212#{guardAppearance}",
                    ResolveAlternateArtUrl(guard.CardId, guard.ImageUrl, alternateArtUrls), alternateArtUrls);
                player.Graveyard.Add(guard);
            }
        }
        if (player.MasterId == "S01-02M1" && _catalog.Cards.ContainsKey("S01-02M2"))
        {
            var osiris = CreateCard("S01-02M2", $"p{index}-osiris");
            osiris.ImageUrl = ResolveAlternateArtUrl(osiris.CardId, osiris.ImageUrl, alternateArtUrls);
            player.Graveyard.Add(osiris);
        }
        return player;
    }

    private void ApplyAlternateArt(int controller, L12CardInstance card)
    {
        if ((uint)controller >= (uint)_alternateArtUrls.Length) return;
        card.ImageUrl = ResolveAlternateArtUrl(card.CardId, card.ImageUrl, _alternateArtUrls[controller]);
    }

    private static string? ResolveAlternateArtUrl(string cardId, string? originalUrl,
        IReadOnlyDictionary<string, string>? alternateArtUrls)
        => alternateArtUrls is not null && alternateArtUrls.TryGetValue(cardId, out var url)
            && !string.IsNullOrWhiteSpace(url) ? url : originalUrl;

    private static string NormalizeDisasterMode(string? mode) => mode switch
    {
        "random" => "random",
        "season" => "season",
        "custom" => "custom",
        "none" => "none",
        _ => "all",
    };

    private const string DisasterTriggerSourceTurnPhase = "turn-phase";
    private const string DisasterTriggerSourceCardEffect = "card-effect";
    private const string DisasterTriggerSourceGm = "gm";

    private bool DisastersEnabled => State.DisasterMode != "none";

    private void SetDisasterValue(int value, int? playerIndex = null, string? text = null,
        bool recordAdjustment = false)
    {
        var before = State.DisasterValue;
        State.DisasterValue = !DisastersEnabled || L12ActiveDisasterRules.DisasterValueLocked(State.ActiveDisaster?.CardId)
            ? 0
            : Math.Max(0, value);
        if ((recordAdjustment || !string.IsNullOrWhiteSpace(text))
            && (before != State.DisasterValue || recordAdjustment))
        {
            var item = State.IsResolvingStack ? State.EffectStack.LastOrDefault() : null;
            var reason = text?.Replace("{value}", State.DisasterValue.ToString(), StringComparison.Ordinal)
                ?? "天灾值调整";
            AddEventCoreWithTroopsModifier("disaster-value", null,
                $"{reason}；天灾值 {before} → {State.DisasterValue}", null, null,
                item?.Data.GetValueOrDefault("playerLogGroupId"),
                item?.Data.GetValueOrDefault("playerLogTiming") ?? item?.Trigger,
                null, null, null, null, null, null,
                new L12PlayerDisasterValue(before, State.DisasterValue), null);
        }
    }

    private void AdjustDisasterValue(int delta, int? playerIndex = null, string? text = null)
    {
        SetDisasterValue(State.DisasterValue + delta, playerIndex, text,
            recordAdjustment: true);
        // 所有卡效都经由这一入口调整天灾值。首次越过现行“超过 8”阈值的来源
        // 必须随状态保存；由 AfterStackSettled 在当前效果、衍生触发和响应事务全部关闭后翻开下一张天灾。
        if (DisastersEnabled && State.DisasterValue > 8)
        {
            if (!State.CheckDisasterAfterStack)
                State.PendingDisasterTriggerSource ??= DisasterTriggerSourceCardEffect;
            State.CheckDisasterAfterStack = true;
        }
    }

    private L12CardInstance CreateCard(string cardId, string instanceId)
    {
        var card = _catalog.Cards[cardId];
        var instance = new L12CardInstance
        {
            InstanceId = instanceId,
            CardId = card.Id,
            Name = card.NameZh,
            CardType = card.CardType,
            IsCounterTactic = card.IsCounterTactic,
            Faction = card.Faction,
            ImageUrl = card.ImageUrl,
            EffectText = card.Effect,
            Cost = card.Cost ?? 0,
            HasPrintedCost = card.Cost.HasValue,
            BaseTroops = card.Troops ?? 0,
            Troops = card.Troops ?? 0,
            DisasterLevel = card.DisasterLevel ?? 0,
            TrialValue = card.TrialValue ?? 0,
            Traits = [.. card.Traits],
            Profession = card.Profession,
            EffectiveProfession = card.Profession,
            Abilities = GetAbilities(card.Id),
            CannotAttack = L12StructuredCardRules.HasUnconditionalAttackRestriction(card.Id, "cannotAttack"),
            CannotSupport = L12StructuredCardRules.HasUnconditionalAttackRestriction(card.Id, "cannotSupport"),
        };
        if (L12StructuredCardRules.IsTrialLegion(instance)
            && instance.Abilities.All(view => view.Id != "trialAdvance"))
            instance.Abilities.Insert(0, new L12AbilityView("trialAdvance", $"发动试炼（试炼值{instance.TrialValue}）"));
        return instance;
    }

    /// <summary>
    /// 为指定玩家建立已解析异画的卡实例。异画按实例所属玩家解析；历史上只有少数
    /// 调用点手动补 <see cref="ApplyAlternateArt"/>，导致经工厂重建的玩家卡
    /// （变身、召唤、复活等）掉回原画。凡是为某位玩家建立**印刷卡**实例时应走本入口。
    /// 保留双参数 <see cref="CreateCard"/> 不变：既有测试夹具通过反射按两个参数调用它，
    /// 改变该签名会打断 <c>MethodInfo.Invoke</c> 的参数计数。
    /// </summary>
    private L12CardInstance CreatePlayerCard(string cardId, string instanceId, int controller)
    {
        var instance = CreateCard(cardId, instanceId);
        ApplyAlternateArt(controller, instance);
        return instance;
    }

    private CommandResult Mulligan(int playerIndex, List<string> ids)
    {
        if (State.Phase != L12Phase.Mulligan) return CommandResult.Reject("当前不是调度阶段");
        var player = State.Players[playerIndex];
        if (player.MulliganDone) return CommandResult.Reject("已经完成调度");
        if (ids.Count != ids.Distinct().Count()) return CommandResult.Reject("调度卡牌重复");
        var chosen = player.Hand.Where(card => ids.Contains(card.InstanceId)).ToList();
        if (chosen.Count != ids.Count) return CommandResult.Reject("调度卡牌不在手牌中");
        foreach (var card in chosen)
        {
            player.Hand.Remove(card);
            ResetCardForPrivateZone(card);
            player.Library.Add(card);
        }
        DrawCards(player, chosen.Count, logEffectDraw: true, exchanged: chosen);
        ShuffleLibrary(player, "调度后重洗牌库");
        player.MulliganDone = true;
        AddEvent("mulligan", playerIndex, $"{player.Name} 完成调度（{chosen.Count} 张）");
        if (State.Players.All(candidate => candidate.MulliganDone))
        {
            if (State.Variant is not null) RevealVariantArmor();
            RunAutomaticTurnStart();
        }
        return CommandResult.Ok();
    }

    private void RunAutomaticTurnStart()
    {
        var playerIndex = State.ActivePlayer;
        var player = State.Players[playerIndex];
        var playerLogGroupId = $"turn:{State.TurnSerial}";
        ExpireEffectsAtPlayerTurnStart(playerIndex);
        AddPlayerLogEvent("turn-start", playerIndex, $"第 {State.Round} 回合 · {player.Name} 回合",
            playerLogGroupId, "turn-start");

        State.Phase = L12Phase.Disaster;
        AddEvent("phase", playerIndex, "执行触发天灾");
        ResolveTurnStartDisasterEffectIfNeeded();
        if (DisastersEnabled && State.DisasterValue > 8)
        {
            State.ResumeTurnStartAfterStack = true;
            // 回合阶段的自然增长永远是“开场触发”，不取决于这是第几回合。
            State.CheckDisasterAfterStack = false;
            State.PendingDisasterTriggerSource = null;
            BeginDisasterTrigger(DisasterTriggerSourceTurnPhase, atTurnStart: true);
            // Effects may settle synchronously.  In that case AfterStackSettled
            // has already resumed (or ended) the turn-start sequence; continuing
            // here would execute Reset/Draw/Morale a second time.
            if (!State.ResumeTurnStartAfterStack) return;
            if (State.EffectStack.Count > 0 || State.PendingPrompts.Count > 0) return;
            State.ResumeTurnStartAfterStack = false;
        }
        else if (DisastersEnabled)
        {
            AddEvent("phase-detail", playerIndex, $"当前天灾值为 {State.DisasterValue}，未达到触发条件");
        }
        ContinueAutomaticTurnStart();
    }

    private void ContinueAutomaticTurnStart()
    {
        if (State.Variant is not null)
        {
            ContinueTeamTurnStart();
            return;
        }
        var playerIndex = State.ActivePlayer;
        var player = State.Players[playerIndex];
        var playerLogGroupId = $"turn:{State.TurnSerial}";
        if (State.Phase == L12Phase.GameOver) return;

        State.Phase = L12Phase.Reset;
        var avalonTurnStartKey = $"trigger:avalon-turn-start:{State.TurnSerial}";
        if ((player.MasterId == "S02-06D1" || HasCity(player.PlayerIndex, "S02-06D1")) && player.UsedAbilities.Add(avalonTurnStartKey))
        {
            State.ResumeTurnStartAfterStack = true;
            QueueAvalonTurnStart(playerIndex);
            if (!State.ResumeTurnStartAfterStack) return;
            if (State.EffectStack.Count > 0 || State.PendingPrompts.Count > 0
                || State.PendingActivations.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
                return;
            State.ResumeTurnStartAfterStack = false;
        }
        AddEvent("phase", playerIndex, "执行重置阶段");
        Untap(player);
        AddEvent("phase-detail", playerIndex, "将本回合玩家所有可以重置的士气、军团与圣物转为活跃");

        State.Phase = L12Phase.Draw;
        AddEvent("phase", playerIndex, "执行抽牌阶段");
        string? drawSummary = null;
        if (player.MasterId == "S01-03M1")
        {
            MillWithPlayerLog(player, 2, "瓦尔基里的抽牌阶段替代效果",
                playerLogGroupId, "turn-start");
            if (State.Phase == L12Phase.GameOver) return;
            AddEvent("phase-detail", playerIndex, "瓦尔基里将抽牌阶段改为弃置牌库顶部2张牌");
        }
        else if (State.Round == 1 && playerIndex == State.FirstPlayer)
        {
            AddEvent("phase-detail", playerIndex, "先手玩家首回合不抽牌");
            drawSummary = "先手首回合不抽牌";
        }
        else if (!Draw(player, 1))
        {
            SetWinner(OpposingLeader(playerIndex), "抽牌阶段牌库为空");
            return;
        }
        else
        {
            AddEvent("phase-detail", playerIndex, "从牌库抽取 1 张牌");
            drawSummary = "抽取1张牌";
        }

        State.Phase = L12Phase.Morale;
        AddEvent("phase", playerIndex, "执行士气阶段");
        var moraleAdded = AddMorale(player, State.Round == 1 && playerIndex == State.FirstPlayer ? 1 : 2);
        AddEvent("phase-detail", playerIndex, $"从士气牌库追加 {moraleAdded} 张士气");
        var turnBegin = new List<string>(2);
        if (!string.IsNullOrEmpty(drawSummary)) turnBegin.Add(drawSummary);
        if (moraleAdded > 0) turnBegin.Add($"追加{moraleAdded}张士气");
        if (turnBegin.Count > 0)
            AddPlayerLogEvent("turn-begin", playerIndex, $"回合开始：{string.Join("、", turnBegin)}",
                playerLogGroupId, "turn-start");

        State.Phase = L12Phase.Main;
        AddEvent("phase", playerIndex, "进入主要阶段");
        if (DisastersEnabled) BeginMainPhaseDisasterEffect();
    }

    private void ContinueTeamTurnStart()
    {
        var variant = State.Variant;
        if (variant is null || State.Phase == L12Phase.GameOver) return;
        var captain = State.ActivePlayer;
        var members = GetTeamMemberIndexes(captain);
        var count = members.Count;
        if (count == 0) return;
        var playerLogGroupId = $"turn:{State.TurnSerial}";

        while (true)
        {
            var cursor = variant.SetupCursor;
            if (cursor < count)
            {
                State.Phase = L12Phase.Reset;
                var memberIndex = members[cursor];
                var player = State.Players[memberIndex];
                var avalonTurnStartKey = $"trigger:avalon-turn-start:{State.TurnSerial}";
                if ((player.MasterId == "S02-06D1" || HasCity(player.PlayerIndex, "S02-06D1")) && player.UsedAbilities.Add(avalonTurnStartKey))
                {
                    State.ResumeTurnStartAfterStack = true;
                    QueueAvalonTurnStart(memberIndex);
                    if (!State.ResumeTurnStartAfterStack) return;
                    if (variant.SetupCursor != cursor) return;
                    if (State.EffectStack.Count > 0 || State.PendingPrompts.Count > 0
                        || State.PendingActivations.Count > 0 || State.PendingTriggerStackCandidates.Count > 0)
                        return;
                    State.ResumeTurnStartAfterStack = false;
                }
                AddEvent("phase", memberIndex, "执行重置阶段");
                UntapSeat(player, cursor == 0);
                AddEvent("phase-detail", memberIndex, "将本回合玩家所有可以重置的士气、军团与圣物转为活跃");
                variant.SetupCursor = cursor + 1;
                continue;
            }

            if (cursor < count * 2)
            {
                State.Phase = L12Phase.Draw;
                var memberIndex = members[cursor - count];
                var player = State.Players[memberIndex];
                variant.SetupCursor = cursor + 1;
                AddEvent("phase", memberIndex, "执行抽牌阶段");
                if (player.MasterId == "S01-03M1")
                {
                    MillWithPlayerLog(player, 2, "瓦尔基里的抽牌阶段替代效果",
                        playerLogGroupId, "turn-start");
                    if (State.Phase == L12Phase.GameOver) return;
                    AddEvent("phase-detail", memberIndex, "瓦尔基里将抽牌阶段改为弃置牌库顶部2张牌");
                }
                else if (State.Round == 1 && SameSide(memberIndex, State.FirstPlayer))
                {
                    AddEvent("phase-detail", memberIndex, "先手玩家首回合不抽牌");
                }
                else if (!Draw(player, 1))
                {
                    SetWinner(OpposingLeader(captain), "抽牌阶段牌库为空");
                    return;
                }
                else
                {
                    AddEvent("phase-detail", memberIndex, "从牌库抽取 1 张牌");
                }
                continue;
            }

            if (cursor < count * 3)
            {
                State.Phase = L12Phase.Morale;
                var memberIndex = members[cursor - count * 2];
                var player = State.Players[memberIndex];
                variant.SetupCursor = cursor + 1;
                AddEvent("phase", memberIndex, "执行士气阶段");
                var firstTeam = State.Round == 1 && SameSide(memberIndex, State.FirstPlayer);
                var moraleAdded = AddMorale(player, firstTeam ? 1 : 2);
                AddEvent("phase-detail", memberIndex, $"从士气牌库追加 {moraleAdded} 张士气");
                var turnBegin = new List<string>(2);
                if (player.MasterId != "S01-03M1")
                    turnBegin.Add(firstTeam ? "先手首回合不抽牌" : "抽取1张牌");
                if (moraleAdded > 0) turnBegin.Add($"追加{moraleAdded}张士气");
                if (turnBegin.Count > 0)
                    AddPlayerLogEvent("turn-begin", memberIndex, $"回合开始：{string.Join("、", turnBegin)}",
                        playerLogGroupId, "turn-start");
                continue;
            }

            if (cursor == count * 3)
            {
                State.Phase = L12Phase.Main;
                variant.SetupCursor = cursor + 1;
                State.ResumeTurnStartAfterStack = false;
                AddEvent("phase", captain, "进入主要阶段");
                if (DisastersEnabled) BeginMainPhaseDisasterEffect();
            }
            return;
        }
    }

    private CommandResult EndTurn(int playerIndex)
    {
        if (!CanAct(playerIndex)) return CommandResult.Reject("只能在自己的主要阶段结束回合");
        var variant = State.Variant;
        if (variant is null)
        {
            if (!TryPromptRingEndDiscard(playerIndex)) BeginEndPhase(playerIndex);
            return CommandResult.Ok();
        }
        var bit = 1 << playerIndex;
        if ((variant.EndMask & bit) != 0)
        {
            variant.EndMask &= ~bit;
            return CommandResult.Ok();
        }
        variant.EndMask |= bit;
        if (!TeamAllConfirmed(variant.EndMask, State.ActivePlayer)) return CommandResult.Ok();
        variant.EndMask = 0;
        variant.RingCursor = 0;
        ContinueTeamRingDiscard(playerIndex);
        return CommandResult.Ok();
    }

    private bool TeamAllConfirmed(int mask, int captainIndex)
    {
        var playerCount = State.Players.Length;
        for (var i = 0; i < playerCount; i++)
            if (SameSide(i, captainIndex) && (mask & (1 << i)) == 0) return false;
        return true;
    }

    private List<int> GetTeamMemberIndexes(int captainIndex)
    {
        var members = new List<int>();
        var playerCount = State.Players.Length;
        for (var i = 0; i < playerCount; i++)
            if (SameSide(i, captainIndex)) members.Add(i);
        return members;
    }

    private bool TryPromptRingEndDiscard(int playerIndex)
    {
        var player = State.Players[playerIndex];
        var excess = player.Hand.Count - 6;
        if (excess <= 0 || !L12StructuredCardRules.HasRelicInRelicZone(player, "S02-0305")) return false;
        CreatePrompt(playerIndex, "hand-cards", "安德华拉诺特：弃置手牌直至手牌数量为6张",
            player.Hand.Select(card => card.InstanceId), excess, excess,
            "s2-ring-end-discard", isPrivate: true);
        return true;
    }

    private void ContinueTeamRingDiscard(int playerIndex)
    {
        var variant = State.Variant;
        if (variant is null)
        {
            BeginEndPhase(playerIndex);
            return;
        }
        var captain = State.ActivePlayer;
        var members = GetTeamMemberIndexes(captain);
        while (variant.RingCursor < members.Count)
        {
            var memberIndex = members[variant.RingCursor];
            variant.RingCursor++;
            if (TryPromptRingEndDiscard(memberIndex)) return;
        }
        variant.RingCursor = 0;
        BeginEndPhase(captain);
    }

    private void BeginEndPhase(int playerIndex)
    {
        var variant = State.Variant;
        if (variant is not null)
        {
            var captain = State.ActivePlayer;
            var enteringEnd = State.Phase != L12Phase.End;
            State.Phase = L12Phase.End;
            if (enteringEnd)
            {
                AddEvent("phase", captain, "执行结束阶段");
                if (DisastersEnabled) ResolveEndPhaseDisasterEffect(captain);
            }
            if (State.PendingPrompts.Count == 0 && State.EffectStack.Count == 0)
                CompleteEndTurn(captain);
            return;
        }
        State.Phase = L12Phase.End;
        AddEvent("phase", playerIndex, "执行结束阶段");
        if (DisastersEnabled) ResolveEndPhaseDisasterEffect(playerIndex);
        if (State.PendingPrompts.Count == 0 && State.EffectStack.Count == 0) CompleteEndTurn(playerIndex);
    }

    // 反击、阵亡或登场可在对方行动时产生只持续本回合的效果。每个席位都要清理。
    private static void ResetPlayerTurnModifiers(L12PlayerState current)
    {
        current.NextLegionChargeMaxCost = null;
        current.NextLegionEntryDiscount = 0;
        current.FreeTacticCount = 0;
        current.TemporaryMorale = 0;
        current.BackRowCannotSupport = false;
        current.ReturnedMoraleThisTurn = 0;
        current.TombNamedLegionsLeftThisTurn = 0;
        current.NextFactionLegionDiscount = 0;
        current.NextS2SunDisasterLegionDiscount = 0;
        current.NextS2OlympusLegionDiscount = 0;
        current.NextS2PromotionGodPowerDiscount = 0;
        current.NextOtherworldLegionEntryDiscount = 0;
    }

    private void CompleteEndTurn(int playerIndex)
    {
        if (State.Variant is not null)
        {
            CompleteTeamEndTurn();
            return;
        }
        var current = State.Players[playerIndex];
        if (ResolveS2DelayedEndTurnCards(playerIndex)) return;
        if (State.Phase == L12Phase.GameOver) return;
        ReturnWukongMasterLegions(current, "我方回合结束", resumeEndTurn: true);
        if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
            || State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0
            || State.EffectStack.Count > 0 || State.DeferredEffectStack.Count > 0
            || State.ResponseWindow is not null) return;
        if (OfferNezhaAttachment(current)) return;
        current.MasterMoraleWaiverUntilTurn = -1;
        current.NextMasterDamageToOpponentBecomesTwoUntilTurn = -1;
        // 以该玩家的真实回合为界。诸神黄昏追加的回合也能接收本回合中新产生的加费。
        current.NextActiveTacticSurcharge = current.DeferredActiveTacticSurcharge;
        current.DeferredActiveTacticSurcharge = 0;
        if (current.TachibanaDeathFieldCostGrantedTurns is { } grants)
        {
            grants.RemoveAll(turn => turn < State.TurnSerial);
            if (grants.Count == 0) current.TachibanaDeathFieldCostGrantedTurns = null;
        }
        foreach (var player in State.Players)
        {
            ResetPlayerTurnModifiers(player);
            player.MasterDamageTakenThisTurn = 0;
            player.MasterDamageTakenOutsideDisasterThisTurn = 0;
            player.HandDiscardedByMasterThisTurn = false;
            ResetTemporaryCardState(player, State.TurnSerial, playerIndex);
            player.UsedAbilities.Clear();
        }
        if (!DisastersEnabled || L12ActiveDisasterRules.DisasterValueLocked(State.ActiveDisaster?.CardId))
            SetDisasterValue(0);
        else
        {
            if (State.DisasterValue + 1 > 8)
                State.PendingDisasterTriggerSource = DisasterTriggerSourceTurnPhase;
            AdjustDisasterValue(1, playerIndex, "天灾值增加至 {value}");
        }
        AddEvent("end-turn", playerIndex, $"{current.Name} 结束回合");
        if (State.ExtraTurnsForPlayer == playerIndex)
            State.ExtraTurnsForPlayer = -1;
        else
            State.ActivePlayer = OpposingLeader(playerIndex);
        CompleteReportRound();
        State.Round++;
        State.TurnSerial++;
        RecalculateContinuousTroops();
        // Allocate the full surviving negative amounts only after the new
        // turn's continuous conditions are known. The protocol remains gated.
        if (State.TimedTroopsReductionAbsorptionProtocolEnabled)
            foreach (var player in State.Players)
            foreach (var card in player.Field.SelectMany(row => row).Where(card => card is not null)
                         .Cast<L12CardInstance>().Concat(player.MasterLegionState is null ? [] : [player.MasterLegionState]))
                RebuildTimedTroopsAbsorptions(card);
        RunAutomaticTurnStart();
    }

    private void CompleteTeamEndTurn()
    {
        var variant = State.Variant;
        if (variant is null || State.Phase == L12Phase.GameOver) return;
        var captain = State.ActivePlayer;
        var members = GetTeamMemberIndexes(captain);
        var count = members.Count;

        while (variant.EndCursor < count)
        {
            var memberIndex = members[variant.EndCursor];
            var current = State.Players[memberIndex];
            if (ResolveS2DelayedEndTurnCards(memberIndex)) return;
            if (State.Phase == L12Phase.GameOver) return;
            ReturnWukongMasterLegions(current, "我方回合结束", resumeEndTurn: true);
            if (State.PendingPrompts.Count > 0 || State.PendingActivations.Count > 0
                || State.PendingTriggerBatches.Count > 0 || State.PendingTriggerStackCandidates.Count > 0
                || State.EffectStack.Count > 0 || State.DeferredEffectStack.Count > 0
                || State.ResponseWindow is not null) return;
            if (OfferNezhaAttachment(current)) return;
            current.MasterMoraleWaiverUntilTurn = -1;
            current.NextMasterDamageToOpponentBecomesTwoUntilTurn = -1;
            current.NextActiveTacticSurcharge = current.DeferredActiveTacticSurcharge;
            current.DeferredActiveTacticSurcharge = 0;
            if (current.TachibanaDeathFieldCostGrantedTurns is { } grants)
            {
                grants.RemoveAll(turn => turn < State.TurnSerial);
                if (grants.Count == 0) current.TachibanaDeathFieldCostGrantedTurns = null;
            }
            variant.EndCursor++;
        }

        foreach (var player in State.Players)
        {
            ResetPlayerTurnModifiers(player);
            player.MasterDamageTakenThisTurn = 0;
            player.MasterDamageTakenOutsideDisasterThisTurn = 0;
            player.HandDiscardedByMasterThisTurn = false;
            ResetTemporaryCardState(player, State.TurnSerial, captain);
            player.UsedAbilities.Clear();
        }
        if (!DisastersEnabled || L12ActiveDisasterRules.DisasterValueLocked(State.ActiveDisaster?.CardId))
            SetDisasterValue(0);
        else
        {
            if (State.DisasterValue + 1 > 8)
                State.PendingDisasterTriggerSource = DisasterTriggerSourceTurnPhase;
            AdjustDisasterValue(1, captain, "天灾值增加至 {value}");
        }
        AddEvent("end-turn", captain, $"{State.Players[captain].Name} 结束回合");
        if (State.ExtraTurnsForPlayer >= 0 && State.ExtraTurnsForPlayer < State.Players.Length
            && SameSide(State.ExtraTurnsForPlayer, captain))
            State.ExtraTurnsForPlayer = -1;
        else
            State.ActivePlayer = OpposingLeader(captain);
        variant.EndMask = 0;
        variant.EndCursor = 0;
        variant.RingCursor = 0;
        variant.SetupCursor = 0;
        CompleteReportRound();
        State.Round++;
        State.TurnSerial++;
        RecalculateContinuousTroops();
        if (State.TimedTroopsReductionAbsorptionProtocolEnabled)
            foreach (var player in State.Players)
            foreach (var card in player.Field.SelectMany(row => row).Where(card => card is not null)
                         .Cast<L12CardInstance>().Concat(player.MasterLegionState is null ? [] : [player.MasterLegionState]))
                RebuildTimedTroopsAbsorptions(card);
        RunAutomaticTurnStart();
    }

    private CommandResult Surrender(int playerIndex)
    {
        SetWinner(OpposingLeader(playerIndex), $"{State.Players[playerIndex].Name} 投降");
        return CommandResult.Ok();
    }

    private bool HasPendingTriggers => State.PendingTriggerBatches.Count > 0
        || State.PendingTriggerStackCandidates.Count > 0;

    private bool MainDecisionBoundaryFree() => State.Phase == L12Phase.Main
        && State.PendingDefense is null && State.ResponseWindow is null
        && State.PendingPrompts.Count == 0
        && State.PendingActivations.Count == 0
        && State.EffectStack.Count == 0 && State.DeferredEffectStack.Count == 0;

    private bool HasStrandedMainTriggers() => HasPendingTriggers && MainDecisionBoundaryFree()
        && _effectWorkDispatchDepth == 0 && !_stackProgressDraining;

    private bool CanAct(int playerIndex) => SameSide(State.ActivePlayer, playerIndex)
        && MainDecisionBoundaryFree() && !HasPendingTriggers;

    private bool Draw(L12PlayerState player, int count, bool logEffectDraw = true)
        => DrawCards(player, count, logEffectDraw, exchanged: null);

    private bool DrawCards(L12PlayerState player, int count, bool logEffectDraw,
        IReadOnlyList<L12CardInstance>? exchanged)
    {
        if (State.Phase == L12Phase.GameOver) return false;
        var origin = State.IsResolvingStack ? State.EffectStack.LastOrDefault() : null;
        var result = PerformDraw(player, count, logEffectDraw, exchanged, origin);
        return CompleteLibrarySequence(player, result, count, origin, origin?.SourceName ?? "抽牌");
    }

    private L12LibraryResult PerformDraw(L12PlayerState player, int count, bool logEffectDraw,
        IReadOnlyList<L12CardInstance>? exchanged, L12StackItem? origin)
    {
        var replacement = 0;
        var result = L12LibraryOps.Draw(player, count, card =>
        {
            ResetCardForPrivateZone(card);
            if (L12ActiveDisasterRules.LibraryInformationPublic(State.ActiveDisaster?.CardId))
                AddEvent("reveal", player.PlayerIndex,
                    $"〈天地异变〉公开{player.Name}抽到的〈{card.Name}〉", card);
            TrackCardFact("draw", player.PlayerIndex, card, "library", "hand",
                data: exchanged is null ? null : new Dictionary<string, string>
                {
                    ["exchangedInstanceId"] = exchanged[replacement++].InstanceId,
                });
            if (origin is not null)
                NotifyCardAddedToHandByEffect(player, card, "library", $"{player.Name}因效果将{card.Name}加入手牌");
        });
        if (origin is not null && logEffectDraw && result.Cards.Count > 0)
        {
            var source = FindSource(origin);
            AddPlayerLogEvent("draw", player.PlayerIndex,
                $"〈{origin.SourceName}〉使{player.Name}抽取 {result.Cards.Count} 张牌",
                origin.Data.GetValueOrDefault("playerLogGroupId"),
                origin.Data.GetValueOrDefault("playerLogTiming") ?? origin.Trigger, null,
                source is null ? [] : [source]);
        }
        return result;
    }

    private int AddMorale(L12PlayerState player, int count, bool tapped = false, bool fromFactionEffect = false)
    {
        if (count > 0 && player.FactionMoraleAdditionForbiddenUntilTurn == State.TurnSerial
            && !fromFactionEffect)
        {
            AddEvent("effect-cancelled", player.PlayerIndex,
                "始皇帝 嬴政使本回合无法以阵营效果以外的方式追加士气");
            return 0;
        }
        var added = 0;
        for (var i = 0; i < count && player.MoraleDeck.Count > 0; i++)
        {
            var card = player.MoraleDeck[0];
            player.MoraleDeck.RemoveAt(0);
            card.Tapped = tapped;
            player.Morale.Add(card);
            added++;
        }
        return added;
    }

    private int ActiveResourceCount(L12PlayerState player)
        => player.TemporaryMorale + player.Morale.Count(card => !card.Tapped)
            + SpendableFieldMoraleResources(player).Count()
            + (CanSpendSharedMorale(player) ? 1 : 0);

    private int ActiveMoraleCountWithoutTombGuards(L12PlayerState player)
        => player.TemporaryMorale + player.Morale.Count(card => !card.Tapped)
            + (CanSpendSharedMorale(player) ? 1 : 0);

    private bool TryConsumeMorale(L12PlayerState player, int cost, bool preferTombGuards = false, bool allowTombGuards = true)
    {
        if (!CanSpendSharedMorale(player))
            return TryConsumePersonalMorale(player, cost, preferTombGuards, allowTombGuards);
        var waived = Math.Min(cost, player.MasterMoraleWaiverCredit);
        if ((allowTombGuards ? ActiveResourceCount(player) : ActiveMoraleCountWithoutTombGuards(player)) + waived < cost)
            return false;
        var payable = cost - waived;
        var temporary = Math.Min(payable, player.TemporaryMorale);
        var remaining = payable - temporary;
        var guards = SpendableFieldMoraleResources(player).ToList();
        var tappedGuards = new List<L12CardInstance>();
        var tappedMorale = new List<L12MoraleCard>();
        if (allowTombGuards && preferTombGuards && remaining > 0)
        {
            var take = Math.Min(remaining, guards.Count);
            tappedGuards.AddRange(guards.Take(take));
            remaining -= take;
        }
        if (remaining > 0)
        {
            var morale = player.Morale.Where(card => !card.Tapped).Take(remaining).ToList();
            tappedMorale.AddRange(morale);
            remaining -= morale.Count;
        }
        if (allowTombGuards && remaining > 0)
        {
            var take = Math.Min(remaining, guards.Count - tappedGuards.Count);
            if (take > 0)
            {
                tappedGuards.AddRange(guards.Skip(tappedGuards.Count).Take(take));
                remaining -= take;
            }
        }
        var useShared = remaining == 1 && CanSpendSharedMorale(player);
        if (useShared) remaining = 0;
        if (remaining != 0) return false;
        if (useShared && State.Variant?.TrySpendShared(player.PlayerIndex) != true) return false;
        player.MasterMoraleWaiverCredit -= waived;
        player.TemporaryMorale -= temporary;
        foreach (var card in tappedMorale) card.Tapped = true;
        foreach (var guard in tappedGuards) guard.Tapped = true;
        return true;
    }

    private bool TryConsumePersonalMorale(L12PlayerState player, int cost, bool preferTombGuards = false, bool allowTombGuards = true)
    {
        var waived = Math.Min(cost, player.MasterMoraleWaiverCredit);
        if ((allowTombGuards ? ActiveResourceCount(player) : ActiveMoraleCountWithoutTombGuards(player)) + waived < cost)
            return false;
        player.MasterMoraleWaiverCredit -= waived;
        cost -= waived;
        var temporary = Math.Min(cost, player.TemporaryMorale);
        player.TemporaryMorale -= temporary;
        var remaining = cost - temporary;
        allowTombGuards = allowTombGuards && SpendableFieldMoraleResources(player).Any();
        if (allowTombGuards && preferTombGuards)
        {
            var guards = SpendableFieldMoraleResources(player).Take(remaining).ToList();
            foreach (var guard in guards) guard.Tapped = true;
            remaining -= guards.Count;
        }
        var available = player.Morale.Where(card => !card.Tapped).Take(remaining).ToList();
        foreach (var card in available) card.Tapped = true;
        remaining -= available.Count;
        if (allowTombGuards && remaining > 0)
        {
            var guards = SpendableFieldMoraleResources(player).Take(remaining).ToList();
            foreach (var guard in guards) guard.Tapped = true;
            remaining -= guards.Count;
        }
        return remaining == 0;
    }

    private static bool CanReturnMorale(L12PlayerState player, int count) => player.Morale.Count >= count;

    private static bool NeedsManualReturnMoraleSelection(L12PlayerState player, int count, bool requireActive = false)
    {
        var eligible = player.Morale.Where(card => !requireActive || !card.Tapped).ToArray();
        if (count <= 0 || eligible.Length <= count) return false;
        // 返还对象会恢复为活跃并清除 CannotUntap 锁；但若候选卡号或锁定状态不同，
        // 自动替玩家选牌会改变“哪一张未返还士气仍留在场上”的后续结果，必须询问。
        return eligible.Select(card => $"{card.Tapped}:{card.IsGodPower}:{card.CardId}:{card.CannotUntapAtNextReset}:{card.CannotUntapUntilRound}")
            .Distinct(StringComparer.Ordinal).Skip(1).Any();
    }

    private bool ReturnMorale(L12PlayerState player, int count)
    {
        if (!CanReturnMorale(player, count)) return false;
        var returned = player.Morale.OrderByDescending(card => card.Tapped).Take(count).ToArray();
        return ReturnSelectedMorale(player, returned);
    }

    private bool ReturnSelectedMoraleById(L12PlayerState player, IReadOnlyCollection<string> selectedIds,
        int count, bool requireActive = false)
    {
        if (!CanReturnSelectedMoraleById(player, selectedIds, count, requireActive)) return false;
        var selected = player.Morale.Where(card => selectedIds.Contains(card.InstanceId)).ToArray();
        return ReturnSelectedMorale(player, selected, requireActive);
    }

    private static bool CanReturnSelectedMoraleById(L12PlayerState player,
        IReadOnlyCollection<string> selectedIds, int count, bool requireActive = false)
    {
        if (selectedIds.Count != count || selectedIds.Distinct(StringComparer.Ordinal).Count() != count) return false;
        var selected = player.Morale.Where(card => selectedIds.Contains(card.InstanceId)).ToArray();
        return selected.Length == count && selected.All(card => !requireActive || !card.Tapped);
    }

    private bool ReturnSelectedMorale(L12PlayerState player, IReadOnlyCollection<L12MoraleCard> returned, bool requireActive = false)
    {
        if (returned.Count == 0 || returned.Distinct().Count() != returned.Count
            || returned.Any(card => !player.Morale.Contains(card) || requireActive && card.Tapped))
            return false;
        foreach (var card in returned)
        {
            player.Morale.Remove(card);
            card.Tapped = false;
            card.IsGodPower = false;
            card.CannotUntapAtNextReset = false;
            card.CannotUntapUntilRound = 0;
            ReturnMoraleCardToDestination(player, card);
        }
        RegisterReturnedMorale(player, returned.Count);
        return true;
    }

    private void RegisterReturnedMorale(L12PlayerState player, int count)
    {
        const string pendingFactionZero = "pending:factionZeroRecovery";
        if (count > 0 && player.PendingStarterMoraleReturnEvents == 0 && player.Morale.Count > 0
            && player.UsedAbilities.Contains(pendingFactionZero))
        {
            static bool IsFactionZeroCandidate(L12TriggerCandidate candidate, int controller)
                => candidate.Controller == controller && candidate.Trigger == "morale-returned-to-zero"
                    && candidate.Data.GetValueOrDefault("ability") == "factionZeroRecovery";
            var factionZeroWorkInProgress = player.UsedAbilities.Contains("trigger:factionZeroRecovery")
                || player.UsedAbilities.Contains("queued:factionZeroRecovery")
                || State.PendingTriggerBatches.Any(batch => batch.Candidates.Any(candidate =>
                    IsFactionZeroCandidate(candidate, player.PlayerIndex)))
                || State.PendingTriggerStackCandidates.Any(candidate =>
                    IsFactionZeroCandidate(candidate, player.PlayerIndex))
                || State.PendingActivations.Any(activation => activation.Controller == player.PlayerIndex
                    && activation.SourceCardId == "S01-01C1" && activation.Ability == "factionZeroRecovery")
                || State.EffectStack.Concat(State.DeferredEffectStack).Any(item =>
                    item.Controller == player.PlayerIndex && item.Trigger == "morale-returned-to-zero"
                    && item.Data.GetValueOrDefault("ability") == "factionZeroRecovery");
            if (!factionZeroWorkInProgress) player.UsedAbilities.Remove(pendingFactionZero);
        }

        player.ReturnedMoraleThisTurn += count;
        if (count > 0) player.PendingStarterMoraleReturnEvents++;
        if (player.PlayerIndex == State.ActivePlayer && player.Faction == "tianting" && player.Morale.Count == 0
            && player.MoraleDeck.Count > 0 && !player.UsedAbilities.Contains("trigger:factionZeroRecovery")
            && !player.UsedAbilities.Contains(pendingFactionZero))
            player.UsedAbilities.Add(pendingFactionZero);
    }

    private void ReturnMoraleCardToDestination(L12PlayerState player, L12MoraleCard card)
    {
        if (L12StructuredCardSemantics.MoraleZoneResourceRule(card.CardId) is { ReturnsToOwnerGraveyard: true })
        {
            var lotus = CreateCard(card.CardId, card.InstanceId);
            player.Graveyard.Add(lotus);
            AddEvent("grave", player.PlayerIndex, "作为士气被返还的〈黑色莲花〉置入墓地", lotus);
            return;
        }
        player.MoraleDeck.Add(card);
    }

    private static object[] SnapshotMorale(L12PlayerState player)
        => player.Morale.Select(card => (object)new
        {
            card.InstanceId,
            card.CardId,
            card.Tapped,
            card.IsGodPower,
            card.CannotUntapAtNextReset,
            card.CannotUntapUntilRound,
            resourceType = L12StructuredCardSemantics.MoraleZoneResourceRule(card.CardId)?.ResourceType
                ?? (card.IsGodPower ? "god-power" : "morale"),
        }).ToArray();

    private bool CanFlipMoraleToGodPower(L12MoraleCard card, bool onlyTapped = false)
        => !card.IsGodPower
            && (!onlyTapped || card.Tapped)
            && _catalog.MoraleIdentities.CanUseGodPowerFace(card.CardId);

    private bool CanToggleMoraleFace(L12MoraleCard card)
        => _catalog.MoraleIdentities.CanUseGodPowerFace(card.CardId);

    private void DiscardAttachedCards(L12CardInstance host, string reason)
    {
        var fallbackOwner = CardOwner(host, State.Players[0]);
        foreach (var attached in host.AttachedCards.ToArray())
        {
            var owner = CardOwner(attached, fallbackOwner);
            ResetCardForPrivateZone(attached);
            if (L12SpecialDeckRules.VanishesWhenLeavingField(attached))
            {
                AddEvent("derived-vanished", owner.PlayerIndex,
                    $"{reason}，衍生卡〈{attached.Name}〉离场时消灭，不进入其他区域", attached, host);
            }
            else
            {
                owner.Graveyard.Add(attached);
                AddEvent("grave", owner.PlayerIndex, $"{reason}，{attached.Name}置入所有者墓地", attached, host);
            }
        }
        host.AttachedCards.Clear();
        host.Abilities.RemoveAll(view => view.Id == "discardHolyLock");
    }

    private static L12CardInstance[] DetachPromotionFoundations(L12CardInstance host)
    {
        if (S2PromotionFoundationCardId(host.CardId) is not { } foundationCardId)
            return [];
        var foundationName = host.Name.EndsWith("·晋升", StringComparison.Ordinal)
            ? host.Name[..^"·晋升".Length]
            : host.Name;
        var foundations = host.AttachedCards
            .Where(attached => !attached.HasTrait("晋升者") && attached.Faction == "olympus"
                && (attached.CardId == foundationCardId || attached.Name == foundationName))
            .ToArray();
        foreach (var foundation in foundations)
            host.AttachedCards.Remove(foundation);
        return foundations;
    }

    private void MovePromotionFoundationsToZone(IEnumerable<L12CardInstance> foundations,
        L12PlayerState fallbackOwner, string destination, string reason)
    {
        foreach (var foundation in foundations)
        {
            var owner = CardOwner(foundation, fallbackOwner);
            ResetCardForPrivateZone(foundation);
            switch (destination)
            {
                case "hand":
                    if (State.IsResolvingStack || State.EffectStack.Count > 0)
                        AddCardToHandByEffect(owner, foundation, "field",
                            $"{foundation.Name}随晋升叠放组合加入所有者手牌");
                    else AddTrackedHandCard(owner, foundation, "field");
                    break;
                case "library-top": owner.Library.Insert(0, foundation); break;
                case "library-bottom": owner.Library.Add(foundation); break;
                case "removed": owner.Removed.Add(foundation); break;
                case "vanished":
                    AddEvent("derived-vanished", owner.PlayerIndex,
                        $"{reason}，{foundation.Name}随晋升叠放组合消灭，不进入其他区域", foundation);
                    break;
                default: owner.Graveyard.Add(foundation); break;
            }
            AddEvent("promotion-stack-leave", owner.PlayerIndex,
                $"{foundation.Name}随晋升叠放组合进入同一目标区域", foundation);
        }
    }

    private L12PlayerState CardOwner(L12CardInstance card, L12PlayerState fallback)
        => card.OwnerIndex is { } index && (uint)index < (uint)State.Players.Length ? State.Players[index] : fallback;

    private void Untap(L12PlayerState player) => UntapSeat(player, resetBattlefield: true);

    private void UntapSeat(L12PlayerState player, bool resetBattlefield)
    {
        State.Variant?.ResetShared(player.PlayerIndex, State.TurnSerial);
        player.MasterTapped = false;
        foreach (var morale in player.Morale)
            if (CanUntapDuringReset(morale)) morale.Tapped = false;
        if (resetBattlefield)
        {
            // 回合开始的"休整→活跃"是按批次发生的：先记下将要翻转的场上卡牌，写完状态后逐张补事实，
            // 前端状态层才能据此播放过渡（快照差异不足以证明这是一次新动作）。
            // 注意：CanUntapDuringReset 会消费一次性的"下次重置不能活跃"标记，
            // 因此每张牌只能调用一次；先只按当前状态记录候选，再在唯一一次判定后比对结果。
            var tappedBeforeReset = new List<L12CardInstance>();
            foreach (var row in player.Field)
                foreach (var card in row)
                    if (card is not null && card.Tapped) tappedBeforeReset.Add(card);
            // Only a solo seat can own a city. Use the same once-per-reset eligibility check as the battlefield.
            IEnumerable<L12CardInstance?[]> resetRows = player.Field;
            if (State.Variant?.CityCards[player.PlayerIndex] is { } city)
                resetRows = resetRows.Append([city]);
            foreach (var row in resetRows)
                foreach (var card in row)
                    if (card is not null && CanUntapDuringReset(card)) card.Tapped = false;
            foreach (var card in tappedBeforeReset)
                if (!card.Tapped)
                    AddPlayerCardStateTransitionEvent(player.PlayerIndex, card, true, false, $"{card.Name}转为活跃");
        }
        if (player.Relic is not null && CanUntapDuringReset(player.Relic)) player.Relic.Tapped = false;
        if (player.MasterLegionState is { } master && CanUntapDuringReset(master))
            master.Tapped = false;
    }

    private static void ResetTemporaryCardState(L12PlayerState player, int completedTurn, int completedPlayer)
    {
        var cards = player.Field.SelectMany(row => row).Where(card => card is not null).Cast<L12CardInstance>()
            .Concat(player.MasterLegionState is null ? [] : [player.MasterLegionState]);
        foreach (var card in cards)
        {
            L12DerivedStats.ResetForCompletedTurn(card, completedTurn, completedPlayer);
            card.HasStrongAttack = false;
            card.HasSureHit = false;
            card.HasShock = false;
            card.AttacksThisTurn = 0;
            card.NextAttackNoLossUses = 0;
            card.TsukuyomiFrontMoveBonusCount = 0;
            card.TsukuyomiFrontMoveBonusTurn = -1;
            card.GawainMasterDamageBonus = 0;
            card.GawainMasterDamageBonusUntilTurn = -1;
            card.ShockDamageBonus = 0;
            card.ShockDamageBonusUntilTurn = -1;
            card.AttackOnlyTroopsBonus = 0;
            card.AttackOnlyTroopsBonusUntilTurn = -1;
            card.MasterAttackDamageBonus = 0;
            card.MasterAttackDamageBonusUntilTurn = -1;
            card.CanAttackBackAndMasterUntilTurn = card.CanAttackBackAndMasterUntilTurn <= completedTurn ? -1 : card.CanAttackBackAndMasterUntilTurn;
            if (card.CanAttackBackUntilTurn <= completedTurn) card.CanAttackBackUntilTurn = null;
            card.TauntUntilTurn = card.TauntUntilTurn <= completedTurn ? -1 : card.TauntUntilTurn;
            if (card.TauntExpiresAtPlayerTurnEnd == completedPlayer && completedTurn > card.TauntGrantedTurnSerial)
            {
                card.TauntUntilTurn = -1;
                card.TauntExpiresAtPlayerTurnEnd = -1;
                card.TauntGrantedTurnSerial = -1;
            }
            if (card.ReadyAfterNextKillUntilTurn <= completedTurn)
            {
                card.ReadyAfterNextKillUntilTurn = -1;
                card.ReadyAfterNextKillSourceName = null;
            }
            if (card.ImmortalUntilTurn <= completedTurn) ClearImmortal(card);
            else if (card.ImmortalAnyRowUntilTurn <= completedTurn) card.ImmortalAnyRowUntilTurn = null;
        }
    }

    private void ExpireEffectsAtPlayerTurnStart(int playerIndex)
    {
        foreach (var player in State.Players)
        foreach (var card in player.Field.SelectMany(row => row).Where(card => card is not null).Cast<L12CardInstance>()
                     .Concat(player.MasterLegionState is null ? [] : [player.MasterLegionState]))
        {
            if (card.TauntExpiresAtPlayerTurnStart == playerIndex)
            {
                card.TauntUntilTurn = -1;
                card.TauntExpiresAtPlayerTurnStart = -1;
            }
            if (card.ImmortalExpiresAtPlayerTurnStart == playerIndex) ClearImmortal(card);
        }

        var active = State.Players[playerIndex];
        if (active.MasterCannotBeAttackedExpiresAtPlayerTurnStart == playerIndex)
        {
            active.MasterCannotBeAttackedUntilTurn = -1;
            active.MasterCannotBeAttackedExpiresAtPlayerTurnStart = -1;
        }
        if (State.CounterTacticsDisabledExpiresAtPlayerTurnStart == playerIndex)
        {
            State.CounterTacticsDisabledUntilTurnSerial = -1;
            State.CounterTacticsDisabledExpiresAtPlayerTurnStart = -1;
        }
    }

    private void GrantTauntUntilNextOwnTurnEnd(L12CardInstance card, int controller,
        bool requiresFrontRow = false)
    {
        card.TauntUntilTurn = int.MaxValue;
        card.TauntRequiresFrontRow = requiresFrontRow;
        card.TauntExpiresAtPlayerTurnStart = -1;
        card.TauntExpiresAtPlayerTurnEnd = controller;
        card.TauntGrantedTurnSerial = State.TurnSerial;
    }

    private static void ClearImmortal(L12CardInstance card)
    {
        card.ImmortalUses = 0;
        card.ImmortalUntilTurn = -1;
        card.ImmortalRequiresFrontRow = false;
        card.ImmortalAnyRowUntilTurn = null;
        card.ImmortalExpiresAtPlayerTurnStart = -1;
    }

    private static void GrantImmortalUntilNextTurnStart(L12CardInstance card, int controller, bool frontOnly = false)
    {
        // 旧检查点中已失效的不朽可能仍带有前排限制。
        if (card.ImmortalUses <= 0 || card.ImmortalUntilTurn < 0) ClearImmortal(card);
        card.ImmortalRequiresFrontRow = frontOnly && (card.ImmortalUses == 0 || card.ImmortalRequiresFrontRow);
        if (!card.ImmortalRequiresFrontRow) card.ImmortalAnyRowUntilTurn = null;
        card.ImmortalUses = 1;
        card.ImmortalUntilTurn = int.MaxValue;
        card.ImmortalExpiresAtPlayerTurnStart = controller;
    }

    private static void ProtectMasterUntilNextTurnStart(L12PlayerState player, int controller)
    {
        player.MasterCannotBeAttackedUntilTurn = int.MaxValue;
        player.MasterCannotBeAttackedExpiresAtPlayerTurnStart = controller;
    }

    private bool HasActiveImmortal(L12CardInstance card, int row)
        => card.ImmortalUses > 0 && card.ImmortalUntilTurn >= State.TurnSerial
            && (!card.ImmortalRequiresFrontRow || row == 0 || card.ImmortalAnyRowUntilTurn >= State.TurnSerial);

    private static L12CardInstance? FindOnField(L12PlayerState player, string? instanceId, out int row, out int slot)
    {
        for (row = 0; row < 2; row++)
            for (slot = 0; slot < player.Field[row].Length; slot++)
                if (player.Field[row][slot]?.InstanceId == instanceId) return player.Field[row][slot];
        row = slot = -1;
        return null;
    }

    private static bool HasCurrentLegionState(L12CardInstance card)
        => !card.Hidden && (card.CardType == "legion" || card.CardId == "S01-0417" || card.IsMasterLegion);

    private static bool IsFieldLegion(L12CardInstance card)
        => HasCurrentLegionState(card);

    private bool IsAuthoritativeFieldLegion(L12CardInstance card)
        => IsFieldLegion(card) && State.Players.Any(player => player.Field
            .SelectMany(row => row).Any(candidate => candidate?.InstanceId == card.InstanceId));

    private L12CardInstance? FindPublicCard(string? instanceId, out int owner)
    {
        for (owner = 0; owner < State.Players.Length; owner++)
        {
            var card = FindOnField(State.Players[owner], instanceId, out _, out _);
            if (card is not null && ControlsFieldCard(owner, card)) return card;
            if (State.Players[owner].Relic?.InstanceId == instanceId) return State.Players[owner].Relic;
            card = State.Players[owner].ExtraRelics.FirstOrDefault(item => item.InstanceId == instanceId);
            if (card is not null) return card;
            card = State.Players[owner].Resolving.FirstOrDefault(item => item.InstanceId == instanceId);
            if (card is not null) return card;
        }
        owner = -1;
        return null;
    }

    private bool RemoveFromField(L12PlayerState player, L12CardInstance card, bool toGraveyard, string reason = "离场",
        bool queueDeathTrigger = true, L12FieldLeaveKind leaveKind = L12FieldLeaveKind.Defeat,
        bool bypassLethalReplacement = false, bool deferGraveyard = false)
        => RemoveFromFieldWithCause(player, card, toGraveyard, reason, queueDeathTrigger, leaveKind,
            bypassLethalReplacement, deferGraveyard, L12DefeatCause.CardEffect);

    private bool RemoveFromFieldWithCause(L12PlayerState player, L12CardInstance card, bool toGraveyard, string reason = "离场",
        bool queueDeathTrigger = true, L12FieldLeaveKind leaveKind = L12FieldLeaveKind.Defeat,
        bool bypassLethalReplacement = false, bool deferGraveyard = false,
        L12DefeatCause defeatCause = L12DefeatCause.CardEffect)
    {
        var triggerCause = DefeatTriggerCause(defeatCause);
        if (FindOnField(player, card.InstanceId, out var row, out var slot) is null) return false;
        var departureOwner = CardOwner(card, player);
        if (toGraveyard && ReturnsToMasterZoneOnDeparture(card)
            && !CanStoreMasterLegion(departureOwner, card, reason)) return false;
        var isDefeat = toGraveyard && leaveKind == L12FieldLeaveKind.Defeat;
        if (isDefeat && !bypassLethalReplacement && !IsDisasterAuthorityActive()
            && TryOfferImmortalOrPayment(player, card, "effect-lethal-replacement", reason, defeatCause))
        {
            AttachPendingStateBasedKillSourcesToCardLethalSubstitution(card);
            return false;
        }
        if (isDefeat && !bypassLethalReplacement && TryApplyLakeLadySwordReplacement(player, card, reason)) return false;
        if (isDefeat && !bypassLethalReplacement && TryOfferEffectLethalReplacement(player, card, reason, defeatCause))
        {
            AttachPendingStateBasedKillSourcesToCardLethalSubstitution(card);
            return false;
        }
        if (isDefeat && HasActiveImmortal(card, row))
        {
            ClearImmortal(card);
            L12DerivedStats.ClearDamageAndSetCurrentUntilTurnEnd(card, 1000, State.TurnSerial);
            AddSemanticPlayerLogEvent("effect", player.PlayerIndex,
                $"{card.Name} 的免死生效，清除本次伤害并将当前兵力设为 1000",
                new("触发 免死", "兵力变为1000", card.InstanceId, card.Name,
                    card.InstanceId, card.Name), card);
            return false;
        }
        CaptureLastKnownFieldState(card, row);
        var sourceSnapshot = CaptureLastKnownSourceSnapshot(card);
        player.Field[row][slot] = null;
        RecordFieldLegionDeparture(player, card);
        if (toGraveyard)
        {
            if (deferGraveyard)
            {
                if (player.Resolving.All(candidate => candidate.InstanceId != card.InstanceId))
                    player.Resolving.Add(card);
            }
            else
            {
                var owner = CardOwner(card, player);
                var promotionFoundations = DetachPromotionFoundations(card);
                if (card.AttachedCards.Count > 0) DiscardAttachedCards(card, $"{card.Name}离场");
                var returnsToMaster = ReturnsToMasterZoneOnDeparture(card);
                if (returnsToMaster)
                {
                    CompleteMasterLegionDeparture(owner, card);
                    MovePromotionFoundationsToZone(promotionFoundations, owner, "graveyard", $"{card.Name}离场");
                }
                else if (L12SpecialDeckRules.VanishesWhenLeavingField(card))
                {
                    ResetCardForPrivateZone(card);
                    AddEvent("derived-vanished", owner.PlayerIndex,
                        $"衍生卡〈{card.Name}〉离场时消灭，不进入其他区域", card);
                    MovePromotionFoundationsToZone(promotionFoundations, owner, "vanished", $"{card.Name}离场");
                }
                else
                {
                    ResetCardForPrivateZone(card);
                    owner.Graveyard.Add(card);
                    MovePromotionFoundationsToZone(promotionFoundations, owner, "graveyard", $"{card.Name}离场");
                    if (owner.PlayerIndex != player.PlayerIndex)
                        AddEvent("grave", owner.PlayerIndex, $"{card.Name}置入所有者墓地", card);
                }
            }
        }
        AddEvent("leave", player.PlayerIndex, $"{card.Name}{reason}", card);
        AttachPlayerDepartureToLastEvent("leave", card, leaveKind, defeatCause,
            isDefeat ? "graveyard" : "unknown");
        if (queueDeathTrigger)
        {
            var candidates = BuildS1LeaveReactionCandidates(player.PlayerIndex, sourceSnapshot,
                includeTombConstruct: !isDefeat || IsDeathTriggerSuppressedForCurrentTurn(sourceSnapshot),
                wasDefeated: isDefeat).ToList();
            if (isDefeat && HasDeathTrigger(sourceSnapshot))
                candidates.Add(CreateDeathTriggerCandidate(player.PlayerIndex, sourceSnapshot,
                    new Dictionary<string, string> { ["cause"] = triggerCause }));
            if (isDefeat)
            {
                var morrigan = BuildMorriganEnemyDeathCandidate(player.PlayerIndex);
                if (morrigan is not null) candidates.Add(morrigan);
                var nephthys = BuildNephthysOwnDeathCandidate(player.PlayerIndex, sourceSnapshot);
                if (nephthys is not null) candidates.Add(nephthys);
                var artemis = BuildArtemisRangedDeathCandidate(player.PlayerIndex, sourceSnapshot);
                if (artemis is not null) candidates.Add(artemis);
            }
            QueueTriggerCandidates(candidates);
        }
        RecalculateContinuousTroops();
        return true;
    }

    /// <summary>
    /// 《湖中仙女的馈赠》的持续效果不是触发式效果，不进入堆叠，也不能被响应或无效。
    /// 已叠放《王者之剑》的《亚瑟王》即将因致命进攻或效果阵亡时，移除一张剑代替承受。
    /// </summary>
    private static bool CanUseLakeLadySword(L12PlayerState controller, L12CardInstance card)
        => card.CardId == "S02-0601" && controller.SpecialZones.Trials.Any(t => t.CardId == "S02-06S3" && t.TrialCompleted)
            && card.AttachedCards.Any(a => a.CardId == "S02-06S2");

    private bool TryApplyLakeLadySwordReplacement(L12PlayerState controller, L12CardInstance card, string reason,
        L12Prompt? prompt = null)
    {
        if (!CanUseLakeLadySword(controller, card)) return false;
        var trial = controller.SpecialZones.Trials.First(t => t.CardId == "S02-06S3" && t.TrialCompleted);
        var sword = card.AttachedCards.First(a => a.CardId == "S02-06S2");

        // 状态检查型致死若来自本次单个负兵力层，先精确撤销该层；战斗和直接击杀
        // 没有这个调用期配方，继续沿原先的替代时序。
        if (prompt is null) _ = TryCancelPendingLethalTroopsEffectContribution(card, reason);
        else _ = TryApplyEffectLethalTroopsCancellation(card, prompt);
        card.AttachedCards.Remove(sword);
        var owner = CardOwner(sword, controller);
        ResetCardForPrivateZone(sword);
        owner.Graveyard.Add(sword);
        RecalculateContinuousTroops();
        AddSemanticPlayerLogEvent("replacement", controller.PlayerIndex,
            $"《湖中仙女的馈赠》的持续效果移除《王者之剑》，代替〈{card.Name}〉承受本次致命{(reason.Contains("进攻", StringComparison.Ordinal) ? "进攻" : "效果")}",
            new("触发 致命代替", $"移除〈{sword.Name}〉，〈{card.Name}〉未阵亡",
                trial.InstanceId, trial.Name, card.InstanceId, card.Name), trial, card, sword);
        return true;
    }

    private string AchillesReplacementKey(L12CardInstance card)
        => $"s2-achilles-lethal-replacement:{card.InstanceId}:{State.TurnSerial}";

    private bool CanUseAchillesLethalReplacement(L12PlayerState controller, L12CardInstance card)
        => card.CardId == "S02-0504"
            && FindOnField(controller, card.InstanceId, out var row, out _) is not null
            && row == 0
            && !controller.UsedAbilities.Contains(AchillesReplacementKey(card))
            && !controller.UsedAbilities.Contains($"pending:{AchillesReplacementKey(card)}")
            && controller.Morale.Any(morale => morale.IsGodPower && !morale.Tapped);

    private bool TryOfferEffectLethalReplacement(L12PlayerState controller, L12CardInstance card, string reason,
        L12DefeatCause defeatCause)
    {
        // 天灾结算拥有最高优先级，不建立通常的替代/阵亡/离场响应窗口。
        if (IsDisasterAuthorityActive()) return false;
        if (TryOfferCardLethalSubstitution(controller, card, "effect-lethal-replacement", reason))
        {
            var substitution = EffectLethalReplacementPrompt(card.InstanceId);
            if (substitution is not null) substitution.Data["defeatCause"] = defeatCause.ToString();
            return true;
        }
        if (!CanUseAchillesLethalReplacement(controller, card))
            return controller.UsedAbilities.Contains($"pending:{AchillesReplacementKey(card)}");
        controller.UsedAbilities.Add($"pending:{AchillesReplacementKey(card)}");
        var prompt = CreatePrompt(controller.PlayerIndex, "optional",
            $"〈{card.Name}〉即将阵亡，是否消耗并翻转1神力，代替承受本次致命效果？",
            ["yes", "no"], 1, 1, "effect-lethal-replacement", isPrivate: false,
            data: new Dictionary<string, string>
            {
                ["cardInstanceId"] = card.InstanceId,
                ["reason"] = reason,
                ["defeatCause"] = defeatCause.ToString(),
                ["preservedTroops"] = card.Troops.ToString(),
                ["preservedTapped"] = card.Tapped ? "true" : "false",
                ["yes"] = "消耗并翻转1神力，保持当前兵力与活跃/休整状态",
                ["no"] = "不发动",
            });
        AttachPendingLethalTroopsEffectCancellation(card, prompt, reason);
        return true;
    }

    private void ResolveEffectLethalReplacement(int playerIndex, L12Prompt prompt, string choice)
    {
        // Validate restored provenance before clearing pending state or paying a replacement.
        var defeatCause = EffectLethalDefeatCause(prompt);
        var player = State.Players[playerIndex];
        var cardId = prompt.Data.GetValueOrDefault("cardInstanceId");
        var card = FindOnField(player, cardId, out _, out _);
        if (card is null)
        {
            ResumeEffectKillContinuation(prompt);
            return;
        }
        if (prompt.Data.ContainsKey("replacementKind"))
        {
            if (!ResolveEffectCardLethalSubstitution(player, card, prompt, choice, defeatCause))
            {
                var removed = RemoveFromFieldWithCause(player, card, true,
                    prompt.Data.GetValueOrDefault("reason", "阵亡"), bypassLethalReplacement: true,
                    defeatCause: defeatCause);
                if (removed) ResolveAttachedCardLethalKillSources(prompt, card.InstanceId);
            }
            ResumeEffectKillContinuation(prompt);
            return;
        }
        if (choice == SwordChoice && TryApplyLakeLadySwordReplacement(player, card, prompt.Data["reason"], prompt))
        {
            ResumeEffectKillContinuation(prompt);
            return;
        }
        player.UsedAbilities.Remove($"pending:{AchillesReplacementKey(card)}");
        var applied = choice == "yes" && CanUseAchillesLethalReplacement(player, card)
            && L12S2ZoneOps.ConsumeAndFlipGodPower(player, 1);
        if (applied)
        {
            player.UsedAbilities.Add(AchillesReplacementKey(card));
            if (!TryApplyEffectLethalTroopsCancellation(card, prompt))
                card.Troops = int.Parse(prompt.Data["preservedTroops"]);
            card.Tapped = prompt.Data["preservedTapped"] == "true";
            AddSemanticPlayerLogEvent("replacement", playerIndex,
                $"{card.Name}消耗并翻转1神力，代替承受致命效果并保持当时状态",
                new("触发 致命代替", "消耗并翻转1神力，未阵亡且保持原状态",
                    card.InstanceId, card.Name, card.InstanceId, card.Name), card);
            ResumeEffectKillContinuation(prompt);
            return;
        }
        var defeated = RemoveFromFieldWithCause(player, card, true, prompt.Data.GetValueOrDefault("reason", "阵亡"),
            bypassLethalReplacement: true, defeatCause: defeatCause);
        if (defeated) ResolveAttachedCardLethalKillSources(prompt, card.InstanceId);
        ResumeEffectKillContinuation(prompt);
    }

    private bool MoveFieldCardToZone(L12PlayerState player, L12CardInstance card, string destination, string reason,
        bool queueLeaveTrigger = true)
    {
        if (FindOnField(player, card.InstanceId, out var row, out var slot) is null) return false;
        var departureOwner = CardOwner(card, player);
        if (ReturnsToMasterZoneOnDeparture(card)
            && !CanStoreMasterLegion(departureOwner, card, reason)) return false;
        CaptureLastKnownFieldState(card, row);
        var identitiesPublic = !card.Hidden;
        var sourceSnapshot = CaptureLastKnownSourceSnapshot(card);
        player.Field[row][slot] = null;
        RecordFieldLegionDeparture(player, card);
        var owner = CardOwner(card, player);
        var promotionFoundations = DetachPromotionFoundations(card);
        var finalDestination = destination;
        if (card.AttachedCards.Count > 0)
            DiscardAttachedCards(card, $"{card.Name}离场");

        if (ReturnsToMasterZoneOnDeparture(card))
        {
            finalDestination = "master";
            CompleteMasterLegionDeparture(owner, card);
        }
        else if (L12SpecialDeckRules.VanishesWhenLeavingField(card))
        {
            finalDestination = "vanished";
            ResetCardForPrivateZone(card);
            AddEvent("derived-vanished", owner.PlayerIndex,
                $"衍生卡〈{card.Name}〉离场时消灭，不进入其他区域", card);
        }
        // 规则替代：卡面注明“以任何形式离场均视为置入所有者墓地”的卡统一执行该替代。
        else if (L12SpecialDeckRules.AlwaysReturnsToOwnerGraveyard(card))
        {
            finalDestination = "graveyard";
            ResetCardForPrivateZone(card);
            owner.Graveyard.Add(card);
            AddEvent("replacement", owner.PlayerIndex, $"{card.Name}以任何形式离场，改为置入所有者墓地", card);
        }
        else switch (destination)
        {
            case "hand":
                ResetCardForPrivateZone(card);
                if (State.IsResolvingStack || State.EffectStack.Count > 0)
                    AddCardToHandByEffect(owner, card, "field", $"{card.Name}因效果加入所有者手牌");
                else AddTrackedHandCard(owner, card, "field");
                break;
            case "library-top": ResetCardForPrivateZone(card); owner.Library.Insert(0, card); break;
            case "library-bottom": ResetCardForPrivateZone(card); owner.Library.Add(card); break;
            case "removed": ResetCardForPrivateZone(card); owner.Removed.Add(card); break;
            default: ResetCardForPrivateZone(card); owner.Graveyard.Add(card); break;
        }

        var foundationVisibility = promotionFoundations.ToDictionary(foundation => foundation.InstanceId,
            foundation => !foundation.Hidden, StringComparer.Ordinal);
        var beforeFoundationEvents = State.EventSequence;
        MovePromotionFoundationsToZone(promotionFoundations, owner, finalDestination, $"{card.Name}离场");

        AddEvent("leave", player.PlayerIndex, $"{card.Name}{reason}", card);
        if (State.LibraryReturnFactsProtocolEnabled && finalDestination is "library-top" or "library-bottom")
        {
            // The actual destination, not the requested one, controls the receipt.
            // Retain the original per-card leave events and their authority ordering.
            var hostLeave = State.LastAction!;
            var operations = new Dictionary<int, string>();
            foreach (var entry in State.Events.Where(entry => entry.Sequence > beforeFoundationEvents
                         && entry.Type == "promotion-stack-leave").ToArray())
            {
                var foundation = promotionFoundations.FirstOrDefault(foundation =>
                    entry.Cards.Any(visible => visible.InstanceId == foundation.InstanceId));
                if (foundation is null) continue;
                var foundationOwner = CardOwner(foundation, owner);
                if (!foundationOwner.Library.Contains(foundation)) continue;
                if (!operations.TryGetValue(foundationOwner.PlayerIndex, out var operation))
                    operations[foundationOwner.PlayerIndex] = operation = LibraryReturnOperationId(foundationOwner.PlayerIndex, entry.Sequence);
                AttachLibraryReturnFact(entry.Sequence, foundationOwner.PlayerIndex,
                    finalDestination == "library-top" ? 1 : 0, finalDestination == "library-bottom" ? 1 : 0,
                    0, foundationVisibility[foundation.InstanceId], operation);
            }
            if (owner.Library.Contains(card))
            {
                if (!operations.TryGetValue(owner.PlayerIndex, out var operation))
                    operation = LibraryReturnOperationId(owner.PlayerIndex, hostLeave.Sequence);
                AttachLibraryReturnFact(hostLeave.Sequence, owner.PlayerIndex,
                    finalDestination == "library-top" ? 1 : 0, finalDestination == "library-bottom" ? 1 : 0,
                    0, identitiesPublic, operation);
            }
        }
        if (queueLeaveTrigger)
            QueueTriggerCandidates(BuildS1LeaveReactionCandidates(player.PlayerIndex, sourceSnapshot,
                includeTombConstruct: true, wasDefeated: false));
        if (finalDestination == "library-top")
            QueueReturnedToLibraryTopTrigger(player.PlayerIndex, sourceSnapshot);
        RecalculateContinuousTroops();
        return true;
    }

    private void RecordFieldLegionDeparture(L12PlayerState controller, L12CardInstance card)
    {
        // 调用点位于移出阵地之后，因此只检查离场前保留在实例上的当前军团状态。
        if (State.ActivePlayer != controller.PlayerIndex || !HasCurrentLegionState(card)
            || !card.Name.Contains("陵墓", StringComparison.Ordinal)) return;
        controller.TombNamedLegionsLeftThisTurn++;
        // 用户裁定 2026-12-11：这类"累计 N 张、登场费用相应降低"的内部计数不写进对局记录。
        // 计数只服务于〈陵墓圣武士〉的费用计算，玩家在卡牌详情能看到当前费用，
        // 不需要流水里逐次刷出递增行（此前每离场一张就刷一行，同一信息重复多次）。结算逻辑不变。
    }

    private void ResetCardForPrivateZone(L12CardInstance card)
    {
        foreach (var player in State.Players)
            player.UsedAbilities.RemoveWhere(key => IsCardInstanceRuntimeKey(key, card));
        ResetCardAfterLeavingField(card);
    }

    private void ResetCardForFieldEntry(L12CardInstance card)
    {
        ResetCardForPrivateZone(card);
        card.LastKnownEffectiveProfession = null;
        card.LastKnownWasRanged = false;
        card.LastKnownAttachedCardIds.Clear();
    }

    private static void ResetCardAfterLeavingField(L12CardInstance card)
    {
        L12DerivedStats.ClearTroopsReductionState(card);
        card.CostModifier = 0;
        card.ContinuousCostModifier = 0;
        card.PlayCost = null;
        card.MinimumPlayCost = null;
        card.PlayBlockedReason = null;
        card.SpendableResourceType = null;
        card.Troops = card.BaseTroops;
        card.ContinuousTroopsModifier = 0;
        card.ContinuousTroopsBonusGranted = 0;
        card.ContinuousTroopsBonusConsumed = 0;
        card.ContinuousTroopsPenalty = 0;
        card.ContinuousTroopsBonusLayers.Clear();
        card.PersistentTroopsBeforeOverride = null;
        card.SetTroopsValue = null;
        card.SetTroopsUntilTurn = -1;
        card.HasCharge = false;
        card.HasStrongAttack = false;
        card.HasSureHit = false;
        card.HasShock = false;
        card.AttackNoLossUntilTurn = -1;
        card.NextAttackNoLossUses = 0;
        card.ReadyAfterNextKillUntilTurn = -1;
        card.ReadyAfterNextKillSourceName = null;
        card.SureHitAgainstLegionsUntilTurn = -1;
        card.CannotReadyByEffectUntilTurn = -1;
        card.DiscardAtEndOfTurnUntilTurn = -1;
        card.Hidden = false;
        card.Tapped = false;
        card.SummonRound = 0;
        card.LastMovedTurn = -1;
        card.LastCavalryMoveTurn = -1;
        card.TsukuyomiFrontMoveBonusCount = 0;
        card.TsukuyomiFrontMoveBonusTurn = -1;
        card.GawainMasterDamageBonus = 0;
        card.GawainMasterDamageBonusUntilTurn = -1;
        card.ShockDamageBonus = 0;
        card.ShockDamageBonusUntilTurn = -1;
        card.AttackOnlyTroopsBonus = 0;
        card.AttackOnlyTroopsBonusUntilTurn = -1;
        card.MasterAttackDamageBonus = 0;
        card.MasterAttackDamageBonusUntilTurn = -1;
        card.CannotUntapAtNextReset = false;
        card.CannotUntapUntilRound = 0;
        card.CannotRespondUntilRound = 0;
        card.SetRound = 0;
        card.AttacksThisTurn = 0;
        card.TrialProgress = 0;
        card.TrialCompleted = false;
        card.CannotAttack = L12StructuredCardRules.HasUnconditionalAttackRestriction(card.CardId, "cannotAttack");
        card.CannotSupport = L12StructuredCardRules.HasUnconditionalAttackRestriction(card.CardId, "cannotSupport");
        card.CanAttackBackAndMasterUntilTurn = -1;
        card.CanAttackBackUntilTurn = null;
        card.CanAttackMasterOnSummonUntilTurn = -1;
        card.CanAttackLegionsOnSummonUntilTurn = -1;
        card.TauntUntilTurn = -1;
        card.TauntRequiresFrontRow = false;
        card.TauntExpiresAtPlayerTurnStart = -1;
        card.TauntExpiresAtPlayerTurnEnd = -1;
        card.TauntGrantedTurnSerial = -1;
        ClearImmortal(card);
        card.SuppressDeathUntilTurn = -1;
        card.EffectiveProfession = card.Profession;
        card.IdentityKnown = false;
        card.IsMasterLegion = false;
        card.ActiveKeywords.Clear();
        card.StatusIcons.Clear();
        card.StatusEffects.Clear();
        card.RuleActions.Clear();
        card.TimedModifiers.Clear();
    }

    private static bool IsCardInstanceRuntimeKey(string key, L12CardInstance card)
    {
        // UsedAbilities 的实例维度统一使用冒号分隔 token。只匹配完整 token，既能覆盖
        // SimpleCardState 等数据驱动前缀，也不会把卡名、主宰、全局或相似实例 ID 误删。
        return key.Split(':').Any(token =>
            token.Equals(card.InstanceId, StringComparison.OrdinalIgnoreCase));
    }

    private static void CaptureLastKnownFieldState(L12CardInstance card, int row)
    {
        var profile = L12StructuredCardRules.CombatProfile(card, row);
        card.LastKnownEffectiveProfession = profile.EffectiveProfession;
        card.LastKnownWasRanged = L12StructuredCardRules.IsRangedLegion(card, row);
        card.LastKnownAttachedCardIds = card.AttachedCards.Select(attached => attached.InstanceId).ToList();
    }

    private static bool IsRangedLegionOnField(L12PlayerState player, L12CardInstance card)
    {
        for (var row = 0; row < player.Field.Length; row++)
        for (var slot = 0; slot < player.Field[row].Length; slot++)
            if (player.Field[row][slot]?.InstanceId == card.InstanceId)
                return L12StructuredCardRules.IsRangedLegion(card, row);
        return false;
    }

    private L12CardInstance SnapshotDisplayOnlyCard(L12CardInstance card)
    {
        var snapshot = ProjectTroopsCard(card)!;
        StripDisplayOnlyActions(snapshot);
        return snapshot;
    }

    private static void StripDisplayOnlyActions(L12CardInstance card)
    {
        card.PlayCost = null;
        card.MinimumPlayCost = null;
        card.PlayBlockedReason = null;
        card.SpendableResourceType = null;
        card.Abilities = [];
        card.RuleActions = [];
        foreach (var attached in card.AttachedCards) StripDisplayOnlyActions(attached);
    }

    private L12CardInstance[] SnapshotObserverHand(int playerIndex)
        => State.Players[playerIndex].Hand.Select(card =>
        {
            var snapshot = SnapshotDisplayOnlyCard(card);
            snapshot.Troops = snapshot.CurrentTroops;
            return snapshot;
        }).ToArray();

    private L12CardInstance[] SnapshotPlayableHand(int index, out Dictionary<string, string[]> promotionOptions)
    {
        var hand = SnapshotHand(index);
        promotionOptions = BuildS2PromotionOptions(State.Players[index], hand);
        return hand;
    }

    private L12CardInstance[] SnapshotHand(int playerIndex)
        => State.Players[playerIndex].Hand.Select(card =>
        {
            var snapshot = ProjectTroopsCard(card)!;
            snapshot.Troops = snapshot.CurrentTroops;
            var selfDamageRule = SelfDamageEntryDiscount(card);
            var selfDamageDiscount = selfDamageRule is not null
                && CanPayMasterDamageCost(State.Players[playerIndex], selfDamageRule.DamageAmount);
            var spentRunes = card.CardId == "S02-0622"
                ? Math.Min(L12S2ZoneOps.SpendableRunes(State.Players[playerIndex]), (card.Cost + 1) / 2)
                : 0;
            var rolloReturns = card.CardId == "S02-0302"
                ? Math.Min(8, State.Players[playerIndex].Graveyard
                    .Where(candidate => L12StructuredCardRules.HasFaction(State.Players[playerIndex], candidate, "asgard")
                        && CanEnterHandOrLibrary(candidate))
                    .Sum(candidate => L12StructuredCardRules.StarterGraveFactionCardCopies(
                        State.Players[playerIndex], candidate, "asgard")))
                : 0;
            var counterPlacement = IsCounterTactic(card.CardId);
            snapshot.PlayCost = counterPlacement ? CounterTacticPlacementCost(State.Players[playerIndex]) : GetPlayCost(playerIndex, card);
            var canUseSigurdDiscount = card.CardId == "ST03-01"
                && State.Players[playerIndex].Graveyard.Any(CanEnterHandOrLibrary);
            snapshot.MinimumPlayCost = counterPlacement ? snapshot.PlayCost
                : GetPlayCostWithSigurdDiscount(playerIndex, card, selfDamageDiscount, spentRunes, rolloReturns,
                    canUseSigurdDiscount);
            snapshot.PlayBlockedReason = L12StructuredCardRules.HandPlayBlockReason(State.Players[playerIndex], card)
                ?? L12ActiveDisasterRules.HandLegionBlockReason(
                    State.ActiveDisaster?.CardId, card, State.Players[playerIndex].Library.FirstOrDefault());
            return snapshot;
        }).ToArray();

    private void ResolveStateBasedLegionDeaths(bool suppressDeathTriggers = false)
    {
        try
        {
            ResolveStateBasedLegionDeathsCore(suppressDeathTriggers);
        }
        finally
        {
            ClearPendingLethalTroopsEffectContributions();
        }
    }

    private void ResolveStateBasedLegionDeathsCore(bool suppressDeathTriggers)
    {
        if (State.Phase == L12Phase.GameOver) return;
        suppressDeathTriggers = suppressDeathTriggers || State.Phase == L12Phase.Disaster
            || State.EffectStack.Any(item => item.Trigger == "disaster");
        for (var pass = 0; pass < 12; pass++)
        {
            RefreshSharedLethalChoices();
            if (State.Phase == L12Phase.GameOver) return;
            RecalculateContinuousTroops();
            var defeated = State.Players.SelectMany(player => player.Field.SelectMany(row => row)
                    .Where(card => card is not null && IsFieldLegion(card) && card.Troops <= 0)
                    .Cast<L12CardInstance>()
                    .Where(card => !IsPendingCombatDeath(card.InstanceId))
                    .Where(card => !HasCurrentLethalEventProtection(player, card))
                    .Select(card => (Controller: player.PlayerIndex, Card: card)))
                .ToArray();
            if (defeated.Length == 0)
            {
                ClearStaleLethalEventProtections();
                ClearPendingStateBasedKillSources();
                return;
            }
            var removed = new List<(int Controller, L12CardInstance Card, L12CardInstance SourceSnapshot)>();
            var batch = defeated.Select(entry => entry.Card.InstanceId).ToArray();
            foreach (var entry in defeated)
            {
                FindOnField(State.Players[entry.Controller], entry.Card.InstanceId, out var row, out _);
                CaptureLastKnownFieldState(entry.Card, row);
                var sourceSnapshot = CaptureLastKnownSourceSnapshot(entry.Card);
                if (WithinLethalBatch(batch, () => RemoveFromFieldWithCause(State.Players[entry.Controller],
                        entry.Card, true, StateBasedLethalTroopsReason, queueDeathTrigger: false,
                        defeatCause: L12DefeatCause.CardEffect)))
                    removed.Add((entry.Controller, entry.Card, sourceSnapshot));
            }
            if (!suppressDeathTriggers) QueueSimultaneousDeathTriggers(removed);
            ResolvePendingStateBasedKillSources(removed);
            if (removed.Count == 0)
            {
                ClearStaleLethalEventProtections();
                return;
            }
        }
        throw new InvalidOperationException("兵力状态检查超过安全迭代次数");
    }

    private static bool CanEnterHandOrLibrary(L12CardInstance card)
        => !L12SpecialDeckRules.CannotEnterHandOrLibrary(card);

    private void CheckWinner()
    {
        if (State.Phase == L12Phase.GameOver) return;
        foreach (var player in State.Players)
            if (DamageCapacity(player) == 0)
            {
                SetWinner(OpposingLeader(player.PlayerIndex), "主宰血量归零");
                return;
            }
    }

    private void SetWinner(int winner, string reason)
    {
        if (State.Phase == L12Phase.GameOver) return;
        State.Winner = winner;
        State.WinnerReason = reason;
        CloseTerminalFlow();
        AddEvent("game-over", winner, $"{State.Players[winner].Name} 获胜：{reason}");
    }

    private void CloseTerminalFlow()
    {
        State.Phase = L12Phase.GameOver;
        if (State.Variant is { } variant) variant.PendingChoice = null;
        State.PendingDefense = null;
        State.SuspendedCombatContexts.Clear();
        State.PendingPrompts.Clear();
        State.EffectStack.Clear();
        State.DeferredEffectStack.Clear();
        State.PendingActivations.Clear();
        State.PendingTriggerBatches.Clear();
        State.PendingTriggerStackCandidates.Clear();
        State.IsResolvingStack = false;
        State.ResponseWindow = null;
        State.ResumeTurnStartAfterStack = false;
        State.CheckDisasterAfterStack = false;
        State.PendingDisasterTriggerSource = null;
    }

    private void ClearStaleLethalEventProtections()
    {
        foreach (var player in State.Players)
        {
            var current = player.Field.SelectMany(row => row)
                .Where(card => card is not null && IsFieldLegion(card) && card.Troops <= 0)
                .Cast<L12CardInstance>()
                .Select(CurrentLethalEventProtectionKey)
                .ToHashSet(StringComparer.Ordinal);
            player.UsedAbilities.RemoveWhere(key => key.StartsWith(LethalEventProtectionPrefix,
                    StringComparison.Ordinal)
                && !current.Contains(key));
        }
    }

    internal void ConcludeByAuthority(int? winner, string reason)
    {
        if (State.Phase == L12Phase.GameOver) return;
        reason = string.IsNullOrWhiteSpace(reason) ? "服务端权威裁决" : reason.Trim();
        if (winner is 0 or 1) SetWinner(winner.Value, reason);
        else
        {
            State.Winner = null;
            State.WinnerReason = reason;
            State.Phase = L12Phase.GameOver;
            State.PendingDefense = null;
            State.SuspendedCombatContexts.Clear();
            State.PendingPrompts.Clear();
            State.EffectStack.Clear();
            State.DeferredEffectStack.Clear();
            State.IsResolvingStack = false;
            State.ResponseWindow = null;
            AddEvent("game-invalid", null, reason);
        }
        State.Revision++;
    }

    private int? ResolveDamageSourcePlayer(int? declaredSourcePlayer, bool neutralSource)
    {
        if (neutralSource) return null;
        if (declaredSourcePlayer is 0 or 1) return declaredSourcePlayer;
        var sourceItem = State.EffectStack.LastOrDefault();
        return sourceItem is null || sourceItem.Trigger == "disaster" ? null : sourceItem.Controller;
    }

    private int ApplyOutgoingMasterDamageOverride(int targetPlayerIndex, int amount, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem = null)
        => ApplyOutgoingMasterDamageOverrideCore(targetPlayerIndex, amount, sourcePlayer, neutralSource,
            declaredSourceItem, declaredSourceCard: null);

    private int ApplyOutgoingMasterDamageOverrideCore(int targetPlayerIndex, int amount, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem, L12CardInstance? declaredSourceCard)
    {
        var source = MasterDamageReplacementSource(targetPlayerIndex, sourcePlayer, neutralSource, declaredSourceItem, declaredSourceCard);
        if (source is null) return amount;
        source.NextMasterDamageToOpponentBecomesTwoUntilTurn = -1;
        var target = State.Players[targetPlayerIndex];
        AddSemanticPlayerLogEvent("effect", source.PlayerIndex,
            "平阳昭公主使主宰或其转化的军团对对方主宰造成的这次伤害变为2",
            new("触发 主宰效果", $"〈{target.MasterName}〉受到的本次伤害变为2",
                SourceName: "平阳昭公主", TargetName: target.MasterName));
        return 2;
    }

    private L12PlayerState? MasterDamageReplacementSource(int targetPlayerIndex, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem, L12CardInstance? declaredSourceCard)
    {
        var resolvedSourcePlayer = ResolveDamageSourcePlayer(sourcePlayer, neutralSource);
        if (resolvedSourcePlayer is not (0 or 1) || resolvedSourcePlayer == targetPlayerIndex) return null;
        var sourceItem = declaredSourceItem ?? State.EffectStack.LastOrDefault();
        var source = State.Players[resolvedSourcePlayer.Value];
        var isMasterLegionSource = declaredSourceCard is { IsMasterLegion: true }
            && declaredSourceCard.CardId == source.MasterId
            && declaredSourceCard.OwnerIndex == resolvedSourcePlayer;
        var isMasterSource = sourceItem?.Controller == resolvedSourcePlayer && sourceItem.SourceCardId == source.MasterId;
        if (!isMasterSource && !isMasterLegionSource
            || source.NextMasterDamageToOpponentBecomesTwoUntilTurn != State.TurnSerial)
            return null;
        return source;
    }

    private int ResolveMasterDamageAmount(int playerIndex, int amount, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem = null,
        int declaredDisasterMasterDamageBonus = 0)
        => ResolveMasterDamageAmountCore(playerIndex, amount, sourcePlayer, neutralSource,
            declaredSourceItem, declaredSourceCard: null,
            declaredDisasterMasterDamageBonus: declaredDisasterMasterDamageBonus);

    private int ResolveMasterDamageAmountCore(int playerIndex, int amount, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem, L12CardInstance? declaredSourceCard,
        int declaredDisasterMasterDamageBonus)
    {
        amount = ApplyOutgoingMasterDamageOverrideCore(playerIndex, amount, sourcePlayer, neutralSource,
            declaredSourceItem, declaredSourceCard);
        // 中立天灾伤害不受玩家卡牌的伤害替换影响。
        if (!neutralSource)
            amount = AdjustAnderstorpRingDamage(State.Players[playerIndex], amount,
                Math.Clamp(declaredDisasterMasterDamageBonus, 0, 1));
        return Math.Max(0, amount);
    }

    private void DamageMaster(int playerIndex, int amount, string source, int? sourcePlayer = null,
        bool neutralSource = false, bool combatDamage = false)
        => DamageMasterWithDeclaredDisasterBonus(playerIndex, amount, source, sourcePlayer,
            neutralSource, combatDamage, 0);

    private void DamageMasterWithDeclaredDisasterBonus(int playerIndex, int amount, string source,
        int? sourcePlayer, bool neutralSource, bool combatDamage, int declaredDisasterMasterDamageBonus)
        => DamageMasterWithDeclaredDisasterBonusCore(playerIndex, amount, source, sourcePlayer, neutralSource,
            combatDamage, declaredDisasterMasterDamageBonus, declaredSourceCard: null);

    private void DamageMasterWithDeclaredDisasterBonusFromCard(int playerIndex, int amount, string source,
        int? sourcePlayer, bool neutralSource, bool combatDamage, int declaredDisasterMasterDamageBonus,
        L12CardInstance? declaredSourceCard)
        => DamageMasterWithDeclaredDisasterBonusCore(playerIndex, amount, source, sourcePlayer, neutralSource,
            combatDamage, declaredDisasterMasterDamageBonus, declaredSourceCard);

    private void DamageMasterWithDeclaredDisasterBonusCore(int playerIndex, int amount, string source,
        int? sourcePlayer, bool neutralSource, bool combatDamage, int declaredDisasterMasterDamageBonus,
        L12CardInstance? declaredSourceCard)
    {
        var player = State.Players[playerIndex];
        var declaredDisasterBonus = Math.Clamp(declaredDisasterMasterDamageBonus, 0, 1);
        // 进攻伤害把天灾加成冻结在声明中；玛格丽特/密米尔只统计其中的非天灾部分。
        // 不能在替换（例如血戒或平阳）之后倒推，否则会把天灾部分误算成普通伤害。
        var declaredNonDisasterDamage = neutralSource
            ? 0
            : Math.Max(0, amount - declaredDisasterBonus);
        amount = ResolveMasterDamageAmountCore(playerIndex, amount, sourcePlayer, neutralSource,
            declaredSourceItem: null, declaredSourceCard: declaredSourceCard,
            declaredDisasterMasterDamageBonus: declaredDisasterBonus);
        var actual = Math.Min(Math.Max(0, amount), DamageCapacity(player));
        var hpBefore = player.Hp;
        ApplyMasterDamage(playerIndex, actual, source);
        RecordMasterHit(playerIndex, ResolveDamageSourcePlayer(sourcePlayer, neutralSource), actual);
        player.MasterDamageTakenThisTurn += Math.Max(0, amount);
        // If no disaster bonus was declared, the complete resolved amount is
        // ordinary damage.  A replacement (for example Anderstorp changing
        // 1 to 2) must not make the ordinary-damage ledger under-count.
        var nonDisasterDamage = declaredDisasterBonus > 0
            ? Math.Min(actual, declaredNonDisasterDamage)
            : actual;
        if (nonDisasterDamage > 0)
            player.MasterDamageTakenOutsideDisasterThisTurn += nonDisasterDamage;
        TrackMasterDamageFact(playerIndex, amount, sourcePlayer, neutralSource, combatDamage);
        var damageText = hpBefore - player.Hp < actual
            ? $"{player.Name} 的主宰因{source}承受 {actual} 点伤害，其中 {actual - hpBefore + player.Hp} 点由城甲承担"
            : $"{player.Name} 的主宰因{source}失去 {amount} 点血量";
        if (combatDamage)
            AddEvent("damage", playerIndex, damageText);
        else
            AddPlayerCombatEvent("damage", playerIndex, damageText,
                new L12PlayerCombatPresentation(
                    EventKind: "master-damage", OutcomeCode: "effect",
                    PublicReasonCode: "effect-damage", MasterDamage: amount));
        if (DamageCapacity(player) == 0)
            SetWinner(OpposingLeader(playerIndex), $"{player.Name}的主宰因{source}血量降至0");
        if (State.Phase != L12Phase.GameOver)
        {
            QueueS1MasterDamageReaction(playerIndex, ResolveDamageSourcePlayer(sourcePlayer, neutralSource),
                nonDisasterDamage > 0);
        }
    }

    /// 裁定（2026-09-23）：天灾不会触发任何效果。天灾结算或天灾持续规则生效期间，
    /// 伤害与卡牌移动不得排队任何卡牌触发、替代弹框或响应窗。
    private bool IsDisasterAuthorityActive()
        => State.Phase == L12Phase.Disaster || State.EffectStack.Any(item => item.Trigger == "disaster");

    private void DamageMasterNonLethal(int playerIndex, int amount, string source, int? sourcePlayer = null,
        bool neutralSource = false)
        => DamageMasterNonLethalCore(playerIndex, amount, source, sourcePlayer, neutralSource, null,
            allowDamageTriggeredRelicEffects: true);

    private void DamageMasterNonLethalWithoutDamageTriggeredRelics(int playerIndex, int amount, string source,
        int? sourcePlayer = null, bool neutralSource = false)
        => DamageMasterNonLethalCore(playerIndex, amount, source, sourcePlayer, neutralSource, null,
            allowDamageTriggeredRelicEffects: false);

    private void DamageMasterNonLethalFromEffect(L12StackItem sourceItem, int playerIndex, int amount, string source)
        => DamageMasterNonLethalCore(playerIndex, amount, source, sourceItem.Controller,
            neutralSource: false, sourceItem, allowDamageTriggeredRelicEffects: true);

    private void DamageMasterNonLethalFromDisaster(int playerIndex, int amount, string source)
        => DamageMasterNonLethalCore(playerIndex, amount, source, null, neutralSource: true, null,
            allowDamageTriggeredRelicEffects: false, fromDisaster: true);

    private void DamageMasterNonLethalCore(int playerIndex, int amount, string source, int? sourcePlayer,
        bool neutralSource, L12StackItem? declaredSourceItem, bool allowDamageTriggeredRelicEffects,
        bool fromDisaster = false)
    {
        var player = State.Players[playerIndex];
        amount = ResolveMasterDamageAmount(playerIndex, amount, sourcePlayer, neutralSource,
            declaredSourceItem);
        // 非致命伤害只决定“整次数值能否结算”，不能把原本的伤害值缩小后再造成。
        // 例如平阳昭公主把杨戬的1点非致命伤害替换为2时，2血主宰不能因此改受1点。
        var actual = amount < DamageCapacity(player) ? amount : 0;
        if (actual == 0) return;
        ApplyMasterDamage(playerIndex, actual, source);
        RecordMasterHit(playerIndex, ResolveDamageSourcePlayer(sourcePlayer, neutralSource), actual);
        player.MasterDamageTakenThisTurn += actual;
        if (!fromDisaster)
            player.MasterDamageTakenOutsideDisasterThisTurn += actual;
        TrackMasterDamageFact(playerIndex, actual, sourcePlayer, neutralSource, combatDamage: false,
            declaredSourceItem);
        var damageText = $"{player.Name} 的主宰因{source}失去 {actual} 点非致命伤害";
        AddPlayerCombatEvent("damage", playerIndex, damageText,
            new L12PlayerCombatPresentation(
                EventKind: "master-damage", OutcomeCode: "effect",
                PublicReasonCode: "effect-damage", MasterDamage: actual));
        if (!fromDisaster && !IsDisasterAuthorityActive())
            QueueS1MasterDamageReactionCore(playerIndex, ResolveDamageSourcePlayer(sourcePlayer, neutralSource),
                allowDamageTriggeredRelicEffects: allowDamageTriggeredRelicEffects,
                hasNonDisasterDamage: true);
    }

    private void HealMaster(int playerIndex, int amount, string source, bool legionEffect = false)
    {
        var player = State.Players[playerIndex];
        if (player.MasterCannotHeal)
        {
            AddEvent("heal-prevented", playerIndex, $"{player.Name} 的主宰因〈雷神索尔〉无法因{source}增加血量");
            return;
        }
        if (legionEffect && player.LegionEffectHealForbiddenUntilTurn == State.TurnSerial)
        {
            AddEvent("heal-prevented", playerIndex, $"{player.Name} 的主宰本回合无法因军团效果〈{source}〉增加血量");
            return;
        }
        var actual = Math.Min(amount, player.MaxHp - player.Hp);
        if (actual <= 0) return;
        player.Hp += actual;
        AddEvent("heal", playerIndex, $"{player.Name} 的主宰因{source}增加 {actual} 点血量");
    }

    private long AddEvent(string type, int? playerIndex, string text, params L12CardInstance[] cards)
    {
        // Sandbox GM text can name hidden hand/library cards. Referee corrections use
        // their single neutral notice instead; actual rule events still record normally.
        if (_suppressRefereeGmDetails && type == "gm") return 0;
        AddEventCore(type, playerIndex, text, null, cards);
        return State.EventSequence;
    }

    private void AttachPublicHandDiscardOriginToLastEvent(int playerIndex, L12CardInstance card)
        => AttachPublicDiscardOriginToLastEvent(playerIndex, card, "hand");

    private void AttachPublicDiscardOriginToLastEvent(int playerIndex, L12CardInstance card,
        string originZone)
    {
        if (!State.MovementOriginProtocolEnabled
            || playerIndex < 0 || playerIndex >= State.Players.Length
            || originZone is not ("hand" or "library")
            || card.OwnerIndex != playerIndex
            || card.Hidden
            || string.IsNullOrWhiteSpace(card.InstanceId)
            || string.IsNullOrWhiteSpace(card.Name)
            || (originZone == "hand" ? State.Players[playerIndex].Hand : State.Players[playerIndex].Library)
                .Any(candidate => candidate.InstanceId == card.InstanceId)
            || State.Players[playerIndex].Graveyard.Count(candidate =>
                candidate.InstanceId == card.InstanceId) != 1
            || State.LastAction is not { Type: "discard", PlayerIndex: var eventPlayer } actionEvent
            || eventPlayer != playerIndex
            || actionEvent.Cards.Length != 1
            || actionEvent.Cards[0].InstanceId != card.InstanceId
            || actionEvent.Cards[0].Hidden
            || string.IsNullOrWhiteSpace(actionEvent.Cards[0].Name))
            return;
        var updated = actionEvent with { OriginZone = originZone };
        State.LastAction = updated;
        if (State.Events.Count > 0 && State.Events[^1].Sequence == updated.Sequence)
            State.Events[^1] = updated;
        if (_unpersistedEvents.Count > 0 && _unpersistedEvents[^1].Sequence == updated.Sequence)
            _unpersistedEvents[^1] = updated;
    }

    // 把"这次离场是不是阵亡、死因是什么"作为结构化事实挂在刚发出的 leave 事件上，
    // 让客户端不必再从文本里猜阵亡（EFF-06）。沿用既有 attach 模式：只改最后一条同序号事件。
    private void AttachPlayerDepartureToLastEvent(string expectedType, L12CardInstance card,
        L12FieldLeaveKind kind, L12DefeatCause cause, string zone)
    {
        if (!State.PresentationFactProtocolEnabled
            || State.LastAction is null
            || State.LastAction.Type != expectedType
            || State.LastAction.Cards.Count(candidate => candidate.InstanceId == card.InstanceId
                && !candidate.Hidden && !string.IsNullOrWhiteSpace(candidate.Name)) != 1)
            return;
        var code = kind switch
        {
            L12FieldLeaveKind.Defeat => "defeat",
            L12FieldLeaveKind.Discard => "discard",
            _ => "putintograveyard",
        };
        var causeCode = cause switch
        {
            L12DefeatCause.Combat => "combat",
            _ => "card-effect",
        };
        var updated = State.LastAction with
        {
            PlayerDeparture = new L12PlayerDeparture(code, zone, causeCode),
        };
        State.LastAction = updated;
        if (State.Events.Count > 0 && State.Events[^1].Sequence == updated.Sequence)
            State.Events[^1] = updated;
        if (_unpersistedEvents.Count > 0 && _unpersistedEvents[^1].Sequence == updated.Sequence)
            _unpersistedEvents[^1] = updated;
    }

    private void AttachPlayerCardStateTransitionToLastEvent(string expectedType,
        L12CardInstance card, bool fromTapped, bool toTapped)
    {
        if (!State.PresentationFactProtocolEnabled
            || fromTapped == toTapped
            || State.LastAction is null
            || State.LastAction.Type != expectedType
            || State.LastAction.Cards.Count(candidate => candidate.InstanceId == card.InstanceId
                && !candidate.Hidden && !string.IsNullOrWhiteSpace(candidate.Name)) != 1)
            return;
        var updated = State.LastAction with
        {
            PlayerCardStateTransition = new(card.InstanceId, fromTapped, toTapped),
        };
        State.LastAction = updated;
        if (State.Events.Count > 0 && State.Events[^1].Sequence == updated.Sequence)
            State.Events[^1] = updated;
        if (_unpersistedEvents.Count > 0 && _unpersistedEvents[^1].Sequence == updated.Sequence)
            _unpersistedEvents[^1] = updated;
    }

    private long AddPlayerCardStateTransitionEvent(int playerIndex, L12CardInstance card,
        bool fromTapped, bool toTapped, string text)
    {
        if (!State.PresentationFactProtocolEnabled
            || fromTapped == toTapped
            || card.Tapped != toTapped
            || card.Hidden
            || string.IsNullOrWhiteSpace(card.InstanceId)
            || string.IsNullOrWhiteSpace(card.Name))
            return 0;
        AddEvent("state", playerIndex, text, card);
        AttachPlayerCardStateTransitionToLastEvent("state", card, fromTapped, toTapped);
        return State.EventSequence;
    }

    private void RegisterPresentationFact(L12StackItem item, long sequence)
    {
        if (!State.PresentationFactProtocolEnabled || sequence <= 0) return;
        item.PresentationFactSequences ??= [];
        if (!item.PresentationFactSequences.Contains(sequence))
            item.PresentationFactSequences.Add(sequence);
    }

    private void AttachPresentationFactsToLastEvent(L12StackItem item)
    {
        if (!State.PresentationFactProtocolEnabled
            || item.PresentationFactSequences is not { Count: > 0 }
            || State.LastAction is null) return;
        AttachPresentationFactSequencesToLastEvent(item.PresentationFactSequences);
    }

    private void AttachPresentationFactSequencesToLastEvent(IEnumerable<long> sequences)
    {
        if (!State.PresentationFactProtocolEnabled || State.LastAction is null) return;
        var facts = sequences.Where(sequence => sequence > 0).Distinct().Order().ToArray();
        if (facts.Length == 0) return;
        var updated = State.LastAction with { PlayerPresentationFactSequences = facts };
        State.LastAction = updated;
        if (State.Events.Count > 0 && State.Events[^1].Sequence == updated.Sequence)
            State.Events[^1] = updated;
        if (_unpersistedEvents.Count > 0 && _unpersistedEvents[^1].Sequence == updated.Sequence)
            _unpersistedEvents[^1] = updated;
    }

    private void AddPlayerLogEvent(string type, int? playerIndex, string text,
        string? playerLogGroupId, string? playerLogTiming = null, string? playerLogDecisionLabel = null,
        params L12CardInstance[] cards)
        => AddEventCoreWithPlayerLog(type, playerIndex, text, null, null,
            playerLogGroupId, playerLogTiming, playerLogDecisionLabel, cards);

    private void AddStructuredPlayerLogEvent(string type, int? playerIndex, string text,
        string? playerLogGroupId, string? playerLogTiming,
        L12PlayerLogSemantic playerLogSemantic, params L12CardInstance[] cards)
        => AddEventCoreWithPlayerLogSemantic(type, playerIndex, text, null, null,
            playerLogGroupId, playerLogTiming, null, playerLogSemantic, cards);

    private void AddSemanticPlayerLogEvent(string type, int? playerIndex, string text,
        L12PlayerLogSemantic playerLogSemantic, params L12CardInstance[] cards)
        => AddEventCoreWithPlayerLogSemantic(type, playerIndex, text, null, null,
            null, null, null, playerLogSemantic, cards);

    private void AddPlayerCombatEvent(string type, int? playerIndex, string text,
        L12PlayerCombatPresentation combat, params L12CardInstance[] cards)
        => AddEventCoreWithCombat(type, playerIndex, text, null, null,
            null, null, null, ResponseCombatSemantic(type, combat), combat, null, cards);

    /// <summary>
    /// 抵挡失效／进攻中止／支援跳过／进攻结束这几类战斗事实原先只落在客户端的隐藏事件集合里，
    /// 玩家看到的是「结果未记录」或者干脆什么都没有。这里给它们一条玩家侧语义，由同一套语义投影
    /// 渲染；其余战斗事件（attack/damage/combat/defense 等）不在此列，既有呈现一字不动。
    /// </summary>
    private static L12PlayerLogSemantic? ResponseCombatSemantic(string type, L12PlayerCombatPresentation combat)
        => type switch
        {
            "defense-invalid" => new L12PlayerLogSemantic("抵挡",
                combat.PublicReasonCode switch
                {
                    "context-unavailable" => "本次进攻已结束，未支付额外费用",
                    "choice-unavailable" => "抵挡或支援已无法继续，未支付额外费用",
                    _ => "抵挡未能成立",
                }, combat.AttackerInstanceId, null, combat.TargetInstanceId, null),
            "attack-aborted" => new L12PlayerLogSemantic("进攻", "本次进攻已中止",
                combat.AttackerInstanceId, null, combat.TargetInstanceId, null),
            "support-skipped" => new L12PlayerLogSemantic("支援", "本次支援已跳过",
                combat.AttackerInstanceId, null, combat.TargetInstanceId, null),
            "attack-ended" => new L12PlayerLogSemantic("进攻", "本次进攻已结束",
                combat.AttackerInstanceId, null, combat.TargetInstanceId, null),
            _ => null,
        };

    private void AddPlayerBattlefieldMovementEvent(string type, int? playerIndex, string text,
        L12PlayerBattlefieldMovement movement, params L12CardInstance[] cards)
        => AddEventCoreWithCombat(type, playerIndex, text, null, null,
            null, null, null, null, null, movement, cards);

    private void AddPlayerPublicPlacementEvent(int? playerIndex, string text,
        L12CardInstance card, int ownerPlayerIndex, int controllerPlayerIndex,
        int row, int slot, string? durationCode = null)
        => AddEventCoreWithPlacement("put", playerIndex, text, null, null,
            null, null, null, null, null, null,
            new L12PlayerPublicPlacement(card.InstanceId, ownerPlayerIndex,
                controllerPlayerIndex, row, slot, card.Tapped, durationCode), card);

    // Callers have already revalidated the target and explicitly supply its controller.
    // Keep the existing modifier write unchanged; never recover provenance from board/text.
    private void ApplyPlayerThisTurnTroopsModifier(L12CardInstance target, int troops,
        int targetController, string source)
    {
        AddTimedModifier(target, troops, 0, State.TurnSerial, source);
        if (target.Hidden || string.IsNullOrWhiteSpace(target.InstanceId)
            || string.IsNullOrWhiteSpace(target.Name)) return;
        AddEventCoreWithTroopsModifier("troops-modifier", targetController,
            $"〈{target.Name}〉本回合兵力修正{troops:+0;-0;0}", null, null,
            null, null, null, null, null, null, null,
            new L12PlayerTroopsModifier(target.InstanceId, targetController, troops, "this-turn"),
            null, null, target);
    }

    private void AddPlayerSelectedTargetsEvent(L12StackItem item, L12CardInstance source,
        L12PlayerSelectedTargetFact[] facts)
        => AddEventCoreWithTroopsModifier("target-selected", item.Controller,
            "已选公开目标", null, null,
            item.Data.GetValueOrDefault("playerLogGroupId"),
            item.Data.GetValueOrDefault("playerLogTiming"),
            null, null, null, null, null, null, null,
            new L12PlayerSelectedTargets(source.InstanceId, facts), source);

    private static L12PlayerBattlefieldMovementFact BattlefieldMovementFact(
        L12CardInstance card, int battlefieldPlayerIndex, int fromRow, int fromSlot,
        int toRow, int toSlot)
        => new(card.InstanceId, battlefieldPlayerIndex, fromRow, fromSlot, toRow, toSlot);

    private void AddEventCore(string type, int? playerIndex, string text, string? effectText,
        params L12CardInstance[] cards)
        => AddEventCoreWithEffectMetadata(type, playerIndex, text, effectText, null, cards);

    private void AddEventCoreWithEffectMetadata(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, params L12CardInstance[] cards)
        => AddEventCoreWithPlayerLog(type, playerIndex, text, effectText, effectMetadata,
            null, null, null, cards);

    private void AddEventCoreWithPlayerLog(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, string? playerLogGroupId, string? playerLogTiming,
        string? playerLogDecisionLabel, params L12CardInstance[] cards)
        => AddEventCoreWithPlayerLogSemantic(type, playerIndex, text, effectText, effectMetadata,
            playerLogGroupId, playerLogTiming, playerLogDecisionLabel, null, cards);

    private void AddEventCoreWithPlayerLogSemantic(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, string? playerLogGroupId, string? playerLogTiming,
        string? playerLogDecisionLabel, L12PlayerLogSemantic? playerLogSemantic,
        params L12CardInstance[] cards)
        => AddEventCoreWithCombat(type, playerIndex, text, effectText, effectMetadata,
            playerLogGroupId, playerLogTiming, playerLogDecisionLabel, playerLogSemantic, null, null, cards);

    private void AddEventCoreWithCombat(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, string? playerLogGroupId, string? playerLogTiming,
        string? playerLogDecisionLabel, L12PlayerLogSemantic? playerLogSemantic,
        L12PlayerCombatPresentation? playerCombat,
        L12PlayerBattlefieldMovement? playerBattlefieldMovement, params L12CardInstance[] cards)
        => AddEventCoreWithPlacement(type, playerIndex, text, effectText, effectMetadata,
            playerLogGroupId, playerLogTiming, playerLogDecisionLabel, playerLogSemantic,
            playerCombat, playerBattlefieldMovement, null, cards);

    private void AddEventCoreWithPlacement(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, string? playerLogGroupId, string? playerLogTiming,
        string? playerLogDecisionLabel, L12PlayerLogSemantic? playerLogSemantic,
        L12PlayerCombatPresentation? playerCombat,
        L12PlayerBattlefieldMovement? playerBattlefieldMovement,
        L12PlayerPublicPlacement? playerPublicPlacement, params L12CardInstance[] cards)
        => AddEventCoreWithTroopsModifier(type, playerIndex, text, effectText, effectMetadata,
            playerLogGroupId, playerLogTiming, playerLogDecisionLabel, playerLogSemantic,
            playerCombat, playerBattlefieldMovement, playerPublicPlacement, null, null, null, cards);

    private void AddEventCoreWithTroopsModifier(string type, int? playerIndex, string text, string? effectText,
        L12EffectEventMetadata? effectMetadata, string? playerLogGroupId, string? playerLogTiming,
        string? playerLogDecisionLabel, L12PlayerLogSemantic? playerLogSemantic,
        L12PlayerCombatPresentation? playerCombat,
        L12PlayerBattlefieldMovement? playerBattlefieldMovement,
        L12PlayerPublicPlacement? playerPublicPlacement,
        L12PlayerTroopsModifier? playerTroopsModifier,
        L12PlayerDisasterValue? playerDisasterValue,
        L12PlayerSelectedTargets? playerSelectedTargets, params L12CardInstance[] cards)
    {
        State.EventSequence++;
        var causeSequence = IntentEventTypes.Contains(type) ? State.EventSequence : LastIntentSequence();
        State.LastAction = new L12ActionEvent(State.EventSequence, type, playerIndex, text,
            cards.Select(card =>
            {
                var snapshot = card.Clone();
                snapshot.Troops = snapshot.CurrentTroops;
                return snapshot;
            }).ToArray())
        {
            EffectText = effectText,
            EffectSceneId = effectMetadata?.SceneId,
            EffectAbilityId = effectMetadata?.AbilityId,
            EffectSegmentId = effectMetadata?.SegmentId,
            EffectSegmentIndex = effectMetadata?.SegmentIndex,
            EffectSegmentCount = effectMetadata?.SegmentCount,
            EffectBranchId = effectMetadata?.BranchId,
            EffectBranchLabel = effectMetadata?.BranchLabel,
            CauseSequence = causeSequence,
            EffectResultStatus = effectMetadata?.ResultStatus ?? type switch
            {
                "effect-rejected" or "ability-rejected" => "unavailable",
                "effect-cancelled" => "failed",
                "effect-negated" => "negated",
                "effect-noop" => "skipped",
                "effect-declined" => "declined",
                "effect-failed" => "failed",
                _ => null,
            },
            PlayerLogGroupId = playerLogGroupId,
            PlayerLogTiming = playerLogTiming,
            PlayerLogDecisionLabel = playerLogDecisionLabel,
            PlayerLogSemantic = playerLogSemantic,
            PlayerCombat = playerCombat,
            PlayerBattlefieldMovement = playerBattlefieldMovement,
            PlayerPublicPlacement = playerPublicPlacement,
            PlayerTroopsModifier = playerTroopsModifier,
            PlayerDisasterValue = playerDisasterValue,
            PlayerSelectedTargets = playerSelectedTargets,
        };
        State.Events.Add(State.LastAction);
        if (type == "play" && playerIndex is int controller) RecordReportValue(controller, played: 1);
        if (State.StateFormatVersion >= L12PersistenceContract.MinimumCheckpointRecoveryVersion)
        {
            _unpersistedEvents.Add(State.LastAction);
            if (State.Events.Count > MaximumSnapshotEvents) State.Events.RemoveAt(0);
        }
        TrackStructuredEventFacts(type, playerIndex, cards);
        State.Log.Add(text);
        if (State.Log.Count > 80) State.Log.RemoveAt(0);
    }

    private void Shuffle<T>(IList<T> list)
        => L12LibraryOps.Shuffle(list, _random);

    private void ShuffleLibrary(L12PlayerState player, string reason)
    {
        Shuffle(player.Library);
        AddEvent("shuffle", player.PlayerIndex, $"{player.Name}洗切牌库：{reason}");
    }
}
