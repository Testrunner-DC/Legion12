<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { platformState } from '../platform'

const dialog = ref<HTMLDialogElement>()
const target = ref<{ name: string; published: boolean; detail: string }>()
let resolveDecision: ((confirmed: boolean) => void) | undefined

// Only an explicit press on the destructive action can authorize a deletion.
// Native modality keeps the page inert and restores focus to the opener.
function finish(confirmed = false) {
  const resolve = resolveDecision
  resolveDecision = undefined
  if (dialog.value?.open) dialog.value.close()
  target.value = undefined
  resolve?.(confirmed)
}
function ask(name: string, published: boolean, detail: string): Promise<boolean> {
  if (resolveDecision || !dialog.value?.isConnected) return Promise.resolve(false)
  target.value = { name, published, detail }
  return new Promise(resolve => {
    resolveDecision = resolve
    void nextTick(() => {
      if (resolveDecision !== resolve) return
      if (!dialog.value?.isConnected) return finish()
      try { dialog.value.showModal() } catch { finish() }
    })
  })
}
onBeforeUnmount(() => finish())
const route = useRoute()
watch([() => route.fullPath, () => platformState.token, () => platformState.account?.id],
  () => finish(), { flush: 'sync' })
defineExpose({ ask })
</script>

<template>
  <dialog ref="dialog" class="deck-delete-dialog" role="alertdialog" aria-modal="true"
    aria-labelledby="deck-delete-heading" aria-describedby="deck-delete-name deck-delete-detail"
    @cancel.prevent="finish()" @close="!dialog?.open && finish()">
    <template v-if="target">
      <header>
        <span class="deck-delete-icon" aria-hidden="true"></span>
        <div><small>DECKS</small><h2 id="deck-delete-heading">{{ target.published ? '删除公开牌库' : '删除我的牌库' }}</h2></div>
        <button type="button" aria-label="关闭" @click="finish()">×</button>
      </header>
      <p id="deck-delete-name">确定删除{{ target.published ? '公开牌库' : '牌库' }}<b>《{{ target.name }}》</b>？</p>
      <p id="deck-delete-detail">{{ target.detail }}</p>
      <footer>
        <button type="button" autofocus @click="finish()">取消</button>
        <button type="button" class="danger" @click="finish(true)">确认删除</button>
      </footer>
    </template>
  </dialog>
</template>
