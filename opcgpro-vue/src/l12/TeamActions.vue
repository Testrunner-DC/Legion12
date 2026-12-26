<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, useId, watch } from 'vue'

interface TeamNotice {
  sender: number
  code: string
  until: string
}

interface TeamState {
  revision: number
  owner: number | null
  ownerUntil: string | null
  offerBy: number | null
  offerUntil: string | null
  notice: TeamNotice | null
}

interface Props {
  me: number
  teammate: string
  state: TeamState
  canAct: boolean
  disabled?: boolean
  serverOffsetMs?: number
}

const props = withDefaults(defineProps<Props>(), {
  disabled: false,
  serverOffsetMs: 0,
})

const emit = defineEmits<{
  (e: 'operate', operation: string, revision: number): void
  (e: 'refresh'): void
}>()

const uid = useId()
const signalPanelId = `${uid}-signals`
const offerTitleId = `${uid}-offer-title`
const offerDescId = `${uid}-offer-desc`

type SignalCode = 'wait' | 'go' | 'defend' | 'pass' | 'thanks'
type SignalOperation = `signal:${SignalCode}`

interface SignalDef {
  code: SignalCode
  label: string
  operation: SignalOperation
}

const SIGNALS: readonly SignalDef[] = [
  { code: 'wait', label: '等一下', operation: 'signal:wait' },
  { code: 'go', label: '你先行动', operation: 'signal:go' },
  { code: 'defend', label: '我来抵挡', operation: 'signal:defend' },
  { code: 'pass', label: '我让过', operation: 'signal:pass' },
  { code: 'thanks', label: '谢谢', operation: 'signal:thanks' },
]

const SIGNAL_BY_CODE = new Map<SignalCode, SignalDef>(
  SIGNALS.map((signal) => [signal.code, signal]),
)

function isSignalCode(value: string): value is SignalCode {
  return (
    value === 'wait' ||
    value === 'go' ||
    value === 'defend' ||
    value === 'pass' ||
    value === 'thanks'
  )
}

function normalizeSignalCode(raw: unknown): SignalCode | null {
  if (typeof raw !== 'string') return null
  const trimmed = raw.trim()
  const code = trimmed.startsWith('signal:') ? trimmed.slice('signal:'.length) : trimmed
  return isSignalCode(code) ? code : null
}

function offsetValue(): number {
  return Number.isFinite(props.serverOffsetMs) ? props.serverOffsetMs : 0
}

// serverOffsetMs = 服务端时钟 - 本地时钟；所有到期判断均使用服务端绝对时间。
function serverNow(): number {
  return Date.now() + offsetValue()
}

function parseServerTime(value: string | null | undefined): number | null {
  if (typeof value !== 'string' || value.trim() === '') return null
  const parsed = Date.parse(value)
  return Number.isFinite(parsed) ? parsed : null
}

function formatRemaining(ms: number): string {
  const totalSeconds = Math.max(0, Math.ceil(ms / 1000))
  const minutes = Math.floor(totalSeconds / 60)
  const seconds = totalSeconds % 60
  return `${minutes}:${seconds.toString().padStart(2, '0')}`
}

interface Countdown {
  hasDeadline: boolean
  remainingMs: number
  text: string
}

const now = ref<number>(serverNow())

function countdownFor(until: string | null | undefined): Countdown {
  const deadline = parseServerTime(until)
  if (deadline === null) {
    return { hasDeadline: false, remainingMs: 0, text: '' }
  }
  const remainingMs = Math.max(0, deadline - now.value)
  return { hasDeadline: true, remainingMs, text: formatRemaining(remainingMs) }
}

// 每个绝对到期点只同步一次；同一次检查内多个到期点合并为一次 refresh。
const firedExpiries = new Map<string, number>()

