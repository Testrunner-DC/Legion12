<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { getResponsePreference, l12State, setResponsePreference, type ResponseMode } from '../net'
import { friendApi } from '../platform'
import { reportOpponent, requestMatchDraw, resolveMatchDraw } from '../matchGovernance'
import BattleSessionDialog from './BattleSessionDialog.vue'
import SocialPopover from '../site/SocialPopover.vue'
import { chatResource } from '../chatResource'
import { landscapeTeleportTarget } from '../mobileViewport'
import { focusDialog, handleDialogKeydown } from '../site/bugFeedbackEntry'

defineEmits<{ settings: [] }>()

let dockOpener: HTMLElement | null = null
const showFriends = ref(false)
const settingsAnchor = ref<HTMLElement | null>(null)
const friendsAnchor = ref<HTMLElement | null>(null)
const chatUnread = computed(() => Object.values(chatResource.state.threads).reduce((sum, item) => sum + item.unread, 0))
function toggleFriends(event: Event) { friendsAnchor.value = event.currentTarget as HTMLElement; showFriends.value = !showFriends.value }
const showTools = ref(false)
const toolsDialog = ref<HTMLElement | null>(null)
const drawDialog = ref<HTMLElement | null>(null)
const responseOpen = ref(false)
const toolView = ref<'menu' | 'draw' | 'report' | 'response'>('menu')
const drawReason = ref('')
const reportDescription = ref('')
const notice = ref('')
const busy = ref(false)
const pendingClientId = ref('')
let acknowledgementTimer: ReturnType<typeof window.setTimeout> | undefined
const responseDraft = ref<ResponseMode>('default')
const responseRequestId = ref('')
const responseEdited = ref(false)

const governance = computed(() => l12State.game?.matchGovernance)
const drawRequest = computed(() => governance.value?.drawRequest ?? null)
const connection = computed(() => {
  if (l12State.connectionIssue === 'authentication') return '登录状态失效'
  if (l12State.connectionIssue === 'superseded') return '已由其他页面接管'
  if (l12State.connectionIssue === 'maintenance') return '维护中'
  if (l12State.status === 'connecting') return '连接恢复中'
  return l12State.status === 'online' ? '连接正常' : '对战连接中断'
})

watch(() => drawRequest.value?.viewerCanRespond ? drawRequest.value.id : '', id => {
  responseOpen.value = Boolean(id)
}, { immediate: true })

watch(() => l12State.matchGovernanceResult, result => {
  if (!result || !pendingClientId.value || result.clientRequestId !== pendingClientId.value) return
  notice.value = result.message
  busy.value = false
  if (result.action === 'report-opponent' && result.status === 'submitted') {
    reportDescription.value = ''
    toolView.value = 'menu'
  }
  if (result.action === 'request-draw' && result.status === 'pending') {
    drawReason.value = ''
    toolView.value = 'menu'
  }
  if (result.action === 'resolve-draw' && (result.status === 'accepted' || result.status === 'rejected'))
    responseOpen.value = false
  pendingClientId.value = ''
  clearAcknowledgementTimer()
})

function clearAcknowledgementTimer() {
  if (acknowledgementTimer !== undefined) window.clearTimeout(acknowledgementTimer)
  acknowledgementTimer = undefined
}

// A timed-out request may still have reached the server. Unlock the controls,
// keep the unsaved choice visible and never retry the command automatically.
function releaseUnconfirmedRequest() {
  clearAcknowledgementTimer()
  pendingClientId.value = ''
  responseRequestId.value = ''
  busy.value = false
}

watch(() => l12State.status, status => {
  if ((!pendingClientId.value && !responseRequestId.value) || status === 'online') return
  releaseUnconfirmedRequest()
  notice.value = '对战连接已中断；恢复后请先查看操作结果，再重试'
})

watch(() => l12State.responsePreference, value => {
  if (!responseEdited.value && !responseRequestId.value) responseDraft.value = value.confirmedMode
}, { immediate: true, deep: true })

