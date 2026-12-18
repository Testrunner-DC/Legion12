<script setup lang="ts">
import { directorPulse } from './directorPulse'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { directorMix } from './directorMix'
import { siteBrandIconUrl } from '../specialAssets'
import { type DirectorClip, type DirectorMediaHealth } from './directorMedia'

const props=defineProps<{ context:string; clean:boolean; clip:DirectorClip; next?:DirectorClip }>()
const muted = defineModel<boolean>('muted', { default:false })
const volume = defineModel<number>('volume', { default:0.85 })
const emit = defineEmits<{ health: [value: DirectorMediaHealth]; advance:[failed:boolean] }>()
const clip = computed(() => props.clip)
const url = computed(() => clip.value.url || 'https://player.bilibili.com/player.html?bvid=' + clip.value.id +
  '&p='+(clip.value.page??1)+'&autoplay=1&danmaku=0&muted=' + Number(muted.value))
const retry = ref(0)
const video = ref<HTMLVideoElement>()
const frame = ref<HTMLIFrameElement>()
const status = ref<DirectorMediaHealth['status']>('pending')
const labels = {
  pending:'正在载入', playing:'播放中', buffering:'缓冲中', blocked:'播放受限 · 点击恢复',
  embedded:'B 站嵌入 · 按片长切换', unavailable:'载入失败 · 稍后切片',
}
const label = computed(() => status.value==='playing' && (muted.value || volume.value===0)
  ? '播放中 · 静音' : labels[status.value])
let timer = 0, lastTime = 0
let fade: (() => void) | undefined
let sent=false
function advance() {
  if(sent) return
  sent=true
  window.clearTimeout(timer)
  emit('advance',status.value==='unavailable' || status.value==='blocked')
}
function reload() {
  retry.value++
}
function schedule(action:()=>void, ms:number) {
  window.clearTimeout(timer)
  timer = window.setTimeout(action, ms)
}
function unavailable() {
  status.value = 'unavailable'
  schedule(advance, 8000)
}
function loaded(event: Event) {
  if (status.value !== 'pending' || event.target !== frame.value) return
  status.value = 'embedded'
  window.clearTimeout(timer)
  if (clip.value.seconds) schedule(advance, clip.value.seconds * 1000)
  else unavailable()
}

// Fade against the playback clock so buffering does not consume the fade.
function mix(player:HTMLVideoElement) {
  const remaining = Number.isFinite(player.duration) ? player.duration - player.currentTime : Infinity
  const gain = Math.max(0, Math.min(1, player.currentTime / .45, remaining / .7))
  player.volume = Math.max(0, Math.min(1, volume.value)) * gain * directorMix.master / 100
}
async function resume() {
  const player = video.value
  if (!player || status.value === 'playing') return
  status.value = 'pending'
  schedule(unavailable, 15000)
  player.muted = muted.value
  mix(player)
  try {
    await player.play()
  } catch (error) {
    if (player !== video.value || status.value !== 'pending') return
    if (!(error instanceof DOMException && error.name === 'NotAllowedError')) return unavailable()
    if (!player.muted) {
      // Preserve picture when the browser requires a gesture for audible playback.
      player.muted = true
      muted.value = true
      try {
        await player.play()
        return
      } catch {
        if (player !== video.value || status.value !== 'pending') return
      }
    }
    status.value = 'blocked'
    schedule(advance, 8000)
  }
}
defineExpose({ resume, reload })
function buffering(event:Event) {
  if (event.target !== video.value || video.value?.ended || status.value!=='playing') return
  status.value = 'buffering'
  schedule(unavailable, 15000)
}
function playing(event:Event) {
  if (event.target !== video.value || !video.value || video.value.paused) return
  status.value = 'playing'
  schedule(unavailable, 15000)
}
function progress() {
  const player = video.value
  if (!player || player.paused || player.currentTime===lastTime || status.value!=='playing') return
  lastTime = player.currentTime
  schedule(unavailable, 15000)
}
function release(player?: HTMLVideoElement) {
  fade?.()
  if (!player) return
  player.pause()
  player.removeAttribute('src')
  player.load()
}
watch([clip, url, retry], () => {
  sent=false
  status.value = 'pending'
  schedule(unavailable, 15000)
}, { immediate:true })
watch(video, (player, old) => {
  release(old)
  if (!player) return
  lastTime = 0
  fade = directorPulse(() => mix(player), 50)
  void resume()
}, { flush:'post' })
watch(muted, value => {
  if (!video.value) return
  video.value.muted = value
  if (status.value === 'blocked' || (status.value === 'buffering' && video.value.paused)) void resume()
})
watch([clip, status, label], () => {
  emit('health', { source:clip.value.url?'direct':'bilibili', status:status.value,
    label:label.value, title:clip.value.title })
}, { immediate:true })
onBeforeUnmount(() => {
  sent=true
  window.clearTimeout(timer)
  release(video.value)
})
</script>

