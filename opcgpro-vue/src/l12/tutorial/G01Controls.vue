<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watchEffect } from 'vue'
import type { ActiveTutorialState, GameState } from '../types'
import { gameAction, l12State } from '../net'
import { checkpointName, nextCommand } from './g01Plan'
import { pauseRun } from './g01Session'
import { canRun } from './g01Start'
import { sampleLog, toggleLog, useSampleLog } from './g03Sample'
import { limit } from './g03Log'

const props = defineProps<{ game: GameState; tutorial: ActiveTutorialState; target: string; busy: boolean; presenting: boolean }>()
defineEmits<{ restart: []; exit: [] }>()
const running = ref(props.target !== 'manual')
useSampleLog(() => !running.value && !props.busy, () => props.game.matchId)
const expanded = ref(false)
const message = ref('')
const sent = new Set<string>()
const point = computed(() => checkpointName(props.tutorial.stepId))
const waiting = computed(() => props.busy || l12State.pendingAction || l12State.leavingRoom)
const destination = props.target === 'demo' ? 'completed' : props.target

function stop(reason = '') {
  running.value = false
  message.value = reason
  expanded.value = !!reason
  pauseRun()
}
onBeforeUnmount(pauseRun)
watchEffect(cleanup => {
  if (!running.value) return
  const { tutorial, game } = props
  if (!canRun() || l12State.status !== 'online' || l12State.leavingRoom
    || tutorial.connectionGeneration !== l12State.connectionGeneration || tutorial.matchId !== game.matchId)
    return stop('连接或权限已变化，演示停止')
  if (waiting.value) return
  if (tutorial.stepId === destination) return stop()
  // Match GameBoard: a reveal may wait on a prompt or defense decision.
  if (props.presenting && !game.prompts?.length && tutorial.stepId !== 'response-defend') return
  const key = tutorial.stepId + '/' + (game.prompts?.[0]?.promptId ?? '')
  const command = nextCommand(tutorial, game)
  if (!command || sent.has(key) || sent.size >= 32) return stop('步骤未推进或选项已变化，请手动操作或重开')
  const timer = setTimeout(() => {
    if (waiting.value || !running.value || l12State.game?.matchId !== game.matchId
      || l12State.tutorial?.stepId !== tutorial.stepId || l12State.status !== 'online' || !canRun())
      return stop('场面已变化，演示停止')
    sent.add(key)
    gameAction(command)
    if (!l12State.pendingAction) stop('指令未发出，请检查连接')
  }, props.target === 'demo' ? 1400 : 160)
  cleanup(() => clearTimeout(timer))
}, { flush: 'post' })
</script>

<template>
  <div v-if="running" class="shield" aria-hidden="true" />
  <aside class="runner" data-l12-tool aria-label="标准样局控制">
    <button class="toggle" :aria-expanded="expanded" @click="expanded = !expanded">
      G01 · {{ point.split(' · ')[0] || '进行中' }} {{ expanded ? '▴' : '▾' }}
    </button>
    <button v-if="running" @click="stop()">接管</button>
    <div v-if="expanded" class="detail">
      <span role="status">{{ message || (running ? '前往 ' + checkpointName(destination) : point || '手动操作') }}</span>
      <div v-if="canRun()" class="record-tools">
        <span>测试记录 · {{ sampleLog.rows.length }} 次</span>
        <button type="button" :disabled="sampleLog.rows.length >= limit" @click="toggleLog">{{ sampleLog.enabled ? '停止采集' : '启用采集' }}</button>
        <button type="button" :disabled="!sampleLog.rows.length && !sampleLog.enabled" @click="sampleLog.clear()">清空并停止</button>
      </div>
      <div>
        <button v-if="canRun()" :disabled="waiting" @click="$emit('restart')">从头重开</button>
        <button :disabled="waiting" @click="$emit('exit')">返回沙盒</button>
      </div>
    </div>
  </aside>
</template>

<style scoped>
.shield,.runner{position:fixed;z-index:2147483646;pointer-events:auto}
.shield{inset:0}
.runner{top:var(--l12-safe-top,0px);left:50%;transform:translateX(-50%);text-align:center;color:#fff;z-index:2147483647}
.runner button{min-height:36px;border:1px solid #937d50;background:#14262f;color:#ffe3a1;cursor:pointer;font-size:13px;padding:4px 10px}
.runner button:disabled{opacity:.5}
.record-tools{display:grid;grid-template-columns:1fr 1fr;gap:4px}
.record-tools span{grid-column:1/-1;color:#bcdad4}
.runner .detail button{min-height:44px}
.detail{max-height:calc(var(--l12-viewport-height,100vh) - 54px);overflow:auto;display:grid;gap:8px;background:#101f28;padding:10px;font-size:14px;min-width:190px;max-width:70vw}
</style>
