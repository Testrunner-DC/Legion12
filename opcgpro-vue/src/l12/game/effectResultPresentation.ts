import type { ActionEvent, Card } from '../types'

const TERMINAL_LABELS: Record<string, string> = {
  resolved: '完成',
  negated: '被无效',
  skipped: '跳过',
  failed: '未能完成',
  declined: '选择不发动',
}

// Only a settled morale event states how many faces changed. A declared limit
// or the current (possibly much later) board cannot supply that number.
function sameSource(a: ActionEvent, b: ActionEvent) {
  const x = a.cards?.[0], y = b.cards?.[0]
  return !!x?.instanceId && !x.hidden && !!y && !y.hidden && x.instanceId === y.instanceId
    && x.cardId === y.cardId && a.playerIndex === b.playerIndex && a.causeSequence === b.causeSequence
}

function previousFace(flip: ActionEvent, events: ActionEvent[]) {
  const result = events.find(e => e.sequence === flip.sequence + 1)
  if (!result?.playerLogGroupId || result.type !== 'effect-result'
    || result.effectResultStatus !== 'resolved' || !sameSource(flip, result)) return
  // Athena toggles either face. The public selection is reliable only across
  // an unbroken declaration and passes, with no intervening resolution or cost.
  for (let i = events.indexOf(flip) - 1, seq = flip.sequence - 1; i >= 0; i--, seq--) {
    const e = events[i]
    if (e.sequence !== seq) return
    if (e.type === 'priority-pass') continue
    if (!sameSource(flip, e)) return
    if (e.type === 'stack-push' || (e.type === 'effect-activation' && e.playerLogGroupId === result.playerLogGroupId)) continue
    const selected = e.playerSelectedTargets
    if (e.type !== 'target-selected' || e.playerLogGroupId !== result.playerLogGroupId
      || !selected || selected.sourceInstanceId !== flip.cards?.[0]?.instanceId || selected.facts?.length !== 1) return
    const fact = selected.facts[0]
    if (fact.id && fact.zone === 'morale' && fact.owner === flip.playerIndex) return fact.isGodPower
    return
  }
}

export function moraleFlipText(event: ActionEvent, events: ActionEvent[]) {
  if (event.type !== 'morale') return null
  const text = event.text.trim()
  if (text === '阿尔忒弥斯将声明的士气翻转为神力') return '1张士气翻为神力'
  const count = text.match(/翻转\s*([1-9]\d*)\s*张(?:休整的?)?士气[。！]?$/)?.[1]
  if (!count) return null
  const source = event.cards?.[0]
  if (source?.instanceId && !source.hidden) {
    if (text === '雅典娜翻转1张士气') {
      const face = previousFace(event, events)
      if (typeof face === 'boolean') return face ? '1张神力翻为士气' : '1张士气翻为神力'
    } else if (/^(?:阿塔兰忒阵亡时翻转1张士气|〈荣耀之路〉翻转[1-3]张士气)$/.test(text)
      || (text === '翻转1张士气' && /^S02-05(?:13|18|20|C1A?|D1)$/.test(source.cardId))) return `${count}张士气翻为神力`
  }
  return `翻转${count}张士气，士气总数不变`
}

export function moraleFlipResultText(result: ActionEvent, events: ActionEvent[]) {
  if (result.type !== 'effect-result' || !/翻转(?:已声明的|最多)?\s*\d+\s*张(?:休整的?)?士气/.test(result.effectText ?? '')) return null
  const source = result.cards?.[0]
  if (!source?.instanceId || source.hidden) return null
  const status = result.effectResultStatus
  if (status !== 'resolved') {
    const label = status && TERMINAL_LABELS[status]
    if (!label) return null
    const reason = result.playerLogSemantic?.sourceInstanceId === source.instanceId
      ? result.playerLogSemantic.outcomeLabel?.match(/^原因：([^；]+)/)?.[1] : ''
    return (status === 'declined' ? '选择不翻面' : `翻面${label}`) + (reason ? '，' + reason : '')
  }
  let fact = events.find(e => e.sequence === result.sequence - 1)
  // Glory can also report that a subset of its targets became invalid.
  if (fact?.type === 'effect' && sameSource(result, fact) && fact.text.includes('已声明士气对象在逆结算后失效'))
    fact = events.find(e => e.sequence === result.sequence - 2)
  return fact && sameSource(result, fact) ? moraleFlipText(fact, events) : null
}

export function runeOutcome(text?: string) {
  return text?.trim().match(/^符文(?: \+[1-3](?:，已达上限)?|已满，未增加)$/)?.[0]
}

// The public faction action has a resource event but no separate effect scene.
export function factionRuneText(event: ActionEvent) {
  const card = event.cards?.[0]
  if (event.type !== 'runes' || !card || card.hidden || card.cardId !== 'S02-06C1') return
  return event.text === '彼界阵营效果使我方获得1符文' ? '符文 +1' : runeOutcome(event.text)
}

