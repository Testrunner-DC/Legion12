<script setup lang="ts">
import { masterBackdrop } from '@/l12/masterBackdrop'
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, nextTick, watch } from 'vue'
import { useRoute } from 'vue-router'
import { publicTournamentApi, platformRequest, type PublicTournamentDetail } from '../platform'
import { tournamentResultText } from '../tournamentLabels'
import { awardFor, rankText, share, summary, type Participant } from './tournamentReview'
import TournamentAwardDeck from './TournamentAwardDeck.vue'

const props = defineProps<{ code: string; version?: number; authenticated?: boolean; initial?: PublicTournamentDetail }>()
const route = useRoute()
const report = shallowRef<PublicTournamentDetail>()
const status = ref('')
const labels = shallowRef(new Map<string,string>())
const returnTable = ref(Number(route.query?.table) || 0)
const page = ref<'rounds'|'people'>('rounds')
const selected = ref(Number(route.query?.round) || 0)
const expanded = ref(false)
const player = ref('')
const panel = ref<HTMLElement>()
let generation = 0
let opener: HTMLElement | undefined
type Recording = { round:number; table:number; current:boolean; matchId?:string; availability?:string }
const recordings = shallowRef<Recording[]>([])
const recordingError = ref(false)
const rounds = computed(() => [...(report.value?.rounds ?? [])].sort((a,b) => b.number-a.number))
const round = computed(() => rounds.value.find(r => r.number === selected.value) ?? rounds.value[0])
const people = computed(() => (report.value?.participants ?? []).filter(p => p.status !== 'waitlisted')
  .sort((a,b) => (a.finish?.finalRank ?? Infinity) - (b.finish?.finalRank ?? Infinity)))
const metrics = computed(() => report.value && summary(report.value))
const confirmed = computed(() => people.value.filter(p => p.finish?.finalRank && !p.finish.exit
  && ['final', 'swiss'].includes(p.finish.stage)))
