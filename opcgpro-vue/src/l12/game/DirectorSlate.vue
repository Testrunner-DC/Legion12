<script setup lang="ts">
import { computed } from 'vue'
import type { GameState } from '../types'
import { siteBrandIconUrl, masterProfileUrl, factionLogoUrls } from '../specialAssets'
import { audioPreferences } from '../audioPreferences'
import { directorRanked, directorTournament } from './directorMode'
import { tableScores, tableRecord } from './directorTableInfo'

const props=defineProps<{game:GameState; result:boolean; delayed?:boolean}>()
// Standings are refreshed live. Only the table metadata inside the delayed frame is safe here.
const event=computed(()=>!props.delayed && directorTournament.value?.id===props.game.tournamentId ? directorTournament.value : null)
const table=computed(()=>event.value?.rounds.flatMap(r=>r.matches).find(m=>m.id===props.game.tournamentMatchId))
const heading=computed(()=>props.game.directorTable?.name || event.value?.name || (directorRanked.value?'天梯排位':'十二军团'))
const duration=computed(()=>{
  const s=props.game.battleDurationSeconds
  return s==null?'':Math.floor(s/60)+':'+String(s%60).padStart(2,'0')
})
const winner=computed(()=>props.game.players.find(p=>p.playerIndex===props.game.winner))
const title=computed(()=>!props.result?'即将开赛':winner.value?winner.value.name+' 获胜':
  props.game.recentEvents?.some(e=>e.type==='game-draw')?'平局':'对局结束')
const badges=computed(()=>{
  const scores=tableScores(event.value)
  const m=table.value
  return props.game.players.map(p=>{
    const id=m?.playerAName===p.name && m.playerBName!==p.name ? m.playerAAccountId :
      m?.playerBName===p.name && m.playerAName!==p.name ? m.playerBAccountId : undefined
    if (id && event.value?.visibility==='public' && event.value.registrationVisibility==='public' &&
        (props.result ? m?.status==='completed' : m?.status!=='completed')) {
        const {rank,record}=tableRecord(scores.get(id))
        return rank+'　·　'+record
      }
    return directorRanked.value?props.game.playerBadges?.find(b=>b.playerIndex===p.playerIndex)?.tier:''
  })
})
const metrics=computed(()=>{
  const g=props.game
  const report=g.battleReport
  if (!report?.length) return [
    {label:'主宰血量',values:g.players.map(p=>p.master.hp)},
    {label:'场上军团',values:g.players.map(p=>p.field.flat().filter(Boolean).length)}
  ]
  return (['masterDamage','legionDamage','played'] as const).map((key,i)=>({
    label:['对主宰伤害','对军团伤害','出牌数'][i],
    values:g.players.map(p=>report.reduce((n,r)=>n+r.sides[p.playerIndex][key],0))
  }))
})
</script>
<template>
  <div class="slate" :class="{still:audioPreferences.animation==='off'}">
    <section class="arena" :class="{intro:!result}">
      <header v-if="result"><img :src="siteBrandIconUrl" alt=""><b>{{ heading }}</b>
        <span v-if="game.directorTable">第 {{ game.directorTable.round }} 轮　·　第 {{ game.directorTable.table }} 桌</span>
      </header>
      <div class="panorama">
        <article v-for="(p,i) in game.players" :key="i" :class="{winner:result && winner===p}">
          <div class="portrait">
            <img :src="masterProfileUrl(p.master.masterId,p.master.masterImageUrl)" :alt="p.master.masterName">
            <span v-if="result && winner===p">胜　者</span>
          </div>
          <h2>{{ p.name }}</h2>
          <div class="deity"><img :src="factionLogoUrls[p.faction]" alt="">{{ p.master.masterName }}</div>
          <small>{{ badges[i] }}</small>
        </article>
        <div class="middle">
          <div v-if="result" class="kicker">本局赛果</div>
          <h1>{{ title }}</h1>
          <template v-if="result">
            <p>第 {{ game.round }} 回合 <template v-if="duration">　·　{{ duration }}</template></p>
            <div class="metrics">
              <div v-for="m in metrics" :key="m.label"><b>{{ m.values[0] }}</b><span>{{ m.label }}</span><b>{{ m.values[1] }}</b></div>
            </div>
            <p class="reason">{{ game.winnerReason }}</p>
          </template>
          <template v-else>
            <p class="competition">{{ heading }}</p>
            <p v-if="game.directorTable" class="round">第 {{ game.directorTable.round }} 轮　·　第 {{ game.directorTable.table }} 桌</p>
            <div class="vs">VS</div>
          </template>
        </div>
      </div>
      <footer><i></i>十二军团<i></i></footer>
    </section>
  </div>
