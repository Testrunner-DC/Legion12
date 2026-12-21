using System.Text.Json;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class L12VariantPolicyTests
{
    private static string? Reject(string messageType, string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return L12VariantPolicy.Rejection(messageType, document.RootElement);
    }

    [Theory]
    [InlineData("friendly", "fury", 1, 1, 3, 1, 1, 1, 1, 2, 4, 4, false, false)]
    [InlineData("friendly", "doubleDragon", 2, 2, 4, 1, 1, 2, 2, 4, 5, 5, false, false)]
    [InlineData("friendly", "deity", 1, 2, 4, 2, 1, 0, 1, 3, 4, 5, true, true)]
    [InlineData("sandbox", "fury", 1, 1, 3, 1, 1, 1, 1, 2, 4, 4, false, false)]
    [InlineData("sandbox", "doubleDragon", 2, 2, 4, 1, 1, 2, 2, 4, 5, 5, false, false)]
    [InlineData("sandbox", "deity", 1, 2, 4, 2, 1, 0, 1, 3, 4, 5, true, true)]
    public void For_BuildsExactRules(string entry, string variantId, int firstSeats, int secondSeats, int columns, int firstPicks, int secondPicks, int minRandom, int maxRandom, int players, int minTotal, int maxTotal, bool starts, bool choosesExtra)
    {
        L12VariantRule? rule = L12VariantPolicy.For(entry, variantId);
        Assert.NotNull(rule);
        Assert.Equal((firstSeats, secondSeats, columns, firstPicks, secondPicks, minRandom, maxRandom), (rule!.FirstSeats, rule.SecondSeats, rule.Columns, rule.FirstPicks, rule.SecondPicks, rule.MinRandom, rule.MaxRandom));
        Assert.Equal((players, minTotal, maxTotal, starts, choosesExtra), (rule.Players, rule.MinTotal, rule.MaxTotal, rule.FirstSideAlwaysStarts, rule.FirstSideChoosesExtra));
    }

    [Fact]
    public void DisasterPool_UsesThreeTwoSplitAndFinalOne() => Assert.Equal((3, 2, 5, 1), (L12VariantPolicy.FirstDisasterShare, L12VariantPolicy.SecondDisasterShare, L12VariantPolicy.DisasterCardPool, L12VariantPolicy.FinalDisasterCount));

    [Theory]
    [InlineData("friendly", "standard")]
    [InlineData("sandbox", "standard")]
    [InlineData("tournament", "fury")]
    [InlineData("", "deity")]
    [InlineData("Friendly", "fury")]
    [InlineData("friendly", "FURY")]
    [InlineData("sandbox", "doubleDragon ")]
    public void For_ReturnsNullOutsideWhitelist(string entry, string variantId) => Assert.Null(L12VariantPolicy.For(entry, variantId));

    [Theory]
    [InlineData("createRoom", "{}")]
    [InlineData("createRoom", "{\"options\":{\"mode\":\"casual\"}}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"standard\"}}")]
    [InlineData("updateRoomOptions", "{\"options\":{\"variantId\":\"standard\"}}")]
    [InlineData("createSandbox", "{}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":\"standard\"}}")]
    [InlineData("joinMatchmaking", "{\"mode\":\"casual\",\"variantId\":\"standard\"}")]
    [InlineData("joinMatchmaking", "{\"matchModeId\":\"ranked\",\"variantId\":\"standard\"}")]
    [InlineData("createTutorial", "{\"variantId\":\"standard\",\"requestId\":\"safe\"}")]
    [InlineData("enterTournamentMatch", "{\"variantId\":\"standard\"}")]
    [InlineData("joinRoom", "{\"variantId\":\"standard\"}")]
    public void StandardOrOmitted_KeepsLegacyPath(string messageType, string json) => Assert.Null(Reject(messageType, json));

    [Theory]
    [InlineData("joinMatchmaking", "{\"mode\":\"casual\",\"variantId\":\"fury\"}")]
    [InlineData("joinMatchmaking", "{\"mode\":\"ranked\",\"variantId\":\"fury\"}")]
    [InlineData("joinMatchmaking", "{\"matchModeId\":\"casual\",\"VariantId\":\"deity\"}")]
    [InlineData("joinMatchmaking", "{\"matchModeId\":\"ranked\",\"variantId\":\"doubleDragon\"}")]
    [InlineData("createTutorial", "{\"variantId\":\"doubleDragon\",\"requestId\":\"raw\"}")]
    [InlineData("enterTournamentMatch", "{\"matchModeId\":\"ranked\",\"variantId\":\"fury\"}")]
    [InlineData("joinRoom", "{\"variantId\":\"deity\"}")]
    public void LegalVariant_AtForbiddenEntry_IsForbidden(string messageType, string json) => Assert.Equal(L12VariantPolicy.ForbiddenEntryMessage, Reject(messageType, json));

    [Theory]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"fury\"}}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"fury\"},\"source\":\"sandbox\",\"entry\":\"sandbox\"}")]
    [InlineData("updateRoomOptions", "{\"options\":{\"VariantId\":\"doubleDragon\"},\"mode\":\"sandbox\"}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":\"deity\"}}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":\"fury\"},\"mode\":\"friendly\"}")]
    public void LegalVariant_AtAllowedEntry_IsNotOpen(string messageType, string json) => Assert.Equal(L12VariantPolicy.VariantNotOpenMessage, Reject(messageType, json));

    [Fact]
    public void ClientSourceFields_DoNotChangeServerEntry()
    {
        Assert.Equal(L12VariantPolicy.VariantNotOpenMessage, Reject("createRoom", "{\"options\":{\"variantId\":\"fury\"},\"entry\":\"sandbox\",\"source\":\"sandbox\"}"));
        Assert.Equal(L12VariantPolicy.ForbiddenEntryMessage, Reject("joinMatchmaking", "{\"variantId\":\"fury\",\"mode\":\"sandbox\",\"matchModeId\":\"sandbox\"}"));
    }

    [Theory]
    [InlineData("createRoom", "{\"variantId\":\"standard\"}")]
    [InlineData("createRoom", "{\"variantId\":\"fury\"}")]
    [InlineData("createRoom", "{\"request\":{\"variantId\":\"standard\"}}")]
    [InlineData("updateRoomOptions", "{\"variantId\":\"deity\"}")]
    [InlineData("createSandbox", "{\"variantId\":\"standard\"}")]
    [InlineData("createSandbox", "{\"options\":{\"variantId\":\"fury\"}}")]
    [InlineData("joinMatchmaking", "{\"options\":{\"variantId\":\"standard\"}}")]
    [InlineData("joinMatchmaking", "{\"request\":{\"variantId\":\"fury\"}}")]
    [InlineData("createTutorial", "{\"request\":{\"variantId\":\"standard\"}}")]
    [InlineData("enterTournamentMatch", "{\"options\":{\"variantId\":\"standard\"}}")]
    public void MisplacedVariants_AreInvalid(string messageType, string json) => Assert.Equal(L12VariantPolicy.InvalidVariantMessage, Reject(messageType, json));

    [Theory]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"standard\",\"VariantId\":\"standard\"}}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"fury\"},\"OPTIONS\":{}}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"standard\"},\"request\":{\"variantId\":\"standard\"}}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":\"standard\"},\"REQUEST\":{\"variantId\":\"fury\"}}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":\"standard\"},\"REQUEST\":{}}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"standard\",\"variantId\":\"standard\"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"fury\",\"VariantId\":\"standard\"}")]
    public void DuplicateFieldsOrContainers_AreInvalid(string messageType, string json) => Assert.Equal(L12VariantPolicy.InvalidVariantMessage, Reject(messageType, json));

    [Theory]
    [InlineData("joinMatchmaking", "{\"variantId\":null}")]
    [InlineData("joinMatchmaking", "{\"variantId\":1}")]
    [InlineData("joinMatchmaking", "{\"variantId\":true}")]
    [InlineData("joinMatchmaking", "{\"variantId\":{}}")]
    [InlineData("joinMatchmaking", "{\"variantId\":[]}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"\"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"   \"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"unknown\"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"Fury\"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"fury \"}")]
    [InlineData("joinMatchmaking", "{\"variantId\":\"STANDARD\"}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":null}}")]
    [InlineData("createRoom", "{\"options\":{\"variantId\":\"fury \"}}")]
    [InlineData("createSandbox", "{\"request\":{\"variantId\":99}}")]
    public void InvalidVariantValues_UseShortErrorWithoutEcho(string messageType, string json)
    {
        string? rejection = Reject(messageType, json);
        Assert.Equal(L12VariantPolicy.InvalidVariantMessage, rejection);
        Assert.DoesNotContain("unknown", rejection!);
    }

    [Theory]
    [InlineData("hello", "{\"variantId\":\"fury\"}")]
    [InlineData("someUnknownMessage", "{\"request\":{\"variantId\":\"fury\"}}")]
    [InlineData("createRoom", "{\"deck\":{\"variantId\":\"fury\"}}")]
    [InlineData("createSandbox", "{\"request\":{\"nested\":{\"variantId\":\"fury\"}}}")]
    [InlineData("joinMatchmaking", "{\"deck\":[{\"variantId\":\"fury\"}]}")]
    [InlineData("createRoom", "{\"options\":{},\"OPTIONS\":{}}")]
    [InlineData("createSandbox", "{\"request\":{},\"REQUEST\":{}}")]
    [InlineData("updateRoomOptions", "{\"options\":{\"mode\":\"ranked\"}}")]
    public void OtherMessagesAndDeepFields_AreIgnored(string messageType, string json) => Assert.Null(Reject(messageType, json));
}
