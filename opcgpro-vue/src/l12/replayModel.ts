import type { ActionEvent, Card, DisasterCardView, GameState, Phase, PlayerView } from './types'

export interface ReplayCardDefinition {
  id: string
  nameZh: string
  cardType: string
  isCounterTactic?: boolean
  faction: string
  imageUrl?: string
  effect?: string
}

export interface MatchSummary {
  modeId?: string | null
  matchId: string
  roomCode: string
  player0: string
  player1: string
  deck0: string
  deck1: string
  startedUtc: string
  endedUtc?: string | null
  winner?: number | null
  finalHash?: string | null
  error?: string | null
  commandCount: number
  master0?: string | null
  master1?: string | null
}

export interface RecordedCommand {
  sequence: number
  receivedUtc: string
  playerIndex: number
  command: Record<string, unknown>
  accepted: boolean
  error?: string | null
  revision: number
  stateHash: string
  state: Record<string, any>
}

export interface MatchDetail {
  match: MatchSummary
  commands: RecordedCommand[]
  viewerPlayerIndex?: number | null
}

export interface AdminReplaySource {
  summary: {
    matchId: string
    status: string
    players: Array<{ displayName: string; deckName?: string; result?: string }>
    startedUtc: string
    endedUtc?: string | null
    commandCount: number
    error?: string | null
  }
  replay: RecordedCommand[]
}

let importedReplay: MatchDetail | null = null
export const replayFormatVersion = 1
export const replayCompatibilityVersion = 1

export function rememberImportedReplay(detail: MatchDetail | null) { importedReplay = detail }
export function consumeImportedReplay() { return importedReplay }

function withoutPrivateReplayDeckNames(detail: MatchDetail): MatchDetail {
  const commands = detail.commands.map(command => {
    const state = command.state
    if (!state || typeof state !== 'object' || Array.isArray(state)) return command
    let projectedState: Record<string, any> | undefined
    for (const key of ['Players', 'players'] as const) {
      const players = state[key]
      if (!Array.isArray(players)) continue
      let changed = false
      const projectedPlayers = players.map(player => {
        if (!player || typeof player !== 'object' || Array.isArray(player)) return player
        const hasPascalName = Object.hasOwn(player, 'DeckName')
        const hasCamelName = Object.hasOwn(player, 'deckName')
        if (!hasPascalName && !hasCamelName) return player
        changed = true
        return {
          ...player,
          ...(hasPascalName ? { DeckName: '' } : {}),
          ...(hasCamelName ? { deckName: '' } : {}),
        }
      })
      if (!changed) continue
      projectedState ??= { ...state }
      projectedState[key] = projectedPlayers
    }
    return projectedState ? { ...command, state: projectedState } : command
  })
  return {
    ...detail,
    match: { ...detail.match, deck0: '', deck1: '' },
    commands,
  }
}

export function parseReplayPayload(raw: unknown, options?: { playable: boolean }): MatchDetail {
  const envelope = raw as any
  if (envelope?.format !== 'legion12-replay') {
    if (envelope?.match?.matchId && Array.isArray(envelope.commands)) throw new Error('版本已更新')
    throw new Error('文件不是有效的十二军团回放')
  }
  if (envelope.version !== replayFormatVersion
    || (envelope.compatibilityVersion ?? 1) !== replayCompatibilityVersion)
    throw new Error('版本已更新')
  const candidate = envelope.detail
  if (!candidate?.match?.matchId || !Array.isArray(candidate.commands))
    throw new Error('文件不是有效的十二军团回放')
  if (candidate.commands.some((command: any) => !command || typeof command.state !== 'object'))
    throw new Error('回放缺少可播放的对局状态')
  const detail = withoutPrivateReplayDeckNames(candidate as MatchDetail)
  if (options?.playable) validatePlayableReplay(detail)
  return detail
}

// Keep the search local to this tab and consume it on return from the player.
let recordsReturn: { owner: string; id: string; previous: string; keyword: string; mode: string } | undefined
export function saveRecordsReturn(owner: string, id: string, previous: string, keyword: string, mode: string) {
  recordsReturn = { owner, id, previous, keyword, mode }
}
export function takeRecordsReturn(owner?: string) {
  const saved = recordsReturn
  recordsReturn = undefined
  return owner && owner === saved?.owner ? saved : undefined
}

// File playback needs a playable board. The legacy projection itself accepts partial snapshots.
export async function readReplayFile(file: File) {
  let raw: unknown
  try { raw = JSON.parse(await file.text()) }
  catch { throw new Error('无法读取 JSON，请检查文件是否完整') }
  return raw
}

