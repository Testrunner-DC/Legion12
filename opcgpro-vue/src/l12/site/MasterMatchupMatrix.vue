<script setup lang="ts">
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import { computed, ref, watch } from 'vue'

export interface MasterMatchupMatrixMaster {
  id: string
  name: string
  imageUrl?: string
  rank?: number | null
  winRate?: number | null
}
export interface MasterMatchupMatrixCell {
  masterId: string
  opponentMasterId: string
  samples: number
  winRate?: number | null
  firstWins?: number
  firstSamples?: number
  secondWins?: number
  secondSamples?: number
}

const props = withDefaults(defineProps<{
  masters: MasterMatchupMatrixMaster[]
  cells: MasterMatchupMatrixCell[]
  compactPaging?: boolean
  minimumSample?: number
  lowSampleDisplay?: 'hidden' | 'muted'
  emptyText?: string
}>(), { minimumSample: 0, lowSampleDisplay: 'hidden', emptyText: '当前范围暂无对阵数据' })

// Match the ranking container query. Switching grid modes changes the table’s own width.
const surface = ref<HTMLElement>()
const width = ref(0)
watch(surface, (el, _, cleanup) => {
  if (!el || !props.compactPaging || typeof ResizeObserver === 'undefined') return
  let frame = 0
  const observer = new ResizeObserver(([entry]) => {
    const next = entry.contentRect.width
    cancelAnimationFrame(frame)
    // Paging can change the container height. Update after the observer delivery cycle.
    if (next !== width.value) frame = requestAnimationFrame(() => { width.value = next })
  })
  observer.observe(el.closest('.ranking-page') ?? el)
  cleanup(() => {
    observer.disconnect()
    cancelAnimationFrame(frame)
  })
})
const paged = computed(() => props.compactPaging && width.value > 0 && width.value <= 1024)
const pageSize = computed(() => paged.value
  ? Math.max(1, Math.min(width.value < 600 ? 4 : 8, Math.floor((width.value - 68) / 68)))
  : props.masters.length)
const page = ref(0)
const start = computed(() => page.value * pageSize.value)
const opponents = computed(() => props.masters.slice(start.value, start.value + pageSize.value))
const details = ref<HTMLDialogElement>()
const selected = ref<{ own: string, rival: string }>()
const detail = computed(() => {
  const own = props.masters.find(m => m.id === selected.value?.own)
  const rival = props.masters.find(m => m.id === selected.value?.rival)
  if (!own || !rival) return
  return { own, rival, text: cellTitle(own.id, rival.id) }
})
watch([pageSize, () => props.masters], () => {
  page.value = 0
  details.value?.close()
})
function inspect(own: string, rival: string) {
  selected.value = { own, rival }
  details.value?.showModal()
}

const columnWidth = '银臂努阿达'.length * 14 + 44
const cellIndex = computed(() => new Map(props.cells.map(cell => [`${cell.masterId}|${cell.opponentMasterId}`, cell])))
function cell(masterId: string, opponentMasterId: string) { return cellIndex.value.get(`${masterId}|${opponentMasterId}`) }
function rate(value?: number | null) { return typeof value === 'number' ? `${(value * 100).toFixed(1)}%` : '—' }
function canShowRate(matchup?: MasterMatchupMatrixCell) {
  if (!matchup || typeof matchup.winRate !== 'number') return false
  return props.lowSampleDisplay === 'muted' ? matchup.samples > 0 : matchup.samples >= props.minimumSample
}
function isMutedSample(matchup?: MasterMatchupMatrixCell) {
  return Boolean(matchup && matchup.samples > 0 && matchup.samples < props.minimumSample
    && props.lowSampleDisplay === 'muted' && typeof matchup.winRate === 'number')
}
function cellTone(masterId: string, opponentMasterId: string) {
  if (masterId === opponentMasterId) return 'mirror'
  const matchup = cell(masterId, opponentMasterId)
  if (!matchup || !canShowRate(matchup)) return 'no-data'
  const value = matchup.winRate
  if (typeof value !== 'number') return 'no-data'
  const tone = value > .5 ? 'advantage' : value < .5 ? 'disadvantage' : 'even'
  return isMutedSample(matchup) ? [tone, 'low-sample'] : tone
}
function cellTitle(masterId: string, opponentMasterId: string) {
  if (masterId === opponentMasterId) return '同主宰镜像'
  const value = cell(masterId, opponentMasterId)
  if (!value || (props.lowSampleDisplay === 'muted' && value.samples <= 0)) return '暂无对局'
  if (value.samples < props.minimumSample && props.lowSampleDisplay !== 'muted')
    return `共 ${value.samples} 场；不足 ${props.minimumSample} 场，仅显示样本`
  const split = typeof value.firstSamples === 'number' && typeof value.secondSamples === 'number'
    ? `；${initiativeTitle('先手', value.firstWins, value.firstSamples)}；${initiativeTitle('后手', value.secondWins, value.secondSamples)}` : ''
  const reminder = value.samples < props.minimumSample ? `（不足 ${props.minimumSample} 场，仅供参考）` : ''
  return `共 ${value.samples} 场${reminder}${split}`
}
function initiativeTitle(label: string, wins: number | undefined, samples: number) {
  if (props.lowSampleDisplay !== 'muted')
    return samples < props.minimumSample ? `${label} ${samples} 场（样本不足）`
      : typeof wins === 'number' ? `${label} ${wins}/${samples}` : `${label} ${samples} 场（胜场未记录）`
  if (samples <= 0) return `${label} 暂无对局`
  return typeof wins === 'number' ? `${label} ${wins}/${samples}（${rate(wins / samples)}）` : `${label} ${samples} 场`
}
</script>

