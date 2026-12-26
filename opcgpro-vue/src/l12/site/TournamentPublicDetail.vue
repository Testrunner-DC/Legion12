<script setup lang="ts">
import TournamentReview from './TournamentReview.vue'
import { eventScene, localTime } from './tournamentReview'
import TournamentSchedulePanel from './TournamentSchedulePanel.vue'
import TournamentPairingRules from './TournamentPairingRules.vue'
import TournamentProgressPanel from './TournamentProgressPanel.vue'
import TournamentRankingRules from './TournamentRankingRules.vue'
import TournamentRankingDetails from './TournamentRankingDetails.vue'
import TournamentResults from './TournamentResults.vue'
import TournamentReport from './TournamentReport.vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { platformState, publicTournamentApi, refreshCurrentAccount, tournamentApi, type PublicTournamentDetail, type Tournament } from '@/l12/platform'
import { tournamentDisasterModeText, tournamentMatchStatusText, tournamentPhaseText, tournamentResultText, tournamentRoundStatusText, tournamentStatusText } from '@/l12/tournamentLabels'
import { tournamentTimeControlLabel } from '@/l12/tournamentTime'
import TournamentDisasterSummary from './TournamentDisasterSummary.vue'
import RulesCardSummary from './RulesCardSummary.vue'
import TournamentParticipantCounts from './TournamentParticipantCounts.vue'
import TournamentPlanSummary from './TournamentPlanSummary.vue'
import { updatePlanHistory, type PlanHistory } from '@/l12/tournamentPlan'
import TournamentAnnouncement from './TournamentAnnouncement.vue'
import { defaultSupplementMinutes, validSupplementMinutes, supplementDelay, tournamentEntry } from '@/l12/tournamentSupplement'
import { createVisibleResourceRead } from '../visibleResourceRead'

const route = useRoute(); const router = useRouter()
const tournament = ref<PublicTournamentDetail | null>(null)
const planHistory = ref<PlanHistory>()
watch(tournament, value => {
  if (value) planHistory.value = updatePlanHistory(value, planHistory.value)
}, { flush: 'sync' })
watch([() => route.fullPath, () => platformState.token, () => platformState.account?.id, () => platformState.account?.permissionVersion],
  () => { planHistory.value = undefined }, { flush: 'sync' })
