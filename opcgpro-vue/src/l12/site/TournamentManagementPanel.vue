<script setup lang="ts">
import TournamentSupplementControls from './TournamentSupplementControls.vue'
import { applySupplementChange, type SupplementChange } from '@/l12/tournamentSupplement'
import TournamentSwissClosure from './TournamentSwissClosure.vue'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import TournamentAnnouncement from './TournamentAnnouncement.vue'
import { friendApi, platformState, tournamentApi, type PlatformFriend, type Tournament, type TournamentStartCheck } from '@/l12/platform'
import { tournamentAutomationStatusText, tournamentStatusText } from '@/l12/tournamentLabels'
import TournamentPlanSummary from './TournamentPlanSummary.vue'

const props = defineProps<{ tournament: Tournament; accountId: string; canOrganize: boolean }>()
const emit = defineEmits<{ updated: [value: Tournament]; notice: [value: string] }>()
const route = useRoute()
const announcementBusy = ref(false)
let announcementEpoch = 0
watch(() => [props.tournament.id, props.accountId, props.canOrganize, route.fullPath, platformState.token, platformState.account?.id], () => {
  announcementEpoch++
  announcementBusy.value = false
}, { flush: 'sync' })
onBeforeUnmount(() => { announcementEpoch++ })
async function saveAnnouncement(input: { tournamentId: string; version: number; text: string }) {
  if (!props.canOrganize || announcementBusy.value || input.tournamentId !== props.tournament.id || input.version !== props.tournament.version) return
  const epoch = ++announcementEpoch, account = props.accountId, path = route.fullPath, token = platformState.token, sessionAccount = platformState.account?.id
  const current = () => epoch === announcementEpoch && props.canOrganize && props.accountId === account
    && route.fullPath === path && platformState.token === token && platformState.account?.id === sessionAccount && props.tournament.id === input.tournamentId && props.tournament.version === input.version
  announcementBusy.value = true
  try {
    const result = await tournamentApi.setAnnouncement(input.tournamentId, input.version, input.text)
    if (current() && result.id === input.tournamentId) { emit('updated', result); emit('notice', '赛事公告已保存') }
  } catch (error) { if (current()) emit('notice', error instanceof Error ? error.message : '公告保存失败') }
  finally { if (epoch === announcementEpoch) announcementBusy.value = false }
}

const busy = ref(false)
const reason = ref('')
let draftOwnerEpoch = 0
let panelAlive = true
// Stable existing ownership facts, not the incoming DTO's object identity.
const draftOwnerKey = () => JSON.stringify([props.tournament.id, props.accountId,
  platformState.account?.id, platformState.token, route.fullPath, props.canOrganize])
