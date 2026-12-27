import { computed, reactive } from 'vue'
import { disconnect, l12State, type BugClientConnectionDiagnostic } from './net'
import type { SavedL12Deck } from './decks'
import type { RecordedCommand } from './replayModel'
import type { AlternateArt, AlternateArtSearchPage, AlternateArtGrantNotification, AlternateArtProduct, AlternateArtProductMergeResult, AlternateArtRarity, GalleryPresentationCatalog, AlternateArtRankedParticipantDispatchPreview, AlternateArtGrant, AlternateArtGrantSearchPage, AlternateArtAwardRule } from './platformAlternateArtContracts'
export type { AlternateArt, AlternateArtSearchPage, AlternateArtGrantNotification, AlternateArtProduct, AlternateArtProductMergeResult, AlternateArtRarity, GalleryPresentationCatalog, AlternateArtRankedParticipantDispatchPreview, AlternateArtGrant, AlternateArtGrantSearchPage, AlternateArtAwardRule } from './platformAlternateArtContracts'
import type { SiteContentKind, SiteMediaKind, SiteMediaPolicy, SiteMedia, SiteMediaSearch, SiteCategory, Article, ArticleSummary, ArticleRevision, ArticleDraft, ModianImportPreview, ModianImportBatchResult, SiteHomePayload, SiteHomeSummaryPayload } from './platformSiteContentContracts'
export type { SiteContentKind, SiteMediaKind, SiteMediaPolicy, SiteMedia, SiteMediaSearch, SiteMediaEmbed, SiteCategory, ArticleStatus, Article, ArticleSummary, ArticleRevision, ArticleDraft, ModianImportState, ModianImportPreviewItem, ModianImportPreview, ModianImportItemResult, ModianImportBatchResult, SiteHomePayload, SiteHomeSummaryPayload } from './platformSiteContentContracts'
import { deploymentStorageKey, endpointHttpBase, usesSharedGallery } from './deploymentBase'
import { createRequestCoordinator, RequestDeadlineError } from './platformRequestReliability'
import { chatResource } from './chatResource'
import { deckCoverHeadersForOrigin } from './deckCover'
import { optionalLocalStorage as localStorage, persistLoginStorage, clearLoginStorage } from './browserStorage'

