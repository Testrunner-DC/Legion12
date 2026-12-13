<script setup lang="ts">
import { useAdminReturn } from './adminHistory'
import PagedCollection from './PagedCollection.vue'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import CardImage from '@/l12/CardImage.vue'
import DeckSnapshotViewer from './DeckSnapshotViewer.vue'
import AdminMatchContextLinks from './AdminMatchContextLinks.vue'
import AdminAccountPicker from './AdminAccountPicker.vue'
import DisasterDecisionSummary from './DisasterDecisionSummary.vue'
import { loadDeckCatalog, type DeckCard } from '@/l12/decks'
import {
  adminApi,
  authState,
  hasPermission,
  platformState,
  PlatformRequestError,
  type AdminMatchDetail,
  type AdminMatchPage,
  type AdminMatchParticipant,
  type AdminMatchSummary,
} from '@/l12/platform'

const props = withDefaults(defineProps<{ initialMatchId?: string }>(), { initialMatchId: '' })
const emit = defineEmits<{ notice: [message: string] }>()
const route = useRoute()
const router = useRouter()

function queryText(key: string) { return typeof route.query[key] === 'string' ? String(route.query[key]) : '' }

type MatchView = 'recent' | 'player' | 'sandbox'
const initialView: MatchView = queryText('view') === 'player' ? 'player' : queryText('view') === 'sandbox' ? 'sandbox' : 'recent'
const view = ref<MatchView>(initialView)
const page = ref<AdminMatchPage>({ items: [], total: 0 })
const detail = ref<AdminMatchDetail | null>(null)
const cards = ref<DeckCard[]>([])
const selectedAccountId = ref(queryText('accountId'))
const selectedPlayerName = ref('')
const loading = ref(false)
const detailLoading = ref(false)
const detailError = ref('')
const lastMatchId = ref('')
const expiredReplayId = ref('')
const deckViewer = ref<AdminMatchParticipant | null>(null)
const filters = ref({
  from: queryText('from'), to: queryText('to'), mode: initialView === 'sandbox' ? 'sandbox' : queryText('mode'), status: queryText('status') || (initialView === 'sandbox' ? '' : 'completed'),
  player: queryText('player'), masterId: queryText('masterId'),
})

const cardById = computed(() => new Map(cards.value.map(card => [card.id, card])))
const listPage = ref(1)
const pageOffset = ref(0)
const listError = ref('')
const listReady = ref(false)
const allowed = computed(() => hasPermission('admin.matches.read'))
let windows: { cursor?: string; offset: number }[] = []
const restored = useAdminReturn('archive', () => {
  const offset = (listPage.value - 1) * 10
  const start = windows[Math.floor(offset / 50)]
  return { view: view.value, filters: { ...filters.value }, account: selectedAccountId.value, match: lastMatchId.value,
    cursor: start?.cursor, page: listPage.value + pageOffset.value, offset: pageOffset.value + (start?.offset ?? 0) / 10 }
})
if (restored) {
  view.value = restored.view
  filters.value = restored.filters
  selectedAccountId.value = restored.account
}
const visibleMatches = computed(() => page.value.items)
const currentItems = computed(() => visibleMatches.value.slice((listPage.value - 1) * 10, listPage.value * 10))
const competitive = computed(() => visibleMatches.value.filter(match => ['ranked','tournament'].includes(match.modeId)))
const completed = computed(() => competitive.value.filter(match => match.status === 'completed' && !match.error))
const abnormalCount = computed(() => competitive.value.filter(match => match.status === 'invalid' || match.error).length)
const durations = computed(() => completed.value.map(match => match.durationSeconds)
  .filter((value): value is number => typeof value === 'number' && Number.isFinite(value) && value >= 0))
