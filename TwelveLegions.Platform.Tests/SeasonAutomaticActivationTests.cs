using Microsoft.Data.Sqlite;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using TwelveLegions.Server;
using Xunit;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed partial class SeasonAutomaticActivationTests
{
    [Fact]
    public async Task SeasonEndEntersDurableDrainingAndFinalizesWithoutNextSeason()
    {
        var root = TempRoot();
        var path = Path.Combine(root, "platform.json");
        try
        {
            var endsAt = new DateTimeOffset(2026, 10, 1, 16, 0, 0, TimeSpan.Zero);
            var (store, admin, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            Assert.Equal(endsAt, store.NextSeasonActivationWakeAt(endsAt.AddHours(-1),
                TimeSpan.FromSeconds(1)));
            Assert.Null(store.RankedEntryBlock("account", endsAt.AddTicks(-1)));
            Assert.Contains("赛季正在切换", store.RankedEntryBlock("account", endsAt));
            Assert.Equal("active", store.SeasonCatalog(admin, endsAt.AddTicks(-1)).Current.FinalizationStatus);
            Assert.Equal("draining", store.SeasonCatalog(admin, endsAt).Current.FinalizationStatus);

            var restartedStore = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"), () => endsAt);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, restartedStore, () => endsAt);
            await using var server = new L12WebSocketServer(rooms, recorder, restartedStore, catalog,
                seasonActivationUtcNow: () => endsAt);

            Assert.True(await server.RunSeasonFinalizationOnceAsync(endsAt));
            var finalized = restartedStore.SeasonCatalog(admin, endsAt);
            Assert.Equal("finalized", finalized.Current.FinalizationStatus);
            Assert.Equal(endsAt, finalized.Current.FinalizedAt);
            Assert.Null(finalized.Next);
            Assert.Empty(finalized.Archives);
            Assert.Contains("赛季正在切换", restartedStore.RankedEntryBlock("account", endsAt.AddHours(8)));
            Assert.False(await server.RunSeasonFinalizationOnceAsync(endsAt.AddHours(8)));

            var reopened = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            Assert.Equal("finalized", reopened.SeasonCatalog(admin, endsAt.AddHours(8)).Current.FinalizationStatus);
            Assert.False(reopened.TryClaimDueSeasonFinalization("restart", endsAt.AddHours(8),
                TimeSpan.FromMinutes(1)) is not null);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task CoordinatorWakesAtDeadlineAndFinalizesAsSoonAsStartedRankedMatchEnds()
    {
        var root = TempRoot();
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var endsAt = DateTimeOffset.UtcNow.AddSeconds(2);
            var (store, admin, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            var first = store.Register("排空唤醒甲", "Password123!").Account!;
            var second = store.Register("排空唤醒乙", "Password123!").Account!;
            store.SelectRankedFaction(first.Id, "order");
            store.SelectRankedFaction(second.Id, "chaos");

            recorder = new MatchRecorder(Path.Combine(root, "matches.db"),
                () => DateTimeOffset.UtcNow);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => DateTimeOffset.UtcNow);
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            await rooms.ConnectAsync(firstSession, first.Id, first.Username);
            await rooms.ConnectAsync(secondSession, second.Id, second.Username);
            await rooms.JoinMatchmakingAsync(firstSession, "ranked", null);
            var started = await rooms.JoinMatchmakingAsync(secondSession, "ranked", null);
            Assert.Contains(started, message => MessageType(message.Payload) == "gameState");
            Assert.Equal(1, await recorder.CountActiveRankedRuntimesAsync());

            server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => DateTimeOffset.UtcNow);
            await server.StartAsync(0);
            await WaitUntilAsync(() => store.SeasonCatalog(admin).Current.FinalizationStatus == "draining",
                TimeSpan.FromSeconds(8), "协调器未在 EndsAt 到点后进入 draining");
            Assert.Null(store.SeasonCatalog(admin).Current.FinalizedAt);
            Assert.Contains("赛季正在切换", store.RankedEntryBlock(first.Id,
                DateTimeOffset.UtcNow));

            using var surrender = JsonDocument.Parse("{\"type\":\"surrender\"}");
            var endedAt = DateTimeOffset.UtcNow;
            var finished = await rooms.HandleActionAsync(firstSession, surrender.RootElement);
            Assert.Contains(finished, message => MessageType(message.Payload) == "gameState");
            await WaitUntilAsync(() => store.SeasonCatalog(admin).Current.FinalizedAt is not null,
                TimeSpan.FromSeconds(8), "存量排位终局后协调器未自动结算");

            var finalized = store.SeasonCatalog(admin).Current;
            Assert.Equal("finalized", finalized.FinalizationStatus);
            Assert.True(finalized.FinalizedAt >= endsAt);
            Assert.True(finalized.FinalizedAt <= endedAt.AddSeconds(3));
            Assert.Single(store.AdminAudit(category: "operations")
                .Where(item => item.Action == "season-finalize"));
        }
        finally
        {
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Cleanup(root);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CoordinatorRestartAfterDeadlineFinalizesWithoutDraftOrExternalSignal(bool failInitialWake)
    {
        var root = TempRoot();
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var endsAt = DateTimeOffset.UtcNow.AddMinutes(-10);
            var (initial, admin, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            Assert.Equal("draining", initial.SeasonCatalog(admin).Current.FinalizationStatus);

            var restarted = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            recorder = new MatchRecorder(Path.Combine(root, "matches.db"),
                () => DateTimeOffset.UtcNow);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, restarted,
                () => DateTimeOffset.UtcNow);
            var attempts = 0;
            server = new L12WebSocketServer(rooms, recorder, restarted, catalog,
                seasonActivationUtcNow: () => failInitialWake && Interlocked.Increment(ref attempts) == 1
                    ? throw new IOException("injected failure before wake calculation")
                    : DateTimeOffset.UtcNow);
            await server.StartAsync(0);

            await WaitUntilAsync(() => restarted.SeasonCatalog(admin).Current.FinalizedAt is not null,
                TimeSpan.FromSeconds(5), "跨过 EndsAt 重启后未自动补结算");
            Assert.Equal("finalized", restarted.SeasonCatalog(admin).Current.FinalizationStatus);
            Assert.Single(restarted.AdminAudit(category: "operations")
                .Where(item => item.Action == "season-finalize"));
        }
        finally
        {
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Cleanup(root);
        }
    }

    [Fact]
    public void ShanghaiAndUtcBoundaryAreTheSameFinalizationInstantAndClaimsAreSingleOwner()
    {
        var root = TempRoot();
        try
        {
            var utc = new DateTimeOffset(2026, 10, 1, 16, 0, 0, TimeSpan.Zero);
            var shanghai = new DateTimeOffset(2026, 10, 2, 0, 0, 0, TimeSpan.FromHours(8));
            var (store, admin, _) = PrepareEndingStore(root, shanghai, removeDraft: false);
            Assert.Equal(utc, store.SeasonCatalog(admin).Current.EndsAt);
            Assert.False(store.IsRankedSeasonCutoverFenced(utc.AddTicks(-1)));
            Assert.True(store.IsRankedSeasonCutoverFenced(shanghai));

            var claims = new L12SeasonFinalizationClaim?[32];
            Parallel.For(0, claims.Length, index => claims[index] =
                store.TryClaimDueSeasonFinalization($"worker-{index}", utc, TimeSpan.FromMinutes(1)));
            Assert.Single(claims.Where(claim => claim is not null));
            Assert.Equal("draining", store.SeasonCatalog(admin, utc).Current.FinalizationStatus);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task IndependentStoreInstancesCannotClaimTheSameSeasonFinalization()
    {
        var root = TempRoot();
        try
        {
            var endsAt = new DateTimeOffset(2026, 10, 1, 16, 0, 0, TimeSpan.Zero);
            var (firstStore, _, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            var secondStore = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);

            using var barrier = new Barrier(2);
            var claims = await Task.WhenAll(
                Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    return firstStore.TryClaimDueSeasonFinalization("instance-a", endsAt,
                        TimeSpan.FromMinutes(1));
                }),
                Task.Run(() =>
                {
                    barrier.SignalAndWait();
                    return secondStore.TryClaimDueSeasonFinalization("instance-b", endsAt,
                        TimeSpan.FromMinutes(1));
                }));

            Assert.Single(claims.Where(claim => claim is not null));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void ExpiredLeaseCanBeTakenOverAndTheOldOwnerCannotCommit()
    {
        var root = TempRoot();
        try
        {
            var endsAt = new DateTimeOffset(2026, 10, 1, 16, 0, 0, TimeSpan.Zero);
            var (firstStore, admin, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            var secondStore = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            var firstClaim = firstStore.TryClaimDueSeasonFinalization("instance-a", endsAt,
                TimeSpan.FromMinutes(1))!;
            Assert.Null(secondStore.TryClaimDueSeasonFinalization("instance-b",
                endsAt.AddSeconds(59), TimeSpan.FromMinutes(1)));

            var takeoverAt = endsAt.AddMinutes(1);
            var secondClaim = secondStore.TryClaimDueSeasonFinalization("instance-b", takeoverAt,
                TimeSpan.FromMinutes(1))!;
            var readiness = new L12RankedSeasonCutoverReadiness(firstClaim.SeasonId, 0, 0, 0, 0);
            var stale = Assert.Throws<L12OperationsConfigException>(() =>
                firstStore.FinalizeClaimedRankedSeason(admin, firstClaim, readiness, takeoverAt,
                    Context("stale-owner")));
            Assert.Equal("season_finalization_claim_stale", stale.Code);

            secondStore.FinalizeClaimedRankedSeason(admin, secondClaim, readiness,
                takeoverAt.AddSeconds(1), Context("takeover-owner"));
            Assert.Null(firstStore.TryClaimDueSeasonFinalization("instance-a",
                takeoverAt.AddHours(1), TimeSpan.FromMinutes(1)));
            var reopened = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            Assert.Equal("finalized", reopened.SeasonCatalog(admin, takeoverAt.AddHours(1))
                .Current.FinalizationStatus);
            Assert.Single(reopened.AdminAudit(category: "operations").Where(item =>
                item.Action == "season-finalize" && item.CorrelationId == "takeover-owner"));
            Assert.Null(reopened.TryClaimDueSeasonFinalization("instance-c",
                takeoverAt.AddHours(1), TimeSpan.FromMinutes(1)));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void FinalizationCrashRollsBackFactsAndStaleOrdinaryWriteCannotEraseRecovery()
    {
        var root = TempRoot();
        try
        {
            var endsAt = new DateTimeOffset(2026, 10, 1, 16, 0, 0, TimeSpan.Zero);
            var (coordinator, admin, catalog) = PrepareEndingStore(root, endsAt, removeDraft: true);
            var staleOrdinaryWriter = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            var firstClaim = coordinator.TryClaimDueSeasonFinalization("crashing", endsAt,
                TimeSpan.FromMinutes(1))!;
            var readiness = new L12RankedSeasonCutoverReadiness(firstClaim.SeasonId, 0, 0, 0, 0);
            // The ordinary writer predates the claim; it must refresh rather than
            // overwrite claim state, then an explicitly retried registration succeeds.
            Assert.Throws<L12PlatformStorageConflictException>(() =>
                staleOrdinaryWriter.Register("结算前普通写", "Password123!"));
            Assert.True(staleOrdinaryWriter.Register("结算前普通写", "Password123!").Success);
            coordinator.StorageFailureInjector = stage =>
            {
                if (stage == "after-season-finalization-complete-marker")
                    throw new IOException("simulated crash before commit");
            };
            Assert.Throws<L12PlatformStorageUnavailableException>(() =>
                coordinator.FinalizeClaimedRankedSeason(admin, firstClaim, readiness,
                    endsAt.AddSeconds(1), Context("crash-before-commit")));
            coordinator.StorageFailureInjector = null;

            var afterCrash = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            Assert.Equal("draining", afterCrash.SeasonCatalog(admin, endsAt.AddSeconds(1))
                .Current.FinalizationStatus);
            Assert.Empty(afterCrash.AdminAudit(category: "operations")
                .Where(item => item.Action == "season-finalize"));

            var retryAt = endsAt.AddMinutes(1);
            var retryClaim = afterCrash.TryClaimDueSeasonFinalization("recovery", retryAt,
                TimeSpan.FromMinutes(1))!;
            afterCrash.FinalizeClaimedRankedSeason(admin, retryClaim, readiness,
                retryAt.AddSeconds(1), Context("recovery-commit"));
            Assert.Equal("finalized", afterCrash.SeasonCatalog(admin, retryAt.AddSeconds(1))
                .Current.FinalizationStatus);
            var completedRevision = afterCrash.StorageStatus().StorageRevision;
            Assert.True(afterCrash.Login("结算前普通写", "Password123!").Success);

            using (var connection = new SqliteConnection(
                       new SqliteConnectionStringBuilder { DataSource = afterCrash.TransactionalStoragePath }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = """
                    SELECT status,completed_storage_revision
                    FROM season_finalization_coordination
                    WHERE definition_id=$definition AND season_id=$season;
                    """;
                command.Parameters.AddWithValue("$definition", retryClaim.DefinitionId);
                command.Parameters.AddWithValue("$season", retryClaim.SeasonId);
                using var reader = command.ExecuteReader();
                Assert.True(reader.Read());
                Assert.Equal("finalized", reader.GetString(0));
                Assert.Equal(completedRevision, reader.GetInt64(1));
            }

            var staleWrite = Assert.ThrowsAny<L12PlatformStorageUnavailableException>(() =>
                staleOrdinaryWriter.Register("结算后普通写", "Password123!"));
            Assert.Contains("早于已完成赛季结算版本", staleWrite.Message);
            Assert.True(staleOrdinaryWriter.Register("结算后普通写", "Password123!").Success);
            Assert.Equal("finalized", staleOrdinaryWriter.SeasonCatalog(admin, retryAt.AddHours(1))
                .Current.FinalizationStatus);
            Assert.Single(staleOrdinaryWriter.AdminAudit(category: "operations")
                .Where(item => item.Action == "season-finalize"));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void DrainingWaitsForAuthoritativeReadinessAndActivationDoesNotRepeatFinalSummary()
    {
        var root = TempRoot();
        try
        {
            var endsAt = new DateTimeOffset(2026, 10, 3, 0, 0, 0, TimeSpan.FromHours(8));
            var (store, admin, _) = PrepareEndingStore(root, endsAt, removeDraft: false);
            var first = store.Register("结算等待甲", "Password123!").Account!;
            var second = store.Register("结算等待乙", "Password123!").Account!;
            store.SelectRankedFaction(first.Id, "order");
            store.SelectRankedFaction(second.Id, "chaos");
            var config = store.RankedConfig(admin);
            store.UpdateRankedConfig(admin, config with
                {
                    PlacementMatches = 1,
                    PlacementMaximum = 1,
                    Factions = config.Factions.Select(faction => faction with
                    {
                        Tiers = faction.Tiers.Select((tier, index) => tier with
                            { Minimum = index switch { 0 => 0, 1 => 1, 2 => 50, 3 => 75, _ => 100 } })
                            .ToArray(),
                    }).ToArray(),
                }, "compact finalization ranks", Context("compact-finalization"));
            var firstMaster = config.MasterTitles[0].MasterId;
            var secondMaster = config.MasterTitles.First(item => item.MasterId != firstMaster).MasterId;
            store.SettleRankedMatch("finalize-summary-1", first.Id, second.Id, 0,
                firstMaster, secondMaster);
            store.SettleRankedMatch("finalize-summary-2", first.Id, second.Id, 0,
                firstMaster, secondMaster);
            var finalProfile = store.RankedProfile(first.Id);
            var current = store.SeasonCatalog(admin, endsAt).Current;

            var blockedReadiness = new[]
            {
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 1, 0, 0, 0),
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 1, 0, 0),
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 1, 0),
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 0, 1),
            };
            for (var index = 0; index < blockedReadiness.Length; index++)
            {
                var attemptedAt = endsAt.AddMilliseconds(index);
                var blockedClaim = store.TryClaimDueSeasonFinalization($"worker-{index}", attemptedAt,
                    TimeSpan.FromMinutes(1))!;
                var blocked = Assert.Throws<L12OperationsConfigException>(() =>
                    store.FinalizeClaimedRankedSeason(admin, blockedClaim,
                        blockedReadiness[index], attemptedAt, Context($"blocked-finalization-{index}")));
                Assert.Equal("season_finalization_not_ready", blocked.Code);
                store.RecordSeasonFinalizationWaiting(blockedClaim, attemptedAt,
                    blocked.Code, blocked.Message);
            }
            Assert.Empty(store.RankedOverview(first.Id).History);

            var readyAt = endsAt.AddSeconds(2);
            var readyClaim = store.TryClaimDueSeasonFinalization("worker-b", readyAt,
                TimeSpan.FromMinutes(1))!;
            store.FinalizeClaimedRankedSeason(admin, readyClaim,
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 0, 0), readyAt,
                Context("ready-finalization"));
            var summary = Assert.Single(store.PendingSeasonSummaryNotifications(first.Id));
            Assert.Equal("秩序", summary.Faction);
            Assert.Equal(finalProfile.Faction, summary.Faction);
            Assert.Equal(finalProfile.Tier, summary.RankLabel);
            Assert.Equal(1, summary.FactionRank);
            Assert.Equal(1, summary.OverallRank);
            Assert.Equal(finalProfile.SevenValue, summary.SevenValue);
            Assert.NotNull(summary.FactionTitle);
            Assert.Contains(summary.FactionTitle!, summary.Titles);
            Assert.All(summary.MasterTitles, title => Assert.Contains(title, summary.Titles));
            var finalizedHistory = Assert.Single(store.RankedOverview(first.Id).History);
            Assert.Equal("2026年10月", finalizedHistory.SeasonMonth);
            var publicHistory = store.RankedSeasonHistory();
            Assert.Equal(finalizedHistory.SeasonName, publicHistory.LatestSeasonName);
            foreach (var masterTitle in summary.MasterTitles)
                Assert.Contains(publicHistory.Honors, honor => honor.Title == masterTitle
                    && honor.MasterId == config.MasterTitles.Single(configured =>
                        configured.Title == masterTitle).MasterId);

            var seasonCatalog = store.SeasonCatalog(admin, readyAt);
            var draft = store.UpdateSeasonDraft(admin, seasonCatalog.Next!.DefinitionId,
                new L12SeasonDefinitionDraft("S-after-gap", "空档后赛季", readyAt.AddHours(1),
                    readyAt.AddDays(90), seasonCatalog.Next.Configuration),
                seasonCatalog.Next.Revision, "prepare post-gap season", Context("prepare-post-gap"));
            var latestCurrent = store.SeasonCatalog(admin, readyAt).Current;
            store.ActivateSeason(admin, draft.DefinitionId, latestCurrent.Revision, draft.Revision,
                "activate after finalized gap",
                new L12RankedSeasonCutoverReadiness(latestCurrent.SeasonId, 0, 0, 0, 0),
                Context("activate-post-gap"));
            Assert.Equal("S-after-gap", store.SeasonCatalog(admin).Current.SeasonId);
            Assert.Single(store.PendingSeasonSummaryNotifications(first.Id));
            Assert.Single(store.RankedOverview(first.Id).History);
            Assert.Single(store.AdminAudit(category: "operations")
                .Where(item => item.Action == "season-finalize"));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void BoundaryInstantFencesRankedAdmissionAndConcurrentTriggersHaveOneLease()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);
            var (store, admin, _) = PrepareArmedStore(root, now.AddMinutes(1), now);
            Assert.True(store.Login("Admin", "L12master").Success);
            Assert.Null(store.RankedEntryBlock("any-account", now.AddMinutes(1).AddTicks(-1)));
            Assert.Null(store.TryClaimDueSeasonActivation("early", now.AddMinutes(1).AddTicks(-1),
                TimeSpan.FromMinutes(1)));

            var due = now.AddMinutes(1);
            Assert.Contains("赛季正在切换", store.RankedEntryBlock("any-account", due));
            var claims = new L12SeasonActivationClaim?[32];
            Parallel.For(0, claims.Length, index => claims[index] =
                store.TryClaimDueSeasonActivation($"worker-{index}", due, TimeSpan.FromMinutes(1)));

            var claim = Assert.Single(claims.Where(item => item is not null))!;
            Assert.Equal("executing", store.SeasonCatalog(admin).Next!.ActivationPlan!.Status);
            Assert.Equal(1, claim.Generation);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void RestartKeepsUnexpiredLeaseAndRecoversItOnlyAfterExpiry()
    {
        var root = TempRoot();
        var path = Path.Combine(root, "platform.json");
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 1, 0, 0, TimeSpan.Zero);
            var (store, _, catalog) = PrepareArmedStore(root, now.AddMinutes(1), now);
            var due = now.AddMinutes(1);
            var first = store.TryClaimDueSeasonActivation("worker-a", due, TimeSpan.FromMinutes(2));
            Assert.NotNull(first);

            var reopened = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            Assert.Null(reopened.TryClaimDueSeasonActivation("worker-b", due.AddMinutes(1),
                TimeSpan.FromMinutes(2)));
            var recovered = reopened.TryClaimDueSeasonActivation("worker-b", due.AddMinutes(2),
                TimeSpan.FromMinutes(2));
            Assert.NotNull(recovered);
            Assert.Equal(first!.Generation, recovered!.Generation);
            Assert.Equal(first.IntentKey, recovered.IntentKey);
            Assert.NotEqual(first.LeaseOwner, recovered.LeaseOwner);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void UnrelatedOperationsSectionsDoNotExpireArmedPlanOrClaimedExecution()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 0, 0, TimeSpan.Zero);
            var (store, admin, _) = PrepareArmedStore(root, now.AddMinutes(1), now);
            var armed = store.SeasonCatalog(admin).Next!;
            var editBlocked = Assert.Throws<L12OperationsConfigException>(() =>
                store.UpdateSeasonDraft(admin, armed.DefinitionId,
                    new L12SeasonDefinitionDraft(armed.SeasonId, "不得静默修改", armed.StartsAt,
                        armed.EndsAt, armed.Configuration), armed.Revision, "race edit", Context("race-edit")));
            Assert.Equal("season_activation_armed", editBlocked.Code);

            var room = store.OperationsConfigSection(admin, "room");
            store.ApplyOperationsConfigSection(admin, "room", room.Config with
                {
                    DefaultRoomConfig = room.Config.DefaultRoomConfig! with { Spectating = "friends" },
                }, room.Revision, room.FieldRevisions, "room update while armed", Context("ops-room"));
            var announcements = store.OperationsConfigSection(admin, "announcements");
            store.ApplyOperationsConfigSection(admin, "announcements",
                new L12OperationsSectionPayload(Announcements:
                    [new L12AnnouncementConfig("plan-safe", "预约保持有效", true)]),
                announcements.Revision, new Dictionary<string, long>
                {
                    ["announcements/items/plan-safe"] = 0,
                },
                "announcement update while armed", Context("ops-announcements"));
            var maintenance = store.OperationsConfigSection(admin, "maintenance");
            store.ApplyOperationsConfigSection(admin, "maintenance", maintenance.Config with
                {
                    Maintenance = maintenance.Config.Maintenance! with { Message = "维护说明更新" },
                }, maintenance.Revision, maintenance.FieldRevisions,
                "maintenance update while armed", Context("ops-maintenance"));

            var due = now.AddMinutes(1);
            var claim = store.TryClaimDueSeasonActivation("worker", due, TimeSpan.FromMinutes(1));
            Assert.NotNull(claim);

            var afterClaim = store.OperationsConfigSection(admin, "announcements");
            store.ApplyOperationsConfigSection(admin, "announcements",
                new L12OperationsSectionPayload(Announcements:
                    [new L12AnnouncementConfig("plan-safe", "执行前仍可更新", true)]),
                afterClaim.Revision, afterClaim.FieldRevisions,
                "announcement update after claim", Context("ops-after-claim"));
            var beforeImmediateMaintenance = store.OperationsConfig(admin);
            store.BeginImmediateMaintenance(admin, 2, beforeImmediateMaintenance.Version,
                "immediate maintenance remains independent", Context("immediate-after-claim"));

            var current = store.SeasonCatalog(admin).Current;
            var activated = store.ActivateClaimedSeason(admin, claim!, "activate after unrelated changes",
                new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 0, 0), due.AddSeconds(1),
                Context("activate-after-unrelated"));
            Assert.True(activated.Activated);
            Assert.Equal("S-auto", activated.Current.SeasonId);
            Assert.True(store.OperationsConfig(admin).ImmediateMaintenance!.Enabled);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void SeasonDefinitionAndAuthoritativeGradientChangesExpireArmedPlans()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 10, 0, TimeSpan.Zero);
            var definitionRoot = Path.Combine(root, "definition");
            Directory.CreateDirectory(definitionRoot);
            var (definitionStore, definitionAdmin, _) = PrepareArmedStore(definitionRoot,
                now.AddMinutes(1), now);
            var catalog = definitionStore.SeasonCatalog(definitionAdmin);
            var operationsVersion = definitionStore.OperationsConfig(definitionAdmin).Version;
            var changedCurrent = new L12SeasonDefinitionDraft(catalog.Current.SeasonId,
                $"{catalog.Current.Name}（调整）", catalog.Current.StartsAt, catalog.Current.EndsAt,
                catalog.Current.Configuration);
            var preview = definitionStore.PreviewSeasonDefinition(definitionAdmin,
                catalog.Current.DefinitionId, changedCurrent, catalog.Current.Revision,
                operationsVersion, Context("current-preview"));
            definitionStore.ApplySeasonDefinition(definitionAdmin, catalog.Current.DefinitionId,
                changedCurrent, catalog.Current.Revision, operationsVersion, preview.PreviewToken,
                "change current authority", Context("current-apply"));

            Assert.Null(definitionStore.TryClaimDueSeasonActivation("definition-worker",
                now.AddMinutes(1), TimeSpan.FromMinutes(1)));
            var definitionFailed = definitionStore.SeasonCatalog(definitionAdmin).Next!.ActivationPlan!;
            Assert.Equal("failed", definitionFailed.Status);
            Assert.Equal("season_activation_plan_expired", definitionFailed.LastErrorCode);

            var gradientRoot = Path.Combine(root, "gradient");
            Directory.CreateDirectory(gradientRoot);
            var (gradientStore, gradientAdmin, _) = PrepareArmedStore(gradientRoot,
                now.AddMinutes(1), now);
            var ranked = gradientStore.RankedConfig(gradientAdmin);
            var changedGradient = ranked with
            {
                Factions = ranked.Factions.Select(faction => faction with
                {
                    Tiers = faction.Tiers.Select((tier, index) => index == 0
                        ? tier with { BaseDelta = tier.BaseDelta + 1 }
                        : tier).ToArray(),
                }).ToArray(),
                PendingGradient = null,
            };
            gradientStore.UpdateRankedConfig(gradientAdmin, changedGradient,
                "change authoritative gradient", Context("gradient-change"));

            Assert.Null(gradientStore.TryClaimDueSeasonActivation("gradient-worker",
                now.AddMinutes(1), TimeSpan.FromMinutes(1)));
            var gradientFailed = gradientStore.SeasonCatalog(gradientAdmin).Next!.ActivationPlan!;
            Assert.Equal("failed", gradientFailed.Status);
            Assert.Equal("season_activation_plan_expired", gradientFailed.LastErrorCode);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void IndependentFinalizationDoesNotInvalidateArmedAuthority()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 20, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var (store, admin, _) = PrepareArmedStore(root, due, now, due);
            var activationClaim = store.TryClaimDueSeasonActivation("activation-worker", due,
                TimeSpan.FromMinutes(2));
            Assert.NotNull(activationClaim);
            var current = store.SeasonCatalog(admin, due).Current;
            var readiness = new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 0, 0);
            var finalizationClaim = store.TryClaimDueSeasonFinalization("finalization-worker", due,
                TimeSpan.FromMinutes(1));
            Assert.NotNull(finalizationClaim);
            store.FinalizeClaimedRankedSeason(admin, finalizationClaim!, readiness,
                due.AddSeconds(1), Context("independent-finalization"));

            var activated = store.ActivateClaimedSeason(admin, activationClaim!,
                "activate after independent finalization", readiness, due.AddSeconds(2),
                Context("activate-after-finalization"));
            Assert.True(activated.Activated);
            Assert.Equal("S-auto", activated.Current.SeasonId);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void RestartMigratesLegacyArmedPlanOnlyFromExactOperationsSnapshot()
    {
        var root = TempRoot();
        var path = Path.Combine(root, "platform.json");
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 30, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var (store, admin, catalog) = PrepareArmedStore(root, due, now);
            var announcements = store.OperationsConfigSection(admin, "announcements");
            store.ApplyOperationsConfigSection(admin, "announcements",
                new L12OperationsSectionPayload(Announcements:
                    [new L12AnnouncementConfig("legacy-safe", "旧计划迁移", true)]),
                announcements.Revision, new Dictionary<string, long>
                {
                    ["announcements/items/legacy-safe"] = 0,
                },
                "advance unrelated operations version", Context("legacy-unrelated"));
            RewriteActivationPlan(path, plan =>
            {
                plan.Remove("AuthorityVersion");
                plan.Remove("AuthorityToken");
            });

            var reopened = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            var migrated = reopened.SeasonCatalog(admin).Next!.ActivationPlan!;
            Assert.Equal("armed", migrated.Status);
            Assert.NotNull(reopened.TryClaimDueSeasonActivation("legacy-worker", due,
                TimeSpan.FromMinutes(1)));
            var persistedPlan = ActivationPlan(CommittedSnapshot(path));
            Assert.Equal(1, persistedPlan["AuthorityVersion"]!.GetValue<int>());
            Assert.False(string.IsNullOrWhiteSpace(persistedPlan["AuthorityToken"]!.GetValue<string>()));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void LegacyArmedPlanWithoutExactSnapshotFailsClosed()
    {
        var root = TempRoot();
        var path = Path.Combine(root, "platform.json");
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 40, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var (store, admin, catalog) = PrepareArmedStore(root, due, now);
            var armedVersion = store.SeasonCatalog(admin).Next!.ActivationPlan!.ArmedOperationsVersion;
            var room = store.OperationsConfigSection(admin, "room");
            store.ApplyOperationsConfigSection(admin, "room", room.Config with
                {
                    DefaultRoomConfig = room.Config.DefaultRoomConfig! with { Spectating = "friends" },
                }, room.Revision, room.FieldRevisions,
                "advance operations without armed snapshot", Context("missing-snapshot"));
            RewriteSnapshot(path, data =>
            {
                var plan = ActivationPlan(data);
                plan.Remove("AuthorityVersion");
                plan.Remove("AuthorityToken");
                var history = data["OperationsConfigHistory"]!.AsArray();
                for (var index = history.Count - 1; index >= 0; index--)
                    if (history[index]?["Version"]?.GetValue<long>() == armedVersion)
                        history.RemoveAt(index);
            });

            var reopened = new L12PlatformStore(path, catalog.PresetDecks, officialCards: catalog.Cards);
            var failed = reopened.SeasonCatalog(admin).Next!.ActivationPlan!;
            Assert.Equal("failed", failed.Status);
            Assert.Equal("season_activation_plan_migration_required", failed.LastErrorCode);
            Assert.Null(reopened.TryClaimDueSeasonActivation("legacy-worker", due,
                TimeSpan.FromMinutes(1)));
            Assert.Contains("赛季正在切换", reopened.RankedEntryBlock("account", due));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public void ClaimedActivationRevalidatesAuthorityBeforeCommit()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 2, 50, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var (store, admin, _) = PrepareArmedStore(root, due, now);
            var claim = store.TryClaimDueSeasonActivation("authority-worker", due,
                TimeSpan.FromMinutes(2));
            Assert.NotNull(claim);
            var ranked = store.RankedConfig(admin);
            store.UpdateRankedConfig(admin, ranked with { PlacementMatches = ranked.PlacementMatches + 1 },
                "change authority after claim", Context("post-claim-authority"));
            var current = store.SeasonCatalog(admin).Current;

            var error = Assert.Throws<L12OperationsConfigException>(() =>
                store.ActivateClaimedSeason(admin, claim!, "must revalidate authority",
                    new L12RankedSeasonCutoverReadiness(current.SeasonId, 0, 0, 0, 0),
                    due.AddSeconds(1), Context("post-claim-activate")));
            Assert.Equal("season_activation_claim_stale", error.Code);
            Assert.Equal("S01", store.SeasonCatalog(admin).Current.SeasonId);
            Assert.Empty(store.SeasonArchives(admin));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task AutomaticAndManualPathsShareAtomicActivationAndDuplicateTicksDoNotRepeatIt()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 3, 0, 0, TimeSpan.Zero);
            var (store, admin, catalog) = PrepareArmedStore(root, now.AddMinutes(1), now);
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => now.AddMinutes(1));
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => now.AddMinutes(1));

            var runs = await Task.WhenAll(Enumerable.Range(0, 16)
                .Select(_ => server.RunSeasonActivationOnceAsync(now.AddMinutes(1))));
            Assert.Single(runs.Where(result => result));
            var automaticallyActivated = store.SeasonCatalog(admin);
            Assert.Equal("S-auto", automaticallyActivated.Current.SeasonId);
            Assert.Equal(now.AddMinutes(1), automaticallyActivated.Current.ActivatedAt);
            Assert.Equal(now.AddMinutes(1), automaticallyActivated.Current.ActivationPlan!.CompletedAt);
            Assert.Null(automaticallyActivated.Next);
            Assert.Single(store.SeasonArchives(admin));
            Assert.False(await server.RunSeasonActivationOnceAsync(now.AddMinutes(2)));
            Assert.Single(store.SeasonArchives(admin));

            var manualRoot = Path.Combine(root, "manual");
            Directory.CreateDirectory(manualRoot);
            var (manualStore, manualAdmin, _) = PrepareArmedStore(manualRoot, now.AddHours(1), now);
            var manualCatalog = manualStore.SeasonCatalog(manualAdmin);
            var manual = manualStore.ActivateSeason(manualAdmin, manualCatalog.Next!.DefinitionId,
                manualCatalog.Current.Revision, manualCatalog.Next.Revision, "manual override",
                new L12RankedSeasonCutoverReadiness(manualCatalog.Current.SeasonId, 0, 0, 0, 0),
                Context("manual-activate"));
            Assert.True(manual.Activated);
            Assert.Equal("completed", manual.Current.ActivationPlan!.Status);
            Assert.Single(manualStore.SeasonArchives(manualAdmin));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task DurableRankedCheckpointKeepsDuePlanWaitingAcrossServiceRestart()
    {
        var root = TempRoot();
        var database = Path.Combine(root, "matches.db");
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 4, 0, 0, TimeSpan.Zero);
            var (store, admin, catalog) = PrepareArmedStore(root, now.AddMinutes(1), now);
            var first = store.Register("autoa", "Password123!").Account!;
            var second = store.Register("autob", "Password123!").Account!;
            store.SelectRankedFaction(first.Id, "order");
            store.SelectRankedFaction(second.Id, "chaos");

            await using (var recorder = new MatchRecorder(database, () => now))
            {
                await recorder.InitializeAsync();
                var rooms = new L12RoomManager(catalog, recorder, store, () => now);
                var firstSession = Guid.NewGuid();
                var secondSession = Guid.NewGuid();
                await rooms.ConnectAsync(firstSession, first.Id, first.Username);
                await rooms.ConnectAsync(secondSession, second.Id, second.Username);
                await rooms.JoinMatchmakingAsync(firstSession, "ranked", null);
                var started = await rooms.JoinMatchmakingAsync(secondSession, "ranked", null);
                Assert.Contains(started, message => MessageType(message.Payload) == "gameState");
            }

            await using var reopenedRecorder = new MatchRecorder(database, () => now.AddMinutes(1));
            await reopenedRecorder.InitializeAsync();
            var reopenedStore = new L12PlatformStore(Path.Combine(root, "platform.json"),
                catalog.PresetDecks, officialCards: catalog.Cards);
            var reopenedRooms = new L12RoomManager(catalog, reopenedRecorder, reopenedStore,
                () => now.AddMinutes(1));
            var recovery = await reopenedRooms.RestoreRankedRoomsAsync();
            Assert.Equal(1, recovery.Restored);
            await using var server = new L12WebSocketServer(reopenedRooms, reopenedRecorder,
                reopenedStore, catalog, seasonActivationUtcNow: () => now.AddMinutes(1));

            Assert.False(await server.RunSeasonActivationOnceAsync(now.AddMinutes(1)));
            var waiting = reopenedStore.SeasonCatalog(admin).Next!.ActivationPlan!;
            Assert.Equal("waiting", waiting.Status);
            Assert.Equal("season_cutover_not_ready", waiting.LastErrorCode);
            Assert.Equal("S01", reopenedStore.SeasonCatalog(admin).Current.SeasonId);
            Assert.Empty(reopenedStore.SeasonArchives(admin));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task SqliteCommitFailureLeavesNoHalfCutoverAndExpiredLeaseRetriesSafely()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 5, 0, 0, TimeSpan.Zero);
            var (store, admin, catalog) = PrepareArmedStore(root, now.AddMinutes(1), now);
            var oldSeasonId = store.SeasonCatalog(admin).Current.SeasonId;
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => now.AddMinutes(1));
            var activationTime = now.AddMinutes(1);
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => activationTime);
            var commits = 0;
            store.StorageFailureInjector = stage =>
            {
                if (stage == "before-commit" && Interlocked.Increment(ref commits) == 2)
                    throw new IOException("injected automatic cutover commit failure");
            };

            Assert.False(await server.RunSeasonActivationOnceAsync(now.AddMinutes(1)));
            store.StorageFailureInjector = null;
            var rolledBack = store.SeasonCatalog(admin);
            Assert.Equal(oldSeasonId, rolledBack.Current.SeasonId);
            Assert.NotNull(rolledBack.Next);
            Assert.Equal("executing", rolledBack.Next!.ActivationPlan!.Status);
            Assert.Empty(rolledBack.Archives);
            Assert.Equal(oldSeasonId, store.OperationsConfig(admin).Config.Season.Id);

            var expiry = rolledBack.Next.ActivationPlan.LeaseExpiresAt!.Value;
            Assert.Equal(activationTime.AddMinutes(3), expiry);
            activationTime = expiry.AddTicks(-1);
            Assert.False(await server.RunSeasonActivationOnceAsync(activationTime));
            activationTime = expiry;
            Assert.True(await server.RunSeasonActivationOnceAsync(activationTime));
            Assert.Equal("S-auto", store.SeasonCatalog(admin).Current.SeasonId);
            Assert.Single(store.SeasonArchives(admin));
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task ArmAndDisarmApiAreHighRiskIdempotentCommands()
    {
        var root = TempRoot();
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
                officialCards: catalog.Cards);
            var login = store.Login("Admin", "L12master");
            var seasons = store.SeasonCatalog(login.Account!);
            var scheduledAt = DateTimeOffset.UtcNow.AddHours(1);
            var draft = store.UpdateSeasonDraft(login.Account!, seasons.Next!.DefinitionId,
                new L12SeasonDefinitionDraft("S-api-auto", "API 自动赛季", scheduledAt,
                    scheduledAt.AddDays(90), seasons.Next.Configuration), seasons.Next.Revision,
                "prepare api automatic season", Context("api-prepare"));
            var operationsVersion = store.OperationsConfig(login.Account!).Version;
            recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            server = new L12WebSocketServer(new L12RoomManager(catalog, recorder, store), recorder,
                store, catalog);
            await server.StartAsync(0);
            using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(server.Addresses)) };
            using (var missingPreviewRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/arm", login.Token!,
                new SeasonActivationArmRequest(seasons.Current.Revision, draft.Revision,
                    "reject missing preview", "season-arm-missing-preview", operationsVersion)))
            using (var missingPreviewResponse = await client.SendAsync(missingPreviewRequest))
                Assert.Equal(HttpStatusCode.Conflict, missingPreviewResponse.StatusCode);
            L12SeasonActivationImpactPreviewView impactPreview;
            using (var previewRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/activation-preview", login.Token!,
                new SeasonActivationPreviewRequest(seasons.Current.Revision, draft.Revision,
                    operationsVersion)))
            using (var previewResponse = await client.SendAsync(previewRequest))
            {
                Assert.Equal(HttpStatusCode.OK, previewResponse.StatusCode);
                impactPreview = (await previewResponse.Content
                    .ReadFromJsonAsync<L12SeasonActivationImpactPreviewView>())!;
                Assert.True(impactPreview.Valid);
                Assert.Equal("unarmed", impactPreview.PlanStatus);
            }
            using (var stalePreviewRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/arm", login.Token!,
                new SeasonActivationArmRequest(seasons.Current.Revision, draft.Revision,
                    "reject stale preview", "season-arm-stale-preview", operationsVersion,
                    impactPreview.PreviewToken + "-stale")))
            using (var stalePreviewResponse = await client.SendAsync(stalePreviewRequest))
                Assert.Equal(HttpStatusCode.Conflict, stalePreviewResponse.StatusCode);
            var body = new SeasonActivationArmRequest(seasons.Current.Revision, draft.Revision,
                "arm from api", "season-arm-api-1", operationsVersion,
                impactPreview.PreviewToken);

            using var firstRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/arm", login.Token!, body);
            using var firstResponse = await client.SendAsync(firstRequest);
            Assert.Equal(HttpStatusCode.OK, firstResponse.StatusCode);
            var firstJson = await firstResponse.Content.ReadAsStringAsync();
            Assert.DoesNotContain("\"intentKey\"", firstJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"leaseOwner\"", firstJson, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"lastErrorMessage\"", firstJson, StringComparison.OrdinalIgnoreCase);
            var armed = JsonSerializer.Deserialize<L12SeasonDefinitionView>(firstJson,
                new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal("armed", armed.ActivationPlan!.Status);

            using var replayRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/arm", login.Token!, body);
            using var replayResponse = await client.SendAsync(replayRequest);
            Assert.Equal(HttpStatusCode.OK, replayResponse.StatusCode);
            Assert.Equal("true", replayResponse.Headers.GetValues("X-Idempotent-Replay").Single());
            var replay = (await replayResponse.Content.ReadFromJsonAsync<L12SeasonDefinitionView>())!;
            Assert.Equal(armed.Revision, replay.Revision);

            var staleDisarmBody = new SeasonActivationDisarmRequest(armed.Revision,
                armed.ActivationPlan.Generation, armed.ActivationPlan.DisarmGuardToken + "-stale",
                "reject replaced plan", "season-disarm-api-stale", operationsVersion);
            using (var staleDisarmRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/disarm", login.Token!,
                staleDisarmBody))
            using (var staleDisarmResponse = await client.SendAsync(staleDisarmRequest))
                Assert.Equal(HttpStatusCode.Conflict, staleDisarmResponse.StatusCode);

            var disarmBody = new SeasonActivationDisarmRequest(armed.Revision,
                armed.ActivationPlan.Generation, armed.ActivationPlan.DisarmGuardToken,
                "disarm from api", "season-disarm-api-1", operationsVersion);
            using var disarmRequest = Authorized(HttpMethod.Post,
                $"/api/admin/seasons/draft/{draft.DefinitionId}/disarm", login.Token!, disarmBody);
            using var disarmResponse = await client.SendAsync(disarmRequest);
            Assert.Equal(HttpStatusCode.OK, disarmResponse.StatusCode);
            var disarmed = (await disarmResponse.Content.ReadFromJsonAsync<L12SeasonDefinitionView>())!;
            Assert.Equal("disarmed", disarmed.ActivationPlan!.Status);
            Assert.Contains(store.AdminCommands(type: "operations.config.season-activation-arm"),
                command => command.Risk == "high" && command.Status == "executed");
            Assert.Contains(store.AdminCommands(type: "operations.config.season-activation-disarm"),
                command => command.Risk == "high" && command.Status == "executed");
        }
        finally
        {
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Cleanup(root);
        }
    }

    [Fact]
    public async Task DueFenceAllowsLoginButRejectsQueuedPairingBeforeDurableGameStart()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 6, 0, 0, TimeSpan.Zero);
            var clockReads = 0;
            DateTimeOffset Clock() => Interlocked.Increment(ref clockReads) >= 4
                ? now.AddMinutes(1) : now;
            var (store, _, catalog) = PrepareArmedStore(root, now.AddMinutes(1), now);
            var first = store.Register("gatea", "Password123!").Account!;
            var second = store.Register("gateb", "Password123!").Account!;
            store.SelectRankedFaction(first.Id, "order");
            store.SelectRankedFaction(second.Id, "chaos");
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"), () => now);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, Clock);
            var firstSession = Guid.NewGuid();
            var secondSession = Guid.NewGuid();
            await rooms.ConnectAsync(firstSession, first.Id, first.Username);
            await rooms.ConnectAsync(secondSession, second.Id, second.Username);
            var queued = await rooms.JoinMatchmakingAsync(firstSession, "ranked", null);
            Assert.Contains(queued, message => MessageType(message.Payload) == "matchmakingState");

            Assert.True(store.Login(first.Username, "Password123!").Success);
            Assert.Equal(first.Id, store.RankedProfile(first.Id).AccountId);
            var blocked = await rooms.JoinMatchmakingAsync(secondSession, "ranked", null);
            Assert.Contains(blocked, message => MessageType(message.Payload) == "matchmakingRejected");
            Assert.Equal(0, await recorder.CountActiveRankedRuntimesAsync());
        }
        finally { Cleanup(root); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StaleClaimIsRejectedAndOnlyTheNextClaimGetsTimeForLargeHistory(bool finalization)
    {
        var root = TempRoot();
        try
        {
            var due = new DateTimeOffset(2026, 10, 1, 7, 0, 0, TimeSpan.Zero);
            var endsAt = finalization ? due : due.AddHours(-7);
            var clock = endsAt;
            var (store, admin, catalog) = PrepareArmedStore(root, endsAt.AddHours(7),
                endsAt.AddHours(-1), currentEndsAt: endsAt);
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"), () => clock);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => clock);
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => clock);
            if (!finalization)
            {
                Assert.True(await server.RunSeasonFinalizationOnceAsync(endsAt));
                clock = due;
            }
            rooms.RankedSeasonCutoverFinalCheckInjector = () =>
            {
                clock = clock.AddMinutes(7);
                return Task.CompletedTask;
            };
            Task<bool> Run() => finalization ? server.RunSeasonFinalizationOnceAsync(clock)
                : server.RunSeasonActivationOnceAsync(clock);
            Assert.False(await Run());
            Assert.Empty(store.SeasonArchives(admin));
            Assert.True(await Run());
            Assert.False(await Run());
            if (finalization)
                Assert.Equal(due.AddMinutes(14), store.SeasonCatalog(admin, clock).Current.FinalizedAt);
            else
                Assert.Single(store.SeasonArchives(admin));
        }
        finally { Cleanup(root); }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SlowCutoverFinalCheckCanFinishOnceWithinBoundedLease(bool finalization)
    {
        var root = TempRoot();
        try
        {
            var due = new DateTimeOffset(2026, 10, 1, 7, 0, 0, TimeSpan.Zero);
            var endsAt = finalization ? due : due.AddHours(-7);
            var clock = endsAt;
            var (store, admin, catalog) = PrepareArmedStore(root, endsAt.AddHours(7),
                endsAt.AddHours(-1), currentEndsAt: endsAt);
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"), () => clock);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => clock);
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => clock);
            if (!finalization)
            {
                Assert.True(await server.RunSeasonFinalizationOnceAsync(endsAt));
                clock = due;
            }
            rooms.RankedSeasonCutoverFinalCheckInjector = () =>
            {
                clock = due.AddSeconds(90);
                return Task.CompletedTask;
            };

            if (finalization)
            {
                Assert.True(await server.RunSeasonFinalizationOnceAsync(due));
                Assert.Equal(due.AddSeconds(90), store.SeasonCatalog(admin, clock).Current.FinalizedAt);
                Assert.False(await server.RunSeasonFinalizationOnceAsync(clock));
                Assert.False(await server.RunSeasonActivationOnceAsync(clock));
                Assert.Empty(store.SeasonArchives(admin));
                Assert.NotNull(store.RankedEntryBlock("account", clock));
            }
            else
            {
                Assert.True(await server.RunSeasonActivationOnceAsync(due));
                Assert.Equal(due.AddSeconds(90), clock);
                Assert.False(await server.RunSeasonActivationOnceAsync(clock));
                Assert.Equal("S-auto", store.SeasonCatalog(admin, clock).Current.SeasonId);
                Assert.Single(store.SeasonArchives(admin));
            }
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task CrossLeaseTakeoverInvalidatesDelayedWorkerAtFinalCheck()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 7, 0, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var currentTime = due;
            var (store, admin, catalog) = PrepareArmedStore(root, due, now);
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"),
                () => currentTime);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => currentTime);
            L12SeasonActivationClaim? takeover = null;
            rooms.RankedSeasonCutoverFinalCheckInjector = () =>
            {
                var originalPlan = store.SeasonCatalog(admin).Next!.ActivationPlan!;
                currentTime = originalPlan.LeaseExpiresAt!.Value.AddSeconds(1);
                var originalOwner = originalPlan.LeaseOwner!;
                takeover = store.TryClaimDueSeasonActivation(originalOwner, currentTime,
                    TimeSpan.FromMinutes(1));
                return Task.CompletedTask;
            };
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => currentTime);

            Assert.False(await server.RunSeasonActivationOnceAsync(due));
            Assert.NotNull(takeover);
            var catalogAfter = store.SeasonCatalog(admin);
            Assert.Equal("S01", catalogAfter.Current.SeasonId);
            Assert.Empty(catalogAfter.Archives);
            Assert.Equal("executing", catalogAfter.Next!.ActivationPlan!.Status);
            Assert.Equal(takeover!.LeaseOwner, catalogAfter.Next.ActivationPlan.LeaseOwner);
            Assert.Equal(takeover.LeaseExpiresAt, catalogAfter.Next.ActivationPlan.LeaseExpiresAt);
        }
        finally { Cleanup(root); }
    }

    [Fact]
    public async Task AutomaticActivationFailsClosedWhenIndependentAuditIsUnavailable()
    {
        var root = TempRoot();
        try
        {
            var now = new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.Zero);
            var due = now.AddMinutes(1);
            var (store, admin, catalog) = PrepareArmedStore(root, due, now);
            store.AuditAvailabilityProbeOverride = () => false;
            await using var recorder = new MatchRecorder(Path.Combine(root, "matches.db"), () => due);
            await recorder.InitializeAsync();
            var rooms = new L12RoomManager(catalog, recorder, store, () => due);
            await using var server = new L12WebSocketServer(rooms, recorder, store, catalog,
                seasonActivationUtcNow: () => due);

            Assert.False(await server.RunSeasonActivationOnceAsync(due));
            var blocked = store.SeasonCatalog(admin);
            Assert.Equal("S01", blocked.Current.SeasonId);
            Assert.Empty(blocked.Archives);
            Assert.Equal("waiting", blocked.Next!.ActivationPlan!.Status);
            Assert.Equal("audit_unavailable", blocked.Next.ActivationPlan.LastErrorCode);
        }
        finally { Cleanup(root); }
    }

    private static (L12PlatformStore Store, L12AccountView Admin, L12Catalog Catalog) PrepareArmedStore(
        string root, DateTimeOffset scheduledAt, DateTimeOffset now,
        DateTimeOffset? currentEndsAt = null)
    {
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
            officialCards: catalog.Cards);
        var admin = store.Login("Admin", "L12master").Account!;
        if (currentEndsAt is not null)
        {
            var currentOperations = store.OperationsConfig(admin);
            store.ApplyOperationsConfig(admin, currentOperations.Config with
                {
                    Season = currentOperations.Config.Season with { EndsAt = currentEndsAt },
                }, currentOperations.Version, "set activation cutoff", Context("activation-cutoff"));
        }
        var seasons = store.SeasonCatalog(admin);
        var draft = store.UpdateSeasonDraft(admin, seasons.Next!.DefinitionId,
            new L12SeasonDefinitionDraft("S-auto", "自动赛季", scheduledAt, scheduledAt.AddDays(90),
                seasons.Next.Configuration), seasons.Next.Revision, "prepare automatic season",
            Context("prepare"));
        var operationsVersion = store.OperationsConfig(admin).Version;
        var readiness = new L12RankedSeasonCutoverReadiness(seasons.Current.SeasonId, 0, 0, 0, 0);
        var preview = store.PreviewSeasonActivation(admin, draft.DefinitionId,
            seasons.Current.Revision, draft.Revision, operationsVersion, readiness, now);
        store.ArmSeasonActivation(admin, draft.DefinitionId, seasons.Current.Revision, draft.Revision,
            operationsVersion, preview.PreviewToken, readiness, "arm automatic season", now,
            Context("arm", operationsVersion));
        return (store, admin, catalog);
    }

    private static JsonObject ActivationPlan(JsonObject data)
        => data["SeasonDefinitions"]!.AsArray()
            .Select(node => node!.AsObject()["ActivationPlan"])
            .First(node => node is not null)!.AsObject();

    private static void RewriteActivationPlan(string path, Action<JsonObject> mutate)
        => RewriteSnapshot(path, data => mutate(ActivationPlan(data)));

    private static void RewriteSnapshot(string path, Action<JsonObject> mutate)
    {
        var data = CommittedSnapshot(path);
        mutate(data);
        SqliteConnection.ClearAllPools();
        File.Delete(Path.ChangeExtension(path, ".db"));
        File.WriteAllText(path, data.ToJsonString());
    }

    private static JsonObject CommittedSnapshot(string path)
    {
        using var connection = new SqliteConnection(
            $"Data Source={Path.ChangeExtension(path, ".db")};Mode=ReadOnly;Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT snapshot_json FROM platform_state WHERE singleton_id=1;";
        return JsonNode.Parse(Convert.ToString(command.ExecuteScalar())!)!.AsObject();
    }

    private static (L12PlatformStore Store, L12AccountView Admin, L12Catalog Catalog) PrepareEndingStore(
        string root, DateTimeOffset endsAt, bool removeDraft)
    {
        var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
        var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks,
            officialCards: catalog.Cards);
        var admin = store.Login("Admin", "L12master").Account!;
        var operations = store.OperationsConfig(admin);
        store.ApplyOperationsConfig(admin, operations.Config with
            {
                Season = operations.Config.Season with { EndsAt = endsAt },
            }, operations.Version, "set deterministic season end", Context("prepare-ending"));
        if (removeDraft)
        {
            var seasons = store.SeasonCatalog(admin);
            store.DeleteSeasonDraft(admin, seasons.Next!.DefinitionId, seasons.Next.Revision,
                "exercise finalization gap without next season", Context("remove-next"));
        }
        return (store, admin, catalog);
    }

    private static string? MessageType(object payload)
    {
        var property = payload.GetType().GetProperty("type");
        return property?.GetValue(payload)?.ToString();
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout,
        string failureMessage)
    {
        var deadline = DateTimeOffset.UtcNow + timeout;
        while (!predicate() && DateTimeOffset.UtcNow < deadline)
            await Task.Delay(25);
        Assert.True(predicate(), failureMessage);
    }

    private static L12AdminAuditContext Context(string id, long? expected = null)
        => new(id, ExpectedVersion: expected, RequestMethod: "TEST", RequestPath: "/test");

    private static HttpRequestMessage Authorized(HttpMethod method, string path, string token, object body)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(body);
        return request;
    }

    private static string TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), $"l12-season-auto-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Cleanup(string root)
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(root, true);
    }
}
