import type { Card, GameState, PlayerView, Prompt, TutorialProjection } from '../types'
import { cssAttributeValue, tutorialActionSelector, tutorialCardSelector, tutorialPlayerSelector,
  type TutorialDialoguePage } from './tutorialGuidance'

export type ResponseTutorialBinding = NonNullable<TutorialProjection['focus']>
export interface ResponseTutorialFacts {
  self: PlayerView; artifact: Card | null; legion: Card | null; counter: Card | null; discard: Card | null
  artifactId: string | null; legionId: string | null; counterId: string | null
  prompt: Prompt | null; activeMorale: number; handCount: number
}
export interface ResponseTutorialDom {
  selected: boolean; playButton: boolean; availableSlots: boolean; endTurn: boolean
  selectedChoiceId?: string; artifactAbility?: boolean
  surface?: 'hand' | 'reading-hand' | 'folded-inline' | 'folded-panel' | 'folded-counter'
}

export function responseTutorialReturnCost(step: string, facts: ResponseTutorialFacts): boolean {
  return step === 'response-return' && facts.prompt?.kind === 'target-morale'
    && facts.prompt.data?.choiceMode === 'resource-selection'
    && Boolean(facts.counterId && facts.prompt.sourceInstanceId === facts.counterId)
}

export function responseTutorialFacts(game: GameState, binding?: ResponseTutorialBinding): ResponseTutorialFacts {
  const self = game.players.find(player => player.playerIndex === game.you) ?? game.players[game.you]!
  const cards = [...(self.hand ?? []), ...self.field.flat(), self.relic,
    ...(self.extraRelics ?? []), ...(self.resolving ?? []), ...(self.graveyard ?? [])]
    .filter((card): card is Card => Boolean(card && (!card.hidden || card.identityKnown === true)))
  const exact = (id?: string | null) => id ? cards.find(card => card.instanceId === id) ?? null : null
  const prompt = game.prompts?.find(item => item.playerIndex === game.you) ?? null
  const costId = binding?.costCardInstanceId
  const discard = prompt?.kind === 'active-target' && prompt.sourceInstanceId === binding?.artifactInstanceId
    && prompt.presentation?.paymentStatus === 'pending' && costId && prompt.validChoices.includes(costId)
    ? self.hand?.find(card => card.instanceId === costId && !card.hidden) ?? null : null
  // The server reveals the searched identity only when the real search exposes it.
  // Never learn a hidden library card from a matching name or catalog identifier.
  const legionId = binding?.legionInstanceId ?? null
  return { self, artifact: exact(binding?.artifactInstanceId), legion: exact(legionId),
    counter: exact(binding?.counterInstanceId), discard, prompt,
    artifactId: binding?.artifactInstanceId ?? null, counterId: binding?.counterInstanceId ?? null,
    legionId, activeMorale: self.morale.filter(resource => !resource.tapped).length,
    handCount: self.handCount ?? self.hand?.length ?? 0 }
}

const promptSelector = (prompt: Prompt) => `[data-tutorial-prompt-id="${cssAttributeValue(prompt.promptId)}"]`
const promptChoice = (prompt: Prompt, id: string) => `${promptSelector(prompt)} [data-tutorial-choice="${cssAttributeValue(id)}"]`
const handSelector = (id: string) => `.hand-card-wrap${tutorialCardSelector(id)}`
const fieldSelector = (player: number, row?: number) => `${tutorialPlayerSelector(player)} [data-tutorial-anchor="field-slot"]`
  + (row === undefined ? '' : `[data-tutorial-row="${row}"]`)
const cardCost = (card: Card | null) => card?.currentCost ?? card?.playCost ?? card?.minimumPlayCost ?? card?.cost ?? '—'
const page = (id: string, title: string, body: string, reason: string, outcome: string,
  anchor: TutorialDialoguePage['anchor'] = null): TutorialDialoguePage => ({
  id, eyebrow: '第四幕 · 伏兵从哪来', title, body, reason, outcome, anchor,
})
function currentCardAnchor(facts: ResponseTutorialFacts, card: Card | null, label: string): TutorialDialoguePage['anchor'] {
  if (!card) return null
  const own = tutorialPlayerSelector(facts.self.playerIndex)
  const selector = facts.self.hand?.some(item => item.instanceId === card.instanceId && !item.hidden)
    ? handSelector(card.instanceId)
    : facts.self.field.flat().some(item => item?.instanceId === card.instanceId && !item.hidden)
      ? `${fieldSelector(facts.self.playerIndex)}${tutorialCardSelector(card.instanceId)}`
      : facts.self.relic?.instanceId === card.instanceId && !facts.self.relic.hidden
        ? `${own} [data-l12-zone="relic"]` : null
  return selector ? { selector, label, unavailable: '卡牌目前不在可见范围，请展开我方手牌或战场。' } : null
}