const averageDuration = computed(() => {
  const values = durations.value
  return values.length ? Math.round(values.reduce((sum, value) => sum + value, 0) / values.length) : null
})
const playerSummary = computed(() => {
  if (view.value !== 'player') return null
  let wins = 0
  let losses = 0
  for (const match of completed.value) {
    const player = match.players.find(item => item.accountId === selectedAccountId.value)
    if (player?.result === 'win') wins++
    if (player?.result === 'loss') losses++
  }
  return { games: wins + losses, wins, losses, rate: wins + losses ? wins / (wins + losses) : 0 }
})
function modeLabel(mode: string) {
  return ({ ranked: '排位', casual: '休闲', friendly: '好友房', tournament: '赛事', sandbox: '沙盒', legacy: '历史' } as Record<string, string>)[mode] || mode || '未知模式'
}
function resultLabel(result: string) {
  return ({ win: '胜', loss: '负', draw: '和', invalid: '无效', pending: '进行中' } as Record<string, string>)[result] || result
}
function statusLabel(match: AdminMatchSummary) {
  if (match.status === 'ongoing') return '进行中'
  if (match.status === 'invalid' || match.error) return '异常／无效'
  return '已结束'
}
function dateLabel(value?: string | null) {
  if (!value) return '—'
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? value : date.toLocaleString('zh-CN', { hour12: false })
}
function durationLabel(seconds?: number | null) {
  if (typeof seconds !== 'number') return '—'
  const minutes = Math.floor(seconds / 60)
  return `${minutes}:${String(Math.max(0, Math.floor(seconds % 60))).padStart(2, '0')}`
}
function coverageLabel(value: AdminMatchDetail['coverage']) {
  if (!value) return '暂无覆盖说明'
  if (value.inferredFacts || value.inferredDeckSnapshots) return '含历史推断数据'
  if (value.partialFacts) return '含命令边界推断'
  return '结构化精确采集'
}
function factLabel(type: string) {
  return ({
    'deck-included': '构筑收录', draw: '抽取', 'search-or-hand-add': '检索／加入手牌', search: '检索', 'hand-add': '加入手牌', play: '打出',
    activate: '发动', push: '进入堆叠', resolve: '结算', negate: '被无效', fizzle: '目标失效',
    'zone-move': '区域移动', damage: '造成伤害', kill: '击杀',
  } as Record<string, string>)[type] || type
}

