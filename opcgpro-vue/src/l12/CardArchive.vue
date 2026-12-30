<script setup lang="ts">
import { cardEffect, cardTitle } from './i18n/useCardText'
import { preferred, ruleText, ui } from './i18n/language'
import { matchesCardLookup } from './cardLookup'
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { cardTypeFilterKey, cardTypeLabel, isHorizontalCardType } from './cardPresentation'
import { compareArchiveVersions, groupArchiveCards, type LogicalArchiveCard } from './cardArchiveVersions'
import { displayCardNumber, filterableCardCost, loadCardArchiveCatalog, normalizeCardPresentation, type DeckCard } from './decks'
import { factionLabel, isOfficialFaction, normalizeFactionKey } from './factionPresentation'
import { cardErrataForCard, type CardErrataRecord } from './data/cardErrata'
import MobileDeferredCardImage from './MobileDeferredCardImage.vue'
import CardDetailContent from './CardDetailContent.vue'
import { alternateArtApi, type AlternateArt, type AlternateArtProduct } from './platform'
import MobileFilterSheet from './site/MobileFilterSheet.vue'

type CatalogCard = DeckCard & { galleryStandalone?: boolean; artist?: string; thumbnailUrl?: string }
type ArchivePage = 'catalog' | 'gallery'

const typeLabels: Record<string, string> = {
  legion: '军团', tactic: '战术（主动／反击）', rune: '士气卡', artifact: '圣物',
  divinity: '主城', master: '主宰', destruction: '天灾',
  token: '衍生卡', trial: '试炼卡', unknown: '待识别', 'gallery-card': '联动卡',
}
const factionLabels: Record<string, string> = {
  universal: '通用', tianting: '天廷', gaotianyuan: '高天原',
  asgard: '阿斯加德', taiyangcheng: '太阳城',
  olympus: '奥林匹斯', otherworld: '彼界',
}

// Gallery membership is intentionally auditable. Alternate art must match one
// of the approved ID shapes and come from the presentation archive, except for
// S02-05C1A, whose explicit product/lookup registration predates that archive.
// The Olympus B face is a separate rules identity, never gallery artwork.
const galleryVariantPatterns = [
  /^S\d{2}-\d{4}[a-z]$/,
  /^S\d{2}-\d{2}[CM]\d+A$/,
  /^ST\d{2}-C1st$/,
]
const cards = ref<CatalogCard[]>([])
const galleryArts = ref<AlternateArt[]>([])
const regularGalleryCards = ref<AlternateArt[]>([])
const galleryFilterProducts = ref<AlternateArtProduct[]>([])
const loading = ref(true)
const loadError = ref('')
const page = ref<ArchivePage>('catalog')
const query = ref('')
const type = ref('all')
const faction = ref('all')
const cost = ref('all')
const disaster = ref('all')
const product = ref('all')
type ArchiveSort = 'number' | 'cost' | 'troops' | 'name' | 'product'
const catalogSort = ref<ArchiveSort>('number')
const gallerySort = ref<ArchiveSort>('product')
const sort = computed({
  get: () => page.value === 'gallery' ? gallerySort.value : catalogSort.value,
  set: (value: ArchiveSort) => { if (page.value === 'gallery') gallerySort.value = value; else catalogSort.value = value },
})
const filtersOpen = ref(false)
const selectedLogicalId = ref('')
const selectedVersionId = ref('')
const selectedGalleryId = ref('')
const modalCard = ref<CatalogCard | null>(null)
const modalVersions = ref<CatalogCard[]>([])
const modalCloseButton = ref<HTMLButtonElement | null>(null)
let modalTrigger: HTMLElement | null = null

function alternateArtArchiveName(baseName: string, artName: string) {
  const normalizedBase = baseName.trim()
  const normalizedArt = artName.trim()
  return !normalizedArt || normalizedArt.localeCompare(normalizedBase, 'zh-CN', { sensitivity: 'accent' }) === 0
    ? normalizedBase
    : `${normalizedBase} · ${normalizedArt}`
}