function currentInteractionPrompt(step: string, facts: ResponseTutorialFacts): Prompt | null {
  const prompt = facts.prompt
  const ordering = step === 'response-search-order'
  if (!ordering && step !== 'response-summon') return null
  const sourceId = ordering ? facts.artifactId : facts.counterId
  if (!prompt?.promptId || !sourceId || prompt.playerIndex !== facts.self.playerIndex
    || prompt.kind !== (ordering ? 'order' : 'hand-card')) return null
  // Order prompts currently carry their source in data; declaration prompts may
  // also have the projected top-level field. Contradictions are never resolved by guessing.
  const sources = [prompt.sourceInstanceId, prompt.data?.sourceInstanceId]
    .filter(value => value !== null && value !== undefined && value !== '')
  if (!sources.length || sources.some(value => value !== sourceId)) return null
  if (ordering) return prompt.data?.placementMode === 'all-top-bottom' && prompt.validChoices.length > 0 ? prompt : null
  return facts.legionId && facts.legion?.instanceId === facts.legionId
    && facts.self.hand?.some(card => card.instanceId === facts.legionId && !card.hidden)
    && prompt.validChoices.includes(facts.legionId) ? prompt : null
}

function currentInteractionAnchor(step: string, facts: ResponseTutorialFacts): TutorialDialoguePage['anchor'] {
  const prompt = currentInteractionPrompt(step, facts)
  if (!prompt) return null
  return step === 'response-search-order'
    ? { selector: `${promptSelector(prompt)} ${tutorialActionSelector('place-all-top')}`, label: '全部放回牌库顶', unavailable: '请恢复当前牌序面板。' }
    : { selector: promptChoice(prompt, facts.legionId!), label: '当前可选的聂隐娘', unavailable: '请恢复当前手牌选择面板。' }
}

