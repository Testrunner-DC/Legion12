import './check-single-card-fields.mjs'
import './test-shared-ui-dependencies.mjs'
import './test-isolated-extensions.mjs'
import './test-seat-prompt-transitions.mjs'
import './test-visible-read-lifetime.mjs'
import './test-public-tournament-reads.mjs'
import './test-resource-labels.mjs'
import './test-placement-draft.mjs'
import './test-combat-selection.mjs'
import './test-payment-selection.mjs'
import './check-module-graph.mjs'
import './test-library-placement-recovery.mjs'
import './check-test-reads.mjs'
import './test-prompt-translation.mjs'
import './test-platform-site-content-reads.mjs'
import { existsSync, readFileSync, readdirSync } from 'node:fs'
import assert from 'node:assert/strict'
import { publicMasterSortingVerified } from './check-statistics-credibility.mjs'
import { normalizeArticleBlockIds, serializeArticleBody } from '../src/l12/site/articleBlocks.ts'
import { maintenanceCountdown } from '../src/l12/site/maintenanceCountdown.ts'
import { hasInvitationTemplate } from './vue-semantic-contract.mjs'
import './test-a3-site-shell-contract.mjs'
import './test-admin-global-analytics-date-contract.mjs'
import './test-canopic-relic-presentation.mjs'
import './test-deck-cover.mjs'
import './test-match-opening-presentation.mjs'
import './test-picker-detail-overlay.mjs'
import './test-pd-candidate-scroll.mjs'
import './test-admin-account-server-pages.mjs'
import { hasReadonlyReleaseArtifactSource, hasReadonlyReleaseRuntimeSnapshot } from './test-admin-release-capability.mjs'
import { hasProfileAuthTemplate, hasProfileStatusNoticeBeforeRank } from './profile-auth-template-contract.mjs'
import './test-a3-profile-auth-template-contract.mjs'
import './test-email-feature-disabled.mjs'
import { usesWhitelistedBugDiagnostic } from './test-feedback-draft-lifecycle.mjs'
import { hasMasterTitleBrandImage } from './ranked-brand-template-contract.mjs'
import './test-a3-ranked-brand-template-contract.mjs'
import { deckSnapshotGroups, deckSnapshotTemplateContract } from './deck-snapshot-template-contract.mjs'
import './test-a3-deck-snapshot-template-contract.mjs'
import { publicDeckConsumerTemplateContract, publicDeckAuthorActionsContract, publicDeckServerSummarySortContract } from './public-deck-consumer-template-contract.mjs'
import './test-a3-public-deck-consumer-template-contract.mjs'
import { publicDeckCounterBindingsContract } from './test-public-deck-counter-results.mjs'
import { privateEditorSavedPanelsContract, privateModeLegalityContract } from './private-deck-template-contract.mjs'
import './test-private-deck-template-contract.mjs'
import { hasReliableQueuedPayloadDispatch } from './transport-queue-source-contract.mjs'
import { gameOverPresentationHandoffContractVerified } from './test-spectator-game-over-presentation-handoff.mjs'
import './test-hot-deck-motion.mjs'
import './test-deck-motion-diagnostics.mjs'
import { deploymentAuthIsolationVerified } from './test-deployment-auth-isolation.mjs'
import { hasPersistentMobilePlayerIdentities, hasSharedBattleCardDetails, hasProportionalMobileActionSize } from './battle-usability-template-contract.mjs'
import { hasScopedZoneMovementMotion } from './test-zone-movement-motion-contract.mjs'

// These actual-template fixtures temporarily supply DOM constructors. Static
// sibling imports with top-level await can overlap their restore lifetimes.
// Run them after the original imports and serially; require exact restoration.
const queryFixtureGlobals = ['Document', 'ShadowRoot'].map(key => [key, Object.getOwnPropertyDescriptor(globalThis, key)])
await import('./test-admin-bug-server-pages.mjs')
await import('./test-admin-command-server-pages.mjs')
await import('./test-tournament-ruling-policy.mjs')
await import('./test-activation-cancellation-selection.mjs')
await import('./test-prompt-command-behavior.mjs')
await import('./test-graveyard-passive-wait-access-20261028.mjs')
await import('./test-response-target-highlights.mjs')
await import('./test-trial-ability-snapshot.mjs')
await import('./test-deck-image-preview.mjs')
for (const [key, before] of queryFixtureGlobals) {
  const after = Object.getOwnPropertyDescriptor(globalThis, key)
  if (['value', 'get', 'set', 'writable', 'enumerable', 'configurable'].some(field => before?.[field] !== after?.[field]))
    throw new Error(`Query template fixture leaked global ${key}`)
}