const awards = computed(() => people.value.filter(p => awardFor(report.value!,p)))
const active = computed(() => awards.value.find(p => identity(p) === player.value))
const names = computed(() => {
  const result = new Map<string,Participant>()
  for (const p of awards.value) if (people.value.filter(other => other.name === p.name).length === 1) result.set(p.name,p)
  return result
})
function identity(p:Participant) {
  // In memory only. No deck body, participant name or private id in navigation state.
  return JSON.stringify([p.name,p.finish?.finalRank,p.awardList])
}
function placing(p:Participant) {
  const rank = p.finish?.finalRank
  return (rank && confirmed.value.includes(p) && confirmed.value.filter(x => x.finish?.finalRank === rank).length > 1 ? '并列' : '') + rankText(p.finish)
}
function resultText(m: PublicTournamentDetail['rounds'][number]['matches'][number]) {
  if (m.status !== 'completed') return '未决'
  const winner = m.result === 'player-a' ? m.playerAName : m.result === 'player-b' ? m.playerBName : undefined
  return winner ? winner + ' 获胜' : tournamentResultText(m.result) || '未公布'
}
function recording(table:number) {
  return recordings.value.find(r => r.round === round.value?.number && r.table === table && r.current)
}
function reset() {
  generation++
  report.value = undefined
  recordings.value = []
  player.value = ''
  opener = undefined
}
async function refresh(fresh = true) {
  const seq = ++generation
  try {
    const data = fresh || !props.initial ? await publicTournamentApi.getByCode(props.code) : props.initial
    if (seq !== generation) return false
    if (data.status !== 'completed' || data.code !== props.code || data.registrationVisibility !== 'public') {
      reset()
      status.value = '本场未公开选手资料与牌表。'
      return false
    }
    report.value = data
    if (returnTable.value) {
      expanded.value = true
      const table = returnTable.value
      returnTable.value = 0
      await nextTick()
      panel.value?.querySelector<HTMLElement>('[data-result-table="' + table + '"]')?.focus()
    }
    if (player.value && !active.value) {
      player.value = ''
      status.value = '该参赛版本已不再公开，已关闭牌表。'
      return false
    }
    status.value = ''
    return true
  } catch {
    if (seq === generation) { reset(); status.value = '暂时无法核对公开赛果。' }
    return false
  }
}
async function readReplays() {
  recordings.value = []
  if (!props.authenticated) return
  const seq = generation
  try {
    const data = await platformRequest<Recording[]>('/api/tournaments/code/' + encodeURIComponent(props.code) + '/replays', {cache:'no-store'})
    if (seq === generation) { recordings.value = data; recordingError.value = false }
  } catch { if (seq === generation) recordingError.value = true }
}
async function reload(initial = false) {
  if (document.hidden) { reset(); return }
  if (await refresh(!initial)) await readReplays()
}
function invalidate() {
  reset()
  void reload()
}
function visibility() { void reload() }
watch(() => [props.code, props.version, props.initial], () => { reset(); void reload(true) }, {immediate:true,flush:'sync'})
onMounted(() => {
  void import('../decks').then(m => m.loadDeckCatalog()).then(cards => {
    labels.value = new Map(cards.map(c => [c.id,c.nameZh]))
  }).catch(() => { /* Card numbers remain legible offline. */ })
  document.addEventListener('visibilitychange', visibility)
  window.addEventListener('pageshow',visibility)
  window.addEventListener('pagehide',reset)
  window.addEventListener('l12-resource-tournaments', invalidate)
})
onBeforeUnmount(() => {
  reset()
  document.removeEventListener('visibilitychange',visibility)
  window.removeEventListener('pageshow',visibility)
  window.removeEventListener('pagehide',reset)
  window.removeEventListener('l12-resource-tournaments', invalidate)
})
async function open(p:Participant,event:MouseEvent) {
  opener = event.currentTarget as HTMLElement
  const key = identity(p)
  if (!await refresh()) return
  if (!awards.value.some(x => identity(x) === key)) { status.value = '公开授权已变更，无法打开这份牌表。'; return }
  player.value = key
  await nextTick()
  panel.value?.focus()
  panel.value?.scrollIntoView({block:'start'})
}
async function verify() {
  const key = player.value
  return !!key && await refresh() && player.value === key && !!active.value
}
async function close() {
  player.value = ''
  await nextTick()
  if (opener?.isConnected) opener.focus()
  else {
    const back = panel.value?.querySelector<HTMLElement>('[data-result-table] .link, nav button[aria-pressed="true"]')
    ;(back ?? panel.value)?.focus()
  }
}
</script>
<template>
  <section ref="panel" tabindex="-1" class="review" aria-label="完赛回顾">
    <p v-if="status" role="status">{{ status }} <button @click="reload()">重新核对</button></p>
    <TournamentAwardDeck v-if="active?.awardList" :key="player" :list="active.awardList" :player="active.name"
      :code="report!.code" :rules="report!.rules.ruleset" :verify="verify" @close="close"/>
    <template v-else-if="report && metrics">
      <header><div><small>TOURNAMENT REVIEW</small><h2>最终成绩</h2></div><span>公开牌表覆盖率　{{ share(metrics.published,metrics.players) }}</span></header>
      <div class="podium">
        <div v-for="(p,i) in confirmed.filter(p => p.finish!.finalRank! <= 3)" :key="i" :style="{ '--art': masterBackdrop(awardFor(report,p)?.masterId) }">
          <small>{{ placing(p) }}</small><strong>{{ p.name }}</strong>
          <button v-if="awardFor(report,p)" class="link" @click="open(p,$event)">查看参赛牌表</button>
          <span v-else>牌表未公开</span>
        </div>
      </div>
      <p v-if="!confirmed.length">暂无确认名次，以已公布的轮次成绩为准。</p>
      <p>参赛名单 {{ metrics.players }} 人（不含候补） · 已结算对局 {{ metrics.played }} 场（不含轮空及未到场判负）</p>
      <nav aria-label="赛果视图">
        <button :aria-pressed="page === 'rounds'" @click="page='rounds'">按轮次</button>
        <button :aria-pressed="page === 'people'" @click="page='people'">选手名单</button>
        <select v-if="page==='rounds' && round" :value="round.number" aria-label="赛果轮次" @change="selected=Number(($event.target as HTMLSelectElement).value);expanded=false">
          <option v-for="r in rounds" :key="r.number" :value="r.number">{{ r.stage === 'elimination' ? '淘汰赛' : '赛程' }} · 第 {{ r.number }} 轮</option>
        </select>
      </nav>
      <template v-if="page==='rounds' && round">
        <p v-if="recordingError" role="status">无法核对当前回放权限，暂时只显示赛果。</p>
        <article v-for="m in round.matches.slice(0,expanded ? undefined : 8)" :key="m.table" :data-result-table="m.table" tabindex="-1">
          <small>{{ m.table }} 桌</small>
          <div class="pair">
            <template v-for="(name,i) in [m.playerAName,m.playerBName]" :key="i">
              <button v-if="name && names.has(name)" class="link" @click="open(names.get(name)!,$event)">{{ name }} · 牌表</button>
              <span v-else-if="name">{{ name }}</span>
            </template>
          </div>
          <b>{{ resultText(m) }}</b>
          <router-link v-if="recording(m.table)?.matchId" :to="{name:'tournament-replay',params:{code,matchId:recording(m.table)!.matchId},query:{round:round.number,table:m.table,review:1}}">观看回放</router-link>
          <span v-else-if="m.result !== 'bye'">{{ !authenticated ? '登录核对回放' : recording(m.table)?.availability === 'expired' ? '回放已过期' : '无可用回放' }}</span>
        </article>
        <button v-if="round.matches.length>8" @click="expanded=!expanded">{{ expanded ? '收起' : '展开本轮全部桌次' }}</button>
      </template>
      <template v-else-if="page==='people'">
        <article v-for="(p,i) in people" :key="i"><b>{{ p.name }}</b><span>{{ placing(p) }}</span>
          <button v-if="awardFor(report,p)" class="link" @click="open(p,$event)">查看参赛牌表</button><span v-else>牌表未公开</span>
        </article>
      </template>
      <details v-if="report.masterUsage?.length">
        <summary>主宰统计与晋级情况</summary>
        <p>仅统计已就座且有锁定主宰的选手。缺失资料不计为未携带。晋级率按该主宰的选手计算，晋级组占比按所有已知晋级选手计算。</p>
        <article v-for="u in report.masterUsage" :key="u.masterId"><strong>{{ labels.get(u.masterId) || u.masterId }}</strong><span>{{ u.players }} 人</span>
          <template v-if="report.format==='swiss-cut'"><span>晋级率 {{ share(u.advanced,u.players) }}</span><span>晋级组占比 {{ share(u.advanced,metrics.cut) }}</span></template>
        </article>
      </details>
    </template>
  </section>