<template>
  <div v-if="paged && masters.length" class="matchup-paging">
    <strong aria-live="polite">对手 {{ start + 1 }} – {{ start + opponents.length }} / {{ masters.length }}</strong>
    <span>点按查看先后手</span>
    <button type="button" aria-label="上一组对手" :disabled="!page" @click="page--">‹</button>
    <button type="button" aria-label="下一组对手" :disabled="start + opponents.length >= masters.length" @click="page++">›</button>
  </div>
  <div v-if="masters.length" ref="surface" :class="{ paged }" v-horizontal-scroll-arrows="'主宰对阵矩阵'" class="master-matchup-matrix" data-ui-contract="shared-master-matchup-matrix">
    <div class="matrix-grid" :style="paged
      ? { gridTemplateColumns: `68px repeat(${opponents.length}, minmax(0, 1fr))` }
      : { gridTemplateColumns: `64px repeat(${masters.length + 1}, ${columnWidth}px)` }">
      <div class="matrix-rank-head">排名</div>
      <div class="matrix-corner">我方 ↓<br>对方 →</div>
      <div v-for="master in opponents" :key="`head-${master.id}`" class="matrix-head">
        <img class="matrix-master-avatar" data-ui-contract="ranking-master-avatar" :src="master.imageUrl" :alt="`${master.name}头像`"/>
        <span>{{ master.name }}</span>
      </div>
      <template v-for="(master, index) in masters" :key="`row-${master.id}`">
        <div class="matrix-rank-cell"><b>{{ master.rank === null ? '—' : '#' + (master.rank ?? index + 1) }}</b><span>{{ rate(master.winRate) }}</span></div>
        <div class="matrix-row-head"><img class="matrix-master-avatar" data-ui-contract="ranking-master-avatar" :src="master.imageUrl" :alt="`${master.name}头像`"/><b>{{ master.name }}</b></div>
        <component :is="compactPaging ? 'button' : 'div'" v-for="opponent in opponents" :key="`${master.id}-${opponent.id}`"
          :type="compactPaging ? 'button' : undefined" class="matrix-cell" :class="cellTone(master.id, opponent.id)"
          :title="cellTitle(master.id, opponent.id)" :data-master-id="master.id" :data-opponent-master-id="opponent.id"
          :aria-label="compactPaging ? [master.name, opponent.name, cellTitle(master.id, opponent.id)].join('，') : undefined"
          @click="compactPaging && inspect(master.id, opponent.id)">
          <template v-if="master.id === opponent.id"><b>镜像</b></template>
          <template v-else-if="cell(master.id, opponent.id)">
            <b>{{ canShowRate(cell(master.id, opponent.id)) ? rate(cell(master.id, opponent.id)!.winRate) : '—' }}</b>
            <span>{{ cell(master.id, opponent.id)!.samples }} 场</span>
          </template>
          <template v-else><b>等待</b><span>更多对局</span></template>
        </component>
      </template>
    </div>
  </div>
  <div v-else class="matrix-empty">{{ emptyText }}</div>
  <dialog v-if="compactPaging" ref="details" class="matchup-detail" aria-label="主宰对阵详情" @click.self="details?.close()">
    <form method="dialog">
      <template v-if="detail">
        <strong>{{ detail.own.name }}　VS　{{ detail.rival.name }}</strong>
        <p>我方排名 {{ detail.own.rank ?? '—' }}　总胜率 {{ rate(detail.own.winRate) }}</p>
        <p>{{ detail.text }}</p>
      </template>
      <button type="submit" autofocus>关闭</button>
    </form>
  </dialog>
