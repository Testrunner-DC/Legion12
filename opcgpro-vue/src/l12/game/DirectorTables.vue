<script setup lang="ts">
import { directorPulse } from './directorPulse'
import { computed, ref, watch } from 'vue'
import { useTableInfo } from './directorTableInfo'
import { masterProfileUrl, siteBrandIconUrl } from '../specialAssets'
import type { TournamentMatch } from '../platform'
import { directorTarget, directorTournament as event, useDirectorTables } from './directorTournament'

const props = defineProps<{ clean?: boolean }>()
const emit = defineEmits<{ select: [match: TournamentMatch]; exit: []; refresh: [] }>()
const { round, tables, loading, error } = useDirectorTables()
const { players }=useTableInfo()
const available = computed(() => new Set(tables.value.map(m => m.id)))
const ended = computed(() => event.value?.status === 'completed' || event.value?.status === 'canceled')
const title = computed(() => {
  if (ended.value) return event.value?.status === 'canceled' ? '赛事已取消' : '赛事结束'
  if (!round.value || round.value.status === 'completed') return '等待下一轮配对'
  if (round.value.paused) return '本轮暂停'
  return round.value.status === 'running' ? '本轮对阵' : '即将开赛'
})
const matches = computed(() => [...(round.value?.matches ?? [])].sort((a,b) => a.table - b.table))
const page = ref(0)
const pages = computed(() => Math.max(1, Math.ceil(matches.value.length / 9)))
const shown = computed(() => matches.value.slice(page.value * 9, page.value * 9 + 9))
const running = computed(() => matches.value.filter(m => m.status === 'running' && !round.value?.paused && !m.paused).length)
const completed = computed(() => matches.value.filter(m => m.status === 'completed').length)
function status(m: TournamentMatch) {
  if (!m.playerBAccountId) return '轮空'
  if (m.status === 'completed') return '已结束'
  if (m.paused || round.value?.paused) return '暂停'
  if (m.status === 'running') return '进行中'
  return m.readyA && m.readyB ? '已就绪' : '待开赛'
}
function select(m: TournamentMatch) {
  if (!props.clean && available.value.has(m.id) && !ended.value && !error.value) emit('select', m)
}
watch(() => round.value?.id, () => { page.value = 0 })
watch(pages, count => { page.value = Math.min(page.value, count - 1) })
watch([() => props.clean, pages], ([clean, count], _, cleanup) => {
  if (!clean || count < 2) return
  const timer = directorPulse(() => {
    if (!document.hidden) page.value = (page.value+1) % pages.value
  }, 8000)
  cleanup(() => timer?.())
}, { immediate:true })
</script>

<template>
  <div class="director-tables" :class="{clean}">
    <div class="schedule">
      <div class="bar">
        <img :src="siteBrandIconUrl" alt="">
        <strong>{{ event?.name || '赛事连播' }}</strong>
        <span v-if="round">第 {{ round.number }} 轮</span>
        <button v-if="!clean" type="button" :disabled="loading" @click="emit('refresh')">{{ loading ? '更新中' : '刷新赛程' }}</button>
        <button v-if="!clean" type="button" @click="emit('exit')">返回</button>
      </div>
      <div class="lead">
        <h2>{{ clean ? title : '选择转播桌次' }}</h2>
        <span>共 {{ matches.length }} 桌　·　进行中 {{ running }} 桌</span>
        <span v-if="!clean && error" role="alert">{{ error }}</span>
      </div>
      <div v-if="shown.length" class="desks">
        <component :is="clean?'div':'button'" v-for="m in shown" :key="m.id"
          :data-match-id="m.id" class="table-card" :class="{selected:!clean && m.id===directorTarget}"
          :disabled="!clean && (!available.has(m.id) || ended || !!error)" @click="select(m)">
          <div class="table-info">
            <b>第 {{ m.table }} 桌</b>
            <span :class="{running:m.status==='running' && !m.paused && !round?.paused}">{{ status(m) }}</span>
          </div>
          <div class="pair">
            <template v-for="(p,side) in players(m,clean)" :key="side">
              <i v-if="side">VS</i>
              <div class="player">
                <strong :title="p.name">{{ p.name }}</strong>
                <div v-if="p.rank" class="lineup">
                  <img v-if="p.masterId" :src="masterProfileUrl(p.masterId)" alt="" @error="($event.target as HTMLImageElement).hidden=true">
                  <div><span>{{ p.master }}</span><small>{{ p.rank }}</small></div>
                </div>
                <b v-if="p.record">{{ p.record }}</b>
              </div>
            </template>
          </div>
          <div v-if="!clean" class="choice">
            {{ m.id===directorTarget ? '当前选择' : !available.has(m.id) || ended ? '不可选' : m.status==='waiting' ? '提前备播' : '转播此桌' }}
          </div>
        </component>
      </div>
      <div v-else class="empty-schedule">{{ clean ? '暂无对阵' : title }}</div>
      <div class="foot">
        <span><template v-if="clean">已结束 {{ completed }} 桌</template><template v-else>{{ directorTarget?'已选桌优先，开局时自动接入':'未选桌时自动转播，胜率相同按桌号排序' }}</template></span>
        <template v-if="pages>1">
          <button v-if="!clean" type="button" :disabled="page===0" @click="page--">上一页</button>
          <b>{{ page+1 }} / {{ pages }}</b>
          <button v-if="!clean" type="button" :disabled="page===pages-1" @click="page++">下一页</button>
        </template>
      </div>
    </div>
  </div>