export interface PlatformAccount {
  id: string; username: string; role: string; createdAt: string; publicHistory: boolean; permissions?: string[]
  permissionVersion?: number; disabled?: boolean; disabledAt?: string; disabledReason?: string
  mustChangePassword?: boolean; mustChangeUsername?: boolean; deleted?: boolean; deletedAt?: string; emailMasked?: string; emailVerified?: boolean
  audioPreferences?: { musicEnabled: boolean; musicVolume: number; sfxEnabled: boolean; sfxVolume: number; cardSize: 'auto'|'small'|'medium'|'large'; animation: 'off'|'fast'|'standard'; mobileLayout: 'auto'|'on'|'off'; fontSize?: 'standard'|'large'|'extra-large' }
  // 赛事资质状态：none / pending / approved / rejected；管理员角色自带，不看该字段。
  tournamentEligibilityStatus?: string
  directorGranted?: boolean // 独立授予，管理员身份和本人主办赛事另行判断
  organizerOfTournament?: boolean // 仅后台账号查询返回
}
export interface RoleCommandResult { accountId: string; role: 'player' | 'admin'; changed: boolean }
export interface AdminAccountFilters {
  role?: 'admin' | 'player'
  qualification?: 'tournament' | 'director' | 'organizer'
  source?: 'admin' | 'granted' | 'organizer'
  status?: 'active' | 'disabled'
  permission?: string
}
export interface AdminAccountListPosition { id: string; page: number; search: string; extra: boolean; filters: AdminAccountFilters }
export interface AdminAccountPage { items: PlatformAccount[]; permissionKeys: string[]; page: number; pageSize: number; total: number; activeCount: number; deletedCount: number }
export interface AccountStatusOperation { applied: boolean; account: PlatformAccount; revokedSessions: number; alreadyApplied: boolean }
export interface AccountRankedRestriction {
  accountId: string; restrictionUntil?: string | null; reason?: string | null; setAt?: string | null
  setByAccountId?: string | null; clearedAt?: string | null; effectiveRestrictionUntil?: string | null; version: number
}
export interface AccountRankedRestrictionCommand { reason: string; expectedVersion: number; idempotencyKey: string }
export interface AccountRankedRestrictionOperation { applied: boolean; restriction: AccountRankedRestriction; alreadyApplied: boolean }
export interface PlatformSession {
  id: string; createdAt: string; expiresAt: string; current: boolean; authStrength: string; permissionVersion: number
}
export interface UsernameChangeRequest {
  id: string; accountId: string; currentUsername: string; requestedUsername: string; reason: string
  status: 'pending' | 'approved' | 'rejected'; reviewedByUsername?: string; reviewNote?: string; createdAt: string; reviewedAt?: string
}
export interface UsernameChangeStatus { freeRenameAvailable: boolean; freeRenameUsed: number; latestRequest?: UsernameChangeRequest }
export interface PlayerStatLine { games: number; wins: number; losses: number; draws: number; firstGames: number; firstWins: number; secondGames: number; secondWins: number }
export interface PlayerMasterStatistics { masterId: string; masterName: string; overall: PlayerStatLine; ranked: PlayerStatLine }
export type PlayerStatisticsRange = '7d' | '30d' | 'season'
export interface PlayerStatistics {
  decks?: Array<PlayerMasterStatistics & { name: string }>
  overall: PlayerStatLine; ranked: PlayerStatLine; masters: PlayerMasterStatistics[]; updatedAt?: string
  range: PlayerStatisticsRange; fromUtc?: string; untilUtc: string; seasonId?: string
}
export interface FriendHistoryMatch {
  startedUtc: string; endedUtc: string; opponentName: string; masterName: string; opponentMasterName: string
  modeId: string; result: 'win' | 'loss' | 'draw'
}
export interface FriendHistory {
  accountId: string; username: string; statistics: PlayerStatistics; recentMatches: FriendHistoryMatch[]; recentLimit: number
}
export interface SessionRevocation { sessionId?: string; revokedCount: number; alreadyRevoked: boolean }
export interface AdminPasswordReset { applied: boolean; account: PlatformAccount; revokedSessions: number; temporaryPassword?: string | null }
export interface AccountDeletion {
  applied: boolean; account: PlatformAccount; revokedSessions: number; removedPrivateRecords: number; cleanedMatchRecords?: number
}
export interface PlatformFriend {
  accountId: string; username: string; status: 'none' | 'pending' | 'accepted' | 'blocked'
  direction: 'none' | 'incoming' | 'outgoing'; createdAt: string; online?: boolean
}
export interface PlatformPresence {
  onlineCount?: number | null
  accountId: string; username: string; online: boolean
  activity: 'idle' | 'inRoom' | 'playing' | 'spectating'; roomCode?: string
  canInvite: boolean; canSpectate: boolean; actionReason?: string
  friendStatus: 'self' | 'none' | 'pending' | 'accepted'; friendDirection: 'none' | 'incoming' | 'outgoing'
}
export interface FriendOverview {
  friends: PlatformFriend[]; requests: PlatformFriend[]; blocked: PlatformFriend[]
}
export interface PublishedDeck {
  id: string; publicCode?: string; ownerId: string; author: string; deck: SavedL12Deck; views: number; likes: number; copies: number; liked: boolean
  createdAt: string; updatedAt: string; seasonCompliant?: boolean; seasonComplianceReason?: string; official?: boolean
  details?: PublicDeckDetails
}
export interface PublicDeckGuide {
  buildIdea: string; opening: string; keyCards: string; commonSequence: string; substitutions: string
}
export interface PublicDeckMatchup {
  opponentMasterId: string; notes: string; keyCards: string; suggestedSwaps: string
}
export interface PublicDeckVersionChange {
  section: 'master' | 'main' | 'morale' | 'special'; cardId: string; previousQuantity: number; currentQuantity: number
}
export interface PublicDeckVersion {
  version: number; name: string; deck: SavedL12Deck; createdAt: string; changes: PublicDeckVersionChange[]
}
export interface PublicDeckVersionStatistic {
  version: number; masterId: string; opponentMasterId: string
  games: number; wins: number; losses: number; draws: number; winRate: number
}
export interface PublicDeckMatchStatistics {
  from: string; to: string; recentDays: number; games: number; sampleStatus: 'empty' | 'insufficient' | 'available'; groups: PublicDeckVersionStatistic[]
}
export interface PublicDeckDetails {
  guide: PublicDeckGuide; matchups: PublicDeckMatchup[]; contentRevision: number; contentUpdatedAt?: string
  versions: PublicDeckVersion[]; matchStatistics: PublicDeckMatchStatistics
  matchBindingStatus: string; matchBindingMessage: string
}
export interface BugReport {
  id: string; reporterName: string; title: string; description: string; page: string; roomCode?: string; matchId?: string
  version: string; clientVersion?: string; serverVersion?: string; engineVersion?: string
  status: string; priority: string; assignee?: string; adminNotes?: string; history: BugAudit[]; createdAt: string; updatedAt: string
  diagnostic?: BugRuntimeDiagnostic; clientDiagnostic?: BugClientConnectionDiagnostic
  connectionDiagnostic?: BugConnectionClaimDiagnostic
  fixCommit?: string; regressionTest?: string; deployedVersion?: string; verifiedBy?: string; verifiedAt?: string; duplicateOf?: string
  closureDisposition?: 'fixed_verified' | 'duplicate' | 'rejected' | 'data_corrected_verified'
}
export interface AdminBugPage { items: BugReport[]; page: number; pageSize: number; total: number; platformVersion: number }
export interface BugRuntimeDiagnostic {
  capturedAt: string; matchId?: string; roomCode?: string; phase?: string; round?: number; turnSerial?: number
  activePlayer?: number; revision?: number; commandSequence?: number; stack: string[]; prompts: string[]; recentEventTypes: string[]
}
export interface BugConnectionClaimDiagnostic {
  capturedAt: string; decision: string; connectionGeneration: number; previousConnectionGeneration?: number
  roomCode?: string; matchId?: string; recoveryRevision?: number; rejectionReason?: string
}
export interface BugAudit { id: string; actorName: string; action: string; fromValue?: string; toValue?: string; comment?: string; createdAt: string }
export interface EffectAtomDescriptor {
  kind: string; category: string; label: string; description: string; runtimeExecutable: boolean; kernelContract: string
}
export interface EffectAtom {
  atomId: string; kind: string; label: string; order: number; parameters: Record<string, string>; runtimeExecutable: boolean; source: string; stage: string
}
export interface EffectPresentationScene {
  sceneId: string; cardId: string; abilityId: string; trigger: string; defaultText: string
  overrideText?: string; effectiveText: string; overridden: boolean; eventType: string; label: string
  flow?: string | null; segmentIndex?: number | null; segmentCount?: number | null; branchLabel?: string | null
  requiredChoices?: Record<string, string> | null
  allowedPlaceholders?: string[]; placeholders: string[]
}
export interface AtomicAbility {
  abilityId: string; cardId: string; sequence: number; text: string; trigger: string; atoms: EffectAtom[]
  costText?: string | null; resolutionText: string
  migrationStatus: string; hasLegacyFallback: boolean; mappingSource: string; confidence: number; executionModel: string
  reviewStatus: 'unreviewed' | 'human-assisted' | 'confirmed' | 'rejected'; reviewSource: string
  presentations?: EffectPresentationScene[]
}
export interface AtomicCardEffect {
  cardId: string; name: string; product: string; faction: string; cardType: string; isCounterTactic: boolean; imageUrl?: string; effectText: string
  abilities: AtomicAbility[]; migrationStatus: string; atomCount: number; executableAtomCount: number; legacyAtomCount: number; atomKinds: string[]
  reviewStatus: 'unreviewed' | 'human-assisted' | 'confirmed' | 'rejected'; reviewSource: string
}
export interface AtomicCoverage {
  totalCards: number; cardsWithText: number; totalAbilities: number; totalAtoms: number; declarativeReadyAbilities: number
  verifiedAbilities: number; legacyBackedAbilities: number; byStatus: Record<string, number>; byAtomKind: Record<string, number>
}
export interface AtomicEffectPage { items: AtomicCardEffect[]; total: number; page: number; pageSize: number; coverage: AtomicCoverage }
export interface EffectWorkbenchErrata {
  id: string; previousText: string; correctedText: string; reason: string; effectiveVersion: string; products: string[]
}
export interface EffectWorkbenchAbilityDraft {
  abilityId: string; structureHash: string; trigger: string; optional: boolean; costText: string; resolutionText: string
  responseBoundary: string; targetSummary: string; branchSummary: string
}
export interface EffectWorkbenchSceneDraft { sceneId: string; text: string; styleId: string; publicLevel: string }
export interface EffectWorkbenchDraft {
  effectText: string; baseProduct: string; includedProducts: string[]; effectiveScope: string
  styleId: string; publicLevel: string; errata: EffectWorkbenchErrata[]
  abilities: EffectWorkbenchAbilityDraft[]; scenes: EffectWorkbenchSceneDraft[]
}
export interface EffectWorkbenchValidation {
  valid: boolean; requiresDevelopment: boolean; errors: string[]; warnings: string[]
}
export interface EffectWorkbenchPreview {
  channel: string; label: string; text: string; publicLevel: string; styleId: string
}
export interface EffectPresentationStyle {
  id: string; name: string; description: string; applicableScenes: string; legendTitle: string; legendBody: string
  legendTone: string; desktopPreview: string; mobilePreview: string
}
export interface EffectWorkbenchVersion {
  id: string; version: number; status: string; publishedBy: string; publishedAt: string; reason: string; sourceStructureHash: string
}
export interface EffectWorkbenchView {
  cardId: string; cardName: string; version: number; status: string; sourceStructureHash: string
  draft: EffectWorkbenchDraft; validation: EffectWorkbenchValidation; previews: EffectWorkbenchPreview[]
  updatedBy?: string; updatedAt?: string; reviewedBy?: string; reviewedAt?: string; publishedVersionId?: string
  history: EffectWorkbenchVersion[]
}
export interface ContentEntry { key: string; draftValue: string; publishedValue: string; status: 'draft' | 'published'; updatedBy?: string; updatedAt?: string; publishedBy?: string; publishedAt?: string; version: number; publishedVersionId?: string; rollbackVersionId?: string }
export interface EffectReview { cardId: string; abilityId?: string; status: 'unreviewed' | 'human-assisted' | 'confirmed' | 'rejected'; note: string; reviewer: string; updatedAt: string }
export interface AdminAudit {
  id: string; actorId: string; actorName: string; category: string; action: string; target: string; fromValue?: string; toValue?: string; comment?: string; createdAt: string
  correlationId?: string; outcome?: string; permission?: string; reason?: string; commandId?: string; idempotencyKey?: string; dryRun?: boolean; expectedVersion?: number
}
export interface AdminMatchPlayerSummary {
  accountId?: string | null; displayName: string; masterId?: string; deckName: string
  result: 'win' | 'loss' | 'draw' | 'invalid' | 'pending' | string
}
export interface AdminMatchSummary {
  matchId: string; modeId: string; status: 'completed' | 'ongoing' | 'invalid' | string
  players: AdminMatchPlayerSummary[]; startedUtc: string; endedUtc?: string | null
  durationSeconds?: number | null; commandCount: number; error?: string | null
  finalRound?: number | null; outcomeReason?: string | null
}
export interface AdminMatchPage {
  items: AdminMatchSummary[]; total: number; nextCursor?: string | null
}
export interface AdminMatchDeckCard { cardId: string; quantity: number; section: 'master' | 'main' | 'morale' | 'special' | string }
export interface AdminMatchParticipant extends AdminMatchPlayerSummary {
  playerIndex: number; masterName?: string; deckCards: AdminMatchDeckCard[]; deckSnapshotCoverage?: string
}
export interface AdminMatchCardFact {
  kind: string; commandSequence: number; revision: number; occurredUtc: string
  playerIndex?: number | null; accountId?: string | null; cardId?: string | null; cardInstanceId?: string | null
  relatedCardId?: string | null; relatedInstanceId?: string | null; sourceZone?: string | null; destinationZone?: string | null
  round?: number | null; phase?: string | null; amount?: number | null; coverage: string; metadata?: Record<string, unknown>
}
export interface AdminAnalyticsCoverage {
  schemaVersion: number; supportedKinds: string[]; exactFacts: number; inferredFacts: number; partialFacts: number
  exactDeckSnapshots: number; inferredDeckSnapshots: number; privateDuringActiveMatch: boolean
  metrics: AdminAnalyticsMetricCoverage[]; limitations: string[]
}
export interface ServerStorageVolume { id: string; label: string; totalBytes: number; usedBytes: number; freeBytes: number }
export interface ServerStorageCategory { id: string; label: string; bytes: number; state: 'ok' | 'missing' | 'denied' | 'timeout'; volumeId: string | null }
export interface ServerStorageTrendPoint { observedAt: string; workingSetBytes: number; volumeUsedPercent: Record<string, number> }
export interface ServerStorageStatus { observedAt: string; workingSetBytes: number; volumes: ServerStorageVolume[]; categories: ServerStorageCategory[]; health: 'healthy'|'warning'|'critical'|'unknown'; conclusion: string; impact: string; recommendedAction: string; thresholds: { warningPercent: number; criticalPercent: number; source: string }; trend: ServerStorageTrendPoint[]; trendScope: 'current-process'; trendDescription: string; sampleState: 'complete'|'partial'|'unavailable'; unavailableSourceCount: number; cachedFrom: string; stale?: boolean }
export interface AdminAnalyticsMetricCoverage {
  metric: string; unit: string; eligibleSamples: number; observedSamples: number
  exactFacts: number; inferredFacts: number; partialFacts: number
}
export interface AdminAnalyticsConfidenceInterval { low: number; high: number }
export interface AdminMatchDetail {
  summary: AdminMatchSummary; participants: AdminMatchParticipant[]
  replay: RecordedCommand[]; cardFacts: AdminMatchCardFact[]
  coverage: AdminAnalyticsCoverage
  disasterSetup?: AdminDisasterSetupSummary | null
}
export interface AdminDisasterSetupSummary {
  coverage: string; status: string; mode?: string | null; firstPlayer?: number | null; publicCardId?: string | null
  effectVersion?: string | null
  composition: Array<{ cardId: string; source: string; ownerIndex?: number | null }>
  decisions: Array<{ step: number; action: string; actorIndex: number; initiative?: string | null
    candidateCardIds: string[]; chosenCardId?: string | null; origin?: string | null
    offeredSequence: number; resolvedSequence?: number | null }>
}
export interface AdminDisasterAnalyticsReport {
  coverage: { participantSamples: number; distinctMatches: number; usableSamples: number; usableMatches: number
    unknownSamples: number; incompleteSamples: number; notApplicableSamples: number }
  items: Array<{ cardId: string; initiative: string; action: string; step: number; origin: string
    opportunities: number; selections: number; selectedWins: number; distinctMatches: number; selectedMatches: number
    selectionRate?: number | null; selectedWinRate?: number | null }>
  pools: Array<{ id: string; mode: string; cardIds: string[] }>
  selectedMasterId?: string | null; mode?: string | null; poolId?: string | null; origin?: string | null
  minimumWinRateSamples: number; poolsTruncated?: boolean; privatePickGroupsHidden?: boolean
}
export interface AdminReplayPage {
  items: RecordedCommand[]; nextCursor?: string; limit: number; pageBytes: number; totalCommands: number; totalBytes: number
}
export interface AdminCardAnalyticsItem {
  cardId: string; sampleSize: number; eligibleSampleSize: number; includedMatches: number; averageQuantity: number; inclusionRate: number; wins: number; winRate: number
  winRateConfidence: AdminAnalyticsConfidenceInterval; baselineWinRate?: number | null; baselineWinRateConfidence?: AdminAnalyticsConfidenceInterval | null
  handCoverageSamples: number; unknownHandSamples: number; notStartedSamples: number
  exactDrawCoverageSamples: number; gihSamples: number; gihWins: number; gihWinRate?: number | null; gihWinRateConfidence?: AdminAnalyticsConfidenceInterval | null
  gnsSamples: number; gnsWins: number; gnsWinRate?: number | null; gnsWinRateConfidence?: AdminAnalyticsConfidenceInterval | null
  inHandWinRateDelta?: number | null; inHandWinRateDeltaConfidence?: AdminAnalyticsConfidenceInterval | null
  winRateDelta?: number | null; winRateDeltaConfidence?: AdminAnalyticsConfidenceInterval | null; drawnMatches: number; playedMatches: number
  drawnSamples: number; playedSamples: number; activatedSamples: number; settledSamples: number
  resolvedSamples: number; negatedSamples: number; fizzledSamples: number
  activatedCount: number; resolvedCount: number; negatedCount: number; fizzledCount: number
  coverage: AdminAnalyticsCoverage
  sampleStructure?: AdminAnalyticsSampleStructure | null
  comparison?: AdminAnalyticsStratifiedComparison | null
  usage?: { metrics: AdminAnalyticsUsageMetric[] } | null
  // false 表示这一行没读事实表：事实计数恒为 0 但那是"未加载"，不是"从未发生"。
  factsLoaded?: boolean
}
export interface AdminAnalyticsUsageMetric {
  metric: string; observedParticipantSamples: number; eventCount: number
  exactFacts: number; inferredFacts: number; partialFacts: number
  eligibleSamples?: number | null; coverageStatus: string
  // Per carrying seat, in order of precedence. No per-event denominator is implied.
  participantCoverage?: { exact: number; partialOrInferredOnly: number; unknown: number } | null
}
export interface AdminAnalyticsUncertainty {
  status: string; method: string; low?: number | null; high?: number | null; reason?: string | null
}
export interface AdminAnalyticsSampleStructure {
  participantSamples: number; distinctMatches: number; distinctPlayers: number
  knownPlayerSamples: number; anonymousPlayerSamples: number
  maximumPlayerContribution: number; maximumPlayerContributionRate: number
  dependencyStatus: string; uncertainty: AdminAnalyticsUncertainty
}
export interface AdminAnalyticsStratifiedComparison {
  carriedSamples: number; comparisonSamples: number; insufficientStrata: number; excludedIncludedSamples: number
  winRate?: number | null; delta?: number | null; weighting: string
  uncertainty?: AdminAnalyticsUncertainty | null
}
export interface AdminVersionSpan {
  matches: number; samples: number; versions: number; firstUtc?: string | null; lastUtc?: string | null
}
export interface AdminVersionScope {
  appliedEffectVersion?: string | null
  environment: AdminVersionSpan
  carrying?: AdminVersionSpan | null
  groups: Array<{ effectVersion: string; matches: number; samples: number; firstUtc: string; lastUtc: string
    seasonId?: string | null; rulesVersion?: string | null }>
}
export interface AdminAnalyticsOutcomes {
  visible: number; draws: number; invalid: number; unfinished: number; insufficient: number
  eligible: number; selected: number; interrupted: number; selectedInterrupted: number
  reasons: Record<string, number>; excluded: string
  beforeSamples: number; beforeWins: number; afterSamples: number; afterWins: number
}
export interface AdminCardAnalyticsPage {
  items: AdminCardAnalyticsItem[]; total: number; nextCursor?: string | null
  page?: number; pageSize?: number
  summary?: { versionScope?: AdminVersionScope | null; outcomes?: AdminAnalyticsOutcomes | null; eligibleMatches?: number; sampleSize?: number; baselineWinRate?: number | null; minimumSampleSize?: number; statisticalUnit?: string; coverage?: AdminMatchDetail['coverage'] }
}
export interface AdminCardAnalyticsBreakdown {
  dimension: string; value: string; sampleSize: number; eligibleSampleSize: number; includedMatches?: number; wins: number; winRate: number
  winRateConfidence: AdminAnalyticsConfidenceInterval; baselineWinRate?: number | null; baselineWinRateConfidence?: AdminAnalyticsConfidenceInterval | null
  winRateDelta?: number | null; winRateDeltaConfidence?: AdminAnalyticsConfidenceInterval | null
}
export interface AdminHandSources {
  openingDirect: number; openingDraw: number; exchanged: number; redrawn: number
  drawn: number; searched: number; returned: number; generated: number
}
export interface AdminCardAnalyticsDetail {
  outcomes?: AdminAnalyticsOutcomes | null
  versionScope?: AdminVersionScope | null
  handSources?: AdminHandSources | null
  summary: AdminCardAnalyticsItem; breakdowns: AdminCardAnalyticsBreakdown[]
  quantityDistribution: Array<{ quantity: number; sampleSize: number; wins: number; winRate: number }>
  turnDistribution: Array<{ turn: number; firstDrawSamples: number; firstPlaySamples: number }>
  matchups: Array<{ masterId: string; opponentMasterId: string; sampleSize: number; eligibleSampleSize: number; wins: number; winRate: number; winRateConfidence: AdminAnalyticsConfidenceInterval; baselineWinRate?: number | null; baselineWinRateConfidence?: AdminAnalyticsConfidenceInterval | null; winRateDelta?: number | null; winRateDeltaConfidence?: AdminAnalyticsConfidenceInterval | null }>
  recentMatches: AdminMatchSummary[]; coverage: AdminAnalyticsCoverage
  // "insufficient-sample"：卡在该作用域内存在，但样本低于门槛；数值为真，切片列表按约定为空。
  reason?: string | null
}
export interface AdminMasterAnalyticsItem {
  masterId: string; participantSamples: number; distinctMatches: number; distinctDecks: number
  usageRate: number; deckShare: number; wins: number; winRate: number; winRateConfidence: AdminAnalyticsConfidenceInterval
  averageDurationSeconds: number; firstSamples: number; firstWinRate?: number | null
  secondSamples: number; secondWinRate?: number | null
  distinctPlayers?: number; knownPlayerSamples?: number; topPlayerSamples?: number
}
export interface EnvironmentSummary {
  matches: number; samples: number; knownPlayerSamples: number; distinctPlayers: number
  firstSamples: number; firstWins: number; secondSamples: number; secondWins: number
  timedMatches: number; averageSeconds?: number | null; activeDays: number; identifiedMasters: number
}
export interface AdminMasterAnalyticsReport {
  environment?: EnvironmentSummary | null
  outcomes?: AdminAnalyticsOutcomes | null
  versionScope?: AdminVersionScope | null
  items: AdminMasterAnalyticsItem[]
  matchups: Array<{ masterId: string; opponentMasterId: string; samples: number; wins: number; winRate?: number | null
    firstSamples?: number | null; firstWins?: number | null; secondSamples?: number | null; secondWins?: number | null }>
  trend: Array<{ date: string; samples: number; wins: number; winRate: number }>
  selectedMasterId?: string | null
  popularDecks: Array<{ signature: string; samples: number; wins: number; winRate: number; cards: Array<{ cardId: string; quantity: number; section: string }> }>
  cards?: AdminCardAnalyticsPage | null
  disasters?: AdminDisasterAnalyticsReport | null
}
export interface AdminParticipationCounts {
  matches: number
  entries?: number | null
  accounts?: number | null
  activeAccounts?: number | null
  activeEntries?: number | null
}
export interface AdminGlobalAnalyticsDay {
  participation?: { total: AdminParticipationCounts; ranked: AdminParticipationCounts; tournament: AdminParticipationCounts } | null
  date: string; dailyActiveUsers: number; weeklyActiveUsers: number; monthlyActiveUsers: number
  dailyMatches: number; weeklyMatches: number; monthlyMatches: number; averageOnline: number
  peakOnline: number; peakOnlineAt?: string | null; newUsers: number; returningUsers: number; pageViews: number; uniqueVisitors?: number | null
  matchParticipants?: number | null; newRegisteredUsers?: number; sampleMinutes?: number
}
export interface AdminRetentionDay {
  date: string; cohort: number
  nextDayRetained: number | null; nextDayRate: number | null
  day7Retained: number | null; day7Rate: number | null
}
export interface AdminGlobalAnalyticsReport {
  fromDate: string; toDate: string; days: AdminGlobalAnalyticsDay[]
  pageViews: Array<{ key?: string; name?: string; path?: string; views: number; uniqueVisitors?: number | null }>
  retention?: AdminRetentionDay[]
  registrationRetention?: AdminRetentionDay[]
  retentionThrough?: string | null
  pageViewScopeNote?: string
  pageVisitMethod?: string | null
  timeZone?: 'UTC'
}
export interface AdminCommand {
  id: string; idempotencyKey?: string; type: string; actorId: string; actorName: string; requestedAt: string
  scope: string; reason?: string; dryRun: boolean; expectedVersion?: number; risk: string; status: string
  permission: string; payload: unknown; result?: unknown; resultCode?: string; resultMessage?: string
  resultStatusCode?: number; failureReason?: string; correlationId: string; resourceVersion: number; updatedAt: string
}
export interface AdminApproval {
  commandId: string; requesterId: string; requesterName: string; requestedAt: string; status: string
  reviewerId?: string; reviewerName?: string; decision?: string; reason?: string; reviewedAt?: string
}
export interface MfaCapability {
  credentialProtectionAvailable: boolean; enrollmentEnabled: boolean; mode: string
  secretsPersisted: boolean; requirement: string
}
export interface SecurityAlert { code: string; severity: 'critical' | 'warning' | string; count: number; message: string }
export interface SecurityStatus {
  platformVersion: number; activeApprovers: number; secondApproverReady: boolean
  offlineBootstrapEnabled: boolean; offlineBootstrapCredentialConfigured: boolean; offlineBootstrapUsed: boolean
  disabledAccounts: number; activeLoginLocks: number; pendingApprovals: number; oldestPendingApprovalAt?: string
  highRiskAuditAvailable: boolean; auditRetentionDays: number; auditArchiveSegments: number
  lastAuditArchiveAt?: string; mfa: MfaCapability; alerts: SecurityAlert[]
}
export interface OperationsSeasonConfig { id: string; name: string; status: string; startsAt?: string; endsAt?: string }
export interface OperationsDisasterPoolConfig { cardIds: string[]; annihilationLocked: boolean }
export interface OperationsCardRestriction { cardId: string; maxCopies: number; reason?: string; masterId?: string; excludedMasterIds?: string[] }
export interface OperationsMatchMode { id: string; name: string; enabled: boolean }
export interface OperationsMaintenanceConfig { enabled: boolean; message: string; startsAt?: string; endsAt?: string; advanceBroadcastHours: number; expectedDurationHours: number }
export interface OperationsAnnouncementConfig { id: string; content: string; enabled: boolean; sortOrder: number; startsAt?: string; endsAt?: string }
export interface OperationsDefaultRoomConfig {
  matchModeId: string
  spectating: 'public' | 'friends' | 'disabled'
  handVisibility: 'request' | 'public'
  disasterMode: 'all' | 'random' | 'season' | 'none'
}
export interface OperationsConfigPayload {
  season: OperationsSeasonConfig
  disasterPool: OperationsDisasterPoolConfig
  cardRestrictions: OperationsCardRestriction[]
  defaultPresetDeckIds: string[]
  matchModes: OperationsMatchMode[]
  defaultRoomConfig: OperationsDefaultRoomConfig
  featureFlags: Record<string, boolean>
  maintenance: OperationsMaintenanceConfig
  announcements: OperationsAnnouncementConfig[]
}
export interface EffectiveOperationsPolicy {
  version: number
  season: OperationsSeasonConfig
  disasterCardIds: string[]
  matchModes: OperationsMatchMode[]
  defaultRoomConfig: OperationsDefaultRoomConfig
  seasonDisasterModeAvailable: boolean
  rankedCardRestrictions?: OperationsCardRestriction[]
  cardRestrictions: OperationsCardRestriction[]
  defaultPresetDeckIds: string[]
  maintenance: { enabled: boolean; active: boolean; entryBlocked: boolean; status: 'open'|'upcoming'|'maintenance'; message: string; broadcastMessage: string; startsAt?: string; endsAt?: string; advanceBroadcastHours: number; expectedDurationHours: number; immediateActive?: boolean; immediateStartedAt?: string; immediateExpectedDurationHours?: number }
  announcements: Array<{ id: string; content: string; sortOrder: number; startsAt?: string; endsAt?: string }>
}
export interface RankedTierConfig { name: string; minimum: number; baseDelta: number; winStreakCap: number; lossProtectionCap: number; ratingGapCap: number; streakTerminationReward: number; color: string; icon: string }
export interface RankedTierGradientConfig { name: string; minimum: number; baseDelta: number; winStreakCap: number; lossProtectionCap: number; ratingGapCap: number; streakTerminationReward: number }
export interface RankedPendingGradientConfig { afterSeasonId: string; tiers: RankedTierGradientConfig[] }
export interface RankedFactionConfig { id: 'order' | 'chaos' | 'fate'; name: string; color: string; icon: string; firstTitle: string; topFiveTitle: string; tiers: RankedTierConfig[] }
export interface RankedMasterTitleConfig { masterId: string; masterName: string; title: string }
export interface RankedTimeControlConfig {
  totalTimeSeconds: number
  operationTimeSeconds: number
  reconnectGraceSeconds: number
  disasterDecisionSeconds: number
  mulliganDecisionSeconds: number
}
export const DEFAULT_RANKED_TIME_CONTROL: RankedTimeControlConfig = {
  totalTimeSeconds: 1500,
  operationTimeSeconds: 240,
  reconnectGraceSeconds: 240,
  disasterDecisionSeconds: 60,
  mulliganDecisionSeconds: 60,
}
export interface RankedBroadcastConfig {
  displaySeconds: number
  lobbyDelaySeconds: number
  intervalSeconds: number
  winStreakThreshold: number
  streakEndedThreshold: number
  minimumTierIndex: number
  winStreakEnabled: boolean
  streakEndedEnabled: boolean
  highestTierEnabled: boolean
  factionTitleEnabled: boolean
  masterTitleEnabled: boolean
}
export const DEFAULT_RANKED_BROADCAST_CONFIG: RankedBroadcastConfig = {
  displaySeconds: 16,
  lobbyDelaySeconds: 3,
  intervalSeconds: 15,
  winStreakThreshold: 5,
  streakEndedThreshold: 5,
  minimumTierIndex: 0,
  winStreakEnabled: true,
  streakEndedEnabled: true,
  highestTierEnabled: true,
  factionTitleEnabled: true,
  masterTitleEnabled: true,
}
export interface RankedConfig { placementMatches: number; placementMaximum: number; broadcastEnabled: boolean; factions: RankedFactionConfig[]; masterTitles: RankedMasterTitleConfig[]; timeControl: RankedTimeControlConfig; broadcast: RankedBroadcastConfig; pendingGradient?: RankedPendingGradientConfig }
export function normalizeRankedConfig(config: Omit<RankedConfig, 'timeControl'|'broadcast'> & { timeControl?: Partial<RankedTimeControlConfig>; broadcast?: Partial<RankedBroadcastConfig> }): RankedConfig {
  return { ...config,
    timeControl: { ...DEFAULT_RANKED_TIME_CONTROL, ...(config.timeControl ?? {}) },
    broadcast: { ...DEFAULT_RANKED_BROADCAST_CONFIG, ...(config.broadcast ?? {}) },
  }
}
export interface RankedProfile { accountId: string; username: string; seasonId: string; faction?: string; sevenValue: number; displayValue: string; placementPlayed: number; placementWins: number; placed: boolean; wins: number; losses: number; winStreak: number; lossStreak: number; tier: string; tierIndex: number; factionRank: number; title?: string; titles: string[]; rankLabel: string; placementTitle?: string; selectedMasterTitle?: string; masterTitles: string[] }
export interface RankedProfileHistory {
  seasonId: string; seasonName: string; seasonMonth?: string | null; faction: string; sevenValue: number; displayValue: string
  placementPlayed: number; placementWins: number; wins: number; losses: number; winStreak: number
  archivedAt: string; tier: string; winRate?: number | null; factionTitle?: string
  masterTitles: string[]; titles: string[]; factionRank?: number | null; overallRank?: number | null
  placed?: boolean | null; placementRequired?: number | null; rankLabel?: string | null
}
export interface SeasonSummaryNotification {
  id: string; seasonId: string; seasonName: string; faction: string; placed: boolean
  rankLabel: string; factionRank?: number | null; overallRank?: number | null
  sevenValue: number; displayValue: string; wins: number; losses: number; winRate?: number | null
  factionTitle?: string; masterTitles: string[]; titles: string[]; availableAt: string
}
export interface RankedSeasonHonorWinner { username: string; faction: string }
export interface RankedSeasonHonorHistory { seasonName: string; title: string; winners: RankedSeasonHonorWinner[]; masterId?: string | null }
export interface RankedSeasonFactionFinalValue { faction: string; value: number; displayValue: string }
export interface RankedSeasonFactionTotalsHistory { seasonName: string; factions: RankedSeasonFactionFinalValue[] }
export interface RankedSeasonHistory { honors: RankedSeasonHonorHistory[]; factionTotals: RankedSeasonFactionTotalsHistory[]; latestSeasonName?: string | null }
export interface RankedOverview { profile: RankedProfile; factionTotals: Record<string, number>; config: RankedConfig; history: RankedProfileHistory[] }
export interface RankedSettlementComponent { kind: string; label: string; value: number }
export interface RankedSettlement { matchId: string; accountId: string; faction: string; won: boolean; placement: boolean; placementPlayed: number; placementRequired: number; before: number; after: number; delta: number; tierBefore: string; tierAfter: string; components: RankedSettlementComponent[]; settledAt: string; rewardStatus?: 'applied' | 'held' | 'released' | 'voided'; effectiveDelta?: number; pendingDelta?: number }
export interface RankedBroadcast { id: string; matchId: string; eventType: string; message: string; createdAt: string }
export interface RankedBroadcastClaim { broadcast: RankedBroadcast; claimToken: string; leaseExpiresAt: string }
export interface RankedLeaderboardEntry { rank: number; username: string; faction: string; sevenValue: number; displayValue: string; tier: string; title?: string; titles: string[]; wins: number; losses: number; winStreak: number; intervalSevenDelta?: number | null; intervalSevenIncomplete?: boolean }
export interface RankedMasterChampion { masterId: string; masterName: string; username: string; title: string; sevenValue: number; displayValue: string; games: number; wins: number }
export interface RankedAnalyticsSummary { matches: number; placedPlayers: number; activeMasters: number; updatedAt?: string }
export interface RankedMasterStats {
  rank: number; masterId: string; masterName: string; strongestPlayer?: string; title?: string
  games: number; wins: number; losses: number; winRate: number; usageRate: number
  firstGames: number; firstWins: number; firstWinRate: number; secondGames: number; secondWins: number; secondWinRate: number
}
export interface RankedMatchupStats {
  masterId: string; opponentMasterId: string; games: number; wins: number; winRate: number
  firstGames: number; firstWins: number; secondGames: number; secondWins: number
}
export interface RankedAnalytics {
  range: '7d' | '30d' | 'season'; summary: RankedAnalyticsSummary; masters: RankedMasterStats[]; matchups: RankedMatchupStats[]
  fromUtc?: string | null; untilUtc?: string | null; seasonId?: string | null; seasonName?: string | null
}
export interface PublicDeckCounterResult {
  id: string; publicCode: string; views: number; likes: number; copies: number
  viewerLiked: boolean; canEdit: boolean
}
export interface PublicDeckSummary {
  id: string; source: 'public' | 'official'; name: string; masterId: string; masterName: string; faction: string; author: string
  publicCode: string | null; publicationVersion: number | null; createdAt: string | null; updatedAt: string | null
  counts: { main: number; uncountedMain: number; morale: number; special: number; bench: number }
  /** Absent only when reading a summary produced by an older server. */
  coverCardIds?: string[]
  legal: boolean; legalityReason: string | null; environment: { status: string; value: '1.0' | '2.0' | '2.5' | null; reason: string | null }
  views: number; likes: number; copies: number; viewerLiked: boolean; canEdit: boolean; readToken: string | null
}
export interface PublicDeckSummaryQuery {
  source?: 'all' | 'public' | 'official'; page?: number; pageSize?: number; keyword?: string; masterId?: string; faction?: string
  legal?: boolean; environment?: '1.0' | '2.0' | '2.5'; cardId?: string; updatedAfter?: string
  sort?: 'trend' | 'copies' | 'likes' | 'views' | 'latest' | 'name'
}
export interface PublicDeckSummaryPage {
  items: PublicDeckSummary[]; total: number; page: number; pageSize: number; generation: string; catalogVersion: string; policyVersion: number
  sourceAvailability: { public: 'available' | 'disabled'; official: 'available' }
  facets: { sources: Array<{ value: string; count: number }>; masters: Array<{ value: string; count: number }>
    factions: Array<{ value: string; count: number }>; environments: Array<{ value: string; count: number }>
    cards: Array<{ value: string; count: number }>; legal: number; illegal: number }
}
export interface OwnPublicDeckReference { id: string; publicCode: string; publicationVersion: number; ownerId: string }
export interface OwnPublicDeckReferences { status: 'available'; items: OwnPublicDeckReference[] }
export interface PublicDeckReadGeneration {
  id: string; publicCode: string; readToken: string; catalogVersion: string; policyVersion: number
}
export interface PublicDeckCurrentRead {
  summary: PublicDeckSummary; version: number; deck: SavedL12Deck; guide: PublicDeckGuide; matchups: PublicDeckMatchup[]
  contentRevision: number; contentUpdatedAt: string | null; readToken: string; catalogVersion: string; policyVersion: number
}
export interface PublicDeckVersionMetadata {
  version: number; name: string; masterId: string; createdAt: string
  counts: PublicDeckSummary['counts']; legal: boolean; legalityReason: string | null
  environment: PublicDeckSummary['environment']; changes: PublicDeckVersionChange[]
}
export interface PublicDeckVersionPage extends PublicDeckReadGeneration {
  items: PublicDeckVersionMetadata[]; total: number; page: number; pageSize: number; canEdit: boolean
}
export interface PublicDeckVersionRead extends PublicDeckReadGeneration {
  metadata: PublicDeckVersionMetadata; deck: SavedL12Deck; canEdit: boolean
}
export interface PublicDeckContentCurrent extends PublicDeckReadGeneration {
  guide: PublicDeckGuide; matchups: PublicDeckMatchup[]; contentRevision: number
  contentUpdatedAt: string | null; canEdit: true
}
export interface PublicDeckStatisticsPage extends PublicDeckReadGeneration {
  from: string; to: string; recentDays: number; games: number
  sampleStatus: 'available' | 'insufficient' | 'empty'; groups: PublicDeckVersionStatistic[]
  total: number; page: number; pageSize: number
}
export interface RankedIntegritySignal { code: string; label: string }
export interface RankedIntegrityAudit {
  id: string; matchId: string; seasonId: string
  firstAccountId: string; firstPlayer: string; secondAccountId: string; secondPlayer: string
  winner?: number | null; durationMs: number; meaningfulCommandCount: number; conclusionKind: string
  networkLinked: boolean; networkCorrelationId?: string | null; signals: RankedIntegritySignal[]
  browserLinked: boolean; browserCorrelationId?: string | null; finalRound: number
  reviewRecommended: boolean; effectiveDisposition: 'unreviewed' | 'review' | 'normal' | 'insufficient' | 'system-error' | 'confirmed' | string
  enforcement: 'none' | string; createdAt: string
}
export interface OperationsConfigView {
  version: number; versionId: string; config: OperationsConfigPayload; updatedBy: string; updatedAt: string
  immediateMaintenance?: { enabled: boolean; expectedDurationHours: number; startedAt?: string }
  sectionRevisions?: Record<string, number>
  fieldRevisions?: Record<string, number>
}
export interface OperationsConfigVersion {
  id: string; version: number; action: string; config: OperationsConfigPayload
  actorId: string; actorName: string; reason: string; createdAt: string
  section?: OperationsConfigSection; sectionRevision?: number; changedFields?: string[]
}
export interface OperationsConfigPreview {
  valid: boolean; currentVersion: number; nextVersion: number; normalized: OperationsConfigPayload
  changes: string[]; warnings: string[]
}
export interface OperationsConfigOperation {
  applied: boolean; current: OperationsConfigView; historyEntry: OperationsConfigVersion; changes: string[]
}
export type OperationsConfigSection = 'room' | 'features' | 'announcements' | 'maintenance'
export interface OperationsSectionPayload {
  defaultRoomConfig?: OperationsDefaultRoomConfig
  matchModes?: OperationsMatchMode[]
  featureFlags?: Record<string, boolean>
  maintenance?: OperationsMaintenanceConfig
  announcements?: OperationsAnnouncementConfig[]
}
export interface OperationsSectionView {
  section: OperationsConfigSection
  revision: number
  operationsVersion: number
  versionId: string
  config: OperationsSectionPayload
  fieldRevisions: Record<string, number>
  updatedBy: string
  updatedAt: string
}
export interface OperationsSectionVersion {
  id: string
  section: OperationsConfigSection
  revision: number
  operationsVersion: number
  action: string
  config: OperationsSectionPayload
  changedFields: string[]
  actorId: string
  actorName: string
  reason: string
  createdAt: string
}
export interface OperationsSectionPreview {
  valid: boolean
  section: OperationsConfigSection
  currentRevision: number
  nextRevision: number
  normalized: OperationsSectionPayload
  expectedFieldRevisions: Record<string, number>
  changes: string[]
  warnings: string[]
}
export interface OperationsSectionOperation {
  applied: boolean
  current: OperationsSectionView
  historyEntry?: OperationsSectionVersion
  changes: string[]
}
export interface SeasonScopedConfig {
  disasterPool: OperationsDisasterPoolConfig
  cardRestrictions: OperationsCardRestriction[]
  defaultPresetDeckIds: string[]
  ranked: RankedConfig
}
export interface SeasonDefinitionDraft {
  seasonId: string
  name: string
  startsAt?: string | null
  endsAt?: string | null
  configuration: SeasonScopedConfig
}
export interface SeasonDefinitionView extends SeasonDefinitionDraft {
  definitionId: string
  lifecycleStatus: 'active' | 'draft' | string
  revision: number
  previousSeasonId?: string
  nextSeasonId?: string
  createdBy: string
  createdAt: string
  updatedBy: string
  updatedAt: string
  activatedAt?: string
  activationPlan?: SeasonActivationPlan
}
export interface SeasonActivationPlan {
  status: 'unarmed' | 'armed' | 'waiting' | 'executing' | 'failed' | 'disarmed' | 'completed' | string
  generation: number
  scheduledAt: string
  armedAt: string
  armedCurrentRevision: number
  armedDraftRevision: number
  armedOperationsVersion: number
  intentMask: string
  disarmGuardToken: string
  leaseState: 'free' | 'held' | 'expired' | string
  leaseExpiresAt?: string
  attemptCount: number
  lastAttemptAt?: string
  lastErrorCode?: string
  suggestedActionCode: string
  completedAt?: string
}
export interface RankedSeasonCutoverReadiness {
  seasonId: string
  activeMatches: number
  pendingSettlements: number
  appliedReconciliationFailures: number
  quarantinedSettlements: number
  ready: boolean
}
export interface SeasonTransitionImpact {
  seasonId: string
  seasonName: string
  fromStatus: string
  toStatus: string
}
export interface SeasonActivationImpactPreview {
  valid: boolean
  observedAt: string
  definitionId: string
  currentRevision: number
  draftRevision: number
  operationsVersion: number
  planStatus: string
  planGeneration: number
  leaseState: string
  readiness: RankedSeasonCutoverReadiness
  settlementParticipantCount: number
  historyRecordCount: number
  summaryNotificationCount: number
  currentToHistory: SeasonTransitionImpact
  nextToCurrent: SeasonTransitionImpact
  rankedAdmissionImpact: string
  rankedAdmissionFencesAt?: string
  blockingCodes: string[]
  suggestedActionCodes: string[]
  previewToken: string
}
export interface SeasonArchiveView {
  archiveId: string; sourceDefinitionId: string; seasonId: string; name: string; definitionRevision: number
  previousSeasonId?: string; nextSeasonId?: string; startsAt?: string | null; endsAt?: string | null
  configuration: SeasonScopedConfig; activatedAt?: string; archivedAt: string; archivedBy: string
}
export interface SeasonCatalog {
  current: SeasonDefinitionView
  next?: SeasonDefinitionView
  archives: SeasonArchiveView[]
  automaticActivationEnabled: boolean
  operationsVersion: number
}
export interface SeasonDefinitionPreview {
  valid: boolean
  slot: 'current' | 'next'
  currentRevision: number
  nextRevision: number
  operationsVersion: number
  normalized: SeasonDefinitionDraft
  changes: string[]
  warnings: string[]
  previewToken: string
}
export interface SeasonDefinitionOperation {
  applied: boolean
  slot: 'current' | 'next'
  definition: SeasonDefinitionView
  previousRevision: number
  operationsVersion: number
  changes: string[]
}
export interface ServerStartOperation { applied: boolean; alreadyStarted: boolean; current: OperationsConfigView }
export interface ImmediateMaintenanceOperation { applied: boolean; alreadyApplied: boolean; current: OperationsConfigView }
export interface RuntimeDependencyStatus {
  name: string; configured: boolean; state: string; detail?: string; observedAt: string
}
export interface HttpPerformanceStatus {
  windowSeconds: number; slowRequestThresholdMilliseconds: number; minimumSamples: number
  minimumReadSamples: number; minimumMutationSamples: number
  sampleCount: number; readSampleCount: number; mutationSampleCount: number; diagnosticRequestCount: number
  inFlight: number; peakInFlight: number; averageDurationMilliseconds: number
  p95LatencyBand: string; slowRequestCount: number; slowRequestPercent: number
  rateLimitedCount: number; rateLimitedPercent: number; serverErrorCount: number; serverErrorPercent: number
  expectedUnavailableCount: number; expectedUnavailablePercent: number
  clientCancelledCount: number; clientCancelledPercent: number
  sampleSufficient: boolean; withinBudget: boolean | null; budgetFailures: string[]
}
export interface RuntimeStatus {
  observedAt: string; serviceVersion: string; cardCount: number; onlineAccountCount: number
  webSocketConnectionCount: number; roomCount: number; activeGameCount: number
  releaseEnvironments: ReleaseEnvironment[]; cdn: RuntimeDependencyStatus; httpPerformance: HttpPerformanceStatus
}
export interface AdminWorkbenchItem {
  id: string; kind: string; label: string; detail: string; path: string
  severity: 'ok'|'neutral'|'attention'|'warning'|'critical'|'unavailable'; count?: number; occurredAt?: string
}
export interface AdminWorkbenchSummary {
  sampledAt: string; pending: AdminWorkbenchItem[]; anomalies: AdminWorkbenchItem[]; recentActivities: AdminWorkbenchItem[]
  partial: boolean; unavailableSections: string[]
}
export interface AuditArchiveSegment {
  id: string; from: string; until: string; eventCount: number; sha256: string; createdAt: string
}
export interface AuditArchiveOperation {
  applied: boolean; archiveBefore: string; retentionDays: number; eligibleEvents: number
  segment?: AuditArchiveSegment; sourceEventsRetained: boolean
}
export interface AuditArchiveRecovery {
  success: boolean; segments: number; events: number; error?: string; rehearsedAt: string
}
export interface AdminCommandAccepted { commandId: string; status: 'requested'; message: string; command: AdminCommand }
export interface AdminCommandPage { items: AdminCommand[]; page: number; pageSize: number; total: number }
export interface ContentBatchItem { key: string; previousValue: string; publishedValue: string; previousVersionId?: string; publishedVersionId: string }
export interface ContentBatch { id: string; action: 'publish' | 'rollback' | 'rule-item-publish' | 'rule-item-publish-batch'; sourceBatchId?: string; status: string; actorId: string; actorName: string; createdAt: string; items: ContentBatchItem[] }
export interface RuleItemPublishTarget { key: 'rules.rulings' | 'rules.center'; collection: string; itemId: string }
export interface RuleItemsPublishResult { entries: ContentEntry[]; publishedCount: number }
export interface ContentPreviewItem { key: string; draftValue: string; publishedValue: string; entryVersion: number; wouldChange: boolean }
export interface ContentBatchPreview { action: 'publish' | 'rollback'; sourceBatchId?: string; items: ContentPreviewItem[] }
export interface ContentBatchOperation { applied: boolean; batch?: ContentBatch; preview?: ContentBatchPreview }
export interface VerifiedReleaseArtifact {
  id: string; commit: string; releaseSha256: string; cardsHash?: string; cardsSha256?: string; verifiedAt: string
  verificationGates: string[]; environments: string[]
}
export interface ReleaseProbe { success: boolean; code: string; durationMs: number }
export interface ReleaseEnvironment {
  environment: string; version: number; state: string; adapterConfigured: boolean; activeArtifactId?: string
  activeCommit?: string; lastRunId?: string; health: ReleaseProbe; webSocket: ReleaseProbe; observedAt: string
}
export interface ReleaseCheck { kind: string; success: boolean; code: string; durationMs: number; checkedAt: string }
export interface ReleaseRun {
  id: string; commandId: string; action: 'deploy' | 'rollback'; environment: string; artifactId: string; commit: string
  releaseSha256: string; cardsHash?: string; status: string; actorId: string; actorName: string
  previousArtifactId?: string; rollbackTargetRunId?: string; rollbackAttempted: boolean; rollbackSucceeded: boolean
  resultCode: string; checks: ReleaseCheck[]; environmentVersion: number; startedAt: string; completedAt: string
}
export interface ReleasePlan {
  action: 'deploy' | 'rollback'; environment: string; environmentVersion: number; currentArtifactId?: string
  targetArtifact: VerifiedReleaseArtifact; rollbackTargetRunId?: string; steps: string[]; willExecute: boolean
}
export interface ReleaseOperation { applied: boolean; plan: ReleasePlan; run?: ReleaseRun }
export type TournamentStatus = 'registration' | 'running' | 'completed' | 'canceled'
export type TournamentRoundStatus = 'pending' | 'checkin' | 'running' | 'completed'
export type TournamentDeckVisibility = 'always' | 'after' | 'private'
export type TournamentDisasterMode = 'all' | 'random' | 'season' | 'none'
export type TournamentOperationMode = 'managed' | 'automated'
export type TournamentAutomationStatus = 'disabled' | 'scheduled' | 'preparing-round' | 'round-running' | 'attention-required' | 'completed'
export interface TournamentRulesSnapshot {
  ruleset: string; disasterMode: TournamentDisasterMode; banList: string
  disasterCardIds: string[]; cardRestrictions: OperationsCardRestriction[]
  deckVisibility: TournamentDeckVisibility; ruleContentVersionId?: string; ruleContentHash: string
  hash: string; capturedAt: string
}
export interface TournamentDeckSnapshot {
  name: string; code?: string; hash: string; submittedAt: string; lockedAt?: string
  masterId: string; cardIds: string[]; moraleIds: string[]; specialIds: string[]
}
export interface TournamentStaff { accountId: string; username: string }
export interface TournamentFinish {
  stage: 'swiss' | 'provisional' | 'pending' | 'final' | 'eliminated' | 'not-qualified' | 'unknown'
  swissRank?: number; swissRound?: number; finalRank?: number; round?: number; fieldSize?: number
  exit?: 'dropped' | 'removed'
}
export interface TournamentParticipant {
  awardConsent?: boolean
  finish?: TournamentFinish
  accountId: string; username: string; checkedIn: boolean; dropped: boolean; eliminated: boolean
  removed: boolean; registrationBanned: boolean; removalReason?: string; tournamentCheckedInAt?: string; seed: number
  deck?: TournamentDeckSnapshot; waitlisted: boolean; waitlistPosition?: number; promotedAt?: string
}
export interface TournamentCounts {
  registered: number; pendingCheckIn: number; checkedIn: number; active: number; waitlisted: number
  dropped: number; removed: number; registrationBanned: number
}
export interface TournamentOrganizerTransfer {
  id: string; fromAccountId: string; fromUsername: string; toAccountId: string; toUsername: string
  status: 'pending' | 'accepted' | 'declined' | 'superseded' | 'expired'; reason: string
  requestedAt: string; expiresAt: string; resolvedAt?: string
}
export interface TournamentStanding {
  roundNumber: number; rank: number; accountId: string; username: string; wins: number; losses: number
  draws: number; byes: number; opponentScore: number; opponentsOpponentScore: number; seed: number
}
export interface TournamentMatchEvent {
  id: string; kind: string; result?: string; recordedMatchId?: string; actorId: string; detail: string; createdAt: string
}
export interface TournamentRuling {
  id: string; matchId: string; kind: string; targetAccountId?: string; decision: string; minutes: number
  reason: string; actorId: string; actorName: string; createdAt: string
}
export interface TournamentMatch {
  id: string; table: number; playerAAccountId: string; playerAName: string; playerBAccountId?: string
  playerBName: string; roomCode: string; readyA: boolean; readyB: boolean; status: 'waiting' | 'running' | 'completed'
  result?: string; timeExtensionMinutes: number; startedAt?: string; deadline?: string; recordedMatchId?: string
  rulings: TournamentRuling[]; graceDeadline?: string; sourceMatchIds: string[]; rulesHash: string
  playerADeckHash?: string; playerBDeckHash?: string; replayNumber: number; canEnter: boolean; canSpectate: boolean
  events: TournamentMatchEvent[]; paused: boolean; pauseReason?: string; pausedAt?: string; totalPausedSeconds: number
}
export interface TournamentPostponement {
  id: string; previousStartAt?: string; newStartAt: string; reason: string; actorId: string; actorName: string; createdAt: string
}
export interface TournamentJudgeCase {
  id: string; roundNumber: number; matchId: string; table: number; category: string; urgency: string; status: string
  requesterAccountId: string; requesterName: string; playerMessage: string; assigneeAccountId?: string; assigneeName?: string
  staffNote?: string; resolution?: string; createdAt: string; updatedAt: string; appealedAt?: string; appealReason?: string; canManage: boolean; blocksProgress?: boolean
}
export interface TournamentRound {
  id: string; number: number; status: TournamentRoundStatus; paused: boolean; startedAt?: string; pausedAt?: string
  totalPausedSeconds: number; matches: TournamentMatch[]; stage: 'swiss' | 'elimination'; standingsCapturedAt?: string
  standings: TournamentStanding[]; pairingFailure?: string
}
export interface TournamentBracketMatch {
  id: string; table: number; playerAAccountId: string; playerAName: string; playerBAccountId?: string
  playerBName: string; result?: string; sourceMatchIds: string[]
}
export interface TournamentBracketRound { number: number; matches: TournamentBracketMatch[] }
export interface TournamentPairingPolicy {
  swissPairingVersion: number
  closedAfterRound?: number | null
  relaxedRounds: Array<{ round: number; winGap: number }>
}
export interface SwissClosurePreview {
  proof: string; version: number; plannedRounds: number; completedRounds: number
  cutSize?: number | null; standings: TournamentStanding[]
}
export interface TournamentScheduleSuggestion {
  tournamentVersion: number; registered: number; checkedIn: number; eligiblePlayers: number
  suggestedSwissRounds?: number | null; maxSwissRounds?: number | null
  promotedWaitlistedPlayers: number; remainingWaitlisted: number; droppedPlayers: number
  blockers: string[]; warnings: string[]
}
export interface TournamentSupplement {
  state: 'ready' | 'open' | 'closed'
  minutes: number; vacancies: number; closesAt?: string | null; serverTime?: string | null
  canJoin: boolean
}
export interface TournamentProgress {
  officialRates: boolean; betweenRoundDrop: boolean; automatic: boolean
  round: number; remaining: number; paused: number; underReview: number; rankingReview: boolean
  withdrawalUntil?: string | null; preparationUntil?: string | null; serverNow?: string | null
  withdrawalCost?: number | null
}

