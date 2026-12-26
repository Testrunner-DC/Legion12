<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { StackItem } from '../types'

// D3 (user ruling 2026-11-23, option B): a read-only settlement stack, desktop and
// tablet only.  Phones keep the battle log because the landscape width is already
// fully used by the board and the action dock.
const props = defineProps<{ stack: StackItem[]; names: string[]; you: number; teams?: number[]; neutral?: boolean }>()

function stackSide(controller: number) {
  if (!props.teams || props.teams.length < 3) return controller === props.you ? '我方' : '对方'
  const allied = props.teams[controller] === props.teams[props.you]
  const side = props.neutral ? (allied ? '下方' : '上方') : (allied ? '我方' : '对方')
  return side + '·' + (props.names[controller] || '玩家 ' + (controller + 1))
}

const rows = computed(() => props.stack.map((item, index) => ({
  key: item.stackItemId || `${item.sourceInstanceId}-${index}`,
  order: index + 1,
  source: item.sourceName || '未知来源',
  trigger: item.trigger === 'response-negate' ? '无效响应' : item.trigger || '',
  text: item.text || '',
  negated: Boolean(item.negated),
  side: stackSide(item.controller),
})))
// The engine takes EffectStack[^1]. Preserve the original layer numbers when expanded.
const expanded = ref(false)
const next = computed(() => rows.value[rows.value.length - 1])
watch(() => next.value?.key, () => { expanded.value = false })
const visibleRows = computed(() => expanded.value ? rows.value : rows.value.slice(-1))
</script>

<template>
  <section v-if="rows.length" class="grand-panel battle-stack-bar" :class="{ expanded: expanded && rows.length > 1 }" data-ui-contract="readonly-settlement-stack" aria-label="结算顺序">
    <h3>
      <span>下一项 · 第{{ rows.length }}层</span>
      <button v-if="rows.length > 1" type="button" :aria-expanded="expanded" @click="expanded = !expanded">
        {{ expanded ? '收起' : '全部' }} {{ rows.length }} 层
      </button>
    </h3>
    <ol :key="next.key" class="stack-rows">
      <li v-for="row in visibleRows" :key="row.key" :class="{ negated: row.negated }">
        <b class="stack-order">{{ row.order }}</b>
        <span class="stack-copy">
          <strong :title="row.source">{{ row.source }}</strong>
          <small>{{ row.side }} · {{ row.trigger || '效果' }}<template v-if="row.negated"> · 已无效</template></small>
          <em v-if="row.text" :title="row.text">{{ row.text }}</em>
        </span>
      </li>
    </ol>
  </section>
</template>

<style scoped>
.battle-stack-bar{box-sizing:border-box;width:100%;flex:none;padding:8px 9px;overflow:hidden}
.battle-stack-bar button{min-height:30px;padding:0 4px;background:transparent;border:0;color:#89dce1;font:inherit;cursor:pointer}
.battle-stack-bar button:hover,.battle-stack-bar button:focus-visible{text-decoration:underline}
.battle-stack-bar h3{display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;margin:0 0 2px;color:#c8bfa2;font-size:var(--l12-board-copy,13px)}
.stack-rows{display:grid;gap:4px;margin:0;padding:0;max-height:132px;overflow-y:auto;list-style:none;scrollbar-width:thin}
.stack-rows li{display:grid;grid-template-columns:auto minmax(0,1fr);gap:6px;padding:4px 5px;border-left:2px solid #7c9a53;background:#101817}
.stack-rows li.negated{border-left-color:#a2494f;opacity:.82}
.stack-order{color:#d8c58a;font-size:var(--l12-board-copy,13px);line-height:1.2}
.stack-copy{display:grid;min-width:0;gap:1px;line-height:1.25}
.stack-copy strong{overflow:hidden;color:#eef0ea;font-size:var(--l12-board-copy,13px);text-overflow:ellipsis;white-space:nowrap}
.stack-copy small{color:#93a09a;font-size:var(--l12-board-meta,11px)}
.stack-copy em{overflow:hidden;color:#b9c4bd;font-size:var(--l12-board-meta,11px);font-style:normal;text-overflow:ellipsis;white-space:nowrap}
.stack-rows li:last-child:not(.negated){border-left-color:#efce89}
.battle-stack-bar.expanded .stack-copy :is(strong,em){white-space:normal;overflow-wrap:anywhere}
</style>