function checkExpiries(): void {
  const state = props.state
  let hasNewExpiry = false

  const mark = (key: string, deadline: number | null): void => {
    if (deadline === null || now.value < deadline) return
    const kind = key.split(':')[0]!
    if (firedExpiries.get(kind) === deadline) return
    firedExpiries.set(kind, deadline)
    hasNewExpiry = true
  }

  if (state.owner !== null) {
    const deadline = parseServerTime(state.ownerUntil)
    mark(`owner:${state.owner}:${deadline ?? 'invalid'}`, deadline)
  }
  if (state.offerBy !== null) {
    const deadline = parseServerTime(state.offerUntil)
    mark(`offer:${state.offerBy}:${deadline ?? 'invalid'}`, deadline)
  }
  if (state.notice) {
    const deadline = parseServerTime(state.notice.until)
    mark(`notice:${state.notice.sender}:${state.notice.code}:${deadline ?? 'invalid'}`, deadline)
  }

  if (hasNewExpiry) emit('refresh')
}

let timerId: ReturnType<typeof setTimeout> | null = null

function stopTimer(): void {
  if (timerId !== null) {
    clearTimeout(timerId)
    timerId = null
  }
}

function syncClock(): void {
  stopTimer()
  now.value = serverNow()
  checkExpiries()
  // Schedule only the next visible change. With no active deadline there is no timer.
  const state = props.state
  let delay = Infinity
  for (const until of [state.owner === null ? null : state.ownerUntil,
    state.offerBy === null ? null : state.offerUntil, state.notice?.until]) {
    const deadline = parseServerTime(until)
    if (deadline === null || deadline <= now.value) continue
    const remaining = deadline - now.value
    delay = Math.min(delay, remaining % 1000 || 1000)
  }
  if (Number.isFinite(delay)) timerId = setTimeout(syncClock, delay)
}

const teammateName = computed(() => props.teammate.trim() || '队友')

function senderName(sender: number): string {
  return sender === props.me ? '你' : teammateName.value
}

const ownerIsMe = computed(() => props.state.owner !== null && props.state.owner === props.me)
const lockActive = computed(() => props.state.owner !== null)
const lockTone = computed<'free' | 'mine' | 'teammate'>(() => {
  if (props.state.owner === null) return 'free'
  return ownerIsMe.value ? 'mine' : 'teammate'
})
const lockStatusText = computed(() => {
  if (props.state.owner === null) return '当前无人锁定行动'
  return ownerIsMe.value ? '你已锁定行动' : `${teammateName.value} 已锁定行动`
})

const ownerCountdown = computed(() => countdownFor(props.state.ownerUntil))
const ownerTimerText = computed(() => {
  if (!ownerCountdown.value.hasDeadline) return '等待同步'
  return ownerCountdown.value.remainingMs > 0
    ? `剩余 ${ownerCountdown.value.text}`
    : '已到期，正在同步'
})
const ownerTimerAria = computed(() => {
  if (!ownerCountdown.value.hasDeadline) return '行动锁倒计时等待同步'
  return ownerCountdown.value.remainingMs > 0
    ? `行动锁剩余 ${ownerCountdown.value.text}`
    : '行动锁已到期，正在同步'
})

type PrimaryOperation = 'claim' | 'free'

interface PrimaryAction {
  operation: PrimaryOperation | null
  label: string
  tone: 'claim' | 'free' | 'blocked'
  title: string
  ariaLabel: string
}

// 始终是同一个按钮：无人锁定时 claim，本人持锁时原位变为「取消锁定」再 free。
const primaryAction = computed<PrimaryAction>(() => {
  const state = props.state
  if (state.owner === null) {
    return {
      operation: 'claim',
      label: '我要行动',
      tone: 'claim',
      title: props.canAct ? '暂时由你行动，再点一次即可取消' : '当前不可申请行动',
      ariaLabel: '我要行动，申请行动锁',
    }
  }
  if (state.owner === props.me) {
    return {
      operation: 'free',
      label: '取消锁定',
      tone: 'free',
      title: '取消行动锁定并释放给队友',
      ariaLabel: '取消锁定，释放行动锁',
    }
  }
  return {
    operation: null,
    label: '队友行动中',
    tone: 'blocked',
    title: `${teammateName.value} 正在独占行动，暂时无法申请`,
    ariaLabel: '队友正在独占行动，无法申请行动锁',
  }
})

