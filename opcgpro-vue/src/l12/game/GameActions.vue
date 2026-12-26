<script setup lang="ts">
import { sideOf } from '../variantAccess'
import { computed } from 'vue'
import type { GameState, PlayerView } from '../types'
import { l12State } from '../net'
import DefenseDecisionExplanation from './DefenseDecisionExplanation.vue'
import { mulliganCopy } from './promptPlayerCopy'

const props = defineProps<{
  game: GameState; me: PlayerView; mode: 'play' | 'attack' | 'move' | 'freeMove' | 'cavalryMove'; selectedId: string | null;
  attackerName?: string; targetName?: string; mulliganCount: number; defenseIds: string[]; defenseTargetType: string | null;
  supportIds: string[]; canSupport: boolean; supportReady: boolean; busy?: boolean
}>()
const emit = defineEmits<{
  command: [type: string, extra?: Record<string, unknown>]
}>()
function rankedSetupLimitLabel() {
  const milliseconds = l12State.rankedClock?.operationLimitMs ?? 0
  const seconds = Math.max(0, Math.ceil(milliseconds / 1000))
  return seconds >= 60 && seconds % 60 === 0 ? `${seconds / 60} 分钟` : `${seconds} 秒`
}
const selectedBlockers = computed(() => (props.me.hand ?? []).filter(card => props.defenseIds.includes(card.instanceId)))
const selectedBlockTroops = computed(() => selectedBlockers.value.reduce((total, card) => total + card.troops, 0))
const attackValue = computed(() => props.game.pendingDefense?.attackValue ?? 0)
const blockReady = computed(() => selectedBlockers.value.length > 0 && (attackValue.value <= 0 || selectedBlockTroops.value >= attackValue.value))
</script>

