<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { authState, platformRequest, platformState } from './platform'
import { recordedMatchOutcome } from './replayOutcome'
import {
  parseReplayPayload, readReplayFile, saveRecordsReturn, takeRecordsReturn, rememberImportedReplay, type MatchSummary,
} from './replayModel'
import { exportPlayerReplayBlob } from './playerReplayArchive'
import { useReplayCanvasBlocked } from './mobileViewport'
import RecordMatchup from './RecordMatchup.vue'
import VisibleDisasterSummary from './site/VisibleDisasterSummary.vue'

const router = useRouter()
const route = useRoute()
const matches = ref<MatchSummary[]>([])
const selected = ref<MatchSummary | null>(null)
const loading = ref(false)
const listFailed = ref(false)
const fileError = ref('')
const keyword = ref('')
const mode = ref('')
const page = ref(1)
const pageSize = 5
const modes = new Map([['ranked', '排位'], ['casual', '休闲'], ['friendly', '好友房'], ['tournament', '赛事'], ['legacy', '历史']])
const modeLabel = (match: MatchSummary) => modes.get(match.modeId ?? '') ?? '模式未记录'
const filteredMatches = computed(() => {
  const query = keyword.value.trim().toLowerCase()
  return matches.value.filter(match => (!mode.value || match.modeId === mode.value)
    && (!query || [match.player0, match.player1, match.master0, match.master1, match.roomCode]
      .some(value => value?.toLowerCase().includes(query))))
})
const pageCount = computed(() => Math.max(1, Math.ceil(filteredMatches.value.length / pageSize)))
const visibleMatches = computed(() => filteredMatches.value.slice((page.value - 1) * pageSize, page.value * pageSize))
const list = ref<HTMLElement | null>(null)
const detailPanel = ref<HTMLElement | null>(null)
const feedback = ref<HTMLElement | null>(null)
let fileGeneration = 0
function changePage(next: number) {
  page.value = Math.max(1, Math.min(next, pageCount.value))
  if (!visibleMatches.value.some(row => row.matchId === selected.value?.matchId)) selected.value = null
  list.value?.scrollTo?.(0, 0)
}
function clearFilters() {
  keyword.value = ''; mode.value = ''; changePage(1)
}
function focusList() {
  list.value?.querySelector?.<HTMLElement>('button.selected')?.focus()
}

const exporting = ref(false)
const error = ref('')
const fileInput = ref<HTMLInputElement | null>(null)
const canUseSelectedReplay = computed(() => Boolean(selected.value?.endedUtc && selected.value.commandCount > 0))
const mobileReplayBlocked = useReplayCanvasBlocked()
let identityGeneration = 0
let listReadGeneration = 0
let disposed = false
let initialSelectionPending = true
let listReadController: AbortController | null = null
let exportReadController: AbortController | null = null
let exportGeneration = 0

function cancelExport() {
  exportGeneration++
  exportReadController?.abort(); exportReadController = null; exporting.value = false
}
watch(() => selected.value?.matchId, cancelExport, { flush: 'sync' })

function identityCurrent(generation: number) {
  return !disposed && generation === identityGeneration && authState.verified
    && Boolean(platformState.token && platformState.account?.id && !platformState.account.disabled)
}
function clearIdentityRecords() {
  identityGeneration++; listReadGeneration++; fileGeneration++
  takeRecordsReturn(); clearFilters(); fileError.value = ''
  listReadController?.abort(); listReadController = null
  cancelExport()
  matches.value = []; selected.value = null; loading.value = false
  initialSelectionPending = false
  error.value = '账号或登录状态已变化，请重新读取对局记录'
}
watch(() => [platformState.token, platformState.account?.id, platformState.account?.disabled, authState.verified] as const,
  clearIdentityRecords, { flush: 'sync' })
watch(() => route.fullPath, () => {
  fileGeneration++
  listReadGeneration++; listReadController?.abort(); listReadController = null; loading.value = false
  cancelExport()
}, { flush: 'sync' })
onBeforeUnmount(() => {
  disposed = true; identityGeneration++; listReadGeneration++
  listReadController?.abort(); listReadController = null; cancelExport()
})

function blockMobileReplay() {
  error.value = '请到电脑端查看回放'
  void nextTick(() => feedback.value?.scrollIntoView?.({ block: 'nearest' }))
}

onMounted(() => { void loadMatches() })