function replayArray(source: unknown, key: string): unknown[] {
  const items = value<unknown>(source, key, key[0]!.toLowerCase() + key.slice(1), [])
  if (!Array.isArray(items)) throw new Error('回放区域格式不正确')
  return items
}
function validateReplayCard(card: unknown) {
  if (card == null) return
  if (typeof card !== 'object' || Array.isArray(card) || replayArray(card, 'Traits').some(t => typeof t !== 'string'))
    throw new Error('回放卡牌格式不正确')
  replayArray(card, 'AttachedCards').forEach(validateReplayCard)
}
function validatePlayableReplay(detail: MatchDetail) {
  if (typeof detail.match.matchId !== 'string' || !detail.match.matchId.trim())
    throw new Error('回放缺少对局编号')
  if (!detail.commands.length) throw new Error('这场对局没有可播放的状态快照')
  if (detail.match.commandCount != null && detail.match.commandCount !== detail.commands.length)
    throw new Error('回放步骤数量与记录不符，请检查文件是否完整')
  let previous: number | undefined
  for (const command of detail.commands) {
    if (command.sequence != null) {
      if (!Number.isSafeInteger(command.sequence) || (previous != null && command.sequence <= previous))
        throw new Error('回放步骤顺序异常')
      previous = command.sequence
    }
    const state = command.state as Record<string, unknown> | null
    const id = state?.MatchId ?? state?.matchId
    if (id != null && id !== detail.match.matchId) throw new Error('回放步骤与对局编号不符')
    const seats = state?.Players ?? state?.players
    if (!Array.isArray(seats) || seats.length !== 2 || seats.some(seat => !seat || typeof seat !== 'object' || Array.isArray(seat)))
      throw new Error('回放缺少完整的双方对局状态')
    if (!Array.isArray(state?.Events ?? state?.events ?? []))
      throw new Error('回放事件格式不正确')
    for (const event of replayArray(state, 'Events')) replayArray(event, 'Cards').forEach(validateReplayCard)
    for (const seat of seats) {
      for (const key of ['Hand', 'Graveyard', 'Resolving', 'ExtraRelics'])
        replayArray(seat, key).forEach(validateReplayCard)
      for (const key of ['Morale', 'MoraleDeck']) replayArray(seat, key)
      for (const row of replayArray(seat, 'Field')) {
        if (!Array.isArray(row)) throw new Error('回放战场格式不正确')
        row.forEach(validateReplayCard)
      }
      const zones = seat.SpecialZones ?? seat.specialZones
      for (const key of ['GodPower', 'Trials']) replayArray(zones, key).forEach(validateReplayCard)
    }
    validateReplayCard(state?.ActiveDisaster ?? state?.activeDisaster)
    for (const key of ['BannedDisasters', 'RemovedDisasters', 'RevealedDisasters', 'ChosenDisasters'])
      replayArray(state, key).forEach(validateReplayCard)
  }
}

export function exportReplayPayload(detail: MatchDetail) {
  return {
    format: 'legion12-replay', version: replayFormatVersion,
    compatibilityVersion: replayCompatibilityVersion, exportedAt: new Date().toISOString(),
    detail: withoutPrivateReplayDeckNames(detail),
  }
}

export function adminReplayDetail(source: AdminReplaySource): MatchDetail {
  if (source.summary.status !== 'completed') throw new Error('进行中或无效对局不能播放回放')
  if (!Array.isArray(source.replay)) throw new Error('后台对局缺少有效的回放命令')
  const firstState = source.replay[0]?.state
  const winner = source.summary.players.findIndex(player => player.result === 'win')
  return {
    match: {
      matchId: source.summary.matchId,
      roomCode: value(firstState, 'RoomCode', 'roomCode', ''),
      player0: source.summary.players[0]?.displayName || '玩家1',
      player1: source.summary.players[1]?.displayName || '玩家2',
      deck0: '',
      deck1: '',
      startedUtc: source.summary.startedUtc,
      endedUtc: source.summary.endedUtc,
      winner: winner >= 0 ? winner : null,
      finalHash: source.replay.at(-1)?.stateHash || null,
      error: source.summary.error,
      commandCount: source.replay.length,
    },
    commands: source.replay,
    viewerPlayerIndex: 0,
  }
}

function value<T>(raw: any, pascal: string, camel: string, fallback: T): T {
  return (raw?.[pascal] ?? raw?.[camel] ?? fallback) as T
}

