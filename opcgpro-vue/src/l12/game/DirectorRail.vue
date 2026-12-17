<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { PlayerView } from '../types'
import CardImage from '../CardImage.vue'
import type { Cue } from './useDirectorCues'

const props = defineProps<{
  player: PlayerView
  reverse: boolean
  open: boolean
  cut: Cue | null
}>()
const emit = defineEmits<{ close: []; dismiss: [] }>()
const pinned = ref('')
const cards = computed(() => props.player.hand ?? [])
const selected = computed(() => cards.value.find(card => card.instanceId === pinned.value && !card.hidden))
watch(() => props.open, () => { pinned.value = '' })
watch(selected, card => { if (!card) pinned.value = '' })

// Keep every face upright. Only the horizontal pitch shrinks as the hand grows.
const layout = computed(() => {
  const n = cards.value.length
  const rows = Math.min(3, Math.ceil(n / 2))
  const width = n === 1 ? 18.5 : n <= 4 ? 9.4 : 7.4
  const columns = Math.ceil(n / (rows || 1))
  return cards.value.map((card,i) => {
    const row = Math.floor(i / columns)
    const count = Math.min(columns, n - row * columns)
    const step = Math.min(width + .55, (19.75 - width) / Math.max(1,count - 1))
    const x = (i % columns - (count-1)/2) * step
    return {card, style: {
      width: width+'cqw', left: 'calc(50% + '+(x-width/2)+'cqw)',
      top: 'calc('+((row+.5)*100/rows)+'% - '+(width*.7)+'cqw)', '--i':Math.min(i,11),
    }}
  })
})
</script>

<template>
  <section v-if="open" class="overlay hand-panel" :class="{reverse}">
    <div class="caption">
      <b>手牌 · {{ player.handCount ?? cards.length }}</b>
      <button v-if="selected" @click="pinned=''">返回</button>
      <button aria-label="收起手牌" @click="emit('close')">×</button>
    </div>
    <button v-if="selected" class="large" @click="pinned=''">
      <CardImage :card-id="selected.cardId" :legacy-url="selected.imageUrl" :alt="selected.name" intent="board" eager />
    </button>
    <div v-else-if="cards.length" class="spread">
      <button v-for="{card,style} in layout" :key="card.instanceId" :style="style"
        :disabled="card.hidden || !card.cardId" @click="pinned=card.instanceId">
        <img v-if="card.hidden || !card.cardId" src="/assets/l12/card-back-official-v3.webp" alt="未公开">
        <CardImage v-else :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="board" eager />
      </button>
    </div>
    <div v-else class="no-cards">{{ player.handCount ? '手牌未公开' : '暂无手牌' }}</div>
  </section>
  <Transition v-else name="reveal">
    <section v-if="cut" :key="cut.sequence+cut.card.instanceId" class="overlay cut" :class="{reverse}" @click="emit('dismiss')">
      <div class="caption"><b>{{ cut.title }}</b><span>{{ cut.source }}</span><strong v-if="cut.position">{{ cut.position }}</strong></div>
      <div class="large">
        <CardImage :card-id="cut.card.cardId" :legacy-url="cut.card.imageUrl" :alt="cut.card.name" intent="board" eager />
        <div class="strip"><strong>{{ cut.card.name }}</strong><b v-if="cut.position">兵力 {{ cut.card.troops }}</b></div>
        <p>{{ cut.detail }}</p>
      </div>
      <i class="countdown"></i>
    </section>
  </Transition>
</template>

<style scoped>
.overlay{position:absolute;inset:0;z-index:4;display:flex;flex-direction:column;background:radial-gradient(ellipse at top,var(--bg),#0c1116 75%);color:#f6f3e8;box-shadow:inset 0 .14cqw var(--c);overflow:hidden}
.overlay button{appearance:none;padding:0;margin:0;min-height:0;border:0;background:none;box-shadow:none;color:inherit;font:inherit;cursor:pointer}
.overlay button:focus-visible{outline:2px solid var(--gold)}
.overlay *{box-sizing:border-box}
.caption,.strip{display:flex;align-items:center;gap:.55cqw;width:100%;font-size:1.12cqw}
.caption{height:3.1cqw;flex-shrink:0;padding:0 .8cqw;border-bottom:var(--rule);background:#0004}
.caption b{color:var(--c);margin-right:auto;white-space:nowrap;letter-spacing:.1cqw}
.caption strong{white-space:nowrap}
.caption span,.strip strong{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.overlay .caption button{font-size:1.08cqw;padding:.2cqw .4cqw;color:#e4dbbc}
.overlay .caption button:last-child{font-size:1.68cqw;line-height:1}
.overlay .large{flex:1;display:flex;flex-direction:column;align-items:center;min-height:0;padding:.9cqw 1.1cqw;gap:.65cqw}
.large .l12-card-image{flex:none;width:15.6cqw;height:21.84cqw;box-shadow:0 .55cqw 1.3cqw #0009}
.cut .large{display:grid;grid-template-columns:minmax(0,1fr);grid-template-rows:minmax(12.5cqw,1fr) auto auto;justify-items:center;align-items:start}
.cut .large .l12-card-image{align-self:center;width:auto;min-width:0;height:100%;max-height:21.84cqw;aspect-ratio:5/7}
.cut .strip{line-height:1.2}
.cut .large p{align-self:start;max-height:14.4cqw;line-height:1.34;overflow-wrap:anywhere;display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:10;overflow:hidden}
.large strong{font-size:1.52cqw}
.strip strong{min-width:0;overflow:hidden;text-overflow:ellipsis}
.reverse .strip b{margin-left:0;margin-right:auto}
.strip b{white-space:nowrap;margin-left:auto;color:var(--c)}
.large p{margin:0;width:100%;font-size:1.06cqw;line-height:1.48;white-space:pre-line;overflow:auto;overflow-wrap:anywhere;scrollbar-width:thin;color:#e2e3df}
.overlay.hand-panel .large{justify-content:center}
.hand-panel .large .l12-card-image{width:18.5cqw;height:25.9cqw}
.spread{position:relative;flex:1;min-height:0;isolation:isolate}
.spread button{position:absolute;aspect-ratio:5/7;box-shadow:-.22cqw 0 .5cqw #000a;border-radius:.32cqw;transition:top var(--slide),left var(--slide)}
.spread button:is(:hover,:focus-visible){z-index:1;box-shadow:0 0 0 .1cqw var(--gold),0 .2cqw .65cqw #000}
.spread button img{display:block;width:100%;height:100%;object-fit:contain}
.reverse .caption,.reverse .strip{flex-direction:row-reverse}
.reverse .caption b{margin-right:0;margin-left:auto}
.no-cards{margin:auto;color:var(--muted)}
.cut{cursor:pointer;--c:var(--source);--bg:var(--source-bg)}
.countdown{position:absolute;bottom:0;left:0;right:0;height:.17cqw;background:var(--c);transform-origin:left;animation:elapsed var(--hold) linear forwards}
.hand-panel,.hand-panel .large,.reveal-enter-active{animation:panel-in var(--slide) cubic-bezier(.22,.68,.3,1) both}
.reveal-leave-active{pointer-events:none;animation:panel-in var(--slide) ease-in reverse both}
.spread button{animation:deal var(--slide) calc(var(--i)*var(--slide)*.06) both}
@keyframes panel-in{from{transform:translateX(var(--edge))}to{transform:none}}
@keyframes deal{from{transform:translateX(var(--edge))}to{transform:none}}
@keyframes elapsed{to{transform:scaleX(0)}}
</style>