const primaryDisabled = computed(
  () => props.disabled || (!props.canAct && !ownerIsMe.value) || primaryAction.value.operation === null,
)

function onPrimaryClick(): void {
  const operation = primaryAction.value.operation
  if (primaryDisabled.value || operation === null) return
  emit('operate', operation, props.state.revision)
}

const offerPending = computed(() => props.state.offerBy !== null)
const offerButtonDisabled = computed(() => props.disabled || offerPending.value)
const offerIsMine = computed(() => props.state.offerBy !== null && props.state.offerBy === props.me)
const offerTone = computed<'mine' | 'teammate'>(() => (offerIsMine.value ? 'mine' : 'teammate'))
const offerButtonTitle = computed(() => {
  if (offerPending.value) return '已有投降提议等待处理'
  if (props.disabled) return '当前操作已禁用'
  return '向队友发起投降，需要队友明确同意'
})

function sendOffer(): void {
  if (props.disabled || offerPending.value) return
  emit('operate', 'offer', props.state.revision)
}

const offerCountdown = computed(() => countdownFor(props.state.offerUntil))
const offerTimerText = computed(() => {
  if (!offerCountdown.value.hasDeadline) return '等待同步'
  return offerCountdown.value.remainingMs > 0
    ? `剩余 ${offerCountdown.value.text}`
    : '已过期，正在同步'
})

interface IncomingOffer {
  sender: number
  senderName: string
  deadline: number
  key: string
}

const respondedOfferKey = ref<string | null>(null)

const incomingOffer = computed<IncomingOffer | null>(() => {
  const state = props.state
  if (state.offerBy === null || state.offerBy === props.me) return null
  const deadline = parseServerTime(state.offerUntil)
  if (deadline === null || now.value >= deadline) return null
  return {
    sender: state.offerBy,
    senderName: senderName(state.offerBy),
    deadline,
    key: `${state.offerBy}|${deadline}|${state.revision}`,
  }
})

const canRespondToOffer = computed(() => {
  const offer = incomingOffer.value
  if (!offer) return false
  if (props.disabled) return false
  return respondedOfferKey.value !== offer.key
})

const dialogOfferKey = computed(() =>
  canRespondToOffer.value && incomingOffer.value ? incomingOffer.value.key : '',
)

const validNotice = computed(() => {
  const notice = props.state.notice
  if (!notice) return null
  const code = normalizeSignalCode(notice.code)
  if (!code) return null
  const deadline = parseServerTime(notice.until)
  if (deadline === null || now.value >= deadline) return null
  const signal = SIGNAL_BY_CODE.get(code)
  if (!signal) return null
  return {
    key: `${notice.sender}:${code}:${deadline}`,
    from: senderName(notice.sender),
    label: signal.label,
    code: signal.code,
    until: notice.until,
  }
})

const signalsOpen = ref(false)
const offerDialog = ref<HTMLDialogElement | null>(null)

function toggleSignals(): void {
  if (props.disabled) return
  signalsOpen.value = !signalsOpen.value
}

// 沟通不受行动锁（owner）影响，仅在整体 disabled 时禁用。
function sendSignal(signal: SignalDef): void {
  if (props.disabled) return
  emit('operate', signal.operation, props.state.revision)
}

function openOfferDialog(): void {
  const dialog = offerDialog.value
  if (!dialog || dialog.open || !dialog.isConnected) return
  if (typeof dialog.showModal === 'function') {
    dialog.showModal()
  } else {
    dialog.setAttribute('open', '')
  }
}

