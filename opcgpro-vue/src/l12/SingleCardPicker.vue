<script setup lang="ts">
import { vHorizontalScrollArrows } from './horizontalScrollArrows'
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { cardTypeFilterKey, cardTypeLabel, isHorizontalCardType } from './cardPresentation'
import { filterableCardCost, loadDeckCatalog, type DeckCard } from './decks'
import { factionLabel, isOfficialFaction, normalizeFactionKey } from './factionPresentation'
import CardImage from './CardImage.vue'
import CatalogCardDetails from './CatalogCardDetails.vue'
import { landscapeTeleportTarget } from './mobileViewport'

export interface SingleCardPickerItem {
  id: string
  cardId: string
  number: string
  name: string
  nameZh: string
  cardType: string
  faction?: string
  product?: string
  cost?: number
  disasterLevel?: number
  effect?: string
  imageUrl?: string
  cardImageId?: string
  subtitle?: string
  detailCard?: DeckCard
}

const props = withDefaults(defineProps<{
  title?: string
  items?: readonly SingleCardPickerItem[]
  cards?: readonly DeckCard[]
  allowArchiveId?: boolean
  allowedTypes?: string[]
}>(), { title: '选择卡片', items: undefined, allowedTypes: () => [] })
const emit = defineEmits<{ select: [card: SingleCardPickerItem]; archiveId: [id: string]; close: [] }>()
const dialogRoot = ref<HTMLElement | null>(null)
// Local Escape handling: this SFC is also compiled by the admin analytics contract
// harness with plain require(), which cannot resolve an extensionless TS import of
// the shared dialog helper.
const FOCUSABLE = 'button:not(:disabled),a[href],input:not(:disabled),select:not(:disabled),textarea:not(:disabled),[tabindex]:not([tabindex="-1"])'
function onDialogKeydown(event: KeyboardEvent) {
  if (detailCard.value || event.isComposing) return
  if (event.key === 'Escape' || event.key === 'Tab') event.stopPropagation()
  if (event.key === 'Escape' && !event.defaultPrevented) { event.preventDefault(); emit('close'); return }
  if (event.key !== 'Tab' || typeof document === 'undefined' || !dialogRoot.value) return
  const targets = Array.from(dialogRoot.value.querySelectorAll<HTMLElement>(FOCUSABLE))
    .filter(element => element.getClientRects().length > 0 && getComputedStyle(element).visibility !== 'hidden')
  if (!targets.length) return
  const first = targets[0], last = targets[targets.length - 1]
  const active = document.activeElement as HTMLElement | null
  if (!event.shiftKey && active === last) { event.preventDefault(); first.focus() }
  else if (event.shiftKey && (active === first || !dialogRoot.value.contains(active))) { event.preventDefault(); last.focus() }
}
let dialogOpener: HTMLElement | null = null
onMounted(() => {
  // This SFC is also mounted in a DOM-less Node contract harness.
  if (typeof document === 'undefined') return
  dialogOpener = (typeof HTMLElement !== 'undefined' && document.activeElement instanceof HTMLElement ? document.activeElement : null)
  document.addEventListener('keydown', onDialogKeydown)
  dialogRoot.value?.focus?.()
})
onBeforeUnmount(() => {
  if (typeof document === 'undefined') return
  document.removeEventListener('keydown', onDialogKeydown)
  const opener = dialogOpener
  dialogOpener = null
  if (opener?.isConnected && opener.getClientRects().length) opener.focus()
})
const catalogItems = ref<SingleCardPickerItem[]>([])
const loading = ref(!props.items && !props.cards)
const errorText = ref('')
const detailCard = ref<DeckCard | null>(null)
const query = ref('')
const type = ref('all')
const faction = ref('all')
const product = ref('all')
const cost = ref('all')
const disaster = ref('all')