const draftSourceKey = (...values: unknown[]) => JSON.stringify([draftOwnerKey(), ...values])
onBeforeUnmount(() => { panelAlive = false; draftOwnerEpoch++ })
const localDate = (value?: string | null) => {
  if (!value) return ''
  const date = new Date(value)
  return new Date(date.getTime() - date.getTimezoneOffset() * 60_000).toISOString().slice(0, 16)
}
const registrationOpensLocal = ref(localDate(props.tournament.registrationOpensAt))
const registrationClosesLocal = ref(localDate(props.tournament.registrationClosesAt))
watch(() => draftSourceKey(props.tournament.registrationOpensAt, props.tournament.registrationClosesAt), () => {
  registrationOpensLocal.value = localDate(props.tournament.registrationOpensAt)
  registrationClosesLocal.value = localDate(props.tournament.registrationClosesAt)
}, { flush: 'sync' })
const enrollmentLocked = computed(() => !!props.tournament.supplement && props.tournament.supplement.state !== 'ready')
const supplementOpen = computed(() => props.tournament.supplement?.state === 'open')
function changeSupplement(input: SupplementChange) {
  if (!props.canOrganize) return
  void mutate(item => applySupplementChange(tournamentApi, item, input),
    input.minutes === undefined ? '补录已结束' : '签到已结束，补录已开放')
}
function saveRegistrationWindow() {
  if (enrollmentLocked.value) return
  const submittedTime = (local: string, original?: string | null) => local === localDate(original)
    ? original ?? null : local ? new Date(local).toISOString() : null
  void mutate(item => tournamentApi.setRegistrationWindow(item.id, item.version,
    submittedTime(registrationOpensLocal.value, item.registrationOpensAt),
    submittedTime(registrationClosesLocal.value, item.registrationClosesAt),
    reason.value.trim() || '主办者调整报名时间'), '报名时间已保存')
}
const postponeAt = ref('')
const timeChanges = computed(() => {
  const result: string[] = []
  function compare(label: string, original: string | null | undefined, draft: string, empty: string) {
    const from = localDate(original)
    if (from !== draft) result.push(label + ' ' + (from.replace('T', ' ') || empty) + ' → ' + (draft.replace('T', ' ') || empty))
  }
  compare('开放报名', props.tournament.registrationOpensAt, registrationOpensLocal.value, '不限')
  compare('报名截止', props.tournament.registrationClosesAt, registrationClosesLocal.value, '未设置')
  if (postponeAt.value) compare('计划开赛', props.tournament.startAt, postponeAt.value, '待定')
  return result
})
const transferAccountId = ref('')
const transferReason = ref('')
const startCheck = ref<TournamentStartCheck | null>(null)
let startCheckEpoch = 0
watch(() => [props.tournament.id, props.tournament.version, props.tournament.status, props.accountId,
  props.canOrganize, route.fullPath, platformState.token, platformState.account?.id], () => {
  startCheckEpoch++
  startCheck.value = null
}, { flush: 'sync' })
onBeforeUnmount(() => { startCheckEpoch++ })
const nonnegativeInteger = (value: unknown): value is number => Number.isSafeInteger(value) && (value as number) >= 0
function validStartCheck(value: TournamentStartCheck | null | undefined, version: number) {
  if (!value || typeof value !== 'object' || !nonnegativeInteger(value.tournamentVersion)
    || value.tournamentVersion !== version || !nonnegativeInteger(value.eligiblePlayers)
    || !nonnegativeInteger(value.checkedInWaitlistedPlayers) || typeof value.canStart !== 'boolean'
    || !Array.isArray(value.blockers) || !value.blockers.every(item => typeof item === 'string')
    || !Array.isArray(value.warnings) || !value.warnings.every(item => typeof item === 'string')
    || value.canStart && value.blockers.length > 0
    || !['single', 'swiss', 'swiss-cut', 'league'].includes(value.format || '')) return false
  if (value.format !== 'single' && !nonnegativeInteger(value.swissRounds)) return false
  return value.format !== 'swiss-cut' || nonnegativeInteger(value.cutSize)
}
const friends = ref<PlatformFriend[]>([])
const cancelArmed = ref(false)
const visibility = ref(props.tournament.visibility)
const registrationVisibility = ref(props.tournament.registrationVisibility)
watch(() => draftSourceKey(props.tournament.visibility, props.tournament.registrationVisibility), () => {
  visibility.value = props.tournament.visibility
  registrationVisibility.value = props.tournament.registrationVisibility
}, { flush: 'sync' })
watch(draftOwnerKey, () => {
  draftOwnerEpoch++
  busy.value = false
  reason.value = ''; postponeAt.value = ''; transferAccountId.value = ''; transferReason.value = ''
  cancelArmed.value = false
}, { flush: 'sync' })
function saveVisibility() {
  if (!props.canOrganize) return
  void mutate(item => tournamentApi.setVisibility(item.id, item.version, visibility.value, registrationVisibility.value, reason.value.trim() || '主办者调整公开范围'), '公开范围已保存')
}
const transferCandidates = computed(() => {
  const candidates = [...friends.value, ...props.tournament.referees]
  return [...new Map(candidates.map(item => [item.accountId, item])).values()]
    .filter(item => item.accountId !== props.tournament.organizerAccountId)
})