function closeOfferDialog(): void {
  const dialog = offerDialog.value
  if (!dialog) return
  if (dialog.open) {
    if (typeof dialog.close === 'function') {
      dialog.close()
    } else {
      dialog.removeAttribute('open')
    }
  } else if (dialog.hasAttribute('open')) {
    dialog.removeAttribute('open')
  }
}

function respondToOffer(operation: 'accept' | 'decline'): void {
  const offer = incomingOffer.value
  if (!offer) {
    closeOfferDialog()
    return
  }

  // 点击/按 Esc 时再用实时服务端时间校验一次，绝不同意已过期提议。
  const freshNow = serverNow()
  now.value = freshNow
  if (freshNow >= offer.deadline) {
    checkExpiries()
    closeOfferDialog()
    return
  }
  if (props.disabled) return
  if (respondedOfferKey.value === offer.key) return

  respondedOfferKey.value = offer.key
  closeOfferDialog()
  emit('operate', operation, props.state.revision)
}

function onOfferDialogCancel(): void {
  if (incomingOffer.value) {
    respondToOffer('decline')
  } else {
    closeOfferDialog()
  }
}

watch(
  dialogOfferKey,
  async (key) => {
    if (!key) {
      closeOfferDialog()
      return
    }
    await nextTick()
    if (dialogOfferKey.value !== key) return
    openOfferDialog()
  },
  { immediate: true, flush: 'post' },
)

watch(
  () => [
    props.state.owner,
    props.state.ownerUntil,
    props.state.offerBy,
    props.state.offerUntil,
    props.state.notice?.sender,
    props.state.notice?.code,
    props.state.notice?.until,
    props.serverOffsetMs,
  ] as const,
  syncClock,
  { flush: 'post' },
)

onMounted(syncClock)
defineExpose({ ownerCountdown })

onBeforeUnmount(() => {
  stopTimer()
  closeOfferDialog()
})
</script>

