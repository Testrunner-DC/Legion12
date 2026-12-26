<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { ActiveTutorialState, GameState } from '../types'
const props = defineProps<{ tutorial: ActiveTutorialState; game: GameState }>()
const level = ref(0)
const goal = computed(() => {
  const me = props.game.players[props.game.you]!
  const available = me.spendableResourceCount ?? me.morale.filter(m => !m.tapped).length
  const unit = me.hand?.find(c => c.cardType === 'legion' && !c.playBlockedReason
    && (c.currentCost ?? c.playCost ?? c.cost ?? Infinity) <= available)
  switch (props.tutorial.stepId) {
    case 'preparation-initiative': return ['决定先后手', '先攻首回合不抽牌，只追加 1 张士气。', '选择先攻或后攻。']
    case 'preparation-ban': return ['禁用一张天灾', '点上方记录可回看天灾效果。', '选一张想避开的天灾，再点「禁用」。']
    case 'preparation-reveal': return ['查看公开天灾', '选天灾时可以回看这张牌。', '读完牌面，确认继续。']
    case 'preparation-select': return ['选用一张天灾', '点上方公开的天灾，对照效果。', '选一张适合你阵容的天灾，再点「选用」。']
    case 'preparation-mulligan': return ['决定起手留哪些牌', '开局士气少，高费用的牌要等。', '选中想换的牌，再点「换掉」。不换就点「全部保留」。']
    case 'command-open': return ['完成自己的首回合', '可用费用 ' + available + ' 点。先想想要不要派兵。',
      unit ? '可以打出' + unit.name + '，也可直接结束回合。' : '点「结束回合」，留牌等下回合。']
    case 'command-decide': return ['再做一次决定', '对手已行动。让军团登场、移动或进攻。',
      unit ? '可打出' + unit.name + '。先选牌，再选空格。' : '查看军团可用的行动。没有机会可结束回合。']
    default: return ['处理当前选择', '先结算当前效果，再继续指挥。', '查看弹框，选择你要执行的操作。']
  }
})
watch(() => props.game.revision, () => { level.value = 0 })
</script>

<template>
  <aside class="command-goal" data-command-goal aria-live="polite">
    <span>{{ goal[level] }}</span>
    <button @click="level = (level + 1) % 3">{{ ['提示','怎么做','收起'][level] }}</button>
  </aside>
</template>

<style scoped>
.command-goal{position:fixed;z-index:2147483631;box-sizing:border-box;top:4px;left:50%;transform:translateX(-50%);display:flex;align-items:center;gap:10px;justify-content:space-between;max-width:calc(var(--l12-viewport-width,100vw) - 218px);width:max-content;color:#f5eada;background:#0b1821f7;border:1px solid #8d7244;border-radius:5px;padding:0 0 0 12px;line-height:1.4;font-size:14px;pointer-events:auto}
button{min-height:40px;min-width:54px;flex:none;border:0;border-left:1px solid #947949;background:#1d303a;color:#f6cd7b;font:inherit;cursor:pointer}
@media(max-height:480px),(max-width:480px){.command-goal{top:1px;font-size:12px;padding-left:8px}button{min-height:36px}}
:global(html:has([data-command-goal]) .l12-prompt-overlay.draft-open:not(.minimized)){padding-top:48px!important}
</style>
