<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import type { GameState, RankedClockView } from '../types'

const props = defineProps<{
  playerIndex: number
  side: 'my' | 'opponent'
  active: boolean
  teamTurn?: boolean
  phase: GameState['phase']
  rankedClock?: RankedClockView | null
}>()

const nowMs = ref(Date.now())
let timer: ReturnType<typeof setInterval> | null = null
onMounted(() => { timer = window.setInterval(() => { nowMs.value = Date.now() }, 250) })
onBeforeUnmount(() => { if (timer !== null) window.clearInterval(timer) })

const clock = computed(() => {
  const snapshot = props.rankedClock
  const player = snapshot?.players.find(entry => entry.playerIndex === props.playerIndex)
  if (!snapshot || !player) return null
  const elapsed = Math.max(0, nowMs.value - snapshot.receivedAtMs)
  const preparation = ['Initiative', 'DisasterPreparation', 'Mulligan'].includes(props.phase)
  const timedPreparation = preparation && snapshot.operationLimitMs > 0
  const normalTicking = !preparation && player.connected && player.acting ? elapsed : 0
  const operationTicking = player.acting && (timedPreparation || (!preparation && player.connected)) ? elapsed : 0
  return {
    total: Math.max(0, player.totalRemainingMs - normalTicking),
    operation: Math.max(0, player.operationRemainingMs - operationTicking),
    reconnect: player.reconnectRemainingMs == null ? null : Math.max(0, player.reconnectRemainingMs - elapsed),
    connected: player.connected,
    acting: player.acting,
    preparation,
    timedPreparation,
  }
})
const clockStatus = computed(() => {
  if (!clock.value && props.teamTurn && props.active) return '队伍回合'
  if (!clock.value) return props.active ? '回合玩家' : '等待回合'
  const actor = props.side === 'my' ? '我方' : '对方'
  return clock.value.acting
    ? `${actor}${clock.value.preparation ? '准备中' : '行动中'}`
    : `${actor}等待${clock.value.preparation ? '准备' : '行动'}`
})

function formatClock(value: number) {
  const seconds = Math.max(0, Math.ceil(value / 1000))
  return `${Math.floor(seconds / 60).toString().padStart(2, '0')}:${(seconds % 60).toString().padStart(2, '0')}`
}
// A passive notice in the log can read this seat's current operation time
// without another timer or a per-second update of the entire board.
function operationFor(seat: number) {
  const snapshot = props.rankedClock
  const view = clock.value
  if (seat !== props.playerIndex || !snapshot || snapshot.paused || snapshot.operationLimitMs <= 0
    || !view?.acting || !view.connected || view.preparation) return
  return formatClock(view.operation)
}
defineExpose({ operationFor })
</script>

<template>
  <section class="player-turn-clock" :class="[`side-${side}`, { active: clock?.acting ?? active, disconnected: clock && !clock.connected, 'untimed-clock': !clock }]"
    data-ui-contract="persistent-player-turn-clock" :data-player-index="playerIndex">
    <strong>{{ clockStatus }}</strong>
    <template v-if="clock">
      <span v-if="!clock.preparation || clock.connected"><small>总时<i>剩余</i></small><b>{{ formatClock(clock.total) }}</b></span>
      <span v-if="clock.timedPreparation && clock.acting"><small>准备<i>剩余</i></small><b>{{ formatClock(clock.operation) }}</b></span>
      <span v-else-if="clock.preparation"><small>准备</small><b>{{ clock.acting ? '处理中' : '等待' }}</b></span>
      <span v-if="clock.preparation && !clock.connected"><small>重连<i>剩余</i></small><b>{{ formatClock(clock.reconnect ?? 0) }}</b></span>
      <span v-if="!clock.preparation && clock.connected"><small>本次<i>剩余</i></small><b>{{ formatClock(clock.operation) }}</b></span>
      <span v-if="!clock.preparation && !clock.connected"><small>重连<i>剩余</i></small><b>{{ formatClock(clock.reconnect ?? 0) }}</b></span>
    </template>
  </section>
</template>

<style scoped>
.player-turn-clock small i{font-style:normal}
.player-turn-clock{box-sizing:border-box;display:grid;width:196px;min-height:96px;grid-template-columns:repeat(2,minmax(0,1fr));align-content:center;gap:5px 8px;padding:7px 8px;border:1px solid #505b5f;background:rgba(5,9,11,.94);box-shadow:0 7px 18px rgba(0,0,0,.72);color:#aeb6b7;pointer-events:none}
.player-turn-clock strong{display:block;grid-column:1/-1;padding:3px 5px;border:1px solid #4c5558;color:#8d9697;font-size:var(--l12-board-copy,13px);letter-spacing:.04em;text-align:center;white-space:nowrap}
.player-turn-clock span{display:grid;min-width:0;justify-items:center;gap:1px;text-align:center}
.player-turn-clock small{color:#879092;font-size:var(--l12-board-copy,13px);font-weight:900;white-space:nowrap}
.player-turn-clock b{color:#f2eee2;font-family:monospace;font-size:var(--l12-board-copy,13px);font-weight:900;letter-spacing:.02em;white-space:nowrap}
.player-turn-clock.active{border-color:#d5b65f;box-shadow:0 0 12px rgba(213,182,95,.3),0 7px 18px rgba(0,0,0,.72)}
.player-turn-clock.active strong,.player-turn-clock.active b{border-color:#d5b65f;color:#f1d77e}
.player-turn-clock.side-opponent.active{border-color:#c9505a}.player-turn-clock.side-opponent.active strong,.player-turn-clock.side-opponent.active b{border-color:#c9505a;color:#f28e96}
.player-turn-clock.side-my.active{border-color:#53bdc5}.player-turn-clock.side-my.active strong,.player-turn-clock.side-my.active b{border-color:#53bdc5;color:#7adce3}
.player-turn-clock.disconnected{border-color:#9b3e49;background:rgba(38,10,14,.95)}.player-turn-clock.disconnected b{color:#f1959e}
.player-turn-clock.untimed-clock{width:130px;min-height:0;padding:5px}.player-turn-clock.untimed-clock strong{grid-column:1/-1}
</style>