const tab = ref(route.query?.report === '1' ? 'standings' : 'overview'); const loading = ref(true); const notice = ref('')
const tabs = [['overview','概览'],['schedule','赛程'],['standings','排名'],['participants','参赛者'],['rules','规则']] as const
const standings = computed(() => tournament.value?.finalStandings.length ? tournament.value.finalStandings : [...(tournament.value?.rounds || [])].reverse().find(round => round.standings.length)?.standings || [])
const participantStatus = (value: string) => ({ active: '参赛中', registered: '已报名', checkedIn: '已签到', 'checked-in': '已签到', waitlisted: '历史候补', dropped: '已退赛', eliminated: '已淘汰', removed: '已退出' } as Record<string,string>)[value] || '已报名'
let disposed = false; let generation = 0
async function load() {
  const current = ++generation; loading.value = true; notice.value = ''
  // Revalidation clears even the old public payload so withdrawal cannot leave stale tables visible.
  tournament.value = null
  try {
    const value = await publicTournamentApi.getByCode(String(route.params.code))
    if (!disposed && generation === current) { tournament.value = value; document.title = `${value.name} · 赛事中心` }
  } catch (error) { if (!disposed && generation === current) { planHistory.value = undefined; notice.value = error instanceof Error ? error.message : '赛事暂未公开或不存在' } }
  finally { if (!disposed && generation === current) loading.value = false }
}
function invalidateTournamentRead() { ++generation; tournament.value = null; loading.value = true; document.title = '赛事中心 · 十二军团' }
const visibleTournamentRead = createVisibleResourceRead({
  visible: () => document.visibilityState === 'visible', invalidate: invalidateTournamentRead, load,
})
// 赛前调整（用户 2026-11-26）：主办者在开赛前可改人数上限与瑞士轮数。
// 公开详情是只读投影（没有 id/version/organizer），主办者身份与版本改由带权限的 code 视图取。
const organizerView = ref<Tournament | null>(null)
const scheduleDraft = reactive({ maxPlayers: 0, swissRounds: 1, supplementMinutes: 0 })
const scheduleReason = ref('')
const scheduleNotice = ref('')
const scheduleBusy = ref(false)
const scheduleSuggestion = ref<Awaited<ReturnType<typeof tournamentApi.scheduleSuggestion>> | null>(null)
let suggestionEpoch = 0
// 身份可能在首帧还没就绪（直接打开详情页时缓存账号尚未回填），所以不进 computed 直接读，
// 而是先落到 viewerId，再据此判定；同时暴露被拦的原因，避免再靠猜。
const viewerId = ref('')
const scheduleBlocked = computed(() => {
  const value = organizerView.value
  if (!value) return 'no-view'
  if (!viewerId.value) return 'no-identity'
  if (value.organizerAccountId !== viewerId.value) return 'not-organizer'
  if (value.status !== 'registration') return 'not-registration'
  if (value.supplement?.state === 'open' || (value.supplement?.state === 'closed' && value.format === 'single')) return 'supplement'
  if ((value.rounds?.length ?? 0) > 0) return 'has-rounds'
  return ''
})
const canEditSchedule = computed(() => !!organizerView.value && scheduleBlocked.value === '')
async function loadScheduleSuggestion() {
  const epoch = ++suggestionEpoch, token = platformState.token
  const current = () => !disposed && epoch === suggestionEpoch && token === platformState.token
  organizerView.value = null
  scheduleSuggestion.value = null
  const publicView = tournament.value
  if (!publicView) { organizerView.value = null; scheduleSuggestion.value = null; return }
  // 直接打开详情页时缓存账号可能还没回填：先确保拿到当前身份，再谈主办者判定。
  viewerId.value = platformState.account?.id ?? ''
  if (!viewerId.value && platformState.token) {
    try {
      const account = await refreshCurrentAccount()
      if (!current()) return
      viewerId.value = account?.id ?? ''
    } catch { return }
  }
  if (!viewerId.value) { organizerView.value = null; scheduleSuggestion.value = null; return }
  let value: Tournament
  try { value = await tournamentApi.getByCode(publicView.code) } catch { return }
  if (!current() || !value) return
  organizerView.value = value
  scheduleDraft.supplementMinutes = value.supplement?.minutes ?? defaultSupplementMinutes(value.operationMode)
  scheduleDraft.maxPlayers = value.maxPlayers
  scheduleDraft.swissRounds = value.swissRounds ?? 1
  if (!canEditSchedule.value || (value.format !== 'swiss' && value.format !== 'swiss-cut')) return
  try {
    const suggestion = await tournamentApi.scheduleSuggestion(value.id)
    if (current() && suggestion.tournamentVersion === value.version) scheduleSuggestion.value = suggestion
  } catch { /* Keep the draft without an outdated suggestion. */ }
}
async function saveSchedule() {
  const value = organizerView.value
  if (!value || !canEditSchedule.value || scheduleBusy.value) return
  const ready = tournamentEntry(value).ready
  if (value.supplement?.state === 'open' || (!ready && value.format === 'single')) return
  if (ready && !validSupplementMinutes(scheduleDraft.supplementMinutes, value.operationMode)) {
    scheduleNotice.value = '请检查补录时长，最多 60 分钟，自动赛事至少 1 分钟'
    return
  }
  if (!scheduleReason.value.trim()) { scheduleNotice.value = '调整理由必填'; return }
  scheduleBusy.value = true; scheduleNotice.value = ''
  try {
    await tournamentApi.setSchedule(value.id, value.version, ready ? scheduleDraft.maxPlayers || null : null,
      value.format === 'single' ? null : (scheduleDraft.swissRounds || null), scheduleReason.value.trim(),
      ready ? scheduleDraft.supplementMinutes : undefined)
    scheduleNotice.value = '赛前调整已保存'
    scheduleReason.value = ''
    await load()
  } catch (error) { scheduleNotice.value = error instanceof Error ? error.message : '赛前调整保存失败' }
  finally { scheduleBusy.value = false }
}
watch([tournament, () => platformState.token, () => platformState.account?.id], () => { void loadScheduleSuggestion() }, { flush: 'sync' })
function login() { void router.push({ name: 'me', query: { redirect: tournament.value?.status === 'completed' ? router.resolve({name:'tournament-detail',params:{code:tournament.value.code},query:{replays:'1'}}).fullPath : route.fullPath } }) }
async function copyLink() {
  try { await navigator.clipboard.writeText(location.href); notice.value = '赛事链接已复制' }
  catch { notice.value = '无法复制，请复制浏览器地址栏中的链接' }
}
const entry = computed(() => tournament.value && tournamentEntry(tournament.value))
const beforeOpening = computed(() => {
  const at = tournament.value?.registrationOpensAt
  return entry.value?.ready && !entry.value.canRegister && !!at && Date.parse(at) > Date.now()
})
let registrationBoundaryTimer: number | undefined
watch(tournament, value => {
  window.clearTimeout(registrationBoundaryTimer)
  if (!value || value.status !== 'registration') return
  const delay = supplementDelay(value.supplement)
  if (delay !== undefined && delay > 0) {
    registrationBoundaryTimer = window.setTimeout(() => visibleTournamentRead.request(), delay + 50)
    return
  }
  const now = Date.now()
  const next = [value.registrationOpensAt, value.registrationClosesAt]
    .filter((time): time is string => !!time)
    .map(time => new Date(time).getTime())
    .filter(time => Number.isFinite(time) && time > now)
    .sort((a, b) => a - b)[0]
  if (next !== undefined) registrationBoundaryTimer = window.setTimeout(() => visibleTournamentRead.request(), Math.min(next - now + 100, 2_147_000_000))
} )
const onResource = () => { visibleTournamentRead.request() }
const onVisibility = () => { visibleTournamentRead.request() }
let refreshTimer: number | undefined
function refresh() { visibleTournamentRead.request(); refreshTimer = window.setTimeout(refresh, 60_000) }
onMounted(() => { visibleTournamentRead.request(); refreshTimer = window.setTimeout(refresh, 60_000); window.addEventListener('l12-resource-tournaments', onResource); document.addEventListener('visibilitychange', onVisibility) })
onBeforeUnmount(() => { visibleTournamentRead.dispose(); window.clearTimeout(registrationBoundaryTimer); disposed = true; ++generation; window.clearTimeout(refreshTimer); window.removeEventListener('l12-resource-tournaments', onResource); document.removeEventListener('visibilitychange', onVisibility) })
</script>

