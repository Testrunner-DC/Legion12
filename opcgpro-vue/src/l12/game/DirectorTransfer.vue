<script setup lang="ts">
import { directorLength } from './directorLength'
import { computed } from 'vue'
import type { Transfer } from './useDirectorTransfers'
import CardImage from '../CardImage.vue'

const props=defineProps<{ shot:Transfer }>()
const titles={hand:'弃置手牌',library:'从牌库弃置',mill:'弃置牌库顶',recover:'从墓地回收',response:'手牌效果',spent:'战术结算'}
const featured=computed(()=>['response','spent'].includes(props.shot.kind))
const spread=computed(()=>{
  const n=props.shot.cards.length
  const width=featured.value?18.2:n===1?13.8:n===2?11.4:10.8
  const step=Math.min(width+.4,(19.05-width)/Math.max(1,n-1))
  return props.shot.cards.map((card,i)=>({card,css:{
    '--order':i, '--step':directorLength((i-(n-1)/2)*step), width:directorLength(width)
  }}))
})
</script>
<template>
  <section class="transfer" :data-kind="shot.kind" :class="{right:shot.side,hostile:shot.hostile,short:shot.short,featured}">
    <div class="line">
      <strong>{{ shot.hostile && shot.kind==='hand' ? '被迫弃置手牌' : titles[shot.kind] }}</strong>
      <b v-if="shot.count>1">× {{ shot.count }}</b>
      <span v-else-if="shot.kind==='response'">抵挡进攻</span>
      <span v-else-if="shot.reason">{{ shot.reason }}</span>
    </div>
    <div class="fan">
      <div v-for="({card,css},i) in spread" :key="i" class="leaf" :style="css">
        <div class="flip" :class="{hidden:!card}">
          <img class="back" src="/assets/l12/card-back-official-v3.webp" alt="卡背">
          <CardImage v-if="card" :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="board" eager />
        </div>
      </div>
    </div>
    <div class="foot">
      <strong v-if="shot.count===1">{{ shot.cards[0]?.name || '未公开' }}</strong>
      <strong v-else>{{ shot.count>5?'显示前 5 张':'共 '+shot.count+' 张' }}</strong>
      <b v-if="shot.outcome" class="result">{{ shot.outcome }}</b>
      <b v-else>{{ shot.kind==='recover'?'加入手牌':shot.kind==='response'?'弃置手牌发动':'置入墓地' }}</b>
    </div>
  </section>
</template>
<style scoped>
.transfer{--edge:-112%;--lift:18%;--beat:130ms;position:absolute;inset:0;z-index:7;display:flex;flex-direction:column;justify-content:center;
  padding:0 1cqw;overflow:hidden;box-sizing:border-box;background:linear-gradient(180deg,#090f12,#0c1417 40%,#0c1317 64%,#080e12);
  box-shadow:inset 0 .18cqw var(--c);color:#f8efdf;pointer-events:none}
.right{--edge:112%}
.short{--beat:72ms}
[data-kind=mill],[data-kind=library]{--lift:-33%}
.line,.foot{display:flex;align-items:center;gap:.5cqw;font-size:1.22cqw;padding:.7cqw 0}
.line{border-bottom:var(--rule);color:var(--c)}
.foot{border-top:var(--rule)}
.line b,.line span,.foot b{margin-left:auto;color:var(--gold);font-size:1.09cqw}
.right .line,.right .foot{flex-direction:row-reverse}
.right .line b,.right .line span,.right .foot b{margin-left:0;margin-right:auto}
.line strong,.foot b{white-space:nowrap;flex:none}
.foot strong,.line span{white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.fan{display:grid;place-items:center;height:22cqw;position:relative}
.featured .fan{height:27.2cqw}
@supports not (translate:1px) {
  .fan .leaf { margin-left:var(--step) }
}
.leaf{position:absolute;aspect-ratio:5/7;translate:var(--step) 0;perspective:62cqw;filter:drop-shadow(-.24cqw .25cqw .42cqw #000b)}
.flip,.back,.leaf :deep(.l12-card-image){width:100%;height:100%}
.flip{position:relative;transform-style:preserve-3d}
.leaf :deep(.l12-card-image),.back{position:absolute;inset:0;backface-visibility:hidden;border-radius:.4cqw}
.flip:not(.hidden) .back{transform:rotateY(180deg)}
.hostile .line{color:#ff8379}
@media(prefers-reduced-motion:no-preference){
  .transfer-enter-active{animation:arrive .34s cubic-bezier(.2,.85,.25,1) both}
  .transfer-enter-active[data-kind=recover]{animation-name:rise}
  .transfer-enter-active[data-kind=spent]{animation:none}
  .transfer:not([data-kind=spent]) .leaf{animation:deal .32s ease-out calc(var(--order)*var(--beat)) both}
  .transfer:not([data-kind=spent],[data-kind=recover]) .flip:not(.hidden){animation:turn .32s ease-in-out calc(130ms + var(--order)*var(--beat)) both}
  .hostile .fan{animation:impact .5s .28s ease-out}
  .result{animation:confirm .35s ease-out}
  .transfer-leave-active{animation:sink .36s ease-in both}
  .transfer-leave-active[data-kind=recover]{animation:arrive .34s ease-in reverse both}
}
@keyframes arrive{from{transform:translateX(var(--edge));opacity:.1}}
@keyframes rise{from{transform:translateY(102%)}}
@keyframes deal{from{transform:translateY(var(--lift));opacity:0}}
@keyframes turn{from{transform:rotateY(180deg)}to{transform:rotateY(0)}}
@keyframes sink{0%{transform:translateY(0)}35%{filter:saturate(.35)}100%{transform:translateY(104%);opacity:.16;filter:saturate(.15)}}
@keyframes impact{20%{box-shadow:inset 0 0 4cqw #de413457;transform:translateX(.16cqw)}}
@keyframes confirm{from{transform:translateY(.45cqw);opacity:0}}
</style>
