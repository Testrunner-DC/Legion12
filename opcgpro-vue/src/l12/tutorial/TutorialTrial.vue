<script setup lang="ts">
import { computed, onMounted, onBeforeUnmount, ref, watch } from 'vue'
import BattleOverlayPortal from '../game/BattleOverlayPortal.vue'
import type { ActiveTutorialState, GameState, TutorialLessonId } from '../types'

const props = defineProps<{ game: GameState; tutorial: ActiveTutorialState; busy: boolean }>()
const emit = defineEmits<{ play: [lesson: TutorialLessonId]; exit: [] }>()
const help = ref(false)
const collapsed = ref(false)
const needsHint = computed(() => opening.value && !firstStrike.value && !help.value)
function inspectRested(event: Event) {
  if (props.busy || !needsHint.value || !(event.target instanceof Element)) return
  if (event instanceof KeyboardEvent && !['Enter', ' '].includes(event.key)) return
  const slot = event.target.closest<HTMLElement>('[data-tutorial-anchor="field-slot"]')
  const id = slot?.dataset.tutorialCardInstance
  if (id && own.value.field.flat().some(card => card?.instanceId === id && card.tapped)) {
    help.value = true
    collapsed.value = false
  }
}
onMounted(() => {
  document.addEventListener('click', inspectRested, true)
  document.addEventListener('keydown', inspectRested, true)
})
onBeforeUnmount(() => {
  document.removeEventListener('click', inspectRested, true)
  document.removeEventListener('keydown', inspectRested, true)
})
const own = computed(() => props.game.players[props.game.you]!)
const enemy = computed(() => props.game.players.find(player => player.playerIndex !== props.game.you)!)
const firstStrike = computed(() => enemy.value.master.hp === 2)
const opening = computed(() => props.tutorial.lessonId === 'breach')
const critical = computed(() => props.tutorial.lessonId === 'last-stand')
const finished = computed(() => props.tutorial.status === 'completed' || props.tutorial.stepId === 'ambush-retry')
watch(finished, () => { collapsed.value = false })
const result = computed(() => {
  if (props.tutorial.status !== 'completed') return '这次没能完成交锋。我们再试一次。'
  if (own.value.field.flat().some(card => card?.cardId === 'ST01-08'))
    return '失去 1 点血，返还 1 张士气。聂隐娘已活跃登场。'
  if (own.value.hand?.some(card => card.cardId === 'ST01-08'))
    return '你承受了 1 点伤害，保留了聂隐娘。'
  return '聂隐娘抵挡了这次进攻，已进入墓地。'
})
</script>

<template>
  <BattleOverlayPortal force>
    <button v-if="!busy && collapsed && (finished || opening || tutorial.stepId === 'response-defend')" class="trial-restore" @click="collapsed = false">{{ finished ? '查看结果' : '教学提示' }}</button>
    <section v-else-if="finished && !busy" class="trial-conclusion" role="region" aria-label="交锋结果">
      <button class="trial-fold" aria-label="收起结果" @click="collapsed = true">−</button>
      <small>宫门夜袭 · 嫦娥</small>
      <h2 v-if="tutorial.status === 'completed'">{{ critical ? '宫门守住了。' : '这一击过去了。' }}</h2>
      <p>{{ result }}</p>
      <div>
        <button v-if="!critical && tutorial.status === 'completed'" class="primary" @click="emit('play', 'last-stand')">再战 · 只剩 1 点血</button>
        <button @click="emit('play', tutorial.lessonId)">重试这一幕</button>
        <button @click="emit('exit')">返回教学</button>
      </div>
    </section>
    <aside v-else-if="!busy && !finished && (opening || tutorial.stepId === 'response-defend')"
      class="trial-cue" data-trial-cue :data-first-strike="opening && firstStrike" aria-live="polite">
      <button class="trial-fold" aria-label="收起提示" @click="collapsed = true">−</button>
      <small>嫦娥</small>
      <template v-if="opening">
        <strong v-if="firstStrike">迦具土只剩 2 点血！</strong>
        <strong v-else>还差一击！</strong>
        <span v-if="firstStrike">选食铁兽 → 进攻 → 迦具土</span>
        <button v-else-if="!help" @click="help = true">提示</button>
        <span v-else>它已休整。另一张还能进攻。</span>
      </template>
      <template v-else-if="critical">
        <strong>我只剩 1 点血了。怎么办？</strong>
      </template>
      <template v-else>
        <strong>野猪王来了！要挡吗？</strong>
        <span>抵挡要弃掉聂隐娘。不挡则失去 1 点血，进攻后可反击。</span>
      </template>
    </aside>
  </BattleOverlayPortal>
</template>

<style scoped>
.trial-cue,.trial-conclusion{position:fixed;z-index:2147483631;box-sizing:border-box;color:#f4f1e8;background:linear-gradient(120deg,#152831fa,#09141ef7);border:1px solid #977f51;border-radius:6px;box-shadow:0 6px 24px #030b1499}
.trial-cue{left:50%;top:10px;transform:translateX(-50%);width:min(420px,calc(var(--l12-viewport-width,100vw) - 214px));padding:9px 56px 9px 12px;line-height:1.45;pointer-events:none!important}
.trial-cue span{display:block}
.trial-cue small{margin-right:8px}
.trial-cue strong{font-size:clamp(14px,1.6vw,17px);margin:2px 0}
.trial-cue span,.trial-conclusion p{color:#dfebed;font-size:14px}
.trial-cue small,.trial-conclusion small{color:#f3cd85;font-size:12px;font-weight:700;letter-spacing:.06em}
.trial-conclusion{left:50%;top:50%;transform:translate(-50%,-50%);width:min(426px,calc(var(--l12-viewport-width,100vw) - 48px));padding:20px;max-height:calc(var(--l12-viewport-height,100vh) - 36px);overflow:auto;pointer-events:auto}
.trial-conclusion h2{font-size:20px;margin:8px 0}
.trial-conclusion div{display:flex;gap:8px;flex-wrap:wrap;margin-top:16px}
.trial-restore,.trial-cue button,.trial-conclusion button{font:inherit;font-size:14px;min-height:42px;padding:7px 12px;color:#f7e7ca;border:1px solid #887657;background:#1c2e39;cursor:pointer;pointer-events:auto}
.trial-cue button:not(.trial-fold){position:absolute;right:54px;top:4px}
.trial-cue .trial-fold,.trial-conclusion .trial-fold{position:absolute;right:4px;top:4px;min-width:40px}
.trial-restore{position:fixed;top:6px;left:50%;transform:translateX(-50%);z-index:2147483631}
.trial-conclusion .primary{color:#241a06;background:#e6c16e}
:global(html:has(.trial-cue[data-first-strike=true]) [data-player-index="0"] .formation-slot[data-tutorial-card-instance]){outline:2px solid #f8d478;outline-offset:-3px}
:global(html[data-l12-mobile=true] .trial-cue){padding:5px 50px 5px 10px;top:4px;min-height:52px;line-height:1.35}
:global(html[data-l12-mobile=true] .trial-cue span){font-size:13px}
@media (max-height:380px),(max-width:380px) {
  :global(html[data-l12-mobile=true] .trial-cue){top:auto;bottom:4px;left:auto;right:130px;transform:none;width:calc(var(--l12-viewport-width,100vw) - 315px)}
}
</style>