watch(() => l12State.responsePreferenceResult, result => {
  if (!result) return
  const stale = responseRequestId.value && result.requestId !== responseRequestId.value
  if (!responseRequestId.value || stale) return
  clearAcknowledgementTimer()
  responseEdited.value = false
  responseDraft.value = result.confirmedMode
  busy.value = false
  responseRequestId.value = ''
  notice.value = result.matchApplied && result.accountSynced
    ? '响应设置已保存'
    : result.matchApplied && result.syncPending
      ? '本局设置已确认，账号同步待重试'
      : '设置未写入本局，已恢复到服务器确认值'
}, { deep: true })

function awaitAcknowledgement(clientRequestId: string) {
  clearAcknowledgementTimer()
  acknowledgementTimer = window.setTimeout(() => {
    if (pendingClientId.value !== clientRequestId && responseRequestId.value !== clientRequestId) return
    releaseUnconfirmedRequest()
    notice.value = '尚未收到操作结果；请先查看本局是否已更新，再重试'
  }, 12_000)
}

function closeOverlays() {
  showFriends.value = false
  showTools.value = false
  responseOpen.value = false
}
function keydown(event: KeyboardEvent) {
  if (event.key !== 'Escape') return
  if (responseOpen.value) responseOpen.value = false
  else closeOverlays()
}
watch([showFriends, showTools, responseOpen], (open, was) => {
  const anyOpen = open.some(Boolean), anyWas = was.some(Boolean)
  if (anyOpen && !anyWas) dockOpener = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
  if (!anyOpen && anyWas && dockOpener) {
    const opener = dockOpener
    dockOpener = null
    requestAnimationFrame(() => {
      if (drawDialog.value || toolsDialog.value || document.querySelector('dialog[open]')) return
      if (opener.isConnected && opener.getClientRects().length) opener.focus()
      else document.querySelector<HTMLElement>('.l12-prompt-overlay:not(.minimized) [tabindex="-1"]')?.focus({preventScroll:true})
    })
  }
})
// The incoming draw covers any open tool form. Give the temporary close
// button focus first, and return to the form when the draw is dismissed.
function focusUtilityDialog() {
  const dialog = drawDialog.value ?? toolsDialog.value
  if (!dialog || dialog.contains(document.activeElement) || document.querySelector('dialog[open]')) return
  const checked = dialog.querySelector<HTMLInputElement>('input:checked:enabled')
  if (checked) checked.focus()
  else focusDialog(dialog)
}
watch([toolsDialog, drawDialog, toolView, busy], focusUtilityDialog, { flush:'post' })
// A native session dialog may close after a draw arrived. Its browser-driven
// focus restoration must stop at the highest remaining dialog.
watch([toolsDialog, drawDialog], ([tools, draw], _, cleanup) => {
  if (!tools && !draw) return
  document.addEventListener('focusin', focusUtilityDialog)
  document.addEventListener('close', focusUtilityDialog, true)
  cleanup(() => {
    document.removeEventListener('focusin', focusUtilityDialog)
    document.removeEventListener('close', focusUtilityDialog, true)
  })
}, { flush:'post' })

function onToolTab(event: KeyboardEvent) {
  const dialog = event.currentTarget as HTMLElement
  // Native radio groups use only the checked radio as a Tab stop.
  const radio = dialog.querySelector<HTMLInputElement>('input:checked:enabled')
  if (radio) {
    const actions = dialog.querySelectorAll<HTMLButtonElement>('footer button:enabled')
    const last = actions[actions.length - 1]
    if (last && event.target === (event.shiftKey ? radio : last)) {
      event.preventDefault()
      if (event.shiftKey) last.focus()
      else radio.focus()
    }
    return
  }
  handleDialogKeydown(event, dialog, closeOverlays)
}
onMounted(() => window.addEventListener('keydown', keydown))
onBeforeUnmount(() => {
  window.removeEventListener('keydown', keydown)
  clearAcknowledgementTimer()
})

