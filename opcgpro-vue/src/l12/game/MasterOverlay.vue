<script setup lang="ts">
import { useMobileBattleDock } from './mobileBattleDock'
const mobileDock = useMobileBattleDock()
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { captureDialogOpener, focusDialog, handleDialogKeydown, restoreDialogOpener } from '../site/bugFeedbackEntry'
import type { PlayerView } from '../types'
import CardImage from '../CardImage.vue'
import ActiveAbilityPanel from './ActiveAbilityPanel.vue'
import { landscapeTeleportTarget } from '../mobileViewport'

const props = defineProps<{ player: PlayerView; mine: boolean; canActivate: boolean; busy?: boolean; mobileLayout?: boolean }>()
const emit = defineEmits<{ close: []; activate: [ability: string]; focus: []; inspect: [] }>()
const minimized = ref(false)
const dialogRoot = ref<HTMLElement | null>(null)
function onDialogKeydown(event: KeyboardEvent) { handleDialogKeydown(event, dialogRoot.value, () => emit('close')) }
watch(minimized, folded => { if (folded) focusDialog(dialogRoot.value) }, { flush: 'post' })
const opener = ref<HTMLElement | null>(null)
onMounted(() => { opener.value = captureDialogOpener(); focusDialog(dialogRoot.value) })
onBeforeUnmount(() => { void restoreDialogOpener(opener.value) })
watch(() => props.player.playerIndex, () => { minimized.value = false })

type AbilityEntry = { id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }
const abilities = computed<AbilityEntry[]>(() => {
  if (!props.mine) return []
  if (props.player.master.abilities) return props.player.master.abilities
  if (props.player.master.masterId === 'S01-01M1') return [
    { id: 'drawCycle', label: '消耗 1 张活跃士气：抽 1 张牌，再将 1 张手牌放回牌库顶部或底部。' },
    { id: 'nonLethal', label: '返还 4 张士气：对方主宰失去 1 点血量，此效果不能令其血量低于 1。' },
  ]
  if (props.player.master.masterId === 'S01-04M2') return [
    { id: 'frontBuff', label: '我方 回合1次 可消耗1士气：选择我方1张【高天原】军团，本回合位于前排进攻时兵力+2000。' },
    { id: 'kusanagi', label: '消耗2士气：将我方〈草薙剑〉置入前排，视为1张兵力5000的【武者】军团。（草薙剑仍可发动其效果）〈草薙剑〉离场时：可选择将其放回牌库顶部。' },
  ]
  return []
})
const manual = computed(() => abilities.value.filter(entry => !entry.triggerOnly))
function activate(id: string) {
  if (props.canActivate && !props.busy && manual.value.some(entry => entry.id === id && entry.enabled !== false)) {
    emit('activate', id)
  }
}
</script>

