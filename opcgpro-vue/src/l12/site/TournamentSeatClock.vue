<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { TournamentMatch } from '../platform'
const props = defineProps<{ match:TournamentMatch; now?:string; started:number; paused:boolean }>()
const left = ref<number>()
watch(() => [props.match.deadline,props.now,props.paused,props.started],(_,__,cleanup) => {
  left.value = undefined
  const deadline = Date.parse(props.match.deadline ?? '') - Date.parse(props.now ?? '') + props.started
  if (props.paused || !Number.isFinite(deadline)) return
  let timer: number | undefined
  function update() {
    const delta = deadline - performance.now()
    left.value = Math.max(0,Math.ceil(delta / 1000))
    if (delta > 0 && !document.hidden) timer = window.setTimeout(update,delta % 1000 || 1000)
  }
  function resume() { window.clearTimeout(timer); update() }
  document.addEventListener('visibilitychange',resume)
  update()
  cleanup(() => { window.clearTimeout(timer); document.removeEventListener('visibilitychange',resume) })
},{immediate:true})
const clock = computed(() => left.value && Math.floor(left.value/60) + ':' + String(left.value%60).padStart(2,'0'))
</script>
<template>
  <span v-if="!paused">{{ left === undefined ? '以对局内计时为准' : left ? '本桌剩余 ' + clock : '等待同步本桌结果' }}
    {{ match.timeExtensionMinutes ? ' · 已延长 ' + match.timeExtensionMinutes + ' 分钟' : '' }}
  </span>
</template>
