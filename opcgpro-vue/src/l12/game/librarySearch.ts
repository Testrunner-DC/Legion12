import type { Prompt } from '../types'

type Face = { id: string; cardId: string; cardType: string; name: string; imageUrl?: string }
export type SearchCard = Face & { reason: string; copies: string[] }

// Generic card prompts also cover hand, graveyard and mixed-zone effects.
// Only name destinations for known authority actions; never parse player copy.
const addToHand = new Set([
  'trial-completion-library-arthur', 'trial-completion-library-search', 's2-round-table-search',
  's2-takeda-search', 's2-merlin-search', 'treasure-hunter', 'starter-telemachus-pick',
])
const summon = new Set(['starter-aeneas-search', 's2-robin-summon-squire'])

// Only consume the recipient's prompt. Never enumerate or reconstruct a library.
export function librarySelection(p: Prompt, ids: string[], face: (id: string) => Face | null) {
  const d = p.data ?? {}
  const search = p.kind === 'search' || p.kind === 'library-search'
  const add = d.choiceMode === 'optional-add' || d.choiceMode === 'required-add'
  const deploy = summon.has(d.action)
  if (!search && (!['card', 'optional-card'].includes(p.kind) || !(add || deploy || addToHand.has(d.action)))) return null
  if (p.minChoose < 0 || p.maxChoose < 1 || p.minChoose > p.maxChoose || p.autoClose || d.placementMode
    || d.selectionConstraint || d.lockedChoices || d.previewCardId || (d.choiceMode && !add)
    || !ids.length || new Set(ids).size !== ids.length) return null
  const valid = new Set(p.validChoices.filter(id => id !== 'skip'))
  if (!valid.size || [...valid].some(id => !ids.includes(id))) return null
  const all: SearchCard[] = []
  const groups = new Map<string, SearchCard>()
  // Inspected top cards can be reordered later. Preserve every position, even for duplicates.
  const ordered = p.maxChoose > 1 || deploy || d.choiceMode === 'required-add'
    || d.action?.endsWith('-pick') || valid.size !== ids.length
  for (const id of ids) {
    const card = face(id)
    const zone = d[id + ':zone']
    if (!card?.cardId || !card.name || card.cardId === 'hidden-trial') return null
    if (zone ? zone !== '牌库' : !search) return null
    const reason = valid.has(id) ? '' : d['disabledChoice:' + id] || '不可选择'
    const item = { ...card, reason, copies: [id] }
    all.push(item)
    // Card identity, art, numeric state, labels and projected effects must all agree.
    const metadata = Object.keys(d).filter(key => key.startsWith(id + ':')).sort()
      .map(key => [key.slice(id.length), d[key]])
    const key = ordered || !zone || d[id + ':position'] ? id : JSON.stringify([
      card.cardId, card.name, card.imageUrl, metadata, p.choiceLabels?.[id], p.presentation?.choiceConsequences?.[id],
    ])
    const existing = groups.get(key)
    if (existing) existing.copies.push(id)
    else groups.set(key, { ...item, copies: [id] })
  }
  const cards = [...groups.values()]
  const legal = cards.filter(card => !card.reason)
  const count = p.minChoose === p.maxChoose ? p.maxChoose : p.minChoose === 0 ? '最多' + p.maxChoose : p.minChoose + '–' + p.maxChoose
  const title = p.maxChoose > 1 || p.minChoose === 0
    ? '选择' + count + (legal.every(card => card.cardType === 'legion') ? '个军团' : '张卡牌')
    : legal.every(card => card.cardType === 'legion') ? '选择一个军团'
    : legal.every(card => card.cardType === 'artifact') ? '选择一张圣物' : '选择一张卡牌'
  return {
    all, cards, title, source: d.sourceName || p.presentation?.title || '',
    action: deploy ? '登场' : '加入手牌', max: p.maxChoose,
    skip: p.validChoices.includes('skip') ? p.choiceLabels?.skip || d.skip || '跳过' : '',
    note: p.presentation?.paymentSummary || all.find(card => card.reason)?.reason || '',
  }
}
export type LibrarySelection = NonNullable<ReturnType<typeof librarySelection>>
