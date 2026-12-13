<script setup lang="ts">
import { computed } from 'vue'
import type { TournamentStartCheck } from '@/l12/platform'
import { tournamentFormatText } from '@/l12/tournamentLabels'
import { tournamentTimeControlLabel } from '@/l12/tournamentTime'
import { planOf, planTime, supplementDuration, type PlanSource } from '@/l12/tournamentPlan'

const props = defineProps<{ source: PlanSource; check?: TournamentStartCheck; changes?: string[] }>()
const plan = computed(() => planOf(props.source, props.check))
const automated = computed(() => props.source.operationMode === 'automated')
const upcoming = computed(() => !('status' in props.source) || props.source.status === 'registration')
const windowState = computed(() => 'status' in props.source ? props.source.supplement : undefined)
const checkIn = computed(() => {
  if (windowState.value && windowState.value.state !== 'ready') return '赛前签到已结束'
  if (!automated.value) return props.source.checkInMinutes
    ? '签到窗口 ' + props.source.checkInMinutes + ' 分钟，由主办者结束签到' : '由主办者结束签到'
  const { startAt, checkInMinutes } = props.source
  if (!startAt || !Number.isFinite(Date.parse(startAt)) || !checkInMinutes) return '签到时间待定'
  const open = new Date(Date.parse(startAt) - checkInMinutes * 60_000).toISOString()
  return '计划于 ' + planTime(open) + ' 进入签到，' + checkInMinutes + ' 分钟后结束。进入签到后停止报名。'
})
const supplement = computed(() => {
  const current = windowState.value
  if (current?.state === 'closed') return '补录已结束'
  if (current?.state === 'open') return current.closesAt ? planTime(current.closesAt) + ' 截止，满额即止' : '由主办者手动结束，满额即止'
  const duration = supplementDuration(plan.value.supplementMinutes)
  return (automated.value ? '签到后有缺席才开放，' : '有缺席时主办者可开放，') + duration
})
</script>

<template>
  <section class="plan-summary" aria-label="赛事安排">
    <div v-if="changes?.length" class="changes" role="status">
      <strong>赛前安排已调整</strong>
      <span v-for="change in changes" :key="change">{{ change }}</span>
    </div>
    <div class="plan-heading">
      <strong v-if="plan.format === 'swiss-cut'">
        <template v-if="check">瑞士轮 {{ plan.swissRounds }} 轮 · 晋级人数 {{ plan.cutSize }}</template>
        <template v-else>瑞士 {{ plan.swissRounds }} 轮 · 前 {{ plan.cutSize }} 名晋级淘汰赛</template>
      </strong>
      <strong v-else-if="plan.format === 'swiss'">瑞士轮 {{ plan.swissRounds }} 轮</strong>
      <strong v-else>{{ tournamentFormatText(plan.format) }}</strong>
      <span v-if="plan.maxPlayers">上限 {{ plan.maxPlayers }} 人</span>
      <span>{{ automated ? '自动运行' : '人工管理' }}</span>
    </div>
    <dl class="plan-grid">
      <div><dt>报名时间</dt><dd>{{ planTime(plan.registrationOpensAt, '不限') }} 至 {{ planTime(plan.registrationClosesAt, '未另设截止时间') }}</dd></div>
      <div><dt>计划开赛</dt><dd>{{ planTime(plan.startAt) }}</dd></div>
      <template v-if="upcoming">
        <div><dt>赛前签到</dt><dd>{{ checkIn }}</dd></div>
        <div><dt>补录安排</dt><dd>{{ supplement }}</dd></div>
        <div><dt>锁牌时间</dt><dd>报名时无需提交，赛前签到时锁定本人牌库。补录成功时直接锁定。</dd></div>
      </template>
      <div v-if="plan.lateGraceMinutes != null"><dt>轮次安排</dt><dd><template v-if="automated">轮间准备 {{ source.intermissionMinutes }} 分钟 · </template>每轮迟到宽限 {{ plan.lateGraceMinutes }} 分钟</dd></div>
      <div v-if="plan.timeControl" class="clock"><dt>对局计时</dt><dd>{{ tournamentTimeControlLabel(plan.timeControl) }}</dd></div>
    </dl>
  </section>
</template>

<style scoped>
.plan-summary{container-type:inline-size;grid-column:1/-1;min-width:0;color:var(--l12-ui-text);font-size:14px;line-height:1.6;overflow-wrap:anywhere}
.plan-heading,.changes{display:flex;flex-wrap:wrap;align-items:baseline;gap:4px 16px}
.plan-heading strong,.changes strong{font-size:16px;color:var(--l12-ui-accent)}
.changes{padding:10px 12px;border-left:3px solid var(--l12-ui-accent);background:var(--l12-ui-control);margin-bottom:12px}
.plan-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px 20px;margin:12px 0 0}
.plan-grid div{min-width:0;border-top:1px solid var(--l12-ui-line);padding-top:8px}
.plan-grid dt{color:var(--l12-ui-text-soft);font-size:13px}
.plan-grid dd{margin:2px 0 0}
.clock{grid-column:1/-1}
@container(max-width:560px){.plan-grid{grid-template-columns:minmax(0,1fr);gap:8px}.plan-heading strong{flex-basis:100%}}
</style>
