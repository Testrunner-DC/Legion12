using System.Text;
using TwelveLegions.Server;

Console.Title = "Twelve Legions WebSocket Server";
Console.OutputEncoding = Encoding.UTF8;

// Reject an invalid storage mode before creating runtime directories or opening a database.
var privateDeckObjectPersistenceEnabled = L12PrivateDeckPersistenceStartup.Parse(
    Environment.GetEnvironmentVariable(L12PrivateDeckPersistenceStartup.EnvironmentKey));
var deploymentDrainEnabled = L12DeploymentDrainStartup.Parse(
    Environment.GetEnvironmentVariable(L12DeploymentDrainStartup.EnvironmentKey));
var chatEnabled = L12ChatStartup.Parse(
    Environment.GetEnvironmentVariable(L12ChatStartup.EnvironmentKey));

var port = args.FirstOrDefault(argument => int.TryParse(argument, out _)) is { } portArgument
    && int.TryParse(portArgument, out var parsedPort) ? parsedPort : 8080;
var sharedGalleryEnabled = L12SharedGalleryCatalog.EnabledForConfiguration(
    Environment.GetEnvironmentVariable(L12SharedGalleryCatalog.EnvironmentKey),
    Environment.GetEnvironmentVariable(L12TestRunStorageProfile.EnvironmentKey),
    Environment.GetEnvironmentVariable("L12_PUBLIC_BASE_URL"), port);
var dataPath = Path.Combine(AppContext.BaseDirectory, "TwelveLegions", "Data");
var runtimePath = Path.Combine(AppContext.BaseDirectory, "runtime");
var runtimeBuild = L12RuntimeBuildVersion.Capture();
var processMetricInstance = Guid.NewGuid();
Directory.CreateDirectory(runtimePath);
var deploymentDrain = L12DeploymentDrainStartup.Create(deploymentDrainEnabled, runtimePath,
    runtimeBuild);

var ephemeralTestMatches = L12TestRunStorageProfile.Prepare(runtimePath,
    Environment.GetEnvironmentVariable(L12TestRunStorageProfile.EnvironmentKey),
    Environment.GetEnvironmentVariable("L12_PUBLIC_BASE_URL"));
using var transportDiagnostics = L12SyntheticTransportDiagnostics.Create(ephemeralTestMatches,
    Environment.GetEnvironmentVariable(L12SyntheticTransportDiagnostics.EnvironmentKey));
if (ephemeralTestMatches)
    L12Log.Info("program", "Test-run match storage: ephemeral; previous match, replay and analytics data cleared.");

var catalog = L12Catalog.Load(dataPath);
await using var sharedGallery = L12SharedGalleryCatalog.Create(sharedGalleryEnabled, ephemeralTestMatches);
if (sharedGallery is not null) await sharedGallery.StartAsync();
var platform = new L12PlatformStore(Path.Combine(runtimePath, "platform.json"), catalog.PresetDecks,
    officialCards: catalog.Cards, officialAlternateArts: catalog.OfficialAlternateArts,
    officialCardProducts: catalog.CardProducts, sharedGallery: sharedGallery);
platform.TestRunAudioRowWrites = ephemeralTestMatches;
platform.ApplyPrivateDeckPersistenceStartup(privateDeckObjectPersistenceEnabled);
if (L12TestRunStorageProfile.AcceptanceDataEnabled(ephemeralTestMatches,
        Environment.GetEnvironmentVariable(L12TestRunStorageProfile.AcceptanceDataEnvironmentKey)))
{
    var fixtures = platform.EnsureTestRunAcceptanceFixtures();
    var rehearsalCreated = platform.EnsureTournamentRehearsalAccounts();
    if (rehearsalCreated > 0)
        L12Log.Info("program", $"Tournament rehearsal accounts seeded: {rehearsalCreated}");
    L12Log.Info("program", $"Test-run acceptance data: owner={fixtures.Owner}; "
                      + $"decks={fixtures.Decks}; publicDecks={fixtures.PublicDecks}; "
                      + $"guidedDecks={fixtures.GuidedDecks}; rankedPlayers={fixtures.RankedPlayers}; "
                      + $"rankedMatches={fixtures.RankedMatches}; activeMasters={fixtures.ActiveMasters}; "
                      + $"historicalHonors={fixtures.HistoricalHonors}.");
}

var bootstrapIndex = Array.FindIndex(args,
    argument => string.Equals(argument, "--bootstrap-second-approver", StringComparison.Ordinal));