export function runeResult(event: ActionEvent) {
  if (event.type === 'effect-result' && event.effectResultStatus === 'resolved')
    return runeOutcome(event.effectText)
}

export function publicPaidCostReceipt(event: ActionEvent, source: Card): string | null {
  const matches = (event.cards ?? []).filter(card => card.instanceId === source.instanceId)
  if (event.type !== 'effect-result' || !source.instanceId || matches.length !== 1
    || matches[0].hidden || !matches[0].name?.trim()
    || event.playerLogSemantic?.sourceInstanceId !== source.instanceId) return null
  const paid = event.playerLogSemantic.outcomeLabel
    ?.match(/(?:^|；)已支付费用：([^；]*)/)?.[1]?.trim()
  return paid ? `已支付费用：${paid}` : null
}

// Black Lotus has one optional continuation. Declining it can use the play
// scene without a segment number. The shared abort reason is also used on failures.
export function declinedLotusText(event: ActionEvent, source: Card | undefined) {
  const card = event.cards?.[0]
  if (event.type !== 'effect-result' || event.effectResultStatus !== 'declined'
    || !source?.instanceId || source.hidden || source.cardId !== 'S02-0010'
    || !card || card.hidden || card.cardId !== source.cardId || card.instanceId !== source.instanceId
    || (event.effectSegmentIndex != null && event.effectSegmentIndex !== 2)
    || (event.effectSegmentCount != null && event.effectSegmentCount !== 2)) return
  return '第二段未发动'
}

// A failed generated play emits a cardless diagnostic just before its parent
// result. Use only this public pair, never the prompt or the current board.
export function failedCounterSlotText(result: ActionEvent, source: Card | undefined, events: readonly ActionEvent[]) {
  if (result.type !== 'effect-result' || result.effectResultStatus !== 'failed'
    || result.effectAbilityId !== 'S02-0403:ability:attack:f4e897276bb153c0'
    || result.playerLogTiming !== 'attack' || result.playerIndex == null || result.causeSequence == null
    || !source?.instanceId || source.hidden || source.cardId !== 'S02-0403'
    || result.cards?.length !== 1 || result.cards[0].hidden
    || result.cards[0].cardId !== source.cardId || result.cards[0].instanceId !== source.instanceId) return
  const facts = events.filter(e => e.sequence === result.sequence - 1)
  if (facts.length && facts.every(e => e.type === 'effect-failed' && e.effectResultStatus === 'failed'
    && e.playerIndex === result.playerIndex && e.causeSequence === result.causeSequence
    && e.text === '〈冲田总司〉声明的反击战术覆盖位置已失效；不覆盖、不改选，卡牌保留在原区域'))
    return '所选位置已无法盖伏，卡牌留在原区域'
}

function segmentLabel(event: ActionEvent) {
  const index = event.effectSegmentIndex
  const count = event.effectSegmentCount
  return typeof index === 'number' && typeof count === 'number'
    && Number.isSafeInteger(index) && Number.isSafeInteger(count)
    && index > 0 && count > 1 && index <= count
    ? `第${index}/${count}段` : ''
}

export function playerEffectText(event: ActionEvent) {
  const text = event.effectText?.trim()
  // The same slot number names different keywords on other abilities.
  if (event.effectAbilityId !== 'S02-03M1:ability:active:54e6f9c40764f804' || !text) return text
  if (event.effectResultStatus === 'resolved' && text.includes('登场时获得ABILITY 3'))
    return '本回合，我方【阿斯加德】军团登场时获得冲锋。我方主宰本局无法因效果增加血量。'
  return text.replace(/ABILITY\s*3\b/g, '冲锋')
}

export function effectResultPresentationText(event: ActionEvent, displayedSource: Card | undefined) {
  const subject = displayedSource && !displayedSource.hidden && displayedSource.name
    ? `〈${displayedSource.name}〉的效果` : '效果'
  const base = playerEffectText(event) || subject
  if (event.type !== 'effect-result') return base

  const decline = declinedLotusText(event, displayedSource)
  if (decline && displayedSource) {
    const paid = publicPaidCostReceipt(event, displayedSource)
    return paid ? `${decline}（${paid}）` : decline
  }
  const gain = runeResult(event)
  if (gain) return gain
  if (event.effectResultStatus === 'resolved' && base.includes('；后续已选：')
    && runeOutcome(base.split('；')[0])) return base.replace('；后续已选：', '\n已选：')
  const status = event.effectResultStatus
  const label = status ? TERMINAL_LABELS[status] : undefined
  if (!label) return base

  const segment = segmentLabel(event)
  const result = status === 'resolved' && !segment ? '' : `${segment}${label}`
  const semantic = event.playerLogSemantic
  const outcome = displayedSource && !displayedSource.hidden && displayedSource.instanceId
    && semantic?.sourceInstanceId === displayedSource.instanceId
    ? semantic.outcomeLabel?.trim() : ''
  const detail = [result, outcome].filter(Boolean).join('；')
  return detail ? `${base}（${detail}）` : base
}
