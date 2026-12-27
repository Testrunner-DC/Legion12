<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import { rankRows } from './analyticsOrder'
import CardChoiceField from '../CardChoiceField.vue'
import { computed, ref, watch } from 'vue'
import type { DeckCard } from '@/l12/decks'
import type { AdminDisasterAnalyticsReport } from '@/l12/platform'
import { strategyStepName } from '@/l12/disasterStrategy'
import AdminDrawer from './AdminDrawer.vue'
import PagedCollection from './PagedCollection.vue'

type Row = AdminDisasterAnalyticsReport['items'][number]
const props = defineProps<{ data?: AdminDisasterAnalyticsReport | null; cards: DeckCard[]; masterId: string; minimum: number }>()
const card = ref('')
const side = ref('')
const action = ref('')
const origin = ref('')
const target = ref<Row | null>(null)
const byId = computed(() => new Map(props.cards.map(c => [c.id, c.nameZh])))
const name = (id: string) => byId.value.get(id) || id
const groups = computed(() => (props.data?.items || []).filter(row => !props.data?.privatePickGroupsHidden || row.action === 'ban'))
const choices = computed(() => [...new Set(groups.value.map(row => row.cardId))])
const facets = computed(() => choices.value.map(id => ({ id })))
watch(choices, ids => { if (!ids.includes(card.value)) card.value = '' })
watch(() => props.data?.privatePickGroupsHidden, hidden => {
  if (hidden && action.value === 'pick') action.value = ''
})
const order = ref('')
const rows = computed(() => rankRows(groups.value.filter(row =>
  (!card.value || row.cardId === card.value) && (!side.value || side.value === row.initiative) &&
  (!action.value || action.value === row.action) && (!origin.value || origin.value === row.origin))
  .sort((a, b) => b.opportunities - a.opportunities || a.step - b.step || a.cardId.localeCompare(b.cardId)),order.value,{
    chances:r=>r.opportunities, count:r=>r.selections,
    ratio:r=>r.opportunities ? r.selections/r.opportunities : null,
    win:r=>r.selections>=threshold.value ? r.selectedWinRate : null
  }))
const sequence = computed(() => groups.value.filter(row => row.cardId === target.value?.cardId)
  .sort((a,b) => a.step - b.step || a.origin.localeCompare(b.origin)))
watch([() => props.data, side, action, card, origin], () => { target.value = null }, { flush: 'sync' })
const threshold = computed(() => Math.max(props.minimum, props.data?.minimumWinRateSamples || 30))
const actor = (row: Row) => row.initiative === 'first' ? '先手' : row.initiative === 'second' ? '后手' : '先后手未知'
const source = (row: Row) => row.origin === 'player' ? '玩家主动' : row.origin === 'server-setup-timeout' ? '超时代选' : '来源未知'
const ratio = (row: Row) => row.opportunities > 0 ? (100 * row.selections / row.opportunities).toFixed(1) + '%' : '无候选机会'
const result = (row: Row) => row.selections >= threshold.value && typeof row.selectedWinRate === 'number'
  ? (row.selectedWinRate * 100).toFixed(1) + '%' : '—'
</script>