export interface Tournament {
  progress?: TournamentProgress
  supplement?: TournamentSupplement
  serverTime?: string
  pairingPolicy?: TournamentPairingPolicy
  announcement?: string | null
  registrationOpensAt?: string | null; registrationClosesAt?: string | null
  id: string; code: string; name: string; organizerAccountId: string; organizerName: string; referees: TournamentStaff[]
  status: TournamentStatus; format: 'single' | 'swiss' | 'swiss-cut' | 'league'; visibility: 'public' | 'code'; maxPlayers: number
  startAt?: string; description: string; rules: TournamentRulesSnapshot; roundMinutes: number; checkInMinutes: number
  timeControl: RankedTimeControlConfig; usesLegacyRoundClock: boolean; counts: TournamentCounts
  pendingOrganizerTransfer?: TournamentOrganizerTransfer; organizerTransferHistory: TournamentOrganizerTransfer[]
  participants: TournamentParticipant[]; rounds: TournamentRound[]; version: number; legacyImported: boolean
  createdAt: string; updatedAt: string; completedAt?: string; swissRounds: number; cutSize?: number
  registrationVisibility: 'public' | 'staff'; lateGraceMinutes: number
  operationMode: TournamentOperationMode; intermissionMinutes: number; automationStatus: TournamentAutomationStatus
  nextAutomaticActionAt?: string; automationAttentionReason?: string
  finalSwissStandings: TournamentStanding[]; eliminationBracket: TournamentBracketRound[]
  phase: string; registrationOpen: boolean; canceledAt?: string; cancellationReason?: string
  postponements: TournamentPostponement[]; judgeCases: TournamentJudgeCase[]
}
export interface TournamentList { platformVersion: number; items: Tournament[] }
export interface TournamentSummary {
  id: string; code: string; name: string; organizerName: string; status: TournamentStatus; phase: string
  format: Tournament['format']; visibility: Tournament['visibility']; maxPlayers: number; startAt?: string
  counts: TournamentCounts; viewerRole: string; requiresAction: boolean; version: number; updatedAt: string
  operationMode: TournamentOperationMode
}
export interface TournamentSummaryPage {
  platformVersion: number; items: TournamentSummary[]; page: number; pageSize: number; total: number; totalPages: number
}
// Anonymous DTOs deliberately cannot express account IDs, credentials, deck snapshots or staff data.
export interface PublicTournamentCounts { registered: number; checkedIn: number; active: number; waitlisted: number }
export interface PublicTournamentSummary {
  code: string; name: string; organizerName: string; status: TournamentStatus; format: Tournament['format']; phase: string
  maxPlayers: number; startAt?: string; roundMinutes: number; checkInMinutes: number; operationMode: TournamentOperationMode; counts: PublicTournamentCounts
}
export interface PublicTournamentPage {
  items: PublicTournamentSummary[]; page: number; pageSize: number; total: number; totalPages: number
}
export interface PublicTournamentStanding {
  roundNumber: number; rank: number; name: string; wins: number; losses: number; draws: number; byes: number
  opponentScore: number; opponentsOpponentScore: number
}
export interface PublicTournamentMatch {
  table: number; playerAName?: string; playerBName?: string; status: TournamentMatch['status']; result?: string
  startedAt?: string; deadline?: string
}
export interface PublicTournamentRules {
  ruleset: string; disasterMode: TournamentDisasterMode; banList: string; disasterCardIds: string[]
  cardRestrictions: Array<Pick<OperationsCardRestriction, 'cardId' | 'maxCopies' | 'masterId' | 'excludedMasterIds'>>; deckVisibility: TournamentDeckVisibility; swissRounds: number
  cutSize?: number; lateGraceMinutes: number; timeControl: RankedTimeControlConfig
}
export type AwardList = Pick<TournamentDeckSnapshot, 'masterId' | 'cardIds' | 'moraleIds' | 'specialIds'>
export interface PublicTournamentDetail extends PublicTournamentSummary {
  masterUsage?: Array<{ masterId: string; players: number; advanced: number }>
  progress?: TournamentProgress
  supplementMinutes?: number
  supplement?: TournamentSupplement
  pairingPolicy?: TournamentPairingPolicy
  announcement?: string | null
  registrationOpensAt?: string | null; registrationClosesAt?: string | null
  description: string; registrationVisibility: 'public' | 'staff'; registrationOpen: boolean; rules: PublicTournamentRules
  intermissionMinutes: number; automationStatus: TournamentAutomationStatus; nextAutomaticActionAt?: string
  participants: Array<{ name: string; status: string; finish?: TournamentFinish; awardList?: AwardList }>
  rounds: Array<{ number: number; stage: 'swiss' | 'elimination'; status: TournamentRoundStatus; startedAt?: string; matches: PublicTournamentMatch[]; standings: PublicTournamentStanding[] }>
  finalStandings: PublicTournamentStanding[]
}
export interface TournamentStartCheck {
  projectedEligiblePlayers?: number; promotedWaitlistedPlayers?: number; suggestedSwissRounds?: number | null
  maxSwissRounds?: number | null; remainingWaitlisted?: number; droppedPlayers?: number; registeredPlayers?: number
  canStart: boolean; blockers: string[]; warnings: string[]; eligiblePlayers: number; waitlistedPlayers: number; openJudgeCases: number
  tournamentVersion?: number; checkedInWaitlistedPlayers?: number; format?: Tournament['format']; swissRounds?: number | null; cutSize?: number | null
}
export interface TournamentCareerEntry {
  finish?: TournamentFinish
  tournamentId: string; code: string; name: string; status: TournamentStatus; format: Tournament['format']; completedAt?: string
  finalRank?: number; wins: number; losses: number; draws: number; organized: boolean; refereed: boolean
}
export interface TournamentCareer {
  accountId: string; participated: number; organized: number; refereed: number; wins: number; losses: number; draws: number
  items: TournamentCareerEntry[]; page: number; pageSize: number; total: number; totalPages: number
}
export interface TournamentCreateInput {
  supplementMinutes?: number
  registrationOpensAt?: string | null; registrationClosesAt?: string | null
  name: string; format: Tournament['format']; visibility: Tournament['visibility']; maxPlayers: number; startAt?: string
  ruleset: string; description: string; deckVisibility: TournamentDeckVisibility; disasterMode: TournamentDisasterMode
  banList: string; disasterCardIds: string[]; cardRestrictions: OperationsCardRestriction[]
  roundMinutes: number; checkInMinutes: number; timeControl: RankedTimeControlConfig
  refereeAccountIds: string[]; swissRounds: number; cutSize?: number
  registrationVisibility: 'public' | 'staff'; lateGraceMinutes: number
  operationMode?: TournamentOperationMode; intermissionMinutes?: number
}
export interface LegacyTournamentParticipantInput {
  name: string; deckName?: string; deckCode?: string; checkedIn?: boolean; dropped?: boolean
}
export interface LegacyTournamentMatchInput {
  id?: string; table: number; playerA: string; playerB: string; roomCode?: string; readyA: boolean; readyB: boolean
  status?: string; result?: string; ruling?: string; timeExtension: number; startedAt?: string; deadline?: string
}
export interface LegacyTournamentRoundInput {
  number: number; status?: string; paused: boolean; startedAt?: string; matches?: LegacyTournamentMatchInput[]
}
export interface LegacyTournamentInput {
  id: string; code?: string; name: string; organizer?: string; referees?: string[]; status?: string; format?: string
  visibility?: string; maxPlayers: number; startAt?: string; ruleset?: string; description?: string
  deckVisibility?: string; disasterMode?: string; banList?: string; roundMinutes: number; checkInMinutes: number
  participants?: LegacyTournamentParticipantInput[]; rounds?: LegacyTournamentRoundInput[]
  createdAt?: string; updatedAt?: string; completedAt?: string
}
export interface TournamentLegacyImport { previewHash: string; applied: boolean; tournaments: Tournament[] }
export class PlatformRequestError extends Error {
  constructor(message: string, public readonly status: number, public readonly code: string,
    public readonly correlationId: string, public readonly retryAfterMs = 0,
    public readonly currentRevision?: number) { super(message) }
}

