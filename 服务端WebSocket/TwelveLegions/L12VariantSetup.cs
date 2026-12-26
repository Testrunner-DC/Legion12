using System;
using System.Collections.Generic;

namespace TwelveLegions.Server;

public sealed class L12VariantSetup
{
    public string VariantId { get; set; } = string.Empty;
    public int[] SeatSides { get; set; } = Array.Empty<int>();
    public L12CardInstance?[] CityCards { get; set; } = Array.Empty<L12CardInstance?>();
    public List<L12CardInstance>[] CityArmors { get; set; } = Array.Empty<List<L12CardInstance>>();
    public string[] Candidates { get; set; } = [];
    public string[] FirstPicks { get; set; } = [];
    public string[] SecondPicks { get; set; } = [];
    public bool? RandomExtra { get; set; }
    public L12VariantDecision? PendingChoice { get; set; }
    public int EndMask { get; set; }
    public int EndCursor { get; set; }
    public int SetupCursor { get; set; }
    public int RingCursor { get; set; }
    public bool ArmorRevealed { get; set; }
    // This single neutral resource is never an entry in a person's morale collection.
    public bool SharedTapped { get; set; }
    public int LastSharedResetTeamTurn { get; set; } = -1;

    internal bool CanSpendShared(int player) => IsSharedTeamPlayer(player) && !SharedTapped;

    internal bool TrySpendShared(int player)
    {
        if (!CanSpendShared(player)) return false;
        SharedTapped = true;
        return true;
    }

    internal void ResetShared(int player, int teamTurn)
    {
        if (!IsSharedTeamPlayer(player) || teamTurn <= LastSharedResetTeamTurn) return;
        SharedTapped = false;
        LastSharedResetTeamTurn = teamTurn;
    }

    private bool IsSharedTeamPlayer(int player)
    {
        if (VariantId != L12VariantPolicy.DeityVariant) return false;
        if (player < 0 || SeatSides is null || player >= SeatSides.Length) return false;
        return SeatSides[player] == 1;
    }
}

public sealed partial class L12GameEngine
{
    internal bool MayClaimAction(int player)
    {
        if (State.Variant is null || (uint)player >= (uint)State.Players.Length
            || State.Phase == L12Phase.GameOver) return false;
        if (State.Variant.PendingChoice is not null) return false;
        if (State.PendingPrompts.Count != 0)
            return State.PendingPrompts.Any(p => p.PlayerIndex == player && p.Continuation == "stack-response");
        return State.Phase == L12Phase.Main && SameSide(player, State.ActivePlayer);
    }

    private bool SameSide(int a, int b) => a == b || (State.Variant is { } variant
        && (uint)a < (uint)variant.SeatSides.Length && (uint)b < (uint)variant.SeatSides.Length
        && variant.SeatSides[a] == variant.SeatSides[b]);

    private L12CardInstance? City(int seat, string? instanceId)
        => State.Variant?.CityCards[seat] is { } card && card.InstanceId == instanceId ? card : null;

    private bool HasCity(int seat, string cardId)
        => State.Variant?.CityCards[seat]?.CardId == cardId;

    private static bool IsBodySource(L12PlayerState player, L12CardInstance source)
        => source.CardType == "master" || source.CardType == "divinity" && source.CardId == player.MasterId
            || source.InstanceId == $"master-{player.PlayerIndex}";

    private static void RestMasterOrCity(L12PlayerState player, L12CardInstance source)
    {
        source.Tapped = true;
        if (IsBodySource(player, source)) player.MasterTapped = true;
    }

    private IEnumerable<L12CardDefinition> AvalonChoices(L12PlayerState player)
        => _catalog.Cards.Values.Where(c => c.CardType == "trial" && c.Faction == player.Faction
            && !player.SpecialZones.Trials.Any(t => t.CardId == c.Id)).OrderBy(c => c.Id, StringComparer.Ordinal);

