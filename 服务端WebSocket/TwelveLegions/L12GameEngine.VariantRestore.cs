using System;
using System.Collections.Generic;
using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class L12GameEngine
{
    private static void RestoreVariantLinks(L12Catalog catalog, L12GameState state)
    {
        L12VariantSetup? setup = state.Variant;
        if (setup is null) return;

        L12PlayerState[]? players = state.Players;
        if (players is null)
            throw new InvalidDataException("玩法恢复缺少玩家状态");
        if (catalog is null)
            throw new InvalidDataException("玩法恢复缺少卡牌目录");

        L12VariantRule? rule = string.IsNullOrEmpty(setup.VariantId)
            ? null
            : L12VariantPolicy.For("friendly", setup.VariantId);
        if (rule is null)
            throw new InvalidDataException("玩法模式无效");

        int count = players.Length;
        if (count != rule.Players)
            throw new InvalidDataException("玩家人数不符合玩法规则");

        int[]? seatSides = setup.SeatSides;
        if (seatSides is null || seatSides.Length != count)
            throw new InvalidDataException("玩法座位映射缺失");

        for (int seat = 0; seat < count; seat++)
        {
            if (seatSides[seat] != (seat < rule.FirstSeats ? 0 : 1))
                throw new InvalidDataException("玩法座位映射无效");

            L12PlayerState? player = players[seat];
            if (player is null)
                throw new InvalidDataException("玩家状态缺失");
            if (player.PlayerIndex != seat)
                throw new InvalidDataException("玩家索引与座位不一致");
        }

        if (setup.CityCards is null || setup.CityCards.Length != count)
            throw new InvalidDataException("玩法主城数据长度无效");
        if (setup.CityArmors is null || setup.CityArmors.Length != count)
            throw new InvalidDataException("玩法城甲数据长度无效");

        if (setup.VariantId != L12VariantPolicy.DeityVariant)
        {
            if (setup.SharedTapped || setup.LastSharedResetTeamTurn != -1)
                throw new InvalidDataException("共用士气仅限主神模式");
        }
        else if (setup.LastSharedResetTeamTurn < -1)
        {
            throw new InvalidDataException("共用士气重置轮次无效");
        }

        for (int seat = 0; seat < count; seat++)
            ValidateVariantPlayerBasics(catalog, setup, rule, players[seat], seat, seatSides[seat]);

        if (setup.PendingChoice is { } pending && (
            (uint)pending.PlayerIndex >= (uint)count || pending.Command is null
            || pending.Answers is null || pending.Answers.Count >= VariantChoiceStepLimit
            || pending.StartRevision < 0 || pending.StartRevision >= state.Revision
            || pending.Prompt is not { } prompt || (uint)prompt.PlayerIndex >= (uint)count
            || prompt.ValidChoices is not { Length: >= 2 } || prompt.Labels is null
            || prompt.ValidChoices.Distinct().Count() != prompt.ValidChoices.Length
            || prompt.ValidChoices.Any(v => string.IsNullOrEmpty(v) || !prompt.Labels.ContainsKey(v))
            || prompt.Kind is not ("member" or "opponent" or "armor")
            || !prompt.PromptId.StartsWith("variant-", StringComparison.Ordinal)))
            throw new InvalidDataException("变体选择记录不完整");
        if (state.ResponseWindow?.TeamPriority is { } priority
            && (!priority.SeatSides.SequenceEqual(seatSides) || priority.CurrentSide is not (0 or 1)
                || priority.Complete || priority.PassedMask < 0 || priority.PassedMask >= 1 << count))
            throw new InvalidDataException("队伍响应状态无效");
        if (state.PendingDefense is { } defense && ((uint)defense.AttackerPlayer >= (uint)count
            || defense.DefendingSeat is { } defender && ((uint)defender >= (uint)count
                || seatSides[defender] == seatSides[defense.AttackerPlayer])))
            throw new InvalidDataException("进攻与防御席位无效");
        ValidateVariantTeamLinks(players, rule, seatSides);

        for (int side = 0; side < 2; side++)
        {
            int leaderSeat = side == 0 ? 0 : rule.FirstSeats;
            L12PlayerState leader = players[leaderSeat];
            for (int seat = 0; seat < count; seat++)
            {
                if (seat == leaderSeat || seatSides[seat] != side) continue;
                players[seat].RestoreTeamLink(leader);
            }
        }
    }

    private static void ValidateVariantPlayerBasics(
        L12Catalog catalog,
        L12VariantSetup setup,
        L12VariantRule rule,
        L12PlayerState player,
        int seat,
        int side)
    {
        L12CardInstance?[][]? field = player.Field;
        if (field is null || field.Length != 2)
            throw new InvalidDataException("玩家战场行数无效");
        for (int row = 0; row < field.Length; row++)
        {
            if (field[row] is null || field[row].Length != rule.Columns)
                throw new InvalidDataException("玩家战场列数无效");
        }

        if (player.MaxHp <= 0 || player.Hp < 0 || player.Hp > player.MaxHp)
            throw new InvalidDataException("玩家血量无效");

        bool expectsCity = setup.VariantId == L12VariantPolicy.FuryVariant
            || (setup.VariantId == L12VariantPolicy.DeityVariant && side == 0);
        L12CardInstance? city = setup.CityCards![seat];
        List<L12CardInstance>? armors = setup.CityArmors![seat];
        if (armors is null)
            throw new InvalidDataException("玩法城甲数据缺失");

        if (!expectsCity)
        {
            if (city is not null)
                throw new InvalidDataException("无主城方不应持有主城");
            if (armors.Count != 0)
                throw new InvalidDataException("无主城方不能拥有城甲");
            return;
        }

        L12CardDefinition? cityDefinition = L12DeckValidator.CityFor(catalog, player.MasterId);
        var cost = L12DeckValidator.ArmorCount(cityDefinition);
        if (cityDefinition is null || cost <= 0)
            throw new InvalidDataException("主城配置无效");
        if (city is null)
            throw new InvalidDataException("主城缺失");
        if (!string.Equals(city.CardId, cityDefinition.Id, StringComparison.Ordinal))
            throw new InvalidDataException("主城卡牌与主宰不符");
        if (armors.Count > cost || (!setup.ArmorRevealed && armors.Count != 0))
            throw new InvalidDataException("城甲超过主城上限或在调度前出现");

        for (int index = 0; index < armors.Count; index++)
        {
            L12CardInstance? armor = armors[index];
            if (armor is null)
                throw new InvalidDataException("城甲卡牌缺失");
            int? owner = armor.OwnerIndex;
            if (owner is int ownerIndex && ownerIndex != seat)
                throw new InvalidDataException("城甲不能持有其他玩家卡牌");
        }
    }

    private static void ValidateVariantTeamLinks(
        L12PlayerState[] players,
        L12VariantRule rule,
        int[] seatSides)
    {
        for (int side = 0; side < 2; side++)
        {
            int leaderSeat = side == 0 ? 0 : rule.FirstSeats;
            L12PlayerState leader = players[leaderSeat];
            for (int seat = 0; seat < players.Length; seat++)
            {
                if (seat == leaderSeat || seatSides[seat] != side) continue;
                L12PlayerState member = players[seat];
                if (member.Hp != leader.Hp || member.MaxHp != leader.MaxHp)
                    throw new InvalidDataException("队伍共享血量不一致");

                for (int row = 0; row < leader.Field.Length; row++)
                {
                    for (int column = 0; column < leader.Field[row].Length; column++)
                    {
                        L12CardInstance? leaderCard = leader.Field[row][column];
                        L12CardInstance? memberCard = member.Field[row][column];
                        if (leaderCard is null && memberCard is null) continue;
                        if (leaderCard is null || memberCard is null)
                            throw new InvalidDataException("队伍共享战场不一致");
                        string leaderJson = JsonSerializer.Serialize(leaderCard);
                        string memberJson = JsonSerializer.Serialize(memberCard);
                        if (!string.Equals(leaderJson, memberJson, StringComparison.Ordinal))
                            throw new InvalidDataException("队伍共享战场不一致");
                    }
                }
            }
        }
    }
}
