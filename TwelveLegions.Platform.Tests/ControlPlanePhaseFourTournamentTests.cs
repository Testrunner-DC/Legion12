using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Data.Sqlite;
using TwelveLegions.Server;
using Xunit;

namespace GrandUMI.Tests;

[Collection("Platform environment")]
public sealed class ControlPlanePhaseFourTournamentTests
{
    private const string VersionDeckCode = "L12D2-79ZA8-PQB93-CWRA9-6Q6FS-EDDYC-3H8JX-4ACCE-TQS3E-8XWS8-5T5";
    private const string OrganizerDeckCode = "L12D2-ETX6D-JC7VV-JP78R-56JXF-2FKW7-PGZ2Y-W2S6C-5N2K5-XK6WZ-PTR2R-5";
    private const string PlayerDeckCode = "L12D2-MGAPD-QZYPH-VF7N9-SN36F-SJWWF-4KTYV-CQ63D-4HHSH-9RZYT-J";
    private const string SecretADeckCode = "L12D2-3H2MR-YHEC2-NWYR6-ABBFK-BXS7M-36HD2-HYM8M-4QYJ2-EH3ME-7Z2PD";
    private const string SecretBDeckCode = "L12D2-3H2MR-YHEC2-NWYR6-CJMJR-R484X-JY35M-HXVGE-9J6QQ-XCB85-GXK8B";

