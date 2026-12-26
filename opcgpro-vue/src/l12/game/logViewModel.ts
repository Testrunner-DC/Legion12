import type { ActionEvent, Card, GameState, PlayerLibraryReturn } from '../types'
import { declinedLotusText, failedCounterSlotText, moraleFlipResultText, moraleFlipText, playerEffectText, publicPaidCostReceipt, runeOutcome, runeResult } from './effectResultPresentation.ts'
import { presentDice } from './board/diceValues.ts'
import { battlefieldSlotLabel } from './battlefieldTargetPresentation.ts'

export type IconKind = 'attack' | 'defense' | 'support' | 'effect' | 'disaster'
  | 'dice' | 'hand-add' | 'draw' | 'play' | 'info' | 'game-over'
export type LogPart = { text: string; card?: Card }
export type LogBadge = { value: string; tone: 'pos' | 'neg' | 'info' }
export type LogSide = '我方' | '对方' | '下方' | '上方'
export type LogLineRow = {
  kind: 'line'
  sequence: number
  icon: IconKind
  actor: LogSide | `${LogSide}·${string}` | null
  parts: LogPart[]
  badges: LogBadge[]
  effectText?: string
  detail?: LogLineRow[]
}
export type LogTurnRow = { kind: 'turn'; sequence: number; round: number; side: LogSide }
export type LogCombatRow = {
  kind: 'combat'
  sequence: number
  attacker: Card
  defender: Card | '主宰' | '目标'
  attackTroops?: number
  defendTroops?: number
  result: string
  damage?: number
  detail: LogLineRow[]
}
export type LogRow = LogTurnRow | LogLineRow | LogCombatRow

export const PLAYER_LOG_REDLINE_TERMS = [
  '入栈', '堆叠', '校验', '声明', '结算步骤', '事务', '派生', '重新校验', '空堆叠', '失效',
] as const

export const PLAYER_LOG_VISIBLE_TYPES = new Set([
  'play', 'attack', 'defense', 'support', 'counter-set', 'move', 'effect', 'faction-effect',
  'promotion', 'put', 'search', 'reveal', 'game-over', 'special-victory', 'damage', 'heal',
  'draw', 'discard', 'grave', 'return', 'leave', 'morale', 'runes', 'dice', 'turn-start', 'turn-begin',
  'initiative-choice', 'mulligan',
  // 玩家选择的 A 方案：效果/登场结果单独成行，只报结果，不再拼进上一行摘要。
  'effect', 'faction-effect', 'effect-result', 'enter', 'promotion', 'disaster', 'disaster-active', 'disaster-value',
  'trial', 'trial-action', 'enter', 'attach', 'counter-displaced', 'counter-replaced',
  'mill', 'library', 'reorder', 'continuous', 'extra-turn', 'cost', 'troops-modifier', 'target-selected',
])

export const PLAYER_LOG_HIDDEN_TYPES = new Set([
  'effect-cancelled', 'effect-failed', 'effect-noop', 'effect-declined', 'effect-negated',
  'effect-prevented', 'heal-prevented', 'ability-rejected', 'ability-cancelled', 'defense-invalid',
  'effect-skipped', 'effect-skip', 'effect-rejected', 'effect-abandoned', 'attack-aborted',
  'phase', 'phase-detail', 'draw-skipped', 'prompt', 'priority-pass', 'stack-push', 'stack-deferred',
  'stack-open', 'stack-resolve', 'end-turn', 'disaster-removed', 'match-created', 'initiative',
  'disaster-selected', 'disaster-deck-ready', 'mulligan-start', 'shuffle', 'combat-stage',
  'combat-resume', 'attack-ended', 'effect-order', 'authority-event', 'promotion-stack-leave',
  'replacement-transaction', 'derived-vanished', 'support-skipped', 'replacement',
  'activation-declare', 'activation-reconciled', 'trigger-order', 'trial-order', 'kill-source',
  'library-orientation', 'private-return', 'private-disaster-reveal',
  'disaster-trigger-source', 'disaster-public', 'setup', 'setup-timeout',
  'piercing', 'game-invalid', 'game-draw', 'gm', 'response', 'effect-announced', 'effect-result',
  'prompt-resolved', 'disaster-banned',
])

const COST_MERGE_RESULT_TYPES = new Set([
  'effect', 'faction-effect', 'runes', 'morale', 'trial-action', 'trial', 'enter',
])

const changePattern = /(?:增加|减少|追加|抽取|弃置|失去|恢复|位移|获得|受到)\s*(-?\d+)\s*(?:张|点|格|士气|神力|符文)?/g
const forbiddenPattern = new RegExp(PLAYER_LOG_REDLINE_TERMS.join('|'))

function side(playerIndex: number | undefined, you: number, neutralView = false): LogSide | null {
  return playerIndex == null ? null
    : playerIndex === you ? neutralView ? '下方' : '我方' : neutralView ? '上方' : '对方'
}

export function gameOverTitle(game: Pick<GameState, 'winner' | 'players' | 'you' | 'variant'>, neutralView: boolean, agreedDraw: boolean) {
  if (game.winner == null) return agreedDraw ? '平局' : '对局无效'
  if (game.variant) {
    const winner = game.variant.seats[game.winner]
    if (!neutralView) return winner === game.variant.seats[game.you] ? '胜利' : '败北'
    return game.players.filter(p => game.variant?.seats[p.playerIndex] === winner).map(p => p.name).join('、') + ' 获胜'
  }
  if (!neutralView) return game.winner === game.you ? '胜利' : '败北'
  const position = side(game.winner, game.you, true)
  const name = game.players.find(player => player.playerIndex === game.winner)?.name
  return name ? `${position}（${name}）获胜` : `${position}获胜`
}

function publicCards(event: ActionEvent) {
  return [...new Map((event.cards ?? [])
    .filter(card => !card.hidden && Boolean(card.name))
    .map(card => [card.instanceId || `${card.cardId}:${card.name}`, card])).values()]
}

function firstPublicCard(event: ActionEvent) { return publicCards(event)[0] }
function numberAfter(text: string, pattern: RegExp, fallback = 0) {
  const match = pattern.exec(text)
  return match ? Number(match[1]) : fallback
}
function countFrom(text: string, fallback = 1) {
  return numberAfter(text, /(-?\d+)\s*(?:张|点|格|枚|士气|神力|符文)/, fallback)
}
function badge(value: number, unit: string, invert = false): LogBadge {
  const signed = value > 0 ? `+${value}` : `${value}`
  const tone = (invert ? value < 0 : value > 0) ? 'pos' : value === 0 ? 'info' : 'neg'
  return { value: `${signed}${unit}`, tone }
}
function cardPart(card: Card | undefined, fallback = '隐藏卡牌'): LogPart {
  return card ? { text: `〈${card.name}〉`, card } : { text: fallback }
}
function cardParts(cards: Card[]) {
  return cards.flatMap((card, index) => [
    ...(index ? [{ text: '、' } satisfies LogPart] : []),
    cardPart(card),
  ])
}
function containsOnlyZeroChange(event: ActionEvent) {
  const changes = [...event.text.matchAll(changePattern)]
  return changes.length > 0 && changes.every(item => Number(item[1]) === 0)
}
function safeEffectText(event: ActionEvent) {
  // The recipient may see a redacted source. Never reintroduce it through prose.
  if (event.cards?.[0]?.hidden || event.cards?.some(card => card.hidden && card.name && event.effectText?.includes(card.name))) return
  const value = playerEffectText(event)
  return value && !forbiddenPattern.test(value) ? value : undefined
}
function sourceCard(event: ActionEvent, excluded?: Card) {
  return publicCards(event).find(card => card.instanceId !== excluded?.instanceId && card.cardId !== excluded?.cardId)
}
function sourceNameFromText(text: string, target?: Card) {
  const names = [...text.matchAll(/〈([^〉]+)〉/g)].map(match => match[1])
  const bracketed = names.find(name => name !== target?.name)
  if (bracketed) return bracketed
  return text.match(/^([^〈〉：]{1,24}?)(?:展示|确认|将)/)?.[1]?.trim()
}
function line(sequence: number, icon: IconKind, actor: LogLineRow['actor'], parts: LogPart[], badges: LogBadge[] = [], effectText?: string): LogLineRow {
  return { kind: 'line', sequence, icon, actor, parts, badges, effectText }
}

function playerLogMetadataScore(event: ActionEvent) {
  return Number(Boolean(event.playerLogGroupId))
    + Number(Boolean(event.playerLogTiming))
    + Number(Boolean(event.playerLogDecisionLabel))
    + Number(Boolean(event.effectResultStatus))
}

function disasterValueText(event: ActionEvent): string | null {
  if (event.type !== 'disaster-value') return null
  const before = event.playerDisasterValue?.before
  const after = event.playerDisasterValue?.after
  if (before == null || after == null || !Number.isInteger(before) || !Number.isInteger(after)
    || before < 0 || after < 0 || before > 2147483647 || after > 2147483647) return null
  return before === after ? `天灾值保持 ${after}` : `天灾值 ${before}→${after}`
}

type LibraryReturnReceipt = Required<PlayerLibraryReturn>
const LIBRARY_RETURN_EVENT_TYPES = new Set(['return', 'library', 'reorder', 'leave', 'promotion-stack-leave'])

// A host leave is attributed to its controller; promotion foundations and the
// destination return are attributed to the original owner. Both can be members
// of one actual operation. Keep raw actors intact and normalize only this log key.
function libraryReturnLogActor(event: ActionEvent) {
  return event.type === 'leave' ? event.playerLibraryReturn?.libraryOwner : event.playerIndex
}

function libraryReturnOperationKey(event: ActionEvent): string | null {
  if (!LIBRARY_RETURN_EVENT_TYPES.has(event.type)
    || !validLogSeat(event.playerIndex, 4)) return null
  const id = event.playerLibraryReturn?.operationId
  return typeof id === 'string' && /^library-return:[0-3]:[1-9][0-9]*$/.test(id)
    ? `${id}|${libraryReturnLogActor(event)}` : null
}

function libraryReturnReceipt(event: ActionEvent): LibraryReturnReceipt | null {
  if (!libraryReturnOperationKey(event)) return null
  const fact = event.playerLibraryReturn
  const operation = typeof fact?.operationId === 'string'
    ? /^library-return:([0-3]):([1-9][0-9]*)$/.exec(fact.operationId) : null
  if (!fact || !operation || Number(operation[1]) !== fact.libraryOwner
    || (event.playerLogGroupId != null && event.playerLogGroupId !== fact.operationId)
    || !Number.isSafeInteger(Number(operation[2])) || !Number.isSafeInteger(event.sequence)
    || event.sequence < Number(operation[2]) || typeof fact.identitiesPublic !== 'boolean') return null
  const counts = [fact.topCount, fact.bottomCount, fact.shuffledCount]
  if (counts.some(count => typeof count !== 'number' || !Number.isInteger(count)
    || count < 0 || count > 2147483647)) return null
  const total = counts.reduce<number>((sum, count) => sum + (count ?? 0), 0)
  if (total <= 0 || total > 2147483647
    || (fact.shuffledCount! > 0 && (fact.topCount! > 0 || fact.bottomCount! > 0))) return null
  return fact as LibraryReturnReceipt
}

function projectLibraryReturns(events: ActionEvent[], you: number, neutralView: boolean, names: string[]): LogLineRow | null {
  if (events.some(event => !validLogSeat(event.playerIndex, names.length)
    || !validLogSeat(event.playerLibraryReturn?.libraryOwner, names.length))) return null
  const receipts = events.map(libraryReturnReceipt)
  if (!receipts.length || receipts.some(fact => !fact)) return null
  const first = receipts[0]!
  if (receipts.some(fact => fact!.operationId !== first.operationId
    || fact!.libraryOwner !== first.libraryOwner)
    || events.some(event => libraryReturnLogActor(event) !== libraryReturnLogActor(events[0]))) return null
  const top = receipts.reduce((sum, fact) => sum + fact!.topCount, 0)
  const bottom = receipts.reduce((sum, fact) => sum + fact!.bottomCount, 0)
  const shuffled = receipts.reduce((sum, fact) => sum + fact!.shuffledCount, 0)
  if (top + bottom + shuffled > 2147483647 || shuffled > 0 && top + bottom > 0) return null
  // Cards come exclusively from this recipient's projection, never from the
  // identity-public flag, an earlier leave, raw text or another viewer's state.
  const cards = [...new Map(events.flatMap(publicCards)
    .map(card => [card.instanceId || `${card.cardId}:${card.name}`, card])).values()]
  const destination = shuffled ? '返回牌库并重洗'
    : top && bottom ? '返回牌库' : bottom ? '返回牌库底部' : '返回牌库顶部'
  return line(events[0].sequence, 'info', logActor(first.libraryOwner, you, neutralView, names), [
    ...cardParts(cards), { text: `${destination}（${top + bottom + shuffled}张）` },
  ], top && bottom ? [
    { value: `顶部 ${top}张`, tone: 'info' }, { value: `底部 ${bottom}张`, tone: 'info' },
  ] : [])
}