function replayCard(raw: any): Card | null {
  if (!raw) return null
  const traits = value<string[]>(raw, 'Traits', 'traits', [])
  const replayCardType = value<string>(raw, 'CardType', 'cardType', '')
  const derivedSpecial = replayCardType === 'token' || traits.some(trait => trait.endsWith('专属'))
  return {
    instanceId: value(raw, 'InstanceId', 'instanceId', ''), cardId: value(raw, 'CardId', 'cardId', ''),
    name: value(raw, 'Name', 'name', '未知卡牌'), cardType: replayCardType, faction: value(raw, 'Faction', 'faction', ''),
    traits, profession: value(raw, 'Profession', 'profession', undefined), imageUrl: value(raw, 'ImageUrl', 'imageUrl', undefined),
    effectText: value(raw, 'EffectText', 'effectText', undefined), cost: value(raw, 'Cost', 'cost', 0),
    hasPrintedCost: value(raw, 'HasPrintedCost', 'hasPrintedCost', !derivedSpecial),
    currentCost: Math.max(0, value(raw, 'CurrentCost', 'currentCost', value(raw, 'Cost', 'cost', 0))),
    baseTroops: Math.max(0, value(raw, 'BaseTroops', 'baseTroops', 0)), troops: Math.max(0, value(raw, 'Troops', 'troops', 0)),
    disasterLevel: value(raw, 'DisasterLevel', 'disasterLevel', 0), trialValue: value(raw, 'TrialValue', 'trialValue', 0),
    attachedCards: value<any[]>(raw, 'AttachedCards', 'attachedCards', []).map(replayCard).filter(Boolean) as Card[],
    tapped: value(raw, 'Tapped', 'tapped', false), hidden: value(raw, 'Hidden', 'hidden', false),
    ownerIndex: value(raw, 'OwnerIndex', 'ownerIndex', undefined),
    identityKnown: value(raw, 'IdentityKnown', 'identityKnown', false), summonRound: value(raw, 'SummonRound', 'summonRound', 0),
    hasCharge: value(raw, 'HasCharge', 'hasCharge', false), hasStrongAttack: value(raw, 'HasStrongAttack', 'hasStrongAttack', false),
    hasSureHit: value(raw, 'HasSureHit', 'hasSureHit', false), cannotAttack: value(raw, 'CannotAttack', 'cannotAttack', false),
    cannotSupport: value(raw, 'CannotSupport', 'cannotSupport', false), immortalUses: value(raw, 'ImmortalUses', 'immortalUses', 0),
  }
}

function replayDisasterView(raw: any): DisasterCardView | null {
  if (!raw) return null
  const instanceId = value(raw, 'InstanceId', 'instanceId', '')
  if (!instanceId) return null
  const hidden = value(raw, 'Hidden', 'hidden', false)
  const cardId = value(raw, 'CardId', 'cardId', '')
  if (hidden || !cardId) return {
    instanceId,
    hidden: true,
    ownerIndex: value(raw, 'OwnerIndex', 'ownerIndex', undefined),
  }
  return replayCard(raw)
}

function replayActiveDisasterAt(detail: MatchDetail, step: number, raw: any, before?: Record<string, any> | null) {
  const hasExplicit = Object.prototype.hasOwnProperty.call(raw ?? {}, 'ActiveDisaster')
    || Object.prototype.hasOwnProperty.call(raw ?? {}, 'activeDisaster')
  if (hasExplicit) return replayCard(value(raw, 'ActiveDisaster', 'activeDisaster', null))
  for (let index = step; index >= 0; index--) {
    const events = value<any[]>(detail.commands[index]?.state, 'Events', 'events', [])
    const latest = [...events].reverse().find(event => ['disaster-reveal', 'disaster-removed'].includes(
      value<string>(event, 'Type', 'type', ''),
    ))
    if (!latest) continue
    if (value<string>(latest, 'Type', 'type', '') === 'disaster-removed') return null
    return replayCard(value<any[]>(latest, 'Cards', 'cards', [])[0])
  }
  return replayCard(before)
}

function replaySessionDisasters(raw: any, activeDisaster: Card | null): DisasterCardView[] {
  const recorded = value<any[]>(raw, 'SessionDisasters', 'sessionDisasters', [])
    .map(replayDisasterView).filter(Boolean) as DisasterCardView[]
  if (recorded.length) return recorded
  const known = [
    ...value<any[]>(raw, 'RevealedDisasters', 'revealedDisasters', []),
    ...value<any[]>(raw, 'ChosenDisasters', 'chosenDisasters', []),
    ...value<any[]>(raw, 'RemovedDisasters', 'removedDisasters', []),
    ...(activeDisaster ? [activeDisaster] : []),
  ].map(replayDisasterView).filter((card): card is DisasterCardView => Boolean(card && !card.hidden))
    .filter((card, index, cards) => cards.findIndex(candidate => candidate.instanceId === card.instanceId) === index)
  const ordinary = known.filter(card => card.cardId !== 'S01-DS10').slice(0, 3)
  while (ordinary.length < 3) ordinary.push({ instanceId: `replay-hidden-disaster-${ordinary.length}`, hidden: true })
  const final = known.find(card => card.cardId === 'S01-DS10')
    ?? { instanceId: 'replay-hidden-final-disaster', hidden: true }
  return [...ordinary, final]
}

function replayAbility(raw: any) {
  return {
    id: value(raw, 'Id', 'id', ''), label: value(raw, 'Label', 'label', ''),
    enabled: value(raw, 'Enabled', 'enabled', undefined), disabledReason: value(raw, 'DisabledReason', 'disabledReason', undefined),
    triggerOnly: value(raw, 'TriggerOnly', 'triggerOnly', undefined),
  }
}

