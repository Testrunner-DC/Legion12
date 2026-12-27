<script setup lang="ts">
import { computed, ref } from 'vue'
import type { Prompt } from '../types'
import type { ResponseDecision } from './board/responseDecision'
import CardImage from '../CardImage.vue'

const props = defineProps<{ model?: ResponseDecision; passOnly?: { name?:string; timing:string }; timer?:string; prompt: Prompt; mobile: boolean; folded: boolean; busy: boolean }>()
const emit = defineEmits<{ pick:[id:string]; submit:[id:string]; fold:[]; restore:[]; inspect:[] }>()
const details = ref(false)
const current = computed(() => props.model?.layers.find(row => row.id === props.model?.choice))
const question = computed(() => {
  if (!props.model) return ''
  const { targeting, layers } = props.model
  if (targeting) return '选择响应对象'
  if (layers.length > 1) return '是否响应？'
  const timing = layers[0].timing
  return '响应' + (timing.endsWith('时') || timing.endsWith('后') ? '当前效果' : timing) + '？'
})
const declaration = computed(() => current.value ? props.prompt.data[current.value.id]
  : props.prompt.presentation?.situation || props.prompt.text)
</script>

<template>
  <section class="counter-dock" :class="{ compact: mobile, folded, passing: !!passOnly }" aria-label="响应操作"
    :data-tutorial-prompt-id="prompt.promptId" :data-tutorial-prompt-kind="prompt.kind">
    <button v-if="folded" type="button" class="counter-restore" @click="emit('restore')">展开响应<span v-if="timer" role="timer"> · {{ timer }}</span></button>
    <template v-else-if="passOnly">
      <header>
        <button type="button" :aria-expanded="details" aria-label="查看响应详情" @click="details = !details">{{ details ? '‹ 返回' : passOnly.timing + ' ›' }}</button>
        <button type="button" class="counter-fold" aria-label="最小化" @click="emit('fold')">−</button>
      </header>
      <div v-if="details" class="counter-list declaration l12-effect-body" tabindex="0">{{ declaration }}</div>
      <b v-else-if="passOnly.name" class="pass-source">{{ passOnly.name }}</b>
      <footer>
        <button type="button" class="counter-confirm" :disabled="busy" data-tutorial-choice="pass"
          @click="emit('submit','pass')">不响应<span v-if="timer" role="timer"> · {{ timer }}</span></button>
      </footer>
    </template>
    <template v-else-if="model">
      <header>
        <button type="button" :aria-label="details ? '返回响应顺序' : '查看响应详情'" :aria-expanded="details" @click="details = !details">{{ details ? '‹ 返回' : mobile ? '详情 ›' : '响应顺序 ›' }}</button>
        <button type="button" class="counter-fold" @click="emit('fold')">最小化</button>
      </header>
      <div class="counter-list" :key="String(details)" tabindex="0" aria-label="响应顺序与详情">
        <div v-if="details" class="declaration l12-effect-body">{{ declaration }}</div>
        <template v-else>
          <div v-if="!mobile && !model.targeting && model.cards.length === 1" class="layer pending">
            <CardImage :card-id="model.card.cardId" :alt="model.card.name" :legacy-url="model.card.imageUrl" intent="thumb" eager />
            <div><b>{{ model.card.name }}</b><small>我方 · 待发动</small></div>
          </div>
          <component :is="model.targeting ? 'button' : 'div'" v-for="item in model.layers" :key="item.id"
            class="layer" :type="model.targeting ? 'button' : undefined"
            :aria-pressed="model.targeting ? item.id === model.choice : undefined"
            :data-tutorial-choice="model.targeting ? item.id : undefined"
            @click="model.targeting && emit('pick',item.id)">
            <CardImage v-if="!mobile && model.layers.length === 1 && item.face" :card-id="item.face.cardId"
              :legacy-url="item.face.imageUrl" :alt="item.name" intent="thumb" eager />
            <span v-if="model.layers.length > 1" class="order">{{ item.number }}</span>
            <div><b>{{ item.name }}</b><small>{{ item.side }} · {{ item.timing }}{{ item.negated ? ' · 已无效' : '' }}</small>
              <small v-if="item.targets">目标 {{ item.targets }}</small>
              <small v-if="item.cost">已支付 {{ item.cost }}</small>
            </div>
          </component>
          <button v-if="mobile && model.cards.length === 1 && !model.targeting && model.layers.length === 1"
            type="button" class="counter-preview" :aria-label="'查看' + model.card.name" @click="emit('inspect')">
            <CardImage :card-id="model.card.cardId" :legacy-url="model.card.imageUrl" :alt="model.card.name" intent="thumb" eager />
          </button>
        </template>
      </div>
      <div v-if="model.cards.length > 1" class="counter-choices">
        <button v-for="{ card, zone } in model.cards" :key="card.instanceId" type="button"
          :title="zone + ' · ' + card.name" :aria-label="zone + ' · ' + card.name"
          :aria-pressed="card.instanceId === model.choice" :data-tutorial-choice="card.instanceId"
          @click="emit('pick',card.instanceId)">
          <CardImage :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="thumb" eager />
          <span v-if="mobile" class="counter-choice-label"><small>{{ zone }}</small>{{ card.name }}</span>
        </button>
      </div>
      <div class="counter-title">
        <button v-if="mobile" type="button" class="counter-detail" @click="emit('inspect')">{{ model.card.name }} ›</button>
        <span v-else-if="model.targeting || model.cards.length > 1">{{ model.card.name }}</span>
        <strong v-if="!mobile || model.targeting">{{ question }}</strong>
      </div>
      <footer>
        <button type="button" :disabled="busy" :data-tutorial-choice="model.exit" @click="emit('submit', model.exit)">{{ model.targeting ? '重选' : '不响应' }}</button>
        <button type="button" class="counter-confirm" :disabled="busy || !model.choice"
          :data-tutorial-choice="model.cards.length === 1 && !model.targeting ? model.choice : undefined"
          data-tutorial-action="confirm-prompt" @click="model.choice && emit('submit', model.choice)">{{ model.targeting ? '确认' : '发动' }}</button>
      </footer>
    </template>
  </section>
