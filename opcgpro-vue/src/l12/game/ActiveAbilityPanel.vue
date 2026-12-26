<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import CardImage from '../CardImage.vue'
import { activeAbilityCopy } from './activeAbilityCopy'
import { focusDialog } from '../site/bugFeedbackEntry'

type Entry = { id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }
const props = defineProps<{
  kind: '主宰' | '圣物' | '军团'
  cardId: string
  instanceId: string
  name: string
  imageUrl?: string
  effectText?: string
  entries: Entry[]
  blockedReason?: string
}>()
const emit = defineEmits<{ activate: [id: string]; minimize: []; close: []; inspect: [] }>()
const panel = ref<HTMLElement | null>(null)
onMounted(() => focusDialog(panel.value))

const rows = computed(() => props.entries.filter(entry => !entry.triggerOnly).map(entry => {
  const copy = activeAbilityCopy(props.cardId, entry, props.effectText)
  const reason = entry.disabledReason === '该效果本回合已经发动' ? '本回合已发动' : entry.disabledReason
  const disabled = entry.enabled === false ? reason || '当前无法发动' : props.blockedReason
  return { id: entry.id, ...copy, disabled }
}))
const sharedRule = computed(() => {
  const rule = rows.value[0]?.rule
  return rule && rows.value.every(row => row.rule === rule) ? rule : ''
})
function confirm(id: string) {
  const row = rows.value.find(row => row.id === id)
  if (row && !row.disabled) emit('activate', id)
}
// The banner is clipped from the same asset as the card on the battlefield.
const crop = computed(() => {
  if (props.cardId === 'S01-01M1') return { width: '141%', left: '16%', y: '10.5%' }
  if (props.cardId === 'S01-0105') return { width: '120%', left: '5%', y: '13%' }
  return { width: '110%', left: props.kind === '圣物' ? '-12%' : '4%', y: props.kind === '圣物' ? '31%' : '19%' }
})
function fragments(text: string) {
  return text.split(/(〈[^〈〉\n]+〉|【[^【】\n]+】|\d+\s*点非致命伤害)/g)
}
</script>

<template>
  <section ref="panel" @keydown.esc.stop.prevent="emit('minimize')" class="active-ability-panel" :class="kind === '主宰' ? 'master-dialog' : 'faction-effect-dialog'" role="dialog" aria-modal="true" :aria-label="name + ' · 主动效果'">
    <header class="ability-banner">
      <CardImage class="ability-art" :card-id="cardId" :legacy-url="imageUrl" alt="" intent="detail" eager
        fit="cover" :object-position="'50% ' + crop.y" :style="{ width: crop.width, left: crop.left }" />
      <div class="ability-title" :role="kind === '主宰' ? 'button' : undefined" :tabindex="kind === '主宰' ? 0 : undefined"
        :aria-label="kind === '主宰' ? '选择主宰卡牌' : undefined" @click="emit('inspect')" @keydown.enter.prevent="emit('inspect')" @keydown.space.prevent="emit('inspect')">
        <h2>{{ name }}<small>{{ kind }}</small></h2>
        <span v-if="sharedRule">{{ sharedRule }}</span>
      </div>
      <div class="ability-tools">
        <button type="button" :class="kind === '主宰' ? 'master-minimize' : 'faction-minimize'"
          aria-label="最小化弹框" title="最小化以查看场面" @click="emit('minimize')">−</button>
        <button type="button" :class="kind === '主宰' ? 'master-close' : 'faction-close'"
          aria-label="关闭" @click="emit('close')">×</button>
      </div>
    </header>
    <div class="ability-list" data-ui-contract="equal-option-group">
      <div v-for="row in rows" :key="row.id" class="ability-row" :class="{ unavailable: row.disabled }">
        <div class="ability-copy">
          <span v-if="row.rule && !sharedRule" class="ability-rule">{{ row.rule }}</span>
          <strong v-if="row.cost" class="ability-cost">{{ row.cost }}</strong>
          <p class="l12-effect-body l12-effect-body--compact"><span v-for="(part, i) in fragments(row.description)" :key="i"
            :class="{ keyword: i % 2 }">{{ part }}</span></p>
          <span v-if="row.disabled && row.disabled.length > 6" class="ability-reason">{{ row.disabled }}</span>
        </div>
        <button type="button" class="ability-confirm" :data-tutorial-ability="row.id" :data-tutorial-card-instance="instanceId"
          :disabled="Boolean(row.disabled)" :title="row.disabled" :aria-label="(row.disabled || '确认发动') + ' · ' + (row.cost || row.description)"
          @click="confirm(row.id)">{{ row.disabled ? (row.disabled.length > 6 ? '无法发动' : row.disabled) : '确认发动' }}</button>
      </div>
    </div>
  </section>