<template>
  <section class="intermission" aria-label="十二军团场间轮播" :data-status="status">
    <div class="break-head">
      <strong><img :src="siteBrandIconUrl" alt="">十二军团</strong>
      <b>{{ context }}</b>
      <span class="break-tag">{{ clip.tag }}</span>
      <span class="break-title">{{ clip.title }}</span>
    </div>
    <div class="break-video">
      <template v-if="status!=='unavailable'">
        <video v-if="clip.url" ref="video" :key="clip.id+'-'+retry" :src="url" :title="clip.title" playsinline
          @playing="playing" @timeupdate="progress" @waiting="buffering" @pause="buffering"
          @ended="video === $event.target && advance()" @error="video === $event.target && unavailable()"></video>
        <iframe v-else ref="frame" :key="url+'-'+retry" :src="url" :title="clip.title"
          allow="autoplay; encrypted-media" referrerpolicy="strict-origin-when-cross-origin"
          @load="loaded" @error="frame === $event.target && unavailable()"></iframe>
      </template>
      <div v-if="status!=='embedded' && status!=='playing'" class="break-standby" role="status">
        <img :src="siteBrandIconUrl" alt="">
        <strong>{{ context }}</strong>
        <button v-if="status==='blocked'" type="button" @click="resume">点击恢复播放</button>
        <span v-else>{{ status==='unavailable'?'场间休息 · 稍后切换下一片':'场间休息' }}</span>
      </div>
    </div>
    <div v-if="!clean" class="break-controls">
      <span>{{ label }}</span>
      <label v-if="clip.url">音量
        <input v-model.number="volume" type="range" min="0" max="1" step="0.01" aria-label="场间音量">
        {{ Math.round(volume * 100) }}%
      </label>
      <button type="button" @click="reload">重载本片</button>
      <button type="button" :title="clip.url?'切换声音':'切换声音会重新加载本片'" @click="muted=!muted">
        {{ clip.url?(muted?'开启声音':'静音'):(muted?'有声重播':'静音重播') }}
      </button>
      <button type="button" @click="advance">{{ next?'切换至'+next.tag:'结束播放' }}</button>
    </div>
  </section>
</template>

<style scoped>
.intermission{container-type:inline-size;display:flex;flex-direction:column;width:100%;height:100%;min-height:0;overflow:hidden;color:#f6f3ea;background:#080b0e}
.intermission *{box-sizing:border-box}
.break-head,.break-controls{display:flex;align-items:center;gap:1cqw;flex:none;padding:0 1.5cqw}
.break-head{height:4.5cqw;border-block:1px solid #cdb17d66;background:linear-gradient(105deg,#14262a,#0b1013 48%,#241b1d);font-size:1.24cqw}
.break-head strong{display:flex;align-items:center;gap:.6cqw;white-space:nowrap;font-size:1.63cqw;letter-spacing:.11em}
.break-head img{height:2.65cqw;width:2.65cqw}
.break-head b,.break-title{min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.break-head b{flex:1;border-left:1px solid #b8b6aa66;padding-left:1cqw;color:#ead5a9}
.break-tag{flex:none;font-size:1.03cqw;padding:.18cqw .65cqw;color:#f0cc7a;border:1px solid #b9945099;background:#30291ea6}
.break-title{max-width:45%;font-weight:600}
.break-video{position:relative;display:grid;place-items:center;flex:1;min-height:0;background:radial-gradient(ellipse at center,#222e35,#070c0f);container-type:size}
.break-video iframe,.break-video video{display:block;aspect-ratio:16/9;width:min(100cqw,177.77778cqh);height:auto;border:none;object-fit:contain;background:#000}
.break-standby{position:absolute;inset:0;display:grid;align-content:center;justify-items:center;gap:1.25cqw;background:radial-gradient(ellipse at 50% 65%,#243338,#0a0e12 68%);font-size:1.5cqw;color:#ddd4bf}
.break-standby strong{max-width:90%;font-size:2.5cqw;white-space:nowrap;text-overflow:ellipsis;overflow:hidden}
.break-standby img{width:7cqw}
.break-controls{height:3.65cqw;background:#11171a;border-top:1px solid #ffffff22;color:#b4bfbd;font-size:1.06cqw}
.break-controls span{margin-right:auto}
.break-controls label{display:flex;gap:.6cqw;align-items:center;font-variant-numeric:tabular-nums}
.break-controls input{width:9cqw;accent-color:#dfbf78}
.intermission .break-standby button,.intermission .break-controls button{padding:.36cqw .9cqw;min-height:32px;border:1px solid #495457;background:#172227;color:#f5f0e2;font:inherit;cursor:pointer}
.intermission .break-controls button:last-child,.intermission .break-controls button:hover{border-color:#a78a54;color:#f2cf84}
</style>
