<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { canvasLayout, limit } from './g03Log'
import { downloadLog, sampleLog as log, toggleLog } from './g03Sample'

const layout = ref('')
function updateLayout() {
  const { l12Rotated, l12Mobile } = document.documentElement.dataset
  layout.value = canvasLayout(l12Rotated === 'true', l12Mobile === 'true')
}
let observer: MutationObserver | undefined
onMounted(() => {
  updateLayout()
  observer = new MutationObserver(updateLayout)
  observer.observe(document.documentElement, { attributeFilter: ['data-l12-mobile', 'data-l12-rotated'] })
})
onBeforeUnmount(() => observer?.disconnect())

const show = ref(false)
const total = computed(() => log.rows.length)
const summary = computed(() => {
  const slides = log.rows.filter(row => row.action === '滑动').length
  const cancel = log.rows.filter(row => row.outcome === '取消').length
  const back = log.rows.filter(row => row.outcome === '返回').length
  const advances = log.rows.filter(row => row.outcome === '已推进').length
  return { clicks: total.value - slides, slides, cancel, back, advances }
})
function clearLog() {
  log.clear()
  show.value = false
}
</script>

<template>
  <details class="sample-records">
    <summary>测试记录 <span :class="{ live: log.enabled }">{{ log.enabled ? '已开启' : '已关闭' }} · {{ total }} 次</span></summary>
    <div class="line">
      <span>{{ layout }} · 完整卡图</span>
      <button type="button" role="switch" aria-label="启用采集" :aria-checked="log.enabled"
        :disabled="total >= limit" @click="toggleLog">{{ log.enabled ? '停止采集' : '启用采集' }}</button>
    </div>
    <p>只记录标准样局的手动操作，自动演示和跳转不计。离房自动停止。记录只留在当前页面，刷新、退出账号或切换账号会清空。</p>
    <p v-if="total >= limit" role="status">已达 {{ limit }} 次上限，采集已停止。请先导出，再清空。</p>
    <div class="actions">
      <button type="button" :aria-expanded="show" @click="show = !show">{{ show ? '收起摘要' : '查看摘要' }}</button>
      <button type="button" :disabled="!total" @click="downloadLog('csv')">导出 CSV</button>
      <button type="button" :disabled="!total" @click="downloadLog('json')">导出 JSON</button>
      <button type="button" :disabled="!total && !log.enabled" @click="clearLog">清空并停止</button>
    </div>
    <div v-if="show" class="stats" role="status">
      <div>点击 {{ summary.clicks }}　滑动 {{ summary.slides }}　取消 {{ summary.cancel }}　返回 {{ summary.back }}　步骤推进 {{ summary.advances }}</div>
      <p>每次开启生成新的随机编号。取消和返回都计入点击。操作间隔从进入步骤或上一次操作算起。触屏移动满 12 像素计一次，连续滚轮间隔不足 180 毫秒合并。摘要合计本页所有记录。</p>
    </div>
  </details>
</template>

<style scoped>
.sample-records{border-top:1px solid #36565d;margin-top:4px;padding-top:4px;font-size:14px}
summary{line-height:44px;cursor:pointer;font-weight:700}
summary span{margin-left:12px;font-size:13px;color:#bad0d4}
summary span.live{color:#8ce0bf}
.line,.actions{display:flex;flex-wrap:wrap;align-items:center;gap:8px}
.line{justify-content:space-between}
button{font:inherit;min-height:44px;padding:6px 12px;border:1px solid #64868b;color:#f4f6f0;background:#193840;cursor:pointer}
button[aria-checked=true]{background:#255445;border-color:#82d0ac}
button:disabled{opacity:.5;cursor:default}
button:hover:not(:disabled),button:focus-visible{border-color:#efd592}
p{line-height:1.55;color:#bad0d4;margin:8px 0 10px;font-size:13px}
.stats{background:#0c1e25;margin-top:10px;padding:10px 12px}
.stats p{margin-bottom:0}
</style>
