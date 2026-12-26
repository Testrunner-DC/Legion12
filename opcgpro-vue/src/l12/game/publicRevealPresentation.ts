import type { ActionEvent } from '../types'
import { effectResultPresentationText, playerEffectText } from './effectResultPresentation.ts'

export type PublicRevealPresentationDecision =
  | { kind: 'full-card' }
  | { kind: 'linked-continuation'; parentSequence: number }

type RevealCorrelation = {
  sequence: number
  playerIndex: number
  instanceId: string
}

// These are catalog identities, not per-activation identities.  They are kept
// exact because the current server has exactly one search-add producer: the
// Oiran resolver emits reveal-add, performs the private hand move, and then
// synchronously emits search-add for that same selected card.  Sequence
// proximity is only a defensive shape check; it never establishes this
// relationship for another ability or scene.
const OIRAN_GIFT_ABILITY_ID = 'S01-0419:ability:play:97db2728de7886de'

function exactOiranScene(event: ActionEvent, sceneKey: 'reveal-add' | 'search-add') {
  const abilityId = event.effectAbilityId?.trim()
  const sceneId = event.effectSceneId?.trim()
  const cards = event.cards ?? []
  const card = cards.length === 1 ? cards[0] : undefined
  const playerIndex = event.playerIndex
  if (abilityId !== OIRAN_GIFT_ABILITY_ID
    || sceneId !== `${OIRAN_GIFT_ABILITY_ID}:presentation:${sceneKey}`
    || !card?.instanceId || card.hidden === true
    || typeof playerIndex !== 'number' || !Number.isSafeInteger(playerIndex) || playerIndex < 0) return null
  return {
    sequence: event.sequence,
    playerIndex,
    instanceId: card.instanceId,
  }
}

function matchesProvenOiranProducerPair(reveal: RevealCorrelation, search: RevealCorrelation) {
  return search.sequence > reveal.sequence
    // The authority producer emits at most the intervening private hand-add
    // fact between these two public facts. A wider gap is not proven to be the
    // same presentation and must keep the full-card fallback.
    && search.sequence - reveal.sequence <= 2
    && search.playerIndex === reveal.playerIndex
    && search.instanceId === reveal.instanceId
}

/**
 * Tracks only the immediately preceding public-card presentation candidate.
 * A fully identified Oiran reveal-add/search-add producer pair may share one
 * card-face presentation. Missing metadata, hidden cards, interleaved or
 * ambiguous presentations and every later independent reveal retain the
 * existing full-card fallback.
 */
export function createPublicRevealPresentationTracker() {
  let pendingReveal: RevealCorrelation | null = null

  return {
    classify(event: ActionEvent): PublicRevealPresentationDecision {
      const reveal = event.type === 'reveal' ? exactOiranScene(event, 'reveal-add') : null
      const search = event.type === 'search' ? exactOiranScene(event, 'search-add') : null
      const linked = Boolean(search && pendingReveal && matchesProvenOiranProducerPair(pendingReveal, search))
      const parentSequence = linked ? pendingReveal?.sequence : undefined
      // Two reveal starts without the expected continuation are ambiguous. Do
      // not silently pair the second activation with a later result merely
      // because catalog identity, selected instance and sequence happen to fit.
      pendingReveal = reveal && !pendingReveal ? reveal : null
      return parentSequence !== undefined
        ? { kind: 'linked-continuation', parentSequence }
        : { kind: 'full-card' }
    },
    reset() {
      pendingReveal = null
    },
  }
}

/**
 * A producer-proven child can share presentation time only with the exact
 * parent reserved by this same delivered batch. Requiring the queue tail keeps
 * an unrelated authority reservation from being skipped or reordered.
 */
export function findLinkedPublicContinuationParent<T extends { sequence: number }>(
  decision: PublicRevealPresentationDecision,
  batchParents: ReadonlyMap<number, T>,
  queue: readonly T[],
): T | null {
  if (decision.kind !== 'linked-continuation') return null
  const parent = batchParents.get(decision.parentSequence)
  return parent && queue.at(-1) === parent ? parent : null
}

export type RevealCaption = { event: ActionEvent; text: string }

