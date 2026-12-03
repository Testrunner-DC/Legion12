<script setup lang="ts">
import { computed } from 'vue'
import type { StackItem } from '../types'

// D3 (user ruling 2026-11-23, option B): a read-only settlement stack, desktop and
// tablet only.  Phones keep the battle log because the landscape width is already
// fully used by the board and the action dock.
const props = defineProps<{ stack: StackItem[]; names: string[]; you: number }>()

const rows = computed(() => props.stack.map((item, index) => ({
  key: item.stackItemId || `${item.sourceInstanceId}-${index}`,
  order: index + 1,
  source: item.sourceName || '未知来源',
  trigger: item.trigger || '',
  text: item.text || '',
  negated: Boolean(item.negated),
  side: item.controller === props.you ? '我方' : '对方',
})))
</script>

<template>
  <section v-if="rows.length" class="grand-panel battle-stack-bar" data-ui-contract="readonly-settlement-stack" aria-label="结算顺序">
    <h3>结算顺序</h3>
    <ol class="stack-rows">
      <li v-for="row in rows" :key="row.key" :class="{ negated: row.negated }">
        <b class="stack-order">{{ row.order }}</b>
        <span class="stack-copy">
          <strong>{{ row.source }}</strong>
          <small>{{ row.side }} · {{ row.trigger || '效果' }}<template v-if="row.negated"> · 已无效</template></small>
          <em v-if="row.text">{{ row.text }}</em>
        </span>
      </li>
    </ol>
  </section>
</template>

<style scoped>
.battle-stack-bar{box-sizing:border-box;width:100%;flex:none;padding:8px 9px;overflow:hidden}
.battle-stack-bar h3{margin:0 0 6px;color:#c8bfa2;font-size:var(--l12-board-copy,13px)}
.stack-rows{display:grid;gap:4px;margin:0;padding:0;max-height:132px;overflow-y:auto;list-style:none;scrollbar-width:thin}
.stack-rows li{display:grid;grid-template-columns:auto minmax(0,1fr);gap:6px;padding:4px 5px;border-left:2px solid #7c9a53;background:#101817}
.stack-rows li.negated{border-left-color:#a2494f;opacity:.82}
.stack-order{color:#d8c58a;font-size:var(--l12-board-copy,13px);line-height:1.2}
.stack-copy{display:grid;min-width:0;gap:1px;line-height:1.25}
.stack-copy strong{overflow:hidden;color:#eef0ea;font-size:var(--l12-board-copy,13px);text-overflow:ellipsis;white-space:nowrap}
.stack-copy small{color:#93a09a;font-size:var(--l12-board-meta,11px)}
.stack-copy em{overflow:hidden;color:#b9c4bd;font-size:var(--l12-board-meta,11px);font-style:normal;text-overflow:ellipsis;white-space:nowrap}
</style>