</template>
<style scoped>
.slate{position:fixed;inset:0;display:grid;place-items:center;background:#000;color:#fffbef;z-index:624;cursor:pointer}
.arena{width:min(100vw,177.77778dvh);aspect-ratio:16/9;container-type:size;display:grid;grid-template-rows:13% 77% 10%;overflow:hidden;background:radial-gradient(ellipse at 14% 36%,#245556,transparent 45%),radial-gradient(ellipse at 86% 36%,#532128,transparent 45%),#090e13}
.arena *{box-sizing:border-box}
.intro{grid-template-rows:90% 10%}
.intro .panorama{padding-top:3cqw}
.intro h1{font-size:4.1cqw;letter-spacing:.28cqw;line-height:1.22;margin:0 0 1.6cqw}
.competition{margin:0;font-size:1.95cqw;line-height:1.4;font-weight:700;color:#fff6df;overflow-wrap:anywhere;display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;overflow:hidden}
.round{margin:.5cqw 0 0;color:#cfbf9e;font-size:1.5cqw}
.intro .vs{font-size:6cqw;margin-top:2.6cqw;line-height:1.1}
header,footer,.deity,.kicker{display:flex;justify-content:center;align-items:center;gap:1cqw}
header{background:#0b1016bd;border-bottom:1px solid #b8985744;font-size:1.84cqw}
header img{width:3.25cqw}
header span{color:#d3c6a7;font-size:1.32cqw;margin-left:1cqw}
.panorama{display:grid;grid-template-columns:1fr 1.07fr 1fr;align-items:center;padding:0 4cqw;text-align:center}
article,.middle{min-width:0}
article{--tone:#87dedc;--in:-14cqw;animation:seat .56s ease-out both}
article:nth-child(2){--tone:#ff9b94;--in:14cqw;grid-column:3}
.portrait{position:relative;margin:auto;width:23.5cqw;aspect-ratio:1;overflow:hidden;border:1px solid var(--tone);box-shadow:0 1.5cqw 4cqw #0008}
.portrait img{width:100%;height:100%;object-fit:cover;animation:breathe 14s linear forwards}
.winner .portrait{border:2px solid #f3ce7c;box-shadow:0 0 3.6cqw #f4c56349}
.portrait span{position:absolute;inset:auto 0 0;background:#e0bc73;color:#211605;font-size:1.5cqw;padding:.35cqw;font-weight:900}
h1,h2,header b{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;max-width:56cqw}
h2{margin:1.5cqw 0 .36cqw;font-size:2.8cqw;color:var(--tone);line-height:1.25}
.deity{font-size:1.66cqw}.deity img{height:2.5cqw}
small{display:block;min-height:2cqw;margin-top:.62cqw;color:#dfcca4;font-size:1.35cqw}
.middle{grid-column:2;grid-row:1;padding:0 1.55cqw;animation:appear .52s ease-out both}
.kicker,footer{color:#dfbd7b;letter-spacing:.42cqw;font-size:1.24cqw;font-weight:700}
h1{font-size:3.12cqw;margin:1cqw 0;color:#ffdf9f}.vs{font-size:8cqw;letter-spacing:-.6cqw;font-weight:900;font-style:italic;color:#e7c27c}
p{font-size:1.45cqw;color:#ddd6c7}
.metrics{margin:2.5cqw 0;background:#080d1480;border-block:1px solid #ffffff36}
.metrics div{display:grid;grid-template-columns:1fr 1.45fr 1fr;align-items:center;padding:1cqw 0;font-size:1.32cqw}
.metrics b{font-size:1.8cqw;color:#87dedc}.metrics b:last-child{color:#ff9b94}
.reason{font-size:1.25cqw;overflow-wrap:anywhere;display:-webkit-box;-webkit-line-clamp:3;-webkit-box-orient:vertical;overflow:hidden}
footer i{height:1px;width:27cqw;background:linear-gradient(to right,transparent,#c9a960)}
footer i:last-child{transform:scaleX(-1)}
@keyframes seat{from{opacity:0;translate:var(--in) 0}}
@keyframes appear{from{opacity:0;translate:0 1cqw}}
@keyframes breathe{to{scale:1.065}}
.still *{animation:none}
@media(prefers-reduced-motion:reduce){.arena *{animation:none}}
</style>