</template>

<style scoped>
.director-tables{width:100%;height:100%;min-height:0;container-type:size;background:radial-gradient(ellipse at 0 45%,#123237,transparent 56%),radial-gradient(ellipse at 100% 60%,#33171d,transparent 58%),#0a0d10;color:#f6f2e7;line-height:1.3}
.director-tables *{box-sizing:border-box;min-width:0}
.schedule{height:100%;display:grid;grid-template-rows:10% 13% minmax(0,1fr) 9%;padding:0 3cqw;font-size:min(1.32cqw,2.6cqh);font-variant-numeric:tabular-nums;overflow:hidden}
.bar,.lead,.foot,.table-info,.pair{display:flex;align-items:center;gap:1.15cqw}
.bar,.foot{color:#c6c9ca}
.bar{border-bottom:1px solid #d6c6a844}
.bar img{height:56%}
.bar strong,.lead h2,.foot>span{margin:0 auto 0 0}
.bar strong{font-size:1.3em;color:#f1ede3}
.bar span{font-size:1.1em}
.lead h2{font-size:1.48em;color:#eccb83;letter-spacing:.08em}
.lead [role="alert"]{color:#ffa095}
.schedule button{font:inherit;line-height:inherit;color:inherit;cursor:pointer;background:#172024;padding:.32em .85em;border:1px solid #647270;border-radius:2px;min-height:0}
.schedule button:disabled{opacity:.78;cursor:default}
.desks{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));grid-template-rows:repeat(3,minmax(0,1fr));gap:1.35cqh 1cqw}
.schedule .table-card{position:relative;display:flex;flex-direction:column;align-items:stretch;justify-content:space-between;border:1px solid #ffffff2b;background:linear-gradient(110deg,#18252b,#101417 50%,#24171b);padding:.78cqh 1.05cqw;overflow:hidden;box-shadow:0 .2cqw .8cqw #0003}
.schedule .selected,.schedule button:enabled:hover,.schedule button:focus-visible{outline:1px solid #dbb773;outline-offset:-1px;border-color:#dbb773}
.table-info{color:#d9c49b;justify-content:space-between}
.table-info span{color:#b4bdbb;font-size:.92em}
.table-info .running{color:#8ce1b1}
.pair{justify-content:space-between;gap:.7cqw;flex:1}
.player{flex:1;text-align:left;display:grid;gap:.38cqh}
.player:last-child{text-align:right}
.player strong{color:#89dce0;font-size:1.09em}
.player:last-child strong{color:#ffa2a2}
.player b{font-size:.89em;font-variant-numeric:tabular-nums}
.lineup{display:flex;gap:.52cqw;align-items:center}
.player:last-child .lineup{flex-direction:row-reverse}
.lineup img{width:5.3cqh;height:5.3cqh;border:1px solid #fff3;border-radius:8%;object-fit:cover}
.lineup span,.lineup small{display:block;overflow:hidden;white-space:nowrap;text-overflow:ellipsis;font-size:.87em}
.lineup small{color:#e4c887;font-size:.8em}
.clean .player{gap:.85cqh}
.clean .lineup img{width:6.2cqh;height:6.2cqh}
.pair strong,.bar strong{overflow:hidden;white-space:nowrap;text-overflow:ellipsis}
.pair i{font-size:.8em;color:#a99980}
.choice{position:absolute;top:.79cqh;left:50%;transform:translateX(-50%);text-align:center;font-size:.87em;color:#dcbf83}
.empty-schedule{display:grid;place-items:center;font-size:1.7em}
.clean .table-card{padding-block:1.25cqh .85cqh}
.clean .foot{justify-content:flex-end}
.foot{font-size:.96em}
</style>
