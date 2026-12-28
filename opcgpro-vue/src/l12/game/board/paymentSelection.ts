import { computed, type Ref } from 'vue'
import type { Prompt } from '../../types'
import { lockedIds, selectionReady } from './inlineDecision'

// The board owns the two drafts and the command channel. A mixed payment uses
// the target draft, never a second copy of that selection.
export function usePaymentSelection(
  resourceSelectionPrompt: Readonly<Ref<Prompt | null>>,
  boardTargetPrompt: Readonly<Ref<Prompt | null>>,
  paymentResourceIds: Ref<string[]>,
  boardTargetIds: Ref<string[]>,
  locked: () => boolean,
  continuePrompt: (prompt: Prompt, payload: { cardInstanceIds: string[] }) => void,
) {
  const mobilePaymentPrompt = computed(() => resourceSelectionPrompt.value
    ?? (boardTargetPrompt.value?.data?.choiceMode === 'mixed-board-payment' ? boardTargetPrompt.value : null))
  const mixedBoardPayment = computed(() => mobilePaymentPrompt.value?.data?.choiceMode === 'mixed-board-payment')
  const selectedPaymentIds = computed(() => mixedBoardPayment.value ? boardTargetIds.value : paymentResourceIds.value)
  const paymentChoiceIds = computed(() => mobilePaymentPrompt.value
    ?.validChoices.filter(id => id !== 'skip' && id !== 'cancel') ?? [])
  function togglePaymentResource(instanceId: string) {
    const prompt = mobilePaymentPrompt.value
    if (locked() || !prompt || !paymentChoiceIds.value.includes(instanceId)) return
    const selected = selectedPaymentIds.value
    if (lockedIds(prompt).includes(instanceId)) return
    const index = selected.indexOf(instanceId)
    if (index >= 0) selected.splice(index, 1)
    else if (selected.length < prompt.maxChoose) selected.push(instanceId)
  }
  function confirmResourcePayment(skip = false) {
    const prompt = resourceSelectionPrompt.value
    if (!prompt) return
    if (skip) {
      if (!prompt.validChoices.includes('skip')) return
      continuePrompt(prompt, { cardInstanceIds: ['skip'] })
      return
    }
    if (locked() || !selectionReady(prompt, paymentResourceIds.value)) return
    continuePrompt(prompt, { cardInstanceIds: [...paymentResourceIds.value] })
  }
  function cancelResourcePayment() {
    const prompt = resourceSelectionPrompt.value
    if (!prompt?.validChoices.includes('cancel')) return
    continuePrompt(prompt, { cardInstanceIds: ['cancel'] })
  }
  return { mobilePaymentPrompt, mixedBoardPayment, selectedPaymentIds, paymentChoiceIds,
    togglePaymentResource, confirmResourcePayment, cancelResourcePayment }
}
