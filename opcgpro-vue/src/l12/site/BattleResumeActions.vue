<script setup lang="ts">
import { computed, ref } from 'vue'
import { authState, platformState } from '@/l12/platform'
import { l12State, tournamentNoticeTokenMatches } from '@/l12/net'
import { loadGuidedTutorialProgress, setTutorialDismissed, tutorialDismissed, tutorialSceneSequence } from '../tutorial/tutorialProgress'
import { battleAccountVerified, battleCanContinueGame, battleFollowUp } from './battleResume'

const verifiedAccount = computed(() => battleAccountVerified(platformState.account?.id,
  platformState.token, authState.verified) && !platformState.account?.disabled && !platformState.account?.deleted)
const canContinue = computed(() => battleCanContinueGame(platformState.account?.id, verifiedAccount.value, l12State))
const pairing = computed(() => {
  const first = l12State.tournamentNotices?.[0]
  if (!first || first.kind !== 'pairings' || !first.code || !verifiedAccount.value ||
    l12State.status !== 'online' || first.accountId !== platformState.account?.id ||
    first.accountId !== l12State.accountId || !tournamentNoticeTokenMatches(platformState.token)) return
  if (l12State.tournamentNotices.some(item => item.code === first.code && item.kind === 'cancel')) return
  return first
})
const dismissedHere = ref('')
const followUp = computed(() => {
  const busy = Boolean(l12State.room || l12State.game || l12State.leavingRoom || l12State.matchFound
    || l12State.matchmaking?.queued || l12State.matchRequest || l12State.pendingAction)
  const owner = verifiedAccount.value && !busy && !pairing.value ? platformState.account!.id : ''
  const done = owner && dismissedHere.value !== owner && !tutorialDismissed(owner)
    ? loadGuidedTutorialProgress(owner).done : 0
  return battleFollowUp(verifiedAccount.value, busy, Boolean(pairing.value), done, tutorialSceneSequence.length)
})
function dismissTutorial() {
  const owner = platformState.account?.id
  if (!owner || followUp.value !== 'tutorial') return
  setTutorialDismissed(owner, true)
  dismissedHere.value = owner
}
function clearPairing() {
  if (pairing.value && l12State.tournamentNotices[0] === pairing.value) l12State.tournamentNotices.shift()
}
</script>

<template>
  <nav v-if="canContinue" class="battle-resume-actions" aria-label="返回当前对局">
    <router-link to="/game" class="battle-resume-action continue-game">
      <strong>{{ l12State.spectating ? '继续观战' : '继续对局' }}</strong><span>回到当前战场</span>
    </router-link>
  </nav>
  <nav v-else-if="followUp" class="battle-resume-actions" aria-label="继续当前任务">
    <router-link v-if="followUp === 'pairings' && pairing" class="battle-resume-action battle-pairing"
      :to="{ name:'tournament-detail', params:{code:pairing.code}, query:{notice:'pairings'} }" @click="clearPairing">
      <strong>查看本轮对阵</strong><span>{{ pairing.name }} · 核对桌次和入桌状态</span>
    </router-link>
    <div v-else-if="followUp === 'tutorial'" class="tutorial-resume">
      <router-link class="battle-resume-action" to="/battle/tutorial">
        <strong>继续教学</strong><span>从上次进度继续</span>
      </router-link>
      <button type="button" class="tutorial-dismiss" title="保留进度，停止大厅提醒" aria-describedby="tutorial-exit-hint" @click="dismissTutorial">退出教学</button>
      <span id="tutorial-exit-hint" class="tutorial-exit-hint">退出后保留进度，可从「教学」继续。</span>
    </div>
  </nav>
</template>

<style scoped>
.battle-resume-actions{margin:0 0 12px}
.battle-resume-action{display:flex;align-items:center;gap:14px;min-height:50px;padding:8px 14px;box-sizing:border-box;background:#0c1c22;border:1px solid #395159;border-left:3px solid #d4b778;text-decoration:none;color:#f2d398}
.battle-resume-action strong{font-size:16px;flex:none}
.battle-resume-action span{font-size:14px;color:#bdd1d3;overflow-wrap:anywhere;line-height:1.45}
.battle-resume-action::after{content:'›';margin-left:auto;font-size:23px}
.battle-resume-action:focus-visible,.battle-resume-action:hover{outline:2px solid #74cfcd;outline-offset:-2px}
.tutorial-resume{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:8px}
.tutorial-dismiss{padding:0 16px;min-height:44px;background:#101c23;border:1px solid #435760;color:#c9d7da;font:inherit;font-size:14px;cursor:pointer}
.tutorial-dismiss:hover,.tutorial-dismiss:focus-visible{color:#fff0c7;border-color:#d4b778;outline:2px solid #d4b778;outline-offset:-2px}
.tutorial-exit-hint{position:absolute;width:1px;height:1px;overflow:hidden;clip-path:inset(50%)}
@media(max-width:520px){.tutorial-resume .battle-resume-action span{display:none}.tutorial-dismiss{padding:0 12px}}
@media(max-width:520px){.battle-resume-action{gap:8px;padding:7px 10px}.battle-resume-action strong{font-size:15px}.battle-resume-action span{font-size:13px}}
</style>
