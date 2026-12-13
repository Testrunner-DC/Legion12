<script setup lang="ts">
import { onBeforeUnmount, onMounted, ref, watch } from 'vue'
import AdminDrawer from './AdminDrawer.vue'
import { authState, platformState } from '@/l12/platform'
import { useRoute, useRouter } from 'vue-router'
import { adminApi, type AtomicCardEffect, type AtomicCoverage, type EffectAtomDescriptor } from '@/l12/platform'
import CardImage from '@/l12/CardImage.vue'
import { cardTypeLabel } from '@/l12/cardPresentation'
import AdminEffectWorkbenchPanel from './AdminEffectWorkbenchPanel.vue'

const route = useRoute(); const router = useRouter()
const cards = ref<AtomicCardEffect[]>([]); const atoms = ref<EffectAtomDescriptor[]>([]); const coverage = ref<AtomicCoverage | null>(null)
const selected = ref<AtomicCardEffect | null>(null); const search = ref(''); const status = ref(''); const product = ref(''); const atomKind = ref('')
const page = ref(1); const total = ref(0); const loading = ref(false); const notice = ref('')
const requestedCardId = () => typeof route.params.cardId === 'string' ? route.params.cardId : ''
const reviewLabel = (value: string) => ({ 'human-assisted': '人工辅助', confirmed: '人工确认', rejected: '退回修正', unreviewed: '待审查' } as Record<string,string>)[value] || value

const listError = ref('')
let generation = 0
let detailRead = 0
let atomRead = 0
const full = ref(false)
const technical = ref(false)
const filterOpen = ref(false)
const reading = ref(false)
const atomError = ref('')
const detailPending = ref(false)
const atomFilter = ref('')
async function advanced() {
  filterOpen.value = true
  atomFilter.value = atomKind.value
  if (atoms.value.length || reading.value) return
  const id = ++atomRead
  reading.value = true
  atomError.value = ''
  try {
    const result = await adminApi.effectAtoms()
    if (id === atomRead) atoms.value = result
  } catch (error) {
    if (id === atomRead) atomError.value = error instanceof Error ? error.message : '原子读取失败'
  } finally { if (id === atomRead) reading.value = false }
}
function applyFilter() {
  atomKind.value = atomFilter.value
  filterOpen.value = false
  void load(true)
}
async function load(reset = false) {
  const ticket = ++generation
  listError.value = ''
  notice.value = ''
  if (reset) page.value = 1
  loading.value = true
  try {
    const result = await adminApi.effects({ search: search.value, status: status.value, product: product.value, atomKind: atomKind.value, page: page.value, pageSize: 50 })
    if (ticket !== generation) return
    cards.value = result.items; total.value = result.total; coverage.value = result.coverage
  } catch (cause) { if (ticket === generation) listError.value = cause instanceof Error ? cause.message : '卡效清单加载失败' }
  finally { if (ticket === generation) loading.value = false }
}
async function openCard(id: string) {
  const request = ++detailRead
  selected.value = null
  detailPending.value = !!id
  full.value = technical.value = false
  if (!id) return
  try {
    const result = await adminApi.effect(id)
    if (request !== detailRead || requestedCardId() !== id) return
    if (result.cardId !== id) throw new Error('卡牌身份与当前选择不一致')
    selected.value = result
  } catch (cause) {
    if (request === detailRead) notice.value = cause instanceof Error ? cause.message : '卡效详情加载失败'
  } finally { if (request === detailRead) detailPending.value = false }
}
function select(card: AtomicCardEffect) {
  if (requestedCardId() !== card.cardId) void router.push(`/admin/content/effects/${encodeURIComponent(card.cardId)}`)
  else if (!selected.value) void openCard(card.cardId)
}
function previous() { if (page.value > 1) { page.value--; void load() } }
function next() { if (page.value * 50 < total.value) { page.value++; void load() } }
watch(requestedCardId, id => { notice.value = ''; void openCard(id) }, { immediate: true })
function invalidate() {
  generation++; detailRead++; atomRead++
  selected.value = coverage.value = null
  cards.value = []; atoms.value = []; total.value = 0
  technical.value = filterOpen.value = detailPending.value = full.value = loading.value = reading.value = false
}
watch([() => platformState.token, () => platformState.account?.id, () => platformState.account?.permissionVersion, () => authState.verified], () => {
  invalidate()
  if (authState.verified) { void load(true); void openCard(requestedCardId()) }
}, { flush: 'sync' })
onBeforeUnmount(invalidate)
onMounted(() => { void load() })
</script>

