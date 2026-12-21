<script setup lang="ts">
import { rankingVoice } from './useDirectorAudio'
import { inject, computed, onBeforeUnmount, shallowRef, ref, watch } from 'vue'
import { audioPreferences } from '../audioPreferences'
import { masterProfileUrl, siteBrandIconUrl } from '../specialAssets'
import { useRankingsPages, type RankingPage } from './useDirectorRankingsFeed'

const props = defineProps<{ label: string; delay: number; seconds: number }>()
const emit = defineEmits<{ complete: [] }>()
const read = useRankingsPages()
const pages = shallowRef<RankingPage[]>([])
const index = ref(0)
const page = computed<RankingPage | undefined>(() => pages.value[index.value])
const score = (value: string) => value.replace(/^七曜值\s*/, '')
const pad = (n: number) => String(n).padStart(2, '0')
const rate = (n: number) => n.toFixed(1) + '%'
const portrait = (id?: string | null) => masterProfileUrl(id || undefined, siteBrandIconUrl)
function fallback(event: Event) {
  const img = event.target as HTMLImageElement
  if (img.getAttribute('src') !== siteBrandIconUrl) img.src = siteBrandIconUrl
}

// Freeze a rotation to avoid a player changing position mid-shot. A higher
// configured delay invalidates even an already selected page immediately.
const pageMs = 7500
let timer = 0
function start() {
  window.clearTimeout(timer)
  const limit = props.seconds ? Math.max(1, Math.floor(props.seconds * 1000 / pageMs)) : 5
  pages.value = read(props.delay).slice(0, limit)
  index.value = 0
  if (page.value) timer = window.setTimeout(next, pageMs)
  else {
    const deadline = performance.now() + 5000
    function wait() {
      if (read(props.delay).length) start()
      else if (performance.now() >= deadline) next()
      else timer = window.setTimeout(wait, 250)
    }
    timer = window.setTimeout(wait, 250)
  }
}
function next() {
  if (index.value + 1 < pages.value.length) {
    index.value++
    timer = window.setTimeout(next, pageMs)
  } else {
    emit('complete')
    start()
  }
}
watch(() => props.delay, start, { immediate: true, flush: 'sync' })
const narrate=inject(rankingVoice,undefined)
watch(page, value=>narrate?.(value), { immediate:true, flush:'post' })
onBeforeUnmount(() => window.clearTimeout(timer))
</script>