const structuredFactKeys = [
  'playerLogSemantic', 'playerCombat', 'playerBattlefieldMovement',
  'playerPublicPlacement', 'playerTroopsModifier', 'playerDisasterValue', 'playerSelectedTargets', 'playerLibraryReturn',
] as const
type StructuredFactKey = typeof structuredFactKeys[number]

function hasUsableStructuredFact(event: ActionEvent, key: StructuredFactKey) {
  const fact = event[key]
  if (!fact) return false
  if (key === 'playerLibraryReturn') return libraryReturnReceipt(event) !== null
  if (key === 'playerDisasterValue') return disasterValueText(event) !== null
  if (key === 'playerBattlefieldMovement') return projectBattlefieldMovement(event, 0, false) !== null
  if (key === 'playerPublicPlacement') return projectPublicPlacement(event, 0, false) !== null
  if (key === 'playerTroopsModifier') return event.type === 'troops-modifier'
    && projectTroopsModifier(event, 0, false).parts[0]?.text !== '兵力修正详情未记录'
  if (key === 'playerSelectedTargets') return projectSelectedTargets(event, 0, false) !== null
  if (key === 'playerCombat') return Boolean(event.playerCombat?.combatId && event.playerCombat.eventKind)
  return Boolean(event.playerLogSemantic?.actionLabel && event.playerLogSemantic.outcomeLabel)
}

function factSignature(value: unknown): string {
  if (Array.isArray(value)) return `[${value.map(factSignature).join(',')}]`
  if (value && typeof value === 'object') return `{${Object.entries(value)
    .sort(([left], [right]) => left.localeCompare(right))
    .map(([key, item]) => `${JSON.stringify(key)}:${factSignature(item)}`).join(',')}}`
  return JSON.stringify(value)
}

function eventIdentitySignature(event: ActionEvent) {
  const cards = (event.cards ?? []).map(card => ({
    instanceId: card.instanceId, cardId: card.cardId,
    hidden: Boolean(card.hidden), name: card.hidden ? undefined : card.name,
  })).sort((a, b) => factSignature(a).localeCompare(factSignature(b)))
  return factSignature({ type: event.type, playerIndex: event.playerIndex, cards })
}

function sameEventIdentity(left: ActionEvent, right: ActionEvent) {
  return eventIdentitySignature(left) === eventIdentitySignature(right)
}

const groupedMetadataKeys = [
  'playerLogGroupId', 'playerLogTiming', 'playerLogDecisionLabel', 'effectResultStatus',
] as const

function coalesceDuplicateEvents(events: ActionEvent[]): ActionEvent | null {
  if (events.length === 1) return events[0]
  const divergentActorOrType = events.some(event => event.type !== events[0].type
    || event.playerIndex !== events[0].playerIndex)
  const settledStructuredFact = structuredFactKeys.some(key => {
    const signatures = events.filter(event => hasUsableStructuredFact(event, key))
      .map(event => factSignature(event[key]))
    return signatures.length > 0 && new Set(signatures).size === 1
  })
  const rawTextConflict = new Set(events.map(event => factSignature({
    text: event.text, effectText: event.effectText,
  }))).size > 1
  // A sequence is the authority identity. If reconnect copies disagree about
  // actor, action type, or an unstructured player-facing result, no copy is a
  // safe fact to display. Structured facts may still settle wording differences.
  if ((divergentActorOrType || rawTextConflict) && !settledStructuredFact) return null
  const factCount = (event: ActionEvent) => structuredFactKeys
    .filter(key => hasUsableStructuredFact(event, key)).length
  const divergentIdentity = events.some(event => !sameEventIdentity(events[0], event))
  const publicCardCount = (event: ActionEvent) => publicCards(event).length
  const hiddenCardCount = (event: ActionEvent) => (event.cards ?? [])
    .filter(card => card.hidden).length
  const ranked = [...events].sort((left, right) =>
    (divergentIdentity ? publicCardCount(left) - publicCardCount(right)
      || hiddenCardCount(right) - hiddenCardCount(left) : 0)
    || factCount(right) - factCount(left)
    || playerLogMetadataScore(right) - playerLogMetadataScore(left)
    || eventIdentitySignature(left).localeCompare(eventIdentitySignature(right)))
  const base = ranked[0]
  const compatible = events.filter(event => sameEventIdentity(base, event))
  const metadataConflict = groupedMetadataKeys.some(key =>
    new Set(compatible.map(event => event[key]).filter(value => value != null)).size > 1)
  const factSources = metadataConflict ? [base] : compatible
  const globallyConflictingFacts = new Set(structuredFactKeys.filter(key =>
    new Set(events.filter(event => hasUsableStructuredFact(event, key))
      .map(event => factSignature(event[key]))).size > 1))
  // Preserve lazy fields such as legacy Text accessors: projection only reads
  // the fields relevant to the event, so deduplication must do the same.
  const merged = Object.create(base) as ActionEvent
  const set = (key: keyof ActionEvent, value: unknown) =>
    Object.defineProperty(merged, key, { value, enumerable: true, configurable: true })
  if (divergentIdentity) set('cards', [])
  for (const key of structuredFactKeys) {
    if (globallyConflictingFacts.has(key)
      || (key === 'playerLibraryReturn' && events.some(event => event[key] != null && !hasUsableStructuredFact(event, key)))
      || (divergentIdentity && key !== 'playerDisasterValue')) {
      // Preserve an invalid marker so ambiguous return receipts cannot fall
      // through to untrusted legacy text and guess a top/bottom destination.
      set(key, key === 'playerLibraryReturn' && events.some(event => event.playerLibraryReturn != null) ? {} : undefined)
      continue
    }
    const facts = factSources.filter(event => hasUsableStructuredFact(event, key))
      .map(event => event[key])
    const distinct = [...new Map(facts.map(fact => [factSignature(fact), fact])).values()]
    // A conflicting same-sequence receipt is ambiguous; never combine fields
    // from different claims or present an arbitrary value as settled fact.
    if (distinct.length === 1) set(key, distinct[0])
    else if (distinct.length > 1) set(key, undefined)
  }
  // Group, timing, decision and result form one receipt. Choose a complete
  // existing tuple; never fill its gaps from a different group or timing.
  const metadataSource = metadataConflict || divergentIdentity ? null : [...compatible]
    .sort((left, right) => playerLogMetadataScore(right) - playerLogMetadataScore(left))[0]
  for (const key of groupedMetadataKeys) set(key, metadataSource?.[key])
  return merged
}

function strictlyOrdered(events: ActionEvent[]) {
  // A live ordered window already has one authority per sequence. Reconnect
  // copies, ties and unordered archives still take the conservative merge.
  return events.every((event, i) => Number.isSafeInteger(event.sequence)
    && (i === 0 || event.sequence > events[i - 1]!.sequence))
}

function mergeEventCopies(events: ActionEvent[]) {
  const bySequence = new Map<number, ActionEvent[]>()
  for (const event of [...events].sort((left, right) => left.sequence - right.sequence)) {
    const copies = bySequence.get(event.sequence) ?? []
    copies.push(event)
    bySequence.set(event.sequence, copies)
  }
  return [...bySequence.values()].map(coalesceDuplicateEvents)
    .filter((event): event is ActionEvent => event !== null)
}

function timingLabel(timing: string | undefined) {
  if (timing === 'enter' || timing === 'promotion-enter') return '登场时效果'
  if (timing === 'active') return '主动效果'
  if (timing === 'attack') return '进攻时效果'
  if (timing === 'death') return '阵亡时效果'
  if (timing === 'leave') return '离场时效果'
  return '效果'
}

const resultLabels: Record<string, string> = {
  resolved: '完成', negated: '被无效', failed: '未能完成',
  skipped: '跳过', declined: '未发动',
}

function groupedResultDetail(event: ActionEvent, you: number, source: Card, showPaidCost: boolean, neutralView: boolean, names: string[]): LogLineRow | null {
  const status = event.effectResultStatus
  if (event.type !== 'effect-result' || !status || !resultLabels[status]) return null
  const matches = (event.cards ?? []).filter(card => card.instanceId === source.instanceId)
  if (matches.length !== 1 || matches[0].hidden || !matches[0].name?.trim()) return null
  const segment = event.effectSegmentIndex != null && event.effectSegmentCount != null
    ? `第${event.effectSegmentIndex}/${event.effectSegmentCount}段` : '效果'
  const receipt = event.playerLogSemantic?.sourceInstanceId === source.instanceId
    ? event.playerLogSemantic.outcomeLabel : undefined
  const processedTarget = event.playerLogSemantic?.sourceInstanceId === source.instanceId
    && event.playerLogSemantic.targetInstanceId && event.playerLogSemantic.targetName
    ? event.playerLogSemantic.targetName : undefined
  // The producer emits these two clauses as one receipt.  A continuation can carry
  // the same cumulative paid-cost summary, so only its latest copy is shown.
  const paidMarker = '已支付费用：'
  const paidAt = receipt?.indexOf(paidMarker) ?? -1
  const decline = declinedLotusText(event, source)
  const reason = decline ? undefined : paidAt < 0 ? receipt : receipt?.slice(0, paidAt).replace(/；$/, '')
  const paid = showPaidCost ? publicPaidCostReceipt(event, source) : null
  const onlyStep = status === 'resolved' && event.effectSegmentIndex === 1 && event.effectSegmentCount === 1
  const parts = [
    onlyStep ? null : decline ?? `${segment}${resultLabels[status]}`,
    processedTarget && `实际处理目标：〈${processedTarget}〉`,
    reason,
    paid,
  ].filter((text): text is string => Boolean(text))
  return parts.length ? line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names),
    parts.map((text, i) => ({ text: i ? '；' + text : text }))) : null
}

// Keep public card references in the same row as their actual library discard.
// Neither audit prose nor another event may supply missing identities.
function appendLogParts(parts: LogPart[], incoming: LogPart[]) {
  for (const part of incoming) {
    const last = parts.at(-1)
    if (last && !last.card && !part.card) last.text += part.text
    else parts.push({ ...part })
  }
}

function millLogParts(event: ActionEvent, you: number, neutralView: boolean, contextActor: number | undefined, names: string[]): LogPart[] {
  const cards = publicCards(event)
  const count = numberAfter(event.text, /牌库顶部\s*(\d+)\s*张/, countFrom(event.text, cards.length))
  const amount = Number.isSafeInteger(count) && count >= 0 ? count : null
  const actor = event.playerIndex !== contextActor ? logActor(event.playerIndex, you, neutralView, names) : null
  // A contradictory count cannot establish which of the supplied identities moved.
  const knownCards = amount != null && cards.length <= amount ? cards : []
  return [{ text: `${actor ?? ''}弃置牌库顶部${amount == null ? '卡牌（数量未记录）' : `${amount}张牌`}${knownCards.length ? '：' : ''}` },
    ...cardParts(knownCards)]
}