async function mutate(work: (item: Tournament) => Promise<Tournament>, success: string) {
  if (busy.value) return
  const epoch = draftOwnerEpoch
  const current = () => panelAlive && epoch === draftOwnerEpoch
  busy.value = true
  try {
    const result = await work(props.tournament)
    if (current()) { emit('updated', result); emit('notice', success) }
  }
  catch (error) { if (current()) emit('notice', error instanceof Error ? error.message : '操作失败') }
  finally { if (current()) busy.value = false }
}
const operationReason = () => reason.value.trim() || '主办者调整赛事阶段'
function setPhase(phase: 'registration-open' | 'registration-closed' | 'pre-check-in' | 'result-confirmation' | 'running', success: string) {
  if (supplementOpen.value || (props.tournament.status === 'registration' && enrollmentLocked.value)) return
  void mutate(item => tournamentApi.setPhase(item.id, item.version, phase, operationReason()), success)
}
async function checkStart() {
  if (supplementOpen.value) return
  if (!props.canOrganize || !platformState.token || props.accountId !== platformState.account?.id || props.tournament.status !== 'registration') return
  const epoch = ++startCheckEpoch, id = props.tournament.id, version = props.tournament.version,
    account = props.accountId, token = platformState.token, sessionAccount = platformState.account?.id, path = route.fullPath
  startCheck.value = null
  const current = () => epoch === startCheckEpoch && props.canOrganize && props.tournament.status === 'registration'
    && props.tournament.id === id && props.tournament.version === version && props.accountId === account
    && platformState.token === token && platformState.account?.id === sessionAccount && route.fullPath === path
  try {
    const result = await tournamentApi.startCheck(id)
    if (!current()) return
    if (!validStartCheck(result, version)) { emit('notice', '开赛检查不可用，请刷新后重试'); return }
    startCheck.value = result
    emit('notice', result.canStart ? '开赛检查通过' : '仍有阻塞项')
  } catch (error) { if (current()) emit('notice', error instanceof Error ? error.message : '检查失败') }
}
function start() {
  if (supplementOpen.value) return
  if (!props.canOrganize || !platformState.token || props.accountId !== platformState.account?.id || props.tournament.status !== 'registration' || !startCheck.value?.canStart
    || !validStartCheck(startCheck.value, props.tournament.version)) return
  void mutate(item => tournamentApi.start(item.id, item.version, '开赛检查完成'), '赛事已开始')
}
function postpone() {
  if (!postponeAt.value) return
  void mutate(item => tournamentApi.postpone(item.id, item.version, new Date(postponeAt.value).toISOString(),
    reason.value.trim() || '赛事延期'), '新的开赛时间已发布')
}
function cancel() {
  if (!cancelArmed.value) { cancelArmed.value = true; emit('notice', '请再次点击确认取消；进行中的赛事房间会安全终止'); return }
  void mutate(item => tournamentApi.cancel(item.id, item.version, reason.value.trim() || '主办者取消赛事'), '赛事已取消并归档')
}
function complete() { void mutate(item => tournamentApi.complete(item.id, item.version, '全部赛果已复核'), '赛事已结束并归档') }
function transferOrganizer() {
  if (transferAccountId.value && transferReason.value)
    void mutate(item => tournamentApi.requestOrganizerTransfer(item.id, item.version,
      transferAccountId.value, transferReason.value), '交接邀请已发送，需由接任者确认')
}
function decideTransfer(accept: boolean) {
  if (props.tournament.pendingOrganizerTransfer)
    void mutate(item => tournamentApi.decideOrganizerTransfer(item.id, item.version,
      item.pendingOrganizerTransfer!.id, accept), accept ? '已接任主办身份' : '已拒绝主办交接')
}
onMounted(() => { void friendApi.friends().then(value => { friends.value = value }).catch(() => undefined) })
</script>