export const PLATFORM_MAX_CONCURRENT_REQUESTS = 4
export const PLATFORM_READ_TIMEOUT_MS = 10_000
export const PLATFORM_MUTATION_TIMEOUT_MS = 20_000
// Site-media uploads may contain four copies of an animated WebP. Give the
// authenticated upload route enough time for a 64 MiB multipart body without
// changing ordinary mutation/read deadlines.
export const PLATFORM_UPLOAD_TIMEOUT_MS = 120_000
export const PLATFORM_READ_MAX_ATTEMPTS = 2
export const PLATFORM_REPLAYABLE_MUTATION_MAX_ATTEMPTS = 3

interface PlatformRequestReliabilityOptions {
  timeoutMs?: number
  maxAttempts?: number
  /** Backoff for an explicitly replayable (idempotent) request. */
  retryBaseDelayMs?: number
  retryMaxDelayMs?: number
}

type PlatformRequestInit = RequestInit & { reliability?: PlatformRequestReliabilityOptions; responseType?: 'json' | 'blob' }
const platformRequestCoordinator = createRequestCoordinator(PLATFORM_MAX_CONCURRENT_REQUESTS)
let platformSessionVersion = 0

type PublicReadCacheEntry = {
  value?: unknown
  expiresAt: number
  request?: Promise<unknown>
}

// Only immutable/anonymous public projections use this cache. Authenticated
// account, admin, match and deck-editing reads continue through the normal
// coordinator with their existing no-store semantics.
const publicReadCache = new Map<string, PublicReadCacheEntry>()
const PUBLIC_READ_CACHE_TTL_MS = 60_000

function cachedPublicRead<T>(key: string, read: () => Promise<T>, ttlMs = PUBLIC_READ_CACHE_TTL_MS): Promise<T> {
  const now = Date.now()
  const entry = publicReadCache.get(key) ?? { expiresAt: 0 }
  if (entry.value !== undefined && entry.expiresAt > now) return Promise.resolve(entry.value as T)
  if (entry.request) return entry.request as Promise<T>

  // Serve an expired public projection immediately and refresh it in the
  // background. A first load still waits for authoritative data.
  const request = read().then(value => {
    entry.value = value
    entry.expiresAt = Date.now() + ttlMs
    return value
  }).finally(() => {
    if (entry.request === request) entry.request = undefined
  })
  entry.request = request
  publicReadCache.set(key, entry)
  if (entry.value !== undefined) {
    void request.catch(() => undefined)
    return Promise.resolve(entry.value as T)
  }
  return request
}

function loadAccount(): PlatformAccount | null {
  try { return JSON.parse(localStorage.getItem(deploymentStorageKey('l12-account')) || 'null') as PlatformAccount | null } catch { return null }
}

export const platformState = reactive({
  token: localStorage.getItem(deploymentStorageKey('l12-auth-token')) || '',
  account: loadAccount(),
})

export const authState = reactive({
  sessionExpired: false,
  initialized: false,
  verified: false,
  refreshing: false,
})

let authRefreshPromise: Promise<PlatformAccount | null> | null = null
export const AUTH_REFRESH_RETRY_BASE_MS = 1_000
export const AUTH_REFRESH_REQUEST_TIMEOUT_MS = 5_000
const AUTH_REFRESH_RETRY_MAX_MS = 15_000
let authRefreshRetryTimer: ReturnType<typeof setTimeout> | null = null
let authRefreshRetryAttempts = 0

function clearAuthRefreshRetry(resetAttempts = false) {
  if (authRefreshRetryTimer !== null) window.clearTimeout(authRefreshRetryTimer)
  authRefreshRetryTimer = null
  if (resetAttempts) authRefreshRetryAttempts = 0
}

function isTemporaryAuthFailure(error: unknown) {
  if (error instanceof PlatformRequestError)
    return error.status >= 500 || error.code === 'network_error' || error.code === 'request_timeout'
  return error instanceof TypeError
    || (typeof DOMException !== 'undefined' && error instanceof DOMException && error.name === 'AbortError')
}

function platformSessionIsCurrent(token: string, sessionVersion: number) {
  return platformState.token === token && platformSessionVersion === sessionVersion
}

function scheduleAuthRefreshRetry(requestToken: string, requestSessionVersion: number) {
  if (authRefreshRetryTimer !== null || !requestToken
    || !platformSessionIsCurrent(requestToken, requestSessionVersion)) return
  const delay = Math.min(AUTH_REFRESH_RETRY_BASE_MS * (2 ** authRefreshRetryAttempts), AUTH_REFRESH_RETRY_MAX_MS)
  authRefreshRetryAttempts += 1
  authRefreshRetryTimer = window.setTimeout(() => {
    authRefreshRetryTimer = null
    if (!platformSessionIsCurrent(requestToken, requestSessionVersion)) return
    void refreshCurrentAccount({ force: true }).catch(() => undefined)
  }, delay)
}

export function hasPermission(permission: string) {
  if (!authState.verified) return false
  const account = platformState.account
  if (!account) return false
  return account.permissions?.includes(permission) === true
}

export const isAdmin = computed(() => authState.verified && platformState.account?.role === 'admin')
export const canAccessAdmin = computed(() => authState.verified && platformState.account?.role === 'admin')

export function apiBase() {
  try {
    return endpointHttpBase(l12State.endpoint)
  } catch { return `${location.protocol}//${location.hostname}:8080` }
}

export function getDeckCoverRequestHeaders() {
  return deckCoverHeadersForOrigin(apiBase(), globalThis.location?.origin)
}

export function getRepresentativeDeckRequestHeaders(): Record<string, string> {
  // This advertises the reader's field contract, not a local cache's existence.
  // Persistent editing is separately gated by the single transaction store.
  return getDeckCoverRequestHeaders()['X-L12-Deck-Cover'] ? { 'X-L12-Deck-Cover': '2' } : {}
}

function retryAfterMilliseconds(response: Response) {
  const raw = response.headers.get('Retry-After')?.trim()
  if (!raw) return 0
  const seconds = Number(raw)
  if (Number.isFinite(seconds)) return Math.max(0, Math.min(seconds * 1_000, 5_000))
  const at = Date.parse(raw)
  return Number.isFinite(at) ? Math.max(0, Math.min(at - Date.now(), 5_000)) : 0
}

function retryableReadFailure(error: unknown) {
  if (error instanceof RequestDeadlineError || error instanceof TypeError) return true
  return error instanceof PlatformRequestError
    // 429 is a deliberate admission decision. Retrying it here would amplify traffic precisely
    // while the server is asking this client to stop; surface it to the caller immediately.
    // A report becomes ready on the server clock, not on an HTTP retry.
    && error.code !== 'balance_preparing' && error.code !== 'study_unavailable'
    && [408, 425, 500, 502, 503, 504].includes(error.status)
}

function hasIdempotencyKey(init: RequestInit) {
  // FormData/stream bodies are not safely replayable in the browser even if a
  // caller happens to attach an idempotency header; keep uploads single-flight.
  if (typeof FormData !== 'undefined' && init.body instanceof FormData) return false
  const headerKey = new Headers(init.headers).get('Idempotency-Key')?.trim()
  if (headerKey) return true
  if (typeof init.body !== 'string' || !init.body.trim()) return false
  try {
    const body = JSON.parse(init.body) as { idempotencyKey?: unknown }
    return typeof body.idempotencyKey === 'string' && body.idempotencyKey.trim().length > 0
  } catch { return false }
}

function newLogicalCorrelationId() {
  return globalThis.crypto?.randomUUID?.()
    ?? `${Date.now().toString(16)}${Math.random().toString(16).slice(2)}`
}

async function requestFingerprint(value: string) {
  const subtle = globalThis.crypto?.subtle
  if (!subtle) return undefined
  const digest = await subtle.digest('SHA-256', new TextEncoder().encode(value))
  return Array.from(new Uint8Array(digest), byte => byte.toString(16).padStart(2, '0')).join('')
}

// Bound to the mounted admin shell only. No persisted selection, shared session
// flag, or change to player traffic. The server independently opts routes in.
export const adminSample = reactive<{
  revision: string; until: string
  info?: { revision: string; until: string; card: string; cardName: string; master: string; lowMaster: string; canReset: boolean; season: string }
}>({ revision: '', until: '' })
export function clearAdminSample() {
  adminSample.info = undefined
  adminSample.revision = adminSample.until = ''
}
export function adminStudyDate() {
  return adminSample.until ? new Date(adminSample.until + 'T00:00:00Z') : new Date()
}
function samplePath(path: string, revision: string) {
  if (!revision || path === '/api/admin/sample-info' || path === '/api/admin/sample-reset') return path
  if (!/^\/api\/(admin\/|tournaments(?:\/|\?|$))/.test(path)) return path
  return '/api/sample-view/' + path.slice(5) + (path.includes('?') ? '&' : '?') + 'sampleRevision=' + revision
}