async function loadMatches() {
  listReadController?.abort()
  const controller = new AbortController()
  listReadController = controller
  const identity = identityGeneration
  const read = ++listReadGeneration
  if (!identityCurrent(identity)) {
    matches.value = []; selected.value = null; loading.value = false
    error.value = '请先登录后读取对局记录'
    return
  }
  loading.value = true; listFailed.value = false
  error.value = ''
  try {
    const incoming = await platformRequest<MatchSummary[]>('/api/matches?limit=10', { signal: controller.signal })
    if (!identityCurrent(identity) || read !== listReadGeneration) return
    const saved = initialSelectionPending ? takeRecordsReturn(platformState.account?.id) : undefined
    // Browser Back can restore an older selected query on the same list entry.
    const requested = initialSelectionPending ? String(route.query?.selected ?? '') : ''
    const selectedId = selected.value?.matchId || (saved && (!requested || requested === saved.previous) ? saved.id : requested)
    matches.value = incoming
    if (saved && saved.id === selectedId && incoming.some(row => row.matchId === selectedId)) {
      keyword.value = saved.keyword; mode.value = saved.mode
    }
    const index = filteredMatches.value.findIndex(row => row.matchId === selectedId)
    selected.value = filteredMatches.value[index] ?? null
    changePage(index < 0 ? page.value : Math.floor(index / pageSize) + 1)
    if (selectedId && !selected.value) error.value = '这场对局已不在当前回放列表中'
    if (saved && initialSelectionPending && selected.value) void nextTick(focusList)
    initialSelectionPending = false
  } catch (reason) {
    if (!identityCurrent(identity) || read !== listReadGeneration) return
    listFailed.value = true
    matches.value = []; selected.value = null
    error.value = reason instanceof Error ? reason.message : '读取对局记录失败'
  } finally {
    if (listReadController === controller) listReadController = null
    if (identityCurrent(identity) && read === listReadGeneration) loading.value = false
  }
}

function selectMatch(match: MatchSummary) {
  selected.value = match
  error.value = ''
  if (mobileReplayBlocked.value) void nextTick(() => {
    detailPanel.value?.focus?.({ preventScroll: true })
    detailPanel.value?.scrollIntoView?.({ block: 'start' })
  })
}

function playSelected() {
  if (mobileReplayBlocked.value) return blockMobileReplay()
  if (!identityCurrent(identityGeneration)) return
  if (selected.value?.endedUtc && selected.value.commandCount > 0) {
    saveRecordsReturn(platformState.account!.id, selected.value.matchId, String(route.query?.selected ?? ''), keyword.value, mode.value)
    router.push({ name: 'match-replay', params: { matchId: selected.value.matchId } })
  }
}

function openReplayImport() {
  if (mobileReplayBlocked.value) return blockMobileReplay()
  fileInput.value?.click()
}

function replayFileDate(raw: string) {
  const date = new Date(raw)
  if (Number.isNaN(date.getTime())) return '日期未知'
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

async function exportReplay() {
  cancelExport()
  const identity = identityGeneration
  const generation = exportGeneration
  const matchId = selected.value?.matchId
  if (!matchId || !canUseSelectedReplay.value || !identityCurrent(identity)) return
  const controller = new AbortController()
  exportReadController = controller
  const current = () => !controller.signal.aborted && generation === exportGeneration
    && identityCurrent(identity) && selected.value?.matchId === matchId
  exporting.value = true
  error.value = ''
  try {
    const result = await exportPlayerReplayBlob(matchId, controller.signal)
    if (!current()) return
    const anchor = document.createElement('a')
    anchor.href = URL.createObjectURL(result.blob)
    anchor.download = `${replayFileDate(result.match.startedUtc)}-${result.match.matchId}.json`
    anchor.click()
    window.setTimeout(() => URL.revokeObjectURL(anchor.href), 1000)
  } catch (reason) {
    if (!current()) return
    error.value = reason instanceof Error ? reason.message : '保存回放失败'
  } finally {
    if (exportReadController === controller) exportReadController = null
    if (generation === exportGeneration) exporting.value = false
  }
}

async function importReplay(event: Event) {
  if (mobileReplayBlocked.value) {
    ;(event.target as HTMLInputElement).value = ''
    return blockMobileReplay()
  }
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) return
  const identity = identityGeneration
  if (!identityCurrent(identity)) { input.value = ''; return }
  const generation = ++fileGeneration
  input.value = ''; fileError.value = ''; error.value = ''
  try {
    const detail = parseReplayPayload(await readReplayFile(file), { playable: true })
    if (!identityCurrent(identity) || generation !== fileGeneration) return
    rememberImportedReplay(detail)
    await router.push({ name: 'json-replay' })
  } catch (reason) {
    if (!identityCurrent(identity) || generation !== fileGeneration) return
    fileError.value = reason instanceof Error ? reason.message : '回放导入失败'
  }
}