</template>
<style scoped>
.counter-dock {
  position:relative;z-index:5;display:flex;flex-direction:column;flex:0 1 auto;
  max-height:90%;min-height:0;overflow:auto;box-sizing:border-box;
  color:#f5f2e8;background:linear-gradient(115deg,#14282d,#0b1419 75%);
  border:1px solid #447378;border-top:2px solid #73d3d2;
  font-size:var(--l12-board-copy,15px);line-height:1.35;
}
.counter-dock button {
  display:block;min-width:0;border:1px solid #50656a;border-radius:0;
  color:inherit;background:#102026;cursor:pointer;font:inherit;padding:.42em .5em;
  margin:0;white-space:normal;overflow-wrap:anywhere;line-height:1.2;
}
.counter-dock button:hover,.counter-dock button:focus-visible {border-color:#7cdddd;color:#8fe6e7}
.counter-dock button:disabled {opacity:.45;cursor:default}
.counter-dock header,.counter-dock footer {display:flex;flex:none;align-items:stretch;justify-content:space-between;gap:.3em}
.counter-dock header {border-bottom:1px solid #315055}
.counter-dock header button,.counter-title button {color:#f1ce8e;background:none;border:0;padding:.55em .35em;white-space:nowrap}
.counter-dock header:has(button + button) button {flex:1;min-width:0}
.counter-dock header .counter-fold {color:#bcced1}
.counter-list,.counter-choices {overflow:auto;overscroll-behavior:contain;min-height:4em;scrollbar-width:thin}
.counter-list {max-height:17em}
.counter-dock .layer {
  display:flex;align-items:center;width:100%;box-sizing:border-box;gap:.65em;
  text-align:left;padding:.5em .65em;border:0;border-bottom:1px solid #2c4046;
}
.layer b {overflow-wrap:anywhere}
.layer small {display:block;font-size:.92em;color:#c1d2d5;overflow-wrap:anywhere}
.layer :deep(.l12-card-image) {display:block;width:2.7em;aspect-ratio:5/7;flex:none}
.layer :deep(img) {width:100%;height:100%;object-fit:contain}
.pending b,.counter-title span,.counter-title .counter-detail {color:#80d9d9}
.order {color:#edcf91;font-weight:bold}
.counter-choices {display:flex;gap:4px;flex:none;height:4em;padding:3px}
.counter-dock button[aria-pressed=true] {color:#ffda91;background:#463820;box-shadow:inset 0 0 0 1px #d7ad65}
.declaration {white-space:pre-line;font-size:.96em;padding:.6em;overflow-wrap:anywhere}
.counter-title {padding:.65em;flex:none}
.counter-title strong {display:block;font-size:1.25em}
.counter-dock footer {padding:0 .55em .6em}
.counter-dock footer button {flex:1;min-height:42px;padding:0 .12em}
.counter-dock footer .counter-confirm {background:#75d5d4;color:#091820;border-color:#96e5e5;font-weight:800}
.counter-dock.folded {flex:none}
.counter-dock.compact {height:100%;max-height:100%;font-size:13px;width:100%;flex:none}
.compact header button {font-size:12px;padding:.25em .1em;min-height:32px}
.compact .counter-list {flex:1;min-height:39px;container:response-list / size}
.counter-dock .counter-preview {display:none}
.counter-choice-label {display:none}
@container response-list (min-height:135px) {
  .counter-dock .counter-preview {display:block;margin:3px auto;width:min(63%,70cqh - 34px);aspect-ratio:5/7}
  .counter-preview :deep(.l12-card-image),.counter-preview :deep(img) {width:100%;height:100%;display:block;object-fit:contain}
}
.compact .layer {padding:2px 4px;gap:4px}
.counter-dock .counter-choices button {flex:none;padding:2px;width:3em;overflow:hidden}
.counter-choices :deep(.l12-card-image),.counter-choices :deep(img) {width:100%;height:100%;display:block;object-fit:contain}
.compact .counter-choices {height:40px;box-sizing:border-box;gap:2px;padding:1px}
.compact .counter-choices button {width:30%;font-size:12px}
.compact .counter-title {padding:0 2px}
.compact .counter-title .counter-detail {padding:0;min-height:26px;width:100%;text-align:left}
.compact .counter-title strong {font-size:1em}
.compact footer {padding:0;gap:3px}
.compact footer button,.compact .counter-restore {min-height:40px}
.compact.folded,.compact.passing {height:auto}
.counter-dock.passing .counter-fold {min-width:34px;min-height:34px}
.passing .pass-source {padding:.48em .6em;overflow-wrap:anywhere}
.passing .counter-list {container-type:normal;max-height:14em;overflow:auto;white-space:pre-line;overflow-wrap:anywhere}
.passing footer {padding:.32em}
.passing .counter-confirm {font-weight:800}
</style>
