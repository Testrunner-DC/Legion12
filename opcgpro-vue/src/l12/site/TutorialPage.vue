<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { connect, createTutorial, l12State } from '@/l12/net'
import { platformState } from '@/l12/platform'
import CardImage from '@/l12/CardImage.vue'
import { masterProfileUrl } from '@/l12/specialAssets'
import type { TutorialLessonId } from '@/l12/types'
import { guidedTutorialPersistenceState, loadGuidedTutorialProgress, retryGuidedTutorialProgress, tutorialSceneSequence } from '@/l12/tutorial/tutorialProgress'
import { tutorialChapters } from '@/l12/tutorial/tutorialCourse'
const props = withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const router = useRouter()
const progress = ref(loadGuidedTutorialProgress(''))
const starting = ref<TutorialLessonId | null>(null)
const connecting = ref(false)
const unsaved = ref(false)
let identityEpoch = 0
const accountId = computed(() => platformState.account?.id || '')
const accountAligned = computed(() => Boolean(accountId.value) && l12State.accountId === accountId.value)
const available = computed(() => l12State.status === 'online' && l12State.tutorialAvailable && accountAligned.value)
const roomBusy = computed(() => Boolean(l12State.room || l12State.game || l12State.leavingRoom))
const matchmakingBusy = computed(() => l12State.matchmaking?.queued === true)
const actionBusy = computed(() => Boolean(starting.value || l12State.pendingAction || roomBusy.value || matchmakingBusy.value))
const availabilityCopy = computed(() => connecting.value || l12State.status === 'connecting' ? '正在连接教学…'
  : l12State.status === 'online' && !accountAligned.value ? '账号刚刚切换，请刷新页面后开始教学。'
  : l12State.status !== 'online' ? (l12State.notice ? '' : '教学暂时无法连接') : !l12State.tutorialAvailable ? '教学暂未开放' : '')

const selected = ref<number | null>(null)
const complete = computed(() => progress.value.done === tutorialSceneSequence.length)
const frontier = computed(() => tutorialChapters.reduce((at, ch, i) =>
  tutorialSceneSequence.indexOf(ch.first) <= progress.value.done ? i : at, 0))
const index = computed(() => selected.value ?? frontier.value)
const chapter = computed(() => tutorialChapters[index.value]!)
const artReady = ref(false)
watch(() => chapter.value.card, () => { artReady.value = false }, { flush: 'sync' })
const resume = computed(() => index.value === frontier.value && !complete.value)
const scene = computed(() => resume.value ? tutorialSceneSequence[progress.value.done]! : chapter.value.first)
const act = (n: number) => '第' + '一二三四五'[n] + '幕'
const hook = computed(() => scene.value === 'move' ? '换一处战场。食铁兽在后排，把它调到前排。'
  : scene.value === 'last-stand' ? '嫦娥只剩 1 点血。野猪王又来了，这回要怎么守？' : chapter.value.hook)
function retryProgressSave() {
  const owner = accountId.value
  if (!owner) return
  retryGuidedTutorialProgress(owner)
  unsaved.value = guidedTutorialPersistenceState(owner).unsaved
  progress.value = loadGuidedTutorialProgress(owner)
}

watch(() => [platformState.account?.id || '', platformState.token] as const, () => {
  identityEpoch++
  starting.value = null
  connecting.value = false
  selected.value = null
  progress.value = loadGuidedTutorialProgress(accountId.value)
  unsaved.value = guidedTutorialPersistenceState(accountId.value).unsaved
}, { immediate: true, flush: 'sync' })

watch(() => [l12State.pendingAction, l12State.room?.roomCode || '', l12State.game?.matchId || ''] as const,
  ([pending, roomCode, matchId]) => { if (!pending && !roomCode && !matchId) starting.value = null })

async function ensureConnected(epoch: number, expectedAccountId: string, expectedToken: string) {
  if (l12State.status === 'online') return l12State.accountId === expectedAccountId
  connecting.value = true
  try { await connect() } catch { return false }
  finally { if (epoch === identityEpoch) connecting.value = false }
  return epoch === identityEpoch && accountId.value === expectedAccountId && platformState.token === expectedToken
}