function dateLabel(raw: string) {
  const date = new Date(raw)
  if (Number.isNaN(date.getTime())) return '时间未知'
  return new Intl.DateTimeFormat('zh-CN', {
    month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit',
  }).format(date)
}

function masterLabel(name: string | null | undefined) {
  return name?.trim() || '主宰未记录'
}

function durationLabel(match: MatchSummary) {
  if (!match.endedUtc) return '进行中'
  const duration = Math.max(0, new Date(match.endedUtc).getTime() - new Date(match.startedUtc).getTime())
  if (!Number.isFinite(duration)) return '时长未知'
  const seconds = Math.round(duration / 1000)
  const minutes = Math.floor(seconds / 60)
  return `${minutes}:${String(seconds % 60).padStart(2, '0')}`
}

function wonByViewer(match: MatchSummary) {
  const outcome = recordedMatchOutcome(match)
  return outcome.kind === 'decided'
    && (outcome.winner === 0 ? match.player0 : match.player1) === platformState.account?.username
}
function resultLabel(match: MatchSummary) {
  const outcome = recordedMatchOutcome(match)
  if (outcome.kind === 'ongoing') return '进行中'
  if (outcome.kind === 'invalid') return '对局无效'
  if (outcome.kind !== 'decided') return '已结束 · 结果无法确认'
  return `${outcome.winner === 0 ? match.player0 : match.player1} 胜`
}
</script>