const pendingBlock = ref<{ id: string; name: string } | null>(null)
watch([showTools, () => governance.value?.opponentAccountId, () => l12State.game?.matchId, () => l12State.spectating],
  () => { pendingBlock.value = null })

function requestBlock() {
  const id = governance.value?.opponentAccountId
  if (id && !busy.value) pendingBlock.value = { id, name: governance.value?.opponentName || '对方' }
}
async function blockOpponent() {
  const accountId = pendingBlock.value?.id
  pendingBlock.value = null
  if (!accountId || accountId !== governance.value?.opponentAccountId || busy.value || l12State.spectating) return
  busy.value = true
  notice.value = ''
  try { notice.value = (await friendApi.block(accountId)).message }
  catch (error) { notice.value = error instanceof Error ? error.message : '屏蔽失败' }
  finally { busy.value = false }
}

function submitDrawRequest() {
  const reason = drawReason.value.trim()
  if (!reason) { notice.value = '请输入所出现的Bug给对方申请平局'; return }
  if (l12State.status !== 'online') { notice.value = '对战连接未就绪，请等待恢复后重试'; return }
  if (!governance.value?.canRequestDraw) {
    notice.value = governance.value?.drawUnavailableReason || '当前对局不能申请平局'
    return
  }
  busy.value = true
  notice.value = '正在等待服务器确认…'
  pendingClientId.value = requestMatchDraw(reason)
  awaitAcknowledgement(pendingClientId.value)
}

function submitPlayerReport() {
  const description = reportDescription.value.trim()
  if (!description) { notice.value = '请输入举报内容'; return }
  if (l12State.status !== 'online') { notice.value = '对战连接未就绪，请等待恢复后重试'; return }
  if (!governance.value?.canReportOpponent) {
    notice.value = governance.value?.reportUnavailableReason || '当前无法举报对方'
    return
  }
  busy.value = true
  notice.value = '正在等待服务器确认…'
  pendingClientId.value = reportOpponent(description)
  awaitAcknowledgement(pendingClientId.value)
}

function answerDraw(accept: boolean) {
  const request = drawRequest.value
  if (!request?.viewerCanRespond || busy.value) return
  if (l12State.status !== 'online') { notice.value = '对战连接未就绪，请等待恢复后重试'; return }
  busy.value = true
  notice.value = '正在等待服务器确认…'
  pendingClientId.value = request.id
  resolveMatchDraw(request.id, accept)
  awaitAcknowledgement(request.id)
}

function openResponseSettings() {
  toolView.value = 'response'
  notice.value = ''
  responseEdited.value = false
  responseDraft.value = l12State.responsePreference.confirmedMode
  getResponsePreference()
}

function saveResponseSettings() {
  if (busy.value) return
  if (l12State.status !== 'online') { notice.value = '对战连接未就绪，请等待恢复后重试'; return }
  busy.value = true
  notice.value = '正在等待服务器确认…'
  responseRequestId.value = setResponsePreference(responseDraft.value)
  awaitAcknowledgement(responseRequestId.value)
}
</script>

