import { computed } from 'vue'
import type { DeckCard } from '../decks'
import { preferred, changeLanguage, loading, failed, resources } from './language'

// Match the visible, unmodified source only. Never translate a private placeholder,
// a generated preview, or an effect that has changed since this edition.
export function useCardText(current: () => DeckCard & { hidden?: boolean; galleryStandalone?: boolean }) {
  const offered = computed(() => {
    const c = current()
    return Boolean(!c.hidden && !c.galleryStandalone && c.effect && /^(S\d\d|ST\d*|EX\d+)-[A-Z0-9]+$/.test(c.id))
  })
  const copy = computed(() => {
    const lang = preferred.value
    const db = resources.value
    if (lang === 'zh' || !db || !offered.value) return
    const c = current()
    const row = db.cards[c.id]
    if (!row || row.zh[0] !== c.nameZh || row.zh[1] !== c.effect?.replace(/\r\n/g, '\n')) return
    const [title, raw] = row[lang]
    const effect = raw.replace(/{#([A-Z0-9-]+)}/g, (_, id: string) => {
      const name = db.cards[id][lang][0]
      return lang === 'ja' ? '「' + name + '」' : '“' + name + '”'
    })
    return { title, effect, lang }
  })
  function label(zh: string) {
    return copy.value ? resources.value?.labels[zh]?.[copy.value.lang === 'en' ? 0 : 1] ?? zh : zh
  }
  return { offered, preferred, loading, failed, changeLanguage, copy, label }
}
