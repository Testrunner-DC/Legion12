<script setup lang="ts">
import { computed, nextTick, ref, watch } from 'vue'
import type { ActionEvent, Card } from '../types'
const props = defineProps<{ events: ActionEvent[]; you: number; names: string[] }>()
const emit = defineEmits<{ focus: [card: Card] }>()
const list = ref<HTMLElement | null>(null)
const followLatest = ref(true)
const expanded = ref<Set<number>>(new Set())
// 引擎内部机制事件：不作为玩家记录显示，也不进入折叠摘要。
const internalOnly = new Set([
  'phase', 'phase-detail', 'draw-skipped', 'prompt', 'priority-pass', 'stack-push', 'stack-deferred', 'stack-open', 'stack-resolve', 'end-turn',
  'disaster-removed', 'match-created', 'initiative', 'disaster-selected', 'disaster-deck-ready', 'mulligan-start', 'shuffle',
  'combat-stage', 'combat-resume', 'attack-ended', 'effect-order', 'effect-skip', 'effect-noop', 'ability-rejected', 'effect-rejected',
  'effect-announced', 'defense-invalid', 'authority-event', 'promotion-stack-leave', 'replacement-transaction', 'derived-vanished',
])
const labels: Record<string, string> = { play: '出牌', attack: '进攻', combat: '战斗', defense: '抵挡', support: '支援', move: '位移', response: '响应', 'counter-set': '盖伏', effect: '效果', 'faction-effect': '阵营效果', 'effect-trigger': '触发', 'effect-response': '响应', 'effect-activation': '发动', 'effect-result': '结算', 'effect-negated': '无效', 'effect-declined': '未发动', 'prompt-resolved': '效果选择', 'initiative-choice': '先后手', mulligan: '调度', 'disaster-banned': '天灾禁选', disaster: '本局天灾', 'disaster-active': '天灾效果', 'disaster-value': '天灾数值', cost: '支付', draw: '抽牌', damage: '伤害', heal: '恢复', leave: '离场', grave: '墓地', put: '登场', search: '检索', reveal: '公开', 'disaster-reveal': '本局天灾', return: '返回', discard: '弃置', reorder: '排序', dice: '掷骰', 'game-over': '胜负', 'attack-aborted': '进攻结束', 'effect-cancelled': '取消', 'effect-failed': '未生效' }
function escapeRegExp(value: string) { return value.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') }
function normalizeTypography(value: string) {
  return value.replace(/\s+/g, ' ').trim()
    .replace(/\s*([，。；：！？])\s*/g, '$1')
    .replace(/([〈《（])\s+/g, '$1').replace(/\s+([〉》）])/g, '$1')
    .replace(/\s*(-?\d+)\s*(张|点|格|士气|神力)/g, '$1$2')
}
function publicCards(event: ActionEvent) {
  return [...new Map((event.cards ?? []).filter(card => !card.hidden && Boolean(card.name)).map(card => [card.name, card])).values()]
}
function redactHiddenCardNames(event: ActionEvent, value: string) {
  const hiddenNames = [...new Set((event.cards ?? []).filter(card => card.hidden && Boolean(card.name)).map(card => card.name))]
    .sort((a, b) => b.length - a.length)
  return hiddenNames.reduce((text, name) => text.replace(new RegExp(`〈?${escapeRegExp(name)}〉?`, 'g'), '隐藏卡牌'), value)
}
function side(index?: number) { return index == null ? '' : index === props.you ? '我方' : '对手' }
function message(event: ActionEvent) {
  let text = redactHiddenCardNames(event, normalizeTypography(event.text))
  // Keep the server event unchanged while hiding an implementation term from the
  // player-facing record.
  text = text.replace(/冻结进攻值/g, '进攻值')
  const name = event.playerIndex == null ? '' : props.names[event.playerIndex]
  if (name && text.startsWith(name)) text = text.slice(name.length).replace(/^\s*[：:]?\s*/, '')
  return text.replace(/对方/g, '对手')
}
function parts(event: ActionEvent): Array<{ text: string; card?: Card }> {
  const cards = publicCards(event)
  const text = message(event)
  if (!cards.length) return [{ text }]
  const names = cards.map(card => card.name).filter(Boolean).sort((a, b) => b.length - a.length)
  if (!names.length) return [{ text }]
  const expression = new RegExp(`(${names.map(escapeRegExp).join('|')})`, 'g')
  const byName = new Map(cards.map(card => [card.name, card]))
  return text.split(expression).filter(Boolean).map(value => ({ text: value, card: byName.get(value) }))
}
function heading(event: ActionEvent) {
  const round = event.text.match(/第\s*(\d+)\s*回合/)?.[1]
  return `—— ${round ? `第 ${round} 回合` : '回合开始'} · ${side(event.playerIndex)}回合 ——`
}
type LogGroup = { key: number; head: ActionEvent | null; entries: ActionEvent[] }
const groups = computed<LogGroup[]>(() => {
  const ordered = [...props.events]
    .filter(event => !internalOnly.has(event.type))
    .sort((a, b) => a.sequence - b.sequence)
  const byOperation = new Map<number, ActionEvent[]>()
  for (const event of ordered) {
    const key = event.causeSequence ?? event.sequence
    const bucket = byOperation.get(key)
    if (bucket) bucket.push(event)
    else byOperation.set(key, [event])
  }
  return [...byOperation.entries()]
    .sort((a, b) => a[0] - b[0])
    .map(([key, entries]) => ({ key, head: entries.find(entry => entry.sequence === key) ?? null, entries }))
})
function summaryOf(group: LogGroup) {
  const counts = new Map<string, number>()
  for (const entry of group.entries) {
    if (entry.sequence === group.key) continue
    const label = labels[entry.type] ?? '记录'
    counts.set(label, (counts.get(label) ?? 0) + 1)
  }
  return [...counts.entries()].map(([label, total]) => total > 1 ? `${label}×${total}` : label).join(' · ')
}
type LogRow = { id: string; kind: 'divider' | 'operation' | 'detail'; event: ActionEvent; groupKey: number; detailCount: number; summary: string; open: boolean }
const rows = computed<LogRow[]>(() => {
  const built: LogRow[] = []
  for (const group of groups.value) {
    if (!group.head) {
      for (const entry of group.entries) {
        built.push({ id: `${entry.sequence}`, kind: 'operation', event: entry, groupKey: group.key, detailCount: 0, summary: '', open: false })
      }
      continue
    }
    const head = group.head
    const detailCount = group.entries.length - 1
    const open = expanded.value.has(group.key)
    if (head.type === 'turn-start') {
      built.push({ id: `${head.sequence}`, kind: 'divider', event: head, groupKey: group.key, detailCount: 0, summary: '', open: false })
    } else {
      built.push({ id: `${head.sequence}`, kind: 'operation', event: head, groupKey: group.key, detailCount, summary: summaryOf(group), open })
    }
    if (!open || detailCount === 0) continue
    for (const entry of group.entries) {
      if (entry.sequence === head.sequence) continue
      built.push({ id: `${entry.sequence}`, kind: 'detail', event: entry, groupKey: group.key, detailCount: 0, summary: '', open: true })
    }
  }
  return built
})
function toggle(key: number) {
  const next = new Set(expanded.value)
  if (next.has(key)) next.delete(key)
  else next.add(key)
  expanded.value = next
}
function onScroll() { const node = list.value; if (node) followLatest.value = node.scrollHeight - node.scrollTop - node.clientHeight < 48 }
async function latest() { followLatest.value = true; await nextTick(); if (list.value) list.value.scrollTop = list.value.scrollHeight }
watch(() => props.events.at(-1)?.sequence, async () => { if (followLatest.value) await latest() }, { immediate: true })
</script>
<template>
  <div class="battle-event-log" data-ui-contract="perspective-battle-log">
    <div ref="list" class="event-list" @scroll="onScroll">
      <template v-for="row in rows" :key="row.id">
        <h4 v-if="row.kind === 'divider'" class="turn-divider">{{ heading(row.event) }}</h4>
        <p v-else :class="['battle-event', row.kind === 'detail' ? 'battle-event-detail' : '', `event-${row.event.type}`]" :data-event-sequence="row.event.sequence">
          <b class="event-tag">{{ labels[row.event.type] ?? '记录' }}</b>
          <span class="event-message"><strong v-if="side(row.event.playerIndex)" class="event-side">{{ side(row.event.playerIndex) }} </strong><template v-for="(part, index) in parts(row.event)" :key="index"><button v-if="part.card" class="log-card-link" @click="emit('focus', part.card)">{{ part.text }}</button><span v-else>{{ part.text }}</span></template><span v-if="row.event.effectText && !row.event.text.includes(row.event.effectText)" class="event-effect">{{ row.event.effectText }}</span><template v-if="row.kind === 'operation' && row.detailCount > 0"><button class="log-expand" :aria-expanded="row.open ? 'true' : 'false'" @click="toggle(row.groupKey)">{{ row.open ? '收起' : `+${row.detailCount}` }}</button><span v-if="!row.open" class="log-summary">{{ row.summary }}</span></template></span>
        </p>
      </template>
      <p v-if="!rows.length">等待对局开始</p>
    </div>
    <button v-if="!followLatest" class="jump-latest" @click="latest">回到最新记录 ↓</button>
  </div>
</template>
<style scoped>
.battle-event-log{display:flex;min-height:0;flex:1;flex-direction:column;position:relative}.event-list{display:flex;flex:1;min-height:0;flex-direction:column;gap:10px;overflow-y:auto;overscroll-behavior:contain;padding-right:5px}.battle-event-log .battle-event{display:grid;grid-template-columns:auto minmax(0,1fr);gap:8px;margin:0;padding:8px 0;border:0;border-bottom:1px solid #39434a;background:none;font-size:var(--l12-board-copy,13px);line-height:1.65}.battle-event-log .battle-event-detail{padding-left:14px;border-bottom-style:dashed;opacity:.72;font-size:calc(var(--l12-board-copy,13px) - 1px)}.event-tag{align-self:start;white-space:nowrap;padding:0 4px;border:1px solid #598f9e;color:#8addf3;line-height:1.45;font-size:inherit}.event-message{overflow-wrap:anywhere;color:#d7dfdf}.event-side{font-weight:500;color:#9aa8b1}.battle-event-log .log-card-link{display:inline;padding:0;border:0;border-bottom:1px solid currentColor;background:none;color:#87d9ed;font-size:inherit;font-weight:700;line-height:inherit;text-align:left}.event-effect{display:block;margin-top:5px;color:#b9c4c8;white-space:pre-wrap}.log-expand{display:inline-block;margin-left:6px;padding:0 5px;min-height:20px;border:1px solid #55636d;background:none;color:#9aa8b1;font-size:calc(var(--l12-board-copy,13px) - 2px);line-height:1.3}.log-summary{margin-left:6px;color:#7f8d96;font-size:calc(var(--l12-board-copy,13px) - 1px)}.turn-divider{margin:12px 0 4px;padding:8px 0;color:#e7c760;text-align:center;font-size:var(--l12-board-copy,13px);border-block:1px solid #665829}.event-cost .event-tag,.event-reveal .event-tag{border-color:#b39e4e;color:#e9cb60}.event-prompt-resolved .event-tag{color:#dba4ed;border-color:#9562a6}.event-attack .event-tag,.event-damage .event-tag{color:#ed93a3;border-color:#ad5265}.jump-latest{min-height:34px;border:1px solid #586873;background:#172630;color:#e5d29b;font-size:var(--l12-board-copy,13px)}
.event-tag{box-sizing:border-box;width:2.8em;padding-inline:3px;line-height:1.35;text-align:center;white-space:normal;overflow-wrap:anywhere}
</style>