    private bool OfferAvalonTrials()
    {
        if (State.Variant is null) return false;
        var requested = false;
        foreach (var player in State.Players)
        {
            int seat = player.PlayerIndex;
            if (!HasCity(seat, "S02-06D1") || player.SpecialZones.Trials.Any(c => c.InstanceId == $"avalon-trial-{seat}"))
                continue;
            var options = AvalonChoices(player).ToArray();
            if (options.Length == 0) throw new InvalidOperationException("阿瓦隆没有可供选择的额外试炼");
            var data = new Dictionary<string, string> { ["layout"] = "single-row", ["choiceMode"] = "instant" };
            foreach (var card in options)
            {
                data[card.Id] = card.NameZh;
                AddPromptCardData(data, CreateCard(card.Id, card.Id));
            }
            CreatePrompt(seat, "card", "彼界 阿瓦隆：额外选择一张已完成的试炼，不改变原有试炼顺序",
                options.Select(c => c.Id), 1, 1, "variant-avalon-trial", isPrivate: true, data: data);
            requested = true;
        }
        return requested;
    }

    private void AddCompletedAvalonTrial(int seat, string cardId)
    {
        var player = State.Players[seat];
        if (!HasCity(seat, "S02-06D1") || !AvalonChoices(player).Any(c => c.Id == cardId)
            || player.SpecialZones.Trials.Any(c => c.InstanceId == $"avalon-trial-{seat}"))
            throw new InvalidOperationException("额外试炼选择已失效");
        var trial = CreateCard(cardId, $"avalon-trial-{seat}");
        trial.TrialCompleted = true;
        trial.TrialProgress = 8;
        trial.OwnerIndex = seat;
        player.SpecialZones.TrialCapacity++;
        player.SpecialZones.Trials.Add(trial);
        AddEvent("trial-completed", seat, $"{player.Name} 因阿瓦隆额外携带已完成的试炼〈{trial.Name}〉", trial);
    }

    private int BoardColumns => State.Players[0].Field[0].Length;
    private IEnumerable<int> BoardLeaders()
        => State.Players.Select(p => p.PlayerIndex).Where(i => State.Variant is not { } v
            || Array.IndexOf(v.SeatSides, v.SeatSides[i]) == i);

    private bool ControlsFieldCard(int seat, L12CardInstance? card)
        => State.Variant is null || card?.OwnerIndex is not { } owner || seat == owner || !SameSide(seat, owner);

    private int ChooseTeamMember(int seat, string effect)
    {
        if (State.Players.Length == 2) return seat;
        var seats = State.Players.Where(p => SameSide(seat, p.PlayerIndex))
            .ToDictionary(p => p.PlayerIndex.ToString(), p => $"第 {p.PlayerIndex + 1} 席 · {p.Name}");
        return int.Parse(VariantChoose(seat, "member", $"〈{effect}〉选择一名队员执行", seats));
    }

    private int DefendingSeat(L12PendingDefense pending)
        => pending.DefendingSeat ?? OpposingLeader(pending.AttackerPlayer);

    private int OpposingLeader(int player) => State.Variant is { } variant
        ? Array.IndexOf(variant.SeatSides, 1 - variant.SeatSides[player])
        : 1 - player;

