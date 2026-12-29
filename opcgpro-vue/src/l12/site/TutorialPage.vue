<script setup lang="ts">
import { ui, preferred } from "../i18n/language"
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { useRouter } from 'vue-router'
import { connect, createTutorial, l12State } from '@/l12/net'
import { authState, platformState } from '@/l12/platform'
import CardImage from '@/l12/CardImage.vue'
import { masterProfileUrl } from '@/l12/specialAssets'
import type { TutorialLessonId } from '@/l12/types'
import { guidedTutorialPersistenceState, loadGuidedTutorialProgress, retryGuidedTutorialProgress, setTutorialDismissed, tutorialSceneSequence } from '@/l12/tutorial/tutorialProgress'
import { soloObjective } from '@/l12/tutorial/soloChallenges'
import { challengeId, practiceCreated, practiceFrom, tutorialRepeated } from '@/l12/tutorial/tutorialPractice'
import { tutorialChapters } from '@/l12/tutorial/tutorialCourse'
const props = withDefaults(defineProps<{ embedded?: boolean }>(), { embedded: false })
const emit = defineEmits<{ exitTutorial: [] }>()
const router = useRouter()
const progress = ref(loadGuidedTutorialProgress(''))
const starting = ref<TutorialLessonId | null>(null)
const connecting = ref(false)
const unsaved = ref(false)
let identityEpoch = 0
const accountId = computed(() => {
  const account = platformState.account
  return authState.verified && platformState.token && account && !account.disabled && !account.deleted
    && !account.mustChangeUsername && !account.mustChangePassword ? account.id : ''
})
const recovering = computed(() => l12State.status === 'online' && l12State.recoveryPhase !== 'snapshot-acknowledged')
const accountAligned = computed(() => Boolean(accountId.value) && l12State.accountId === accountId.value)
const available = computed(() => l12State.status === 'online' && l12State.tutorialAvailable && accountAligned.value && !recovering.value)
const roomBusy = computed(() => Boolean(l12State.room || l12State.game || l12State.leavingRoom))
const matchmakingBusy = computed(() => l12State.matchmaking?.queued === true)
const actionBusy = computed(() => Boolean(starting.value || l12State.pendingAction || roomBusy.value || matchmakingBusy.value
  || (l12State.status === 'online' && !available.value)))
const availabilityCopy = computed(() => connecting.value || l12State.status === 'connecting' ? '正在连接教学…'
  : recovering.value ? '正在核对当前房间…'
  : l12State.status === 'online' && !accountAligned.value ? '账号刚刚切换，请刷新页面后开始教学。'
  : l12State.status !== 'online' ? (l12State.notice ? '' : '教学暂时无法连接') : !l12State.tutorialAvailable ? '教学暂未开放' : '')

const selected = ref<number | null>(null)
const practice = computed(() => practiceFrom(router.currentRoute.value.query))
const formal = computed(() => challengeId(practice.value) ? soloObjective(router.currentRoute.value.query.entry) : undefined)
const locked = computed(() => !!practice.value && tutorialSceneSequence.indexOf(practice.value.lesson) > progress.value.done)
const complete = computed(() => progress.value.done === tutorialSceneSequence.length)
const frontier = computed(() => tutorialChapters.reduce((at, ch, i) =>
  tutorialSceneSequence.indexOf(ch.first) <= progress.value.done ? i : at, 0))
const index = computed(() => practice.value?.chapter ?? selected.value ?? frontier.value)
const chapter = computed(() => tutorialChapters[index.value]!)
const artReady = ref(false)
watch(() => chapter.value.card, () => { artReady.value = false }, { flush: 'sync' })
const resume = computed(() => index.value === frontier.value && !complete.value)
const scene = computed(() => practice.value?.lesson ?? (resume.value ? tutorialSceneSequence[progress.value.done]! : chapter.value.first))
const repeated = computed(() => tutorialRepeated(accountId.value, scene.value))
const act = (n: number) => '第' + '一二三四五'[n] + '幕'
const hook = computed(() => scene.value === 'move' ? '换一处战场。消耗 1 张士气，把后排的食铁兽移动到前排。'
  : scene.value === 'last-stand' ? '这次嫦娥只剩 1 点血。反击要等进攻结束，这一击要怎么守？' : chapter.value.hook)
