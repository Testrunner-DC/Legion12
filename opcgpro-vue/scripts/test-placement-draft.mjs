import assert from 'node:assert/strict'
import { usePlacementDraft } from '../src/l12/game/board/placementDraft.ts'

const ids = ['a', 'b', 'c']
let cases = 0
for (let mask = 0; mask < 8; mask++) for (const first of ids) for (const second of ids) {
  const focus = []
  let locked = false
  const draft = usePlacementDraft(id => focus.push(id), () => locked)
  const top = ids.filter((_, i) => mask & (1 << i)), bottom = ids.filter(id => !top.includes(id))
  ids.forEach(id => draft.assignPlacement(top.includes(id) ? 'top' : 'bottom', id))
  draft.placementSelected.value = null
  draft.selectSplitSwap(first)
  draft.selectSplitSwap(second)
  const swap = id => id === first ? second : id === second ? first : id
  assert.deepEqual(draft.placementTop.value, top.map(swap))
  assert.deepEqual(draft.placementBottom.value, bottom.map(swap))
  assert.deepEqual(focus, [first, second])
  assert.equal(draft.placementSelected.value, null)
  draft.returnToUnassigned(first)
  draft.draggedChoice.value = first
  draft.dropPlacement('top', second)
  assert.deepEqual([...draft.placementTop.value, ...draft.placementBottom.value].sort(), ids)
  assert.equal(draft.draggedChoice.value, null)
  draft.placementOrder.value = [...ids]
  locked = true
  draft.reorderAll(first, second)
  draft.selectSwapChoice(first)
  assert.deepEqual(draft.placementOrder.value, ids)
  assert.deepEqual(focus, [first, second])
  locked = false
  draft.placementSelected.value = null
  draft.selectSwapChoice(first)
  draft.selectSwapChoice(second)
  assert.deepEqual(draft.placementOrder.value, ids.map(swap))
  cases++
}
console.log('Placement draft:', cases, 'split, reorder, busy and focus configurations passed')