function fromCatalog(card: DeckCard): SingleCardPickerItem {
  return {
    id: card.id, cardId: card.id, number: card.number || card.id, name: card.nameZh, nameZh: card.nameZh,
    cardType: card.cardType, faction: card.faction, product: card.product, cost: card.cost,
    disasterLevel: card.disasterLevel, effect: card.effect, imageUrl: card.imageUrl,
    cardImageId: card.id, detailCard: card,
  }
}

onMounted(async () => {
  if (props.items || props.cards) return
  try { catalogItems.value = (await loadDeckCatalog()).map(fromCatalog) }
  catch (error) { errorText.value = error instanceof Error ? error.message : '卡牌加载失败' }
  finally { loading.value = false }
})

const sourceItems = computed(() => props.items ?? props.cards?.map(fromCatalog) ?? catalogItems.value)
const available = computed(() => props.allowedTypes.length
  ? sourceItems.value.filter(card => props.allowedTypes.includes(cardTypeFilterKey(card.cardType)))
  : sourceItems.value)
const types = computed(() => [...new Set(available.value.map(card => cardTypeFilterKey(card.cardType)))])
const factions = computed(() => [...new Set(available.value.map(card => normalizeFactionKey(card.faction)).filter(isOfficialFaction))])
const products = computed(() => [...new Set(available.value.map(card => card.product).filter(Boolean) as string[])])
const filtered = computed(() => {
  const keyword = query.value.trim().toLocaleLowerCase('zh-CN')
  return available.value.filter(card => {
    const matchText = !keyword || [card.name, card.nameZh, card.number, card.cardId, card.effect, card.subtitle,
      card.faction, card.product].some(value => value?.toLocaleLowerCase('zh-CN').includes(keyword))
    const matchType = type.value === 'all' || cardTypeFilterKey(card.cardType) === type.value
    const matchFaction = faction.value === 'all' || card.faction === faction.value
    const matchProduct = product.value === 'all' || card.product === product.value
    const filterCost = card.detailCard ? filterableCardCost(card.detailCard) : card.cost ?? null
    const matchCost = cost.value === 'all' || (filterCost !== null
      && (cost.value === '7+' ? filterCost >= 7 : filterCost === Number(cost.value)))
    const matchDisaster = disaster.value === 'all' || (disaster.value === 'none'
      ? !card.disasterLevel : card.disasterLevel === Number(disaster.value))
    return matchText && matchType && matchFaction && matchProduct && matchCost && matchDisaster
  }).sort((left, right) => left.number.localeCompare(right.number, 'zh-CN'))
})
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <div class="single-card-picker-mask" :inert="!!detailCard" @click.self="emit('close')">
      <section ref="dialogRoot" class="single-card-picker" :data-picker-title="title" role="dialog" aria-modal="true" :aria-label="title" tabindex="-1"
        @keydown="onDialogKeydown">
        <!-- User decision 2026-12-03: no title row; the heading stays for screen readers
             and the close control joins the action row at the bottom. -->
        <h2 class="visually-hidden">{{ title }}</h2>
        <div v-horizontal-scroll-arrows="'卡牌筛选'" class="single-card-filters">
          <input v-model="query" aria-label="搜索卡名、编号或效果文字" type="search" placeholder="搜索卡名、编号或效果文字" autofocus>
          <select v-model="type" aria-label="卡牌类型"><option value="all">全部类型</option><option v-for="key in types" :key="key" :value="key">{{ cardTypeLabel(key) }}</option></select>
          <select v-model="faction" aria-label="阵营"><option value="all">全部阵营</option><option v-for="key in factions" :key="key" :value="key">{{ factionLabel(key) }}</option></select>
          <select v-model="product" aria-label="产品"><option value="all">全部产品</option><option v-for="value in products" :key="value" :value="value">{{ value }}</option></select>
          <select v-model="cost" aria-label="费用"><option value="all">全部费用</option><option v-for="value in ['0','1','2','3','4','5','6','7+']" :key="value">{{ value }}</option></select>
          <select v-model="disaster" aria-label="天灾等级"><option value="all">全部天灾等级</option><option value="none">无天灾等级</option><option v-for="value in [1,2,3,4,5,6,7,8]" :key="value" :value="String(value)">{{ value }}</option></select>
        </div>
        <p class="single-card-result" role="status">{{ loading ? '正在读取卡牌图鉴…' : errorText || `${filtered.length} 张符合条件` }}</p>
        <div v-if="!loading && !errorText" class="single-card-grid">
          <article v-for="card in filtered" :key="card.id" :data-choice-id="card.id" class="single-card-result-card" :class="{ horizontal: isHorizontalCardType(card.cardType) }">
            <button class="single-card-image" type="button" :aria-label="card.detailCard ? `查看${card.name}详情` : `选择${card.name}`" @click="card.detailCard ? detailCard = card.detailCard : emit('select', card)">
              <CardImage v-if="card.cardImageId || card.imageUrl" :card-id="card.cardImageId" :legacy-url="card.imageUrl" :alt="card.name" intent="thumb" native-orientation/>
              <span v-else>暂无卡图</span>
            </button>
            <b :title="card.name">{{ card.name }}</b><small>{{ card.number || card.cardId }} · {{ cardTypeLabel(card.cardType) }}</small>
            <span>{{ card.subtitle || [factionLabel(card.faction), card.product].filter(Boolean).join(' · ') }}</span>
            <div class="single-card-actions"><button v-if="card.detailCard" type="button" :title="'查看' + card.name + '详情'" @click="detailCard = card.detailCard">详情</button><button type="button" :title="'选择' + card.name" @click="emit('select', card)">选择</button></div>
          </article>
          <p v-if="!filtered.length" class="single-card-empty">没有符合条件的卡牌。</p>
        </div>
        <footer class="single-card-footer">
          <button v-if="allowArchiveId && query.trim() && !available.some(c => c.cardId === query.trim()) && !filtered.length" type="button"
            @click="emit('archiveId', query.trim())">使用历史编号</button>
          <button type="button" data-picker-close aria-label="关闭" @click="emit('close')">关闭</button>
        </footer>
      </section>
    </div>
  </Teleport>
  <CatalogCardDetails v-if="detailCard" :card="detailCard" within-picker @close="detailCard = null"/>
