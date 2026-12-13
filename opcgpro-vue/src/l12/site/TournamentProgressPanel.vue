<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { TournamentProgress } from '@/l12/platform'

const props = defineProps<{ progress: TournamentProgress; standingRound?: number; status: string
  version?: number; busy?: boolean; started?: number; restricted?: boolean; swiss: boolean }>()
const emit = defineEmits<{ withdraw: []; expired: [] }>()
const seconds = ref(0)
const armed = ref(false)
const canExit = computed(() => props.version !== undefined && props.progress.withdrawalCost != null
  && (!props.progress.withdrawalUntil || seconds.value > 0))
watch(() => [props.version, props.progress] as const, ([, p], _, cleanup) => {
  armed.value = false
  seconds.value = 0
  const interval = Date.parse(p.withdrawalUntil || p.preparationUntil || '') - Date.parse(p.serverNow || '')
  if (!(interval > 0)) return
  const end = (props.started ?? performance.now()) + interval
  let timer: number | undefined
  const tick = () => {
    const remaining = end - performance.now()
    seconds.value = Math.max(0, Math.ceil(remaining / 1000))
    if (remaining > 0) timer = window.setTimeout(tick, Math.min(remaining, 1000))
    else if (props.version !== undefined) emit('expired')
  }
  if (end > performance.now()) tick()
  cleanup(() => window.clearTimeout(timer))
}, { immediate: true })
</script>

<template>
  <aside v-if="status === 'running' || (status === 'completed' && progress.underReview) ||
    (status === 'registration' && progress.betweenRoundDrop)" class="round-progress" aria-label="赛事进度">
    <p v-if="status === 'registration'">瑞士轮中，本桌赛果确认后可退出后续轮次。{{ progress.automatic
      ? '全轮结束后另留 60 秒，之后配对并开始原定准备时间。' : '主办生成下一轮对阵前可退出。' }}</p>
    <template v-else>
      <p><b>第 {{ progress.round }} 轮</b> · {{ progress.remaining ? '还有 ' + progress.remaining + ' 桌未结束' : '本轮对局已结束' }}
        <span v-if="progress.paused">（其中 {{ progress.paused }} 桌暂停）</span></p>
      <p v-if="swiss">{{ restricted ? '完整排名仅对获授权人员可见' : standingRound ? '瑞士成绩截至第 ' + standingRound + ' 轮' : '尚无已确认的瑞士成绩' }}</p>
      <p v-if="progress.underReview" role="status">{{ progress.underReview }} 桌待复核，相关成绩暂未确认。</p>
      <p v-if="progress.rankingReview" role="status">排名待复核，请主办者检查交手和赛果记录。</p>
      <p v-if="seconds">{{ progress.withdrawalUntil ? '距退出截止' : '距本轮准备结束' }} {{ Math.floor(seconds / 60) }} 分 {{ seconds % 60 }} 秒</p>
      <p v-else-if="status === 'running' && !progress.automatic && !progress.remaining && !progress.underReview">等待主办者确认下一步。</p>
      <div v-if="canExit" class="exit">
        <template v-if="armed">
          <p>已完成赛果保留，退出后将放弃后续参赛和晋级资格。预计本次信誉扣 {{ progress.withdrawalCost }} 分。</p>
          <button :disabled="busy" @click="armed = false">继续参赛</button>
          <button :disabled="busy" @click="armed = false; emit('withdraw')">确认退出后续轮次</button>
        </template>
        <button v-else :disabled="busy" @click="armed = true">退出后续轮次</button>
      </div>
    </template>
  </aside>
</template>

<style scoped>
.round-progress{display:flex;gap:8px 20px;align-items:center;flex-wrap:wrap;padding:12px 16px;border:1px solid var(--l12-ui-line);background:var(--l12-ui-control);color:var(--l12-ui-text);font-size:14px;line-height:1.6;overflow-wrap:anywhere}
p{margin:0}.exit{display:flex;flex-wrap:wrap;gap:8px;align-items:center}button{min-height:44px;padding:8px 12px;border:1px solid var(--l12-ui-line-strong);color:inherit;background:transparent;cursor:pointer}
</style>