async function ensureReferenceData() {
  if (cards.value.length) return
  try { cards.value = await loadDeckCatalog() }
  catch { if (!disposed) emit('notice', '卡牌目录暂不可用，仍可查阅对局记录') }
}
let listGeneration = 0
let detailGeneration = 0
let disposed = false
function requestScope() {
  return JSON.stringify({ view: view.value, filters: filters.value, player: selectedAccountId.value,
    initialMatchId: props.initialMatchId,
    account: platformState.account?.id, permissionVersion: platformState.account?.permissionVersion,
    verified: authState.verified })
}
function clearDetail() {
  ++detailGeneration
  detail.value = null; deckViewer.value = null; expiredReplayId.value = ''; detailError.value = ''
  lastMatchId.value = ''; detailLoading.value = false
}
function invalidateArchive() {
  ++listGeneration
  loading.value = listReady.value = false
  page.value = { items: [], total: 0 }
  listPage.value = 1; pageOffset.value = 0; windows = []; listError.value = ''
  clearDetail()
}
watch([view, selectedAccountId, () => JSON.stringify(filters.value), () => props.initialMatchId, () => platformState.account?.id,
  () => platformState.account?.permissionVersion, () => platformState.token, () => authState.verified, allowed],
invalidateArchive, { flush: 'sync' })
let retryFrom: typeof restored
async function loadMatches(reset = true, from?: typeof restored) {
  if (disposed || !allowed.value || (!reset && !page.value.nextCursor)) return
  retryFrom = from
  listError.value = ''
  if (view.value === 'player' && !selectedAccountId.value) {
    page.value = { items: [], total: 0 }
    detail.value = null
    return
  }
  const generation = ++listGeneration
  const scope = requestScope()
  const isCurrent = () => !disposed && generation === listGeneration && scope === requestScope()
  if (reset) {
    clearDetail()
    listReady.value = false
    page.value = { items: [], total: 0 }
    windows = []
  }
  loading.value = true
  try {
    const cursor = reset ? from?.cursor : page.value.nextCursor || undefined
    const query = { ...filters.value, mode: view.value === 'sandbox' ? 'sandbox' : filters.value.mode || undefined, player: filters.value.player || undefined, cursor, limit: 50 }
    const next = view.value === 'player'
      ? await adminApi.playerMatches(selectedAccountId.value, query)
      : await adminApi.matches(query)
    if (!isCurrent()) return
    const start = page.value.items.length
    windows.push({ cursor, offset: start })
    page.value = reset ? next : { ...next, items: [...page.value.items, ...next.items] }
    listReady.value = true
    if (reset) {
      pageOffset.value = from?.offset || 0
      listPage.value = Math.max(1, Math.min(Math.ceil(next.items.length / 10), (from?.page || 1) - pageOffset.value))
      const requested = from?.match || props.initialMatchId || queryText('matchId') || next.items[0]?.matchId
      if (requested) await selectMatch(requested)
      else detail.value = null
    } else if (next.items.length) listPage.value = Math.floor(start / 10) + 1
  } catch (error) {
    if (!isCurrent()) return
    const denied = error instanceof PlatformRequestError && [401, 403].includes(error.status)
    if (denied) { page.value = { items: [], total: 0 }; listReady.value = false; clearDetail() }
    listError.value = denied ? '当前账号无权读取对局档案，或登录已失效' : error instanceof Error ? error.message : '对局档案加载失败'
  } finally { if (isCurrent()) loading.value = false }
}
async function selectMatch(matchId: string) {
  if (disposed) return
  clearDetail()
  const generation = detailGeneration
  const scope = requestScope()
  const isCurrent = () => !disposed && generation === detailGeneration && scope === requestScope()
  lastMatchId.value = matchId
  detailLoading.value = true
  expiredReplayId.value = ''
  try {
    const next = await adminApi.match(matchId)
    if (!isCurrent()) return
    if (next.summary.matchId !== matchId) throw new Error('对局详情响应不匹配，请重试')
    detail.value = next
  }
  catch (error) {
    if (!isCurrent()) return
    detail.value = null
    if (error instanceof PlatformRequestError && error.status === 410 && error.code === 'sandbox_replay_expired') {
      expiredReplayId.value = matchId
      emit('notice', '回放已过期')
    } else {
      detailError.value = error instanceof Error ? error.message : '对局详情加载失败'
      emit('notice', detailError.value)
    }
  }
  finally { if (isCurrent()) detailLoading.value = false }
}
async function changeView(next: MatchView) {
  view.value = next
  filters.value.mode = next === 'sandbox' ? 'sandbox' : ''
  filters.value.status = next === 'sandbox' ? '' : 'completed'
  expiredReplayId.value = ''
  if (next === 'player') await ensureReferenceData()
  await loadMatches(true)
}
async function selectPlayer() { await loadMatches(true) }
function canPlayReplay(summary: AdminMatchSummary) {
  return summary.commandCount > 0 && (summary.status === 'completed' || (view.value === 'sandbox' && summary.modeId === 'sandbox'))
}
function playReplay() {
  if (!detail.value || !canPlayReplay(detail.value.summary)) return
  router.push({
    name: 'admin-match-replay', params: { matchId: detail.value.summary.matchId },
    query: {
      view: view.value, accountId: selectedAccountId.value || undefined,
      from: filters.value.from || undefined, to: filters.value.to || undefined,
      mode: filters.value.mode || undefined, status: filters.value.status || undefined,
      masterId: filters.value.masterId || undefined,
    },
  })
}

watch(() => props.initialMatchId, async () => {
  view.value = 'recent'
  await loadMatches(true)
})
onMounted(async () => {
  await ensureReferenceData()
  if (!disposed) await loadMatches(true, restored)
})
onBeforeUnmount(() => { disposed = true; invalidateArchive() })
</script>