<template>
  <section
    class="team-actions"
    :class="{ 'is-disabled': disabled }"
    :aria-label="`队伍行动，你与 ${teammateName}`"
  >
    <header class="ta-head">
      <div class="ta-title-wrap">
        <h2 class="ta-title">队伍行动</h2>
        <span class="ta-pair" :title="`你与 ${teammateName}`">
          <span class="me-chip">你</span>
          <span class="pair-sep" aria-hidden="true">/</span>
          <span class="teammate-name" :title="teammateName">{{ teammateName }}</span>
        </span>
      </div>
      </header>

    <div class="action-row">
      <button
        type="button"
        class="ta-btn primary-action"
        :class="`is-${primaryAction.tone}`"
        :disabled="primaryDisabled"
        :title="primaryAction.title"
        :aria-label="primaryAction.ariaLabel"
        @click="onPrimaryClick"
      >
        {{ primaryAction.label }}
      </button>
      <button
        type="button"
        class="ta-btn offer-button"
        :disabled="offerButtonDisabled"
        :title="offerButtonTitle"
        aria-label="发起投降"
        @click="sendOffer"
      >
        发起投降
      </button>
    </div>

    <div class="lock-strip" :class="`is-${lockTone}`">
      <span class="lock-state" role="status" aria-live="polite">{{ lockStatusText }}</span>
      <span
        v-if="lockActive"
        class="countdown"
        :class="{ 'is-expired': ownerCountdown.hasDeadline && ownerCountdown.remainingMs <= 0 }"
        role="timer"
        :aria-label="ownerTimerAria"
      >
        {{ ownerTimerText }}
      </span>
    </div>

    <div v-if="state.offerBy !== null" class="offer-strip" :class="`is-${offerTone}`">
      <span class="offer-text" role="status" aria-live="polite">
        <template v-if="offerIsMine">已发起投降，等待 {{ teammateName }} 回应。</template>
        <template v-else>{{ teammateName }} 发起了投降提议。</template>
      </span>
      <span
        class="countdown"
        :class="{ 'is-expired': offerCountdown.hasDeadline && offerCountdown.remainingMs <= 0 }"
        role="timer"
        :aria-label="`投降提议剩余 ${offerCountdown.text || '0:00'}`"
      >
        {{ offerTimerText }}
      </span>
    </div>

    <div class="communication">
      <button
        type="button"
        class="signal-toggle"
        :aria-expanded="signalsOpen ? 'true' : 'false'"
        :aria-controls="signalPanelId"
        :disabled="disabled"
        @click="toggleSignals"
      >
        <span>快捷信号</span>
        <span class="toggle-mark" aria-hidden="true">{{ signalsOpen ? '收起' : '展开' }}</span>
      </button>
      <div v-show="signalsOpen" :id="signalPanelId" class="signal-panel">
        <p class="signal-hint">被锁期间仍可发送队内快捷信号。</p>
        <div class="signal-grid">
          <button
            v-for="signal in SIGNALS"
            :key="signal.code"
            type="button"
            class="signal-button"
            :disabled="disabled"
            :title="`发送快捷信号：${signal.label}`"
            :aria-label="`发送快捷信号：${signal.label}`"
            @click="sendSignal(signal)"
          >
            {{ signal.label }}
          </button>
        </div>
      </div>
    </div>

    <div
      v-if="validNotice"
      class="received-signal"
      role="status"
      aria-live="polite"
      :title="`${validNotice.from}：${validNotice.label}`"
    >
      <span class="received-from">{{ validNotice.from }}</span>
      <span class="received-sep" aria-hidden="true">：</span>
      <span class="received-label">{{ validNotice.label }}</span>
    </div>

    <dialog
      ref="offerDialog"
      class="offer-dialog"
      :aria-labelledby="offerTitleId"
      :aria-describedby="offerDescId"
      @cancel.prevent="onOfferDialogCancel"
    >
      <div v-if="incomingOffer && canRespondToOffer" class="dialog-inner">
        <h2 :id="offerTitleId" class="dialog-title">投降提议</h2>
        <p :id="offerDescId" class="dialog-desc">
          <strong class="dialog-sender" :title="incomingOffer.senderName">{{ incomingOffer.senderName }}</strong>
          发起了投降，需要你明确同意。
        </p>
        <p class="dialog-timer">
          <span>剩余时间</span>
          <span
            class="countdown dialog-countdown"
            role="timer"
            :aria-label="`投降提议剩余 ${offerCountdown.text}`"
          >
            {{ offerCountdown.text }}
          </span>
        </p>
        <div class="dialog-actions">
          <button
            type="button"
            class="dialog-btn dialog-accept"
            :disabled="!canRespondToOffer"
            title="明确同意投降（accept）"
            aria-label="明确同意投降，accept"
            @click="respondToOffer('accept')"
          >
            同意
          </button>
          <button
            type="button"
            class="dialog-btn dialog-decline"
            :disabled="!canRespondToOffer"
            autofocus
            title="拒绝投降（decline）；按 Esc 也可拒绝"
            aria-label="拒绝投降，decline；按 Esc 也可拒绝"
            @click="respondToOffer('decline')"
          >
            拒绝
          </button>
        </div>
        <p class="dialog-hint">按 Esc 拒绝。到时未回应将取消提议。</p>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.team-actions {
  --ta-gold: #c9a65b;
  --ta-gold-bright: #e4c37a;
  --ta-gold-soft: #f0d9a6;
  --ta-line: rgba(201, 166, 91, 0.28);
  --ta-line-strong: rgba(201, 166, 91, 0.52);
  --ta-text: #e8f1ec;
  --ta-muted: #a6bdb6;
  --ta-teal: #4fc3b5;
  --ta-focus: #f5d98f;
  --ta-danger: #e06c62;

  box-sizing: border-box;
  position: relative;
  border: 1px solid var(--ta-gold);
  border-radius: 0;
  padding: 10px 12px 12px;
  background: linear-gradient(180deg, #0b262a 0%, #07191c 100%);
  color: var(--ta-text);
  font-family: "Segoe UI", "Microsoft YaHei", "PingFang SC", "Noto Sans SC", sans-serif;
  font-size: 14px;
  line-height: 1.45;
}

.team-actions *,
.team-actions *::before,
.team-actions *::after {
  box-sizing: border-box;
}

.ta-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  min-width: 0;
  margin-bottom: 9px;
  padding-bottom: 8px;
  border-bottom: 1px solid var(--ta-line);
}