function replayPlayer(raw: any, catalog?: ReadonlyMap<string, ReplayCardDefinition>): PlayerView {
  const zones = value<any>(raw, 'SpecialZones', 'specialZones', {})
  const token = zones.NezhaToken ?? zones.nezhaToken
  const revealed = token && !(token.Hidden ?? token.hidden)
  const nezha = zones.Nezha ?? zones.nezha ?? (token ? {
    attached: true, revealed, cardId: revealed ? token.CardId ?? token.cardId : null,
  } : undefined)
  const fieldRaw = value<any[][]>(raw, 'Field', 'field', [[], []])
  const masterId = value(raw, 'MasterId', 'masterId', '')
  const masterDefinition = catalog?.get(masterId)
  const rawMasterAbilities = value<any[]>(raw, 'MasterAbilities', 'masterAbilities', [])
  const factionRaw = value<any>(raw, 'FactionEffect', 'factionEffect', null)
  const factionCardId = value(factionRaw, 'CardId', 'cardId', '')
  const factionDefinition = catalog?.get(factionCardId)
  const rawFactionAbilities = value<any[]>(factionRaw, 'Abilities', 'abilities', [])
  return {
    playerIndex: value(raw, 'PlayerIndex', 'playerIndex', 0), name: value(raw, 'Name', 'name', '玩家'),
    deckName: '', faction: value(raw, 'Faction', 'faction', ''),
    master: {
      masterId, masterName: value(raw, 'MasterName', 'masterName', masterDefinition?.nameZh ?? '主宰'),
      masterImageUrl: value(raw, 'MasterImageUrl', 'masterImageUrl', masterDefinition?.imageUrl),
      effectText: value(raw, 'MasterEffectText', 'masterEffectText', masterDefinition?.effect),
      abilities: rawMasterAbilities.length ? rawMasterAbilities.map(replayAbility) : undefined,
      hp: Math.max(0, value(raw, 'Hp', 'hp', 0)),
      maxHp: value(raw, 'MaxHp', 'maxHp', 0), tapped: value(raw, 'MasterTapped', 'masterTapped', false),
    },
    factionEffect: factionRaw ? {
      cardId: factionCardId,
      name: value(factionRaw, 'Name', 'name', factionDefinition?.nameZh ?? '阵营效果'),
      imageUrl: value(factionRaw, 'ImageUrl', 'imageUrl', factionDefinition?.imageUrl),
      effectText: value(factionRaw, 'EffectText', 'effectText', factionDefinition?.effect ?? ''),
      abilities: rawFactionAbilities.length ? rawFactionAbilities.map(replayAbility) : undefined,
    } : undefined,
    libraryCount: value<any[]>(raw, 'Library', 'library', []).length,
    hand: value<any[]>(raw, 'Hand', 'hand', []).map(replayCard).filter(Boolean) as Card[],
    handCount: value<any[]>(raw, 'Hand', 'hand', []).length,
    moraleDeck: value<any[]>(raw, 'MoraleDeck', 'moraleDeck', []).map(card => ({
      instanceId: value(card, 'InstanceId', 'instanceId', ''), cardId: value(card, 'CardId', 'cardId', ''),
      tapped: value(card, 'Tapped', 'tapped', false),
    })),
    morale: value<any[]>(raw, 'Morale', 'morale', []).map(card => ({
      instanceId: value(card, 'InstanceId', 'instanceId', ''), cardId: value(card, 'CardId', 'cardId', ''),
      resourceType: value(card, 'ResourceType', 'resourceType', undefined),
      tapped: value(card, 'Tapped', 'tapped', false),
      isGodPower: value(card, 'IsGodPower', 'isGodPower', false),
      cannotUntapAtNextReset: value(card, 'CannotUntapAtNextReset', 'cannotUntapAtNextReset', false),
      cannotUntapUntilRound: value(card, 'CannotUntapUntilRound', 'cannotUntapUntilRound', 0),
    })),
    field: [0, 1].map(row => [0, 1, 2].map(slot => replayCard(fieldRaw?.[row]?.[slot]))),
    relic: replayCard(value(raw, 'Relic', 'relic', null)),
    extraRelics: value<any[]>(raw, 'ExtraRelics', 'extraRelics', []).map(replayCard).filter(Boolean) as Card[],
    graveyard: value<any[]>(raw, 'Graveyard', 'graveyard', []).map(replayCard).filter(Boolean) as Card[],
    resolving: value<any[]>(raw, 'Resolving', 'resolving', []).map(replayCard).filter(Boolean) as Card[],
    specialZones: {
      nezha,
      runes: value(zones, 'Runes', 'runes', 0), trialLevel: value(zones, 'TrialLevel', 'trialLevel', 0),
      godPower: value<any[]>(zones, 'GodPower', 'godPower', []).map(replayCard).filter(Boolean) as Card[],
      trials: value<any[]>(zones, 'Trials', 'trials', []).map(replayCard).filter(Boolean) as Card[],
    },
    temporaryMorale: value(raw, 'TemporaryMorale', 'temporaryMorale', 0),
    mulliganDone: value(raw, 'MulliganDone', 'mulliganDone', false),
  }
}

const phaseNames: Phase[] = [
  'Initiative', 'DisasterPreparation', 'Mulligan', 'Disaster', 'Reset', 'Draw',
  'Morale', 'Main', 'End', 'Defense', 'GameOver',
]