</template>

<style>
/* Both existing portals retain their layer order and the mobile restore lane. */
#l12-landscape-teleports .active-panel-host:not(.minimized) {
  display:grid;place-items:center;grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(0,1fr);
  box-sizing:border-box;padding:12px!important;background:radial-gradient(ellipse,#02070988,#020608a5);
  backdrop-filter:blur(1.6px);overflow:hidden;
}
#l12-landscape-teleports .active-panel-host.mobile-safe-overlay:not(.minimized) {
  padding:50px 10px 8px!important;
}
#l12-landscape-teleports .active-panel-host .ability-tools button {font-size:24px!important}
#l12-landscape-teleports .active-panel-host.minimized:not(.mobile-safe-overlay) {
  inset:auto max(18px,2vw) 14% auto;pointer-events:none;padding:0;
}
#l12-landscape-teleports .active-panel-host.minimized:not(.mobile-safe-overlay) button {
  display:flex;justify-content:space-between;align-items:center;gap:26px;min-width:215px;
  min-height:50px;padding:10px 16px;background:#10282b;border:1px solid #76c5bc;color:#f8f5ed;
  font-size:17px;font-weight:700;cursor:pointer;
}
#l12-landscape-teleports .active-panel-host.minimized button span {color:#8de6de;font-size:15px}
</style>

