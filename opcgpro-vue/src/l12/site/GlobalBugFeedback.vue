<script setup lang="ts">
import { nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { captureBugClientDiagnostic, l12State } from '@/l12/net'
import { platformState, submitBug } from '@/l12/platform'
import { landscapeTeleportTarget } from '@/l12/mobileViewport'
import { usesSiteUiStates } from './siteUiStateScope'
import { visibleFocusTarget } from './bugFeedbackEntry'

import { feedbackScene, sceneNote, type FeedbackScene } from './feedbackScene'
const scene = ref<FeedbackScene | null>(null)
const chosen = ref<string[]>([])
const eventSeq = ref(0)
const expected = ref('')
const roundStart = ref(0)
watch(roundStart, () => { eventSeq.value = 0; chosen.value = [] }, { flush: 'sync' })
const route = useRoute()
watch(() => route.fullPath, () => {
  if (scene.value) { form.bugDescription = ''; expected.value = '' }
  open.value = false
  scene.value = null
})
watch([chosen, eventSeq, expected, roundStart], () => { draftRevision++ }, { flush: 'sync' })
const open = ref(false)
const dialog = ref<HTMLElement | null>(null)
const busy = ref(false)
const message = ref('')
const form = reactive({ bugDescription: '', suggestion: '' })
let mounted = true
let requestId = 0
let draftRevision = 0
let dialogEpoch = 0
let identityEpoch = 0
let returnFocus: HTMLElement | null = null
let fallbackFocus: HTMLElement | null = null
watch(() => [form.bugDescription, form.suggestion], () => { draftRevision++ }, { flush: 'sync' })
watch(open, () => { dialogEpoch++; message.value = '' }, { flush: 'sync' })
watch(() => [platformState.account?.id, platformState.token], (current, previous) => {
  identityEpoch++
  message.value = ''
  if (current[0] !== previous[0]) {
    scene.value = null
    chosen.value = []
    eventSeq.value = 0
    expected.value = ''
    form.bugDescription = ''
    form.suggestion = ''
  }
}, { flush: 'sync' })
function openFeedback(event: Event) {
  const detail = (event as CustomEvent<{ returnFocus?: HTMLElement; fallbackFocus?: HTMLElement }>).detail
  returnFocus = detail?.returnFocus ?? ((typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null))
  fallbackFocus = detail?.fallbackFocus ?? null
  const replay = (event as CustomEvent<{ scene?: FeedbackScene }>).detail?.scene
  const next = replay ?? (route.path === '/game' && l12State.game ? feedbackScene(l12State.game) : null)
  const sameFrame = scene.value?.matchId === next?.matchId && scene.value?.step === next?.step
    && scene.value?.revision === next?.revision
  if (!sameFrame) {
    form.bugDescription = ''; expected.value = ''
  }
  scene.value = next
  if (!sameFrame) { chosen.value = []; eventSeq.value = 0; roundStart.value = 0 }
  open.value = true
  void nextTick(() => dialog.value?.querySelector<HTMLTextAreaElement>('textarea')?.focus())
}
function closeFeedback() {
  open.value = false
  void nextTick(() => (visibleFocusTarget(returnFocus) ?? visibleFocusTarget(fallbackFocus))?.focus())
}
function onDialogKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') { event.stopPropagation(); closeFeedback(); return }
  if (event.key !== 'Tab' || !dialog.value) return
  event.stopPropagation()
  const actions = Array.from(dialog.value.querySelectorAll<HTMLElement>('button:not(:disabled),textarea:not(:disabled),input:not(:disabled),select:not(:disabled),summary'))
    .filter(element => element.tabIndex >= 0 && element.getClientRects().length > 0)
  if (!actions.length) return
  const first = actions[0]!, last = actions[actions.length - 1]!
  if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus() }
  else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus() }
}
function onWindowKeydown(event: KeyboardEvent) {
  if (!open.value || event.key !== 'Escape' || event.defaultPrevented) return
  event.preventDefault()
  event.stopImmediatePropagation()
  closeFeedback()
}
onMounted(() => {
  window.addEventListener('l12-open-bug-feedback', openFeedback)
  window.addEventListener('keydown', onWindowKeydown, true)
})
onBeforeUnmount(() => {
  mounted = false
  window.removeEventListener('l12-open-bug-feedback', openFeedback)
  window.removeEventListener('keydown', onWindowKeydown, true)
})