export function replayGameAt(detail: MatchDetail, step: number, catalog?: ReadonlyMap<string, ReplayCardDefinition>,
  activeDisasterBefore?: Record<string, any> | null): GameState | null {
  const command = detail.commands[step]
  const raw = command?.state
  if (!raw) return null
  const rawPhase = value<any>(raw, 'Phase', 'phase', 'Main')
  const defense = value<any>(raw, 'PendingDefense', 'pendingDefense', null)
  const activeDisaster = replayActiveDisasterAt(detail, step, raw, activeDisasterBefore)
  const events: ActionEvent[] = value<any[]>(raw, 'Events', 'events', []).map(event => {
    const semantic = value<any>(event, 'PlayerLogSemantic', 'playerLogSemantic', undefined)
    const combat = value<any>(event, 'PlayerCombat', 'playerCombat', undefined)
    const movement = value<any>(event, 'PlayerBattlefieldMovement', 'playerBattlefieldMovement', undefined)
    const placement = value<any>(event, 'PlayerPublicPlacement', 'playerPublicPlacement', undefined)
    const troopsModifier = value<any>(event, 'PlayerTroopsModifier', 'playerTroopsModifier', undefined)
    const selectedTargets = value<any>(event, 'PlayerSelectedTargets', 'playerSelectedTargets', undefined)
    const disasterValue = value<any>(event, 'PlayerDisasterValue', 'playerDisasterValue', undefined)
    const libraryReturn = value<any>(event, 'PlayerLibraryReturn', 'playerLibraryReturn', undefined)
    // Generic replay-card defaults are presentation placeholders, not recorded target identity.
    const troopsTargetId = value(troopsModifier, 'TargetInstanceId', 'targetInstanceId', undefined)
    const troopsTargets = troopsModifier ? value<any[]>(event, 'Cards', 'cards', [])
      .filter(card => value(card, 'InstanceId', 'instanceId', undefined) === troopsTargetId) : []
    const troopsTargetName = troopsTargets.length === 1
      ? value<unknown>(troopsTargets[0], 'Name', 'name', undefined) : undefined
    const hasRecordedTroopsTargetName = typeof troopsTargetName === 'string' && troopsTargetName.trim().length > 0
    return ({
    sequence: value(event, 'Sequence', 'sequence', 0), type: value(event, 'Type', 'type', ''),
    causeSequence: value(event, 'CauseSequence', 'causeSequence', undefined),
    playerIndex: value(event, 'PlayerIndex', 'playerIndex', undefined), text: value(event, 'Text', 'text', ''),
    effectText: value(event, 'EffectText', 'effectText', undefined),
    effectSceneId: value(event, 'EffectSceneId', 'effectSceneId', undefined),
    effectAbilityId: value(event, 'EffectAbilityId', 'effectAbilityId', undefined),
    effectSegmentId: value(event, 'EffectSegmentId', 'effectSegmentId', undefined),
    effectSegmentIndex: value(event, 'EffectSegmentIndex', 'effectSegmentIndex', undefined),
    effectSegmentCount: value(event, 'EffectSegmentCount', 'effectSegmentCount', undefined),
    effectBranchId: value(event, 'EffectBranchId', 'effectBranchId', undefined),
    effectBranchLabel: value(event, 'EffectBranchLabel', 'effectBranchLabel', undefined),
    effectResultStatus: value(event, 'EffectResultStatus', 'effectResultStatus', undefined),
    originZone: value(event, 'OriginZone', 'originZone', undefined),
    playerLogGroupId: value(event, 'PlayerLogGroupId', 'playerLogGroupId', undefined),
    playerLogTiming: value(event, 'PlayerLogTiming', 'playerLogTiming', undefined),
    playerLogDecisionLabel: value(event, 'PlayerLogDecisionLabel', 'playerLogDecisionLabel', undefined),
    playerLogSemantic: semantic ? {
      actionLabel: value(semantic, 'ActionLabel', 'actionLabel', ''),
      outcomeLabel: value(semantic, 'OutcomeLabel', 'outcomeLabel', ''),
      sourceInstanceId: value(semantic, 'SourceInstanceId', 'sourceInstanceId', undefined),
      sourceName: value(semantic, 'SourceName', 'sourceName', undefined),
      targetInstanceId: value(semantic, 'TargetInstanceId', 'targetInstanceId', undefined),
      targetName: value(semantic, 'TargetName', 'targetName', undefined),
    } : undefined,
    playerCombat: combat ? {
      combatId: value(combat, 'CombatId', 'combatId', undefined),
      eventKind: value(combat, 'EventKind', 'eventKind', undefined),
      outcomeCode: value(combat, 'OutcomeCode', 'outcomeCode', undefined),
      publicReasonCode: value(combat, 'PublicReasonCode', 'publicReasonCode', undefined),
      attackerInstanceId: value(combat, 'AttackerInstanceId', 'attackerInstanceId', undefined),
      targetInstanceId: value(combat, 'TargetInstanceId', 'targetInstanceId', undefined),
      attackerTroops: value(combat, 'AttackerTroops', 'attackerTroops', undefined),
      defenderTroops: value(combat, 'DefenderTroops', 'defenderTroops', undefined),
      masterDamage: value(combat, 'MasterDamage', 'masterDamage', undefined),
    } : undefined,
    playerBattlefieldMovement: movement ? {
      facts: value<any[]>(movement, 'Facts', 'facts', []).map(fact => ({
        instanceId: value(fact, 'InstanceId', 'instanceId', undefined),
        battlefieldPlayerIndex: value(fact, 'BattlefieldPlayerIndex', 'battlefieldPlayerIndex', undefined),
        fromRow: value(fact, 'FromRow', 'fromRow', undefined),
        fromSlot: value(fact, 'FromSlot', 'fromSlot', undefined),
        toRow: value(fact, 'ToRow', 'toRow', undefined),
        toSlot: value(fact, 'ToSlot', 'toSlot', undefined),
      })),
    } : undefined,
    playerTroopsModifier: troopsModifier && hasRecordedTroopsTargetName ? {
      targetInstanceId: value(troopsModifier, 'TargetInstanceId', 'targetInstanceId', undefined),
      targetControllerPlayerIndex: value(troopsModifier, 'TargetControllerPlayerIndex', 'targetControllerPlayerIndex', undefined),
      troopsDelta: value(troopsModifier, 'TroopsDelta', 'troopsDelta', undefined),
      durationCode: value(troopsModifier, 'DurationCode', 'durationCode', undefined),
    } : undefined,
    playerSelectedTargets: selectedTargets && typeof selectedTargets === 'object' ? {
      sourceInstanceId: value(selectedTargets, 'SourceInstanceId', 'sourceInstanceId', ''),
      facts: value<any[]>(selectedTargets, 'Facts', 'facts', []).map(fact => ({
        id: value(fact, 'Id', 'id', ''),
        owner: value(fact, 'Owner', 'owner', -1),
        zone: value(fact, 'Zone', 'zone', ''),
        row: value(fact, 'Row', 'row', -1),
        slot: value(fact, 'Slot', 'slot', -1),
        publicName: value(fact, 'PublicName', 'publicName', null),
        currentCost: value(fact, 'CurrentCost', 'currentCost', null),
        tapped: value(fact, 'Tapped', 'tapped', false),
        isGodPower: value(fact, 'IsGodPower', 'isGodPower', null),
      })),
    } : undefined,
    playerDisasterValue: disasterValue && typeof disasterValue === 'object' ? {
      before: value(disasterValue, 'Before', 'before', undefined),
      after: value(disasterValue, 'After', 'after', undefined),
    } : undefined,
    playerLibraryReturn: libraryReturn && typeof libraryReturn === 'object' && !Array.isArray(libraryReturn) ? {
      operationId: value(libraryReturn, 'OperationId', 'operationId', undefined),
      libraryOwner: value(libraryReturn, 'LibraryOwner', 'libraryOwner', undefined),
      topCount: value(libraryReturn, 'TopCount', 'topCount', undefined),
      bottomCount: value(libraryReturn, 'BottomCount', 'bottomCount', undefined),
      shuffledCount: value(libraryReturn, 'ShuffledCount', 'shuffledCount', undefined),
      identitiesPublic: value(libraryReturn, 'IdentitiesPublic', 'identitiesPublic', undefined),
    } : undefined,
    playerPublicPlacement: placement ? {
      instanceId: value(placement, 'InstanceId', 'instanceId', undefined),
      ownerPlayerIndex: value(placement, 'OwnerPlayerIndex', 'ownerPlayerIndex', undefined),
      controllerPlayerIndex: value(placement, 'ControllerPlayerIndex', 'controllerPlayerIndex', undefined),
      row: value(placement, 'Row', 'row', undefined),
      slot: value(placement, 'Slot', 'slot', undefined),
      tapped: value(placement, 'Tapped', 'tapped', undefined),
      durationCode: value(placement, 'DurationCode', 'durationCode', undefined),
    } : undefined,
    cards: value<any[]>(event, 'Cards', 'cards', []).map(replayCard).filter(Boolean) as Card[],
    })
  })
  return {
    matchId: value(raw, 'MatchId', 'matchId', detail.match.matchId),
    roomCode: value(raw, 'RoomCode', 'roomCode', detail.match.roomCode),
    you: detail.viewerPlayerIndex ?? 0, revision: command.revision ?? 0,
    activePlayer: value(raw, 'ActivePlayer', 'activePlayer', 0), firstPlayer: value(raw, 'FirstPlayer', 'firstPlayer', 0),
    diceWinner: value(raw, 'DiceWinner', 'diceWinner', 0), initiativeRolls: value(raw, 'InitiativeRolls', 'initiativeRolls', [0, 0]),
    phase: typeof rawPhase === 'number' ? phaseNames[rawPhase] ?? 'Main' : rawPhase,
    round: value(raw, 'Round', 'round', 1), disasterMode: value(raw, 'DisasterMode', 'disasterMode', 'all'),
    disasterValue: value(raw, 'DisasterValue', 'disasterValue', 0),
    activeDisaster,
    disasterDeck: value<any[]>(raw, 'DisasterDeck', 'disasterDeck', []).map(() => ({ hidden: true })),
    bannedDisasters: value<any[]>(raw, 'BannedDisasters', 'bannedDisasters', []).map(replayCard).filter(Boolean) as Card[],
    removedDisasters: value<any[]>(raw, 'RemovedDisasters', 'removedDisasters', []).map(replayCard).filter(Boolean) as Card[],
    revealedDisasters: value<any[]>(raw, 'RevealedDisasters', 'revealedDisasters', []).map(replayCard).filter(Boolean) as Card[],
    chosenDisasters: value<any[]>(raw, 'ChosenDisasters', 'chosenDisasters', []).map(replayDisasterView).filter(Boolean) as DisasterCardView[],
    sessionDisasters: replaySessionDisasters(raw, activeDisaster),
    disasterPreparationStep: value(raw, 'DisasterPreparationStep', 'disasterPreparationStep', 0),
    players: value<any[]>(raw, 'Players', 'players', []).map(player => replayPlayer(player, catalog)),
    pendingDefense: defense ? {
      attackerPlayer: value(defense, 'AttackerPlayer', 'attackerPlayer', 0),
      attackerInstanceId: value(defense, 'AttackerInstanceId', 'attackerInstanceId', ''),
      stage: value(defense, 'Stage', 'stage', 'DefenseChoice'),
      attackValue: value(defense, 'AttackValue', 'attackValue', 0),
      target: {
        type: value(value(defense, 'Target', 'target', {}), 'Type', 'type', 'master'),
        instanceId: value(value(defense, 'Target', 'target', {}), 'InstanceId', 'instanceId', undefined),
      },
    } : null,
    winner: value(raw, 'Winner', 'winner', null),
    prompts: [], effectStack: [], waitingPrompt: null,
    recentEvents: events, lastAction: events.at(-1) ?? null,
    legalAttackTargets: {}, stateHash: command.stateHash ?? '',
  }
}

