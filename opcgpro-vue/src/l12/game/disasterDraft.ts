import type { DisasterCardView, GameState, Prompt } from '../types'
import { sideOf } from '../variantAccess'

export interface DraftCard {
  id: string
  name: string
  cardId?: string
  imageUrl?: string
  effect: string
}

export function draftChoice(prompt: Prompt, id: string): DraftCard {
  const data = prompt.data
  if (data?.[id + ':cardId'] === 'hidden-card') return { id, name: '未公开', effect: '' }
  return {
    id, name: data?.[id + ':name'] || data?.[id] || prompt.choiceLabels?.[id] || '天灾',
    cardId: data?.[id + ':cardId'], imageUrl: data?.[id + ':image'],
    effect: data?.[id + ':effect'] || '',
  }
}

// A face-down result is just a completed step. Never look up its instance in the catalog.
function publicCard(card?: DisasterCardView): DraftCard | undefined {
  if (!card || card.hidden || card.cardId === 'hidden-card' || !card.name) return
  return { id: card.instanceId, name: card.name, cardId: card.cardId,
    imageUrl: card.imageUrl, effect: card.effectText || '' }
}

export function draftHistory(game: GameState, viewer: number, prompt: Prompt | null, kind: string) {
  const firstSide = sideOf(game, game.firstPlayer)
  const first = sideOf(game, viewer) === firstSide ? '我方' : '对方'
  const second = first === '我方' ? '对方' : '我方'
  const actor = prompt?.playerIndex ?? game.waitingPrompt?.playerIndex
  const pickingFirst = actor == null || sideOf(game, actor) === firstSide
  const banned = game.bannedDisasters ?? []
  const picked = game.chosenDisasters ?? []
  const preview = prompt?.data?.previewCardId
  const revealed = publicCard(game.revealedDisasters?.[0])
    ?? (prompt && preview && kind === 'disaster-reveal' ? draftChoice(prompt, preview) : undefined)
  const step = game.variant ? (pickingFirst ? 0 : 1)
    : kind === 'disaster-ban' ? Math.min(banned.length, 2)
    : kind === 'disaster-reveal' ? 3 : pickingFirst ? 4 : 5
  // Variant drafts have two team picks, no shared ban or reveal steps.
  const steps = game.variant ? [] : [
    { label: first + '禁用', card: publicCard(banned[0]), banned: true },
    { label: second + '禁用', card: publicCard(banned[1]), banned: true },
    { label: first + '禁用', card: publicCard(banned[2]), banned: true },
    { label: '随机公开', card: revealed, banned: false },
  ]
  steps.push({ label: first + '选用', card: publicCard(picked[0]), banned: false },
    { label: second + '选用', card: publicCard(picked[1]), banned: false })
  return steps.map((entry, i) => ({
    ...entry, current: i === step, done: i < step,
    hidden: i < step && !entry.card && entry.label.endsWith('选用'),
  }))
}

export function effectLines(card?: DraftCard) {
  return card?.effect.trim().split(/\r?\n/).filter(Boolean).map(line => {
    const tag = line.match(/^(触发|持续)\s+/)
    return { tag: tag?.[1], text: line.slice(tag?.[0].length ?? 0) }
  }) ?? []
}
