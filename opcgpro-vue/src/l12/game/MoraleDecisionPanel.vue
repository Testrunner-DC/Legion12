<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PlayerView, Prompt } from '../types'
import { getFactionPresentation } from '../factionPresentation'
import './moraleTokens.css'
import { lockedIds } from './board/inlineDecision'
import { resetLockLabel, type plainMoraleDecision } from './board/moraleDecision'
import { promptChoiceText } from './board/promptCopy'

const props = defineProps<{
  decision: NonNullable<ReturnType<typeof plainMoraleDecision>>
  mobile: boolean
  player: PlayerView
  round: number
  source?: string
  title: string
  prompt: Prompt
  selected: string[]
  busy: boolean
  ready: boolean
}>()
const emit = defineEmits<{
  toggle: [id: string]
  reset: []
  confirm: []
  cancel: []
  skip: []
  minimize: []
}>()
const pinned = computed(() => lockedIds(props.prompt))
const resettable = computed(() => props.selected.some(id => !pinned.value.includes(id)))
const alternate = computed(() => {
  const id = props.decision.alternate
  return id && promptChoiceText(props.prompt, id, id === 'skip' ? '不发动' : props.prompt.data?.cancel ?? '取消打出')
})
// Only show edge hints when there are actually more choices off screen.
const track = ref<HTMLElement>()
const before = ref(false)
const after = ref(false)
function updateEdges() {
  const el = track.value
  before.value = !!el && el.scrollLeft > 1
  after.value = !!el && el.scrollLeft + el.clientWidth < el.scrollWidth - 1
}
watch([track, () => props.decision.choices.length], ([el], _, cleanup) => {
  updateEdges()
  if (!el || typeof ResizeObserver === 'undefined') return
  const observer = new ResizeObserver(updateEdges)
  observer.observe(el)
  cleanup(() => observer.disconnect())
}, { flush: 'post' })
const choices = computed(() => props.decision.choices.map((card, index) => {
  const lock = resetLockLabel(card, props.round)
  const fixed = pinned.value.includes(card.instanceId)
  const label = [card.tapped ? '休整士气' : '活跃士气', index + 1, lock, fixed ? '必选' : ''].filter(Boolean).join(' · ')
  return { id:card.instanceId, label, lock, fixed, rested:card.tapped }
}))
</script>

<template>
  <section class="morale-decision-panel" :class="{ 'morale-strip':mobile, 'morale-record':!mobile }"
    data-tutorial-anchor="payment-panel" :data-tutorial-prompt-id="prompt.promptId"
    :aria-label="title" @keydown.esc.stop.prevent="emit('minimize')">
    <div class="morale-layout" :class="{ before, after, returning:decision.returning }">
      <div class="heading">
        <span v-if="source" :title="source">{{ source }}<template v-if="source === player.master.masterName"> · 主宰</template></span>
        <strong>{{ title }}</strong>
      </div>
      <div v-if="mobile" ref="track" class="choices" :style="{ '--resource-tint': getFactionPresentation(player.faction).color }" role="group" aria-label="可选士气" @scroll.passive="updateEdges">
        <button v-for="choice in choices" :key="choice.id" type="button"
          :class="{ chosen:selected.includes(choice.id), rested:choice.rested }"
          :data-tutorial-payment-resource="choice.id" :aria-pressed="selected.includes(choice.id)"
          :disabled="busy || choice.fixed" :title="choice.label" :aria-label="choice.label" @click="emit('toggle',choice.id)">
          <em class="morale-token morale" :class="{ spent: choice.rested }" aria-hidden="true"></em>
          <span v-if="choice.rested" class="rest">休</span>
          <span v-if="choice.lock" class="lock" aria-hidden="true"></span>
          <span v-if="choice.fixed" class="fixed">必</span>
        </button>
      </div>
      <div class="progress" role="status">
        <span>已选 <b>{{ selected.length }} / {{ prompt.maxChoose }}</b></span>
        <span v-if="decision.remaining !== undefined">将剩 {{ decision.remaining }} 张</span>
      </div>
      <div class="actions">
        <button v-if="alternate" class="alternate" type="button" :disabled="busy"
          @click="decision.alternate === 'skip' ? emit('skip') : emit('cancel')">{{ alternate }}</button>
        <button type="button" :disabled="busy || !resettable" @click="emit('reset')">重选</button>
        <button type="button" class="primary" data-tutorial-action="confirm-payment" :disabled="!ready"
          @click="emit('confirm')">{{ decision.returning ? '确认返还' : '确认支付' }}</button>
      </div>
      <button type="button" class="fold" aria-label="最小化" title="最小化以查看场面" @click="emit('minimize')">−</button>
    </div>
  </section>
</template>