export function responseTutorialDialogue(step: string, facts: ResponseTutorialFacts): TutorialDialoguePage[] {
  switch (step) {
    case 'response-artifact': return [page('response-artifact-card', '用圣物寻找需要的手牌',
      '山河社稷图已在圣物区。弃置 1 张手牌，查看牌库顶 3 张牌，从中选取 1 张【天廷】卡牌。',
      '圣物留场不代表能力会自动发动。', '本段是已备好资源的练习场面，不是标准开局。',
      currentCardAnchor(facts, facts.artifact, '山河社稷图'))]
    case 'response-search-cost': return [page('response-search-cost-card', '先支付弃牌费用',
      `选择${facts.discard?.name ?? '高亮的合法手牌'}弃置。这是在支付山河社稷图的费用，不是在打出这张牌。`,
      '费用与效果分开处理。', '费用付出后不会因后续效果未成功而自动退回。')]
    case 'response-search-pick': return [page('response-search-card', '把需要的军团加入手牌',
      '从这次看到的3张牌中选择聂隐娘。接下来借助暗度陈仓，让她在对方回合活跃登场。',
      '检索让手牌更贴合下一步计划。', '其余牌仍按提示放回牌库。')]
    case 'response-search-order': return [page('response-search-result', '安排未选中的牌',
      '聂隐娘已加入手牌。本次将其余牌放回牌库顶部，左侧的牌先抽到。',
      '选牌与余牌返回是同一次效果的不同步骤。', '安排后继续准备反击。',
      currentInteractionAnchor(step, facts))]
    case 'response-cover': return [page('response-cover-card', '为对方回合准备反击',
      `暗度陈仓是反击战术，当前费用 ${cardCost(facts.counter)}。将它覆盖到后排，并支付费用；现在还不会使军团登场。`,
      '覆盖后，等满足发动条件时再响应。', '对手此时只能看到覆盖卡。', currentCardAnchor(facts, facts.counter, '手牌中的暗度陈仓'))]
    case 'response-end-turn': return [page('response-prepared', '把行动权交给对方',
      '暗度陈仓已覆盖在后排。结束回合，等野猪王进攻。',
      '准备好不等于已经发动。', '原费用不会因为交接回合而退回。')]
    case 'response-pass': return [page('response-pass-now', '只放弃这次响应',
      '选择“不响应”只放弃当前机会。等出现抵挡选项时，再决定是否用手牌抵挡。', '进攻仍会继续。', '留意接下来的抵挡提示。')]
    case 'response-defend': return [page('response-defense', '这次先不抵挡',
      '这次保留聂隐娘。主宰先受伤，进攻后才能发动暗度陈仓。',
      '响应与抵挡是不同选择。', '后续反击不会抹去已经结算的伤害。')]
    case 'response-choose': return [page('response-after-attack', '进攻结束后，再发动反击',
      `我方主宰当前血量 ${facts.self.master.hp}。选择发动暗度陈仓；它不会抵挡或无效刚才的进攻，而是为军团登场创造机会。`,
      '卡的发动与效果的发动要区分；同一效果也可能有多步处理。', '接下来还要支付返还士气的费用。')]
    case 'response-return': return [page('response-return-cost', '选择要返还的士气',
      '先选 1 张要返还的士气。选好军团和登场位置，费用结算时，这张士气才回到士气牌库。',
      '覆盖费用和本次发动费用是两次不同支付。', '确认选择后，再选要登场的军团和登场位置。')]
    case 'response-summon': return [page('response-entry-card', '选择聂隐娘活跃登场',
      `所选士气还在场上。聂隐娘当前兵力 ${facts.legion?.troops ?? '—'}，由暗度陈仓的效果使她活跃登场，无须再支付她的打出费用。`,
      '卡牌效果可以改变军团进入战场的方式。', '活跃不等于无条件获得冲锋。', currentInteractionAnchor(step, facts))]
    case 'response-position': return [page('response-entry-position', '为军团选择位置',
      '这次推荐前排，也可选择其他高亮的空格。点击即提交登场位置，费用结算时返还 1 张士气。',
      '位置仍受当前效果与真实占位限制。', '不会覆盖已有军团。')]
    case 'completed': return [page('response-result', '伏兵出击',
      `聂隐娘已活跃登场。伤害仍然生效，主宰还剩 ${facts.self.master.hp} 点血。`,
      '一次响应可能包含费用、选牌与选位，不能把它们当作多次发动。', '查看战场回顾，再进入第五幕。',
      currentCardAnchor(facts, facts.legion, '已登场的聂隐娘'))]
    case 'response-retry': return [page('response-other-result', '这次形成了另一种局面',
      '这次未完成练习。重试时留意选牌和发动时机。',
      '其他选择可能合法，但不等于完成本段目标。', '不会自动退费或把未完成的步骤记为完成。')]
    default: return [page('response-wait', '等待当前练习场面', '正在准备下一步，请稍候。',
      '等当前选择出现，再查看操作提示。', '不会按点击次数跳过步骤。')]
  }
}