    internal void InitializeVariantSetup(string variantId)
    {
        if (string.IsNullOrEmpty(variantId))
            throw new ArgumentException(L12VariantPolicy.InvalidVariantMessage, nameof(variantId));
        if (State is null)
            throw new InvalidOperationException("对局状态未初始化");
        if (State.Variant is not null)
            throw new InvalidOperationException("玩法初始化重复");

        L12VariantRule? rule = L12VariantPolicy.For("friendly", variantId);
        if (rule is null)
            throw new ArgumentException(L12VariantPolicy.InvalidVariantMessage, nameof(variantId));
        L12PlayerState[] players = State.Players;
        if (players is null || players.Length != rule.Players)
            throw new InvalidOperationException("玩家人数不符合玩法规则");

        int count = players.Length;
        int[] sides = new int[count];
        bool[] hasCity = new bool[count];
        L12CardDefinition?[] cityDefs = new L12CardDefinition?[count];
        for (int seat = 0; seat < count; seat++)
        {
            L12PlayerState player = players[seat];
            if (player is null)
                throw new InvalidOperationException("玩家状态缺失");
            sides[seat] = seat < rule.FirstSeats ? 0 : 1;
            if (VariantSetupHasAnyCard(player.Field))
                throw new InvalidOperationException("战场已有卡牌，无法初始化玩法");

            bool citySeat = variantId == L12VariantPolicy.FuryVariant
                || (variantId == L12VariantPolicy.DeityVariant && sides[seat] == 0);
            if (citySeat)
            {
                L12CardDefinition? city = L12DeckValidator.CityFor(_catalog, player.MasterId);
                if (city is null || L12DeckValidator.ArmorCount(city) <= 0)
                    throw new InvalidOperationException("主城配置无效");
                if (player.MoraleDeck.Count < 1)
                    throw new InvalidOperationException("士气牌库不足");
                hasCity[seat] = true;
                cityDefs[seat] = city;
            }
            if (variantId == L12VariantPolicy.DeityVariant && sides[seat] == 1
                && player.MoraleDeck.Count < 1)
                throw new InvalidOperationException("士气牌库不足");
        }

        L12CardInstance?[] cityCards = new L12CardInstance?[count];
        for (int seat = 0; seat < count; seat++)
        {
            if (!hasCity[seat]) continue;
            cityCards[seat] = CreateCard(
                cityDefs[seat]!.Id,
                VariantSetupStableId(variantId, "city", seat, 0));
        }

        List<L12MoraleCard>?[] extraMorale = new List<L12MoraleCard>?[count];
        for (int seat = 0; seat < count; seat++)
        {
            if (!hasCity[seat]) continue;
            string cardId = players[seat].MoraleDeck[0].CardId;
            List<L12MoraleCard> extras = new(2);
            for (int index = 0; index < 2; index++)
            {
                extras.Add(new L12MoraleCard
                {
                    InstanceId = VariantSetupStableId(variantId, "morale", seat, index),
                    CardId = cardId,
                    Tapped = false,
                    IsGodPower = false
                });
            }
            extraMorale[seat] = extras;
        }

        L12CardInstance?[][][] sideFields = new L12CardInstance?[2][][];
        for (int side = 0; side < 2; side++)
        {
            sideFields[side] =
            [
                new L12CardInstance?[rule.Columns],
                new L12CardInstance?[rule.Columns]
            ];
        }

        int[] sideHp = new int[2];
        for (int side = 0; side < 2; side++)
        {
            int sum = 0;
            int seatsInSide = 0;
            for (int seat = 0; seat < count; seat++)
            {
                if (sides[seat] != side) continue;
                sum += players[seat].MaxHp;
                seatsInSide++;
            }
            sideHp[side] = seatsInSide > 1 ? Math.Min(16, sum) : sum;
        }

        List<L12CardInstance>[] armors = new List<L12CardInstance>[count];
        for (int seat = 0; seat < count; seat++)
            armors[seat] = [];

        for (int seat = 0; seat < count; seat++)
        {
            L12PlayerState player = players[seat];
            if (extraMorale[seat] is { } extras)
            {
                foreach (L12MoraleCard card in extras)
                    player.Morale.Add(card);
            }
            if (variantId == L12VariantPolicy.DeityVariant && sides[seat] == 1)
            {
                player.MoraleDeck.RemoveAt(player.MoraleDeck.Count - 1);
            }
        }

        for (int side = 0; side < 2; side++)
        {
            L12CardInstance?[][] field = sideFields[side];
            for (int seat = 0; seat < count; seat++)
            {
                if (sides[seat] != side) continue;
                players[seat].SetTeamBoard(field, sideHp[side], players[side == 0 ? 0 : rule.FirstSeats]);
            }
        }

        L12VariantSetup setup = new()
        {
            VariantId = variantId,
            SeatSides = sides,
            CityCards = cityCards,
            CityArmors = armors,
            ArmorRevealed = false,
            LastSharedResetTeamTurn = -1
        };
        if (variantId == L12VariantPolicy.DeityVariant)
        {
            State.ActivePlayer = 0;
            State.FirstPlayer = 0;
        }
        State.Variant = setup;
    }

