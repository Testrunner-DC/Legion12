<script setup lang="ts">
import { computed } from 'vue'
import BattleOverlayPortal from '../game/BattleOverlayPortal.vue'
import type { SoloProjection } from '../types'
import { soloObjective } from './soloChallenges'

const props = defineProps<{ result: SoloProjection; busy: boolean }>()
defineEmits<{ retry: []; exit: []; related: [id: string] }>()
const item = computed(() => soloObjective(props.result.goal)!)
const success = computed(() => props.result.status === 'achieved')
const next = computed(() => soloObjective(({ A1: 'A2', A2: 'A1', A3: 'B1', B1: 'B2', B2: 'B3', B3: 'B2' } as Record<string, string>)[item.value.id]))
const reason = computed(() => {
  if (success.value) return item.value.evidence
  if (props.result.status === 'unsaved') return '本局操作已确认，成绩保存失败。请返回题目重新挑战。'
  if (props.result.status === 'unknown') return '无法核对完整操作记录。本局未计成绩。'
  if (props.result.step === 'surrender') return '你在完成目标前结束了挑战。'
  if (props.result.step === 'response-defend') return '你选择了抵挡。这是合法的选择，但本题需要先承受这次进攻。'
  if (props.result.step === 'response-choose') return '进攻结束时没有发动暗度陈仓。只覆盖这张牌还没有发动它。'
  if (props.result.step === 'move') return '食铁兽横移后仍在后排。普通移动时请选择正前方的空格。'
  return item.value.retry
})
</script>
<template>
  <BattleOverlayPortal force>
    <div class="solo-backdrop">
      <section class="solo-result" role="region" aria-label="挑战结果" aria-live="polite">
        <header><strong>正式挑战　{{ item.id }}</strong><span v-if="result.completed != null">已达成 {{ result.completed }} / 6 题</span></header>
        <h2>{{ success ? '目标达成' : result.status === 'missed' ? '未达成目标' : '成绩未确认' }}</h2>
        <h3>{{ item.title }}</h3>
        <p>{{ reason }}</p>
        <p class="note">本题无须赢得对局。{{ !success ? item.start : '重复达成同一题只计一次。' }}</p>
        <button v-if="success && next" class="related" :disabled="busy" @click="$emit('related', next.id)">相关题目　{{ next.id }}　{{ next.title }} →</button>
        <footer>
          <button @click="$emit('exit')">返回单人挑战</button>
          <button class="again" :disabled="busy" @click="$emit('retry')">{{ item.lesson === 'response' ? '从检索开始重试' : '重新挑战' }}</button>
        </footer>
      </section>
    </div>
  </BattleOverlayPortal>
</template>
<style scoped>
:global(#l12-landscape-teleports:has(.solo-backdrop) .mobile-card-inspector-handle-global){display:none!important}
.solo-backdrop{position:fixed;inset:0;z-index:2147483647;display:grid;place-items:center;background:#030b13aa;pointer-events:auto}
.solo-result{box-sizing:border-box;width:min(460px,calc(100% - 24px));max-height:calc(var(--l12-viewport-height,100dvh) - 24px);overflow:auto;padding:20px;color:#eef3ed;background:linear-gradient(115deg,#162b34,#09141d);border:1px solid #9d8353;font:inherit;font-size:15px;line-height:1.55;overscroll-behavior:contain}
header,footer{display:flex;justify-content:space-between;gap:8px;align-items:center;flex-wrap:wrap}
header{color:#8bd7d2;font-size:14px;border-bottom:1px solid #3c565e;padding-bottom:6px}
h2{font-size:24px;color:#f3d58d;margin:10px 0 0}h3{font-size:16px;margin:2px 0}
p{margin:6px 0}.note{color:#b7cad0;font-size:14px}
button{background:#10232d;color:inherit;border:1px solid #8f7955;border-radius:0;min-height:44px;font:inherit;font-weight:700;padding:6px;cursor:pointer}
button:disabled{opacity:.6;cursor:wait}button:focus-visible{outline:2px solid #9ee9dd;outline-offset:-3px}
.related{width:100%;color:#95dfd8;border:0;text-align:left;padding-inline:0}
footer{margin-top:10px}footer button{flex:auto}.again{background:#efd18b;color:#142127}
@media(max-width:380px),(max-height:450px){.solo-result{padding:12px;font-size:14px}h2{font-size:20px;margin-top:4px}header{font-size:13px}footer{gap:5px}}
@media(max-height:390px) and (min-width:470px){.solo-result{width:min(680px,96%);padding:10px 14px}h2,h3{display:inline-block;margin:4px 9px 0 0}p,.note{margin:2px 0}footer{margin-top:4px}}
</style>