function projectGroupedAction(events: ActionEvent[], indexes: number[], you: number, neutralView: boolean, names: string[]): LogLineRow | null {
  const group = indexes.map(index => events[index])
  const play = group.find(event => event.type === 'play')
  const first = play ?? group[0]
  if (!first) return null
  if (group.every(event => event.type === 'target-selected'))
    return projectSelectedTargets(first, you, neutralView, true, names)

  if (first.playerLogTiming === 'turn-start' || first.playerLogGroupId?.startsWith('turn:')) {
    // Avalon publishes its rune gain separately. Keep the public trial outcome in this turn group.
    const advance = group.find(e => e.type === 'trial' && firstPublicCard(e)?.cardId === 'S02-06D1')
    if (advance && group.some(e => e.type === 'effect-result' && e.effectText?.startsWith('试炼 +1，符文')
      && firstPublicCard(e)?.instanceId === firstPublicCard(advance)?.instanceId))
      return projectLine(advance, you, [], [], neutralView, names)
    const changes: LogPart[] = [{ text: '回合开始' }]
    const addChange = (parts: LogPart[]) => appendLogParts(changes, [{ text: '，' }, ...parts])
    const draw = group.filter(event => event.type === 'draw')
      .reduce((sum, event) => sum + numberAfter(event.text, /抽取\s*(\d+)\s*张/, countFrom(event.text)), 0)
    const resources = group.filter(event => event.type === 'morale')
    const morale = resources.filter(event => !moraleFlipText(event, events))
      .reduce((sum, event) => sum + Math.abs(numberAfter(event.text, /追加\s*(\d+)\s*张/, countFrom(event.text))), 0)
    if (group.some(event => event.type === 'draw-skipped')) addChange([{ text: '先手首回合不抽牌' }])
    if (draw) addChange([{ text: `抽取${draw}张牌` }])
    for (const event of group.filter(event => event.type === 'mill'))
      addChange(millLogParts(event, you, neutralView, first.playerIndex, names))
    for (const resource of resources) {
      const flip = moraleFlipText(resource, events)
      if (flip) addChange([{ text: flip }])
    }
    if (morale) addChange([{ text: `追加${morale}张士气` }])
    for (const event of group) {
      const value = disasterValueText(event)
      if (value) addChange([{ text: value }])
      else if (event.type === 'disaster-value') addChange([{ text: '天灾值变化（详情未记录）' }])
    }
    if (changes.length === 1 && changes[0].text === '回合开始') return null
    const changeSequence = group.find(event => event.type !== 'turn-start')?.sequence ?? first.sequence
    return line(changeSequence, 'info', logActor(first.playerIndex, you, neutralView, names),
      changes)
  }

  const source = firstPublicCard(play ?? first)
  // Group metadata must never turn a deliberately hidden source into a new public log row.
  // Once the card is publicly revealed, the authoritative event carries a public card copy and
  // the same group can be rendered normally.
  if (!source) return null
  const results = group.filter(event => event.type === 'effect-result')
  const gain = results.map(runeResult).find(Boolean)
  // Virtual repeats have no physical play and can waive costs. Only an
  // ordinary play with both matching receipts proves this cost was declined.
  const lotusDecline = play && results.length === 2 && results[0].effectResultStatus === 'resolved'
    && results[0].effectSegmentIndex === 1 && results[0].effectSegmentCount === 2
    && play.sequence < results[0].sequence && results[0].sequence < results[1].sequence
    && results.every(e => e.playerIndex === play.playerIndex && e.cards?.length === 1
      && e.cards[0].cardId === source.cardId && firstPublicCard(e)?.instanceId === source.instanceId)
    && declinedLotusText(results[1], source)
  const singleDecline = results.length === 1 && results[0].effectResultStatus === 'declined'
  const parts: LogPart[] = play
    ? [{ text: '打出' }, cardPart(source)]
    : [cardPart(source), { text: `${singleDecline ? '未发动' : '发动'}${timingLabel(first.playerLogTiming)}` }]
  let suffix = ''
  const decision = group.find(event => event.type === 'effect-decision' && event.playerLogDecisionLabel)
  const restPaid = group.some(event => event.type === 'cost' && /休整|横置/.test(event.text)
    && publicCards(event).some(card => card.instanceId === source?.instanceId))
  const trial = group.find(event => event.type === 'trial')
  const result = results.length === 1 ? results[0] : results.at(-1)
  const failedSlot = results.length === 1 && result && first.playerIndex === result.playerIndex
    ? failedCounterSlotText(result, source, events) : undefined

  if (play && restPaid && result?.effectResultStatus === 'negated'
    && timingLabel(first.playerLogTiming) === '登场时效果')
    suffix += '，休整该军团并发动登场时效果'
  else if (play && trial && timingLabel(first.playerLogTiming) === '登场时效果')
    suffix += '并发动登场时效果'

  if (decision) suffix += `，${logActor(decision.playerIndex, you, neutralView, names) ?? ''}${decision.playerLogDecisionLabel}`

  const drawCounts = new Map<string, number>()
  for (const event of group.filter(candidate => candidate.type === 'draw')) {
    const eventSide = logActor(event.playerIndex, you, neutralView, names)
    if (!eventSide) continue
    const amount = numberAfter(event.text, /抽取\s*(\d+)\s*张/, countFrom(event.text))
    drawCounts.set(eventSide, (drawCounts.get(eventSide) ?? 0) + amount)
  }
  const drawOrder = names.length > 2 ? drawCounts.keys() : neutralView ? ['下方', '上方'] : ['我方', '对方']
  for (const eventSide of drawOrder) {
    const amount = drawCounts.get(eventSide)
    if (amount) suffix += `，${eventSide}抽取${amount}张牌`
  }

  const summary: LogPart[] = suffix ? [{ text: suffix }] : []
  suffix = ''
  for (const event of group.filter(event => event.type === 'mill'))
    appendLogParts(summary, [{ text: '，' }, ...millLogParts(event, you, neutralView, first.playerIndex, names)])

  for (const disaster of group.filter(event => event.type === 'disaster-value')) {
    const progress = disasterValueText(disaster)
    suffix += `，${progress ?? '天灾值变化（详情未记录）'}`
  }

  if (trial) {
    const semantic = trial.playerLogSemantic
    if (semantic?.actionLabel && semantic.outcomeLabel)
      suffix += `，${semantic.actionLabel}，${semantic.outcomeLabel}`
    else {
      const progress = trial.text.match(/(?:《([^》]+)》)?试炼进度\s*(\d+)\s*→\s*(\d+)/)
      suffix += progress
        ? `，推进${progress[1] ? `《${progress[1]}》` : ''}试炼 ${progress[2]}→${progress[3]}`
        : '，推进试炼'
    }
  }

  if (failedSlot) suffix += `，${failedSlot}`
  else if (results.length === 1 && result?.effectResultStatus && resultLabels[result.effectResultStatus]
    && result.effectSegmentCount != null && result.effectSegmentCount > 1
    && result.effectSegmentIndex != null) {
    suffix += `；第${result.effectSegmentIndex}/${result.effectSegmentCount}段${resultLabels[result.effectResultStatus]}`
  } else if (results.length === 1 && result?.effectResultStatus === 'negated') {
    suffix += play && source?.cardType === 'tactic' && first.playerLogTiming === 'play'
      ? '；该战术的效果被无效'
      : `；${timingLabel(first.playerLogTiming)}被无效`
  } else if (results.length === 1 && result?.effectResultStatus === 'failed') suffix += `；${timingLabel(first.playerLogTiming)}未能完成`
  else if (singleDecline && play) suffix += `；未发动${timingLabel(first.playerLogTiming)}`
  else if (results.length === 1 && result?.effectResultStatus === 'skipped') suffix += `；${timingLabel(first.playerLogTiming)}跳过`

  if (gain) {
    suffix += '，' + gain
    if (results.length === 2 && runeResult(results[0]) && results[1].effectResultStatus === 'skipped')
      suffix += '，后续效果跳过'
  }
  if (lotusDecline) suffix += '，' + lotusDecline
  else if (results.length > 1 && !gain) {
    const counts = new Map<string, number>()
    for (const event of results) {
      if (event.effectResultStatus && resultLabels[event.effectResultStatus])
        counts.set(event.effectResultStatus, (counts.get(event.effectResultStatus) ?? 0) + 1)
    }
    if (counts.size) suffix += `；效果段：${[...counts].map(([status, count]) => `${count}段${resultLabels[status]}`).join('、')}`
  }

  if (suffix) appendLogParts(summary, [{ text: suffix }])
  parts.push(...summary)
  const negatedAfterPayment = results.length === 1 && result?.effectResultStatus === 'negated'
    && publicPaidCostReceipt(result, source)
  const row = line(first.sequence, play ? 'play' : 'effect', logActor(first.playerIndex, you, neutralView, names),
    parts, negatedAfterPayment ? [{ value: '费用已支付', tone: 'info' }] : [], gain || lotusDecline || failedSlot ? undefined : safeEffectText(first))
  const lastPaidResult = results.filter(event => publicPaidCostReceipt(event, source)).at(-1)
  const detail = group.flatMap(event => {
    if (failedSlot && event === result && !event.playerLogSemantic) return []
    if (lotusDecline && event === results[1] && event.playerLogSemantic?.sourceInstanceId === source.instanceId
      && !event.playerLogSemantic.targetInstanceId && !event.playerLogSemantic.targetName && !lastPaidResult)
      return [line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names), [{ text: '未额外支付3士气' }])]
    const resultDetail = groupedResultDetail(event, you, source, event === lastPaidResult, neutralView, names)
    if (lotusDecline && event === results[0] && resultDetail?.parts.length === 1 && group.some(disasterValueText)) return []
    if (resultDetail) return singleDecline && resultDetail.parts.length === 1 ? [] : [resultDetail]
    if (event.type === 'effect-result' || event.type === 'cost' || event.type === 'mill'
      || (event === first && event.type !== 'target-selected')) return []
    const projected = event.type === 'target-selected'
      ? projectSelectedTargets(event, you, neutralView, false, names)
      : projectLine(event, you, [], [], neutralView, names, events)
    return projected ? [projected] : []
  })
  if (detail.length) row.detail = detail
  return row
}
function isPrivateHandAddEvent(event: ActionEvent) {
  return event.type === 'authority-event' && /因效果将\s*\d+\s*张牌加入手牌/.test(event.text)
}

function addUniqueBadge(badges: LogBadge[], item: LogBadge) {
  if (!badges.some(existing => existing.value === item.value)) badges.push(item)
}

function paymentBadges(event: ActionEvent) {
  const found: LogBadge[] = []
  const resources: Array<[RegExp, string]> = [
    [/(?:消耗|支付)\s*(\d+)\s*士气/, '士气'],
    [/(?:消耗|支付)\s*(\d+)\s*符文/, '符文'],
    [/(?:消耗|支付|翻转)\s*(\d+)\s*神力/, '神力'],
    [/(?:弃置|支付)\s*(\d+)\s*张?手牌/, '手牌'],
    [/返还\s*(\d+)\s*张?士气/, '士气'],
  ]
  for (const [pattern, unit] of resources) {
    const value = numberAfter(event.text, pattern)
    if (value) addUniqueBadge(found, { value: `${unit} −${value}`, tone: 'neg' })
  }
  if (/休整|横置/.test(event.text)) addUniqueBadge(found, { value: '休整', tone: 'info' })
  return found
}

function trialProgressBadge(event: ActionEvent): LogBadge | null {
  const progress = event.text.match(/试炼进度\s*(\d+)\s*→\s*(\d+)/)
  if (!progress) return null
  return { value: `试炼 ${progress[1]}→${progress[2]}`, tone: 'pos' }
}