<template>
  <section class="match-admin">
    <header class="module-header">
      <div><small>MATCH ARCHIVE</small><h2>对局档案</h2><p>正式对局档案与沙盒排查严格分区；沙盒不进入玩家记录、排行或卡牌统计。</p></div>
      <button :disabled="loading" @click="loadMatches(true)">刷新</button>
    </header>

    <div class="view-tabs">
      <button :class="{ active: view === 'recent' }" @click="changeView('recent')">最近对局</button>
      <button :class="{ active: view === 'player' }" @click="changeView('player')">按玩家查询</button>
      <button :class="{ active: view === 'sandbox' }" @click="changeView('sandbox')">沙盒排查</button>
    </div>

    <aside v-if="view === 'sandbox'" class="sandbox-retention-note"><b>管理员专用沙盒回放</b><span>用于排查 Bug；每周清理超过 7 天的记录，实际通常保留约 7～14 天，活跃沙盒不清理。玩家无权查看，也不计入战绩、排行与卡牌统计。</span></aside>

    <section class="filter-panel">
      <AdminAccountPicker v-if="view === 'player'" v-model="selectedAccountId" label="玩家" @selected="selectedPlayerName = $event?.username || ''" @change="selectPlayer"/>
      <label v-else>玩家／账号<input v-model="filters.player" placeholder="账号、玩家名或 ID" @keyup.enter="loadMatches(true)"/></label>
      <label v-if="view === 'sandbox'">模式<select disabled><option>沙盒</option></select></label>
      <label v-else>模式<select v-model="filters.mode"><option value="">全部正式模式</option><option value="ranked">排位</option><option value="casual">休闲</option><option value="friendly">好友房</option><option value="tournament">赛事</option></select></label>
      <label>状态<select v-model="filters.status"><option value="">全部状态</option><option value="completed">已结束</option><option value="ongoing">进行中</option><option value="invalid">异常／无效</option></select></label>
      <label>开始日期<input v-model="filters.from" type="date"/></label>
      <label>结束日期<input v-model="filters.to" type="date"/></label>
      <label>主宰编号<input v-model="filters.masterId" placeholder="例如 S01-01M1"/></label>
      <button class="query" :disabled="loading || (view === 'player' && !selectedAccountId)" @click="loadMatches(true)">查询</button>
    </section>

    <p v-if="!allowed" role="alert">当前账号没有对局档案读取权限</p>
    <p v-else-if="listError" role="alert" data-read-state="error" class="archive-scope">{{ listError }}<button @click="loadMatches(!listReady, retryFrom)">重试</button></p>
    <p v-else-if="!listReady && !loading" class="archive-scope">请确认筛选条件后查询。</p>
    <p v-if="listReady" role="status" class="archive-scope">
      符合条件 {{ page.total }} 条 · 已加载 {{ visibleMatches.length }} 条 · {{ page.nextCursor ? '还有更多' : '已到末尾' }}
      <template v-if="pageOffset"> · 从第 {{ pageOffset + 1 }} 页恢复，刷新可回到最新记录</template>
      <template v-if="competitive.length"> · 以下仅统计已加载的排位和赛事</template>
    </p>
    <div v-if="listReady && competitive.length" class="metric-strip">
      <article><small>已结束</small><b>{{ completed.length }}</b><span>排除异常记录</span></article>
      <article><small>异常／无效</small><b>{{ abnormalCount }}</b><span>排位与赛事</span></article>
      <article><small>平均时长</small><b>{{ durationLabel(averageDuration) }}</b><span>已结束且有时长 {{ durations.length }} 场</span></article>
      <article v-if="playerSummary"><small>{{ selectedPlayerName || '玩家' }} · 胜负</small><b>{{ playerSummary.wins }}-{{ playerSummary.losses }}</b><span>{{ playerSummary.games ? (playerSummary.rate * 100).toFixed(1) + '%' : '—' }} 胜率（不含平局）</span></article>
    </div>

    <div class="match-workspace">
      <section class="match-list panel-shell">
        <header><b>{{ view === 'recent' ? '最近记录' : view === 'sandbox' ? '沙盒排查记录' : `${selectedPlayerName || '玩家'}的记录` }}</b><span>按开始时间倒序</span></header>
        <PagedCollection :items="currentItems" :server-page="listPage" :server-total="visibleMatches.length" :page-offset="pageOffset" :busy="loading" @page="listPage = $event" v-slot="{ items: paged12624 }"><button v-for="match in paged12624" :key="match.matchId" class="match-row" :class="{ selected: detail?.summary.matchId === match.matchId || expiredReplayId === match.matchId }" @click="selectMatch(match.matchId)">
          <span class="match-identity"><small>{{ modeLabel(match.modeId) }} · {{ dateLabel(match.startedUtc) }}</small><b><template v-for="(player,index) in match.players" :key="player.accountId || player.displayName"><em v-if="index"> VS </em>{{ player.displayName }}</template></b><code>{{ match.matchId.slice(0, 12) }}</code></span>
          <span class="match-result"><b>{{ statusLabel(match) }}</b><small>{{ durationLabel(match.durationSeconds) }} · {{ match.commandCount }} 次操作</small></span>
          <span class="match-players"><i v-for="player in match.players" :key="`${match.matchId}-${player.accountId}`" :data-result="player.result"><CardImage v-if="player.masterId" :card-id="player.masterId" :alt="player.masterId" intent="thumb"/><em>{{ player.deckName || '未记录牌库' }}</em><b>{{ resultLabel(player.result) }}</b></i></span>
        </button></PagedCollection>
        <div v-if="loading" role="status" data-read-state="loading">正在读取对局档案…</div>
        <div v-else-if="listReady && !visibleMatches.length" class="empty">{{ view === 'sandbox' ? '没有符合条件的沙盒记录' : '没有符合条件的正式对局' }}</div>
        <button v-if="page.nextCursor && !listError" class="load-more" :disabled="loading" @click="loadMatches(false)">加载更早记录</button>
      </section>

      <section class="match-detail panel-shell">
        <div v-if="detailLoading" class="empty">正在读取赛后权威记录…</div>
        <div v-else-if="detailError" class="empty" role="alert"><p>{{ detailError }}</p><button v-if="lastMatchId" @click="selectMatch(lastMatchId)">重试详情</button></div>
        <div v-else-if="expiredReplayId" class="empty expired-replay"><b>回放已过期</b><span>该沙盒记录已超过保留期限，无法继续读取详情或播放回放。</span><code>{{ expiredReplayId }}</code></div>
        <template v-else-if="detail">
          <header class="detail-header"><div><small>{{ modeLabel(detail.summary.modeId) }} · {{ coverageLabel(detail.coverage) }}</small><h3>{{ detail.summary.players.map(player => player.displayName).join(' VS ') }}</h3><p>{{ dateLabel(detail.summary.startedUtc) }} · {{ durationLabel(detail.summary.durationSeconds) }} · {{ statusLabel(detail.summary) }}</p></div><code>{{ detail.summary.matchId }}</code></header>
          <AdminMatchContextLinks :match-id="detail.summary.matchId" :account-id="detail.participants[0]?.accountId || undefined"/>

          <section class="participant-grid">
            <article v-for="participant in detail.participants" :key="participant.playerIndex" class="participant-card">
              <header><CardImage v-if="participant.masterId" :card-id="participant.masterId" :alt="participant.masterId" intent="thumb"/><span><small>玩家 {{ participant.playerIndex + 1 }}</small><b>{{ participant.displayName }}</b><em>{{ participant.deckName }} · {{ resultLabel(participant.result) }}</em></span></header>
              <button v-if="participant.deckCards?.length" class="view-construction" data-ui-contract="match-snapshot-view-construction" @click="deckViewer = participant">查看构筑 <small>{{ participant.deckCards.reduce((sum, card) => sum + card.quantity, 0) }} 张快照</small></button>
              <p v-else class="privacy-note">{{ detail.summary.status === 'ongoing' ? '进行中对局不展示私有构筑。' : '该历史对局没有可靠的完整构筑快照。' }}</p>
            </article>
          </section>

          <DisasterDecisionSummary :summary="detail.disasterSetup" :cards="cards"/>

          <section class="fact-timeline">
            <header><div><h3>结构化对局时间线</h3><p>只使用权威事实，不从中文日志猜测卡牌行为。</p></div><b>{{ detail.cardFacts?.length || 0 }} 条</b></header>
            <ol v-if="detail.cardFacts?.length"><PagedCollection :items="detail.cardFacts.slice(-120)" v-slot="{ items: paged16000 }"><li v-for="fact in paged16000" :key="`${fact.commandSequence}-${fact.kind}-${fact.cardId}-${fact.cardInstanceId}`"><code>#{{ fact.commandSequence }}</code><span><b>{{ factLabel(fact.kind) }}</b><small>回合 {{ fact.round ?? '—' }} · {{ fact.phase || '—' }}</small></span><span v-if="fact.cardId || fact.relatedCardId"><CardImage :card-id="fact.cardId || fact.relatedCardId || ''" :alt="cardById.get(fact.cardId || fact.relatedCardId || '')?.nameZh || fact.cardId || fact.relatedCardId || '卡牌'" intent="thumb"/><em>{{ cardById.get(fact.cardId || fact.relatedCardId || '')?.nameZh || fact.cardId || fact.relatedCardId }}</em></span><strong v-if="fact.amount">{{ fact.amount > 0 ? '+' : '' }}{{ fact.amount }}</strong></li></PagedCollection></ol>
            <div v-else class="empty compact">旧记录尚无结构化卡牌事实；仍可查看赛果和构筑覆盖状态。</div>
          </section>

          <section class="replay-launch"><div><h3>对局回放</h3><p>命令只在点击播放后按页读取，并使用玩家对局记录与 JSON 回放共用的全屏播放器。沙盒排查可读取进行中、已结束或异常记录。</p></div><button :disabled="!canPlayReplay(detail.summary)" @click="playReplay">播放回放</button></section>
        </template>
        <div v-else class="empty">选择一场对局查看玩家、构筑和时间线</div>
      </section>
    </div>
    <DeckSnapshotViewer v-if="deckViewer" :entries="deckViewer.deckCards" :catalog="cards" :master-id="deckViewer.masterId || ''" :title="`${deckViewer.displayName} · ${deckViewer.deckName || '未命名构筑'}`" :deck-name="deckViewer.deckName || `${deckViewer.displayName}的对局构筑`" @close="deckViewer = null" @notice="emit('notice', $event)"/>
  </section>
