import { computed, ref, watch } from 'vue'
import type { Card, GameState } from '../../types'

type Ability = NonNullable<Card['abilities']>[number]
type Source = { playerIndex: number; instanceId: string }

// The caller supplies the current seat's projection, never a cached card or an array index.
export function trialByInstance<T extends Card>(trials: readonly T[] | undefined, instanceId: string) {
  return trials?.find(trial => trial.instanceId === instanceId) ?? null
}

function trialEntries(card: Card | null) {
  return (card?.abilities ?? []).filter(entry => entry.id !== 'freeMove')
}

interface TrialBoard {
  readonly game: GameState
  readonly readOnly?: boolean
}

interface TrialActions {
  canInspect: (seat: number) => boolean
  canActivate: () => boolean
  blockedReason: (seat: number) => string
  activate: (seat: number, card: Card, ability: string) => void
}

export function useMobileTrialAbility(board: TrialBoard, actions: TrialActions) {
  const source = ref<Source | null>(null)
  const minimized = ref(false)
  const card = computed(() => {
    const selected = source.value
    if (!selected) return null
    const seat = board.game.players.find(player => player.playerIndex === selected.playerIndex)
    const current = trialByInstance(seat?.specialZones?.trials, selected.instanceId)
    return current?.hidden ? null : current
  })
  // Keep the rendered ID stable even if a reactive ability is updated in place.
  const entries = computed(() => {
    const opened = source.value
    return trialEntries(card.value).map(entry => ({ ...entry, opened }))
  })

  function close() {
    source.value = null
    minimized.value = false
  }
  watch(card, current => { if (!current) close() })
  watch(() => board.readOnly, readOnly => { if (readOnly) close() })

  function open(playerIndex: number, trial: Card) {
    if (board.readOnly || !actions.canInspect(playerIndex) || trial.hidden || !trialEntries(trial).length) {
      close()
      return
    }
    source.value = { playerIndex, instanceId: trial.instanceId }
    minimized.value = false
  }

  const enabled = computed(() => Boolean(source.value && !board.readOnly
    && actions.canInspect(source.value.playerIndex) && actions.canActivate()))

  function disabled(entry: Ability) {
    return !enabled.value
      || entry.enabled === false || entry.triggerOnly === true
  }
  function title(entry: Ability) {
    if (entry.disabledReason) return entry.disabledReason
    if (entry.triggerOnly) return '仅在触发时点发动'
    if (board.readOnly || !source.value) return '当前仅可查看'
    return actions.blockedReason(source.value.playerIndex) || entry.label
  }

  function activate(entry: Ability & { opened: Source | null }) {
    // A stale callback must not transfer to another card, seat or reopened dialog.
    if (entry.opened !== source.value) return
    // An open dialog can outlive the snapshot that rendered its original button.
    const current = entries.value.find(item => item.id === entry.id)
    if (!source.value || !card.value || !current || disabled(current)) return
    actions.activate(source.value.playerIndex, card.value, current.id)
    close()
  }

  return { card, entries, enabled, minimized, open, close, disabled, title, activate }
}