function effectOutcomeBadges(event: ActionEvent) {
  const badges: LogBadge[] = []
  const numeric: Array<[RegExp, string]> = [
    [/(?:获得|增加|追加)\s*(\d+)\s*(?:枚)?符文/, '符文'],
    [/(?:获得|增加|追加)\s*(\d+)\s*(?:张|枚)?(?:休整)?士气/, '士气'],
    [/试炼(?:进度)?\s*\+\s*(\d+)/, '试炼'],
  ]
  for (const [pattern, unit] of numeric) {
    const value = numberAfter(event.text, pattern)
    if (value) addUniqueBadge(badges, badge(value, unit))
  }
  for (const [pattern, value] of [
    [/获得冲锋/, event.text.includes('【阿斯加德】军团登场时获得冲锋') ? '阿斯加德军团登场时获得冲锋' : '获得冲锋'],
    [/获得强攻/, '获得强攻'],
    [/获得震击/, '获得震击'],
  ] as const) {
    if (pattern.test(event.text)) addUniqueBadge(badges, { value, tone: 'info' })
  }
  if (event.text.split(/[，,。；;：:]/).some(clause => {
    const restriction = /下个(?:对方)?重置阶段(?:无法|不能)转为活跃/.exec(clause)
    return restriction && !/(?:未能|失败|未生效|被无效|未受到限制)/.test(clause)
      && !/(?:无法|不能)/.test(clause.slice(0, restriction.index))
  })) addUniqueBadge(badges, { value: '下个重置阶段无法转为活跃', tone: 'info' })
  for (const [state, phrase] of [['转为活跃', /转为活跃/], ['转为休整', /转为休整|横置/]] as const) {
    // Legacy events have no state receipt. Only a completed positive clause can
    // support this badge; restrictions, failed actions and future grants cannot.
    const completed = event.text.split(/[，,。；;：:]/).some(clause => phrase.test(clause)
      && !/(?:无法|不能|不可|未能|未|不再|失败|没有|不允许|阻止|防止|禁止|被无效)/.test(clause)
      && !/(?:下次|下一次|下个|下一个|可|能够|允许|将会)/.test(clause)
      && !/(?:转为活跃|转为休整|横置)(?:时|后)/.test(clause))
    if (completed) addUniqueBadge(badges, { value: state, tone: 'info' })
  }
  return badges
}

function projectSemanticPlayerLog(event: ActionEvent, you: number, neutralView: boolean, names: string[]): LogLineRow | null {
  const semantic = event.playerLogSemantic
  if (!semantic?.actionLabel || !semantic.outcomeLabel) return null
  const source = publicCards(event)
    .find(card => card.instanceId === semantic.sourceInstanceId)
  if (semantic.sourceInstanceId && !source) return null
  const sourcePart = source
    ? cardPart(source)
    : semantic.sourceName ? { text: `〈${semantic.sourceName}〉` } satisfies LogPart : null
  if (!sourcePart && event.type !== 'trial') return null
  return line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names), [
    ...(sourcePart ? [sourcePart] : []),
    { text: semantic.actionLabel },
    { text: `，${semantic.outcomeLabel}` },
  ])
}

function costBadges(events: ActionEvent[], index: number, event: ActionEvent) {
  const found: LogBadge[] = []
  for (let cursor = index - 1; cursor >= 0 && index - cursor <= 8; cursor--) {
    const candidate = events[cursor]
    if (candidate.type === 'cost') {
      if (candidate.playerIndex !== event.playerIndex) break
      for (const item of paymentBadges(candidate)) addUniqueBadge(found, item)
      continue
    }
    if (!PLAYER_LOG_HIDDEN_TYPES.has(candidate.type)) break
  }
  return found
}

function costParts(events: ActionEvent[], index: number, event: ActionEvent) {
  const effectCardIds = new Set(publicCards(event).map(card => card.instanceId || `${card.cardId}:${card.name}`))
  const seen = new Set<string>()
  const details: LogPart[] = []
  for (let cursor = index - 1; cursor >= 0 && index - cursor <= 8; cursor--) {
    const candidate = events[cursor]
    if (candidate.type === 'cost') {
      if (candidate.playerIndex !== event.playerIndex) break
      const action = /弃置/.test(candidate.text) ? '弃置'
        : /牌库底部/.test(candidate.text) ? '置于牌库底部'
          : null
      if (action) {
        const cards = publicCards(candidate).filter(card => {
          const key = card.instanceId || `${card.cardId}:${card.name}`
          if (effectCardIds.has(key) || seen.has(key)) return false
          seen.add(key)
          return true
        })
        if (cards.length) details.push({ text: `；费用：${action}` }, ...cardParts(cards))
      }
      continue
    }
    if (!PLAYER_LOG_HIDDEN_TYPES.has(candidate.type)) break
  }
  return details
}

function costMergesIntoFollowingResult(events: ActionEvent[], index: number) {
  const event = events[index]
  for (let cursor = index + 1; cursor < events.length && cursor - index <= 8; cursor++) {
    const candidate = events[cursor]
    if (candidate.type === 'cost') {
      if (candidate.playerIndex !== event.playerIndex) break
      continue
    }
    if (PLAYER_LOG_HIDDEN_TYPES.has(candidate.type)) continue
    if (candidate.playerIndex !== event.playerIndex && candidate.playerIndex != null) break
    return COST_MERGE_RESULT_TYPES.has(candidate.type)
  }
  return false
}

// Game snapshots are ordered by team at the start of a match. Older logs have no seat list.
function fieldSide(seat: number | undefined, viewer: number, neutral: boolean, count: number) {
  if (seat == null || count < 3) return side(seat, viewer, neutral)
  const split = count === 4 ? 2 : 1
  return side(Number(seat >= split), Number(viewer >= split), neutral)
}
function validLogSeat(seat: number | undefined, count: number): seat is number {
  return seat != null && Number.isInteger(seat) && seat >= 0 && seat < (count === 3 || count === 4 ? count : 2)
}
// A turn belongs to a side, but each public action belongs to one seat.
function logActor(seat: number | undefined, viewer: number, neutral: boolean, names: string[]): LogLineRow['actor'] {
  const label = fieldSide(seat, viewer, neutral, names.length)
  if (names.length < 3 || !label) return label
  if (!validLogSeat(seat, names.length)) return null
  const name = names[seat]?.trim()
  const duplicate = name && names.some((other, i) => i !== seat && other?.trim() === name)
  const suffix = duplicate ? ' #' + (seat + 1) : ''
  return `${label}·${name || '玩家 ' + (seat + 1)}${suffix}`
}
function movementSlotLabel(playerIndex: number, row: number, slot: number, you: number, neutralView: boolean, count: number) {
  const label = battlefieldSlotLabel(fieldSide(playerIndex, you, false, count) === '我方' ? 'self' : 'opponent', row, slot, count > 2 ? 4 : 3)
  return neutralView ? label.replace(/^我方/, '下方').replace(/^对方/, '上方') : label
}

function projectBattlefieldMovement(event: ActionEvent, you: number, neutralView: boolean, names: string[] = []): LogLineRow | null {
  const count = names.length || 2
  if (event.type !== 'move' && event.type !== 'faction-effect') return null
  const cards = publicCards(event)
  const facts = (event.playerBattlefieldMovement?.facts ?? []).flatMap(fact => {
    if (!fact.instanceId || !Number.isInteger(fact.battlefieldPlayerIndex)
      || !Number.isInteger(fact.fromRow) || !Number.isInteger(fact.fromSlot)
      || !Number.isInteger(fact.toRow) || !Number.isInteger(fact.toSlot)
      || !validLogSeat(fact.battlefieldPlayerIndex, count)
      || (fact.fromRow !== 0 && fact.fromRow !== 1) || (fact.toRow !== 0 && fact.toRow !== 1)
      || fact.fromSlot == null || fact.fromSlot < 0 || fact.fromSlot > (count > 2 ? 3 : 2)
      || fact.toSlot == null || fact.toSlot < 0 || fact.toSlot > (count > 2 ? 3 : 2)
      || (fact.fromRow === fact.toRow && fact.fromSlot === fact.toSlot)) return []
    const card = cards.find(candidate => candidate.instanceId === fact.instanceId)
    return card ? [{ card, battlefieldPlayerIndex: fact.battlefieldPlayerIndex,
      fromRow: fact.fromRow, fromSlot: fact.fromSlot, toRow: fact.toRow, toSlot: fact.toSlot }] : []
  })
  if (!facts.length) return null
  const row = line(event.sequence, 'info', logActor(event.playerIndex, you, neutralView, names),
    [...cardParts(facts.map(fact => fact.card)), { text: '已位移' }])
  row.detail = facts.map(fact => line(event.sequence, 'info', null, [
    cardPart(fact.card),
    { text: `从${movementSlotLabel(fact.battlefieldPlayerIndex, fact.fromRow, fact.fromSlot, you, neutralView, count)}移动至${movementSlotLabel(fact.battlefieldPlayerIndex, fact.toRow, fact.toSlot, you, neutralView, count)}` },
  ]))
  return row
}

function projectPublicPlacement(event: ActionEvent, you: number, neutralView: boolean, names: string[] = []): LogLineRow | null {
  const count = names.length || 2
  const fact = event.playerPublicPlacement
  if (event.type !== 'put' || !fact?.instanceId
    || !Number.isInteger(fact.ownerPlayerIndex) || !Number.isInteger(fact.controllerPlayerIndex)
    || !validLogSeat(fact.ownerPlayerIndex, count)
    || !validLogSeat(fact.controllerPlayerIndex, count)
    || fact.ownerPlayerIndex === fact.controllerPlayerIndex
    || !Number.isInteger(fact.row) || !Number.isInteger(fact.slot)
    || (fact.row !== 0 && fact.row !== 1)
    || fact.slot == null || fact.slot < 0 || fact.slot > (count > 2 ? 3 : 2)
    || typeof fact.tapped !== 'boolean'
    || (fact.durationCode != null && fact.durationCode !== 'until-owner-next-turn-end')) return null
  const matches = (event.cards ?? []).filter(candidate => candidate.instanceId === fact.instanceId)
  if (matches.length !== 1) return null
  const card = matches[0]
  if (card.hidden || !card.name?.trim() || card.ownerIndex !== fact.ownerPlayerIndex
    || card.tapped !== fact.tapped) return null
  const owner = fieldSide(fact.ownerPlayerIndex, you, neutralView, count)
  const controller = fieldSide(fact.controllerPlayerIndex, you, neutralView, count)
  if (!owner || !controller) return null
  const duration = fact.durationCode === 'until-owner-next-turn-end'
    ? `；直到${owner}下个回合结束` : ''
  return line(event.sequence, 'play', logActor(fact.ownerPlayerIndex, you, neutralView, names), [cardPart(card),
    { text: `置入${movementSlotLabel(fact.controllerPlayerIndex, fact.row, fact.slot, you, neutralView, count)}，由${controller}控制（${fact.tapped ? '休整' : '活跃'}）${duration}` },
  ])
}

function projectTroopsModifier(event: ActionEvent, you: number, neutralView: boolean, names: string[] = []): LogLineRow {
  const count = names.length || 2
  const fact = event.playerTroopsModifier
  const matches = (event.cards ?? []).filter(card => card.instanceId === fact?.targetInstanceId)
  if (typeof fact?.targetInstanceId !== 'string' || !fact.targetInstanceId.trim()
    || !validLogSeat(fact.targetControllerPlayerIndex, count)
    || fact.targetControllerPlayerIndex !== event.playerIndex
    || !Number.isInteger(fact.troopsDelta) || fact.troopsDelta == null
    || fact.troopsDelta < -2147483648 || fact.troopsDelta > 2147483647
    || fact.durationCode !== 'this-turn' || matches.length !== 1
    || matches[0].hidden || typeof matches[0].name !== 'string' || !matches[0].name.trim())
    return line(event.sequence, 'effect', null, [{ text: '兵力修正详情未记录' }])
  const delta = fact.troopsDelta > 0 ? `+${fact.troopsDelta}` : String(fact.troopsDelta)
  return line(event.sequence, 'effect', logActor(fact.targetControllerPlayerIndex, you, neutralView, names),
    [cardPart(matches[0]), { text: `本回合兵力修正${delta}` }])
}