if (bootstrapIndex >= 0)
{
    if (bootstrapIndex + 1 >= args.Length || string.IsNullOrWhiteSpace(args[bootstrapIndex + 1]))
    {
        L12Log.Error("program", "bootstrap_target_required: 请提供目标账号 ID");
        Environment.ExitCode = 2;
        return;
    }
    var credential = Environment.GetEnvironmentVariable("L12_SECOND_APPROVER_BOOTSTRAP_TOKEN") ?? string.Empty;
    var outcome = platform.BootstrapSecondApprover(args[bootstrapIndex + 1], credential);
    if (outcome.Success && outcome.Value is { } value)
        L12Log.Info("program", $"{outcome.Code}: {outcome.Message}; account={value.AccountId}; role={value.Role}; replayed={outcome.Replayed}");
    else
        L12Log.Error("program", $"{outcome.Code}: {outcome.Message}");
    Environment.ExitCode = outcome.Success ? 0 : 3;
    return;
}

await using var recorder = new MatchRecorder(Path.Combine(runtimePath, "matches.db"))
{
    TournamentReplayMayExpire = platform.TournamentReplayMayExpire
};
await recorder.InitializeAsync();
// 改名后同步对局记录库里的展示名（用户 2026-11-26：各处显示的名字都要跟随）。
platform.UsernameChanged += recorder.RenameAccountPlayers;

var rooms = new L12RoomManager(catalog, recorder, platform);
// 改名后把新名同步进房间会话，下一帧房间/对局投影即用新名（用户 2026-11-26：显示名跟随改名）。
platform.UsernameChanged += rooms.SyncAccountName;
if (deploymentDrain is not null) rooms.AttachDeploymentDrain(deploymentDrain);
var rankedRecovery = await rooms.RestoreRankedRoomsAsync();
L12Log.Info("program", $"Ranked recovery: settlements={rankedRecovery.SettlementsApplied}, "
                  + $"rooms={rankedRecovery.Restored}, invalid={rankedRecovery.Invalidated}, "
                  + $"failed={rankedRecovery.Failed}");
var rankedMasterTitleFacts = await recorder.ListRankedMasterTitleFactsAsync(DateTimeOffset.UtcNow);
var importedRankedMasterTitleFacts = platform.ImportRankedMasterTitleFacts(rankedMasterTitleFacts);
L12Log.Info("program", $"Ranked master title facts: authoritative={rankedMasterTitleFacts.Count}, "
                  + $"imported={importedRankedMasterTitleFacts}");
platform.ImportRankedMasterHistory(await recorder.ListRankingMatchesAsync(2000));
await using var server = new L12WebSocketServer(rooms, recorder, platform, catalog,
    null, null, null, null, null, null, null, transportDiagnostics, chatEnabled);

L12Log.Info("program", "Twelve Legions online battle server");
L12Log.Info("program", $"Loaded {catalog.Cards.Count} S1-S2 cards and {catalog.PresetDecks.Count} preset decks.");
await server.PrepareAdminSamplesAsync(ephemeralTestMatches,
    Environment.GetEnvironmentVariable(L12TestRunStorageProfile.AcceptanceDataEnvironmentKey));
await server.StartAsync(port);
var processMetricStart = L12ProcessMetricArchiveStartup.TryStart(runtimePath,
    runtimeBuild.ServerRelease, processMetricInstance,
    reason => L12Log.Error("program", $"Process metrics degraded: {reason}."),
    compressClosedDays: ephemeralTestMatches
        ? Environment.GetEnvironmentVariable("L12_TEST_COMPRESS_CLOSED_METRICS") == "1"
        : Environment.GetEnvironmentVariable("L12_PRODUCTION_COMPRESS_CLOSED_METRICS") != "0"
          && L12ResolvedProcessMetricArchiveRoot.TryResolve(runtimePath, out var archiveRoot, out _)
          && archiveRoot?.PhysicalArchivePath == "/opt/legion12-runtime/metrics/process");
var processMetricRuntime = processMetricStart.Runtime;
if (!processMetricStart.Started)
    L12Log.Error("program", $"Process metrics unavailable: {processMetricStart.Reason}.");

var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    stopped.TrySetResult();
};

await stopped.Task;
L12Log.Info("program", "Stopping server...");
var processMetricStop = processMetricRuntime?.StopAsync(TimeSpan.FromSeconds(2));
try { await server.StopAsync(); }
finally
{
    if (processMetricStop is not null && !await processMetricStop)
        L12Log.Error("program", $"Process metrics stopped: {L12ProcessMetricStartupReason.ShutdownIncomplete}.");
}