function projectedUploadedArt(art: AlternateArt, gallery = false): CatalogCard | null {
  if (art.kind === 'gallery-card') {
    if (!gallery) return null
    return normalizeCardPresentation({
      id: `GALLERY-${art.id}`,
      number: art.artCode || `GALLERY-${art.id.slice(0, 8)}`,
      nameZh: art.displayName,
      cardType: art.cardInformation?.cardType || 'gallery-card',
      product: '',
      faction: art.cardInformation?.faction || '',
      cost: art.cardInformation?.cost ?? undefined,
      troops: art.cardInformation?.troops ?? undefined,
      hp: art.cardInformation?.hp ?? undefined,
      disasterLevel: art.cardInformation?.disasterLevel ?? undefined,
      trialValue: art.cardInformation?.trialValue ?? undefined,
      deckLimit: art.cardInformation?.deckLimit ?? undefined,
      profession: art.cardInformation?.profession || undefined,
      isCounterTactic: art.cardInformation?.isCounterTactic ?? undefined,
      imageUrl: art.imageUrl,
      thumbnailUrl: art.thumbnailUrl,
      rarity: art.rarities?.map(item => item.name).join(' / ') || undefined,
      traits: art.cardInformation?.traits ?? [],
      effect: art.effect || '',
      artist: art.artist || undefined,
      collaboration: art.collaboration || undefined,
      products: art.products?.map(item => item.name) ?? (art.productName ? [art.productName] : []),
      galleryStandalone: true,
    } as CatalogCard)
  }
  const base = regularDisplayCards.value.find(card => card.id === art.baseCardId)
  if (!base || art.builtIn) return null
  return {
    ...base,
    id: `ALT-${gallery ? art.artCode || art.id : art.id}`,
    number: art.artCode || `ALT-${art.id.slice(0, 8)}`,
    nameZh: gallery ? alternateArtArchiveName(base.nameZh, art.displayName) : base.nameZh,
    imageUrl: art.imageUrl,
    thumbnailUrl: art.thumbnailUrl,
    archiveBaseCardId: base.id,
    products: art.products?.map(item => item.name) ?? (art.productName ? [art.productName] : base.products),
    rarity: art.rarities != null ? art.rarities.map(item => item.name).join(' / ') || undefined : base.rarity,
    artist: art.artist || undefined,
    collaboration: art.collaboration || undefined,
  }
}
function withRegularGalleryMetadata(card: CatalogCard): CatalogCard {
  const overlay = regularGalleryCards.value.find(item => item.baseCardId === card.id || item.cardImageId === card.id)
  if (!overlay) return card
  return {
    ...card,
    imageUrl: overlay.imageUrl || card.imageUrl,
    thumbnailUrl: overlay.thumbnailUrl || card.thumbnailUrl,
    products: overlay.products !== undefined && overlay.products !== null
      ? overlay.products.map(item => item.name)
      : card.products,
    rarity: overlay.rarities !== undefined && overlay.rarities !== null
      ? overlay.rarities.map(item => item.name).join(' / ') || undefined
      : card.rarity,
    artist: overlay.artist || undefined,
    collaboration: overlay.collaboration || undefined,
  }
}
const regularDisplayCards = computed(() => cards.value.map(withRegularGalleryMetadata))
// The archive is a public catalog: every active alternate art may be previewed here.
// Deck saving and match startup continue to validate ownership on the server.
const catalogAlternateArts = computed(() => galleryArts.value)
const catalogCards = computed(() => [
  ...regularDisplayCards.value,
  ...catalogAlternateArts.value.map(art => projectedUploadedArt(art)).filter((card): card is CatalogCard => Boolean(card)),
])
const logicalCards = computed(() => groupArchiveCards(catalogCards.value))
function withGalleryMetadata(card: CatalogCard): CatalogCard {
  const overlay = galleryArts.value.find(art => art.builtIn && (art.cardImageId === card.id || art.artCode === card.id))
  if (!overlay) return card
  return {
    ...card,
    imageUrl: overlay.imageUrl || card.imageUrl,
    thumbnailUrl: overlay.thumbnailUrl || card.thumbnailUrl,
    products: overlay.products != null
      ? overlay.products.map(item => item.name)
      : overlay.productName ? [overlay.productName] : card.products,
    rarity: overlay.rarities != null
      ? overlay.rarities.map(item => item.name).join(' / ') || undefined
      : card.rarity,
    artist: overlay.artist || undefined,
    collaboration: overlay.collaboration || undefined,
  }
}
const galleryCards = computed(() => {
  const legacy = regularDisplayCards.value.filter(isGalleryVariant).map(withGalleryMetadata)
  const uploaded = galleryArts.value.map(art => projectedUploadedArt(art, true))
    .filter((card): card is CatalogCard => Boolean(card))
  return [...legacy, ...uploaded].sort(compareArchiveVersions)
})
function archiveListImageUrl(card: DeckCard) {
  const thumbnail = (card as CatalogCard).thumbnailUrl?.trim() ?? ''
  return /^\/api\/site\/media\/[a-f0-9]{32}\/thumbnail\/[a-f0-9]{64}\.webp$/.test(thumbnail)
    ? thumbnail : card.imageUrl
}
// The public gallery registry is the sole product configuration for both
// filter choices and default artwork ordering. Product article publication is
// a separate system and must not supply another client-side visibility gate.
const displayedGalleryProducts = computed(() => galleryFilterProducts.value
  .map((item, index) => ({ item, index }))
  .filter(({ item }) => item.active !== false && item.showInGalleryFilter !== false)
  .sort((left, right) => (left.item.releaseOrder ?? 0) - (right.item.releaseOrder ?? 0)
    || left.index - right.index)
  .map(({ item }) => item))
const productOptions = computed(() => [...new Set(displayedGalleryProducts.value.map(item => item.name))])

onMounted(async () => {
  window.addEventListener('keydown', onWindowKeydown)
  try {
    const [catalog, arts, presentation] = await Promise.all([
      loadCardArchiveCatalog(),
      alternateArtApi.gallery(),
      alternateArtApi.presentationCatalog(),
    ])
    cards.value = catalog
    galleryArts.value = arts
    regularGalleryCards.value = presentation.regularCards
    galleryFilterProducts.value = presentation.filterProducts
    const first = logicalCards.value[0]
    if (first) selectLogical(first)
    selectedGalleryId.value = galleryCards.value[0]?.id ?? ''
  } catch (error) {
    loadError.value = error instanceof Error ? error.message : '卡牌图鉴加载失败'
  } finally {
    loading.value = false
  }
})

onBeforeUnmount(() => {
  window.removeEventListener('keydown', onWindowKeydown)
})

function hasCostDimension(card: CatalogCard) {
  return card.cardType !== 'master' && card.cost !== undefined
}

