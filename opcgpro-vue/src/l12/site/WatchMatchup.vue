<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref } from 'vue'
import { masterProfileUrl } from '@/l12/specialAssets'
import type { WatchGame } from '@/l12/net'

import { battleScene } from '@/l12/battleScene'
import { getFactionPresentation } from '@/l12/factionPresentation'

const props = defineProps<{ game: WatchGame; catalogById?: ReadonlyMap<string, { faction?: string }> }>()
function publicBackdrop(id: string) {
  const faction = props.catalogById?.get(id)?.faction
  return { '--scene': battleScene(faction), '--tint': getFactionPresentation(faction).color }
}
const pair = ref<HTMLElement>()
const clipped = ref(false)
const expanded = ref(false)
let observer: ResizeObserver | undefined

onMounted(() => {
  observer = new ResizeObserver(() => {
    if (!expanded.value && pair.value) {
      clipped.value = Array.from(pair.value.querySelectorAll('b')).some(el => el.scrollWidth > el.clientWidth)
    }
  })
  if (pair.value) observer.observe(pair.value)
})
onBeforeUnmount(() => observer?.disconnect())
</script>

<template>
  <div ref="pair" class="matchup" :class="{ expanded }">
    <div v-for="(player, index) in game.players" :key="index" class="contestant" :style="publicBackdrop(player.masterId)" :class="{ away: index === 1 }">
      <img class="profile" :src="masterProfileUrl(player.masterId)" alt="" decoding="async" />
      <component :is="clipped ? 'button' : 'div'" class="identity" :aria-expanded="clipped ? expanded : undefined"
        :title="player.name" @click="clipped && (expanded = !expanded)">
        <b dir="auto">{{ player.name }}</b>
        <small :title="player.masterName">{{ player.masterName }}</small>
      </component>
    </div>
    <i class="versus" aria-hidden="true">VS</i>
  </div>
</template>

<style scoped>
.matchup{--photo:82px;display:grid;min-width:0;grid-template-columns:repeat(2,minmax(0,1fr));position:relative;gap:3px;isolation:isolate}
.contestant{background:linear-gradient(100deg,#223d49,#121f29);display:flex;align-items:center;min-width:0;gap:14px;padding-right:27px;clip-path:polygon(0 0,100% 0,95% 100%,0 100%)}
.contestant.away{background:linear-gradient(90deg,#211c24,#3b2634);flex-direction:row-reverse;text-align:right;clip-path:polygon(5% 0,100% 0,100% 100%,0 100%);padding:0 0 0 27px}
.contestant .profile{display:block;flex:none;height:var(--photo);width:var(--photo);aspect-ratio:1;object-fit:contain;object-position:center;mask-image:linear-gradient(90deg,black 78%,transparent 100%)}
.contestant.away .profile{mask-image:linear-gradient(270deg,black 78%,transparent 100%)}
.identity{display:grid;grid-template-columns:minmax(0,1fr);min-width:0;gap:3px;line-height:1.4}
.identity b,.identity small{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.identity b{font-size:16px;color:#f5f3ea;letter-spacing:.02em}
.identity small{font-size:12px;color:#a8b8c2}
.away .identity small{color:#bfadb9}
.matchup .versus{pointer-events:none}
@media(max-height:825px) and (min-width:761px){
 .matchup{--photo:71px}
}
@media(max-width:1110px){
 .identity b{font-size:15px}
.contestant{gap:9px}
 .matchup{--photo:68px}
}
@media(min-width:711px) and (max-width:940px){
 .matchup{--photo:58px}
.contestant{gap:7px}
.identity b{font-size:14px}
}
@media(max-width:710px){
 .matchup{--photo:clamp(41px,12.8vw,62px);grid-column:1/-1;gap:2px}
 .contestant{gap:5px;padding-right:17px}
 .contestant.away{padding-left:17px}
 .identity{gap:1px}
.identity b{font-size:13px}
.identity small{font-size:11px}
 .matchup .versus{font-size:10px}
.matchup .versus:before{width:18px;height:18px}
}
@media(max-width:359px){.identity b{font-size:12px}}
@media(max-height:560px) and (min-width:711px){
 .matchup{--photo:48px}
 .identity{gap:0}
.identity b{font-size:13px}
.identity small{font-size:11px}
}
.versus{position:absolute;inset:50% auto auto 50%;transform:translate(-50%,-50%);color:#edc870;font:italic 700 14px Georgia,serif}
.versus:before{content:'';position:absolute;z-index:-1;top:50%;left:50%;width:28px;height:28px;border:1px solid #806839;background:#101821;transform:translate(-50%,-50%) rotate(45deg)}
button.identity{align-content:center;min-height:40px;margin:0;padding:0;border:0;background:none;cursor:pointer;font:inherit;line-height:1.4;text-align:inherit}
button.identity:focus-visible{outline:1px solid #eaca7d}
.expanded .identity b{white-space:normal;overflow-wrap:anywhere}
@media(max-width:375px){.matchup:not(.expanded) .identity small{font-size:10px}}
</style>