.ta-title-wrap {
  display: flex;
  align-items: center;
  gap: 8px;
  flex: 1 1 auto;
  min-width: 0;
}

.ta-title {
  flex: 0 0 auto;
  margin: 0;
  color: var(--ta-gold-bright);
  font-size: 15px;
  font-weight: 700;
  letter-spacing: 0.04em;
  line-height: 1.3;
  white-space: nowrap;
}

.ta-pair {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  min-width: 0;
  color: var(--ta-muted);
  font-size: 12px;
  line-height: 1.5;
}

.me-chip {
  flex: 0 0 auto;
  border: 1px solid rgba(79, 195, 181, 0.55);
  border-radius: 0;
  padding: 0 5px;
  background: rgba(38, 105, 100, 0.22);
  color: #d6f3ee;
  font-size: 11px;
  font-weight: 700;
  line-height: 1.55;
  white-space: nowrap;
}

.pair-sep {
  flex: 0 0 auto;
  color: var(--ta-line-strong);
}

.teammate-name {
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--ta-text);
  font-weight: 600;
}



.action-row {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
}

.ta-btn {
  appearance: none;
  -webkit-appearance: none;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  flex: 1 1 132px;
  min-height: 34px;
  border: 1px solid var(--ta-gold);
  border-radius: 0;
  padding: 7px 12px;
  background: #123a3d;
  color: var(--ta-gold-soft);
  font: inherit;
  font-size: 13px;
  font-weight: 700;
  line-height: 1.2;
  letter-spacing: 0.02em;
  white-space: nowrap;
  cursor: pointer;
}

.ta-btn:hover:not(:disabled) {
  border-color: var(--ta-gold-bright);
  background: #1a4b4e;
  color: #fff4d8;
}

.ta-btn:active:not(:disabled) {
  background: #0d2c2f;
}

.ta-btn:focus-visible,
.signal-toggle:focus-visible,
.signal-button:focus-visible,
.dialog-btn:focus-visible {
  outline: 2px solid var(--ta-focus);
  outline-offset: 2px;
}

.ta-btn:disabled,
.signal-toggle:disabled,
.signal-button:disabled,
.dialog-btn:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.primary-action.is-claim {
  border-color: var(--ta-gold-bright);
  background: var(--ta-gold);
  color: #171102;
}

.primary-action.is-claim:hover:not(:disabled) {
  border-color: #f1d596;
  background: #e2bf76;
  color: #140e02;
}

.primary-action.is-free {
  border-color: #6ac9bd;
  background: #1b474a;
  color: #dcf6f1;
}

.primary-action.is-free:hover:not(:disabled) {
  border-color: #9ce4da;
  background: #24595c;
  color: #f0fffc;
}

.primary-action.is-blocked {
  border-color: var(--ta-line);
  background: #10272a;
  color: #c6d8d2;
}

.primary-action.is-blocked:disabled {
  opacity: 0.72;
}

.offer-button {
  border-color: #9a6a60;
  background: #19282a;
  color: #f0d8d2;
}

.offer-button:hover:not(:disabled) {
  border-color: #d08a7d;
  background: #2a2b2a;
  color: #fff0ec;
}

