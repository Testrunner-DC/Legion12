<script setup lang="ts">
import { computed, onBeforeUnmount, ref, toRef } from 'vue'
import { adminSample, hasPermission, platformRequest } from '@/l12/platform'
import AdminDrawer from './AdminDrawer.vue'

type Info = { revision: string; until: string; card: string; cardName: string; master: string; lowMaster: string; canReset: boolean; season: string }
type Deck = { name: string; owner: string; count?: number | null; published: boolean }
const info = toRef(adminSample, 'info')
let disposed = false
onBeforeUnmount(() => { disposed = true })
const busy = ref(false)
const dialog = ref(false)
const confirmReset = ref(false)
const error = ref('')
const decks = ref<Deck[]>([])
const first = computed(() => new Date(Date.parse(adminSample.until + 'T00:00:00Z') - 29 * 86400000).toISOString().slice(0, 10))
function live() {
  adminSample.revision = adminSample.until = ''
  info.value = undefined
  decks.value = []
  dialog.value = confirmReset.value = false
  error.value = ''
}
async function load(reset = false) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    const next = await platformRequest<Info>(reset ? '/api/admin/sample-reset' : '/api/admin/sample-info',
      reset ? { method: 'POST', headers: { 'If-Match': '"' + adminSample.revision + '"' } } : { cache: 'no-store' })
    if (disposed) return
    if (!/^[a-f0-9]{32}$/.test(next.revision) || !/^\d{4}-\d{2}-\d{2}$/.test(next.until)) throw new Error('样本信息不完整')
    info.value = next
    decks.value = []
    adminSample.until = next.until
    adminSample.revision = next.revision
    confirmReset.value = false
    dialog.value = false
  } catch (e) { error.value = e instanceof Error ? e.message : '样本不可用' }
  finally { busy.value = false }
}
function mainCountLabel(count: Deck['count']) {
  if (count == null || !Number.isSafeInteger(count) || count < 0) return '主牌数量不可用'
  return count === 0 ? '缺少主牌' : count + ' 张主牌'
}
async function showDecks() {
  if (decks.value.length || busy.value) return
  busy.value = true
  try { decks.value = await platformRequest<Deck[]>('/api/admin/sample-decks') }
  catch (e) { error.value = e instanceof Error ? e.message : '构筑读取失败' }
  finally { busy.value = false }
}
</script>

<template>
  <div class="sample-switch">
    <div role="group" aria-label="后台数据来源">
      <button :aria-pressed="!adminSample.revision" :disabled="busy" @click="live">真实测试</button>
      <button :aria-pressed="!!adminSample.revision" :disabled="busy" @click="load()">验收样本</button>
    </div>
    <button v-if="info" class="guide" @click="dialog = true">核对与重置</button>
    <span v-if="busy" role="status">载入中…</span>
    <span v-if="error && !dialog" role="alert">{{ error }}</span>
    <AdminDrawer v-if="dialog && info" title="验收样本" :busy="busy" @close="dialog = confirmReset = false">
      <section class="sample-details">
        <h3>近 30 个完整 UTC 日</h3>
        <p>{{ first }} 至 {{ info.until }}。全局 150 局，含排位 120 局、赛事 30 局。平衡分析只计排位，共 240 份参赛方。</p>
        <h3>核对环境和单卡</h3>
        <ul>
          <li>{{ info.master }} 份额从 54/240 升至 60/240，应显示增加 2.5 个百分点。</li>
          <li>{{ info.lowMaster }} 从 24/240 升至 30/240。上期不足 30 份，只展示两期原值。</li>
          <li>{{ info.cardName }}（{{ info.card }}）在 60 局中有 70 份携带，含 10 局镜像。上手胜率 28/35（80.0%），未上手 16/35（45.7%）。</li>
          <li>排除投降后剩 117 局。近 7 个完整日为 28 局排位、7 局赛事。</li>
        </ul>
        <h3>对局与回放</h3>
        <p>最近 60 天共 300 局，另有 20 局边界样本在更早日期。取消日期和版本限制可核对超时、中断、缺失与跨版本提示。</p>
        <p>最近 8 场赛事提供引擎生成的准备阶段和裁定结束录像。其余仅含统计摘要。合成数据只用于验收。</p>
        <details v-if="hasPermission('admin.accounts.read')" @toggle="($event.target as HTMLDetailsElement).open && showDecks()">
          <summary>查看 24 套构筑</summary>
          <p v-for="deck in decks" :key="deck.name">{{ deck.owner }} · {{ deck.name }} · <span class="deck-count">{{ deck.published ? '公开' : '私密' }} · {{ mainCountLabel(deck.count) }}</span></p>
        </details>
        <h3>恢复样本</h3>
        <p>允许演练改名审核。重置会丢弃测试服所有验收人员对样本的操作，恢复 6 条待审核申请。真实测试数据不变。</p>
        <p v-if="error" role="alert">{{ error }}</p>
        <button v-if="info.canReset && !confirmReset" :disabled="busy" @click="confirmReset = true">重置验收样本</button>
        <template v-if="confirmReset">
          <button :disabled="busy" @click="confirmReset = false">取消</button>
          <button :disabled="busy" @click="load(true)">确认恢复全部样本</button>
        </template>
      </section>
    </AdminDrawer>
  </div>
</template>

<style scoped>
.sample-switch,.sample-switch [role=group]{display:flex;flex-wrap:wrap;align-items:center;gap:6px;min-width:0}
.sample-switch button,.sample-details button{font:inherit;font-size:14px;min-height:38px;padding:7px 12px;border:1px solid #435761;border-radius:5px;color:#d5e1e9;background:#101b24;cursor:pointer}
.sample-switch button[aria-pressed=true]{color:#ffe6ac;border-color:#ad8b4d;background:#332919}
.sample-switch .guide{color:#9ddfe0;border-color:transparent}
.sample-switch [role=alert],.sample-details [role=alert]{color:#ffb69b;overflow-wrap:anywhere}
.sample-details{font-size:15px;color:#dce6ef;line-height:1.7;overflow-wrap:anywhere}
.sample-details h3{font-size:16px;margin-block:18px 6px;color:#f5d18e}
.sample-details .deck-count{white-space:nowrap}
.sample-details ul{padding-inline-start:20px}
.sample-details summary{cursor:pointer;padding:10px 0;color:#a9e3dc}
@media(max-width:720px){.sample-switch{width:100%;order:3}.sample-switch button{min-height:44px;padding:6px 9px}}
</style>