// Keep receipts and event payloads intact for logs and replays. Only abbreviate
// the banner. A custom continuation (runes, flips, linked reveals, etc.) already
// describes a more specific outcome and must not be reconstructed here.
const outcomeNames = { resolved:'完成', skipped:'跳过', declined:'未发动', failed:'未能完成', negated:'被无效' }
const shortReasons = new Map([
  ['费用降低结算后没有费用为0的合法军团', '降费后没有可选的0费军团'],
  ['开始处理该段时没有合法对象', '没有可选目标'],
  ['所选我方军团已离场、被覆盖、不再是军团，或不再满足休整、具有高天原阵营且当前允许因效果转为活跃', '所选军团已不符合转为活跃的条件'],
  ['所选我方军团已离场或不再是军团', '所选军团已失效'],
  ['所选奥林匹斯军团已离场、不再是军团或不再符合所选分支条件', '所选奥林匹斯军团已不符合条件'],
  ['发动时没有选择减兵对象，效果空处理', '未选择减兵目标'],
  ['本段无法继续处理；之前完成的效果和已支付费用仍然有效', '先前效果和费用仍有效'],
])

// Some historical scene defaults use a definition-local ability slot. The
// same number represents different keywords on different printed abilities.
// This is presentation copy only. Unknown references stay neutral.
const printedReferences = new Map<string, string>([
  ['S02-0206:ability:play:f6c0e9a69b3184b7/2', '必中'],
  ['S02-03M1:ability:active:54e6f9c40764f804/3', '冲锋'],
  ['S02-0403:ability:enter:2ebf87c30fca9902/2', '冲锋'],
  ['S02-0404:ability:granted:e7c384ccba9ff2f3/5', '免死'],
  ['S02-0405:ability:play:b03190adf1322a1a/3', '冲锋'],
  ['S02-0503:ability:after-attack:e3ced12ddde14fdb/5', '「位于前排」时的挑衅'],
  ['S02-0505:ability:enter:2f48770e568d4c27/5', '冲锋'],
  ['S02-0511:ability:attack:c367ee3457cbd5f4/3', '震击'],
  ['S02-0602:ability:enter:1ec4fb001f87c88e/2', '冲锋'],
  ['S02-0605:ability:attack:82a5bf2622bf4d20/3', '强攻'],
  ['S02-0606:ability:after-kill:7680beaaf4313595/5', '贯穿'],
  ['S02-0608:ability:enter:7aacad3877f7fd4c/2', '免死'],
  ['S02-0611:ability:enter:0cc32f023a1b4f11/3', '免死'],
  ['S02-0611:ability:after-kill:7680beaaf4313595/5', '贯穿'],
  ['S02-0612:ability:enter:af81d1bed4470503/3', '冲锋'],
])
function displayCopy(event: ActionEvent, text: string) {
  if (event.type === 'reveal') text = text.replace('随后将已声明的墓地', '将所选墓地').replace(
    /登场时未满足发动条件（未支付【登场时】效果费用），本次效果没有发动；仅展示手牌，不可被响应或无效$/u,
    '未支付效果费用，仅展示手牌，不能响应或无效')
  if (!text.includes('ABILITY')) return text
  const id = event.effectAbilityId
  const card = event.cards?.[0]
  const visibleSource = id && card && !card.hidden && id.startsWith(card.cardId + ':ability:')
  if (visibleSource && id === 'S02-0012:ability:play:bafe1ab6a18493c0')
    text = text.replace('若同意则执行ABILITY 2；若不同意则执行ABILITY 3', '同意则公开，不同意则可消耗1士气查看')
  return text.replace(/选择\s*ABILITY\s*\d+(?:\s*[、或]\s*ABILITY\s*\d+)+/gu, '选择一项效果')
    .replace(/获得\s*ABILITY\s*(\d+)/gu, (_, slot) =>
      '获得' + ((visibleSource && printedReferences.get(id + '/' + slot)) || '卡面效果'))
    .replace(/ABILITY\s*(\d+)/gu, '第$1项效果')
}


function briefPayment(receipt: string) {
  // A cost can have several components. Count identical moves, not the cost
  // value or the number of cards required by the printed rule.
  return receipt.replace(/^处理对我方主宰造成(\d+)点伤害的Cost$/u, '我方主宰自伤$1点')
    .replace(/(?:将墓地中的〈[^〉]+〉置于牌库底部；?){2,}/gu, entries =>
    '墓地' + (entries.split('置于牌库底部').length - 1) + '张牌回到牌库底' + (entries.endsWith('；') ? '；' : ''))
}