<template>
  <section class="match-records grand-panel">
    <header class="records-header">
      <div>
        <p class="kicker">MATCH HISTORY</p>
        <h1>对局回放</h1>
        <small class="records-retention-note">仅保存7天内最近10场回放，历史回放文件可能随版本更新失效。</small>
      </div>
      <div class="record-file-actions">
        <input ref="fileInput" type="file" accept="application/json,.json" @change="importReplay"/>
        <button @click="openReplayImport">打开 JSON 回放</button>
        <button :disabled="!canUseSelectedReplay || exporting" @click="exportReplay">{{ exporting ? '正在保存…' : '保存 JSON' }}</button>
        <button @click="loadMatches">刷新记录</button>
      </div>
    </header>
    <p v-if="error" ref="feedback" role="alert" class="records-error">{{ error }}</p>
    <p v-if="fileError" role="alert" class="records-error">本地文件 · {{ fileError }} <button @click="openReplayImport">重新选择</button></p>
    <div class="records-workspace">
      <aside class="history-column" aria-label="最近对局">
        <div class="records-filter">
          <input v-model="keyword" type="search" aria-label="搜索玩家、主宰或房间号" placeholder="玩家、主宰或房间号" @input="changePage(1)" />
          <select v-model="mode" aria-label="对局模式" @change="changePage(1)">
            <option value="">全部模式</option>
            <option v-for="[id, label] in modes" :key="id" :value="id">{{ label }}</option>
          </select>
          <button :disabled="!keyword && !mode" @click="clearFilters">清除筛选</button>
        </div>
        <div ref="list" class="records-list" :aria-busy="loading">
          <button v-for="match in visibleMatches" :key="match.matchId" :aria-pressed="selected?.matchId === match.matchId"
            :class="{ selected: selected?.matchId === match.matchId, won: wonByViewer(match) }" @click="selectMatch(match)">
            <span><b>{{ match.player0 }}</b><em>VS</em><b>{{ match.player1 }}</b></span>
            <small class="record-masters">{{ masterLabel(match.master0) }} · {{ masterLabel(match.master1) }}</small>
            <small class="record-meta"><strong>{{ modeLabel(match) }}</strong><time>{{ dateLabel(match.startedUtc) }}</time>{{ durationLabel(match) }} · {{ match.commandCount }} 条回放记录</small>
            <i class="record-result" :title="resultLabel(match)">{{ resultLabel(match) }}</i>
          </button>
          <p v-if="loading" role="status">正在读取对局记录…</p>
          <p v-else-if="listFailed">读取失败，请刷新记录。</p>
          <p v-else-if="!visibleMatches.length">{{ matches.length ? '没有符合筛选条件的对局。' : '尚无已记录对局。' }}</p>
        </div>
        <nav v-if="pageCount > 1" class="records-pages" aria-label="对局分页">
          <button :disabled="page === 1" @click="changePage(page - 1)">上一页</button>
          <span aria-live="polite">{{ page }} / {{ pageCount }} · 共 {{ filteredMatches.length }} 场</span>
          <button :disabled="page === pageCount" @click="changePage(page + 1)">下一页</button>
        </nav>
      </aside>

      <main v-if="selected" class="record-detail" ref="detailPanel" tabindex="-1" aria-label="对局摘要">
        <header>
          <div>
            <small>{{ modeLabel(selected) }} · 房间 {{ selected.roomCode }}</small>
            <h2>{{ selected.player0 }} <em>VS</em> {{ selected.player1 }}</h2>
          </div>
          <code>{{ selected.matchId.slice(0, 12) }}</code>
          <button class="back-to-list" @click="focusList">返回列表</button>
        </header>
        <RecordMatchup :match="selected" />
        <section class="record-launch">
          <div class="record-summary-grid">
            <span><small>对局模式</small><b>{{ modeLabel(selected) }}</b></span>
            <span><small>对局结果</small><b>{{ resultLabel(selected) }}</b></span>
            <span><small>{{ selected.player0 }}的主宰</small><b>{{ masterLabel(selected.master0) }}</b></span>
            <span><small>{{ selected.player1 }}的主宰</small><b>{{ masterLabel(selected.master1) }}</b></span>
            <span><small>对局时长</small><b>{{ durationLabel(selected) }}</b></span>
            <span><small>开始时间</small><b>{{ dateLabel(selected.startedUtc) }}</b></span>
            <span><small>结束时间</small><b>{{ selected.endedUtc ? dateLabel(selected.endedUtc) : '进行中' }}</b></span>
            <span title="按已保存的指令记录计数，可能包含系统记录和未通过的指令，不等同于有效操作次数。"><small>回放记录数</small><b>{{ selected.commandCount }}</b></span>
          </div>
          <p v-if="selected.commandCount === 0">暂无可播放的回放记录。</p>
          <p v-else-if="mobileReplayBlocked" class="mobile-replay-inline">移动端可查看完整摘要；请到电脑端播放回放。</p>
          <p v-else>回放将在独立的完整对战界面中打开。</p>
          <button class="primary" :disabled="!canUseSelectedReplay" @click="playSelected">播放回放</button>
        </section>
        <VisibleDisasterSummary v-if="selected.endedUtc" :key="selected.matchId" :path="`/api/me/matches/${encodeURIComponent(selected.matchId)}/disasters`" />
      </main>
      <div v-else class="records-placeholder"><strong>{{ visibleMatches.length ? '选择对局查看摘要' : '对局回放' }}</strong><span>{{ mobileReplayBlocked ? '可在此保存 JSON，在电脑端播放' : '也可打开本地 JSON 回放，文件仅在本机读取' }}</span></div>
    </div>
  </section>
</template>