export async function platformRequest<T>(path: string, init: PlatformRequestInit = {}): Promise<T> {
  path = samplePath(path, adminSample.revision)
  const { reliability = {}, responseType = 'json', ...fetchInit } = init
  const method = String(fetchInit.method || 'GET').toUpperCase()
  const safeRead = method === 'GET' || method === 'HEAD'
  // A mutation is replayable only when its contract carries an idempotency key.
  // This avoids duplicating one-shot operations while allowing command-backed
  // writes to recover from a lost response with the same logical command.
  const replayableMutation = !safeRead && hasIdempotencyKey(fetchInit)
  const sharedGalleryRead = usesSharedGallery && safeRead
    && (path === '/api/alternate-arts' || path === '/api/gallery/presentation')
  // Bind shared content to this site's root, never to an editable game endpoint.
  // This lives in the candidate, so rolling the candidate back restores its old routing too.
  const requestBase = sharedGalleryRead ? location.origin : apiBase()
  // 登录和注册是匿名凭据交换；不能让旧会话的迟到 401 清掉一次新的登录。
  const anonymousCredentialRequest = path === '/api/auth/login' || path === '/api/auth/register'
    || path === '/api/auth/email/capability'
    || path === '/api/auth/email/verify' || path === '/api/auth/password/forgot'
    || path === '/api/auth/password/reset'
  // Public projections are identity-independent, even while an administrator browses.
  const anonymousPublicRead = safeRead && (path.startsWith('/api/public/')
    || path === '/api/alternate-arts' || path === '/api/gallery/presentation')
  const browserCacheablePublicRead = path === '/api/alternate-arts' || path === '/api/gallery/presentation'
  const requestToken = anonymousCredentialRequest || anonymousPublicRead ? '' : platformState.token
  const requestSessionVersion = platformSessionVersion
  const headerKey = Array.from(new Headers(fetchInit.headers).entries())
    .filter(([name]) => name.toLowerCase() !== 'x-correlation-id')
    .sort(([left], [right]) => left.localeCompare(right))
    .map(([name, value]) => `${name}:${value}`).join('\n')
  // 仅合并无独立取消语义的安全读取；Map 中只保留摘要，不驻留令牌、查询参数或业务头原文。
  const requestKey = safeRead && !fetchInit.signal
    ? await requestFingerprint(`${requestToken ? `session:${requestSessionVersion}` : 'anonymous'}\n${method}\n${requestBase}${path}\n${headerKey}`)
    : undefined
  const maximumTimeoutMs = path === '/api/admin/site/media'
    ? PLATFORM_UPLOAD_TIMEOUT_MS : safeRead ? PLATFORM_READ_TIMEOUT_MS : PLATFORM_MUTATION_TIMEOUT_MS
  const timeoutMs = Math.max(1, Math.min(reliability.timeoutMs ?? maximumTimeoutMs, maximumTimeoutMs))
  // 无幂等键的写入即使调用方误配 maxAttempts 也只执行一次；只有 GET/HEAD
  // 与显式幂等键的写入允许有限重试。
  const maxAttempts = safeRead
    ? Math.max(1, Math.min(reliability.maxAttempts ?? PLATFORM_READ_MAX_ATTEMPTS, PLATFORM_READ_MAX_ATTEMPTS))
    : replayableMutation
      ? Math.max(1, Math.min(reliability.maxAttempts ?? PLATFORM_REPLAYABLE_MUTATION_MAX_ATTEMPTS, PLATFORM_REPLAYABLE_MUTATION_MAX_ATTEMPTS))
      : 1
  const retryBaseDelayMs = Math.max(0, Math.min(
    reliability.retryBaseDelayMs ?? (safeRead ? 250 : 1_000), 15_000))
  const retryMaxDelayMs = Math.max(retryBaseDelayMs, Math.min(
    reliability.retryMaxDelayMs ?? (safeRead ? 2_000 : 10_000), 30_000))
  // One logical request keeps one correlation ID across queueing, retries and
  // timeout reporting; the scheduler must not make each retry look unrelated.
  const logicalCorrelationId = newLogicalCorrelationId()

  try {
    return await platformRequestCoordinator.execute<T>({
      key: requestKey,
      pageView: method === 'POST' && path === '/api/telemetry/page-view',
      correlationId: logicalCorrelationId,
      method,
      signal: fetchInit.signal,
      timeoutMs,
      maxAttempts,
      // Reads are safe to replay as well; this keeps a transient fetch timeout
      // from surfacing immediately while writes remain gated by idempotency.
      retryOnDeadline: safeRead || replayableMutation,
      shouldRetry: error => (safeRead || replayableMutation) && retryableReadFailure(error),
      retryDelayMs: (error, attempt) => error instanceof PlatformRequestError && error.retryAfterMs > 0
        ? error.retryAfterMs : Math.min(retryBaseDelayMs * (2 ** (attempt - 1)), retryMaxDelayMs),
      run: async signal => {
        if (requestToken && (platformState.token !== requestToken || platformSessionVersion !== requestSessionVersion))
          throw new PlatformRequestError('账号已切换，已忽略旧请求', 0, 'stale_session', '')
        const headers = new Headers(fetchInit.headers)
        if (anonymousPublicRead) headers.delete('Authorization')
        if (!(fetchInit.body instanceof FormData)) headers.set('Content-Type', 'application/json')
        headers.set('X-Correlation-ID', logicalCorrelationId)
        if (requestToken) headers.set('Authorization', `Bearer ${requestToken}`)
        const response = await fetch(`${requestBase}${path}`, { ...fetchInit, signal, headers,
          ...(sharedGalleryRead ? { redirect: 'error' as const } : {}),
          ...(anonymousPublicRead ? { credentials: 'omit' as const } : {}),
          ...(browserCacheablePublicRead ? { cache: 'default' as const }
            : anonymousPublicRead ? { cache: 'no-store' as const } : {}) })
        const payload = responseType === 'blob' && response.ok
          ? await response.blob() : await response.json().catch(() => ({}))
        if (requestToken && (platformState.token !== requestToken || platformSessionVersion !== requestSessionVersion))
          throw new PlatformRequestError('账号已切换，已忽略旧响应', 0, 'stale_session', '')
        if (!response.ok) {
          const correlationId = String(payload.correlationId || response.headers.get('X-Correlation-ID')
            || logicalCorrelationId)
          const fallbackMessage = response.status === 413 && path === '/api/admin/site/media'
            ? '图片上传总量超过 64MB，请压缩原图后重试'
            : `请求失败（${response.status}）`
          const message = `${payload.message || fallbackMessage}${correlationId ? `（关联 ID：${correlationId}）` : ''}`
          const code = typeof payload.code === 'string' ? payload.code : 'request_failed'
          const currentRevision = response.status === 409 && code === 'deck_revision_conflict'
            && ['GET', 'PUT', 'DELETE'].includes(method)
            && /^\/api\/decks\/by-id\/[^/?]+(?:\?[^#]*)?$/.test(path)
            && Number.isSafeInteger(payload.currentRevision) && payload.currentRevision > 0
            ? payload.currentRevision as number : undefined
          // 某些旧端点返回无 JSON body 的裸 401；只要本次确实携带当前 token，就必须失效本机会话。
          if (response.status === 401 && requestToken && platformState.token === requestToken
            && platformSessionVersion === requestSessionVersion) {
            forgetAccount(requestToken)
            authState.sessionExpired = !(method === 'DELETE' && path === '/api/auth/sessions/current')
          }
          // 403 代表会话仍可能有效但权限已变化。立即让权限 UI 失败关闭，并去重刷新权威账号。
          if (response.status === 403 && requestToken && platformState.token === requestToken
            && platformSessionVersion === requestSessionVersion
            && path !== '/api/auth/me') {
            authState.verified = false
            void refreshCurrentAccount({ force: true }).catch(() => undefined)
          }
          throw new PlatformRequestError(message, response.status, code,
            correlationId, retryAfterMilliseconds(response), currentRevision)
        }
        return payload as T
      },
    })
  } catch (error) {
    if (error instanceof RequestDeadlineError) {
      const correlation = error.correlationId ? `（关联 ID：${error.correlationId}）` : ''
      const message = replayableMutation
        ? `写入执行超时，已保留幂等标识，请稍后查询结果${correlation}`
        : safeRead
          ? `读取执行超时，系统已自动重试；稍后可再次查看${correlation}`
          : `写入执行超时，请先核对操作状态后再提交${correlation}`
      throw new PlatformRequestError(message,
        0, 'request_timeout', error.correlationId)
    }
    if (error instanceof TypeError) {
      const message = replayableMutation
        ? '写入连接暂时不稳定，已保留幂等标识并自动重试'
        : safeRead
          ? '读取连接暂时不稳定，系统已自动重试'
          : '写入连接暂时不稳定，结果状态待核对；请勿重复提交'
      throw new PlatformRequestError(message, 0, 'network_error', logicalCorrelationId)
    }
    throw error
  }
}

function remember(account: PlatformAccount, token: string) {
  persistLoginStorage([
    [deploymentStorageKey('l12-account'), JSON.stringify(account)],
    [deploymentStorageKey('l12-nickname'), account.username],
    // Storage.setItem is atomic. Commit the credential last: no fallible write follows it.
    [deploymentStorageKey('l12-auth-token'), token],
  ])
  clearAuthRefreshRetry(true)
  if (platformState.token !== token) {
    platformSessionVersion += 1
    authRefreshPromise = null
  }
  platformState.account = account
  platformState.token = token
  authState.initialized = true
  authState.sessionExpired = false
  authState.verified = true
  authState.refreshing = false
  l12State.nickname = account.username
}

export function refreshCurrentAccount(options: { force?: boolean } = {}): Promise<PlatformAccount | null> {
  if (authRefreshPromise) return authRefreshPromise
  if (!platformState.token) {
    forgetAccount()
    return Promise.resolve(null)
  }
  if (!options.force && authState.verified) return Promise.resolve(platformState.account)

  clearAuthRefreshRetry()
  const requestToken = platformState.token
  const requestSessionVersion = platformSessionVersion
  const controller = new AbortController()
  const requestTimeout = window.setTimeout(() => controller.abort(), AUTH_REFRESH_REQUEST_TIMEOUT_MS)
  authState.refreshing = true
  authState.verified = false
  const pending = Promise.resolve().then(async () => {
    try {
      if (!platformSessionIsCurrent(requestToken, requestSessionVersion)) return platformState.account
      // 认证刷新已有独立的指数退避调度；这里禁用通用 GET 重试，避免两层重试相乘。
      const account = await platformRequest<PlatformAccount>('/api/auth/me', {
        signal: controller.signal,
        reliability: { maxAttempts: 1 },
      })
      if (platformState.token !== requestToken) return platformState.account
      if (platformSessionVersion !== requestSessionVersion) return platformState.account
      remember(account, requestToken)
      return account
    } catch (error) {
      if (platformSessionIsCurrent(requestToken, requestSessionVersion)) {
        // 网络与 5xx 不销毁可重试的 token，但绝不能继续把缓存身份当成已验证权限。
        authState.initialized = true
        authState.verified = false
        if (isTemporaryAuthFailure(error)) scheduleAuthRefreshRetry(requestToken, requestSessionVersion)
      }
      if (error instanceof PlatformRequestError && error.status === 401)
        return platformSessionIsCurrent(requestToken, requestSessionVersion) ? null : platformState.account
      throw error
    } finally {
      window.clearTimeout(requestTimeout)
      if (platformSessionIsCurrent(requestToken, requestSessionVersion)) authState.refreshing = false
      if (authRefreshPromise === pending) {
        authRefreshPromise = null
      }
    }
  })
  authRefreshPromise = pending
  return pending
}

export function initializeAuth() {
  if (authState.initialized && (!platformState.token || authState.verified)) return Promise.resolve(platformState.account)
  return refreshCurrentAccount({ force: true })
}

export async function register(username: string, password: string) {
  const result = await platformRequest<{ account: PlatformAccount; token: string }>('/api/auth/register', { method: 'POST', body: JSON.stringify({ username, password }) })
  remember(result.account, result.token)
}

export async function login(username: string, password: string) {
  const result = await platformRequest<{ account: PlatformAccount; token: string }>('/api/auth/login', { method: 'POST', body: JSON.stringify({ username, password }) })
  remember(result.account, result.token)
}

function forgetAccount(expectedToken?: string, expectedSessionVersion?: number) {
  if (expectedToken !== undefined && platformState.token !== expectedToken) return
  if (expectedSessionVersion !== undefined && platformSessionVersion !== expectedSessionVersion) return
  const hadToken = Boolean(platformState.token)
  authState.sessionExpired = false
  clearAuthRefreshRetry(true)
  disconnect()
  if (platformState.token) {
    platformSessionVersion += 1
    authRefreshPromise = null
  }
  platformState.account = null
  platformState.token = ''
  authState.initialized = true
  authState.verified = false
  authState.refreshing = false
  l12State.nickname = ''
  const keys = (['l12-auth-token', 'l12-account', 'l12-nickname'] as const).map(key => deploymentStorageKey(key))
  if (hadToken) clearLoginStorage(keys)
  else for (const key of keys) localStorage.removeItem(key)
}

export async function logout(options: { revokeServer?: boolean } = {}) {
  const requestToken = platformState.token
  const requestSessionVersion = platformSessionVersion
  try {
    if (options.revokeServer !== false && requestToken) {
      await platformRequest<SessionRevocation>('/api/auth/sessions/current', { method: 'DELETE' })
    }
  } finally { forgetAccount(requestToken, requestSessionVersion) }
}

export const sessionApi = {
  list: () => platformRequest<PlatformSession[]>('/api/auth/sessions'),
  revoke: (sessionId: string) => platformRequest<SessionRevocation>(`/api/auth/sessions/${encodeURIComponent(sessionId)}`, { method: 'DELETE' }),
  revokeAll: () => platformRequest<SessionRevocation>('/api/auth/sessions', { method: 'DELETE' }),
  revokeOthers: () => platformRequest<SessionRevocation>('/api/auth/sessions/others', { method: 'DELETE' }),
}

export async function changePassword(currentPassword: string, newPassword: string) {
  const result = await platformRequest<{ message: string }>('/api/auth/change-password', { method: 'POST', body: JSON.stringify({ currentPassword, newPassword }) })
  await refreshCurrentAccount({ force: true })
  return result
}

export async function changeUsername(currentPassword: string, newUsername: string) {
  const result = await platformRequest<{ message: string; account: PlatformAccount }>('/api/auth/change-username', {
    method: 'POST', body: JSON.stringify({ currentPassword, newUsername }),
  })
  remember(result.account, platformState.token)
  return result
}

export const usernameChangeApi = {
  status: () => platformRequest<UsernameChangeStatus>('/api/auth/username-change-status'),
  useFreeRename: (currentPassword: string, newUsername: string) => platformRequest<{ message: string; account: PlatformAccount }>('/api/auth/username-change', {
    method: 'POST', body: JSON.stringify({ currentPassword, newUsername }),
  }),
  request: (newUsername: string, reason: string) => platformRequest<UsernameChangeRequest>('/api/auth/username-change-requests', {
    method: 'POST', body: JSON.stringify({ newUsername, reason }),
  }),
}

export type TournamentReputationHistoryItem = {
  id: string; sequence: number; tournamentId: string; tournamentName: string
  kind: 'withdrawal' | 'no-show' | 'revoke'; effectiveAt: string; recordedAt: string
  assessment: 'deducted' | 'no-additional-deduction' | 'revoked' | 'exempt' | 'correction'
  effectiveScoreChange: number | null; revokesEventId?: string | null; exemption?: string | null
}
export type TournamentReputationPage = {
  ruleVersion: number; score: number; qualification: 'normal' | 'warning' | 'blocked'
  asOf: string; revision: number; nextRecoveryAt: string | null
  page: number; pageSize: number; total: number; items: TournamentReputationHistoryItem[]
}
export type TournamentReputationQuery = { page?: number; pageSize?: number; expectedRevision?: number }
export type TournamentReputationRevokePreview = {
  accountId: string; eventId: string; tournamentId: string; tournamentVersion: number
  platformVersion: number; reputationRevision: number; alreadyRevoked: boolean
  before: { score: number; lastViolationAt: string | null; nextRecoveryAt: string | null }
  after: { score: number; lastViolationAt: string | null; nextRecoveryAt: string | null }
}
export type TournamentReputationRevokeCommand = {
  reason: string; expectedVersion: number; expectedTournamentVersion: number
  expectedReputationRevision: number; idempotencyKey: string
}

export const playerApi = {
  setHistoryPreference: async (publicHistory: boolean) => {
    const accountId = platformState.account?.id, token = platformState.token
    const result = await platformRequest<{ accountId: string; publicHistory: boolean }>('/api/me/history-preferences', {
      method: 'PUT', body: JSON.stringify({ publicHistory }),
    })
    const current = platformState.account
    if (current && result.accountId === accountId && current.id === accountId && platformState.token === token)
      platformState.account = { ...current, publicHistory: result.publicHistory }
    return result
  },
  tournamentReputation: (query: TournamentReputationQuery = {}) => {
    const params = new URLSearchParams({ page: String(query.page ?? 1), pageSize: String(query.pageSize ?? 20) })
    if (query.expectedRevision !== undefined) params.set('expectedRevision', String(query.expectedRevision))
    return platformRequest<TournamentReputationPage>(`/api/me/tournament-reputation?${params}`)
  },
  statistics: (range: PlayerStatisticsRange = 'season') =>
    platformRequest<PlayerStatistics>(`/api/me/statistics?range=${encodeURIComponent(range)}`),
}

export const updateAudioPreferences = (value: NonNullable<PlatformAccount['audioPreferences']>) =>
  platformRequest<NonNullable<PlatformAccount['audioPreferences']>>('/api/auth/audio-preferences', {
    method: 'PUT', body: JSON.stringify(value),
  })

export async function submitBug(input: { title: string; description: string; page: string; roomCode?: string; matchId?: string; version: string; clientDiagnostic?: BugClientConnectionDiagnostic }) {
  return platformRequest<BugReport>('/api/bugs', { method: 'POST', body: JSON.stringify(input) })
}

export async function getPublicContent(key: string) {
  return platformRequest<{ key: string; value: string; observedAt?: string; nextRuleTransitionAt?: string | null }>(`/api/content/${encodeURIComponent(key)}`)
}

export async function getPublicContentBatch(keys: string[]) {
  const params = new URLSearchParams()
  keys.forEach(key => params.append('key', key))
  return platformRequest<{ values: Record<string, string>; observedAt: string; nextRuleTransitionAt?: string | null }>(`/api/content?${params}`)
}

export const getEffectiveOperationsPolicy = () =>
  platformRequest<EffectiveOperationsPolicy>('/api/operations/effective-policy', { cache: 'no-store' })

export const mfaCapability = () => platformRequest<MfaCapability>('/api/auth/mfa/capability')

function commandKey(prefix: string) {
  const suffix = globalThis.crypto?.randomUUID?.() ?? `${Date.now().toString(16)}${Math.random().toString(16).slice(2)}`
  return `${prefix}-${suffix}`.replace(/[^a-zA-Z0-9_.-]/g, '-').slice(0, 128)
}

function commandBody<T extends Record<string, unknown>>(prefix: string, body: T) {
  return { ...body, idempotencyKey: body.idempotencyKey || commandKey(prefix) }
}

function isContentVersionConflict(error: unknown) {
  return error instanceof PlatformRequestError && error.status === 409
    && (error.code === 'version_conflict' || error.code === 'content_version_conflict')
}

// 只有规则资料与裁定草稿按内容行版本做并发校验；普通站点内容沿用旧协议的最后草稿生效语义。
function contentDraftUsesEntryVersion(key: string) {
  return key === 'rules.center' || key === 'rules.rulings'
}

function contentDraftExpectedVersion(key: string, expectedVersion?: number) {
  return contentDraftUsesEntryVersion(key) ? expectedVersion : undefined
}

async function saveContentDraftWithRecovery(key: string, value: string, expectedVersion?: number) {
  const path = `/api/admin/v1/content/${encodeURIComponent(key)}/draft`
  const usesEntryVersion = contentDraftUsesEntryVersion(key)
  let idempotencyKey = commandKey('draft')
  try {
    return await platformRequest<ContentEntry>(path, {
      method: 'PUT', body: JSON.stringify(commandBody('draft', {
        value, expectedVersion: contentDraftExpectedVersion(key, expectedVersion), idempotencyKey,
      })),
    })
  } catch (error) {
    if (!usesEntryVersion || !isContentVersionConflict(error)) throw error
    // 规则资料与裁定草稿按内容行版本保护。冲突时只重读当前行版本，
    // 保留用户完整的本地值，并以新幂等键重放一次；普通站点内容沿用旧协议，
    // 不携带内容行版本，避免误用平台全局版本校验。
    const current = await platformRequest<ContentEntry>(`/api/admin/content/${encodeURIComponent(key)}`)
    idempotencyKey = commandKey('draft-rebase')
    return await platformRequest<ContentEntry>(path, {
      method: 'PUT', body: JSON.stringify(commandBody('draft-rebase', {
        value, expectedVersion: current.version, idempotencyKey,
      })),
    })
  }
}

async function saveContentDraftBatchWithRecovery(items: { key: string; value: string; expectedVersion?: number }[]) {
  const path = '/api/admin/v1/content/draft-batch'
  let idempotencyKey = commandKey('draft-batch')
  const send = (nextItems: typeof items, prefix: string) => platformRequest<ContentEntry[]>(path, {
    method: 'POST', body: JSON.stringify(commandBody(prefix, { items: nextItems, idempotencyKey })),
  })
  try {
    return await send(items, 'draft-batch')
  } catch (error) {
    if (!isContentVersionConflict(error)) throw error
    const current = await Promise.all(items.map(item =>
      platformRequest<ContentEntry>(`/api/admin/content/${encodeURIComponent(item.key)}`)))
    idempotencyKey = commandKey('draft-batch-rebase')
    return await send(items.map((item, index) => ({ ...item, expectedVersion: current[index].version })),
      'draft-batch-rebase')
  }
}

function analyticsUtcDate(value: string | undefined) {
  if (!value?.trim()) return undefined
  const day = value.trim()
  const date = new Date(`${day}T00:00:00Z`)
  if (!/^\d{4}-\d{2}-\d{2}$/.test(day) || day.startsWith('0000-')
    || !Number.isFinite(date.getTime()) || date.toISOString().slice(0, 10) !== day)
    throw new Error('统计日期必须为有效的 YYYY-MM-DD 自然日')
  return day
}

export function analyticsDateBoundary(value: string | undefined, inclusiveEnd = false, beijing = false) {
  if (!value) return undefined
  // Explicit instants already describe the requested boundary, including any offset.
  if (/^\d{4}-\d{2}-\d{2}T.*(?:Z|[+-]\d{2}:\d{2})$/i.test(value) && Number.isFinite(Date.parse(value))) {
    analyticsUtcDate(value.slice(0, 10))
    return value
  }
  const day = analyticsUtcDate(value)
  if (!day) return undefined
  const midnight = new Date(day + 'T00:00:00Z')
  if (inclusiveEnd) {
    if (day === '9999-12-31') throw new Error('统计结束日期超出范围')
    midnight.setUTCDate(midnight.getUTCDate() + 1)
  }
  // Calendar inputs on the balance surface use Beijing midnight regardless of the browser zone.
  if (beijing) {
    midnight.setUTCHours(-8)
    if (!midnight.getUTCFullYear()) throw new Error('统计开始日期超出范围')
  }
  return midnight.toISOString()
}

export function localDateBoundary(value: string | undefined, inclusiveEnd = false) {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return value
  const [year, month, day] = value.split('-').map(Number)
  const boundary = new Date(year, month - 1, day + (inclusiveEnd ? 1 : 0), 0, 0, 0, 0)
  return boundary.toISOString()
}

function balanceURL(query: import('./site/balanceOverview').BalanceScope, extra: Record<string,string> = {}) {
  const params = new URLSearchParams({view:'balance', effectVersion:query.effectVersion,
    minimumSampleSize:String(query.minimumSample), ...extra})
  if (extra.group !== 'versions') {
    if (query.latest) params.set('prepared', 'latest')
    else if (query.frozen) params.set('prepared', 'snapshot')
  }
  if (query.from) params.set('fromUtc', analyticsDateBoundary(query.from, false, query.beijing)!)
  if (query.to) params.set('toUtc', analyticsDateBoundary(query.to, true, query.beijing)!)
  if (query.seasonId) params.set('seasonId',query.seasonId)
  if (query.excludeOutcomes) params.set('excludeOutcomes',query.excludeOutcomes)
  return '/api/admin/analytics/cards?' + params
}

export const adminApi = {
  rankedIntegrityAudits: (query: { accountId?: string; matchId?: string; reviewOnly?: boolean; limit?: number } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '' && value !== false) params.set(key, String(value)) })
    return platformRequest<RankedIntegrityAudit[]>(`/api/admin/ranked/integrity-audits${params.size ? `?${params}` : ''}`)
  },
  matches: (query: { cursor?: string; limit?: number; from?: string; to?: string; mode?: string; status?: string; player?: string; masterId?: string; opponentMasterId?: string; cardId?: string; factKind?: string } = {}) => {
    const params = new URLSearchParams()
    const mapped = { ...query, modeId: query.mode, fromUtc: localDateBoundary(query.from), toUtc: localDateBoundary(query.to, true) }
    ;['mode', 'from', 'to'].forEach(key => delete (mapped as Record<string, unknown>)[key])
    Object.entries(mapped).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminMatchPage>(`/api/admin/matches${params.size ? `?${params}` : ''}`)
  },
  match: (matchId: string) => platformRequest<AdminMatchDetail>(`/api/admin/matches/${encodeURIComponent(matchId)}`),
  replayPage: (matchId: string, cursor?: string, limit = 50, signal?: AbortSignal) => {
    const params = new URLSearchParams({ limit: String(Math.max(1, Math.min(100, limit))) })
    if (cursor) params.set('cursor', cursor)
    params.set('align', 'checkpoint')
    return platformRequest<AdminReplayPage>(`/api/admin/matches/${encodeURIComponent(matchId)}/replay?${params}`, { signal })
  },
  playerMatches: (accountId: string, query: { cursor?: string; limit?: number; from?: string; to?: string; mode?: string; status?: string } = {}) => {
    const params = new URLSearchParams()
    const mapped = { ...query, modeId: query.mode, fromUtc: localDateBoundary(query.from), toUtc: localDateBoundary(query.to, true) }
    ;['mode', 'from', 'to'].forEach(key => delete (mapped as Record<string, unknown>)[key])
    Object.entries(mapped).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminMatchPage>(`/api/admin/players/${encodeURIComponent(accountId)}/matches${params.size ? `?${params}` : ''}`)
  },
  balanceLab: (query: import('./site/balanceOverview').BalanceScope, options: import('./site/balanceLab').LabOptions, signal?:AbortSignal) =>
    platformRequest<import('./site/balanceLab').LabReport>(balanceURL({...query, latest:false, frozen:false}, {view:'lab', lab:JSON.stringify(options)}), {signal,reliability:{maxAttempts:1}}),
  balanceOverview: (query: import('./site/balanceOverview').BalanceScope, signal?:AbortSignal) =>
    platformRequest<import('./site/balanceOverview').BalanceReport>(balanceURL(query), {signal,reliability:{maxAttempts:1}}),
  balanceVersions: (query: import('./site/balanceOverview').BalanceScope, page: number, signal?:AbortSignal) =>
    platformRequest<{ page: number; total: number; items: {
      effectVersion: string; environment: string; matches: number; samples: number
      firstUtc: string; lastUtc: string; rulesVersion?: string | null; seasonId?: string | null
    }[] }>(balanceURL(query, { group: 'versions', slice: String(page) }), {signal,reliability:{maxAttempts:1}}),
  balanceResearch: <T>(query: import('./site/balanceOverview').BalanceScope, group: string, page: number, snapshot: string, order: Record<string,string> = {}, signal?:AbortSignal) =>
    platformRequest<T>(balanceURL(query, { ...order, group, slice: String(page), snapshot }), {signal,reliability:{maxAttempts:1}}),
  balanceCards: (query: import('./site/balanceOverview').BalanceScope & {masterId?:string}, group: string, page: number, snapshot: string, order: Record<string,string> = {}, signal?:AbortSignal) =>
    platformRequest<import('./site/balanceOverview').BalanceSlice>(balanceURL(query, {
      ...order, group, slice: String(page), ...(query.masterId ? {masterId:query.masterId} : {snapshot})
    }), {signal,reliability:{maxAttempts:1}}),
  cardAnalytics: (query: { beijing?: boolean; excludeOutcomes?: string; cursor?: string; page?: number; limit?: number; sort?: string; direction?: 'asc'|'desc'; from?: string; to?: string; mode?: string; masterId?: string; opponentMasterId?: string; initiative?: string; rulesVersion?: string; effectVersion?: string; seasonId?: string; search?: string; minimumSample?: number } = {}) => {
    const params = new URLSearchParams()
    const mapped = { ...query, modeId: query.mode, fromUtc: analyticsDateBoundary(query.from, false, query.beijing), toUtc: analyticsDateBoundary(query.to, true, query.beijing), minimumSampleSize: query.minimumSample }
    ;['mode', 'from', 'to', 'minimumSample', 'beijing', 'latest', 'frozen'].forEach(key => delete (mapped as Record<string, unknown>)[key])
    Object.entries(mapped).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminCardAnalyticsPage>(`/api/admin/analytics/cards${params.size ? `?${params}` : ''}`)
  },
  cardAnalyticsDetail: (cardId: string, query: { beijing?: boolean; excludeOutcomes?: string; from?: string; to?: string; mode?: string; masterId?: string; opponentMasterId?: string; initiative?: string; rulesVersion?: string; effectVersion?: string; seasonId?: string; minimumSample?: number } = {}) => {
    const params = new URLSearchParams()
    const mapped = { ...query, modeId: query.mode, fromUtc: analyticsDateBoundary(query.from, false, query.beijing), toUtc: analyticsDateBoundary(query.to, true, query.beijing), minimumSampleSize: query.minimumSample }
    ;['mode', 'from', 'to', 'minimumSample', 'beijing', 'latest', 'frozen'].forEach(key => delete (mapped as Record<string, unknown>)[key])
    Object.entries(mapped).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminCardAnalyticsDetail>(`/api/admin/analytics/cards/${encodeURIComponent(cardId)}${params.size ? `?${params}` : ''}`)
  },
  masterProjection: <T>(view: 'previous' | 'study', query: {
    from: string; to: string; masterId?: string; opponentMasterId?: string; initiative?: string
    effectVersion: string; seasonId?: string; minimumSample: number; excludeOutcomes?: string
    beijing?: boolean; focusCard?: string; companion?: string; page?: number; sort?: string; direction?: string
  }) => {
    const { from, to, beijing, minimumSample, ...filters } = query
    const params = new URLSearchParams({ view, minimumSampleSize: String(minimumSample) })
    Object.entries({ ...filters, fromUtc: analyticsDateBoundary(from, false, beijing), toUtc: analyticsDateBoundary(to, true, beijing) })
      .forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<T>(`/api/admin/analytics/masters?${params}`)
  },
  masterAnalytics: (query: { beijing?: boolean; excludeOutcomes?: string; from?: string; to?: string; masterId?: string; opponentMasterId?: string; initiative?: string
    rulesVersion?: string; effectVersion?: string; seasonId?: string; minimumSample?: number; sort?: string
    disasterMode?: string; disasterPoolId?: string; disasterOrigin?: string } = {}) => {
    const params = new URLSearchParams()
    const mapped = { ...query, fromUtc: analyticsDateBoundary(query.from, false, query.beijing), toUtc: analyticsDateBoundary(query.to, true, query.beijing), minimumSampleSize: query.minimumSample }
    ;['from', 'to', 'minimumSample', 'beijing', 'latest', 'frozen'].forEach(key => delete (mapped as Record<string, unknown>)[key])
    Object.entries(mapped).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminMasterAnalyticsReport>(`/api/admin/analytics/masters${params.size ? `?${params}` : ''}`)
  },
  globalAnalytics: (query: { from?: string; to?: string } = {}) => {
    const params = new URLSearchParams()
    const from = analyticsUtcDate(query.from); const to = analyticsUtcDate(query.to)
    if (from) params.set('fromDate', from); if (to) params.set('toDate', to)
    return platformRequest<AdminGlobalAnalyticsReport>(`/api/admin/analytics/global${params.size ? `?${params}` : ''}`)
  },
  accounts: () => platformRequest<PlatformAccount[]>('/api/admin/accounts'),
  accountsPage: (query: AdminAccountFilters & { page?: number; pageSize?: number; search?: string; deleted?: boolean } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminAccountPage>(`/api/admin/accounts/query${params.size ? `?${params}` : ''}`)
  },
  setAccountDirector: (id: string, granted: boolean, reason: string, expectedPermissionVersion: number) => {
    if (adminSample.revision) throw new Error('验收样本不能变更导播资格')
    return platformRequest<PlatformAccount>(`/api/admin/accounts/${encodeURIComponent(id)}/director`, {
      method: 'POST', body: JSON.stringify({ granted, reason, expectedPermissionVersion }),
    })
  },
  account: (id: string) => platformRequest<PlatformAccount>(`/api/admin/accounts/${encodeURIComponent(id)}`),
  accountTournamentReputation: (id: string, query: TournamentReputationQuery = {}) => {
    const params = new URLSearchParams({ page: String(query.page ?? 1), pageSize: String(query.pageSize ?? 20) })
    if (query.expectedRevision !== undefined) params.set('expectedRevision', String(query.expectedRevision))
    return platformRequest<TournamentReputationPage>(`/api/admin/accounts/${encodeURIComponent(id)}/tournament-reputation?${params}`)
  },
  previewAccountTournamentReputationRevoke: (id: string, eventId: string, reason: string, expectedReputationRevision: number) =>
    platformRequest<TournamentReputationRevokePreview>(`/api/admin/accounts/${encodeURIComponent(id)}/tournament-reputation/${encodeURIComponent(eventId)}/revoke/preview`, {
      method: 'POST', body: JSON.stringify({ reason, expectedReputationRevision }),
    }),
  revokeAccountTournamentReputation: (id: string, eventId: string, command: TournamentReputationRevokeCommand) =>
    platformRequest<{ applied: boolean; alreadyApplied: boolean; score: number; revision: number }>(`/api/admin/accounts/${encodeURIComponent(id)}/tournament-reputation/${encodeURIComponent(eventId)}/revoke`, {
      method: 'POST', body: JSON.stringify(command),
    }),
  accountRankedRestriction: (id: string) => platformRequest<AccountRankedRestriction>(`/api/admin/accounts/${encodeURIComponent(id)}/ranked-restriction`),
  setAccountRankedRestriction: (id: string, restrictionDays: number, command: AccountRankedRestrictionCommand) =>
    platformRequest<AccountRankedRestrictionOperation>(`/api/admin/accounts/${encodeURIComponent(id)}/ranked-restriction`, {
      method: 'PUT', body: JSON.stringify(commandBody('ranked-restriction', { ...command, restrictionDays })),
    }),
  clearAccountRankedRestriction: (id: string, command: AccountRankedRestrictionCommand) =>
    platformRequest<AccountRankedRestrictionOperation>(`/api/admin/accounts/${encodeURIComponent(id)}/ranked-restriction/clear`, {
      method: 'POST', body: JSON.stringify(commandBody('ranked-restriction-clear', { ...command })),
    }),
  setRole: (id: string, role: 'player' | 'admin', expectedVersion?: number) => platformRequest<RoleCommandResult>(`/api/admin/accounts/${encodeURIComponent(id)}/role`, { method: 'PUT', body: JSON.stringify(commandBody('role', { role, expectedVersion })) }),
  setAccountStatus: (id: string, disabled: boolean, reason: string, expectedVersion?: number) => platformRequest<AccountStatusOperation>(`/api/admin/accounts/${encodeURIComponent(id)}/status`, {
    method: 'PUT', body: JSON.stringify(commandBody('account-status', { disabled, reason, expectedVersion })),
  }),
  resetAccountPassword: (id: string, reason: string, expectedVersion?: number, dryRun = false) => platformRequest<AdminPasswordReset>(`/api/admin/accounts/${encodeURIComponent(id)}/reset-password`, {
    method: 'POST', body: JSON.stringify(commandBody('account-password-reset', { reason, expectedVersion, dryRun })),
  }),
  deleteAccount: (id: string, reason: string, expectedVersion?: number, dryRun = false) => platformRequest<AccountDeletion>(`/api/admin/accounts/${encodeURIComponent(id)}/delete`, {
    method: 'POST', body: JSON.stringify(commandBody('account-delete', { reason, expectedVersion, dryRun })),
  }),
  sessions: (id: string) => platformRequest<PlatformSession[]>(`/api/admin/accounts/${encodeURIComponent(id)}/sessions`),
  revokeSession: (id: string, sessionId: string) => platformRequest<SessionRevocation>(`/api/admin/accounts/${encodeURIComponent(id)}/sessions/${encodeURIComponent(sessionId)}`, { method: 'DELETE' }),
  revokeSessions: (id: string) => platformRequest<SessionRevocation>(`/api/admin/accounts/${encodeURIComponent(id)}/sessions`, { method: 'DELETE' }),
  bugs: (query: { status?: string; priority?: string; assignee?: string; search?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value) params.set(key, value) })
    return platformRequest<BugReport[]>(`/api/admin/bugs${params.size ? `?${params}` : ''}`)
  },
  updateBug: (id: string, body: Partial<Pick<BugReport, 'status' | 'priority' | 'assignee' | 'adminNotes' | 'fixCommit' | 'regressionTest' | 'deployedVersion' | 'duplicateOf' | 'closureDisposition'>> & { comment?: string; expectedVersion?: number; dryRun?: boolean; reason?: string }) => platformRequest<BugReport>(`/api/admin/bugs/${encodeURIComponent(id)}`, { method: 'PATCH', body: JSON.stringify(commandBody('bug', body)) }),
  bugsPage: (query: { page?: number; pageSize?: number; status?: string; priority?: string; assignee?: string; search?: string; includeDetails?: boolean } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminBugPage>(`/api/admin/bugs/query${params.size ? `?${params}` : ''}`)
  },
  bugDetail: (id: string) => platformRequest<BugReport>(`/api/admin/bugs/${encodeURIComponent(id)}`),
  getContent: (key: string) => platformRequest<ContentEntry>(`/api/admin/content/${encodeURIComponent(key)}`),
  articles: (query: { status?: string; category?: string; search?: string; kind?: SiteContentKind } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value) params.set(key, value) })
    return platformRequest<Article[]>(`/api/admin/articles${params.size ? `?${params}` : ''}`)
  },
  saveArticle: (article: Partial<Article> & ArticleDraft) => {
    const body = { title: article.title, summary: article.summary, body: article.body, category: article.category,
      coverUrl: article.coverUrl, link: article.link, slug: article.slug, pinned: article.pinned,
      publishAt: article.publishAt || null, expectedRevision: article.id ? article.revision : undefined,
      kind: article.kind || 'news', categoryId: article.categoryId || null,
      mediaAssetId: article.mediaAssetId || null, sortOrder: article.sortOrder || 0,
      videoAuthorName: article.videoAuthorName || '' }
    return article.id
      ? platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(article.id)}`, { method: 'PUT', body: JSON.stringify(body) })
      : platformRequest<Article>('/api/admin/articles', { method: 'POST', body: JSON.stringify(body) })
  },
  publishArticle: (id: string) => platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(id)}/publish`, { method: 'POST' }),
  withdrawArticle: (id: string) => platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(id)}/withdraw`, { method: 'POST' }),
  archiveArticle: (id: string) => platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(id)}/archive`, { method: 'POST' }),
  restoreArticle: (id: string) => platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(id)}/restore`, { method: 'POST' }),
  articleRevisions: (id: string) => platformRequest<ArticleRevision[]>(`/api/admin/articles/${encodeURIComponent(id)}/revisions`),
  restoreArticleRevision: (id: string, revision: number) => platformRequest<Article>(`/api/admin/articles/${encodeURIComponent(id)}/revisions/${revision}/restore`, { method: 'POST' }),
  previewModianUpdates: () => platformRequest<ModianImportPreview>('/api/admin/articles/modian/preview', { cache: 'no-store' }),
  importModianUpdates: (body: { updateIds: string[]; categoryId: string; reimportUpdateIds: string[]; overwriteLocalChangesIds: string[] }, idempotencyKey: string) =>
    platformRequest<ModianImportBatchResult>('/api/admin/articles/modian/import', {
      method: 'POST', headers: { 'Idempotency-Key': idempotencyKey }, body: JSON.stringify(body),
    }),
  siteMediaPolicies: () => platformRequest<SiteMediaPolicy[]>('/api/admin/site/media/policies'),
  siteMedia: (kind?: SiteMediaKind) => platformRequest<SiteMedia[]>(`/api/admin/site/media${kind ? `?kind=${encodeURIComponent(kind)}` : ''}`),
  searchSiteMedia: (options: { kind?: SiteMediaKind; search?: string; page?: number; pageSize?: number; id?: string; ids?: string[] } = {}) => {
    const query = new URLSearchParams()
    if (options.kind) query.set('kind', options.kind)
    if (options.search) query.set('search', options.search)
    if (options.id) query.set('id', options.id)
    if (options.ids) query.set('ids', options.ids.join(','))
    query.set('page', String(options.page ?? 1))
    query.set('pageSize', String(options.pageSize ?? 24))
    return platformRequest<SiteMediaSearch>(`/api/admin/site/media/search?${query}`)
  },
  uploadSiteMedia: (form: FormData) => platformRequest<SiteMedia>('/api/admin/site/media', { method: 'POST', body: form }),
  deleteSiteMedia: (id: string) => platformRequest<void>(`/api/admin/site/media/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  alternateArts: (includeInactive = true) => platformRequest<AlternateArt[]>(`/api/admin/alternate-arts?includeInactive=${includeInactive}`),
  searchAlternateArts: (query: { name?: string; artCode?: string; baseCard?: string; page?: number; pageSize?: number; includeInactive?: boolean } = {}) => {
    const params = new URLSearchParams()
    if (query.name) params.set('name', query.name)
    if (query.artCode) params.set('artCode', query.artCode)
    if (query.baseCard) params.set('baseCard', query.baseCard)
    params.set('page', String(query.page ?? 1))
    params.set('pageSize', String(query.pageSize ?? 20))
    params.set('includeInactive', String(query.includeInactive ?? true))
    return platformRequest<AlternateArtSearchPage>(`/api/admin/alternate-arts/search?${params}`)
  },
  searchRegularGalleryCards: (query: { name?: string; cardCode?: string; productId?: string; page?: number; pageSize?: number } = {}) => {
    const params = new URLSearchParams()
    if (query.name) params.set('name', query.name)
    if (query.cardCode) params.set('cardCode', query.cardCode)
    if (query.productId) params.set('productId', query.productId)
    params.set('page', String(query.page ?? 1))
    params.set('pageSize', String(query.pageSize ?? 20))
    return platformRequest<AlternateArtSearchPage>(`/api/admin/gallery/regular-cards/search?${params}`)
  },
  serverStorage: () => platformRequest<ServerStorageStatus>('/api/admin/server-storage', { cache: 'no-store' }),
  workbenchSummary: () => platformRequest<AdminWorkbenchSummary>('/api/admin/workbench/summary', { cache: 'no-store' }),
  alternateArtProducts: (includeInactive = true) => platformRequest<AlternateArtProduct[]>(`/api/admin/alternate-art-products?includeInactive=${includeInactive}`),
  saveAlternateArtProduct: (draft: Partial<AlternateArtProduct> & Pick<AlternateArtProduct, 'name'>) => platformRequest<AlternateArtProduct>('/api/admin/alternate-art-products', { method: 'PUT', body: JSON.stringify(draft) }),
  mergeAlternateArtProducts: (draft: { targetProductId: string; sourceProductIds: string[] }) => platformRequest<AlternateArtProductMergeResult>('/api/admin/alternate-art-products/merge', { method: 'POST', body: JSON.stringify(draft) }),
  saveGalleryProductFilterVisibility: (draft: { productId: string; showInGalleryFilter: boolean; releaseOrder?: number }) => platformRequest<AlternateArtProduct>('/api/admin/alternate-art-products/filter-visibility', { method: 'PUT', body: JSON.stringify(draft) }),
  saveAlternateArt: (draft: Partial<AlternateArt> & Pick<AlternateArt, 'artCode' | 'baseCardId' | 'displayName' | 'mediaAssetId'>) => platformRequest<AlternateArt>('/api/admin/alternate-arts', { method: 'PUT', body: JSON.stringify(draft) }),
  alternateArtRarities: (includeInactive = true) => platformRequest<AlternateArtRarity[]>(`/api/admin/alternate-art-rarities?includeInactive=${includeInactive}`),
  saveAlternateArtRarity: (draft: Partial<AlternateArtRarity> & Pick<AlternateArtRarity, 'code' | 'name'>) => platformRequest<AlternateArtRarity>('/api/admin/alternate-art-rarities', { method: 'PUT', body: JSON.stringify(draft) }),
  saveAlternateArtMetadata: (draft: { alternateArtId: string; productIds: string[]; rarityIds: string[]; artist?: string; collaboration?: string }) => platformRequest<AlternateArt>('/api/admin/alternate-arts/metadata', { method: 'PUT', body: JSON.stringify(draft) }),
  saveAlternateArtImage: (draft: { alternateArtId: string; mediaAssetId: string }) => platformRequest<AlternateArt>('/api/admin/alternate-arts/image', { method: 'PUT', body: JSON.stringify(draft) }),
  saveRegularGalleryCardMetadata: (draft: { cardId: string; productIds: string[]; rarityIds: string[]; artist?: string; collaboration?: string }) => platformRequest<AlternateArt>('/api/admin/gallery/regular-cards/metadata', { method: 'PUT', body: JSON.stringify(draft) }),
  saveRegularGalleryCardImage: (draft: { cardId: string; mediaAssetId: string }) => platformRequest<AlternateArt>('/api/admin/gallery/regular-cards/image', { method: 'PUT', body: JSON.stringify(draft) }),
  alternateArtGrants: (username?: string) => platformRequest<AlternateArtGrant[]>(`/api/admin/alternate-art-grants${username ? `?username=${encodeURIComponent(username)}` : ''}`),
  searchAlternateArtGrants: (query: { query?: string; sourceKind?: string; state?: string; page?: number; pageSize?: number } = {}) => {
    const params = new URLSearchParams()
    if (query.query) params.set('query', query.query)
    if (query.sourceKind) params.set('sourceKind', query.sourceKind)
    if (query.state) params.set('state', query.state)
    params.set('page', String(query.page ?? 1))
    params.set('pageSize', String(query.pageSize ?? 20))
    return platformRequest<AlternateArtGrantSearchPage>(`/api/admin/alternate-art-grants/search?${params}`)
  },
  grantAlternateArt: (draft: { alternateArtId: string; accountId: string; sourceKind: AlternateArtGrant['sourceKind']; sourceReference?: string }) => platformRequest<AlternateArtGrant>('/api/admin/alternate-art-grants', { method: 'POST', body: JSON.stringify(draft) }),
  previewAlternateArtRankedParticipants: (draft: { alternateArtId: string; seasonId?: string }) => platformRequest<AlternateArtRankedParticipantDispatchPreview>('/api/admin/alternate-art-grants/ranked-participants/preview', { method: 'POST', body: JSON.stringify(draft) }),
  dispatchAlternateArtRankedParticipants: (draft: { alternateArtId: string; seasonId?: string }) => platformRequest<AlternateArtGrant[]>('/api/admin/alternate-art-grants/ranked-participants/dispatch', { method: 'POST', body: JSON.stringify(draft) }),
  revokeAlternateArtGrant: (id: string) => platformRequest<void>(`/api/admin/alternate-art-grants/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  usernameChangeRequests: (status = '') => platformRequest<UsernameChangeRequest[]>(`/api/admin/username-change-requests${status ? `?status=${encodeURIComponent(status)}` : ''}`),
  reviewUsernameChangeRequest: (id: string, approve: boolean, note = '') => platformRequest<UsernameChangeRequest>(`/api/admin/username-change-requests/${encodeURIComponent(id)}/review`, { method: 'POST', body: JSON.stringify({ approve, note }) }),
  alternateArtAwardRules: () => platformRequest<AlternateArtAwardRule[]>('/api/admin/alternate-art-award-rules'),
  saveAlternateArtAwardRule: (draft: Partial<AlternateArtAwardRule> & Pick<AlternateArtAwardRule, 'alternateArtId' | 'kind' | 'seasonId' | 'eventId' | 'minimumTierIndex'>) => platformRequest<AlternateArtAwardRule>('/api/admin/alternate-art-award-rules', { method: 'PUT', body: JSON.stringify(draft) }),
  dispatchAlternateArtEvent: (ruleId: string, accountIds: string[]) => platformRequest<AlternateArtGrant[]>('/api/admin/alternate-art-award-rules/event-dispatch', { method: 'POST', body: JSON.stringify({ ruleId, accountIds }) }),
  siteCategories: (kind?: SiteContentKind) => platformRequest<SiteCategory[]>(`/api/admin/site/categories${kind ? `?kind=${encodeURIComponent(kind)}` : ''}`),
  saveSiteCategory: (category: Partial<SiteCategory> & Pick<SiteCategory, 'kind' | 'name' | 'slug' | 'sortOrder' | 'active'>) => {
    const body = { kind: category.kind, name: category.name, slug: category.slug, sortOrder: category.sortOrder,
      active: category.active, expectedVersion: category.id ? category.version : undefined }
    return category.id
      ? platformRequest<SiteCategory>(`/api/admin/site/categories/${encodeURIComponent(category.id)}`, { method: 'PUT', body: JSON.stringify(body) })
      : platformRequest<SiteCategory>('/api/admin/site/categories', { method: 'POST', body: JSON.stringify(body) })
  },
  reorderSiteCategories: (kind: SiteContentKind, ids: string[]) => platformRequest<SiteCategory[]>(`/api/admin/site/categories/order/${kind}`, { method: 'PUT', body: JSON.stringify({ ids }) }),
  deleteSiteCategory: (id: string, migrateTo?: string) => platformRequest<void>(`/api/admin/site/categories/${encodeURIComponent(id)}${migrateTo ? `?migrateTo=${encodeURIComponent(migrateTo)}` : ''}`, { method: 'DELETE' }),
  saveContentDraft: saveContentDraftWithRecovery,
  saveContentDraftBatch: saveContentDraftBatchWithRecovery,
  previewContent: (keys: string[]) => platformRequest<ContentBatchPreview>('/api/admin/v1/content/preview', { method: 'POST', body: JSON.stringify({ keys }) }),
  publishContent: (keys: string[], dryRun = false) => platformRequest<AdminCommandAccepted | ContentBatchOperation>('/api/admin/v1/content/publish', { method: 'POST', body: JSON.stringify(commandBody('content-publish', { keys, dryRun })) }),
  publishRuleItem: (key: 'rules.rulings' | 'rules.center', collection: string, itemId: string, expectedVersion?: number) => platformRequest<ContentEntry>('/api/admin/rule-items/publish', {
    method: 'POST', body: JSON.stringify(commandBody('rule-item-publish', { key, collection, itemId, expectedVersion })),
  }),
  publishRuleItemsBatch: (items: RuleItemPublishTarget[], rulingsVersion?: number, centerVersion?: number) => platformRequest<RuleItemsPublishResult>('/api/admin/rule-items/publish-batch', {
    method: 'POST', body: JSON.stringify(commandBody('rule-items-publish-batch', {
      items, rulingsVersion, centerVersion, reason: '管理员确认批量发布待审核规则中心与 FAQ 裁定项',
    })),
  }),
  createRuleItem: (collection: string, expectedVersion: number) => platformRequest<ContentEntry>('/api/admin/rule-items/create', {
    method: 'POST', body: JSON.stringify(commandBody('rule-item-create', { key: 'rules.center', collection, expectedVersion })),
  }),
  deleteRuleItem: (collection: string, itemId: string, expectedVersion: number) => platformRequest<ContentEntry>('/api/admin/rule-items/delete', {
    method: 'POST', body: JSON.stringify(commandBody('rule-item-delete', { key: 'rules.center', collection, itemId, expectedVersion,
      reason: '管理员确认删除规则资料子板块，并同步移除公开快照' })),
  }),
  contentBatches: (options?: { summaryOnly: true } | { batchId: string }) => {
    const query = !options ? '' : 'batchId' in options
      ? `?batchId=${encodeURIComponent(options.batchId)}` : '?summaryOnly=true'
    return platformRequest<ContentBatch[]>(`/api/admin/v1/content/batches${query}`)
  },
  rollbackContent: (batchId: string, dryRun = false) => platformRequest<AdminCommandAccepted | ContentBatchOperation>('/api/admin/v1/content/rollback', { method: 'POST', body: JSON.stringify(commandBody('content-rollback', { batchId, dryRun })) }),
  effectAtoms: () => platformRequest<EffectAtomDescriptor[]>('/api/admin/effect-atoms'),
  effectCoverage: () => platformRequest<AtomicCoverage>('/api/admin/effects/coverage'),
  effects: (query: { search?: string; status?: string; product?: string; atomKind?: string; page?: number; pageSize?: number } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AtomicEffectPage>(`/api/admin/effects${params.size ? `?${params}` : ''}`)
  },
  effect: (cardId: string) => platformRequest<AtomicCardEffect>(`/api/admin/effects/${encodeURIComponent(cardId)}`),
  effectWorkbenchStyles: () => platformRequest<EffectPresentationStyle[]>('/api/admin/effect-workbench/styles'),
  effectWorkbench: (cardId: string) => platformRequest<EffectWorkbenchView>(`/api/admin/effects/${encodeURIComponent(cardId)}/workbench`),
  saveEffectWorkbench: (cardId: string, draft: EffectWorkbenchDraft, expectedVersion: number, reason: string) => platformRequest<EffectWorkbenchView>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/workbench/draft`, {
    method: 'PUT', body: JSON.stringify({ draft, expectedVersion, reason }),
  }),
  validateEffectWorkbench: (cardId: string, expectedVersion: number) => platformRequest<EffectWorkbenchView>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/workbench/validate`, {
    method: 'POST', body: JSON.stringify({ expectedVersion }),
  }),
  reviewEffectWorkbench: (cardId: string, expectedVersion: number, reason: string) => platformRequest<EffectWorkbenchView>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/workbench/review`, {
    method: 'POST', body: JSON.stringify({ expectedVersion, reason }),
  }),
  publishEffectWorkbench: (cardId: string, expectedVersion: number, reason: string) => platformRequest<EffectWorkbenchView>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/workbench/publish`, {
    method: 'POST', body: JSON.stringify({ expectedVersion, reason }),
  }),
  rollbackEffectWorkbench: (cardId: string, expectedVersion: number, versionId: string, reason: string) => platformRequest<EffectWorkbenchView>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/workbench/rollback`, {
    method: 'POST', body: JSON.stringify({ expectedVersion, versionId, reason }),
  }),
  reviewEffect: (cardId: string, body: { abilityId?: string; status: string; note?: string }) => platformRequest<EffectReview>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/review`, { method: 'PUT', body: JSON.stringify(commandBody('effect-review', body)) }),
  saveEffectPresentation: (cardId: string, sceneId: string, text: string) => platformRequest<EffectPresentationScene>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/presentations/${encodeURIComponent(sceneId)}`, {
    method: 'PUT', body: JSON.stringify(commandBody('effect-presentation', { text, reason: '更新卡牌动效文案' })),
  }),
  restoreEffectPresentation: (cardId: string, sceneId: string) => platformRequest<EffectPresentationScene>(`/api/admin/v1/effects/${encodeURIComponent(cardId)}/presentations/${encodeURIComponent(sceneId)}/restore`, {
    method: 'POST', body: JSON.stringify(commandBody('effect-presentation-restore', { reason: '恢复默认卡牌动效文案' })),
  }),
  releaseArtifacts: () => platformRequest<VerifiedReleaseArtifact[]>('/api/admin/v1/releases/artifacts'),
  releaseEnvironments: () => platformRequest<ReleaseEnvironment[]>('/api/admin/v1/releases/environments'),
  releaseRuns: (query: { environment?: string; status?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value) params.set(key, value) })
    return platformRequest<ReleaseRun[]>(`/api/admin/v1/releases/runs${params.size ? `?${params}` : ''}`)
  },
  releaseRun: (id: string) => platformRequest<ReleaseRun>(`/api/admin/v1/releases/runs/${encodeURIComponent(id)}`),
  deployRelease: (artifactId: string, environment: string, expectedVersion: number, dryRun: boolean, reason: string) => platformRequest<AdminCommandAccepted | ReleaseOperation>('/api/admin/v1/releases/deploy', {
    method: 'POST', body: JSON.stringify(commandBody('release-deploy', { artifactId, environment, expectedVersion, dryRun, reason })),
  }),
  rollbackRelease: (targetRunId: string, expectedVersion: number, dryRun: boolean, reason: string) => platformRequest<AdminCommandAccepted | ReleaseOperation>('/api/admin/v1/releases/rollback', {
    method: 'POST', body: JSON.stringify(commandBody('release-rollback', { targetRunId, expectedVersion, dryRun, reason })),
  }),
  commands: (query: { status?: string; type?: string; actorId?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value) params.set(key, value) })
    return platformRequest<AdminCommand[]>(`/api/admin/v1/commands${params.size ? `?${params}` : ''}`)
  },
  command: (id: string) => platformRequest<AdminCommand>(`/api/admin/v1/commands/${encodeURIComponent(id)}`),
  commandsPage: (query: { page?: number; pageSize?: number; status?: string; type?: string; actorId?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<AdminCommandPage>(`/api/admin/v1/commands/query${params.size ? `?${params}` : ''}`)
  },
  approvals: (status = 'requested') => platformRequest<AdminApproval[]>(`/api/admin/v1/approvals?status=${encodeURIComponent(status)}`),
  reviewApproval: (commandId: string, decision: 'approve' | 'reject', reason = '') => platformRequest<AdminCommand>(`/api/admin/v1/approvals/${encodeURIComponent(commandId)}`, { method: 'POST', body: JSON.stringify({ decision, reason }) }),
  securityStatus: () => platformRequest<SecurityStatus>('/api/admin/v1/security/status'),
  auditArchives: () => platformRequest<AuditArchiveSegment[]>('/api/admin/v1/security/audit-archives'),
  archiveAudit: (retentionDays: number, expectedVersion: number, dryRun: boolean, reason: string) => platformRequest<AdminCommandAccepted | AuditArchiveOperation>('/api/admin/v1/security/audit-archives', {
    method: 'POST', body: JSON.stringify(commandBody('audit-archive', { retentionDays, expectedVersion, dryRun, reason })),
  }),
  rehearseAuditRecovery: () => platformRequest<AuditArchiveRecovery>('/api/admin/v1/security/audit-recovery-rehearsal', { method: 'POST' }),
  audit: (query: string | { category?: string; outcome?: string; actorId?: string; commandId?: string; correlationId?: string } = '') => {
    const filters = typeof query === 'string' ? { category: query } : query
    const params = new URLSearchParams()
    Object.entries(filters).forEach(([key, value]) => { if (value) params.set(key, value) })
    return platformRequest<AdminAudit[]>(`/api/admin/v1/audit${params.size ? `?${params}` : ''}`)
  },
  operationsConfig: () => platformRequest<OperationsConfigView>('/api/admin/operations/config'),
  operationsSection: (section: OperationsConfigSection) =>
    platformRequest<OperationsSectionView>(`/api/admin/operations/config/sections/${encodeURIComponent(section)}`),
  operationsSectionHistory: (section: OperationsConfigSection, limit = 50) =>
    platformRequest<OperationsSectionVersion[]>(`/api/admin/operations/config/sections/${encodeURIComponent(section)}/history?limit=${Math.max(1, Math.min(200, limit))}`),
  previewOperationsSection: (section: OperationsConfigSection, config: OperationsSectionPayload,
    expectedRevision: number, expectedFieldRevisions: Record<string, number>) =>
    platformRequest<OperationsSectionPreview>(`/api/admin/operations/config/sections/${encodeURIComponent(section)}/preview`, {
      method: 'POST', body: JSON.stringify({ config, expectedRevision, expectedFieldRevisions }),
    }),
  applyOperationsSection: (section: OperationsConfigSection, config: OperationsSectionPayload,
    expectedRevision: number, expectedFieldRevisions: Record<string, number>, reason: string,
    idempotencyKey?: string) => platformRequest<OperationsSectionOperation>(
      `/api/admin/operations/config/sections/${encodeURIComponent(section)}`, {
        method: 'PUT', body: JSON.stringify(commandBody('operations-section', {
          config, expectedRevision, expectedFieldRevisions, reason, idempotencyKey,
        })),
      }),
  rollbackOperationsSection: (section: OperationsConfigSection, versionId: string,
    expectedRevision: number, reason: string, idempotencyKey?: string) =>
    platformRequest<OperationsSectionOperation>(
      `/api/admin/operations/config/sections/${encodeURIComponent(section)}/rollback`, {
        method: 'POST', body: JSON.stringify(commandBody('operations-section-rollback', {
          versionId, expectedRevision, reason, idempotencyKey,
        })),
      }),
  seasonCatalog: () => platformRequest<SeasonCatalog>('/api/admin/seasons'),
  previewSeasonDefinition: (definitionId: string, draft: SeasonDefinitionDraft,
    expectedRevision: number, expectedVersion: number) => platformRequest<SeasonDefinitionPreview>(
      `/api/admin/seasons/${encodeURIComponent(definitionId)}/preview`, {
        method: 'POST', body: JSON.stringify({ draft, expectedRevision, expectedVersion }),
      }),
  applySeasonDefinition: (definitionId: string, draft: SeasonDefinitionDraft,
    expectedRevision: number, expectedVersion: number, previewToken: string,
    reason: string, idempotencyKey: string) => platformRequest<SeasonDefinitionOperation>(
      `/api/admin/seasons/${encodeURIComponent(definitionId)}`, {
        method: 'PUT', body: JSON.stringify({ draft, expectedRevision, expectedVersion,
          previewToken, reason, idempotencyKey }),
      }),
  createSeasonDraft: (expectedCurrentRevision: number, expectedVersion: number,
    reason: string, idempotencyKey: string) => platformRequest<SeasonDefinitionView>(
      '/api/admin/seasons/draft', {
        method: 'POST', body: JSON.stringify({ expectedCurrentRevision, expectedVersion,
          reason, idempotencyKey }),
      }),
  deleteSeasonDraft: (definitionId: string, expectedRevision: number,
    expectedVersion: number, reason: string, idempotencyKey: string) => platformRequest<void>(
      `/api/admin/seasons/draft/${encodeURIComponent(definitionId)}`, {
        method: 'DELETE', body: JSON.stringify({ expectedRevision, expectedVersion,
          reason, idempotencyKey }),
      }),
  previewSeasonActivation: (definitionId: string, expectedCurrentRevision: number,
    expectedDraftRevision: number, expectedVersion: number) =>
    platformRequest<SeasonActivationImpactPreview>(
      `/api/admin/seasons/draft/${encodeURIComponent(definitionId)}/activation-preview`, {
        method: 'POST', body: JSON.stringify({ expectedCurrentRevision,
          expectedDraftRevision, expectedVersion }),
      }),
  armSeasonActivation: (definitionId: string, expectedCurrentRevision: number,
    expectedDraftRevision: number, expectedVersion: number, impactPreviewToken: string,
    reason: string, idempotencyKey: string) => platformRequest<SeasonDefinitionView>(
      `/api/admin/seasons/draft/${encodeURIComponent(definitionId)}/arm`, {
        method: 'POST', body: JSON.stringify({ expectedCurrentRevision, expectedDraftRevision,
          expectedVersion, impactPreviewToken, reason, idempotencyKey }),
      }),
  disarmSeasonActivation: (definitionId: string, expectedDraftRevision: number,
    expectedPlanGeneration: number, disarmGuardToken: string, expectedVersion: number,
    reason: string, idempotencyKey: string) =>
    platformRequest<SeasonDefinitionView>(
      `/api/admin/seasons/draft/${encodeURIComponent(definitionId)}/disarm`, {
        method: 'POST', body: JSON.stringify({ expectedDraftRevision, expectedPlanGeneration,
          disarmGuardToken, expectedVersion, reason, idempotencyKey }),
      }),
  operationsHistory: (limit = 50) => platformRequest<OperationsConfigVersion[]>(`/api/admin/operations/config/history?limit=${Math.max(1, Math.min(200, limit))}`),
  previewOperationsConfig: (config: OperationsConfigPayload, expectedVersion?: number) => platformRequest<OperationsConfigPreview>('/api/admin/operations/config/preview', {
    method: 'POST', body: JSON.stringify({ config, expectedVersion }),
  }),
  applyOperationsConfig: (config: OperationsConfigPayload, reason: string, expectedVersion: number | undefined,
    crossSectionReplaceIntent: 'replace-all-operations-sections') => platformRequest<OperationsConfigOperation>('/api/admin/operations/config', {
    method: 'PUT', body: JSON.stringify(commandBody('operations-config', { config, reason, expectedVersion, crossSectionReplaceIntent })),
  }),
  rollbackOperationsConfig: (versionId: string, reason: string, expectedVersion: number | undefined,
    crossSectionReplaceIntent: 'replace-all-operations-sections') => platformRequest<OperationsConfigOperation>('/api/admin/operations/config/rollback', {
    method: 'POST', body: JSON.stringify(commandBody('operations-rollback', { versionId, reason, expectedVersion, crossSectionReplaceIntent })),
  }),
  startServer: (reason: string, expectedVersion?: number) => platformRequest<ServerStartOperation>('/api/admin/operations/server/start', {
    method: 'POST', body: JSON.stringify(commandBody('operations-server-start', { reason, expectedVersion })),
  }),
  runtimeStatus: () => platformRequest<RuntimeStatus>('/api/admin/runtime/status'),
  beginImmediateMaintenance: (expectedDurationHours: number, reason: string, expectedVersion: number) => platformRequest<ImmediateMaintenanceOperation>('/api/admin/operations/server/maintenance', {
    method: 'POST', body: JSON.stringify(commandBody('operations-immediate-maintenance', { expectedDurationHours, reason, expectedVersion })),
  }),
  endImmediateMaintenance: (reason: string, expectedVersion: number) => platformRequest<ImmediateMaintenanceOperation>('/api/admin/operations/server/maintenance/end', {
    method: 'POST', body: JSON.stringify(commandBody('operations-immediate-maintenance-end', { reason, expectedVersion })),
  }),
  rankedConfig: () => platformRequest<RankedConfig>('/api/admin/ranked/config'),
  saveRankedConfig: (config: RankedConfig, reason: string) => platformRequest<RankedConfig>('/api/admin/ranked/config', { method: 'PUT', body: JSON.stringify({ config, reason }) }),
  deleteRankedBroadcast: (id: string) => platformRequest<void>(`/api/admin/ranked/broadcasts/${encodeURIComponent(id)}`, { method: 'DELETE' }),
}