function projectSelectedTargets(event: ActionEvent, you: number, neutralView: boolean,
  includeSource = true, names: string[] = []): LogLineRow | null {
  const count = names.length || 2
  const selected = event.playerSelectedTargets
  const source = (event.cards ?? []).filter(card => card.instanceId === selected?.sourceInstanceId)
  if (event.type !== 'target-selected' || !selected?.sourceInstanceId
    || source.length !== 1 || source[0].hidden || !source[0].name?.trim()) return null
  const seen = new Set<string>()
  const labels = (selected.facts ?? []).flatMap(fact => {
    if (!fact.id || seen.has(fact.id) || !validLogSeat(fact.owner, count)
      || typeof fact.tapped !== 'boolean') return []
    let label: string
    if (fact.zone === 'field' && Number.isInteger(fact.row) && Number.isInteger(fact.slot)
      && (fact.row === 0 || fact.row === 1) && fact.slot >= 0 && fact.slot <= (count > 2 ? 3 : 2)
      && (fact.publicName == null || typeof fact.publicName === 'string' && fact.publicName.trim())
      && (fact.currentCost == null || Number.isInteger(fact.currentCost) && fact.currentCost >= 0)
      && fact.isGodPower == null) {
      label = `${movementSlotLabel(fact.owner, fact.row, fact.slot, you, neutralView, count)}`
        + (fact.publicName ? `〈${fact.publicName}〉` : '盖伏卡牌')
        + (fact.currentCost == null ? '' : `，选择时费用${fact.currentCost}`)
    } else if (fact.zone === 'morale' && fact.row === -1 && fact.slot === -1
      && fact.publicName == null && fact.currentCost == null
      && (fact.isGodPower == null || typeof fact.isGodPower === 'boolean')) {
      const owner = fieldSide(fact.owner, you, neutralView, count)
      label = `${owner}士气区的${fact.tapped ? '休整' : '活跃'}`
        + (fact.isGodPower == null ? '资源' : fact.isGodPower ? '神力面' : '士气面')
    } else return []
    seen.add(fact.id)
    return [label]
  })
  if (!labels.length) return null
  return line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names), [
    ...(includeSource ? [cardPart(source[0]), { text: '：' }] : []),
    { text: `已选目标：${labels.join('；')}` },
  ])
}

// Historical events may have only a choice label. Match the whole server phrase so
// a nickname containing “后手” or “选择后攻” cannot determine the result.
function recordedFirstPlayer(text: string, chooser: number, names: string[]) {
  for (const word of ['先攻', '后攻', '先手', '后手']) {
    const split = names.length === 4 ? 2 : 1
    const first = word.startsWith('先') ? chooser : chooser < split ? split : 0
    const choice = `选择${word}`
    if (text === choice) return first
    if (!names[chooser] || !names[first]) continue
    const prefix = `${names[chooser]} ${choice}`
    if (text === prefix || text === `${prefix}；${names[first]} 为先攻玩家`) return first
  }
}

function projectInitiative(event: ActionEvent, you: number, neutral: boolean, names: string[], firstPlayer?: number) {
  const chooser = validLogSeat(event.playerIndex, names.length) ? event.playerIndex : undefined
  const first = validLogSeat(firstPlayer, names.length) ? firstPlayer
    : chooser == null ? undefined : recordedFirstPlayer(event.text, chooser, names)
  const actor = fieldSide(chooser, you, neutral, names.length)
  const leader = fieldSide(first, you, neutral, names.length)
  let text: string
  if (!leader) text = actor ? '已选择先后攻（结果未记录）' : '先后攻结果未记录'
  else if (!actor) text = `${leader}先攻`
  else text = actor === leader ? '选择先攻' : `选择后攻，${leader}先攻`
  return line(event.sequence, 'info', logActor(chooser, you, neutral, names), [{ text }])
}

function projectLine(event: ActionEvent, you: number, costs: LogBadge[] = [], costDetails: LogPart[] = [], neutralView = false, names: string[] = [], history: ActionEvent[] = []): LogLineRow | null {
  if (event.playerLibraryReturn != null && LIBRARY_RETURN_EVENT_TYPES.has(event.type)) {
    return projectLibraryReturns([event], you, neutralView, names)
      ?? line(event.sequence, 'info', logActor(event.playerIndex, you, neutralView, names), [{ text: '返回牌库（位置未记录）' }])
  }
  if (event.type === 'target-selected') return projectSelectedTargets(event, you, neutralView, true, names)
  if (event.type === 'troops-modifier') return projectTroopsModifier(event, you, neutralView, names)
  const movement = projectBattlefieldMovement(event, you, neutralView, names)
  if (movement) return movement
  const placement = projectPublicPlacement(event, you, neutralView, names)
  if (placement) return placement
  if (event.playerLogSemantic && event.type !== 'disaster-value')
    return projectSemanticPlayerLog(event, you, neutralView, names)
  if ((!PLAYER_LOG_VISIBLE_TYPES.has(event.type) && !isPrivateHandAddEvent(event))
    || (event.type !== 'disaster-value' && event.type !== 'dice' && containsOnlyZeroChange(event))) return null
  const actor = event.type === 'game-over' || event.type === 'special-victory'
    ? fieldSide(event.playerIndex, you, neutralView, names.length)
    : logActor(event.playerIndex, you, neutralView, names)
  const card = firstPublicCard(event)
  const effectText = safeEffectText(event)
  if (event.type === 'runes' || event.type === 'effect') {
    const raw = event.text.trim()
    const full = raw.match(/(?:获得|符文增加)\s*([1-3])\s*(?:枚?符文)?$/)?.[1]
    const settled = runeOutcome(raw)
    if (event.type === 'runes' || settled || /使我方获得[1-3]符文$/.test(raw)) {
      const named = !card && event.type === 'runes' && !forbiddenPattern.test(raw)
      const prefix = named ? raw.match(/^([^：]{1,18}?)(?:使我方获得|：)/)?.[1] : ''
      const amount = settled ?? runeOutcome(raw.split('：').at(-1)) ?? (full ? `符文 +${full}` : '符文增量未记录')
      const body = prefix ? `〈${prefix}〉：${amount}` : amount
      return line(event.sequence, 'effect', actor,
        [...(card ? [cardPart(card)] : []), { text: (card ? '：' : '') + body }, ...costDetails], costs)
    }
  }
  switch (event.type) {
    case 'play': return line(event.sequence, 'play', actor, [{ text: '打出' }, cardPart(card)], [], effectText)
    case 'counter-set': return line(event.sequence, 'play', actor, [{ text: '盖伏 1 张反击战术' }])
    case 'put': return line(event.sequence, 'play', actor, [cardPart(card), { text: '登场' }], [], effectText)
    case 'enter': return line(event.sequence, 'play', actor, [cardPart(card), { text: '登场' }, ...costDetails],
      [...(/休整/.test(event.text) ? [{ value: '休整', tone: 'info' } satisfies LogBadge] : []), ...costs])
    case 'promotion': {
      // Only the settled event can attest to the price. The live discount has already been consumed.
      const receipt = event.text.match(/晋升登场 (神力(?:实付\d+|\d+→\d+ [^\r\n]+))$/u)?.[1]
      return line(event.sequence, 'play', actor, [cardPart(card), { text: receipt ? `晋升登场 · ${receipt}` : '晋升登场' }], [], effectText)
    }
    // 回合开始是服务端合并后的单条宣告（抽取N张、追加M张士气、首回合特例），必须始终显示。
    case 'turn-begin': return line(event.sequence, 'info', actor, [{ text: event.text }])
    case 'draw': {
      const amount = numberAfter(event.text, /抽取\s*(\d+)\s*张/, countFrom(event.text))
      return line(event.sequence, 'draw', actor, [{ text: '抽取' }], [{ value: `${amount}张`, tone: 'info' }])
    }
    case 'authority-event': return line(event.sequence, 'hand-add', actor,
      [{ text: '因效果加入手牌' }], [{ value: `${countFrom(event.text)}张`, tone: 'info' }])
    case 'move': {
      const cards = publicCards(event)
      if (/置入墓地|进入墓地/.test(event.text))
        return line(event.sequence, 'info', actor, [cardPart(cards.at(-1)), { text: '进入墓地' }])
      const moved = /互换阵地/.test(event.text) ? cards : cards.length > 1 ? cards.slice(-1) : cards
      return line(event.sequence, 'info', actor, [...cardParts(moved), { text: '已移动' }])
    }
    case 'reveal': {
      const handAdd = /加入手牌/.test(event.text)
      if (handAdd && (!card || card.hidden)) return null
      const source = sourceCard(event, card)
      const sourceName = source?.name ?? sourceNameFromText(event.text, card)
      const parts: LogPart[] = []
      if (source) parts.push(cardPart(source), { text: '：' })
      else if (sourceName) parts.push({ text: `〈${sourceName}〉：` })
      parts.push(cardPart(card), { text: handAdd ? '加入手牌' : '公开' })
      return line(event.sequence, handAdd ? 'hand-add' : 'info', actor, parts)
    }
    case 'search':
      return card?.hidden ? null : line(event.sequence, 'hand-add', actor, [cardPart(card), { text: '加入手牌' }])
    case 'return': {
      if (/手牌/.test(event.text) && card && !card.hidden) return line(event.sequence, 'hand-add', actor, [cardPart(card), { text: '返回手牌' }])
      return line(event.sequence, 'info', actor, [cardPart(card), { text: '返回' }])
    }
    case 'discard': return line(event.sequence, 'info', actor, [{ text: '弃置' }, cardPart(card)])
    case 'counter-displaced':
    case 'counter-replaced': return line(event.sequence, 'info', actor, [cardPart(card), { text: '离开盖伏区并进入墓地' }])
    case 'grave':
    case 'leave': return line(event.sequence, 'info', actor, [cardPart(card), { text: event.type === 'grave' ? '进入墓地' : '离场' }])
    case 'mill': return line(event.sequence, 'info', actor,
      millLogParts(event, you, neutralView, event.playerIndex, names))
    case 'library': return line(event.sequence, 'info', actor,
      [cardPart(card), { text: event.text.includes('底部') ? '返回牌库底部'
        : event.text.includes('顶部') ? '返回牌库顶部' : '返回牌库（位置未记录）' }])
    case 'reorder': {
      const top = /([0-9]+)\s*张牌放回牌库顶部/.exec(event.text)
      const bottom = /([0-9]+)\s*张牌放回牌库底部/.exec(event.text)
      return line(event.sequence, 'info', actor, [{ text: '整理牌库' }], [
        ...(top ? [{ value: `顶部 ${top[1]}张`, tone: 'info' as const }] : []),
        ...(bottom ? [{ value: `底部 ${bottom[1]}张`, tone: 'info' as const }] : []),
      ])
    }
    case 'attach': {
      const cards = publicCards(event)
      return line(event.sequence, 'effect', actor, cards.length > 1
        ? [cardPart(cards[0]), { text: '与' }, ...cardParts(cards.slice(1)), { text: '叠放' }]
        : [cardPart(card), { text: '叠放' }])
    }
    case 'damage': {
      const amount = Math.abs(numberAfter(event.text, /(?:受到|失去|伤害)\s*(\d+)\s*点/, countFrom(event.text)))
      return line(event.sequence, 'attack', actor, [cardPart(card, /主宰/.test(event.text) ? '主宰' : '目标'), { text: '受到伤害' }], [{ value: `−${amount}点`, tone: 'neg' }])
    }
    case 'heal': {
      const amount = Math.abs(numberAfter(event.text, /恢复\s*(\d+)\s*点/, countFrom(event.text)))
      return line(event.sequence, 'info', actor, [cardPart(card, /主宰/.test(event.text) ? '主宰' : '目标'), { text: '恢复' }], [{ value: `+${amount}点`, tone: 'pos' }])
    }
    case 'morale': {
      const flip = moraleFlipText(event, history)
      const added = numberAfter(event.text, /(?:获得|增加|追加)\s*(\d+)\s*张?(?:休整|活跃)?的?士气/, 0)
      const outcome = flip ?? (added ? `士气 +${added}` : '')
      if (outcome) return line(event.sequence, 'effect', actor,
        [...(card ? [cardPart(card)] : []), { text: (card ? '：' : '') + outcome }, ...costDetails], costs)
      const amount = numberAfter(event.text, /士气[^-+\d]*([+-]?\d+)/, countFrom(event.text))
      return line(event.sequence, 'effect', actor,
        [...(card ? [cardPart(card), { text: '：士气变化' } satisfies LogPart] : [{ text: '士气变化' }]), ...costDetails],
        [badge(amount, '士气'), ...costs])
    }
    case 'trial': {
      if (/完成试炼/.test(event.text))
        return line(event.sequence, 'effect', actor,
          card ? [cardPart(card), { text: '：完成试炼' }] : [{ text: '完成试炼' }])
      const progress = trialProgressBadge(event)
      return line(event.sequence, 'effect', actor,
        [...(card ? [cardPart(card), { text: '：推进试炼' } satisfies LogPart] : [{ text: '推进试炼' }]), ...costDetails],
        [...(progress ? [progress] : []), ...costs])
    }
    case 'trial-action': return line(event.sequence, 'effect', actor,
      [...(card ? [cardPart(card), { text: '：发动试炼' } satisfies LogPart] : [{ text: '发动试炼' }]), ...costDetails],
      [{ value: '休整', tone: 'info' }, ...costs])
    case 'dice': {
      const { values, labels, outcome } = presentDice(event.text, names, you, neutralView)
      if (values.length === 2) {
        const results = values.map((value, i) => `${labels[i]} ${value} 点`)
        return line(event.sequence, 'dice', null, [{ text: [...results, outcome].join('，') }])
      }
      if (!values.length) return line(event.sequence, 'dice', actor, [{ text: '掷骰点数未记录' }])
      const [amount] = values
      return line(event.sequence, 'dice', actor, card ? [cardPart(card), { text: '掷骰' }] : [{ text: '掷骰' }], [{ value: `${amount}点`, tone: 'info' }])
    }
    case 'effect':
    case 'faction-effect': {
      const cards = publicCards(event)
      const parts: LogPart[] = card
        ? [cardPart(card), { text: event.type === 'faction-effect' ? '发动阵营效果' : '发动效果' }]
        : [{ text: event.type === 'faction-effect' ? '发动阵营效果' : '发动效果' }]
      if (cards.length > 1) parts.push({ text: '：' }, ...cardParts(cards.slice(1)))
      parts.push(...costDetails)
      const badges = [...costs]
      // Rule clauses and unsuccessful attempts are not numeric receipts.
      const status = event.effectResultStatus
      if (status && status !== 'resolved' && resultLabels[status]) parts.push({ text: ' · ' + resultLabels[status] })
      if ((status && status !== 'resolved') || event.text.trim() === event.effectText?.trim()
        || /(?:可以|未能|未命中|未生效|尝试|若成功|取消了)[^。；]*(?:抽取|位移|获得|增加|追加|转为|横置)/.test(event.text))
        return line(event.sequence, 'effect', actor, parts, badges, effectText)
      const movement = event.text.match(/位移\s*(\d+)\s*格/)?.[1]
      const draw = event.text.match(/抽取\s*(\d+)\s*张/)?.[1]
      if (movement) badges.unshift({ value: `${movement}格`, tone: 'info' })
      if (draw) badges.unshift({ value: `${draw}张`, tone: 'info' })
      for (const item of effectOutcomeBadges(event)) addUniqueBadge(badges, item)
      return line(event.sequence, 'effect', actor, parts, badges, effectText)
    }
    case 'cost': {
      const cards = publicCards(event)
      return line(event.sequence, 'effect', actor,
        cards.length ? [{ text: '支付费用：' }, ...cardParts(cards)] : [{ text: '支付费用' }], paymentBadges(event))
    }
    // Current public continuous writes carry PlayerLogSemantic and return above.
    // Older writes have no trustworthy target or result; audit Text is not a receipt.
    case 'continuous': return null
    case 'disaster-value': return line(event.sequence, 'disaster', null,
      [{ text: disasterValueText(event) ?? '天灾值变化（详情未记录）' }])
    case 'extra-turn': return line(event.sequence, 'effect', actor, [{ text: '获得额外回合' }], [{ value: '+1回合', tone: 'pos' }])
    case 'defense': return line(event.sequence, 'defense', actor, [{ text: '抵挡记录（结果未记录）' }])
    case 'support': return line(event.sequence, 'support', actor, [{ text: '支援记录（结果未记录）' }])
    case 'mulligan': return line(event.sequence, 'info', actor, [{ text: '调度手牌' }], [{ value: `${countFrom(event.text)}张`, tone: 'info' }])
    case 'disaster':
    case 'disaster-active': return line(event.sequence, 'disaster', null, [event.type === 'disaster' ? { text: '本局天灾：' } : { text: '天灾效果：' }, cardPart(card)])
    case 'game-over': return line(event.sequence, 'game-over', null, [{ text: `${actor ?? ''}胜利` }])
    case 'special-victory': return line(event.sequence, 'game-over', null, [
      ...(card?.cardId === 'S01-02M2'
        ? [cardPart(card), { text: `替换〈伊西斯〉，${actor ?? ''}达成特殊胜利` }]
        : [{ text: `${actor ?? ''}达成特殊胜利` }]),
    ])
    default: return null
  }
}