type CaptionCopy = { text:string; label?:string; group?:string; index?:number; paid?:string }
function briefCaption({event, text}: RevealCaption): CaptionCopy {
  const source = event.cards?.[0]
  const status = event.effectResultStatus
  const effect = playerEffectText(event)
  if (!source?.instanceId || source.hidden || !source.name || !effect || event.type !== 'effect-result'
    || !status || status === 'declared' || status === 'unavailable'
    || text !== effectResultPresentationText(event, source) || !text.startsWith(effect)) return { text }

  const semantic = event.playerLogSemantic
  if (semantic && semantic.sourceInstanceId !== source.instanceId) return { text }
  const outcome = semantic?.outcomeLabel?.trim() || ''
  const payment = outcome.match(/(?:^|；)已支付费用：(.+)$/u)
  const paid = payment?.[1] || ''
  const reason = (payment ? outcome.slice(0, payment.index) : outcome).replace(/^原因：/u, '')
  const index = event.effectSegmentIndex, count = event.effectSegmentCount
  const numbered = index && count && Number.isSafeInteger(index) && Number.isSafeInteger(count)
    && count > 1 && index > 0 && index <= count
  const group = numbered && event.playerLogGroupId?.trim() && event.effectAbilityId && event.playerIndex != null
    ? JSON.stringify([event.playerIndex, event.playerLogGroupId, event.effectAbilityId, source.instanceId, source.cardId, count]) : ''
  const prefix = source.name + '：'
  let action = (effect.startsWith(prefix) ? effect.slice(prefix.length) : effect).trim()
  if (numbered) action = action.replace(/^随后(?=\S)/u, '')
  action = action.replace(/已声明的|已选择的/gu, '').replace('仍合法的已声明我方军团', '仍符合条件的所选我方军团')
    .replace(/^结算费用不高于(\d+)击杀目标$/u, '击杀费用不高于$1的目标')
  if (paid) {
    // Show the cost actually paid, including substitutions, once. Match only
    // complete cost clauses. Conditions and optional effects stay intact.
    if (paid.split('；').includes('休整〈' + source.name + '〉'))
      action = action.replace(/^主动休整\s+/u, '')
    const cost = action.match(/^(?:(?:我方回合|我方\/对方|我方|进攻时|登场时|阵亡时|击杀时|回合1次)\s+)*可?([^：。\n]+)：(.+)$/u)
    if (cost && (cost[1] === paid || /^(?:消耗(?:并翻转)?\d+(?:神力|士气|符文)|弃置(?:此军团|1张手牌|我方战场上1张军团)|将墓地\d+张卡牌自选顺序返回我方牌库底部)$/u.test(cost[1])))
      action = cost[2]
    if (action.startsWith(source.name + paid + '并'))
      action = source.name + action.slice(source.name.length + paid.length + 1)
    action = action.replace(/。$/u, '')
  }
  const detail = shortReasons.get(reason) ?? reason
  const stage = numbered ? index + '/' + count + ' ' : ''
  const statusLabel = outcomeNames[status]
  let message = action
  if (status !== 'resolved') {
    // Never present an unperformed action as a fact.
    const shortAction = /^(?:(?:登场时|阵亡时)\s+)?可?击杀/u.test(action) ? '击杀'
      : action.endsWith('可选择将天灾值增加或减少1点') ? '调整天灾值'
      : action.startsWith('查看牌库顶部3张牌') && action.includes('可消耗1士气：选择以下一项') ? '追加效果'
      : /^将.+转为活跃。?$/u.test(action) ? '转为活跃'
      : action.endsWith('在下个对方重置阶段无法转为活跃') ? '限制重置'
      : action.includes('直到我方下个回合开始前获得免死') ? '赋予免死'
      : action === '选择对方最多2张军团，本回合兵力-1000' ? '降低兵力'
      : action === '选择我方1张军团，本回合兵力+2000' ? '提升兵力'
      : action.startsWith('此军团本回合兵力+2000，并获得强攻。') ? '提升兵力与获得强攻'
      : ''
    if (shortAction && status === 'skipped') message = '跳过' + shortAction
    else if (shortAction) message = shortAction + statusLabel
    else message = detail && action.length > 22 ? statusLabel : statusLabel + ' · ' + action
  }
  const label = effect.startsWith(prefix) || status !== 'resolved' ? prefix : ''
  return { text:stage + [message, detail].filter(Boolean).join(' · '), label, group, index, paid }
}