<template>
  <section class="observation" data-l12-tool aria-label="天灾候选机会">
    <h3>天灾候选与选择</h3>
    <p v-if="!data || (data.selectedMasterId || '') !== masterId" role="status">当前范围没有返回匹配的天灾记录，无法判断候选机会。</p>
    <template v-else>
      <p>{{ data.coverage.distinctMatches }} 场 · {{ data.coverage.participantSamples }} 份参赛方 · 可用 {{ data.coverage.usableSamples }} 份 · 未完成 {{ data.coverage.incompleteSamples }} 份 · 未知 {{ data.coverage.unknownSamples }} 份 · 无自主禁选 {{ data.coverage.notApplicableSamples }} 份</p>
      <p v-if="data.privatePickGroupsHidden" role="status">没有查看私密选牌的权限，仅展示公开禁用。隐藏部分不计作零机会。</p>
      <p v-if="!masterId">选择观察主宰后，按实际候选次数核对各步禁选。</p>
      <template v-else-if="data.coverage.usableSamples">
        <div class="controls">
          <CardChoiceField :key="String(data.privatePickGroupsHidden)" v-model="card" label="天灾" placeholder="全部" :cards="cards" :facets="facets"/>
          <label>先后手<select v-model="side"><option value="">全部</option><option value="first">先手</option><option value="second">后手</option></select></label>
          <label>阶段<select v-model="action"><option value="">全部可见阶段</option><option value="ban">禁用</option><option v-if="!data.privatePickGroupsHidden" value="pick">选择</option></select></label>
          <label>来源<select v-model="origin"><option value="">全部</option><option value="player">玩家主动</option><option value="server-setup-timeout">超时代选</option></select></label>
        </div>
        <p>默认按实际候选机会降序。覆盖数沿用上方查询，不随本表筛选改变。执行后胜率至少需 {{ threshold }} 份，不能推断禁选效果。</p>
        <AnalyticsSort v-if="rows.length" label="天灾候选" v-model="order" :options="{chances:'候选机会',count:'执行次数',ratio:'执行比例',win:'执行后胜率'}"/>
        <PagedCollection v-if="rows.length" :key="[card,side,action,origin,order].join('|')" :items="rows" :page-size="10" label="天灾候选" v-slot="{ items }">
          <button type="button" class="record" v-for="row in items" :key="[row.cardId,row.initiative,row.step,row.origin].join('|')" @click="target = row">
            <b><AnalyticsCard :id="row.cardId" :name="name(row.cardId)"/></b><span>{{ strategyStepName(row.step) }} · {{ source(row) }}</span>
            <span>{{ row.selections }} / {{ row.opportunities }} 次 · {{ ratio(row) }}</span><span>执行后胜率 {{ result(row) }}</span>
          </button>
        </PagedCollection>
        <p v-else>当前可见条件下记录到 0 次候选机会，无法计算选择比例。</p>
        <AdminDrawer v-if="target" :title="name(target.cardId) + ' · 选择过程'" @close="target = null">
          <h3><AnalyticsCard :id="target.cardId" :name="name(target.cardId)"/> · {{ actor(target) }} · {{ strategyStepName(target.step) }} · {{ source(target) }}</h3>
          <p>实际候选 {{ target.opportunities }} 次，执行 {{ target.selections }} 次，涉及 {{ target.selectedMatches }} 场。执行后胜率 {{ result(target) }}。</p>
          <h4>该天灾在当前主宰下的各步记录</h4>
          <p>各步分别统计，不能拼成同一场对局。单局实际顺序可在有权访问的对局档案中查阅。</p>
          <p v-for="row in sequence" :key="[row.initiative,row.step,row.origin].join('|')">{{ strategyStepName(row.step) }} · {{ source(row) }} · {{ row.selections }} / {{ row.opportunities }} 次 · {{ ratio(row) }}</p>
        </AdminDrawer>
      </template>
      <p v-else>没有完整且可用的禁选过程，无法判断真实候选次数。</p>
    </template>
  </section>
</template>
<style scoped>
.observation{padding:14px;overflow-wrap:anywhere}.controls{display:flex;gap:10px;flex-wrap:wrap}.controls label{display:grid;gap:5px;min-width:0;flex:1 1 132px}
.controls select,.record{background:#101d26;color:#e3ebed;border:1px solid #41545f;padding:10px;min-width:0;max-width:100%;font:inherit}
.record{display:grid;grid-template-columns:1fr 1.6fr 1.35fr 1fr;gap:8px;width:100%;border-width:0 0 1px;text-align:left;font-variant-numeric:tabular-nums;cursor:pointer}
.record:hover,.record:focus-visible{background:#203644}.record b{color:#f3da99}.observation p{line-height:1.6;color:#bfced6}
@media(max-width:800px){.record{grid-template-columns:1fr 1fr}}
</style>