async function submit() {
  if (busy.value || !mounted) return
  const bugDescription = form.bugDescription.trim()
  const suggestion = form.suggestion.trim()
  if (!bugDescription && !suggestion) { message.value = 'Bug提交或优化建议至少填写一项'; return }
  const currentRequest = ++requestId
  const submittedDraft = draftRevision
  const submittedDialog = dialogEpoch
  const submittedIdentity = identityEpoch
  const note = scene.value ? sceneNote(scene.value, eventSeq.value, chosen.value, roundStart.value) : ''
  const description = [note, bugDescription ? `【Bug提交】\n${bugDescription}` : '',
    expected.value.trim() ? '【预期结果】\n' + expected.value.trim() : '',
    suggestion ? `【优化建议】\n${suggestion}` : ''].filter(Boolean).join('\n\n')
  if (description.length > 5000) { message.value = '含定位和卡效共 ' + description.length + ' 字，请精简到 5000 字以内'; return }
  const context = { page: route.path,
    roomCode: scene.value?.roomCode ?? (route.meta?.replay ? undefined : l12State.room?.roomCode),
    matchId: scene.value?.matchId ?? (route.meta?.replay ? undefined : l12State.game?.matchId) }
  const sameIdentity = () => mounted && submittedIdentity === identityEpoch
  const ownsDraft = () => sameIdentity() && currentRequest === requestId && open.value
    && submittedDialog === dialogEpoch && submittedDraft === draftRevision
  busy.value = true
  message.value = ''
  try {
    const diagnostic = await captureBugClientDiagnostic(context.page)
    // Diagnostics may finish after logout or component disposal. Never post the old draft as a new user.
    if (!sameIdentity()) return
    const clientDiagnostic = { ...diagnostic, roomCode: context.roomCode, matchId: context.matchId }
    const report = await submitBug({
      title: bugDescription && suggestion ? 'Bug与优化建议' : bugDescription ? 'Bug提交' : '优化建议',
      description,
      ...context,
      version: String(import.meta.env.VITE_APP_VERSION || 'dev'),
      clientDiagnostic,
    })
    if (ownsDraft()) {
      form.bugDescription = ''
      form.suggestion = ''
      expected.value = ''; chosen.value = []; eventSeq.value = 0; roundStart.value = 0
      message.value = `已提交：${report.id}`
    }
  } catch (error) {
    if (ownsDraft()) message.value = error instanceof Error ? error.message : '提交失败'
  } finally {
    if (mounted && currentRequest === requestId) busy.value = false
  }
}
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <div v-if="open" class="bug-feedback-mask" @click.self="closeFeedback">
      <section ref="dialog" class="bug-feedback-dialog" :class="{ 'ui-state-scope': usesSiteUiStates(route.meta) }" role="dialog" aria-modal="true" aria-labelledby="bug-feedback-title" @keydown="onDialogKeydown">
        <header><div><small>BUG REPORT</small><h2 id="bug-feedback-title">反馈 Bug</h2></div><button aria-label="关闭反馈" @click="closeFeedback">×</button></header>
        <p>Bug提交和优化建议可分别填写，任意一项有内容即可提交。页面、房间、对局、版本与时间会自动附带。</p>
        <section v-if="scene" class="scene">
          <strong>{{ scene.when }} · {{ scene.step == null ? '当前局面' : '回放第 ' + (scene.step + 1) + ' 步' }}</strong>
          <label v-if="scene.starts.length">问题回合
            <select v-model="roundStart"><option :value="0">当前步骤</option>
              <option v-for="r in scene.starts" :key="r.step" :value="r.step">{{ r.label }} · 第 {{ r.step }} 步</option>
            </select>
          </label>
          <label v-if="!roundStart && scene.events.length">问题发生位置
            <select v-model="eventSeq"><option :value="0">定位到打开反馈时的局面</option>
              <option v-for="e in scene.events" :key="e.seq" :value="e.seq">#{{ e.seq }}　{{ e.label }}</option>
            </select>
          </label>
          <details v-if="!roundStart && scene.cards.length"><summary>引用涉事卡牌及效果（已选 {{ chosen.length }}）</summary>
            <label v-for="c in scene.cards" :key="c.key" class="quote">
              <input v-model="chosen" type="checkbox" :value="c.key" :disabled="chosen.length >= 3 && !chosen.includes(c.key)" />
              <span>{{ c.label }}<small v-if="chosen.includes(c.key)">{{ c.effect }}</small></span>
            </label>
          </details>
          <small v-if="roundStart">将定位到所选回合开始，不附带当前步骤的卡牌。</small>
          <small v-else>可引用当前可见的事件与卡牌，最多三张。</small>
        </section>
        <label>{{ scene ? '实际结果' : 'Bug提交' }}<textarea v-model="form.bugDescription" maxlength="5000" rows="6" placeholder="描述大厅或对局中触发Bug的操作和实际现象；提及卡牌的时候请勿使用俗称，最好使用卡牌编号（例：S01-0001）……提交时会自动附带当前页面信息。"/></label>
        <label v-if="scene">预期结果（选填）<textarea v-model="expected" maxlength="800" rows="2" placeholder="你认为当时应该发生什么？"/></label>
        <label>优化建议<textarea v-model="form.suggestion" maxlength="5000" rows="5" placeholder="描述你希望优化的Bug、操作体验或界面效果"/></label>
        <div class="bug-context"><span>提交身份：{{ platformState.account?.username || '匿名玩家' }}</span><span>页面：{{ route.fullPath }}</span><span v-if="scene?.roomCode">房间：{{ scene.roomCode }}</span></div>
        <p v-if="message" class="bug-message">{{ message }}</p>
        <footer><button @click="closeFeedback">取消</button><button class="submit" :disabled="busy" @click="submit">{{ busy ? '提交中…' : '提交反馈' }}</button></footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.bug-feedback-dialog .scene small{font:inherit;letter-spacing:normal;color:#b2c1c7}
.scene label{min-width:0}.scene select{box-sizing:border-box;font:inherit}
.scene{display:grid;min-width:0;gap:10px;margin:14px 0;padding:14px;background:#101f28;border:1px solid #40525d;border-radius:10px;overflow-wrap:anywhere}
.scene strong{color:#e9c585}.scene small{display:block;color:#b2c1c7}.scene select{width:100%;max-width:100%;min-width:0;padding:9px;background:#142630;color:#eef4f6;border:1px solid #56727f;color-scheme:dark}
.scene summary{cursor:pointer}.scene .quote{display:flex;align-items:flex-start;gap:8px}.scene .quote input{flex:0 0 18px;width:18px;height:18px;margin:2px 0;padding:0;accent-color:#cda262}.scene .quote input:focus-visible{outline:2px solid #56bec5;outline-offset:2px}.scene .quote span{flex:1;min-width:0;line-height:1.55}.scene summary,.scene label{line-height:1.6}
.scene details[open]{max-height:225px;overflow:auto}.scene select{margin-top:6px}.scene .quote{margin-top:8px}
.bug-feedback-mask{position:fixed;z-index:5000;inset:0;display:grid;grid-template-columns:minmax(0,1fr);place-items:center;padding:20px;background:rgba(1,4,7,.78);backdrop-filter:blur(8px)}.bug-feedback-dialog{box-sizing:border-box;width:min(560px,95vw);max-width:100%;min-width:0;max-height:calc(100dvh - 40px);overflow:auto;padding:22px;border:1px solid #687277;background:#101820;color:#f3f0e8;box-shadow:0 30px 90px #000;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.bug-feedback-dialog header{display:flex;align-items:center;justify-content:space-between}.bug-feedback-dialog small{color:#d5b85e;font:900 14px monospace;letter-spacing:.18em}.bug-feedback-dialog h2{margin:4px 0;font-size:24px}.bug-feedback-dialog header button{width:34px;height:34px;border:1px solid #515d64;background:#080d11;color:#fff;font-size:20px}.bug-feedback-dialog>p{color:#89959b;font-size:14px;line-height:1.7}.bug-feedback-dialog label{display:block;margin-top:15px;color:#c7ccca;font-size:14px;font-weight:900}.bug-feedback-dialog input,.bug-feedback-dialog textarea{box-sizing:border-box;width:100%;margin-top:7px;padding:12px;border:1px solid #46535b;background:#070d12;color:#fff;font:700 14px 'Microsoft YaHei','微软雅黑';outline:none;resize:vertical}.bug-feedback-dialog input:focus,.bug-feedback-dialog textarea:focus{border-color:#56bec5}.bug-context{display:flex;flex-wrap:wrap;gap:6px;margin-top:12px}.bug-context span{padding:4px 7px;background:#172129;color:#88959a;font-size:14px}.bug-message{color:#e5c76d!important;font-weight:900}.bug-feedback-dialog footer{display:flex;flex-wrap:wrap;justify-content:center;gap:10px;margin-top:18px}.bug-feedback-dialog footer button{min-width:120px;padding:11px;border:1px solid #5b676d;background:#121b22;color:#fff;font-weight:900}.bug-feedback-dialog footer .submit{border-color:#d8ba62;background:#d8ba62;color:#111}
@media(max-width:760px),(max-height:520px){.bug-feedback-dialog{padding:17px}}
</style>
