<script setup lang="ts">
import { handleDialogKeydown } from '../site/bugFeedbackEntry'
import { onBeforeUnmount, onMounted, ref, useId } from 'vue'

defineProps<{
  title: string
  detail: string
  accept: string
  cancel: string
  danger?: boolean
  blocking?: boolean
  disabled?: boolean
  countdown?: { text: string; remainingMs: number }
}>()
const emit = defineEmits<{ accept: []; cancel: [] }>()
const dialog = ref<HTMLDialogElement>()
const safeAction = ref<HTMLButtonElement>()
const id = useId()

// A native modal makes the whole battle inert, including teleported choices.
// The team panel can be collapsed when a surrender offer arrives.
onMounted(() => {
  dialog.value?.showModal()
  safeAction.value?.focus({ preventScroll: true })
})
onBeforeUnmount(() => dialog.value?.close())
</script>

<template>
  <Teleport to="body">
    <dialog ref="dialog" class="battle-session" :class="{ danger, 'offer-dialog': countdown }"
      :aria-labelledby="id" :aria-describedby="id+'-detail'" @keydown.stop @keydown.tab="handleDialogKeydown($event, dialog ?? null, () => emit('cancel'))" @cancel.prevent="emit('cancel')">
      <section>
        <div v-if="countdown" class="caption">队伍表决</div>
        <div v-else class="symbol" aria-hidden="true">
          <svg viewBox="0 0 48 48">
            <g v-if="blocking"><circle cx="24" cy="24" r="17"/><path d="m12 12 24 24"/></g>
            <path v-else-if="danger" d="M13 40V9m1 3q5-6 13-1t13 0v17q-6 5-13 0t-13 0M7 40h12"/>
            <path v-else d="M24 13V6H9v36h15v-7M17 24h24M31 14l10 10-10 10"/>
          </svg>
        </div>
        <h2 :id="id">{{ title }}</h2>
        <p :id="id+'-detail'">{{ detail }}</p>
        <div v-if="countdown" role="timer" class="vote" :aria-label="'投降提议剩余 '+countdown.text">
          <progress max="30000" :value="Math.min(30000, countdown.remainingMs)" aria-hidden="true" />
          {{ countdown.text }}
        </div>
        <div class="actions">
          <button type="button" class="dialog-decline" ref="safeAction" autofocus @click="emit('cancel')">{{ cancel }}</button>
          <button type="button" class="dialog-accept" :disabled="disabled" @click="emit('accept')">{{ accept }}</button>
        </div>
      </section>
    </dialog>
  </Teleport>
</template>

<style scoped>
.battle-session {
  --accent:#f2d295;
  position:fixed; inset:var(--l12-viewport-top,0px) auto auto var(--l12-viewport-left,0px);
  width:var(--l12-viewport-width,100vw);height:var(--l12-viewport-height,100dvh);
  max-height:none;max-width:none;margin:0;padding:0;border:0;transform-origin:top left;
  background:transparent;color:#f9f6ef;font:inherit;text-align:center;container-type:size;
}
.battle-session[open]{display:grid;align-items:safe center}
.battle-session::backdrop{background:linear-gradient(#01050995,#04090d75 48%,#020607a0);backdrop-filter:blur(3px)}
.battle-session.danger{--accent:#ff9288}
/* Native top-layer dialogs do not inherit the landscape host transform. */
:global(html[data-l12-rotated=true] .battle-session){transform:translateX(var(--l12-physical-width)) rotate(90deg)}
section {
  box-sizing:border-box;position:relative;width:100%;padding:clamp(14px,5cqh,48px) 5%;
  font-size:clamp(14px,min(1.25cqw,2.6cqh),22px);line-height:1.4;
  background:linear-gradient(90deg,transparent,#081116fa 20% 80%,transparent);
}
section::before,section::after {
  content:"";position:absolute;left:10%;right:10%;height:1px;top:0;
  background:linear-gradient(90deg,transparent,var(--accent),transparent)
}
section::after{top:auto;bottom:0}
.symbol{height:clamp(36px,8cqh,78px);display:grid;place-items:center;color:var(--accent);position:relative}
.symbol svg{width:auto;height:72%;stroke:currentColor;fill:none;stroke-width:1.55;position:absolute}
.symbol::before,.symbol::after{
  content:"";position:absolute;height:84%;aspect-ratio:1;border:1px solid currentColor;
  transform:rotate(45deg);opacity:.5;background:linear-gradient(140deg,#fff2,transparent)
}
.symbol::after{height:108%;opacity:.28;background:none}
h2{margin:.4em 0 .16em;font-size:clamp(23px,2em,48px);letter-spacing:.03em;font-weight:800}
p{margin:0 auto;width:fit-content;max-width:74%;color:#d7e0df;font-size:1.1em;overflow-wrap:anywhere}
.actions,.vote{display:flex;justify-content:center;align-items:center;gap:1em}
.actions{margin-top:clamp(14px,4cqh,36px)}
.actions button {
  box-sizing:border-box;display:block;width:auto;min-width:8em;min-height:clamp(44px,6.2cqh,64px);padding:.45em 1em;
  border-radius:0;background:linear-gradient(#1e2a30,#11191e);border:1px solid #708386;
  color:#f7f5ef;font:inherit;font-weight:800;cursor:pointer
}
.actions .dialog-accept{background:linear-gradient(#fbe0aa,#d8b472);color:#33220c;border-color:#fff2c5}
.danger .dialog-accept{background:linear-gradient(#873c40,#61232a);border-color:#d6857e;color:#fff2e7}
.danger .dialog-decline{background:linear-gradient(#98e8e0,#63c4c5);color:#092c31;border-color:#9feae4}
.actions button:hover{filter:brightness(1.14)}
.actions button:focus-visible{outline:2px solid white;outline-offset:4px}
.actions button:disabled{opacity:.5;cursor:default}
.caption,.vote{font-weight:bold;color:#f2d295}
.caption{letter-spacing:.12em}
.vote{font-variant-numeric:tabular-nums;margin-top:1em}
.vote progress{appearance:none;height:4px;border:0;background:#404343;width:min(38cqw,344px)}
.vote progress::-webkit-progress-bar{background:#404343}
.vote progress::-webkit-progress-value{background:#f2d295}
.vote progress::-moz-progress-bar{background:#f2d295}
.vote+.actions{margin-top:1em}
</style>