</template>

<style scoped>
.master-matchup-matrix{max-height:68vh;overflow:auto}.matrix-grid{display:grid;grid-auto-rows:76px;width:max-content;min-width:100%}.matrix-rank-head,.matrix-rank-cell,.matrix-corner,.matrix-head,.matrix-row-head,.matrix-cell{box-sizing:border-box;height:76px;min-height:76px;max-height:76px;overflow:hidden;border-right:1px solid #27343e;border-bottom:1px solid #27343e}.matrix-rank-head{position:sticky;z-index:7;top:0;left:0;display:grid;place-items:center;background:#101b27;color:#758994;font-size:14px}.matrix-corner{position:sticky;z-index:6;top:0;left:64px;display:grid;place-items:center;background:#101b27;color:#758994;font-size:14px}.matrix-head{position:sticky;z-index:4;top:0;display:flex;align-items:center;flex-direction:column;justify-content:center;gap:5px;background:#101b27}.matrix-master-avatar{box-sizing:border-box;width:44px;height:44px;min-width:44px;max-width:44px;flex:0 0 44px;border:1px solid #58666e;border-radius:0;background:#080d11;object-fit:cover}.matrix-head span,.matrix-row-head b{max-width:calc(100% - 8px);overflow:hidden;color:#c3ccd0;font-size:14px;text-overflow:ellipsis;white-space:nowrap}.matrix-rank-cell{position:sticky;z-index:5;left:0;display:flex;align-items:center;flex-direction:column;justify-content:center;gap:3px;background:#0d1720}.matrix-rank-cell b{color:#e7c864}.matrix-rank-cell span{color:#829098}.matrix-row-head{position:sticky;z-index:3;left:64px;display:flex;align-items:center;flex-direction:column;justify-content:center;gap:5px;padding:3px;background:#101b27}.matrix-cell{display:flex;align-items:center;flex-direction:column;justify-content:center;gap:3px;background:#101923}.matrix-cell b{font-size:14px}.matrix-cell span{color:#8a989e;font-size:14px}.matrix-cell.advantage{background:#0b352d}.matrix-cell.advantage b{color:#62e6b4}.matrix-cell.disadvantage{background:#36131e}.matrix-cell.disadvantage b{color:#ff8494}.matrix-cell.even{background:#2d2b17}.matrix-cell.even b{color:#ead56e}.matrix-cell.mirror{background:#121923;color:#53636c}.matrix-cell span,.matrix-cell b{max-width:100%;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.matrix-empty{display:grid;min-height:280px;place-items:center;color:#738088}
.matrix-cell.advantage.low-sample{background:#24423c}.matrix-cell.advantage.low-sample b{color:#98d7c0}.matrix-cell.disadvantage.low-sample{background:#452a31}.matrix-cell.disadvantage.low-sample b{color:#dcabb2}.matrix-cell.even.low-sample{background:#454334}.matrix-cell.even.low-sample b{color:#d5cca0}
@media(max-width:700px){.master-matchup-matrix{max-height:72vh}}
@media(max-width:520px){.master-matchup-matrix{max-height:64vh}.matrix-grid{grid-auto-rows:52px}.matrix-rank-head,.matrix-rank-cell,.matrix-corner,.matrix-head,.matrix-row-head,.matrix-cell{height:52px;min-height:52px;max-height:52px}.matrix-master-avatar{width:28px;height:28px;min-width:28px;max-width:28px;flex-basis:28px}.matrix-rank-head,.matrix-corner,.matrix-head span,.matrix-row-head b,.matrix-cell b,.matrix-cell span{font-size:11px}.matrix-head span,.matrix-row-head b{max-width:78px}}
</style>