const replaySourceEventTypes = new Set([
  'play', 'attack', 'move', 'reveal', 'disaster-reveal', 'effect-trigger',
  'effect-activation', 'response',
])
const replaySystemEventTypes = new Set([
  'phase', 'phase-detail', 'turn-start', 'turn-end', 'end-turn', 'dice', 'initiative-choice',
  'prompt', 'prompt-resolved', 'priority-pass', 'stack-open', 'stack-push', 'stack-resolve',
])

function publicReplayCards(game: GameState): Card[] {
  return [
    ...(game.activeDisaster ? [game.activeDisaster] : []),
    ...game.players.flatMap(player => [
      ...player.field.flat().filter(Boolean) as Card[], ...(player.graveyard ?? []), ...(player.resolving ?? []),
      ...(player.relic ? [player.relic] : []), ...(player.extraRelics ?? []), ...(player.specialZones?.trials ?? []),
    ]),
  ]
}

function replayDefinitionCard(definition: ReplayCardDefinition, instanceId: string): Card {
  return {
    instanceId, cardId: definition.id, name: definition.nameZh, cardType: definition.cardType,
    isCounterTactic: definition.isCounterTactic,
    faction: definition.faction, imageUrl: definition.imageUrl, effectText: definition.effect,
    cost: 0, baseTroops: 0, troops: 0, disasterLevel: 0, tapped: false, summonRound: 0,
  }
}