<style scoped>
#l12-landscape-teleports .active-panel-host .active-ability-panel, .active-panel-host .active-ability-panel {
  --unit:clamp(.8px, min(var(--l12-viewport-width,100vw) / 1600,var(--l12-viewport-height,100vh) / 900), 1.12px);
  box-sizing:border-box;width:min(calc(804 * var(--unit)),100%)!important;min-width:0;max-width:100%!important;height:auto!important;
  max-height:100%!important;min-height:0;overflow:hidden!important;padding:0!important;gap:0!important;align-items:stretch;position:relative;
  display:flex!important;flex-direction:column;container-type:inline-size!important;
  background:linear-gradient(146deg,#122326,#0c181b 46%,#0a1316);color:#eff4ee;
  border:1px solid #5a7776;box-shadow:0 26px 84px #000a,0 4px 10px #0007;
}
.ability-banner {
  position:relative;display:flex;align-items:center;isolation:isolate;overflow:hidden;
  flex:none;padding:2.6cqw 4cqw;box-sizing:border-box;min-height:14cqw;background:#101d20;border-bottom:1px solid #59615a;
}
.ability-banner .ability-art {position:absolute;top:0;height:100%;max-width:none;aspect-ratio:auto;z-index:-2;pointer-events:none}
.ability-art :deep(img) {width:100%;height:100%}
.ability-banner::after {
  position:absolute;inset:0;z-index:-1;content:'';
  background:linear-gradient(90deg,#0a171b,#0b191df5 16%,#0b171cd9 32%,#0b171c22 54%,#0c171b19 68%,#0b171bf5 95%),linear-gradient(0deg,#0c161971,transparent 38%);
}
.ability-title[role=button]{cursor:pointer}
.ability-title {max-width:calc(100% - 100px);overflow-wrap:anywhere;text-shadow:0 2px 6px #000}
.ability-title h2 {color:#fff5df;font-size:clamp(20px,4.2cqw,38px);line-height:1.25;letter-spacing:1px;margin:0}
.ability-title small {display:inline-block;vertical-align:middle;border-left:1px solid #91aeaa88;padding-left:14px;margin-left:14px;
  font-size:clamp(13px,2.1cqw,19px);font-weight:500;line-height:1.15;color:#cfdfda}
.ability-title span,.ability-rule,.ability-reason {display:block;color:#bcd6d1;margin-top:4px;font-size:clamp(13px,2cqw,18px);line-height:1.4}
.ability-tools {position:absolute;top:1.6cqw;right:2cqw;display:flex;gap:4px}
.ability-tools button {
  position:static;width:44px;height:44px;min-width:0;padding:0;border:1px solid transparent;display:grid;place-items:center;
  color:#e4eeeb;background:transparent;font-weight:400;font-size:26px;line-height:1;cursor:pointer;
}
.ability-tools button:hover,.ability-tools button:focus-visible {background:#0c191be0;border-color:#90aba6}
.ability-list {padding:0 4cqw;min-height:0;overflow:auto;overscroll-behavior:contain;scrollbar-width:thin}
.ability-row {display:grid;grid-template-columns:minmax(0,1fr) clamp(104px,16cqw,144px);align-items:center;gap:4cqw;padding:3.1cqw 0}
.ability-row+.ability-row {border-top:1px solid #90acaa48}
.ability-cost {display:flex;align-items:center;gap:10px;color:#f3cc87;line-height:1.4;font-size:clamp(15px,2.3cqw,20px);overflow-wrap:anywhere}
.ability-cost::before {content:'';background:currentColor;outline:1px solid #d5bb7d80;outline-offset:2px;width:7px;height:7px;flex:none;transform:rotate(45deg);margin:0 4px}
.ability-copy p {--l12-effect-copy:clamp(16px,2.6cqw,23px);margin:0;color:#f3f4f0;font-weight:400;text-wrap:pretty}
.ability-cost+p,.ability-rule+p {margin-top:1cqw}
.keyword {color:#85e0d9;font-weight:650}
.ability-reason {color:#efc993}
.ability-confirm {
  min-height:max(44px,6.5cqw);padding:6px;background:linear-gradient(#22575a,#173f42);border:1px solid #69c3be;
  font-size:clamp(15px,2.35cqw,20px);color:#ecfffb;font-weight:700;cursor:pointer;line-height:1.35;
}
.ability-confirm:not(:disabled):hover,.ability-confirm:focus-visible {background:linear-gradient(#327d80,#185657);border-color:#9eede6}
.active-ability-panel .ability-confirm:disabled {opacity:1;padding-inline:3px;font-size:clamp(14px,2.2cqw,18px);color:#b7c2c0;background:#182225;border-color:#435251;cursor:default}
.unavailable .ability-cost {color:#b3ac98}
.unavailable :is(p,.keyword) {color:#a6b5b4}
@media(max-height:500px), (max-width:500px) and (orientation:portrait) {
  .ability-banner {min-height:64px;padding:8px 3cqw}
  .ability-title h2 {font-size:21px}
  .ability-row {padding:10px 0;gap:2.5cqw}
  .ability-list {padding:0 3cqw}
  .ability-copy p {--l12-effect-copy:14px}
}
@container (max-width:460px) {
  .ability-banner {min-height:78px;padding-block:12px}
  .ability-title h2 {font-size:19px}
  .ability-title small {padding-left:7px;margin-left:7px}
  .ability-tools {top:5px;right:5px;gap:0}
  .ability-row {grid-template-columns:1fr;gap:12px;padding:16px 0}
  .ability-confirm {justify-self:stretch}
}
</style>