function withErrataProductLabels(card: CatalogCard, errata: readonly CardErrataRecord[]) {
  if (!card.products?.length || !errata.length) return card
  const errataProducts = new Set(errata.map(entry => entry.sourceProduct))
  return {
    ...card,
    products: card.products.map(name => errataProducts.has(name) ? `${name}（勘误收录）` : name),
  }
}

function isGalleryVariant(card: CatalogCard) {
  return card.id !== 'S02-05C1B'
    && galleryVariantPatterns.some(pattern => pattern.test(card.id))
    && (Boolean(card.archiveBaseCardId) || card.id === 'S02-05C1A')
}

function archiveLabel(card: CatalogCard) {
  return cardTitle(card) + ui('，按回车打开详情')
}

const catalogAliases: Record<string, string[]> = {
  'S02-0013': ['神圣枷锁'], 'ST01-10': ['暗度陳倉', '陳倉をひそかに渡る'],
  'ST04-10': ['侵掠如火'], 'ST01-06': ['刘邦', '劉邦'], 'S01-0416': ['小松姫'],
}

function matchesFilters(card: CatalogCard, keyword: string) {
  const matchesQuery = matchesCardLookup(card, keyword, displayCardNumber(card))
    || Boolean(catalogAliases[card.id]?.some(alias => alias.includes(keyword)))
    || (preferred.value !== 'zh' && (cardTitle(card).toLocaleLowerCase(preferred.value).includes(keyword)
      || cardEffect(card)?.toLocaleLowerCase(preferred.value).includes(keyword)))
  return matchesQuery
    && (type.value === 'all' || cardTypeFilterKey(card.cardType) === type.value)
    && (faction.value === 'all' || card.faction === faction.value)
    && (product.value === 'all' || card.products?.includes(product.value))
    && (cost.value === 'all' || (filterableCardCost(card) !== null
      && (cost.value === '7+' ? filterableCardCost(card)! >= 7 : filterableCardCost(card) === Number(cost.value))))
    && (disaster.value === 'all'
      || (disaster.value === 'none' ? !card.disasterLevel : card.disasterLevel === Number(disaster.value)))
}

const galleryProductRanks = computed(() => {
  const ranks = new Map<string, number>()
  displayedGalleryProducts.value.forEach((item, index) => { if (!ranks.has(item.name)) ranks.set(item.name, index) })
  return ranks
})
function compareVisibleCards(left: CatalogCard, right: CatalogCard) {
  if (sort.value === 'product') {
    const rank = (card: CatalogCard) => Math.min(Number.MAX_SAFE_INTEGER,
      ...(card.products ?? []).map(name => galleryProductRanks.value.get(name) ?? Number.MAX_SAFE_INTEGER))
    return rank(left) - rank(right) || left.number.localeCompare(right.number, 'zh-CN', { numeric: true })
      || left.id.localeCompare(right.id)
  }
  if (sort.value === 'name') return cardTitle(left).localeCompare(cardTitle(right), preferred.value === 'zh' ? 'zh-CN' : preferred.value)
  if (sort.value === 'cost') return (filterableCardCost(left) ?? 99) - (filterableCardCost(right) ?? 99) || left.number.localeCompare(right.number)
  if (sort.value === 'troops') return (right.troops ?? -1) - (left.troops ?? -1) || left.number.localeCompare(right.number)
  return left.number.localeCompare(right.number)
}

const filteredCatalog = computed(() => {
  const keyword = query.value.trim().toLocaleLowerCase('zh-CN')
  return logicalCards.value.filter(entry => entry.versions.some(card => matchesFilters(card, keyword)))
    .sort((a, b) => compareVisibleCards(a.defaultVersion, b.defaultVersion))
})

const filteredGallery = computed(() => {
  const keyword = query.value.trim().toLocaleLowerCase('zh-CN')
  return galleryCards.value.filter(card => matchesFilters(card, keyword)).sort(compareVisibleCards)
})
const types = computed(() => [...new Set((page.value === 'gallery' ? galleryCards.value : regularDisplayCards.value).map(card => cardTypeFilterKey(card.cardType)))]
  .filter(key => typeLabels[key]))
const factions = computed(() => {
  const cardsForPage = page.value === 'gallery' ? galleryCards.value : regularDisplayCards.value
  const available = new Set(cardsForPage.map(card => normalizeFactionKey(card.faction)).filter(isOfficialFaction))
  return [...available].sort((left, right) => {
    const leftRank = Object.keys(factionLabels).indexOf(left)
    const rightRank = Object.keys(factionLabels).indexOf(right)
    return (leftRank < 0 ? Number.MAX_SAFE_INTEGER : leftRank)
      - (rightRank < 0 ? Number.MAX_SAFE_INTEGER : rightRank)
      || factionLabel(left).localeCompare(factionLabel(right), 'zh-CN')
  })
})
const selectedLogical = computed(() => logicalCards.value.find(entry => entry.logicalId === selectedLogicalId.value) ?? null)
const selectedCatalogCard = computed(() => selectedLogical.value?.versions.find(card => card.id === selectedVersionId.value)
  ?? selectedLogical.value?.defaultVersion
  ?? null)
const selectedGalleryCard = computed(() => galleryCards.value.find(card => card.id === selectedGalleryId.value) ?? null)
const selected = computed(() => page.value === 'gallery' ? selectedGalleryCard.value : selectedCatalogCard.value)
const selectedErrata = computed(() => selected.value ? cardErrataForCard(selected.value.archiveBaseCardId ?? selected.value.id) : [])
const selectedDetailCard = computed(() => selected.value ? withErrataProductLabels(selected.value, selectedErrata.value) : null)
const modalErrata = computed(() => modalCard.value ? cardErrataForCard(modalCard.value.archiveBaseCardId ?? modalCard.value.id) : [])
const modalDetailCard = computed(() => modalCard.value ? withErrataProductLabels(modalCard.value, modalErrata.value) : null)
const modalVersionIndex = computed(() => modalCard.value
  ? modalVersions.value.findIndex(card => card.id === modalCard.value?.id)
  : -1)