    internal void RevealVariantArmor()
    {
        L12VariantSetup? setup = State.Variant;
        if (setup is null)
            throw new InvalidOperationException("玩法尚未初始化");
        if (setup.ArmorRevealed) return;

        L12PlayerState[] players = State.Players;
        int count = players.Length;
        if (setup.CityCards is null || setup.CityCards.Length != count
            || setup.CityArmors is null || setup.CityArmors.Length != count)
            throw new InvalidOperationException("玩法数据不完整");

        int[] costs = new int[count];
        bool[] hasCity = new bool[count];
        for (int seat = 0; seat < count; seat++)
        {
            L12CardInstance? city = setup.CityCards[seat];
            if (city is null) continue;
            L12CardDefinition? cityDef = L12DeckValidator.CityFor(_catalog, players[seat].MasterId);
            var cost = L12DeckValidator.ArmorCount(cityDef);
            if (cityDef is null || cost <= 0)
                throw new InvalidOperationException("主城配置无效");
            if (setup.CityArmors[seat] is null)
                throw new InvalidOperationException("玩法数据不完整");
            if (players[seat].Library.Count < cost)
                throw new InvalidOperationException("牌库不足，无法翻开城甲");
            hasCity[seat] = true;
            costs[seat] = cost;
        }

        for (int seat = 0; seat < count; seat++)
        {
            if (!hasCity[seat]) continue;
            List<L12CardInstance> library = players[seat].Library;
            List<L12CardInstance> armors = setup.CityArmors[seat];
            for (int index = 0; index < costs[seat]; index++)
            {
                L12CardInstance card = library[0];
                library.RemoveAt(0);
                armors.Add(card);
            }
        }
        setup.ArmorRevealed = true;
    }

    internal bool TakeVariantArmor(int player, string instanceId)
    {
        L12VariantSetup? setup = State.Variant;
        if (setup is null || string.IsNullOrEmpty(instanceId)) return false;
        L12PlayerState[] players = State.Players;
        if (player < 0 || player >= players.Length) return false;
        if (setup.CityArmors is null || player >= setup.CityArmors.Length) return false;
        List<L12CardInstance>? armors = setup.CityArmors[player];
        if (armors is null) return false;

        int index = -1;
        for (int i = 0; i < armors.Count; i++)
        {
            L12CardInstance? card = armors[i];
            if (card is not null
                && string.Equals(card.InstanceId, instanceId, StringComparison.Ordinal))
            {
                index = i;
                break;
            }
        }
        if (index < 0) return false;

        L12CardInstance taken = armors[index];
        armors.RemoveAt(index);
        AddPreviouslyRevealedCardToHandByEffect(
            players[player],
            taken,
            "cityArmor",
            "选择城甲承受伤害");
        return true;
    }

    private static string VariantSetupStableId(string variantId, string kind, int seat, int index)
        => $"variant:{variantId}:{kind}:{seat}:{index}";

    private static bool VariantSetupHasAnyCard(L12CardInstance?[][]? field)
    {
        if (field is null) return false;
        for (int row = 0; row < field.Length; row++)
        {
            L12CardInstance?[]? line = field[row];
            if (line is null) continue;
            for (int column = 0; column < line.Length; column++)
                if (line[column] is not null) return true;
        }
        return false;
    }
}