const combatReasonLabels: Record<string, string> = {
  'attacker-left': '进攻军团已离场',
  'target-left': '被进攻军团已离场',
  'choice-unavailable': '所选抵挡或支援已无法使用',
  'context-unavailable': '本次进攻已结束',
  'extra-cost-unpaid': '未支付额外费用',
  'thunder-roll-failed': '雷霆天怒掷骰未满足进攻条件',
}

// Only combat damage lacks playerCombat metadata. A choice resolved during the
// attack can become the cause of the remaining combat stages and damage.
function hasCombatDamage(attack: ActionEvent, defense: ActionEvent, history: ActionEvent[], attackIndex: number | undefined) {
  // On the ordered path all intermediate events, including unrelated effects,
  // are contiguous. Preserve the original predicate if the merged order is still unsafe.
  let span: ActionEvent[]
  if (attackIndex === undefined) {
    span = history.filter(e => e.sequence > attack.sequence && e.sequence < defense.sequence)
  } else {
    let end = attackIndex + 1
    while (end < history.length && history[end].sequence < defense.sequence) end++
    span = history.slice(attackIndex + 1, end)
  }
  const hits = span.filter(e => e.type === 'damage' && !e.playerCombat && e.playerIndex === defense.playerIndex)
  if (hits.length !== 1) return false
  const hit = hits[0]
  if (hit.causeSequence === attack.sequence) return true
  if (!attack.playerCombat?.combatId || attack.playerCombat.combatId !== defense.playerCombat?.combatId
    || defense.playerIndex == null || attack.playerIndex === defense.playerIndex
    || span.some(e => e.type === 'attack' || e.playerCombat?.eventKind === 'attack' || e.type === 'turn-start')) return false
  const choice = span.find(e => e.sequence === hit.causeSequence)
  return choice?.type === 'prompt-resolved' && choice.causeSequence === choice.sequence
    && span.some(e => e.type === 'combat-stage' && e.causeSequence === choice.sequence
      && e.sequence > choice.sequence && e.sequence < hit.sequence && e.playerIndex === defense.playerIndex)
}

function combatResult(members: ActionEvent[], pending = false) {
  const outcomes = members.map(event => event.playerCombat?.outcomeCode)
  const has = (outcome: string) => outcomes.includes(outcome)
  const damage = members.find(event => event.playerCombat?.masterDamage != null)?.playerCombat?.masterDamage
  const invalid = has('invalid-support') ? '支援无效' : has('invalid-block') ? '抵挡无效' : ''
  const settled = has('defeated') ? '击破'
    : has('not-defeated') ? '未击破'
      : damage != null && damage > 0 ? '造成伤害'
        : has('supported') ? '完成支援'
          : has('blocked') ? '完成抵挡'
            : has('unblocked') ? '未抵挡'
              : pending && !has('completed') && !invalid ? '战斗进行中' : '战斗结果未记录'
  return { result: has('aborted') ? '进攻中止' : invalid ? `${invalid}；${settled}` : settled, damage }
}

function hasConflictingCombatAuthority(members: ActionEvent[]) {
  const attackRoots = members.filter(event => event.playerCombat?.eventKind === 'attack')
  if (attackRoots.length > 1) return true

  const outcomes = new Set(members.map(event => event.playerCombat?.outcomeCode)
    .filter((outcome): outcome is string => Boolean(outcome)))
  return (outcomes.has('invalid-block') && outcomes.has('blocked'))
    || (outcomes.has('invalid-support') && outcomes.has('supported'))
}

function projectCombat(attack: ActionEvent, members: ActionEvent[], you: number, neutralView: boolean, names: string[],
  history: ActionEvent[], attackIndex: number | undefined, pendingCombatId?: string): LogCombatRow | null {
  const cards = publicCards(attack)
  const attacker = cards[0]
  if (!attacker) return null
  const declared = attack.playerCombat
  const related = members.filter(event => event.sequence !== attack.sequence)
    .sort((left, right) => left.sequence - right.sequence)
  const finalTargetEvent = [...related].reverse().find(event =>
    ['combat', 'support', 'defense'].includes(event.playerCombat?.eventKind ?? '')
    && !['invalid-block', 'invalid-support'].includes(event.playerCombat?.outcomeCode ?? ''))
  const finalTargetId = finalTargetEvent?.playerCombat?.targetInstanceId
  const declaredTargetId = declared?.targetInstanceId
  const declaredDefender: Card | '主宰' | '目标' = declaredTargetId
    ? cards.find(card => card.instanceId === declaredTargetId) ?? '目标'
    : cards[1] ?? '主宰'
  const finalTarget = finalTargetId
    ? [finalTargetEvent, attack, ...related]
      .filter((event): event is ActionEvent => Boolean(event))
      .flatMap(publicCards)
      .find(card => card.instanceId === finalTargetId)
    : undefined
  const defender: Card | '主宰' | '目标' = finalTargetEvent
    ? finalTargetId
      ? finalTarget ?? '目标'
      : ['defense', 'support'].includes(finalTargetEvent.playerCombat?.eventKind ?? '')
        ? declaredDefender : '目标'
    : declaredDefender
  const { result, damage } = combatResult(related, !!pendingCombatId && declared?.combatId === pendingCombatId)
  const detail: LogLineRow[] = []
  const shownInvalid = new Set<string>()
  for (const event of related) {
    const combat = event.playerCombat
    if (!combat) continue
    const actor = names.length > 2 ? logActor(event.playerIndex, you, neutralView, names) ?? ''
      : neutralView ? side(event.playerIndex, you, true) ?? '上方' : event.playerIndex === you ? '你' : '对方'
    const reason = combat.publicReasonCode && combatReasonLabels[combat.publicReasonCode]
    const publicParticipants = publicCards(event)
    switch (combat.eventKind) {
      case 'defense': {
        const damageReported = combat.outcomeCode === 'unblocked' && combat.masterDamage != null
          && hasCombatDamage(attack, event, history, attackIndex)
        const blockers = publicParticipants.filter(card => card.instanceId !== combat.attackerInstanceId
          && card.instanceId !== combat.targetInstanceId)
        detail.push(line(event.sequence, 'defense', null,
          combat.outcomeCode === 'blocked'
            ? [{ text: `${actor}完成抵挡：` }, ...cardParts(blockers)]
            : [{ text: `${actor}未抵挡` }],
          combat.masterDamage == null || damageReported ? [] : [{ value: `主宰受到 ${combat.masterDamage} 点伤害`, tone: 'neg' }]))
        break
      }
      case 'support': {
        const supporters = publicParticipants.filter(card => card.instanceId !== combat.attackerInstanceId
          && card.instanceId !== combat.targetInstanceId)
        detail.push(line(event.sequence, 'support', null,
          [{ text: `${actor}完成支援` }, ...(supporters.length ? [{ text: '：' }, ...cardParts(supporters)] : [])]))
        break
      }
      case 'defense-invalid':
        if (shownInvalid.has(`${combat.outcomeCode}:${combat.publicReasonCode}`)) break
        shownInvalid.add(`${combat.outcomeCode}:${combat.publicReasonCode}`)
        detail.push(line(event.sequence, 'defense', null,
          [{ text: `${actor}${combat.outcomeCode === 'invalid-support' ? '支援' : '抵挡'}无效` },
            ...(reason ? [{ text: `：${reason}` }] : [])]))
        break
      case 'combat': {
        const targetCard = publicParticipants.find(card => card.instanceId === combat.targetInstanceId)
        detail.push(line(event.sequence, 'attack', null,
          targetCard
            ? [cardPart(targetCard), { text: combat.outcomeCode === 'defeated' ? '被击破' : '未被击破' }]
            : [{ text: combat.outcomeCode === 'defeated' ? '目标被击破' : '目标未被击破' }],
          [
            ...(combat.attackerTroops == null ? [] : [{ value: `进攻值 ${combat.attackerTroops}`, tone: 'info' as const }]),
            ...(combat.defenderTroops == null ? [] : [{ value: `目标兵力 ${combat.defenderTroops}`, tone: 'info' as const }]),
          ]))
        break
      }
      case 'attack-aborted':
        detail.push(line(event.sequence, 'attack', null,
          [{ text: '进攻中止' }, ...(reason ? [{ text: `：${reason}` }] : [])]))
        break
      default: break
    }
  }
  return { kind: 'combat', sequence: attack.sequence, attacker, defender,
    attackTroops: declared?.attackerTroops,
    defendTroops: finalTargetEvent ? finalTargetEvent.playerCombat?.defenderTroops : declared?.defenderTroops,
    result, damage, detail }
}