// Receipts are cumulative for one activation. Do not fold across unrelated
// abilities, different instances, absent group IDs or repeated segment indices.
export type RevealPayments = Map<string, { index:number; sequence:number }>
function compactCaptions(captions: readonly RevealCaption[], payments: RevealPayments) {
  const seen = new Set<number>()
  const entries = captions.filter(({event, text}) => {
    if (!text || seen.has(event.sequence)) return false
    seen.add(event.sequence)
    return true
  }).map(caption => ({ event:caption.event, ...briefCaption(caption) }))
  return entries.map(({ event, text, label, group, index, paid }, i) => {
    const sharedLabel = group && entries[i-1]?.group === group && entries[i-1]?.label === label
    let cost = paid
    if (group && index && paid) {
      const key = JSON.stringify([group, paid])
      const earlier = payments.get(key)
      if (earlier && earlier.index < index && earlier.sequence < event.sequence) cost = ''
      else if (!earlier || event.sequence < earlier.sequence) {
        // Recomputing a live banner must keep its original first receipt visible.
        payments.set(key, {index, sequence:event.sequence})
        if (payments.size > 64) payments.delete(payments.keys().next().value!)
      }
    }
    const line = (sharedLabel ? '' : (label || '')) + text
    return { event, text:displayCopy(event, cost ? line + ' · ' + briefPayment(cost) : line) }
  })
}

// Only the producer-verified path may fold a reveal/search relationship.
// Budget the final lines (including status and cost) without committing receipts.
export function canShareRevealCaption(captions: readonly RevealCaption[], next: RevealCaption) {
  const last = captions.at(-1)?.event
  if (!last || last.type !== next.event.type || last.type === 'reveal' || last.type === 'search') return false
  const a = last.playerLogGroupId?.trim(), b = next.event.playerLogGroupId?.trim()
  if (a !== b) return false
  // Movement-owned and entry-owned continuations have their own visibility
  // and reading budgets. Never let another result borrow their presentation.
  if (last.playerPresentationFactSequences?.length || next.event.playerPresentationFactSequences?.length) return false
  if ([last,next.event].some(e => e.playerLogTiming === 'enter' || e.playerLogTiming === 'promotion-enter')
    && last.cards?.[0]?.instanceId !== next.event.cards?.[0]?.instanceId) return false
  const lines = publicRevealSummary([...captions, next]).split('\n')
  return lines.reduce((sum, line) => sum + Math.ceil(line.length / 16), 0) <= 6
}

// A shared banner may contain distinct settlements. Only adjacent receipts
// with the same visible source and target can share a count, never a total.
export function publicRevealSummary(captions: readonly RevealCaption[], payments: RevealPayments = new Map()) {
  const lines: { text: string; key: string; label: string; count: number }[] = []
  for (const { event, text } of compactCaptions(captions, payments)) {
    const card = event.cards?.[0]
    const source = card && !card.hidden && card.instanceId && card.name ? card : undefined
    const semantic = source && event.playerLogSemantic?.sourceInstanceId === source.instanceId
      ? event.playerLogSemantic : undefined
    const targetId = semantic?.targetInstanceId
    const target = targetId && !event.cards?.some(c => c.instanceId === targetId && c.hidden)
      ? semantic?.targetName : undefined
    const key = source ? JSON.stringify([event.playerIndex, event.type, event.effectAbilityId, event.playerLogGroupId,
      event.effectSegmentId, event.effectSegmentIndex, event.effectBranchId, event.effectResultStatus,
      source.instanceId, targetId, event.cards?.slice(1).filter(c => !c.hidden).map(c => c.instanceId)]) : ''
    const last = lines.at(-1)
    if (key && last?.text === text && last.key === key) {
      last.count++
      continue
    }
    const label = source ? `〈${source.name}〉${target ? '→〈' + target + '〉' : ''}：` : ''
    lines.push({ text, key, label, count: 1 })
  }
  return lines.map(line => {
    const prefix = lines.some(other => other !== line && other.text === line.text) ? line.label : ''
    return prefix + line.text + (line.count > 1 ? ` ×${line.count}` : '')
  }).join('\n')
}
