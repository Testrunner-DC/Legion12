<script setup lang="ts">
const captions = {
  master: ['最小化弹框', '关闭'],
  faction: ['最小化弹框', '关闭'],
  graveyard: ['最小化墓地', '关闭墓地'],
  'mobile-trial-ability': ['最小化试炼能力', '关闭试炼能力'],
  'mobile-record': ['最小化', '关闭'],
}
defineProps<{ kind: keyof typeof captions }>()
const emit = defineEmits<{ minimize: []; close: [] }>()
</script>

<template>
  <div class="battle-window-actions" :class="{ 'battle-window-actions--corner': kind !== 'graveyard' && kind !== 'mobile-record' }">
    <button type="button" :class="kind + '-minimize'" :aria-label="captions[kind][0]"
      title="最小化以查看场面" @click="emit('minimize')">{{ kind === 'mobile-record' ? '最小化' : '−' }}</button>
    <button type="button" :class="kind + '-close'" :aria-label="captions[kind][1]"
      @click="emit('close')">{{ kind === 'graveyard' || kind === 'mobile-record' ? '关闭' : '×' }}</button>
  </div>
</template>

<style scoped>
.battle-window-actions { display:flex; justify-content:flex-end; gap:6px; flex:none }
.battle-window-actions--corner { position:absolute; z-index:2; right:8px; top:5px }
.battle-window-actions button {
  position:static; box-sizing:border-box; min-width:44px; min-height:44px; padding:0 8px;
  background:var(--battle-control); border:1px solid var(--battle-line); color:var(--battle-ink);
  font-size:14px; font-weight:700; line-height:1; cursor:pointer;
}
.battle-window-actions--corner button { font-size:21px }
.battle-window-actions button:is(:hover,:focus-visible) { color:var(--battle-gold); border-color:currentColor }
</style>