<style scoped>
.morale-decision-panel {
  container-type:inline-size;box-sizing:border-box;min-width:0;min-height:0;pointer-events:auto;
  border:1px solid #578384;border-top:2px solid #7dddd5;color:#f4f3ec;
  background:linear-gradient(115deg,#162d30,#0a1519 80%);font-size:14px;line-height:1.35;
}
.morale-record {position:fixed;z-index:3101;overflow:auto;box-shadow:0 8px 32px #000b}
.morale-layout {position:relative;display:grid;align-items:center;gap:12px;padding:12px}
.heading {min-width:0;font-weight:700;overflow-wrap:anywhere}
.heading span {display:block;color:#85dfda;font-size:14px;margin-bottom:5px}
.heading strong {display:block;font-size:clamp(16px,10cqw,21px)}
.progress {display:flex;gap:4px;justify-content:space-between;flex-wrap:wrap;align-items:center;font-variant-numeric:tabular-nums}
.progress b {color:#efc780}
.progress span+span {color:#c9d6d3;font-size:13px}
.actions {display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:6px}
.morale-layout button {
  box-sizing:border-box;min-width:0;min-height:40px;padding:3px;
  color:#f4f3ec;cursor:pointer;border:1px solid #547373;background:#132021;font-size:14px;line-height:1.25;font-weight:700;
}
.actions .primary {background:linear-gradient(#22575a,#173f42);border-color:#6fc6c2}
.actions .alternate {grid-column:1/-1}
.morale-layout button:disabled {cursor:default}
.actions button:disabled {color:#8da09b;border-color:#41514f;background:#142021;opacity:1}
.morale-layout button:not(:disabled):hover {background-color:#234a4a;border-color:#a3eae2}
.morale-layout button:focus-visible {outline:2px solid #fff2be;outline-offset:-3px}
.morale-layout .fold {background:transparent;border-color:transparent;width:36px;font-size:23px;font-weight:400}
.morale-record .fold {position:absolute;top:2px;right:1px}
.morale-record .heading span {padding-right:27px}
.morale-record .heading strong:only-child {padding-right:26px}
@container (max-width:170px) {
  .morale-layout {gap:7px;padding:7px}
  .actions {gap:4px}
  .actions button {font-size:13px}
}
</style>

<style scoped>
/* Share the existing hand track even when the logical canvas is rotated. */
.morale-strip {position:relative;min-height:64px;grid-column:1;grid-row:-2/-1;z-index:48;align-self:stretch;width:100%}
.morale-strip .morale-layout {
  grid-template-columns: minmax(100px,19%) minmax(0,1fr) auto 36px;
  grid-template-rows: minmax(16px,1fr) 42px;height:100%;box-sizing:border-box;padding:0 3px 1px 10px;
  gap:0 5px;grid-template-areas:"name tokens status fold" "name tokens buttons fold";
}
.morale-strip .heading {grid-area:name}
.morale-strip .heading span {white-space:nowrap;overflow:hidden;text-overflow:ellipsis;font-size:13px;margin-bottom:2px}
.morale-strip .heading strong {font-size:clamp(14px,2.55cqw,18px)}
.morale-strip .progress {grid-area:status;column-gap:12px;line-height:1.1;font-size:13px}
.morale-strip .actions {grid-area:buttons;display:flex;gap:4px}
.morale-strip .actions button {flex:1 1 0;padding:1px;font-size:13px;white-space:normal;overflow-wrap:anywhere}
.morale-strip .fold {grid-area:fold;height:80%;border-left:1px solid #88aaa438}
.choices {
  grid-area:tokens;display:flex;align-items:center;justify-content:safe center;min-width:0;gap:8px;
  height:100%;overflow:auto hidden;overscroll-behavior:contain;scrollbar-width:thin;scrollbar-color:#77aaa5 #102025;
  padding:0 6px;scroll-snap-type:x proximity;touch-action:pan-x;
}
.morale-layout.before::before,.morale-layout.after::after {
  grid-area:tokens;align-self:stretch;display:grid;z-index:1;place-items:center;
  color:#c6faf4;font:700 19px/1 sans-serif;pointer-events:none;width:13px;
}
.morale-layout.before::before {content:'‹';justify-self:start;background:linear-gradient(90deg,#112629 55%,transparent)}
.morale-layout.after::after {content:'›';justify-self:end;background:linear-gradient(-90deg,#112629 55%,transparent)}
.choices button {
  flex:none;scroll-snap-align:start;scroll-margin-inline:6px;position:relative;display:grid;place-items:center;
  width:44px;height:44px;border-radius:50%;border-color:#8fdccf;background:radial-gradient(#236749,#102a2a);
}
.choices .morale-token {width:29px;height:29px}
.choices button.rested {background:#263136}
.choices button.chosen {background:radial-gradient(#806038,#322610);border-color:#ffe5a9;box-shadow:0 0 0 1px #22190b,0 0 0 2px #d9b171}
.choices .chosen::after,.choices button span {position:absolute;display:grid;place-items:center;font-size:12px;line-height:16px;color:#fff;background:#162025}
.choices .chosen::after {content:'✓';bottom:-3px;right:-4px;font-size:14px;background:#f6cd83;color:#131c19;width:16px;border-radius:50%}
.rest {bottom:-2px;left:-3px;width:16px}
.fixed {top:-2px;left:-3px;width:16px}
.choices button .lock {top:2px;right:-2px;width:12px;height:10px;border:1px solid #eee}
.lock::before {content:'';position:absolute;bottom:100%;width:7px;height:6px;border:1px solid white;border-radius:5px 5px 0 0}
@container (max-width:540px) {
  .morale-strip .morale-layout {
    grid-template-columns:minmax(0,1fr) auto 32px;grid-template-rows:18px minmax(0,1fr);
    grid-template-areas:"name status fold" "tokens buttons fold";gap:0 5px;padding:0 1px 0 5px;
  }
  .morale-strip .heading {
    grid-column:1/3;display:flex;align-items:center;gap:6px;padding-right:70px;
  }
  .morale-strip .returning .heading {padding-right:132px}
  .morale-strip .heading strong {font-size:13px;white-space:nowrap}
  .morale-strip .heading span {font-size:12px;margin:0}
  .morale-strip .progress {column-gap:8px;justify-self:end}
  .morale-strip .fold {width:32px}
  .choices {scrollbar-width:none;gap:8px}
  .choices button {width:40px;height:40px}
  .choices .chosen::after,.choices button .rest {bottom:0}
  .choices button .lock {top:5px}
}
@container (max-width:280px) {
  .morale-strip .returning .heading span {position:absolute;clip-path:inset(50%);width:1px;height:1px}
}
</style>