<template>
  <aside class="battle-utility-dock" :class="{ 'spectator-utilities': l12State.spectating }" aria-label="对局通用功能">
    <button ref="settingsAnchor" type="button" title="设置" aria-label="打开对局设置" @click="$emit('settings')">
      <svg aria-hidden="true" viewBox="0 0 24 24"><path d="M12 8.5a3.5 3.5 0 1 0 0 7 3.5 3.5 0 0 0 0-7Zm8.2 4.9v-2.8l-2-.7a7 7 0 0 0-.7-1.6l.9-1.9-2-2-1.9.9a7 7 0 0 0-1.6-.7l-.7-2H9.4l-.7 2a7 7 0 0 0-1.6.7l-1.9-.9-2 2 .9 1.9a7 7 0 0 0-.7 1.6l-2 .7v2.8l2 .7c.2.6.4 1.1.7 1.6l-.9 1.9 2 2 1.9-.9c.5.3 1 .5 1.6.7l.7 2h2.8l.7-2c.6-.2 1.1-.4 1.6-.7l1.9.9 2-2-.9-1.9c.3-.5.5-1 .7-1.6l2-.7Z"/></svg>
    </button>
    <button type="button" title="好友与聊天" aria-label="打开好友功能" :aria-expanded="showFriends" @click="toggleFriends($event)">
      <span v-if="chatUnread" class="battle-chat-unread" :aria-label="`${chatUnread} 条未读消息`">{{ chatUnread }}</span>
      <svg aria-hidden="true" viewBox="0 0 24 24"><path d="M8.2 11.2a4.1 4.1 0 1 0 0-8.2 4.1 4.1 0 0 0 0 8.2Zm7.7-.9a3.2 3.2 0 1 0 0-6.4 3.2 3.2 0 0 0 0 6.4ZM1.8 20.8h12.8v-2.1c0-3.5-2.9-6.3-6.4-6.3s-6.4 2.8-6.4 6.3v2.1Zm13.8 0h6.6v-1.7c0-3.1-2.2-5.7-5.2-6.2a7.8 7.8 0 0 1-1.4 7.9Z"/></svg>
    </button>
    <button v-if="!l12State.spectating" type="button" title="对局工具" aria-label="打开对局工具" @click="showTools = true; toolView = 'menu'">
      <svg aria-hidden="true" viewBox="0 0 24 24"><circle cx="5" cy="12" r="2.1"/><circle cx="12" cy="12" r="2.1"/><circle cx="19" cy="12" r="2.1"/></svg>
    </button>
  </aside>

  <Teleport :to="landscapeTeleportTarget()">
    <SocialPopover v-if="showFriends" :anchor="friendsAnchor" :position-anchor="settingsAnchor" :teleport-target="landscapeTeleportTarget()" layer="battle" :initial-tab="!l12State.spectating && governance?.opponentAccountId && l12State.game?.phase !== 'GameOver' ? 'opponent' : 'friends'" :opponent-id="!l12State.spectating ? governance?.opponentAccountId : undefined" :opponent-name="governance?.opponentName" :match-id="l12State.game?.matchId" :opponent-read-only="l12State.game?.phase === 'GameOver' || l12State.leavingRoom" :spectators="l12State.game?.spectators || []" :table-channel="!!l12State.game?.matchId && (!l12State.spectating || l12State.refereeControlsEnabled)" @close="showFriends = false"/>

    <BattleSessionDialog v-if="pendingBlock" danger blocking title="屏蔽对方？"
      :detail="'屏蔽「' + pendingBlock.name + '」后将不再接受其消息或好友申请，不会影响当前对局或匹配。'"
      accept="确认屏蔽" cancel="取消" @accept="blockOpponent" @cancel="pendingBlock = null" />
    <div v-if="showTools && !l12State.spectating" class="battle-modal-mask" @click.self="showTools = false">
      <section ref="toolsDialog" class="battle-dialog tools-dialog" role="dialog" aria-modal="true" aria-labelledby="battle-tools-title"
        tabindex="-1" @keydown.tab.stop="onToolTab" @keydown.esc.stop.prevent="closeOverlays">
        <!-- User decision 2026-12-03: no title row; the heading stays for screen readers
             and the close control joins the action row at the bottom. -->
        <h2 id="battle-tools-title" class="visually-hidden">对局工具</h2>
        <p class="connection" role="status"><i :class="l12State.status"/>{{ connection }}</p>

        <div v-if="toolView === 'menu'" class="tool-menu" data-ui-contract="equal-option-group">
          <button type="button" :disabled="busy" @click="openResponseSettings">响应设置<span>默认 / 仅有效响应 / 5秒关闭无效响应</span></button>
          <button type="button" :disabled="!governance?.canRequestDraw || busy" @click="toolView = 'draw'; notice = ''">申请平局<span>{{ governance?.drawUnavailableReason || '本局双方合计仅可申请一次' }}</span></button>
          <button type="button" :disabled="!governance?.opponentAccountId || busy" @click="requestBlock">屏蔽对方<span>拒收消息与好友申请，不影响本局或匹配</span></button>
          <button type="button" :disabled="!governance?.canReportOpponent || busy" @click="toolView = 'report'; notice = ''">举报对方<span>{{ governance?.reportUnavailableReason || '提交对方违规行为' }}</span></button>
          <button v-if="drawRequest?.viewerCanRespond" type="button" class="attention" @click="responseOpen = true">处理平局申请<span>{{ drawRequest.requesterName }} 正在等待答复</span></button>
          <p v-else-if="drawRequest?.status === 'pending'">平局申请等待 {{ drawRequest.responderName }} 处理。</p>
        </div>
        <footer v-if="toolView === 'menu'" class="tools-actions" data-ui-contract="equal-action-group">
          <button type="button" aria-label="关闭对局工具" @click="showTools = false">关闭</button>
        </footer>

        <form v-else-if="toolView === 'response'" class="response-settings-form" @submit.prevent="saveResponseSettings">
          <fieldset :disabled="busy" @change="responseEdited = true">
            <legend>响应窗口模式</legend>
            <label><input v-model="responseDraft" name="response-mode" type="radio" value="default"><span><b>默认</b><small>按公开场面与可用牌池提示潜在响应</small></span></label>
            <label><input v-model="responseDraft" name="response-mode" type="radio" value="valid-only"><span><b>仅有效响应</b><small>没有实际可执行响应时直接让过</small></span></label>
            <label><input v-model="responseDraft" name="response-mode" type="radio" value="invalid-five-seconds"><span><b>5秒关闭无效响应</b><small>存在潜在响应但当前无可执行选项时，5秒后自动让过</small></span></label>
          </fieldset>
          <p v-if="l12State.responsePreference.syncPending">本局设置已确认，账号同步待重试。</p>
          <footer data-ui-contract="equal-action-group"><button type="button" @click="toolView = 'menu'">返回</button><button class="primary" :disabled="busy" type="submit">{{ busy ? '保存中…' : '保存设置' }}</button></footer>
        </form>

        <form v-else-if="toolView === 'draw'" @submit.prevent="submitDrawRequest">
          <label>申请原因<textarea v-model="drawReason" maxlength="1000" rows="5" placeholder="输入所出现的Bug给对方申请平局"/></label>
          <p>双人对局（含排位）进行中可申请。每局双方合计仅限一次，接受或拒绝后均不能再申请。</p>
          <footer data-ui-contract="equal-action-group"><button type="button" @click="toolView = 'menu'">返回</button><button class="primary" :disabled="busy || !drawReason.trim()" type="submit">{{ busy ? '提交中…' : '发送申请' }}</button></footer>
        </form>

        <form v-else @submit.prevent="submitPlayerReport">
          <label>举报内容<textarea v-model="reportDescription" maxlength="5000" rows="7" placeholder="请描述对方行为、发生时间与可核查细节" required/></label>
          <p>举报将提交审核。</p>
          <footer data-ui-contract="equal-action-group"><button type="button" @click="toolView = 'menu'">返回</button><button class="primary" :disabled="busy || !reportDescription.trim()" type="submit">{{ busy ? '提交中…' : '提交举报' }}</button></footer>
        </form>
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      </section>
    </div>

    <div v-if="responseOpen && drawRequest?.viewerCanRespond" class="battle-modal-mask response-mask">
      <section ref="drawDialog" class="battle-dialog response-dialog" role="alertdialog" aria-modal="true" aria-labelledby="draw-response-title" aria-describedby="draw-response-reason"
        tabindex="-1" @keydown.tab.stop="onToolTab" @keydown.esc.stop.prevent="responseOpen = false">
        <header><div><small>DRAW REQUEST</small><h2 id="draw-response-title">{{ drawRequest.requesterName }} 申请平局</h2></div><button type="button" aria-label="暂时关闭平局申请" @click="responseOpen = false">×</button></header>
        <p id="draw-response-reason" class="draw-reason">{{ drawRequest.reason }}</p>
        <p>接受：本局以平局结束。拒绝：继续对局。</p>
        <footer data-ui-contract="equal-action-group"><button type="button" :disabled="busy" @click="answerDraw(false)">拒绝平局</button><button type="button" class="primary" :disabled="busy" @click="answerDraw(true)">接受平局</button></footer>
        <p v-if="notice" class="notice" role="status">{{ notice }}</p>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