// Git 在 Windows 工作区可能检出 CRLF；契约按语义比较换行，不改写被检查的源文件。
const read = path => readFileSync(new URL(path, import.meta.url), 'utf8').replace(/\r\n?/g, '\n')
// Language is an account/browser preference, never a per-panel filter.
const settingsLanguage = 'l12/site/L12SettingsModal.vue'
const languageEntries = []
for (const relative of readdirSync(new URL('../src/', import.meta.url), { recursive: true })) {
  const file = relative.replaceAll('\\', '/')
  if (!/\.(?:vue|tsx?)$/.test(file) || file === 'l12/i18n/language.ts') continue
  const text = read('../src/' + file)
  if (/\b(?:changeLanguage|setLanguage)\b|card-text-language|<option\b[^>]*\bvalue=["'](?:zh(?:-CN)?|en|ja)["']|<select\b[^>]*(?:语言|語言|言語|language|locale)/i.test(text))
    languageEntries.push(file)
}
assert.deepEqual(languageEntries, [settingsLanguage], 'Only Settings may offer language selection')
assert.equal(read('../src/' + settingsLanguage).match(/@change="changeLanguage"/g)?.length, 1)
const shell = read('../src/l12/site/SiteShell.vue')
const releasePage = read('../src/l12/site/AdminReleasesPage.vue')
const generatedPlayerRelease = read('../src/l12/site/generatedPlayerRelease.ts')
const releaseLedgerScript = read('../../scripts/release-ledger.mjs')
const mainNav = shell.match(/const mainNav = \[[\s\S]*?\n\]/)?.[0] ?? ''
const battleNav = shell.match(/const battleNav = \[[\s\S]*?\n\]/)?.[0] ?? ''
const router = read('../src/router/index.ts')
const boardComponent = read('../src/l12/game/GameBoard.vue')
const blockingPromptTransactionSource = boardComponent.slice(boardComponent.indexOf('const blockingPromptIdentity = computed('),
  boardComponent.indexOf('watch(blockingPromptIdentity'))
const boardMobileStyle = read('../src/l12/game/GameBoard.mobile.css')
const mobileActionDockStyle = read('../src/l12/game/MobileBattleDock.css')
const board = `${boardComponent}\n${boardMobileStyle}`
// B5 模板分区：区域先后不再依赖「同一份源码里的 indexOf」，而是按真实渲染顺序登记。
// 分区把某个区域搬进子组件后，只需在这里保持登记顺序；marker 必须能在宿主或子组件中找到，
// 否则视为区域被删或改名而报错（防止顺序清单悄悄失真）。
const BOARD_SECTION_MARKERS = {
  'left-disaster': 'data-ui-contract="left-current-disaster"',
  'left-detail-layout': 'class="left-detail-layout"',
  'selected-card-inspector-anchor': 'data-ui-contract="selected-card-inspector-anchor"',
}
const BOARD_SECTION_ORDER = ['left-disaster', 'left-detail-layout', 'selected-card-inspector-anchor']
// 已下沉到子组件的区域源码也参与 marker 查找（当前为空；分区时把新组件内容加进来）。
const boardDisasterHelpers = existsSync(new URL('../src/l12/game/board/disasterState.ts', import.meta.url))
  ? read('../src/l12/game/board/disasterState.ts')
  : ''
const boardExtractedSources = [boardDisasterHelpers,
  existsSync(new URL('../src/l12/game/board/disasterEvents.ts', import.meta.url)) ? read('../src/l12/game/board/disasterEvents.ts') : '',
  existsSync(new URL('../src/l12/game/board/promptSelectedLabel.ts', import.meta.url)) ? read('../src/l12/game/board/promptSelectedLabel.ts') : '',
  existsSync(new URL('../src/l12/game/board/statusTexts.ts', import.meta.url)) ? read('../src/l12/game/board/statusTexts.ts') : '',
  existsSync(new URL('../src/l12/game/board/useInspectorFloat.ts', import.meta.url)) ? read('../src/l12/game/board/useInspectorFloat.ts') : ''].join('\n')
const boardSearchSpace = `${board}\n${boardExtractedSources}`
const boardSectionIndex = key => {
  const index = BOARD_SECTION_ORDER.indexOf(key)
  if (index < 0) throw new Error(`UI 契约：未登记的对局板区域 ${key}；请在 BOARD_SECTION_ORDER 登记`)
  const marker = BOARD_SECTION_MARKERS[key]
  if (!boardSearchSpace.includes(marker)) throw new Error(`UI 契约：对局板区域 ${key} 的标记不在源码中（${marker}）`)
  return index
}
// 清单自检：顺序清单与标记表必须一一对应，且每一项都要真的能被找到，
// 避免分区搬迁后清单悄悄留下死条目（那会让顺序断言变成永远通过的假守护）。
if (Object.keys(BOARD_SECTION_MARKERS).sort().join('|') !== [...BOARD_SECTION_ORDER].sort().join('|')) {
  throw new Error('UI 契约：BOARD_SECTION_ORDER 与 BOARD_SECTION_MARKERS 的键不一致')
}
for (const key of BOARD_SECTION_ORDER) boardSectionIndex(key)
// B5：排位身份展示助手已下沉到 board/battleIdentity.ts；契约改为同时覆盖宿主与模块，
// 保证「对战摘要复用同一套身份徽章判定」这条不因搬文件而丢失。
const boardIdentityHelpers = existsSync(new URL('../src/l12/game/board/battleIdentity.ts', import.meta.url))
  ? read('../src/l12/game/board/battleIdentity.ts')
  : ''
const mobileViewportStyle = read('../src/l12/mobileViewport.css')
const mobileViewportCheck = read('./test-mobile-viewport.mjs')
const phaseTrack = read('../src/l12/game/PhaseTrack.vue')
const battleLog = read('../src/l12/game/BattleEventLog.vue')
const battleLogViewModel = read('../src/l12/game/logViewModel.ts')
const combatProjection = battleLogViewModel.split('function projectCombat(')[1]?.split('export function projectLog')[0] ?? ''
const battleDock = read('../src/l12/game/BattleUtilityDock.vue')
const actionLayer = read('../src/l12/game/ActionPresentationLayer.vue')
const actionPresentation = read('../src/l12/game/actionPresentation.ts')
const actionAudio = read('../src/l12/game/useL12ActionAudio.ts')
const zoneMovementLayer = read('../src/l12/game/ZoneMovementPresentationLayer.vue')
const cardStateTransitionLayer = read('../src/l12/game/CardStateTransitionLayer.vue')
const combatMotionLayer = read('../src/l12/game/CombatMotionPresentationLayer.vue')
const visualTransitionProjection = read('../src/l12/game/visualTransitionProjection.ts')
const osirisVictory = read('../src/l12/game/OsirisVictorySequence.vue')
const indexHtml = read('../index.html')
const faviconPath = new URL('../public/favicon.png', import.meta.url)
const blackLotusPath = new URL('../public/assets/l12/special/logo/black-lotus.png', import.meta.url)
const globalStyle = read('../src/style.css')
const siteUiSystem = read('../src/l12/site/uiSystem.css')
const openingFaceoff = read('../src/l12/game/OpeningFaceoff.vue')
const prompt = read('../src/l12/game/PromptOverlay.vue')
const libraryOrder = read('../src/l12/game/LibraryOrder.vue')
const promptPlayerCopy = read('../src/l12/game/promptPlayerCopy.ts')
const promptCardCandidate = read('../src/l12/game/PromptCardCandidate.vue')
const matchRecords = read('../src/l12/MatchRecords.vue')
const replayPage = read('../src/l12/ReplayPage.vue')
const replayOutcome = read('../src/l12/replayOutcome.ts')
const replayModel = read('../src/l12/replayModel.ts')
const visualLayoutCheck = read('./verify-batch253-visual.mjs')
const responsiveTypeCheck = read('./verify-batch282-responsive-type.mjs')
const gameActions = read('../src/l12/game/GameActions.vue')
const battleStackSource = read('../src/l12/game/BattleStackBar.vue')
const lobby = read('../src/l12/site/BattleHubPage.vue')
const rankings = read('../src/l12/site/RankingsPage.vue')
const rankedIdentityBadge = read('../src/l12/RankedIdentityBadge.vue')
const rankedTicker = read('../src/l12/site/RankedBroadcastTicker.vue')
const rankedPlayback = read('../src/l12/site/rankedBroadcastPlayback.ts')
const adminOperations = read('../src/l12/site/AdminOperationsPanel.vue')
const seasonConfigurationEditor = read('../src/l12/site/SeasonConfigurationEditor.vue')
const disasterPoolPicker = read('../src/l12/site/DisasterPoolPicker.vue')
const savedDeckSelector = read('../src/l12/SavedDeckSelector.vue')
const deckEditor = read('../src/l12/L12DeckEditor.vue')
const gamePage = read('../src/l12/GamePage.vue')
const app = read('../src/App.vue')
const noticeRail = read('../src/l12/site/siteNotifications.css')
const notificationSurfaces = ['FriendChallengeNotifications','RankedIntegrityNotice','FriendRequestNotifications']
  .map(name => read('../src/l12/site/' + name + '.vue'))
const taskNavigation = read('../src/l12/site/AdminPage.vue')
const sharedWaitingStyle = read('../src/l12/site/uiSystem.css')
const siteLoading = read('../src/l12/site/SiteLoading.vue')
const friendChallengeNotifications = read('../src/l12/site/FriendChallengeNotifications.vue')
const gameReentry = read('../src/l12/gameReentry.ts')
const backgroundMusic = read('../src/l12/backgroundMusic.ts')
const settingsModal = read('../src/l12/site/L12SettingsModal.vue')
const bugFeedbackEntry = read('../src/l12/site/bugFeedbackEntry.ts')
const battleResumeActions = read('../src/l12/site/BattleResumeActions.vue')
const deckConstructionBrowser = read('../src/l12/site/DeckConstructionBrowser.vue')
const catalogCardDetails = read('../src/l12/CatalogCardDetails.vue')
const rulesCardSummary = read('../src/l12/site/RulesCardSummary.vue')
const homePublishedCache = read('../src/l12/site/homePublishedCache.ts')
const mainEntry = read('../src/main.ts')
const paymentSelection = read('../src/l12/game/board/paymentSelection.ts')
const moraleDecision = read('../src/l12/game/board/moraleDecision.ts')
const playerMat = read('../src/l12/game/PlayerMat.vue')
const boardSource = read('../src/l12/game/GameBoard.vue')
const battlePlayerIdentity = read('../src/l12/game/BattlePlayerIdentity.vue')
const handArea = read('../src/l12/game/HandArea.vue')
const playerTurnClock = read('../src/l12/game/PlayerTurnClock.vue')
const adminIntegrity = read('../src/l12/site/AdminRankedIntegrityPanel.vue')
const graveyardOverlay = read('../src/l12/game/GraveyardOverlay.vue')
const masterOverlay = read('../src/l12/game/MasterOverlay.vue')
const activePanel = read('../src/l12/game/ActiveAbilityPanel.vue')
const globalBugFeedback = read('../src/l12/site/GlobalBugFeedback.vue')
const specialAssets = read('../src/l12/specialAssets.ts')
const cardTile = read('../src/l12/CardTile.vue')
const roundCardImage = read('../src/l12/RoundCardImage.vue')
const cardPresentation = read('../src/l12/cardPresentation.ts')
const factionPresentation = read('../src/l12/factionPresentation.ts')
const l12Types = read('../src/l12/types.ts')
const cardArchive = read('../src/l12/CardArchive.vue')
const mobileDeferredCardImage = read('../src/l12/MobileDeferredCardImage.vue')
const cardDetailContent = read('../src/l12/CardDetailContent.vue')
const cardArchiveVersions = read('../src/l12/cardArchiveVersions.ts')
const galleryMarkup = cardArchive.match(/<template v-else>([\s\S]*?)<div v-if="!filteredGallery\.length"/)?.[1] ?? ''
const sandbox = read('../src/l12/site/SandboxPage.vue')
const gmPanel = read('../src/l12/game/GmPanel.vue')
const sandboxPicker = read('../src/l12/SingleCardPicker.vue')
const l12Net = read('../src/l12/net.ts')
const adminPage = readdirSync(new URL('../src/l12/site/', import.meta.url))
  .filter(name => /^Admin.*\.vue$/.test(name))
  .map(name => read(`../src/l12/site/${name}`)).join('\n')
const adminSections = read('../src/l12/site/adminSections.ts')
const adminAlternateArts = read('../src/l12/site/AdminAlternateArtsPanel.vue')
const adminAccountPicker = read('../src/l12/site/AdminAccountPicker.vue')
const constructionRuleEditor = read('../src/l12/site/ConstructionRuleEditor.vue')
const adminArticles = read('../src/l12/site/AdminArticlesPanel.vue')
const adminSiteContent = read('../src/l12/site/AdminSiteContentPanel.vue')
const mediaUploadField = read('../src/l12/site/MediaUploadField.vue')
const articleDocumentEditor = read('../src/l12/site/ArticleDocumentEditor.vue')
const articleCaptionTextareas = [...articleDocumentEditor.matchAll(/<textarea\b[^>]*>/g)].map(match => match[0])
const articleHasOnlyCaptionTextarea = articleCaptionTextareas.length === 1 && articleCaptionTextareas.every(tag =>
  tag.includes('v-model="cardCaption"') && tag.includes('maxlength="500"'))
const articleBlockModel = read('../src/l12/site/articleBlocks.ts')
const articleRenderer = read('../src/l12/site/ArticleContentRenderer.vue')
const adminMatches = read('../src/l12/site/AdminMatchesPanel.vue')
const adminCardAnalytics = read('../src/l12/site/AdminCardAnalyticsPanel.vue')
const cardEffectEvidence = read('../src/l12/site/CardEffectEvidence.vue')
const outcomePanel = read('../src/l12/site/AnalyticsOutcomes.vue')
const analyticsSql = read('../../服务端WebSocket/TwelveLegions/MatchRecorder.CardAnalytics.cs')
const eligibilitySql = analyticsSql.slice(analyticsSql.indexOf('private static string AnalyticsEligibleSelect('),
  analyticsSql.indexOf('private static async Task<L12AnalyticsOutcomes?> PrepareAnalyticsScopeAsync('))
const endingSql = read('../../服务端WebSocket/TwelveLegions/MatchRecorder.AnalyticsOutcomes.cs')
const recentSql = read('../../服务端WebSocket/TwelveLegions/MatchRecorder.CardAnalyticsExecution.cs')
const effectOverview = cardEffectEvidence.match(/<section class="effect-overview"[\s\S]*?<\/section>/)?.[0] ?? ''
const adminMasterAnalytics = read('../src/l12/site/AdminMasterAnalyticsPanel.vue')
const masterMatchupMatrix = read('../src/l12/site/MasterMatchupMatrix.vue')
const deckSnapshotViewer = read('../src/l12/site/DeckSnapshotViewer.vue')
const matchGovernance = read('../src/l12/matchGovernance.ts')
const adminMatchGovernance = read('../src/l12/site/AdminMatchGovernancePanel.vue')
const friendsPage = read('../src/l12/site/FriendsPage.vue')
const socialPopover = read('../src/l12/site/SocialPopover.vue')
const friendResource = read('../src/l12/friendResource.ts')
const maintenanceTicker = read('../src/l12/site/MaintenanceTicker.vue')
const officialHome = read('../src/l12/site/OfficialHomePage.vue')
const newsPage = read('../src/l12/site/NewsPage.vue')
const homeContent = read('../src/l12/site/homeContent.ts')
const profilePage = read('../src/l12/site/ProfilePage.vue')
const recoveryPage = read('../src/l12/site/AccountRecoveryPage.vue')
const ruleCenter = read('../src/l12/site/RuleCenterPage.vue')
const platform = read('../src/l12/platform.ts')
const siteContentContracts = read('../src/l12/platformSiteContentContracts.ts')
const audioPreferencesModule = read('../src/l12/audioPreferences.ts')
const decks = read('../src/l12/decks.ts')
const openingHandEligibility = read('../src/l12/openingHandEligibility.ts')
const deckOrdering = read('../src/l12/deckOrdering.ts')
const deckShare = read('../src/l12/site/deckShare.ts')
const deckLibrary = read('../src/l12/site/DeckLibraryPage.vue')
const publicDeckDetail = read('../src/l12/site/PublicDeckDetailPage.vue')
const deckProfile = read('../src/l12/DeckProfile.vue')
const tournamentCenter = read('../src/l12/site/AdminTournamentWorkbench.vue')
const wsSmoke = read('../../scripts/ws-smoke.mjs')
const wsServer = read('../../服务端WebSocket/TwelveLegions/L12WebSocketServer.cs')
const siteContentStore = read('../../服务端WebSocket/TwelveLegions/L12PlatformStore.SiteContent.cs')
function hasAtomicMediaPreparation(source) {
  const start = source.indexOf('private L12SiteMediaView UploadSiteMediaCore(')
  const end = source.indexOf('public IReadOnlyList<L12SiteMediaView> AdminSiteMedia(', start)
  if (start < 0 || end <= start) return false
  const body = source.slice(start, end)
  const prepare = body.indexOf('var prepared = PrepareImmutableMediaGroup(')
  const commitGate = body.indexOf('lock (_gate)', prepare)
  const publish = body.indexOf('PublishImmutableMediaGroup(prepared);')
  const add = body.indexOf('_data.SiteMedia.Add(row);')
  const save = body.indexOf('Save();')
  return prepare >= 0 && commitGate > prepare && publish > commitGate && add > publish && save > add
    && ['upload.Original', 'desktopWebp', 'mobileWebp', 'thumbnailWebp'].every(input =>
      body.slice(prepare, commitGate).includes(`new PendingMediaFile(${input},`))
}
assert(hasAtomicMediaPreparation(siteContentStore), 'actual upload must prepare all variants then publish/save under the original gate')
for (const mutate of [
  source => source.replace('var prepared = PrepareImmutableMediaGroup(', 'var prepared = MissingPreparation('),
  source => source.replace('PublishImmutableMediaGroup(prepared);', '/* missing publication */'),
  source => source.replace('PublishImmutableMediaGroup(prepared);', '_data.SiteMedia.Add(row); PublishImmutableMediaGroup(prepared);'),
  source => source.replace('PublishImmutableMediaGroup(prepared);', 'Save(); PublishImmutableMediaGroup(prepared);'),
  source => source.replace('new PendingMediaFile(mobileWebp,', 'new PendingMediaFile(thumbnailWebp,'),
]) {
  const changed = mutate(siteContentStore)
  assert.notEqual(changed, siteContentStore, 'media mutation must alter the actual implementation')
  assert.equal(hasAtomicMediaPreparation(changed), false, 'missing/reordered media group work must be rejected')
}
const alternateArtStore = read('../../服务端WebSocket/TwelveLegions/L12PlatformStore.AlternateArts.cs')
const articleStore = read('../../服务端WebSocket/TwelveLegions/L12PlatformStore.Articles.cs')
const l12PromptModel = read('../../服务端WebSocket/TwelveLegions/Models.cs')
const l12PromptSetup = read('../../服务端WebSocket/TwelveLegions/L12PromptsAndSetup.cs')
const l12TrialAdvancePlans = read('../../服务端WebSocket/TwelveLegions/L12TrialAdvanceEffectPlans.cs')
const l12GameEngine = read('../../服务端WebSocket/TwelveLegions/L12GameEngine.cs')
const l12AdminControlPlane = read('../../服务端WebSocket/TwelveLegions/L12AdminControlPlane.cs')
const l12StructuredSemantics = read('../../服务端WebSocket/TwelveLegions/L12StructuredCardRules.StatusSemantics.cs')
const l12OperationsStore = read('../../服务端WebSocket/TwelveLegions/L12PlatformStore.Operations.cs')
const l12ServerDirectory = new URL('../../服务端WebSocket/TwelveLegions/', import.meta.url)
const l12ServerSources = readdirSync(l12ServerDirectory, { withFileTypes: true })
  .filter(entry => entry.isFile() && entry.name.endsWith('.cs'))
  .map(entry => readFileSync(new URL(entry.name, l12ServerDirectory), 'utf8').replace(/\r\n?/g, '\n'))
  .join('\n')
const internalModeChoices = [...new Set([...l12ServerSources.matchAll(/"(mode:[a-z0-9_-]+)"/g)].map(match => match[1]))]
const centralModeChoiceLabels = new Map([...l12PromptSetup.matchAll(/\["(mode:[a-z0-9_-]+)"\]\s*=\s*"([^"]+)"/g)]
  .map(match => [match[1], match[2]]))
const playerChoiceLabelLiterals = [...l12ServerSources.matchAll(/\["(?:mode:[a-z0-9_-]+|yes|no|skip)"\]\s*=\s*"([^"]+)"/g)]
  .map(match => match[1])
const inventedChoiceLabel = /(?:普通模式|强模式|选择效果模式|追加第二段效果|发动追加效果|不发动追加效果|只(?:结算|执行)|追加消耗|并强化军团|抽牌段)/
const cacheEnvironment = read('../../ops/windows/Initialize-L12BuildEnvironment.ps1')
const windowsVerify = read('../../ops/windows/verify-l12.ps1')
const changeGate = read('../../scripts/verify-l12-change.ps1')
const windowsDeploy = read('../../ops/windows/deploy-l12.ps1')
const deployTarget = read('../../ops/windows/L12DeployTarget.ps1')
if (!windowsVerify.includes('Source = "ops\\windows\\L12DeployTarget.ps1"; Target = "ops\\windows\\L12DeployTarget.ps1"')) {
  throw new Error('隔离发布构建必须复制部署目标校验文件，不得跳过新服务器白名单与指纹门禁。')
}
const serverDeploy = read('../../ops/server/deploy-l12-release.sh')
const nginxSite = read('../../ops/server/legion12-testrun.nginx')
const nginxHttpSite = read('../../ops/server/legion12-testrun-http.nginx')
const nginxTestrunPath = read('../../ops/server/legion12-testrun-path.nginx')
const nginxSharePages = read('../../ops/server/nginx-l12-share-pages.conf')
const activateSharePages = read('../../ops/server/activate-l12-share-pages.sh')
const bugQueue = read('../../ops/windows/Get-L12BugQueue.ps1')
const s1Cards = JSON.parse(read('../public/data/l12/cards.s1.json'))
const starterCards = JSON.parse(read('../public/data/l12/cards.st.json'))
const s2Cards = JSON.parse(read('../../服务端WebSocket/TwelveLegions/Data/cards.s2.json'))
const archiveAssetCards = JSON.parse(read('../../服务端WebSocket/TwelveLegions/Data/card-archive-assets.json')).cards
const presentationGalleryAssets = archiveAssetCards.filter(card => card.id !== 'S02-05C1B'
  && [/^S\d{2}-\d{4}[a-z]$/, /^S\d{2}-\d{2}[CM]\d+A$/, /^ST\d{2}-C1st$/].some(pattern => pattern.test(card.id)))
const moraleIdentities = JSON.parse(read('../../服务端WebSocket/TwelveLegions/Data/morale-identities.json'))
const olympusDefaultMorale = s2Cards.find(card => card.id === 'S02-05C1')
const olympusAlternateArt = s2Cards.find(card => card.id === 'S02-05C1A')
const naturalGift = starterCards.find(card => card.id === 'ST06-10')

const confirmedS1DisasterLevels = {
  'S01-0304': 2,
  'S01-0305': 1,
  'S01-0306': 1,
  'S01-0307': 1,
  'S01-0308': 1,
  'S01-0406': 1,
}
const siteWorkbenchSources = [adminSiteContent, adminArticles, mediaUploadField, articleDocumentEditor]
const hasUndersizedSiteWorkbenchText = siteWorkbenchSources.some(source =>
  /font-size\s*:\s*(?:[0-9]|1[01])px|font\s*:[^;{}]*\s(?:[0-9]|1[01])px/.test(source))
const maintenanceNow = Date.parse('2026-09-07T12:00:00Z')
const scheduledMaintenance = maintenanceCountdown({ enabled: true, message: '维护提示', broadcastMessage: '计划广播', startsAt: '2026-09-07T13:01:01Z' }, maintenanceNow)
const endingMaintenance = maintenanceCountdown({ enabled: true, message: '维护提示', broadcastMessage: '', startsAt: '2026-09-07T11:00:00Z', endsAt: '2026-09-07T12:01:01Z' }, maintenanceNow)
const openEndedMaintenance = maintenanceCountdown({ enabled: true, message: '维护提示', broadcastMessage: '' }, maintenanceNow)
const deckSnapshotContract = deckSnapshotTemplateContract({
  adminMatches, adminMasterAnalytics, deckSnapshotViewer, deckConstructionBrowser,
})
const deckSnapshotContractPassed = deckSnapshotGroups(deckSnapshotContract)
  .every(([, predicates]) => predicates.every(Boolean))
const publicDeckConsumerContract = publicDeckConsumerTemplateContract({ publicDeckDetail, deckConstructionBrowser })

const contracts = [
  [handArea.includes("'dense-fan': denseFan") && handArea.includes('!props.mobileLayout && cardCount.value > 6')
    && boardMobileStyle.includes('mobile-primary-hand[data-l12-native-scroll-arrows=true]')
    && boardMobileStyle.includes('padding-inline:var(--l12-scroll-gutter-start) var(--l12-scroll-gutter-end)'),
    '密集扇形仅调整桌面明牌，手机手牌需为首尾滚动箭头让位'],
  [boardComponent.includes('--l12-board-unit') && boardMobileStyle.includes('min-height:max(24px,calc(var(--l12-mobile-resource-summary-h)')
    && mobileActionDockStyle.includes('button[data-tutorial-action="end-turn"] { font-size:12px'),
    '场牌字号按舞台缩放，手机阵营效果保留触区且结束回合使用独立字号'],
  [gamePage.includes('battlePlayerConnection(l12State, opposingSeat(game.value, game.value.you))') && boardComponent.includes('battlePlayerConnection(l12State, playerIndex)'),
    '导航与对战资料共用同一连接状态，计时快照优先且断开不可回退为在线'],
  [handArea.includes('width:max-content;white-space:nowrap') && /mobile-primary-hand :deep\(\.card-power\) \{[^}]*right:auto !important/.test(boardMobileStyle),
    '手牌兵力底条按数字宽度居中，手机不可同时约束左右边距'],
  [gameActions.includes('<small v-else class="action-actor-badge opponent">等待对方操作</small>') && !boardComponent.includes('<h3>操作</h3>'),
    '等待提示应独立于被折叠的说明段落，操作区只显示一次行动方'],
  [deploymentAuthIsolationVerified, '同源正式与测试登录必须按不可变部署路径隔离，测试不继承或删除正式旧键，登录／退出／刷新及不同挂载互不覆盖'],
  [mainEntry.includes("import './l12/site/uiSystem.css'")
    && shell.includes('data-l12-ui-system="site-v1"')
    && siteUiSystem.includes('--l12-ui-panel:') && siteUiSystem.includes('--l12-ui-control:')
    && siteUiSystem.includes('--l12-ui-radius-lg:') && siteUiSystem.includes('--l12-ui-shadow-dialog:')
    && siteUiSystem.includes('Immersive battle/replay and deck-editor'),
  '普通站点页面必须共用图鉴/主页基准的颜色、面板、控件、圆角、间距与弹框令牌，并与沉浸式对战/回放/构筑几何隔离'],
  [gmPanel.includes('SingleCardPicker') && adminCardAnalytics.includes('SingleCardPicker')
    && adminAlternateArts.includes('SingleCardPicker') && constructionRuleEditor.includes('SingleCardPicker')
    && boardComponent.includes('SingleCardPicker')
    && ![gmPanel, adminCardAnalytics, adminAlternateArts, constructionRuleEditor, boardComponent]
      .some(source => source.includes('SandboxCardPicker') || source.includes('FilteredSingleCardPicker')),
  'GM、单卡分析、异画、构筑规则和自定天灾必须复用唯一共享单卡选择器'],
  [scheduledMaintenance?.phase === 'scheduled' && scheduledMaintenance.countdown === '距离维护开始 01:01:01'
    && scheduledMaintenance.message === '维护提示'
    && endingMaintenance?.phase === 'active' && endingMaintenance.countdown === '距离维护结束 00:01:01'
    && openEndedMaintenance?.countdown === '维护进行中 · 结束时间待定'
    && maintenanceCountdown({ enabled: false, message: '旧计划', broadcastMessage: '', startsAt: '2026-09-07T13:00:00Z' }, maintenanceNow) === null
    && maintenanceCountdown({ enabled: true, message: '已结束', broadcastMessage: '', endsAt: '2026-09-07T12:00:00Z' }, maintenanceNow) === null,
    '维护倒计时必须区分计划、有限维护、无结束时间、停用及已结束状态'],
  [mainNav.includes("{ to: '/cards', icon: 'archive', label: '图鉴' }") && !mainNav.includes("label: '卡牌图鉴'")
    && battleNav.includes("{ to: '/', icon: 'home', label: '主页' }")
    && battleNav.includes("{ to: '/battle/tournaments', icon: 'tournament', label: '赛事' }")
    && battleNav.includes("{ to: '/battle/rankings', icon: 'ranking', label: '排行' }")
    && battleNav.includes("{ to: '/battle/records', icon: 'records', label: '对局' }")
    && shell.includes('.site-nav{display:flex;flex:1;min-height:0;flex-direction:column;justify-content:flex-start;overflow-y:auto}')
    && shell.includes('.site-shell{--nav-w:72px}')
    && shell.includes('@media(max-width:700px),(max-height:640px)')
    && shell.includes('.site-sidebar{width:min(184px,84vw)}') && !shell.includes('bottom:auto;max-height:')
    && shell.includes('.site-utilities{display:flex;flex:0 0 auto;flex-direction:column;align-items:center;gap:2px;padding:4px 0')
    && shell.includes('.site-utilities button{position:relative;display:grid;width:44px;min-width:44px;height:44px;min-height:44px;place-items:center;padding:0')
    && (shell.match(/grid-template-columns:repeat\(2,44px\);grid-auto-rows:44px;justify-content:center;gap:2px;padding:4px/g) ?? []).length === 2
    && !shell.includes('grid-template-columns:repeat(4,') && !shell.includes('justify-content:center}.site-nav'),
    '官网与对战侧栏横向收窄且保持通高；桌面四项纵列、移动和短屏两列与完整图标命中区不变'],
  [moraleIdentities.length === 6
    && moraleIdentities.every(identity => identity.displayName.startsWith('士气·') && !identity.canonicalCardId.startsWith('ST'))
    && moraleIdentities.find(identity => identity.faction === 'olympus')?.canonicalCardId === 'S02-05C1'
    && moraleIdentities.find(identity => identity.faction === 'olympus')?.godPowerCardId === 'S02-05C1'
    && moraleIdentities.find(identity => identity.faction === 'olympus')?.godPowerDisplayNumber === 'S02-05C1(B)'
    && moraleIdentities.find(identity => identity.faction === 'otherworld')?.canonicalCardId === 'S02-06C1'
    && decks.includes('morale-identities.json') && decks.includes('canonicalMoraleCardId')
    && cardArchive.includes('loadCardArchiveCatalog') && sandboxPicker.includes('loadDeckCatalog'), '所有页面与运行时必须共用权威阵营士气身份，ST版本不得抢占基准，奥林匹斯普通士气与神力反面必须保持分离'],
  [decks.includes('export async function loadCardArchiveCatalog()') && decks.includes('productInclusionsByCardId.has(card.cardNo)')
    && decks.includes('cardArchiveAssets.forEach') && !decks.includes("if (card.id === 'S02-05C1') return 'S02-05C1(B)'")
    && decks.includes('const catalogById = new Map(catalog.map(card => [card.id, card]))')
    && decks.includes('const base = byId.get(asset.baseCardId) ?? catalogById.get(asset.baseCardId)')
    && decks.includes('archiveBaseCardId: asset.baseCardId')
    && cardArchive.includes('groupArchiveCards(catalogCards.value)') && cardArchive.includes('entry.versions.some(card =>')
    && cardArchive.includes('const catalogAlternateArts = computed(() => galleryArts.value)')
    && cardArchive.includes('alternateArtArchiveName(base.nameZh, art.displayName)')
    && !cardArchive.includes('alternateArtApi.mine()')
    && !cardArchive.includes('ownedArts')
    && cardArchiveVersions.includes("byId.get(card.archiveBaseCardId ?? '')")
    && cardDetailContent.includes('props.card.products') && cardDetailContent.includes('收录产品')
    && cardDetailContent.includes('v-if="showCatalogOnly"')
    && cardArchive.includes('page.value === \'gallery\' ? galleryCards.value.length : logicalCards.value.length')
    && !cardArchive.includes('/ {{ cards.length }} 张'), '卡牌图鉴必须按权威收录产品载入展示用异画、区分奥林匹斯士气与神力编号、按任一版本搜索筛选，并按当前子页口径计数'],
  [cardArchiveVersions.includes('compareArchiveVersions') && cardArchiveVersions.includes('Number(Boolean(a.archiveBaseCardId)) - Number(Boolean(b.archiveBaseCardId))')
    && cardArchiveVersions.includes('productRank(a.product)')
    && cardArchiveVersions.includes('rarityValue(a.rarity)') && cardArchiveVersions.includes("if (!rarity?.trim()) return 100")
    && cardArchiveVersions.includes('defaultVersion: versions[0]'), '逻辑卡默认版本必须先选无异画基底的规则卡，再稳定按最早产品、最低已知罕贵度及卡号排序；异画不得抢占默认卡图'],
  [cardArchive.includes('class="archive-card-image"') && cardArchive.includes('class="archive-version-arrow previous"')
    && cardArchive.includes('class="archive-version-arrow next"') && cardArchive.includes('@click.stop="cycleVersion(entry, -1)"')
    && cardArchive.includes('@click.stop="cycleVersion(entry, 1)"') && cardArchive.includes(':card-id="displayedVersion(entry).id"')
    && cardArchive.includes(':card="selectedDetailCard"') && cardDetailContent.includes(':card-id="card.id"')
    && !cardDetailContent.includes('archive-version-arrow')
    && globalStyle.includes('.archive-version-arrow{') && globalStyle.includes('background:transparent'), '卡牌图鉴必须在中间结果卡图上以左右透明三角切换版本，并同步更新卡位与详情；详情区不得保留第二套切换按钮'],
  [presentationGalleryAssets.length === 41
    && presentationGalleryAssets.every(card => card.baseCardId && card.id !== 'S02-05C1B')
    && s2Cards.some(card => card.id === 'S02-05C1A')
    && cardArchive.includes("card.id !== 'S02-05C1B'")
    && cardArchive.includes("Boolean(card.archiveBaseCardId) || card.id === 'S02-05C1A'")
    && (cardArchive.includes('cards.value.filter(isGalleryVariant)')
      || cardArchive.includes('regularDisplayCards.value.filter(isGalleryVariant)'))
    && cardArchive.includes('v-for="card in filteredGallery" :key="card.id"')
    && !galleryMarkup.includes('archive-version-arrow'), '画廊必须逐卡展示41张登记展示资源与S02-05C1A，共42张异画；主宰异画编号不得写死为M1A；S02-05C1A在图鉴并入默认士气S02-05C1的版本切换、在画廊独立展示，不得成为新规则身份，也不得误收规则独立的奥林匹斯神力B面'],
  [cardArchive.includes("import MobileDeferredCardImage from './MobileDeferredCardImage.vue'")
    && (cardArchive.match(/<MobileDeferredCardImage/g) ?? []).length === 2
    && mobileDeferredCardImage.includes("window.matchMedia('(max-width: 900px), (pointer: coarse)').matches")
    && mobileDeferredCardImage.includes("rootMargin: '640px 0px'")
    && mobileDeferredCardImage.includes('v-if="visible || mountedOnDesktop" :defer-source="!visible"')
    && read('../src/l12/CardImage.vue').includes(':src="deferSource ? undefined : imageUrl"')
    && mobileDeferredCardImage.includes('const callbacks = new WeakMap<Element, () => void>()')
    && !cardArchive.includes('visibleCatalogRows') && !cardArchive.includes('visibleGalleryRows')
    && !cardArchive.includes('archive-group-nav') && !cardArchive.includes('renderLimit')
    && cardArchive.includes('v-for="entry in filteredCatalog"') && cardArchive.includes('v-for="card in filteredGallery"'), '图鉴必须恢复原有连续卡位与交互，仅在移动/粗指针设备按可视区延迟创建卡图，不得用分组、分页或截断改变浏览体验'],
  [(cardArchive.match(/@dblclick\.stop="openDetail/g) ?? []).length === 2
    && (cardArchive.match(/class="archive-image-open"/g) ?? []).length === 2
    && !cardArchive.includes('<button class="archive-image-open"')
    && !cardArchive.includes('class="archive-card-image" role="button"')
    && (cardArchive.match(/@keydown\.enter\.prevent="select[^\"]+openDetail/g) ?? []).length === 2
    && (cardArchive.match(/@keydown\.space\.prevent="select/g) ?? []).length === 2
    && (cardArchive.match(/@keydown\.enter\.stop @keydown\.space\.stop/g) ?? []).length === 2
    && cardArchive.includes('role="dialog" aria-modal="true" aria-labelledby="archive-modal-title"')
    && cardArchive.includes('@click.self="closeDetail"') && cardArchive.includes("event.key === 'Escape'")
    && cardArchive.includes('aria-label="关闭卡牌详情"') && cardArchive.includes('modalCloseButton.value?.focus()')
    && cardArchive.includes('modalTrigger?.focus()') && cardArchive.includes(':card="modalDetailCard"')
    && cardArchive.includes('layout="modal"') && cardArchive.includes('title-id="archive-modal-title"')
    && cardDetailContent.includes('hasCostDimension(card)')
    && cardDetailContent.includes('card.troops !== undefined') && cardDetailContent.includes('card.hp !== undefined')
    && cardDetailContent.includes('card.disasterLevel !== undefined') && cardDetailContent.includes('card.trialValue !== undefined')
    && cardDetailContent.includes('<p class="l12-effect-body">{{ card.effect')
    && cardDetailContent.includes('copy, label } = useCardText(() => props.card)')
    && read('../src/l12/i18n/useCardText.ts').includes('row.zh[1] !== c.effect?.replace')
    && cardArchive.includes('modalVersions.value = versions.length > 1 ? [...versions] : []')
    && cardArchive.includes('class="archive-modal-version-arrow previous"')
    && cardArchive.includes('class="archive-modal-version-arrow next"')
    && cardArchive.includes('@click="cycleModalVersion(-1)"') && cardArchive.includes('@click="cycleModalVersion(1)"')
    && globalStyle.includes('.archive-modal{') && globalStyle.includes('.archive-modal-image.horizontal{')
    && globalStyle.includes('aspect-ratio:8/5'), '全卡池与画廊必须支持双击卡图或聚焦卡位按Enter打开同一L12详情模态框；全卡池多版本大图保留左右三角并同步全部详情，Space只选择且版本箭头不得冒泡误开；详情按卡类显示真实维度、保留效果换行和横版方向，并支持关闭、遮罩、Esc与焦点恢复'],
  [cardArchive.includes('<h1>卡牌图鉴</h1>')
    && cardArchive.includes('aria-label="卡牌图鉴子页"') && cardArchive.includes('>全卡池</button>') && cardArchive.includes('>画廊</button>')
    && ![cardArchive, sandboxPicker, gmPanel, adminCardAnalytics, ruleCenter].some(source => source.includes('卡牌档案')), '全站用户可见名称必须统一为“卡牌图鉴”，主标题保持“卡牌图鉴”，子页签必须为“全卡池／画廊”，不得残留旧称“卡牌档案”'],
  [decks.includes('function normalizeCardDimensions(card: DeckCard)')
    && decks.includes("card.cardType === 'master'") && decks.includes('cost: undefined, troops: undefined')
    && cardDetailContent.includes('hasCostDimension(card)'), '主宰只有血量维度；卡牌图鉴、筛选与详情不得把错误源数据中的数值展示为费用或兵力'],
  [factionPresentation.includes("universal: { label: '通用'")
    && factionPresentation.includes("中立: 'universal'")
    && factionPresentation.includes('OFFICIAL_FACTION_KEYS')
    && factionPresentation.includes('isOfficialFaction')
    && decks.includes('export function normalizeCardPresentation')
    && decks.includes('const requiredTraits = [')
    && decks.includes("extendedCard.galleryStandalone || card.collaboration?.trim() ? '联动' : ''")
    && decks.includes("const hasTroops = ['legion', 'token']")
    && cardArchive.includes('normalizeCardPresentation')
    && cardArchive.includes('factionLabel(key)')
    && cardPresentation.includes("token: '衍生卡'")
    && cardDetailContent.includes('const tags = computed')
    && cardDetailContent.includes('needsCollaboration')
    && !cardDetailContent.includes('联动卡</span>'), '图鉴必须统一通用阵营、补齐阵营特征、按卡类过滤错误数值，并将联动卡归入联动特征'],
  [naturalGift && naturalGift.cardType === 'tactic' && naturalGift.cost == null
    && decks.includes('export function filterableCardCost') && decks.includes("card.cardType === 'master' ? null : (card.cost ?? 0)")
    && cardArchive.includes('filterableCardCost(card)') && deckEditor.includes('filterableCardCost(card)')
    && sandboxPicker.includes('filterableCardCost(card.detailCard)'), '没有印刷费用的非主宰卡必须统一归入0费筛选；自然馈赠须能在图鉴、构筑与共享单卡卡查的0费条件中被找到'],
  [cardArchiveVersions.includes('identity.versionCardIds.map')
    && cardArchiveVersions.includes("if (card.id === 'S02-05C1B') return `rules:${ruleIdentity(card)}`")
    && moraleIdentities.find(identity => identity.faction === 'olympus')?.versionCardIds.includes('S02-05C1')
    && moraleIdentities.find(identity => identity.faction === 'olympus')?.versionCardIds.includes('S02-05C1A')
    && olympusDefaultMorale?.nameZh === '士气·奥林匹斯' && olympusAlternateArt?.nameZh === '士气·奥林匹斯'
    && olympusDefaultMorale.product === olympusAlternateArt.product
    && olympusDefaultMorale.number.localeCompare(olympusAlternateArt.number, 'zh-CN', { numeric: true }) < 0
    && cardArchiveVersions.includes('defaultVersion: versions[0]'), 'S02-05C1必须是奥林匹斯士气组默认版本，S02-05C1A只作同组异画版本并在画廊独立展示，不得形成新规则或构筑身份'],
  [indexHtml.includes('<link rel="icon" type="image/png" href="/favicon.png" />') && existsSync(faviconPath), '网页标签必须使用项目提供的 Logo-Mini PNG，不得回退默认 Vite 图标'],
  [board.includes("import ActionPresentationLayer from './ActionPresentationLayer.vue'") && board.includes('<ActionPresentationLayer :events="game.recentEvents ?? []"') && actionLayer.includes('data-ui-contract="authoritative-action-presentation"'), 'L12 对局必须消费服务端 recentEvents 播放统一阶段变化条'],
  [actionPresentation.includes("event.type === 'turn-start'") && actionPresentation.includes("event.text === '进入主要阶段'") && actionPresentation.includes("event.text === '执行结束阶段'")
    && actionPresentation.includes("event.type === 'move' && Boolean(event.effectSceneId)") && actionPresentation.includes("event.effectText?.trim() || event.text")
    && !actionPresentation.includes("执行抽牌阶段") && !actionPresentation.includes("执行士气阶段") && !actionPresentation.includes("event.type === 'play'") && !actionPresentation.includes("event.type === 'attack'"), '统一动作条只承载阶段变化及带权威场景标识的规则动作；普通位移和卡效不得误入'],
  [l12Types.includes('ruleActions?: Array<{ id: string; label: string; text: string; enabled?: boolean; disabledReason?: string; presentationSceneId?: string; targetKeys?: string[] }>')
    && playerMat.includes("card.ruleActions?.find(action => action.id === 'cavalryMove')")
    && playerMat.includes('cavalry: usable && canCavalryMove(card)') && playerMat.includes('v-if="fieldMenu.cavalry"')
    && playerMat.includes("cavalryMoveAction(player.field[row][slot]!)?.disabledReason")
    && playerMat.includes("cavalryMoveActionLabel(fieldMenu.card)")
    && playerMat.includes("authority.targetKeys.includes(`${row}:${slot}`)")
    && playerMat.indexOf('if (authority) return') < playerMat.indexOf("card.profession !== '骑兵'"), '骑兵位移按钮必须优先读取服务端规则动作资格、禁用原因和文案，旧服务端兼容判断不得覆盖权威投影'],
  [board.includes("import ZoneMovementPresentationLayer from './ZoneMovementPresentationLayer.vue'") && board.includes('<ZoneMovementPresentationLayer :events="game.recentEvents ?? []"') && zoneMovementLayer.includes('data-ui-contract="authoritative-zone-card-movement"') && zoneMovementLayer.includes('viewportLayoutRect(element)') && read('../src/l12/mobileViewport.ts').includes('element.getBoundingClientRect()') && read('../src/l12/mobileViewport.ts').includes('element.offsetWidth * scaleX') && zoneMovementLayer.includes('data-l12-game-stage') && zoneMovementLayer.includes('data-card-instance-id') && zoneMovementLayer.includes('await nextTick()'), '打出、登场与区域移动必须读取更新前后真实 DOM 锚点并由独立卡牌实体连续飞行'],
  [hasScopedZoneMovementMotion(zoneMovementLayer), '卡牌跨区域动画必须复用来源实体快照及单一动画；仅公开军团登场允许中央展示再落地，隐藏牌、普通位移与减少动态不得误走该分段，通用脉冲仍禁止'],
  [zoneMovementLayer.includes('prepareMovementImage') && zoneMovementLayer.includes('resolveCardAssetUrls') && zoneMovementLayer.includes('preparedImageUrl') && zoneMovementLayer.includes(".filter(url => url !== CARD_IMAGE_PLACEHOLDER)"), '无来源实体的区域移动必须在动画前预解码真实卡图，主牌库卡背只能作为全部候选失败后的最终兜底'],
  [board.includes("import CardStateTransitionLayer from './CardStateTransitionLayer.vue'") && board.includes('<CardStateTransitionLayer :players="game.players" :events="game.recentEvents ?? []"')
    && cardStateTransitionLayer.includes("holderWrapper.dataset.motionKind = transition.attackSequence === undefined ? 'state' : 'attack-rest'")
    && cardStateTransitionLayer.includes('attackTargetElement(transition)') && cardStateTransitionLayer.includes('const frames = l12BattleMotionDisabled() ? [')
    && cardStateTransitionLayer.includes(': transition.attackSequence === undefined ? [')
    && board.includes("import CombatMotionPresentationLayer from './CombatMotionPresentationLayer.vue'") && board.includes('<CombatMotionPresentationLayer :events="game.recentEvents ?? []"')
    && !combatMotionLayer.includes("event.type === 'attack'") && combatMotionLayer.includes("event.type === 'combat' || isDefeatLeave(event)")
    && combatMotionLayer.includes('fieldSnapshots') && combatMotionLayer.includes('defeatedInstances')
    && combatMotionLayer.includes("power.textContent = '0'") && combatMotionLayer.includes('l12-defeat-damage')
    && combatMotionLayer.includes("zoneElement('graveyard', owner)")
    && combatMotionLayer.includes('function combatDamageValue') && combatMotionLayer.includes('function defeatLabel')
    && combatMotionLayer.includes("event.playerDeparture?.code === 'defeat'") && combatMotionLayer.includes("event.playerDeparture?.cause === 'card-effect'")
    && !/\/即将阵亡\|代替承受/.test(combatMotionLayer) && !/\/击杀\|消灭\//.test(combatMotionLayer)
    && combatMotionLayer.includes('confirmedDefeatIds.has(captured.card.instanceId)')
    && combatMotionLayer.includes("Number(right.event.type === 'combat')")
    && combatMotionLayer.includes("fontFamily: \"'Microsoft YaHei','微软雅黑',sans-serif\"")
    && !combatMotionLayer.includes('captured.card.baseTroops') && !combatMotionLayer.includes("font: '900 20px monospace'"), '进攻与休整必须由卡牌状态层合并为一次权威事务动画；战斗层不得二次播放普通进攻，战斗或效果阵亡要使用前态快照去重；真实战斗优先采用权威战斗伤害，效果击杀不得猜测数值，返回/位移/弃置/替代不得误播阵亡'],
  [zoneMovementLayer.includes("event.type === 'play'") && zoneMovementLayer.includes("event.type === 'put' || event.type === 'enter'") && zoneMovementLayer.includes("event.type === 'move'") && zoneMovementLayer.includes("event.type === 'counter-set'") && zoneMovementLayer.includes(':src="CARD_IMAGE_PLACEHOLDER"') && zoneMovementLayer.includes('covered: card?.hidden === true') && !zoneMovementLayer.includes("event.type === 'counter-set' ||"), '跨区域动画必须覆盖打出、登场、位移和盖伏；未知身份使用全局统一主牌库卡背，拥有者已知盖伏卡仍显示灰置卡面'],
  [visualTransitionProjection.includes("event.type === 'mill' && from === 'library' && to === 'graveyard'")
    && visualTransitionProjection.includes("event.type === 'return' && from === 'graveyard' && to === 'library'")
    && visualTransitionProjection.includes("event.type === 'reveal' && from === 'library' && to === 'hand'")
    && visualTransitionProjection.includes("event.effectSceneId?.endsWith(':presentation:search-hit') === true")
    && visualTransitionProjection.replace(/\s+/g, ' ').includes("if (isAuthoritativePublicFaceMovement(event, from, to) && card?.cardId && card.cardId !== 'hidden-card') return event.type === 'reveal' && card.hidden === true && card.identityKnown !== true")
    && visualTransitionProjection.includes("if (from === 'library') return true") && visualTransitionProjection.includes("if (!card || event.type === 'counter-set') return true") && visualTransitionProjection.includes("if (!card.cardId || card.cardId === 'hidden-card') return true") && visualTransitionProjection.includes('return card.hidden === true && card.identityKnown !== true') && zoneMovementLayer.includes('const concealed = !canShowCardFace(card) || isMovementCardConcealed(event, card, from, to)') && !zoneMovementLayer.includes('const concealed = !card || card.identityKnown === false'), '公开检索入手、牌库弃牌与墓地回库在飞行中须显示已公开的卡面。普通抽牌、无卡身份、占位卡和未知盖伏卡仍显示卡背'],
  [actionLayer.includes('lastSequence = highest') && visualTransitionProjection.includes('state.lastSequence = Math.max(state.lastSequence, highest)') && zoneMovementLayer.indexOf('claimFreshMovementEvents(props.events, movementClaims)') < zoneMovementLayer.indexOf('await nextTick()') && board.includes(':paused="passivePresentationPaused"'), '阶段条与跨区域卡牌动画必须以首次事件序列建立基线；区域移动在首个 await 前原子认领事件，并在既有展示/掷骰动画播放时排队'],
  [board.includes('data-l12-board-unavailable="true"') && board.includes("'board-unavailable': boardInteractionSuspended") && board.includes("const unavailableRecoveryPhases = ['disconnected', 'snapshot-mismatch', 'opening-websocket', 'authenticating', 'session-claimed', 'snapshot-received']") && !board.includes("unavailableRecoveryPhases.includes('idle')") && board.includes('.board-unavailable .stage-layout{pointer-events:none}'), '连接断开时必须置灰并撤销棋盘交互；idle（无 socket 的视觉夹具）不得被当作断线，否则既有截图契约会把正常棋盘判成停用'],
  [zoneMovementLayer.includes("event.type === 'mill'") && visualTransitionProjection.includes("event.type === 'mill'") && zoneMovementLayer.includes("from = 'library'; to = 'graveyard'") && zoneMovementLayer.includes('draft.disasterReveal || draft.authoritativeFace ? null') && zoneMovementLayer.includes(':key="active.key"'), '牌库弃牌必须按事件 cards 顺序进入统一移动队列，从牌库锚点使用权威正面逐张播放且不得反向克隆最终 DOM 或复用同 sequence 的 DOM'],
  [actionAudio.includes('createOscillator()') && actionAudio.includes('useAudioStore.getState()') && !actionAudio.includes('playBgm') && !actionAudio.includes('new Audio('), '基础动作音效必须使用本地程序化短音效、遵循音效设置且不得增加 BGM 或远程音频依赖'],
  [actionLayer.includes('pointer-events:none') && actionLayer.includes('html[data-l12-animation="off"]') && !actionLayer.includes('prefers-reduced-motion') && !actionLayer.includes('action-mask'), '基础动作动画必须无蒙版、不可阻塞操作并遵循游戏内关闭动画设置'],
  [gamePage.includes("import OsirisVictorySequence from './game/OsirisVictorySequence.vue'") && gamePage.includes("item.type === 'special-victory'") && gamePage.includes("card.cardId === 'S01-02M2'") && gamePage.includes("game.phase === 'GameOver' && gameOverPresentationReady && !osirisSequencePlaying") && osirisVictory.includes('data-ui-contract="osiris-special-victory-sequence"') && osirisVictory.includes("['S01-0216', 'S01-0217', 'S01-0218', 'S01-0219', 'S01-0220']") && osirisVictory.includes('<CardImage :card-id="cardId"') && osirisVictory.includes('points="50,92 20,18 92,56 8,56 80,18 50,92"') && osirisVictory.includes('timers.push(setTimeout(finish, 7000))') && osirisVictory.includes('data-ui-contract="osiris-victory-skip"') && osirisVictory.includes('card-id="S01-02M2"'), '奥西里斯特殊胜利必须以金色七秒序列沿倒五角星路径显示五张完整圣物卡，再显示中央奥西里斯与闪光'],
  [board.includes('function activateOsirisVictory()') && board.includes("freeCommand('activateAbility', { cardInstanceId: osiris.instanceId, ability: 'isisVictory' })") && board.includes("if (ability === 'isisVictory')") && board.includes('graveyardPlayer.value = null') && board.includes('masterPlayerIndex.value = null') && board.includes('focusCard.value = null') && playerMat.includes('canActivateOsiris') && playerMat.includes("emit('ability', masterCard, 'isisVictory')") && graveyardOverlay.includes("emit('ability', card, 'isisVictory')"), '点击伊西斯效果、五个卡诺匹斯区域或墓地奥西里斯必须共用同一权威奥西里斯实例命令与可用性，并在发送前关闭墓地、主宰弹框和详情'],
  [gamePage.includes('lastOsirisVictorySequence') && gamePage.includes('osirisSequenceMatchId') && gamePage.includes('lastOsirisVictorySequence = highest') && gamePage.includes('lastOsirisVictorySequence = Math.max(lastOsirisVictorySequence, highest)') && gamePage.includes('event.sequence > lastOsirisVictorySequence') && gamePage.includes('osirisSequenceKey.value =') && !gamePage.includes("const osirisSequenceKey = computed(() =>"), '奥西里斯胜利事件必须按 matchId+sequence 只消费一次，首快照只建立基线，重连或事件窗口截断后不得倒退序号并重播'],
  [osirisVictory.includes('playL12OsirisVictorySound()') && actionAudio.includes('playL12OsirisVictorySound') && actionAudio.includes('[196, 220, 247, 294, 330]') && actionAudio.includes('isMuted || sfxVolume <= 0'), '奥西里斯特殊胜利必须使用本地轻量专属音效并遵循静音与音效音量设置'],
  [Object.entries(confirmedS1DisasterLevels).every(([id, level]) => s1Cards.find(card => card.id === id)?.disasterLevel === level), '第一季补充天灾等级必须进入前端卡牌目录'],
  [shell.includes("const siteBrandIcon = '/favicon.png'") && shell.includes('filter:brightness(0) invert(1)'), '主页入口必须复用标签页Logo并以白色显示'],
  [indexHtml.includes('<title>十二军团</title>') && !indexHtml.includes('十二军团 · 联网对战'), '网页标题必须统一为十二军团'],
  [indexHtml.includes('<!-- l12-share-meta:start -->') && indexHtml.includes('<!-- l12-share-meta:end -->')
    && indexHtml.includes('property="og:title"') && indexHtml.includes('property="og:description"')
    && indexHtml.includes('property="og:image"') && indexHtml.includes('property="og:url"')
    && l12ServerSources.includes('internal static partial class L12SharePage')
    && l12ServerSources.includes('L12_PUBLIC_BASE_URL') && l12ServerSources.includes('PublicArticle(articleKey)')
    && l12ServerSources.includes('article.BodyMedia?.FirstOrDefault()?.DesktopUrl')
    && nginxSharePages.includes('location = /news')
    && nginxSharePages.includes('proxy_pass http://127.0.0.1:8083/_l12/share-page;')
    && nginxSite.includes('proxy_pass http://127.0.0.1:8084/_l12/share-page;')
    && nginxTestrunPath.includes('location ~ ^/testrun/news/[^/]+/?$')
    && nginxTestrunPath.includes('rewrite ^ /_l12/share-page break;')
    && nginxTestrunPath.includes('proxy_pass http://127.0.0.1:8084;')
    && activateSharePages.includes('include /etc/nginx/snippets/legion12-share-pages.conf;')
    && windowsDeploy.includes('$sharePageActivator') && windowsDeploy.includes('$sharePageSnippet'),
    '主页和资讯分享必须由服务端基于已发布快照注入完整OG信息，正式服与测试路径都要接入动态HTML且由部署流程启用'],
  [(board.match(/data-ui-contract="shared-external-clock-track"/g) ?? []).length === 2
    && board.includes('opponent-player-clock') && board.includes('my-player-clock')
    && ['viewEnemy.playerIndex', 'viewMe.playerIndex', 'mobileClockSeat'].every(seat =>
      board.includes(':active="playersShareTurn(game.activePlayer, ' + seat + ')"'))
    && (board.match(/:you="viewMe.playerIndex" :names="logPlayerNames"/g) ?? []).length === 2
    && playerTurnClock.includes('props.teamTurn && props.active')
    && board.includes('--l12-clock-track-width:196px')
    && board.includes('grid-template-columns:minmax(0,1fr);grid-template-rows:var(--l12-hand-lane-height) minmax(0,1fr) var(--l12-hand-lane-height)')
    && board.includes('.board-center>.l12-hand,.board-center>.felt-board{grid-column:1}.board-center>.board-status-lane{grid-column:1;width:var(--l12-clock-track-width);justify-self:end}')
    && board.includes('.board-player-clock{position:relative;right:auto;top:auto;bottom:auto;width:100%;max-width:var(--l12-clock-track-width);transform:none}')
    && board.includes('height:auto;min-height:0;justify-content:flex-end;overflow:hidden;pointer-events:none')
    && board.includes('.opponent-status-lane{grid-row:1;align-self:stretch;align-items:flex-end}.my-status-lane{grid-row:3;align-self:stretch;align-items:flex-start}')
    && board.includes("'timed-board': Boolean(l12State.rankedClock)") && board.includes('.board-center>.l12-hand{position:relative;z-index:40;box-sizing:border-box;width:calc(100% - 400px)')
    && board.includes('.board-center.timed-board>.l12-hand{width:calc(100% - 424px);transform:none}')
    && !globalStyle.includes("content:'回合玩家'"), '宽屏双方计时必须在手牌行右侧共用196px镜像安全轨；对方底边贴战区垫上沿、我方顶边贴战区垫下沿，二者右边贴右栏且战区垫主体同时直连右栏；不得侵入战垫、右栏、手牌或操作条'],
  [playerTurnClock.includes('data-ui-contract="persistent-player-turn-clock"') && playerTurnClock.includes('总时') && playerTurnClock.includes('本次') && playerTurnClock.includes('重连')
    && playerTurnClock.includes('.player-turn-clock{box-sizing:border-box;display:grid;width:196px;')
    && playerTurnClock.includes('grid-template-columns:repeat(2,minmax(0,1fr))')
    && playerTurnClock.includes("'untimed-clock': !clock") && playerTurnClock.includes('.player-turn-clock.untimed-clock{width:130px;min-height:0;padding:5px}')
    && !playerTurnClock.includes('无时限') && !playerTurnClock.includes('v-if="active"'), '双方回合玩家框必须常驻；排位显示总操作、本次操作或重连倒计时，无计时房间只保留回合玩家/等待回合并收缩'],
  [board.includes('data-ui-contract="complete-player-summary"')
    && board.includes(':rank="battleRank(enemyBadge)"') && board.includes(':tier-label="battleTierLabel(enemyBadge)"') && board.includes(':placement-title="identityLabel(enemyBadge?.placementTitle)"') && board.includes(':master-title="identityLabel(enemyBadge?.masterTitle)"')
    && board.includes(':rank="battleRank(myBadge)"') && board.includes(':tier-label="battleTierLabel(myBadge)"') && board.includes(':placement-title="identityLabel(myBadge?.placementTitle)"') && board.includes(':master-title="identityLabel(myBadge?.masterTitle)"')
    && l12Types.includes('highestTier?: boolean')
    && (board + boardIdentityHelpers).includes('return badge?.highestTier === true ? badge?.rank ?? null : null')
    && (board + boardIdentityHelpers).includes("if (identityLabel(badge?.placementTitle)) return ''")
    && (board + boardIdentityHelpers).includes('return label') && !board.includes("label === '冠冕'")
    && battlePlayerIdentity.includes('<dd>{{ rank }}名</dd>') && !battlePlayerIdentity.includes('第 {{ rank }} 名')
    && (board + boardIdentityHelpers).includes("absentIdentityLabels = new Set(['未定级', '暂无段位', '无段位', '未评级', '暂无称号', '无称号', '未获得称号', '暂无'])")
    && !board.includes("|| '未定级'") && !board.includes("|| '暂无称号'")
    && board.includes('connectionLabel(viewEnemy.playerIndex)') && board.includes('connectionLabel(viewMe.playerIndex)')
    && battlePlayerIdentity.includes('<dt>主宰</dt>') && battlePlayerIdentity.includes('{{ player.master.hp }}/{{ player.master.maxHp }}')
    && board.includes("import BattlePlayerIdentity from './BattlePlayerIdentity.vue'")
    && hasPersistentMobilePlayerIdentities(boardComponent)
    && battlePlayerIdentity.includes("import RankedIdentityBadge from '../RankedIdentityBadge.vue'")
    && battlePlayerIdentity.includes('v-if="rank" class="identity-rank-row"')
    && battlePlayerIdentity.includes('v-if="tierLabel || placementTitle" class="identity-tier-row"')
    && battlePlayerIdentity.includes('v-if="masterTitle" class="identity-master-title-row"')
    && !battlePlayerIdentity.includes('未上榜') && !battlePlayerIdentity.includes('未定级')
    && rankings.includes("import RankedIdentityBadge from '@/l12/RankedIdentityBadge.vue'") && rankings.includes('<RankedIdentityBadge v-for="title in row.titles"') && rankings.includes(':variant="titleVariant(title)"')
    && profilePage.includes("import RankedIdentityBadge from '@/l12/RankedIdentityBadge.vue'") && profilePage.includes(':variant="profileTitleVariant(title)"')
    && rankedIdentityBadge.includes("variant?: 'tier' | 'faction-title' | 'master-title'") && rankedIdentityBadge.includes('--ranked-tier-badge-font-size: 15px;') && rankedIdentityBadge.includes('--ranked-title-badge-font-size: 15px;')
    && rankedIdentityBadge.includes('faction-order') && rankedIdentityBadge.includes('faction-chaos') && rankedIdentityBadge.includes('faction-fate')
    && rankedIdentityBadge.includes("const siteBrandIcon = '/favicon.png'") && hasMasterTitleBrandImage(rankedIdentityBadge) && rankedIdentityBadge.includes("props.variant === 'faction-title' ? '◆'")
    && rankedIdentityBadge.includes('linear-gradient(135deg, #b47716 0%, #6f3d08 48%, #3a1d02 100%)')
    && rankedIdentityBadge.includes('color: inherit !important;') && rankedIdentityBadge.includes('max-width: none;') && rankedIdentityBadge.includes('text-overflow: clip;'), '排行榜、个人页和对战摘要必须复用同一排位身份徽章；对战摘要按全服名次、段位、派系段位称号、主宰称号分字段显示，缺失项不伪造占位'],
  [adminIntegrity.includes('data-ui-contract="ranked-integrity-review"') && adminIntegrity.includes('不自动扣减七曜') && adminIntegrity.includes('建议人工核对'), '防刷分信号必须只进入管理员人工复核，不得自动惩罚正常重复对局'],
  [shell.includes("player.friendStatus === 'accepted'") && shell.includes('v-for="player in onlineFriends"')
    && !shell.includes('v-for="player in onlinePlayers"') && shell.includes('self.onlineCount')
    && shell.includes('inviteFriend(player.accountId)') && shell.includes('spectateRoom(player.roomCode)')
    && shell.includes(':disabled="!player.canSpectate"') && shell.includes(':disabled="!player.canInvite"')
    && shell.includes('openFriendSearch') && friendsPage.includes('friendApi.players(query.value.trim())')
    && !friendsPage.includes("player.online ? '在线' : '离线'"), '保留全服在线人数，个人状态仅展示在线好友，按用户名添加好友，保留有权限的观战和邀战'],
  [shell.includes('friendResource.requests.filter') && shell.includes("player.direction === 'incoming'")
    && shell.includes('friendApi.resolve(player.accountId, accept)') && shell.includes('class="utility-unread"')
    && shell.includes('resolveOnlineFriend(player, false)') && shell.includes('resolveOnlineFriend(player, true)')
    && shell.includes('>拒绝</button>') && shell.includes("'接受'"), '好友申请不依赖在线状态，保留提醒与接受、拒绝操作'],
  [!shell.includes('/assets/l12/card-back-navy-v3.webp'), '主页入口不得回退为卡背'],
  [shell.includes("{ to: '/battle', icon: 'battle', label: '大厅' }") && !shell.includes("label: '对战主页'") && router.includes("{ path: '/battle', name: 'battle', component: () => import('@/l12/site/BattleHubPage.vue')") && router.includes("{ path: '/battle/lobby', redirect: '/battle' }"), '对战区域必须直接以大厅为主页，不得恢复多余的对战主页层级'],
  [l12Net.includes("matchFound: null as null") && l12Net.includes("type: 'syncState'")
    && l12Net.includes('if (!message.queued && l12State.matchFound) return')
    && l12Net.includes('requestMatchedState(socket,') && l12Net.includes('l12State.matchFound = null')
    && l12Net.includes('MATCHMAKING_INITIAL_STATE_GRACE_MS')
    && l12Net.includes('requestSnapshotRecovery(socket, onExhausted)')
    && lobby.includes('data-ui-contract="match-found-state-recovery"')
    && wsServer.includes('ConcurrentDictionary<Guid, L12OutboundConnection> _outboundConnections')
    && hasReliableQueuedPayloadDispatch(wsServer) && wsServer.includes('"syncState" =>')
    && l12ServerSources.includes('session.RoomCode is not null')
    && l12ServerSources.includes('return await RecoveryStateAsync(sessionId);'), '排位与休闲匹配成功后必须进入显式建局加载态，忽略迟到的未排队消息；先等待已排队首包，缺失时有界恢复房间/对局快照，服务端串行发送与排空租约保持'],
  [board.includes('Array.from({ length: 4 }'), '本局天灾必须固定为四个槽位'],
  [board.includes('data-ui-contract="persistent-board-safe-layout"') && board.includes('data-ui-contract="phase-safe-track"') && board.includes('--l12-board-seam-safe-height:44px') && board.includes('--l12-battlefield-half-height:350px') && board.includes('min-height:calc(var(--l12-battlefield-half-height) * 2 + var(--l12-board-seam-safe-height) + 10px)') && board.includes('grid-template-rows:minmax(var(--l12-battlefield-half-height),1fr) var(--l12-board-seam-safe-height) minmax(var(--l12-battlefield-half-height),1fr)') && board.includes('class="battlefield-half opponent-half"') && board.includes('class="battlefield-half my-half"'), '双方战场与中央镜像分隔必须使用明确三轨安全布局；外层必须为既定六格高度留足空间，不得依赖格子溢出显示'],
  [board.includes('? { width: 2304, height: 1296 }') && board.includes(': { width: 2048, height: 1264 }')
    && board.includes('width: `${stageSize.width}px`') && board.includes('height: `${stageSize.height}px`')
    && board.includes('.board-stage{aspect-ratio:16/9}')
    && board.includes('grid-template-columns:340px 8px 92px 8px minmax(0,1fr) 320px')
    && board.includes('.board-viewport:not(.mobile-landscape-board) .board-center{grid-column:5}.board-viewport:not(.mobile-landscape-board) .right-rail{grid-column:6}')
    && board.includes('.right-rail{display:grid;grid-template-rows:auto minmax(0,1fr) auto')
    && board.includes('.right-rail .action-panel{max-height:300px;overflow:auto}')
    && board.includes('--l12-clock-track-width:196px')
    && board.includes('grid-template-rows:var(--l12-hand-lane-height) minmax(0,1fr) var(--l12-hand-lane-height)')
    && board.includes('grid-template-columns:minmax(0,1fr);grid-template-rows:var(--l12-hand-lane-height) minmax(0,1fr) var(--l12-hand-lane-height)')
    && board.includes('.board-center>.l12-hand,.board-center>.felt-board{grid-column:1}.board-center>.board-status-lane{grid-column:1;width:var(--l12-clock-track-width);justify-self:end}')
    && (board.match(/data-ui-contract="shared-external-clock-track"/g) ?? []).length === 2
    && (board.match(/class="opponent-hand"/g) ?? []).length === 2
    && handArea.includes('const cardWidth = computed(() => 114.4)') && handArea.includes('.l12-hand .hand-card-wrap .card-tile{width:114.4px;height:160.6px;flex-basis:114.4px;border:1px solid transparent')
    && handArea.includes('.l12-hand.hidden .card-back{box-sizing:border-box;width:114.4px;height:160.6px}')
    && board.includes('align-self:stretch;justify-self:center;transform:translateX(64px)')
    && board.includes('.board-center>.opponent-hand{grid-row:1}.felt-board{grid-row:2}.board-center>.l12-hand:last-child{grid-row:3}')
    && board.includes('.opponent-status-lane{grid-row:1;align-self:stretch;align-items:flex-end}.my-status-lane{grid-row:3;align-self:stretch;align-items:flex-start}')
    && !board.includes('.battlefield-half.opponent-half{transform:rotate(180deg)')
    && !board.includes('.opponent-hand{transform:rotate(180deg)'), '对局舞台必须保持16:9主布局；独立窄阶段列与左、中、右区不得互相侵入，双方手牌和文字不得倒置'],
  [board.includes('data-ui-contract="left-current-disaster"') && !board.includes('<h3>当前天灾</h3>')
    && board.includes('class="left-card-column"') && board.includes('class="grand-panel phase-column"')
    && board.includes('.phase-column{display:flex;min-width:0;min-height:0;margin-block:166px;')
    && boardSectionIndex('left-disaster') < boardSectionIndex('selected-card-inspector-anchor')
    && board.includes('data-ui-contract="phase-disaster-value"') && !board.includes('<h3>阶段条</h3>')
    && board.includes('<PhaseTrack vertical ') && board.includes('<span class="board-midline-anchor" aria-hidden="true" />')
    && !board.includes('<div class="disaster-zone"') && !board.includes('<PhaseTrack :phase=')
    && phaseTrack.includes('vertical?: boolean') && phaseTrack.includes('{ vertical }')
    && phaseTrack.includes('.l12-phase-track.vertical{position:relative;inset:auto;display:grid')
    && phaseTrack.includes('writing-mode:horizontal-tb;transform:none')
    && !phaseTrack.includes('<i>{{ index + 1 }}</i>') && phaseTrack.indexOf('class="round"') > phaseTrack.indexOf('v-for="item in phases"'), '左侧本局天灾与当前天灾保持独立并合计对齐选中卡；窄阶段列独立右移，不显示标题或序号，两字换行居中且TURN置底'],
  [board.includes('class="mobile-current-disaster-value" aria-label="当前天灾值"')
    && board.includes('<span>天灾值</span><b>{{ game.disasterValue }}</b>')
    && board.includes('class="mobile-detail-handle-reservation" aria-hidden="true"')
    && board.includes('--l12-mobile-current-disaster-h:clamp(')
    && board.includes('--l12-mobile-disaster-value-h:clamp(')
    && board.includes('--l12-mobile-disaster-orb:clamp(')
    && board.includes('grid-template-rows:var(--l12-mobile-current-disaster-h) var(--l12-mobile-disaster-value-h) calc(var(--l12-mobile-disaster-orb) * 2')
    && board.includes('.mobile-landscape-board .mobile-current-disaster-value { grid-row: 2;')
    && board.includes('.mobile-landscape-board .mobile-current-disaster-copy { display: none; }')
    && !board.includes('class="mobile-rail-disaster-value"'), '移动对局必须按当前天灾卡图、当前天灾值、本局天灾圆图的顺序独立显示；当前天灾卡图可点选但不得附加名称文字或占用右侧操作栏'],
  [(board.match(/<PlayerMat /g) ?? []).length === 2 && (board.match(/<HandArea /g) ?? []).length === 4
    && (board.match(/<GameActions /g) ?? []).length === 2 && board.includes('<BattleEventLog ')
    && board.includes('<PromptOverlay ') && board.includes('<GraveyardOverlay ') && board.includes('<MasterOverlay ')
    && board.includes('<ActionPresentationLayer ') && board.includes('<ZoneMovementPresentationLayer ')
    && board.includes('<CombatMotionPresentationLayer '), '16:9布局重排不得删除双方场面、手牌、操作、日志、Prompt、墓地、主宰及动作展示组件'],
  [board.includes('const mobilePrimaryHandPlayerIndex = computed(() => !props.readOnly && l12State.gmEnabled')
    && board.includes('? controlledPlayerIndex.value') && board.includes(': viewMe.value.playerIndex)')
    && (board.match(/'mobile-primary-hand': mobilePrimaryHandPlayerIndex === /g) ?? []).length === 4
    && board.includes('.mobile-landscape-board:not(.referee-both-hands) .board-center > .l12-hand:not(.mobile-primary-hand)')
    && board.includes('.mobile-landscape-board .board-center>.l12-hand.mobile-primary-hand { grid-row:5 !important; }')
    && board.includes('.mobile-landscape-board.read-only-board.referee-both-hands .board-center>.opponent-hand'),
  '移动沙盒唯一底部手牌槽必须跟随受控玩家；普通/只读固定本方，裁判双手区独立保留，不得按最后一个DOM节点决定可用手牌'],
  [!board.includes('.felt-board :deep(.battlefield-half)::before')
    && board.includes('.board-midline-anchor{position:absolute;') && board.includes('.felt-board :deep(.battlefield-half){position:relative;box-sizing:border-box;')
    && board.includes('box-sizing:border-box;width:100%') && board.includes('justify-self:center')
    && playerMat.includes('width:min(100%,1320px);margin-inline:auto')
    && playerMat.includes('.l12-player-mat{grid-template-columns:minmax(270px,300px) minmax(500px,1fr) 100px 156px}')
    && playerMat.includes('.battle-zone{transform:none}.mat-piles{transform:none}')
    && board.includes('.felt-board :deep(.battlefield-half.opponent-half){grid-row:1}')
    && board.includes('.felt-board :deep(.battlefield-half.my-half){grid-row:3}'), '双方战场保留中线、去半场重复描边，指挥官圣物、六格、牌堆、状态列整组必须在中央可用区居中，不得只居中六格或挤压常驻UI'],
  [playerMat.includes('grid-template-columns:140px 100px') && playerMat.includes('.master-column .mini-master{width:140px;height:196px}')
    && playerMat.includes('.master-column .mini-master>span{left:8px;right:8px;bottom:40px;overflow:visible;white-space:nowrap;text-overflow:clip;line-height:1.35}')
    && playerMat.includes('.master-column .mini-master .master-health{right:6px;bottom:5px;min-width:58px!important;height:32px!important')
    // 2026-12-03 人类新裁定：六格保持贴合与正方形，但整组要在「主宰右缘 ↔ 牌库左缘」之间居中，
    // 取代此前"锁定右侧向左延伸"的对齐要求（end 会实测变成左空 54px / 右空 0px）。
    && board.includes('.felt-board :deep(.formation){width:100%;height:350px;grid-template-columns:repeat(3,173px);grid-template-rows:repeat(2,173px);justify-content:center')
    && board.includes('.felt-board :deep(.formation-slot .card-tile),.felt-board :deep(.formation-slot .card-tile.tapped){width:114.4px;height:160.6px'), '主宰容器必须在可读基准字号下单行容纳至少5个汉字；六格战场与军团卡同步放大10%，格子保持正方形并在主宰右缘与牌库左缘之间居中，卡牌必须完整留在格内且不小于圣物卡，主宰血量不得回退'],
  [playerMat.includes('data-ui-contract="mirrored-extra-zone"')
    && playerMat.includes('.side-opponent .special-lane{top:auto;bottom:calc(100% + 11px);align-content:end}')
    && playerMat.includes('.side-my .special-lane{left:6px;top:calc(100% + 11px);bottom:auto;width:152px;align-content:start}')
    && playerMat.includes('.trial-card,.side-my .trial-card{width:135.52px}')
    && playerMat.includes('.trial-zone{flex-direction:row}') && playerMat.includes('.special-lane.visible.dual-trials{left:-18px;width:198px}')
    && playerMat.includes('.dual-trials .trial-zone .trial-card { width:96px;flex:none;pointer-events:auto }')
    && playerMat.includes('.trial-zone{position:relative;z-index:6;display:flex;'), '试炼及后续额外区必须移出六格战场，第一张对齐主宰，同侧两张横向并排，且不侵入手牌'],
  [playerMat.includes('.mat-piles .pile,.mat-piles .pile.deck{box-sizing:border-box;width:100px;height:140px;min-height:140px}')
    && playerMat.includes('.relic-zone{box-sizing:border-box;width:132.25px;height:185.15px;aspect-ratio:5/7;display:grid;place-items:center;overflow:hidden;container-type:size}')
    && playerMat.includes('.relic-zone > :deep(.card-tile) {')
    && playerMat.includes('--relic-face-height:min(100cqh,140cqw);')
    && playerMat.includes('width:calc(var(--relic-face-height) * 5 / 7);height:var(--relic-face-height);aspect-ratio:5/7')
    && playerMat.includes('.relic-zone > :deep(.card-tile.tapped) {--relic-face-height:min(100cqw,140cqh)}')
    && playerMat.includes('.mat-piles{transform:none}')
    && playerMat.includes('.mat-piles .pile span{left:5px;bottom:5px;padding:3px 6px')
    && playerMat.includes('.mat-piles .pile .pile-count{right:5px;top:5px;min-width:34px!important;height:28px!important;padding:0 8px!important'), '圣物区及内部卡面必须保持5:7卡牌比例；牌库和墓地名称与留有内边距的计数盒必须完整收在各自容器内'],
  [handArea.includes('.hand-card-wrap .card-tile{width:114.4px;height:160.6px;flex-basis:114.4px;border:1px solid transparent;border-radius:0;box-shadow:none}')
    && handArea.includes('.hand-card-wrap.playable::after') && handArea.includes('.hand-card-wrap.selected .card-tile')
    && playerMat.includes("'battlefield-legion-card': isBattlefieldLegionCard(player.field[row][slot]!)")
    && playerMat.includes('.formation-slot :deep(.battlefield-legion-card){border:1px solid transparent;border-radius:0}')
    && playerMat.includes('.formation-slot:not(.counter-ready) :deep(.battlefield-legion-card)')
    && playerMat.includes('.formation-slot.source:not(.combat-target):not(.payment-resource):not(.payment-selected):not(.prompt-selected)')
    && playerMat.includes('.formation-slot:focus-visible')
    && [playerMat, promptCardCandidate].every(source => source.includes('v-target-press')
      && source.includes('@keydown.space.self.prevent="!$event.repeat') && source.includes('@keydown.enter.self.prevent="!$event.repeat'))
    && playerMat.includes('data-ui-contract="actual-combat-target-only"'), '手牌与场上军团只移除卡片常驻装饰框，透明边线保持命中尺寸；六格边界及可用、选择、目标、支付、反击状态和键盘焦点标记必须保留'],
  [l12Types.includes("'lock' | 'power-up' | 'power-down' | 'disabled' | 'shield' | 'discard-end' | 'extra-attack'") && l12Types.includes('statusIcons?: string[]') && l12Types.includes('statusEffects?: CardStatusEffect[]'), '卡牌投影视图必须提供结构化 statusEffects/statusIcons 状态契约并兼容旧快照缺省'],
  [l12Types.includes("| 'conditional-attack'") && cardTile.includes("'conditional-attack': '☾'")
    && cardTile.includes("'conditional-attack': 'conditional-attack'") && cardTile.includes("'conditional-attack': '进攻时兵力增加'")
    && cardTile.includes('statusLabel(effect, kind)') && cardTile.includes('!result.some(entry => entry.kind === kind)'), '月读条件进攻增益沿权威状态显示月亮图标，保留数值及来源并合并同一状态的双字段投影，不冒充常驻兵力'],
  [cardTile.includes('props.card.statusEffects ?? []') && cardTile.includes('props.card.statusIcons ?? []') && cardTile.includes('statusLabel(effect, kind)') && cardTile.includes(':title="status.label"') && cardTile.includes(':aria-label="status.label"')
    && cardTile.includes('data-ui-contract="status-icons-wrap-down"') && board.includes('--l12-card-status-size:clamp(8px,13.9cqw,19.5px)')
    && board.includes('--l12-card-keyword-font:clamp(6px,7.2cqw,11.25px)')
    && cardTile.includes('--l12-card-status-size:19.5px') && cardTile.includes('--l12-card-keyword-font:clamp(10px,var(--l12-board-micro,9px),11.25px)')
    && cardTile.includes('width:var(--l12-card-status-size);min-width:var(--l12-card-status-size);height:var(--l12-card-status-size);flex:0 0 var(--l12-card-status-size)')
    && cardTile.includes('font-size:var(--l12-card-keyword-font)') && !cardTile.includes('modifier.costDelta'), '状态图标、关键词和附着卡入口必须按卡牌容器连续缩放；首个状态对齐费用边且不侵入费用，新增图标宽度不足时向下换行'],
  [l12GameEngine.includes('new("keyword-disabled", "挑衅"') && l12GameEngine.includes('IsTauntSuppressed(controller)')
    && cardTile.includes("effect.kind.trim().toLowerCase() === 'keyword-disabled'")
    && cardTile.includes("keyword.disabled ? 'disabled-keyword-red-x' : undefined") && cardTile.includes(":class=\"{ 'disabled-keyword': keyword.disabled }\"")
    && cardTile.includes('color:#ff4b58'), '关键词被无效时必须从当前生效列表移出，但保留关键词名称、来源与醒目的红色X；不得伪装为关键词被去除'],
  [board.split("&& !(mode === 'attack' && selectedId)").length - 1 === 2 && playerMat.includes("targetable: Boolean(player.field[row][slot])") && playerMat.includes("source: isSelected(player.field[row][slot]?.instanceId)"), '进攻选目标时不得高亮整块玩家区域，只能标记进攻者与合法或已选目标'],
  [playerMat.includes('data-ui-contract="actual-combat-target-only"')
    && playerMat.includes('.formation-slot.combat-attacker{box-shadow:none!important}')
    && playerMat.includes('.formation-slot.combat-target,.mini-master.combat-target')
    && playerMat.includes('@keyframes l12-combat-target-cue')
    && playerMat.includes("function isResponseTarget(card: Card | null)")
    && playerMat.includes("Boolean(card?.instanceId && props.responseTargetIds?.includes(card.instanceId))")
    && playerMat.includes("function isCombatCard(card: Card | null, instanceId?: string | null)")
    && playerMat.includes("Boolean(card && instanceId && card.instanceId === instanceId)")
    && playerMat.includes("'combat-target': isCombatCard(player.field[row][slot], combatTargetId)")
    && playerMat.includes("available: promptSlotIds?.includes(`${row}:${slot}`) || (placementMode && isPlacementDestination")
    && boardComponent.includes('combat: Boolean(combat.value)')
    && boardComponent.includes('main: isMyMain.value, busy: freeActionBusy.value')
    && boardComponent.includes('controlled: isControlledPlayer(playerIndex)')
    && ['upper','lower'].every(side => ['actions-enabled','placement-mode','attack-mode','move-mode','free-move-mode','cavalry-move-mode']
      .every(key => boardComponent.includes(':' + key + '="' + side + 'Interaction.' + key.replace(/-([a-z])/g, (_, letter) => letter.toUpperCase()) + '"')))
    && boardComponent.includes('if (props.game.pendingDefense) playArmed.value = false'), '进攻结算中的发光动画只能落在真实被攻击对象；进攻来源、空格、支援候选及其他可交互对象不得复用目标发光；战斗期间必须关闭普通布阵高亮'],
  [playerMat.includes('temporaryMoraleCount') && playerMat.includes('data-ui-contract="temporary-morale-selectable-site-logo"')
    && (playerMat.match(/data-ui-contract="temporary-morale-selectable-site-logo"/g) ?? []).length === 1
    && playerMat.includes('props.player.spendableResourceCount ??')
    && playerMat.includes('temporaryMoraleChoiceId(index)')
    && playerMat.includes('temporaryMoralePayable(index)')
    && playerMat.includes(':src="siteBrandIconUrl" alt="临时士气"')
    && moraleDecision.includes("card.resourceType === 'black-lotus'")
    && !playerMat.includes("card.cardId === 'S02-0010'")
    && board.includes('const blackLotus = isBlackLotusMorale(resource)')
    && playerMat.includes('isBlackLotusMorale(morale)')
    && !moraleDecision.includes("card.cardId === 'S02-0010'")
    && playerMat.includes('class="black-lotus-logo" :src="blackLotusLogoUrl" alt="黑色莲花"')
    && board.includes("blackLotus ? '黑色莲花' : '士气'")
    && board.includes("blackLotus ? 'black-lotus' as const")
    && specialAssets.includes('/logo/black-lotus.png') && existsSync(blackLotusPath)
    && specialAssets.includes("siteBrandIconUrl = '/favicon.png'")
    && l12GameEngine.includes('current.TemporaryMorale = 0;'), '黑色莲花士气必须使用Lotus图标；临时士气必须逐个使用网站Logo、进入可选支付交互，并由权威结束阶段在休整时清空'],
  [playerMat.includes('.resource-zone,.resource-faction-action,.resource-morale-summary,.resource-morale-stack{width:156px;max-width:156px}')
    && playerMat.includes('.resource-morale-stack{min-height:54px;justify-content:center;gap:8px 10px;padding:10px}')
    && playerMat.includes('.resource-morale-stack .morale-orb{width:32px;height:32px;min-width:32px')
    && !playerMat.includes('visibleMoraleLimit')
    && moraleDecision.includes('return resources.map(({ resource }) => resource)')
    && board.includes('.mobile-landscape-board .battlefield-half :deep(.resource-morale-stack){display:grid;grid-template-columns:repeat(auto-fit,minmax(18px,1fr))')
    && playerMat.includes('v-for="index in visibleTemporaryMoraleCount"')
    && playerMat.includes('.resource-zone{grid-column:4;grid-row:1/-1;display:flex')
    && playerMat.includes('align-self:center')
    && playerMat.includes('.side-opponent .resource-morale-stack{order:1;flex-wrap:wrap-reverse;align-content:flex-end}')
    && !playerMat.includes('Array<null>'), '桌面士气区保持原有实时展示；自动横屏时根据可用宽高自适应网格、显示全部实际资源，且不预占未追加的图标'],
  [playerMat.includes('v-if="mobileMoralePicker" class="mobile-hand-count"')
    && playerMat.includes(":is=\"mobileMoralePicker ? 'button' : 'div'\"")
    && playerMat.includes('class="temporary-site-logo" :src="siteBrandIconUrl" alt="临时士气"')
    && gamePage.includes('class="balanced-copy-button" :aria-label="tutorial ? \'返回教学主线\' : l12State.room?.sandbox ? \'返回测试沙盒\' : \'返回大厅\'"')
    && gamePage.includes('<span class="route-label" aria-hidden="true"><span>返回</span><span>{{ tutorial ? \'教学\' : l12State.room?.sandbox ? \'沙盒\' : \'大厅\' }}</span></span>')
    && mobileActionDockStyle.includes('.mobile-battle-dock button {') && mobileActionDockStyle.includes('min-height:32px')
    && mobileActionDockStyle.includes('.mobile-battle-dock__route .battle-route-controls .route-label>span {')
    && gamePage.includes('<BattleDockPortal lane="route"><div v-if="game.phase !== \'GameOver\' || !gameOverPresentationReady || gameOverMinimized || osirisSequencePlaying" :inert="spectatorMatchmakingOpen" class="battle-route-controls">')
    && mobileViewportStyle.includes('transform: translateZ(0)')
    && mobileViewportStyle.includes('#l12-landscape-teleports > .mobile-safe-overlay:not(.minimized)')
    && mobileActionDockStyle.includes('inset:4px 4px 4px auto')
    && mobileActionDockStyle.includes('white-space:normal; overflow-wrap:anywhere;')
    && prompt.includes('--inspector-safe-lane:clamp(118px,19vw,258px)'), '移动专用手牌计数、阵营标识和路由换行不得泄漏到桌面；临时士气始终使用网站图标，桌面弹框安全区必须使用经验证的窄侧栏比例'],
  [gameOverPresentationHandoffContractVerified
    && gamePage.includes('function createGameOverPresentationHandoff()')
    && gamePage.includes("watch([() => game.value?.matchId ?? '', () => game.value?.phase ?? '']")
    && gamePage.includes('await nextTick()')
    && gamePage.includes('transitionGeneration !== generation')
    && gamePage.includes('if (!matchId || game.value?.matchId !== matchId) return')
    && gamePage.includes('<GameBoard :key="game.matchId"')
    && gamePage.includes('@presentation-change="battlePresentationListener"')
    && gamePage.includes('game.phase === \'GameOver\' && gameOverPresentationReady && !osirisSequencePlaying && !gameOverMinimized'),
    '观战终局必须等待同一局最后一轮权威动效交接完成再显示结果；同局离线与重连保留已提交结果，旧局回调和旧渲染续体不得标记新局空闲'],
  [board.includes('--l12-mobile-master-health-h:clamp(13px,calc(var(--l12-mobile-card-w) * .34),22px)')
    && board.includes('--l12-mobile-pile-badge-h:clamp(12px,calc(var(--l12-mobile-card-w) * .30),20px)')
    && board.includes('--l12-mobile-resource-summary-h:clamp(22px,calc(var(--l12-mobile-card-w) * .52),30px)')
    && hasProportionalMobileActionSize(boardMobileStyle)
    && board.includes('font-size:var(--l12-mobile-pile-count-font) !important')
    && board.includes('font-size:var(--l12-mobile-resource-font) !important')
    && board.includes('min-height:var(--l12-mobile-action-h) !important'), '移动主宰血量、牌堆数字、士气摘要与场面操作按钮必须从卡牌或逻辑视口比例令牌取值，不得恢复为各自固定尺寸'],
  [l12Types.includes('cannotUntapAtNextReset?: boolean')
    && l12Types.includes('cannotUntapUntilRound?: number')
    && playerMat.includes('function moraleLockLabel(card: MoraleResource)')
    && moraleDecision.includes('if (card.cannotUntapAtNextReset)')
    && playerMat.includes('function moraleLocked(card: MoraleResource)')
    && playerMat.includes('resetLockLabel(card, props.round ?? 0)') && moraleDecision.includes('lockedUntilRound > 0 && lockedUntilRound >= round')
    && playerMat.includes('data-ui-contract="active-morale-lock"')
    && playerMat.includes('v-if="moraleLocked(morale)"')
    && moraleDecision.includes('下个重置阶段无法转为活跃')
    && moraleDecision.includes('重置阶段无法转为活跃')
    && playerMat.includes(':title="moraleLockLabel(morale) ?? undefined"')
    && playerMat.includes('pointer-events:none')
    && playerMat.includes('.morale-orb.selected .morale-lock-icon')
    && playerMat.includes('.morale-orb.payable .morale-lock-icon'), '士气锁图标必须优先显示下一实际重置锁，同时保留旧轮次锁投影，不拦截点击且不得覆盖支付高亮'],
  [prompt.includes("const declineChoices = new Set(['no', 'mode:none', 'skip', 'pass', 'decline', 'cancel'])")
    && prompt.includes("explicitLabel === '不响应' || explicitLabel === '不发动'")
    && prompt.includes(':data-ui-contract="isDeclineChoice(choice) ? \'minimum-decline-action\' : undefined"')
    && prompt.includes('min-width:112px!important;min-height:44px!important'), '所有“不响应”选项必须走统一拒绝动作识别，并保持至少112×44像素的可操作尺寸'],
  [prompt.includes("prompt.value?.kind === 'trigger-order'")
    && prompt.includes('第${declarationIndex + 1}个发动 · 第${resolutionOrder}个结算')
    && prompt.includes('data-ui-contract="trigger-order-lifo-hint"')
    && prompt.includes('后选择的效果先结算')
    && prompt.includes('确认前的实际结算顺序'), '同一时点触发排序必须同时显示发动与逆序结算序号，并在确认前展示实际结算顺序'],
  [libraryOrder.includes('placement-direction-hint')
    && libraryOrder.includes('左侧先抽')
    && libraryOrder.includes('prompt-card-candidate__order')
    && prompt.includes('底部待其他牌抽完后')
    && prompt.includes('其他牌抽完后，从左到右依次抽到')
    && prompt.includes(':selection-order="index + 1"')
    && promptCardCandidate.includes('本组相对顺序第 ${props.selectionOrder} 张'), '牌库顶部和底部排序必须显示最终相对方向、分组顺序与确认前预览'],
  [prompt.includes("responsePassOnly(p) && p.data?.choiceMode === 'instant'")
    && prompt.includes('!hasCardChoices.value && !previewCardId.value')
    && prompt.includes('isPromptSelectionSubmittable(p, choices)')
    && boardComponent.includes('paymentProgress(resourceSelectionPrompt, paymentResourceIds.length)')
    && boardComponent.includes('paymentProgress(mobilePaymentPrompt, selectedPaymentIds.length)')
    && prompt.includes('还差 ${missing} 项') && promptCardCandidate.includes(':focus-visible'),
  '响应收紧仅限单出口，选择进度须遵循提交条件并保留焦点'],
  [battleStackSource.includes('rows.value.slice(-1)') && battleStackSource.includes(':aria-expanded="expanded"')
    && gameActions.includes('me.playerIndex === game.you && me.nextLegionChargeMaxCost != null'),
  '结算先显示栈顶，临时冲锋条件只对自己可见'],
  [libraryOrder.replace(/\s/g, '').includes('.all-placement-row>:first-child{margin-inline-start:auto}')
    && libraryOrder.replace(/\s/g, '').includes('.all-placement-row>:last-child{margin-inline-end:auto}')
    && prompt.includes('reservePlacementDetailSpace') && prompt.includes('placement-detail-reserved')
    && prompt.includes('@move="reorderAll"') && prompt.includes('@swap="selectSwapChoice"')
    && libraryOrder.includes('@pointerup="finish"') && libraryOrder.includes('@pointercancel="clear"'),
  '整组排序少牌居中，多牌可滚动，支持拖动和点选交换，分组放置保留详情'],
  [gamePage.includes('data-ui-contract="manual-game-over-exit"')
    && gamePage.includes("{{ tutorial?.lessonId === 'finale' && tutorial.status === 'completed' ? '完成教学' : tutorial ? '返回教学' : l12State.room?.sandbox ? '返回测试沙盒' : '返回大厅' }}")
    && !gamePage.includes('点击返回后才离开本局')
    && !gamePage.includes('双方都离开后关闭房间')
    && !gamePage.includes('对局编号')
    && gamePage.includes('align-items:center')
    && gamePage.includes('.ranked-result details span{display:block')
    && gamePage.includes('text-align:center'), '胜负结算必须整体居中、保留与教学／测试沙盒／赛事／大厅来源相符的明确返回按钮，并且不对玩家暴露房间保留机制或内部对局编号'],
  [playerMat.includes('data-ui-contract="resource-faction-action"') && playerMat.includes('data-ui-contract="resource-morale-summary"') && playerMat.includes('data-ui-contract="resource-morale-label"')
    && playerMat.includes('data-ui-contract="resource-morale-count"') && playerMat.includes('data-ui-contract="resource-morale-stack"')
    && playerMat.indexOf('data-ui-contract="resource-faction-action"') > playerMat.indexOf('<div class="mat-piles">')
    && !playerMat.includes('player-resource-zone') && !playerMat.includes('resource-zone-heading') && !playerMat.includes('class="morale-rail"')
    && playerMat.includes('data-ui-contract="centered-resource-zone"')
    && playerMat.includes('.resource-faction-action{order:1;justify-self:start}') && playerMat.includes('.side-opponent .resource-faction-action{order:3}')
    && playerMat.includes('.resource-morale-summary{order:2;display:grid') && playerMat.includes('.side-opponent .resource-morale-summary{order:2}')
    && playerMat.includes('white-space:nowrap')
    && playerMat.includes('@click.stop="factionOpen = true; factionMinimized = false"')
    && playerMat.includes('@click.stop="inspectOrSelectMorale(morale.instanceId)"')
    && playerMat.includes('class="mobile-morale-stack-trigger"')
    && board.includes('mobileMoralePickerEnabled') && board.includes('mobileMoraleInteractive')
    && board.includes('mobile-morale-picker') && board.includes('@click="chooseMobileMorale(choice)"')
    && board.includes(':aria-disabled="!choice.selectable || (decisionLocked && mobileMoraleInteractive)"') && board.includes("mobileMoraleReason.value=choice.disabledReason||'当前不能选择'")
    && board.includes('mobileRuneChoices') && board.includes("state: 'rune'"), '阵营效果、同行士气标题/计数和士气堆在桌面共用156px边界并保留文字内距；手机横屏整个士气区可打开图标化大面板查看，彼界符文置于首排；不可用资源仍可点出弹框级原因，支付类提示复用原确认、取消与支付交互'],
  [playerMat.includes("if (props.promptSlotIds?.includes(`${row}:${slot}`))")
    && playerMat.indexOf("if (props.promptSlotIds?.includes(`${row}:${slot}`))") < playerMat.indexOf("if (card && props.paymentChoiceIds?.includes(card.instanceId))")
    && playerMat.includes("available: promptSlotIds?.includes(`${row}:${slot}`) || (placementMode && isPlacementDestination")
    && board.includes('function resolveBoardSlotPrompt(playerIndex: number, row: number, slot: number)')
    && board.includes("if (prompt.validChoices.includes(choice)) continuePrompt(prompt, { choice })")
    && board.includes('if (resolveBoardSlotPrompt(me.value.playerIndex, row, slot)) return')
    && board.includes('if (resolveBoardSlotPrompt(enemy.value.playerIndex, row, slot)) return'), '场面槽位Prompt必须以目标玩家和权威validChoices为准，已被声明费用军团占据的候选格仍可高亮点击并优先于资源支付路由；普通放置移动不得放宽'],
  [!board.includes('房间 {{ game.roomCode }}') && !board.includes('MATCH {{ game.matchId.slice')
    && board.includes('.right-rail .action-panel :deep(.l12-actions>p){display:none}')
    && (board.match(/<GameActions /g) ?? []).length === 2
    && board.includes('class="grand-panel action-panel"') && gameActions.includes("@click=\"emit('command','endTurn')\"")
    && gameActions.includes('结束回合'), '右栏不得常驻显示房间REV/MATCH元数据或操作说明段落，但包括结束回合在内的所有真实操作按钮必须保留'],
  [board.includes('class="left-disaster-row"')
    && boardSectionIndex('left-disaster') < boardSectionIndex('left-detail-layout')
    && board.includes('.left-disaster-row{display:grid;width:100%;grid-template-columns:132px minmax(0,1fr);gap:8px')
    && board.includes('.session-disaster-strip{display:grid;width:max-content;grid-template-columns:repeat(2,51.2px)')
    && board.includes('.session-disaster-strip button{width:51.2px;min-width:51.2px;height:51.2px'), '本局天灾与当前天灾必须保持两个独立面板并整体与选中卡牌共用左栏宽度；四枚圆形缩略图须缩小 20% 后按 2×2 排列'],
  [board.includes('<Teleport :to="landscapeTeleportTarget()" :disabled="!modalInspectorVisible">'), '弹框期间必须复用原选中卡牌详情框'],
  [!board.includes('class="modal-card-inspector"'), '不得重新引入第二套弹框卡牌详情'],
  [!board.includes('<CardTile'), '卡牌详情不得渲染战场角标 UI'],
  [!prompt.includes('class="prompt-card-inspector"') && !prompt.includes('class="prompt-card-detail"'), 'PromptOverlay 不得自建卡牌详情框'],
  [prompt.includes('<section v-if="minimized && !passiveWaiting"') && prompt.includes('<section v-else-if="prompt"') && prompt.includes('minimizedChange'), 'Prompt 最小化后必须只保留展开条，并同步隐藏浮动卡牌详情'],
  [prompt.includes('.l12-prompt-overlay,.l12-prompt-overlay.minimized{z-index:3000!important}') && masterOverlay.includes('.master-overlay.minimized{z-index:2000;inset:auto 16px 66px auto') && playerMat.includes('.faction-effect-overlay.minimized{z-index:2000;inset:auto 16px 66px auto') && !globalBugFeedback.includes('bug-feedback-trigger') && globalBugFeedback.includes('.bug-feedback-mask{position:fixed;z-index:5000') && gamePage.includes('--l12-battle-fixed-controls-z,5100') && replayPage.includes('--l12-battle-fixed-controls-z,5100'), '全局反馈不得保留浮动入口；对局返回、投降与回放控制必须保持在反馈遮罩之上'],
  [prompt.includes('<section v-if="minimized && !passiveWaiting" class="prompt-minimized-bar" role="status">\n          <button :aria-label="`展开：${overlayTitle}`"') && masterOverlay.includes('<section v-if="minimized" class="master-minimized">\n        <button :aria-label="`展开：${player.master.masterName} · 主宰效果`"') && playerMat.includes('<section v-if="factionMinimized" class="faction-minimized-bar">\n        <button :aria-label="`展开：${player.factionEffect?.name || \'阵营效果\'}`"') && playerMat.includes('<section v-if="abilityCardMinimized" class="faction-minimized-bar">\n        <button :aria-label="`展开：${abilityCardOpen.name}`"'), '弹框最小化后必须仅保留带上下文无障碍名称的展开按钮'],
  [gamePage.includes("import GameBoard from './game/GameBoard.vue'"), '对战入口必须唯一指向 src/l12/game/GameBoard.vue'],
  [!lobby.includes('l12State.room.decks'), '友谊战整备室不得同时渲染服务端预组与我的牌库'],
  [lobby.includes('platformState.account') && !lobby.includes('玩家昵称<input'), '对战大厅必须使用登录账号身份且不得保留手填昵称'],
  [/type:\s*'hello',[\s\S]{0,160}?authToken/.test(l12Net) && !l12Net.includes("type: 'hello', name"), 'WebSocket 握手必须使用账号令牌而非任意昵称'],
  [app.includes('startAutomaticConnection') && app.includes('[platformState.token, authState.verified]') && app.includes('token && verified') && app.includes('{ immediate: true }'), '只有经过服务端验证的登录玩家才能在全站启动自动连接'],
  [!/(?:HomeRevisitActions|BattleResumeActions|queue-dock|loadGuidedTutorialProgress|l12State)/.test(officialHome)
    && lobby.includes("<BattleResumeActions v-if=\"!props.matchmakingOnly && tab === 'match'\"")
    && battleResumeActions.includes('<nav v-if="canContinue"') && battleResumeActions.includes("to=\"/game\"")
    && !battleResumeActions.includes('我的牌库') && !battleResumeActions.includes('我的赛事')
    && !battleResumeActions.includes('loadSavedDecks') && !battleResumeActions.includes('loadPrivateDeck'), '产品首页不显示游玩状态，大厅仅在已确认的当前对局中提供续局或观战，不读取牌库'],
  // 2026-12-03 NET-02 决定：首屏不再等身份校验（此前有界等待 3 秒，公共页首屏被认证服务拖住）。
  // 取而代之的约束是：挂载不得 await 身份；需要账号的路由必须由守卫等待同一次刷新。
  [!mainEntry.includes('await Promise.race([') && mainEntry.includes('void initializeAuth().catch(') && mainEntry.indexOf('initializeAuth()') < mainEntry.indexOf("mount('#app')"), '首屏挂载不得等待身份校验（NET-02）'],
  [l12Net.includes('scheduleReconnect') && l12Net.includes('connectPromise') && l12Net.includes("type: 'ping'") && l12Net.includes("location.protocol === 'https:'"), 'WebSocket 必须防止并发建连、支持断线退避重连和正式站同源选址'],
  [decks.includes("platformRequest<SavedL12Deck[]>('/api/decks', { headers: getRepresentativeDeckRequestHeaders() })") && decks.includes("method: 'PUT'") && decks.includes("method: 'DELETE'"), '玩家牌库必须与账号服务端持久化同步'],
  [lobby.includes('copyRoomCode') && lobby.includes('复制房间码'), '友谊战整备室必须保留房间码复制按钮'],
  [lobby.includes('isRoomHost') && lobby.includes('if (!isRoomHost.value) return') && lobby.includes('const options: RoomOptions = { ...editableRoomOptions.value }') && lobby.includes('updateRoomOptions(options)') && lobby.includes('保存房间规则') && l12Net.includes("type: 'updateRoomOptions'") && friendChallengeNotifications.includes('l12State.friendInvitation = null\n  resolveFriendInvitation(invitation.invitationId, accept)'), '好友邀请接受后必须立即关闭邀请层并进入整备室，且仅房主可在开战前调整房间规则'],
  [lobby.includes('v-model="roomOptions.useCardRestrictions"') && lobby.includes('不启用运营禁限卡') && lobby.includes('启用运营禁限卡') && !lobby.includes('v-model="roomOptions.matchModeId"') && lobby.includes('<option value="season">赛季天灾'), '好友房必须以是否启用运营禁限卡取代排位/休闲模式，并可选择赛季天灾快照'],
  [lobby.includes('maintenance.entryBlocked') && lobby.includes('维护即将开始/维护中，对局功能已关闭。')
    && lobby.includes('maintenanceCountdown(operationsPolicy.value.maintenance, policyNow.value)')
    && lobby.includes('watch(() => l12State.operationsPolicy') && lobby.includes('getEffectiveOperationsPolicy()')
    && lobby.includes("window.addEventListener('l12-resource-operationsPolicy', onOperationsResource)")
    && lobby.includes("detail?.fallback === true && l12State.status !== 'online'")
    && lobby.includes('window.setInterval(() => { policyNow.value = Date.now() }, 1_000)')
    && lobby.includes('window.clearInterval(maintenanceClockTimer)')
    && !lobby.includes('operationsRefreshTimer')
    && maintenanceTicker.includes('l12State.operationsPolicy?.maintenance')
    && lobby.includes("v-if=\"tab !== 'tutorial' && maintenanceView\"")
    && shell.includes('<MaintenanceTicker v-if="route.meta.section === \'battle\'"/>')
    && platform.includes('maintenance: { enabled: boolean; active: boolean')
    && platform.includes("platformRequest<EffectiveOperationsPolicy>('/api/operations/effective-policy', { cache: 'no-store' })")
    && l12Net.includes("dispatchResourceChange('operationsPolicy'") && l12Net.includes('resourceFallbackTimer')
    && l12OperationsStore.includes('public sealed record L12EffectiveMaintenanceView(\n    bool Enabled,')
    && adminOperations.includes('提前广播（小时）') && adminOperations.includes('预计维护时长（小时）'),
    '维护计划必须公开启用态，消费首次HTTP与WebSocket变化推送并仅在断线时低频兜底；本地倒计时、最后快照和权威入口门禁保持不变'],
  [app.includes('/audio/legion12-site.mp3') && app.includes('/audio/legion12-battle-1.mp3')
    && app.includes('/audio/legion12-battle-2.mp3') && settingsModal.includes('v-model.number="audioPreferences.musicVolume"')
    && settingsModal.includes('v-model.number="audioPreferences.sfxVolume"') && settingsModal.includes('v-model="audioPreferences.cardSize"')
    && settingsModal.includes('v-model="audioPreferences.animation"') && settingsModal.includes('v-model="audioPreferences.mobileLayout"')
    && settingsModal.includes('<option value="auto">自动适配</option><option value="on">始终启用</option><option value="off">使用宽屏布局</option>')
    && platform.includes('/api/auth/audio-preferences')
    && app.includes('watch(audioPreferences, value => {')
    && app.includes('if (applyingAccountPreferences) return\n  syncAudioStore()\n  refreshBackgroundMusic()')
    && app.includes('accountSaves.get(owner)') && app.includes('platformState.token !== token')
    && app.includes('generation !== audioSaveGeneration')
    && audioPreferencesModule.includes("localStorage.setItem('l12-audio-preferences-v1'")
    && audioPreferencesModule.includes('Number.isFinite(value)')
    && audioPreferencesModule.includes('store.setBgmVolume') && audioPreferencesModule.includes('store.setSfxVolume')
    && audioPreferencesModule.includes('export function l12MusicOutputVolume')
    && audioPreferencesModule.includes('return normalized * normalized')
    && app.includes('volume: l12MusicOutputVolume()')
    && settingsModal.includes('type="range" min="0" max="1" step="0.01"')
    && settingsModal.includes('class="volume-control"')
    && settingsModal.includes('.audio-setting{display:grid;min-width:0;grid-template-columns:minmax(0,1fr) 92px')
    && settingsModal.includes('.volume-control{display:grid;min-width:0;grid-template-rows:auto auto')
    && settingsModal.indexOf('<label class="volume-control"') < settingsModal.indexOf('<button type="button" class="toggle"')
    && audioPreferencesModule.includes('dataset.l12CardSize') && audioPreferencesModule.includes('dataset.l12Animation')
    && audioPreferencesModule.includes('dataset.l12MobileLayoutPreference')
    && settingsModal.includes('class="feedback-entry"') && settingsModal.includes("emit('feedback')")
    && bugFeedbackEntry.includes("new CustomEvent('l12-open-bug-feedback'") && bugFeedbackEntry.includes('await nextTick()')
    && shell.includes('<L12SettingsModal') && gamePage.includes('<L12SettingsModal') && replayPage.includes('<L12SettingsModal') && deckEditor.includes('<L12SettingsModal'), '音乐、音效、卡牌尺寸、动画与反馈必须由官网/对局/回放/编辑器共用设置框，音乐低音量区使用细分感知曲线，并在每次操作时立即同步实际消费者、DOM显示和本地/账号持久化'],
  [backgroundMusic.includes('const FADE_DURATION_MS = 520') && backgroundMusic.includes('private generation = 0')
    && backgroundMusic.includes('private fades = new Map<HTMLAudioElement, number>()')
    && backgroundMusic.includes('this.fade(audio, volume, generation)') && backgroundMusic.includes('this.fade(previous.audio, 0, generation, true)')
    && backgroundMusic.includes('track.generation !== this.generation') && backgroundMusic.includes('destroy()')
    && app.includes('new BackgroundMusicController()') && !app.includes('new Audio('), '场景切换、对局曲目轮换及快速开关音乐必须由单一代次控制器淡出/淡入，过期ended回调不得叠播或改写当前曲目'],
  [audioPreferencesModule.includes('export function l12AnimationDuration')
    && cardStateTransitionLayer.includes("import { l12AnimationDuration, l12BattleMotionDisabled } from '../audioPreferences'")
    && cardStateTransitionLayer.includes('return l12AnimationDuration(standard, props.playbackSpeed ? 80 : 140)')
    && combatMotionLayer.includes('if (!props.playbackSpeed) return l12AnimationDuration(standardMs, liveMinimumMs)')
    && !combatMotionLayer.includes('presentationDuration(360, 24, 80)') && combatMotionLayer.includes('presentationDuration(920, 260, 160)')
    && zoneMovementLayer.includes('function movementDuration(movement: Movement)')
    && zoneMovementLayer.includes('if (!props.playbackSpeed) return l12AnimationDuration(standardMs, liveMinimumMs)')
    && zoneMovementLayer.includes("'--move-duration': `${movementDuration(active.value)}ms`")
    && zoneMovementLayer.includes('animation:l12-zone-card-flight var(--move-duration,.44s)')
    && zoneMovementLayer.includes('class="moving-card" data-essential-motion')
    && !zoneMovementLayer.includes('@media(prefers-reduced-motion:reduce){.moving-card{animation-duration:')
    && zoneMovementLayer.includes('timer = setTimeout(finish, duration + replayDuration')
    && board.includes('l12AnimationDuration(3000, 700)') && board.includes('l12AnimationDuration(900, 180)'), '动画设置必须被进攻休整合成动画、战斗WAAPI、跨区CSS/WAAPI及公开结算计时共同消费；视觉时长和移动队列锁必须同源，关闭时仍保留必要公开信息最短可读时间'],
  [app.includes(':root[data-l12-card-size="small"] .archive-grid')
    && app.includes(':root[data-l12-card-size="large"] .deck-card-grid')
    && app.includes(':root[data-l12-card-size="small"] .construction-grid')
    && app.includes(':root[data-l12-card-size="medium"] .construction-grid')
    && app.includes(':root[data-l12-card-size="large"] .mine-grid')
    && app.includes(':root[data-l12-card-size="small"] .hand-card-wrap')
    && app.includes(':root[data-l12-card-size="medium"] .hand-card-wrap')
    && app.includes(':root[data-l12-card-size="large"] .formation-slot .card-tile')
    && !app.includes('--l12-user-card-scale'), '卡牌尺寸偏好必须真实覆盖图鉴、牌库编辑器、公共牌库、构筑浏览器、手牌与场面，不得只写入未消费变量'],
  [battleDock.includes('position:relative') && battleDock.includes('width:100%;height:60px')
    && battleDock.includes('title="设置" aria-label="打开对局设置"')
    && battleDock.includes('@click="$emit(\'settings\')"')
    && board.includes('data-ui-contract="selected-card-utility-dock"')
    && board.includes('<BattleUtilityDock @settings="emit(\'settings\')"')
    && board.includes('.selected-card-utility-slot{box-sizing:border-box;width:100%;height:60px;flex:none}')
    && gamePage.includes('@settings="openBattleSettings"')
    && gamePage.includes('<L12SettingsModal @close="closeBattleSettings" @feedback="openBattleFeedback"')
    && gamePage.includes('class="battle-settings-mask"'), '选中卡牌容器下方必须保留横向三按钮工具坞并为其避让，设置入口复用完整设置页且立即作用于当前对局'],
  [adminOperations.includes("id: 'announcements'") && adminOperations.includes('data-ui-contract="independent-long-term-announcements"')
    && adminOperations.includes('不设置结束时间') && adminOperations.includes('data-ui-contract="idempotent-server-start"')
    && adminOperations.includes('previewOperationsSection') && adminOperations.includes('applyOperationsSection')
    && adminOperations.includes('rollbackOperationsSection') && adminOperations.includes('expectedFieldVersions')
    && !adminOperations.includes('applyOperationsConfig(') && !adminOperations.includes('rollbackOperationsConfig(')
    && lobby.includes('data-ui-contract="long-term-announcements-above-deck"')
    && lobby.indexOf('class="deck-selection-block') >= 0
    && lobby.indexOf('data-ui-contract="long-term-announcements-above-deck"') < lobby.indexOf('class="deck-selection-block')
    && platform.includes('/api/admin/operations/config/sections/')
    && platform.includes("crossSectionReplaceIntent: 'replace-all-operations-sections'")
    && l12ServerSources.includes('operations_cross_section_intent_required')
    && platform.includes('/api/admin/operations/server/start'), '运营配置必须按分区预览、字段修订合并和分区回滚；长期公告独立显示，维护结束可空且显式启服使用独立幂等端点'],
  [app.includes('id="l12-notification-rail"') && notificationSurfaces.every(source => source.includes(':to="notificationTarget()"'))
    && noticeRail.includes('.site-modal-mask') && noticeRail.includes('.bug-feedback-mask')
    && noticeRail.includes('overflow:auto') && noticeRail.includes('pointer-events:none'),
    '好友邀请、排位通知和申请共用可滚动区域，设置和反馈优先'],
  [taskNavigation.includes('visibleAdminSections(hasPermission)') && taskNavigation.includes('visibleDomains.reduce(')
    && taskNavigation.includes('@keydown.esc.prevent="escapeNavigation"') && taskNavigation.includes('scroll-padding-top'),
    '后台仅统计可用任务，搜索保留键盘退出与滚动定位'],
  [board.includes('recovery-message') && board.includes("syncing: l12State.recoveryPhase === 'snapshot-mismatch'")
    && board.includes('第 {{ l12State.retryCount }} 次重连') && gamePage.includes("missingGameState.kind === 'loading'"),
    '区分同步和断线，保留重连次数与操作暂停提示'],
  [sharedWaitingStyle.includes('.l12-waiting::before') && sharedWaitingStyle.includes('prefers-reduced-motion:no-preference')
    && sharedWaitingStyle.includes('--l12-animation-scale') && rankings.includes("'l12-waiting': loading"),
    '读取标记跟随状态并尊重动效偏好'],
  [siteLoading.includes('role="status"') && siteLoading.includes('prefers-reduced-motion:no-preference')
    && officialHome.includes('<SiteLoading v-else') && newsPage.includes('<SiteLoading v-if="loading && !visible.length"'),
    '官网与内容列表提供读取状态，保留已显示的内容和减少动态效果设置'],
  [officialHome.includes('loadPublishedHomeCache()') && officialHome.includes('savePublishedHomeCache(payload)')
    && officialHome.includes('generation !== refreshGeneration') && officialHome.includes('scheduleHomeRefresh()')
    && officialHome.includes('ready.value = hasPublishedSnapshot')
    && homePublishedCache.includes("const CACHE_KEY = 'l12-home-published-v2'")
    && homePublishedCache.includes("'l12-home-published-v1', 'l12-site-home-v1'")
    && !officialHome.includes('catch {\n    composition.value = defaultHomeComposition()'), '主页内容API短暂失败时必须冻结最后成功发布快照并退避重试，兼容旧缓存，且无快照时保持加载态而非覆盖成占位内容'],
  [l12Net.includes("export type SandboxDisasterMode = 'all' | 'random' | 'custom' | 'none'") && sandbox.includes('<option value="custom"') && !sandbox.includes('<option value="season"'), '沙盒只能使用全部、随机、自定或无天灾，不得接入赛季天灾池'],
  [lobby.includes('joinMatchmaking') && lobby.includes('七曜值') && lobby.includes('选择本赛季派系') && l12Net.includes("type: 'joinMatchmaking'") && l12Net.includes("type: 'pollMatchmaking'") && l12Net.includes("message.type === 'matchmakingRejected'") && l12Net.includes('startMatchmakingPolling()'), '公开匹配必须使用服务端权威队列、保留等待扩圈轮询并清理拒绝状态，在排位前选择赛季派系'],
  [/class="match-action-stack"[\s\S]*data-ui-contract="season-totals-before-deck"[\s\S]*赛季派系七曜值[\s\S]*class="deck-selection-block deck-selection-block--match"/.test(lobby)
    && lobby.includes("{{ ui('个人七曜值') }} {{ ranked.profile.sevenValue.toLocaleString() }}"), '大厅需将赛季派系汇总放在匹配操作与牌库之间，并区分个人值'],
  [deckLibrary.indexOf('const imagePreview = ref') >= 0
    && deckLibrary.indexOf('const imagePreview = ref') < deckLibrary.indexOf('Boolean(imagePreview.value)'), '牌库挂载时须先初始化预览状态再监听弹窗焦点'],
  [rankings.includes("type RankingTab = 'players' | 'masters' | 'matchups' | 'history'") && rankings.includes('主宰对阵一览') && rankings.includes('历史荣誉') && rankings.includes('row.titles') && rankings.includes('title-badge') && rankings.includes('champion-title') && rankings.includes("type MasterSort = 'games' | 'winRate' | 'firstWinRate' | 'secondWinRate' | 'usageRate'") && rankings.includes('v-model="masterSort"') && rankings.includes('const publicMasterSampleMinimum = 30') && rankings.includes('const rateSort =') && rankings.includes('masterSortSamples') && publicMasterSortingVerified && seasonConfigurationEditor.includes('最高段位第一名称号') && seasonConfigurationEditor.includes('主宰最强玩家称号') && seasonConfigurationEditor.includes('ranked.masterTitles'), '派系前五称号必须标明最高段位门槛，排行榜必须支持玩家榜、主宰榜、多维主宰排序、对阵一览、历史荣誉及醒目的多称号展示，后台必须支持逐主宰最强玩家称号'],
  [rankings.includes('<h1>排行榜</h1>') && !rankings.includes('<h1>排位排行榜</h1>')
    && rankings.includes("import { masterProfileUrl } from '@/l12/specialAssets'")
    && rankings.includes('<MasterMatchupMatrix :masters="matrixRows" :cells="matrixCells"')
    && adminMasterAnalytics.includes('<MasterMatchupMatrix :masters="matrixRows" :cells="matrixCells"')
    && masterMatchupMatrix.includes("const columnWidth = '银臂努阿达'.length * 14 + 44")
    && masterMatchupMatrix.includes('gridTemplateColumns: `64px repeat(${masters.length + 1}, ${columnWidth}px)`')
    && masterMatchupMatrix.includes('class="matrix-rank-head">排名</div>') && masterMatchupMatrix.includes('class="matrix-rank-cell"')
    && masterMatchupMatrix.includes('<template v-else><b>等待</b><span>更多对局</span></template>')
    && masterMatchupMatrix.includes('.matrix-corner{position:sticky;z-index:6;top:0;left:64px')
    && masterMatchupMatrix.includes('.matrix-row-head{position:sticky;z-index:3;left:64px')
    && masterMatchupMatrix.includes('grid-auto-rows:76px')
    && masterMatchupMatrix.includes('height:76px;min-height:76px;max-height:76px')
    && masterMatchupMatrix.includes('width:44px;height:44px'), '排行榜名称必须收口，排行与后台共用矩阵；矩阵首列排名、次列我方主宰、全部主宰列按银臂努阿达等宽，空样本两行且全行固定76px，并为44px主宰头像保留内距'],
  [disasterPoolPicker.includes('data-ui-contract="landscape-disaster-pool-picker"')
    && disasterPoolPicker.includes('class="pool-card-art"')
    && disasterPoolPicker.includes('intent="detail" fit="contain"')
    && disasterPoolPicker.includes('.pool-card-art{display:block;width:100%;aspect-ratio:8/5;overflow:hidden')
    && disasterPoolPicker.includes('class="pool-card-copy"')
    && disasterPoolPicker.includes('.pool-card-copy b,.pool-card-copy small{position:static')
    && !disasterPoolPicker.includes('intent="thumb"')
    && seasonConfigurationEditor.includes('<DisasterPoolPicker v-model="draft.configuration.disasterPool.cardIds"')
    && tournamentCenter.includes('<DisasterPoolPicker v-model="form.disasterCardIds"'), '赛季与赛事天灾池必须复用公共选择器，以不旋转、不裁切的8:5横版完整卡图展示，并将卡名和卡号置于卡图外的独立信息区'],
  [lobby.includes('class="ranked-rules-button"') && lobby.includes('>排位规则</button>') && lobby.includes('rankedRulesOpen') && lobby.includes('七曜值') && lobby.includes('段位与派系称号') && lobby.includes('最强主宰规则') && lobby.includes('排位用时') && lobby.includes('本赛季天灾') && lobby.includes('本赛季禁限卡'), '大厅排位区必须提供排位规则按钮，并集中说明七曜、派系段位称号、最强主宰、动态时限和赛季天灾/禁限卡'],
  [lobby.includes('赛季持续周期') && lobby.includes('formatSeasonPeriod') && lobby.includes('<RulesCardSummary') && lobby.includes(':disaster-card-ids="operationsPolicy.disasterCardIds"') && lobby.includes(':card-restrictions="operationsPolicy.cardRestrictions"') && rulesCardSummary.includes('<CardImage') && rulesCardSummary.includes('<CatalogCardDetails') && rulesCardSummary.includes('inspect(group.cardId)') && rulesCardSummary.includes('rule.excludedMasterIds') && rulesCardSummary.includes('rule.masterId') && rulesCardSummary.includes('disasterMode === \'none\''), '排位规则必须展示赛季周期，并用共享组件按主宰范围显示天灾/禁限卡及图鉴详情，不丢失未知卡号'],
  [lobby.includes('.ranked-rules-modal{grid-template-rows:auto minmax(0,1fr) auto') && lobby.includes('.ranked-rules-scroll{min-height:0;align-content:start;overflow-x:hidden;overflow-y:scroll'), '排位规则正文必须拥有独立纵向滚动区，在小视口中也能阅读全部内容'],
  [shell.includes('<router-link class="site-brand" to="/"') && !shell.includes('<span>LEGION 12</span>') && !shell.includes('<small>十二军团</small>') && shell.includes('.site-brand img{width:44px;height:44px;border:0;border-radius:0;object-fit:contain'), '主页侧栏品牌区必须只显示无外框的白色 Logo-Mini，不得附带中英文文字'],
  [globalBugFeedback.includes('v-model="form.bugDescription"') && globalBugFeedback.includes('v-model="form.suggestion"') && globalBugFeedback.includes('if (!bugDescription && !suggestion)') && globalBugFeedback.includes('提及卡牌的时候请勿使用俗称，最好使用卡牌编号（例：S01-0001）') && globalBugFeedback.includes('描述你希望优化的Bug、操作体验或界面效果'), '全局反馈必须分为 Bug 提交与优化建议，任填一项即可提交并保留明确填写提示'],
  [profilePage.includes('class="title-manager"') && profilePage.includes('ranked.profile.masterTitles') && profilePage.includes('saveRankedTitle') && platform.includes("'/api/ranked/title'") && board.includes('playerBadges') && board.includes('battleRank(enemyBadge)') && board.includes('battleTierLabel(enemyBadge)') && board.includes('enemyBadge?.placementTitle') && board.includes('myBadge?.masterTitle'), '个人页必须可选择已获得的最强主宰称号；对战玩家信息仅对各派系最高段展示全服名次，有段位称号时以称号替代普通段位，并保留所选主宰称号'],
  [board.includes("choiceMode === 'mixed-board-payment'") && board.includes("? '确认费用' : '确认目标'") && board.includes('lockedChoices'), '混合场面费用必须在同一场面直选条选择，唯一资源自动锁定且与弃置对象一并确认'],
  [rankedTicker.includes('@animationend="complete"') && rankedTicker.includes('animation:ranked-message-once 16s linear 1 both') && rankedPlayback.includes('claimNextRankedBroadcast') && rankedPlayback.includes('completeCurrentRankedBroadcast') && rankedPlayback.includes('accountId'), '排位广播必须按账号领取，完整播放一次后确认，不得在页面内循环重播同一消息'],
  [seasonConfigurationEditor.includes('data-ui-contract="ranked-broadcast-config"') && seasonConfigurationEditor.includes('ranked.broadcast.displaySeconds') && seasonConfigurationEditor.includes('ranked.broadcast.minimumTierIndex'), '排位广播的时长、大厅延迟、间隔、门槛和类别开关必须由后台统一配置'],
  [board.includes('selected-card-inspector-anchor') && board.includes(':style="modalInspectorVisible ? inspectorFloatStyle : undefined"'), '弹框期间详情必须由原选中卡牌框锚点定位'],
  [!board.includes('.modal-card-inspector') && !prompt.includes('.prompt-card-inspector'), '不得保留第二套弹框详情框样式'],
  [privateEditorSavedPanelsContract(deckEditor), '已保存牌库必须在桌面保持详情栏列表与明确选中态，并在移动端通过独立可滚动弹框选择，不得恢复顶部下拉菜单'],
  [board.includes('card.playCost ?? card.currentCost ?? card.cost'), '手牌可打出校验必须使用服务端动态费用'],
  [battleLog.includes('class="event-message"') && battleLog.includes('overflow-wrap:anywhere'), '对局记录必须使用可换行的独立消息容器'],
  [board.includes('<Teleport :to="landscapeTeleportTarget()">') && board.includes('public-card-reveal-animation') && board.includes('.public-reveal-animation{z-index:903}') && visualTransitionProjection.includes("event.type === 'effect-trigger'") && visualTransitionProjection.includes("event.type === 'effect-response'") && visualTransitionProjection.includes("event.type === 'effect-activation'") && visualTransitionProjection.includes('event.effectSceneId') && visualTransitionProjection.includes('event.cards?.slice(0, 1)') && board.includes("event.type === 'reveal'") && board.includes("event.playerIndex !== props.game.you") && board.includes("event.type === 'effect-trigger' && /展示|公开/.test(event.text)") && board.includes("event.type === 'search' && /展示|加入手牌/") && /text:\s*publicRevealText\(event\)/.test(board) && board.includes('text: caption.text') && board.includes('const override = event.effectText?.trim()') && board.indexOf('if (override) return override') < board.indexOf('/花魁的馈赠/.test(text)') && board.includes('花魁的馈赠将〈${card.name}〉加入手牌') && board.includes('l12AnimationDuration(3000, 700)') && !board.includes('reveal-confirm') && !board.includes('public-reveal-mask'), '公开展示与检索仍只向非发动方播放；结构化触发、响应与发动向双方播放且只展示权威来源卡。两者共享无蒙版非阻塞队列、后台文案与统一时长'],
  [prompt.includes("const usesDetailCardImages = computed(() => isDisasterChoice.value || isInfoConfirm.value)") && prompt.includes(":intent=\"usesDetailCardImages ? 'detail' : 'thumb'\"") && prompt.split(":alt=\"entry.card.name || '天灾'\" intent=\"detail\"").length - 1 === 2 && prompt.includes("'disaster-choice': isDisasterChoice"), '公开天灾禁选、随机公开、触发确认及已公开历史必须请求详情级高清图，不得使用缩略图源'],
  [board.includes(':inspector-visible="modalInspectorVisible"') && prompt.includes("'inspector-active': inspectorVisible") && prompt.includes('--inspector-safe-lane:clamp(118px,19vw,258px)') && prompt.includes('--inspector-safe-lane:92px') && prompt.includes('@media(max-width:520px)')
    && boardSearchSpace.includes('const logicalWidth = inspectorAnchor.value.offsetWidth') && board.includes('transform: `scale(${floatScale})`')
    && boardSearchSpace.includes('const adaptiveBoardToken = (base: number, currentScale: number)')
    && boardSearchSpace.includes("'--l12-board-copy': `${adaptiveBoardToken(13, floatScale)}px`") && board.includes("'--l12-board-meta': `${adaptiveBoardToken(11, floatScale)}px`") && board.includes("'--l12-effect-copy': `${adaptiveBoardToken(13, floatScale)}px`") && board.includes('inspector-style-scope') && board.includes('overflow:auto!important'), '弹框期间原选中详情必须固定侧置并保持原容器的大小和位置，继承连续缩放的语义字号层级，为核心弹框保留安全区，在窄屏与缩放下也不得互相遮挡'],
  [battleLogViewModel.includes('function foldCauseDetails(') && battleLogViewModel.includes('event.causeSequence ?? event.sequence')
    && battleLogViewModel.includes('foldCauseDetails(rows, ordered)')
    && battleLogViewModel.includes('splitStandaloneDetails(')
    && battleLogViewModel.includes('STANDALONE_LOG_TYPES')
    && battleLogViewModel.includes('没有匹配的结算流程')
    && battleLog.includes('row.detail?.length') && battleLog.includes('action-toggle') && battleLog.includes('expandedActions'),
    '玩家战报必须按 causeSequence 折叠成一行一操作：意图事件成行，结算细节进入该行 detail 并由「查看明细」展开'],
  [boardSearchSpace.includes("event.type === 'disaster-reveal'") && boardSearchSpace.includes("event.playerIndex === null")
    && battleLogViewModel.includes("case 'disaster':") && battleLogViewModel.includes("case 'disaster-active':")
    && battleLogViewModel.includes("case 'effect':"), '天灾必须向双方播放，已发动效果必须进入玩家白名单日志；内部响应阶段不得直接暴露'],
  [(board + boardDisasterHelpers).includes('resolvedDisasterIds') && (board + boardDisasterHelpers).includes("return 'active'") && (board + boardDisasterHelpers).includes("return 'resolved'")
    && board.includes('.session-disaster-strip button.unrevealed')
    && board.includes('.session-disaster-strip button.resolved{border-color:#76508f')
    && board.includes('.session-disaster-strip button.active{border-color:#bc6cff'), '本局天灾圆形图必须区分未发动灰色、已发动暗紫色与当前生效亮紫色，并由权威天灾实例状态驱动'],
  [board.includes('data-ui-contract="dice-event-animation"') && board.includes("event.type === 'dice'") && battleLogViewModel.includes("case 'dice':") && board.includes('@keyframes l12-dice-roll') && board.includes('.dice-reveal-animation{z-index:904}'), '普通掷骰事件必须在交互层下方播放非阻塞动画并保留可读日志'],
  [prompt.includes("prompt.value?.kind === 'option'") && prompt.includes('effect-option-list')
    && prompt.includes('orderedEffectChoices') && prompt.includes('declineChoices')
    && prompt.includes('.prompt-choices.effect-option-list{display:grid')
    && prompt.includes('grid-template-columns:repeat(auto-fit,minmax(min(100%,180px),1fr))')
    && prompt.includes('grid-auto-rows:1fr')
    && prompt.includes('overflow:visible'), '效果/费用分支必须按原顺序自适应同屏排列，三项不得依赖横向拖动，且不发动固定在最后'],
  [prompt.includes('isUniformTextOptionList') && prompt.includes('uniform-text-option-list')
    && prompt.includes('.prompt-choices.uniform-text-option-list>button,.prompt-choices.uniform-text-option-list>button.decline-action')
    && prompt.includes('height:auto;min-height:82px!important;max-height:none'), '所有非卡牌同级选项必须共享等大网格，拒绝、选中、禁用和长文本随同组最长内容扩展，不得裁切关键后果'],
  [prompt.includes("booleanData(id, 'hasPrintedCost')") && prompt.includes('hasPrintedCost: detail.hasPrintedCost') && replayModel.includes("trait.endsWith('专属')"), '衍生卡在弹框与历史回放中不得伪造不存在的印刷费用'],
  [cardTile.includes('Math.max(0, props.card.playCost')
    && cardTile.includes('Math.max(0, props.card.troops)')
    && cardTile.includes('Math.max(0, props.card.displayBaseTroops')
    && prompt.includes("Math.max(0, card?.playCost")
    && prompt.includes("Math.max(0, card?.troops")
    && prompt.includes("Math.max(0, card?.baseTroops")
    && replayModel.includes("currentCost: Math.max(0")
    && replayModel.includes("hp: Math.max(0"), '卡牌、弹框和回放中的费用、兵力及血量不得显示负数'],
  [!matchRecords.includes("import GameBoard from './game/GameBoard.vue'")
    && !matchRecords.includes('selectMatch(matches.value[0])')
    && matchRecords.includes("router.push({ name: 'match-replay'")
    && matchRecords.includes("rememberImportedReplay(detail)")
    && matchRecords.includes("router.push({ name: 'json-replay'"), '对局记录只允许选择摘要；服务器记录由玩家确认后播放，本地JSON打开后直接进入独立回放路由，不得加入记录列表或嵌入渲染棋盘'],
  [matchRecords.includes('/api/matches?limit=10') && matchRecords.includes('<h1>对局回放</h1>')
    && matchRecords.includes('仅保存7天内最近10场回放，历史回放文件可能随版本更新失效。')
    && l12ServerSources.includes('IsWithinRecentPlayerReplayWindowAsync')
    && l12ServerSources.includes('RunPlayerReplayCleanupIfDueAsync'), '玩家回放必须限制7天内最近10场并由服务端统一可见性与每日清理保护'],
  [router.includes("name: 'json-replay'") && router.includes("name: 'match-replay'") && router.includes("name: 'admin-match-replay'")
    && replayPage.includes('<GameBoard v-else-if="currentGame" :game="currentGame" :replay-focus-card="replayFocusCard"')
    && replayPage.includes(':replay-playback-speed="playbackSpeed" :reveal-both-hands="isAdminReplay" read-only @replay-presentation-change="replayPresentationBusy = $event"')
    && replayPage.includes('>上一步</button>') && replayPage.includes("playing ? '暂停' : '播放'")
    && replayPage.includes("replayBuffering ? '缓冲中' : '下一步'") && replayPage.includes("isAdminReplay.value ? '返回后台对局档案' : '返回对局记录'")
    && gameReentry.includes('!route.replay') && router.includes('replay: router.currentRoute.value.meta.replay === true') && l12Net.includes('createGameReentryController(loadGameRouter)')
    && board.includes('props.readOnly || !l12State.gmEnabled'), '回放必须使用与正式对战一致的独立全屏棋盘，左下提供上一步/播放/下一步，右上返回记录，并且不得被现存实时对局或沙盒控制状态污染'],
  [replayPage.includes('const playbackSpeed = ref<1 | 2 | 3>(1)')
    && replayPage.includes('Math.round(3000 / playbackSpeed.value)')
    && replayPage.includes('if (replayPresentationBusy.value)')
    && replayPage.includes('timer = window.setTimeout(() => void advancePlayback(generation), 40)')
    && !replayPage.includes('const interval = 2700 / playbackSpeed.value')
    && replayPage.includes('([1, 2, 3] as const)') && replayPage.includes('{{ speed.toFixed(1) }}')
    && replayPage.includes('if (atLast.value) return stop()') && replayPage.includes('class="replay-result"')
    && replayPage.includes('recordedMatchOutcome(detail.value.match, raw)')
    && replayPage.includes("if (outcome.kind === 'ongoing') return null")
    && replayOutcome.includes("if (phase !== 'GameOver' && phase !== 10) return { kind: 'ongoing' }")
    && replayOutcome.includes("kind: draw ? 'draw' : 'unknown'")
    && replayPage.includes('players: [0, 1].map(index =>') && replayPage.includes("outcome.winner === index ? '胜' : '负'"), '三类共用回放必须默认1倍速并提供1.0/2.0/3.0切换；按倍速等待演出，末帧停止，只有权威终局事实可显示赛果，未知结果不得推断平局'],
  [gamePage.includes('data-ui-contract="manual-game-over-exit"')
    && gamePage.includes("game.value?.phase === 'GameOver'")
    && gamePage.includes("const destination = tutorialRoom ? '/battle/tutorial'")
    && gamePage.includes(": sandboxRoom ? '/sandbox'")
    && gamePage.includes(": tournamentCode ? `/battle/tournaments/${encodeURIComponent(tournamentCode)}` : '/lobby'")
    && gamePage.includes('leaveRoom()') && gamePage.includes('router.push(destination)')
    && !gamePage.includes('returnToRoom'), '胜负结算必须保持到玩家主动返回；返回时离开当前房间，并按教学、测试沙盒、赛事或普通大厅的来源回到对应入口'],
  [adminMatches.includes("name: 'admin-match-replay'")
    && replayPage.includes('Promise.all([adminApi.match(matchId, controller.signal), adminApi.replayPage(matchId, undefined, plan.limit(), controller.signal)])')
    && replayPage.includes('plan.observe(await adminApi.replayPage(matchId, cursor, plan.limit(cursor), signal))')
    && replayPage.includes('ensureReplayStepLoaded') && replayPage.includes('new ReplayArchiveLoader(')
    && adminMatches.includes('view: view.value') && replayPage.includes("query: { ...route.query, section: 'matches'")
    && replayModel.includes('export function adminReplayDetail')
    && platform.includes('/replay?${params}')
    && !platform.includes('includeReplay=true')
    && l12ServerSources.includes('includeReplay ? "read-replay" : "read-detail"')
    && !replayPage.includes('adminApi.match(matchId, true)')
    && !adminMatches.includes('technical-replay') && !adminMatches.includes('JSON.stringify(detail.replay'), '玩家记录、JSON与后台对局档案必须共用同一个全屏回放播放器；后台回放须按稳定游标逐页读取，不能再请求一次性全量命令，并清除旧原始JSON渲染'],
  [prompt.includes('naturalChoiceLabel(prompt.value?.choiceLabels?.[id], id)') && prompt.includes('safeChoiceFallback(id)') && !prompt.includes('const choiceLabels: Record<string, string>'), '效果选项必须优先显示服务端权威自然语言标签，并且只能用不泄露协议值的通用文案兜底'],
  [playerMat.includes('entry.enabled === false || entry.triggerOnly') && playerMat.includes('.faction-effect-actions button:disabled'), '不可发动与仅触发时发动的效果必须保留可查看文本、灰置且不可点击'],
  [deckEditor.includes('saved-deck-entry') && deckEditor.includes('mobile-saved-decks-list') && deckEditor.includes('chooseMobileSavedDeck'), '保留牌库编辑器选择入口与弹框载入回滚防护'],
  [!deckEditor.includes('STARTER COPY') && !deckEditor.includes('importPreset'), '牌库编辑器不得重新引入 Starter Copy 区块'],
  [prompt.includes('<OpeningFaceoff ') && openingFaceoff.includes('<CardImage :card-id="player.master.masterId" :legacy-url="player.master.masterImageUrl"')
    && openingFaceoff.includes('class="opening-master-card"'), '先后手开场必须通过既有卡图组件展示权威主宰卡面'],
  [playerMat.includes('godPowerLogoUrl') && specialAssets.includes('olympus-god-power.png'), '神力必须使用官方神力标志'],
  [deckProfile.includes('data-deck-profile') && deckProfile.includes('masterProfileUrl(masterId, fallbackUrl)') && deckProfile.includes('class="deck-profile__portrait"'), '独立主宰头像必须保留共享 Profile 资源读取，不得各自裁切卡面'],
  [privateModeLegalityContract(savedDeckSelector), '大厅共享牌库选择器必须逐副展示当前模式合法性并明确提示无可用牌库'],
  [savedDeckSelector.includes("emit('cancel')") && savedDeckSelector.includes("emit('confirm', selected.value.deck)")
    && !savedDeckSelector.includes('saveSelectedDeckName(')
    && savedDeckSelector.includes('draftName.value = props.currentDeckName'), '共享牌库选择器取消必须无副作用，且只有确认事件可提交草稿选择'],
  [decks.includes("'ranked', 'casual', 'friendly', 'sandbox-player', 'sandbox-opponent'")
    && decks.includes('scopedSelectedDeckStorageKey(scope)') && decks.includes('saveSelectedDeckName')
    && decks.includes('L12_DECK_SELECTION_SCOPES.map(scope =>')
    && decks.includes('interpretDeckSelection(previous, key, raw)')
    && decks.includes('migrateDeckSelectionReferences(context, previous, decks)')
    && decks.includes('deckCacheDatabase.update(context.scope, null, state =>')
    && decks.includes('scope: deckDatabaseScope(deploymentBasePath, deckCacheOwner(accountId))')
    && decks.includes('commitDeckCache({ getItem: () => state.cacheRaw, setItem: (_key, raw) => { state.cacheRaw = raw } }, context.storageKey, previous, decks, activity, aliases')
    && !decks.includes('commitDeckCache(localStorage,'), '当前牌库必须按排位、休闲、好友房及沙盒双方隔离持久化，删除后的选择须与缓存单次提交一同逻辑失效（行为由test-deck-sync-authority覆盖）'],
  [lobby.includes("import SavedDeckSelector from '@/l12/SavedDeckSelector.vue'")
    && lobby.includes("scope === 'ranked'") && lobby.includes("scope === 'friendly' && friendlyUsesRestrictions()")
    && lobby.includes("const tab = ref<'match' | 'friendly' | 'watch' | 'tutorial'>('match')")
    && lobby.includes("<PublicWatchPanel v-else-if=\"tab === 'watch'\"")
    && lobby.includes('data-lobby-art-slot="watch"')
    && !lobby.includes("tab.value === 'sandbox'") && lobby.includes('<TutorialPage v-else embedded @exit-tutorial="exitTutorial" />')
    && !lobby.includes('进入教学目录')
    && !lobby.includes('/decks?from=%2Fbattle%2Flobby')
    && !lobby.includes('class="room-decks"'), '排位、休闲与好友房必须复用闭环选择器，好友房按房规启用禁限卡且不得跳转牌库页；公开单人入口必须进入教学，不得重新暴露沙盒'],
  [sandbox.includes("import SavedDeckSelector from '@/l12/SavedDeckSelector.vue'")
    && sandbox.includes("selectorTarget = 'sandbox-player'") && sandbox.includes("selectorTarget = 'sandbox-opponent'")
    && !sandbox.includes('operationsPolicy') && !sandbox.includes('<select v-model="playerDeckName"')
    && !sandbox.includes('<select v-model="opponentDeckName"'), '沙盒双方必须复用同一保存牌库选择器，且不得套用赛季禁限卡或退回原生下拉'],
  [[deckEditor, deckLibrary, lobby, sandbox, savedDeckSelector].every(source => /import DeckCover from/.test(source) && /<DeckCover\b/.test(source)), '牌库编辑器、牌库页、对战房间、共享选择器和沙盒的封面必须统一接入 DeckCover'],
  [!deckLibrary.includes('<div class="banner-strip">') && !lobby.includes('<div class="deck-thumb">库</div>'), '牌库封面不得恢复独立裁切条或“库”占位图替代共享封面'],
  [playerMat.includes('const displayMoraleSlots = computed') && moraleDecision.includes('payable(right.resource) - payable(left.resource)') && moraleDecision.includes('rank(left.resource) - rank(right.resource)') && moraleDecision.includes("isGodPower ? (tapped ? 2 : 0) : (tapped ? 3 : 1)") && playerMat.includes("orderedMorale(props.player, props.paymentChoiceIds)") && moraleDecision.includes("orderedMorale(player, ids)") && playerMat.includes(':key="morale.instanceId"') && playerMat.includes('inspectOrSelectMorale(morale.instanceId)') && board.includes(':key="choice.id"') && board.includes('togglePaymentResource(choice.id)'), '费用资源必须优先展示当前可支付实例，再按状态排序，桌面与大面板均必须保留真实士气实例 ID 作为支付与返还目标'],
  [playerMat.includes('class="god-power-logo"') && playerMat.includes('sepia(1) saturate(3.2)') && playerMat.includes('border-color:#f4dda1'), '神力必须使用淡黄色 Logo 与独立描边，不能继续与白色士气图标混淆'],
  [cardTile.includes('attachedGroups') && cardTile.includes('attached-card-orbs') && cardTile.includes("$emit('focusCard', group.card)")
    && cardTile.includes('<RoundCardImage') && cardTile.includes('<b v-if="group.count > 1">{{ group.count }}</b>')
    && !cardTile.includes('<i v-else>{{ group.card.name.slice(0, 1) }}</i>')
    && roundCardImage.includes('roundCardUrl(props.cardId)') && roundCardImage.includes('<CardImage v-else')
    && roundCardImage.includes("objectPosition: 'center 28%'") && roundCardImage.includes('alt=""'), '叠放卡牌必须以圆形卡图表达：有专用圆图则使用圆图，否则裁切真实卡面中上部；不得显示卡名或首字，数量仅在复数时显示'],
  [l12StructuredSemantics.includes('GrantsStrongAttackWhileAttached')
    && l12StructuredSemantics.includes('HasEffectiveStrongAttack')
    && l12GameEngine.includes('HasEffectiveStrongAttack(card)'), '王者之剑、侵掠如火、自身与临时强攻必须共用同一有效关键词查询'],
  [cardTile.includes('const keywordRows = computed') && cardTile.includes('entries.slice(index * 3, index * 3 + 3)')
    && cardTile.includes('data-ui-contract="keywords-three-per-row-upward"') && cardTile.includes('class="card-keyword-row"')
    && cardTile.includes('bottom:var(--l12-card-keyword-bottom);display:flex') && cardTile.includes('flex-direction:column-reverse')
    && cardTile.includes('align-items:stretch;gap:var(--l12-card-keyword-gap);transform:translateX(-50%)')
    && cardTile.includes('.card-keyword-row{display:flex;width:100%;min-width:0;align-items:center;justify-content:center;gap:var(--l12-card-status-gap)}')
    && cardTile.includes('padding:var(--l12-card-keyword-pad);font-size:var(--l12-card-keyword-font)')
    && !cardTile.includes('status-strong'), '当前生效关键词必须在兵力上方整组居中，每行最多3个且换行向上生长，不得溢出卡牌容器或恢复单字角标'],
  [cardTile.includes("props.card.isMasterLegion === true") && cardTile.includes('displayBaseTroops'), '孙悟空等主宰军团化实体必须显示权威兵力且设定兵力不误判为增益'],
  [cardTile.includes('position:static!important') && roundCardImage.includes("objectPosition: 'center 28%'")
    && roundCardImage.includes('overflow:hidden;border-radius:50%'), '圆形叠放卡图不得被全局卡图定位规则覆盖，通用裁切必须取真实卡面中上部'],
  [playerMat.includes("entry.id === 'trialAdvance'") && playerMat.includes('function canTrial') && playerMat.includes("'trialAdvance')"), '试炼军团必须拥有与进攻、移动并列的直接试炼按钮'],
  [playerMat.includes("!card.trialCompleted && (card.trialProgress ?? 0) < 8")
    && (board + boardDisasterHelpers).includes("!candidate.trialCompleted") && (board + boardDisasterHelpers).includes("(candidate.trialProgress ?? 0) < 8"), '当前可推进试炼的按钮与进度标记必须跳过已达8但尚未翻面的试炼，继续指向后续仍可推进的试炼'],
  [playerMat.includes("@click.stop=\"canShowCardFace(trial) && selectZoneCard(trial)\""), '试炼卡必须复用公开区域卡牌能力入口；己方未完成试炼仍可查看详情，对方未知试炼保持不可见'],
  [playerMat.includes('v-if="trial.instanceId === currentTrialInstanceId" class="trial-progress"')
    && board.includes('v-if="isCurrentTrial(viewEnemy.specialZones?.trials, trial)"')
    && board.includes('v-if="isCurrentTrial(viewMe.specialZones?.trials, trial)"')
    && board.includes(':disabled="trial.hidden"'), '桌面和手机均展示当前试炼的公开进度，隐藏试炼身份不能隐藏进度，也不能允许点击对手的暗牌'],
  [playerMat.includes('aspect-ratio:1752/1255') && playerMat.includes('<img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp"')
    && !playerMat.includes('<img v-if="trial.hidden && side === \'opponent\'" class="trial-card-back"')
    && board.includes('<img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp" alt="对方未揭示的试炼"')
    && board.includes('<img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp" alt="我方未揭示的试炼"')
    && playerMat.includes('class="trial-progress"') && playerMat.includes('width:46px;min-width:46px;height:46px;min-height:46px')
    && playerMat.includes('font-variant-numeric:tabular-nums'), '宽屏和移动端的双方未揭示试炼必须统一读取专用横版卡背，不得让本方可查看权限落入通用主牌背回退；进度数字使用不会被挤压的独立大尺寸容器'],
  [handArea.includes('data-ui-contract="field-sized-safe-hand"') && handArea.includes('const cardWidth = computed(() => 114.4)')
    && handArea.includes('width:114.4px;height:160.6px;flex-basis:114.4px')
    && board.includes('.formation-slot .card-tile.tapped){width:114.4px;height:160.6px;flex-basis:114.4px}')
    && board.includes('.board-center{--l12-hand-lane-height:160px;--l12-clock-track-width:196px;display:grid;min-height:0;')
    && board.includes('width:calc(100% - 400px)') && board.includes('.board-center.timed-board>.l12-hand{width:calc(100% - 424px);transform:none}') && board.includes('z-index:40')
    && handArea.includes('overflow-x:auto') && handArea.includes('ResizeObserver'), '双方手牌必须与场上军团同尺寸并高于场面可点击；排位计时使用手牌行右侧196px安全轨，多数量时按实测宽度扇形收拢或横向滚动'],
  [board.includes('v-if="spectatorLiveView && !showBothHands" class="spectator-hand" :class="{ \'mobile-primary-hand\': mobilePrimaryHandPlayerIndex === viewMe.playerIndex }" hidden :count="viewMe.handCount || 0"')
    && gamePage.includes(':spectator-live-view="l12State.spectating"')
    && board.includes('class="opponent-hand" :class="{ \'mobile-primary-hand\': mobilePrimaryHandPlayerIndex === viewEnemy.playerIndex }" hidden :count="viewEnemy.handCount || 0"')
    && gamePage.includes(":referee-live-view=\"l12State.spectating && l12State.observerView === 'referee'\"")
    && board.includes('props.readOnly && (props.revealBothHands || props.refereeLiveView)')
    && !board.includes("l12State.spectating && l12State.observerView === 'referee'")
    && board.includes('l12State.gmEnabled || showBothHands')
    && board.includes('if (props.readOnly) { focusCard.value = card; return }')
    && board.includes(':show-play-action="!readOnly &&')
    && l12Net.includes("observerView: 'public' as 'public' | 'referee'")
    && l12Net.includes("message.spectating && message.observerView === 'referee' ? 'referee' : 'public'")
    && replayPage.includes("route.name === 'admin-match-replay'") && replayPage.includes('if (!game || !isAdminReplay.value) return game')
    && replayPage.includes("card?.hidden && card.cardId && card.cardId !== 'hidden-card'")
    && !replayModel.includes('revealBothHands'), '普通观战和玩家回放继续使用牌背；只有权威裁判观战及后台专属回放显示双手与盖伏正面，且始终只读'],
  [playerMat.includes('class="master-marker-track"') && playerMat.includes('.master-marker-track{position:absolute') /* 结构存在性；真实级联与几何由 scripts/test-l12-commander-layout.mjs 用计算样式验证 */ && playerMat.includes('.master-marker-track{top:-70px}.side-opponent .master-marker-track{top:auto;bottom:-70px}')
    && playerMat.includes('--marker-step:36px;--marker-size:32px') && playerMat.includes('--marker-step:24px;--marker-size:20px')
    && playerMat.includes('<RoundCardImage card-id="S02-06S1"') && playerMat.includes('<RoundCardImage :card-id="card.cardId"')
    && playerMat.includes("props.controllable && props.paymentChoiceIds?.includes('rune:' + index)")
    && playerMat.includes('if (!runePayable(index)) return') && playerMat.includes('grid-template-columns:repeat(3,24px)')
    && playerMat.includes(':disabled="trial.hidden && side === \'opponent\'"'), '五罐与符文共用圆图及固定步距，支付限定可控侧，对方隐藏试炼不可操作'],
  [!playerMat.includes('class="rune-zone"') && !playerMat.includes('class="canopic-track"'), '符文与卡诺匹斯不得恢复各自独立的定位父级'],
  [board.includes('destructionRoundBackUrl'), '本局天灾圆形未知卡必须使用圆形天灾卡背'],
  [specialAssets.includes('disasterRoundUrl') && board.includes('disasterRoundUrl(card.cardId, card.imageUrl)') && board.includes('destructionRoundBackUrl'), '本局已知天灾必须使用官方圆形卡图，未知天灾继续使用专用卡背'],
  [lobby.includes('visibleDeckLabel') && lobby.includes('player.playerIndex === l12State.room?.yourPlayerIndex'), '房间内不得向对手公开牌库名称'],
  [openingHandEligibility.includes("构筑时不计入卡组数量") && decks.includes('bypassesNormalDrawDeck(card)')
    && decks.includes("`${counted}${uncounted ? `(${uncounted})` : ''}`"), '不计入构筑上下限的卡牌必须使用通用规则识别，并以 40(3) 形式单列数量'],
  [deckEditor.includes('publicDeckApi.publish') && deckEditor.includes("publicationId.value = ''") && deckEditor.includes("preservePublication = false"), '牌库编辑器须支持公开/更新公开牌库，并在新建、另存或切换本地牌库时隔离公开版本身份'],
  [publicDeckServerSummarySortContract(deckLibrary) && publicDeckAuthorActionsContract(publicDeckDetail), '公开牌库必须由服务端持久化，且仅作者显示编辑与删除入口'],
  [publicDeckConsumerContract.sharedBrowserConsumer && publicDeckConsumerContract.uniqueDetailOwnership
    && publicDeckDetail.includes("add(entry.value.deck.cardIds, 'main')") && publicDeckDetail.includes("add(entry.value.deck.moraleIds, 'morale')")
    && publicDeckDetail.includes("add(entry.value.deck.specialIds ?? [], 'special')") && publicDeckDetail.includes('automaticExtraCardIdsForMaster')
    && deckConstructionBrowser.includes('grid-template-rows:auto minmax(2.8em,auto) auto')
    && deckConstructionBrowser.includes('overflow-wrap:anywhere') && deckConstructionBrowser.includes('white-space:normal'), '公开牌库详情必须复用对局档案构筑查看器，展示主牌、士气与全部额外卡，卡框稳定且完整卡名不被裁切'],
  [prompt.includes('const displayCardIds = computed') && prompt.includes('if (displayCardIds.value.length) return displayCardIds.value')
    && prompt.includes('displayCardIds.value.length > 0') && prompt.includes('if (!p || !p.validChoices.includes(id)) return')
    && prompt.includes('v-for="choice in supplementalChoices"') && prompt.includes('@focus="focusChoice(choice)"'), '通用选项弹框必须把 displayCardIds 作为仅供查看的卡牌行，可打开卡牌详情但不得把展示牌误作合法选择，确认项保留在统一页脚'],
  [hasInvitationTemplate(friendChallengeNotifications)
    && friendChallengeNotifications.includes('aria-modal="false"') && friendChallengeNotifications.includes('invitationMinimized')
    && friendChallengeNotifications.includes('position:fixed;z-index:160;right:18px;bottom:18px')
    && app.includes('<FriendChallengeNotifications v-if="showFriendChallengeNotifications" />')
    && app.includes('!immersive.value || adaptiveEditor.value') && !hasInvitationTemplate(shell)
    && l12Net.includes("message.type === 'friendInvitationResolved' || message.type === 'friendInvitationRevoked'")
    && l12Net.includes('l12State.friendInvitation?.invitationId === message.invitationId')
    && l12Net.includes('l12State.outgoingFriendInvitation?.invitationId === message.invitationId')
    && l12Net.includes("else if (message.type === 'friendRoomCreated')")
    && l12Net.includes("type: 'cancelFriendInvitation', invitationId")
    && friendChallengeNotifications.includes('@click="cancelOutgoingInvitation"') && friendChallengeNotifications.includes('outgoingInvitationMinimized')
    && l12Net.includes("l12State.spectating && message.message === '观战者不能执行对局操作'")
    && l12Net.includes('if (l12State.spectating || l12State.pendingAction) return'), '好友邀请必须是右下角无背板可最小化通知，发起方按服务端返回的精确邀请编号撤回，接收方只按匹配邀请撤销；观战端不得发送对局命令或重复显示权限提示'],
  [battleLog.includes("import { projectLog } from './logViewModel'") && battleLog.includes('computed(() => projectLog(props.events, props.you, props.names, props.neutralView ?? false, props.firstPlayer, props.pendingCombatId))')
    && (boardComponent.match(/<BattleEventLog :first-player="logFirstPlayer" :pending-combat-id="pendingCombatId"/g) ?? []).length === 2
    && replayPage.includes(':replay-first-player="recordedFirstPlayer"')
    && replayPage.includes('raw?.FirstPlayer ?? raw?.firstPlayer')
    && boardComponent.includes('props.replayPlaybackSpeed == null ? props.game.firstPlayer : props.replayFirstPlayer')
    && battleLog.includes('class="combat-summary"') && battleLog.includes('class="combat-toggle"')
    && battleLog.includes('event-badge') && battleLog.includes('data-event-sequence')
    && battleLog.includes('readingPosition') && battleLog.includes('效果原文')
    && boardComponent.includes('mobileLog.value?.readingPosition()') && boardComponent.includes('watch(logPerspective')
    && !battleLog.includes('class="event-effect">{{ row.effectText }}')
    && battleLogViewModel.includes('PLAYER_LOG_VISIBLE_TYPES') && battleLogViewModel.includes('PLAYER_LOG_HIDDEN_TYPES')
    && battleLogViewModel.includes('PLAYER_LOG_REDLINE_TERMS') && battleLogViewModel.includes('playerLogContainsForbiddenTerms')
    && battleLogViewModel.includes("case 'reveal':") && battleLogViewModel.includes("'hand-add'")
    && battleLogViewModel.includes("case 'trial':") && battleLogViewModel.includes("case 'cost':")
    && battleLogViewModel.includes("case 'attach':") && battleLogViewModel.includes("case 'disaster-value':")
    && battleLogViewModel.includes('effectOutcomeBadges') && battleLogViewModel.includes('costMergesIntoFollowingResult')
    && battleLogViewModel.includes('event.playerCombat?.combatId')
    && combatProjection.includes('combat.outcomeCode') && combatProjection.includes('combat.eventKind')
    && combatProjection.includes('combat.publicReasonCode') && combatProjection.includes('combatReasonLabels')
    && battleLogViewModel.includes('战斗结果未记录') && battleLogViewModel.includes('战斗进行中')
    && boardComponent.includes('props.game.pendingDefense?.combatId')
    && battleLog.includes('v-if="row.attackTroops != null"')
    && battleLog.includes('v-if="row.defendTroops != null"')
    && !battleLogViewModel.includes('isInvalidDefenseEvent')
    && !battleLogViewModel.includes('isSuccessfulDefenseEvent')
    && !combatProjection.includes('.text') && !combatProjection.includes('index + 1')
    && battleLogViewModel.includes('isPrivateHandAddEvent') && battleLogViewModel.includes('precedingPublicAdd')
    && !battleLog.includes('event.text') && !battleLog.includes('omitted = new Set'), '玩家战报必须由白名单纯投影层生成，失败与内部流程默认隐藏；费用并入效果、进攻收拢为可展开小结，但符文、士气、试炼、公开区域与效果目标的实际变化不得被压缩丢失；玩家昵称、隐藏卡名和引擎原文不得直出'],
  [battleLogViewModel.includes('function projectBattlefieldMovement(')
    && battleLogViewModel.includes('event.playerBattlefieldMovement?.facts')
    && battleLogViewModel.includes('battlefieldSlotLabel(')
    && battleLogViewModel.includes("candidate.instanceId === fact.instanceId")
    && boardComponent.includes('const neutralLogView = computed(')
    && boardComponent.includes('(!props.readOnly && l12State.gmEnabled)')
    && (boardComponent.match(/:neutral-view="neutralLogView"/g) ?? []).length === 2
    && battleLog.includes('neutralView?: boolean')
    && battleLog.includes('`${detail.sequence}:${detailIndex}`'),
    '公开位移日志必须使用权威起止格位和事件内公开实例；玩家与中立观战方位由视角显式传入，两处日志入口一致且互换明细不复用相同 DOM key'],
  [zoneMovementLayer.includes("event.type === 'reveal' && /加入手牌/.test(event.text)")
    && zoneMovementLayer.includes("to = 'hand'; label = '加入手牌'")
    && zoneMovementLayer.includes('publicHandAddCaption') && zoneMovementLayer.includes('movement-caption')
    && !zoneMovementLayer.includes("event.type === 'search'"), '公开展示并加入手牌必须进入统一区域移动队列并显示来源横幅，隐私入手不播放，历史 search 死分支不得恢复'],
  [platform.includes('views: number; likes: number; copies: number') && platform.includes('recordView: (id: string)')
    && platform.includes("sort?: 'copies' | 'likes' | 'views' | 'latest'")
    && wsServer.includes('/api/public-decks/{id}/view')
    && publicDeckCounterBindingsContract({ detail: publicDeckDetail, library: deckLibrary, helper: read('../src/l12/site/publicDeckEntry.ts') })
    && publicDeckServerSummarySortContract(deckLibrary)
    && deckLibrary.includes('<option value="copies">最多复制</option>')
    && deckLibrary.includes('<option value="likes">最多点赞</option>')
    && deckLibrary.includes('<option value="views">最多浏览</option>')
    && deckLibrary.includes('<option value="latest">最新发布</option>')
    && deckLibrary.includes('v-model="legalFilter"') && deckLibrary.includes('seasonRequirement(entry).compliant')
    && deckLibrary.includes('浏览量 {{ entry.views ?? 0 }}') && deckLibrary.includes('符合本赛季')
    && deckLibrary.includes('不符合本赛季') && deckLibrary.includes('查看构筑')
    && deckLibrary.includes('--deck-faction:') && deckLibrary.includes('rgba(var(--deck-faction),.2)')
    && deckLibrary.includes('color:#c7cecd;font-size:14px'), '公开牌库必须保留复制、点赞、浏览、最新发布排序并支持组合筛选，保留浏览量/点赞/复制/赛季要求信息条与可读阵营底色'],
  [deckEditor.includes('<DeckCover variant="compact" :master-id="selectedMaster?.id"') && deckEditor.includes(':source-card-ids="mainCardIds"') && deckProfile.includes('masterProfileUrl(masterId, fallbackUrl)') && deckProfile.includes('aspect-ratio:1') && lobby.includes('border-radius:2px'), '牌表使用统一紧凑封面，独立主宰头像仍通过共享 Profile 使用官方正方形资源'],
  [cardDetailContent.includes('trialValue') && cardDetailContent.includes('<dt>试炼值</dt>'), '卡牌档案必须展示试炼值'],
  [playerMat.includes('aria-disabled') && playerMat.includes('.morale-orb.active-morale[aria-disabled="true"]') && playerMat.includes('.morale-orb.active-god-power[aria-disabled="true"]'), '可用的活跃士气与神力必须始终高亮'],
  [playerMat.includes('class="morale-count resource-morale-count"') && playerMat.match(/resource-morale-count/g)?.length >= 2, '双方士气数量必须共用不溢出的独立计数器单元'],
  [board.includes('promotionFoundationTargetIds') && board.includes('promotionOptions')
    && l12ServerSources.includes('NextS2PromotionGodPowerDiscount'), '晋升登场必须高亮服务端权威合法基底并纳入锻造炉减免'],
  [deckEditor.includes('>主宰</button>') && deckEditor.includes('主牌库') && deckEditor.includes('额外卡牌') && !deckEditor.includes('可用卡牌'), '牌库编辑器中区必须保持主宰/主牌库/额外卡牌三标签'],
  [deckEditor.includes('class="catalog-filter-bar"') && deckEditor.includes('aria-label="主牌库筛选"') && !deckEditor.includes('<h2>构筑设定</h2>')
    && ['factionFilter', 'costFilter', 'troopsFilter', 'disasterFilter', 'legalityFilter', 'sortMode'].every(value => deckEditor.includes(value)), '牌库编辑器必须把完整卡池筛选放在主牌库卡池上方，并保留阵营、类型、卡池、费用、兵力、天灾、禁限与排序'],
  [deckEditor.includes('class="deck-detail-panel grand-panel"') && deckEditor.includes('detailCollapsed')
    && deckEditor.includes('class="saved-deck-entry grand-panel"')
    && deckEditor.includes('aria-controls="mobile-saved-decks-dialog"')
    && deckEditor.includes('@click="mobileSavedDecksOpen = true"')
    && deckEditor.includes('class="mobile-saved-decks-dialog"')
    && deckEditor.includes('class="mobile-saved-decks-list"')
    && deckEditor.includes('chooseMobileSavedDeck')
    && !deckEditor.includes('class="saved-decks-panel grand-panel"')
    && !deckEditor.includes('<label>已保存牌库<select'), '牌库编辑器以紧凑入口统一打开牌库选择弹框，不再常驻桌面列表或顶部下拉菜单'],
  [deckEditor.includes('class="deck-list-header"') && deckEditor.includes('<DeckCover variant="compact" :master-id="selectedMaster?.id"')
    && deckEditor.includes('context="当前牌表"') && deckEditor.includes('士气 ${moraleIds.length} 张')
    && deckEditor.includes('<b>{{ countSummary.label }}</b>') && !deckEditor.includes('class="current-deck-summary"')
    && !deckEditor.includes('class="master-preview"'), '当前牌组封面、主宰名称、阵营和士气数必须与牌表数量合并置于右侧牌表头部，中间卡池不得再重复展示'],
  [deckEditor.includes("import DeckCostCurve from './DeckCostCurve.vue'") && deckEditor.includes('<DeckCostCurve :values="curve" expanded :active="costFilter" @filter="filterPool(\'cost\',$event)"/>')
    && !deckEditor.includes('class="cost-curve"'), '费用曲线必须复用共享组件，保持等列、上对齐且不得超出统计容器'],
  [(() => {
    const shortLandscape = deckEditor.match(/@media\(max-width:1180px\),\(max-height:640px\)\{([\s\S]*?)\n\}/)?.[1] ?? ''
    return shortLandscape.includes('.deck-builder-shell:not(.portrait-editor) .deck-center-column>.deck-insight-panel.grand-panel{overflow-y:auto}')
      && shortLandscape.includes('.deck-builder-shell:not(.portrait-editor) .deck-center-column>.deck-catalog.grand-panel{min-height:0;overflow-x:hidden;overflow-y:auto;overscroll-behavior:contain}')
  })(), '非竖屏短/窄编辑器统计与起手必须恢复自己的纵滚出口，保留原卡池与自然竖屏滚动归属'],
  [deckEditor.includes('alternate-art-banner') && !deckEditor.includes('class="deck-copy-labels"')
    && !deckEditor.includes('aria-label="移入备选区"') && !deckEditor.includes('aria-label="移至备选区"'), '右侧牌表必须按基础卡与异画独立 banner 展示，不得显示原画/异画复制标签或备卡按钮'],
  [(deckEditor.match(/class="deck-entry-row"/g)?.length ?? 0) >= 3
    && deckEditor.includes('data-deck-section="extra"') && deckEditor.includes('v-for="trial in selectedTrials"')
    && deckEditor.includes('v-for="card in automaticExtraCards"'), '右下显式试炼与主宰自动额外卡必须复用主牌库横向条目视觉'],
  [decks.includes("'S01-02M1': ['S01-02M2']") && decks.includes('export function automaticExtraCardIdsForMaster')
    && deckEditor.includes('automaticExtraCardIdsForMaster(selectedMaster.value?.id)')
    && deckShare.includes('automaticExtraCardIdsForMaster(deck.masterId)'), '主宰自动额外卡映射必须由 decks.ts 公共函数统一提供给编辑器与牌库图导出'],
  [openingHandEligibility.includes("card?.id === 'S02-01S1'") && openingHandEligibility.includes("card?.id === 'S02-06S2'")
    && decks.includes('isDerivedDeckSpecialCard(card)') && decks.includes("isDerivedDeckSpecialCard({ id: card.cardNo")
    && deckEditor.includes('!isDerivedSpecialCard(card)'),
  '哮天犬与王者之剑必须共用衍生卡身份，不进入主牌库候选或保存校验'],
  [deckShare.includes('...(deck.specialIds ?? [])') && deckShare.includes('const extraIds = [...new Set([')
    && deckShare.includes("isHorizontalCardType(card?.cardType) ? 1752 / 1255 : 5 / 7")
    && deckShare.includes('extraBitmaps.forEach(bitmap => bitmap?.close())'), '牌库图必须包含显式试炼和主宰自动额外卡，且横版额外卡按正式横版比例绘制并释放位图'],
  [deckEditor.includes('const productOptions = computed(')
    && deckEditor.includes('const productFilters = ref<string[]>([])')
    && deckEditor.includes('v-for="value in productOptions"')
    && deckEditor.includes('productFilters.includes(value)')
    && deckEditor.includes('class="pool-selector-trigger"') && deckEditor.includes('v-if="poolSelectorOpen" class="product-filter"')
    && deckEditor.includes('class="catalog-filter-bar"') && !deckEditor.includes('卡池（可多选）'), '牌库编辑器必须仅将产品卡池收进按钮弹层，并让其他筛选常驻；产品仍须从完整目录动态列出并支持组合选择'],
  [deckEditor.includes('effectiveDeckLimit(card, masterId.value)')
    && deckEditor.includes('effectiveDeckLimit(entry.card, masterId)')
    && !deckEditor.includes('activeRestrictions') && !deckLibrary.includes('activeRestrictions')
    && decks.includes('rule.masterId === masterId') && decks.includes('resolveDeckRestriction(cardId, deck.masterId, restrictions)') && decks.includes('!rule.excludedMasterIds?.includes(masterId)'),
  '通用牌库编辑、保存、导入与公开不得全局应用运营禁限卡；显式规则作用域仍保留主宰专属解析能力'],
  [cardArchive.includes('const productOptions = computed(') && cardArchive.includes('<option value="all">全部产品</option><option v-for="value in productOptions"') && sandboxPicker.includes('<option value="all">全部产品</option><option v-for="value in products"'), '卡牌图鉴与共享单卡选择器必须从权威完整目录动态列出产品，不得回退为旧双卡池硬编码'],
  [deckEditor.indexOf('生成牌库图') > deckEditor.indexOf('另存为牌库') && deckEditor.indexOf('生成牌库图') < deckEditor.indexOf('删除牌库'), '生成牌库图必须位于另存为牌库与删除牌库之间'],
  [deckEditor.includes('createDeckImageBlob') && deckEditor.includes('deck-image-dialog') && deckEditor.includes('下载牌库图'), '牌库编辑器必须提供可预览、下载的真实牌库图生成流程'],
  [deckOrdering.includes('TYPE_PRIORITY') && deckOrdering.includes('Number.NEGATIVE_INFINITY') && deckEditor.includes('compareDeckCards') && deckShare.includes('compareDeckCardIds') && deckConstructionBrowser.includes('compareDeckCardIds'), '牌库默认顺序必须统一为类型、本阵营/通用、费用高至低和编号前至后，并由编辑器、详情与牌库图复用'],
  [deckEditor.includes('牌库删除后不可找回') && deckEditor.includes('继续删除') && deckEditor.includes('pendingDeleteName') && !deckEditor.includes('@click="onDelete'), '全部牌库删除入口必须先经过统一确认弹框'],
  [gamePage.includes("import { gameAction, l12State, leaveRoom, visitBattleLobby } from './net'")
    && /if \(game\.value\?\.phase === 'GameOver'\) \{\s*leaveRoom\(\)\s*router\.push\(destination\)\s*return\s*\}/.test(gamePage)
    && gamePage.includes('else if (game.value?.matchId) visitBattleLobby(game.value.matchId)')
    && gamePage.includes("const destination = tutorialRoom ? '/battle/tutorial'") && gamePage.includes(": sandboxRoom ? '/sandbox'")
    && gamePage.includes("tournamentCode ? `/battle/tournaments/${encodeURIComponent(tournamentCode)}` : '/lobby'")
    && gamePage.includes('leaveRoom()') && gamePage.includes('router.push(destination)') && !gamePage.includes('returnToRoom'), '所有对局结算必须停留到玩家主动返回；返回后退出权威房间并回到对应的教学、测试沙盒、赛事或普通大厅入口'],
  [l12Net.includes('leavingRoom: false') && l12Net.includes("if (l12State.leavingRoom) return") && l12Net.includes("socket.send(JSON.stringify({ type: 'leaveRoom' }))")
    && gameReentry.includes('!snapshot.leavingRoom') && l12Net.includes('gameReentry.requestExit(l12State.game?.matchId)'), '退出观战必须屏蔽迟到快照与自动路由，并在断线重连后优先重发退出请求'],
  [sandbox.includes('createSandbox') && sandbox.includes('沙盒不会进入个人对局记录或排位统计') && sandbox.includes('router-link v-if="!platformState.account" to="/me"') && !sandbox.includes('to="/profile"') && !sandbox.includes('沙盒服务器适配器尚未接入'), '单人测试沙盒必须连接正式规则内核且明确隔离正式记录；未登录入口必须直达实际账号页，不得回退为占位页或失效路由'],
  [lobby.includes('teamDeckConflict.value || l12State.room?.started')
    && lobby.includes('id="team-deck-conflict"') && lobby.includes(':disabled="!me?.ready && (modeActionPending')
    && lobby.includes('await syncCurrentRoomDeck() && !variantReadyBlocked.value'), '同队冲突须在准备处可读，禁新准备，保留取消准备，异步验牌后复核'],
  [read('../src/l12/VariantModePicker.vue').includes('.mode:hover:not(:disabled):not(.selected)'),
    '好友房和沙盒的已选模式不能套用未选中按钮的深色悬浮底'],
  [gamePage.includes('<GmPanel v-if="l12State.gmEnabled || l12State.room?.sandbox === true"')
    && gamePage.includes(':sandbox-mode="l12State.room?.sandbox === true"')
    && l12Net.includes('gmEnabled: false'), 'GM 面板必须只在服务端授权的沙盒快照中显示'],
  [gamePage.includes(':gm-panel-open="gmPanelOpen"') && gamePage.includes('@open-change="gmPanelOpen = $event"')
    && gmPanel.includes("openChange: [open: boolean]") && board.includes("'gm-panel-docked': gmPanelOpen && !compactViewport")
    && board.includes('.variant-stage-bar.with-gm-panel{--variant-gm-inset:344px}')
    && read('../src/l12/game/VariantBoardBar.vue').includes('right:var(--variant-gm-inset, 0px)')
    && board.includes('.variant-stage-bar.with-gm-toggle{right:68px}') && gmPanel.includes('.gm-panel.variant-gm{top:120px}')
    && board.includes('.board-viewport.gm-panel-docked{right:344px}'), '展开 GM 调试面板时必须为其保留独立停靠区并重算棋盘缩放，禁止覆盖计时、玩家信息或结束回合操作'],
  [gmPanel.includes("send({ type: 'gmAction'") || (gmPanel.includes('gmAction(') && l12Net.includes("pendingActionEnvelope = { type: 'gmAction', requestId: createActionRequestId(), command }")), 'GM 操作必须走独立 gmAction 消息，不得伪装成普通 gameAction'],
  [gmPanel.includes('导出可复现 JSON') && gmPanel.includes('/api/matches/'), 'GM 面板必须保留可复现记录导出入口'],
  [gmPanel.includes("run('setTroops'") && gmPanel.includes("run('startAttack'") && gmPanel.includes('发起规则内测试进攻'), 'GM 面板必须保留兵力设置与规则内测试进攻闭环'],
  [gmPanel.includes("run('addCard'") && gmPanel.includes('value: count.value') && gmPanel.includes('连续放置'), 'GM 卡牌区域操作必须支持连续构造同卡场景'],
  [gmPanel.includes('SingleCardPicker') && gmPanel.includes('选择卡片') && !gmPanel.includes('卡号，例如'), 'GM 卡牌与区域必须复用共享单卡选择器，不得恢复卡号输入框'],
  [gmPanel.includes('targetHand') && gmPanel.includes("run('moveHandCard'") && gmPanel.includes("run('playHandCard'"), 'GM 必须能查看并操作双方真实手牌实例'],
  [gmPanel.indexOf('主宰、天灾与阶段') < gmPanel.indexOf('卡牌与区域') && gmPanel.includes("run('nextPhase')"), 'GM 主宰、天灾与阶段必须位于卡牌与区域上方并可进入下一阶段'],
  [gmPanel.includes("run('returnCardToHand'") && gmPanel.includes('返回手牌'), 'GM 场上卡牌必须提供返回所有者手牌的操作'],
  [gmPanel.includes("run('resetCardEffects'") && gmPanel.includes('重置效果'), 'GM 场上卡牌必须提供重置所选卡牌回合1次效果限制的操作'],
  [!gmPanel.includes('手牌（GM 可操作）') && !gmPanel.includes('自动切换该方为回合玩家') && !gmPanel.includes('军团会返回棋盘'), 'GM 面板不得保留重复权限文字及已要求删除的说明'],
  [gameActions.includes("sideOf(game, me.playerIndex) !== sideOf(game, game.pendingDefense.attackerPlayer)") && !gameActions.includes("game.activePlayer !== me.playerIndex") && gameActions.includes("sideOf(game, game.activePlayer) === sideOf(game, me.playerIndex)") && !gameActions.includes('game.activePlayer !== game.you'), '抵挡与支援必须依据本次战斗的防御方（含回合外反击）；阶段操作仍依据回合玩家，沙盒使用当前代操作席位'],
  [!board.includes('当前子阶段：') && !board.includes('data-ui-contract="combat-substage"') && board.includes('pending.attackValue > 0') && board.includes("pendingDefense?.stage === 'DefenseChoice'") && gameActions.includes("pendingDefense?.stage === 'DefenseChoice'"), '进攻界面必须消费服务端子阶段与冻结进攻值，只在 DefenseChoice 开放抵挡/支援，并禁止显示内部子阶段调试文字'],
  [prompt.includes("prompt.value?.data?.uiPattern === 'effect-decision'") && prompt.includes('isPureEffectDecision')
    && prompt.includes('isDirectActivationChoice')
    && prompt.includes('promptConsequenceCopy(prompt.value') && promptPlayerCopy.includes('prompt.presentation?.choiceConsequences')
    && !prompt.includes("return isDeclineChoice(id) ? '不发动' : '发动'") && prompt.includes('decisionEffectText')
    && prompt.includes("if (p.data?.choiceMode === 'instant' || isPureEffectDecision.value) { resolveChoice(id); return }")
    && prompt.includes('<footer v-if="!isPureEffectDecision"') && prompt.includes('<h2 class="visually-hidden">{{ promptTitle }}</h2>')
    && prompt.includes('(hasCardChoices.value || (prompt.value && responsePassOnly(prompt.value))')
    && prompt.includes('|| (isEffectDecision.value && !isPureEffectDecision.value))')
    && prompt.includes('displayedChoices.value.filter(id => !isDeclineChoice(id))'), '纯二选一卡效发动框必须仅显示来源、当前效果文本和等大的发动/不发动按钮，点击立即提交；费用选择不得误判为纯发动，拒绝动作须与确认选择保留在底部'],
  [l12TrialAdvancePlans.includes('["mode:none", "mode:trial", "mode:rune"]')
    && l12PromptSetup.includes('var isMultiModeDecision = kind == "option"')
    && l12PromptSetup.includes('validChoices.Any(choice => choice.Equals("mode:none"')
    && l12PromptSetup.includes('data["uiPattern"] = "effect-decision"')
    && centralModeChoiceLabels.get('mode:trial') === '试炼进度+1'
    && centralModeChoiceLabels.get('mode:rune') === '获得1枚符文'
    && centralModeChoiceLabels.get('mode:none') === '不发动'
    && prompt.includes('effect-option-list'), '兰斯洛特等多项选发效果必须在同一发动弹框展示每个实际效果选项及不发动，不能退化成无内容的确认框'],
  [cardPresentation.includes("tactic: '主动战术'")
    && !cardPresentation.includes("'counter-tactic': '反击战术'")
    && cardPresentation.includes('isCounterTacticCard')
    && cardPresentation.includes("cardType === 'tactic' && isCounterTactic")
    && decks.includes('isCounterTactic: authoritative?.isCounterTactic === true')
    && !decks.includes('S1_COUNTER_TACTICS')
    && board.includes('isCounterTacticCard(card)') && !board.includes('counterIds = new Set')
    && playerMat.includes('isCounterTacticCard(card)') && !playerMat.includes("['S01-0016'")
    && l12PromptSetup.includes('isCounterTactic')
    && deckConstructionBrowser.includes('CatalogCardDetails') && catalogCardDetails.includes('CardDetailContent')
    && (cardDetailContent.includes('cardTypeLabel(card.cardType, card.isCounterTactic)') || cardDetailContent.includes('cardTypeLabel(props.card.cardType, props.card.isCounterTactic)'))
    && adminPage.includes('cardTypeLabel(card.cardType, card.isCounterTactic)')
    && adminPage.includes('cardTypeLabel(selected.cardType, selected.isCounterTactic)'), '主动/反击战术必须共用tactic类型并由独立属性贯穿目录、对战、弹框与后台；不得保留卡号清单或显示内部英文类型'],
  [l12PromptSetup.includes('"discard-or-decline", "optional-card", "search"') && l12PromptSetup.includes('data.TryAdd("layout", "single-row")') && l12PromptSetup.includes('data["displayCardIds"]') && prompt.includes("prompt.value?.data?.layout === 'single-row'") && prompt.includes('displayCardIds') && prompt.includes('unavailable'), '弃牌及查看多张选择部分必须使用横向全卡图列表，并将不合法卡灰置不可选'],
  [l12PromptSetup.includes('ExpandGraveyardSelectionDisplay(playerIndex, kind, validChoices, data)')
    && l12PromptSetup.includes('kind.Equals("grave-card"') && l12PromptSetup.includes('SelectMany(player => player.Graveyard)')
    && prompt.includes('displayCardIds') && prompt.includes(':unavailable="(isCardSelectionPrompt && !prompt.validChoices.includes(choice)) || conflictsWithSelectedName(prompt, activeSelected, choice) || sashQuotaFull(prompt, activeSelected, choice)"'), '墓地选择必须统一展示对应墓地全部卡牌，并仅允许服务端合法候选被点击'],
  [prompt.includes('displayChoiceIds') && prompt.includes('disabledChoiceReason')
    && prompt.includes("'unavailable-choice': Boolean(disabledChoiceReason(choice))")
    && prompt.includes('<small v-if="disabledChoiceReason(choice)">{{ disabledChoiceReason(choice) }}</small>'), '多分支效果必须能同时展示可用与灰置选项，并显示服务端给出的不可用原因'],
  [prompt.includes("import PromptCardCandidate from './PromptCardCandidate.vue'") && (prompt.match(/<PromptCardCandidate/g)?.length ?? 0) >= 6
    && promptCardCandidate.indexOf('<CardImage') < promptCardCandidate.indexOf('prompt-card-candidate__name')
    && promptCardCandidate.indexOf('prompt-card-candidate__name') < promptCardCandidate.indexOf('prompt-card-candidate__meta')
    && promptCardCandidate.includes('v-if="cardId || legacyUrl"') && promptCardCandidate.includes('props.unavailable')
    && prompt.includes('function cardName(id: string)') && prompt.includes('function cardMeta(id: string)')
    && prompt.includes("? '匿名手牌' : ''") && prompt.includes(':name="cardName(choice)" :meta="cardMeta(choice)"')
    && promptCardCandidate.includes('<div') && promptCardCandidate.includes('<button v-if="removable"') && !promptCardCandidate.includes('<i v-if="removable"')
    && prompt.includes(':badge="selectionHint(choice)"') && promptCardCandidate.includes('prompt-card-candidate__badge')
    && prompt.includes("prompt.value?.data?.cardSelection === 'true'") && prompt.includes(':unavailable="(isCardSelectionPrompt && !prompt.validChoices.includes(choice)) || conflictsWithSelectedName(prompt, activeSelected, choice) || sashQuotaFull(prompt, activeSelected, choice)"')
    && prompt.includes("'prompt-card-strip': hasCardChoices") && prompt.includes('overflow-x:auto;overflow-y:hidden')
    && !prompt.includes('card-grid') && !prompt.includes('placement-mini-card') && !prompt.includes('prompt-featured-card'), '普通选卡、非法灰置、回顶回底排序与调度必须复用同一卡牌候选组件，卡图在上卡名在下且超出横向滚动'],
  [prompt.includes('previewPresentation') && prompt.includes('showPreviewCard')
    && prompt.includes("['handled-card', 'information-card'].includes")
    && prompt.includes('v-if="showPreviewCard') && !prompt.includes('v-if="previewCardId && !displayedChoices.includes(previewCardId)"'), '效果决定与场面目标不得因 previewCardId 显示来源卡图；仅处理中卡牌与信息公开确认可显式开启预览'],
  [prompt.includes('const cardId = cardIdFor(id)') && prompt.includes('if (!card && !imageUrl && !cardId) return null')
    && prompt.includes('cardId: detail.cardId') && promptCardCandidate.includes(':card-id="cardId"'), 'Prompt 候选只要具有 cardId 就必须创建详情并渲染 CardImage，不得依赖旧 imageUrl 才显示卡图'],
  [prompt.includes('<template v-for="choice in primaryChoices" :key="choice">')
    && prompt.includes(':card-id="cardIdFor(choice)"')
    && prompt.includes('@focus="focusChoice(choice)" @select="toggle(choice)"')
    && prompt.includes('const currentChoices = computed(() => isMulligan.value ? (me.value.hand ?? []).map(card => card.instanceId) : (prompt.value?.validChoices ?? []))'), '天灾禁用等卡牌Prompt必须以服务端validChoices实例ID贯穿卡图、聚焦与提交，不得用显示顺序、名称或cardId替代实例ID'],
  [l12PromptSetup.includes('"optional-cards", "order", "trial-order"')
    && l12PromptSetup.includes('var isCardChoice = explicitDisplayIds.Length > 0')
    && l12PromptSetup.includes('data.TryAdd($"{id}:name", card.Name)')
    && l12PromptSetup.includes('data.TryAdd($"{id}:zone", zone)')
    && l12PromptSetup.includes('validChoices.Concat(explicitlyDisplayedIds).Concat(previewCardIds)'), 'CreatePrompt 公共层必须按卡实例或元数据识别全部卡牌选择 kind，补齐展示非法项、独立预览与名称、卡号、类型、图片和区域元数据'],
  [l12PromptSetup.includes('CreateAnonymousHandChoicePrompt') && l12PromptSetup.includes('/assets/l12/card-back-official-v3.webp')
    && l12PromptSetup.includes('prompt.HiddenChoiceMap[slots[index]]') && !l12PromptSetup.includes('data[$"{slots[index]}:cardId"]'), '故意隐藏的对方手牌选择必须只投影匿名槽位、卡背和匿名标签，不得泄露真实卡牌身份'],
  [l12Types.includes('choiceLabels: Record<string, string>') && prompt.includes('prompt.value?.choiceLabels?.[id]') && prompt.includes('safeChoiceFallback') && prompt.includes('isInternalChoiceValue') && !prompt.includes("?? id.replace(':', ' 排第 ')") && !prompt.includes('?? choiceLabels[id] ?? cardFor(id)?.name ?? id'), '玩家可见选择必须使用服务端自然语言标签，前端不得把 mode、continuation、action 或其他内部 choice id 直接显示为兜底'],
  [l12Types.includes('promotionOptions?: Record<string, string[]>')
    && board.includes('me.value.promotionOptions?.[card.instanceId] ?? []')
    && board.includes('promotionFoundationIdsFor(selectedHandCard.value).includes(card.instanceId)')
    && !board.includes('const promotionFoundations:')
    && !board.includes('effectText?.match(/消耗并翻转'), '晋升按钮与底座目标必须完全消费服务端按实例下发的合法集合，不得在前端维护卡号表或解析卡面费用'],
  [internalModeChoices.every(choice => centralModeChoiceLabels.has(choice)) && [...centralModeChoiceLabels.values()].every(label => !/(?:mode|continuation|action):/i.test(label)) && l12PromptModel.includes('Dictionary<string, string> ChoiceLabels') && l12PromptSetup.includes('BuildPlayerChoiceLabels') && l12GameEngine.includes('prompt.MinChoose, prompt.MaxChoose, Data = ProjectTargetPromptData(prompt, viewer), prompt.ChoiceLabels'), '服务端所有 mode:* 选项必须在 Prompt 公共入口具有自然语言标签，快照只投影标签而不得把内部值当玩家文案'],
  [playerChoiceLabelLiterals.length > 0 && playerChoiceLabelLiterals.every(label => !inventedChoiceLabel.test(label)), '玩家效果选项必须使用卡面效果原文或准确费用动作，不得显示普通/强模式、追加效果、只结算等程序概括'],
  [windowsVerify.includes('Get-ChildItem -LiteralPath (Join-Path $repoRoot "服务端WebSocket\\TwelveLegions") -File -Filter "*.cs"') && windowsVerify.includes('Copy-Item -Destination $isolatedServerSourceRoot -Force'), '提交级隔离前端构建必须复制全部服务端 Prompt 定义，玩家文案全量扫描不得因缺文件失败或产生局部扫描假阳性'],
  [windowsVerify.includes('TwelveLegions.Platform.Tests\\PublicDeckMatchBindingTests.cs'), '隔离前端发布验证必须携带公开牌库版本对局的后端绑定测试证据，避免只在开发工作树通过'],
  [changeGate.includes('Join-Path $env:L12_WORK_CACHE "temp"') && !changeGate.includes("GetFolderPath('LocalApplicationData')"), '部署故障注入门禁必须复用既定构建缓存，避免回退到受限的系统盘临时目录'],
  [windowsVerify.includes('ops\\performance-budgets.json') && windowsVerify.includes('ops\\performance-exceptions.json')
    && windowsVerify.includes('scripts\\verify-l12-change.ps1') && windowsVerify.includes('.github\\workflows\\verify-release.yml'), '提交级隔离前端构建必须复制性能预算、例外清单与发布接线，性能架构门禁不得依赖开发工作树中的根级配置'],
  [board.includes('const modalPresentationPaused = computed') && board.includes('visiblePromptModal.value') && board.includes('promptOverlayMounted.value') && board.includes(':suppressed-prompt-ids="activeBoardPromptIds"') && board.includes(':paused="passivePresentationPaused"') && board.includes('v-if="publicReveal && !visibleBoardPromptId"') && board.includes('v-if="diceReveal && !visibleBoardPromptId"') && board.includes('v-if="combat && !activeBoardPromptId && !game.prompts?.length"') && board.split(':interaction-prompt-active="Boolean(hasBlockingPrompt)"').length === 3 && playerMat.includes('watch(() => props.interactionPromptActive') && prompt.includes('.l12-prompt-overlay,.l12-prompt-overlay.minimized{z-index:3000!important}') && board.includes('.board-target-controls{z-index:3000}') && board.includes('.card-inspector-floating{z-index:3100!important}') && actionLayer.includes('.l12-action-presentation{z-index:900}') && zoneMovementLayer.includes('.zone-card-movement{z-index:902}') && board.includes('watch(activeBoardPromptId, promptId => {') && zoneMovementLayer.includes('if (paused && active.value) cancelActiveMovement()') && !zoneMovementLayer.includes('queue.unshift(interrupted)'), '展开的 Prompt、墓地、主宰及移动端弹框必须暂停尚未开始的卡面动画；已开始的动画应立即结束且不重播，交互层仍保持最高层级'],
  [zoneMovementLayer.includes("event.type === 'disaster-reveal'") && zoneMovementLayer.includes("from = 'disaster'; to = 'disaster'; label = '天灾翻开'") && board.includes('data-l12-zone="disaster"') && zoneMovementLayer.includes('disaster-reveal-card') && zoneMovementLayer.includes('/assets/l12/card-back-disaster-v3.webp'), '没有触发效果的天灾公开也必须从天灾牌背翻出卡面，并进入统一的可暂停动画队列'],
  [globalStyle.includes('.l12-effect-body{font-size:calc(var(--l12-effect-copy,clamp(') && globalStyle.includes('overflow-wrap:anywhere;white-space:pre-wrap') && globalStyle.includes('.l12-effect-body--compact{font-size:calc(var(--l12-effect-copy,clamp(')
    && ['.l12-effect-body', '.l12-effect-body--compact'].every(selector => { const declaration=globalStyle.slice(globalStyle.indexOf(`${selector}{`)).split('}')[0]; return declaration.includes(' * var(--l12-font-scale,1))!important') && (declaration.match(/--l12-font-scale/g) || []).length === 1 })
    && cardDetailContent.includes('<p class="l12-effect-body">{{ card.effect')
    && cardDetailContent.includes('copy, label } = useCardText(() => props.card)')
    && read('../src/l12/i18n/useCardText.ts').includes('row.zh[1] !== c.effect?.replace')
    && cardArchive.includes("import CardDetailContent from './CardDetailContent.vue'")
    && deckEditor.includes("import CardDetailContent from './CardDetailContent.vue'")
    && deckEditor.includes(':show-catalog-only="false"')
    && board.includes('<CardDetailContent :card="focusDetailCard" :show-catalog-only="false" />') && prompt.includes("'l12-effect-body': isEffectOptionList") && masterOverlay.includes('player.master.effectText') && masterOverlay.includes('<ActiveAbilityPanel') && playerMat.includes('<ActiveAbilityPanel') && activePanel.includes('class="l12-effect-body l12-effect-body--compact"') && playerMat.includes('player.factionEffect?.effectText') && playerMat.includes('class="l12-effect-body l12-effect-body--compact"') && adminPage.includes('<p class="l12-effect-body">{{ selected.effectText') && adminPage.includes('<span v-if="ability.costText" class="l12-effect-body">{{ ability.costText }}</span>') && adminPage.includes('<span class="l12-effect-body">{{ ability.resolutionText }}</span>') && adminPage.includes('@media(max-width:650px)') && !cardDetailContent.includes('archive-number l12-effect-body') && !deckEditor.includes('<small class="l12-effect-body">{{ selected.number') && !globalStyle.includes('--l12-board-readable'), '全站卡效正文必须共用自适应语义字号并保留权威换行，覆盖卡牌详情、牌库编辑、对战、Prompt、主宰/阵营与管理后台；辅助信息按组件空间使用metadata/micro层级，不得恢复全项目14px硬阈值'],
  [gmPanel.includes("emit('armPlacement'") && gamePage.includes(':gm-placement="gmPlacement"') && board.includes("emit('gmPlacementResolved')") && board.includes('GM：请选择'), 'GM 打出军团必须回到棋盘并点击目标玩家的绿色空位'],
  [playerMat.includes('selectRunePayment') && playerMat.includes('`rune:${index}`') && playerMat.includes('payable: paymentChoiceIds'), '符文支付必须直接点击场上的可用符文，不得恢复编号弹框'],
  [playerMat.includes('data-ui-contract="independent-trial-action"') && playerMat.includes("emit('ability', fieldMenu.card, 'trialAdvance')")
    && playerMat.includes("trial: canTrial(card)") && playerMat.includes('!props.actionsEnabled || props.attackMode')
    && playerMat.includes('<button v-if="fieldMenu.trial" type="button"')
    && !playerMat.includes('class="trial-direct-action"'), '全部试炼军团的试炼按钮必须与进攻/移动共用军团行动菜单，但仍独立直达试炼且遵守资格与忙态'],
  [board.includes('data-ui-contract="cancel-local-attack-selection"') && board.includes('@click="cancelLocalAttackSelection"')
    && board.includes("if (mode.value !== 'attack' || combat.value || hasBlockingPrompt.value) return")
    && board.includes("mode.value = 'play'") && board.includes('.board-mode-hint button{min-width:58px;min-height:44px')
    && !board.includes("cancelLocalAttackSelection() {\n  command('attack'"), '选择进攻对象提示必须提供最小44px取消按钮，只清理未提交的本地进攻选择，不能发送撤销权威进攻的命令'],
  [board.includes('boardSlotTargetPlayerIndex') && board.includes('targetPlayerIndex') && playerMat.includes("promptSlotIds?.includes(`${row}:${slot}`)"), '跨阵营位移的目标阵地必须高亮实际被移动军团所在战场，不得回退为操作者自己的同坐标格'],
  [l12Net.includes("type: 'sandboxAction', requestId: createActionRequestId(), actingPlayerIndex, command") && board.includes('controlledPlayerIndex') && board.includes('const viewMe = computed(() => props.game.players[variantSandbox.value ? sandboxSeat.value : props.game.you])') && board.includes('const viewEnemy = computed(() => props.game.players[otherSide(viewMe.value.playerIndex)])') && board.includes('!props.readOnly && props.game.variant && l12State.room?.sandbox') && board.includes('sides ? sides.findIndex(s => s !== sides[player]) : 1 - player') && board.includes('v-if="l12State.gmEnabled || showBothHands" class="opponent-hand" :class="{ \'mobile-primary-hand\': mobilePrimaryHandPlayerIndex === viewEnemy.playerIndex }" :cards="viewEnemy.hand"') && board.includes(':cards="viewMe.hand"') && board.includes(':controllable="isControlledPlayer(viewEnemy.playerIndex)"') && prompt.includes('sandboxAction(actingPlayerIndex, command)') && globalStyle.includes('.opponent-hand .hand-actions{top:calc(100% + 4px);bottom:auto}'), '标准沙盒固定我方在下、对方在上，变体沙盒按操控席显示敌我战场，同时可查看双方手牌并代行双方规则内选择；上方手牌操作按钮必须朝棋盘中心展开而不被裁切'],
  [board.includes(':mine="masterPlayerIndex === controlledPlayerIndex"') && board.includes("sandboxAction(controlledPlayerIndex.value, { type, ...extra })") && prompt.includes('sandboxAction(actingPlayerIndex, command)'), '沙盒代操作对方时必须按受控方索引开放主宰效果并完成后续提示，正式房仍只允许登录座位'],
  [board.includes('watch(activeBoardPromptId, promptId => {') && board.includes('graveyardPlayer.value = null') && board.includes('masterPlayerIndex.value = null') && board.includes('focusCard.value = null'), '任何场面直选 Prompt 开始时必须关闭墓地、效果弹框与浮动卡牌详情'],
  [board.includes('const hasBlockingPrompt = computed') && board.includes('function clearOrdinaryInteractionState()')
    && board.includes('watch(blockingPromptIdentity')
    && ['hasBlockingPrompt.value', 'props.game.prompts', 'prompt.promptId', 'prompt.activationId', 'prompt.step', 'prompt.createdRevision']
      .every(field => blockingPromptTransactionSource.includes(field))
    && !blockingPromptTransactionSource.includes('props.game.revision')
    && board.includes('if (hasBlockingPrompt.value) clearOrdinaryInteractionState()')
    && board.includes('function freeCommand(') && board.includes('if (hasBlockingPrompt.value || freeActionBusy.value) return')
    // Missing, replaced and stale live prompts are exercised by test-prompt-command-behavior.
    && board.includes("if (defenseDecisionContinuation.value) {\n    if (hasBlockingPrompt.value) return")
    // Both command paths and every binding field are exercised in test-prompt-command-behavior.
    && board.includes('blocked: hasBlockingPrompt.value')
    && board.includes(':placement-mode="upperInteraction.placementMode"') && board.includes(':placement-mode="lowerInteraction.placementMode"')
    && board.includes('seatInteraction(viewEnemy.value.playerIndex, true)')
    && board.includes('seatInteraction(viewMe.value.playerIndex, false)'),
  '任意 Prompt（包括最小化状态）出现时必须清空并封锁普通手牌/战场操作；resolvePrompt 必须回传服务端下发的不可变事务绑定'],
  [graveyardOverlay.includes('function selectCard(card: Card)') && graveyardOverlay.includes("enabledAbilities.length === 1") && !graveyardOverlay.includes('graveyard-abilities'), '墓地主动效果必须点击卡牌本身进入是否发动流程，卡面不得重新覆盖效果文字按钮'],
  [sandboxPicker.includes('loadDeckCatalog') && !sandboxPicker.includes("fetch('/data/l12/cards.s1.json')") && sandboxPicker.includes('搜索卡名、编号或效果文字') && sandboxPicker.includes('全部阵营'), '共享单卡选择器必须复用卡牌图鉴的完整卡池搜索与筛选逻辑'],
  [starterCards.length === 76 && starterCards.some(card => card.id === 'ST06-01' && card.nameZh === '伊丽莎白一世'), '前端权威目录必须收录 76 张 ST 产品卡，并以数据库中的伊丽莎白一世为准'],
  [sandbox.includes('<option value="custom">自定天灾（四张始终公开）</option>') && board.includes("type: 'replaceDisaster'") && board.includes('index < 3'), '自定天灾必须四张公开、前三槽可更换且第四槽湮灭锁定'],
  [adminSections.includes('卡效工作台') && adminPage.includes('atom-flow') && adminPage.includes('原子定义 JSON'), '管理后台必须保留卡效统一工作台、原子组合、流程图与原始定义视图'],
  [adminPage.includes('旧实现兜底') && adminPage.includes('新旧实现不会同时结算'), '原子化后台必须明确显示旧实现兜底与防重复结算边界'],
  [platform.includes("effectAtoms: () => platformRequest<EffectAtomDescriptor[]>('/api/admin/effect-atoms')") && platform.includes('/api/admin/effects/coverage'), '卡效后台必须从服务端权威原子注册表读取数据'],
  [adminPage.includes('实战已验证') && adminPage.includes('coverage.verifiedAbilities') && platform.includes('verifiedAbilities: number'), '原子化后台必须区分文本拆分与已接管实战执行的能力'],
  [adminPage.includes('class="effect-scroll"') && adminPage.includes('overflow-y:auto') && adminPage.includes('human-assisted') && adminPage.includes('confirmed'), '原子化能力清单必须可纵向滚动，并区分人工辅助与人工确认状态'],
  [platform.includes('siteContentApi') && officialHome.includes('v-if="ready"') && officialHome.includes('siteContentApi.homeSummary()') && !officialHome.includes('siteContentApi.home()') && platform.includes('export const { articleApi, siteContentApi } = createSiteContentReads(platformRequest)') && router.includes("import('@/l12/site/AdminSiteContentPanel.vue')") && newsPage.includes('articleApi.summaries') && newsPage.includes('articleApi.get(id)') && !newsPage.includes('articleApi.list(') && !adminSiteContent.includes('<section class="news-editor"'), '官网固定内容必须批量读取轻量摘要避免默认文案闪烁和完整正文重发；资讯列表读取摘要且单篇独立取正文，保留后台工作台，不得继续嵌在官网内容表单中'],
  [adminSections.includes("label: '站点内容'") && adminSiteContent.includes('<AdminArticlesPanel') && adminSiteContent.includes('kind="news"') && adminArticles.includes('class="article-editor') && adminArticles.includes('保存草稿') && adminArticles.includes('发布 / 安排发布') && adminArticles.includes('历史版本') && adminArticles.includes('MediaUploadField') && adminArticles.includes('v-model="selected.link"'), '后台资讯发布必须提供独立列表、完整稿件编辑、封面与链接、发布状态和历史版本恢复'],
  [mediaUploadField.includes('ORIGINAL_MAX_BYTES = 16 * 1024 * 1024')
    && mediaUploadField.includes('ANIMATED_CARD_ART_MAX_BYTES = 16 * 1024 * 1024')
    && mediaUploadField.includes('REQUEST_MAX_BYTES = 64 * 1024 * 1024')
    && mediaUploadField.includes('class="media-ratio-hint"')
    && !mediaUploadField.includes('上传尺寸参考') && !mediaUploadField.includes('安全区与裁切：')
    && platform.includes("response.status === 413 && path === '/api/admin/site/media'")
    && wsServer.includes('IHttpMaxRequestBodySizeFeature') && wsServer.includes('SiteMediaRequestMaxBytes')
    && nginxSite.includes('client_max_body_size 1m;')
    && nginxSite.includes('location = /api/admin/site/media')
    && nginxSite.includes('client_max_body_size 64m;') && nginxSite.includes('media_upload_too_large')
    && !nginxHttpSite.includes('location = /api/admin/site/media') && !nginxHttpSite.includes('proxy_pass')
    && nginxHttpSite.includes("return 503 'testrun TLS bootstrap in progress")
    && serverDeploy.includes("grep -Fq 'location = /api/admin/site/media'")
    && serverDeploy.includes("grep -Fq 'client_max_body_size 64m'"), '站点图片上传必须只在浏览器、TLS Nginx 精确路由和 ASP.NET 端保留格式与体积安全边界；界面只显示一行建议比例'],
  [mediaUploadField.includes("createImageBitmap(source, { imageOrientation: 'from-image' })")
    && mediaUploadField.includes('acceptedExtensions')
    && mediaUploadField.includes('function isWebpFile(selected: File)')
    && mediaUploadField.includes('extensionOf(selected.name)')
    && mediaUploadField.includes('v-if="isHero" class="hero-upload-field"')
    && mediaUploadField.includes("type HeroVariantKey = 'desktop' | 'mobile' | 'thumbnail'")
    && mediaUploadField.includes('heroStatuses[spec.key].startsWith(\'已选择\')')
    && mediaUploadField.includes('renderIndependentVariant') && mediaUploadField.includes('renderFlexibleVariant')
    && mediaUploadField.includes("form.append('independentVariants', 'true')")
    && mediaUploadField.includes("form.append('desktopAltText'") && mediaUploadField.includes("form.append('mobileAltText'")
    && mediaUploadField.includes("form.append('thumbnailAltText'")
    && siteContentContracts.includes('desktopAltText: string; mobileAltText: string; thumbnailAltText: string; independentVariants: boolean')
    && siteContentStore.includes('SanitizeDeliveryWebp') && siteContentStore.includes('StripWebpMetadata')
    && siteContentStore.includes('chunk is not ("EXIF" or "XMP " or "ICCP")')
    && siteContentStore.includes('payload[0] &= 0x10') && hasAtomicMediaPreparation(siteContentStore)
    && siteContentStore.includes('new PendingMediaFile(desktopWebp')
    && siteContentStore.includes('row.ContentHash = string.IsNullOrWhiteSpace(row.ContentHash) ? row.OriginalHash')
    && adminSiteContent.includes('独立三版本') && adminSiteContent.includes('按素材组统一保护和软删除') && adminSiteContent.includes('asset.referenceCount !== 0'), '轮播素材必须以桌面、移动、缩略三个独立构图文件和各自替代文字一次原子提交；原图按方向解码，服务端按RIFF区块净化交付WebP并按单一素材组哈希、引用与软删除，旧素材仍可读'],
  [articleDocumentEditor.includes('contenteditable="true"') && articleDocumentEditor.includes('class="editor-canvas"')
    && articleDocumentEditor.includes("command('bold')") && articleDocumentEditor.includes("command('italic')")
    && articleDocumentEditor.includes("command('underline')") && articleDocumentEditor.includes("command('strikeThrough')")
    && articleDocumentEditor.includes("setAlignment('left')") && articleDocumentEditor.includes("setAlignment('center')")
    && articleDocumentEditor.includes("setAlignment('right')") && articleDocumentEditor.includes("setAlignment('justify')")
    && articleDocumentEditor.includes("command('insertUnorderedList')") && articleDocumentEditor.includes("command('insertOrderedList')")
    && articleDocumentEditor.includes('↶ 撤销') && articleDocumentEditor.includes('↷ 重做')
    && articleDocumentEditor.includes('MediaUploadField kind="article"') && articleDocumentEditor.includes('预览文章')
    && !articleDocumentEditor.includes('class="editor-block"') && articleHasOnlyCaptionTextarea
    && articleBlockModel.includes("format: 'l12-blocks'") && articleBlockModel.includes('safeArticleHref')
    && articleBlockModel.includes("'underline'") && articleBlockModel.includes("'strikethrough'") && articleBlockModel.includes('ArticleTextAlign')
    && articleRenderer.includes('<blockquote') && articleRenderer.includes('<figure') && articleRenderer.includes('alignStyle') && !articleRenderer.includes('v-html')
    && adminArticles.includes('<ArticleDocumentEditor') && newsPage.includes('<ArticleContentRenderer')
    && articleStore.includes('RequireOnlyProperties') && articleStore.includes('正文内容块类型不在白名单中')
    && articleStore.includes('NormalizeOptionalUrl(href, "正文链接", allowRelative: true)'), '资讯正文必须使用单一连续稿纸、完整排版工具栏、结构化白名单和固定 Vue 节点渲染，兼容旧纯文本且不开放任意 HTML'],
  [!articleDocumentEditor.includes('window.prompt') && articleDocumentEditor.includes('class="editor-dialog"')
    && articleDocumentEditor.includes('@click="applyLink"') && articleDocumentEditor.includes('@click="removeLink"')
    && articleDocumentEditor.includes('safeArticleHref(linkHref.value)') && articleDocumentEditor.includes("key === 'k'")
    && articleDocumentEditor.includes('HISTORY_DEBOUNCE_MS = 700')
    && articleDocumentEditor.includes('historyTimer = setTimeout(flushHistory, HISTORY_DEBOUNCE_MS)')
    && articleDocumentEditor.includes('@blur="flushHistory"') && articleDocumentEditor.includes('function syncCanvas()')
    && articleDocumentEditor.includes('点击图片可再次编辑'), '正文编辑器必须提供非浏览器prompt的链接/图片面板、快捷键、合并式输入历史及正文图片就地再编辑'],
  [mediaUploadField.includes('renderFlexibleVariant') && !mediaUploadField.includes('validateIndependentSource')
    && !mediaUploadField.includes('原图方向归一后至少') && !mediaUploadField.includes('必须使用')
    && siteContentContracts.includes('flexibleDimensions: boolean')
    && siteContentStore.includes('Upload safety is deliberately limited')
    && !siteContentStore.includes('policy.FlexibleDimensions ? null'), '全部站点图片入口必须允许任意像素与长宽比，完整保留构图并仅等比例生成交付WebP；服务端只保留格式与体积安全校验'],
  [router.includes("path: '/news/:articleId'") && newsPage.includes('showingNewsDetail')
    && newsPage.includes('← 返回资讯一览') && newsPage.includes(':to="kind === \'news\' ? `/news/${entry.id}`')
    && !newsPage.includes('<details v-if="entry.body"') && officialHome.includes("fallback === '/news' ? `/news/${article.id}`")
    && adminSiteContent.includes(':value="`/news/${article.id}`"'), '每篇资讯必须从一览页或首页进入独立详情页，详情页右上角可返回资讯一览；通知按钮新建链接也必须指向单篇详情'],
  [newsPage.includes('.news-list:not(.product-list) .list-entry>img{align-self:start;width:100%;height:auto;max-width:100%;max-height:none;object-fit:contain')
    && newsPage.includes('.detail-cover{display:block;width:100%;height:auto;max-width:100%;max-height:none;object-fit:contain')
    && articleRenderer.includes('.article-content img{width:100%;height:auto}')
    && articleRenderer.includes('.article-image-zoom__img{display:block;width:auto;height:auto;max-inline-size:100%;max-block-size:calc(100dvh - 96px);object-fit:contain')
    && !newsPage.includes('.detail-cover{display:block;width:100%;aspect-ratio:16/9;object-fit:cover'), '资讯一览封面、详情封面和正文插图必须在移动端完整等比显示，不得以固定比例裁掉左右构图；放大查看同样必须完整 contain'],
  [articleStore.includes('row.Summary = kind == "video" ? string.Empty')
    && articleStore.includes('var body = kind == "video" ? string.Empty : Limit(draft.Body, 100_000);')
    && articleStore.includes('row.Body = body;')
    && articleStore.includes('VideoAuthorRequired') && articleStore.includes('新视频发布前必须填写作者名')
    && articleStore.includes('视频发布前必须填写播放链接')
    && adminArticles.includes("props.kind === 'video'") && adminArticles.includes('selected.videoAuthorName')
    && adminArticles.includes("summary: props.kind === 'video' ? ''") && adminArticles.includes("body: props.kind === 'video' ? ''")
    && officialHome.includes('v-if="item.videoAuthorName"') && officialHome.includes('isInternal(item.link)')
    && officialHome.includes('<time>{{ dateLabel(item) }}</time>') && !officialHome.includes('作者：{{')
    && newsPage.includes('entry.videoAuthorName') && newsPage.includes(':href="entry.link || undefined"'), '视频内容必须只暴露封面、标题、无前缀作者名、发布时间和整卡跳转链接，新稿作者与链接发布必填，旧空作者不显示占位'],
  [siteContentStore.includes('["news"] = new("news", "资讯封面", 1600, 900, 1280, 720, 480, 270')
    && siteContentStore.includes('["video"] = new("video", "视频封面", 1280, 720, 1280, 720, 480, 270')
    && siteContentStore.includes('["product"] = new("product", "商品图片", 1600, 1200, 1200, 900, 480, 360')
    && officialHome.includes('news.value.slice(0, 5)') && officialHome.includes('videos.value.slice(0, 5)')
    && (officialHome.match(/class="featured-editorial-layout"/g)?.length ?? 0) === 2
    && officialHome.includes('暂无资讯') && officialHome.includes('暂无视频') && officialHome.includes('暂无产品')
    && !/标题占位|占位范例|通知占位|2026[./]00/.test(officialHome)
    && officialHome.includes('class="featured-editorial-support"') && officialHome.includes('grid-template-columns:repeat(2,minmax(0,1fr))')
    && officialHome.includes('<small>{{ dateLabel(item) }} · {{ item.category }}</small><b>{{ item.title }}</b></span></component></div>')
    && officialHome.includes('.home-editorial-card{display:flex;min-width:0;flex-direction:column;border:0;background:transparent;box-shadow:none')
    && officialHome.includes('.home-card-copy{display:flex;min-width:0;flex-direction:column;gap:8px;padding:14px 0 16px;border-bottom:1px solid')
    && officialHome.includes('.home-editorial-card:hover>picture img,.home-editorial-card:hover>img')
    && officialHome.includes('@media(max-width:1100px){.featured-editorial-layout{grid-template-columns:1fr}.featured-editorial-support{grid-template-columns:repeat(2,minmax(0,1fr))}}')
    && officialHome.includes('@media(max-width:650px){.featured-editorial-layout,.featured-editorial-support{grid-template-columns:1fr')
    && !officialHome.includes('.home-editorial-card:hover{border-color:')
    && officialHome.includes('aspect-ratio:16/9') && officialHome.includes('aspect-ratio:4/3')
    && newsPage.includes("'product-list': kind === 'product'") && newsPage.includes('.news-list.product-list article>img{aspect-ratio:4/3;object-fit:contain}')
    && newsPage.includes('grid-template-columns:repeat(auto-fit,minmax(min(300px,100%),1fr))'), '首页资讯与视频必须共用开放式 16:9 一主四辅响应式布局，不得恢复卡片套盒；资讯/视频/商品衍生图和列表分别稳定为 16:9、16:9、4:3，窄宽度自动换列且不挤压'],
  [articleStore.includes('.OrderByDescending(row => row.Published!.Pinned)\n                .ThenByDescending(row => row.Published!.PublishedAt)\n                .ThenBy(row => row.Id)')
    && !articleStore.includes('.ThenBy(row => row.Published!.SortOrder)')
    && articleStore.includes('.OrderByDescending(row => row.Pinned)\n                .ThenByDescending(row => row.PublishAt ?? DateTimeOffset.MinValue)\n                .ThenBy(row => row.Id)')
    && !articleStore.includes('.OrderBy(row => row.SortOrder).ThenByDescending(row => row.UpdatedAt)')
    && articleStore.includes('row.Status == "scheduled" && row.PublishAt <= now')
    && adminArticles.includes('未来时间到点自动公开') && adminArticles.includes('公开排序只使用置顶与此时间')
    && adminArticles.includes("'尚未设置发布时间'") && !adminArticles.includes('new Date(article.updatedAt)')
    && !adminArticles.includes('排序值<input'), '资讯、视频和商品的公开顺序及后台预览列表必须统一为置顶优先、发布时间倒序、ID 稳定并列；未来发布时间到点自动公开，编辑时间和人工排序不得参与'],
  [officialHome.includes('.hero-copy>small,.hero-copy h1,.hero-copy p,.hero-copy strong{white-space:pre;overflow-wrap:normal;word-break:normal}')
    && !officialHome.includes('<div class="hero-shade"')
    && officialHome.includes('.hero-copy,.hero-copy h1,.hero-copy p,.hero-copy strong{ text-shadow:0 2px 5px rgba(0,0,0,.68) }')
    && adminSiteContent.includes('longestHeroLine') && adminSiteContent.includes('前台不会自动换行')
    && adminSiteContent.includes('aria-label="轮播文案手动换行预览"')
    && adminSiteContent.includes('.hero-copy-preview>*{display:block;width:max-content;max-width:none;margin:0 0 8px;white-space:pre;overflow-wrap:normal;word-break:normal}')
    && homeContent.includes("summary: String(item.summary ?? '')")
    && siteContentStore.includes('ValidateHeroCopyString(slide, "eyebrow", 80)')
    && siteContentStore.includes("character is not ('\\r' or '\\n')"), '轮播前台和后台预览必须只按管理员输入的换行符断行，不得随视口自动折行；后台须逐字段提示最长单行并保留内部换行'],
  [!hasUndersizedSiteWorkbenchText && adminSiteContent.includes('font-size:14px')
    && adminArticles.includes('font-size:14px') && mediaUploadField.includes('font-size:14px')
    && articleDocumentEditor.includes('font-size:16px'), '站点内容工作台、素材上传与正文编辑器不得恢复 9–11px 密集排版；正文画布应为16px，控件与辅助文字至少12px并保留分组间距'],
  [['matches', 'global-data', 'card-analytics'].every(id => adminSections.split('\n').some(line => line.includes(`id: '${id}'`) && line.includes("domain: 'analytics'"))) && router.includes('AdminMatchesPage.vue') && router.includes('AdminGlobalDataPanel.vue') && router.includes('AdminCardAnalyticsPage.vue')
    && adminSections.includes("permissions: ['admin.matches.read']") && adminSections.includes("permissions: ['admin.analytics.read']")
    && platform.includes('/api/admin/matches') && platform.includes('/api/admin/analytics/global') && platform.includes('/api/admin/analytics/cards'), '后台必须以独立权限和正式模块提供对局档案、全局数据与卡牌数据，不得塞入 Bug 管理或复用玩家私有记录接口'],
  [adminMatches.includes("type MatchView = 'recent' | 'player' | 'sandbox'") && adminMatches.includes("view === 'recent'") && adminMatches.includes("view === 'player'")
    && adminMatches.includes('participant.deckCards') && adminMatches.includes('结构化对局时间线')
    && adminMatches.includes('进行中对局不展示私有构筑')
    && adminMatches.includes("mode: view.value === 'sandbox' ? 'sandbox'")
    && adminMatches.includes('管理员专用沙盒回放') && adminMatches.includes('实际通常保留约 7～14 天')
    && adminMatches.includes("summary.status === 'completed' || (view.value === 'sandbox' && summary.modeId === 'sandbox')")
    && adminMatches.includes("error.code === 'sandbox_replay_expired'") && adminMatches.includes('回放已过期')
    && replayPage.includes("reason.code === 'sandbox_replay_expired'") && replayPage.includes("? '回放已过期'"), '对局档案必须支持最近/按玩家查询和独立的管理员沙盒排查；沙盒不混入正式记录，管理员可排查各状态沙盒，过期回放明确失败关闭'],
  [deckSnapshotContractPassed, '对局档案必须以“查看构筑”打开不可变当局快照，复用牌库式搜索、分类、数量与卡牌详情，并可复制牌库码、导出牌库图或复制到我的牌库，档案正文不得继续平铺单卡'],
  [adminCardAnalytics.includes('aria-label="真实使用指标"') && adminCardAnalytics.includes('构筑收录率')
    && adminCardAnalytics.includes('记录到抽取') && adminCardAnalytics.includes('记录到手牌打出')
    && adminCardAnalytics.includes('<CardEffectEvidence') && adminCardAnalytics.includes(':item="detail.summary"')
    && effectOverview.includes('发动与结算') && effectOverview.includes('携带样本')
    && cardEffectEvidence.includes('<dialog') && cardEffectEvidence.includes('正常结算')
    && cardEffectEvidence.includes('被无效') && cardEffectEvidence.includes('份数未确认')
    && cardEffectEvidence.includes('不能据此计算成功率')
    && adminCardAnalytics.includes('同条件未携带基线') && adminCardAnalytics.includes('不代表因果'), '卡牌数据必须展示独立使用指标、公平对照、样本与相关性边界，禁止用裸胜率冒充卡牌因果影响'],
  [adminCardAnalytics.includes('使用方主宰') && adminCardAnalytics.includes('对方主宰')
    && adminCardAnalytics.includes('function analyticsQuery() { return { ...filters.value, minimumSample: queryMinimum(filters.value.minimumSample) } }')
    && adminCardAnalytics.includes('const query = analyticsQuery()')
    && adminCardAnalytics.includes('adminApi.cardAnalytics({ ...query')
    && adminCardAnalytics.includes('adminApi.cardAnalyticsDetail(cardId, query)')
    && adminCardAnalytics.includes('request === detailRequest')
    && adminCardAnalytics.includes(':data-low-sample="isLowSample(item)"')
    && !adminCardAnalytics.includes('sample-contract')
    && adminCardAnalytics.includes('listAppliedScope.value = nextScope')
    && adminCardAnalytics.includes('detailAppliedScope.value = nextScope')
    && adminCardAnalytics.includes('<StatisticsScope')
    && adminCardAnalytics.includes('份，暂不展示胜率')
    && adminCardAnalytics.includes('sampledRate(item.winRate, item.sampleSize, minimum)')
    && adminCardAnalytics.includes('sampledRate(item.winRate, item.sampleSize, minimum.value)')
    && platform.includes("opponentMasterId?: string") && l12ServerSources.includes('OpponentMasterId'), '卡牌数据必须区分使用方/对方主宰，并让样本、入组率、基线与明细使用同一筛选，低样本必须明确警示'],
  [adminCardAnalytics.includes('参赛方 × 对局') && adminCardAnalytics.includes('同条件未携带基线')
    && adminCardAnalytics.includes('detail.summary.drawnSamples') && adminCardAnalytics.includes('detail.summary.playedSamples')
    && cardEffectEvidence.includes("evidence('activation', '发动', props.item.activatedSamples)")
    && cardEffectEvidence.includes("evidence('settlement', '结算', props.item.settledSamples)")
    && cardEffectEvidence.includes('groups.exact + groups.partialOrInferredOnly + groups.unknown === total')
    && cardEffectEvidence.includes('记录到的事件（次）') && !/eventCount|\.events|\.count\b/.test(effectOverview)
    && !adminCardAnalytics.includes('settlement-panel') && !adminCardAnalytics.includes('class="funnel"')
    && platform.includes('drawnSamples: number') && platform.includes('settledSamples: number'), '卡牌数据使用路径必须统一使用参赛方样本，不能混入事件次数；没有对照时必须显示空值，不能伪造0%基线'],
  [adminCardAnalytics.includes('首次抽到／打出回合') && adminCardAnalytics.includes('携带数量分布')
    && adminCardAnalytics.includes('主宰对阵热图') && adminCardAnalytics.includes('数据质量与覆盖')
    && adminCardAnalytics.includes('最近已结束对局') && adminCardAnalytics.includes('规则版本')
    && adminCardAnalytics.includes('赛季') && adminCardAnalytics.includes('先后手')
    && platform.includes('turnDistribution: Array') && platform.includes('quantityDistribution: Array')
    && platform.includes('matchups: Array') && platform.includes('metrics: AdminAnalyticsMetricCoverage[]'), '单卡事实仪表盘必须保留时点、携带量、对阵、切片、指标级覆盖与仅已结束下钻'],
  [platform.includes('function localDateBoundary') && platform.includes('toUtc: localDateBoundary(query.to, true)')
    && l12ServerSources.includes('QueryInclusiveEndDate') && l12ServerSources.includes('SanitizeAnalyticsRecentMatch')
    && eligibilitySql.includes('m.ended_utc IS NOT NULL') && eligibilitySql.includes('m.error IS NULL')
    && eligibilitySql.includes('m.winner IN (0,1)') && eligibilitySql.includes("p.deck_snapshot_coverage='exact'")
    && eligibilitySql.includes('query.ExcludedMatchIds') && eligibilitySql.includes('query.ExcludedAccountIds')
    && recentSql.includes('RecentEligibleMatchIds(execution, transaction, query, cardId)')
    && endingSql.includes('AnalyticsEligibleSelect(query, false') && endingSql.includes('!OutcomeExcluded(excluded, VerifiedOutcome(rows)')
    && analyticsSql.includes('if (!includeRecentMatches || statistics.Reason == "insufficient-sample")')
    && recentSql.includes('items.Select(SanitizeAnalyticsRecentMatch)')
    && analyticsSql.includes('AccountId = null') && analyticsSql.includes('DeckName = null')
    && analyticsSql.includes('DisplayName = $"参赛方{player.PlayerIndex + 1}"')
    && !adminCardAnalytics.includes('monospace'), '日期筛选的结束日必须包含当天；分析权限响应不得泄露近期对局身份/牌库，仪表盘必须保持黑体栈'],
  [outcomePanel.includes('r.visible !== r.eligible + r.draws + r.invalid + r.unfinished + r.insufficient')
    && outcomePanel.includes('<dialog') && outcomePanel.includes('scope.beforeSamples') && outcomePanel.includes('scope.afterSamples')
    && adminCardAnalytics.includes('outcomeLabel(scope.query.excludeOutcomes)') && adminCardAnalytics.includes('verifyOutcomeScope(')
    && endingSql.includes("o.status='applied'") && endingSql.includes('PersistenceHash(json)')
    && endingSql.includes('ValidateSettlement(result)'), '对局资格按局对账，核验已提交结算，同步筛选与导出范围'],
  [adminCardAnalytics.includes("mode: 'ranked'") && adminCardAnalytics.includes("effectVersion: 'current'")
    && [adminCardAnalytics, adminMasterAnalytics].every(panel =>
      panel.includes('value.toISOString().slice(0, 10)') && panel.includes('today.getTime() - 29 * 86400000'))
    && adminCardAnalytics.includes('from: utcDateInput(thirtyDayStart), to: utcDateInput(today)')
    && adminMasterAnalytics.includes('const to = ref(dateText(today))')
    && platform.includes('analyticsDateBoundary(value: string | undefined, inclusiveEnd = false, beijing = false)')
    && platform.split('fromUtc: analyticsDateBoundary(query.from, false, query.beijing), toUtc: analyticsDateBoundary(query.to, true, query.beijing)').length === 4
    && adminCardAnalytics.includes('平均携带数量') && adminCardAnalytics.includes('averageQuantity.toFixed(2)')
    && !adminCardAnalytics.includes('v-model="filters.mode"')
    && adminCardAnalytics.includes('filters.effectVersion') && adminCardAnalytics.includes('sampleStructure?.distinctPlayers')
    && adminCardAnalytics.includes('comparison?.delta') && adminCardAnalytics.includes("interval?.status !== 'available'")
    && !adminCardAnalytics.includes('winRateDelta >= .05')
    && platform.includes('AdminAnalyticsConfidenceInterval') && platform.includes('averageQuantity: number'), '单卡仅分析排位并默认当前卡效版本，卡牌与主宰默认 UTC 开局日，平衡总览下钻沿用北京自然日，保留玩家样本结构和分层差值，仅用可用区间判断方向'],
  [l12ServerSources.includes('PrepareAnalyticsScopeAsync')
    && l12ServerSources.includes('CREATE TEMP TABLE l12_analytics_eligible')
    && l12ServerSources.includes('CREATE TEMP TABLE l12_analytics_fact_stats')
    && l12ServerSources.includes('WilsonInterval') && l12ServerSources.includes('ReadStratifiedComparisonsAsync')
    && l12ServerSources.includes('not-estimated'), '单卡分析必须复用参赛方聚合与目标卡事实，并使用分层对照；未修正样本依赖不得伪造差值置信区间'],
  [profilePage.includes('class="profile-action admin-button" to="/admin"') && profilePage.includes('⚙ 管理后台') && !profilePage.includes('feedback-banner') && !profilePage.includes('openBugFeedback') && profilePage.includes('本赛季排位') && !profilePage.includes('自设卡背'), '个人中心须以按钮提供管理后台入口与排位资料，不得保留独立反馈入口或出现未规划的自设卡背功能'],
  [hasProfileAuthTemplate(profilePage) && profilePage.includes("if (authBusy.value) return")
    && profilePage.includes("authMode.value === 'login' ? '登录中…' : '正在建立账号…'"), '个人中心登录/注册必须使用语义表单，支持回车且空字段不可提交；请求中须禁用并以同步忙碌门禁阻止快速重复提交，结果须在表单旁无障碍播报'],
  [profilePage.includes('error instanceof PlatformRequestError') && profilePage.includes('error.status === 403')
    && profilePage.includes('error.status === 401 || error.status === 429')
    && profilePage.includes('当前连接的站点节点已失效') && profilePage.includes('彻底关闭浏览器中的所有十二军团页面')
    && profilePage.includes('暂时无法连接账号服务，请检查网络后重试')
    && profilePage.includes('else authNotice.value = authenticationFailureMessage(error)')
    && l12ServerSources.includes('"用户名或密码错误"') && l12ServerSources.includes('"login_rate_limited"'), '登录失败须就地覆盖安全统一的401、限流429、失效节点403及网络异常；不得用提示区分账号不存在、密码错误、禁用或删除'],
  [profilePage.includes("if (authMode.value === 'login') await login(auth.username, auth.password)")
    && profilePage.includes('authenticationCompleted = Boolean(platformState.account)')
    && profilePage.includes('账号已登录，但后续数据同步失败')
    && platform.includes('authState.verified = true') && platform.includes('persistLoginStorage([')
    && platform.includes("[deploymentStorageKey('l12-auth-token'), token]")
    && platform.indexOf('persistLoginStorage([') < platform.indexOf('authState.verified = true')
    && app.includes('if (token && verified) startAutomaticConnection()'), '登录成功必须先提交权威账号与令牌再启动全站WebSocket；后续牌库或资料同步失败不得把已成功认证伪装成登录失败'],
  [hasProfileStatusNoticeBeforeRank(profilePage)
    && profilePage.includes('.notice{position:fixed;') && profilePage.includes('z-index:90;'), '个人中心的称号、改密、邮箱与会话操作必须共用当前视口可见的状态播报，不得再把唯一反馈放到整页内容末尾'],
  [friendsPage.includes("tab === 'blocked'") && friendsPage.includes('refreshFriendResource()')
    && friendsPage.includes('l12State.presence') && friendsPage.includes('selectedPresence?.canInvite')
    && friendsPage.includes('selectedPresence?.canSpectate')
    && friendResource.includes('if (pending) return pending') && friendResource.includes('friendApi.overview()')
    && friendResource.includes('expected !== generation'), '好友中心须支持申请、屏蔽，聚合并去重好友读取，拒绝跨账号迟到响应，并按推送在线状态切换邀请与观战'],
  [platform.includes('permissions?: string[]') && adminSections.includes("permissions: ['admin.bugs.read']") && adminPage.includes('visibleAdminSections(hasPermission)') && adminSections.includes("permissions: ['admin.accounts.read']") && adminSections.includes("permissions: ['admin.operations.read']") && router.includes('AdminOperationsPanel.vue'), '后台前端入口必须消费服务端权限矩阵，不得只依赖散落角色字符串'],
  [platform.includes('let authRefreshPromise: Promise<PlatformAccount | null> | null = null')
    && platform.includes('if (authRefreshPromise) return authRefreshPromise')
    && platform.includes("platformRequest<PlatformAccount>('/api/auth/me', {")
    && platform.includes('signal: controller.signal') && platform.includes('reliability: { maxAttempts: 1 }')
    && platform.includes('const requestToken = platformState.token') && platform.includes('if (platformState.token !== requestToken) return platformState.account')
    && platform.includes('remember(account, requestToken)') && platform.includes('AUTH_REFRESH_REQUEST_TIMEOUT_MS'), '账号初始化与权限刷新必须去重、有界且禁止嵌套重试地读取 /api/auth/me，按请求令牌防竞态并以权威响应覆盖本地缓存'],
  [platform.includes('response.status === 401 && requestToken && platformState.token === requestToken') && platform.includes('forgetAccount(requestToken)') && platform.includes('error instanceof PlatformRequestError && error.status === 401') && platform.includes('throw error'), '任意携带当前令牌的 401 必须按请求令牌防竞态清理，网络与 5xx 则保留令牌并保持未验证'],
  [platform.includes('response.status === 403 && requestToken && platformState.token === requestToken') && platform.includes('authState.verified = false') && platform.includes('refreshCurrentAccount({ force: true })') && platform.includes('if (!authState.verified) return false'), '403 必须使权限 UI 立即失败关闭并触发去重身份刷新，缓存身份不得直接授予权限'],
  [router.includes("meta: { requiresAdmin: true }") && router.includes('router.beforeEach(async to =>') && router.includes('refreshCurrentAccount()') && router.includes('!authState.verified || !platformState.account') && router.includes("return { name: 'me', query: { redirect: to.fullPath } }") && adminPage.includes('void refreshCurrentAccount()') && adminPage.includes('v-else-if="!canAccessAdmin"') && adminPage.includes('!authState.initialized || authState.refreshing'), '路由复用已验证身份以保持连接；首次身份验证、管理数据及未验证/非管理员访问仍必须失败关闭'],
  [platform.includes("'/api/auth/sessions/current'") && platform.includes("'/api/auth/sessions'") && profilePage.includes('登录设备与会话') && profilePage.includes('退出其他设备') && profilePage.includes('退出全部设备'), '账号安全页必须支持服务端会话列表、当前设备及全端撤销'],
  [platform.includes("path === '/api/auth/email/capability'") && platform.includes("path === '/api/auth/email/verify'") && platform.includes("path === '/api/auth/password/forgot'") && platform.includes("path === '/api/auth/password/reset'") && !platform.includes('export const emailApi') && !platform.includes('export const requestPasswordReset') && !platform.includes('export const resetPassword') && !profilePage.includes('emailApi') && !profilePage.includes('email-manager') && !profilePage.includes('to="/auth/recovery"'), '邮箱永久停用：无旧调用包装、绑定或找回入口；旧接口兼容仍保留匿名请求不携带登录令牌的边界'],
  [router.includes("path: '/auth/recovery'") && recoveryPage.includes("history.replaceState(null, '',") && recoveryPage.includes('邮箱功能已停用') && !recoveryPage.includes('emailApi') && !recoveryPage.includes('logout') && !recoveryPage.includes('<input') && !recoveryPage.includes('<form') && recoveryPage.includes('to="/me"'), '旧邮件恢复网址仅显示停用提示和返回入口，清除fragment但不消费令牌、不请求接口或退出当前会话'],
  [platform.includes('resetAccountPassword:') && platform.includes('deleteAccount:') && adminPage.includes('一次性临时密码') && adminPage.includes('temporaryPassword') && adminPage.includes('删除与清理') && adminPage.includes('根 Admin 与操作者自身受保护'), '管理后台必须提供受保护的一次性临时密码重置、全会话撤销与逻辑删除个人数据清理入口'],
  [platform.includes('mustChangePassword?: boolean') && router.includes('platformState.account.mustChangePassword') && profilePage.includes('必须修改密码'), '管理员重置后的账号必须被导航守卫限制到我的页并明确要求修改临时密码'],
  [platform.includes('options: { revokeServer?: boolean } = {}') && profilePage.includes('logout({ revokeServer: false })'), '服务端已撤销当前或全部会话后必须只清理本机状态，不得用失效令牌重复调用撤销接口'],
  [platform.includes('revokeSession: (id: string, sessionId: string)') && platform.includes('/sessions/${encodeURIComponent(sessionId)}') && adminPage.includes('adminApi.revokeSessions(account.id)') && adminPage.includes('撤销会话'), '管理员必须能按账号撤销服务端会话'],
  [platform.includes("headers.set('X-Correlation-ID'") && platform.includes('PlatformRequestError') && adminPage.includes('关联 ID'), 'HTTP 请求、错误提示与管理审计必须贯通关联 ID'],
  [platform.includes('/api/admin/v1/commands') && platform.includes('idempotencyKey: body.idempotencyKey || commandKey(prefix)')
    && platform.includes('dryRun: boolean; expectedVersion?: number') && platform.includes('failureReason?: string; correlationId: string; resourceVersion: number')
    && adminPage.includes('管理操作记录') && adminPage.includes('新操作直接执行并写入审计')
    && adminPage.includes('历史待处理请求不会自动执行') && adminPage.includes('命令详情') && adminPage.includes('失败原因') && adminPage.includes('command.failureReason') && adminPage.includes('selected.failureReason')
    && l12AdminControlPlane.includes('L12Authorization.HasPermission(command.Actor, permission)')
    && l12AdminControlPlane.includes('HighRiskAuditAvailable()') && l12AdminControlPlane.includes('idempotency_conflict')
    && l12AdminControlPlane.includes('version_conflict') && l12AdminControlPlane.includes('PersistAdminCommandResult')
    && l12AdminControlPlane.includes('Outcome = normalized.DryRun ? "dry-run"')
    && l12AdminControlPlane.includes('"approval_disabled"'), '后台新命令必须由有权限管理员直接执行，同时保留幂等、版本冲突、高风险审计失败关闭、持久结果和历史待审批隔离'],
  [platform.includes('/api/admin/v1/content/publish') && platform.includes('/api/admin/v1/content/rollback') && adminSiteContent.includes('adminApi.publishContent(keys)') && adminSiteContent.includes('adminApi.rollbackContent(batch.id)') && adminSiteContent.includes('回滚整个批次') && adminSiteContent.includes('!result.applied') && !adminSiteContent.includes('双人审批'), '官网内容必须通过服务端批量命令直接发布与回滚，不得恢复前端逐键发布或双人审批'],
  [adminSiteContent.includes('previewContent') && adminSiteContent.includes('发布预览完成') && adminSiteContent.includes('wouldChange') && adminSiteContent.includes('当前线上内容未变') && adminSiteContent.includes('changedKeys(item.publishedValue, item.draftValue)'), '内容后台必须展示不写入的发布预览与变化摘要'],
  [adminPage.includes('v-model="filters.outcome"')
    && ['actorId','commandId','correlationId'].every(key => adminPage.includes('v-model.trim="draft.' + key + '"'))
    && adminPage.includes('@submit.prevent="apply"') && adminPage.includes('Object.assign(filters, values)')
    && adminPage.includes('eventId: eventId.value } : { ...filters,')
    && ['fromUtc','untilUtc'].every(key => adminPage.includes(key + ": filters." + key + " ? filters." + key + " + 'Z' : undefined"))
    && adminPage.includes('targetAccountId: props.accountId') && adminPage.includes('actorId: props.accountId')
    && adminPage.includes('AdminHistoryNav'), '审计页必须可按结果、命令 ID 与关联 ID 筛选，并按账号目标和操作者翻页'],
  [platform.includes("releaseArtifacts: () => platformRequest<VerifiedReleaseArtifact[]>('/api/admin/v1/releases/artifacts')") && !platform.includes('registerReleaseArtifact') && hasReadonlyReleaseArtifactSource(releasePage), '发布后台只能读取适配器提供的已验证工件，不得提供客户端工件注册或自报 verified 入口'],
  [platform.includes('/api/admin/v1/releases/deploy') && platform.includes('/api/admin/v1/releases/rollback')
    && platform.includes("commandBody('release-deploy', { artifactId, environment, expectedVersion, dryRun, reason })")
    && platform.includes("commandBody('release-rollback', { targetRunId, expectedVersion, dryRun, reason })")
    && adminPage.includes("hasPermission('releases.execute')") && adminPage.includes('@click="perform(true)">1. 预演')
    && adminPage.includes('>2. 执行发布</button>') && adminPage.includes('>回滚预演</button>') && adminPage.includes('>执行回滚</button>')
    && adminPage.includes("adminApi.deployRelease(artifactId.value, environment.value.environment, environment.value.version, dryRun, reason.value.trim())")
    && adminPage.includes("adminApi.rollbackRelease(run.id, target.version, true, reason.value.trim())")
    && adminPage.includes('releasePreviewKey.value === releaseInputKey.value')
    && adminPage.includes('rollbackPreviewKey.value !== rollbackInputKey(run)')
    && !adminPage.includes('adminApi.reviewApproval'), '发布与回滚必须验证权限并携带环境版本、幂等键、理由和dry-run；执行结果写入审计，前端不得恢复审批执行入口'],
  [platform.includes("releaseEnvironments: () => platformRequest<ReleaseEnvironment[]>('/api/admin/v1/releases/environments')") && hasReadonlyReleaseRuntimeSnapshot(releasePage), '运行态必须来自显式只读适配器快照，并展示健康、WS 冒烟、失败和回滚记录'],
  [platform.includes('disabled?: boolean') && platform.includes('/status`, {') && adminPage.includes('账号变更立即执行并完整审计') && adminPage.includes('撤销会话'), '账号禁用/启用必须直接执行、记录版本审计，并提供旧令牌与 WebSocket 会话撤销入口'],
  [platform.includes("securityStatus: () => platformRequest<SecurityStatus>('/api/admin/v1/security/status')") && platform.includes('/api/admin/v1/security/audit-archives') && adminPage.includes('高风险审计') && adminPage.includes('恢复演练'), '后台必须展示安全告警、独立审计归档 dry-run/复核与恢复演练入口'],
  [platform.includes("mfaCapability = () => platformRequest<MfaCapability>('/api/auth/mfa/capability')") && profilePage.includes('v-if="mfa?.enrollmentEnabled"') && !profilePage.includes('不会收集或保存 MFA 密钥'), 'MFA 未开放时必须隐藏工程提示，只有服务端明确开放注册能力后才显示入口'],
  [adminPage.includes('服务器离线恢复') && adminPage.includes('仅服务器 CLI 可用')
    && adminPage.includes('后台操作不要求另一名管理员批准')
    && !platform.includes('bootstrapSecondApprover') && !platform.includes('/offline-bootstrap')
    && !adminPage.includes('type="password"'), '受控发布恢复只能保留服务器CLI离线边界，后台不得新增恢复凭据或第二审批人入口'],
  [platform.includes('export const tournamentApi') && platform.includes('/api/tournaments/import-legacy') && platform.includes('/matches/${encodeURIComponent(matchId)}/rulings'), '赛事中心必须通过服务端 API 完成赛事、旧数据导入与裁判写入'],
  [router.includes('AdminReleasesPage.vue') && router.includes('AdminTournamentWorkbench.vue')
    && router.includes('props: { adminMode: true, embedded: true }') && adminSections.includes("label: '赛事管理'")
    && tournamentCenter.includes('canGloballyManage') && tournamentCenter.includes('canGloballyRule')
    && tournamentCenter.includes("props.adminMode ? '赛事管理' : '赛事中心'")
    && tournamentCenter.includes('!props.adminMode && tournamentEntry(item).canRegister')
    && tournamentCenter.includes('v-if="canRegisterFor(item)"') && tournamentCenter.includes('v-if="canRegisterFor(detail)"')
    && tournamentCenter.includes('!props.adminMode && tournamentEntry(item).canJoin')
    && tournamentCenter.includes('!props.adminMode && tournamentEntry(detail).canJoin')
    && tournamentCenter.includes('!props.adminMode && person.accountId === accountId && tournamentEntry(detail).ready')
    && tournamentCenter.includes('!props.adminMode&&detail.status'), '后台赛事管理必须复用赛事详情与控制流程，但不得暴露玩家创建、报名、改牌库或退赛入口'],
  [tournamentCenter.includes('预览导入（dry-run）') && tournamentCenter.includes('确认导入') && tournamentCenter.includes('legacyPreview.value.previewHash') && !tournamentCenter.includes('localStorage.setItem'), '本机旧赛事只能显式预览并确认导入，不得继续作为 localStorage 权威状态写回'],
  [tournamentCenter.includes('organizerAccountId === accountId.value') && tournamentCenter.includes('person.accountId === accountId && tournamentEntry(detail).ready') && tournamentCenter.includes('两种身份均随赛事结束失效') && tournamentCenter.includes('transferCandidates') && !tournamentCenter.includes('待审批命令'), '赛事主办者、裁判临时身份、牌库范围与并发写入必须使用服务端账号 ID 和赛事版本，且不得进入账号角色审批'],
  [tournamentCenter.includes("tournamentApi.getByCode(item.code)") && tournamentCenter.includes('报名参赛（暂不提交牌库）') && tournamentCenter.includes('签到并锁定牌库') && tournamentCenter.includes('移出并禁报名') && tournamentCenter.includes('发起主办交接') && tournamentCenter.includes("link.searchParams.set('code', item.code)") && tournamentCenter.includes('瑞士排名快照') && tournamentCenter.includes('v-for="snapshotRound in standingSnapshots"') && l12Net.includes("type: 'enterTournamentMatch'") && l12Net.includes("type: 'spectateTournamentMatch'") && profilePage.includes("!route.query.redirect.startsWith('//')") && gamePage.includes('@click="returnToLobby">返回赛事/大厅'), '赛事稳定分享链接必须在登录后按码打开详情；报名不要求牌库，赛前签到才锁牌；移除禁报名与主办交接可操作；玩家/工作人员按配对身份进入或观战，每轮排名快照可查，且等待对手时也能退出专属房'],
  [playerMat.includes("emit('cardAction', 'freeMove'")
    && playerMat.includes("card.ruleActions?.find(action => action.id === 'freeMove')")
    && playerMat.includes('authority?.targetKeys?.length')
    && playerMat.includes('?.targetKeys?.includes(`${row}:${slot}`)')
    && board.includes("mode.value === 'freeMove' ? 'move'"), '天下布武与希波吕忒免费位移必须读取权威许可与合法目的格，并复用规则内移动命令'],
  [wsSmoke.includes("ws.send(JSON.stringify({ type: 'deploymentProbe' }))") && !wsSmoke.includes("wait(m => m.type === 'session')"), '发布烟雾测试必须先执行无状态 WebSocket 探针，不得恢复为认证前等待 session'],
  [wsServer.includes('"deploymentProbe" =>') && wsServer.includes('protocolVersion = 1') && wsServer.includes('authentication = "token"'), '服务端必须保留无需账号且不写运行数据的发布探针协议'],
  [l12Net.includes("message.type === 'recoveryComplete'") && l12Net.includes("message.type === 'pong'")
    && l12Net.includes('connectionGeneration') && l12Net.includes('lastCloseCode')
    && l12Net.includes('lastHeartbeatAt') && l12Net.includes('lastPongAt')
    && l12Net.includes("l12State.recoveryPhase = 'snapshot-acknowledged'")
    && gameReentry.includes("snapshot.recoveryPhase === 'snapshot-acknowledged'")
    && gameReentry.includes("route.path !== '/game'") && gameReentry.includes('loaded.afterEach(')
    && gameReentry.includes('snapshot.game?.matchId !== exitMatchId')
    && l12Net.includes('createGameReentryController(') && !app.includes("router.push('/game')"), '断线恢复必须通过单一协调器在快照确认后对账路由，尊重主动退出，并记录连接代次、心跳、Pong与关闭原因'],
  [usesWhitelistedBugDiagnostic
    && !globalBugFeedback.includes('navigator.userAgent')
    && platform.includes('clientDiagnostic?: BugClientConnectionDiagnostic')
    && adminPage.includes('item.clientVersion') && adminPage.includes('item.serverVersion')
    && adminPage.includes('item.engineVersion'), 'Bug反馈只能附带白名单连接诊断，后台必须分别展示客户端、服务端与规则引擎版本'],
  [cacheEnvironment.includes('D:\\GPT\\Legion12\\cache\\primary') && cacheEnvironment.includes('NUGET_PACKAGES') && cacheEnvironment.includes('npm_config_cache') && cacheEnvironment.includes('DOTNET_CLI_HOME') && cacheEnvironment.includes('COREPACK_HOME'), 'Windows 构建必须统一使用可覆盖的 D 盘缓存根目录'],
  [windowsVerify.includes('Initialize-L12BuildEnvironment.ps1') && windowsDeploy.includes('Initialize-L12BuildEnvironment.ps1') && windowsDeploy.includes('"-CacheRoot", $resolvedCacheRoot'), '完整验证和部署子进程必须共用同一缓存根目录'],
  [serverDeploy.includes('readonly public_host="legion-12.com"') && serverDeploy.includes('readonly public_base="https://${public_host}"') && serverDeploy.includes('"wss://${public_host}/ws"') && serverDeploy.includes('域名：${public_host}') && !serverDeploy.includes('wss://legion12.grand-umi.com/ws') && windowsDeploy.includes('[string]$Server = "root@legion-12.com"') && windowsDeploy.includes('$mode 成功：https://legion-12.com/') && windowsDeploy.includes('Resolve-L12ProductionEndpoint -RemoteServer $Server') && windowsDeploy.includes('Resolve-L12SshOptions') && deployTarget.includes('$script:L12ProductionAddress = "154.201.80.91"') && deployTarget.includes('"StrictHostKeyChecking=yes"') && deployTarget.includes('ssh-keygen -F $endpoint.TrustedHostKeyAlias') && deployTarget.includes('"HostName=$($endpoint.TrustedHostKeyAlias)"') && deployTarget.includes('"HostKeyAlias=$($endpoint.TrustedHostKeyAlias)"') && !windowsDeploy.includes('legion12.grand-umi.com') && bugQueue.includes('[string]$ApiBase = "https://legion-12.com"'), '主站、SSH、API 与发布后 HTTP/WS 探针必须统一使用 legion-12.com；连接仅允许新生产节点且同时固定地址与已核验 IP 主机密钥，缺少可信条目严格失败关闭（行为由 test-l12-deploy-behavior.ps1 覆盖）'],
  [serverDeploy.includes('backup_runtime') && serverDeploy.includes('runtime-before-${short_commit}-${timestamp}.tar.gz')
    && serverDeploy.includes('部署前运行数据快照：${runtime_backup}') && serverDeploy.includes('prune_runtime_backups')
    && serverDeploy.includes('new_service_launch_attempted=1') && serverDeploy.includes('stop_service_and_confirm')
    && serverDeploy.includes('deployment-blocked.txt')
    && serverDeploy.includes('new-service-launch-attempted; runtime preserved; manual reconciliation required'), '发布前必须备份；新服务尝试启动后失败须停服保留新数据、备份和阻断记录，禁止自动回灌旧快照（由部署失败路径行为测试覆盖）'],
]

const longBlockId = 'x'.repeat(80)
const blockIdFixtures = [
  { id: 'same', type: 'paragraph', text: '段落', marks: [], align: 'left' },
  { id: 'same', type: 'h2', text: '大标题', marks: [], align: 'center' },
  { id: '   ', type: 'h3', text: '小标题', marks: [], align: 'right' },
  { id: 'quote', type: 'quote', text: '引用内容', marks: [], align: 'left' },
  { id: 'bullet', type: 'bulletList', text: '项目一\n项目二', marks: [], align: 'left' },
  { id: 'ordered', type: 'orderedList', text: '第一项\n第二项', marks: [], align: 'justify' },
  { id: `${longBlockId}a`, type: 'image', mediaAssetId: 'media', alt: '插图', caption: '' },
  { id: `${longBlockId}b`, type: 'divider' },
]
const normalizedBlockIds = normalizeArticleBlockIds(blockIdFixtures, () => 'generated')
const normalizedIds = normalizedBlockIds.map(block => block.id)
const serializedBlockIds = JSON.parse(serializeArticleBody({ format: 'l12-blocks', version: 1, blocks: blockIdFixtures })).blocks.map(block => block.id)
contracts.push([
  normalizedBlockIds.map(block => block.type).join('|') === 'paragraph|h2|h3|quote|bulletList|orderedList|image|divider'
    && normalizedIds.every(id => id.trim() && id.length <= 80)
    && new Set(normalizedIds).size === normalizedIds.length
    && normalizedIds.includes('generated') && normalizedIds.includes('generated-2') && normalizedIds.includes('generated-3')
    && serializedBlockIds.every(id => id.trim() && id.length <= 80)
    && new Set(serializedBlockIds).size === serializedBlockIds.length
    && articleBlockModel.includes('normalizeArticleBlockIds(document.blocks)')
    && articleDocumentEditor.includes('normalizeArticleBlockIds(blocks.slice(0, 200))')
    && articleDocumentEditor.includes('element.dataset.blockId = block.id'),
  '文章正文每次序列化必须统一修复所有块类型的空白、超长和重复标识，生成过程不得再次碰撞，并将规范化标识回写连续编辑画布',
])

// Verify the original archive separately from the player bundle.
const archivedUpdates = read('./fixtures/legacy-update-entries.txt')
contracts.push([
  archivedUpdates.includes("title: '卡牌效果'")
    && archivedUpdates.includes("title: '对局与房间'")
    && archivedUpdates.includes("title: '排位与维护'")
    && archivedUpdates.includes("title: '界面与设置'")
    && ['陵墓构造体', '栖木猎鹰', '荷鲁斯', '信仰狂热者', '兰斯洛特', '月读', '托勒密十三世', '海伦', '黄金圣甲虫', '梅林']
      .every(cardName => archivedUpdates.includes(cardName))
    && shell.includes('entry.sections')
    && shell.includes('class="update-section"'),
  '更新日志必须按卡牌效果、对局房间、排位维护及界面设置分组，并点名本批完成的卡效结果',
])

contracts.push([
  archivedUpdates.includes("title: '卡牌结算、账号治理、对战界面与长局稳定性更新'")
    && archivedUpdates.includes("version: 'eac1ec9'")
    && archivedUpdates.includes("title: '操作响应与连接稳定性'")
    && archivedUpdates.includes("title: '快照、观战与回放'")
    && archivedUpdates.includes('稳定请求标识')
    && archivedUpdates.includes('增量对局快照')
    && archivedUpdates.includes('最近128条'),
  '正式发布的玩家更新日志必须明确说明操作隔离、重连幂等、增量快照及近期日志上限',
])

const latestReleaseEntry = archivedUpdates.slice(
  archivedUpdates.indexOf("date: '2026-09-25'"),
  archivedUpdates.indexOf("date: '2026-09-22'"),
)
const productionBaselineEntry = archivedUpdates.slice(
  archivedUpdates.indexOf("date: '2026-09-22'"),
  archivedUpdates.indexOf("date: '2026-09-14'"),
)
const currentReleaseEntry = archivedUpdates.slice(
  archivedUpdates.indexOf("date: '2026-09-14'"),
  archivedUpdates.indexOf("date: '2026-09-13'"),
)
const previousReleaseEntry = archivedUpdates.slice(
  archivedUpdates.indexOf("date: '2026-09-13'"),
  archivedUpdates.indexOf("date: '2026-09-10'"),
)
const migratedReleaseEntry = archivedUpdates.slice(
  archivedUpdates.indexOf("date: '2026-09-10'"),
  archivedUpdates.indexOf("date: '2026-09-09'"),
)
const internalReleaseTerms = ['后台', '管理员', '审计', '存储维护', '处置', '处罚']
contracts.push([
  latestReleaseEntry.includes("version: '97cc764b9a567449489e6a26cc819859766beb90'")
    && latestReleaseEntry.includes("title: '移动端与自适应布局'")
    && latestReleaseEntry.includes("title: '对战操作与玩家信息'")
    && latestReleaseEntry.includes("title: '牌库编辑器与我的牌库'")
    && latestReleaseEntry.includes("title: '公开牌库与构筑内容'")
    && latestReleaseEntry.includes("title: '异画、画廊与获得提示'")
    && latestReleaseEntry.includes("title: '排位、战绩与称号'")
    && latestReleaseEntry.includes("title: '对局记录与回放'")
    && latestReleaseEntry.includes("title: '天灾与持续规则'")
    && latestReleaseEntry.includes("title: '开场、衍生卡与状态'")
    && latestReleaseEntry.includes("title: '发动、目标与位置'")
    && latestReleaseEntry.includes("title: '实际分支与公开信息'")
    && latestReleaseEntry.includes("title: '页面体验与连接稳定性'")
    && ['实际可用画面比例', '当前天灾值', '确认抵挡／不抵挡', '确认支援／不支援',
      '复制牌库码', '未公开牌库不会生成无效二维码', '右侧图鉴同源详情栏', 'Profile 头像',
      '获得异画！', '主宰战绩', '导入本地 JSON', '天灾造成的伤害、弃置、位移、加入手牌',
      '风暴乱象', '众神之乡', '哮天犬·稚', '阿尔忒弥斯', '任意主神', '彼界 阿瓦隆',
      '太阳城阵营效果', '晋升登场', '主动休整', '雷神之锤', '黄金圣甲虫', '防御部署',
      '天下布武', '议和谈判', '后选择的效果先结算']
      .every(detail => latestReleaseEntry.includes(detail))
    && !['全卡池的发动声明', '统一使用同一生命周期', '墨子、拉美西斯', '佣兵部队、绝对防御'].some(detail => latestReleaseEntry.includes(detail))
    && internalReleaseTerms.every(term => !latestReleaseEntry.includes(term)),
  '最新玩家更新日志必须覆盖本期自适应布局、对战操作、牌库社区、异画、排位、回放、卡效和连接变化，并排除后台和内部治理内容',
])
contracts.push([
  shell.includes("import { generatedPlayerReleaseHistory } from './generatedPlayerRelease'")
    && shell.includes('const updateEntries = generatedPlayerReleaseHistory.slice(0, 10)')
    && shell.includes('v-for="entry in updateEntries" :key="entry.date"')
    && !shell.includes('legacyUpdateEntries')
    && !shell.includes('entry.version')
    // Development uses the local ledger, while production verification
    // injects the generated release object before this contract runs.  Check
    // the stable typed assignment instead of requiring the placeholder value.
    && generatedPlayerRelease.includes('GeneratedPlayerReleaseEntry | null =')
    && generatedPlayerRelease.includes('generatedPlayerReleaseHistory: GeneratedPlayerReleaseEntry[]')
    && releaseLedgerScript.includes('正式发布区间存在未登记的玩家相关源码')
    && releaseLedgerScript.includes('forbiddenPlayerTerms'),
  '正式更新日志必须由结构化账本按线上版本区间注入，缺失登记和内部说明必须在发布前失败',
])
contracts.push([
  productionBaselineEntry.includes("version: 'fd0d602eee5baef29adcae07b42e45b1ae274b36'")
    && productionBaselineEntry.includes("title: '移动端横屏与对局操作'")
    && productionBaselineEntry.includes("title: '天灾与卡面呈现'")
    && productionBaselineEntry.includes("title: '卡牌效果与结算'")
    && productionBaselineEntry.includes("title: '规则中心与卡牌收藏'")
    && productionBaselineEntry.includes("title: '反击、试炼与战斗限制'")
    && productionBaselineEntry.includes("title: '账号、战绩、回放与个人页面'")
    && productionBaselineEntry.includes("title: '排位战绩与数据一致性'")
    && productionBaselineEntry.includes("title: '历史排位结果'")
    && internalReleaseTerms.every(term => !productionBaselineEntry.includes(term)),
  '上一正式版本的玩家更新日志必须保持其真实版本号和完整内容，不能随新发布漂移',
])
contracts.push([
  currentReleaseEntry.includes("version: '815771d6d204651076a9db77bc68b0dad52d276a'")
    && currentReleaseEntry.includes("title: '移动端对战页面'")
    && currentReleaseEntry.includes("title: '登场费用、牌库顶与持续效果'")
    && currentReleaseEntry.includes("title: '士气、符文与主动装备'")
    && currentReleaseEntry.includes("title: '军团主动、位移与时点'")
    && currentReleaseEntry.includes("title: '公开触发与发动取消'")
    && currentReleaseEntry.includes("title: '阵亡与击杀触发'")
    && currentReleaseEntry.includes("title: '多对象与连续结算'")
    && ['嬴政', '天照', '孙悟空', '山河社稷图', '普罗米修斯', '特勒马科斯', '野外扎营', '花魁的馈赠',
      '阿麦金', '西芙', '安卡神碑', '神剑格拉墨', '黄泉之门', '八尺琼勾玉', '匠神锻造炉',
      '莫瑞甘', '阿尔忒弥斯', '奈芙蒂斯', '服部半藏', '银臂努阿达', '无眠之夜', '荷鲁斯',
      '腐秽大地', '驱魔道士陆瑛', '安德华拉诺特', '玛格丽特', '圣杯', '安格斯·麦·奥格',
      '月读', '爱丽丝', '黑胡子蒂奇', '传奇的拉格纳', '奥拉夫二世', '雷神之锤', '赫拉克勒斯',
      '洛基', '孙武', '阿尔维达', '忒修斯', '尼托克丽丝', '血斧艾瑞克', '陵墓圣武士',
      '坂本龙马', '亚瑟王', '无名的渗透者', '墨子', '贝奥武夫', '布伦希尔德', '哈特谢普苏特',
      '井伊直虎', '埃涅阿斯', '金发哈拉尔', '圣女贞德', '吉原的花魁', '英灵殿', '土方岁三']
      .every(cardName => currentReleaseEntry.includes(cardName))
    && ['同时按可用宽度和高度等比缩放并居中', '完整收进一屏', '取消整次发动', '最多1张',
      '直接规则动作', '一次响应内的连续结算', '已结算、被无效、已跳过、未完成和已放弃',
      '重连、回放、日志和卡牌动效会保持同一实际结果']
      .every(detail => currentReleaseEntry.includes(detail))
    && internalReleaseTerms.every(term => !currentReleaseEntry.includes(term)),
  '当前玩家更新日志必须覆盖上一正式版本后的移动端一屏适配和全部玩家可见卡效批次，并排除后台和内部治理内容',
])
contracts.push([
  previousReleaseEntry.includes("version: '086f6f796d52bd7eefa09217da8e8bffe9e74e57'")
    && previousReleaseEntry.includes("title: '页面与对战操作'")
    && previousReleaseEntry.includes("title: '主动效果与费用判定'")
    && previousReleaseEntry.includes("title: '打出费用与响应判定'")
    && previousReleaseEntry.includes("title: '结算结果与响应顺序'")
    && previousReleaseEntry.includes("title: '反击战术与多段效果'")
    && previousReleaseEntry.includes("title: '对象重验与连续结算'")
    && previousReleaseEntry.includes("title: '跨回合与主动状态'")
    && previousReleaseEntry.includes("title: '诸神巅能力结算'")
    && previousReleaseEntry.includes("title: '登场对象、操作提示与卡图'")
    && previousReleaseEntry.includes("title: '排位结果与申诉'")
    && ['须佐之男', '山河社稷图', '草薙剑', '奥尔加', '众神之乡', '安卡神碑',
      '传奇的拉格纳', '无情者哈拉尔', '血斧艾瑞克', '齐格鲁德', '卡纽特大帝',
      '莫德雷德', '伊西斯', '步行者罗洛', '槲寄生符咒', '落穴陷阱', '孙悟空',
      '土方岁三', '阿麦金', '万物统御之戒', '自然馈赠', '杨戬专属', '哪吒专属']
      .every(cardName => previousReleaseEntry.includes(cardName))
    && ['主宰效果免耗', '傲慢之罪', '选择完成前不会先扣费', '冒号只分隔该能力自己的费用与效果',
      '再让登场费用-1', '之后才让军团离开手牌', '实际成为场上军团后', '消耗3符文把费用减至0',
      '一次选择最多2个对象', '职介和试炼值不属于特征', '通用特征会随持有者改为当前阵营特征', '最低显示为0',
      '真正结算后再播放对应分支', '发动声明不会重复播放', '重连和回放后仍保持一致']
      .every(detail => previousReleaseEntry.includes(detail))
    && ['白起', '绝对防御', '拼死反抗', '摄政皇权', '暗度陈仓', '不朽之礼', '切腹仪式',
      '神妙行军', '地主的胁迫', '乾坤·阴', '特洛伊木马', '雷神索尔', '探寻天空之城',
      '克利奥帕特拉七世', '希波吕忒', '神农鼎', '诸神巅', '嬴政', '天照', '梅林']
      .every(cardName => previousReleaseEntry.includes(cardName))
    && ['已结算、被无效、已跳过、未完成、已放弃', '声明时已经支付的费用不会返还',
      '后段可以分别显示已结算、未完成、已跳过或已放弃', '先弃置再抽牌',
      '多次伤害分配会逐个重新核对对象', '孙悟空》更新主卡图']
      .every(detail => previousReleaseEntry.includes(detail))
    && ['历史异常对局被确认无效时', '保护后续正常结算', '当前七曜值、定级进度和隐藏分保持不变']
      .every(detail => previousReleaseEntry.includes(detail))
    && internalReleaseTerms.every(term => !previousReleaseEntry.includes(term)),
  '上一期玩家更新日志必须固定到对应正式版本，继续覆盖主动效果、费用边界、支付取消与场上响应修改',
])
contracts.push([
  migratedReleaseEntry.includes("version: '5c2c7d0a7771f7d87af22c456f2b73795953c05a'")
    && migratedReleaseEntry.includes("title: '卡牌效果与对战规则'")
    && migratedReleaseEntry.includes("title: '对战页面与恢复'")
    && migratedReleaseEntry.includes("title: '牌库、排行与大厅'")
    && ['雷神之锤', '梅杰德', '孙悟空', '安格斯·麦·奥格']
      .every(cardName => migratedReleaseEntry.includes(cardName))
    && internalReleaseTerms.every(term => !migratedReleaseEntry.includes(term)),
  '误发到资讯的5c2c7d0版本必须迁回原更新日志弹框，并只保留玩家可感知内容',
])

const titleRules = read('../src/l12/site/RankedMasterTitleRulesModal.vue')
const friendNotifications = read('../src/l12/site/FriendRequestNotifications.vue')
const setupDecisionClock = read('../src/l12/game/SetupDecisionClock.vue')
const catalogDetails = read('../src/l12/CatalogCardDetails.vue')
contracts.push(
  [platform.includes('mustChangeUsername?: boolean')
    && platform.includes("'/api/auth/change-username'")
    && router.includes("reason: 'username-change-required'")
    && profilePage.includes('class="username-change-gate"')
    && profilePage.includes('aria-modal="true"')
    && profilePage.includes('2–11 个可见字符')
    && profilePage.includes('退出账号') && profilePage.includes('确认修改')
    && adminPage.includes('待修改用户名'),
    '违禁或超长存量用户名必须脱敏并在不可关闭的界面中完成改名，完成前阻断其他账号功能'],
  [rankings.includes('>最强称号规则</button>') && profilePage.includes('>最强称号规则</button>')
    && profilePage.includes('class="title-manager-heading"')
    && profilePage.includes('.title-manager-heading{display:flex;grid-column:1/-1;align-items:center;justify-content:space-between;gap:10px}')
    && profilePage.includes('.title-manager-heading button{flex:0 0 auto;margin-left:auto}')
    && rankings.includes('class="ranking-search"') && titleRules.includes('近30日') && titleRules.includes('40场')
    && titleRules.includes('20场') && titleRules.includes('10名') && titleRules.includes('UTC+8')
    && titleRules.includes('15场') && titleRules.includes('镜像局'),
    '排行榜和称号管理必须提供同一完整最强称号说明，搜索框独立收窄'],
  [sandboxPicker.includes('CatalogCardDetails') && sandboxPicker.includes('max-width:760px')
    && catalogDetails.includes('CardDetailContent') && !catalogDetails.includes('cardTypeLabel'),
    'GM选牌必须保留横卡自然方向、可查看详情且窄桌面筛选不越界'],
  [app.includes('FriendRequestNotifications') && friendNotifications.includes("resolve('block')")
    && friendNotifications.includes("resolve('reject')") && friendNotifications.includes("resolve('accept')")
    && app.includes('useRealtimeNotifications()') && !friendNotifications.includes('playL12FriendRequestSound') && friendNotifications.includes('expected !== generation'),
    '全局好友申请必须具备提示音、通过拒绝屏蔽及账号代次隔离'],
  [platform.includes('interface RankedTimeControlConfig') && platform.includes('DEFAULT_RANKED_TIME_CONTROL')
    && seasonConfigurationEditor.includes('data-ui-contract="ranked-time-control-config"')
    && seasonConfigurationEditor.includes('disasterDecisionSeconds') && seasonConfigurationEditor.includes('mulliganDecisionSeconds')
    && setupDecisionClock.includes("['DisasterPreparation', 'Mulligan'].includes(props.phase)")
    && setupDecisionClock.includes('operationRemainingMs') && setupDecisionClock.includes('receivedAtMs')
    && prompt.includes("isDisasterChoice.value || prompt.value?.kind === 'disaster-reveal'")
    && prompt.includes("['disaster-ban', 'disaster-pick', 'disaster-reveal'].includes(waitingPrompt.value?.kind ?? '')")
    && prompt.includes(':phase="game.phase"') && playerTurnClock.includes("props.phase")
    && gameActions.includes('sideOf(game, game.firstPlayer) === sideOf(game, me.playerIndex)')
    && gameActions.includes('l12State.rankedClock?.operationLimitMs')
    && !setupDecisionClock.includes('60_000') && !playerTurnClock.includes('60_000')
    && lobby.includes('ranked.config.timeControl.disasterDecisionSeconds')
    && lobby.includes('超时保留原手牌') && !lobby.includes('总操作时间25分钟'),
    '排位调度与天灾步骤必须读取服务端冻结时限，后台可配置且玩家规则说明同步，不得硬编码一分钟'],
  [playerMat.includes('inheritAttrs: false') && playerMat.includes('v-bind="$attrs"')
    && board.includes('--l12-board-copy') && board.includes('--l12-board-meta') && board.includes('--l12-board-micro') && board.includes('flex-wrap:wrap'),
    '多根PlayerMat必须显式向场面根节点传递外框样式，缩放后的正文、辅助与微标签层级不得破坏布局'],
  [hasSharedBattleCardDetails(boardComponent)
    && board.includes('class="grand-panel card-inspector archive-detail"')
    && board.includes('class="archive-detail mobile-card-detail-body"')
    && !board.includes('class="inspector-effect') && !board.includes('class="mobile-inspector-effect')
    && cardDetailContent.includes('<template v-if="showCatalogOnly">'),
    '桌面、移动端对战与回放的选中卡牌必须直接复用图鉴详情组件，并统一隐藏收录产品和刊物记录，不得保留平行旧模板'],
  [visualLayoutCheck.includes("throw new Error('Hand leaves viewport at '")
    && visualLayoutCheck.includes("throw new Error('Utility dock leaves viewport at '"),
    '16:9棋盘缩放必须为手牌扇面和左下工具保留绘制边界，视觉验收须阻止二者离开视口'],
  [battleLogViewModel.includes("'turn-start'") && battleLogViewModel.includes("'prompt-resolved'") && battleLogViewModel.includes('PLAYER_LOG_HIDDEN_TYPES')
    && battleLog.includes('emit(') && battleDock.includes('L12Settings') === false
    && board.includes('BattleUtilityDock'),
    '对局日志保留回合分组并隐藏选择流程噪声，选中卡牌下方的独立工具坞通过现有设置入口工作'],
  [battleDock.includes('grid-template-columns:repeat(3,1fr)')
    && battleDock.includes('title="设置" aria-label="打开对局设置"')
    && battleDock.includes('title="好友与聊天" aria-label="打开好友功能"')
    && battleDock.includes('title="对局工具" aria-label="打开对局工具"')
    && battleDock.includes('<SocialPopover ') && battleDock.includes(':teleport-target="landscapeTeleportTarget()"')
    && battleDock.includes('layer="battle"') && socialPopover.includes('aria-modal="false"')
    && socialPopover.includes('data-l12-social-popover') && socialPopover.includes('battle-social-popover')
    && socialPopover.includes('2147483641') && battleDock.includes('friendApi.block(accountId)')
    && battleDock.includes('输入所出现的Bug给对方申请平局')
    && battleDock.includes('governance.value?.canRequestDraw') && battleDock.includes('governance.value?.drawUnavailableReason')
    && battleDock.includes('drawRequest.value?.viewerCanRespond') && battleDock.includes('每局双方合计仅限一次') && battleDock.includes('接受或拒绝后均不能再申请')
    && !battleDock.includes("l12-open-bug-feedback") && !battleDock.includes('Bug反馈') && settingsModal.includes('反馈 Bug'),
    '选中卡牌下方工具坞必须是连续三等宽纯图标入口，并复用设置、好友与好友屏蔽能力；反馈只从共享设置进入'],
  [matchGovernance.includes("type: 'requestMatchDraw'")
    && matchGovernance.includes("type: 'resolveMatchDraw'")
    && matchGovernance.includes("type: 'reportOpponent'")
    && matchGovernance.includes('/api/admin/match-governance/draw-requests')
    && matchGovernance.includes('/api/admin/match-governance/player-reports')
    && adminMatchGovernance.includes('平局申请与玩家举报独立于普通 Bug')
    && adminSections.includes("permissions: ['admin.match-governance.read']") && router.includes('AdminMatchGovernancePanel.vue')
    && gamePage.includes("event.type === 'game-draw'")
    && gamePage.includes('gameOverTitle(game, l12State.spectating, Boolean(agreedDraw))')
    && battleLogViewModel.includes("if (game.winner == null) return agreedDraw ? '平局' : '对局无效'"),
    '平局申请和玩家举报必须使用独立治理协议、后台与RBAC；同意平局不得沿用无效局文案'],
  [responsiveTypeCheck.includes('{ width: 1920, height: 1080 }') && responsiveTypeCheck.includes('{ width: 1440, height: 810 }')
    && responsiveTypeCheck.includes('{ width: 1280, height: 720 }') && responsiveTypeCheck.includes('{ width: 760, height: 900 }')
    && responsiveTypeCheck.includes('{ width: 390, height: 844 }') && responsiveTypeCheck.includes('[data-card-detail-context="builder"] .archive-effect .l12-effect-body')
    && responsiveTypeCheck.includes('selected-card effect prose must wrap without horizontal overflow'),
    '响应式字号专项必须覆盖三档16:9桌面、760与390窄宽，并实际选中卡牌验证正文和标签而非只检查空详情'],
  [mobileViewportStyle.includes('.board-viewport.compact-viewport')
    && mobileViewportStyle.includes('overflow: hidden !important')
    && mobileViewportStyle.includes('transform-origin: center')
    && mobileViewportCheck.includes('{width:375,height:667,mobile:true,rotated:true}')
    && mobileViewportCheck.includes('{width:740,height:360,mobile:true,rotated:false}')
    && mobileViewportCheck.includes('{width:1366,height:768,mobile:false,rotated:false}')
    && mobileViewportCheck.includes("assert.equal(result.overflowY,'hidden')")
    && mobileViewportCheck.includes('result.stage.bottom<=result.board.bottom+1'),
    '移动端自动横屏与实际横屏必须同时按宽高完整缩放棋盘，禁止恢复最低缩放或双轴滚动，并覆盖短屏边界'],
  [paymentSelection.includes("filter(id => id !== 'skip' && id !== 'cancel')")
    && paymentSelection.includes('function cancelResourcePayment()')
    && board.includes('@cancel="cancelResourcePayment"')
    && board.includes('resourceSelectionPrompt.validChoices.includes(\'cancel\')')
    && board.includes("promptChoiceText(resourceSelectionPrompt, 'cancel', resourceSelectionPrompt.data?.cancel ?? '取消打出')")
    && prompt.includes("'decline', 'cancel'")
    && prompt.includes("id === 'cancel' && p.data?.allowCancel === 'true'"),
    '打出前支付取消必须复用既有支付控制条与Prompt底部次级按钮，且取消值不得混入资源或卡牌选择'],
  [adminAlternateArts.includes("const workspace = ref<'regular' | 'gallery' | 'rights'>(usesSharedGallery ? 'rights' : 'gallery')")
    && adminAlternateArts.includes('v-else class="workspace-tabs"')
    && adminAlternateArts.includes(':href="sharedGalleryAdminPath" target="_blank" rel="noopener noreferrer"')
    && adminAlternateArts.includes('下方权益与派发仅属于测试服')
    && adminAlternateArts.includes('常规卡画廊资料') && adminAlternateArts.includes('异画 / 联动卡')
    && adminAlternateArts.includes('adminApi.searchAlternateArts')
    && adminAlternateArts.includes('adminApi.searchRegularGalleryCards')
    && adminAlternateArts.includes('adminApi.saveRegularGalleryCardMetadata')
    && adminAlternateArts.includes('adminApi.saveRegularGalleryCardImage')
    && adminAlternateArts.includes('adminApi.saveGalleryProductFilterVisibility')
    && adminAlternateArts.includes('停用或隐藏筛选不会删除卡片归属')
    && adminAlternateArts.includes('adminApi.saveAlternateArtProduct(draft)')
    && adminAlternateArts.includes('managedProductForm')
    && adminAlternateArts.includes('saveProductOrder(item)')
    && adminAlternateArts.includes('showCardDetails(art)')
    && ['name', 'artCode', 'baseCard'].every(key => adminAlternateArts.includes(`registryFilters.${key}`))
    && adminAlternateArts.includes('pageSize: registry.value.pageSize')
    && adminAlternateArts.includes('void searchRegistry(1)')
    && adminAlternateArts.includes('@submit.prevent="searchRegistry(1)"')
    && !adminAlternateArts.slice(adminAlternateArts.indexOf('async function load()'),
      adminAlternateArts.indexOf('async function loadRights()')).includes('adminApi.alternateArts()'),
    '正式画廊保留常规卡、异画/联动卡及权益分页页签；测试共用正式资料管理入口且只保留本地权益'],
  [shell.includes('alternateArtApi.notifications()')
    && shell.includes('alternateArtApi.acknowledgeNotification')
    && shell.includes('<h2 id="alternate-art-notification-title">获得异画！</h2>')
    && !shell.includes('<h2 id="alternate-art-notification-title">获得异画使用权</h2>')
    && shell.includes('恭喜你获得〈{{ currentAlternateArtNotification.displayName }} {{ currentAlternateArtNotification.artCode }}〉')
    && shell.includes('v-if="currentAlternateArtNotification.reason.trim()"')
    && !shell.includes('对应原画：{{ currentAlternateArtNotification.baseCardName')
    && !shell.includes('可在牌库编辑器中选用')
    && !shell.includes('NEW ALTERNATE ART')
    && profilePage.includes('<h2>我的异画</h2>') && profilePage.includes('获得时间：')
    && !profilePage.includes('<h2>数据与工具</h2>'),
    '异画到账弹框只能显示固定标题、卡名编号与非空管理员原因；不得追加权益、原画、编辑器或英文说明'],
  [adminAlternateArts.includes('AdminAccountPicker')
    && adminAlternateArts.includes('v-model="grantForm.accountId"')
    && !adminAlternateArts.includes('grantForm.username')
    && platform.includes('alternateArtId: string; accountId: string; sourceKind: AlternateArtGrant')
    && alternateArtStore.includes('string AccountId, string SourceKind')
    && alternateArtStore.includes('row.Id == accountId && !row.Deleted')
    && adminMatches.includes('AdminAccountPicker')
    && adminIntegrity.includes('AdminAccountPicker')
    && adminAlternateArts.includes('v-model="eventAccountId"')
    && adminAlternateArts.includes('eventAccounts')
    && !adminAlternateArts.includes('eventUsernames')
    && platform.includes('dispatchAlternateArtEvent: (ruleId: string, accountIds: string[])')
    && alternateArtStore.includes('IReadOnlyList<string> AccountIds')
    && adminAccountPicker.includes("adminApi.accountsPage({ page: 1, pageSize: PAGE_SIZE, search, deleted: false })")
    && adminAccountPicker.includes("adminApi.accountsPage({ page: 1, pageSize: PAGE_SIZE, search, deleted: true })")
    && !adminAccountPicker.includes("adminApi.accounts()")
    && adminAccountPicker.includes('const PAGE_SIZE = 20')
    && adminAccountPicker.includes('watch(accessScope')
    && adminAccountPicker.includes("{ flush: 'sync' }")
    && adminAccountPicker.includes('requestGeneration')
    && adminAccountPicker.includes('scheduleSearch()')
    && adminAccountPicker.includes("hasPermission('admin.accounts.read')")
    && adminAccountPicker.includes('useId')
    && adminAccountPicker.includes(':aria-controls="listboxId"')
    && adminAccountPicker.includes('role="combobox"')
    && adminAccountPicker.includes('role="listbox"')
    && adminAccountPicker.includes("event.key === 'ArrowDown'")
    && adminAccountPicker.includes("event.key === 'Enter'")
    && adminAccountPicker.includes('account.disabled || account.deleted')
    && adminAccountPicker.includes('platformState.account?.id'),
    '后台玩家目标必须复用同一账号模糊候选，以唯一玩家ID提交，并覆盖权限、键盘、账号切换与禁用/删除状态'],
  [deckEditor.includes('alternateArtCopies') && deckEditor.includes('addAppearance(entry)')
    && deckEditor.includes('removeAppearance(entry)') && deckEditor.includes('原画与异画合计最多')
    && deckEditor.includes("entry.art?.artCode || entry.card.number"),
    '牌库编辑器必须把已拥有异画与原画平行展示，以同一规则卡编号共享数量上限并保存逐副本卡图'],
)

// 方案 §7 客户端埋点：采样率、会话上限、单条体积、上报方式与服务端「纯内存不落库」必须可查。
const clientPerfModule = read('../src/l12/perf/clientPerf.ts')
const clientPerfNet = read('../src/l12/net.ts')
const clientPerfMain = read('../src/main.ts')
const clientPerfServer = read('../../服务端WebSocket/TwelveLegions/L12WebSocketServer.cs')
const experience = read('../../服务端WebSocket/TwelveLegions/L12ExperienceMetrics.cs')
const clientPerfServerMetrics = read('../../服务端WebSocket/TwelveLegions/L12PerformanceMetrics.cs')
contracts.push(
  [clientPerfModule.includes('CLIENT_PERF_SAMPLE_DENOMINATOR = 10')
    && clientPerfModule.includes('CLIENT_PERF_SESSION_CAP = 200')
    && clientPerfModule.includes('CLIENT_PERF_MAX_BODY_BYTES = 512')
    && clientPerfModule.includes("navigator.sendBeacon(CLIENT_PERF_ENDPOINT")
    && clientPerfModule.includes("readFlag('localStorage', 'l12-perf-off')")
    && clientPerfModule.includes('CLIENT_PERF_LONG_FRAME_MS = 50')
    && !clientPerfModule.includes('localStorage.setItem(\'l12-perf-off\''),
    '客户端性能采样必须保持 1/10 抽样、单会话 200 条上限、512 字节单条上限、sendBeacon 上报与一键关闭开关'],
  [clientPerfNet.includes("from './perf/clientPerf'")
    && clientPerfNet.includes('noteClientMessageParsed(performance.now() - parseStartedAt)')
    && clientPerfNet.includes('queueMicrotask(() => noteClientMessageHandled(perfStartedAt, encodedMessage.length))')
    && clientPerfNet.includes('function armPendingActionNotice() {\n  notePendingLockStart()')
    && clientPerfNet.includes('clearPendingActionNotice()\n  notePendingLockEnd(result, received)')
    && clientPerfNet.includes("notePendingLockEnd('cancelled')")
    && clientPerfNet.includes("notePendingLockEnd('reconnect')")
    && clientPerfNet.includes("completePendingAction(message.requestId, perfStartedAt, 'rejected')")
    && clientPerfMain.includes('initClientPerf()')
    && clientPerfMain.includes('markClientReady()'),
    '消息解析、处理总耗时与首屏里程碑必须挂到真实的 socket 消息与启动路径上，不能只存在于模块里'],
  [clientPerfServer.includes('_app.MapPost("/api/perf/client"')
    && clientPerfServer.includes('L12PerformanceMetrics.ClientSampleMaxBytes')
    && clientPerfServer.includes('Environment.GetEnvironmentVariable("L12_CLIENT_PERF_LOG") == "0"')
    && clientPerfServerMetrics.includes('internal const int ClientSampleMaxBytes = 512')
    && experience.includes('ClientSampleMinimumIntervalSeconds = 10')
    && experience.includes('Interlocked.CompareExchange(ref slot, now, previous)')
    && clientPerfServer.includes('metrics.Receive(buffer.AsMemory(0, read), source?.GetHashCode()')
    && clientPerfServer.includes('L12ExperienceMetrics.Current.Snapshot()')
    && !clientPerfServerMetrics.includes('performance.client')
    && !clientPerfServer.slice(clientPerfServer.indexOf('_app.MapPost("/api/perf/client"'),
      clientPerfServer.indexOf('_app.MapGet("/api/matches"')).includes('_platform'),
    '客户端样本入口必须保留 512 字节上限、10 秒来源节流、可关开关，并且不得触碰平台存储（否则等于把主因喂得更大）'],
)

const failures = contracts.filter(([ok]) => !ok).map(([, message]) => message)
if (failures.length) {
  console.error(`UI 契约检查失败：\n- ${failures.join('\n- ')}`)
  process.exit(1)
}

// 已声明效果的公开目标必须可见：对方决定是否响应时，已选定对象是已知信息（用户裁定 2026-12-11）。
contracts.push([
  [boardSource.includes('declaredPublicTargetIds')
    && boardSource.includes(':public-target-ids="declaredPublicTargetIds"')
    && playerMat.includes('publicTargetIds?: string[]')
    && playerMat.includes("'declared-target': publicTargetIds?.includes(")
    && playerMat.includes('.formation-slot.declared-target{'), '已声明效果的目标必须在场面高亮（含对方视角），不允许只存在于等待文案'],
])

await import('./test-platform-alternate-art-contracts.mjs')
await import('./test-gallery-product-order-20261030.mjs')
await import('./test-gallery-card-information-20261030.mjs')
console.log(`UI 契约检查通过（${contracts.length} 项）`)
