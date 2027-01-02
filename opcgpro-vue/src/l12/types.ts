import type { MatchGovernanceClientState } from './matchGovernance'

export type Phase = 'Initiative' | 'DisasterPreparation' | 'Mulligan' | 'Disaster' | 'Reset' | 'Draw' | 'Morale' | 'Main' | 'End' | 'Defense' | 'GameOver'

export interface ActionEvent {
  sequence: number
  /** 所属玩家操作的意图事件序号；服务端分组键，缺失时退化为独立成行。 */
  causeSequence?: number
  type: string
  playerIndex?: number
  text: string
  effectText?: string
  effectSceneId?: string
  effectAbilityId?: string
  effectSegmentId?: string
  effectSegmentIndex?: number
  effectSegmentCount?: number
  effectBranchId?: string
  effectBranchLabel?: string
  effectResultStatus?: 'declared' | 'resolved' | 'negated' | 'skipped' | 'failed' | 'declined' | 'unavailable'
  originZone?: string
  playerLogGroupId?: string
  playerLogTiming?: string
  playerLogDecisionLabel?: string
  playerLogSemantic?: PlayerLogSemantic
  playerCombat?: PlayerCombatPresentation
  playerBattlefieldMovement?: PlayerBattlefieldMovementPresentation
  playerPublicPlacement?: PlayerPublicPlacement
  playerTroopsModifier?: PlayerTroopsModifier
  playerSelectedTargets?: PlayerSelectedTargets
  playerDisasterValue?: PlayerDisasterValue
  playerCardStateTransition?: PlayerCardStateTransition
  /** 离场原因的结构化事实（服务端 L12FieldLeaveKind / L12DefeatCause）。 */
  playerDeparture?: PlayerDeparture
  playerLibraryReturn?: PlayerLibraryReturn
  playerPresentationFactSequences?: number[]
  cards?: Card[]
}

export interface PlayerDeparture {
  code?: string
  zone?: string
  cause?: string
}

export interface PlayerCardStateTransition {
  instanceId: string
  fromTapped: boolean
  toTapped: boolean
}

/** Completed library movement. Optional members keep malformed/legacy input untrusted. */
export interface PlayerLibraryReturn {
  operationId?: string
  libraryOwner?: number
  topCount?: number
  bottomCount?: number
  shuffledCount?: number
  identitiesPublic?: boolean
}

export interface PlayerBattlefieldMovementFact {
  instanceId?: string
  battlefieldPlayerIndex?: number
  fromRow?: number
  fromSlot?: number
  toRow?: number
  toSlot?: number
}

export interface PlayerBattlefieldMovementPresentation {
  facts?: PlayerBattlefieldMovementFact[]
}

export interface PlayerTroopsModifier {
  targetInstanceId?: string
  targetControllerPlayerIndex?: number
  troopsDelta?: number
  durationCode?: string
}

export interface PlayerSelectedTargetFact {
  id: string
  owner: number
  zone: string
  row: number
  slot: number
  publicName?: string | null
  currentCost?: number | null
  tapped: boolean
  isGodPower?: boolean | null
}

export interface PlayerSelectedTargets {
  sourceInstanceId: string
  facts: PlayerSelectedTargetFact[]
}

export interface PlayerDisasterValue {
  before?: number
  after?: number
}

export interface PlayerPublicPlacement {
  instanceId?: string
  ownerPlayerIndex?: number
  controllerPlayerIndex?: number
  row?: number
  slot?: number
  tapped?: boolean
  durationCode?: string
}

export interface PlayerCombatPresentation {
  combatId?: string
  eventKind?: string
  outcomeCode?: string
  publicReasonCode?: string
  attackerInstanceId?: string
  targetInstanceId?: string
  attackerTroops?: number
  defenderTroops?: number
  masterDamage?: number
}

export interface PlayerLogSemantic {
  actionLabel: string
  outcomeLabel: string
  sourceInstanceId?: string
  sourceName?: string
  targetInstanceId?: string
  targetName?: string
}

export type CardStatusIconKind = 'lock' | 'power-up' | 'power-down' | 'disabled' | 'shield' | 'discard-end' | 'extra-attack' | 'conditional-attack'

export interface CardStatusEffect {
  kind: CardStatusIconKind | string
  label: string
  source?: string
}