function retryProgressSave() {
  const owner = accountId.value
  if (!owner) return
  retryGuidedTutorialProgress(owner)
  unsaved.value = guidedTutorialPersistenceState(owner).unsaved
  progress.value = loadGuidedTutorialProgress(owner)
}

watch(() => [accountId.value, platformState.token] as const, () => {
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

function quitCourse() {
  if (!accountId.value || practice.value || starting.value || roomBusy.value) return
  setTutorialDismissed(accountId.value, true)
  if (props.embedded) emit('exitTutorial')
  else void router.replace('/battle')
}

async function startPracticeScene(scene: TutorialLessonId) {
  if (actionBusy.value || locked.value || recovering.value) return
  const source = practice.value
  const resumeMainline = !source && resume.value
  const epoch = identityEpoch
  const expectedAccountId = accountId.value
  const expectedToken = platformState.token
  if (!expectedAccountId || !expectedToken) return
  starting.value = scene
  const connected = await ensureConnected(epoch, expectedAccountId, expectedToken)
  if (!connected || epoch !== identityEpoch || accountId.value !== expectedAccountId
    || platformState.token !== expectedToken) { if (epoch === identityEpoch) starting.value = null; return }
  const generation = l12State.connectionGeneration
  const session = l12State.sessionId
  const onCreated = practiceCreated(source, expectedAccountId, scene)
  if (!available.value || source !== practice.value || locked.value || roomBusy.value || matchmakingBusy.value
    || !createTutorial(scene, current => {
      onCreated(current)
      // Only an acknowledged manual mainline launch can bring the prompt back.
      if (resumeMainline && !current.solo && current.status === 'active' && current.lessonId === scene
        && current.accountId === expectedAccountId && current.accountId === platformState.account?.id
        && platformState.token === expectedToken && current.connectionGeneration === generation
        && current.sessionId && current.sessionId === session && current.roomCode && current.matchId)
        setTutorialDismissed(expectedAccountId, false)
    }, challengeId(source))) starting.value = null
}

onBeforeUnmount(() => { identityEpoch++ })
const pageHeader = ref<HTMLElement>()
onMounted(() => {
  if (practice.value?.origin === 'solo') pageHeader.value?.scrollIntoView({ block: 'nearest' })
  const token = platformState.token
  if (accountId.value && token && l12State.status === 'offline')
    void ensureConnected(identityEpoch, accountId.value, token)
})
</script>

<template>
  <component :is="props.embedded ? 'section' : 'main'" class="tutorial-page" :class="{ embedded: props.embedded }" aria-label="十二军团新手教学">
    <header ref="pageHeader"><strong>{{ formal ? ui('正式挑战 · ') + formal.id : practice ? ui(practice.source) + ' · ' + ui('单项练习') : ui('新手教学') }}</strong><span v-if="!practice">{{ complete ? ui('五幕已完成') : ui(act(frontier)) + ' · ' + ui('共五幕') }}</span>
      <button v-if="!practice && accountId && !complete" class="quit-course" type="button" :disabled="!!starting || roomBusy"
        title="保留进度，停止大厅提醒" @click="quitCourse">退出教学</button>
      <router-link v-if="!props.embedded" to="/battle">返回对战大厅</router-link>
    </header>
    <section class="scene" :class="{ 'solo-scene': practice?.origin === 'solo' }" aria-live="polite">
      <div class="stage">
        <small>{{ act(index) }}　/　{{ index === 4 ? '实战考核' : '嫦娥' }}
          <span v-if="repeated !== null && !locked" class="repeat-state" title="本机当前账号再次进入同一段的新对局即算复练"> · {{ repeated ? '已复练' : '未复练' }}</span>
        </small>
        <h2>{{ practice?.title ?? chapter.title }}</h2>
        <p>{{ formal?.goal ?? hook }}</p>
        <p v-if="formal && !locked">固定教学预组 · 嫦娥对迦具土。保留教学提示，只记录本题，无须赢得对局。</p>
        <p v-else-if="practice && accountId && (l12State.status !== 'online' || accountAligned)">{{ locked ? '请先完成前面的教学，再回来练习。' : practice.origin === 'solo' ? '自由练习不计挑战成绩，主线进度保持不变。' : '单独练习这一段，主线进度保持不变。' }}</p>
        <div class="buttons">
          <router-link v-if="!accountId" :to="{ path: '/tutorial/preview', query: $route.query }">返回教学预览</router-link>
          <router-link v-else-if="locked && accountAligned" to="/battle/tutorial">继续教学主线　→</router-link>
          <button v-else-if="!locked" class="start" :disabled="actionBusy || connecting || recovering" :data-scene="scene" @click="startPracticeScene(scene)">
            {{ starting ? ui('正在进入…') : formal ? ui('开始挑战') : practice ? ui('开始练习') : ui(resume ? progress.done ? '继续' : '开始' : '重温') + (preferred === 'en' ? ' ' : '') + ui(act(index)) }}　→
          </button>
          <router-link v-if="practice" class="practice-back" :to="practice.destination">{{ practice.label }}</router-link>
          <router-link v-else-if="complete" to="/battle">前往对战大厅</router-link>
        </div>
      </div>
      <div class="portrait" :class="{ dual: props.embedded && chapter.first === 'breach' }" :style="{ visibility: artReady ? 'visible' : 'hidden' }" aria-hidden="true">
        <CardImage v-if="props.embedded && chapter.first === 'breach'" class="rear" :card-id="chapter.card" alt="" intent="detail" native-orientation />
        <img v-if="chapter.first === 'command'" :src="masterProfileUrl(chapter.card)" alt="" @load="artReady = true" />
        <CardImage v-else :key="chapter.card" :card-id="chapter.card" alt="" intent="detail" eager native-orientation @load="artReady = true" />
      </div>
    </section>
    <nav v-if="!practice" aria-label="教学主线">
      <button v-for="(item, i) in tutorialChapters" :key="item.first" :data-roman="['I','II','III','IV','V'][i]" :disabled="i > frontier || actionBusy"
        :aria-current="index === i ? 'step' : undefined" @click="selected = i">
        <small>{{ i < frontier || complete ? '✓ ' : '' }}{{ act(i) }}</small><b>{{ item.title }}</b>
      </button>
    </nav>
    <router-link v-if="!practice" class="solo-link" to="/battle/challenges">
      <strong>单人挑战</strong><span>自由练习 · 重看示例　→</span>
    </router-link>
    <p v-if="unsaved" role="status">进度暂时只在本次会话中保留。<button @click="retryProgressSave">重试保存</button></p>
    <p v-if="accountId && !available && availabilityCopy" role="status">{{ availabilityCopy }}</p>
    <p v-else-if="matchmakingBusy || roomBusy" role="status">请先退出匹配或当前房间。<router-link v-if="l12State.game && accountAligned && !l12State.leavingRoom" to="/game">返回当前对局</router-link></p>
    <p v-if="l12State.notice" class="tutorial-notice" role="alert">{{ l12State.notice }}</p>
  </component>
</template>

<style scoped>
.solo-link{display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:4px 12px;padding:6px 14px;min-height:44px;color:#eed290;background:#13232c;border-top:1px solid #465860;text-decoration:none}
.solo-link span{color:#b8d2d6;font-size:14px}
.solo-link:is(:focus-visible,:hover){background:#1b333d;outline:1px solid #e5c57f;outline-offset:-1px}
.repeat-state{white-space:nowrap;color:#a6d6d1;letter-spacing:0}
.buttons a{min-height:44px;display:inline-flex;align-items:center;color:#ebce8e}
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
header .quit-course{order:4;flex:none;padding:4px 12px;min-height:44px;color:#c9d7da;background:#101c23;border:1px solid #435760;font-size:14px}
header .quit-course:enabled:hover{color:#fff0c7;border-color:#d4b778}
@media(max-width:480px){.embedded .quit-course{padding-inline:8px}}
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
.scene.solo-scene{display:grid;grid-template-columns:minmax(0,1fr) min(29%,180px);column-gap:clamp(12px,3vw,28px)}
.solo-scene .stage{width:100%;max-width:unset;min-width:0}
.solo-scene .portrait{position:relative;inset:auto;justify-self:center;width:92%;height:auto;max-width:172px}
@media(max-height:460px){
  .solo-scene .portrait{max-width:min(112px,40vh)}
  .solo-scene .buttons{gap:10px}
  .solo-scene .start{min-width:0;padding-inline:12px}
}
</style>