async function startPracticeScene(scene: TutorialLessonId) {
  if (actionBusy.value) return
  const epoch = identityEpoch
  const expectedAccountId = accountId.value
  const expectedToken = platformState.token
  if (!expectedAccountId || !expectedToken) { void router.push('/me'); return }
  starting.value = scene
  const connected = await ensureConnected(epoch, expectedAccountId, expectedToken)
  if (!connected || epoch !== identityEpoch || accountId.value !== expectedAccountId
    || platformState.token !== expectedToken) { if (epoch === identityEpoch) starting.value = null; return }
  if (!available.value || !createTutorial(scene)) starting.value = null
}

onMounted(() => {
  const token = platformState.token
  if (accountId.value && token && l12State.status === 'offline')
    void ensureConnected(identityEpoch, accountId.value, token)
})
</script>

<template>
  <component :is="props.embedded ? 'section' : 'main'" class="tutorial-page" :class="{ embedded: props.embedded }" aria-label="十二军团新手教学">
    <header><strong>新手教学</strong><span>{{ complete ? '五幕已完成' : act(frontier) + ' · 共五幕' }}</span>
      <router-link v-if="!props.embedded" to="/battle">返回对战大厅</router-link>
    </header>
    <section class="scene" aria-live="polite">
      <div class="stage">
        <small>{{ act(index) }}　/　{{ index === 4 ? '实战考核' : '嫦娥' }}</small>
        <h2>{{ chapter.title }}</h2>
        <p>{{ hook }}</p>
        <div class="buttons">
          <button v-if="!accountId" @click="router.push('/me')">登录后开始</button>
          <button v-else class="start" :disabled="actionBusy || connecting" :data-scene="scene" @click="startPracticeScene(scene)">
            {{ starting ? '正在进入…' : (resume ? progress.done ? '继续' : '开始' : '重温') + act(index) }}　→
          </button>
          <router-link v-if="complete" to="/battle">前往对战大厅</router-link>
        </div>
      </div>
      <div class="portrait" :style="{ visibility: artReady ? 'visible' : 'hidden' }" aria-hidden="true">
        <img v-if="chapter.first === 'command'" :src="masterProfileUrl(chapter.card)" alt="" @load="artReady = true" />
        <CardImage v-else :key="chapter.card" :card-id="chapter.card" alt="" intent="detail" eager native-orientation @load="artReady = true" />
      </div>
    </section>
    <nav aria-label="教学主线">
      <button v-for="(item, i) in tutorialChapters" :key="item.first" :disabled="i > frontier || actionBusy"
        :aria-current="index === i ? 'step' : undefined" @click="selected = i">
        <small>{{ i < frontier || complete ? '✓ ' : '' }}{{ act(i) }}</small><b>{{ item.title }}</b>
      </button>
    </nav>
    <p v-if="unsaved" role="status">进度暂时只在本次会话中保留。<button @click="retryProgressSave">重试保存</button></p>
    <p v-if="accountId && !available && availabilityCopy" role="status">{{ availabilityCopy }}</p>
    <p v-else-if="matchmakingBusy || roomBusy" role="status">请先退出匹配或当前房间。</p>
    <p v-if="l12State.notice" class="tutorial-notice" role="alert">{{ l12State.notice }}</p>
  </component>
</template>