<template>
  <main class="public-detail detail-page" data-events :data-tab="tab" :data-scene="tournament && eventScene(tournament.code)" :data-schedule-blocked="scheduleBlocked || 'ready'">
    <div class="event-heading">
      <button class="back" @click="router.push('/battle/tournaments')">← 返回赛事中心</button>
      <div><small>TOURNAMENT</small><strong>赛事详情</strong></div>
    </div>
    <p v-if="loading" class="panel" role="status">正在加载赛事…</p>
    <section v-else-if="!tournament" class="panel"><p class="notice" role="alert">{{ notice }}</p><button class="primary" @click="login">登录后继续</button></section>
    <template v-else>
      <header class="page-head"><div><small>{{ tournament.code }} · {{ tournamentStatusText(tournament.status) }}</small><h1>{{ tournament.name }}</h1><div class="event-owner">主办者　{{ tournament.organizerName }}</div><p>{{ tournament.description || '暂无赛事简介' }}</p></div><div class="header-actions"><button @click="copyLink">复制链接</button><button class="primary" @click="login">{{ entry?.available ? '登录查看补录资格' : entry?.canRegister ? '登录并报名' : tournament.status === 'completed' ? '登录查看对局回放' : '登录查看我的赛事' }}</button></div></header>
      <section v-if="tab === 'overview'" class="event-brief">
        <p><small>计划开赛</small><b>{{ localTime(tournament.startAt) }}</b></p>
        <p><small>参赛人数</small><TournamentParticipantCounts :settled="tournament.status === 'registration' && !entry?.ready" :counts="tournament.counts" :max-players="tournament.maxPlayers"/></p>
        <p><small>赛事阶段</small><b>{{ tournament.status === 'registration' && !entry?.ready ? entry?.title : tournamentPhaseText(tournament.phase) }}</b></p>
        <p><small>运行方式</small><b>{{ tournament.operationMode === 'automated' ? '自动运行' : '人工管理' }}</b></p>
      </section>
      <TournamentReview v-if="tab === 'overview' && tournament.status === 'completed' && tournament.registrationVisibility === 'public'" :code="tournament.code" :initial="tournament" />
      <p v-if="tournament.status === 'running' && tab === 'overview'" class="panel">当前轮次　{{ tournament.rounds.at(-1)?.number ?? '等待公布' }}　·　登录后按本桌权限观战</p>
      <section v-if="tournament.status === 'registration' && entry" class="panel registration-callout" aria-label="赛事报名">
        <div><h2>{{ beforeOpening ? '报名尚未开始' : entry.title }}</h2>
          <p>站内赛事 · 开赛 {{ localTime(tournament.startAt) }}</p>
          <p v-if="tournament.registrationOpensAt">开放 {{ localTime(tournament.registrationOpensAt) }}</p>
          <p v-if="beforeOpening">开放后可在本站报名，赛前签到时选择并锁定本人牌库。</p>
          <p v-else-if="entry.canRegister">登录后可直接报名，赛前签到时选择并锁定本人牌库。</p>
          <p v-else>{{ entry.message }}{{ entry.available ? '登录后可查看资格，补录成功时锁定本人牌库。' : '' }}</p>
        </div>
        <strong v-if="tournament.registrationClosesAt" class="entry-deadline">
          报名截止 {{ localTime(tournament.registrationClosesAt) }}
        </strong>
      </section>
      <TournamentSchedulePanel v-if="canEditSchedule && organizerView" class="panel" :tournament="organizerView"
        :data-schedule-blocked="scheduleBlocked || 'ready'" :draft="scheduleDraft" v-model:reason="scheduleReason"
        :suggestion="scheduleSuggestion" :busy="scheduleBusy" :notice="scheduleNotice" @save="saveSchedule" />
      <TournamentProgressPanel v-if="tournament.progress" :progress="tournament.progress" :status="tournament.status"
        :standing-round="standings[0]?.roundNumber" :restricted="tournament.registrationVisibility === 'staff'"
        :swiss="tournament.format === 'swiss' || tournament.format === 'swiss-cut'" />
      <TournamentPairingRules :policy="tournament.pairingPolicy" />
      <nav class="tabs" aria-label="赛事详情"><button v-for="item in tabs" :key="item[0]" :class="{ active: tab === item[0] }" :aria-current="tab === item[0] ? 'page' : undefined" @click="tab = item[0]">{{ item[0] === 'standings' && tournament.status === 'completed' && tournament.registrationVisibility === 'public' ? '排名与战报' : item[1] }}</button></nav>
      <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      <section v-if="tab === 'overview'" class="panel facts">
        <TournamentPlanSummary :source="tournament" :changes="planHistory?.changes" />
        <p><small>报名状态</small><b>{{ tournament.status === 'registration' ? entry?.title : '报名关闭' }}</b></p></section>
      <section v-else-if="tab === 'schedule'" class="rounds">
        <p v-if="!tournament.rounds.length" class="panel empty">赛程尚未公布</p>
        <section v-for="round in tournament.rounds" :key="round.number" class="panel round"><header><h2>第 {{ round.number }} 轮</h2><span>{{ round.stage === 'elimination' ? '淘汰赛' : '瑞士轮' }} · {{ tournamentRoundStatusText(round.status) }}</span></header><article v-for="match in round.matches" :key="match.table" class="match"><b>第 {{ match.table }} 桌</b><span>{{ match.playerAName || '参赛者' }} <i>vs</i> {{ match.playerBName || (match.result === 'bye' ? '轮空' : '参赛者') }}</span><span>{{ match.status === 'completed' ? tournamentResultText(match.result) : tournamentMatchStatusText(match.status) }}</span></article></section>
      </section>
      <section v-else-if="tab === 'standings'" class="panel"><h2>赛事排名</h2><p v-if="tournament.registrationVisibility === 'staff'" class="empty">参赛名单和排名仅工作人员可见</p>
        <template v-else>
          <TournamentReport v-if="tournament.status === 'completed'" :code="tournament.code" :source="tournament" />
          <TournamentResults :participants="tournament.participants" />
          <TournamentRankingDetails v-if="tournament.format === 'swiss' || tournament.format === 'swiss-cut'" :standings="standings" :code="tournament.code" anonymous />
          <p v-if="!standings.length && !tournament.participants.some(p => p.finish)" class="empty">排名尚未公布</p>
          <details v-if="standings.length" :open="!tournament.participants.some(p => p.finish)">
            <summary>{{ tournament.format === 'league' ? '分轮战绩' : '瑞士轮战绩' }}</summary>
            <div class="standings"><div class="thead"><span>名次</span><span>参赛者</span><span>胜-负-平</span><span>{{ tournament.progress?.officialRates ? '轮空' : '对手胜场和' }}</span></div><article v-for="person in standings" :key="person.rank"><b data-label="名次">{{ person.rank }}</b><span data-label="参赛者">{{ person.name }}</span><span data-label="胜-负-平">{{ person.wins }}-{{ person.losses }}-{{ person.draws }}</span><span :data-label="tournament.progress?.officialRates ? '轮空' : '对手胜场和'">{{ tournament.progress?.officialRates ? person.byes : person.opponentScore }}</span></article></div>
          </details>
        </template>
      </section>
      <section v-else-if="tab === 'participants'" class="panel"><h2>参赛者</h2><p v-if="tournament.registrationVisibility === 'staff'" class="empty">参赛名单仅工作人员可见</p><p v-else-if="!tournament.participants.length" class="empty">暂无参赛者</p><div v-else class="participants"><article v-for="(person,index) in tournament.participants" :key="index"><b>{{ person.name }}</b><span>{{ participantStatus(person.status) }}</span></article></div></section>
      <section v-else class="panel rules"><h2>赛事规则</h2><p><small>规则版本</small>{{ tournament.rules.ruleset }}</p><p><small>天灾</small>{{ tournamentDisasterModeText(tournament.rules.disasterMode) }}</p><p><small>对局计时</small>{{ tournamentTimeControlLabel(tournament.rules.timeControl) }}</p><p><small>签到窗口</small>{{ tournament.checkInMinutes }} 分钟</p><p><small>迟到宽限</small>{{ tournament.rules.lateGraceMinutes }} 分钟</p><p v-if="tournament.rules.banList"><small>禁限说明</small>{{ tournament.rules.banList }}</p><TournamentRankingRules :official="tournament.progress?.officialRates" v-if="tournament.format === 'swiss' || tournament.format === 'swiss-cut'" /><RulesCardSummary :disaster-card-ids="tournament.rules.disasterCardIds" :card-restrictions="tournament.rules.cardRestrictions" :disaster-mode="tournament.rules.disasterMode"/></section>
      <TournamentAnnouncement :tournament-id="tournament.code" :version="0" :announcement="tournament.announcement" :can-edit="false" :busy="false" />
    </template>
    <TournamentDisasterSummary v-if="tournament && tab === 'schedule'" :code="tournament.code" :rounds="tournament.rounds" />
  </main>
