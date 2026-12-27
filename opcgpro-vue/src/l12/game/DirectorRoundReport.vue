<script setup lang="ts">
import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { directorTournament as event } from './directorMode'
import { siteBrandIconUrl } from '../specialAssets'
import { tournamentResultText } from '../tournamentLabels'
import type { TournamentMatch } from '../platform'

const round=computed(()=>event.value?.rounds.at(-1))
const reviewing=computed(()=>event.value?.progress?.rankingReview || event.value?.progress?.underReview)
const champion=computed(()=>event.value?.status==='completed' && !reviewing.value
  ? event.value.participants?.find(p=>p.finish?.stage==='final' && p.finish.finalRank===1)?.username
  : undefined)
const ranking=computed(()=>[...(round.value?.standings??[])].sort((a,b)=>a.rank-b.rank))
const matches=computed(()=>[...(round.value?.matches??[])].sort((a,b)=>a.table-b.table))
const bracket=computed(()=>round.value?.stage==='elimination')
const previous=computed(()=>new Map(event.value?.rounds.slice(0,-1).flatMap(r=>r.matches.map(m=>[m.id,m] as const))))
const page=ref(0)
const pages=computed(()=>Math.max(1,Math.ceil(Math.max(matches.value.length/(bracket.value?4:7),ranking.value.length/7))))
function result(m:TournamentMatch) {
  if(!m.result) return m.status==='running'?'进行中':'待确认'
  if(m.result==='player-a' || m.result==='player-b') return (m.result==='player-a'?m.playerAName:m.playerBName)+' 胜'
  return tournamentResultText(m.result)
}
function sources(m:TournamentMatch) {
  return (m.sourceMatchIds??[]).map(id=>previous.value.get(id)).filter((x):x is TournamentMatch=>!!x)
}
const range=<T,>(list:T[],size:number)=>{
  const start=(page.value%Math.max(1,Math.ceil(list.length/size)))*size
  return list.slice(start,start+size)
}
watch(()=>round.value?.id,()=>{page.value=0})
const timer=directorPulse(()=>{page.value=(page.value+1)%pages.value},7000)
onBeforeUnmount(()=>timer?.())
</script>
<template>
  <section v-if="round && event" class="report director-report">
    <header><img :src="siteBrandIconUrl" alt="">{{ event.name }}<span v-if="champion" class="champion">冠军　{{ champion }}</span><span v-else>第 {{ round.number }} 轮　·　{{ bracket?'淘汰赛':'轮次战报' }}</span></header>
    <main :class="{bracket}">
      <article v-if="!bracket">
        <h2>{{ event.status==='completed' && !reviewing ? '最终排名' : '本轮排名' }} <small>{{ reviewing?'待确认':'胜　负　平' }}</small></h2>
        <div v-for="s in range(ranking,7)" :key="s.accountId" class="standing">
          <b>{{ s.rank }}</b><span>{{ s.username }}</span><i>{{ s.wins }}</i><i>{{ s.losses }}</i><i>{{ s.draws }}</i>
        </div>
      </article>
      <article>
        <h2>{{ bracket?'晋级路线':'本轮赛果' }}<small v-if="bracket && reviewing">待确认</small></h2>
        <div v-for="m in range(matches,bracket?4:7)" :key="m.id" class="game">
          <aside v-if="bracket">
            <div v-for="prior in sources(m)" :key="prior.id">第 {{ prior.table }} 桌　{{ result(prior) }}</div>
            <div v-if="!sources(m).length">本轮配对</div>
          </aside>
          <b>第 {{ m.table }} 桌</b><span>{{ m.playerAName }}　<i>VS</i>　{{ m.playerBName||'轮空' }}</span>
          <strong>{{ result(m) }}</strong>
        </div>
      </article>
    </main>
    <footer>{{ event.status==='completed'?'赛事结束':'轮间休息' }}<span v-if="pages>1">{{ page+1 }} / {{ pages }}</span></footer>
  </section>
</template>
<style scoped>
.report{height:100%;container-type:size;display:grid;grid-template-rows:14% 76% 10%;background:radial-gradient(ellipse at 20% 0,#20333b,transparent 54%),#0c1115;color:#eeeae0}
header,footer,h2,.standing,.game{display:flex;align-items:center;gap:1cqw}
header,footer{padding:0 4cqw;font-size:2cqw;font-weight:700}
header .champion{font-size:2.25cqw;color:#ffdc8f;max-width:56%;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
header img{width:3.4cqw}
header span,footer span,small{margin-left:auto;color:#dcbf88;font-size:1.45cqw}
main{display:grid;grid-template-columns:4fr 6fr;gap:2cqw;padding:0 4cqw}
.bracket{grid-template-columns:1fr}
article{min-width:0;background:#121b22bf;border:1px solid #384348;padding:0 1.48cqw;overflow:hidden}
h2{height:10cqh;margin:0;color:#edce8b;font-size:1.9cqw}
.standing,.game{font-size:1.35cqw;height:8.9cqh;border-top:1px solid #ffffff19}
.standing span,.game span{flex:1}b{color:#90d7d4}strong{max-width:31%;color:#ecd29d}
.standing b,.standing i{min-width:2.2cqw;text-align:center}
i{font-style:normal;color:#c0cacd}
.game span,.standing span,.game strong,aside div{overflow:hidden;white-space:nowrap;text-overflow:ellipsis}
.bracket .game{height:15.5cqh;font-size:1.6cqw}
aside{width:31%;font-size:1.34cqw;position:relative;margin-right:2.4cqw;color:#ced2d1;border-right:1px solid #ad915f}
aside div{padding:.47cqw 0}
aside:after{content:'';position:absolute;left:100%;top:50%;width:2.5cqw;height:1px;background:#ad915f}
footer{font-size:1.32cqw;color:#98b2b8;letter-spacing:.2cqw}
</style>