<template>
  <section class="director-rankings" :class="{ still: audioPreferences.animation === 'off' }"
    :data-program="page?.kind || 'brand'">
    <div class="halo" aria-hidden="true"></div>
    <div v-if="!page" class="brand">
      <img :src="siteBrandIconUrl" alt="" />
      <strong>十二军团</strong>
      <span>{{ label }}</span>
    </div>
    <template v-else>
      <header>
        <div class="lockup"><img :src="siteBrandIconUrl" alt="" />十二军团<span>{{ label }}</span></div>
        <div class="scope">{{ page.season }}</div>
      </header>
      <Transition name="rank">
        <div :key="page.kind" class="program">
          <h2>{{ page.title }}</h2>
          <template v-if="page.kind === 'players'">
            <div class="podium" :class="{ sparse: page.rows.length <= 3 }">
              <article v-for="(p,i) in page.rows.slice(0,3)" :key="p.rank"
                class="entry" :class="{ champion: i === 0, silver: i === 1, bronze: i === 2 }" :style="{ '--i':i }">
                <img :src="portrait(p.favoriteMasterId)" :alt="p.favoriteMasterName || ''" @error="fallback"/>
                <div class="player">
                  <div class="score"><b>{{ pad(p.rank) }}</b><strong>{{ p.username }}</strong></div>
                  <small>{{ p.tier }}　{{ p.wins }} 胜 {{ p.losses }} 负</small>
                  <div class="points">七曜值 <b>{{ score(p.displayValue) }}</b></div>
                </div>
              </article>
            </div>
            <div v-if="page.rows.length > 3" class="others">
              <div v-for="(p,i) in page.rows.slice(3)" :key="p.rank" class="entry" :style="{ '--i': i+3 }">
                <b>{{ pad(p.rank) }}</b>
                <img :src="portrait(p.favoriteMasterId)" :alt="p.favoriteMasterName || ''" @error="fallback"/>
                <strong>{{ p.username }}</strong>
                <span>{{ p.tier }}</span>
                <small>{{ p.wins }} 胜 {{ p.losses }} 负</small>
                <b>{{ score(p.displayValue) }}</b>
              </div>
            </div>
          </template>
          <div v-else-if="page.kind === 'wins' || page.kind === 'usage'" class="leaders">
            <article v-for="(m,i) in page.rows" :key="m.masterId" class="entry" :style="{ '--i':i }">
              <div class="position">{{ pad(i+1) }}</div>
              <img :src="portrait(m.masterId)" :alt="m.masterName" @error="fallback"/>
              <strong>{{ m.masterName }}</strong>
              <b :class="{ few: page.kind === 'wins' && m.games < 30 }">{{ rate(m.rate) }}</b>
              <div class="meter"><i :style="{ width: rate(m.rate) }"></i></div>
              <small>{{ m.games }} 场</small>
            </article>
          </div>
          <div v-else-if="page.kind === 'matchups'" class="pairs">
            <div v-for="(m,i) in page.rows" :key="m.masterId+'-'+m.opponentMasterId" class="entry" :style="{ '--i': i }">
              <img :src="portrait(m.masterId)" alt="" @error="fallback"/>
              <strong>{{ m.left }}</strong>
              <div class="split" :class="{ few: m.games < 30 }">
                <b>{{ rate(m.winRate) }}</b>
                <span>{{ m.games }} 场</span>
                <b>{{ rate(100-m.winRate) }}</b>
                <div class="meter"><i :style="{ width: rate(m.winRate) }"></i></div>
              </div>
              <strong>{{ m.right }}</strong>
              <img :src="portrait(m.opponentMasterId)" alt="" @error="fallback"/>
            </div>
          </div>
          <div v-else class="honors">
            <div v-for="(h,i) in page.rows" :key="h.title" class="entry" :style="{ '--i': i }">
              <img :src="portrait(h.masterId)" alt="" @error="fallback"/>
              <b>{{ h.title }}</b>
              <strong v-for="w in h.winners.slice(0,3)" :key="w.username">{{ w.username }}</strong>
              <span v-if="h.winners.length>3">等 {{ h.winners.length }} 位</span>
            </div>
          </div>
        </div>
      </Transition>
      <footer>
        <span>{{ page.kind === 'honors' ? '已结算赛季' : '全服　·　本赛季' }}</span>
        <span v-if="page.kind === 'matchups' || page.kind === 'wins'">浅色胜率表示少于 30 场</span>
        <div><i v-for="(p,i) in pages" :key="p.kind" :class="{ lit: index === i }"></i></div>
        <b>{{ pad(index+1) }} ／ {{ pad(pages.length) }}</b>
      </footer>
    </template>
  </section>