</template>

<style scoped>
.public-detail{box-sizing:border-box;max-width:1320px;margin:auto;padding:30px clamp(18px,3vw,42px) 64px;display:grid;gap:18px;color:var(--l12-ui-text);font-family:'Microsoft YaHei','微软雅黑',sans-serif}.public-detail *{box-sizing:border-box;min-width:0}.public-detail button{min-height:40px;padding:10px 16px;border:1px solid var(--l12-ui-line-strong);border-radius:var(--l12-ui-radius-sm);background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font:800 14px 'Microsoft YaHei',sans-serif;cursor:pointer}.back{justify-self:start}.page-head{display:flex;align-items:start;justify-content:space-between;gap:20px}.page-head>div:first-child{flex:1}.page-head h1{margin:8px 0;font-size:clamp(26px,3vw,38px);overflow-wrap:anywhere}.page-head small{color:var(--l12-ui-info)}.page-head p{margin:0;color:var(--l12-ui-text-muted);white-space:pre-wrap;overflow-wrap:anywhere}.header-actions{display:flex;flex-wrap:wrap;gap:8px}.tabs{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:5px}.public-detail button.active{background:#302713;border-color:var(--l12-ui-accent-line);color:var(--l12-ui-accent)}.panel{padding:18px;border:1px solid var(--l12-ui-line);border-radius:var(--l12-ui-radius-md);background:var(--l12-ui-panel)}.panel h2{margin:0 0 16px;font-size:19px}.facts{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:18px}.facts p{display:grid;gap:5px;margin:0;overflow-wrap:anywhere}.facts small,.rules small{color:var(--l12-ui-text-muted);font-size:12px}.rounds{display:grid;gap:14px}.round>header{display:flex;align-items:start;justify-content:space-between;gap:12px}.round>header>span{color:var(--l12-ui-text-muted);font-size:13px}.match{display:grid;grid-template-columns:100px minmax(0,1fr) 130px;gap:12px;padding:14px 0;border-top:1px solid var(--l12-ui-line);overflow-wrap:anywhere}.match i{font-style:normal;color:var(--l12-ui-text-muted);padding:0 8px}.standings .thead,.standings article{display:grid;grid-template-columns:70px minmax(0,1fr) 110px 110px;gap:10px;padding:14px 0;border-top:1px solid var(--l12-ui-line)}.thead{color:var(--l12-ui-text-muted);font-size:12px}.standings article{overflow-wrap:anywhere}.participants{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:10px}.participants article{display:flex;justify-content:space-between;gap:10px;padding:14px;border:1px solid var(--l12-ui-line);overflow-wrap:anywhere}.participants span{color:var(--l12-ui-text-muted);font-size:12px}.rules p{display:grid;grid-template-columns:100px minmax(0,1fr);gap:12px;overflow-wrap:anywhere;white-space:pre-wrap}.empty{margin:0;padding:20px 0;color:var(--l12-ui-text-muted);text-align:center}.notice{margin:0;color:var(--l12-ui-accent);overflow-wrap:anywhere}
.registration-callout{display:flex;align-items:center;justify-content:space-between;gap:20px;border-left:3px solid var(--l12-ui-accent);background:linear-gradient(90deg,#25200f,var(--l12-ui-panel))}.registration-callout small{color:var(--l12-ui-accent);font-size:11px;font-weight:900;letter-spacing:.12em}.registration-callout h2{margin:4px 0}.registration-callout p{margin:0;color:var(--l12-ui-text-soft);font-size:13px}.registration-callout button{flex:0 0 auto}
@media(max-width:700px){.public-detail{padding:18px 10px calc(42px + env(safe-area-inset-bottom));gap:12px}.public-detail button{min-height:44px}.page-head{flex-direction:column}.header-actions{display:grid;width:100%;grid-template-columns:1fr 1fr}.registration-callout{align-items:stretch;flex-direction:column}.tabs{grid-template-columns:repeat(2,minmax(0,1fr))}.tabs>button:last-child{grid-column:1/-1}.panel{padding:14px}.facts,.participants{grid-template-columns:1fr 1fr}.round>header{flex-direction:column;gap:0}.match{grid-template-columns:1fr}.standings .thead{display:none}.standings article{grid-template-columns:1fr 1fr;gap:12px}.standings article>*::before{content:attr(data-label);display:block;margin-bottom:4px;font-size:11px;color:var(--l12-ui-text-muted)}.rules p{grid-template-columns:1fr;gap:4px}}
@media(max-width:390px){.facts,.participants{grid-template-columns:1fr}.header-actions{grid-template-columns:1fr}}
</style>
<style scoped src="./tournamentRead.css"></style>
