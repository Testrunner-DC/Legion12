import type { SavedL12Deck } from '../decks'

export type DeckImagePreview = { deck: SavedL12Deck; blob: Blob; url: string }

// One session per mounted page. Identity and publication checks belong to that page.
export function createDeckImagePreview(preview: { value: DeckImagePreview | null },
  urls: Pick<typeof URL, 'createObjectURL' | 'revokeObjectURL'> = URL) {
  let generation = 0
  function close() {
    generation++
    const previous = preview.value
    preview.value = null
    if (previous) urls.revokeObjectURL(previous.url)
  }
  function begin(allowed: () => boolean) {
    close()
    const request = generation
    const latest = () => request === generation
    const current = () => latest() && allowed()
    function publish(deck: SavedL12Deck, blob: Blob) {
      if (!current() || preview.value) return
      preview.value = { deck, blob, url: urls.createObjectURL(blob) }
    }
    return { latest, current, publish }
  }
  return { close, begin }
}