export const rankedApi = {
  overview: () => platformRequest<RankedOverview>('/api/ranked/me'),
  selectFaction: (faction: 'order' | 'chaos' | 'fate') => platformRequest<RankedProfile>('/api/ranked/faction', { method: 'POST', body: JSON.stringify({ faction }) }),
  selectTitle: (title?: string) => platformRequest<RankedProfile>('/api/ranked/title', { method: 'POST', body: JSON.stringify({ title: title || null }) }),
  leaderboard: (faction = '', range: '7d' | '30d' | 'season' = 'season') => {
    const params = new URLSearchParams({ range })
    if (faction) params.set('faction', faction)
    return platformRequest<{ players: RankedLeaderboardEntry[]; analytics: RankedAnalytics; rangeLimited?: boolean }>(`/api/rankings?${params}`)
  },
  history: (limit = 500) => platformRequest<RankedSeasonHistory>(`/api/rankings/history?limit=${limit}`),
  broadcasts: (limit = 30) => platformRequest<RankedBroadcast[]>(`/api/ranked/broadcasts?limit=${limit}`),
  broadcastSettings: () => platformRequest<RankedBroadcastConfig>('/api/ranked/broadcasts/settings'),
  claimBroadcast: (subscriptionStartedAt?: string) => {
    const params = subscriptionStartedAt ? `?subscriptionStartedAt=${encodeURIComponent(subscriptionStartedAt)}` : ''
    return platformRequest<RankedBroadcastClaim | null>(`/api/ranked/broadcasts/claim${params}`, { method: 'POST' })
  },
  completeBroadcast: (id: string, claimToken: string) => platformRequest<{ completed: boolean }>(`/api/ranked/broadcasts/${encodeURIComponent(id)}/complete`, {
    method: 'POST', body: JSON.stringify({ claimToken, allowDeferred: true }),
  }),
}