</template>

<style scoped>
.single-card-picker-mask{position:fixed;z-index:5200;inset:0;display:grid;padding:clamp(8px,3vw,36px);background:var(--l12-scrim-modal,rgba(1,4,7,.86));place-items:center}.single-card-picker{display:grid;width:min(1180px,96vw);height:min(820px,92vh);grid-template-rows:auto auto minmax(0,1fr) auto;overflow:hidden;border:1px solid var(--l12-ui-accent-line,#6a5a2a);border-radius:var(--l12-ui-radius-lg,8px);background:var(--l12-ui-panel,#0b1116);color:var(--l12-ui-text,#eff2ef);box-shadow:var(--l12-ui-shadow-dialog,0 30px 100px #000)}.single-card-footer{display:flex;justify-content:flex-end;align-items:center;padding:8px 18px;border-top:1px solid var(--l12-ui-line,#374147)}.single-card-footer>button{box-sizing:border-box;min-width:88px;min-height:44px;padding:0 18px;border:1px solid var(--l12-ui-line,#374147);background:var(--l12-ui-panel,#0b1116);color:var(--l12-ui-text,#eff2ef);font-size:15px;font-weight:900}.single-card-picker h2{margin:4px 0 0;font-size:22px}.single-card-picker small{color:var(--l12-ui-accent,#cfad43);font-size:12px;font-weight:900;letter-spacing:.08em}.single-card-picker>header button{width:38px;height:38px;border:1px solid var(--l12-ui-line-strong,#48545c);background:var(--l12-ui-control,#080d11);color:#fff;font-size:26px}.single-card-filters{display:grid;grid-template-columns:minmax(220px,2fr) repeat(5,minmax(92px,1fr));gap:8px;padding:12px;border-bottom:1px solid var(--l12-ui-line,#303a40)}.single-card-filters input,.single-card-filters select{min-width:0;padding:9px;border:1px solid var(--l12-ui-line-strong,#445159);background:var(--l12-ui-control,#070c10);color:#fff}.single-card-result{margin:0;padding:8px 14px;color:var(--l12-ui-text-muted,#87959b);font-size:12px}.single-card-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(126px,1fr));gap:11px;overflow:auto;padding:14px;align-content:start}.single-card-result-card{display:flex;min-width:0;flex-direction:column;gap:6px;padding:8px;border:1px solid var(--l12-ui-line,#39464d);border-radius:var(--l12-ui-radius-sm,3px);background:var(--l12-ui-panel-raised,#111a21);color:#fff}.single-card-result-card:hover,.single-card-result-card:focus-within{border-color:var(--l12-ui-accent,#e1bd50);box-shadow:0 0 14px #c598383d}.single-card-image{display:grid;width:100%;height:auto;aspect-ratio:5/7;padding:0;overflow:hidden;border:0;background:#050708;place-items:center}.single-card-result-card.horizontal .single-card-image{aspect-ratio:8/5}.single-card-image img,.single-card-image :deep(.l12-card-image){width:100%;height:100%;object-fit:contain}.single-card-result-card>b,.single-card-result-card>small,.single-card-result-card>span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.single-card-result-card>span{color:var(--l12-ui-text-muted,#93a0a6);font-size:12px}.single-card-actions{display:flex;gap:6px;margin-top:auto}.single-card-actions button{min-height:34px;flex:1;border:1px solid var(--l12-ui-line-strong,#536168);background:var(--l12-ui-control,#080d11);color:#fff;font-weight:900}.single-card-actions button:last-child{border-color:var(--l12-ui-accent-line,#9e7e3d);color:var(--l12-ui-accent,#e1bd50)}.single-card-empty{grid-column:1/-1;color:var(--l12-ui-text-muted,#87959b);text-align:center}@media(max-width:760px){.single-card-picker-mask{padding:max(6px,env(safe-area-inset-top)) max(6px,env(safe-area-inset-right)) max(6px,env(safe-area-inset-bottom)) max(6px,env(safe-area-inset-left))}.single-card-picker{width:100%;height:100%;max-height:100%;border-radius:0}.single-card-filters{grid-template-columns:1fr 1fr}.single-card-filters input{grid-column:1/-1}.single-card-grid{grid-template-columns:repeat(auto-fill,minmax(104px,1fr));gap:7px;padding:9px}}
</style>

<style scoped>
/* Both ordinary touch pages and the logical mobile canvas use this compact
   picker. Filters pan as one 44px row, leaving the card grid a scroll viewport. */
@media (pointer: coarse) and (max-width: 900px) {
  .single-card-picker-mask { --picker-mobile: 1; }
}
:global(html[data-l12-mobile=true]) .single-card-picker-mask { --picker-mobile: 1; }
.single-card-picker-mask { container-name: single-picker; container-type: normal; }
@container single-picker style(--picker-mobile: 1) {
  .single-card-picker {
    box-sizing: border-box;
    min-width: 0;
    width: min(100%, var(--l12-mobile-dialog-width, 94vw));
    height: min(100%, var(--l12-mobile-dialog-height, 90dvh));
    max-width: 100%;
    max-height: 100%;
    font-size: var(--l12-dialog-copy, .8125rem);
  }
  .single-card-picker > header { min-height: 44px; padding: 4px 7px; gap: 6px; }
  .single-card-picker > header > div { min-width: 0; }
  .single-card-picker > header small { display: none; }
  .single-card-picker h2 { margin: 0; font-size: var(--l12-dialog-title, 1rem); overflow-wrap: anywhere; }
  .single-card-picker > header button { width: 44px; height: 44px; flex: 0 0 44px; font-size: 1.125rem; }
  .single-card-filters { display: flex; min-width: 0; max-width: 100%; gap: 5px; overflow-x: auto; padding: 4px 7px; }
  .single-card-filters :is(input,select) { min-height: 44px; min-width: 108px; flex: 0 0 108px; padding: 5px; font-size: .875rem; }
  .single-card-filters input { flex-basis: 180px; }
  .single-card-result { padding: 3px 7px; font-size: .6875rem; }
  .single-card-grid { grid-template-columns: repeat(auto-fill,minmax(min(100%,108px),1fr)); gap: 6px; padding: 6px; }
  .single-card-result-card { gap: 4px; padding: 4px; }
  .single-card-result-card .single-card-image { height: 112px; min-height: 44px; aspect-ratio: auto; }
  .single-card-result-card > :is(small,span) { font-size: .6875rem; }
  .single-card-actions button { min-width: 44px; min-height: 44px; font-size: .8125rem; }
}

/* Title is only exposed to assistive technology. Only the results scroll vertically. */
.single-card-picker .single-card-footer { grid-row: 4; box-sizing: border-box; padding: 7px 12px; gap: 8px; background: #0c161d }
.single-card-picker .single-card-footer > button { min-width: 76px; padding: 0 12px; color: #d5e3e6 }
.single-card-picker .single-card-result { color: #a9bec4 }
.single-card-picker .single-card-grid { min-width: 0; min-height: 0; overscroll-behavior: contain; padding-top: 4px }
.single-card-grid .single-card-result-card {
  gap: 3px;
  background: transparent;
  border-color: transparent;
  border-radius: 0;
  box-shadow: none;
}
.single-card-grid .single-card-result-card:is(:hover,:focus-within) {
  background: linear-gradient(0deg,#18323b,transparent);
  box-shadow: inset 0 -2px #63c8c7;
}
.single-card-grid .single-card-result-card > b {
  line-height: 1.3;
  white-space: normal;
  overflow-wrap: anywhere;
}
.single-card-grid .single-card-result-card > small { color: #c8b47d; letter-spacing: 0 }
.single-card-result-card .single-card-actions button {
  padding-inline: 3px;
  color: #bad6d8;
  border-color: transparent;
  background: #13242b;
}
.single-card-result-card .single-card-actions button:last-child {
  background: linear-gradient(#29302a,#201f19);
  color: #ebca77;
  border-color: #78663f;
}
.single-card-picker :is(button,input,select):focus-visible { outline: 2px solid #ffe0a0; outline-offset: -2px }
.single-card-picker .single-card-filters :is(input,select) { background: #0a131a; color: #e0edef }
@media (max-width: 760px), (max-height: 500px) {
  .single-card-picker-mask { grid-template-columns: minmax(0,1fr); grid-template-rows: minmax(0,1fr) }
  .single-card-picker .single-card-filters {
    display: flex;
    min-width: 0;
    gap: 6px;
    overflow-x: auto;
    padding-block: 4px;
  }
  .single-card-picker .single-card-filters input { flex: 0 0 184px; font-size: 16px }
  .single-card-picker .single-card-filters select { flex: 0 0 114px }
  .single-card-picker .single-card-filters :is(input,select) { min-height: 44px }
  .single-card-picker .single-card-footer { padding: 4px 8px }
}
@media (max-height: 440px) {
  .single-card-picker-mask { padding-block: 6px }
  .single-card-picker-mask .single-card-picker { height: 100%; max-height: 100% }
  .single-card-picker .single-card-result { padding-block: 2px }
  .single-card-picker .single-card-result-card .single-card-image { height: clamp(54px,calc(100dvh - 260px),104px) }
  .single-card-picker .single-card-result-card { gap: 2px; padding-block: 1px }
}
</style>

<style src="./site/pickerSurfaces.css"></style>
<style src="./site/pickerSurfaces.mobile.css"></style>
