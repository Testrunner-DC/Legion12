<script setup lang="ts">
import PagedCollection from './PagedCollection.vue'
import RankedIntegrityActions from './RankedIntegrityActions.vue'
import AdminAccountPicker from './AdminAccountPicker.vue'
import { computed, onMounted, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import type { RankedIntegrityAudit } from '@/l12/platform'
import { useAdminHistory } from './adminHistory'
import AdminHistoryNav from './AdminHistoryNav.vue'
import AdminListBar, { localTime } from './AdminListBar.vue'
const showSeason = ref(true)
const area = ref<'risk' | 'decisions' | 'appeals'>('risk')
import { integrityLabel } from '../rankedIntegrity'

const route = useRoute()
const linked = computed(() => String(route.query.matchId ?? '').trim())
const accountId = ref('')
const matchId = ref(linked.value)
const reviewOnly = ref(!linked.value)
const selected = ref<string[]>([])
const activeGroup = ref<{ key: string; name: string; matchIds: Set<string> } | null>(null)
const filteredRows = computed(() => {
  const group = activeGroup.value
  return group ? rows.value.filter(row => group.matchIds.has(row.matchId)) : rows.value
})
const { state, rows, allowed, move, load } = useAdminHistory<RankedIntegrityAudit>('admin.audit.read',
  () => '/api/admin/ranked/integrity-audits',
  () => ({ accountId: accountId.value.trim(), matchId: matchId.value.trim(), reviewOnly: reviewOnly.value }), clearGroup)
const groups = computed(() => {
  const result = new Map<string, { key: string; names: string; rows: RankedIntegrityAudit[]; winnerCounts: Map<string, number> }>()
  for (const row of rows.value) {
    const key = [row.firstAccountId, row.secondAccountId].sort().join('|')
    const group = result.get(key) || { key, names: `${row.firstPlayer} / ${row.secondPlayer}`, rows: [], winnerCounts: new Map<string, number>() }
    group.rows.push(row)
    const winner = row.winner === 0 ? row.firstAccountId : row.winner === 1 ? row.secondAccountId : null
    if (winner) group.winnerCounts.set(winner, (group.winnerCounts.get(winner) || 0) + 1)
    result.set(key, group)
  }
  return [...result.values()].filter(group => group.rows.length > 1).sort((a, b) => b.rows.length - a.rows.length)
})
const beneficiaryGroups = computed(() => {
  const result = new Map<string, { key: string; name: string; opponents: Set<string>; rows: RankedIntegrityAudit[] }>()
  for (const row of rows.value) {
    if (row.winner !== 0 && row.winner !== 1) continue
    if (!row.signals.some(signal => ['unilateral-score-transfer', 'repeated-padded-transfer', 'linked-loser-cluster'].includes(signal.code))) continue
    const winnerId = row.winner === 0 ? row.firstAccountId : row.secondAccountId
    const winnerName = row.winner === 0 ? row.firstPlayer : row.secondPlayer
    const opponentId = row.winner === 0 ? row.secondAccountId : row.firstAccountId
    const group = result.get(winnerId) || { key: winnerId, name: winnerName, opponents: new Set<string>(), rows: [] }
    group.opponents.add(opponentId)
    group.rows.push(row)
    result.set(winnerId, group)
  }
  return [...result.values()].filter(group => group.rows.length > 1)
    .sort((a, b) => b.rows.length - a.rows.length)
})
function groupSelectionCount(group: { rows: RankedIntegrityAudit[] }) {
  return Math.min(50, group.rows.filter(selectable).length)
}

function selectGroup(group: { key: string; names?: string; name?: string; rows: RankedIntegrityAudit[] }, kind: 'pair' | 'beneficiary') {
  activeGroup.value = { key: `${kind}:${group.key}`, name: group.names || group.name || group.key,
    matchIds: new Set(group.rows.map(row => row.matchId)) }
  selected.value = group.rows.filter(selectable).slice(0, 50).map(row => row.matchId)
}

function clearGroup() { activeGroup.value = null; selected.value = [] }

function duration(ms: number) {
  if (!Number.isFinite(ms) || ms < 0) return '未记录'
  const seconds = Math.max(0, Math.round(ms / 1000))
  return `${Math.floor(seconds / 60)}分${seconds % 60}秒`
}

function dispositionLabel(value: RankedIntegrityAudit['effectiveDisposition']) {
  return ({ unreviewed: '待处理', review: '复核中', normal: '正常', insufficient: '证据不足',
    'system-error': '系统异常', confirmed: '已确认违规', partial: '部分账号已处置，其他账号未作结论' } as Record<string, string>)[value] || value
}

function selectable(row: RankedIntegrityAudit) {
  return row.effectiveDisposition === 'unreviewed' || row.effectiveDisposition === 'review' || row.effectiveDisposition === 'partial'
}

watch(linked, id => {
  area.value = 'risk'
  accountId.value = ''
  matchId.value = id
  reviewOnly.value = !id
  void load()
})
onMounted(load)
</script>

<template>
  <section class="integrity-panel admin-list" data-ui-contract="ranked-integrity-review">
    <header>
      <div><small>RANKED INTEGRITY</small><h2>排位完整性审计</h2><p>风险不等于违规。强复合风险可暂缓收益；人工处置须核查证据，不自动扣减七曜、封禁或限制正常重复对局。</p></div>
      <div v-if="area === 'risk'" class="filters"><AdminAccountPicker v-model="accountId" label="玩家账号" @change="load"/><input v-model="matchId" placeholder="对局 ID" @keyup.enter="load"/><label><input v-model="reviewOnly" type="checkbox"/>仅需复核</label><button :disabled="state.loading" @click="load">{{ state.loading ? '加载中' : '查询' }}</button></div>
    </header>
    <nav v-if="allowed && (!linked || rows.length)" class="review-tabs" aria-label="完整性工作区">
      <button :aria-pressed="area === 'risk'" @click="area='risk'">风险复核{{ selected.length ? ' · 已选 ' + selected.length : '' }}</button>
      <button :aria-pressed="area === 'decisions'" @click="area='decisions'">处罚与处置记录</button>
      <button :aria-pressed="area === 'appeals'" @click="area='appeals'">玩家申诉</button>
    </nav>
    <template v-if="area === 'risk' || !allowed || (linked && !rows.length)">
    <AdminListBar v-model="showSeason" optional="赛季">
      <AdminHistoryNav batch :state="state" :allowed="allowed" :count="rows.length" @move="move"/>
      <button v-if="reviewOnly" type="button" @click="reviewOnly = false; load()">仅需复核 ×</button>
      <button v-if="accountId" type="button" @click="accountId = ''; load()">玩家 · {{ accountId }} ×</button>
      <button v-if="matchId.trim() && linked !== matchId" type="button" @click="matchId = ''; load()">对局 · {{ matchId.trim() }} ×</button>
    </AdminListBar>
    <p v-if="linked && linked === matchId" class="query-scope">指定对局 · {{ linked }}　<router-link to="/admin/matches/integrity">返回复核列表</router-link></p>

    <p v-if="!linked || rows.length || state.error" class="query-scope">{{ state.error ? '当前查询加载失败' : '下方每页最多 10 条。归组和勾选仅覆盖本批，不代表完整对局历史。换批会清除勾选。' }}</p>
    <details v-if="groups.length" class="risk-groups"><summary>相同对手归组（仅当前查询结果，不代表完整对局历史）</summary><button v-for="group in groups" :key="group.key" :aria-pressed="activeGroup?.key === `pair:${group.key}`" @click="selectGroup(group, 'pair')">{{ group.names }} · {{ group.rows.length }}条 · 同一账号最多获胜{{ Math.max(0, ...group.winnerCounts.values()) }}条 · 筛选并选择{{ groupSelectionCount(group) }}条</button></details>
    <details v-if="beneficiaryGroups.length" class="risk-groups"><summary>单向获益账号归组（仅当前查询结果，须人工核对）</summary><button v-for="group in beneficiaryGroups" :key="group.key" :aria-pressed="activeGroup?.key === `beneficiary:${group.key}`" @click="selectGroup(group, 'beneficiary')">{{ group.name }} · 涉及{{ group.opponents.size }}个对手 · {{ group.rows.length }}条风险对局 · 筛选并选择{{ groupSelectionCount(group) }}条</button></details>
    <div v-if="activeGroup" class="group-filter"><span>归组筛选：{{ activeGroup.name }} · {{ filteredRows.length }}条（当前查询结果）</span><button type="button" @click="clearGroup">清除归组筛选</button></div>
    <div class="integrity-head"><span>时间（本地）/ 对局</span><span>双方玩家</span><span>风险 / 时长 / 操作次数</span><span>处置</span></div>
    <PagedCollection label="本批筛选结果" :key="activeGroup?.key || 'all'" :items="filteredRows" v-slot="{ items: paged1566 }"><article v-for="row in paged1566" :key="row.id" class="integrity-row" :data-review="row.reviewRecommended">
      <span><label><input v-model="selected" type="checkbox" :value="row.matchId" :disabled="!selectable(row)"/>选择此局</label><time>{{ localTime(row.createdAt) }}</time><span class="match-key"><code>{{ row.matchId }}</code><small v-if="showSeason && row.seasonId"> · {{ row.seasonId }}</small></span></span>
      <span class="players"><b>{{ row.firstPlayer }} <small>{{ row.firstAccountId }}</small></b><b>{{ row.secondPlayer }} <small>{{ row.secondAccountId }}</small></b></span>
      <span><em v-for="signal in row.signals" :key="signal.code">{{ signal.label }}</em><small class="metrics">时长 {{ duration(row.durationMs) }} · 有效操作 {{ row.meaningfulCommandCount ?? '未记录' }} · {{ row.finalRound > 0 ? `第 ${row.finalRound} 回合` : '回合未知' }}<template v-if="row.conclusionKind"> · {{ row.conclusionKind }}</template></small><code v-if="row.networkCorrelationId">网络关联号 {{ row.networkCorrelationId }}</code><code v-if="row.browserCorrelationId">浏览器关联号 {{ row.browserCorrelationId }}</code></span>
      <span><b>{{ dispositionLabel(row.effectiveDisposition) }}</b> · <small class="review">{{ selectable(row) ? (row.reviewRecommended ? '建议人工核对' : '仅留痕') : '已完成处理' }}</small><small>收益状态：{{ row.enforcement === 'none' ? '无' : integrityLabel(row.enforcement) }}</small></span>
    </article></PagedCollection>
    <div v-if="state.ready && !rows.length" class="empty">{{ matchId ? '未找到符合条件的指定排位对局' : '当前筛选下没有排位风险记录' }}</div>
    </template>
    <RankedIntegrityActions :area="area" @review="area='risk'" v-if="allowed && (!linked || rows.length)" :rows="rows" :selected="selected" @refresh="load"/>
  </section>
</template>

<style scoped>
.review-tabs{display:flex;flex-wrap:wrap;gap:5px;margin:8px 0 0}
.review-tabs button{padding:7px 11px;background:#142330;color:#dae9ed;border:1px solid #425667;font-size:14px;cursor:pointer}
.integrity-panel>.admin-list-bar{padding:0}.integrity-panel .query-scope{margin:6px 0}.review-tabs button[aria-pressed=true]{background:#332912;border-color:#cead64;color:#ffdf91}
.group-filter{display:flex;align-items:center;justify-content:space-between;flex-wrap:wrap;gap:10px;margin:12px 0;padding:10px;border:1px solid #6e654a;color:#e9ddb5}.group-filter span{min-width:0;overflow-wrap:anywhere}.group-filter button{max-width:100%;min-height:40px;padding:8px 10px;border:1px solid #6e654a;background:#201f16;color:#e9ddb5;font:inherit}.risk-groups button[aria-pressed="true"]{border-color:#d7b95f;background:#302915}.integrity-panel .query-scope{margin-top:12px}
.risk-groups{margin:12px 0;padding:12px;border:1px solid #55656e;max-height:240px;overflow:auto}.risk-groups button{display:block;max-width:100%;margin:8px 0;padding:10px;border:1px solid #6e654a;background:#201f16;color:#e9ddb5;white-space:normal;text-align:left;font:inherit}
.integrity-panel{border:1px solid #35424a;background:#101821;padding:20px}.integrity-panel>header{display:flex;align-items:flex-end;justify-content:space-between;gap:16px;border-bottom:1px solid #36434a;padding-bottom:13px}.integrity-panel h2{margin:4px 0}.integrity-panel p{margin:0;color:#b3c1c9;font-size:14px}.integrity-panel small{display:block;color:#b3c1c9;font-size:14px}.filters{display:flex;align-items:center;justify-content:flex-end;gap:6px;flex-wrap:wrap}.filters input,.filters button{box-sizing:border-box;padding:9px;border:1px solid #4c5961;background:#080e13;color:#fff}.filters label{display:flex;align-items:center;gap:5px;color:#aab3b6;font-size:14px}.filters label input{width:auto}.integrity-head,.integrity-row{display:grid;grid-template-columns:1.1fr 1.1fr 2fr .75fr;gap:12px;padding:10px}.integrity-head{color:#bfccd4;font-size:14px;font-weight:900}.integrity-row{border-top:1px solid #303c43;color:#c8cecc;font-size:14px}.integrity-row[data-review="true"]{border-left:3px solid #d28f3e;background:#1a140c}.integrity-row span{min-width:0}.integrity-row b,.integrity-row code,.integrity-row small{display:block;margin-top:4px}.integrity-row code{color:#d7b95f;overflow-wrap:anywhere}.integrity-row em{display:inline-block;margin:0 4px 4px 0;padding:4px 6px;border:1px solid #7b5930;background:#241b0d;color:#e6c87b;font-size:14px;font-style:normal}.notice{margin:10px 0;padding:9px;border-left:3px solid #a9404c;background:#281116;color:#efadb4!important}.empty{padding:36px;color:#75828a;text-align:center}@media(max-width:900px){.integrity-panel>header{align-items:stretch;flex-direction:column}.filters{justify-content:flex-start}.integrity-head{display:none}.integrity-row{grid-template-columns:1fr}}
.integrity-row{font-variant-numeric:tabular-nums;overflow-wrap:anywhere}.integrity-row .metrics{text-align:right}
.integrity-row .players small,.integrity-row .match-key small,.integrity-row .review,.integrity-row>span:last-child b{display:inline}
.integrity-row label{display:inline-flex;gap:4px;align-items:center;margin-right:10px}
.integrity-row time{white-space:nowrap}
.integrity-panel .filters :deep(.admin-account-picker>span){white-space:nowrap}
.integrity-panel .filters :deep(.admin-account-picker>input){min-width:0}
.integrity-row>span{align-self:center}
.integrity-row .match-key{display:block}
.integrity-row .match-key code{display:inline}
@container (min-width:1000px){
  .integrity-panel>header{padding-bottom:6px}
  .integrity-panel .integrity-row{padding-block:5px}
  .integrity-head,.integrity-row{grid-template-columns:1.28fr 1fr 1.9fr .85fr}
  .integrity-row{padding:6px 10px;line-height:1.32}
  .integrity-row b,.integrity-row small,.integrity-row code{margin:0}
  .integrity-row em{margin:0 4px 0 0;padding:0 5px}
}
@container (max-width:760px){.integrity-head{display:none}.integrity-row{grid-template-columns:1fr}.integrity-row .metrics{text-align:left}}
.integrity-panel,.integrity-panel>header,.filters,.integrity-row{box-sizing:border-box;min-width:0;max-width:100%}.filters>*{min-width:0;max-width:100%}@media(max-width:520px){.integrity-panel{padding:14px}.filters{display:grid;grid-template-columns:1fr}.filters input,.filters button{width:100%}}
.filters :deep(.admin-account-picker){min-width:min(320px,100%)}
.query-scope{overflow-wrap:anywhere}.query-scope a{color:#efd182}.integrity-panel :deep(.history-nav button){min-width:0}
</style>
