<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'
import { sideOf, opposingSeat } from '../variantAccess'
import CardImage from '../CardImage.vue'
import ResultLineup from './ResultLineup.vue'
import { masterBackdrop } from '../masterBackdrop'
import { battleScene } from '../battleScene'
import ResultReview from './ResultReview.vue'
import { audioPreferences, l12AnimationDuration } from '../audioPreferences'
import { deploymentPath } from '../deploymentBase'
import type { GameState } from '../types'

const props = defineProps<{ game: GameState; title: string; reason: string; mode: string; skipIntro?: boolean; canPractice?:boolean }>()
const emit = defineEmits<{practice:[]}>()
const reviewing = ref(false)
const reviewButton = ref<HTMLButtonElement>()
function closeReview() {
  reviewing.value = false
  void nextTick(() => reviewButton.value?.focus({preventScroll:true}))
}
const mine = computed(() => props.game.players[props.game.you])
const rival = computed(() => props.game.players[opposingSeat(props.game, props.game.you)])
const rounds = computed(() => props.game.battleReport ?? [])
const isDraw = computed(() => props.game.winner == null)
const cue = computed(() => isDraw.value ? '' : sideOf(props.game, props.game.winner!) === sideOf(props.game, props.game.you) ? 'VICTORY' : 'DEFEAT')
const duration = computed(() => {
  const seconds = props.game.battleDurationSeconds
  if (seconds == null) return null
  return Math.floor(seconds / 60) + ':' + String(seconds % 60).padStart(2, '0')
})
const view = ref<'total' | 'hp' | 'review'>('total')
const selected = ref(Math.max(0, rounds.value.length - 1))
const row = computed(() => rounds.value[selected.value])
const sides = computed(() => {
  const mine = sideOf(props.game, props.game.you)
  return [mine, 1 - mine]
})
const teamMatch = computed(() => props.game.players.length > 2 && !!props.game.variant)
const actingFirst = computed(() => props.game.variant?.variantId === 'deity'
  ? sides.value[0] === 0
  : props.game.firstPlayer >= 0 && props.game.firstPlayer < props.game.players.length
    ? sideOf(props.game, props.game.firstPlayer) === sides.value[0] : null)
