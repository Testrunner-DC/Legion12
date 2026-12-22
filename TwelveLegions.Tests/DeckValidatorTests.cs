using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class DeckValidatorTests
{
    private static L12Catalog Catalog => L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Theory]
    [InlineData("EX02-0001")]
    [InlineData("S03-01M1")]
    public void JanuaryRankedReleasePreservesOtherFormatsAndSeasonRules(string id)
    {
        var catalog = Catalog;
        var preset = catalog.PresetDecks.First(d => catalog.Cards[d.MasterId].Faction == "tianting");
        var deck = new L12CustomDeckSubmission
        {
            Name = "跨赛季验证",
            MasterId = id == "S03-01M1" ? id : preset.MasterId,
            CardIds = [.. preset.CardIds],
            MoraleIds = [.. preset.MoraleIds],
            SpecialIds = [.. preset.SpecialIds],
        };
        if (id == "EX02-0001") deck.CardIds[0] = id;
        var initial = L12OperationsPolicyDefaults.FromCatalog(catalog);
        var next = initial with { Season = initial.Season with { Id = "T04" },
            CardRestrictions = [new(id, 1, MasterId: deck.MasterId), new("S01-0016", 3)] };
        var start = new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);
        var early = next.ForRankedMatch(start.AddTicks(-1));
        Assert.True(L12DeckValidator.TryValidate(catalog, deck, out var saved, out var error), error);
        Assert.False(L12DeckValidator.TryValidate(catalog, deck, out _, out error, early.CardRestrictions));
        Assert.Contains("2027年1月1日", error);
        Assert.False(L12DeckValidator.TryValidatePreset(catalog, saved, out _, early.CardRestrictions));
        Assert.True(L12DeckValidator.TryValidatePreset(catalog, saved, out error, next.ForCasualMatch().CardRestrictions), error);
        Assert.True(L12DeckValidator.TryValidatePreset(catalog, saved, out error, next.ForFriendlyRoom(true, "all").CardRestrictions), error);
        var stale = next with { Season = initial.Season with { Id = "T03" } };
        Assert.False(L12DeckValidator.TryValidatePreset(catalog, saved, out _, stale.ForRankedMatch(start).CardRestrictions));
        Assert.True(L12DeckValidator.TryValidatePreset(catalog, saved, out error, next.ForRankedMatch(start).CardRestrictions), error);
        Assert.Equal(next.CardRestrictions, next.ForRankedMatch(start).CardRestrictions);
        Assert.Contains(early.CardRestrictions, rule => rule.CardId == "S01-0016" && rule.MaxCopies == 3);
        Assert.Empty(initial.ForRankedMatch(start).CardRestrictions);
    }

    [Fact]
    public void AcceptsAValidCustomDeck()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "tianting");
        var submission = new L12CustomDeckSubmission
        {
            Name = "我的天廷牌库",
            MasterId = preset.MasterId,
            CardIds = preset.CardIds.ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out var deck, out var error), error);
        Assert.Equal(40, deck.CardIds.Count);
        Assert.Equal(8, deck.MoraleIds.Count);
    }

    [Fact]
    public void BenchIsPrivateWorkingStateAndValidatesWithoutAffectingConstruction()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "tianting");
        var benchCard = preset.CardIds[0];
        L12CustomDeckSubmission Submission(params string[] benchIds) => new()
        {
            Name = "备选区验证", MasterId = preset.MasterId, CardIds = [.. preset.CardIds],
            MoraleIds = [.. preset.MoraleIds], SpecialIds = [.. preset.SpecialIds], BenchIds = [.. benchIds],
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, Submission(benchCard), out var accepted, out var error), error);
        Assert.Equal([benchCard], accepted.BenchIds);
        Assert.Equal(preset.CardIds.Count, accepted.CardIds.Count);

        Assert.False(L12DeckValidator.TryValidate(Catalog, Submission("UNKNOWN"), out _, out var unknown));
        Assert.Contains("未知卡牌", unknown);
        Assert.False(L12DeckValidator.TryValidate(Catalog, Submission(preset.MoraleIds[0]), out _, out var nonMain));
        Assert.Contains("不能放入备选区", nonMain);
        var crossFaction = Catalog.Cards.Values.First(card => card.CardType == "legion"
            && card.Faction is not "universal" and not "tianting");
        Assert.False(L12DeckValidator.TryValidate(Catalog, Submission(crossFaction.Id), out _, out var faction));
        Assert.Contains("阵营不符", faction);
        Assert.False(L12DeckValidator.TryValidate(Catalog,
            Submission(Enumerable.Repeat(benchCard, Catalog.Cards[benchCard].DeckLimit + 1).ToArray()),
            out _, out var copies));
        Assert.Contains("备选区同编号卡牌最多", copies);
    }

    [Fact]
    public void RejectsTooManyCopiesAndCrossFactionCards()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "tianting");
        var repeated = preset.CardIds[0];
        var excessive = new L12CustomDeckSubmission
        {
            Name = "重复卡牌",
            MasterId = preset.MasterId,
            CardIds = Enumerable.Repeat(repeated, 40).ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
        };
        Assert.False(L12DeckValidator.TryValidate(Catalog, excessive, out _, out var copyError));
        Assert.Contains("最多 3 张", copyError);

        var crossFaction = Catalog.Cards.Values.First(card =>
            card.CardType == "legion" && card.Faction is not "universal" and not "tianting");
        var cards = preset.CardIds.ToList();
        cards[0] = crossFaction.Id;
        var mismatched = new L12CustomDeckSubmission
        {
            Name = "跨阵营牌库",
            MasterId = preset.MasterId,
            CardIds = cards,
            MoraleIds = preset.MoraleIds.ToList(),
        };
        Assert.False(L12DeckValidator.TryValidate(Catalog, mismatched, out _, out var factionError));
        Assert.Contains("阵营不符", factionError);
    }

    [Theory]
    [InlineData("S01-0216", "taiyangcheng")]
    [InlineData("S01-0217", "taiyangcheng")]
    [InlineData("S01-0218", "taiyangcheng")]
    [InlineData("S01-0219", "taiyangcheng")]
    [InlineData("S01-0220", "taiyangcheng")]
    [InlineData("S02-0301", "asgard")]
    [InlineData("S02-0305", "asgard")]
    public void LimitOneCardsAreRejectedAtTheSecondCopy(string cardId, string faction)
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == faction);
        var cards = preset.CardIds.ToList();
        while (cards.Count(id => id == cardId) < 2)
        {
            var replace = cards.FindIndex(id => id != cardId && !L12SpecialDeckRules.DoesNotCountTowardMainDeck(Catalog.Cards[id]));
            Assert.True(replace >= 0);
            cards[replace] = cardId;
        }
        var submission = new L12CustomDeckSubmission
        {
            Name = $"限1-{cardId}",
            MasterId = preset.MasterId,
            CardIds = cards,
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.False(L12DeckValidator.TryValidate(Catalog, submission, out _, out var error));
        Assert.Contains("最多 1 张", error);
    }

    [Fact]
    public void CatalogKeepsTheCompleteLimitOneCardSet()
    {
        var limited = Catalog.Cards.Values
            .Where(card => card.DeckLimit == 1)
            .Select(card => card.Id)
            .Order()
            .ToArray();

        Assert.Equal([
            "S01-0216", "S01-0217", "S01-0218", "S01-0219", "S01-0220",
            "S02-01S1", "S02-0301", "S02-0305", "S02-06S2", "S03-01S1", "S03-01S2", "S03-01S3",
        ], limited);
    }

    [Theory]
    [InlineData("S02-01S1", "tianting")]
    [InlineData("S02-06S2", "otherworld")]
    public void LimitOneDerivedCardsAreGeneratedOutsideTheMainDeck(string cardId, string faction)
    {
        var definition = Catalog.Cards[cardId];
        Assert.True(L12SpecialDeckRules.IsDerivedSpecialCard(definition));
        Assert.True(L12SpecialDeckRules.DoesNotCountTowardMainDeck(definition));
        Assert.Equal(1, definition.DeckLimit);
        Assert.Equal(1, L12StructuredCardSemantics.DerivedSpecialCardLimit(cardId));

        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == faction);
        var submission = new L12CustomDeckSubmission
        {
            Name = $"衍生卡-{cardId}",
            MasterId = preset.MasterId,
            CardIds = [.. preset.CardIds, cardId],
            MoraleIds = [.. preset.MoraleIds],
            SpecialIds = [.. preset.SpecialIds],
        };

        Assert.False(L12DeckValidator.TryValidate(Catalog, submission, out _, out var error));
        Assert.Contains("衍生卡", error);
        Assert.Contains("Limit 1", error);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void BloodRingPrintedLimitAppliesEvenWhenSeasonAllowsThree(int copies, bool accepted)
    {
        var catalog = Catalog;
        var preset = catalog.PresetDecks.First(deck => catalog.Cards[deck.MasterId].Faction == "asgard");
        var cards = preset.CardIds.Where(id => id != "S02-0305").ToList();
        cards.AddRange(Enumerable.Repeat("S02-0305", copies));
        var submission = new L12CustomDeckSubmission
        {
            Name = "血戒构筑边界",
            MasterId = preset.MasterId,
            CardIds = cards,
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };
        Assert.Equal(accepted, L12DeckValidator.TryValidate(catalog, submission, out _, out var error,
            [new L12CardRestrictionConfig("S02-0305", 3, "赛季上限不得放宽卡牌固有限制")]));
        if (!accepted) Assert.Contains("最多 1 张", error);
    }

    [Fact]
    public void WorldRingUsesTheNormalThreeCopyDeckLimit()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "tianting");
        var cards = preset.CardIds.ToList();
        while (cards.Count(id => id == "S02-0008") < 3)
            cards[cards.FindIndex(id => id != "S02-0008")] = "S02-0008";

        var submission = new L12CustomDeckSubmission
        {
            Name = "统御之戒三张",
            MasterId = preset.MasterId,
            CardIds = cards,
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out _, out var error), error);
    }

    [Fact]
    public void MasterSpecificConstructionRuleOverridesGlobalRule()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "tianting");
        var cardId = preset.CardIds[0];
        var submission = new L12CustomDeckSubmission
        {
            Name = "主宰专属构筑规则",
            MasterId = preset.MasterId,
            CardIds = preset.CardIds.ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        var matching = new[]
        {
            new L12CardRestrictionConfig(cardId, 3, "global"),
            new L12CardRestrictionConfig(cardId, 0, "specific", preset.MasterId),
        };
        Assert.False(L12DeckValidator.TryValidate(Catalog, submission, out _, out var blocked, matching));
        Assert.Contains("禁用", blocked);

        var anotherMaster = Catalog.PresetDecks.First(deck => deck.MasterId != preset.MasterId).MasterId;
        var unrelated = new[]
        {
            new L12CardRestrictionConfig(cardId, 3, "global"),
            new L12CardRestrictionConfig(cardId, 0, "other master", anotherMaster),
        };
        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out _, out var allowed, unrelated), allowed);
    }

    [Fact]
    public void TombGuardsDoNotCountTowardMainDeckButRemainLimitedToThreeCopies()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "taiyangcheng");
        var valid = new L12CustomDeckSubmission
        {
            Name = "太阳城与陵墓守卫",
            MasterId = preset.MasterId,
            CardIds = preset.CardIds.ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
        };
        Assert.True(L12DeckValidator.TryValidate(Catalog, valid, out var deck, out var error), error);
        Assert.Equal(43, deck.CardIds.Count);

        valid.CardIds.Add("S01-0212");
        Assert.False(L12DeckValidator.TryValidate(Catalog, valid, out _, out var copyError));
        Assert.Contains("最多 3 张", copyError);
    }

    [Fact]
    public void RuleTextSpecialLegionsDoNotCountAndStartInOwnersGraveyard()
    {
        var preset = Catalog.PresetDecks.First(deck => Catalog.Cards[deck.MasterId].Faction == "taiyangcheng");
        var submission = new L12CustomDeckSubmission
        {
            Name = "太阳城特殊军团",
            MasterId = preset.MasterId,
            CardIds = [.. preset.CardIds, "S02-0201", "S02-0201", "S02-0201"],
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out var deck, out var error), error);
        Assert.Equal(preset.CardIds.Count + 3, deck.CardIds.Count);

        var opponent = Catalog.DeckAt(0);
        var game = new L12GameEngine(Catalog, "special-start", "SPECIAL", 90201,
            ["甲", "乙"], [deck, opponent], skipPreparation: true, disasterMode: "none");
        var owner = game.State.Players[0];

        Assert.Equal(3, owner.Graveyard.Count(card => card.CardId == "S02-0201"));
        Assert.DoesNotContain(owner.Hand, card => card.CardId == "S02-0201");
        Assert.DoesNotContain(owner.Library, card => card.CardId == "S02-0201");
        Assert.Equal(3, owner.Graveyard.Count(card => card.CardId == "S01-0212"));
    }

    [Fact]
    public void AllRuleTextStartingGraveyardCardsShareTheSameDeckRules()
    {
        var specialLegions = Catalog.Cards.Values
            .Where(card => card.Effect?.Contains("游戏开始时置入墓地", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.Equal(new[] { "S01-0212", "S02-0201" }, specialLegions.Select(card => card.Id).Order().ToArray());
        Assert.All(specialLegions, card =>
        {
            Assert.True(L12SpecialDeckRules.DoesNotCountTowardMainDeck(card));
            Assert.True(L12SpecialDeckRules.StartsInGraveyard(card));
        });
    }

    [Fact]
    public void EveryNumberedLegionHasPrintedCostAndTroops()
    {
        var incomplete = Catalog.Cards.Values
            .Where(card => card.CardType == "legion"
                && System.Text.RegularExpressions.Regex.IsMatch(card.Id, @"^(?:S\d{2}-\d{4}|ST\d{2}-\d{2})$")
                && (card.Cost is null || card.Troops is null))
            .Select(card => $"{card.Id} {card.NameZh}")
            .Order()
            .ToArray();

        Assert.True(incomplete.Length == 0, $"普通军团缺少印刷费用或兵力：{string.Join("、", incomplete)}");
    }

    [Fact]
    public void OtherworldPresetKeepsItsTrialOutsideTheMainDeck()
    {
        var preset = Catalog.PresetDecks.Single(deck => deck.MasterId == "S02-06M1");
        var submission = new L12CustomDeckSubmission
        {
            Name = preset.Name,
            MasterId = preset.MasterId,
            CardIds = preset.CardIds.ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out var deck, out var error), error);
        Assert.Equal(42, deck.CardIds.Count);
        Assert.Equal(["S02-06S4"], deck.SpecialIds);
    }

    [Fact]
    public void AcceptsADivinityAsTheDeckMaster()
    {
        var preset = Catalog.PresetDecks.Single(deck => deck.MasterId == "S02-06M1");
        var submission = new L12CustomDeckSubmission
        {
            Name = "阿瓦隆牌库",
            MasterId = "S02-06D1",
            CardIds = preset.CardIds.ToList(),
            MoraleIds = preset.MoraleIds.ToList(),
            SpecialIds = preset.SpecialIds.ToList(),
        };

        Assert.True(L12DeckValidator.TryValidate(Catalog, submission, out var deck, out var error), error);
        Assert.Equal("S02-06D1", deck.MasterId);
    }
}
