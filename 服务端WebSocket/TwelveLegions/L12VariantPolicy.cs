using System.Text.Json;

namespace TwelveLegions.Server;

public sealed partial class L12WebSocketServer
{
    private static OutgoingMessage VariantError(Guid sessionId, string? messageType, JsonElement root, string message)
    {
        switch (messageType)
        {
            case "joinMatchmaking":
                return new OutgoingMessage(sessionId, new { type = "matchmakingRejected", message });
            case "enterTournamentMatch":
                return new OutgoingMessage(sessionId, new { type = "tournamentRoomRejected", message });
            case "createTutorial":
                _ = TryReadSoloRequest(root, out _, out var requestId, out _);
                return new OutgoingMessage(sessionId, new { type = "tutorialRejected", message, requestId });
            default:
                return new OutgoingMessage(sessionId, new { type = "error", message });
        }
    }
}

internal static class L12VariantPolicy
{
    internal const string StandardVariant = "standard";
    internal const string FuryVariant = "fury";
    internal const string DoubleDragonVariant = "doubleDragon";
    internal const string DeityVariant = "deity";

    internal const int FirstDisasterShare = 3;
    internal const int SecondDisasterShare = 2;
    internal const int DisasterCardPool = FirstDisasterShare + SecondDisasterShare;
    internal const int FinalDisasterCount = 1;

    internal const string InvalidVariantMessage = "玩法参数无效";
    internal const string ForbiddenEntryMessage = "玩法仅限好友房和沙盒";
    internal const string VariantNotOpenMessage = "玩法尚未开放";

    private const string VariantKey = "variantId";
    private const string OptionsKey = "options";
    private const string RequestKey = "request";

    private static readonly L12VariantRule FuryRule = CreateRule(1, 1, 3, 1, 1, 1, 1, false, false);
    private static readonly L12VariantRule DoubleDragonRule = CreateRule(2, 2, 4, 1, 1, 2, 2, false, false);
    private static readonly L12VariantRule DeityRule = CreateRule(1, 2, 4, 2, 1, 0, 1, true, true);

    private static L12VariantRule? Lookup(string variantId) => variantId switch
    {
        FuryVariant => FuryRule,
        DoubleDragonVariant => DoubleDragonRule,
        DeityVariant => DeityRule,
        _ => null
    };

    internal static L12VariantRule? For(string entry, string variantId)
    {
        if (entry != "friendly" && entry != "sandbox") return null;
        return Lookup(variantId);
    }

    internal static string? Rejection(string? messageType, JsonElement root)
    {
        string? entry = messageType switch
        {
            "createRoom" or "updateRoomOptions" => "friendly",
            "createSandbox" => "sandbox",
            "joinMatchmaking" or "createTutorial" or "enterTournamentMatch" or "joinRoom" => string.Empty,
            _ => null
        };
        if (entry is null || root.ValueKind != JsonValueKind.Object) return null;

        var hit = default(VariantHit);
        bool optionsSeen = false;
        bool requestSeen = false;
        bool duplicateContainer = false;

        foreach (JsonProperty property in root.EnumerateObject())
        {
            string name = property.Name;
            if (string.Equals(name, VariantKey, StringComparison.OrdinalIgnoreCase))
            {
                AddHit(ref hit, property.Value, VariantLocation.Root);
            }
            else if (string.Equals(name, OptionsKey, StringComparison.OrdinalIgnoreCase))
            {
                duplicateContainer |= optionsSeen;
                optionsSeen = true;
                ScanContainer(property.Value, VariantLocation.Options, ref hit);
            }
            else if (string.Equals(name, RequestKey, StringComparison.OrdinalIgnoreCase))
            {
                duplicateContainer |= requestSeen;
                requestSeen = true;
                ScanContainer(property.Value, VariantLocation.Request, ref hit);
            }
        }

        if (hit.Location == VariantLocation.None) return null;
        if (hit.Duplicate || duplicateContainer) return InvalidVariantMessage;

        VariantLocation expected = entry switch
        {
            "friendly" => VariantLocation.Options,
            "sandbox" => VariantLocation.Request,
            _ => VariantLocation.Root
        };
        if (hit.Location != expected || hit.Value.ValueKind != JsonValueKind.String)
            return InvalidVariantMessage;

        string variantId = hit.Value.GetString()!;
        if (variantId == StandardVariant) return null;
        if (For(entry, variantId) is not null) return VariantNotOpenMessage;
        return Lookup(variantId) is null ? InvalidVariantMessage : ForbiddenEntryMessage;
    }

    private static void ScanContainer(JsonElement container, VariantLocation location, ref VariantHit hit)
    {
        if (container.ValueKind != JsonValueKind.Object) return;
        foreach (JsonProperty property in container.EnumerateObject())
        {
            if (string.Equals(property.Name, VariantKey, StringComparison.OrdinalIgnoreCase))
                AddHit(ref hit, property.Value, location);
        }
    }

    private static void AddHit(ref VariantHit hit, JsonElement value, VariantLocation location)
    {
        if (hit.Location != VariantLocation.None)
        {
            hit.Duplicate = true;
            return;
        }
        hit.Value = value;
        hit.Location = location;
    }

    private static L12VariantRule CreateRule(
        int firstSeats,
        int secondSeats,
        int columns,
        int firstPicks,
        int secondPicks,
        int minRandom,
        int maxRandom,
        bool firstSideAlwaysStarts,
        bool firstSideChoosesExtra)
    {
        if (firstPicks < 0 || firstPicks > FirstDisasterShare
            || secondPicks < 0 || secondPicks > SecondDisasterShare
            || minRandom < 0 || maxRandom < minRandom
            || maxRandom > DisasterCardPool - firstPicks - secondPicks)
        {
            throw new InvalidOperationException("Invalid L12 variant rule.");
        }
        return new L12VariantRule(
            firstSeats,
            secondSeats,
            columns,
            firstPicks,
            secondPicks,
            minRandom,
            maxRandom,
            firstSideAlwaysStarts,
            firstSideChoosesExtra);
    }

    private enum VariantLocation : byte
    {
        None,
        Root,
        Options,
        Request
    }

    private struct VariantHit
    {
        public JsonElement Value;
        public VariantLocation Location;
        public bool Duplicate;
    }
}

internal sealed record L12VariantRule(
    int FirstSeats,
    int SecondSeats,
    int Columns,
    int FirstPicks,
    int SecondPicks,
    int MinRandom,
    int MaxRandom,
    bool FirstSideAlwaysStarts,
    bool FirstSideChoosesExtra)
{
    public int Players => FirstSeats + SecondSeats;
    public int MinTotal => FirstPicks + SecondPicks + MinRandom + L12VariantPolicy.FinalDisasterCount;
    public int MaxTotal => FirstPicks + SecondPicks + MaxRandom + L12VariantPolicy.FinalDisasterCount;
}
