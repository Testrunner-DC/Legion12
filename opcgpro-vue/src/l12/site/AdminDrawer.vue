<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { onBeforeRouteLeave, onBeforeRouteUpdate } from 'vue-router'
const props = defineProps<{ title: string; index?: number; count?: number; dirty?: boolean; busy?: boolean }>()
const emit = defineEmits<{ close: []; step: [index: number] }>()
const panel = ref<HTMLDialogElement>()
const opener = document.activeElement
const pending = ref(false)
const stay = ref<HTMLButtonElement>()
let prior: Element | null
let decide: ((ok: boolean) => void) | undefined
function resolve(ok: boolean) {
  if (!decide) return
  decide(ok)
  decide = undefined
  pending.value = false
  const target = prior
  void nextTick(() => {
    if (!panel.value?.open) return
    if (target instanceof HTMLElement && target.isConnected && !target.matches(':disabled')) target.focus({ preventScroll: true })
    else panel.value.querySelector<HTMLButtonElement>('button[autofocus]')?.focus()
  })
}
function mayLeave() {
  if (props.busy || pending.value) return false
  if (!props.dirty) return true
  prior = document.activeElement
  pending.value = true
  void nextTick(() => stay.value?.focus())
  return new Promise<boolean>(done => { decide = done })
}
async function request(delta = 0) {
  if (pending.value) { resolve(false); return }
  const next = (props.index ?? -1) + delta
  if (delta && (next < 0 || next >= (props.count ?? 0))) return
  if (!await mayLeave() || !panel.value?.open || props.busy) return
  if (delta) emit('step', next)
  else emit('close')
}
function warn(event: BeforeUnloadEvent) {
  if (props.dirty || props.busy) { event.preventDefault(); event.returnValue = true }
}
onBeforeRouteLeave(mayLeave)
onBeforeRouteUpdate(mayLeave)
watch(() => props.index, () => { if (panel.value) panel.value.scrollTop = 0 }, { flush: 'post' })
onMounted(() => {
  panel.value?.showModal()
  window.addEventListener('beforeunload', warn)
})
onBeforeUnmount(() => {
  window.removeEventListener('beforeunload', warn)
  resolve(false)
  panel.value?.close()
  if (opener instanceof HTMLElement && opener.isConnected) opener.focus({ preventScroll: true })
})
</script>

<template>
  <dialog ref="panel" :aria-label="title" @click.self="request()" @cancel.prevent="request()">
    <section>
      <header>
        <div v-if="pending" role="alert">
          <strong>有未保存的更改</strong>
          <button ref="stay" type="button" @click="resolve(false)">继续编辑</button>
          <button type="button" @click="resolve(true)">放弃更改</button>
        </div>
        <template v-else>
          <strong>{{ title }}</strong>
          <nav v-if="index != null && count && index >= 0" aria-label="当前页记录">
            <button type="button" :disabled="busy || index === 0" @click="request(-1)">上一条</button>
            <span aria-live="polite">{{ index + 1 }} / {{ count }}</span>
            <button type="button" :disabled="busy || index >= count - 1" @click="request(1)">下一条</button>
          </nav>
          <button type="button" autofocus :disabled="busy" @click="request()">关闭</button>
        </template>
      </header>
      <div :inert="pending"><slot/></div>
    </section>
  </dialog>
</template>

<style scoped>
dialog{position:fixed;inset:0 0 0 auto;margin:0;padding:0;box-sizing:border-box;width:min(520px,100%);max-width:100%;height:100dvh;max-height:100dvh;border:0;border-left:1px solid #46545d;background:#101a23;color:#ebeff1;overflow-wrap:anywhere;overscroll-behavior:contain}
dialog::backdrop{background:#03080db5}
section{padding:0 18px 22px;min-height:100%;box-sizing:border-box}
header{position:sticky;top:0;background:#101a23;display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;padding:14px 0;border-bottom:1px solid #35424a;z-index:1}
button{padding:8px 15px;border:1px solid #566670;background:#172832;color:#f2daa1;cursor:pointer;white-space:nowrap;font:inherit}
[role=alert]{display:flex;align-items:center;gap:8px;flex-wrap:wrap;color:#ffda89}
nav{display:flex;align-items:center;gap:6px;font-variant-numeric:tabular-nums}
nav button{padding:8px}button:disabled{opacity:.55;cursor:default}
@media(max-width:600px){dialog{width:100%;border:0}section{padding-inline:12px}nav{order:3;flex-basis:100%;justify-content:space-between}}
</style>