<template>
  <section class="effects-page">
    <header><div><h2>卡效原子化与发布工作台</h2><p>选择卡牌后编辑卡文与勘误，发布前核对校验、预演和复核结果。</p></div><button :disabled="loading" @click="load()">刷新</button></header>
    <p v-if="notice" class="notice" role="status">{{ notice }}</p>
    <p v-if="loading" role="status" data-read-state="loading">正在读取卡效清单…</p>
    <p v-else-if="listError" role="alert" data-read-state="error">卡效清单读取失败 · {{ listError }} <button type="button" @click="load()">重试</button></p>
    <p v-else-if="!cards.length" class="empty">当前条件下没有匹配的卡效。</p>
    <section v-if="coverage && !listError && !loading" class="coverage"><article><small>卡牌</small><b>{{ coverage.totalCards }}</b></article><article><small>能力</small><b>{{ coverage.totalAbilities }}</b></article><article><small>原子</small><b>{{ coverage.totalAtoms }}</b></article><article><small>已验证</small><b>{{ coverage.verifiedAbilities }}</b></article></section>
    <div class="layout" :class="{expanded: full}"><section v-show="!full" class="list panel"><div class="filters"><input v-model="search" placeholder="卡号 / 卡名 / 原文" @keyup.enter="load(true)"><select v-model="product" @change="load(true)"><option value="">全部卡池</option><option value="S01">S01</option><option value="S02">S02</option></select><select v-model="status" @change="load(true)"><option value="">全部状态</option><option value="verified">实战已验证</option><option value="legacy-backed">旧实现兜底</option><option value="partially-atomized">部分原子化</option><option value="declarative-ready">声明就绪</option></select><button @click="advanced">{{ atomKind ? '原子 · ' + atomKind : '高级筛选' }}</button></div><div v-if="!listError && !loading" class="effect-scroll" tabindex="0"><button v-for="card in cards" :key="card.cardId" class="card-row" :aria-current="selected?.cardId === card.cardId ? 'true' : undefined" @click="select(card)"><CardImage :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="thumb" fit="cover"/><span><code>{{ card.cardId }}</code><b>{{ card.name }}</b><small>{{ card.faction }} · {{ cardTypeLabel(card.cardType, card.isCounterTactic) }}</small><small>{{ reviewLabel(card.reviewStatus) }} · {{ card.migrationStatus === 'verified' ? '实战已验证' : card.migrationStatus === 'legacy-backed' ? '旧实现兜底' : card.migrationStatus }}</small></span><em>{{ card.abilities.length }} 能力</em></button></div><footer><button :disabled="page <= 1" @click="previous">上一页</button><span>第 {{ page }} 页 · 共 {{ total }} 张</span><button :disabled="page * 50 >= total" @click="next">下一页</button></footer></section><section class="detail panel"><template v-if="selected"><section class="atomic-source"><header><h3>{{ selected.name }}</h3><span>{{ cardTypeLabel(selected.cardType, selected.isCounterTactic) }}</span></header><p class="l12-effect-body">{{ selected.effectText }}</p><button @click="technical = true">能力与原子定义 · {{ selected.abilities.length }}</button>
            <AdminDrawer v-if="technical" :title="selected.name + ' · 技术结构'" @close="technical = false">
              <div class="atom-sheet"><article v-for="ability in selected.abilities" :key="ability.abilityId"><header><b>能力 {{ ability.sequence }}</b><span>{{ ability.migrationStatus }}</span></header><span v-if="ability.costText" class="l12-effect-body">{{ ability.costText }}</span><span class="l12-effect-body">{{ ability.resolutionText }}</span><div class="atom-flow"><code v-for="atom in ability.atoms" :key="atom.atomId">{{ atom.kind }}</code></div><p v-if="ability.hasLegacyFallback">旧实现兜底仍保留；新旧实现不会同时结算。</p><details><summary>原子定义 JSON</summary><pre>{{ JSON.stringify(ability.atoms, null, 2) }}</pre></details></article></div>
            </AdminDrawer></section><AdminEffectWorkbenchPanel :key="selected.cardId" :effect="selected" @wide="full = $event" @notice="notice = $event"/></template><p v-else-if="detailPending" role="status">正在读取卡牌…</p>
          <button v-else-if="requestedCardId()" @click="openCard(requestedCardId())">重试读取卡牌</button>
          <div v-else class="empty">选择一张卡牌进入详情工作台。</div></section></div>
    <AdminDrawer v-if="filterOpen" title="按能力原子筛选" @close="filterOpen = false">
      <p v-if="reading" role="status">正在读取原子…</p>
      <p v-else-if="atomError" role="alert">{{ atomError }} <button @click="advanced">重试</button></p>
      <label v-else>原子种类
        <select v-model="atomFilter"><option value="">全部原子</option><option v-for="atom in atoms" :key="atom.kind" :value="atom.kind">{{ atom.label }}</option></select>
        <button @click="applyFilter">应用</button>
      </label>
    </AdminDrawer>
  </section>