</template>
<style scoped>
.review{min-width:0;overflow-wrap:anywhere;background:#101c24;border:1px solid #364d58;border-top:2px solid #bea066;color:#ebf1f3;padding:clamp(10px,2vw,20px);font-size:15px;line-height:1.5}
header,nav,article,.pair{display:flex;align-items:center;gap:10px;flex-wrap:wrap}header,article{justify-content:space-between}
h2{font-size:21px;margin:0}p,small,span{font-size:14px;color:#b9cbd4}small{color:#e5c486}
.podium{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(178px,100%),1fr));gap:8px;margin:14px 0}
.podium>div{display:grid;gap:2px;background:#1a2c36;padding:12px;border-left:2px solid #688790}
.podium>div:first-child{border-color:#eac775}.podium strong{font-size:19px}
button,a,select{min-height:44px;max-width:100%;padding:6px 10px;font:inherit;color:inherit;background:#132831;border:1px solid #44636b;border-radius:0;cursor:pointer;box-sizing:border-box}
option{color:#eef5f5;background:#132831}button[aria-pressed=true]{color:#151f25;background:#eacc8a;font-weight:bold}
a,.link{display:inline-flex;align-items:center;padding:0;border:none;background:none;color:#8be0d7;text-align:left}
nav{gap:6px;margin-bottom:8px}select{margin-left:auto}article{border-top:1px solid #344751;padding:7px 0;min-height:40px}
.pair{flex:1;min-width:0;align-items:flex-start;flex-direction:column;gap:0}.pair span{color:inherit}summary{color:#ecd395;cursor:pointer;padding:12px 0}
@media(max-width:600px){.review{font-size:14px}.podium{grid-template-columns:1fr}.podium>div{display:flex;flex-wrap:wrap;gap:8px;align-items:center;padding:5px 9px;min-height:44px}.podium strong{font-size:16px;flex:1}select{flex:auto}article{display:grid;grid-template-columns:auto 1fr auto;gap:6px}article>:nth-child(4){grid-column:2/-1}article .link{min-height:38px}}
</style>