const visibleCount = computed(() => page.value === 'gallery' ? filteredGallery.value.length : filteredCatalog.value.length)
const totalCount = computed(() => page.value === 'gallery' ? galleryCards.value.length : logicalCards.value.length)
const activeFilterCount = computed(() => [type.value, faction.value, product.value, cost.value, disaster.value]
  .filter(value => value !== 'all').length + (sort.value === 'number' ? 0 : 1))
const activeFilterSummary = computed(() => {
  const parts = [
    type.value !== 'all' ? typeLabels[type.value] : '',
    faction.value !== 'all' ? factionLabel(faction.value) : '',
    product.value !== 'all' ? product.value : '',
    cost.value !== 'all' ? `费用 ${cost.value}` : '',
    disaster.value !== 'all' ? `天灾 ${disaster.value}` : '',
    sort.value !== 'number' ? `按${sort.value === 'product' ? '产品' : sort.value === 'cost' ? '费用' : sort.value === 'troops' ? '兵力' : '名称'}排序` : '',
  ].filter(Boolean)
  return parts.length > 3 ? `${parts.slice(0, 3).join(' · ')} · +${parts.length - 3}` : parts.join(' · ')
})

function selectLogical(entry: LogicalArchiveCard) {
  if (selectedLogicalId.value === entry.logicalId) return
  selectedLogicalId.value = entry.logicalId
  selectedVersionId.value = entry.defaultVersion.id
}

function selectGallery(card: CatalogCard) {
  selectedGalleryId.value = card.id
}

function usesCompactArchiveLayout() {
  return window.matchMedia('(max-width: 900px), (max-height: 640px)').matches
}

function selectLogicalFromPointer(entry: LogicalArchiveCard, event: Event) {
  selectLogical(entry)
  if (usesCompactArchiveLayout()) openDetail(displayedVersion(entry), event, entry.versions)
}

function selectGalleryFromPointer(card: CatalogCard, event: Event) {
  selectGallery(card)
  if (usesCompactArchiveLayout()) openDetail(card, event)
}

function displayedVersion(entry: LogicalArchiveCard) {
  if (selectedLogicalId.value !== entry.logicalId) return entry.defaultVersion
  return entry.versions.find(card => card.id === selectedVersionId.value) ?? entry.defaultVersion
}

function displayedVersionIndex(entry: LogicalArchiveCard) {
  const index = entry.versions.findIndex(card => card.id === displayedVersion(entry).id)
  return index < 0 ? 0 : index
}

function cycleVersion(entry: LogicalArchiveCard, direction: -1 | 1) {
  if (entry.versions.length < 2) return
  const nextIndex = (displayedVersionIndex(entry) + direction + entry.versions.length) % entry.versions.length
  selectedLogicalId.value = entry.logicalId
  selectedVersionId.value = entry.versions[nextIndex].id
}

function showPage(nextPage: ArchivePage) {
  page.value = nextPage
  if (nextPage === 'gallery' && !selectedGalleryCard.value) selectedGalleryId.value = galleryCards.value[0]?.id ?? ''
}

function openDetail(card: CatalogCard, trigger: Event, versions: readonly CatalogCard[] = []) {
  // Double-clicks originate on the artwork, but the enclosing card owns focus.
  modalTrigger = trigger.currentTarget instanceof HTMLElement
    ? trigger.currentTarget.closest<HTMLElement>('.archive-card')
    : null
  modalCard.value = card
  modalVersions.value = versions.length > 1 ? [...versions] : []
  nextTick(() => modalCloseButton.value?.focus())
}

function closeDetail() {
  modalCard.value = null
  modalVersions.value = []
  nextTick(() => {
    if (modalCard.value) return
    if (modalTrigger?.isConnected) modalTrigger?.focus()
    modalTrigger = null
  })
}

function modalCopy() {
  return modalCloseButton.value?.parentElement?.querySelector<HTMLElement>('.archive-modal-detail')
}

function cycleModalVersion(direction: -1 | 1) {
  if (!modalCard.value || modalVersions.value.length < 2) return
  const current = modalVersionIndex.value < 0 ? 0 : modalVersionIndex.value
  modalCard.value = modalVersions.value[(current + direction + modalVersions.value.length) % modalVersions.value.length]
  modalCopy()?.scrollTo({ top: 0 })
}

function onWindowKeydown(event: KeyboardEvent) {
  if (!modalCard.value || event.defaultPrevented || event.isComposing) return
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    closeDetail()
    return
  }
  if (event.key !== 'Tab') return
  const close = modalCloseButton.value
  const copy = modalCopy()
  if (!close || !copy) return
  if (event.target === document.body || event.target === (event.shiftKey ? close : copy)) {
    event.preventDefault()
    const target = event.shiftKey ? copy : close
    target.focus()
  }
}

function resetFilters() {
  query.value = ''
  type.value = faction.value = cost.value = disaster.value = product.value = 'all'
  sort.value = page.value === 'gallery' ? 'product' : 'number'
}
</script>