<template>
  <section class="management-panel">
    <template v-if="canOrganize">
      <header class="management-head"><div><small>TOURNAMENT OPERATIONS</small><h2>赛事生命周期</h2><p>按顺序管理报名、签到、开赛与成绩确认。</p></div><span>{{ tournamentStatusText(tournament.status) }}</span></header>
      <section v-if="tournament.operationMode === 'automated'" class="automation-state" :class="{attention:tournament.automationStatus === 'attention-required'}"><header><b>自动运行赛事</b><span>{{ tournamentAutomationStatusText(tournament.automationStatus) }}</span></header><p>轮间准备 {{ tournament.intermissionMinutes }} 分钟 · 每轮迟到宽限 {{ tournament.lateGraceMinutes }} 分钟</p><p v-if="tournament.nextAutomaticActionAt">下一次自动处理：{{ new Date(tournament.nextAutomaticActionAt).toLocaleString('zh-CN') }}</p><p v-if="tournament.automationAttentionReason"><b>需要处理：</b>{{ tournament.automationAttentionReason }}</p></section>
      <label class="reason-field"><span>本次操作理由</span><input v-model.trim="reason" maxlength="500" placeholder="供工作人员审计与后续复核"></label>
      <section class="operation-group event-visibility"><header><b>公开范围</b><span>凭码赛事不向游客公开；名单隐藏也会隐藏赛程姓名与排名。</span></header><div class="visibility-form"><label><span>赛事可见性</span><select v-model="visibility"><option value="public">公开浏览</option><option value="code">凭码访问（需登录）</option></select></label><label><span>参赛名单</span><select v-model="registrationVisibility"><option value="public">公开</option><option value="staff">仅工作人员可见</option></select></label><button :disabled="busy || (visibility === tournament.visibility && registrationVisibility === tournament.registrationVisibility)" @click="saveVisibility">保存公开范围</button></div></section>
      <section class="operation-group"><TournamentAnnouncement :tournament-id="tournament.id" :version="tournament.version" :announcement="tournament.announcement" :can-edit="canOrganize && !['completed','canceled'].includes(tournament.status)" :busy="announcementBusy" @save="saveAnnouncement" /></section>
      <TournamentSupplementControls :key="draftOwnerEpoch" :tournament="tournament" :disabled="busy" @change="changeSupplement" />
      <section v-if="tournament.status === 'registration' && !enrollmentLocked" class="operation-group"><header><b>报名与签到</b><span>调整当前阶段或发布新的开赛时间</span></header><div class="actions"><button v-if="tournament.phase === 'registration-open'" @click="setPhase('registration-closed','报名已关闭')">关闭报名</button><button v-if="tournament.phase !== 'registration-open'" @click="setPhase('registration-open','报名已开放')">重新开放报名</button><button v-if="tournament.phase !== 'pre-check-in'" class="primary" @click="setPhase('pre-check-in','已进入赛前签到')">进入赛前签到</button><button v-if="tournament.phase === 'pre-check-in'" @click="setPhase('registration-closed','已退出赛前签到')">退出赛前签到</button></div><div class="postpone"><label><span>报名开放时间</span><input v-model="registrationOpensLocal" type="datetime-local"></label><label><span>报名截止时间</span><input v-model="registrationClosesLocal" type="datetime-local"></label><button :disabled="busy" @click="saveRegistrationWindow">保存报名时间</button></div><p>调整计划开赛时间不会自动改变报名时间。</p><div class="postpone"><label><span>新的计划时间</span><input v-model="postponeAt" type="datetime-local"></label><button :disabled="!postponeAt" @click="postpone">发布延期</button></div>
        <p v-if="timeChanges.length" class="notice" role="status">待发布的当地时间变更 · {{ timeChanges.join(' · ') }}</p>
      </section>
      <TournamentSwissClosure :tournament="tournament" :disabled="busy" @updated="result => emit('updated', result)" />
      <section class="operation-group"><header><b>开赛与结算</b><span>开赛前必须先完成检查</span></header><div class="actions"><button v-if="tournament.status === 'registration'" :disabled="busy || supplementOpen" @click="checkStart">执行开赛检查</button><button v-if="tournament.status === 'registration'" class="primary" :disabled="busy || supplementOpen || !startCheck?.canStart" @click="start">正式开赛</button><button v-if="tournament.status === 'running' && tournament.phase === 'running'" @click="setPhase('result-confirmation','进入成绩确认')">进入成绩确认</button><button v-if="tournament.phase === 'result-confirmation'" @click="setPhase('running','返回赛事进行中')">返回赛事进行中</button><button v-if="tournament.phase === 'result-confirmation'" class="primary" @click="complete">确认成绩并归档</button></div><article v-if="startCheck" class="start-check" :class="{passed:startCheck.canStart}"><b>{{ startCheck.canStart ? '开赛检查通过' : '暂不可开赛' }}</b><p v-if="startCheck.registeredPlayers != null">正式报名 {{ startCheck.registeredPlayers }} / {{ tournament.maxPlayers }}</p><p>正式已签到 {{ startCheck.eligiblePlayers }}</p><p v-if="startCheck.projectedEligiblePlayers != null">预计出席 {{ startCheck.projectedEligiblePlayers }} · 已退赛 {{ startCheck.droppedPlayers }}</p>
        <p v-if="startCheck.suggestedSwissRounds">建议 {{ startCheck.suggestedSwissRounds }} 轮 · 理论上限 {{ startCheck.maxSwissRounds }} 轮。可在下方「赛前调整」修改。</p>
        <TournamentPlanSummary :source="tournament" :check="startCheck" />
        <p v-for="item in startCheck.blockers" :key="item"><span>阻塞</span>{{ item }}</p><p v-for="item in startCheck.warnings" :key="item"><span>提醒</span>{{ item }}</p></article></section>
    </template>

    <section class="transfer-group"><header><div><small>ORGANIZER TRANSFER</small><h2>主办身份交接</h2></div><p>接任者确认后才会取得主办权限。</p></header><div v-if="tournament.pendingOrganizerTransfer" class="pending-transfer"><p><small>等待确认</small><b>{{ tournament.pendingOrganizerTransfer.toUsername }}</b></p><div v-if="tournament.pendingOrganizerTransfer.toAccountId === accountId" class="actions"><button class="primary" @click="decideTransfer(true)">接受交接</button><button @click="decideTransfer(false)">拒绝</button></div></div><div v-else-if="canOrganize" class="transfer-form"><label><span>接任者</span><select v-model="transferAccountId"><option value="">选择本场裁判或主办者好友</option><option v-for="candidate in transferCandidates" :key="candidate.accountId" :value="candidate.accountId">{{ candidate.username }}</option></select></label><label><span>交接理由</span><input v-model.trim="transferReason" placeholder="说明交接原因"></label><button :disabled="!transferAccountId || !transferReason || busy" @click="transferOrganizer">发起交接</button></div></section>

    <section v-if="canOrganize && !['completed','canceled'].includes(tournament.status)" class="danger-zone"><header><div><small>DANGER ZONE</small><h2>取消赛事</h2></div><p>进行中的赛事房间会安全终止，赛事随后归档。</p></header><button class="danger" @click="cancel">{{ cancelArmed ? '确认取消赛事' : '取消赛事' }}</button></section>
  </section>