export interface Card {
  instanceId: string
  cardId: string
  name: string
  cardType: string
  isCounterTactic?: boolean
  faction: string
  imageUrl?: string
  effectText?: string
  cost: number
  hasPrintedCost?: boolean
  baseTroops: number
  troops: number
  disasterLevel: number
  trialValue?: number
  traits?: string[]
  profession?: string
  ownerIndex?: number
  isMasterLegion?: boolean
  activeKeywords?: string[]
  statusIcons?: string[]
  statusEffects?: CardStatusEffect[]
  displayBaseTroops?: number
  lastCavalryMoveTurn?: number
  hasCharge?: boolean
  hasStrongAttack?: boolean
  hasSureHit?: boolean
  hasShock?: boolean
  hasRangeBonus?: boolean
  hasRangedNoLoss?: boolean
  cannotBeRanged?: boolean
  hidden?: boolean
  identityKnown?: boolean
  currentCost?: number
  playCost?: number
  minimumPlayCost?: number
  promotionCost?: { printed: number; paid: number; source?: string | null }
  playBlockedReason?: string
  spendableResourceType?: string
  tapped: boolean
  summonRound: number
  cannotAttack?: boolean
  cannotSupport?: boolean
  canAttackBackAndMasterUntilTurn?: number
  immortalUses?: number
  immortalUntilTurn?: number
  suppressDeathUntilTurn?: number
  timedModifiers?: Array<{ troopsDelta: number; costDelta: number; expiresAfterTurn: number; source: string }>
  abilities?: Array<{ id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }>
  ruleActions?: Array<{ id: string; label: string; text: string; enabled?: boolean; disabledReason?: string; presentationSceneId?: string; targetKeys?: string[] }>
  attachedCards?: Card[]
}

export interface DisasterCardView extends Partial<Card> {
  instanceId: string
  hidden?: boolean
  ownerIndex?: number
}

export interface PlayerView {
  playerIndex: number
  name: string
  deckName: string
  faction: string
  factionEffect?: { cardId: string; name: string; imageUrl?: string; effectText: string; abilities?: Array<{ id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }> }
  master: { masterId: string; masterName: string; masterImageUrl?: string; effectText?: string; tapped?: boolean; deployedAsLegion?: boolean; hp: number; maxHp: number; statusIcons?: string[]; statusEffects?: CardStatusEffect[]; abilities?: Array<{ id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }> }
  libraryCount: number
  libraryTop?: Card | null
  hand?: Card[]
  promotionOptions?: Record<string, string[]>
  handCount?: number
  moraleDeck?: Array<{ instanceId: string; cardId: string; tapped: boolean; isGodPower?: boolean }>
  moraleDeckCount?: number
  morale: Array<{ instanceId: string; cardId: string; resourceType?: string; tapped: boolean; isGodPower?: boolean; cannotUntapAtNextReset?: boolean; cannotUntapUntilRound?: number }>
  field: Array<Array<Card | null>>
  relic?: Card | null
  extraRelics?: Card[]
  graveyard?: Card[]
  graveyardCount?: number
  resolving?: Card[]
  specialZones?: {
    runes: number
    nezha?: {
      attached: boolean
      revealed: boolean
      cardId?: string | null
      instanceId?: string | null
      attackWarning?: string | null
      ability?: NonNullable<Card['abilities']>[number] | null
    } | null
    trialLevel: number
    trialCapacity?: number
    godPower: Card[]
    trials: Array<Card & { trialProgress?: number; trialCompleted?: boolean }>
    canopicProgress?: Card[]
    canopicTrack?: Array<Card & { completed: boolean }>
  }
  temporaryMorale?: number
  /** Authoritative ordinary-payment count, including legal public alternative resources. */
  spendableResourceCount?: number
  nextLegionChargeMaxCost?: number | null
  nextS2PromotionGodPowerDiscount?: number
  mulliganDone: boolean
}

export interface RoundReportSide {
  masterDamage: number
  legionDamage: number
  played: number
  hp: number
  legions: number
}

export interface GameState {
  variant?: import('./variantAccess').VariantGame
  battleReport?: { round: number; sides: [RoundReportSide, RoundReportSide] }[]
  battleDurationSeconds?: number
  directorTable?: { name: string; round: number; table: number }
  matchId: string
  roomCode: string
  operationsPolicyVersion?: number
  tournamentId?: string
  tournamentCode?: string
  tournamentMatchId?: string
  you: number
  revision: number
  activePlayer: number
  firstPlayer: number
  diceWinner: number
  initiativeRolls: number[]
  phase: Phase
  round: number
  turnSerial?: number
  disasterMode: 'all' | 'random' | 'season' | 'none' | 'custom'
  disasterValue: number
  activeDisaster?: Card | null
  disasterDeck?: Array<{ hidden: boolean }>
  bannedDisasters?: Card[]
  removedDisasters?: Card[]
  revealedDisasters?: Card[]
  chosenDisasters?: DisasterCardView[]
  sessionDisasters?: DisasterCardView[]
  disasterPreparationStep?: number
  waitingPrompt?: { playerIndex: number; playerName: string; kind: string; waitingSummary?: string | null } | null
  prompts?: Prompt[]
  effectStack?: StackItem[]
  pendingDefense?: {
    combatId?: string
    attackerPlayer: number
    attackerInstanceId: string
    target: { type: string; instanceId?: string }
    stage: 'AttackerAttackTiming' | 'DefenderAttackTiming' | 'DefenseChoice' | 'CombatDamage'
      | 'KillTriggers' | 'DefenderKillTriggers' | 'AttackerDeathTriggers' | 'DefenderDeathTriggers' | 'FinalizeDeaths'
      | 'AttackerAfterAttack' | 'DefenderAfterAttack' | 'Complete'
    attackValue: number
    richardDefenseTaxActive?: boolean
  } | null
  winner?: number | null
  winnerReason?: string | null
  matchGovernance?: MatchGovernanceClientState
  players: PlayerView[]
  /** Current connected observers; names are public room presence only. */
  spectators?: Array<{ accountId?: string | null; name: string }>
  playerBadges?: Array<{ playerIndex: number; faction?: string; rank?: number; tier: string; placementTitle?: string; masterTitle?: string; highestTier?: boolean }>
  lastAction?: ActionEvent | null
  recentEvents?: ActionEvent[]
  masterAttackPreview?: Record<string, number>
  legalAttackTargets?: Record<string, string[]>
  /** Rule-allowed rows only, not complete payment or slot legality. Missing in older snapshots. */
  legionPlacementRows?: number[]
  stateHash: string
}

