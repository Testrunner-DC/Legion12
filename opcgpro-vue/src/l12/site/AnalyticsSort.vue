<script setup lang="ts">
import { computed } from 'vue'
import { sortParams } from './analyticsOrder'

const props = defineProps<{ label: string; options: Record<string,string>; modelValue: string }>()
const emit = defineEmits<{ 'update:modelValue': [order: string] }>()
const active = computed(() => sortParams(props.modelValue))
function change(event: Event) {
  const field = (event.target as HTMLSelectElement).value
  emit('update:modelValue', field ? field + ':desc' : '')
}
</script>

<template>
  <div class="analytics-sort" role="group" :aria-label="label+'排序'">
    <label>排序
      <select :aria-label="label+'排序指标'" :value="active.sort || ''" @change="change">
        <option value="">默认顺序</option>
        <option v-for="(text,key) in options" :key="key" :value="key">{{ text }}</option>
      </select>
    </label>
    <button v-if="active.sort" type="button" :aria-label="label+'切换为'+(active.direction==='asc'?'降序':'升序')"
      @click="emit('update:modelValue',active.sort+(active.direction==='asc'?':desc':':asc'))">
      {{ active.direction==='asc'?'↑ 升序':'↓ 降序' }}
    </button>
  </div>
</template>

<style scoped>
.analytics-sort,.analytics-sort label{display:flex;align-items:center;flex-wrap:wrap;gap:6px;max-width:100%;min-width:0}
.analytics-sort{margin:8px 0;color:#b5cad5;font-size:13px;line-height:1.4}
.analytics-sort select,.analytics-sort button{width:auto;min-width:0;max-width:100%;min-height:34px;margin:0;padding:5px 9px;color:#e4eff4;background:#142632;border:1px solid #415c6a;border-radius:5px;font:inherit;cursor:pointer}
.analytics-sort button{color:#96e5d6;white-space:nowrap}
.analytics-sort :focus-visible{outline:2px solid #f2cb82;outline-offset:2px}
</style>
