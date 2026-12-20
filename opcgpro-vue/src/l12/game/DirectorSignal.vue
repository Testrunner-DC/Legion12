<script setup lang="ts">
import { computed } from 'vue'
import type { Duel } from './useDirectorStory'

const props=defineProps<{ duel?:Duel; category:string; message:string; clean:boolean; tone?:string; side?:number }>()
const sides=computed(()=>props.duel?.side===1?[props.duel.defender,props.duel.attacker]:[props.duel?.attacker,props.duel?.defender])
const caption=computed(()=>props.duel && !props.clean && ['进攻','进攻宣言','贯穿'].includes(props.category)
  ? props.duel.attacker+' → '+props.duel.defender : props.message)
</script>

<template>
  <div class="log" :class="{clean,reverse:duel?.side===1}" :data-tone="tone" :data-side="side" data-l12-zone="resolving">
    <div v-if="duel && clean" class="matchup">
      <strong>{{ sides[0] }}</strong>
      <i></i><em>{{ duel.side===1?'←':'→' }}</em><i></i>
      <strong>{{ sides[1] }}</strong>
    </div>
    <Transition name="beat" mode="out-in">
      <div :key="category+caption" class="caption" :class="{long:caption.length>20}">
        <span>{{ category }}</span><div>{{ caption }}</div>
      </div>
    </Transition>
  </div>
</template>

<style scoped>
.log{--accent:#e9c778;position:relative;height:2.75cqw;display:flex;flex-direction:column;justify-content:center;align-items:center;overflow:hidden;
  border-top:var(--rule);background:#0c0f10;font-size:1.22cqw;line-height:1.3;font-weight:700}
.log.clean{height:5.7cqw;gap:.32cqw;font-size:1.46cqw}
.log[data-tone]{background:radial-gradient(ellipse at bottom,color-mix(in srgb,var(--accent) 13%,transparent),transparent 72%),#0c1013;border-color:color-mix(in srgb,var(--accent) 65%,transparent)}
.log[data-tone=critical],.log[data-tone=defeat]{--accent:#ffa393}
.log[data-tone=counter]{--accent:#94dedd}
.log[data-tone=storm]{--accent:var(--omen,#cc96e2)}
.log[data-side="0"]{box-shadow:inset .26cqw 0 var(--blue)}
.log[data-side="1"]{box-shadow:inset -.26cqw 0 var(--red)}
.caption{display:flex;align-items:center;justify-content:center;gap:1cqw;max-width:100%;padding:0 1cqw}
.caption span{flex:none;padding:.16cqw .65cqw;color:var(--accent);border:1px solid color-mix(in srgb,var(--accent) 70%,transparent);font-size:1.12cqw}
.caption div{min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.caption.long div{font-size:1.1cqw}
.clean .caption.long div{font-size:1.23cqw}
.clean:not(:has(.matchup)) .caption div{display:-webkit-box;-webkit-line-clamp:2;-webkit-box-orient:vertical;white-space:normal;overflow-wrap:anywhere}
.matchup{display:grid;width:94%;grid-template-columns:minmax(0,1fr) 6cqw 2.4cqw 6cqw minmax(0,1fr);align-items:center;gap:.55cqw;font-size:1.26cqw}
.matchup strong{color:var(--blue);text-align:right;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.matchup strong:last-child{color:var(--red);text-align:left}
.matchup em{font-style:normal;line-height:1;font-size:1.8cqw;text-align:center;color:var(--accent)}
.matchup i{height:.12cqw;background:linear-gradient(90deg,transparent,var(--blue))}
.matchup i:last-of-type{background:linear-gradient(90deg,var(--red),transparent)}
.beat-enter-active,.beat-leave-active{transition:opacity calc(var(--slide)*.4),translate calc(var(--slide)*.4)}
.beat-enter-from{opacity:0;translate:0 .55cqw}
.beat-leave-to{opacity:0;translate:0 -.4cqw}
@media(prefers-reduced-motion:no-preference){
  .matchup{animation:meet var(--slide) ease-out both}
  .log[data-tone] .caption::before{content:"";position:absolute;inset:0;pointer-events:none;height:.12cqw;background:linear-gradient(90deg,transparent 33%,var(--accent),transparent 67%) 0 0/300% 100%;animation:trace calc(var(--slide)*2.4) ease-out both}
  .reverse .caption::before{animation-direction:reverse}
}
@keyframes meet{from{opacity:0;letter-spacing:.14cqw}}
@keyframes trace{from{background-position:100% 0}to{background-position:0 0}}
@media(prefers-reduced-motion:reduce){.caption{transition:none}}
</style>
