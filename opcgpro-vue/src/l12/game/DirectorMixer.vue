<script setup lang="ts">
import { ref } from 'vue'
import { directorMix as mix, mixSaved, musicFailed, resetMix, retrySound, soundBlocked } from './directorMix'

const dialog = ref<HTMLDialogElement>()
const sliders = [
  ['master', '总音量'], ['music', '背景音乐'], ['battle', '对战音效'],
  ['transition', '转场音效'], ['video', '场间视频'],
] as const
</script>
<template>
  <button class="mixer-open" :class="{alert:soundBlocked || musicFailed}" @click="dialog?.showModal()">
    {{ soundBlocked ? '恢复音频' : musicFailed ? '检查音频' : '混音台' }}
  </button>
  <dialog ref="dialog" class="director-mixer" aria-label="导播混音台" @keydown.stop>
    <div class="plist-title"><h2>导播混音台</h2><button @click="dialog?.close()">完成</button></div>
    <p v-if="soundBlocked || musicFailed" role="alert">
      {{ soundBlocked ? '浏览器限制了播放，请点击恢复或在播出窗口点击一次。' : '背景音乐加载失败。' }}
      <button @click="retrySound?.()">恢复音频</button>
    </p>
    <div class="mix-levels">
      <label v-for="[key,name] in sliders" :key="key">
        {{ name }}
        <input type="range" min="0" max="100" step="1" v-model.number="mix[key]" :aria-label="name">
        <output>{{ mix[key] }}%</output>
      </label>
    </div>
    <div class="mix-switches">
      <label><input type="checkbox" v-model="mix.duck">重击时压低音乐</label>
      <label><input type="checkbox" v-model="mix.battleEnabled">对战音效</label>
      <label><input type="checkbox" v-model="mix.transitionEnabled">转场音效</label>
    </div>
    <small>场间视频音量适用于直链。B 站嵌入播放器的音量单独控制。</small>
    <div class="plist-end">
      <span>{{ mixSaved ? '仅在本机保存，不影响玩家设置' : '本机存储不可用，仅本次生效' }}</span>
      <button @click="resetMix">恢复默认</button>
    </div>
  </dialog>
</template>
