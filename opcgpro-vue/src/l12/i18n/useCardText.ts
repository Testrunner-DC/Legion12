import { currentCardEffect } from '../data/currentCardEffects'
import { computed } from 'vue'
import type { DeckCard } from '../decks'
import { preferred, loading, failed, resources, ui } from './language'

type VisibleCard = DeckCard & { hidden?: boolean; galleryStandalone?: boolean }

// Only a catalog edition may inherit its base text. Never translate private
// placeholders, standalone gallery entries or generated previews by name.
function edition(card: VisibleCard) {
  if (card.hidden || card.galleryStandalone) return
  const rows = resources.value?.cards
  if (!rows) return
  const row = rows[card.id] ?? (card.archiveBaseCardId ? rows[card.archiveBaseCardId] : undefined)
  if (!row) return
  if (row.zh[0] === card.nameZh) return row
  // A gallery display name may append the artwork title to the printed name.
  if (card.archiveBaseCardId && card.id.startsWith('ALT-') && card.nameZh.startsWith(row.zh[0] + ' · ')) return row
}

export function cardTitle(card: VisibleCard) {
  const lang = preferred.value
  if (lang === 'zh') return card.nameZh
  const row = edition(card)
  return row ? row[lang][0] + card.nameZh.slice(row.zh[0].length) : card.nameZh
}

export function cardEffect(c: VisibleCard) {
  const lang = preferred.value
  const db = resources.value
  if (lang === 'zh' || !db) return
  const row = edition(c)
  // An erratum can invalidate effect copy without changing the card name.
  if (!row || row.zh[1] !== currentCardEffect(c)?.replace(/\r\n/g, '\n')) return
  const raw = row[lang][1]
  return raw.replace(/{#([A-Z0-9-]+)}/g, (_, id: string) => {
    const name = db.cards[id][lang][0]
    return lang === 'ja' ? '「' + name + '」' : '“' + name + '”'
  })
}

export function useCardText(current: () => VisibleCard) {
  const title = computed(() => cardTitle(current()))
  const offered = computed(() => {
    const c = current()
    return Boolean(!c.hidden && !c.galleryStandalone && c.effect &&
      (c.archiveBaseCardId || /^(S\d\d|ST\d*|EX\d+)-[A-Z0-9]+$/.test(c.id)))
  })
  const effective = computed(() => currentCardEffect(current()))
  const copy = computed(() => {
    if (!offered.value) return
    const effect = cardEffect(current())
    if (!effect) return
    const lang = preferred.value
    return { effect, lang }
  })
  function label(zh: string) {
    return ui(zh)
  }
  return { offered, preferred, loading, failed, title, copy, effective, label }
}
