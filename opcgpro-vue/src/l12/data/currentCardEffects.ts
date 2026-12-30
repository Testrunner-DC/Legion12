import amendments from './currentCardEffects.json'

// The engine identifies abilities using the exact printed text. Match the reviewed
// input as well as its card ID so later errata and private placeholders pass through.
const byId = new Map<string, string[]>(Object.entries(amendments))

export function currentCardEffect(card: {
  id: string; nameZh: string; effect?: string; archiveBaseCardId?: string
  hidden?: boolean; galleryStandalone?: boolean
}) {
  if (card.hidden || card.galleryStandalone || !card.effect) return card.effect
  const edit = byId.get(card.archiveBaseCardId || card.id)
  if (!edit || (card.nameZh !== edit[0] && !(card.id.startsWith('ALT-') && card.nameZh.startsWith(edit[0] + ' · ')))) return card.effect
  return edit[1] === card.effect.replace(/\r\n/g, '\n') ? edit[2] : card.effect
}