function replayMasterSource(game: GameState, playerIndex: number,
  catalog: ReadonlyMap<string, ReplayCardDefinition>): Card | null {
  const player = game.players.find(candidate => candidate.playerIndex === playerIndex)
  if (!player) return null
  const definition = catalog.get(player.master.masterId)
  return {
    instanceId: `master-${player.playerIndex}`, cardId: player.master.masterId,
    name: player.master.masterName || definition?.nameZh || '主宰', cardType: 'master', faction: player.faction,
    imageUrl: player.master.masterImageUrl ?? definition?.imageUrl,
    effectText: player.master.effectText ?? definition?.effect,
    cost: 0, baseTroops: 0, troops: 0, disasterLevel: 0,
    tapped: Boolean(player.master.tapped), summonRound: 0,
  }
}

function replayFactionSource(game: GameState, playerIndex: number,
  catalogDefinitions: readonly ReplayCardDefinition[], catalog: ReadonlyMap<string, ReplayCardDefinition>): Card | null {
  const player = game.players.find(candidate => candidate.playerIndex === playerIndex)
  if (!player) return null
  const factionEffect = player.factionEffect
  const definition = factionEffect?.cardId
    ? catalog.get(factionEffect.cardId)
    : catalogDefinitions.find(card => card.faction === player.faction && card.cardType === 'rune' && card.nameZh.startsWith('士气·'))
  if (!factionEffect && !definition) return null
  return {
    instanceId: `faction-${player.playerIndex}`, cardId: factionEffect?.cardId || definition!.id,
    name: factionEffect?.name || definition!.nameZh, cardType: definition?.cardType || 'rune', faction: player.faction,
    imageUrl: factionEffect?.imageUrl ?? definition?.imageUrl,
    effectText: factionEffect?.effectText || definition?.effect,
    cost: 0, baseTroops: 0, troops: 0, disasterLevel: 0, tapped: false, summonRound: 0,
  }
}