    [Fact]
    public void TournamentCapturesIndependentDisasterPoolAndConstructionRules()
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "RuleSnap", "organizer");
            var policy = store.CaptureOperationsPolicy();
            var restrictions = new[] { new L12CardRestrictionConfig("S01-0001", 1, "赛事限一") };
            var payload = CreatePayload() with
            {
                DisasterCardIds = policy.DisasterCardIds,
                CardRestrictions = restrictions,
            };

            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(store, organizer, payload, Context("rules-snapshot"), true);

            Assert.Equal(policy.DisasterCardIds, tournament.Rules.DisasterCardIds);
            Assert.Equal(restrictions, tournament.Rules.CardRestrictions);
            Assert.False(string.IsNullOrWhiteSpace(tournament.Rules.Hash));
            const string deckCode = "L12D2-B2N7M-ZM2AW-YRPWG-MNDZS-23KMT-KP73X-24KMZ-E6PWG-F8B33-38MT7-ERQFT-V";
            Assert.Throws<ArgumentException>(() => store.PreCheckInTournament(organizer, tournament.Id,
                new L12TournamentPreCheckInPayload("违规赛事牌库", deckCode), tournament.Version,
                Context("rules-deck-reject"), true));
            Assert.Throws<ArgumentException>(() => store.PreCheckInTournament(organizer, tournament.Id,
                new L12TournamentPreCheckInPayload("旧牌库码", "L12D1.eyJ2IjoxfQ"), tournament.Version,
                Context("retired-deck-code-reject"), true));
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    public void TournamentChecksGeneralExemptionAndSpecificRestriction(bool exempt, bool specific, bool accepted)
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "RuleExcept", "organizer");
            Assert.True(L12DeckCodeCodec.TryDecode(OrganizerDeckCode, out var deck));
            var card = deck!.CardIds.First();
            var rules = new List<L12CardRestrictionConfig>
            {
                new(card, 0, "Private reason", ExcludedMasterIds: exempt ? [deck.MasterId] : null),
            };
            if (specific) rules.Add(new(card, 0, MasterId: deck.MasterId));
            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(
                store, organizer, CreatePayload() with { CardRestrictions = rules }, Context("test-event-exemptions"), true);
            var snapshot = tournament.Rules.CardRestrictions.First(item => item.MasterId is null);
            Assert.Equal(exempt, snapshot.ExcludedMasterIds?.Contains(deck.MasterId) == true);
            var checkIn = () => store.PreCheckInTournament(organizer, tournament.Id,
                new L12TournamentPreCheckInPayload("Organizer Deck", OrganizerDeckCode), tournament.Version,
                Context("exemption-checkin"), true);
            if (accepted) Assert.NotNull(checkIn());
            else Assert.Contains("禁止", Assert.Throws<ArgumentException>(() => checkIn()).Message);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void TournamentPermissionsAndAccountScopeAreBothRequired()
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "ScopeOrg", "organizer");
            var referee = Promote(store, admin, "ScopeRef", "referee");
            var outsider = Promote(store, admin, "ScopeOut", "referee");
            var player = store.Register("ScopePlayer", "password-123").Account!;
            MakeFriends(store, organizer, referee);

            Assert.True(L12Authorization.HasPermission(player, L12Permission.TournamentsRegister));
            Assert.True(L12Authorization.HasPermission(player, L12Permission.TournamentsCreate));
            Assert.True(L12Authorization.HasPermission(organizer, L12Permission.TournamentsCreate));
            Assert.False(L12Authorization.HasPermission(referee, L12Permission.TournamentRulingsWrite));
            Assert.Equal("player", organizer.Role);
            Assert.Equal("player", referee.Role);

            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(store, organizer, CreatePayload([referee.Id]),
                Context("scope-create"), true);
            Assert.Throws<L12TournamentScopeException>(() => store.SetTournamentStaff(outsider, tournament.Id,
                new L12TournamentStaffPayload([outsider.Id]), tournament.Version, Context("scope-denied"), true));
            Assert.Throws<L12TournamentScopeException>(() => store.SetTournamentStaff(admin, tournament.Id,
                new L12TournamentStaffPayload([referee.Id]), tournament.Version, Context("admin-scope-denied"), true));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void TournamentVersionIgnoresUnrelatedPlatformWritesAndDryRunDoesNotWrite()
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "VersionOrg", "organizer");
            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(store, organizer, CreatePayload(), Context("version-create"), true);
            var tournamentVersion = tournament.Version;
            store.Register("tunrela63e4", "password-123");

            var payload = new L12TournamentPreCheckInPayload("版本牌库", VersionDeckCode);
            var command = Envelope("tournament.pre-check-in", organizer,
                $"tournament:{tournament.Id}/registration:{organizer.Id}", tournamentVersion, payload,
                "tournament-version-1", false);
            var result = new L12AdminCommandBus(store).Execute(command, L12Permission.TournamentsRegister,
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.PreCheckInTournament(
                    current.Actor, tournament.Id, current.Payload, tournamentVersion, current.AuditContext, true)),
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.PreCheckInTournament(
                    current.Actor, tournament.Id, current.Payload, tournamentVersion, current.AuditContext, false)));

            Assert.True(result.Success);
            Assert.Equal(tournamentVersion + 1, result.Value!.Version);

            var beforeDryRun = result.Value;
            var dry = Envelope("tournament.pre-check-in", organizer,
                $"tournament:{tournament.Id}/registration:{organizer.Id}", beforeDryRun.Version,
                new L12TournamentPreCheckInPayload("版本牌库", VersionDeckCode), "tournament-version-dry", true);
            var dryResult = new L12AdminCommandBus(store).Execute(dry, L12Permission.TournamentsRegister,
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.PreCheckInTournament(
                    current.Actor, tournament.Id, current.Payload, beforeDryRun.Version,
                    current.AuditContext, true)),
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.PreCheckInTournament(
                    current.Actor, tournament.Id, current.Payload, beforeDryRun.Version,
                    current.AuditContext, false)));

            Assert.True(dryResult.Success);
            Assert.Equal("版本牌库", dryResult.Value!.Participants.Single().Deck!.Name);
            Assert.Equal("版本牌库", store.Tournament(organizer, tournament.Id)!.Participants.Single().Deck!.Name);
            Assert.Equal(beforeDryRun.Version, store.Tournament(organizer, tournament.Id)!.Version);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void TournamentStaffCommandExecutesDirectlyWithoutApproval()
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "ApproveOrg", "organizer");
            var reviewer = Promote(store, admin, "ApproveRef", "referee");
            var outsider = Promote(store, admin, "ApproveOut", "referee");
            var player = store.Register("tappro73608", "password-123").Account!;
            MakeFriends(store, organizer, reviewer);
            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(store, organizer, CreatePayload([reviewer.Id]),
                Context("approval-create"), true);
            tournament = store.PreCheckInTournament(organizer, tournament.Id,
                new L12TournamentPreCheckInPayload("Organizer Deck", OrganizerDeckCode), tournament.Version,
                Context("approval-deck-owner"), true);
            tournament = store.RegisterTournament(player, tournament.Id,
                new L12TournamentRegistrationPayload(), tournament.Version,
                Context("approval-register"), true);
            tournament = store.PreCheckInTournament(player, tournament.Id,
                new L12TournamentPreCheckInPayload("Player Deck", PlayerDeckCode), tournament.Version,
                Context("approval-player-check-in"), true);

            var payload = new TournamentTargetCommandPayload(tournament.Id);
            var command = Envelope("tournament.start", organizer, $"tournament:{tournament.Id}",
                tournament.Version, payload, "tournament-start-approval", false);
            var bus = new L12AdminCommandBus(store);
            var requested = bus.Execute(command, L12Permission.TournamentsManage,
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.StartTournament(current.Actor,
                    current.Payload.TournamentId, tournament.Version, current.AuditContext, true)),
                current => L12AdminCommandResult<L12TournamentView>.Ok(store.StartTournament(current.Actor,
                    current.Payload.TournamentId, tournament.Version, current.AuditContext, false)),
                L12AdminCommandRisk.Low, _ => true);

            Assert.True(requested.Success, $"{requested.Code}: {requested.Message}");
            Assert.False(requested.Pending);
            Assert.Empty(store.AdminApprovals());
            var started = store.Tournament(organizer, tournament.Id)!;
            Assert.Equal("running", started.Status);
            Assert.Single(started.Rounds);
            Assert.Equal(2, started.Rounds[0].Matches.SelectMany(match =>
                new[] { match.PlayerAAccountId, match.PlayerBAccountId }.Where(id => id is not null)).Distinct().Count());
            Assert.Throws<L12TournamentScopeException>(() => store.SetTournamentStaff(outsider,
                tournament.Id, new L12TournamentStaffPayload([]), started.Version,
                Context("outsider-scope"), true));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void PairingPauseExtensionRulingAndDeckVisibilityUseServerSnapshots()
    {
        var root = TempRoot();
        try
        {
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"));
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "FlowOrg", "organizer");
            var player = store.Register("FlowPlayer", "password-123").Account!;
            var tournament = global::TwelveLegions.Platform.Tests.TournamentTestSetup.CreateWithRegisteredOrganizer(store, organizer, CreatePayload(deckVisibility: "after"),
                Context("flow-create"), true);
            tournament = store.PreCheckInTournament(organizer, tournament.Id,
                new L12TournamentPreCheckInPayload("Secret A", SecretADeckCode), tournament.Version,
                Context("flow-deck-a"), true);
            tournament = store.RegisterTournament(player, tournament.Id,
                new L12TournamentRegistrationPayload(), tournament.Version,
                Context("flow-deck-b"), true);
            tournament = store.PreCheckInTournament(player, tournament.Id,
                new L12TournamentPreCheckInPayload("Secret B", SecretBDeckCode), tournament.Version,
                Context("flow-check-in-b"), true);

            var playerBefore = store.Tournament(player, tournament.Id)!;
            Assert.Null(playerBefore.Participants.Single(item => item.AccountId == organizer.Id).Deck);
            Assert.Equal(SecretBDeckCode, playerBefore.Participants.Single(item => item.AccountId == player.Id).Deck!.Code);

            tournament = store.StartTournament(organizer, tournament.Id, tournament.Version,
                Context("flow-start"), true);
            tournament = store.CheckInTournament(organizer, tournament.Id, 1,
                new L12TournamentCheckInPayload(organizer.Id, true), tournament.Version,
                Context("flow-check-a"), true);
            tournament = store.CheckInTournament(player, tournament.Id, 1,
                new L12TournamentCheckInPayload(null, true), tournament.Version,
                Context("flow-check-b"), true);
            tournament = store.StartTournamentRound(organizer, tournament.Id, 1, tournament.Version,
                Context("flow-round-start"), true);
            tournament = store.PauseTournamentRound(organizer, tournament.Id, 1,
                new L12TournamentPausePayload(true, "technical pause"), tournament.Version,
                Context("flow-pause"), true);
            tournament = store.PauseTournamentRound(organizer, tournament.Id, 1,
                new L12TournamentPausePayload(false, "issue cleared"), tournament.Version,
                Context("flow-resume"), true);
            var match = tournament.Rounds[0].Matches.Single();
            tournament = store.ExtendTournamentMatch(organizer, tournament.Id, match.Id,
                new L12TournamentTimeExtensionPayload(5, "network delay"), tournament.Version,
                Context("flow-extend"), true);
            tournament = store.ApplyTournamentRuling(admin, tournament.Id, match.Id,
                new L12TournamentRulingPayload("penalty", player.Id, "warning", "slow play"),
                tournament.Version, Context("flow-penalty"), true);
            tournament = store.ApplyTournamentRuling(admin, tournament.Id, match.Id,
                new L12TournamentRulingPayload("result", null, "player-a", "signed result"),
                tournament.Version, Context("flow-result"), true);
            Assert.Throws<L12TournamentVersionConflictException>(() => store.CompleteTournament(organizer,
                tournament.Id, tournament.Version, Context("unverified-result"), true));
            tournament = store.RecordTournamentGameResult(tournament.Id, match.Id, Guid.NewGuid().ToString("N"), 0);
            tournament = store.CompleteTournament(organizer, tournament.Id, tournament.Version,
                Context("flow-complete"), true);

            var finalMatch = tournament.Rounds[0].Matches.Single();
            Assert.Equal(5, finalMatch.TimeExtensionMinutes);
            Assert.Contains(finalMatch.Rulings, item => item.Kind == "penalty" && item.Reason == "slow play");
            Assert.Equal("completed", tournament.Status);
            var playerAfter = store.Tournament(player, tournament.Id)!;
            Assert.Equal(SecretADeckCode, playerAfter.Participants.Single(item => item.AccountId == organizer.Id).Deck!.Code);
            Assert.All(playerAfter.Participants, item => Assert.NotNull(item.Deck!.LockedAt));
            Assert.Throws<L12TournamentScopeException>(() => store.SetTournamentStaff(organizer, tournament.Id,
                new L12TournamentStaffPayload([]), tournament.Version, Context("archived-staff"), true));
            Assert.Throws<L12TournamentScopeException>(() => store.ApplyTournamentRuling(organizer, tournament.Id,
                finalMatch.Id, new L12TournamentRulingPayload("penalty", player.Id, "warning", "too late"),
                tournament.Version, Context("archived-ruling"), true));
            Assert.Throws<L12TournamentScopeException>(() => store.LinkTournamentMatch(organizer, tournament.Id,
                finalMatch.Id, new L12TournamentMatchReferencePayload("late-match"), tournament.Version,
                Context("archived-link"), true));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void LegacyImportRequiresPreviewHashAndNeverTrustsNicknameStaffAuthority()
    {
        var root = TempRoot();
        var path = Path.Combine(root, "platform.json");
        try
        {
            var store = new L12PlatformStore(path);
            var admin = store.Login("Admin", "L12master").Account!;
            var organizer = Promote(store, admin, "ImportOrg", "organizer");
            var known = store.Register("tknowncce30", "password-123").Account!;
            var input = new L12LegacyTournamentInput(
                Id: "legacy-local-1", Code: "OLD123", Name: "旧本地赛事", Organizer: "FakeOrganizer",
                Referees: ["UnknownReferee"], Status: "registration", Format: "swiss", Visibility: "public",
                MaxPlayers: 16, StartAt: null, Ruleset: "旧规则快照", Description: "preview first",
                DeckVisibility: "private", DisasterMode: "season", BanList: "legacy-ban", RoundMinutes: 50,
                CheckInMinutes: 5,
                Participants:
                [
                    new("tknowncce30", "Known Deck", "KNOWN"),
                    new("UnknownLegacyPlayer", "Unknown Deck", "UNKNOWN"),
                ],
                Rounds: [], CreatedAt: null, UpdatedAt: null, CompletedAt: null);
            var payload = new L12TournamentLegacyImportPayload([input]);

            var preview = store.ImportLegacyTournaments(organizer, payload, Context("import-preview"), false);

            Assert.False(preview.Applied);
            Assert.Empty(store.Tournaments(organizer).Items);
            Assert.Throws<L12TournamentVersionConflictException>(() =>
                store.ImportLegacyTournaments(organizer, payload, Context("import-without-confirmation"), true));

            var confirmed = store.ImportLegacyTournaments(organizer, payload with { PreviewHash = preview.PreviewHash },
                Context("import-confirm"), true);

            var imported = Assert.Single(confirmed.Tournaments);
            Assert.True(confirmed.Applied);
            Assert.Equal(organizer.Id, imported.OrganizerAccountId);
            Assert.Empty(imported.Referees);
            Assert.Contains(imported.Participants, item => item.AccountId == known.Id);
            Assert.DoesNotContain(imported.Participants, item => item.Username == "UnknownLegacyPlayer");
            Assert.True(imported.LegacyImported);

            var reloaded = new L12PlatformStore(path);
            var reloadedOrganizer = reloaded.Account(organizer.Id)!;
            Assert.Single(reloaded.Tournaments(reloadedOrganizer).Items);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public async Task HttpContractsRequirePreconditionsReplayAndAuditScopeDenials()
    {
        var root = TempRoot();
        var previousHost = Environment.GetEnvironmentVariable("L12_LISTEN_HOST");
        L12WebSocketServer? server = null;
        MatchRecorder? recorder = null;
        try
        {
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", "127.0.0.1");
            var catalog = L12Catalog.Load(Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data"));
            recorder = new MatchRecorder(Path.Combine(root, "matches.db"));
            await recorder.InitializeAsync();
            var store = new L12PlatformStore(Path.Combine(root, "platform.json"), catalog.PresetDecks);
            var adminLogin = store.Login("Admin", "L12master");
            var organizerRegistration = store.Register("uba9966f533", "password-123");
            var organizerLogin = store.Login("uba9966f533", "password-123");
            var player = store.Register("u7dedfe0803", "password-123");
            var rooms = new L12RoomManager(catalog, recorder, store);
            server = new L12WebSocketServer(rooms, recorder, store, catalog);
            await server.StartAsync(0);
            using var client = new HttpClient { BaseAddress = new Uri(Assert.Single(server.Addresses)) };

            long platformVersion;
            using (var list = Authorized(HttpMethod.Get, "/api/tournaments", organizerLogin.Token!, "tour-list"))
            using (var response = await client.SendAsync(list))
            {
                var responseText = await response.Content.ReadAsStringAsync();
                Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {responseText}");
                platformVersion = JsonSerializer.Deserialize<L12TournamentListView>(responseText,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web))!.PlatformVersion;
            }

            var createBody = new TournamentCreateRequest(CreatePayload(), "http-tournament-create",
                platformVersion, false, "contract test");
            using (var denied = new HttpRequestMessage(HttpMethod.Post, "/api/tournaments")
                   {
                       Content = JsonContent.Create(createBody),
                   })
            using (var response = await client.SendAsync(denied))
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);

            L12TournamentView created;
            using (var create = Authorized(HttpMethod.Post, "/api/tournaments", organizerLogin.Token!,
                       "tour-create", createBody))
            using (var response = await client.SendAsync(create))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                created = (await response.Content.ReadFromJsonAsync<L12TournamentView>())!;
            }
            using (var replay = Authorized(HttpMethod.Post, "/api/tournaments", organizerLogin.Token!,
                       "tour-create-replay", createBody))
            using (var response = await client.SendAsync(replay))
            {
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                Assert.Equal("true", Assert.Single(response.Headers.GetValues("X-Idempotent-Replay")));
            }

            Assert.False(L12Authorization.HasPermission(organizerLogin.Account!,
                L12Permission.TournamentsManage));
            using (var organizerStartCheck = Authorized(HttpMethod.Get,
                       $"/api/tournaments/{created.Id}/start-check", organizerLogin.Token!,
                       "tour-start-check-organizer"))
            using (var response = await client.SendAsync(organizerStartCheck))
            {
                var responseText = await response.Content.ReadAsStringAsync();
                Assert.True(response.IsSuccessStatusCode, $"{response.StatusCode}: {responseText}");
                Assert.NotNull(JsonSerializer.Deserialize<L12TournamentStartCheckView>(responseText,
                    new JsonSerializerOptions(JsonSerializerDefaults.Web)));
            }
            using (var outsiderStartCheck = Authorized(HttpMethod.Get,
                       $"/api/tournaments/{created.Id}/start-check", player.Token!,
                       "tour-start-check-outsider"))
            using (var response = await client.SendAsync(outsiderStartCheck))
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

            using (var missingVersion = Authorized(HttpMethod.Post, $"/api/tournaments/{created.Id}/start",
                       organizerLogin.Token!, "tour-missing-version", new TournamentActionRequest("missing-version")))
            using (var response = await client.SendAsync(missingVersion))
                Assert.Equal((HttpStatusCode)428, response.StatusCode);

            using (var globalAdminValidation = Authorized(HttpMethod.Post, $"/api/tournaments/{created.Id}/start",
                       adminLogin.Token!, "tour-scope-denied",
                       new TournamentActionRequest("scope-denied", created.Version, false, "not staff")))
            using (var response = await client.SendAsync(globalAdminValidation))
                Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

            Assert.Single(store.Tournaments(organizerLogin.Account!).Items);
            Assert.DoesNotContain(store.AdminAudit("security"), item => item.CorrelationId == "tour-scope-denied"
                && item.Reason == "scope-denied");
        }
        finally
        {
            if (server is not null)
            {
                await server.StopAsync();
                await server.DisposeAsync();
            }
            if (recorder is not null) await recorder.DisposeAsync();
            SqliteConnection.ClearAllPools();
            Environment.SetEnvironmentVariable("L12_LISTEN_HOST", previousHost);
            Directory.Delete(root, true);
        }
    }

    private static L12TournamentCreatePayload CreatePayload(IReadOnlyList<string>? referees = null,
        string deckVisibility = "after")
        => new("测试赛事", "swiss", "public", 16, null, "现行规则", "phase four",
            deckVisibility, "season", string.Empty, 50, 5, referees);

    private static L12AccountView Promote(L12PlatformStore store, L12AccountView admin, string username, string role)
    {
        var account = store.Register(username, "password-123").Account!;
        return store.Account(account.Id)!;
    }

    private static void MakeFriends(L12PlatformStore store, L12AccountView first, L12AccountView second)
    {
        Assert.True(store.SendFriendRequest(first.Id, second.Id).Success);
        Assert.True(store.ResolveFriendRequest(second.Id, first.Id, true).Success);
    }

    private static L12AdminAuditContext Context(string correlationId)
        => new(correlationId, "tournaments.manage", RequestMethod: "TEST", RequestPath: "/test/tournaments");

    private static L12AdminCommandEnvelope<T> Envelope<T>(string type, L12AccountView actor, string scope,
        long expectedVersion, T payload, string idempotencyKey, bool dryRun)
    {
        var commandId = Guid.NewGuid().ToString("N");
        return new L12AdminCommandEnvelope<T>(commandId, idempotencyKey, type, actor, DateTimeOffset.UtcNow,
            scope, "test", dryRun, expectedVersion, payload,
            Context(idempotencyKey) with { CommandId = commandId, IdempotencyKey = idempotencyKey,
                ExpectedVersion = expectedVersion, DryRun = dryRun });
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string path, string token,
        string correlationId, object? body = null)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add(L12CorrelationIds.HeaderName, correlationId);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }

    private static string TempRoot()
    {
        var path = Path.Combine(Path.GetTempPath(), $"l12-control-plane-phase-four-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return path;
    }
}