.lock-strip {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 4px 10px;
  margin-top: 8px;
  padding: 6px 8px;
  border: 1px solid var(--ta-line);
  border-left: 3px solid var(--ta-line-strong);
  border-radius: 0;
  background: rgba(3, 15, 17, 0.52);
}

.lock-strip.is-mine {
  border-left-color: var(--ta-gold-bright);
  background: rgba(201, 166, 91, 0.08);
}

.lock-strip.is-teammate {
  border-left-color: var(--ta-teal);
  background: rgba(79, 195, 181, 0.07);
}

.lock-strip.is-free {
  border-left-color: #57766f;
}

.lock-state {
  min-width: 0;
  color: var(--ta-text);
  font-size: 13px;
  font-weight: 600;
  line-height: 1.45;
}

.lock-strip.is-free .lock-state {
  color: var(--ta-muted);
  font-weight: 500;
}

.lock-strip.is-mine .lock-state {
  color: #f4dfb1;
}

.lock-strip.is-teammate .lock-state {
  color: #c7f0ea;
}

.countdown {
  flex: 0 0 auto;
  border: 1px solid var(--ta-line);
  border-radius: 0;
  padding: 1px 6px;
  background: rgba(1, 10, 12, 0.58);
  color: var(--ta-gold-bright);
  font-size: 12px;
  font-weight: 700;
  font-variant-numeric: tabular-nums;
  line-height: 1.5;
  white-space: nowrap;
}

.countdown.is-expired {
  border-color: rgba(224, 108, 98, 0.55);
  color: #f0b3aa;
}

.offer-strip {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 4px 10px;
  margin-top: 7px;
  padding: 6px 8px;
  border: 1px dashed rgba(201, 166, 91, 0.65);
  border-radius: 0;
  background: rgba(120, 88, 32, 0.12);
}

.offer-strip.is-teammate {
  border-color: rgba(224, 108, 98, 0.6);
  background: rgba(120, 48, 44, 0.15);
}

.offer-text {
  min-width: 0;
  color: #f0e2c3;
  font-size: 12.5px;
  line-height: 1.45;
  overflow-wrap: anywhere;
}

.communication {
  margin-top: 9px;
  padding-top: 8px;
  border-top: 1px solid var(--ta-line);
}

.signal-toggle {
  appearance: none;
  -webkit-appearance: none;
  display: inline-flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  width: 100%;
  min-height: 32px;
  border: 1px solid var(--ta-line-strong);
  border-radius: 0;
  padding: 5px 9px;
  background: #0c2a2e;
  color: #d9ece7;
  font: inherit;
  font-size: 12.5px;
  font-weight: 700;
  line-height: 1.2;
  letter-spacing: 0.02em;
  text-align: left;
  cursor: pointer;
}

.signal-toggle:hover:not(:disabled) {
  border-color: var(--ta-gold);
  background: #123a3e;
  color: #fff3d2;
}

.toggle-mark {
  flex: 0 0 auto;
  color: var(--ta-gold-bright);
  font-size: 11px;
  font-weight: 600;
  white-space: nowrap;
}

.signal-panel {
  margin-top: 6px;
  border: 1px solid var(--ta-line);
  border-radius: 0;
  padding: 8px;
  background: rgba(3, 15, 17, 0.56);
}

.signal-hint {
  margin: 0 0 6px;
  color: var(--ta-muted);
  font-size: 11.5px;
  line-height: 1.4;
}

.signal-grid {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(96px, 1fr));
  gap: 6px;
}

.signal-button {
  appearance: none;
  -webkit-appearance: none;
  min-height: 32px;
  border: 1px solid rgba(79, 195, 181, 0.52);
  border-radius: 0;
  padding: 5px 8px;
  background: #0e3034;
  color: #d6f1ec;
  font: inherit;
  font-size: 12.5px;
  font-weight: 600;
  line-height: 1.2;
  white-space: nowrap;
  cursor: pointer;
}