const resultMode = computed(() => {
  switch (props.game.variant?.variantId) {
    case 'doubleDragon': return '双头龙 2v2'
    case 'deity': return '主神 1v2'
    default: return props.mode
  }
})
const keys = ['masterDamage','legionDamage','played'] as const
const labels = ['对主宰伤害','对军团伤害','出牌数']
const comparisons = computed(() => keys.map((key, index) => {
  const values = sides.value.map(player => view.value === 'review'
    ? row.value.sides[player][key]
    : rounds.value.reduce((sum, round) => sum + round.sides[player][key], 0))
  const greatest = Math.max(1, ...values)
  return { label: labels[index], values, widths: values.map(value => value / greatest * 100 + '%') }
}))
const hp = computed(() => rounds.value.map(round => round.sides.map(side => side.hp)))
const graphId = useId().replace(/[^a-zA-Z0-9_-]/g, '')
const points = computed(() => {
  const peak = hp.value.reduce((max, pair) => Math.max(max, ...pair), 1)
  return sides.value.map(side => hp.value.map((pair, index) =>
    [index * 500 / Math.max(1, rounds.value.length - 1), 100 - pair[side] / peak * 100]))
})
const format = (value: number) => value.toLocaleString('zh-CN')
const card = ref<HTMLElement>()
const cursor = ref<HTMLInputElement>()
function changeView(next: typeof view.value) {
  view.value = next
  if (next === 'review') nextTick(() => cursor.value?.focus())
}
function pickRound(event: MouseEvent) {
  const bounds = (event.currentTarget as HTMLElement).getBoundingClientRect()
  const fraction = document.documentElement.dataset.l12Rotated === 'true'
    ? (event.clientY - bounds.top) / bounds.height : (event.clientX - bounds.left) / bounds.width
  selected.value = Math.round(Math.min(1, Math.max(0, fraction)) * (rounds.value.length - 1))
}
const step = (offset: number) => { selected.value = Math.max(0, Math.min(rounds.value.length - 1, selected.value + offset)) }
const report = ref<HTMLElement>()
const entrance: Animation[] = []
function stop() {
  // Layout and final values are already present. Cancelling reveals them immediately.
  for (const animation of entrance.splice(0)) animation.cancel()
}
function animate(element: Element, frames: Keyframe[], delay: number, duration: number, easing = 'ease-out') {
  entrance.push(element.animate(frames, {
    delay: l12AnimationDuration(delay), duration: l12AnimationDuration(duration), easing, fill: 'backwards'
  }))
}
// Track the fixed hit surface, never the drifting picture. Offsets are already
// local to that surface, including when the game canvas is rotated.
let pointerFrame = 0
let pointerX = 0, pointerY = 0
function trackMouse(event: PointerEvent) {
  if (event.pointerType !== 'mouse' || audioPreferences.animation !== 'standard') return
  pointerX = event.offsetX
  pointerY = event.offsetY
  if (pointerFrame) return
  pointerFrame = requestAnimationFrame(() => {
    pointerFrame = 0
    const host = card.value
    if (!host || !host.clientWidth || !host.clientHeight) return
    const x = pointerX / host.clientWidth * 2 - 1
    const y = pointerY / host.clientHeight * 2 - 1
    host.style.setProperty('--aim-x', x.toFixed(3))
    host.style.setProperty('--aim-y', y.toFixed(3))
    host.dataset.tracking = ''
  })
}
function resetTilt() {
  cancelAnimationFrame(pointerFrame)
  pointerFrame = 0
  const host = card.value
  if (!host) return
  delete host.dataset.tracking
  host.style.removeProperty('--aim-x')
  host.style.removeProperty('--aim-y')
}
function resetMotion() {
  resetTilt()
  stop()
}
function flyCard(host: HTMLElement) {
  const source = document.querySelector<HTMLElement>(`.mini-master[data-card-instance-id="master-${props.game.you}"] .master-art`)
  if (!source || !source.getClientRects().length) return
  const origin = source.getBoundingClientRect(), target = host.getBoundingClientRect()
  if (!target.width || !origin.width || !origin.height) return
  const rotated = document.documentElement.dataset.l12Rotated === 'true'
  const dx = origin.left + origin.width / 2 - target.left - target.width / 2
  const dy = origin.top + origin.height / 2 - target.top - target.height / 2
  const x = rotated ? dy : dx, y = rotated ? -dx : dy
  const scale = Math.min(origin.width / target.width, origin.height / target.height)
  const pose = (a: number, b: number, size: number, tilt: number) =>
    `translate3d(${a}px,${b}px,0) scale(${size}) rotate(${tilt}deg)`
  animate(host, [
    { transform: pose(x, y, scale, 0) },
    { offset: .18, transform: pose(x * .88, y * .66, scale + (1 - scale) * .2, -3) },
    { offset: .72, transform: pose(x * .24, y * .02, .9, 1.4) },
    { transform: 'none' }
  ].map(frame => ({ ...frame, pointerEvents: 'none' })), 0, 1650, 'cubic-bezier(.36,.07,.5,1)')
}
onMounted(() => {
  window.addEventListener('blur', resetTilt)
  window.addEventListener('resize', resetMotion)
  const root = report.value
  if (!root || props.skipIntro || audioPreferences.animation === 'off') return
  if (card.value) flyCard(card.value)
  root.querySelectorAll('.roster-card').forEach((el, index) => {
    animate(el, [
      { opacity: 0, transform: 'translate(22%, 18%) rotate(12deg) scale(.74)' },
      { opacity: 1, transform: 'none' },
    ], 95 * index, 850, 'cubic-bezier(.17,.76,.23,1.09)')
  })
  const reveal = (element: Element, delay: number, duration: number, rise = 6) => animate(element, [
    { opacity: 0, visibility: 'hidden', transform: 'translateY(' + rise + 'px)' },
    { opacity: 1, visibility: 'visible', transform: 'none' }
  ], delay, duration)
  const show = (selector: string, delay: number, duration: number) =>
    root.querySelectorAll(selector).forEach(element => reveal(element, delay, duration))

  // Keep the board in view during lift-off, then lead the eye down the report.
  const backdrop = root.querySelector('.report-backdrop')
  if (backdrop) animate(backdrop, [{ opacity: 0 }, { opacity: 1 }], 0, 760)
  show('.nameset, .roster-label, .duelists', 270, 480)
  show('header, .report-head', 460, 540)
  show('.report-metrics', 920, 450)
  show('.report-key, .report-missing', 1230, 380)
  root.querySelectorAll('.report-bars > div').forEach((row, index) => {
    const delay = 1380 + 140 * index
    reveal(row, delay, 360, 3)
    row.querySelectorAll('em').forEach(bar => animate(bar, [
      { transform: 'scaleX(0)' }, { transform: 'scaleX(1)' }
    ], delay, 450))
  })
  show('footer', row.value ? 1830 : 1460, 380)
})
watch(() => audioPreferences.animation, resetMotion)
onBeforeUnmount(() => {
  window.removeEventListener('blur', resetTilt)
  window.removeEventListener('resize', resetMotion)
  resetMotion()
})
</script>