</template>
<style scoped>.visibility-form{display:grid;grid-template-columns:1fr 1fr auto;gap:10px;align-items:end}.visibility-form label{display:grid;gap:6px;min-width:0}.visibility-form select{width:100%;height:44px;min-height:44px!important;padding:8px}.visibility-form span{color:var(--l12-ui-text-muted);font-size:12px}@media(max-width:700px){.visibility-form{grid-template-columns:1fr}.visibility-form button{min-height:44px}}</style>

<style scoped>
.management-panel{display:grid;gap:14px;color:var(--l12-ui-text)}.management-head,.operation-group>header,.transfer-group>header,.danger-zone>header{display:flex;align-items:flex-end;justify-content:space-between;gap:16px}.management-head small,.transfer-group header small,.danger-zone header small{color:var(--l12-ui-info);font:900 11px ui-monospace,monospace;letter-spacing:.14em}.management-head h2,.transfer-group h2,.danger-zone h2{margin:4px 0;font-size:20px}.management-head p,.transfer-group header>p,.danger-zone header p{margin:0;color:var(--l12-ui-text-muted);font-size:12px}.management-head>span{padding:4px 7px;border:1px solid var(--l12-ui-line-strong);border-radius:999px;color:var(--l12-ui-text-muted);font-size:11px}.automation-state{display:grid;gap:7px;padding:14px;border:1px solid var(--l12-ui-info);background:#0b2025}.automation-state.attention{border-color:var(--l12-ui-danger);background:#271218}.automation-state header{display:flex;justify-content:space-between;gap:12px}.automation-state p{margin:0;color:var(--l12-ui-text-soft);font-size:12px}.reason-field,.postpone label,.transfer-form label{display:grid;gap:5px}.reason-field>span,.postpone label>span,.transfer-form label>span{color:var(--l12-ui-text-muted);font-size:10px;font-weight:800}.reason-field input,.postpone input,.transfer-form input,.transfer-form select{width:100%;min-height:40px;padding:8px}.operation-group,.transfer-group{display:grid;gap:12px;padding:14px;border:1px solid var(--l12-ui-line);background:rgba(7,13,18,.5)}.operation-group>header{align-items:flex-start}.operation-group>header span{color:var(--l12-ui-text-muted);font-size:12px}.actions{display:flex;align-items:center;flex-wrap:wrap;gap:8px}.postpone{display:grid;grid-template-columns:minmax(220px,1fr) auto;align-items:end;gap:8px;padding-top:12px;border-top:1px solid var(--l12-ui-line)}.start-check{display:grid;gap:7px;padding:12px;border-left:3px solid var(--l12-ui-danger);background:#271218}.start-check.passed{border-color:var(--l12-ui-success);background:#10231c}.start-check p{display:flex;gap:8px;margin:0;color:var(--l12-ui-text-soft);font-size:12px}.start-check p span{flex:0 0 auto;color:var(--l12-ui-text-muted);font-weight:900}.transfer-group>header{align-items:flex-start}.pending-transfer{display:flex;align-items:center;justify-content:space-between;gap:12px}.pending-transfer p{display:grid;gap:3px;margin:0}.pending-transfer small{color:var(--l12-ui-text-muted)}.transfer-form{display:grid;grid-template-columns:minmax(220px,.8fr) minmax(220px,1fr) auto;align-items:end;gap:8px}.danger-zone{display:flex;align-items:center;justify-content:space-between;gap:20px;padding:15px;border:1px solid #71343c;background:#211016}.danger-zone header small{color:var(--l12-ui-danger)}.danger-zone .danger{flex:0 0 auto;min-width:132px}
@media(max-width:800px){.transfer-form{grid-template-columns:1fr 1fr}.transfer-form button{grid-column:1/-1}.danger-zone{align-items:flex-start;flex-direction:column}.danger-zone .danger{width:100%}}
@media(max-width:700px){.management-head{align-items:flex-start}.management-head>span{display:none}.operation-group,.transfer-group{padding:12px}.operation-group>header,.transfer-group>header{display:grid}.actions{display:grid;grid-template-columns:1fr 1fr}.actions button{min-height:44px}.postpone,.transfer-form{grid-template-columns:1fr}.reason-field input,.postpone input,.postpone button,.transfer-form input,.transfer-form button,.danger-zone button{min-height:44px}.transfer-form select{height:44px;min-height:44px!important}.transfer-form button{grid-column:auto}.pending-transfer{align-items:flex-start;flex-direction:column}.pending-transfer .actions{width:100%}.danger-zone{padding:12px}.danger-zone>header{display:grid}}
@media(max-width:390px){.actions{grid-template-columns:1fr}}
</style>