export const seasonSummaryApi = {
  notifications: () => platformRequest<SeasonSummaryNotification[]>('/api/me/season-summary-notifications'),
  acknowledge: (id: string) => platformRequest<void>(`/api/me/season-summary-notifications/${encodeURIComponent(id)}/acknowledge`, { method: 'POST' }),
}

export const articleApi = {
  get: (id: string) => platformRequest<Article>(`/api/articles/by-key/${encodeURIComponent(id)}`),
  summaries: (query: { category?: string; search?: string; limit?: number; kind?: SiteContentKind } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<ArticleSummary[]>(`/api/articles/summaries${params.size ? `?${params}` : ''}`)
  },
  list: (query: { category?: string; search?: string; limit?: number; kind?: SiteContentKind } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<Article[]>(`/api/articles${params.size ? `?${params}` : ''}`)
  },
}

export const siteContentApi = {
  home: () => platformRequest<SiteHomePayload>('/api/site/home'),
  homeSummary: () => platformRequest<SiteHomeSummaryPayload>('/api/site/home-summary'),
  categories: (kind?: SiteContentKind) => platformRequest<SiteCategory[]>(`/api/site/categories${kind ? `?kind=${encodeURIComponent(kind)}` : ''}`),
}

export const publicTournamentApi = {
  summaries: (query: { section?: 'discover' | 'history'; format?: string; search?: string; page?: number; pageSize?: number; startFrom?: string; startTo?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<PublicTournamentPage>(`/api/public/tournaments/summaries${params.size ? `?${params}` : ''}`)
  },
  getByCode: (code: string) => platformRequest<PublicTournamentDetail>(`/api/public/tournaments/code/${encodeURIComponent(code)}`, {cache:'no-store'}),
}

// 赛事资质（用户 2026-11-26）：普通账号申请→管理员审核；管理员也可在账号页直接授予。
export interface TournamentEligibility {
  accountId: string
  username: string
  status: 'none' | 'pending' | 'approved' | 'rejected'
  reason?: string | null
  appliedAt?: string | null
  reviewedAt?: string | null
  reviewedByAccountId?: string | null
  reviewedByUsername?: string | null
  reviewNote?: string | null
  effective: boolean
}
export const tournamentEligibilityApi = {
  self: () => platformRequest<TournamentEligibility>('/api/tournament-eligibility'),
  apply: (reason: string) => platformRequest<TournamentEligibility>('/api/tournament-eligibility/applications', {
    method: 'POST', body: JSON.stringify({ reason }),
  }),
  pending: () => platformRequest<TournamentEligibility[]>('/api/admin/tournament-eligibility'),
  get: (accountId: string) => platformRequest<TournamentEligibility>(
    `/api/admin/tournament-eligibility/${encodeURIComponent(accountId)}`),
  review: (accountId: string, approve: boolean, note: string, version?: number) => platformRequest<TournamentEligibility>(
    `/api/admin/tournament-eligibility/${encodeURIComponent(accountId)}/review`, {
      method: 'POST', headers: version === undefined ? undefined : { 'If-Match': `"${version}"` },
      body: JSON.stringify({ approve, note }),
    }),
  grant: (accountId: string, note: string, version?: number) => platformRequest<TournamentEligibility>(
    `/api/admin/tournament-eligibility/${encodeURIComponent(accountId)}/grant`, {
      method: 'POST', headers: version === undefined ? undefined : { 'If-Match': `"${version}"` },
      body: JSON.stringify({ note }),
    }),
  revoke: (accountId: string, reason: string, version?: number) => platformRequest<TournamentEligibility>(
    `/api/admin/tournament-eligibility/${encodeURIComponent(accountId)}/revoke`, {
      method: 'POST', headers: version === undefined ? undefined : { 'If-Match': `"${version}"` },
      body: JSON.stringify({ reason }),
    }),
}

export const tournamentApi = {
  list: (query: { status?: string; search?: string; mine?: boolean; finishId?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<TournamentList>(`/api/tournaments${params.size ? `?${params}` : ''}`)
  },
  get: (id: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}`),
  getByCode: (code: string) => platformRequest<Tournament>(`/api/tournaments/code/${encodeURIComponent(code)}`),
  scheduleSuggestion: (id: string) => platformRequest<TournamentScheduleSuggestion>(`/api/tournaments/${encodeURIComponent(id)}/schedule-suggestion`),
  setSchedule: (id: string, expectedVersion: number, maxPlayers: number | null, swissRounds: number | null, reason: string, supplementMinutes?: number) =>
    platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/schedule`, {
      method: 'PUT',
      body: JSON.stringify(commandBody('tournament-schedule', { expectedVersion, maxPlayers, swissRounds, reason, supplementMinutes })),
    }),
  openSupplement: (id: string, expectedVersion: number, minutes: number, reason: string) =>
    platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/supplement/open`, {
      method: 'POST', body: JSON.stringify(commandBody('tournament-supplement-open', { expectedVersion, minutes, reason })),
    }),
  closeSupplement: (id: string, expectedVersion: number, reason: string) =>
    platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/supplement/close`, {
      method: 'POST', body: JSON.stringify(commandBody('tournament-supplement-close', { expectedVersion, reason })),
    }),
  joinSupplement: (id: string, expectedVersion: number, deckId: string, deckName: string, deckCode = '') =>
    platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/supplement/join`, {
      method: 'POST', body: JSON.stringify(commandBody('tournament-supplement-join', { expectedVersion, deckId, deckName, deckCode })),
    }),
  setVisibility: (id: string, expectedVersion: number, visibility: Tournament['visibility'], registrationVisibility: Tournament['registrationVisibility'], reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/visibility`, {
    method: 'PUT', body: JSON.stringify(commandBody('tournament-visibility', { expectedVersion, visibility, registrationVisibility, reason })),
  }),
  summaries: (query: { section?: string; format?: string; search?: string; page?: number; pageSize?: number; startFrom?: string; startTo?: string } = {}) => {
    const params = new URLSearchParams()
    Object.entries(query).forEach(([key, value]) => { if (value !== undefined && value !== '') params.set(key, String(value)) })
    return platformRequest<TournamentSummaryPage>(`/api/tournaments/summaries${params.size ? `?${params}` : ''}`)
  },
  career: (query: { page?: number; pageSize?: number } = {}) => {
    const params = new URLSearchParams()
    if (query.page) params.set('page', String(query.page))
    if (query.pageSize) params.set('pageSize', String(query.pageSize))
    return platformRequest<TournamentCareer>(`/api/tournaments/career${params.size ? `?${params}` : ''}`)
  },
  startCheck: (id: string) => platformRequest<TournamentStartCheck>(`/api/tournaments/${encodeURIComponent(id)}/start-check`),
  exportCsv: (id: string) => platformRequest<Blob>(`/api/tournaments/${encodeURIComponent(id)}/export.csv`, { responseType: 'blob' }),
  createContext: () => platformRequest<Pick<TournamentSummaryPage, 'platformVersion'>>('/api/tournaments/summaries?section=host&page=1&pageSize=1', {
    cache: 'no-store', signal: new AbortController().signal,
  }),
  create: (tournament: TournamentCreateInput, expectedVersion: number, dryRun = false) => platformRequest<Tournament>('/api/tournaments', {
    method: 'POST', body: JSON.stringify(commandBody('tournament-create', { tournament, expectedVersion, dryRun })),
  }),
  importLegacy: (tournaments: LegacyTournamentInput[], expectedVersion: number, previewHash?: string, dryRun = true) => platformRequest<TournamentLegacyImport>('/api/tournaments/import-legacy', {
    method: 'POST', body: JSON.stringify(commandBody('tournament-import', { tournaments, expectedVersion, previewHash, dryRun })),
  }),
  register: (id: string, expectedVersion: number) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/registrations`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-register', { expectedVersion })),
  }),
  updateRegistration: (id: string, expectedVersion: number, deckName: string, deckCode: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/registration`, {
    method: 'PUT', body: JSON.stringify(commandBody('tournament-registration', { expectedVersion, deckName, deckCode })),
  }),
  award: (id: string, expectedVersion: number, publish: boolean) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/award/${publish ? 'publish' : 'withdraw'}`, {
    method: 'POST', body: JSON.stringify(commandBody(publish ? 'award-publish' : 'award-withdraw', {
      expectedVersion, reason: publish ? '本人授权公开获奖牌库' : '本人撤回获奖牌库',
    })),
  }),
  preCheckIn: (id: string, expectedVersion: number, deckName: string, deckCode = '', deckId = '') => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/pre-check-in`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-pre-check-in', { expectedVersion, deckName, deckCode, deckId })),
  }),
  removeParticipant: (id: string, expectedVersion: number, accountId: string, banRegistration: boolean, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/participants/remove`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-participant-remove', { expectedVersion, accountId, banRegistration, reason })),
  }),
  setRegistrationBan: (id: string, expectedVersion: number, accountId: string, banned: boolean, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/registration-ban`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-registration-ban', { expectedVersion, accountId, banned, reason })),
  }),
  requestOrganizerTransfer: (id: string, expectedVersion: number, accountId: string, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/organizer-transfer`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-organizer-transfer', { expectedVersion, accountId, reason })),
  }),
  decideOrganizerTransfer: (id: string, expectedVersion: number, requestId: string, accept: boolean) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/organizer-transfer/decision`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-organizer-transfer-decision', { expectedVersion, requestId, accept, reason: accept ? '接任者确认承接主办职责' : '接任者拒绝交接' })),
  }),
  drop: (id: string, expectedVersion: number) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/registration`, {
    method: 'DELETE', body: JSON.stringify(commandBody('tournament-drop', { expectedVersion })),
  }),
  setStaff: (id: string, expectedVersion: number, refereeAccountIds: string[], reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/staff`, {
    method: 'PUT', body: JSON.stringify(commandBody('tournament-staff', { expectedVersion, refereeAccountIds, reason })),
  }),
  start: (id: string, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/start`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-start', { expectedVersion, reason })),
  }),
  setPhase: (id: string, expectedVersion: number, phase: 'registration-open' | 'registration-closed' | 'pre-check-in' | 'result-confirmation' | 'running', reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/phase`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-phase', { expectedVersion, phase, reason })),
  }),
  setAnnouncement: (id: string, expectedVersion: number, announcement: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/announcement`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-announcement', { expectedVersion, announcement, reason: '主办者更新赛事公告' })),
  }),
  setRegistrationWindow: (id: string, expectedVersion: number, registrationOpensAt: string | null, registrationClosesAt: string | null, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/registration-window`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-registration-window', { expectedVersion, registrationOpensAt, registrationClosesAt, reason })),
  }),
  postpone: (id: string, expectedVersion: number, newStartAt: string, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/postpone`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-postpone', { expectedVersion, newStartAt, reason })),
  }),
  cancel: (id: string, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/cancel`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-cancel', { expectedVersion, reason })),
  }),
  nextRound: (id: string, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/rounds`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-round', { expectedVersion, reason })),
  }),
  checkIn: (id: string, roundNumber: number, expectedVersion: number, accountId: string | undefined, ready: boolean) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/rounds/${roundNumber}/check-in`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-check-in', {
      expectedVersion, accountId, ready,
      idempotencyKey: accountId ? undefined : `arrive-${id}-${roundNumber}-${expectedVersion}-${Number(ready)}`,
    })),
  }),
  startRound: (id: string, roundNumber: number, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/rounds/${roundNumber}/start`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-round-start', { expectedVersion, reason })),
  }),
  pauseRound: (id: string, roundNumber: number, expectedVersion: number, paused: boolean, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/rounds/${roundNumber}/pause`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-round-pause', { expectedVersion, paused, reason })),
  }),
  extendMatch: (id: string, matchId: string, expectedVersion: number, minutes: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/matches/${encodeURIComponent(matchId)}/time-extension`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-extension', { expectedVersion, minutes, reason })),
  }),
  pauseMatch: (id: string, matchId: string, expectedVersion: number, paused: boolean, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/matches/${encodeURIComponent(matchId)}/pause`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-match-pause', { expectedVersion, paused, reason })),
  }),
  createJudgeCase: (id: string, expectedVersion: number, body: { matchId: string; category: string; urgency: string; message: string }) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/judge-cases`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-judge-case', { expectedVersion, ...body })),
  }),
  assignJudgeCase: (id: string, expectedVersion: number, caseId: string, assigneeAccountId: string, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/judge-cases/assign`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-judge-assign', { expectedVersion, caseId, assigneeAccountId, reason })),
  }),
  resolveJudgeCase: (id: string, expectedVersion: number, caseId: string, status: string, resolution: string, staffNote = '') => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/judge-cases/resolve`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-judge-resolve', { expectedVersion, caseId, status, resolution, staffNote })),
  }),
  appealJudgeCase: (id: string, expectedVersion: number, caseId: string, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/judge-cases/appeal`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-judge-appeal', { expectedVersion, caseId, reason })),
  }),
  ruleMatch: (id: string, matchId: string, expectedVersion: number, body: { kind: 'result' | 'penalty' | 'no-show'; targetAccountId?: string; decision: string; reason: string }) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/matches/${encodeURIComponent(matchId)}/rulings`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-ruling', { expectedVersion, ...body })),
  }),
  rematch: (id: string, matchId: string, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/matches/${encodeURIComponent(matchId)}/rematch`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-rematch', { expectedVersion, reason })),
  }),
  linkMatch: (id: string, matchId: string, expectedVersion: number, recordedMatchId: string, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/matches/${encodeURIComponent(matchId)}/reference`, {
    method: 'PUT', body: JSON.stringify(commandBody('tournament-reference', { expectedVersion, recordedMatchId, reason })),
  }),
  previewSwissClosure: (id: string, expectedVersion: number, reason: string) =>
    platformRequest<SwissClosurePreview>(`/api/tournaments/${encodeURIComponent(id)}/swiss-closure/preview`, {
      method: 'POST', body: JSON.stringify({ expectedVersion, reason }),
    }),
  closeSwiss: (id: string, expectedVersion: number, reason: string, proof: string) =>
    platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/swiss-closure`, {
      method: 'POST', body: JSON.stringify({ expectedVersion, reason, proof, idempotencyKey: `swiss-close-${proof}` }),
    }),
  complete: (id: string, expectedVersion: number, reason: string) => platformRequest<Tournament>(`/api/tournaments/${encodeURIComponent(id)}/complete`, {
    method: 'POST', body: JSON.stringify(commandBody('tournament-complete', { expectedVersion, reason })),
  }),
}