<template>
  <Teleport :to="mobileLayout && minimized && mobileDock?.context ? mobileDock.context : landscapeTeleportTarget()">
    <div ref="dialogRoot" class="master-overlay" :class="{ minimized, 'mobile-safe-overlay': mobileLayout, 'active-panel-host': manual.length }"
      @keydown="onDialogKeydown" @click.self="emit('close')">
      <section v-if="minimized" class="master-minimized">
        <button :aria-label="`展开：${player.master.masterName} · 主宰效果`" :title="`${player.master.masterName} · 主宰效果`" @click="minimized = false">
          <template v-if="manual.length && !mobileLayout">{{ player.master.masterName }} <span>返回效果 ↗</span></template>
          <template v-else>展开</template>
        </button>
      </section>
      <ActiveAbilityPanel v-else-if="manual.length" kind="主宰" :card-id="player.master.masterId" :instance-id="`master-${player.playerIndex}`"
        :name="player.master.masterName" :image-url="player.master.masterImageUrl" :effect-text="player.master.effectText"
        :entries="manual" :blocked-reason="!canActivate ? '仅在我方主要阶段可以发动主宰效果' : busy ? '请稍候' : undefined"
        @activate="activate" @minimize="minimized = true" @close="emit('close')" @inspect="emit('focus')" />
      <section v-else class="master-dialog" role="dialog" aria-modal="true" :aria-label="`${player.master.masterName}主宰效果`">
        <button class="master-minimize" aria-label="最小化弹框" title="最小化以查看场面" @click="minimized = true">—</button>
        <button class="master-close" aria-label="关闭" @click="emit('close')">×</button>
        <CardImage :card-id="player.master.masterId" :legacy-url="player.master.masterImageUrl" :alt="player.master.masterName" intent="detail" eager role="button" tabindex="0" aria-label="选择主宰卡牌" @click="mobileLayout ? emit('focus') : emit('inspect')" />
        <div class="master-content">
          <small>{{ mine ? '我方主宰' : '对方主宰' }}</small>
          <h2>{{ player.master.masterName }}</h2>
          <b>血量 {{ player.master.hp }}/{{ player.master.maxHp }}</b>
          <p class="l12-effect-body">{{ player.master.effectText || '暂无效果文字' }}</p>
          <article v-if="player.master.masterId === 'S01-01M1'" class="master-related-card">
            <CardImage card-id="S02-01S1" legacy-url="/cards/faces/天廷/哮天犬·稚.png" alt="哮天犬·稚" intent="board" eager />
            <div><strong>【杨戬专属】哮天犬·稚</strong><p class="l12-effect-body l12-effect-body--compact">我方 回合1次 我方士气因主宰返还4张及以上时，&lt;哮天犬·稚&gt;可在前排活跃登场，视为1张兵力2000的【特殊】军团。\n阵亡时 可从士气牌库追加1张休整的士气。</p></div>
          </article>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.master-related-card{display:grid;grid-template-columns:72px 1fr;gap:10px;margin-top:12px;padding:8px;border:1px solid #736731;background:#15150f}.master-related-card>.l12-card-image{width:72px;height:101px}.master-related-card strong{color:#e4c653;font-size:var(--l12-board-copy,13px)}.master-related-card p{margin:5px 0 0;color:#ddd9c9;font-size:var(--l12-board-copy,13px);line-height:1.6;white-space:pre-wrap}
.master-overlay{position:fixed;z-index:1080;inset:0;display:flex;align-items:center;justify-content:center;padding:18px;background:var(--l12-scrim-battle,rgba(2,4,5,.78));backdrop-filter:var(--l12-scrim-battle-blur,blur(7px))}
.master-dialog{position:relative;display:grid;width:min(720px,calc(100vw - 36px));max-height:calc(100vh - 36px);grid-template-columns:220px 1fr;gap:22px;box-sizing:border-box;padding:22px;border:1px solid #ded9cc;background:linear-gradient(145deg,#171c1d,#07090a);box-shadow:0 24px 70px #000}.master-dialog>.l12-card-image{width:220px;height:308px;background:#050708}.master-content small{color:#70d7df;font-size:var(--l12-board-copy,13px);letter-spacing:.15em}.master-content h2{margin:7px 0 4px;color:#fff;font-size:max(27px,var(--l12-board-copy,13px))}.master-content>b{color:#d2525b;font-size:var(--l12-board-copy,13px)}.master-content>p{max-height:92px;overflow:auto;color:#d4d5cf;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.75;white-space:pre-wrap}.master-abilities{display:grid;gap:8px;margin-top:16px}.master-abilities button{padding:10px 12px;border:1px solid #70d7df;background:#132b2e;color:#fff;text-align:left}.master-abilities button:hover:not(:disabled){background:#1b6f77}.master-abilities button:disabled{border-color:#515755;background:#222625;color:#777}.master-abilities strong,.master-abilities span{display:block}.master-abilities strong{font-size:var(--l12-board-copy,13px)}.master-abilities span{margin-top:3px;color:#c6cbc5;font-size:var(--l12-board-copy,13px);line-height:1.45}.master-hint{display:block;margin-top:13px;color:#8d9490;font-size:var(--l12-board-copy,13px)}.master-minimize,.master-close{position:absolute;top:9px;width:32px;height:32px;border:1px solid #777;background:#111;color:#fff;font-size:max(18px,var(--l12-board-copy,13px))}.master-minimize{right:47px}.master-close{right:9px}.master-overlay.minimized{z-index:2000;inset:auto 16px 66px auto;padding:0;background:transparent;backdrop-filter:none;pointer-events:none}.master-minimized{display:block;pointer-events:auto}.master-minimized button{padding:6px 10px;border:1px solid #70d7df;background:#174e54;color:#fff;box-shadow:0 12px 35px #000}
@media(max-width:650px){.master-dialog{grid-template-columns:1fr;overflow:auto}.master-dialog>.l12-card-image{width:140px;height:196px;margin:auto}.master-overlay.minimized{right:10px;bottom:60px}}
.master-overlay.mobile-safe-overlay{z-index:2147483605;inset:var(--l12-viewport-top,0px) auto auto var(--l12-viewport-left,0px);box-sizing:border-box;width:var(--l12-viewport-width,100vw);height:var(--l12-viewport-height,100vh);padding:8px}.master-overlay.mobile-safe-overlay .master-dialog{width:min(560px,100%);max-height:100%;grid-template-columns:118px minmax(0,1fr);gap:12px;padding:13px;overflow:auto}.master-overlay.mobile-safe-overlay .master-dialog>.l12-card-image{width:118px;height:165px}.master-overlay.mobile-safe-overlay.minimized{inset:auto calc(var(--l12-viewport-left,0px) + 8px) calc(var(--l12-viewport-top,0px) + 8px) auto;width:auto;height:auto;padding:0}
.master-overlay.mobile-safe-overlay.minimized{inset:auto calc(100vw - var(--l12-viewport-left,0px) - var(--l12-viewport-width,100vw) + 110px) calc(100vh - var(--l12-viewport-top,0px) - var(--l12-viewport-height,100vh) + var(--l12-mobile-hand-h,64px) + 5px) auto}
.master-abilities{grid-auto-rows:96px}.master-abilities button{box-sizing:border-box;height:96px;min-height:96px;max-height:96px;overflow:hidden}.master-abilities strong{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.master-abilities span{display:-webkit-box;overflow:hidden;-webkit-box-orient:vertical;-webkit-line-clamp:3}
</style>
