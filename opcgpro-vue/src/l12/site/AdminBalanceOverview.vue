<script setup lang="ts">
import CardChoiceField from '../CardChoiceField.vue'
import AdminBalanceCardDrawer from './AdminBalanceCardDrawer.vue'
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows, sortParams } from './analyticsOrder'
import { computed, nextTick, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { PlatformRequestError, adminApi, adminSample, adminStudyDate, authState, getEffectiveOperationsPolicy, hasPermission, platformState } from '../platform'
import { loadDeckCatalog, type DeckCard } from '../decks'
import { percent, compactPoints, rate, summarize, summarizeCards, appliedBalance, balanceDates, emptyReason, emptyCards, versionName, type BalanceCardRow, type BalanceReport, type BalanceSlice, type BalanceScope, type BalanceTarget } from './balanceOverview'
import { asDuration } from './environmentScope'
import { queryMinimum } from './cardHandMetrics'
import { outcomeLabel } from './AnalyticsOutcomes.vue'
import AdminBalanceDrawer from './AdminBalanceDrawer.vue'
import AdminBalanceMatrix from './AdminBalanceMatrix.vue'
import AdminBalanceDaily from './AdminBalanceDaily.vue'
import AdminBalanceResearch from './AdminBalanceResearch.vue'
import AdminBalanceLab from './AdminBalanceLab.vue'

const emit = defineEmits<{ inspect: [target: BalanceTarget] }>()
const report = shallowRef<BalanceReport>()
const catalog = shallowRef(new Map<string,DeckCard>())
const season = ref('')
const name = (id:string) => catalog.value.get(id)?.nameZh || id
const result = computed(() => report.value ? summarize(report.value,name) : null)
const env = computed(() => report.value?.environment)
const settings=ref<InstanceType<typeof AdminBalanceDrawer>>()
const scope = ref<BalanceScope>({from:'',to:'',minimumSample:10,effectVersion:'environment',beijing:!adminSample.until,seasonId:'',excludeOutcomes:''})
const applied = shallowRef<BalanceScope>()
const period = ref<'7'|'30'|'season'|'custom'|'today'>('30')
const busy = ref(false)
const error = ref('')
const mode = ref('全部')
const expanded = ref(false)
const tab = ref('重点关注')
const cardOrder = ref('')
const masterOrder = ref('')
const duelOrder = ref('')
const strengths = computed(()=>rankRows(result.value?.masters || [], tab.value==='主宰分析'?masterOrder.value:'',
  {usage:m=>m.samples, win:m=>m.wr, samples:m=>m.n}))
const matchups = computed(()=>rankRows(result.value?.duels || [], tab.value==='对阵分析'?duelOrder.value:'',
  {win:d=>d.wr, samples:d=>d.n}))
const filter = ref('重点单卡')
const study = ref<HTMLElement>()
const cardMaster = ref('')
const masterOptions = computed(() => [...catalog.value.values()].filter(c => c.cardType === 'master'))
const evidence = shallowRef<BalanceCardRow>()
function selectMaster(id: string) {
  cardMaster.value = id
  filter.value = '重点单卡'
}
function masterCards(id: string) {
  selectMaster(id)
  cardOrder.value = ''
  tab.value = '单卡分析'
  void nextTick(() => {
    study.value?.focus({preventScroll:true})
    study.value?.scrollIntoView({block:'start'})
  })
}
const shown = computed(() => (result.value?.alerts || []).filter(a=>mode.value==='全部' || a.kind===mode.value))
const alertCount = computed(()=> (result.value?.alerts.filter(a=>a.kind!=='单卡').length ?? 0)+(report.value?.alertCount ?? 0))
const groupKeys: Record<string,string> = { '重点单卡':'alerts','双项同向':'agree','上手偏高':'hand-high','上手偏低':'hand-low',
  '携带偏高':'carry-high','携带偏低':'carry-low','无携带对照':'unmatched','高收录缺对照':'common','全部达标卡':'all' }
const slice = shallowRef<BalanceSlice>()
const cardRows = computed(()=>report.value && slice.value ? summarizeCards(slice.value.items,report.value.minimum,name) : [])
const sliceBusy = ref(false)
const sliceError = ref('')
let segment = 0
let sliceRequest:AbortController|undefined
let overviewRequest:AbortController|undefined
let periodTimer:ReturnType<typeof setTimeout>|undefined
function stopPending(){
  clearTimeout(periodTimer)
  overviewRequest?.abort()
  sliceRequest?.abort()
}
async function loadCards(page=1) {
  sliceRequest?.abort()
  const current = ++segment
  evidence.value = undefined
  slice.value = undefined
  sliceError.value = ''
  sliceBusy.value = false
  if (!report.value || !applied.value || tab.value!=='单卡分析') return
  const group = groupKeys[filter.value]!
  const base = report.value
  const masterId = cardMaster.value
  const query = masterId ? {...applied.value, masterId, latest:false, frozen:false, closed:false} : applied.value
  sliceRequest=new AbortController()
  sliceBusy.value = true
  try {
    const rows = await adminApi.balanceCards(query,group,page,masterId ? '' : base.snapshot,sortParams(cardOrder.value),sliceRequest.signal)
    if (current!==segment || disposed) return
    if (rows.group!==group || rows.page!==page || !Array.isArray(rows.items) || rows.items.length>12 ||
      (rows.masterId ?? '') !== masterId || !Number.isSafeInteger(rows.eligibleSamples) || rows.eligibleSamples < 0 ||
      rows.items.some(c => c.sampleSize > rows.eligibleSamples) ||
      (!masterId && (base.scheduled || query.closed) && rows.snapshot!==base.snapshot)) throw new Error('总览已更新，请刷新总览后重试')
    slice.value = rows
  } catch(cause) {
    if(current===segment) sliceError.value = cause instanceof Error ? cause.message : '单卡读取失败'
  } finally { if(current===segment) sliceBusy.value=false }
}
watch([tab,filter,report,cardOrder,cardMaster],()=>void loadCards(),{flush:'post'})
let generation = 0
const showingWeek = ref(false)
let disposed = false
const selected = ref('')
const nearbyIds = ref<string[]>([])
const openedNearby = ref(false)
function clear() {
  selected.value = ''
  nearbyIds.value = []
  stopPending()
  settings.value?.close()
  generation++
  showingWeek.value = false
  report.value = undefined
  applied.value = undefined
  error.value = ''
  busy.value = expanded.value = false
  segment++
  evidence.value = undefined
  slice.value = undefined
}
watch(scope,clear,{deep:true,flush:'sync'})
watch([()=>adminSample.revision,()=>platformState.account?.id,()=>platformState.account?.permissionVersion,
  ()=>platformState.token,()=>authState.verified],clear,{flush:'sync'})
function setPeriod(next: typeof period.value, initial=false) {
  period.value = next
  scope.value.seasonId = next==='season' ? season.value : ''
  if (next==='custom') { clear(); return }
  scope.value.beijing=!adminSample.until
  const dates=balanceDates(adminStudyDate(),next==='today'?1:next==='7'?7:30,scope.value.beijing)
  scope.value.from=next==='season'?'':dates.from
  scope.value.to=next==='season'?'':dates.to
  if(initial) { void readOverview(true); return }
  clear()
  busy.value=true
  periodTimer=setTimeout(()=>{ if(!disposed)void readOverview(false) },160)
}
function load() {
  if(period.value==='today') return setPeriod('today')
  return readOverview(false,true)
}
function apply(data:BalanceReport,query:BalanceScope) {
  // A refresh can change the coordinates without changing any master IDs.
  nearbyIds.value = []
  openedNearby.value = false
  const actual=appliedBalance(data,query)
  scope.value.from=actual.from
  scope.value.to=actual.to
  applied.value=actual
  if (!data.scheduled && ['构筑与组合','单卡热度','环境与节奏'].includes(tab.value)) tab.value='重点关注'
  report.value=data
}
async function readOverview(initial:boolean,refresh=false) {
  scope.value.beijing=!adminSample.until
  scope.value.minimumSample = queryMinimum(scope.value.minimumSample)
  const retain=refresh && !!report.value && !!applied.value && hasPermission('admin.analytics.read')
  if(retain) {
    clearTimeout(periodTimer)
    overviewRequest?.abort()
    settings.value?.close()
    generation++
    error.value=''
  } else clear()
  if (!hasPermission('admin.analytics.read')) { error.value='当前账号无法读取分析'; return }
  if (!scope.value.seasonId && (!scope.value.from || !scope.value.to || scope.value.from>scope.value.to)) {
    error.value='请选择完整的开局日期范围'; return
  }
  const query = {...scope.value,latest:!adminSample.until && (period.value==='30' || period.value==='7') &&
    scope.value.minimumSample===10 && scope.value.effectVersion==='environment' &&
    !scope.value.excludeOutcomes && !scope.value.seasonId}
  const closed=!adminSample.until && (period.value==='30'||period.value==='7') &&
    query.effectVersion==='all' && query.minimumSample===10 && !query.excludeOutcomes && !query.seasonId
  const request = generation
  overviewRequest=new AbortController()
  const signal=overviewRequest.signal
  busy.value = true
  try {
    const data = await adminApi.balanceOverview({...query,closed},signal)
    if (request!==generation || disposed) return
    apply(data,{...query,closed})
  } catch (cause) {
    if (request!==generation || disposed) return
    if (initial && query.latest && cause instanceof PlatformRequestError &&
        cause.status===503 && cause.code==='balance_preparing' && hasPermission('admin.analytics.read')) {
      const week={...query,from:new Date(Date.parse(query.to)-6*86400000).toISOString().slice(0,10)}
      try {
        const fallback=await adminApi.balanceOverview(week,signal)
        if (request!==generation || disposed || !hasPermission('admin.analytics.read')) return
        if (fallback.scheduled) {
          apply(fallback,week)
          period.value='7'
          showingWeek.value=true
          return
        }
      } catch (cause7) {
        if (request!==generation || disposed) return
        if (cause7 instanceof PlatformRequestError && cause7.code!=='balance_preparing') cause=cause7
      }
    }
    if(request===generation){
      const transient=cause instanceof PlatformRequestError && [503,504].includes(cause.status) &&
        ['storage_unavailable','analytics_busy','analytics_timeout','balance_preparing'].includes(cause.code)
      if(retain && !transient)clear()
      const message=cause instanceof PlatformRequestError && cause.code==='storage_unavailable'
        ? '统计读取未完成，存储暂不可用。请稍后重试。关联 ID '+cause.correlationId
        : cause instanceof Error ? cause.message : '总览读取失败，请重试'
      error.value=(retain && transient?'刷新失败，仍显示上次成功读取的结果。':'')+message
    }
  } finally { if (request===generation) busy.value = false }
}
function openList() {
  if(hasPermission('admin.analytics.read')) emit('inspect',{view:'list',scope:{...scope.value}})
}
function inspect(view:BalanceTarget['view'],id?:string,opponent?:string) {
  if (applied.value && hasPermission('admin.analytics.read')) {
    const {frozen,...range}=applied.value
    const masterId = tab.value==='单卡分析' && view==='single' ? cardMaster.value || undefined : undefined
    emit('inspect',{view,id,opponent,scope:range,masterId})
  }
}
function openAlert(row:{kind:string;id:string;opponent?:string}) {
  inspect(row.kind==='主宰'?'master':row.kind==='单卡'?'single':'matrix',row.id,row.opponent)
}
function changeVersion(id:string) {
  scope.value.effectVersion=id
  if (id==='environment' && (period.value==='30'||period.value==='7')) {
    setPeriod(period.value)
  } else void load()
}
const periodLabel = computed(()=>scope.value.seasonId?'本赛季':scope.value.from+' 至 '+scope.value.to)
const rangeLabel = computed(()=>versionName(applied.value?.effectVersion ?? scope.value.effectVersion))
const timeBasis = computed(()=>scope.value.beijing?'北京开局日':'UTC 开局日')
const qualityNote = computed(()=>{
  const r=report.value,q=r?.quality
  if (!r || !q) return ''
  const e=r.environment
  return [e.samples && e.knownPlayerSamples<.8*e.samples?'玩家识别不足 80%':'',
    e.knownPlayerSamples && q.peak>.25*e.knownPlayerSamples?'单人贡献超过 25%':'',
    q.inclusions && q.handKnown<.8*q.inclusions?'上手覆盖不足 80%':''].filter(Boolean).join(' · ')
})
function changeFilter(change:Pick<BalanceScope,'excludeOutcomes'> | Pick<BalanceScope,'minimumSample'>) {
  // Editing the displayed result must not silently switch a fallback to the live build.
  const version = report.value?.fallbackFrom && applied.value ? applied.value.effectVersion : scope.value.effectVersion
  scope.value = { ...scope.value, ...change, effectVersion:version }
  void load()
}
const bubbles = computed(()=>{
  const all = result.value?.masters || []
  const max = Math.max(.35,...all.map(m=>m.share))
  return all.filter(m=>m.wr!=null).map(m=>({...m,
    x:7+86*m.share/max,y:92-84*m.wr!,size:Math.min(42,19+Math.sqrt(m.n)/2)}))
})
// Keep exact coordinates. Rounded display percentages can coincide for different data.
const points = computed(() => {
  const groups = new Map<string, typeof bubbles.value>()
  for (const b of bubbles.value) {
    const key = b.x + '/' + b.y
    const group = groups.get(key)
    if (group) group.push(b)
    else groups.set(key, [b])
  }
  return Array.from(groups, ([key, members]) => {
    const first = members[0]
    const label = members.length === 1 ? first.title + ' ' + first.metric
      : '同一坐标，' + members.length + ' 位主宰，' + first.metric + '，选择要查看的主宰'
    return { key, members, first, label, size: members.length === 1 ? first.size : 42 }
  })
})
const hasSharedPoints = computed(() => points.value.length < bubbles.value.length)
type PlotPoint = typeof points.value[number]
const activePoint = computed(() => points.value.find(p => p.members.some(m => m.id === selected.value)) ?? points.value[0])
const hover = computed(() => activePoint.value?.members.find(m => m.id === selected.value) ?? activePoint.value?.first)
const choices = ref<HTMLElement>()
const choiceMembers = computed(() => nearbyIds.value.length
  ? bubbles.value.filter(b => nearbyIds.value.includes(b.id))
  : activePoint.value?.members ?? [])

function previewPoint(point: PlotPoint) {
  if (activePoint.value !== point) {
    nearbyIds.value = []
    selected.value = point.first.id
  }
}
function hoverPoint(point: PlotPoint) {
  // Moving across the plot must not remove a focused choice on the way to the list.
  if (!choices.value?.contains(document.activeElement)) previewPoint(point)
}
function openPoint(point: PlotPoint, event: MouseEvent) {
  previewPoint(point)
  // A different point can be hidden under this button on narrow screens.
  // Use the rendered plot size only for hit testing. Never round or merge the statistics.
  const plot = (event.currentTarget as HTMLButtonElement).parentElement!
  const width = plot.clientWidth, height = plot.clientHeight
  const covered = bubbles.value.filter(b => Math.hypot(
    (b.x - point.first.x) * width / 100, (b.y - point.first.y) * height / 100,
  ) <= point.size / 2 + 0.5)
  nearbyIds.value = covered.length > point.members.length ? covered.map(b => b.id) : []
  // Keep the same height until a new report arrives, including focus changes
  // between pointer down and click when leaving the choice list.
  if (nearbyIds.value.length) openedNearby.value = true
  if (choiceMembers.value.length === 1) inspect('master', point.first.id)
  else void nextTick(() => choices.value?.querySelector<HTMLButtonElement>('button[aria-pressed=true]')?.focus())
}
function inspectMember(id: string) {
  selected.value = id
  inspect('master', id)
}
onMounted(()=>{
  setPeriod('30',true)
  void loadDeckCatalog().then(items=>{ if (!disposed) catalog.value=new Map(items.map(c=>[c.id,c])) }).catch(()=>{})
  if (adminSample.info) season.value=adminSample.info.season
  else void getEffectiveOperationsPolicy().then(p=>{if(!disposed) season.value=p.season?.id || ''}).catch(()=>{})
})
onBeforeUnmount(()=>{disposed=true;clear()})
</script>

<template>
  <section class="balance" aria-label="卡牌数据平衡性总览">
    <header class="head">
      <div><small>卡牌数据　/　有效排位</small><h2>平衡性总览</h2></div>
      <div class="tools">
        <button v-for="p in (['7','30','today','season','custom'] as const)" :key="p" :aria-pressed="period===p"
          :disabled="p==='season'&&!season" @click="setPeriod(p)">{{ p==='today'?'今日实时':p==='season'?'本赛季':p==='custom'?'自定义':'近 '+p+' 日' }}</button>
        <button :disabled="busy" @click="load">{{ busy?'读取中…':'刷新' }}</button>
      </div>
    </header>
    <div v-if="period==='custom'" class="tools">
      <input type="date" v-model="scope.from" aria-label="开始日期"/><span>至</span>
      <input type="date" v-model="scope.to" aria-label="结束日期"/><button @click="load">应用日期</button>
    </div>
    <div class="scope">
      <span>{{ periodLabel }} · {{ timeBasis }} · {{ outcomeLabel(scope.excludeOutcomes) }}</span>
      <div class="tools">
        <button aria-haspopup="dialog" @click="settings?.open('versions')">版本 · {{ rangeLabel }} ›</button>
        <button aria-haspopup="dialog" @click="settings?.open('quality')">样本质量与口径 ›</button>
      </div>
    </div>
    <AdminBalanceDrawer ref="settings" :scope="scope" :active="applied" :report="report"
      @version="changeVersion" @outcomes="changeFilter({excludeOutcomes:$event})" @minimum="changeFilter({minimumSample:$event})"/>
    <p v-if="busy" role="status">{{report?'正在刷新，当前显示上次读取的结果。':'正在核对主宰、对阵和全池单卡…'}}</p>
    <p v-else-if="error" role="alert">{{ error }} <button @click="load">重试</button> <button @click="openList">查看卡牌清单</button></p>
    <template v-if="report && result && env">
      <p v-if="report.previous" role="status">本期仍在整理，当前显示上一期，统计截至 {{ report.through }}（{{ timeBasis }}）。</p>
      <p v-if="showingWeek" role="status" class="tools">近 30 日尚未整理好，当前显示已整理的近 7 日。<button @click="setPeriod('30')">重新查看近 30 日</button></p>
      <p v-if="report.fallbackFrom" role="status" class="notice">当前平衡环境尚无纳入样本，已显示最近有样本的{{ rangeLabel }}。
        <button @click="changeVersion('current')">仅看当前构建</button>
      </p>
      <p v-if="period==='today'" role="status" class="notice">今日实时观察 · 当日尚未结束，样本可能继续增加。仅供跟踪，不计作完整日。</p>
      <p v-if="applied?.effectVersion==='all'" role="status" class="notice">全部已记录版本 · 共 {{ report.versionScope.environment.versions }} 个构建。跨版本结果仅供描述，勿据此判断当前强度。{{applied.closed?'已结束周期按需汇总，最多复用 3 分钟。':''}}</p>
      <small>{{ report.scheduled?'每日北京时间 05:00 整理 · 生成于':'按所选条件整理' }}　{{ new Date(report.generated).toLocaleString('zh-CN',{timeZone:'Asia/Shanghai',hour12:false}) }} 北京时间 · 详情按当前记录复核</small>
      <div class="stats">
        <div><small>{{ tab==='单卡分析' && cardMaster ? '全环境有效排位' : '有效排位' }}</small><strong>{{ env.matches }} 场</strong>{{ env.samples }} 份参赛方</div>
        <div><small>已知玩家</small><strong>{{ env.distinctPlayers }} 人</strong>未知 {{ env.samples-env.knownPlayerSamples }} 份</div>
        <div :class="{warm:(result.first??0)>=.53}"><small>先手胜率</small><strong>{{ percent(result.first) }}</strong>{{ env.firstSamples }} 份</div>
        <div><small>平均时长</small><strong>{{ asDuration(env.averageSeconds) }}</strong>{{ env.timedMatches }} 场可计时</div>
        <div :class="{warm:(result.topShare??0)>=.5}"><small>前三主宰占比</small><strong>{{ percent(result.topShare) }}</strong>共 {{ result.masters.length }} 名主宰</div>
      </div>
      <p v-if="qualityNote" class="notice">样本提示　{{ qualityNote }} <button @click="settings?.open('quality')">查看依据</button></p>
      <nav class="tools views" aria-label="平衡分析视图">
        <button v-for="t in ['重点关注','主宰分析','单卡分析','对阵分析']" :key="t" :aria-pressed="tab===t" @click="tab=t">{{ t }}</button>
        <template v-if="report.scheduled">
          <button v-for="t in ['单卡热度','构筑与组合','环境与节奏']" :key="t" :aria-pressed="tab===t" @click="tab=t">{{ t }}</button>
        </template>
        <button :aria-pressed="tab==='禁限研究'" @click="tab='禁限研究'">禁限研究</button>
        <button @click="inspect('disaster')">天灾分析 ↗</button><button @click="inspect('list')">卡牌清单 ↗</button>
      </nav>
      <AdminBalanceLab v-if="applied && tab==='禁限研究'" :key="report.snapshot" :scope="applied" :catalog="catalog" :expected="env.samples" @card="inspect('single',$event)"/>
      <section v-if="!env.matches" role="status" class="box">
        <h3>暂无可分析的排位对局</h3>
        <p>{{ emptyReason(report) }}</p>
        <p v-if="Number.isSafeInteger(report.outcomes.visible)">可见 {{ report.outcomes.visible }} 场 · 可分析胜负 {{ report.outcomes.eligible }} 场 · 本次纳入 {{ env.matches }} 场</p>
        <div class="tools">
          <button v-if="period!=='today'" @click="setPeriod('today')">查看今日实时</button>
          <button @click="settings?.open('versions')">选择历史环境</button>
          <button @click="settings?.open('quality')">查看样本去向</button>
        </div>
      </section>
      <section v-else-if="tab==='重点关注'" class="box">
        <header><h3>设计组重点关注 · {{ alertCount }}</h3>
          <div class="tools"><button v-for="k in ['全部','主宰','单卡','对阵']" :key="k" :aria-pressed="mode===k" @click="mode=k;expanded=false">{{ k }} {{ k==='全部'?alertCount:k==='单卡'?report.alertCount:result.alerts.filter(a=>a.kind===k).length }}</button></div>
        </header>
        <p>已收录 {{ report.total }} 张 · 上手可比 {{ report.handCount }} 张 · 携带可比 {{ report.carriedCount }} 张<template v-if="report.quality"> · 两项均可比 {{ report.quality.bothCount }} 张</template>。仅供筛查。</p>
        <button v-for="a in shown.slice(0,expanded?shown.length:5)" :key="a.kind+a.title+a.id" class="row" @click="openAlert(a)">
          <span class="who">
            <span><small :class="a.priority===2?'high':'warm'">{{ a.priority===2?'重点':'观察' }} · {{ a.kind }}</small><b><AnalyticsCard :id="a.id" :name="name(a.id)" :url="catalog.get(a.id)?.imageUrl"/>
                <template v-if="'opponent' in a"> 对 <AnalyticsCard :id="a.opponent" :name="name(a.opponent)" :url="catalog.get(a.opponent)?.imageUrl"/></template></b></span></span>
          <span><b>{{ a.reason }}</b><small>{{ a.evidence }} · {{ a.n }} 份</small></span>
          <span class="measure">{{ a.metric }} ›</span>
        </button>
        <p v-if="!shown.length">当前分组没有达到观察线的对象。样本不足的项目暂不判断。</p>
        <button v-if="shown.length>5" class="more" @click="expanded=!expanded">{{ expanded?'收起':'展开本页 '+shown.length+' 项' }}</button>
        <button v-if="report.alertCount>5 && (mode==='全部'||mode==='单卡')" @click="masterCards('')">查看全部 {{ report.alertCount }} 张重点单卡</button>
      </section>
      <AdminBalanceDaily v-if="env.matches && applied?.beijing && tab==='重点关注'" :report="report" :scope="applied" :key="report.snapshot"/>
      <AdminBalanceMatrix v-if="env.matches && tab==='对阵分析'" :report="report" :name="name" :key="report.snapshot"
        @inspect="(id,opponent)=>inspect('matrix',id,opponent)"/>
      <AdminBalanceResearch v-if="env.matches && applied && report.scheduled && ['主宰分析','单卡热度','构筑与组合','环境与节奏'].includes(tab)"
        :report="report" :scope="applied" :name="name" :tab="tab" @card="inspect('single',$event)" @master="inspect('master',$event)" @master-cards="masterCards"/>
      <p v-if="!report.scheduled && tab==='主宰分析'">主宰趋势、单卡热度、构筑与组合和节奏仅在正式数据的默认近 7 日、30 日定时总览提供。</p>
      <section v-if="env.matches && tab==='单卡分析'" ref="study" tabindex="-1" class="box card-study" aria-label="单卡胜率对照">
        <header>
          <h3>单卡胜率对照 · {{ slice?.total ?? '—' }}</h3>
          <div class="tools">
            <span>使用方主宰</span>
            <CardChoiceField :model-value="cardMaster" @update:model-value="selectMaster" label="使用方主宰"
              placeholder="全部主宰" :cards="masterOptions" compact/>
            <button @click="inspect('single')">选择单卡 ↗</button>
          </div>
        </header>
        <p v-if="slice" class="card-population">
          <strong>{{ cardMaster ? name(cardMaster) : '全部主宰' }} · 有效参赛 {{ slice.eligibleSamples }} 份</strong>
          <span>达标 {{ slice.cardCount }} 张 · 重点 {{ slice.alertCount }} 张</span>
          <small v-if="cardMaster || slice.snapshot!==report.snapshot">按所选范围重算于 {{ new Date(slice.generated).toLocaleString('zh-CN') }}</small>
        </p>
        <div class="tools">
          <button v-for="(_,k) in groupKeys" :key="k" :aria-pressed="filter===k" @click="filter=String(k)">
            {{ k }}{{ k==='高收录缺对照' && slice ? ' · '+slice.commonCount : '' }}
          </button>
        </div>
        <p v-if="filter==='高收录缺对照'">收录率至少 80%，同条件未携带不足 {{ report.minimum }} 份。常用程度不能证明强度。</p>
        <div class="card-population">
          <AnalyticsSort label="单卡对照" v-model="cardOrder" :options="{'samples':'收录率 / 样本数','win-rate':'携带胜率',iwd:'上手差',delta:'携带差',coverage:'有效覆盖率'}"/>
          <small>差值单位为百分点 · 对照每组至少 {{ report.minimum }} 份 · 点击查看依据</small>
        </div>
        <p v-if="sliceBusy" role="status">读取单卡摘要…</p>
        <p v-if="sliceError" role="alert">{{ sliceError }} <button @click="load()">刷新总览</button></p>
        <template v-if="slice && cardRows.length">
          <div class="card-grid card-head" aria-hidden="true">
            <span>卡牌与关注理由</span><span>收录率</span><span>携带胜率</span><span>携带差</span><span>上手差</span><span>携带份数</span>
          </div>
          <button v-for="c in cardRows" :key="c.id" class="card-grid cards" @click="evidence=c">
            <span class="card-identity">
              <AnalyticsCard :id="c.id" :name="name(c.id)" :url="catalog.get(c.id)?.imageUrl"/>
              <small :class="{warm:c.reason}">{{ c.agrees ? '双项同向 · ' : '' }}{{ c.reason || c.evidence }}</small>
              <small v-if="c.n>=slice.eligibleSamples*.8 && (c.compared??0)<report.minimum">高收录缺对照</small>
            </span>
            <span><small>收录率</small>{{ percent(c.n/slice.eligibleSamples) }}</span>
            <span><small>携带胜率</small>{{ percent(rate(c.wins,c.n,report.minimum)) }}</span>
            <span :class="{high:(c.delta??0)>=.05,cool:(c.delta??0)<=-.05}"><small>携带差</small>{{ compactPoints(c.delta) }}</span>
            <span :class="{high:(c.hand??0)>=.08,cool:(c.hand??0)<=-.08}"><small>上手差</small>{{ compactPoints(c.hand) }}</span>
            <span><small>携带份数</small>{{ c.n }}</span>
          </button>
        </template>
        <p v-else-if="slice" role="status">{{ emptyCards(slice,report.minimum,slice.group) }}
          <button v-if="slice.cardCount && filter!=='全部达标卡'" @click="filter='全部达标卡'">查看全部达标卡</button>
          <button v-if="cardMaster && !slice.cardCount" @click="selectMaster('')">查看全部主宰</button>
        </p>
        <AdminBalanceCardDrawer v-if="evidence && slice" :card="evidence" :name="name(evidence.id)"
          :url="catalog.get(evidence.id)?.imageUrl" :master="cardMaster ? name(cardMaster) : '全部主宰'"
          :samples="slice.eligibleSamples" :minimum="report.minimum" :period="periodLabel" :version="rangeLabel"
          @close="evidence=undefined" @detail="inspect('single',$event)"/>
        <div v-if="slice && slice.total>12" class="tools">
          <button :disabled="slice.page===1" @click="loadCards(slice.page-1)">上一页</button>
          第 {{ slice.page }} / {{ Math.ceil(slice.total/12) }} 页
          <button :disabled="slice.page*12>=slice.total" @click="loadCards(slice.page+1)">下一页</button>
        </div>
      </section>
      <div v-if="env.matches && (tab==='重点关注'||tab==='主宰分析')" class="columns">
        <section class="box">
          <header><h3>使用率与非镜像胜率</h3><button @click="inspect('master')">构筑与主宰 ↗</button></header>
          <p>横轴为使用率，气泡大小表示非镜像份数。仅展示达标主宰。</p>
          <div v-if="bubbles.length" class="plot" :class="{ 'shared-plot': hasSharedPoints || openedNearby }">
            <span class="axis">50%</span><span class="xaxis">使用率 →</span>
            <button v-for="point in points" :key="point.key" type="button"
              :class="{ picked: activePoint === point, grouped: point.members.length > 1, high:point.members.length === 1 && (point.first.wr ?? 0) >= .55, cool:point.members.length === 1 && (point.first.wr ?? 1) <= .45 }"
              :style="{ left:point.first.x+'%', top:point.first.y+'%', width:point.size+'px', height:point.size+'px' }"
              :aria-label="point.label" :title="point.label"
              @focus="previewPoint(point)" @mouseenter="hoverPoint(point)"
              @click="openPoint(point, $event)">{{ point.members.length > 1 ? point.members.length : point.first.title.slice(0,1) }}</button>
          </div>
          <p v-if="hover">{{ hover.title }}　{{ hover.metric }}　{{ hover.n }} 份</p>
          <p v-else>非镜像样本不足 {{ report.minimum }} 份，暂不绘制。</p>
          <div v-if="choiceMembers.length > 1" ref="choices" class="point-choices" role="group"
            :aria-label="nearbyIds.length ? '位置相近的主宰' : '同一坐标的主宰'">
            <div><strong>{{ nearbyIds.length ? '位置相近' : '同一坐标' }} · {{ choiceMembers.length }} 位主宰</strong><small>选择要查看的主宰</small></div>
            <button v-for="member in choiceMembers" :key="member.id" type="button"
              :aria-pressed="hover?.id === member.id" @click="inspectMember(member.id)">
              <AnalyticsCard :id="member.id" :name="member.title" :url="catalog.get(member.id)?.imageUrl"/>
              <small v-if="nearbyIds.length">{{ member.metric }}</small>
              <span v-if="hover?.id === member.id" aria-hidden="true">✓</span>
            </button>
          </div>
        </section>
        <section class="box">
          <header><h3>主宰强度</h3><button v-if="tab!=='主宰分析'" @click="tab='主宰分析'">全部主宰</button></header>
          <AnalyticsSort v-if="tab==='主宰分析'" label="主宰强度" v-model="masterOrder" :options="{usage:'使用率',win:'非镜像胜率',samples:'非镜像样本数'}"/>
          <div v-for="m in strengths.slice(0,tab==='主宰分析'?undefined:5)" :key="m.id" class="master-line">
            <button class="mini" @click="inspect('master',m.id)">
              <b><AnalyticsCard :id="m.id" :name="name(m.id)" :url="catalog.get(m.id)?.imageUrl"/></b><span>{{ m.metric }}</span><small>{{ m.evidence }} · {{ m.note }}</small>
            </button>
            <button v-if="tab==='主宰分析'" :aria-label="name(m.id)+'的重点单卡'" @click="masterCards(m.id)">看单卡</button>
          </div>
        </section>
      </div>
      <section v-if="env.matches && (tab==='对阵分析'||tab==='重点关注')" class="box">
        <header><h3>极端对阵 · {{ result.duels.length }}</h3><button @click="inspect('matrix')">全宽对阵矩阵 ↗</button></header>
        <AnalyticsSort v-if="tab==='对阵分析'" label="极端对阵" v-model="duelOrder" :options="{win:'对阵胜率',samples:'样本数'}"/>
        <button v-for="d in matchups.slice(0,tab==='对阵分析'?undefined:4)" :key="d.id+d.opponent" class="row" @click="openAlert(d)">
          <b><AnalyticsCard :id="d.id" :name="name(d.id)"/> 对 <AnalyticsCard :id="d.opponent" :name="name(d.opponent)"/></b><span>{{ d.metric }}</span><small>{{ d.note }}</small>
        </button>
        <p v-if="!result.duels.length">尚无满 {{ report.minimum }} 份且优势方胜率达到 65% 的对阵。</p>
      </section>
    </template>
    <p v-else>已更改条件，请应用或刷新。</p>
  </section>
</template>
<style scoped>
.balance{color:#e2ecef;display:grid;gap:12px;min-width:0;grid-template-columns:minmax(0,1fr);font-size:14px;line-height:1.5;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.balance *{box-sizing:border-box;min-width:0}
.head,.scope,.box header,.tools,.who{display:flex;align-items:center;gap:8px;flex-wrap:wrap}
.head,.scope,.box header{justify-content:space-between}
h2,h3,p{margin:0}h2{font-size:24px}h3{font-size:16px;color:#f1d399}
p,.scope,small,.stats>div{font-size:13px;color:#a9bbc4}small,b{display:block}
.notice{padding:8px 12px;border-left:3px solid #cfab61;color:#f1d399;background:#312b20;line-height:1.6}
.notice button{margin:2px 6px}.balance .scope{color:#b8cdd6}
button,input{color:#d2e2e7;border:1px solid #364953;border-radius:6px;background:#10202a;cursor:pointer;padding:7px 11px;font:inherit;max-width:100%}
input{color-scheme:dark}input[type=number]{width:88px}button:disabled{opacity:.55;cursor:default}
button:hover:not(:disabled),button[aria-pressed=true]{border-color:#4b9d9a;color:#a1f0e3;background:#123438}
button:focus-visible,input:focus-visible,summary:focus-visible{outline:2px solid #ffda8c;outline-offset:2px}
.tools{gap:5px}.views button[aria-pressed=true]{background:#362d20;border-color:#937747;color:#f5d795}
.stats,.columns{display:grid;gap:10px;grid-template-columns:repeat(5,minmax(0,1fr))}.columns{grid-template-columns:repeat(2,minmax(0,1fr))}
.stats>div,.box{border:1px solid #30444e;background:linear-gradient(125deg,#142732,#0b161f);border-radius:10px;padding:12px 15px}
.stats strong{display:block;color:#edf6f9;font-size:clamp(20px,2vw,26px);line-height:1.6}
.stats .warm strong,.warm,.measure{color:#f1c985}.high{color:#ff9789}.cool{color:#8fd3fb}
.box{display:flex;flex-direction:column;gap:8px}
.row,.mini{display:grid;align-items:center;grid-template-columns:1fr 1.8fr 1.35fr;gap:6px 14px;color:#dcebef;text-align:left;width:100%;border:none;border-top:1px solid #2a3e48;border-radius:0;background:transparent;padding:10px 4px}
.who{flex-wrap:nowrap}.who>span,.row>b,.mini>b{min-width:0;overflow-wrap:anywhere}
.mini{grid-template-columns:1fr auto;padding:6px 0}.mini small{grid-column:1/-1}
.more{align-self:center}.measure{text-align:right}
.master-line{display:flex;align-items:center;gap:8px}.master-line>button:last-child:not(.mini){flex:none}
.card-study{gap:10px;scroll-margin-top:16px}.card-population{display:flex;align-items:center;justify-content:space-between;gap:6px 14px;flex-wrap:wrap}
.card-population strong{color:#dcebef}.card-population>span{margin-right:auto}
.card-grid{display:grid;grid-template-columns:minmax(210px,2.8fr) repeat(5,minmax(0,1fr));gap:10px;align-items:center;text-align:right;padding:0 10px}
.card-grid>:first-child{text-align:left}.card-head{font-size:13px;color:#a9bbc4}
.cards{width:100%;background:transparent;border:0;border-top:1px solid #2a3e48;border-radius:0;padding-block:9px;margin-top:-8px}
.card-identity{display:flex;align-items:center;flex-wrap:wrap;gap:4px 12px}
@media(min-width:801px){.cards>span:not(:first-child) small{position:absolute;width:1px;height:1px;clip-path:inset(50%);overflow:hidden}}
@media(max-width:800px){.card-head{display:none}.cards{grid-template-columns:repeat(5,minmax(0,1fr));gap:6px;text-align:left;padding-inline:2px}.card-identity{grid-column:1/-1}}
@media(max-width:460px){.cards{grid-template-columns:repeat(3,minmax(0,1fr))}.card-study .tools{max-width:100%}}
.plot{position:relative;min-height:210px;flex:1;background:linear-gradient(#2a414733 50%,#13232f44 50%),repeating-linear-gradient(to right,#435c643d 0 1px,transparent 1px 20%);border-left:1px solid #59717a;border-bottom:1px solid #59717a;margin:8px}
.axis,.xaxis{position:absolute;color:#91abb6;font-size:12px}.axis{top:50%;border-top:1px dashed #516873;width:100%}.xaxis{bottom:0;right:0}
.plot button{position:absolute;transform:translate(-50%,-50%);border:1px solid currentColor;border-radius:50%;padding:0;background:#19313a;font-size:12px}
.plot button.picked{z-index:2;box-shadow:0 0 0 3px #f3d99766}
/* The choice list must not resize the plot between pointer enter and click. */
.plot.shared-plot { flex: 0 0 clamp(210px, 26dvh, 280px); }
.plot button.grouped {
  z-index: 4;
  background: var(--l12-vault-chamfer);
  color: #31230f;
  border: 2px solid #f9dba0;
  box-shadow: 0 0 0 3px #08131c, 0 0 16px #edbf6e66;
  font-size: 18px;
  font-weight: 800;
  box-sizing: border-box;
}
.point-choices {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 134px), 1fr));
  gap: 7px;
  border-top: 1px solid #78989d66;
  padding-top: 12px;
}
.point-choices > div {
  grid-column: 1 / -1;
  display: flex;
  flex-wrap: wrap;
  justify-content: space-between;
  align-items: center;
  gap: 5px;
  color: #ffdfa5;
}
.point-choices button {
  display: flex;
  gap: 4px;
  justify-content: space-between;
  align-items: center;
  padding: 6px;
  min-width: 0;
  min-height: 56px;
  color: #e6eef4;
  background: var(--l12-vault-control);
  border: 1px solid #80a3bb77;
  font-size: 14px;
  scroll-margin-block: 76px 16px;
}
.point-choices button:has(> small) { flex-wrap: wrap; }
.point-choices button > small { order: 1; width: 100%; text-align: left; line-height: 1.4; }
.point-choices button[aria-pressed=true] {
  border-color: #8ce2d6;
  background: linear-gradient(120deg,#204958,#153040);
  color: #9cf4e6;
  box-shadow: inset 3px 0 #8cdccf;
}
.plot button:focus-visible, .point-choices button:focus-visible { outline: 2px solid #ffe5ae; outline-offset: 2px; }
@media(max-width:1050px){.stats{grid-template-columns:repeat(3,minmax(0,1fr))}.columns{grid-template-columns:1fr}.row{grid-template-columns:1fr 1.6fr}.row>:nth-child(3){grid-column:1/-1;text-align:left}}
@media(max-width:620px){.stats{grid-template-columns:repeat(2,minmax(0,1fr))}.stats>div:last-child{grid-column:1/-1}.row,.mini{grid-template-columns:1fr}.box,.stats>div{padding:10px}.tools button{padding:7px 8px}.balance{gap:8px}.stats{gap:5px}.stats>div{padding:6px 9px}.stats strong{font-size:18px}.stats>div:last-child{display:flex;align-items:center;justify-content:space-between}.head h2{font-size:21px}.row small{line-height:1.55}}
@media(max-width:620px){
  .head .tools,.views{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));width:100%}
  .head .tools button,.views button{padding-inline:3px}
  .head>div:first-child{display:flex;flex-wrap:wrap;gap:5px 12px;align-items:baseline}
  .head>div:first-child small{order:2}
  .stats>div:last-child{flex-wrap:wrap}
}
</style>
