import { watch, type Ref } from 'vue'
import type { GameState, Prompt } from '../../types'
import { decisionKey } from './inlineDecision.ts'

interface Draft {
  selected: Ref<string[]>
  hoveredChoice: Ref<string | null>
  minimized: Ref<boolean>
  placementTop: Ref<string[]>
  placementBottom: Ref<string[]>
  placementSelected: Ref<string | null>
  draggedChoice: Ref<string | null>
  placementOrder: Ref<string[]>
}

export function watchPromptDraft(props: { game: GameState; readOnly?: boolean },
  prompt: Readonly<Ref<Prompt | null>>, me: Readonly<Ref<{ mulliganDone?: boolean }>>, draft: Draft) {
  const { selected, hoveredChoice, minimized, placementTop, placementBottom, placementSelected,
    draggedChoice, placementOrder } = draft
  return watch(() => JSON.stringify([
    props.game.phase === 'DisasterPreparation'
      ? [props.game.waitingPrompt?.kind, props.game.waitingPrompt?.playerIndex] : null,
    // Preserve a draft across equivalent snapshots, never across owners or sources.
    props.game.matchId, props.game.you, props.readOnly,
    decisionKey(prompt.value), prompt.value?.data?.placementMode,
    prompt.value?.validChoices ?? [],
    props.game.phase,
    me.value.mulliganDone,
  ]), () => {
    selected.value = []
    hoveredChoice.value = null
    minimized.value = false
    placementTop.value = []
    placementBottom.value = []
    placementSelected.value = null
    draggedChoice.value = null
    placementOrder.value = (prompt.value?.validChoices ?? []).filter(id => id !== 'skip')
  }, { immediate: true })
}