<style scoped>
.match-records{--rule:#95c3cd28;--muted:#a5b6bb;min-height:0;background:linear-gradient(130deg,#192b34,#0c151b 72%);font-variant-numeric:tabular-nums}
.records-header{gap:12px;border-color:var(--rule);align-items:center;flex-wrap:wrap}
.records-header h1{font-size:26px}
.records-header .kicker{margin:0 0 4px}
.records-retention-note{display:block;margin-top:5px;color:var(--muted);font-size:13px;line-height:1.45}
.record-file-actions,.records-pages,.records-filter{display:flex;align-items:center;gap:8px}
.record-file-actions input,.back-to-list{display:none}
.match-records button{min-height:var(--l12-site-hit,44px);font-size:14px}
.records-header button{padding:7px 12px;background:#25434f66;border-color:#658d995c;color:#e2f0f2}
.records-pages button,.records-filter button,.records-error button,.back-to-list{border:0;background:none;padding:0 6px;color:var(--cyan);font-weight:700}
.match-records button:disabled{opacity:.45;cursor:not-allowed}
.records-workspace{grid-template-columns:minmax(362px,42%) minmax(0,1fr);gap:24px}
.history-column{min-height:0;min-width:0;display:flex;flex-direction:column}
.records-filter{gap:4px;padding-bottom:8px}
.records-filter :is(input,select){min-width:0;background:#08151b99;border:none;border-bottom:1px solid #638c97aa;color:#eef4f2;font:inherit;font-size:13px;padding:6px;min-height:40px}
.records-filter input{flex:1;width:0}
.records-filter input::placeholder{color:var(--muted)}
.records-filter option{background:#142630}
.records-filter button{white-space:nowrap;font-size:13px}
.records-list{padding:0;border:0;min-width:0;color:var(--muted)}
.records-list>button{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,32%);align-items:center;gap:5px 8px;padding:10px 12px;margin:0;background:none;border:0;border-bottom:1px solid var(--rule);color:#e7edec}
.records-list>button.selected{box-shadow:inset 3px 0 var(--cyan);background:linear-gradient(90deg,#22627088,#203f4e54);border-color:var(--rule)}
.records-list>button span b{max-width:unset;min-width:0;font-size:15px}
.records-list>button em,.record-detail>header h2 em{color:#94adaf}
.records-list>button small{margin:0;font-size:13px;color:var(--muted)}
.record-masters{grid-column:1;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.records-list>button i{position:static;grid-area:1/2/3/3;text-align:right;overflow-wrap:anywhere;color:#e8d194;font-size:13px}
.records-list>button .record-meta{grid-column:1/-1;display:flex;align-items:baseline;gap:4px 10px;flex-wrap:wrap;font-size:12px}
.record-meta strong{color:#8ecfcf;min-width:4em}
.records-pages{justify-content:space-between;color:var(--muted);font-size:13px}
.records-placeholder{align-content:center;gap:12px;text-align:center;color:var(--muted);font-size:14px;font-weight:400}
.records-placeholder strong{color:#dee7e8;font-size:18px}
.record-detail{overflow:auto;outline:none;scroll-margin:68px}
.record-detail>header{gap:8px;padding:8px 0 16px;overflow-wrap:anywhere}
.record-detail>header code{color:#99aaaf;flex:none}
.record-detail>header h2{margin:8px 0 0;font-size:clamp(18px,1.6vw,24px)}
.record-launch{display:grid;gap:16px;justify-items:center;padding:12px 0 20px;border-block:1px solid var(--rule);text-align:center}
.record-summary-grid{display:grid;width:100%;grid-template-columns:repeat(2,minmax(0,1fr));gap:0 18px;text-align:left}
.record-summary-grid>span{display:grid;align-content:start;gap:4px;padding:12px 4px;overflow-wrap:anywhere}
.record-launch small,.record-launch p{color:var(--muted);font-size:13px}
.record-launch b{color:#eff1ea;font-size:15px}
.record-launch p{margin:0;line-height:1.6}
.record-launch button{padding:10px 38px;border:1px solid #ddc071;background:linear-gradient(#f6df98,#c59b49);color:#241909;font-weight:900;letter-spacing:.08em}
.record-detail :deep(.visible-disasters){border:0;background:none;padding:6px 0}
.record-detail :deep(.visible-disasters>button){border:0;background:none;padding-inline:0;color:var(--cyan)}
@media(min-width:1380px){.record-summary-grid{grid-template-columns:repeat(4,minmax(0,1fr))}.record-launch{gap:24px;padding-block:24px}.record-summary-grid>span{padding-block:20px}}
@media(max-width:1000px),(max-height:700px){
  .match-records{height:auto;min-height:100%;overflow:visible;padding:12px}
  .records-header h1{font-size:22px}
  .record-file-actions{display:grid;width:100%;grid-template-columns:1.4fr 1fr 1fr;gap:5px}
  .record-file-actions button{padding:6px 2px;font-size:12px}
  .records-workspace{display:block;padding-top:10px}
  .records-list{max-height:none!important;overflow:visible!important}
  .records-list>button{padding:9px;scroll-margin-top:70px}
  .records-list>button .record-meta{gap:4px 8px}
  .records-filter :is(input,select){min-height:44px}
  .record-detail{margin-top:14px;overflow:visible}
  .record-detail>header code,.records-placeholder{display:none}
  .back-to-list{display:block;white-space:nowrap}
  .record-launch{padding-block:10px;gap:12px}
  .record-summary-grid>span{padding-block:8px}
  .record-launch>button{width:100%}
}
@media(max-width:370px){.records-list>button .record-meta{font-size:11px}.records-filter input{font-size:12px}}
@media(min-width:701px) and (max-height:700px){
  .record-summary-grid{grid-template-columns:repeat(4,minmax(0,1fr))}
  .record-detail>header{padding-block:0 8px}
  .record-detail>header h2{margin-top:4px}
  .record-launch{gap:8px}
  .record-launch button{width:auto}
}
</style>
<style src="./matchRecords.css"></style>
