using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TwelveLegions.Server;
using Xunit;

namespace TwelveLegions.Tests;

public sealed class ArchitectureP1ContractFreezeTests
{
    private static readonly JsonSerializerOptions WireJson = new(JsonSerializerDefaults.Web);
    private static readonly JsonSerializerOptions FixtureJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };
    private static readonly L12Catalog Catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "Data"));

    [Fact]
    public void FrozenContractManifestMatchesTheCurrentKernelBoundary()
    {
        // Preserve the committed pre-return manifest byte-for-byte. The new optional
        // event property and capability are frozen independently below.
        var first = CreateBeforeLibraryReturnEngine();
        var second = CreateBeforeLibraryReturnEngine();
        var actual = Capture(first);

        Assert.Equal(actual, Capture(second));
        var expected = JsonSerializer.Deserialize<ContractManifest>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "architecture-p1-contracts.json")),
            FixtureJson);
        expected = WithReviewedAdditiveEventSurface(WithReviewedAbilityCatalogRoutes(expected!));
        Assert.True(expected == actual,
            $"P1 内核契约发生变化；必须先审查等价性并显式更新黄金夹具。当前值：{Environment.NewLine}{JsonSerializer.Serialize(actual, FixtureJson)}");
    }

    [Fact]
    public void NextResetMoraleFlagIsTheOnlyAdditiveChangeToThePriorPostCommandProjection()
    {
        // Keep this prior projection byte guard on its original protocol era.
        // The separate capability guard below proves all newer state-hash changes.
        var game = CreatePriorProtocolEngine();
        CompleteMulligan(game);
        // Keep this era's byte guard before the separately reviewed placement-row projection.
        var snapshotJson = JsonSerializer.Serialize(game.SnapshotFor(0) with { LegionPlacementRows = null }, WireJson);
        using var snapshot = JsonDocument.Parse(snapshotJson);
        var morale = snapshot.RootElement.GetProperty("players").EnumerateArray()
            .SelectMany(player => player.GetProperty("morale").EnumerateArray()).ToArray();
        Assert.NotEmpty(morale);
        Assert.All(morale, token => Assert.False(token.GetProperty("cannotUntapAtNextReset").GetBoolean()));

        // This golden scenario has no applied lock. Prove the approved wire extension
        // leaves every prior byte intact; do not weaken the full manifest assertion.
        const string additiveFalseFlag = ",\"cannotUntapAtNextReset\":false";
        var priorProjection = snapshotJson.Replace(additiveFalseFlag, "", StringComparison.Ordinal);
        Assert.Equal(morale.Length, (snapshotJson.Length - priorProjection.Length) / additiveFalseFlag.Length);
        const string expectedPriorProjectionHash = "a18240e20f56db420c22a02f03b558d41232ca701c2d816879ee2d52528895d9";
        var actualPriorProjectionHash = Sha256(priorProjection);
        Assert.True(string.Equals(expectedPriorProjectionHash, actualPriorProjectionHash,
                StringComparison.Ordinal),
            $"P1 prior projection hash changed: {actualPriorProjectionHash}");
    }

    [Fact]
    public void NewLifecycleCapabilitiesOnlyChangeStateFlagsAndTheProjectedStateHash()
    {
        var expectedPrior = JsonSerializer.Deserialize<ContractManifest>(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures",
                "architecture-p1-contracts-prior-owner-protocols.json")), FixtureJson);
        Assert.Equal(WithReviewedAdditiveEventSurface(WithReviewedAbilityCatalogRoutes(expectedPrior!)), Capture(CreatePriorProtocolEngine()));

        var current = CreateEngine();
        var prior = CreatePriorProtocolEngine();
        AssertProtocolEraDifferenceOnly(current, prior);
        CompleteMulligan(current);
        CompleteMulligan(prior);
        AssertProtocolEraDifferenceOnly(current, prior);
    }

    private static readonly string[] LifecycleCapabilityNames =
    [
        nameof(L12GameState.OwnerTurnEndModifierProtocolEnabled),
        nameof(L12GameState.AttackBuffLogProtocolEnabled),
        nameof(L12GameState.SourceVacatedEntrySlotProtocolEnabled),
        nameof(L12GameState.LibraryReturnFactsProtocolEnabled),
        nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled),
        nameof(L12GameState.TachibanaDeathFieldCostProtocolEnabled),
    ];

    [Fact]
    public void LibraryReturnAddsOnlyItsOptionalEventPropertyAndExplicitNewV2Capability()
    {
        var current = CreateBeforeTroopsAbsorptionEngine();
        Assert.True(current.State.LibraryReturnFactsProtocolEnabled);
        var legacy = CreateBeforeLibraryReturnEngine();
        Assert.False(legacy.State.LibraryReturnFactsProtocolEnabled);
        Assert.DoesNotContain(nameof(L12GameState.LibraryReturnFactsProtocolEnabled), legacy.SerializeFullState());
        var checkpoint = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        Assert.True(checkpoint.Remove(nameof(L12GameState.LibraryReturnFactsProtocolEnabled)));
        Assert.Equal(legacy.SerializeFullState(), checkpoint.ToJsonString());
        var property = typeof(L12ActionEvent).GetProperty(nameof(L12ActionEvent.PlayerLibraryReturn))!;
        Assert.Equal(typeof(L12PlayerLibraryReturn), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        Assert.Equal(new[] { "BottomCount", "IdentitiesPublic", "LibraryOwner", "OperationId", "ShuffledCount", "TopCount" },
            typeof(L12PlayerLibraryReturn).GetProperties().Select(item => item.Name).Order(StringComparer.Ordinal));
        var oldEvent = new L12ActionEvent(1, "return", 0, "legacy", []);
        Assert.DoesNotContain("playerLibraryReturn", JsonSerializer.Serialize(oldEvent, WireJson));
        var currentViews = new[] { current.SnapshotFor(0), current.SnapshotFor(1), current.SnapshotForSpectator(), current.SnapshotForReferee() };
        var legacyViews = new[] { legacy.SnapshotFor(0), legacy.SnapshotFor(1), legacy.SnapshotForSpectator(), legacy.SnapshotForReferee() };
        for (var index = 0; index < currentViews.Length; index++)
            Assert.Equal(JsonSerializer.Serialize(legacyViews[index], WireJson),
                JsonSerializer.Serialize(currentViews[index] with { StateHash = legacyViews[index].StateHash }, WireJson));
    }

    [Fact]
    public void CauseSequenceIsAnOptionalWirePropertyAndDoesNotAlterLegacyEvents()
    {
        // 战报分组键必须是"可选、缺席即不序列化"的线缆事实：旧事件（包括回放与准备期）逐字不变。
        var property = typeof(L12ActionEvent).GetProperty(nameof(L12ActionEvent.CauseSequence))!;
        Assert.Equal(typeof(long?), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        var legacy = new L12ActionEvent(1, "play", 0, "打出", []);
        Assert.DoesNotContain("causeSequence", JsonSerializer.Serialize(legacy, WireJson));
        var withCause = legacy with { CauseSequence = 7 };
        Assert.Contains("\"causeSequence\":7", JsonSerializer.Serialize(withCause, WireJson));
    }

    [Fact]
    public void DepartureFactIsAnOptionalWirePropertyAndDoesNotAlterLegacyEvents()
    {
        // EFF-06：离场原因必须是"可选、缺席即不序列化"的线缆事实，而不是对文本的推断。
        // 这条守卫只钉契约形状，不重跑规则：旧的 leave 事件序列化结果必须逐字不变。
        var property = typeof(L12ActionEvent).GetProperty(nameof(L12ActionEvent.PlayerDeparture))!;
        Assert.Equal(typeof(L12PlayerDeparture), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        Assert.Equal(new[] { "Cause", "Code", "Zone" },
            typeof(L12PlayerDeparture).GetProperties().Select(item => item.Name).Order(StringComparer.Ordinal));
        var legacy = new L12ActionEvent(1, "leave", 0, "甲阵亡（等待触发完成后进入墓地）", []);
        Assert.DoesNotContain("playerDeparture", JsonSerializer.Serialize(legacy, WireJson));
        var withFact = legacy with { PlayerDeparture = new L12PlayerDeparture("defeat", "graveyard", "combat") };
        var json = JsonSerializer.Serialize(withFact, WireJson);
        Assert.Contains("\"playerDeparture\":{\"code\":\"defeat\",\"zone\":\"graveyard\",\"cause\":\"combat\"}", json);
    }

    private static L12GameEngine CreateBeforeLibraryReturnEngine()
    {
        var current = CreateBeforeTroopsAbsorptionEngine();
        var checkpoint = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        Assert.True(checkpoint.Remove(nameof(L12GameState.LibraryReturnFactsProtocolEnabled)));
        return L12GameEngine.RestoreCheckpoint(Catalog, checkpoint.ToJsonString(), current.RandomState!.Value,
            current.CardFactSignalSequence, current.AutoPassEmptyResponses, current.ConcealHiddenResponseAvailability);
    }

    private static L12GameEngine CreateBeforeTroopsAbsorptionEngine()
    {
        var current = CreateEngine();
        var checkpoint = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        checkpoint.Remove(nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled));
        Assert.True(checkpoint.Remove(nameof(L12GameState.TachibanaDeathFieldCostProtocolEnabled)));
        return L12GameEngine.RestoreCheckpoint(Catalog, checkpoint.ToJsonString(), current.RandomState!.Value,
            current.CardFactSignalSequence, current.AutoPassEmptyResponses, current.ConcealHiddenResponseAvailability);
    }

    [Fact]
    public void TroopsAbsorptionIsAnExplicitOptionalFlagAndDoesNotReinterpretLegacyV2()
    {
        var legacy = CreateBeforeTroopsAbsorptionEngine();
        Assert.False(legacy.State.TimedTroopsReductionAbsorptionProtocolEnabled);
        Assert.DoesNotContain(nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled), legacy.SerializeFullState());
        var property = typeof(L12GameState).GetProperty(nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled))!;
        Assert.Equal(typeof(bool), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        var optedIn = JsonNode.Parse(legacy.SerializeFullState())!.AsObject();
        optedIn[nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled)] = true;
        var current = L12GameEngine.RestoreCheckpoint(Catalog, optedIn.ToJsonString(), legacy.RandomState!.Value,
            legacy.CardFactSignalSequence, legacy.AutoPassEmptyResponses, legacy.ConcealHiddenResponseAvailability);
        Assert.True(current.State.TimedTroopsReductionAbsorptionProtocolEnabled);
        var actual = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        Assert.True(actual.Remove(nameof(L12GameState.TimedTroopsReductionAbsorptionProtocolEnabled)));
        Assert.Equal(legacy.SerializeFullState(), actual.ToJsonString());
        var currentViews = new[] { current.SnapshotFor(0), current.SnapshotFor(1), current.SnapshotForSpectator(), current.SnapshotForReferee() };
        var legacyViews = new[] { legacy.SnapshotFor(0), legacy.SnapshotFor(1), legacy.SnapshotForSpectator(), legacy.SnapshotForReferee() };
        for (var index = 0; index < currentViews.Length; index++)
            Assert.Equal(JsonSerializer.Serialize(legacyViews[index], WireJson),
                JsonSerializer.Serialize(currentViews[index] with { StateHash = legacyViews[index].StateHash }, WireJson));
        Assert.NotEqual(legacy.ComputeStateHash(), current.ComputeStateHash());
        Assert.False(L12GameEngine.RestoreCheckpoint(Catalog, legacy.SerializeFullState(), legacy.RandomState!.Value,
            legacy.CardFactSignalSequence).State.TimedTroopsReductionAbsorptionProtocolEnabled);
    }

    private static L12GameEngine CreatePriorProtocolEngine()
    {
        var current = CreateEngine();
        var checkpoint = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        foreach (var name in LifecycleCapabilityNames)
        {
            Assert.True(checkpoint[name]!.GetValue<bool>());
            Assert.True(checkpoint.Remove(name));
        }
        return L12GameEngine.RestoreCheckpoint(Catalog, checkpoint.ToJsonString(),
            current.RandomState!.Value, current.CardFactSignalSequence,
            current.AutoPassEmptyResponses, current.ConcealHiddenResponseAvailability);
    }

    private static void AssertProtocolEraDifferenceOnly(L12GameEngine current, L12GameEngine prior)
    {
        var checkpoint = JsonNode.Parse(current.SerializeFullState())!.AsObject();
        var priorCheckpoint = JsonNode.Parse(prior.SerializeFullState())!.AsObject();
        foreach (var name in LifecycleCapabilityNames)
        {
            Assert.True(checkpoint[name]!.GetValue<bool>());
            Assert.True(checkpoint.Remove(name));
            Assert.False(priorCheckpoint.ContainsKey(name));
        }
        Assert.Equal(priorCheckpoint.ToJsonString(), checkpoint.ToJsonString());
        var currentViews = new[] { current.SnapshotFor(0), current.SnapshotFor(1),
            current.SnapshotForSpectator(), current.SnapshotForReferee() };
        var priorViews = new[] { prior.SnapshotFor(0), prior.SnapshotFor(1),
            prior.SnapshotForSpectator(), prior.SnapshotForReferee() };
        for (var index = 0; index < currentViews.Length; index++)
        {
            Assert.Equal(current.ComputeStateHash(), currentViews[index].StateHash);
            Assert.Equal(prior.ComputeStateHash(), priorViews[index].StateHash);
            Assert.NotEqual(priorViews[index].StateHash, currentViews[index].StateHash);
            Assert.Equal(JsonSerializer.Serialize(priorViews[index], WireJson),
                JsonSerializer.Serialize(currentViews[index] with { StateHash = priorViews[index].StateHash }, WireJson));
        }
    }

    [Fact]
    public void CheckpointRestoreKeepsTheSameStateEventsAndRecipientProjections()
    {
        var game = CreateEngine();
        CompleteMulligan(game);
        var randomState = Assert.IsType<L12RandomState>(game.RandomState);
        var restored = L12GameEngine.RestoreCheckpoint(Catalog, game.SerializeFullState(), randomState,
            game.CardFactSignalSequence, game.AutoPassEmptyResponses, game.ConcealHiddenResponseAvailability);

        Assert.Equal(Sha256(game.SerializeFullState()), Sha256(restored.SerializeFullState()));
        Assert.Equal(SnapshotHash(game.SnapshotFor(0)), SnapshotHash(restored.SnapshotFor(0)));
        Assert.Equal(SnapshotHash(game.SnapshotFor(1)), SnapshotHash(restored.SnapshotFor(1)));
        Assert.Equal(SnapshotHash(game.SnapshotForSpectator()), SnapshotHash(restored.SnapshotForSpectator()));
        Assert.Equal(SnapshotHash(game.SnapshotForReferee()), SnapshotHash(restored.SnapshotForReferee()));
        Assert.Equal(game.State.EventSequence, restored.State.EventSequence);
        Assert.Equal(game.State.Events.Select(item => item.Sequence), restored.State.Events.Select(item => item.Sequence));
    }

    [Fact]
    public void RecipientProjectionKeepsPlayerAndPublicHandsPrivateWhileRefereeSeesBoth()
    {
        var game = CreateEngine();
        var privateInstanceId = Assert.Single(game.State.Players[0].Hand.Take(1)).InstanceId;

        Assert.Contains(privateInstanceId, JsonSerializer.Serialize(game.SnapshotFor(0), WireJson), StringComparison.Ordinal);
        Assert.DoesNotContain(privateInstanceId, JsonSerializer.Serialize(game.SnapshotFor(1), WireJson), StringComparison.Ordinal);
        Assert.DoesNotContain(privateInstanceId, JsonSerializer.Serialize(game.SnapshotForSpectator(), WireJson), StringComparison.Ordinal);
        Assert.Contains(privateInstanceId, JsonSerializer.Serialize(game.SnapshotForReferee(), WireJson), StringComparison.Ordinal);
        Assert.Contains(privateInstanceId, JsonSerializer.Serialize(game.SnapshotForGm(0), WireJson), StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectionAndPersistenceReadOrderKeepsTheSameAuthoritativeResult()
    {
        var projectionFirst = CreateEngine();
        var persistenceFirst = CreateEngine();

        var projectionFirstPlayer = SnapshotHash(projectionFirst.SnapshotFor(0));
        var projectionFirstSpectator = SnapshotHash(projectionFirst.SnapshotForSpectator());
        var projectionFirstHash = projectionFirst.ComputeStateHash();
        var projectionFirstState = projectionFirst.SerializeFullState();

        var persistenceFirstState = persistenceFirst.SerializeFullState();
        var persistenceFirstHash = persistenceFirst.ComputeStateHash();
        var persistenceFirstSpectator = SnapshotHash(persistenceFirst.SnapshotForSpectator());
        var persistenceFirstPlayer = SnapshotHash(persistenceFirst.SnapshotFor(0));

        Assert.Equal(Sha256(projectionFirstState), Sha256(persistenceFirstState));
        Assert.Equal(projectionFirstHash, persistenceFirstHash);
        Assert.Equal(projectionFirstPlayer, persistenceFirstPlayer);
        Assert.Equal(projectionFirstSpectator, persistenceFirstSpectator);
        Assert.Equal(projectionFirst.State.Revision, persistenceFirst.State.Revision);
        Assert.Equal(projectionFirst.State.EventSequence, persistenceFirst.State.EventSequence);
        Assert.Equal(
            projectionFirst.State.Events.Select(item => (item.Sequence, item.Type, item.Text)),
            persistenceFirst.State.Events.Select(item => (item.Sequence, item.Type, item.Text)));
    }

    private static ContractManifest Capture(L12GameEngine game)
    {
        var initialState = Sha256(game.SerializeFullState());
        var player0 = PriorPlacementRowsSnapshotHash(game.SnapshotFor(0));
        var player1 = PriorPlacementRowsSnapshotHash(game.SnapshotFor(1));
        var spectator = PriorPlacementRowsSnapshotHash(game.SnapshotForSpectator());
        var referee = PriorPlacementRowsSnapshotHash(game.SnapshotForReferee());
        CompleteMulligan(game);
        return new ContractManifest(
            1,
            KernelPortSurfaceHash(),
            SurfaceHash(typeof(L12Command)),
            SurfaceHash(typeof(L12GameSnapshot)),
            SurfaceHash(typeof(L12Prompt)),
            SurfaceHash(typeof(L12ActionEvent), typeof(L12AuthorityEvent), typeof(CommandResult)),
            AbilityCatalogHash(),
            initialState,
            player0,
            player1,
            spectator,
            referee,
            Sha256(game.SerializeFullState()),
            PriorPlacementRowsSnapshotHash(game.SnapshotFor(0)));
    }

    private static L12GameEngine CreateEngine()
        => new(Catalog, "architecture-p1-fixture", "P1FIXTURE", 20260924,
            ["甲", "乙"], [0, 1], skipPreparation: true, stateFormatVersion: 2);

    private static void CompleteMulligan(L12GameEngine game)
    {
        Assert.True(game.Handle(0, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
        Assert.True(game.Handle(1, new L12Command("mulligan", CardInstanceIds: [])).Accepted);
    }

    private static string SnapshotHash(L12GameSnapshot snapshot)
        => Sha256(JsonSerializer.Serialize(snapshot, WireJson));

    private static string PriorPlacementRowsSnapshotHash(L12GameSnapshot snapshot)
        => SnapshotHash(snapshot with { LegionPlacementRows = null });

    [Fact]
    public void MasterAttackPreviewOnlyAddsAnOptionalActorProjection()
    {
        var property = typeof(L12GameSnapshot).GetProperty(nameof(L12GameSnapshot.MasterAttackPreview))!;
        Assert.Equal(typeof(Dictionary<string, int>), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        var view = CreateEngine().SnapshotFor(0);
        Assert.Null(view.MasterAttackPreview);
        Assert.DoesNotContain("masterAttackPreview", JsonSerializer.Serialize(view, WireJson));
    }

    [Fact]
    public void LegionPlacementRowsPreserveTheOriginalSnapshotProjection()
    {
        var property = typeof(L12GameSnapshot).GetProperty(nameof(L12GameSnapshot.LegionPlacementRows))!;
        Assert.Equal(typeof(int[]), property.PropertyType);
        Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        Assert.Equal("0ee35f1a818c800cfe09f0499e32180ed17ff979e984bb18ba008f94362b96e6",
            SurfaceHash(typeof(L12GameSnapshot)));
        Assert.Equal("a439e59f5f16ad4dca1daa04c557a6253e6a38a304e883254952bb2477722209",
            SurfaceHashCore(true, false, typeof(L12GameSnapshot)));

        var game = CreateEngine();
        var checkpoint = game.SerializeFullState();
        var stateHash = game.ComputeStateHash();
        foreach (var view in new[] { game.SnapshotFor(0), game.SnapshotFor(1),
                     game.SnapshotForSpectator(), game.SnapshotForReferee(), game.SnapshotForGm(0) })
        {
            var current = JsonSerializer.Serialize(view, WireJson);
            var prior = JsonSerializer.Serialize(view with { LegionPlacementRows = null }, WireJson);
            var projected = JsonNode.Parse(current)!.AsObject();
            Assert.Equal(new[] { 0, 1 }, projected["legionPlacementRows"]!.AsArray()
                .Select(row => row!.GetValue<int>()).ToArray());
            Assert.True(projected.Remove("legionPlacementRows"));
            Assert.Equal(prior, projected.ToJsonString(WireJson));
            Assert.DoesNotContain("legionPlacementRows", prior);
            Assert.Equal(stateHash, view.StateHash);
        }
        Assert.Equal(checkpoint, game.SerializeFullState());
        Assert.Equal(stateHash, game.ComputeStateHash());
        Assert.DoesNotContain(nameof(L12GameSnapshot.LegionPlacementRows), checkpoint);
    }

    [Fact]
    public void ReviewedCatalogChangesPreserveAllPriorAbilityIdentities()
    {
        var all = Catalog.AtomicEffects.All.SelectMany(card => card.Abilities).ToArray();
        string[] additions = ["EX02-0001","S03-01M1","S03-01S1","S03-01S2","S03-01S3"];
        Assert.Equal(["EX02-0001","S03-01M1","S03-01M1","S03-01S1","S03-01S2","S03-01S3"],
            all.Where(a => additions.Contains(a.CardId)).Select(a => a.CardId).Order().ToArray());
        var abilities = all.Where(a => !additions.Contains(a.CardId)).ToArray();
        var current = Assert.Single(abilities, ability => ability.AbilityId ==
            "S01-04M2:ability:leave:47290d11c9fa259d");
        Assert.Equal("leave", current.Trigger);
        Assert.Equal("triggered", current.ExecutionModel);
        Assert.Single(current.Atoms, atom => atom.Kind == L12AtomKinds.CompositeFlow);
        Assert.DoesNotContain(abilities, ability => ability.AbilityId ==
            "S01-04M2:ability:leave:4e83a7191108369b");

        // The reviewed source correction adds this master's concrete settlement
        // route. Reconstruct only the previous declarative catalog entry, not an
        // old engine or an executable legacy source identity. Every other entry
        // remains byte-for-byte inside the original full-catalog hash guard.
        var previous = L12AtomicAbilityIdentity.Assign(current.CardId,
            current with { Atoms = current.Atoms.Where(atom => atom.Kind != L12AtomKinds.CompositeFlow).ToArray() },
            current.Sequence);
        Assert.Equal("S01-04M2:ability:leave:4e83a7191108369b", previous.AbilityId);
        var pingyang = Assert.Single(abilities, ability => ability.CardId == "S02-0103" && ability.Trigger == "enter");
        var pingyangPrevious = L12AtomicAbilityIdentity.Assign(
            pingyang.CardId,
            pingyang with
            {
                Text = pingyang.Text.Replace(
                    "主宰或由我方主宰变成的军团",
                    "主宰",
                    StringComparison.Ordinal),
            },
            pingyang.Sequence);
        var previousReviewedAbilities = abilities.Select(ability =>
            ability == current ? previous : ability == pingyang ? pingyangPrevious : ability);
        Assert.Equal("68028c235540647c58ca4a24ef762ed8fbbdbc8dfaa6b94a2e27058d443e997d",
            AbilityCatalogHash(previousReviewedAbilities));
        Assert.Equal("53551651f55f287ae0158beaa9eb9dabb9a7afa41368ba718512a751d1e72568",
            AbilityCatalogHash(abilities));
    }

    // 已审阅的「可加性事件表面」差异：新增可选事件字段（CauseSequence）会改变事件表面与包含事件的投影哈希，
    // 但不改变任何能力语义。机制与 WithReviewedAbilityCatalogRoutes 一致——两个历史夹具都保留原始值，由本方法
    // 施加经审阅的差异。今后每新增一个可选事件字段，都必须在此登记新旧哈希对，并补一条「旧事件序列化逐字不变」守卫。
    private static readonly Dictionary<string, string> ReviewedAdditiveEventSurface = new(StringComparer.Ordinal)
    {
        // 主夹具 architecture-p1-contracts.json
        // 2026-12-07 回合开始合并为 turn-begin：事件表面与两条 postCommand 投影随事件构成变化。
        ["352e9e7f294f30f64d623eee218377040dd1bf23f739186002c5bdb32b500096"] =
            "54a6e0346b8cbaeb7f738a7f9f04627f8d2d1892176e18a12da47ab9f51807e8",
        ["cc4fc75f9fa9c3e1aa9c317a7d162481a385c15d49f887ad83602d2d144ef634"] =
            "ee2268de1b5873635da7b256b98aa638b05dccb31d714ae50681644b5ff9a737",
        ["e797272c21a91c809b193b5715942b1ef66c27e6d39f4d98cc7189b8970d0294"] =
            "9d03e098c3b38dc673ce5a95b24666a36adfa534aad6408734a24ad49928afc7",
        // 夹具 architecture-p1-contracts-prior-owner-protocols.json（较早协议时代）
        ["83cab194bff237608131c6d355163cbe0bb07a7adf6759a889465c424d47bd34"] =
            "67d8a630c1f4c479a500d2a068488a619b78c107370c07cfc9f81c639ac86356",
        ["f1432812a94bf990240f3a767125a516b29b9ffe497138f3d52d2ba1a216ec92"] =
            "c5819679ba4527dc4608f59cb8e2a1c38774d93f813cc05b98ada9f313f0193f",
    };

    private static string ReviewedSurface(string hash)
        => ReviewedAdditiveEventSurface.TryGetValue(hash, out var reviewed) ? reviewed : hash;

    private static ContractManifest WithReviewedAdditiveEventSurface(ContractManifest previous)
    {
        // 未登记的值必须原样保留：夹具里没有出现在上面映射表中的哈希，说明该表面不受本次可加性变更影响。
        var reviewed = previous with
        {
            EventSurfaceSha256 = ReviewedSurface(previous.EventSurfaceSha256),
            PostCommandStateSha256 = ReviewedSurface(previous.PostCommandStateSha256),
            PostCommandPlayer0Sha256 = ReviewedSurface(previous.PostCommandPlayer0Sha256),
        };
        Assert.Equal(previous.Schema, reviewed.Schema);
        return reviewed;
    }
    private static ContractManifest WithReviewedAbilityCatalogRoutes(ContractManifest previous)
    {
        Assert.Equal("68028c235540647c58ca4a24ef762ed8fbbdbc8dfaa6b94a2e27058d443e997d",
            previous.AbilityCatalogSha256);
        // Preserve both historical fixture files and every non-catalog field.
        // The dedicated test above proves the exact reviewed ability additions.
        return previous with
        {
            AbilityCatalogSha256 = "58eb57aa5371cca05b6824d04c5f22dfac7fe87d69bbefdcf5fdafd920b4042a",
        };
    }

    [Fact]
    public void FinalBattleReportExtendsOnlyThePlayerResultAndPreservesEarlierWireBytes()
    {
        // Keep the original and placement-only manifests intact. Freeze the two new
        // fields against the original surface, and both nested record shapes.
        Assert.Equal("7966fe8b808319ea462c4b6f5ab60abaef517ddd58288e9b4e75ce6eeeb92792",
            SurfaceHashCore(false, true, typeof(L12GameSnapshot)));
        Assert.Equal("88e1d40814498c2b1815c83754ff60352a0c5a5613100c9cad0afec64e345177",
            SurfaceHash(typeof(L12ReportRound), typeof(L12RoundSide)));
        foreach (var (name, type) in new[] {
            (nameof(L12GameSnapshot.BattleReport), typeof(L12ReportRound[])),
            (nameof(L12GameSnapshot.BattleDurationSeconds), typeof(int?)) })
        {
            var property = typeof(L12GameSnapshot).GetProperty(name)!;
            Assert.Equal(type, property.PropertyType);
            Assert.Equal(System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                property.GetCustomAttribute<System.Text.Json.Serialization.JsonIgnoreAttribute>()!.Condition);
        }

        static void AssertNoReport(L12GameSnapshot view)
        {
            var json = JsonNode.Parse(JsonSerializer.Serialize(view, WireJson))!.AsObject();
            Assert.False(json.ContainsKey("battleReport"));
            Assert.False(json.ContainsKey("battleDurationSeconds"));
        }

        var game = CreateEngine();
        CompleteMulligan(game);
        AssertNoReport(game.SnapshotFor(0));
        AssertNoReport(game.SnapshotFor(1));
        Assert.True(game.Handle(1, new L12Command("surrender")).Accepted);
        var checkpoint = game.SerializeFullState();
        var hash = game.ComputeStateHash();
        AssertNoReport(game.SnapshotForSpectator());
        AssertNoReport(game.SnapshotForReferee());
        AssertNoReport(L12KernelProjection.ForDirector(game));
        foreach (var player in new[] { 0, 1 })
        {
            var view = game.SnapshotFor(player);
            Assert.NotEmpty(view.BattleReport!);
            // Duration is added by the room, never by the authoritative engine.
            Assert.Null(view.BattleDurationSeconds);
            var json = JsonNode.Parse(JsonSerializer.Serialize(view with { BattleDurationSeconds = 45 }, WireJson))!.AsObject();
            Assert.Equal(45, json["battleDurationSeconds"]!.GetValue<int>());
            Assert.Equal(2, json["battleReport"]![0]!["sides"]!.AsArray().Count);
            Assert.True(json.Remove("battleReport"));
            Assert.True(json.Remove("battleDurationSeconds"));
            Assert.Equal(JsonSerializer.Serialize(view with { BattleReport = null }, WireJson), json.ToJsonString(WireJson));
            Assert.Equal(hash, view.StateHash);
        }
        Assert.Equal(checkpoint, game.SerializeFullState());
        Assert.Equal(hash, game.ComputeStateHash());
    }

    private static string AbilityCatalogHash()
        => AbilityCatalogHash(Catalog.AtomicEffects.All.SelectMany(card => card.Abilities));

    private static string AbilityCatalogHash(IEnumerable<L12AtomicAbility> abilities)
    {
        var canonical = abilities
            .OrderBy(ability => ability.AbilityId, StringComparer.Ordinal)
            .Select(ability => string.Join('|',
                ability.CardId,
                ability.AbilityId,
                ability.StructureHash,
                ability.Trigger,
                ability.ExecutionModel,
                string.Join(',', ability.Atoms.OrderBy(atom => atom.Order)
                    .Select(atom => $"{atom.Order}:{atom.Kind}:{atom.Stage}:{atom.RuntimeExecutable}")),
                string.Join(',', ability.Presentations.OrderBy(scene => scene.SceneId, StringComparer.Ordinal)
                    .Select(scene => scene.SceneId))));
        return Sha256(string.Join('\n', canonical));
    }

    private static string SurfaceHash(params Type[] types)
        => SurfaceHashCore(false, false, types);

    private static string SurfaceHashCore(bool includeLegionPlacementRows, bool includeBattleReport, params Type[] types)
    {
        var canonical = types.OrderBy(type => type.FullName, StringComparer.Ordinal)
            .SelectMany(type => type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                // Exact additive surface is asserted above; do not rebase prior golden hashes.
                .Where(property => type != typeof(L12ActionEvent) || property.Name != nameof(L12ActionEvent.PlayerLibraryReturn))
                .Where(property => type != typeof(L12GameSnapshot) || property.Name != nameof(L12GameSnapshot.MasterAttackPreview))
                .Where(property => includeLegionPlacementRows || type != typeof(L12GameSnapshot)
                    || property.Name != nameof(L12GameSnapshot.LegionPlacementRows))
                .Where(property => includeBattleReport || type != typeof(L12GameSnapshot)
                    || property.Name is not (nameof(L12GameSnapshot.BattleReport) or nameof(L12GameSnapshot.BattleDurationSeconds)))
                .OrderBy(property => property.Name, StringComparer.Ordinal)
                .Select(property => $"{type.FullName}|{property.Name}|{CanonicalType(property.PropertyType)}|"
                    + $"read:{property.GetMethod is not null}|write:{property.SetMethod is not null}"));
        return Sha256(string.Join('\n', canonical));
    }

    private static string KernelPortSurfaceHash()
    {
        var methods = typeof(L12GameEngine).GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .Where(method => !method.IsSpecialName)
            .OrderBy(method => method.Name, StringComparer.Ordinal)
            .ThenBy(method => method.GetParameters().Length)
            .Select(method => $"method|{method.Name}|{CanonicalType(method.ReturnType)}|"
                + string.Join(',', method.GetParameters().Select(parameter => CanonicalType(parameter.ParameterType))));
        var properties = typeof(L12GameEngine).GetProperties(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly)
            .OrderBy(property => property.Name, StringComparer.Ordinal)
            .Select(property => $"property|{property.Name}|{CanonicalType(property.PropertyType)}|"
                + $"read:{property.GetMethod is not null}|write:{property.SetMethod is not null}");
        var constructors = typeof(L12GameEngine).GetConstructors(BindingFlags.Instance | BindingFlags.Public)
            .OrderBy(constructor => constructor.GetParameters().Length)
            .Select(constructor => "constructor|" + string.Join(',', constructor.GetParameters()
                .Select(parameter => CanonicalType(parameter.ParameterType))));
        return Sha256(string.Join('\n', methods.Concat(properties).Concat(constructors)));
    }

    private static string CanonicalType(Type type)
    {
        if (type.IsArray) return $"{CanonicalType(type.GetElementType()!)}[]";
        if (!type.IsGenericType) return type.FullName ?? type.Name;
        var name = type.GetGenericTypeDefinition().FullName?.Split('`')[0] ?? type.Name.Split('`')[0];
        return $"{name}<{string.Join(',', type.GetGenericArguments().Select(CanonicalType))}>";
    }

    private static string Sha256(string value)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();

    private sealed record ContractManifest(
        int Schema,
        string KernelPortSurfaceSha256,
        string CommandSurfaceSha256,
        string SnapshotSurfaceSha256,
        string PromptSurfaceSha256,
        string EventSurfaceSha256,
        string AbilityCatalogSha256,
        string InitialStateSha256,
        string Player0SnapshotSha256,
        string Player1SnapshotSha256,
        string SpectatorSnapshotSha256,
        string RefereeSnapshotSha256,
        string PostCommandStateSha256,
        string PostCommandPlayer0Sha256);
}
