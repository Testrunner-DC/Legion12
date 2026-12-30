<script setup lang="ts">
import { nextTick, onErrorCaptured, ref, watch } from 'vue'
import type { GameState } from '../types'
import { landscapeTeleportTarget } from '../mobileViewport'
import { openBugFeedbackFromSettings } from '../site/bugFeedbackEntry'
import { decisionKey } from './board/inlineDecision'

const props = defineProps<{ game: GameState }>()
const failed = ref(false)
const retry = ref<HTMLButtonElement>()
const feedback = ref<HTMLButtonElement>()
// Only inspect identity while the child is unavailable. An identical snapshot
// must not create an automatic crash/remount loop or resubmit a choice.
watch(() => failed.value ? JSON.stringify([props.game.matchId, props.game.you, props.game.phase,
  props.game.prompts?.map(decisionKey)]) : null, (current, previous) => {
  if (previous && current !== previous) failed.value = false
})
onErrorCaptured(() => {
  console.error('[battle] prompt failed')
  failed.value = true
  void nextTick(() => retry.value?.focus())
  return false
})
function refresh() { window.location.reload() }
function report() { void openBugFeedbackFromSettings(() => {}, feedback.value) }
</script>

<template>
  <slot v-if="!failed" />
  <Teleport v-else :to="landscapeTeleportTarget()">
    <section class="prompt-recovery" role="alert">
      <strong>操作面板打开失败，请重试或刷新页面。</strong>
      <div>
        <button ref="retry" type="button" @click="failed = false">重试</button>
        <button type="button" @click="refresh">刷新</button>
        <button ref="feedback" type="button" @click="report">问题反馈</button>
      </div>
    </section>
  </Teleport>
</template>

<style scoped>
.prompt-recovery {
  position: fixed; inset: 50% auto auto 50%; transform: translate(-50%, -50%);
  z-index: 4900; pointer-events: auto; background: #10191c; border: 1px solid #579899;
  color: #f1f6f5; font-size: 14px; padding: 14px; text-align: center;
  width: min(90%, 360px); max-height: 85%; overflow: auto; box-sizing: border-box;
}
.prompt-recovery div { display: flex; gap: 6px; margin-top: 10px; flex-wrap: wrap; justify-content: center }
.prompt-recovery button { padding: 7px 12px; color: inherit; background: #203739; border: 1px solid #579899; cursor: pointer }
.prompt-recovery button:focus-visible { outline: 2px solid #ffd87a }
</style>