export interface Prompt {
  promptId: string
  playerIndex: number
  kind: string
  text: string
  validChoices: string[]
  minChoose: number
  maxChoose: number
  data: Record<string, string>
  choiceLabels: Record<string, string>
  presentation?: PromptPresentation | null
  autoClose?: PromptAutoCloseView | null
  activationId?: string | null
  sourceInstanceId?: string | null
  sourceCardId?: string | null
  step?: number | null
  createdRevision?: number | null
  controller?: number | null
}

export interface PromptAutoCloseView {
  reason: 'no-valid-response'
  deadlineUtc: string
  serverNowUtc: string
}

export interface PromptPresentation {
  title: string
  situation: string
  instruction: string
  waitingSummary: string
  choiceConsequences: Record<string, string>
  paymentStatus?: 'pending' | 'paid' | null
  paymentSummary?: string | null
  submissionConsequence?: string | null
}

export interface StackItem {
  stackItemId: string
  controller: number
  sourceInstanceId: string
  sourceCardId: string
  sourceName: string
  trigger: string
  text: string
  negated: boolean
  targets: string[]
  // 已声明效果的公开目标：按通行规则，效果选定对象后即为已知信息，
  // 对方在决定是否响应时必须在场面上看到这些对象的高亮。
  publicTargetIds?: string[]
  publicTargetLabels?: string[]
}

export type TrialLessonId = 'breach' | 'ambush' | 'last-stand'
export type TutorialLessonId = TrialLessonId | 'command' | 'deploy' | 'move' | 'combat' | 'response' | 'preparation' | 'finale'
export type TutorialStatus = 'active' | 'completed'

export interface SoloProjection {
  goal: string
  version: 1
  status: 'pending' | 'achieved' | 'missed' | 'unknown' | 'unsaved'
  step?: string | null
  completed?: number | null
}

export interface TutorialProjection {
  solo?: SoloProjection
  lessonId: TutorialLessonId
  version: 1 | 2
  recipeId?: 'public-response-v1'
  focus?: {
    artifactInstanceId: string | null
    counterInstanceId: string | null
    costCardInstanceId: string | null
    legionInstanceId: string | null
  }
  stepId: string
  status: TutorialStatus
}

export interface ActiveTutorialState extends TutorialProjection {
  accountId: string
  sessionId: string
  connectionGeneration: number
  roomCode: string
  matchId: string
}

export type MatchVariant = 'fury' | 'doubleDragon' | 'deity'

export interface VariantRosterState {
  variantId: MatchVariant
  revision: number
  capacity: number
  seats: number[]
  sides: number[]
  conflicts: Array<{ name: string; copies: number }>
}

export interface RoomState {
  variant?: VariantRosterState
  roomCode: string
  tournamentId?: string
  tournamentCode?: string
  tournamentMatchId?: string
  yourPlayerIndex: number | null
  players: Array<{ name: string; playerIndex: number; connected: boolean; ready: boolean; deckIndex: number; customDeck?: boolean; deckName: string; masterName: string; faction: string }>
  decks: Array<{ index: number; name: string; masterId: string; masterName: string; faction: string }>
  options?: { variantId?: MatchVariant | 'standard'; seatRevision?: number; matchModeId: string; spectating: 'public' | 'friends' | 'disabled'; handVisibility: 'request' | 'public'; disasterMode: 'all' | 'random' | 'season' | 'custom' | 'none'; useCardRestrictions?: boolean }
  operationsPolicyVersion?: number
  started: boolean
  sandbox?: boolean
  tutorial?: TutorialProjection | null
}

export interface RankedClockPlayerView {
  playerIndex: number
  totalRemainingMs: number
  operationRemainingMs: number
  acting: boolean
  connected: boolean
  reconnectRemainingMs?: number | null
}

export interface RankedClockView {
  paused?: boolean
  pauseReason?: string | null
  serverUtcMs: number
  receivedAtMs: number
  totalLimitMs: number
  operationLimitMs: number
  reconnectLimitMs: number
  players: RankedClockPlayerView[]
  timeControl?: {
    totalTimeSeconds: number
    operationTimeSeconds: number
    reconnectGraceSeconds: number
    disasterDecisionSeconds: number
    mulliganDecisionSeconds: number
  }
}