.signal-button:hover:not(:disabled) {
  border-color: var(--ta-gold);
  background: #174549;
  color: #fff3d2;
}

.signal-button:active:not(:disabled) {
  background: #0a2428;
}

.received-signal {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 2px 4px;
  min-width: 0;
  margin-top: 8px;
  border: 1px solid rgba(79, 195, 181, 0.55);
  border-left: 3px solid var(--ta-teal);
  border-radius: 0;
  padding: 6px 8px;
  background: rgba(38, 105, 100, 0.2);
  color: #def5f0;
  font-size: 13px;
  line-height: 1.45;
}

.received-from {
  max-width: 100%;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: #fff3d2;
  font-weight: 700;
}

.received-sep {
  color: var(--ta-muted);
}

.received-label {
  color: #c8f2eb;
  font-weight: 700;
  overflow-wrap: anywhere;
}

.offer-dialog {
  width: min(420px, calc(100vw - 28px));
  max-width: calc(100vw - 28px);
  margin: auto;
  border: 1px solid var(--ta-gold-bright);
  border-radius: 0;
  padding: 0;
  background: #0a2226;
  color: var(--ta-text);
  box-shadow: 0 18px 48px rgba(0, 0, 0, 0.6);
  font-family: "Segoe UI", "Microsoft YaHei", "PingFang SC", "Noto Sans SC", sans-serif;
  font-size: 14px;
  line-height: 1.5;
}

.offer-dialog::backdrop {
  background: rgba(1, 7, 9, 0.8);
}

.dialog-inner {
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 14px 16px 12px;
  background: linear-gradient(180deg, #0e2d31 0%, #081d20 100%);
}

.dialog-title {
  margin: 0;
  color: var(--ta-gold-bright);
  font-size: 16px;
  font-weight: 700;
  line-height: 1.3;
  letter-spacing: 0.04em;
}

.dialog-desc {
  margin: 0;
  color: var(--ta-text);
  font-size: 13.5px;
  line-height: 1.55;
  overflow-wrap: anywhere;
}

.dialog-sender {
  color: #fff3d2;
  font-weight: 700;
}

.dialog-timer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 10px;
  margin: 0;
  border: 1px solid var(--ta-line);
  border-radius: 0;
  padding: 6px 8px;
  background: rgba(1, 10, 12, 0.52);
  color: var(--ta-muted);
  font-size: 12.5px;
}

.dialog-countdown {
  font-size: 13px;
}

.dialog-actions {
  display: flex;
  gap: 8px;
  margin-top: 2px;
}

.dialog-btn {
  appearance: none;
  -webkit-appearance: none;
  flex: 1 1 0;
  min-height: 36px;
  border: 1px solid var(--ta-line-strong);
  border-radius: 0;
  padding: 7px 12px;
  font: inherit;
  font-size: 13.5px;
  font-weight: 700;
  line-height: 1.2;
  letter-spacing: 0.03em;
  white-space: nowrap;
  cursor: pointer;
}

.dialog-accept {
  border-color: var(--ta-gold-bright);
  background: var(--ta-gold);
  color: #171102;
}

.dialog-accept:hover:not(:disabled) {
  border-color: #f1d596;
  background: #e4c37a;
}

.dialog-decline {
  border-color: #a45850;
  background: #1a2b2e;
  color: #f4d9d4;
}

.dialog-decline:hover:not(:disabled) {
  border-color: #dc8a80;
  background: #2a2425;
  color: #fff0ec;
}

.dialog-hint {
  margin: 0;
  color: var(--ta-muted);
  font-size: 11.5px;
  line-height: 1.4;
}

@media (max-width: 520px) {
  .team-actions {
    padding: 9px 10px 10px;
  }

  .ta-btn {
    flex-basis: 100%;
  }

  .signal-grid {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }

  .dialog-actions {
    flex-direction: column;
  }

  .dialog-btn {
    flex-basis: auto;
    width: 100%;
  }
}
</style>