// 一次玩家操作 = 一行。意图事件（服务端 CauseSequence 指向自身）作为行首，其后的结算事件收进该行的
// detail，由 BattleEventLog 的「查看明细」展开。没有 cause 信息的事件（旧回放、准备期）保持独立成行。
// 这些事件是"局面宣告"，玩家必须每回合都能看到：回合开始、天灾、试炼、胜负。它们虽在服务端继承了
// 上一个意图的 CauseSequence，但不得被折叠——否则一次出牌之后的「回合开始，抽取1张牌」会消失。
export function projectLog(events: ActionEvent[], you: number, names: string[], neutralView = false, firstPlayer?: number, pendingCombatId?: string): LogRow[] {
  const declaration = (event: ActionEvent) => event.type === 'initiative-choice'
    ? projectInitiative(event, you, neutralView, names, firstPlayer)
    : projectLine(event, you, [], [], neutralView, names)
  const alreadyOrdered = strictlyOrdered(events)
  const normalized = alreadyOrdered ? events : mergeEventCopies(events)
  const chronological = alreadyOrdered || strictlyOrdered(normalized)
  const ordered = normalized.filter((event, index, all) => {
    // SetWinner publishes the outcome immediately before the replacement receipt.
    const next = all[index + 1]
    return !(event.type === 'game-over' && next?.type === 'special-victory'
      && event.playerIndex != null && event.playerIndex === next.playerIndex
      && next.sequence === event.sequence + 1
      && (next.causeSequence == null || next.causeSequence === event.sequence))
  })
  // The same operation may have several actors. A leave without a receipt
  // can be folded only if exactly one actor group exists and its facts agree.
  // Keep projected cards scoped to this call and this viewer.
  type ReturnGroup = { indexes: number[]; row?: LogLineRow | null }
  const returnGroups = new Map<string, ReturnGroup>()
  const uniqueReturn = new Map<string, ReturnGroup | null>()
  function returnRow(group: ReturnGroup) {
    if (group.row === undefined)
      group.row = projectLibraryReturns(group.indexes.map(item => ordered[item]), you, neutralView, names)
    return group.row
  }
  const actionGroups = new Map<string, number[]>()
  function append(map: Map<string, number[]>, key: string, index: number) {
    const group = map.get(key)
    if (group) group.push(index)
    else map.set(key, [index])
  }
  const returnKey = libraryReturnOperationKey
  const combats = new Map<string, ActionEvent[]>()
  const combatAttacks = new Set<string>()
  ordered.forEach((event, index) => {
    const key = returnKey(event)
    if (key) {
      let group = returnGroups.get(key)
      if (!group) {
        group = { indexes: [] }
        returnGroups.set(key, group)
        const id = event.playerLibraryReturn!.operationId!
        uniqueReturn.set(id, uniqueReturn.has(id) ? null : group)
      }
      group.indexes.push(index)
    }
    if (event.playerLogGroupId && !(event.playerLibraryReturn != null && LIBRARY_RETURN_EVENT_TYPES.has(event.type)))
      append(actionGroups, event.playerLogGroupId, index)
    const id = event.playerCombat?.combatId
    if (id) {
      if (event.playerCombat?.eventKind === 'attack') combatAttacks.add(id)
      const members = combats.get(id)
      if (members) members.push(event)
      else combats.set(id, [event])
    }
  })
  const conflictedCombats = new Set<string>()
  for (const [id, members] of combats)
    if (hasConflictingCombatAuthority(members)) conflictedCombats.add(id)
  const consumed = new Set<number>()
  const shownOrphans = new Set<string>()
  const rows: LogRow[] = []
  for (let index = 0; index < ordered.length; index++) {
    if (consumed.has(index)) continue
    const event = ordered[index]
    if (event.playerCombat?.combatId && conflictedCombats.has(event.playerCombat.combatId)) continue
    const key = returnKey(event)
    if (key) {
      const group = returnGroups.get(key)!
      const row = returnRow(group)
      // Contradictory operation totals are not an excuse to choose a subset.
      group.indexes.forEach(item => consumed.add(item))
      rows.push(row ?? line(event.sequence, 'info', logActor(event.playerIndex, you, neutralView, names), [{ text: '返回牌库（位置未记录）' }]))
      continue
    }
    if (event.type === 'leave' && event.playerLogGroupId?.startsWith('library-return:')) {
      // A controlled card can leave one player's field for its original owner's
      // library. Their actors differ, but the producer's exact operation includes
      // that destination owner. Never infer the link from card ID or adjacency.
      const paired = uniqueReturn.get(event.playerLogGroupId)
      if (paired && returnRow(paired)) continue
    }
    if (event.playerLibraryReturn != null || event.playerLogGroupId?.startsWith('library-return:')) {
      const row = projectLine(event, you, [], [], neutralView, names)
      if (row) rows.push(row)
      continue
    }
    if (event.type === 'turn-start') {
      rows.push({ kind: 'turn', sequence: event.sequence, round: numberAfter(event.text, /第\s*(\d+)\s*回合/, 0), side: fieldSide(event.playerIndex, you, neutralView, names.length) ?? (neutralView ? '上方' : '对方') })
      if (event.playerLogGroupId) {
        const indexes = (actionGroups.get(event.playerLogGroupId) ?? [])
        // 与回合分隔同组的“回合开始”宣告必须自己成行：整组投影会把它吞进分隔行，
        // 表现为第 3 回合之后每个回合都看不到“回合开始”。
        const declarationIndexes = indexes.filter(item => LOG_DECLARATION_TYPES.has(ordered[item].type))
        const actionIndexes = indexes.filter(item => !LOG_DECLARATION_TYPES.has(ordered[item].type))
        indexes.forEach(item => consumed.add(item))
        const row = actionIndexes.length ? projectGroupedAction(ordered, actionIndexes, you, neutralView, names) : null
        if (row) rows.push(row)
        for (const item of declarationIndexes) {
          const declarationRow = declaration(ordered[item])
          if (declarationRow) rows.push(declarationRow)
        }
        if (!row) for (const item of actionIndexes) if (ordered[item].type === 'disaster-value') {
          const valueRow = projectLine(ordered[item], you, [], [], neutralView, names)
          if (valueRow) rows.push(valueRow)
        }
      }
      continue
    }
    // 局面宣告（回合开始等）即使带 playerLogGroupId 也必须独立成行：
    // 分组投影只处理“一次操作”，把这些宣告并进去就会出现“回合开始时有时无”。
    if (LOG_DECLARATION_TYPES.has(event.type)) {
      const row = declaration(event)
      if (row) rows.push(row)
      consumed.add(index)
      continue
    }
    if (event.playerLogGroupId) {
      // 独立成行的局面/效果事件不参与分组：否则它们会被并进上一条操作，
      // 表现为“回合开始时有时无”“效果结果与打出混成一句”。
      const indexes = (actionGroups.get(event.playerLogGroupId) ?? [])
        .filter(item => !LOG_DECLARATION_TYPES.has(ordered[item].type))
      if (!indexes.length) { consumed.add(index); continue }
      if (indexes[0] !== index) continue
      // A single active flip has one public selection, declaration and receipt.
      // Show the settled outcome once. Keep composite actions and detached costs intact.
      if (indexes.length === 3 && event.type === 'target-selected' && event.playerLogTiming === 'active') {
        const end = indexes[2], result = ordered[end], fact = ordered[end - 1]
        const source = firstPublicCard(result)
        const flip = moraleFlipResultText(result, ordered)
        const success = result.effectResultStatus === 'resolved'
        if (flip && source && result.effectSegmentCount === 1 && ordered[indexes[1]].type === 'effect-activation'
          && indexes.every(i => ordered[i].playerIndex === result.playerIndex
            && firstPublicCard(ordered[i])?.instanceId === source.instanceId)
          && !result.playerLogSemantic?.targetInstanceId
          && (!success || (fact.type === 'morale' && !fact.playerLogGroupId && !fact.playerLogSemantic
            && ordered[end - 2]?.type === 'priority-pass'))) {
          const paid = publicPaidCostReceipt(result, source)
          const row = line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names),
            [cardPart(source), { text: '：' + (paid ? paid.slice('已支付费用：'.length) + '，' : '') + flip }])
          const target = projectSelectedTargets(event, you, neutralView, false, names)
          if (target) row.detail = [target]
          rows.push(row)
          indexes.forEach(i => consumed.add(i))
          if (success) consumed.add(end - 1)
          continue
        }
      }
      const row = projectGroupedAction(ordered, indexes, you, neutralView, names)
      indexes.forEach(item => consumed.add(item))
      if (row) rows.push(row)
      else for (const item of indexes) if (ordered[item].type === 'disaster-value') {
        const valueRow = projectLine(ordered[item], you, [], [], neutralView, names)
        if (valueRow) rows.push(valueRow)
      }
      continue
    }
    const gain = runeResult(event)
    if (gain && !event.playerLogSemantic) {
      const previous = ordered[index - 1]
      const source = firstPublicCard(event)
      const paired = previous?.playerIndex === event.playerIndex && previous?.sequence === event.sequence - 1
        && (previous.type === 'runes' || (previous.type === 'effect' && runeOutcome(previous.text)))
      if (!paired && source) rows.push(line(event.sequence, 'effect', logActor(event.playerIndex, you, neutralView, names),
        [cardPart(source), { text: '：' + gain }]))
      continue
    }
    if (event.type === 'effect-result' && event.playerLogSemantic) {
      const source = firstPublicCard(event)
      const row = source && groupedResultDetail(event, you, source, true, neutralView, names)
      if (row && source) {
        row.parts.unshift(cardPart(source), { text: '：' })
        rows.push(row)
      }
      continue
    }
    if (event.playerCombat?.combatId && event.playerCombat.eventKind !== 'attack') {
      const id = event.playerCombat.combatId
      if (!combatAttacks.has(id) && !shownOrphans.has(id)) {
        shownOrphans.add(id)
        const members = combats.get(id) ?? []
        const aborted = members.find(member => member.playerCombat?.eventKind === 'attack-aborted')
        const reasonCode = aborted?.playerCombat?.publicReasonCode
        const reason = reasonCode && combatReasonLabels[reasonCode]
        const participants = aborted ? publicCards(aborted) : []
        const attacker = participants.find(card => card.instanceId === aborted?.playerCombat?.attackerInstanceId)
        const target = participants.find(card => card.instanceId === aborted?.playerCombat?.targetInstanceId)
        rows.push(line(event.sequence, 'attack', null, aborted && reasonCode === 'thunder-roll-failed'
          ? [
              ...(attacker ? [cardPart(attacker)] : [{ text: '本次战斗' }]),
              ...(target ? [{ text: '进攻' }, cardPart(target)]
                : reasonCode === 'thunder-roll-failed' ? [{ text: '进攻主宰' }] : []),
              { text: '：进攻中止' },
              ...(reason ? [{ text: `：${reason}` }] : []),
            ]
          : [{ text: `本次战斗：${combatResult(members).result}` }]))
      }
      continue
    }
    if (event.type === 'attack' || event.playerCombat?.eventKind === 'attack') {
      const members = event.playerCombat?.combatId ? combats.get(event.playerCombat.combatId) ?? [] : []
      const combat = projectCombat(event, members, you, neutralView, names, ordered, chronological ? index : undefined, pendingCombatId)
      if (combat) rows.push(combat)
      continue
    }
    if (event.type === 'trial-action') {
      const row = projectLine(event, you, [], [], neutralView, names)
      const progress = ordered[index + 1]
      if (row && progress?.type === 'trial' && progress.playerIndex === event.playerIndex) {
        const progressBadge = trialProgressBadge(progress)
        if (progressBadge) row.badges.push(progressBadge)
        consumed.add(index + 1)
      }
      if (row) rows.push(row)
      continue
    }
    if (event.type === 'cost' && costMergesIntoFollowingResult(ordered, index)) continue
    if (isPrivateHandAddEvent(event)) {
      const previous = ordered[index - 1]
      const precedingPublicAdd = previous != null
        && previous.sequence + 1 === event.sequence
        && previous.playerIndex === event.playerIndex
        && ['reveal', 'search', 'return'].includes(previous.type)
        && /加入手牌|返回手牌|回到手牌/.test(previous.text)
      if (precedingPublicAdd) continue
    }
    if (PLAYER_LOG_HIDDEN_TYPES.has(event.type) && !isPrivateHandAddEvent(event) && !event.playerLogSemantic) continue
    const receivesCost = COST_MERGE_RESULT_TYPES.has(event.type)
    const row = projectLine(event, you,
      receivesCost ? costBadges(ordered, index, event) : [],
      receivesCost ? costParts(ordered, index, event) : [], neutralView, names, ordered)
    if (row) rows.push(row)
  }
  // 「效果未能完成；原因：没有匹配的结算流程」是引擎内部诊断：没有可触发内容时不构成玩家事件，
  // 显示出来只会让玩家以为自己漏掉了什么。整行丢弃。
  const { folded, bySequence } = foldCauseDetails(rows, ordered)
  const visibleRows = splitStandaloneDetails(folded, bySequence)
    // 归一化后没有实质文字的行（例如只剩「抽取」）不再显示。
    .filter(row => row.kind !== 'line' || row.parts.map(part => part.text).join('').trim().length > 0)
    .filter(row => row.kind !== 'line'
      || !row.parts.some(part => part.text.includes('没有匹配的结算流程')))
  return visibleRows
}