/* Leave room for the sticky 48px actions, their padding, and the mode copy. */
.response-settings-form { scroll-padding-block-end: 56px }
.response-settings-form input[type="radio"] { scroll-margin-block: 24px }
.battle-utility-dock{position:relative;z-index:1;display:grid;box-sizing:border-box;width:100%;height:60px;grid-template-columns:repeat(3,1fr);padding:1px;background:linear-gradient(0deg,#0c1419ba,transparent);font-size:var(--l12-board-copy,13px)}.battle-utility-dock button{display:grid;min-width:0;height:58px;place-items:center;border:0;background:transparent;color:#e9d285}.battle-utility-dock button:hover,.battle-utility-dock button:focus-visible{background:#1c303c;color:#fff;outline:1px solid #e9d285;outline-offset:-2px}.battle-utility-dock svg{width:24px;height:24px;fill:currentColor}.battle-modal-mask{position:fixed;z-index:4700;inset:0;display:grid;place-items:center;padding:18px;background:var(--l12-scrim-battle,rgba(2,4,5,.78));backdrop-filter:var(--l12-scrim-battle-blur,blur(7px));font-family:'Microsoft YaHei','微软雅黑',sans-serif;font-size:14px}.battle-dialog{box-sizing:border-box;width:min(600px,96vw);max-height:90vh;overflow:auto;border:1px solid #647179;background:#101820;color:#f3f0e8;box-shadow:0 30px 90px #000}.battle-dialog>header{position:sticky;z-index:2;top:0;display:flex;align-items:center;justify-content:space-between;gap:18px;padding:16px 18px;border-bottom:1px solid #38464e;background:#101820}.battle-dialog h2{margin:2px 0;font-size:23px}.battle-dialog small{color:#d5b85e;font:900 14px monospace;letter-spacing:.14em}.battle-dialog>header>button{flex:none;width:35px;height:35px;border:1px solid #52616a;background:#080d11;color:#fff;font-size:22px}.friends-shell{width:min(1100px,96vw)}.friends-shell :deep(.friends-page){box-sizing:border-box;width:100%;min-height:0;padding:18px}.tools-dialog{padding-bottom:18px}.connection{display:flex;align-items:center;gap:8px;margin:14px 18px;color:#aeb9bd}.connection i{width:8px;height:8px;border-radius:50%;background:#b66572}.connection i.online{background:#60d3a4}.connection i.connecting{background:#e5c66e}.tool-menu{display:grid;gap:8px;padding:0 18px}.tool-menu>button{display:flex;align-items:center;justify-content:space-between;gap:18px;min-height:56px;padding:10px 13px;border:1px solid #485760;background:#111f28;color:#fff;font:900 15px 'Microsoft YaHei','微软雅黑';text-align:left}.tool-menu>button span{color:#89979d;font-size:14px;font-weight:400;text-align:right}.tool-menu>button:disabled{opacity:.45}.tool-menu>button.attention{border-color:#d1b35c;background:#29220f;color:#f2d77f}.tool-menu>p{margin:4px 0;padding:10px;border-left:3px solid #d1b35c;background:#211c0f;color:#dac882;font-size:14px}.tools-dialog form{padding:0 18px}.tools-dialog label{display:block;color:#d8dcda;font-size:14px;font-weight:900}.tools-dialog textarea{box-sizing:border-box;width:100%;margin-top:8px;padding:12px;border:1px solid #4a5961;background:#070d12;color:#fff;font:700 14px 'Microsoft YaHei','微软雅黑';resize:vertical}.tools-dialog form>p,.response-dialog>p{color:#8f9ca1;font-size:14px;line-height:1.7}.battle-dialog footer{display:flex;justify-content:flex-end;gap:9px;margin-top:16px}.battle-dialog footer button{min-width:120px;padding:10px 12px;border:1px solid #56646b;background:#111b22;color:#fff;font:900 14px 'Microsoft YaHei','微软雅黑'}.battle-dialog footer button.primary{border-color:#d4b85f;background:#d4b85f;color:#111}.battle-dialog footer button:disabled{opacity:.5}.notice{margin:14px 18px 0;padding:9px;border-left:3px solid #d3b75f;background:#221c0e;color:#ead080;font-size:14px}.response-mask{z-index:4900}.response-dialog{padding-bottom:18px}.response-dialog>p{margin:14px 18px}.response-dialog .draw-reason{padding:13px;border:1px solid #52616a;background:#081016;color:#fff;white-space:pre-wrap}.response-dialog footer{padding:0 18px}
@media(max-width:700px){.friends-shell :deep(.friends-page){padding:12px}.battle-modal-mask{padding:8px}.tool-menu>button{align-items:flex-start;flex-direction:column;gap:4px}.tool-menu>button span{text-align:left}}
.friends-shell :deep(.friends-page>header){display:none}
.tool-menu{grid-template-columns:repeat(2,minmax(0,1fr))}
.tool-menu>button{min-width:0;min-height:86px;align-items:flex-start;justify-content:center;flex-direction:column;gap:5px}
.tool-menu>button span{display:block;line-height:1.45;text-align:left;overflow-wrap:anywhere}
.tool-menu>button.attention,.tool-menu>p{grid-column:1/-1}
@media(max-width:700px){.tool-menu{grid-template-columns:1fr}.tool-menu>button.attention,.tool-menu>p{grid-column:auto}}
.tool-menu>button{box-sizing:border-box;height:86px;min-height:86px;max-height:86px;overflow:hidden}.tool-menu>button span{display:-webkit-box;overflow:hidden;-webkit-box-orient:vertical;-webkit-line-clamp:2}.tool-menu>button.attention{grid-column:auto}.tool-menu>p{grid-column:1/-1}
.battle-dialog .tools-actions{display:flex;justify-content:flex-end;margin-top:2px}.battle-dialog footer button{box-sizing:border-box;width:132px;min-width:132px;max-width:132px;height:48px;min-height:48px;max-height:48px;padding:7px 10px;line-height:1.25;text-align:center;white-space:normal;overflow:hidden;text-wrap:balance}
.response-settings-form fieldset{display:grid;gap:8px;margin:0;padding:0;border:0}.response-settings-form fieldset>label{display:flex;align-items:center;gap:11px;padding:11px;border:1px solid #485760;background:#0b141a;cursor:pointer}.response-settings-form input{width:18px;height:18px;accent-color:#d4b85f}.response-settings-form label span{display:grid;gap:3px}.response-settings-form label b{color:#fff}.response-settings-form label small{color:#93a0a5;font:400 13px 'Microsoft YaHei','微软雅黑';letter-spacing:0}
</style>
<style scoped>
/* Leave room for the sticky 48px actions, their padding, and the mode copy. */
.response-settings-form { scroll-padding-block-end: 56px }
.response-settings-form input[type="radio"] { scroll-margin-block: 24px }
.battle-utility-dock.spectator-utilities{grid-template-columns:repeat(2,1fr)}.battle-utility-dock>button{position:relative}.battle-chat-unread{position:absolute;top:3px;right:3px;min-width:16px;padding:2px;border-radius:10px;background:#9b3341;color:#fff;font-size:11px}
</style>