</template>

<style scoped>
.module-header>button{flex-shrink:0;white-space:nowrap}.archive-scope{line-height:1.7;color:#c8d4d9;overflow-wrap:anywhere}.archive-scope button{margin-left:10px}
.match-admin{display:grid;gap:12px}.module-header,.filter-panel,.metric-strip,.panel-shell,.sandbox-retention-note{border:1px solid #35424a;background:#101821}.module-header{display:flex;align-items:center;justify-content:space-between;padding:18px 20px}.module-header h2{margin:4px 0}.module-header p{margin:0}.module-header button,.filter-panel input,.filter-panel select,.filter-panel button{border:1px solid #4c5961;background:#080e13;color:#fff;padding:9px;font:700 14px 'Microsoft YaHei'}.view-tabs{display:grid;grid-template-columns:repeat(3,1fr);border:1px solid #35424a;background:#080e13}.view-tabs button{padding:13px;border:0;border-bottom:3px solid transparent;background:transparent;color:#87949a;font-weight:900}.view-tabs button.active{border-bottom-color:#d4b65d;background:#201b10;color:#f0d579}.sandbox-retention-note{display:flex;align-items:center;gap:14px;padding:12px 16px;border-color:#66592f;background:#19170f;color:#a7b1b5}.sandbox-retention-note b{flex:none;color:#f0d579}.filter-panel{display:grid;grid-template-columns:minmax(180px,1.4fr) repeat(5,minmax(125px,1fr)) auto;align-items:end;gap:8px;padding:12px}.filter-panel label{display:flex;min-width:0;flex-direction:column;gap:5px;color:#87949a;font-size:14px;font-weight:900}.filter-panel input,.filter-panel select{box-sizing:border-box;min-width:0;width:100%}.filter-panel select:disabled{opacity:1;color:#f0d579}.filter-panel .query{border-color:#91752e;background:#2b220d;color:#f1d471}.metric-strip{display:grid;grid-template-columns:repeat(5,1fr);gap:1px;background:#35424a}.metric-strip article{display:flex;min-height:82px;flex-direction:column;justify-content:flex-end;gap:3px;padding:13px;background:#0c141a}.metric-strip b{font-size:21px}.metric-strip span{color:#77858b;font-size:14px}.match-workspace{display:grid;grid-template-columns:minmax(400px,.82fr) minmax(560px,1.18fr);gap:12px;align-items:start}.panel-shell{min-width:0}.match-list{max-height:calc(100vh - 185px);overflow:auto}.match-list>header{position:sticky;z-index:2;top:0;display:flex;justify-content:space-between;padding:13px;background:#0b1218;border-bottom:1px solid #35424a}.match-list>header span{color:#738087;font-size:14px}.match-row{display:grid;width:100%;grid-template-columns:minmax(190px,1fr) 100px;gap:9px;padding:13px;border:0;border-bottom:1px solid #29353c;background:transparent;color:#fff;text-align:left}.match-row:hover,.match-row.selected{background:#172129}.match-row.selected{box-shadow:inset 3px 0 #d0ae4f}.match-identity{display:flex;min-width:0;flex-direction:column;gap:4px}.match-identity small,.match-result small{color:#76848a;font-size:14px}.match-identity b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.match-identity b em{color:#c8aa52;font-style:normal}.match-identity code{color:#587179;font-size:14px}.match-result{text-align:right}.match-result b,.match-result small{display:block}.match-players{grid-column:1/-1;display:grid;grid-template-columns:1fr 1fr;gap:5px}.match-players i{display:grid;grid-template-columns:25px minmax(0,1fr) auto;align-items:center;gap:6px;padding:5px;border:1px solid #2f3b42;background:#0a1116;font-style:normal}.match-players .l12-card-image{width:25px;height:34px}.match-players em{overflow:hidden;color:#929da0;font-size:14px;font-style:normal;text-overflow:ellipsis;white-space:nowrap}.match-players i[data-result="win"] b{color:#72d1a7}.match-players i[data-result="loss"] b{color:#e7848e}.load-more{width:100%;padding:12px;border:0;background:#182229;color:#d5b85e;font-weight:900}.match-detail{padding:17px}.detail-header{display:flex;align-items:flex-start;justify-content:space-between;gap:12px;padding-bottom:13px;border-bottom:1px solid #35424a}.detail-header h3{margin:5px 0;font-size:18px}.detail-header p{margin:0}.detail-header code{max-width:240px;color:#6e858e;font-size:14px;overflow-wrap:anywhere}.participant-grid{display:grid;grid-template-columns:1fr 1fr;gap:9px;margin-top:12px}.participant-card{min-width:0;padding:12px;border:1px solid #35424a;background:#0a1117}.participant-card>header{display:flex;align-items:center;gap:9px}.participant-card>header .l12-card-image{flex:none;width:42px;height:58px}.participant-card>header span{display:flex;min-width:0;flex-direction:column}.participant-card>header em{color:#829096;font-size:14px;font-style:normal}.view-construction{display:flex;width:100%;align-items:center;justify-content:space-between;margin-top:10px;padding:10px;border:1px solid #7e6b36;background:#231e10;color:#f0d276;font-weight:900}.view-construction small{color:#a99d79!important}.privacy-note{padding:15px;border:1px dashed #435159;color:#87949a}.fact-timeline{margin-top:12px;padding:12px;border:1px solid #35424a;background:#0a1117}.fact-timeline>header{display:flex;align-items:center;justify-content:space-between}.fact-timeline h3{margin:0}.fact-timeline p{margin:3px 0}.fact-timeline>header>b{color:#d8ba63}.fact-timeline ol{max-height:360px;overflow:auto;margin:10px 0 0;padding:0;list-style:none}.fact-timeline li{display:grid;grid-template-columns:50px minmax(120px,.8fr) minmax(150px,1fr) auto;align-items:center;gap:8px;padding:7px;border-top:1px solid #263239}.fact-timeline li>code{color:#6e858e}.fact-timeline li>span{display:flex;min-width:0;align-items:center;gap:7px}.fact-timeline li>span:nth-child(2){align-items:flex-start;flex-direction:column;gap:1px}.fact-timeline li small{color:#66767d!important;letter-spacing:0!important}.fact-timeline li .l12-card-image{flex:none;width:26px;height:36px}.fact-timeline li em{overflow:hidden;font-size:14px;font-style:normal;text-overflow:ellipsis;white-space:nowrap}.fact-timeline li>strong{color:#e5c76c}.replay-launch{display:flex;align-items:center;justify-content:space-between;gap:16px;margin-top:12px;padding:12px;border:1px solid #39474e;background:#080e13}.replay-launch h3{margin:0;color:#d6bd70}.replay-launch p{margin:4px 0 0;color:#7f8d91;font-size:14px}.replay-launch button{flex:none;padding:10px 18px;border:1px solid #b79c4e;background:#2c2612;color:#f4dda0;font-weight:900}.replay-launch button:disabled{cursor:not-allowed;opacity:.35}.empty{display:grid;min-height:170px;place-items:center;color:#718087}.empty.compact{min-height:90px}.expired-replay{align-content:center;gap:8px;text-align:center}.expired-replay b{color:#f0d579;font-size:20px}.expired-replay code{color:#60737b}.privacy-note{font-size:14px}.match-admin small{color:#d5b85e;font:900 14px monospace;letter-spacing:.12em}
@media(max-width:1450px){.filter-panel{grid-template-columns:repeat(4,minmax(130px,1fr))}.match-workspace{grid-template-columns:minmax(360px,.75fr) minmax(520px,1.25fr)}}
@media(max-width:1050px){.match-workspace{grid-template-columns:1fr}.match-list{max-height:520px}.metric-strip{grid-template-columns:repeat(3,1fr)}}
@media(max-width:720px){.filter-panel{grid-template-columns:1fr 1fr}.participant-grid{grid-template-columns:1fr}.metric-strip{grid-template-columns:1fr 1fr}.detail-header{flex-direction:column}.fact-timeline li{grid-template-columns:42px 1fr}.fact-timeline li>span:nth-child(3){grid-column:2}.match-players{grid-template-columns:1fr}}
.match-admin,.match-admin>*{box-sizing:border-box;min-width:0;max-width:100%}.module-header>*,.sandbox-retention-note>*{min-width:0}.module-header button,.filter-panel button,.view-tabs button{max-width:100%;white-space:normal}@container (max-width:720px){.filter-panel{grid-template-columns:1fr 1fr}.participant-grid{grid-template-columns:1fr}.metric-strip{grid-template-columns:1fr 1fr}.detail-header{flex-direction:column}.fact-timeline li{grid-template-columns:42px minmax(0,1fr)}.fact-timeline li>span:nth-child(3){grid-column:2}.match-players{grid-template-columns:1fr}.sandbox-retention-note{align-items:flex-start;flex-direction:column}}
</style>