<template>
  <section class="card-archive grand-panel">
    <i class="corner tl"/><i class="corner tr"/><i class="corner bl"/><i class="corner br"/>
    <header class="archive-header">
      <div><p class="kicker">CARD CATALOG · ART GALLERY</p><h1>卡牌图鉴</h1></div>
      <div class="archive-count"><b>{{ visibleCount }}</b><span>/ {{ totalCount }} 张</span></div>
    </header>

    <div class="archive-tabs" role="tablist" aria-label="卡牌图鉴子页">
      <button id="archive-catalog-tab" type="button" role="tab" :aria-selected="page === 'catalog'" aria-controls="archive-results" :class="{ active: page === 'catalog' }" @click="showPage('catalog')">全卡池</button>
      <button id="archive-gallery-tab" type="button" role="tab" :aria-selected="page === 'gallery'" aria-controls="archive-results" :class="{ active: page === 'gallery' }" @click="showPage('gallery')">画廊</button>
    </div>

    <div class="archive-toolbar">
      <label class="archive-search"><span>搜索</span><input v-model="query" type="search" placeholder="卡名、编号或效果文字"/></label>
      <MobileFilterSheet v-model="filtersOpen" title="图鉴筛选与排序" :active-count="activeFilterCount" @reset="resetFilters">
        <div class="archive-filter-fields">
          <label><span>类型</span><select v-model="type" style="min-height:38px!important"><option value="all">全部类型</option><option v-for="key in types" :key="key" :value="key">{{ typeLabels[key] }}</option></select></label>
          <label><span>阵营</span><select v-model="faction" style="min-height:38px!important"><option value="all">全部阵营</option><option v-for="key in factions" :key="key" :value="key">{{ factionLabel(key) }}</option></select></label>
          <label><span>收录产品</span><select v-model="product" style="min-height:38px!important"><option value="all">全部产品</option><option v-for="value in productOptions" :key="value" :value="value">{{ value }}</option></select></label>
          <label><span>费用</span><select v-model="cost" style="min-height:38px!important"><option value="all">全部费用</option><option v-for="value in ['0','1','2','3','4','5','6','7+']" :key="value" :value="value">{{ value }}</option></select></label>
          <label><span>天灾等级</span><select v-model="disaster" style="min-height:38px!important"><option value="all">全部</option><option value="none">无</option><option v-for="value in [1,2,3,4,5,6,7,8]" :key="value" :value="String(value)">{{ value }}</option></select></label>
          <label><span>排序</span><select v-model="sort" style="min-height:38px!important"><option v-if="page === 'gallery'" value="product">产品</option><option value="number">编号</option><option value="cost">费用</option><option value="troops">兵力</option><option value="name">名称</option></select></label>
        </div>
        <template #apply-label>查看 {{ visibleCount }} 张结果</template>
      </MobileFilterSheet>
      <div class="archive-desktop-filters archive-filter-fields">
        <label><span>类型</span><select v-model="type"><option value="all">全部类型</option><option v-for="key in types" :key="key" :value="key">{{ typeLabels[key] }}</option></select></label>
        <label><span>阵营</span><select v-model="faction"><option value="all">全部阵营</option><option v-for="key in factions" :key="key" :value="key">{{ factionLabel(key) }}</option></select></label>
        <label><span>收录产品</span><select v-model="product"><option value="all">全部产品</option><option v-for="value in productOptions" :key="value" :value="value">{{ value }}</option></select></label>
        <label><span>费用</span><select v-model="cost"><option value="all">全部费用</option><option v-for="value in ['0','1','2','3','4','5','6','7+']" :key="value" :value="value">{{ value }}</option></select></label>
        <label><span>天灾等级</span><select v-model="disaster"><option value="all">全部</option><option value="none">无</option><option v-for="value in [1,2,3,4,5,6,7,8]" :key="value" :value="String(value)">{{ value }}</option></select></label>
        <label><span>排序</span><select v-model="sort"><option v-if="page === 'gallery'" value="product">产品</option><option value="number">编号</option><option value="cost">费用</option><option value="troops">兵力</option><option value="name">名称</option></select></label>
        <button class="archive-reset" @click="resetFilters">重置</button>
      </div>
    </div>
    <button v-if="activeFilterCount" type="button" class="archive-filter-summary" @click="filtersOpen = true">{{ activeFilterSummary }}</button>
    <div v-if="loading" class="archive-empty">正在载入卡牌数据…</div>
    <div v-else-if="loadError" class="archive-empty error">{{ loadError }}</div>
    <div v-else class="archive-workspace">
      <div id="archive-results" class="archive-grid" role="list" :aria-labelledby="page === 'gallery' ? 'archive-gallery-tab' : 'archive-catalog-tab'">
        <template v-if="page === 'catalog'">
          <article v-for="entry in filteredCatalog" :key="entry.logicalId" role="listitem" tabindex="0" class="archive-card"
            :aria-label="archiveLabel(displayedVersion(entry))"
            :class="[{ selected: selectedLogicalId === entry.logicalId, 'landscape-thumbnail': isHorizontalCardType(displayedVersion(entry).cardType) }, `faction-${displayedVersion(entry).faction}`]"
            @click="selectLogicalFromPointer(entry, $event)" @keydown.enter.prevent="selectLogical(entry); openDetail(displayedVersion(entry), $event, entry.versions)" @keydown.space.prevent="selectLogical(entry)">
            <div class="archive-card-image">
              <div class="archive-image-open" @dblclick.stop="openDetail(displayedVersion(entry), $event, entry.versions)">
                <MobileDeferredCardImage :card-id="displayedVersion(entry).id" :legacy-url="archiveListImageUrl(displayedVersion(entry))" :alt="cardTitle(displayedVersion(entry))"/>
              </div>
              <b v-if="hasCostDimension(displayedVersion(entry))" class="archive-cost">{{ displayedVersion(entry).cost }}</b>
              <b v-if="displayedVersion(entry).disasterLevel" class="archive-disaster">{{ displayedVersion(entry).disasterLevel }}</b>
              <b v-if="displayedVersion(entry).troops" class="archive-troops">{{ displayedVersion(entry).troops }}</b>
              <template v-if="entry.versions.length > 1">
                <button class="archive-version-arrow previous" type="button" aria-label="上一版本" title="上一版本" @click.stop="cycleVersion(entry, -1)" @keydown.enter.stop @keydown.space.stop>‹</button>
                <button class="archive-version-arrow next" type="button" aria-label="下一版本" title="下一版本" @click.stop="cycleVersion(entry, 1)" @keydown.enter.stop @keydown.space.stop>›</button>
                <b class="archive-version-count">{{ displayedVersionIndex(entry) + 1 }}/{{ entry.versions.length }}</b>
              </template>
            </div>
            <span :title="cardTitle(displayedVersion(entry))">{{ cardTitle(displayedVersion(entry)) }}</span><small>{{ displayCardNumber(displayedVersion(entry)) }} · {{ cardTypeLabel(displayedVersion(entry).cardType, displayedVersion(entry).isCounterTactic) }}</small>
          </article>
          <div v-if="!filteredCatalog.length" class="archive-empty">没有符合条件的卡牌。</div>
        </template>

        <template v-else>
          <article v-for="card in filteredGallery" :key="card.id" role="listitem" tabindex="0" class="archive-card archive-gallery-card"
            :aria-label="archiveLabel(card)"
            :class="[{ selected: selectedGalleryId === card.id, 'landscape-thumbnail': isHorizontalCardType(card.cardType) }, `faction-${card.faction}`]"
            @click="selectGalleryFromPointer(card, $event)" @keydown.enter.prevent="selectGallery(card); openDetail(card, $event)" @keydown.space.prevent="selectGallery(card)">
            <div class="archive-card-image">
              <div class="archive-image-open" @dblclick.stop="openDetail(card, $event)">
                <MobileDeferredCardImage :card-id="card.id" :legacy-url="archiveListImageUrl(card)" :alt="cardTitle(card)"/>
              </div>
              <b v-if="hasCostDimension(card)" class="archive-cost">{{ card.cost }}</b>
              <b v-if="card.disasterLevel" class="archive-disaster">{{ card.disasterLevel }}</b>
              <b v-if="card.troops" class="archive-troops">{{ card.troops }}</b>
            </div>
            <span :title="cardTitle(card)">{{ cardTitle(card) }}</span><small>{{ displayCardNumber(card) }} · {{ card.galleryStandalone ? ui('联动卡') : `${ui('异画')} · ${ui(cardTypeLabel(card.cardType, card.isCounterTactic))}` }}</small>
          </article>
          <div v-if="!filteredGallery.length" class="archive-empty">没有符合条件的异画。</div>
        </template>
      </div>

      <aside v-if="selectedDetailCard" class="archive-detail">
        <CardDetailContent :card="selectedDetailCard">
          <template #catalog-extra>
            <section v-if="selectedErrata.length" class="archive-effect archive-errata" data-card-errata>
              <b>勘误记录</b>
              <article v-for="entry in selectedErrata" :key="entry.id">
                <p class="l12-effect-body">{{ ruleText(entry.previousEffect) }}</p>
              </article>
            </section>
          </template>
        </CardDetailContent>
      </aside>
    </div>

    <Teleport to="body">
      <div v-if="modalCard" class="archive-modal-backdrop" @click.self="closeDetail">
        <section class="archive-modal" :class="{ 'has-versions': modalVersions.length > 1 }" :data-reader-faction="normalizeFactionKey(modalCard.faction)" role="dialog" aria-modal="true" aria-labelledby="archive-modal-title" @keydown="onWindowKeydown">
          <button ref="modalCloseButton" class="archive-modal-close" type="button" aria-label="关闭卡牌详情" @click="closeDetail">×</button>
          <div v-if="modalDetailCard && modalVersions.length > 1" class="archive-version-tools" role="group" aria-label="卡牌版本">
            <button class="archive-modal-version-arrow previous" type="button" aria-label="大图上一版本" title="上一版本" @click="cycleModalVersion(-1)">‹</button>
            <b class="archive-modal-version-count" aria-live="polite">{{ modalVersionIndex + 1 }}/{{ modalVersions.length }}</b>
            <button class="archive-modal-version-arrow next" type="button" aria-label="大图下一版本" title="下一版本" @click="cycleModalVersion(1)">›</button>
          </div>
          <CardDetailContent v-if="modalDetailCard" :card="modalDetailCard" layout="modal" title-id="archive-modal-title" focusable-copy>
            <template #catalog-extra>
              <section v-if="modalErrata.length" class="archive-effect archive-errata" data-card-errata>
                <b>勘误记录</b>
                <article v-for="entry in modalErrata" :key="entry.id">
                  <p class="l12-effect-body">{{ ruleText(entry.previousEffect) }}</p>
                </article>
              </section>
            </template>
          </CardDetailContent>
        </section>
      </div>
    </Teleport>
  </section>