function replayStructuredSource(game: GameState, instanceId: string,
  catalogDefinitions: readonly ReplayCardDefinition[], catalog: ReadonlyMap<string, ReplayCardDefinition>): Card | null {
  const masterMatch = /^master-(\d+)$/.exec(instanceId)
  if (masterMatch) return replayMasterSource(game, Number(masterMatch[1]), catalog)
  const factionMatch = /^faction-(\d+)$/.exec(instanceId)
  if (factionMatch) return replayFactionSource(game, Number(factionMatch[1]), catalogDefinitions, catalog)
  const masterOwner = game.players.find(player => player.master.masterId === instanceId)
  return masterOwner ? replayMasterSource(game, masterOwner.playerIndex, catalog) : null
}

export function replayFocusCardAt(detail: MatchDetail, step: number,
  catalogDefinitions: readonly ReplayCardDefinition[] = [], activeDisasterBefore?: Record<string, any> | null): Card | null {
  const catalog = new Map(catalogDefinitions.map(card => [card.id, card]))
  const game = replayGameAt(detail, step, catalog, activeDisasterBefore)
  const recorded = detail.commands[step]
  if (!game || !recorded) return null
  const command = recorded.command ?? {}
  const commandType = String(command.type ?? command.Type ?? '').toLocaleLowerCase()
  const previousRaw = detail.commands[step - 1]?.state
  const promptId = String(command.promptId ?? command.PromptId ?? '')
  const previousPrompt = promptId
    ? value<any[]>(previousRaw, 'Prompts', 'prompts', []).find(prompt => value(prompt, 'PromptId', 'promptId', '') === promptId)
    : null
  const promptSourceInstanceId = previousPrompt ? value(previousPrompt, 'SourceInstanceId', 'sourceInstanceId', '') : ''
  const explicitInstanceId = [promptSourceInstanceId, ...['sourceInstanceId', 'cardInstanceId', 'attackerInstanceId']
    .map(key => command[key] ?? command[key[0].toUpperCase() + key.slice(1)])
    ].find(value => typeof value === 'string' && value) as string | undefined
  if (explicitInstanceId) {
    const previousGame = step > 0 ? replayGameAt(detail, step - 1, catalog, activeDisasterBefore) : null
    const structured = replayStructuredSource(game, explicitInstanceId, catalogDefinitions, catalog)
      ?? (previousGame ? replayStructuredSource(previousGame, explicitInstanceId, catalogDefinitions, catalog) : null)
    if (structured) return structured
    const match = [...publicReplayCards(game), ...(previousGame ? publicReplayCards(previousGame) : [])]
      .find(card => card.instanceId === explicitInstanceId)
    if (match) return match
  }
  const explicitCardId = String(command.sourceCardId ?? command.SourceCardId
    ?? (previousPrompt ? value(previousPrompt, 'SourceCardId', 'sourceCardId', '') : ''))
  const explicitDefinition = catalog.get(explicitCardId)
  if (explicitDefinition) return replayDefinitionCard(explicitDefinition, explicitInstanceId || `replay-source-${explicitCardId}`)
  const actor = game.players[recorded.playerIndex]
  if (actor && commandType.includes('master')) {
    const definition = catalog.get(actor.master.masterId)
    return {
      instanceId: `master-${actor.playerIndex}`, cardId: actor.master.masterId, name: actor.master.masterName,
      cardType: 'master', faction: actor.faction, imageUrl: actor.master.masterImageUrl,
      effectText: actor.master.effectText ?? definition?.effect, cost: 0, baseTroops: 0, troops: 0,
      disasterLevel: 0, tapped: Boolean(actor.master.tapped), summonRound: 0,
    }
  }
  if (actor && commandType.includes('faction')) {
    const definition = catalogDefinitions.find(card => card.cardType === 'faction' && card.faction === actor.faction)
    if (definition) return {
      instanceId: `faction-${actor.playerIndex}`, cardId: definition.id, name: definition.nameZh,
      cardType: definition.cardType, faction: definition.faction, imageUrl: definition.imageUrl,
      effectText: definition.effect, cost: 0, baseTroops: 0, troops: 0, disasterLevel: 0, tapped: false, summonRound: 0,
    }
  }
  const previousSequence = step > 0
    ? Math.max(0, ...value<any[]>(detail.commands[step - 1]?.state, 'Events', 'events', []).map(event => value(event, 'Sequence', 'sequence', 0)))
    : 0
  const sourceEvents = [...(game.recentEvents ?? [])]
    .filter(event => event.sequence > previousSequence && !replaySystemEventTypes.has(event.type)
      && replaySourceEventTypes.has(event.type) && event.cards?.length)
  const actorSourceEvents = sourceEvents.filter(event => event.playerIndex === recorded.playerIndex)
  const sourceEvent = (actorSourceEvents.length ? actorSourceEvents : sourceEvents)
    .sort((left, right) => right.sequence - left.sequence)[0]
  return sourceEvent?.cards?.[0] ?? null
}