<template>
  <div class="l12-actions" data-ui-contract="equal-combat-action-group"
    :data-tutorial-anchor="game.phase === 'Defense' && game.pendingDefense?.stage === 'DefenseChoice' ? 'defense-actions' : undefined">
    <template v-if="game.phase === 'Mulligan'">
      <small class="action-actor-badge" :class="me.mulliganDone ? 'opponent' : 'self'">{{ me.mulliganDone ? '对方操作' : '你的操作' }}</small>
      <p class="mulligan-role">你是{{ sideOf(game, game.firstPlayer) === sideOf(game, me.playerIndex) ? '先攻' : '后攻' }}玩家</p>
      <p>
        {{ mulliganCopy(mulliganCount, (l12State.rankedClock?.operationLimitMs ?? 0) > 0) }}<span v-if="l12State.rankedClock?.operationLimitMs && l12State.rankedClock.operationLimitMs > 0"> 限时 {{ rankedSetupLimitLabel() }}。</span>
      </p>
      <button class="primary" :disabled="me.mulliganDone || busy" @click="emit('command', 'mulligan')">
        {{ busy ? '处理中…' : me.mulliganDone ? '等待对方' : mulliganCount ? `换掉所选 ${mulliganCount} 张` : '保留全部手牌' }}
      </button>
    </template>
    <template v-else-if="(game.prompts?.[0]?.playerIndex ?? game.waitingPrompt?.playerIndex) != null">
      <small class="action-actor-badge" :class="(game.prompts?.[0]?.playerIndex ?? game.waitingPrompt?.playerIndex) === me.playerIndex ? 'self' : 'opponent'">{{ (game.prompts?.[0]?.playerIndex ?? game.waitingPrompt?.playerIndex) === me.playerIndex ? '你的操作' : '对方操作' }}</small>
      <p v-if="(game.prompts?.[0]?.playerIndex ?? game.waitingPrompt?.playerIndex) === me.playerIndex" class="waiting">请完成当前选择…</p>
    </template>
    <template v-else-if="game.phase === 'Defense' && game.pendingDefense?.stage === 'DefenseChoice' && sideOf(game, me.playerIndex) !== sideOf(game, game.pendingDefense.attackerPlayer) && defenseTargetType === 'master'">
      <small class="action-actor-badge self">{{ attackerName || '对方' }} <span>进攻主宰</span></small>
      <DefenseDecisionExplanation :game="game" :me="me" :defense-ids="defenseIds" :support-ids="supportIds" :defense-target-type="defenseTargetType" />
      <button class="danger" data-tutorial-action="decline-defense" :disabled="busy" @click="emit('command', 'resolveDefense', { cardInstanceIds: [] })">不抵挡</button>
      <button class="primary" data-tutorial-action="confirm-defense" :disabled="!blockReady || busy" @click="emit('command', 'resolveDefense')">确认抵挡</button>
    </template>
    <template v-else-if="game.phase === 'Defense' && game.pendingDefense?.stage === 'DefenseChoice' && sideOf(game, me.playerIndex) !== sideOf(game, game.pendingDefense.attackerPlayer) && defenseTargetType === 'legion'">
      <small class="action-actor-badge self" aria-label="你在防守">{{ attackerName || '对方' }} <span>进攻{{ targetName || '军团' }}</span></small>
      <DefenseDecisionExplanation :game="game" :me="me" :defense-ids="defenseIds" :support-ids="supportIds" :defense-target-type="defenseTargetType" :can-support="canSupport" />
      <button class="danger" data-tutorial-action="decline-defense" :disabled="busy" @click="emit('command', 'resolveDefense', { cardInstanceIds: [], supportInstanceId: null })">不支援</button>
      <button class="primary" data-tutorial-action="confirm-defense" :disabled="!supportReady || busy" @click="emit('command', 'resolveDefense')">确认支援</button>
    </template>
    <template v-else-if="sideOf(game, game.activePlayer) === sideOf(game, me.playerIndex) && ['Disaster','Reset','Draw','Morale','End'].includes(game.phase)">
      <small class="action-actor-badge neutral">我方阶段</small>
      <p>服务器正在依次执行阶段步骤…</p>
    </template>
    <template v-else-if="sideOf(game, game.activePlayer) === sideOf(game, me.playerIndex) && game.phase === 'Main'">
      <small class="action-actor-badge self">你的操作</small>
      <small v-if="me.playerIndex === game.you && me.nextLegionChargeMaxCost != null" class="charge-condition"
        :title="`全军出击：本回合下一张费用不高于 ${me.nextLegionChargeMaxCost} 的军团获得冲锋。`">本回合下张<wbr><span>≤{{ me.nextLegionChargeMaxCost }}费军团</span>获冲锋</small>
      <p class="card-action-hint">点击主宰查看并发动主宰效果；点击手牌或战场军团后显示可执行操作。</p>
      <button data-tutorial-action="end-turn" :disabled="busy" @click="emit('command','endTurn')">{{ busy ? '处理中…' : ((game.variant?.endMask ?? 0) & (1 << me.playerIndex)) ? '取消结束' : '结束回合' }}</button>
    </template>
    <small v-else class="action-actor-badge opponent">等待对方操作</small>
  </div>
</template>

<style scoped>
.charge-condition span{white-space:nowrap}
.charge-condition{display:block;min-width:0;color:#f1d491;font-size:var(--l12-board-copy,13px);line-height:1.3;text-wrap:balance}
.mulligan-role{color:#f0d274;font-size:var(--l12-board-copy,13px);font-weight:900}
.action-actor-badge {
  display:inline-flex;align-items:center;gap:5px;width:max-content;padding:3px 0;
  color:#b3bec0;font-size:var(--l12-board-micro,9px);font-weight:800;line-height:1.3;
}
.action-actor-badge.self { color:#7bd6d8; font-size:var(--l12-board-meta,11px) }
.l12-actions > button[data-tutorial-action="end-turn"]:enabled {
  --turn-surface:linear-gradient(180deg,#2c5159,#15303a);background:var(--turn-surface);border-color:#54848a;color:#e0f5f1;
  box-shadow:inset 0 1px #a1e4dc25,inset 0 -2px #06121970;
}
.l12-actions > button[data-tutorial-action="end-turn"]:enabled:hover { --turn-surface:linear-gradient(#38666a,#1a4247) }
.l12-actions > button:focus-visible { outline:2px solid #ffe09f;outline-offset:-3px }
.action-actor-badge.self::before { content:'';width:2px;height:1em;background:currentColor }
.action-actor-badge.opponent { color:#a7b2b4;font-weight:600 }
.waiting{display:flex;align-items:center;gap:7px}
.l12-actions>button{box-sizing:border-box;min-width:132px;height:48px;min-height:48px;max-height:48px;padding:7px 10px;line-height:1.25;text-align:center;white-space:normal;overflow:hidden;text-wrap:balance}
</style>
