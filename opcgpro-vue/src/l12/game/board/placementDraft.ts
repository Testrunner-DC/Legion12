import { ref } from 'vue'

// Each mounted decision owns its draft. The overlay controls prompt identity and submission.
export function usePlacementDraft(focusChoice: (id: string) => void, busy: () => boolean) {
  const placementTop = ref<string[]>([])
  const placementBottom = ref<string[]>([])
  const placementSelected = ref<string | null>(null)
  const draggedChoice = ref<string | null>(null)
  const placementOrder = ref<string[]>([])
  function removePlacement(id: string) {
    placementTop.value = placementTop.value.filter(choice => choice !== id)
    placementBottom.value = placementBottom.value.filter(choice => choice !== id)
  }
  function returnToUnassigned(id: string) {
    removePlacement(id)
    placementSelected.value = id
  }
  function assignPlacement(destination: 'top' | 'bottom', id = placementSelected.value) {
    if (!id) return
    removePlacement(id)
    const target = destination === 'top' ? placementTop.value : placementBottom.value
    target.push(id)
    placementSelected.value = id
  }
  function selectSplitSwap(id: string) {
    focusChoice(id)
    if (!placementSelected.value) { placementSelected.value = id; return }
    if (placementSelected.value === id) { placementSelected.value = null; return }
    const locate = (choice: string) => placementTop.value.includes(choice) ? placementTop.value : placementBottom.value.includes(choice) ? placementBottom.value : null
    const firstList = locate(placementSelected.value)
    const secondList = locate(id)
    if (firstList && secondList) {
      const first = firstList.indexOf(placementSelected.value)
      const second = secondList.indexOf(id)
      ;[firstList[first], secondList[second]] = [secondList[second], firstList[first]]
    }
    placementSelected.value = null
  }
  function dropPlacement(destination: 'top' | 'bottom', beforeId?: string) {
    const id = draggedChoice.value
    if (!id) return
    removePlacement(id)
    const target = destination === 'top' ? placementTop.value : placementBottom.value
    const index = beforeId ? target.indexOf(beforeId) : -1
    if (index >= 0) target.splice(index, 0, id); else target.push(id)
    placementSelected.value = id
    draggedChoice.value = null
  }
  function reorderAll(id: string, target: string) {
    const next = [...placementOrder.value]
    const from = next.indexOf(id), to = next.indexOf(target)
    if (from < 0 || to < 0 || from === to || busy()) return
    next.splice(from,1)
    next.splice(to,0,id)
    placementOrder.value = next
    placementSelected.value = null
    focusChoice(id)
  }
  function selectSwapChoice(id: string) {
    if (busy() || !placementOrder.value.includes(id)) return
    focusChoice(id)
    if (!placementSelected.value) { placementSelected.value = id; return }
    if (placementSelected.value === id) { placementSelected.value = null; return }
    const first = placementOrder.value.indexOf(placementSelected.value)
    const second = placementOrder.value.indexOf(id)
    if (first >= 0 && second >= 0) {
      const next = [...placementOrder.value]
      ;[next[first], next[second]] = [next[second], next[first]]
      placementOrder.value = next
    }
    placementSelected.value = null
  }
  return { placementTop, placementBottom, placementSelected, draggedChoice, placementOrder,
    returnToUnassigned, assignPlacement, selectSplitSwap, dropPlacement, reorderAll, selectSwapChoice }
}