</template>

<style scoped>
.layout.expanded{display:block}
.atom-sheet article{padding:12px 0;border-bottom:1px solid #416177;overflow-wrap:anywhere}
.atom-sheet pre{white-space:pre-wrap;overflow-wrap:anywhere;max-height:42vh;overflow:auto}
.effects-page .detail button,.effects-page .filters button{background:#193349;color:#dfedf6;border:1px solid #45617a;padding:8px 10px;border-radius:7px;white-space:normal}

.effects-page{display:grid;gap:14px}.effects-page>header{display:flex;align-items:flex-start;justify-content:space-between;gap:16px}.effects-page h2,.effects-page h3{margin:0 0 6px}.effects-page p,.effects-page small{color:#89979d}.effects-page button,.effects-page input,.effects-page select{min-height:38px;padding:7px 10px;border:1px solid #4b5961;background:#080e13;color:#fff}.coverage{display:grid;grid-template-columns:repeat(4,1fr);gap:8px}.coverage article{display:grid;gap:4px;padding:12px;border:1px solid #35424a;background:#101821}.coverage b{font-size:22px}.layout{display:grid;grid-template-columns:minmax(300px,.65fr) minmax(0,1.35fr);gap:14px}.panel{min-width:0;padding:15px;border:1px solid #35424a;background:#0e161d}.filters{display:grid;grid-template-columns:1fr 1fr;gap:7px;margin-bottom:10px}.filters input{grid-column:1/-1}.effect-scroll{max-height:70vh;overflow-y:auto}.card-row{display:grid!important;grid-template-columns:48px minmax(0,1fr) auto;align-items:center;gap:10px;width:100%;border-width:1px 0 0!important;text-align:left}.card-row[aria-current="true"]{background:#211b0e}.card-row :deep(.l12-card-image){width:48px;height:64px}.card-row span{display:grid;gap:3px}.card-row em{color:#d7bd70;font-style:normal}.list footer{display:flex;align-items:center;justify-content:space-between;gap:8px;margin-top:10px}.atomic-source{display:grid;gap:10px}.atomic-source>header,.atomic-source article>header{display:flex;justify-content:space-between;gap:10px}.atomic-source article{display:grid;gap:7px;padding:11px;border:1px solid #34434b;background:#091218}.atom-flow{display:flex;flex-wrap:wrap;gap:6px}.atom-flow code{padding:4px 7px;border:1px solid #5d522f;color:#e3c76e}.atomic-source pre{overflow:auto;padding:8px;background:#071015;color:#aeb8bc}.notice{padding:10px;border-left:3px solid #d1b25c;background:#241c0a;color:#edd584!important}.empty{padding:24px;color:#849198;text-align:center}
@media(max-width:1000px){.layout{grid-template-columns:1fr}.detail{min-height:240px}}@media(max-width:650px){.effects-page>header{flex-direction:column}.effects-page>header button{width:100%}.coverage{grid-template-columns:1fr 1fr}.filters{grid-template-columns:1fr}.filters input{grid-column:auto}.list footer{flex-wrap:wrap}}
.effects-page,.layout,.list,.filters,.detail,.card-row,.card-row>*{box-sizing:border-box;min-width:0;max-width:100%}.effects-page button,.effects-page input,.effects-page select{box-sizing:border-box;max-width:100%;white-space:normal}.filters>*{min-width:0}
</style>