export const friendApi = {
  history: (accountId: string, range: PlayerStatisticsRange = 'season', signal?: AbortSignal) =>
    platformRequest<FriendHistory>(`/api/friends/${encodeURIComponent(accountId)}/history?range=${encodeURIComponent(range)}`, {
      signal,
    }),
  presence: () => platformRequest<PlatformPresence[]>('/api/presence'),
  overview: () => platformRequest<FriendOverview>('/api/friends/overview'),
  players: (search = '') => platformRequest<PlatformFriend[]>(`/api/players${search ? `?search=${encodeURIComponent(search)}` : ''}`),
  friends: () => platformRequest<PlatformFriend[]>('/api/friends'),
  requests: () => platformRequest<PlatformFriend[]>('/api/friends/requests'),
  request: (accountId: string) => platformRequest<{ message: string }>('/api/friends/requests', {
    method: 'POST', body: JSON.stringify({ accountId }),
  }),
  resolve: (requesterId: string, accept: boolean) => platformRequest<{ message: string }>(`/api/friends/requests/${encodeURIComponent(requesterId)}/resolve`, {
    method: 'POST', body: JSON.stringify({ accept }),
  }),
  remove: (accountId: string) => withChatPrivacyMutation(accountId, false, () => platformRequest<void>(`/api/friends/${encodeURIComponent(accountId)}`, { method: 'DELETE' })),
  blocked: () => platformRequest<PlatformFriend[]>('/api/friends/blocked'),
  block: (accountId: string) => withChatPrivacyMutation(accountId, true, () => platformRequest<{ message: string }>('/api/friends/blocked', {
    method: 'POST', body: JSON.stringify({ accountId }),
  })),
  unblock: async (accountId: string) => {
    const owner = platformState.account?.id
    await platformRequest<void>(`/api/friends/blocked/${encodeURIComponent(accountId)}`, { method: 'DELETE' })
    if (owner === platformState.account?.id) chatResource.unblock(accountId)
  },
}

async function withChatPrivacyMutation<T>(peer: string, allScopes: boolean, action: () => Promise<T>): Promise<T> {
  const complete = chatResource.suspend(peer, allScopes)
  try { const result = await action(); complete(true); return result }
  catch (error) { complete(error instanceof PlatformRequestError && error.status >= 400 && error.status < 500 && ![408, 425].includes(error.status) ? false : 'unknown'); throw error }
}

export const telemetryApi = {
  pageView: (path: string) => platformRequest<void>('/api/telemetry/page-view', {
    method: 'POST', body: JSON.stringify({ path }),
  }),
}

/** 玩家自己的异画库存；卡图选择仍由服务端在开局时二次校验。 */
export const alternateArtApi = {
  mine: () => platformRequest<AlternateArt[]>('/api/me/alternate-arts'),
  gallery: () => cachedPublicRead('alternate-arts', () => platformRequest<AlternateArt[]>('/api/alternate-arts')),
  presentationCatalog: () => cachedPublicRead('gallery-presentation', () => platformRequest<GalleryPresentationCatalog>('/api/gallery/presentation')),
  notifications: () => platformRequest<AlternateArtGrantNotification[]>('/api/me/alternate-art-grant-notifications'),
  acknowledgeNotification: (id: string) => platformRequest<void>(`/api/me/alternate-art-grant-notifications/${encodeURIComponent(id)}/acknowledge`, { method: 'POST' }),
}

export const deckLibraryApi = {
  summaries: (query: PublicDeckSummaryQuery = {}) => {
    const params = new URLSearchParams()
    for (const [key, value] of Object.entries(query)) if (value !== undefined && value !== '') params.set(key, String(value))
    return platformRequest<PublicDeckSummaryPage>(`/api/deck-library/summaries${params.size ? `?${params}` : ''}`, {
      headers: getRepresentativeDeckRequestHeaders(),
    })
  },
  ownReferences: (ids: readonly string[]) => {
    if (!ids.length || ids.length > 100 || new Set(ids).size !== ids.length
      || ids.some(id => !id || id !== id.trim() || id.length > 64 || /[\x00-\x1f\x7f]/.test(id)))
      return Promise.reject(new Error('公开牌库引用查询参数无效'))
    const params = new URLSearchParams()
    ids.forEach(id => params.append('publicationId', id))
    return platformRequest<OwnPublicDeckReferences>(`/api/me/public-deck-references?${params}`)
  },
}

function publicDeckReadReference(value: string) {
  if (!value || value !== value.trim() || value.length > 64 || /[\x00-\x1f\x7f]/.test(value))
    throw new Error('公开牌库读取引用无效')
  return encodeURIComponent(value)
}

function publicDeckReadToken(value?: string) {
  if (value !== undefined && !/^[a-f0-9]{64}$/.test(value)) throw new Error('公开牌库读取代际无效')
  return value
}

function publicDeckReadPage(page = 1, pageSize = 30, expectedReadToken?: string) {
  if (!Number.isSafeInteger(page) || page < 1 || !Number.isSafeInteger(pageSize) || pageSize < 1 || pageSize > 100)
    throw new Error('公开牌库分页参数无效')
  const params = new URLSearchParams({ page: String(page), pageSize: String(pageSize) })
  const token = publicDeckReadToken(expectedReadToken)
  if (token) params.set('expectedReadToken', token)
  return params
}

export const publicDeckReadApi = {
  current: (reference: string, expectedReadToken?: string) => {
    const params = new URLSearchParams(), token = publicDeckReadToken(expectedReadToken)
    if (token) params.set('expectedReadToken', token)
    const headers = getRepresentativeDeckRequestHeaders()
    return platformRequest<PublicDeckCurrentRead>(`/api/public-decks/${publicDeckReadReference(reference)}/current${params.size ? `?${params}` : ''}`, Object.keys(headers).length ? { headers } : undefined)
  },
  versions: (reference: string, page = 1, pageSize = 30, expectedReadToken?: string) =>
    platformRequest<PublicDeckVersionPage>(`/api/public-decks/${publicDeckReadReference(reference)}/versions?${publicDeckReadPage(page, pageSize, expectedReadToken)}`),
  version: (reference: string, version: number, expectedReadToken?: string) => {
    if (!Number.isSafeInteger(version) || version < 1) throw new Error('公开牌库版本参数无效')
    const params = new URLSearchParams(), token = publicDeckReadToken(expectedReadToken)
    if (token) params.set('expectedReadToken', token)
    const headers = getRepresentativeDeckRequestHeaders()
    return platformRequest<PublicDeckVersionRead>(`/api/public-decks/${publicDeckReadReference(reference)}/versions/${version}${params.size ? `?${params}` : ''}`, Object.keys(headers).length ? { headers } : undefined)
  },
  statistics: (reference: string, page = 1, pageSize = 30, expectedReadToken?: string) =>
    platformRequest<PublicDeckStatisticsPage>(`/api/public-decks/${publicDeckReadReference(reference)}/statistics?${publicDeckReadPage(page, pageSize, expectedReadToken)}`),
  updateContent: (reference: string, expectedReadToken: string, guide: PublicDeckGuide, matchups: PublicDeckMatchup[]) => {
    const token = publicDeckReadToken(expectedReadToken)
    if (!token) throw new Error('保存公开内容必须带有当前读取代际')
    const params = new URLSearchParams({ expectedReadToken: token })
    return platformRequest<PublicDeckContentCurrent>(`/api/public-decks/${publicDeckReadReference(reference)}/content/current?${params}`, {
      method: 'PUT', body: JSON.stringify({ guide, matchups }),
    })
  },
}

export const publicDeckApi = {
  counter: (id: string, kind: 'view' | 'copy' | 'like') => platformRequest<PublicDeckCounterResult>(
    `/api/public-decks/${encodeURIComponent(id)}/counters/${kind}`, { method: 'POST', headers: getRepresentativeDeckRequestHeaders() }),
  list: (query: { sort?: 'copies' | 'likes' | 'views' | 'latest'; seasonCompliant?: boolean } = {}) => {
    const params = new URLSearchParams()
    if (query.sort) params.set('sort', query.sort)
    if (query.seasonCompliant) params.set('seasonCompliant', 'true')
    const suffix = params.size ? `?${params}` : ''
    return platformRequest<PublishedDeck[]>(`/api/public-decks${suffix}`, { headers: getRepresentativeDeckRequestHeaders() })
  },
  get: (id: string) => platformRequest<PublishedDeck>(`/api/public-decks/${encodeURIComponent(id)}`, { headers: getRepresentativeDeckRequestHeaders() }),
  publish: (deck: SavedL12Deck, publicationId?: string) => platformRequest<PublishedDeck>('/api/public-decks', {
    method: 'POST', body: JSON.stringify({ publicationId: publicationId || null, deck }),
    headers: getRepresentativeDeckRequestHeaders(),
  }),
  updateContent: (id: string, guide: PublicDeckGuide, matchups: PublicDeckMatchup[]) => platformRequest<PublicDeckDetails>(
    `/api/public-decks/${encodeURIComponent(id)}/content`, {
      method: 'PUT', body: JSON.stringify({ guide, matchups }), headers: getRepresentativeDeckRequestHeaders(),
    }),
  delete: (id: string) => platformRequest<void>(`/api/public-decks/${encodeURIComponent(id)}`, { method: 'DELETE' }),
  toggleLike: (id: string) => platformRequest<PublishedDeck>(`/api/public-decks/${encodeURIComponent(id)}/like`, { method: 'POST', headers: getRepresentativeDeckRequestHeaders() }),
  recordView: (id: string) => platformRequest<PublishedDeck>(`/api/public-decks/${encodeURIComponent(id)}/view`, { method: 'POST', headers: getRepresentativeDeckRequestHeaders() }),
  recordCopy: (id: string) => platformRequest<PublishedDeck>(`/api/public-decks/${encodeURIComponent(id)}/copy`, { method: 'POST', headers: getRepresentativeDeckRequestHeaders() }),
}
