using System;
using System.Text.Json.Nodes;
using Xunit;
using TwelveLegions.Server;

namespace TwelveLegions.Tests;

public sealed class L12VariantRestoreTests
{
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    private static L12GameEngine Restore(L12GameEngine game)
        => L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(),
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);

    private static L12GameEngine RestoreJson(L12GameEngine game, string json)
        => L12GameEngine.RestoreCheckpoint(Catalog, json,
            game.RandomState ?? new L12RandomState(1, 1, 2, 3, 4, 0), game.CardFactSignalSequence,
            autoPassEmptyResponses: false, concealHiddenResponseAvailability: false);

    [Theory]
    [InlineData("fury")]
    [InlineData("doubleDragon")]
    [InlineData("deity")]
    public void Restore_ValidVariant_RoundTripsSerialization(string variantId)
    {
        L12GameEngine game = L12VariantOpeningTests.Open(variantId);

        L12GameEngine restored = Restore(game);

        Assert.Equal(game.SerializeFullState(), restored.SerializeFullState());
    }

    [Theory]
    [InlineData("doubleDragon", 0, 1)]
    [InlineData("doubleDragon", 2, 3)]
    [InlineData("deity", 1, 2)]
    public void Restore_TeamSharesFieldAndHp(string variantId, int leaderIndex, int memberIndex)
    {
        L12GameEngine game = L12VariantOpeningTests.Open(variantId);

        L12GameEngine restored = Restore(game);
        L12PlayerState leader = restored.State.Players[leaderIndex];
        L12PlayerState member = restored.State.Players[memberIndex];

        Assert.Same(leader.Field, member.Field);

        int originalHp = leader.Hp;
        int targetHp = originalHp > 0 ? originalHp - 1 : Math.Min(leader.MaxHp, 1);
        if (targetHp == originalHp) targetHp = Math.Min(leader.MaxHp, originalHp + 1);
        member.Hp = targetHp;
        Assert.Equal(targetHp, leader.Hp);
        Assert.Equal(targetHp, member.Hp);

        L12CardInstance? card = member.Library.Count > 0
            ? member.Library[0]
            : leader.Library.Count > 0 ? leader.Library[0] : null;
        if (card is not null)
        {
            leader.Field[0][0] = card;
            Assert.Same(card, member.Field[0][0]);
        }
    }

    [Fact]
    public void Restore_RejectsInvalidSeatMapping()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("fury");
        string json = Mutate(game, root =>
        {
            JsonArray sides = FindArray(VariantObject(root), "seatSides");
            sides[0] = JsonValue.Create(1);
            sides[1] = JsonValue.Create(0);
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_RejectsInvalidPlayerIndex()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("fury");
        string json = Mutate(game, root =>
        {
            JsonArray players = FindArray(StateObject(root), "players");
            SetNode(players[0]!.AsObject(), "playerIndex", JsonValue.Create(1));
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_RejectsMissingOrWrongCity()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("fury");

        string wrongId = Mutate(game, root =>
        {
            JsonArray cityCards = FindArray(VariantObject(root), "cityCards");
            SetNode(cityCards[0]!.AsObject(), "cardId", JsonValue.Create("corrupt-city"));
        });
        Assert.Throws<InvalidDataException>(() => RestoreJson(game, wrongId));

        string missing = Mutate(game, root =>
        {
            JsonArray cityCards = FindArray(VariantObject(root), "cityCards");
            cityCards[0] = null;
        });
        Assert.Throws<InvalidDataException>(() => RestoreJson(game, missing));
    }

    [Fact]
    public void Restore_RejectsCityArmorOnSideWithoutCity()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("deity");
        string json = Mutate(game, root =>
        {
            JsonObject state = StateObject(root);
            JsonObject variant = VariantObject(root);
            JsonArray armors = FindArray(variant, "cityArmors");
            JsonArray target = armors[1]!.AsArray();
            target.Add(CloneCard(FindAnyCard(state, 1), "corrupt:armor:deity:1"));
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_RejectsCityArmorOwnedByAnotherPlayer()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("fury");
        string json = Mutate(game, root =>
        {
            JsonObject state = StateObject(root);
            JsonObject variant = VariantObject(root);
            JsonArray armors = FindArray(variant, "cityArmors");
            JsonArray target = armors[0]!.AsArray();
            target.Add(CloneCard(FindAnyCard(state, 1), "corrupt:armor:fury:0"));
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_RejectsMismatchedTeamField()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("deity");
        string json = Mutate(game, root =>
        {
            JsonObject state = StateObject(root);
            JsonArray players = FindArray(state, "players");
            JsonArray field = FindArray(players[1]!.AsObject(), "field");
            JsonArray firstRow = field[0]!.AsArray();
            firstRow[0] = CloneCard(FindAnyCard(state, 1), "corrupt:field:deity:1");
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_RejectsInvalidHpAndSharedHpMismatch()
    {
        L12GameEngine fury = L12VariantOpeningTests.Open("fury");
        string negative = Mutate(fury, root =>
        {
            JsonArray players = FindArray(StateObject(root), "players");
            SetNode(players[0]!.AsObject(), "hp", JsonValue.Create(-1));
        });
        Assert.Throws<InvalidDataException>(() => RestoreJson(fury, negative));

        L12GameEngine deity = L12VariantOpeningTests.Open("deity");
        string mismatch = Mutate(deity, root =>
        {
            JsonArray players = FindArray(StateObject(root), "players");
            JsonObject member = players[2]!.AsObject();
            int hp = FindNode(member, "hp")!.GetValue<int>();
            int maxHp = FindNode(member, "maxHp")!.GetValue<int>();
            int changed = hp > 0 ? hp - 1 : Math.Min(maxHp, 1);
            SetNode(member, "hp", JsonValue.Create(changed));
        });
        Assert.Throws<InvalidDataException>(() => RestoreJson(deity, mismatch));
    }

    [Fact]
    public void Restore_RejectsSharedMoraleOutsideDeity()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("fury");
        string json = Mutate(game, root =>
        {
            JsonObject variant = VariantObject(root);
            SetNode(variant, "sharedTapped", JsonValue.Create(true));
            SetNode(variant, "lastSharedResetTeamTurn", JsonValue.Create(2));
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, json));
    }

    [Fact]
    public void Restore_FailureDoesNotPolluteOriginalGame()
    {
        L12GameEngine game = L12VariantOpeningTests.Open("deity");
        string before = game.SerializeFullState();
        string corrupted = Mutate(game, root =>
        {
            JsonObject variant = VariantObject(root);
            JsonArray sides = FindArray(variant, "seatSides");
            sides[0] = JsonValue.Create(1);
        });

        Assert.Throws<InvalidDataException>(() => RestoreJson(game, corrupted));
        Assert.Equal(before, game.SerializeFullState());

        L12GameEngine restored = Restore(game);
        int originalHp = game.State.Players[0].Hp;
        restored.State.Players[0].Hp = originalHp > 0 ? originalHp - 1 : 1;
        Assert.Equal(originalHp, game.State.Players[0].Hp);
        Assert.Equal(before, game.SerializeFullState());
    }

    private static string Mutate(L12GameEngine game, Action<JsonObject> mutate)
    {
        JsonObject root = JsonNode.Parse(game.SerializeFullState())!.AsObject();
        mutate(root);
        return root.ToJsonString();
    }

    private static JsonObject StateObject(JsonObject root)
        => FindStateObject(root) ?? root;

    private static JsonObject? FindStateObject(JsonObject obj)
    {
        if (TryFindNode(obj, "players", out _) && TryFindNode(obj, "variant", out _))
            return obj;
        foreach (var pair in obj)
        {
            if (pair.Value is JsonObject child && FindStateObject(child) is { } found)
                return found;
        }
        return null;
    }

    private static JsonObject VariantObject(JsonObject root)
        => FindNode(StateObject(root), "variant") as JsonObject
            ?? throw new InvalidOperationException("JSON 缺少玩法数据");

    private static JsonObject FindAnyCard(JsonObject state, int playerIndex)
    {
        JsonArray players = FindArray(state, "players");
        JsonObject player = players[playerIndex]!.AsObject();
        foreach (string zone in new[] { "library", "hand" })
        {
            if (!TryFindNode(player, zone, out JsonNode? node) || node is not JsonArray cards) continue;
            foreach (JsonNode? item in cards)
                if (item is JsonObject card) return card;
        }
        if (TryFindNode(player, "field", out JsonNode? fieldNode) && fieldNode is JsonArray field)
        {
            foreach (JsonNode? rowNode in field)
            {
                if (rowNode is not JsonArray row) continue;
                foreach (JsonNode? cell in row)
                    if (cell is JsonObject card) return card;
            }
        }
        throw new InvalidOperationException("测试状态中没有可用卡牌");
    }

    private static JsonObject CloneCard(JsonObject card, string instanceId)
    {
        JsonObject clone = JsonNode.Parse(card.ToJsonString())!.AsObject();
        SetNode(clone, "instanceId", JsonValue.Create(instanceId));
        return clone;
    }

    private static bool TryFindNode(JsonObject obj, string name, out JsonNode? value)
    {
        foreach (var pair in obj)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                value = pair.Value;
                return true;
            }
        }
        value = null;
        return false;
    }

    private static JsonNode? FindNode(JsonObject obj, string name)
    {
        if (TryFindNode(obj, name, out JsonNode? value)) return value;
        throw new InvalidOperationException($"JSON 缺少字段 {name}");
    }

    private static JsonArray FindArray(JsonObject obj, string name)
        => FindNode(obj, name) as JsonArray
            ?? throw new InvalidOperationException($"JSON 字段 {name} 不是数组");

    private static void SetNode(JsonObject obj, string name, JsonNode? value)
    {
        string? existing = null;
        foreach (var pair in obj)
        {
            if (string.Equals(pair.Key, name, StringComparison.OrdinalIgnoreCase))
            {
                existing = pair.Key;
                break;
            }
        }
        if (existing is null) obj[name] = value;
        else obj[existing] = value;
    }
}