// 折叠行首必须能自解释：把明细里真正有用的结果提炼成一句摘要，玩家不展开也知道这次操作干了什么。
// 进度类（第1/2段完成）和内部选择（已选目标）不是结果，不进入摘要。
const SUMMARY_NOISE = /段完成$|^已选目标|^效果段/
// 明细行自带「《卡名》：」或「〈卡名〉：」前缀，行首已经说过是谁，摘要里去掉。
const SUMMARY_ACTOR_PREFIX = /^[《〈][^》〉]{1,20}[》〉]：/
const SUMMARY_LIMIT = 3

// 摘要要说"结果"，不是"变化了"。把引擎原文收成短增量，玩家一眼看到数值。
// 摘要只留结果：过程叙述（并发动/随后/然后/推进…）与场地坐标描述一律剔除。
const SUMMARY_PROCESS = /并发动[^，。；]*|随后|然后|接着|并|推进试炼|发动登场时效果/g

function compactOutcome(text: string): string {
  return text.replace(SUMMARY_PROCESS, '')
    .replace(/符文(?:变化)?\s*[+]?([+-]?\d+)\s*符文?/g, '符文$1')
    .replace(/^.*?抽取\s*(\d+)\s*张.*$/, '摸$1张')
    .replace(/^.*?追加\s*(\d+)\s*张士气.*$/, '士气+$1')
    .replace(/^.*?兵力\s*([+-]?\d+).*$/, '兵力$1')
    .replace(/^.*?获得\s*(\d+)\s*(?:张)?符文.*$/, '符文+$1')
}

function summaryParts(detail: LogLineRow[], headText = '', standaloneTexts: Set<string> = new Set()): LogPart[] {
  const texts: string[] = []
  for (const row of detail) {
    const text = compactOutcome(row.parts.map(part => part.text).join('').trim().replace(SUMMARY_ACTOR_PREFIX, ''))
    // 跨行去重：摘要不说那些已经独立成行的事件，也不重复行首自己已经说过的内容。
    if (!text || SUMMARY_NOISE.test(text) || STANDALONE_LOG_TEXT.test(text)) continue
    if (headText.includes('后续效果跳过') && /^效果跳过；原因：/.test(text) && !text.includes('已支付费用')) continue
    if (texts.includes(text) || headText.includes(text) || standaloneTexts.has(text)) continue
    texts.push(text)
  }
  if (!texts.length) return []
  const shown = texts.slice(0, SUMMARY_LIMIT)
  const suffix = texts.length > shown.length ? ' 等' + texts.length + '项' : ''
  return [{ text: '：' + shown.join('，') + suffix }]
}

const STANDALONE_LOG_TYPES = new Set([
  'turn-start', 'turn-begin', 'disaster', 'disaster-active', 'disaster-value', 'disaster-selected', 'disaster-banned',
  'disaster-removed', 'trial', 'trial-action', 'game-over', 'special-victory', 'initiative-choice', 'mulligan',
  // 玩家选择的 A 方案：效果结果单独成行，不并进「打出」的摘要，避免长句里看不出是哪条效果。
  'effect', 'faction-effect', 'effect-result', 'enter', 'promotion', 'troops-modifier', 'continuous',
])

// 回合开始/结束的抽取与士气是「回合宣告」，与上一条操作没有任何因果关系，绝不能拼进那条操作。
// 它们由 draw/morale 类型承载，只能按文案前缀识别，不能按类型一刀切（效果里的抽牌必须被摘要）。
// 与“一次操作”无关的局面宣告：不参与分组折叠，永远独立成行。
const LOG_DECLARATION_TYPES = new Set([
  'turn-start', 'turn-begin', 'game-over', 'special-victory', 'initiative-choice', 'mulligan',
])

const STANDALONE_LOG_TEXT = /回合开始时|回合结束时/

// 同一行里重复出现“发动效果：发动效果：”这类拼接残留时收敛为一处。
function dedupeSummaryPrefix(parts: LogPart[]): LogPart[] {
  const text = parts.map(part => part.text).join('')
  if (!text.includes('发动')) return parts
  let fixed = text
  for (let i = 0; i < 3; i++) fixed = fixed.replace(/(发动效果|发动阵营效果|发动登场时效果)[：:]\s*\1[：:]/g, '$1：')
  if (fixed === text) return parts
  return [{ text: fixed }]
}

function foldCauseDetails(rows: LogRow[], ordered: ActionEvent[]) {
  // One index for the current projection only. Reconnects can replace an
  // authority at the same sequence, or switch the receiving player.
  const bySequence = new Map<number, ActionEvent>()
  for (const event of ordered) bySequence.set(event.sequence, event)
  const heads = new Map<number, LogLineRow>()
  const standaloneTexts = new Set<string>()
  const causes = new Map<LogLineRow, number>()
  for (const row of rows) {
    if (row.kind !== 'line') continue
    const event = bySequence.get(row.sequence)
    const rowText = row.parts.map(part => part.text).join('')
    // 局面宣告即使继承了前一操作的 CauseSequence，也必须独立显示。
    if (STANDALONE_LOG_TYPES.has(event?.type ?? '') || STANDALONE_LOG_TEXT.test(rowText))
      standaloneTexts.add(rowText.replace(SUMMARY_ACTOR_PREFIX, '').trim())
    else if (event) {
      const cause = event.causeSequence ?? event.sequence
      if (cause !== row.sequence) causes.set(row, cause)
    }
  }
  const folded: LogRow[] = []
  // Only within this projection. A head with existing details can have
  // unshown summaries beyond SUMMARY_LIMIT, so keep its full replay path.
  const appendOnly = new Map<LogLineRow, string>()
  const progressPart = (part: LogPart) => /效果段[:：]\s*\d+\s*段完成/.test(part.text)
  for (const row of rows) {
    if (row.kind !== 'line') { folded.push(row); continue }
    const cause = causes.get(row) ?? row.sequence
    const head = heads.get(cause)
    if (head && cause !== row.sequence) {
      // 懒赋值：只有真的收到结算细节时才写出 detail，保持无明细行与既有断言（detail 未定义）一致。
      let text = appendOnly.get(head)
      if (text === undefined && !head.detail && !head.parts.some(progressPart))
        text = head.parts.map(part => part.text).join('')
      if (text !== undefined) {
        // With a growing header, every earlier outcome remains either
        // displayed or suppressed. Only the new detail can add a summary.
        head.detail ??= []
        head.detail.push(row)
        const addition = summaryParts([row], text, standaloneTexts)
        head.parts.push(...addition)
        if (addition.some(progressPart)) appendOnly.delete(head)
        else appendOnly.set(head, text + (addition[0]?.text ?? ''))
        continue
      }
      head.detail = [...(head.detail ?? []), row]
      // 行首去掉噪声后缀，再拼上结果摘要，保证不展开也能读完有用信息。
      head.parts = [...head.parts.filter(part => !progressPart(part)),
        ...summaryParts(head.detail, head.parts.map(part => part.text).join(''), standaloneTexts)]
      continue
    }
    heads.set(cause, row)
    folded.push(row)
  }
  for (const row of folded) {
    if (row.kind === 'line') row.parts = dedupeSummaryPrefix(row.parts)
  }
  return { folded, bySequence }
}

// A 方案：效果/登场的结果单独成行，只拆这四类，且不改动行首文本（其余明细必须留在效果行内）。
// 只拆「登场/晋升」这类纯结果行：effect/faction-effect 可能携带位移、天灾值等结构化事实，
// 拆出去会把事实行一起从父行 detail 里剥离（契约禁止），因此保留在父行内。
const SPLIT_RESULT_TYPES = new Set(['effect', 'faction-effect', 'enter', 'promotion'])
const TEXT_READABLE_TYPES = new Set(['draw', 'morale', 'effect', 'faction-effect', 'enter', 'promotion'])
const SPLIT_ACTOR_PREFIX = /^[《〈][^》〉]{1,20}[》〉]：/
const SPLIT_PROCESS = /并发动[^，。；]*|随后|然后|接着|推进试炼|发动登场时效果/g

function compactResult(text: string): string {
  return text.replace(SPLIT_PROCESS, '')
    .replace(/符文(?:变化)?\s*([+-]?\d+)\s*符文?/g, '符文$1')
    .replace(/抽取\s*(\d+)\s*张牌(?![库])/g, '摸$1张')
    .replace(/回合开始时追加\s*(\d+)\s*张士气/g, '士气+$1')
    .replace(/兵力\s*([+-]?\d+)/g, '兵力$1')
    .replace(/[\s，、。；]+$/g, '')
    .trim()
}

function splitStandaloneDetails(rows: LogRow[], bySequence: ReadonlyMap<number, ActionEvent>): LogRow[] {
  const out: LogRow[] = []
  for (const row of rows) {
    if (row.kind !== 'line' || !row.detail?.length) { out.push(row); continue }
    const keep: LogLineRow[] = [], split: LogLineRow[] = []
    for (const item of row.detail) {
      if (SPLIT_RESULT_TYPES.has(bySequence.get(item.sequence)?.type ?? '')) split.push(item)
      else keep.push(item)
    }
    if (!split.length) { out.push(row); continue }
    out.push(keep.length ? { ...row, detail: keep } : { ...row, detail: undefined })
    for (const item of split) {
      // 事件原文常常自带“发动效果：”前缀，而该行已经写了“发动效果”，
      // 直接拼“：”+原文会得到“发动效果：发动效果：…”。这里先剥掉前缀，只保留结果。
      const source = bySequence.get(item.sequence)
      const raw = (source && TEXT_READABLE_TYPES.has(source.type) ? source.text ?? '' : '')
        .replace(SPLIT_ACTOR_PREFIX, '')
        .replace(/^(?:发动阵营效果|发动登场时效果|发动效果|发动)[：:]\s*/, '')
        .trim()
      const result = raw ? compactResult(raw) : ''
      out.push(result && !item.parts.some(part => part.text.includes(result))
        ? { ...item, parts: [...item.parts, { text: '：' + result }] }
        : item)
    }
  }
  return out
}

export function playerLogContainsForbiddenTerms(rows: LogRow[]) {
  const text = JSON.stringify(rows.map(row => {
    if (row.kind === 'turn') return `${row.round}${row.side}`
    if (row.kind === 'combat') return [row.result, ...row.detail.flatMap(item => item.parts.map(part => part.text))].join('')
    return [...row.parts.map(part => part.text), ...row.badges.map(item => item.value), row.effectText ?? '',
      ...(row.detail?.flatMap(item => item.parts.map(part => part.text)) ?? [])].join('')
  }))
  return PLAYER_LOG_REDLINE_TERMS.filter(term => text.includes(term))
}