<template>
  <section ref="report" class="battle-report" :class="{ teams: teamMatch }" :data-motion="audioPreferences.animation"
    @pointerdown.capture="stop" @focusin="stop">
    <div class="report-backdrop" aria-hidden="true"
      :style="{ '--own-scene': battleScene(mine.faction), '--other-scene': battleScene(rival.faction), '--portrait': masterBackdrop(mine.master.masterId) }">
      <i class="report-portrait" /><i class="report-halo" />
    </div>
    <ResultLineup v-if="teamMatch" :game="game" />
    <div v-else ref="card" class="report-flight" aria-hidden="true"
      @pointerenter="trackMouse" @pointermove="trackMouse" @pointerleave="resetTilt" @pointercancel="resetTilt">
      <div class="report-float">
        <CardImage class="report-card" :card-id="mine.master.masterId" :legacy-url="mine.master.masterImageUrl"
          :alt="mine.master.masterName" intent="detail" eager />
        <span class="report-sheen" />
      </div>
    </div>
    <div v-if="!teamMatch" class="duelists">
      <div v-for="(player, i) in [mine, rival]" :key="player.playerIndex" :class="i ? 'opp' : 'own'">
        <span>{{ i ? '对手' : '本人' }} · {{ player.master.masterName }}</span>
        <strong :title="player.name" dir="auto" tabindex="0">{{ player.name }}</strong>
      </div>
    </div>
    <div class="report-copy" :inert="reviewing">
      <header><img :src="deploymentPath('/brand/l12-wordmark-white.png')" alt="十二军团" />
        {{ resultMode }} <span v-if="actingFirst !== null">·　我方{{ actingFirst ? '先手' : '后手' }}</span>
      </header>
      <div class="report-head">
        <h1 :class="{ long: title.length > 2 }">{{ title }}</h1>
        <div><b>{{ cue || (title === '平局' ? 'DRAW' : 'VOID') }}</b><strong tabindex="0">{{ reason }}</strong></div>
      </div>
      <dl class="report-metrics">
        <div><dt>对局回合</dt><dd>{{ game.round }}</dd></div>
        <div v-if="duration"><dt>对局时长</dt><dd>{{ duration }}</dd></div>
        <div v-else-if="teamMatch"><dt>对局人数</dt><dd>{{ game.players.length }}</dd></div>
        <div v-else><dt>剩余手牌</dt><dd>{{ mine.handCount ?? mine.hand?.length ?? '—' }} / {{ rival.handCount ?? '—' }}</dd></div>
        <div><dt>{{ teamMatch ? '队伍血量' : '终局血量' }}</dt><dd><span class="own">{{ mine.master.hp }}</span> / <span class="opp">{{ rival.master.hp }}</span></dd></div>
      </dl>
      <section v-if="row" class="report-content">
        <div class="report-key">
          <nav aria-label="战报视图">
            <button type="button" :aria-pressed="view==='total'" @click="changeView('total')">数据对比</button>
            <button type="button" :aria-pressed="view==='hp'" @click="changeView('hp')">血量走势</button>
          </nav>
          <span class="own" :title="mine.master.masterName">{{ game.variant ? '我方队伍' : mine.master.masterName + '（我）' }}</span>
          <span class="opp" :title="rival.master.masterName">{{ game.variant ? '对方队伍' : rival.master.masterName }}</span>
        </div>
        <div v-if="view!=='hp'" class="report-bars">
          <div v-for="metric in comparisons" :key="metric.label">
            <b class="own">{{ format(metric.values[0]) }}</b><i class="own"><em :style="{ width:metric.widths[0] }" /></i>
            <span>{{ metric.label }}</span>
            <i class="opp"><em :style="{ width:metric.widths[1] }" /></i><b class="opp">{{ format(metric.values[1]) }}</b>
          </div>
        </div>
        <div v-else class="report-graph">
          <svg viewBox="0 0 500 100" preserveAspectRatio="none" aria-label="双方主宰血量走势">
            <defs>
              <linearGradient v-for="(_, i) in points" :id="graphId + '-hp-' + i" :key="i" x1="0" x2="0" y1="0" y2="1">
                <stop :stop-color="i ? '#ee9688' : '#67e5dd'" stop-opacity=".27" />
                <stop offset="1" :stop-color="i ? '#ee9688' : '#67e5dd'" stop-opacity="0" />
              </linearGradient>
            </defs>
            <polygon v-for="(line, i) in points" :key="'fill' + i" :fill="'url(#' + graphId + '-hp-' + i + ')'"
              :points="'0,100 ' + line.join(' ') + ' 500,100'" />
            <template v-if="rounds.length <= 30">
              <path v-for="(point, i) in points[0]" :key="'guide' + i" :d="'M' + point[0] + ' 1v99'"
                stroke="#adbcc533" vector-effect="non-scaling-stroke" />
              <g v-for="(line, i) in points" :key="'nodes' + i" :class="i ? 'opp' : 'own'">
                <path v-for="(point, j) in line" :key="j" :d="'M' + point.join(' ') + 'h.01'"
                  stroke="currentColor" stroke-linecap="round" stroke-width="4" vector-effect="non-scaling-stroke" />
              </g>
            </template>
            <path d="M0 0H500M0 50H500M0 100H500" stroke="#64858f" stroke-dasharray="2 5" vector-effect="non-scaling-stroke" />
            <path :d="'M'+points[0][selected][0]+' 0v100'" stroke="var(--result-color)" vector-effect="non-scaling-stroke"/>
            <path v-for="(line,i) in points" :key="'point'+i" :class="i?'opp':'own'"
              :d="'M'+line[selected].join(' ')+'h.01'" stroke="currentColor" stroke-linecap="round" stroke-width="7" vector-effect="non-scaling-stroke" />
            <polyline v-for="(line,i) in points" :key="i" :points="line.join(' ')" fill="none" stroke="currentColor"
              :class="i?'opp':'own'" :stroke-dasharray="i?'5 3':undefined" stroke-width="2" vector-effect="non-scaling-stroke" />
          </svg>
          <button type="button" aria-label="在曲线上选取回合" @click="pickRound" />
        </div>
        <div v-if="view!=='total'" class="report-round" :class="{ reviewing: view==='review' }">
          <button type="button" aria-label="上一回合" :disabled="!selected" @click="step(-1)">‹</button>
          <strong>第 {{ row.round }} 回合</strong>
          <input v-if="rounds.length > 1" ref="cursor" v-model.number="selected" aria-label="复盘回合" type="range" min="0" :max="rounds.length-1" :aria-valuetext="'第 '+row.round+' 回合'" />
          <span v-for="(side,i) in sides" :key="side" :class="i?'opp':'own'">{{ row.sides[side].hp }} 血<span v-if="view==='review'"> · {{ row.sides[side].legions }} 军团</span></span>
          <button type="button" aria-label="下一回合" :disabled="selected===rounds.length-1" @click="step(1)">›</button>
        </div>
      </section>
      <div v-else class="report-missing">本局未记录逐回合数据</div>
      <footer>
        <slot name="rank" />
        <div class="report-actions">
          <button type="button" ref="reviewButton" @click="reviewing=true">操作回顾</button>
          <button v-if="row" type="button" class="review" @click="changeView(view==='review'?'total':'review')">{{ view==='review'?'返回总览':'回合复盘' }}</button>
          <slot />
        </div>
      </footer>
    </div>
    <ResultReview v-if="reviewing" :style="{ '--review-scene': battleScene(mine.faction) }" :game="game" :reason="reason" :practice="!!canPractice"
      @close="closeReview" @practice="emit('practice')"/>
  </section>
</template>
<style scoped src="./battleResult.css"></style>
<style scoped>
.battle-report .report-actions>button,.battle-report .report-actions :slotted(button) {
  min-width:0; width:100%; padding-inline:3px; letter-spacing:normal; line-height:1.25;
}
</style>
<style src="./reviewPanel.css"></style>