</template>
<style scoped>
.director-rankings {
  position:relative;width:100%;height:100%;min-height:0;overflow:hidden;isolation:isolate;
  container-type:size;color:#faf4e7;font-variant-numeric:tabular-nums;
  background:radial-gradient(ellipse at 4% 70%,#14404899,transparent 54%),
    radial-gradient(ellipse at 98% 46%,#51252977,transparent 50%),#090e12;
  --gold:#f1cf85;--cool:#6ad4d9;--warm:#ff9094;--dim:#b4bfbe;
}
.director-rankings *{box-sizing:border-box;line-height:1.25}
.director-rankings::before,.director-rankings::after {
  content:'';position:absolute;inset:0;pointer-events:none;
  background:repeating-linear-gradient(120deg,#b4e1df08 0 1px,transparent 1px 1.3cqw);
  mask-image:linear-gradient(90deg,#000,transparent 35%,transparent 65%,#000)
}
.director-rankings::after {
  inset:auto 0 0;height:.28cqw;background:linear-gradient(90deg,var(--cool),var(--gold),var(--warm));mask-image:none
}
.halo {
  position:absolute;width:74cqw;height:74cqw;left:13%;top:calc(50% - 37cqw);border-radius:50%;z-index:-1;
  border:1px solid #dec48827;box-shadow:inset 0 0 0 .64cqw #090e12,inset 0 0 0 .74cqw #d5b77826;
  background:repeating-conic-gradient(#e8c87a40 0 .35deg, transparent .35deg 4deg);
  mask-image:radial-gradient(circle,transparent 62%,black 62.1%);animation:orbit 150s linear infinite;
}
.brand{position:absolute;inset:0;display:grid;place-content:center;justify-items:center;gap:1.3cqw}
.brand img{width:11cqw;filter:drop-shadow(0 0 1.8cqw #d3ae6b60)}
.brand strong{font-size:4.5cqw;letter-spacing:.25em;padding-left:.25em}
.brand span{font-size:2.2cqw;letter-spacing:.16em;color:var(--gold)}
header,footer{position:absolute;left:4.5%;right:4.5%;display:flex;align-items:center;gap:1.6cqw;font-weight:700}
header{top:0;height:12%;border-bottom:1px solid #d1b78244}
.lockup{display:flex;align-items:center;gap:.85cqw;font-size:1.9cqw}
.lockup img{width:3.35cqw}
.lockup span{margin-left:.4cqw;padding-left:1.1cqw;border-left:1px solid #ddc19080;color:var(--gold);font-size:1.5cqw}
.scope{margin-left:auto;max-width:54%;font-size:1.58cqw;color:#ead9b7}
.program{position:absolute;inset:12% 4.5% 10%;display:flex;flex-direction:column}
h2{height:21%;margin:0;display:flex;align-items:center;justify-content:center;gap:1.75cqw;
  font-size:3.4cqw;font-weight:850;letter-spacing:.17em;text-shadow:0 .2cqw 1cqw #0008}
h2::before,h2::after{content:'';width:12cqw;height:.11cqw;background:linear-gradient(90deg,transparent,var(--gold))}
h2::after{transform:scaleX(-1)}
.entry{min-width:0;background:linear-gradient(112deg,#172630f7,#101619f7 75%);border:1px solid #8cabaf47;
  animation:rise .42s cubic-bezier(.16,.68,.32,1) calc(var(--i)*80ms) both}
.entry img{object-fit:cover;aspect-ratio:1;border:1px solid #e2ce9770}
.entry small,.entry span{color:var(--dim);font-size:1.32cqw}
.entry b{color:var(--gold)}
.entry strong,.entry b,.entry small,.entry span,.scope{overflow:hidden;text-overflow:ellipsis;white-space:nowrap;min-width:0}
.podium{display:flex;align-items:center;justify-content:center;gap:1.25%;height:32%}
.podium article{--metal:var(--gold);width:32.5%;height:89%;display:flex;gap:1.05cqw;align-items:center;
  padding:1.12cqw;box-shadow:0 1cqw 2cqw #0004;border-top:.22cqw solid var(--metal)}
.podium .silver{order:-1;--metal:#c9dbea}
.podium .bronze{--metal:#eda778}
.podium .champion{
  height:100%;border-color:#dbb45f99;border-top-color:var(--metal);
  background:linear-gradient(124deg,#52422a,#24211b 57%,#16191c);box-shadow:0 0 3cqw #e1b15420
}
.podium img{width:35%;border-color:var(--metal)}
.player{flex:1;min-width:0;display:grid;grid-template-columns:minmax(0,1fr);gap:.58cqw}
.score,.points{display:flex;align-items:center;gap:.62cqw;font-size:1.33cqw}
.score b{color:var(--metal);font-size:1.9cqw;flex-shrink:0}
.score strong{font-size:1.74cqw}
.points{color:var(--dim);font-weight:650}
.points b{color:var(--metal);font-size:2.2cqw;animation:roll .52s ease-out both}
.podium.sparse{height:73%}
.podium.sparse article{flex-direction:column;justify-content:center;width:28%;padding:1.25cqw}
.podium.sparse img{width:12.8cqw}
.sparse .player{width:100%;flex:initial;text-align:center}
.sparse .score,.sparse .points{justify-content:center}
.others{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));grid-auto-rows:20.8%;align-content:center;
  gap:3% 1.5%;height:47%;padding-top:1%}
.others .entry{display:grid;align-items:center;grid-template-columns:6% 9% 31% 14% 22% 18%;
  padding:0 .9cqw;font-size:1.48cqw;border-left:.2cqw solid #578487}
.others img{width:2.74cqw}
.others b:last-child{text-align:right}
.others .entry:last-child:nth-child(odd){grid-column:1 / -1;width:49.25%;justify-self:center}
.leaders{display:flex;align-items:center;justify-content:center;gap:1.2%;height:75%}
.leaders article{position:relative;display:flex;flex-direction:column;align-items:center;justify-content:center;
  width:19%;height:95%;gap:.72cqw;border-bottom:.23cqw solid #618a91}
.leaders article:first-child{border-color:var(--gold);background:linear-gradient(154deg,#443727,#151b1d 74%)}
.leaders img{width:71%;border-radius:50%;box-shadow:0 0 0 .26cqw #111b21,0 0 0 .35cqw #bd9b5e80}
.position{position:absolute;top:0;left:0;font-size:1.7cqw;color:var(--gold);background:#202a2e;padding:.3cqw 1cqw;font-weight:850}
.leaders strong{max-width:94%;font-size:1.96cqw}
.leaders b{font-size:2.87cqw}
.meter{width:80%;height:.6cqw;background:#0c1013;overflow:hidden;transform:skewX(-18deg)}
.meter i{display:block;height:100%;background:var(--gold);transform-origin:left;animation:fill .7s ease-out calc(var(--i)*80ms) both}
.pairs,.honors{display:flex;flex-direction:column;align-items:center;justify-content:center;height:75%;gap:2.5%}
.pairs .entry{width:96%;height:22%;display:grid;align-items:center;padding:0 1.4cqw;
  grid-template-columns:9% 18% 46% 18% 9%;font-size:1.92cqw; background:linear-gradient(95deg,#18363d,#101619 50%,#392126)}
.pairs img{width:5.8cqw}
.pairs img:last-child{justify-self:end}
.pairs strong:nth-of-type(2){text-align:right}
.split{display:grid;align-items:center;grid-template-columns:1fr auto 1fr;gap:.5cqw;padding:0 1.4cqw}
.split b{color:var(--cool);font-size:2.15cqw}
.split b:last-of-type{text-align:right;color:var(--warm)}
.split .meter{width:100%;grid-column:1 / -1;background:var(--warm)}
.split i{background:var(--cool)}
.few{opacity:.74;filter:saturate(.3)}
.honors .entry{display:flex;align-items:center;gap:2.4cqw;width:90%;height:17.5%;padding:0 1.6cqw;font-size:1.9cqw}
.honors b{width:27%;flex-shrink:0}
.honors img{width:4.65cqw}
footer{bottom:0;height:10%;border-top:1px solid #d1b78244;color:var(--dim);font-size:1.34cqw}
footer div{margin-left:auto;display:flex;gap:.32cqw}
footer i{width:2.4cqw;height:.3cqw;background:#ffffff2d;transform:skewX(-22deg)}
footer .lit{background:var(--gold)}
footer b{color:var(--gold)}
.rank-enter-active,.rank-leave-active{transition:opacity .32s ease,transform .32s ease}
.rank-enter-from{opacity:0;transform:translateX(2%)}
.rank-leave-to{opacity:0;transform:translateX(-2%)}
@keyframes rise{from{opacity:0;transform:translateY(1cqw)}}
@keyframes roll{from{opacity:0;transform:translateY(.75em)}}
@keyframes orbit{to{transform:rotate(360deg)}}
@keyframes fill{from{transform:scaleX(0)}}
.still *{animation:none!important;transition:none!important}
@media (prefers-reduced-motion:reduce){.director-rankings *{animation:none!important;transition:none!important}}
</style>
