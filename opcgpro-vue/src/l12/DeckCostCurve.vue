<script setup lang="ts">
import { computed } from 'vue'

const props = withDefaults(defineProps<{ values: number[]; expanded?: boolean; active?: string }>(), { expanded: false })
defineEmits<{ filter: [value: string] }>()
const costKey = (i: number) => i === 8 ? '8+' : i === 0 ? 'printed-zero' : String(i)
const maxValue = computed(() => Math.max(1, ...props.values))
function barHeight(value: number) { return `${Math.max(3, value / maxValue.value * 100)}%` }
</script>

<template>
  <div class="deck-cost-curve" :class="{ expanded }" aria-label="费用曲线">
    <button type="button" v-for="(value,index) in values" :key="index" :aria-pressed="active === costKey(index)"
      :aria-label="(index === 8 ? '8 费及以上' : index + ' 费') + '，' + value + ' 张，筛选卡池'" @click="$emit('filter',costKey(index))">
      <span class="bar-track"><span class="bar" :style="{ height: barHeight(value) }"></span></span>
      <b>{{ index === 8 ? '8+' : index }}</b>
      <small>{{ value }}</small>
    </button>
  </div>
</template>

<style scoped>
.deck-cost-curve{display:grid;grid-template-columns:repeat(9,minmax(0,64px));justify-content:center;align-items:stretch;gap:clamp(4px,.8vw,10px);height:112px;padding:10px 8px;overflow:hidden;border-top:1px solid #333;border-bottom:1px solid #333}.deck-cost-curve button:hover,.deck-cost-curve button[aria-pressed=true]{background:#214348;border-color:#6abfc2}
.deck-cost-curve button{display:grid;padding:0;background:transparent;border:1px solid transparent;color:inherit;cursor:pointer;min-width:0;grid-template-rows:minmax(0,1fr) 18px 18px;align-items:center;justify-items:center;font-style:normal}.bar-track{display:flex;width:100%;height:100%;align-items:flex-end;justify-content:center;overflow:hidden}.bar{display:block;width:min(70%,32px);min-height:3px;background:linear-gradient(#d2b560,#7f6530)}.deck-cost-curve b,.deck-cost-curve small{font-size:12px;line-height:18px}.deck-cost-curve small{color:#8d9692}.deck-cost-curve.expanded{height:174px}.deck-cost-curve.expanded button{grid-template-rows:minmax(0,1fr) 20px 20px}.deck-cost-curve.expanded b,.deck-cost-curve.expanded small{font-size:13px}@media(max-width:620px){.deck-cost-curve{grid-template-columns:repeat(9,minmax(0,1fr));gap:3px;padding-inline:2px}.bar{width:min(70%,18px)}}
</style>