</template>

<style scoped>
.archive-card{border-color:transparent;background:transparent}
.archive-card:hover{transform:none;border-color:transparent;background:#55c7ce0d;box-shadow:none}
.archive-card.selected{border-color:var(--cyan);background:#55c7ce12;box-shadow:none}
.archive-card:focus-visible{outline:2px solid #78e5e8;outline-offset:-2px}
.archive-card>small{color:#a3b1b4}

.archive-workspace{grid-template-columns:minmax(0,1fr) var(--l12-card-detail-sidebar-width,274px)}
.archive-card-image{box-sizing:border-box;display:grid;min-width:0;min-height:0;place-items:stretch}
.archive-image-open,
.archive-image-open :deep(.mobile-deferred-card-image),
.archive-image-open :deep(.l12-card-image),
.archive-image-open :deep(.l12-card-image__img){box-sizing:border-box;min-width:0;min-height:0;width:100%;height:100%}
.archive-image-open :deep(.l12-card-image__img){object-fit:contain!important;object-position:center!important}
:global(.archive-card.landscape-thumbnail .archive-card-image){aspect-ratio:8/5}
/* Only archive readers use this treatment. The editor and battle inspectors
   share CardDetailContent but keep their own layout and visual hierarchy. */
.archive-detail { min-width:0;background:none }
.archive-detail :deep(.archive-detail-image),
.archive-modal :deep(.archive-modal-image) {
  border:0;
  background:none;
  box-shadow:0 4px 18px #0008;
}
:is(.archive-detail,.archive-modal) :deep(.card-detail-copy) {
  min-width:0;
  overflow-wrap:anywhere;
}
:is(.archive-detail,.archive-modal) :deep(.archive-tags) {
  flex-wrap:wrap;
  gap:6px 0;
}
:is(.archive-detail,.archive-modal) :deep(.archive-tags span) {
  padding:0 10px 0 0;
  border:0;
  background:none;
  color:#c5d2d5;
}
:is(.archive-detail,.archive-modal) :deep(.archive-tags span + span) {
  padding-left:10px;
  border-left:1px solid #52727d;
}
:is(.archive-detail,.archive-modal) :deep(dl) {
  grid-template-columns:repeat(2,minmax(0,1fr));
  gap:0;
  margin-bottom:0;
  background:none;
}
:is(.archive-detail,.archive-modal) :deep(dl > *) {
  background:none;
  border-bottom:1px solid #9bbec52e;
}
:is(.archive-detail,.archive-modal) :deep(dt) { color:#a9babe }
:is(.archive-detail,.archive-modal) :deep(dl + .archive-effect) { border-top:0 }
.archive-modal-backdrop { background:#02070cbd;backdrop-filter:blur(6px) }
.archive-modal {
  box-sizing: border-box;
  container-type: size;
  grid-template-rows: minmax(0, 1fr);
  border: 0;
  border-top: 1px solid #69878b;
  background: linear-gradient(140deg,#1b2d35,#0a141b 80%);
  box-shadow: 0 20px 80px #000b;
  width: min(1040px, 100%);
  height: min(820px, calc(100dvh - 56px));
  max-height: min(820px, calc(100dvh - 56px));
  overflow: hidden;
}
.archive-modal::before { content:none }
.archive-modal-close {
  top:8px;
  right:8px;
  width:44px;
  height:44px;
  border:0;
  background:#14313bf2;
  color:#cff3f5;
  font-size:24px;
}
.archive-version-tools {
  position:absolute; z-index:3; right:62px; top:8px;
  display:flex; align-items:center; gap:4px;
}
.archive-version-tools :is(.archive-modal-version-arrow,.archive-modal-version-count) {
  position:static; transform:none; margin:0;
}
.archive-version-tools .archive-modal-version-arrow { width:44px; height:44px; font-size:30px; line-height:1 }
.archive-version-tools .archive-modal-version-count { min-width:42px; padding:4px; text-align:center }
.archive-modal-close:hover { background:#205f65;color:#fff }
.archive-modal .archive-modal-close:focus-visible,
.archive-modal .archive-modal-version-arrow:focus-visible,
.archive-modal :deep(.archive-modal-detail:focus-visible) {
  outline:2px solid #f2d68a;
  outline-offset:2px;
}
.archive-modal :deep(.archive-modal-image) {
  width: min(100%, 480px, calc((100dvh - 112px) * 5 / 7));
  max-height: none;
  margin-inline: auto;
}
.archive-modal :deep(.archive-modal-image.horizontal) {
  width: min(100%, 560px, calc((100dvh - 112px) * 8 / 5));
}
.archive-modal :deep(.archive-modal-detail) {
  min-height: 0;
  margin-block-start: 30px;
  padding-block-start: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
}
.archive-modal :deep(.archive-modal-detail h2) { margin-right:0 }
@media (max-width: 760px) {
  .archive-modal-backdrop {
    padding:
      max(10px, env(safe-area-inset-top))
      max(10px, env(safe-area-inset-right))
      max(10px, env(safe-area-inset-bottom))
      max(10px, env(safe-area-inset-left));
  }
  .archive-modal {
    grid-template-columns: minmax(0, 1fr);
    grid-template-rows: auto minmax(0, 1fr);
    padding-top: 26px;
    width: 100%;
    height: min(820px, calc(100dvh - 20px));
    max-height: calc(100dvh - 20px);
  }
  .archive-modal :deep(.archive-modal-image) {
    width: min(68vw, 330px, calc(48dvh * 5 / 7));
    /* Leave the 44px close target clear of the top corner of portrait art. */
    max-width: calc(100% - 76px);
    max-height: none;
  }
  .archive-modal :deep(.archive-modal-image.horizontal) {
    width: min(100%, 86vw, 480px, calc(48dvh * 8 / 5));
    max-width: 100%;
    margin-block-start: 30px;
  }
  .archive-modal :deep(.archive-modal-detail) {
    margin-block-start: 0;
    padding: 0 12px 12px 4px;
    scrollbar-gutter: stable;
  }
}
@media (max-width:479px), (max-width:760px) and (min-height:481px) {
  .archive-modal.has-versions { padding-top: 60px }
  .archive-modal.has-versions :deep(.archive-modal-image.horizontal) { margin-block-start: 0 }
}
@media (min-width: 761px) and (max-height: 640px) {
  .archive-modal-backdrop {
    padding:
      max(10px, env(safe-area-inset-top))
      max(10px, env(safe-area-inset-right))
      max(10px, env(safe-area-inset-bottom))
      max(10px, env(safe-area-inset-left));
  }
  .archive-modal {
    gap: 18px;
    width: 100%;
    height: calc(100dvh - 20px);
    max-height: calc(100dvh - 20px);
    padding: 14px;
  }
  .archive-modal :deep(.archive-modal-image) {
    width: min(100%, 480px, calc((100dvh - 48px) * 5 / 7));
  }
  .archive-modal :deep(.archive-modal-image.horizontal) {
    width: min(100%, 560px, calc((100dvh - 48px) * 8 / 5));
  }
  .archive-modal :deep(.archive-modal-detail) {
    margin-block-start: 44px;
    padding: 0 8px 8px 0;
  }
}
@media (min-width: 480px) and (max-width: 760px) and (max-height: 480px) {
  .archive-modal {
    grid-template-columns: minmax(0,1fr) minmax(0,1fr);
    grid-template-rows: minmax(0,1fr);
    padding: 12px;
  }
  .archive-modal :deep(.archive-modal-image),
  .archive-modal :deep(.archive-modal-image.horizontal) {
    width: 100%;
    margin-block: auto;
  }
  .archive-modal :deep(.archive-modal-detail) {
    margin-block-start: 44px;
    padding: 0 4px 4px;
  }
}
/* Short windows need a full row for the controls and separate art and
   reading columns, even below the normal two-column width. */
@media (max-width:479px) and (max-height:430px) {
  .archive-modal {
    grid-template-columns: minmax(0, 42%) minmax(0, 1fr);
    grid-template-rows: minmax(0, 1fr);
    gap: 8px;
    padding: 60px 8px 8px;
  }
  .archive-modal :deep(.archive-modal-image),
  .archive-modal :deep(.archive-modal-image.horizontal) { width: 100%; margin-block: auto }
  .archive-modal :deep(.archive-modal-detail) { margin: 0; padding: 4px; scrollbar-gutter: auto }
}
@media (min-width: 761px), (min-width: 480px) and (max-height: 480px) {
  .archive-modal.has-versions :deep(.archive-modal-detail) { margin-top: max(44px, 58px - 2vw) }
}
@media (min-width: 761px), (min-width: 480px) and (max-height: 480px), (max-height:430px) {
  /* In two columns the viewport cap and safe-area padding can both reduce
     the actual height available to the image. Keep its full native ratio. */
  .archive-modal :deep(.archive-modal-image) { max-width:min(100%,calc(100cqh * 5 / 7)) }
  .archive-modal :deep(.archive-modal-image.horizontal) { max-width:min(100%,calc(100cqh * 8 / 5)) }
}
@media (max-width: 900px), (max-height: 640px) {
  /* SiteShell switches to the compact navigation for either a narrow width or
     a short usable height. The archive must follow the same geometry rule;
     otherwise a landscape phone keeps the desktop detail column and clips the
     lower part of card rows inside the fixed-height desktop surface. */
  :global(.card-archive) {
    height: auto;
    min-height: 100%;
    overflow: visible;
    padding: 14px;
  }
  :global(.archive-toolbar) {
    display: grid;
    grid-template-columns: minmax(0, 1fr) auto;
    align-items: end;
  }
  :global(.archive-search) { grid-column: auto; min-width: 0; }
  :global(.archive-desktop-filters) { display: none; }
  .archive-toolbar :deep(.mobile-filter-trigger) {
    display: inline-flex;
    min-height: 44px;
    align-items: center;
    justify-content: center;
  }
  :global(.archive-filter-summary) {
    display: block;
    width: 100%;
    min-height: 38px;
    margin-top: 8px;
    padding: 8px 10px;
    border: 1px solid #52636a;
    background: #101a20;
    color: #c7d8d6;
    font-size: 12px;
    font-weight: 800;
    text-align: left;
  }
  .archive-workspace {
    container-type: inline-size;
    grid-template-columns: minmax(0, 1fr);
    min-height: auto;
    flex: none;
  }
  .archive-detail { display: none; }
  :global(.archive-search input) { min-height: 38px !important; }
  .archive-grid { min-height: auto; max-height: none; overflow: visible; padding-right: 0; }
  .archive-grid { grid-template-columns: repeat(4, minmax(0, 1fr)); }
}
@container (max-width: 580px) {
  .archive-grid { grid-template-columns: repeat(3, minmax(0, 1fr)); }
}
@container (max-width: 380px) {
  .archive-grid { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>

<style scoped src="./browseControls.css"></style>

<style src="./collection.css"></style>
