<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import type { GameState } from '../types'
import { recentOwnActions, reviewLocation } from './resultReview'

const props = defineProps<{ game:GameState; reason:string; practice:boolean }>()
const emit = defineEmits<{ close:[]; practice:[] }>()
const actions = computed(() => recentOwnActions(props.game.recentEvents, props.game.you))
const close = ref<HTMLButtonElement>()
const location = ref('')
const status = ref('')
const where = () => reviewLocation(props.game.round, window.innerWidth, window.innerHeight)
onMounted(() => close.value?.focus({preventScroll:true}))
async function copyLocation() {
  const text = location.value
  try { await navigator.clipboard.writeText(text); status.value = '已复制，可在设置中的问题反馈里粘贴。' }
  catch { status.value = '复制失败，请手动选取上方文字。' }
}
function togglePreview() {
  status.value = ''
  location.value = location.value ? '' : where()
}
</script>
<template>
  <section class="review-pane" aria-label="本局操作回顾" @keydown.esc.stop.prevent="emit('close')">
    <header><strong>本局操作回顾</strong><button ref="close" @click="emit('close')">返回结果</button></header>
    <div class="review-body">
      <div>
        <h3>对局结束 · 第 {{ game.round }} 回合</h3>
        <p>{{ reason }}</p>
        <h3>我方近期操作</h3>
        <ol v-if="actions.length">
          <li v-for="(item,index) in actions" :key="item.sequence"><b>{{ index === 0 ? '最近一次' : '再往前' }}</b>
            <span>{{ item.label }}</span><small>记录 #{{ item.sequence }}</small>
          </li>
        </ol>
        <p v-else>当前记录中没有可定位的我方操作。</p>
        <p class="hint">仅列出当前可见的出牌、移动、进攻、抵挡和效果选择，按时间倒序排列。</p>
      </div>
      <div>
        <template v-if="practice">
          <h3>使用本局牌库</h3>
          <p>将匹配时的牌表复制到测试沙盒，可重新选择对手牌库。</p>
          <button class="practice" @click="emit('practice')">用同一牌库练习</button>
        </template>
        <h3>反馈定位</h3>
        <button :aria-expanded="!!location" @click="togglePreview">{{ location ? '收起预览' : '预览可复制内容' }}</button>
        <template v-if="location">
          <p class="copy-preview">{{ location }}</p>
          <button @click="copyLocation">复制定位信息</button>
          <p role="status">{{ status }}</p>
        </template>
      </div>
    </div>
  </section>
</template>
<style scoped>
.review-pane{position:absolute;inset:0;z-index:10;overflow:auto;overscroll-behavior:contain;background:#09131a;color:#e6eeee;padding:0 clamp(12px,4%,46px) 16px;box-sizing:border-box;font-size:clamp(14px,1.3cqw,19px);line-height:1.5}
header,li{display:flex;align-items:center;gap:12px;justify-content:space-between}
header{position:sticky;top:0;background:#09131a;border-bottom:1px solid #77623e;padding:8px 42px 8px 0;z-index:1;color:#e8cd8c}
header strong{font-size:1.16em}
button{min-height:42px;padding:6px 12px;border:1px solid #54737a;border-radius:0;color:#dcf1ef;background:#142930;font:inherit;cursor:pointer}
button:focus-visible{outline:2px solid #92efed;outline-offset:2px}
.practice{background:#edcd88;color:#211a10;border-color:#f7e5bb;font-weight:700}
.review-body{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,280px),1fr));gap:12px 5%}
.review-body>div{min-width:0;overflow-wrap:anywhere}
p{margin:.45em 0 .7em}h3{margin:1em 0 .4em;color:#e8cd8c;font-size:1em}
ol{padding:0;margin:0;list-style:none}
li{padding:9px 4px;border-bottom:1px solid #294149}li:first-child{color:#91e1db;background:#103035}
li span{flex:1}.hint,small{font-size:.9em;color:#b6cace}.copy-preview{user-select:text;-webkit-user-select:text;color:#a7ebe4}
</style>