export function responseTutorialAction(step: string, facts: ResponseTutorialFacts, dom: ResponseTutorialDom): TutorialDialoguePage {
  const prompt = facts.prompt
  const own = tutorialPlayerSelector(facts.self.playerIndex)
  if (['response-search-order', 'response-summon'].includes(step) && !currentInteractionPrompt(step, facts))
    return page('response-action-wait', '等待当前选择面板', '当前选择尚未确认，请稍候。', '只指向本次合法选择。', '不会猜测来源或改选其他卡牌。')
  if (prompt && dom.surface === 'reading-hand') return page('response-restore', '继续选择', '点「返回选择」继续。',
    '查看说明不会提交手牌。', '返回后可继续操作。',
    { selector: promptSelector(prompt) + tutorialActionSelector('return-prompt'), label: '返回选择', unavailable: '正在返回选择。' })
  if (prompt && dom.surface && dom.surface !== 'hand') {
    const restore = dom.surface === 'folded-inline' ? tutorialActionSelector('restore-prompt')
      : dom.surface === 'folded-counter' ? ' .counter-restore' : ' .prompt-minimized-bar button'
    return page('response-restore', '继续选择', '展开面板，继续当前选择。', '收起面板只方便查看战场。', '展开后可继续操作。',
      { selector: promptSelector(prompt) + restore, label: '展开', unavailable: '正在恢复当前选择。' })
  }
  if (step === 'response-artifact') return page('response-artifact-action', '发动山河社稷图',
    dom.artifactAbility ? '点「弃置 1 张手牌」右侧的「确认发动」。' : '点圣物区的山河社稷图。',
    '选择圣物只是打开能力。', '发动后进入真实费用选择。', { selector: dom.artifactAbility
      ? `[data-tutorial-ability="artifactSearch"]${tutorialCardSelector(facts.artifactId || '')}`
      : `${own} [data-l12-zone="relic"]`, label: '山河社稷图', unavailable: '请展开我方圣物区。' })
  if (step === 'response-cover') {
    if (dom.availableSlots) return page('response-place', '选择合法后排空位', '选择高亮的后排空位。',
      '先选位，再付费。', '覆盖尚未完成。', { selector: `${fieldSelector(facts.self.playerIndex, 1)}.available`,
        label: '后排空位', unavailable: '请重新选择暗度陈仓。', multiple: true })
    return page('response-select-card', dom.playButton ? '打出暗度陈仓' : '选择暗度陈仓',
      dom.playButton ? '点「打出」，再选后排。' : '选择手牌中的暗度陈仓。',
      '覆盖须支付打出费用。', '准备之后的响应。', facts.counterId ? {
        selector: dom.playButton ? tutorialActionSelector('play-card', facts.counterId) : handSelector(facts.counterId),
        label: '暗度陈仓', unavailable: '请展开我方手牌。' } : null)
  }
  if (step === 'response-end-turn') return page('response-end-turn-action', '结束回合', '结束回合，等待对方进攻。',
    '交接行动权。', '稍后仍要自行选择是否响应。', { selector: tutorialActionSelector('end-turn'), label: '结束回合', unavailable: '结束回合当前不可用。' })
  if (step === 'response-defend') return page('response-defend-action', '选择不抵挡', '选择「不抵挡」。',
    '这是本场练习的选择，并非总应放弃抵挡。', '伤害结算后再响应。', { selector: tutorialActionSelector('decline-defense'), label: '不抵挡', unavailable: '请恢复抵挡面板。' })
  if (step === 'response-position' && (!prompt || prompt.kind === 'slot')) return page('response-position-action', '选择前排空位', '推荐前排，点空格提交。',
    '效果给出的登场位置仍须合法。', '等待军团实际登场。', { selector: `${fieldSelector(facts.self.playerIndex, 0)}.available`, label: '合法前排', unavailable: '请恢复位置选择。', multiple: true })
  if (step === 'response-search-order') return page('response-order-action', '安排返回牌库的顺序', '选择「全部放回牌库顶」。',
    '其余牌不会凭空消失。', '返回后继续覆盖反击。', currentInteractionAnchor(step, facts))
  const id = step === 'response-search-cost' ? facts.discard?.instanceId
    : step === 'response-search-pick' || step === 'response-summon' ? facts.legionId
      : step === 'response-pass' ? 'pass'
        : step === 'response-choose' ? (prompt?.validChoices.includes('mode:use') ? 'mode:use' : facts.counterId) : null
  if (prompt && id && prompt.validChoices.includes(id)) {
    // Inline hand decisions have no modal candidate. The matching prompt is
    // mounted in the dock and the actual selectable instance stays in hand.
    const choice = dom.surface === 'hand' ? handSelector(id) + '.choosing' : promptChoice(prompt, id)
    const selecting = dom.selectedChoiceId
    const different = Boolean(selecting && selecting !== id)
    const confirm = selecting === id
    const instruction = ({
      'response-search-cost': '弃置手牌中的' + (facts.discard?.name || '推荐卡牌') + '。',
      'response-search-pick': '选择聂隐娘加入手牌。',
      'response-pass': '这次选择「不响应」。',
      'response-choose': facts.self.master?.hp == null ? '发动暗度陈仓。' : '剩 ' + facts.self.master.hp + ' 点血，发动暗度陈仓。',
      'response-summon': '选择聂隐娘活跃登场。',
    } as Record<string, string>)[step]
    if (different) return page('response-change', '可以改选',
      step === 'response-search-cost' ? '保留暗度陈仓，改选推荐牌。' : '可改选教学推荐的卡牌。',
      '你的选择符合规则，但可能无法完成这次练习。', '确认前可改选，已支付的费用仍然有效。',
      { selector: choice, label: '教学推荐', unavailable: '请将推荐卡牌移入可见范围。' })
    return page('response-prompt-action', confirm ? '确认选择' : '教学推荐',
      confirm ? '核对后确认选择。' : instruction ?? '选择推荐选项。',
      '按当前响应的合法选项操作。', '确认后等待场面变化。', {
        selector: confirm ? `${promptSelector(prompt)} ${tutorialActionSelector('confirm-prompt')}` : choice,
        label: confirm ? '确认选择' : '当前选项', unavailable: '当前选项暂不可见。',
      })
  }
  return page('response-action-wait', '等待场面变化', '当前操作正在处理，请稍候。', '费用和效果依次处理。', '处理后进入下一步。')
}