<style scoped>
.tutorial-page{max-width:1024px;margin:24px auto;padding:clamp(12px,2vw,28px);color:#f4f1e6;background:#0c151c;border:1px solid #334650}
.tutorial-page.embedded { margin: 0; max-width: none; border: 0 }
.embedded > header { padding: 12px clamp(14px, 2vw, 26px); background: #020b104d }
.embedded > header span { margin-left: auto; font-variant-numeric: tabular-nums; color: #9ac9cb }
.embedded > p { margin: 0; padding: 10px 14px; background: #050f1366 }
.embedded > .tutorial-notice { color: #edb5c0; border-left: 3px solid #bc6877; background: #27171c }
.embedded .scene { border-block: 1px solid #95cbd323 }
.embedded .stage { min-width: 0 }
.embedded button.start { min-width: min(160px,100%); text-align: center }
.embedded nav { margin: 0; gap: 0 }
.embedded nav button { min-width: 0; border: 0; border-bottom: 2px solid transparent; padding: 12px; color: #b2c3cb }
.embedded nav button:disabled { opacity: 1; color: #94a8b1 }
.embedded nav button:disabled small { color: inherit }
.embedded nav button[aria-current] { color: #f7e6ae; border-color: #e4c06d; background: linear-gradient(transparent,#e5c27519) }
.embedded nav button:enabled:hover { background-color: #5ab4b21c }
header,.buttons,nav{display:flex;align-items:center;gap:16px;flex-wrap:wrap}
header{padding-bottom:12px;color:#aabfca;font-size:13px}
header strong{color:#efe8d5;font-size:16px}
a{color:#94d6dc;text-decoration:underline}
header a{margin-left:auto}
.scene{position:relative;display:flex;align-items:center;justify-content:space-between;background:radial-gradient(ellipse at 81% 40%,#245056,transparent 46%),linear-gradient(115deg,#192a32,#0c171f);border-block:1px solid #4f6567;overflow:hidden;padding:clamp(20px,3vw,40px)}
.stage{width:65%;max-width:500px;z-index:1}
small{color:#e1bc73;font-size:13px;font-weight:600;letter-spacing:.08em}
h2{font-size:clamp(24px,3vw,40px);font-family:inherit;margin:10px 0;line-height:1.2}
p{line-height:1.6;color:#cbdadd;margin:10px 0 16px}
button{cursor:pointer;min-height:44px;padding:8px 16px;color:#f4e2bb;background:#192832;border:1px solid #47606b;font:inherit}
button.start{font-weight:700;background:#ecc979;color:#1f211d;border-color:#ffdf95}
button:disabled{cursor:default;opacity:.62}
button:focus-visible,a:focus-visible{outline:2px solid #6ce9df;outline-offset:2px}
.portrait{position:absolute;right:9%;top:8%;height:84%;aspect-ratio:5/7;transform:rotate(6deg);filter:drop-shadow(0 6px 16px #0008)}
.portrait>*{height:100%;width:100%;object-fit:contain}
nav{align-items:stretch;flex-wrap:nowrap;gap:4px;margin-top:12px}
nav button{flex:1;display:grid;text-align:left;padding:10px;gap:5px;color:#cedae2;background:transparent;border:0;border-top:2px solid #32444c}
nav button[aria-current]{border-color:#f1cb79;background:#213037;color:white}
nav b{font-size:14px}
@media(max-width:640px){.scene{padding:16px}.stage{width:70%}.portrait{width:29%;height:auto;right:2%;top:16%}p{font-size:14px}nav{display:grid;grid-template-columns:1fr 1fr}nav button{display:flex;align-items:center;padding:6px;gap:6px}nav button:last-child{grid-column:span 2}nav b,small{font-size:12px}}
@media(max-height:460px){.scene{padding:12px 18px}h2{margin:4px 0}p{margin:4px 0 8px;font-size:13px}.tutorial-page{padding:10px}}
@media(max-width:700px) {
  .embedded nav { display:grid; grid-template-columns: repeat(2,minmax(0,1fr)) }
  .embedded nav button { display:flex; align-items:center; gap:6px; padding:7px 5px; justify-content:center }
  .embedded nav button:last-child { grid-column:1/-1 }
  .embedded nav button :is(b,small) { font-size:12px }
}
@media(max-height:460px) {
  .embedded > header { padding: 6px 14px }
  .embedded nav { display:flex }
  .embedded nav button { display:grid; gap:3px; padding:6px 2px; text-align:center }
  .embedded nav button :is(b,small) { font-size:12px }
  .embedded .portrait { right:8%; top:8%; height:84%; width:auto }
  .embedded .stage { width:68% }
  .embedded h2 { font-size:23px }
}
</style>
