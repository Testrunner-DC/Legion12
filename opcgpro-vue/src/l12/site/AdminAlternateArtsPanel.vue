<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { adminApi, adminSample, hasPermission, platformState, type AlternateArt, type AlternateArtAwardRule, type AlternateArtGrant, type AlternateArtGrantSearchPage, type AlternateArtProduct, type AlternateArtRarity, type AlternateArtRankedParticipantDispatchPreview, type AlternateArtSearchPage, type PlatformAccount, type SeasonCatalog, type SiteMedia } from '@/l12/platform'
import { loadDeckCatalog, type DeckCard } from '@/l12/decks'
import MediaUploadField from './MediaUploadField.vue'
import SiteMediaPicker from './SiteMediaPicker.vue'
import SingleCardPicker, { type SingleCardPickerItem } from '@/l12/SingleCardPicker.vue'
import CardImage from '@/l12/CardImage.vue'
import CatalogCardDetails from '@/l12/CatalogCardDetails.vue'
import AdminDrawer from './AdminDrawer.vue'
import AdminRiskActionDialog from './AdminRiskActionDialog.vue'
import AdminAccountPicker from './AdminAccountPicker.vue'
import { useAdminRiskAction } from './useAdminRiskAction'
import { sharedGalleryAdminPath, usesSharedGallery } from '@/l12/deploymentBase'
import { alternateArtRuleExplanation } from './alternateArtRuleExplanation'
import { isOfficialFaction, normalizeFactionKey } from '@/l12/factionPresentation'

const emit = defineEmits<{ notice: [value: string] }>()
const arts = ref<AlternateArt[]>([])
const awardRules = ref<AlternateArtAwardRule[]>([])
const catalog = ref<DeckCard[]>([])
const media = ref<SiteMedia[]>([])
const products = ref<AlternateArtProduct[]>([])
const rarities = ref<AlternateArtRarity[]>([])
const busy = ref(false)
const workspace = ref<'regular' | 'gallery' | 'rights'>(usesSharedGallery ? 'rights' : 'gallery')
const editorOpen = ref(false)
const regularEditorOpen = ref(false)
const rightsLoaded = ref(false)
const seasonCatalog = ref<SeasonCatalog | null>(null)
const seasonCatalogError = ref('')
const productDialogOpen = ref(false)
const productMergeDialogOpen = ref(false)
const productFilterDialogOpen = ref(false)
const productFilterPending = ref<Record<string, { request: number; value: boolean }>>({})
const productOrderDrafts = ref<Record<string, number>>({})
const detailCard = ref<(DeckCard & { galleryStandalone?: boolean; artist?: string }) | null>(null)
let productFilterRequest = 0
let rightsLoadRequest = 0
let grantSearchRequest = 0
const productSaving = ref(false)
const pendingProductId = ref('')
const editorSession = ref(0)
const productDialogContext = ref(0)
let productSaveRequest = 0
const productForm = reactive({ title: '' })
const managedProductForm = reactive({ id: '', name: '', active: true })
const managedProductSaving = ref(false)
const productMergeForm = reactive({ targetProductId: '', sourceProductIds: [] as string[] })
const rarityManagerOpen = ref(false)
const imageDialogOpen = ref(false)
const imageTarget = ref<AlternateArt | null>(null)
const imageMediaAssetId = ref('')
const artsLoaded = ref(false)
const registryBusy = ref(false)
const registryFilters = reactive({ name: '', artCode: '', baseCard: '' })
const registry = ref<AlternateArtSearchPage>({ items: [], total: 0, page: 1, pageSize: 20 })
const registryPages = computed(() => Math.max(1, Math.ceil(registry.value.total / registry.value.pageSize)))
const regularRegistryBusy = ref(false)
const regularRegistryLoaded = ref(false)
const regularRegistryFilters = reactive({ name: '', cardCode: '', productId: '' })
const regularRegistry = ref<AlternateArtSearchPage>({ items: [], total: 0, page: 1, pageSize: 20 })
const regularRegistryPages = computed(() => Math.max(1, Math.ceil(regularRegistry.value.total / regularRegistry.value.pageSize)))
const catalogName = ref(''), catalogCode = ref('')
const crossSearch = ref('')
const registryError = ref(''), regularError = ref('')
const metadata = ref('')
let registryGeneration = 0, regularGeneration = 0
async function searchBothCatalogs() {
  if (usesSharedGallery || registryBusy.value || regularRegistryBusy.value || !catalogName.value && !catalogCode.value) return
  Object.assign(regularRegistryFilters, { name: catalogName.value, cardCode: catalogCode.value, productId: '' })
  Object.assign(registryFilters, { name: catalogName.value, artCode: catalogCode.value, baseCard: '' })
  const label = [catalogName.value, catalogCode.value].filter(Boolean).join(' · ')
  await Promise.all([searchRegistry(), searchRegularRegistry()])
  if (registryBusy.value || regularRegistryBusy.value) return
  crossSearch.value = label
  if (!regularError.value && regularRegistry.value.total > 0 && !registry.value.total && workspace.value === 'gallery' && !editorOpen.value) workspace.value = 'regular'
}
const rightArea = ref<'history' | 'rules' | 'event' | 'season' | 'grant'>('history')
const grantError = ref('')
const rightsError = ref('')

const grantForm = reactive({ alternateArtId: '', accountId: '', sourceKind: 'manual' as AlternateArtGrant['sourceKind'], sourceReference: '' })
const grantFilters = reactive({ query: '', sourceKind: '', state: '' as '' | 'active' | 'revoked' })
const grantRegistryBusy = ref(false)
const grantRegistry = ref<AlternateArtGrantSearchPage>({ items: [], total: 0, page: 1, pageSize: 20 })
const grantRegistryPages = computed(() => Math.max(1, Math.ceil(grantRegistry.value.total / grantRegistry.value.pageSize)))
const artForm = reactive({ id: '', artCode: '', baseCardId: '', displayName: '', mediaAssetId: '', active: true,
  kind: 'alternate-art' as 'alternate-art' | 'gallery-card', effect: '', artist: '', collaboration: '', productIds: [] as string[], rarityIds: [] as string[], builtIn: false })
function emptyCardInformation() {
  return { cardType: '', faction: '', cost: '' as number | '', troops: '' as number | '', hp: '' as number | '',
    disasterLevel: '' as number | '', trialValue: '' as number | '', deckLimit: '' as number | '',
    profession: '', traits: '', isCounterTactic: '' as '' | 'true' | 'false' }
}
const cardInformationForm = reactive(emptyCardInformation())
const cardNumberFields = [
  { key: 'cost', label: '费用' }, { key: 'troops', label: '兵力' }, { key: 'hp', label: '血量' },
  { key: 'disasterLevel', label: '天灾等级' }, { key: 'trialValue', label: '试炼值' }, { key: 'deckLimit', label: '同名卡上限' },
] as const
function optionalCardInformation(): NonNullable<AlternateArt['cardInformation']> {
  const rawFaction = cardInformationForm.faction.trim()
  if (rawFaction && !isOfficialFaction(rawFaction))
    throw new Error('阵营只能填写六阵营或通用；联动与天灾不能填写在阵营字段')
  return {
    cardType: cardInformationForm.cardType || null, faction: rawFaction ? normalizeFactionKey(rawFaction) : null,
    cost: cardInformationForm.cost === '' ? null : cardInformationForm.cost,
    troops: cardInformationForm.troops === '' ? null : cardInformationForm.troops,
    hp: cardInformationForm.hp === '' ? null : cardInformationForm.hp,
    disasterLevel: cardInformationForm.disasterLevel === '' ? null : cardInformationForm.disasterLevel,
    trialValue: cardInformationForm.trialValue === '' ? null : cardInformationForm.trialValue,
    deckLimit: cardInformationForm.deckLimit === '' ? null : cardInformationForm.deckLimit,
    profession: cardInformationForm.profession || null,
    traits: cardInformationForm.traits.trim() ? [...new Set(cardInformationForm.traits.split(/[,，、\n]/).map(value => value.trim()).filter(Boolean))] : null,
    isCounterTactic: cardInformationForm.isCounterTactic === '' ? null : cardInformationForm.isCounterTactic === 'true',
  }
}
const regularForm = reactive({ cardId: '', cardCode: '', displayName: '', mediaAssetId: '', artist: '', collaboration: '',
  productIds: [] as string[], rarityIds: [] as string[] })
const rarityForm = reactive({ id: '', code: '', name: '', active: true })
const ruleForm = reactive({ id: '', alternateArtId: '', kind: 'rank-reached' as AlternateArtAwardRule['kind'], seasonId: '', eventId: '', masterId: '', minimumTierIndex: 0, active: true })
const eventAccountId = ref('')
const eventAccounts = ref<PlatformAccount[]>([])
const betaGrantForm = reactive({ alternateArtId: '', seasonId: '' })
const betaGrantPreview = ref<AlternateArtRankedParticipantDispatchPreview | null>(null)
const rankedParticipantScope = ref<'current' | 'specified'>('current')
const artPickerTarget = ref<'base' | 'grant' | 'participants' | 'rule' | null>(null)
const isSample = computed(() => usesSharedGallery && !!adminSample.revision)
const canWrite = computed(() => !isSample.value && hasPermission('admin.content.draft'))
const { riskAction, riskBusy, riskError, requestRiskAction, cancelRiskAction, confirmRiskAction } = useAdminRiskAction(() => {
  participantGeneration++; betaGrantPreview.value = null
})
const cardById = computed(() => new Map(catalog.value.map(card => [card.id, card])))
const artById = computed(() => new Map(arts.value.map(art => [art.id, art])))
const selectedArt = computed(() => artById.value.get(grantForm.alternateArtId))
const selectedParticipantArt = computed(() => artById.value.get(betaGrantForm.alternateArtId))
const selectedRuleArt = computed(() => artById.value.get(ruleForm.alternateArtId))
const ruleExplanation = computed(() => explainRule(ruleForm))
function explainRule(rule: Parameters<typeof alternateArtRuleExplanation>[0]) {
  return alternateArtRuleExplanation(rule, cardById.value.get(rule.masterId || '')?.nameZh)
}
const seasonOptions = computed(() => {
  const result: Array<{ id: string; label: string }> = []
  const seen = new Set<string>()
  const append = (id: string | undefined, name: string | undefined, role: string) => {
    const normalized = id?.trim() || ''
    if (!normalized || seen.has(normalized)) return
    seen.add(normalized)
    result.push({ id: normalized, label: `${role} · ${name?.trim() || normalized}（${normalized}）` })
  }
  append(seasonCatalog.value?.current.seasonId, seasonCatalog.value?.current.name, '当前赛季')
  append(seasonCatalog.value?.next?.seasonId, seasonCatalog.value?.next?.name, '下赛季草稿')
  seasonCatalog.value?.archives.forEach(item => append(item.seasonId, item.name, '历史赛季'))
  return result
})
const ruleSeasonOptions = computed(() => {
  const options = [...seasonOptions.value]
  const current = ruleForm.seasonId.trim()
  if (current && !options.some(item => item.id === current))
    options.unshift({ id: current, label: `原规则 · ${current}（赛季目录中不存在）` })
  return options
})
const basePickerItems = computed<SingleCardPickerItem[]>(() => catalog.value.map(card => ({ id: card.id, cardId: card.id,
  number: card.number, name: card.nameZh, nameZh: card.nameZh, cardImageId: card.id, cardType: card.cardType,
  faction: card.faction, product: card.product, cost: card.cost, disasterLevel: card.disasterLevel,
  effect: card.effect, detailCard: card })))
const artPickerItems = computed<SingleCardPickerItem[]>(() => arts.value.filter(art => art.active && art.kind !== 'gallery-card').map(art => {
  const card = cardById.value.get(art.baseCardId)
  return { id: art.id, cardId: art.baseCardId, number: art.artCode, name: art.displayName, nameZh: art.displayName,
    imageUrl: art.thumbnailUrl || art.imageUrl || undefined, cardImageId: art.builtIn ? art.cardImageId : undefined,
    cardType: card?.cardType || 'alternate-art', faction: card?.faction, product: art.productName || card?.product,
    cost: card?.cost, disasterLevel: card?.disasterLevel, effect: card?.effect, detailCard: card,
    subtitle: `${art.artCode} · ${card?.nameZh || art.baseCardId}` }
}))
const selectedBaseCard = computed(() => cardById.value.get(artForm.baseCardId))
const replacementMedia = computed(() => media.value.find(item => item.id === imageMediaAssetId.value))
function notice(value: string) { emit('notice', value) }
function showCardDetails(art: AlternateArt) {
  const base = cardById.value.get(art.baseCardId)
  const standalone = art.kind === 'gallery-card'
  detailCard.value = {
    ...base,
    id: art.cardImageId || (art.builtIn ? base?.id : '') || `GALLERY-${art.id}`,
    number: art.artCode, nameZh: art.displayName || base?.nameZh || art.baseCardId,
    cardType: standalone ? art.cardInformation?.cardType || 'gallery-card' : base?.cardType || 'unknown',
    faction: standalone ? art.cardInformation?.faction || '' : base?.faction || '', product: base?.product || '',
    ...(standalone ? {
      cost: art.cardInformation?.cost ?? undefined, troops: art.cardInformation?.troops ?? undefined,
      hp: art.cardInformation?.hp ?? undefined, disasterLevel: art.cardInformation?.disasterLevel ?? undefined,
      trialValue: art.cardInformation?.trialValue ?? undefined, deckLimit: art.cardInformation?.deckLimit ?? undefined,
      profession: art.cardInformation?.profession || undefined, traits: art.cardInformation?.traits ?? undefined,
      isCounterTactic: art.cardInformation?.isCounterTactic ?? undefined,
    } : {}),
    imageUrl: art.imageUrl || base?.imageUrl, effect: standalone ? art.effect : base?.effect,
    products: art.products?.map(item => item.name) ?? [],
    rarity: art.rarities?.map(item => item.name).join(' / ') || undefined,
    artist: art.artist || undefined, collaboration: art.collaboration || undefined,
    galleryStandalone: standalone,
  }
}
async function ensureArtsLoaded() {
  if (artsLoaded.value) return
  arts.value = await adminApi.alternateArts()
  artsLoaded.value = true
}
async function openArtPicker(target: 'base' | 'grant' | 'participants' | 'rule') {
  if (target !== 'base') {
    try { await ensureArtsLoaded() }
    catch (error) { notice(error instanceof Error ? error.message : '异画资料读取失败'); return }
  }
  artPickerTarget.value = target
}
async function searchRegistry(page = 1) {
  const request = ++registryGeneration
  crossSearch.value = metadata.value = registryError.value = ''
  registryBusy.value = true
  try {
    const next = await adminApi.searchAlternateArts({ ...registryFilters, page, pageSize: registry.value.pageSize, includeInactive: true })
    if (request === registryGeneration) registry.value = next
  } catch (error) {
    if (request === registryGeneration) registryError.value = error instanceof Error ? error.message : '已登记异画查询失败'
  } finally { if (request === registryGeneration) registryBusy.value = false }
}
function resetRegistryFilters() { Object.assign(registryFilters, { name: '', artCode: '', baseCard: '' }); void searchRegistry(1) }
async function searchRegularRegistry(page = 1) {
  const request = ++regularGeneration
  crossSearch.value = metadata.value = regularError.value = ''
  regularRegistryBusy.value = true
  try {
    const next = await adminApi.searchRegularGalleryCards({
      ...regularRegistryFilters, page, pageSize: regularRegistry.value.pageSize,
    })
    if (request !== regularGeneration) return
    regularRegistry.value = next
    regularRegistryLoaded.value = true
  } catch (error) {
    if (request === regularGeneration) regularError.value = error instanceof Error ? error.message : '常规卡画廊资料查询失败'
  } finally { if (request === regularGeneration) regularRegistryBusy.value = false }
}
async function searchGrantRegistry(page = 1) {
  const request = ++grantSearchRequest
  grantError.value = ''
  grantRegistryBusy.value = true
  try {
    const next = await adminApi.searchAlternateArtGrants({ ...grantFilters, page, pageSize: grantRegistry.value.pageSize })
    if (request === grantSearchRequest) grantRegistry.value = next
  } catch (error) {
    if (request === grantSearchRequest) grantError.value = error instanceof Error ? error.message : '异画权益记录查询失败'
  } finally { if (request === grantSearchRequest) grantRegistryBusy.value = false }
}
function resetRegularRegistryFilters() {
  Object.assign(regularRegistryFilters, { name: '', cardCode: '', productId: '' })
  void searchRegularRegistry(1)
}
function choosePickerItem(item: SingleCardPickerItem) {
  if (artPickerTarget.value === 'base') {
    artForm.baseCardId = item.cardId; artForm.displayName = item.name; artPickerTarget.value = null; return
  }
  const art = artById.value.get(item.id)
  if (!art) return
  if (artPickerTarget.value === 'grant') grantForm.alternateArtId = art.id
  else if (artPickerTarget.value === 'participants') betaGrantForm.alternateArtId = art.id
  else if (artPickerTarget.value === 'rule') ruleForm.alternateArtId = art.id
  betaGrantPreview.value = null
  artPickerTarget.value = null
}
function resetArt() { Object.assign(artForm, { id: '', artCode: '', baseCardId: '', displayName: '', mediaAssetId: '', active: true,
  kind: 'alternate-art', effect: '', artist: '', collaboration: '', productIds: [], rarityIds: [], builtIn: false }); Object.assign(cardInformationForm, emptyCardInformation()) }
function closeEditor() { editorSession.value += 1; editorOpen.value = false }
function closeRegularEditor() { editorSession.value += 1; regularEditorOpen.value = false }
function openNewArt() { editorSession.value += 1; resetArt(); editorOpen.value = true }
function editRegistryArt(art: AlternateArt) {
  editorSession.value += 1
  const info = art.cardInformation
  Object.assign(cardInformationForm, emptyCardInformation(), {
    cardType: info?.cardType || '', faction: info?.faction || '', cost: info?.cost ?? '', troops: info?.troops ?? '', hp: info?.hp ?? '',
    disasterLevel: info?.disasterLevel ?? '', trialValue: info?.trialValue ?? '', deckLimit: info?.deckLimit ?? '',
    profession: info?.profession || '', traits: info?.traits?.join('、') || '',
    isCounterTactic: info?.isCounterTactic == null ? '' : String(info.isCounterTactic),
  })
  Object.assign(artForm, { id: art.id, artCode: art.artCode, baseCardId: art.baseCardId, displayName: art.displayName,
    mediaAssetId: art.mediaAssetId, active: art.active, kind: art.kind || 'alternate-art', effect: art.effect || '', artist: art.artist || '', collaboration: art.collaboration || '',
    productIds: art.products?.map(item => item.id) ?? (art.productId ? [art.productId] : []),
    rarityIds: art.rarities?.map(item => item.id) ?? [], builtIn: Boolean(art.builtIn) })
  editorOpen.value = true
}
function editRegularCard(card: AlternateArt) {
  editorSession.value += 1
  const catalogCard = cardById.value.get(card.baseCardId || card.id)
  const catalogRarity = catalogCard?.rarity
  const defaultRarity = catalogRarity
    ? rarities.value.find(item => item.code.toLocaleUpperCase() === catalogRarity.toLocaleUpperCase())
    : undefined
  Object.assign(regularForm, {
    cardId: card.baseCardId || card.id,
    cardCode: card.artCode || catalogCard?.number || card.id,
    displayName: card.displayName || catalogCard?.nameZh || card.id,
    mediaAssetId: card.mediaAssetId || '',
    artist: card.artist || '',
    collaboration: card.collaboration || '',
    productIds: card.products?.map(item => item.id) ?? [],
    rarityIds: card.rarities?.map(item => item.id) ?? (defaultRarity ? [defaultRarity.id] : []),
  })
  regularEditorOpen.value = true
}
function resetRarity() { Object.assign(rarityForm, { id: '', code: '', name: '', active: true }) }
function editRarity(rarity: AlternateArtRarity) { Object.assign(rarityForm, rarity) }
function uploaded(item: SiteMedia) { media.value = [item, ...media.value.filter(row => row.id !== item.id)]; artForm.mediaAssetId = item.id }
function replacementUploaded(item: SiteMedia) {
  media.value = [item, ...media.value.filter(row => row.id !== item.id)]
  imageMediaAssetId.value = item.id
}
function openImageEditor(art: AlternateArt) {
  imageTarget.value = art
  imageMediaAssetId.value = ''
  imageDialogOpen.value = true
}
function closeImageEditor() {
  imageDialogOpen.value = false
  imageTarget.value = null
  imageMediaAssetId.value = ''
}
async function performImageSave(mediaAssetId: string) {
  const target = imageTarget.value
  if (!target) return
  try {
    const regular = target.kind === 'regular-card'
    const saved = regular
      ? await adminApi.saveRegularGalleryCardImage({ cardId: target.baseCardId || target.id, mediaAssetId })
      : await adminApi.saveAlternateArtImage({ alternateArtId: target.id, mediaAssetId })
    if (regular) {
      regularRegistry.value = { ...regularRegistry.value,
        items: regularRegistry.value.items.map(item => item.id === saved.id ? saved : item) }
    } else {
      registry.value = { ...registry.value, items: registry.value.items.map(item => item.id === saved.id ? saved : item) }
      arts.value = arts.value.map(item => item.id === saved.id ? saved : item)
    }
    notice(mediaAssetId
      ? regular ? '常规卡画廊卡图已更换；对战规则与卡牌身份保持不变' : '卡图已更换；卡牌身份、产品、罕贵与权益保持不变'
      : '已恢复系统卡图')
    closeImageEditor()
  } catch (error) { notice(error instanceof Error ? error.message : '卡图更换失败'); throw error }
}
function saveReplacementImage() {
  const target = imageTarget.value
  if (!target || !imageMediaAssetId.value) { notice('请先上传或选择新的卡图素材'); return }
  requestRiskAction({
    review: { id: target.kind === 'regular-card' ? target.baseCardId || target.id : target.id }, allowed: () => canWrite.value,
    inputs: () => [imageTarget.value, target.id, target.baseCardId, imageMediaAssetId.value, imageDialogOpen.value],
    title: '确认更换卡图', target: `${target.artCode} · ${target.displayName}`,
    impact: target.kind === 'regular-card'
      ? '仅替换图鉴中的常规卡展示图；卡牌编号、卡效、产品、罕贵和对战规则保持不变。'
      : '仅替换画廊与牌库展示图片；原卡身份、异画编号、卡效、产品、罕贵、构筑和权益记录保持不变。',
    confirmLabel: '确认更换卡图', severity: 'warning', run: () => performImageSave(imageMediaAssetId.value) })
}
function restoreCatalogImage() {
  const target = imageTarget.value
  if (!target?.builtIn || !target.mediaAssetId) return
  requestRiskAction({
    review: { id: target.kind === 'regular-card' ? target.baseCardId || target.id : target.id }, allowed: () => canWrite.value,
    inputs: () => [imageTarget.value, target.id, target.baseCardId, imageMediaAssetId.value, imageDialogOpen.value],
    title: '确认恢复系统卡图', target: `${target.artCode} · ${target.displayName}`,
    impact: '移除当前上传的覆盖图，恢复卡牌图库中的系统原图；身份与所有归属保持不变。',
    confirmLabel: '恢复系统卡图', severity: 'warning', run: () => performImageSave('') })
}
function resetRule() { Object.assign(ruleForm, { id: '', alternateArtId: '', kind: 'rank-reached', seasonId: '', eventId: '', masterId: '', minimumTierIndex: 0, active: true }) }
function editRule(rule: AlternateArtAwardRule) { Object.assign(ruleForm, rule) }
function resetGrantFilters() {
  Object.assign(grantFilters, { query: '', sourceKind: '', state: '' })
  void searchGrantRegistry(1)
}
function invalidateRightsState() {
  rightsLoadRequest += 1
  grantSearchRequest += 1
  rightArea.value = 'history'
  rightsError.value = grantError.value = ''
  grantRegistryBusy.value = false
  rightsLoaded.value = false
  grantRegistry.value = { items: [], total: 0, page: 1, pageSize: grantRegistry.value.pageSize }
  awardRules.value = []
  seasonCatalog.value = null
  seasonCatalogError.value = ''
  betaGrantPreview.value = null
  rankedParticipantScope.value = 'current'
  Object.assign(grantForm, { alternateArtId: '', accountId: '', sourceKind: 'manual', sourceReference: '' })
  Object.assign(betaGrantForm, { alternateArtId: '', seasonId: '' })
  eventAccountId.value = ''
  eventAccounts.value = []
  resetRule()
  busy.value = false
}
const readPending = ref(false)
const readFailure = ref('')
const readReady = ref(false)
async function load() {
  if (readPending.value) return
  busy.value = true
  readFailure.value = ''
  readPending.value = true
  try {
    if (usesSharedGallery) {
      rightsLoaded.value = false
      artsLoaded.value = false
      catalog.value = await loadDeckCatalog()
      await loadRights()
      readReady.value = true
      return
    }
    const [nextCatalog, nextProducts, nextRarities] = await Promise.all([
      loadDeckCatalog(), adminApi.alternateArtProducts(), adminApi.alternateArtRarities(),
    ])
    await (workspace.value === 'regular' ? searchRegularRegistry(regularRegistry.value.page) : searchRegistry(registry.value.page))
    catalog.value = nextCatalog; products.value = nextProducts; rarities.value = nextRarities
    readReady.value = true
  } catch (error) { readFailure.value = error instanceof Error ? error.message : '请重试' }
  finally { readPending.value = false; busy.value = false }
}
async function loadRights() {
  if (!platformState.account) { invalidateRightsState(); return }
  if (rightsLoaded.value) return
  const request = ++rightsLoadRequest
  rightsError.value = grantError.value = ''
  const grantRequest = ++grantSearchRequest
  busy.value = true
  grantRegistryBusy.value = true
  try {
    let nextSeasonError = ''
    const [nextGrants, nextRules, nextSeasons] = await Promise.all([
      adminApi.searchAlternateArtGrants({ ...grantFilters, page: 1, pageSize: grantRegistry.value.pageSize }), adminApi.alternateArtAwardRules(),
      adminApi.seasonCatalog().catch(error => {
        nextSeasonError = error instanceof Error ? error.message : '赛季目录读取失败'
        return null
      }),
    ])
    if (request !== rightsLoadRequest) return
    const nextArts = artsLoaded.value ? arts.value : await adminApi.alternateArts()
    if (request !== rightsLoadRequest) return
    if (!artsLoaded.value) { arts.value = nextArts; artsLoaded.value = true }
    if (grantRequest === grantSearchRequest) grantRegistry.value = nextGrants
    awardRules.value = nextRules
    seasonCatalog.value = nextSeasons
    seasonCatalogError.value = nextSeasonError
    rightsLoaded.value = true
    if (seasonCatalogError.value) notice(`权益资料已读取，但赛季目录不可用：${seasonCatalogError.value}`)
  } catch (error) { if (request === rightsLoadRequest) rightsError.value = error instanceof Error ? error.message : '权益与派发资料读取失败' }
  finally {
    if (request === rightsLoadRequest) busy.value = false
    if (grantRequest === grantSearchRequest) grantRegistryBusy.value = false
  }
}
async function reloadRights() { rightsLoaded.value = false; await loadRights() }
watch([canWrite, () => platformState.account?.permissionVersion], () => {
  metadata.value = ''
  rightArea.value = 'history'
  if (!canWrite.value) { closeEditor(); closeRegularEditor(); closeImageEditor() }
}, { flush: 'sync' })
watch(workspace, value => {
  metadata.value = ''
  closeEditor()
  closeRegularEditor()
  if (value === 'rights') void loadRights()
  else if (value === 'regular' && !regularRegistryLoaded.value) void searchRegularRegistry(1)
})
function openProductDialog() {
  if (!pendingProductId.value)
    Object.assign(productForm, { title: '' })
  productDialogContext.value = editorSession.value
  productDialogOpen.value = true
}
function openProductMergeDialog() {
  Object.assign(productMergeForm, { targetProductId: '', sourceProductIds: [] })
  productMergeDialogOpen.value = true
}
async function performProductMerge() {
  const targetId = productMergeForm.targetProductId
  const sourceIds = [...productMergeForm.sourceProductIds]
  const result = await adminApi.mergeAlternateArtProducts({ targetProductId: targetId, sourceProductIds: sourceIds })
  products.value = await adminApi.alternateArtProducts()
  artForm.productIds = [...new Set(artForm.productIds.map(id => sourceIds.includes(id) ? targetId : id))]
  regularForm.productIds = [...new Set(regularForm.productIds.map(id => sourceIds.includes(id) ? targetId : id))]
  artsLoaded.value = false
  if (workspace.value === 'regular') await searchRegularRegistry(regularRegistry.value.page)
  else await searchRegistry(registry.value.page)
  productMergeDialogOpen.value = false
  notice(`画廊收录产品已合并：迁移 ${result.migratedMetadataRows} 条卡片归属`)
}
function mergeProducts() {
  const target = products.value.find(item => item.id === productMergeForm.targetProductId)
  const sources = products.value.filter(item => productMergeForm.sourceProductIds.includes(item.id))
  if (!target || !sources.length) { notice('请选择一个保留产品和至少一个重复来源'); return }
  if (sources.some(item => item.id === target.id)) { notice('保留产品不能同时作为重复来源'); return }
  requestRiskAction({
    review: { id: sources.map(item => item.id).join('、') + ' → ' + target.id }, allowed: () => canWrite.value,
    inputs: () => [products.value, productMergeDialogOpen.value, productMergeForm.targetProductId, ...productMergeForm.sourceProductIds],
    title: '确认合并重复产品', target: target.name, targetLabel: '保留产品',
    impact: `“${sources.map(item => item.name).join('”、“')}”的画廊卡片归属会迁移到保留产品，重复的画廊条目会隐藏。此操作不修改商品稿件或商品链接。`,
    confirmLabel: '确认合并', severity: 'warning', run: performProductMerge,
  })
}
async function selectCreatedProduct(expectedContext = productDialogContext.value) {
  if (!pendingProductId.value) return
  try {
    products.value = await adminApi.alternateArtProducts()
    const product = products.value.find(item => item.id === pendingProductId.value)
    if (!product) throw new Error('画廊收录产品已保存，但列表暂未读到该条目，请重试回选')
    if ((!editorOpen.value && !regularEditorOpen.value) || !productDialogOpen.value || expectedContext !== editorSession.value) {
      notice('画廊收录产品已保存；当前编辑窗口已变化，请重新打开“新建产品”后回选')
      return
    }
    const selectedProductIds = regularEditorOpen.value ? regularForm.productIds : artForm.productIds
    if (!selectedProductIds.includes(product.id)) selectedProductIds.push(product.id)
    pendingProductId.value = ''
    productDialogOpen.value = false
    notice('画廊收录产品已保存并选用')
  } catch (error) { notice(error instanceof Error ? error.message : '产品列表刷新失败') }
}
async function saveGalleryProduct() {
  if (pendingProductId.value) { await selectCreatedProduct(); return }
  if (!productForm.title.trim()) { notice('请填写收录产品名称'); return }
  productSaving.value = true
  const request = ++productSaveRequest
  const expectedContext = productDialogContext.value
  try {
    const saved = await adminApi.saveAlternateArtProduct({ name: productForm.title.trim(), active: true })
    pendingProductId.value = saved.id
    if (request !== productSaveRequest || (!editorOpen.value && !regularEditorOpen.value) || !productDialogOpen.value
      || expectedContext !== editorSession.value) {
      notice('画廊收录产品已保存；当前编辑窗口已关闭或变化，没有自动改写其他卡片')
      return
    }
    await selectCreatedProduct(expectedContext)
  } catch (error) { notice(error instanceof Error ? error.message : '收录产品保存失败') }
  finally { productSaving.value = false }
}
async function saveRarity() {
  try {
    const saved = await adminApi.saveAlternateArtRarity({ ...rarityForm, id: rarityForm.id || undefined })
    rarities.value = [saved, ...rarities.value.filter(item => item.id !== saved.id)]
    const selectedRarityIds = regularEditorOpen.value ? regularForm.rarityIds : artForm.rarityIds
    if (!selectedRarityIds.includes(saved.id)) selectedRarityIds.push(saved.id)
    resetRarity()
    notice('罕贵定义已保存，可重复用于多张异画或联动卡')
  } catch (error) { notice(error instanceof Error ? error.message : '罕贵定义保存失败') }
}
async function performSaveArt() {
  try {
    const base = artForm.kind === 'alternate-art' ? cardById.value.get(artForm.baseCardId) : undefined
    if (artForm.kind === 'alternate-art' && !base) { notice('请先通过单卡筛选选择原卡'); return }
    if (artForm.kind === 'gallery-card' && !artForm.displayName.trim()) { notice('请填写联动卡名称'); return }
    if (base) artForm.displayName = base.nameZh
    const active = riskAction.value
    const session = editorSession.value
    const metadata = { productIds: [...artForm.productIds], rarityIds: [...artForm.rarityIds],
      artist: artForm.artist, collaboration: artForm.collaboration }
    let saved = artForm.builtIn ? registry.value.items.find(item => item.id === artForm.id) : undefined
    if (!saved) {
      saved = await adminApi.saveAlternateArt({ id: artForm.id || undefined, artCode: artForm.artCode,
        baseCardId: artForm.kind === 'gallery-card' ? '' : artForm.baseCardId, displayName: artForm.displayName,
        mediaAssetId: artForm.mediaAssetId, active: artForm.active, kind: artForm.kind, effect: artForm.effect,
        ...(artForm.kind === 'gallery-card' ? { cardInformation: optionalCardInformation() } : {}) })
      if (riskAction.value !== active || session !== editorSession.value || !canWrite.value) return
      // Keep the assigned ID if metadata fails so the next review updates the same artwork.

      artForm.id = saved.id
    }
    saved = await adminApi.saveAlternateArtMetadata({ alternateArtId: saved.id, ...metadata })
    if (riskAction.value !== active || session !== editorSession.value) return
    arts.value = [saved, ...arts.value.filter(item => item.id !== saved.id)]
    if (saved.kind !== 'gallery-card') grantForm.alternateArtId ||= saved.id
    notice(saved.kind === 'gallery-card' ? '联动卡已保存到画廊；不会进入卡池、构筑、拥有或派发系统'
      : saved.active ? '异画及其产品、罕贵归属已保存并同步画廊' : '异画已保存为停用状态，不会在画廊展示')
    resetArt()
    closeEditor()
    await searchRegistry(registry.value.page)
  } catch (error) { notice(error instanceof Error ? error.message : '异画保存失败'); throw error }
}
function saveArt() {
  if (!canWrite.value) return
  const base = artForm.kind === 'alternate-art' ? cardById.value.get(artForm.baseCardId) : undefined
  if (artForm.kind === 'alternate-art' && !base) { notice('请先通过单卡筛选选择原卡'); return }
  if (artForm.kind === 'gallery-card' && !artForm.displayName.trim()) { notice('请填写联动卡名称'); return }
  if (!artForm.active) { void performSaveArt().catch(() => {}); return }
  const targetName = artForm.kind === 'gallery-card' ? artForm.displayName : base?.nameZh || artForm.displayName
  requestRiskAction({
    review: { id: artForm.id || artForm.artCode || artForm.baseCardId || '新建，保存后分配编号' }, allowed: () => canWrite.value,
    inputs: () => [editorSession.value, ...Object.values(artForm), ...artForm.productIds, ...artForm.rarityIds, ...Object.values(cardInformationForm)],
    title: artForm.kind === 'gallery-card' ? '确认发布联动卡到画廊' : '确认启用异画并同步画廊', target: `${artForm.artCode || '未编号'} · ${targetName}`,
    impact: artForm.kind === 'gallery-card' ? '保存后会进入画廊并展示卡效文字，但不会接入卡效结算，也不产生拥有权或构筑身份。' : '保存后会立即进入玩家画廊；已有权益的玩家可在构筑中选用。',
    confirmLabel: '保存并同步画廊', severity: 'warning', run: performSaveArt })
}
async function performSaveRegularCard() {
  try {
    const saved = await adminApi.saveRegularGalleryCardMetadata({
      cardId: regularForm.cardId,
      productIds: [...regularForm.productIds],
      rarityIds: [...regularForm.rarityIds],
      artist: regularForm.artist,
      collaboration: regularForm.collaboration,
    })
    regularRegistry.value = { ...regularRegistry.value,
      items: regularRegistry.value.items.map(item => item.id === saved.id ? saved : item) }
    closeRegularEditor()
    notice('常规卡画廊资料已保存；卡牌规则与对战身份保持不变')
  } catch (error) { notice(error instanceof Error ? error.message : '常规卡画廊资料保存失败'); throw error }
}
function saveRegularCard() {
  if (!canWrite.value || !regularForm.cardId) return
  requestRiskAction({
    review: { id: regularForm.cardId }, allowed: () => canWrite.value,
    inputs: () => [editorSession.value, ...Object.values(regularForm), ...regularForm.productIds, ...regularForm.rarityIds],
    title: '确认更新常规卡画廊资料', target: `${regularForm.cardCode} · ${regularForm.displayName}`,
    impact: '保存后会更新图鉴中的产品、罕贵、画师与联动资料；卡牌编号、卡效、构筑和对战规则不变。',
    confirmLabel: '保存画廊资料', severity: 'warning', run: performSaveRegularCard,
  })
}
function productFilterChecked(product: AlternateArtProduct) {
  return productFilterPending.value[product.id]?.value ?? product.showInGalleryFilter !== false
}
function clearProductFilterPending(productId: string, request: number) {
  if (productFilterPending.value[productId]?.request !== request) return
  const next = { ...productFilterPending.value }
  delete next[productId]
  productFilterPending.value = next
}
async function setProductFilterVisibility(product: AlternateArtProduct, showInGalleryFilter: boolean, releaseOrder?: number) {
  if (!canWrite.value) return 'failed' as const
  const request = ++productFilterRequest
  productFilterPending.value = {
    ...productFilterPending.value,
    [product.id]: { request, value: showInGalleryFilter },
  }
  try {
    const saved = await adminApi.saveGalleryProductFilterVisibility({ productId: product.id, showInGalleryFilter, releaseOrder })
    if (productFilterPending.value[product.id]?.request !== request) return 'stale' as const
    products.value = products.value.map(item => item.id === saved.id ? { ...item,
      showInGalleryFilter: saved.showInGalleryFilter, releaseOrder: saved.releaseOrder } : item)
    products.value.sort((a, b) => (a.releaseOrder ?? 0) - (b.releaseOrder ?? 0)
      || (a.categoryName || '').localeCompare(b.categoryName || '', 'zh-CN') || a.name.localeCompare(b.name, 'zh-CN'))
    if (releaseOrder !== undefined) delete productOrderDrafts.value[product.id]
    clearProductFilterPending(product.id, request)
    notice(releaseOrder !== undefined ? `“${saved.name}”的发布顺序已保存`
      : showInGalleryFilter ? `“${saved.name}”已进入玩家端产品筛选` : `“${saved.name}”已从玩家端产品筛选隐藏`)
    return 'saved' as const
  } catch (error) {
    if (productFilterPending.value[product.id]?.request !== request) return 'stale' as const
    clearProductFilterPending(product.id, request)
    notice(error instanceof Error ? error.message : '产品筛选设置保存失败')
    return 'failed' as const
  }
}
async function onProductFilterChange(product: AlternateArtProduct, event: Event) {
  const input = event.target as HTMLInputElement
  if (await setProductFilterVisibility(product, input.checked) === 'failed')
    input.checked = product.showInGalleryFilter !== false
}
function saveProductOrder(product: AlternateArtProduct) {
  const value = productOrderDrafts.value[product.id] ?? product.releaseOrder ?? 0
  if (!Number.isSafeInteger(value) || value < 0 || value > 100000) { notice('发布顺序须为0至100000的整数'); return }
  void setProductFilterVisibility(product, product.showInGalleryFilter !== false, value)
}
function editManagedProduct(product?: AlternateArtProduct) {
  if (managedProductSaving.value) return
  Object.assign(managedProductForm, { id: product?.id || '', name: product?.name || '', active: product?.active ?? true })
}
async function saveManagedProduct() {
  if (!canWrite.value || managedProductSaving.value) return
  if (!managedProductForm.name.trim()) { notice('请填写产品名称'); return }
  managedProductSaving.value = true
  const draft = { ...managedProductForm, id: managedProductForm.id || undefined }
  try {
    const saved = await adminApi.saveAlternateArtProduct(draft)
    const existing = products.value.some(item => item.id === saved.id)
    products.value = existing ? products.value.map(item => item.id === saved.id
      ? { ...item, name: saved.name, active: saved.active, updatedAt: saved.updatedAt } : item) : [...products.value, saved]
    products.value.sort((a, b) => (a.releaseOrder ?? 0) - (b.releaseOrder ?? 0) || a.name.localeCompare(b.name, 'zh-CN'))
    Object.assign(managedProductForm, { id: '', name: '', active: true })
    notice('收录产品已保存')
    artsLoaded.value = false
    if (workspace.value === 'regular') await searchRegularRegistry(regularRegistry.value.page)
    else if (workspace.value === 'gallery') await searchRegistry(registry.value.page)
  } catch (error) { notice(error instanceof Error ? error.message : '收录产品保存失败') }
  finally { managedProductSaving.value = false }
}
async function performGrant() {
  if (!grantForm.alternateArtId || !grantForm.accountId) { notice('请选择异画和玩家账号'); return }
  try { await adminApi.grantAlternateArt(grantForm); await searchGrantRegistry(1); notice('异画权益已派发，玩家下次刷新构筑即可选用') }
  catch (error) { notice(error instanceof Error ? error.message : '异画权益派发失败'); throw error }
}
function grant() {
  if (!canWrite.value) return
  if (!grantForm.alternateArtId || !grantForm.accountId) { notice('请选择异画和玩家账号'); return }
  requestRiskAction({
    review: { id: grantForm.accountId + ' / ' + grantForm.alternateArtId }, allowed: () => canWrite.value,
    inputs: () => [...Object.values(grantForm), selectedArt.value],
    title: '确认直接派发异画权益', target: grantForm.accountId + ' · ' + (selectedArt.value?.displayName || grantForm.alternateArtId), impact: '1 名玩家。相同异画、来源及原因的有效记录将刷新派发时间和未读通知。其他来源独立记录。原因会原样展示给玩家。', confirmLabel: '派发权益', severity: 'warning', run: performGrant })
}
async function performRevoke(grant: AlternateArtGrant) {
  try { await adminApi.revokeAlternateArtGrant(grant.id); await searchGrantRegistry(grantRegistry.value.page); notice('异画权益已撤回') }
  catch (error) { notice(error instanceof Error ? error.message : '撤回失败'); throw error }
}
function revoke(grant: AlternateArtGrant) {
  if (!canWrite.value) return
  requestRiskAction({
    review: { id: grant.accountId + ' / ' + grant.id }, allowed: () => canWrite.value,
    inputs: () => [grant.id, grantRegistry.value],
    title: '确认撤回异画权益', target: grant.username + ' · ' + (artById.value.get(grant.alternateArtId)?.displayName || grant.alternateArtId), impact: '仅撤回所选的 1 条权益。若仍有其他有效来源，玩家可能继续拥有该异画。', confirmLabel: '撤回权益', severity: 'danger', run: () => performRevoke(grant) })
}
async function performSaveRule(snapshot: Parameters<typeof adminApi.saveAlternateArtAwardRule>[0]) {
  if (!snapshot.alternateArtId) { notice('请先选择要派发的异画'); return }
  try {
    const saved = await adminApi.saveAlternateArtAwardRule(snapshot)
    awardRules.value = [saved, ...awardRules.value.filter(rule => rule.id !== saved.id)]
    notice(!saved.active ? '异画规则已停用，不会自动派发'
      : saved.kind === 'rank-reached' ? '规则已保存，当前达标玩家的缺失权益已补发，后续达标仍会自动派发'
      : saved.kind === 'event' ? '活动异画规则已保存，可在下方粘贴玩家名单执行派发'
      : '赛季异画规则已保存，将在赛季归档结算时自动派发')
    resetRule()
  } catch (error) { notice(error instanceof Error ? error.message : '异画规则保存失败'); throw error }
}
function saveRule() {
  if (!canWrite.value || !ruleForm.alternateArtId) { if (!ruleForm.alternateArtId) notice('请先选择要派发的异画'); return }
  if (ruleForm.kind !== 'event' && ruleForm.kind !== 'master-champion-season-final' && !ruleForm.seasonId.trim()) { notice('请选择对应赛季'); return }
  const snapshot = Object.freeze({ ...ruleForm, id: ruleForm.id || undefined })
  const actorId = platformState.account?.id, token = platformState.token
  requestRiskAction({
    review: { id: ruleForm.id ? ruleForm.id + ' / ' + ruleForm.alternateArtId : ruleForm.alternateArtId }, allowed: () => canWrite.value,
    inputs: () => [...Object.values(ruleForm), actorId !== platformState.account?.id, token !== platformState.token],
    title: '确认保存自动派发规则', target: selectedRuleArt.value?.displayName || ruleForm.alternateArtId,
    impact: !ruleForm.active ? '规则将以停用状态保存，不会自动派发。'
      : ruleForm.kind === 'rank-reached' ? '保存后会立即检查所选赛季当前所有已达标玩家并补发缺失权益。人数待服务端核对，之后仍在排位结算时自动检查。'
      : ruleForm.kind === 'event' ? '保存后需手动确认名单才能派发。' : '对应赛季结算时检查达标账号。人数取决于实际结算，同来源有效权益不重复派发。',
    confirmLabel: '保存规则', severity: ruleForm.active ? 'danger' : 'warning', run: async () => {
      if (!canWrite.value || actorId !== platformState.account?.id || token !== platformState.token)
        throw new Error('登录状态或权限已变化，请重新确认')
      await performSaveRule(snapshot)
    } })
}
function addEventAccount(account: PlatformAccount) {
  if (!eventAccounts.value.some(item => item.id === account.id)) eventAccounts.value.push(account)
}
function removeEventAccount(accountId: string) {
  eventAccounts.value = eventAccounts.value.filter(item => item.id !== accountId)
  if (eventAccountId.value === accountId) eventAccountId.value = ''
}
watch(() => platformState.account?.id, (next, previous) => {
  if (next === previous) return
  metadata.value = ''
  invalidateRightsState()
  if (next && workspace.value === 'rights') void loadRights()
}, { flush: 'sync' })
async function performDispatchEvent(rule: AlternateArtAwardRule, accountIds: string[]) {
  try {
    const created = await adminApi.dispatchAlternateArtEvent(rule.id, accountIds)
    await searchGrantRegistry(1)
    eventAccountId.value = ''
    eventAccounts.value = []
    notice(`已完成活动派发：${created.length} 名玩家`)
  } catch (error) { notice(error instanceof Error ? error.message : '活动异画派发失败'); throw error }
}
function dispatchEvent(rule: AlternateArtAwardRule) {
  if (!canWrite.value) return
  const accountIds = eventAccounts.value.map(account => account.id)
  if (!accountIds.length) { notice('请先从账号候选中加入活动获奖玩家'); return }
  requestRiskAction({
    review: { id: rule.id + ' / ' + rule.alternateArtId }, allowed: () => canWrite.value,
    inputs: () => [awardRules.value, rule.id, rule.active, ...eventAccounts.value.map(item => item.id)],
    title: '确认执行活动名单派发', target: `${rule.eventId || '活动'} · ${accountIds.length} 名玩家`, impact: '已按账号去重。同一活动同一异画已生效的权益不会重复发放。名单 ' + accountIds.join('、'), confirmLabel: '执行活动派发', severity: 'danger', run: () => performDispatchEvent(rule, accountIds) })
}
let participantGeneration = 0
watch([() => betaGrantForm.alternateArtId, () => betaGrantForm.seasonId, rankedParticipantScope,
  () => platformState.account?.id, () => platformState.account?.permissionVersion, () => platformState.token, canWrite], () => {
  participantGeneration++
  betaGrantPreview.value = null
}, { flush: 'sync' })
async function previewBetaGrant() {
  if (!canWrite.value) return
  if (!betaGrantForm.alternateArtId) { notice('请先选择要派发的异画'); return }
  if (rankedParticipantScope.value === 'specified' && !betaGrantForm.seasonId.trim()) { notice('请填写指定赛季编号'); return }
  const generation = ++participantGeneration
  betaGrantPreview.value = null
  try { const result = await adminApi.previewAlternateArtRankedParticipants({
    alternateArtId: betaGrantForm.alternateArtId,
    seasonId: rankedParticipantScope.value === 'specified' ? betaGrantForm.seasonId.trim() : undefined,
  })
    if (generation === participantGeneration) betaGrantPreview.value = result
  }
  catch (error) { if (generation === participantGeneration) notice(error instanceof Error ? error.message : '排位参与者预览失败') }
}
async function performDispatchBetaGrant() {
  if (!betaGrantPreview.value || !betaGrantForm.alternateArtId) { notice('请先执行预览并核对人数'); return }
  const snapshot = betaGrantPreview.value
  try {
    const grants = await adminApi.dispatchAlternateArtRankedParticipants({
      alternateArtId: betaGrantForm.alternateArtId,
      seasonId: snapshot.seasonId,
    })
    await searchGrantRegistry(1)
    notice(`已完成 ${snapshot.seasonId} 赛季排位参与者派发，返回 ${grants.length} 条权益记录，预览预计新增 ${snapshot.toGrant} 条`)
    betaGrantPreview.value = null
  } catch (error) { notice(error instanceof Error ? error.message : '排位参与者派发失败'); betaGrantPreview.value = null; throw error }
}
function dispatchBetaGrant() {
  if (!canWrite.value || !betaGrantPreview.value || !betaGrantForm.alternateArtId) return
  const preview = betaGrantPreview.value
  requestRiskAction({
    review: { id: betaGrantForm.alternateArtId + ' / ' + preview.seasonId, preview: true }, allowed: () => canWrite.value && betaGrantPreview.value === preview,
    inputs: () => [betaGrantForm.alternateArtId, betaGrantForm.seasonId, rankedParticipantScope.value],
    title: '确认向排位参与者派发异画', target: `${preview.seasonId} · ${preview.toGrant} 名玩家`, impact: `将新增 ${preview.toGrant} 条权益；已拥有同来源权益的 ${preview.alreadyGranted} 人不会重复派发。`, confirmLabel: '确认派发', severity: 'danger', run: performDispatchBetaGrant })
}
function onWindowKeydown(event: KeyboardEvent) {
  if (event.key !== 'Escape' || riskAction.value || detailCard.value || metadata.value) return
  if (productFilterDialogOpen.value) productFilterDialogOpen.value = false
  else if (productMergeDialogOpen.value) productMergeDialogOpen.value = false
  else if (productDialogOpen.value) productDialogOpen.value = false
  else if (imageDialogOpen.value) closeImageEditor()
  else if (regularEditorOpen.value) closeRegularEditor()
  else if (editorOpen.value) closeEditor()
}
onMounted(() => { window.addEventListener('keydown', onWindowKeydown); void load() })
onBeforeUnmount(() => {
  rightsLoadRequest += 1
  grantSearchRequest += 1
  window.removeEventListener('keydown', onWindowKeydown)
})
</script>

<template>
  <section class="alternate-admin">
    <CatalogCardDetails v-if="detailCard" :card="detailCard" within-picker @close="detailCard = null"/>
    <AdminRiskActionDialog v-if="riskAction" :review="riskAction.review" :title="riskAction.title" :target="riskAction.target" :impact="riskAction.impact" :confirm-label="riskAction.confirmLabel" :severity="riskAction.severity" :busy="riskBusy" :error="riskError" @cancel="cancelRiskAction" @confirm="confirmRiskAction"/>
    <header><div><small>GALLERY WORKBENCH</small><h3>画廊卡片后台</h3><p v-if="usesSharedGallery">卡图与图鉴统一管理，测试服权益单独维护。</p><p v-else>上传新卡、替换已有卡图并维护必要资料。联动卡填写正式卡效文本，但不接入对局结算、牌池、构筑或权益。</p></div><button :disabled="busy" @click="readReady && workspace === 'rights' ? reloadRights() : load()">{{ busy ? '读取中…' : readFailure ? '重试' : '刷新当前资料' }}</button></header>
    <p v-if="readPending" role="status" data-read-state="loading">正在读取画廊资料…</p>
    <p v-else-if="readFailure" role="alert" data-read-state="error">画廊资料读取失败 · {{ readFailure }}<span v-if="readReady">以下内容未完整刷新，请核对后再操作。</span></p>
    <template v-if="readReady">
    <p v-if="isSample">验收样本仅供核对权益，已隐藏资料库入口和派发操作。</p>
    <section v-else-if="usesSharedGallery" class="task-strip shared-gallery-source"><div><h4>共用卡图与图鉴资料</h4><p>两服使用同一份画廊资料。上传卡图、维护卡片与收录产品请进入正式资料库；修改会同时影响两服，并使用正式服账号校验权限。</p><p>下方权益与派发仅属于测试服，不会影响正式玩家。</p></div><a :href="sharedGalleryAdminPath" target="_blank" rel="noopener noreferrer">打开资料库管理</a></section>
    <nav v-else class="workspace-tabs" aria-label="画廊后台工作区"><button :class="{ active: workspace === 'regular' }" @click="workspace = 'regular'">常规卡</button><button :class="{ active: workspace === 'gallery' }" @click="workspace = 'gallery'">异画 / 联动卡</button><button :class="{ active: workspace === 'rights' }" @click="workspace = 'rights'">权益与派发</button></nav>
    <form v-if="!usesSharedGallery && workspace !== 'rights'" class="cross-search" @submit.prevent="searchBothCatalogs">
      <small>共用资料 · 影响正式服和测试服</small>
      <input v-model.trim="catalogName" maxlength="160" aria-label="跨库卡名" placeholder="按名称检索所有卡片">
      <input v-model.trim="catalogCode" maxlength="100" aria-label="跨库编号" placeholder="卡号或异画编号">
      <button :disabled="registryBusy || regularRegistryBusy || !catalogName && !catalogCode">跨库查询</button>
      <div v-if="crossSearch" role="status">
        {{ crossSearch }} ·
        <button type="button" @click="workspace='regular'">常规 {{ regularError ? '读取失败' : regularRegistry.total }}</button>
        <button type="button" @click="workspace='gallery'">异画与联动 {{ registryError ? '读取失败' : registry.total }}</button>
      </div>
    </form>
    <div v-if="!usesSharedGallery && workspace === 'regular'" class="gallery-workspace regular-gallery-workspace">
      <section class="task-strip"><div><small>REGULAR CARDS</small><h4>常规卡画廊资料</h4><p>管理官方常规卡在图鉴中使用的产品、罕贵、画师、联动和展示卡图，不修改卡效、构筑或对战身份。</p></div><div class="task-actions"><button v-if="canWrite" type="button" @click="productFilterDialogOpen = true">管理收录产品</button><button v-if="canWrite" type="button" @click="openProductMergeDialog">合并重复产品</button></div></section>
      <form class="gallery-filters" @submit.prevent="searchRegularRegistry(1)"><label>卡名<input v-model.trim="regularRegistryFilters.name" placeholder="常规卡名称"></label><label>卡号<input v-model.trim="regularRegistryFilters.cardCode" placeholder="官方卡号"></label><label>收录产品<select v-model="regularRegistryFilters.productId"><option value="">全部产品</option><option v-for="item in products" :key="item.id" :value="item.id">{{ item.name }} · {{ item.categoryName || '未分类' }}</option></select></label><div class="filter-actions"><button type="button" @click="resetRegularRegistryFilters">重置</button><button class="primary" type="submit">查询</button></div></form>
      <p v-if="regularError" role="alert">{{ regularError }} · 请重新查询</p>
      <section v-else class="gallery-list" :aria-busy="regularRegistryBusy"><header><div><h4>常规卡列表</h4><p>当前结果 {{ regularRegistry.total }} 项；此处资料只控制画廊展示。</p></div></header><article v-for="card in regularRegistry.items" :key="card.id"><button class="gallery-card-open" type="button" :aria-label="`查看${card.displayName}详情`" @click="showCardDetails(card)"><CardImage :card-id="card.cardImageId || card.baseCardId || card.id" :legacy-url="card.thumbnailUrl || card.imageUrl" :alt="card.displayName" intent="thumb"/></button><div class="art-summary"><b>{{ card.displayName }}</b><span>{{ card.artCode }} · 官方常规卡</span></div>
          <button type="button" @click="metadata=card.id">资料详情</button>
          <AdminDrawer v-if="metadata === card.id" title="卡片资料" @close="metadata=''">
            <div class="metadata">
              <small>共用资料 · 正式服及测试服</small>
              <h3>{{ card.displayName }}</h3>
              <p>展示编号 · {{ card.artCode || '未记录' }}</p>
              <p>对战身份 · {{ card.baseCardId || card.id }}</p>
              <h4>收录、罕贵与创作资料</h4>
              <div class="chips"><em v-for="item in card.products || []" :key="item.id">{{ item.name }}</em><em v-for="item in card.rarities || []" :key="item.id">{{ item.code }}</em><em v-if="card.artist">画师：{{ card.artist }}</em><em v-if="card.collaboration">联动：{{ card.collaboration }}</em></div>
              <p v-if="!card.products?.length && !card.rarities?.length && !card.artist && !card.collaboration">暂无资料</p>
              <div v-if="canWrite" class="row-actions"><button type="button" @click="metadata=''; editRegularCard(card)">编辑资料</button><button class="primary" type="button" @click="metadata=''; openImageEditor(card)">更换画廊卡图</button></div>
            </div>
          </AdminDrawer>
        </article><p v-if="!regularRegistryBusy && !regularRegistry.items.length">没有符合条件的常规卡。</p><footer><span>第 {{ regularRegistry.page }} / {{ regularRegistryPages }} 页</span><div><button :disabled="regularRegistryBusy || regularRegistry.page <= 1" @click="searchRegularRegistry(regularRegistry.page - 1)">上一页</button><button :disabled="regularRegistryBusy || regularRegistry.page >= regularRegistryPages" @click="searchRegularRegistry(regularRegistry.page + 1)">下一页</button></div></footer></section>
      <section v-if="regularEditorOpen && canWrite" class="art-editor ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="regular-gallery-editor-title"><header class="editor-heading"><div><small>REGULAR CARD</small><h4 id="regular-gallery-editor-title">编辑常规卡画廊资料</h4></div><button type="button" @click="closeRegularEditor">关闭</button></header><div class="form-grid"><label>卡号<input :value="regularForm.cardCode" disabled></label><label>卡名<input :value="regularForm.displayName" disabled></label><label>画师<input v-model.trim="regularForm.artist" maxlength="120" placeholder="例如：画师姓名或署名"></label><label>联动<input v-model.trim="regularForm.collaboration" maxlength="120" placeholder="联动作品或合作方（可选）"></label><fieldset class="metadata-choice"><legend>收录产品（可多选） <button v-if="canWrite" type="button" @click="openProductDialog">新建产品</button></legend><label v-for="item in products.filter(product => product.active || regularForm.productIds.includes(product.id))" :key="item.id" class="check"><input v-model="regularForm.productIds" type="checkbox" :value="item.id"><span>{{ item.name }}<small>{{ item.categoryName || '未分类' }} · {{ item.source === 'catalog' ? '卡牌目录' : '画廊资料' }}</small></span></label></fieldset><fieldset class="metadata-choice"><legend>罕贵（可多选） <button v-if="canWrite" type="button" @click="rarityManagerOpen = !rarityManagerOpen">管理罕贵</button></legend><label v-for="item in rarities.filter(rarity => rarity.active || regularForm.rarityIds.includes(rarity.id))" :key="item.id" class="check"><input v-model="regularForm.rarityIds" type="checkbox" :value="item.id">{{ item.code }} · {{ item.name }}</label><p v-if="!rarities.length">尚未建立罕贵定义。</p></fieldset></div><section v-if="rarityManagerOpen" class="inline-manager"><h5>可复用罕贵</h5><div class="form-grid"><label>罕贵代码<input v-model.trim="rarityForm.code" maxlength="40" placeholder="例如：UR"></label><label>显示名称<input v-model.trim="rarityForm.name" maxlength="80" placeholder="例如：终极罕贵"></label><label class="check"><input v-model="rarityForm.active" type="checkbox">可继续选用</label></div><div class="actions"><button @click="resetRarity">清空</button><button class="primary" @click="saveRarity">保存罕贵定义</button></div><article v-for="rarity in rarities" :key="rarity.id"><span><b>{{ rarity.code }}</b> · {{ rarity.name }} · {{ rarity.active ? '可用' : '已停用' }}</span><button @click="editRarity(rarity)">编辑</button></article></section><div class="actions"><button @click="closeRegularEditor">取消</button><button v-if="canWrite" class="primary" @click="saveRegularCard">保存画廊资料</button></div></section>
    </div>
    <div v-else-if="!usesSharedGallery && workspace === 'gallery'" class="gallery-workspace">
      <section class="task-strip"><div><small>ALTERNATE &amp; COLLAB</small><h4>上传与维护异画 / 联动卡</h4><p>从独立列表编辑资料或更换卡图；权益派发保留在单独页签。</p></div><div class="task-actions"><button v-if="canWrite" type="button" @click="productFilterDialogOpen = true">管理收录产品</button><button v-if="canWrite" type="button" @click="openProductMergeDialog">合并重复产品</button><button v-if="canWrite" class="primary" type="button" @click="openNewArt">上传新卡 / 异画</button></div></section>
      <form class="gallery-filters" @submit.prevent="searchRegistry(1)"><label>名称<input v-model.trim="registryFilters.name" placeholder="异画或联动卡名称"></label><label>编号<input v-model.trim="registryFilters.artCode" placeholder="异画或联动编号"></label><label>绑定原卡<input v-model.trim="registryFilters.baseCard" placeholder="原卡名或编号"></label><div class="filter-actions"><button type="button" @click="resetRegistryFilters">重置</button><button class="primary" type="submit">查询</button></div></form>
      <p v-if="registryError" role="alert">{{ registryError }} · 请重新查询</p>
<section v-else class="gallery-list" :aria-busy="registryBusy"><header><div><h4>卡片列表</h4><p>当前结果 {{ registry.total }} 项；收录产品用于画廊归属、筛选与排序，独立于商品发布。</p></div></header><article v-for="art in registry.items" :key="art.id"><button class="gallery-card-open" type="button" :aria-label="`查看${art.displayName}详情`" @click="showCardDetails(art)"><CardImage v-if="art.builtIn" :card-id="art.cardImageId" :legacy-url="art.thumbnailUrl || art.imageUrl" :alt="art.displayName" intent="thumb"/><img v-else :src="art.thumbnailUrl || art.imageUrl" :alt="art.displayName"></button><div class="art-summary"><b>{{ art.displayName }}</b><span>{{ art.artCode || '待补编号' }} · {{ art.kind === 'gallery-card' ? '独立联动展示卡' : `${art.baseCardId} · ${art.baseCardName || cardById.get(art.baseCardId)?.nameZh || '原卡资料加载中'}` }}</span><small>{{ art.active ? '展示中' : '已停用' }}</small></div>
          <button type="button" @click="metadata=art.id">资料详情</button>
          <AdminDrawer v-if="metadata === art.id" title="卡片资料" @close="metadata=''">
            <div class="metadata">
              <small>共用资料 · 正式服及测试服</small>
              <h3>{{ art.displayName }}</h3>
              <p>展示编号 · {{ art.artCode || '未记录' }}</p>
              <p>对战身份 · {{ art.kind === 'gallery-card' ? '联动展示卡，不参与对战、构筑和权益' : art.baseCardId || '原卡未记录' }}</p>
              <h4>收录、罕贵与创作资料</h4>
              <div class="chips"><em v-for="item in art.products" :key="item.id">{{ item.name }}</em><em v-for="item in art.rarities" :key="item.id">{{ item.code }}</em><em v-if="art.artist">画师：{{ art.artist }}</em><em v-if="art.collaboration">联动：{{ art.collaboration }}</em><em>{{ art.active ? '展示中' : '已停用' }}</em></div>
              <p v-if="!art.products?.length && !art.rarities?.length && !art.artist && !art.collaboration">暂无资料</p>
              <div v-if="canWrite" class="row-actions"><button type="button" @click="metadata=''; editRegistryArt(art)">编辑资料</button><button class="primary" type="button" @click="metadata=''; openImageEditor(art)">更换卡图</button></div>
            </div>
          </AdminDrawer>
        </article><p v-if="!registryBusy && !registry.items.length">没有符合条件的画廊卡片。</p><footer><span>第 {{ registry.page }} / {{ registryPages }} 页</span><div><button :disabled="registryBusy || registry.page <= 1" @click="searchRegistry(registry.page - 1)">上一页</button><button :disabled="registryBusy || registry.page >= registryPages" @click="searchRegistry(registry.page + 1)">下一页</button></div></footer></section>
      <section v-if="editorOpen && canWrite" class="art-editor ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="alternate-art-editor-title"><header class="editor-heading"><div><small>{{ artForm.id ? 'EDIT ENTRY' : 'CREATE ENTRY' }}</small><h4 id="alternate-art-editor-title">{{ artForm.id ? '编辑卡片资料' : '上传新卡 / 异画' }}</h4></div><button type="button" @click="closeEditor">关闭</button></header><div class="form-grid"><label>条目类型<select v-model="artForm.kind" :disabled="Boolean(artForm.id)"><option value="alternate-art">已有卡的异画</option><option value="gallery-card">独立联动展示卡</option></select></label><label>编号<input v-model.trim="artForm.artCode" maxlength="80" placeholder="例如：ALT-S01-001 / COLLAB-001"></label><label v-if="artForm.kind === 'alternate-art'">绑定原卡<button class="art-choice" type="button" :disabled="artForm.builtIn || Boolean(artForm.id)" @click="openArtPicker('base')">{{ selectedBaseCard ? `${selectedBaseCard.number} · ${selectedBaseCard.nameZh}` : '打开单卡筛选选择原卡' }}</button></label><label v-if="artForm.kind === 'alternate-art'">卡名（随原卡）<input :value="selectedBaseCard?.nameZh || artForm.displayName || '选择原卡后自动带入'" disabled></label><label v-else>联动卡名称<input v-model.trim="artForm.displayName" maxlength="120" placeholder="独立撰写名称"></label><label>画师<input v-model.trim="artForm.artist" maxlength="120" placeholder="例如：画师姓名或署名"></label><label>联动<input v-model.trim="artForm.collaboration" maxlength="120" placeholder="联动作品或合作方（可选）"></label><fieldset v-if="artForm.kind === 'gallery-card'" class="metadata-choice full-field"><legend>卡牌资料（全部选填）</legend><div class="form-grid full-field">
<label>卡牌类型<select v-model="cardInformationForm.cardType"><option value="">未填写</option><option value="master">主宰</option><option value="legion">军团</option><option value="tactic">战术</option><option value="artifact">圣物</option><option value="rune">士气卡</option><option value="divinity">主城</option><option value="disaster">天灾</option><option value="destruction">天灾终局</option><option value="trial">试炼卡</option><option value="token">衍生卡</option></select></label>
<label>阵营<input v-model.trim="cardInformationForm.faction" maxlength="120" placeholder="仅填写六阵营或通用；联动请填特征／联动字段"></label>
<label v-for="field in cardNumberFields" :key="field.key">{{ field.label }}<input v-model.number="cardInformationForm[field.key]" type="number" min="0" step="1" placeholder="可选，留空表示未填写"></label>
<label>职业<input v-model.trim="cardInformationForm.profession" maxlength="120" placeholder="可选"></label>
<label>特征<input v-model.trim="cardInformationForm.traits" maxlength="2600" placeholder="可选，多项用顿号或逗号分隔"></label>
<label>是否反击战术<select v-model="cardInformationForm.isCounterTactic"><option value="">未填写</option><option value="true">是</option><option value="false">否</option></select></label>
</div></fieldset><label v-if="artForm.kind === 'gallery-card'" class="full-field">联动卡卡效（可选）<textarea v-model.trim="artForm.effect" rows="4" maxlength="2000" placeholder="填写在画廊展示的正式卡效文本；不会接入对局结算"></textarea></label><fieldset class="metadata-choice"><legend>收录产品（可多选） <button v-if="canWrite" type="button" @click="openProductDialog">新建产品</button></legend><label v-for="item in products.filter(product => product.active || artForm.productIds.includes(product.id))" :key="item.id" class="check"><input v-model="artForm.productIds" type="checkbox" :value="item.id"><span>{{ item.name }}<small>{{ item.categoryName || '未分类' }} · {{ item.source === 'catalog' ? '卡牌目录' : '画廊资料' }}</small></span></label></fieldset><fieldset class="metadata-choice"><legend>罕贵（可多选） <button v-if="canWrite" type="button" @click="rarityManagerOpen = !rarityManagerOpen">管理罕贵</button></legend><label v-for="item in rarities.filter(rarity => rarity.active || artForm.rarityIds.includes(rarity.id))" :key="item.id" class="check"><input v-model="artForm.rarityIds" type="checkbox" :value="item.id">{{ item.code }} · {{ item.name }}</label><p v-if="!rarities.length">尚未建立罕贵定义。</p></fieldset><label v-if="!artForm.id">卡图素材<SiteMediaPicker v-model="artForm.mediaAssetId" kind="card-art" :selected-media="media.find(item => item.id === artForm.mediaAssetId)" @selected="uploaded"/></label><label class="check"><input v-model="artForm.active" type="checkbox" :disabled="artForm.builtIn">启用并在画廊展示</label></div><MediaUploadField v-if="canWrite && !artForm.id" kind="card-art" :initial-alt="artForm.kind === 'gallery-card' ? artForm.displayName || '联动卡图' : selectedBaseCard?.nameZh || '异画卡图'" @uploaded="uploaded" @notice="notice"/><section v-if="rarityManagerOpen" class="inline-manager"><h5>可复用罕贵</h5><div class="form-grid"><label>罕贵代码<input v-model.trim="rarityForm.code" maxlength="40" placeholder="例如：UR"></label><label>显示名称<input v-model.trim="rarityForm.name" maxlength="80" placeholder="例如：终极罕贵"></label><label class="check"><input v-model="rarityForm.active" type="checkbox">可继续选用</label></div><div class="actions"><button @click="resetRarity">清空</button><button class="primary" @click="saveRarity">保存罕贵定义</button></div><article v-for="rarity in rarities" :key="rarity.id"><span><b>{{ rarity.code }}</b> · {{ rarity.name }} · {{ rarity.active ? '可用' : '已停用' }}</span><button @click="editRarity(rarity)">编辑</button></article></section><div class="actions"><button @click="closeEditor">取消</button><button v-if="canWrite" class="primary" @click="saveArt">保存卡片资料</button></div></section>
    </div>
    <div v-else class="rights-workspace">
      <p>权益范围 · {{ isSample ? '验收样本' : usesSharedGallery ? '仅测试服' : '当前服务器，测试服权益独立' }}</p>
      <nav class="rights-tabs" aria-label="权益工作区">
        <button :aria-pressed="rightArea==='history'" @click="rightArea='history'">权益记录</button>
        <button :aria-pressed="rightArea==='rules'" @click="rightArea='rules'">自动规则</button>
        <template v-if="canWrite">
          <button :aria-pressed="rightArea==='event'" @click="rightArea='event'">活动名单</button>
          <button :aria-pressed="rightArea==='season'" @click="rightArea='season'">赛季派发</button>
          <button :aria-pressed="rightArea==='grant'" @click="rightArea='grant'">单人补发</button>
        </template>
      </nav>
      <p v-if="!platformState.account" role="alert">登录已失效，权益记录已清空</p>
      <p v-else-if="rightsError" role="alert">{{ rightsError }} <button @click="reloadRights">重试</button></p>
      <p v-else-if="!rightsLoaded" role="status">正在读取权益资料…</p>
      <template v-else>
    <section v-if="canWrite && rightArea === 'grant'" class="grant-panel"><h4>直接派发（兜底）</h4><p>赛季达段、赛季结算和活动派发将使用同一权益记录；此处可处理补发、修正与活动名单。</p><div class="form-grid"><label>异画<button class="art-choice" type="button" @click="openArtPicker('grant')">{{ selectedArt ? `${selectedArt.artCode} · ${selectedArt.displayName}` : '打开异画卡查选择' }}</button></label><AdminAccountPicker v-model="grantForm.accountId"/><label>派发来源<select v-model="grantForm.sourceKind"><option value="manual">后台直接派发</option><option value="rank-reached">赛季达到段位</option><option value="season-final">赛季结算</option><option value="event">活动派发</option></select></label><label>派发原因<input v-model.trim="grantForm.sourceReference" maxlength="240" :placeholder="selectedArt ? `例如：${selectedArt.displayName} 补发` : '可留空；填写后会原样展示给玩家'"></label></div><button v-if="hasPermission('admin.content.draft')" class="primary" @click="grant">派发异画权益</button></section>
    <section v-if="rightArea === 'rules'" class="award-rules"><h4>自动派发规则</h4><p>“达到段位”规则保存并启用时会为当前已达标玩家补发，之后在排位结算后继续检查；“赛季结算”和“最强主宰”在后台归档旧赛季时自动执行（“最强主宰”不填赛季＝长期生效，新主宰上线后补建一条对应规则即可）；活动规则需由管理员在名单确认后执行。</p><template v-if="canWrite"><div class="form-grid"><label>异画<button class="art-choice" type="button" @click="openArtPicker('rule')">{{ selectedRuleArt ? `${selectedRuleArt.artCode} · ${selectedRuleArt.displayName}` : '打开异画卡查选择' }}</button></label><label>规则类型<select v-model="ruleForm.kind"><option value="rank-reached">赛季达到段位</option><option value="season-final">赛季结算</option><option value="master-champion-season-final">赛季最强主宰</option><option value="event">活动派发</option></select></label><label v-if="ruleForm.kind !== 'event'">对应赛季<select v-model="ruleForm.seasonId" :disabled="!ruleSeasonOptions.length"><option value="" disabled>{{ seasonCatalogError ? '赛季目录读取失败' : '请选择赛季' }}</option><option v-for="season in ruleSeasonOptions" :key="season.id" :value="season.id">{{ season.label }}</option></select><small v-if="seasonCatalogError" class="field-error">{{ seasonCatalogError }}</small></label><label v-else>活动编号<input v-model.trim="ruleForm.eventId" maxlength="160" placeholder="例如：2026-国庆活动"></label><label v-if="ruleForm.kind === 'master-champion-season-final'">指定主宰<select v-model="ruleForm.masterId"><option value="">所有最强主宰得主</option><option v-for="card in catalog.filter(item => item.cardType === 'master')" :key="card.id" :value="card.id">{{ card.nameZh }}</option></select></label><label v-if="ruleForm.kind === 'rank-reached' || ruleForm.kind === 'season-final'">最低段位<select v-model.number="ruleForm.minimumTierIndex"><option v-for="index in 5" :key="index - 1" :value="index - 1">第 {{ index }} 档及以上</option></select></label><label class="check"><input v-model="ruleForm.active" type="checkbox">启用此规则</label></div><dl class="rule-explanation rule-draft-explanation" aria-label="当前规则派发说明"><div><dt>达成条件</dt><dd>{{ ruleExplanation.condition }}</dd></div><div><dt>发放时机</dt><dd>{{ ruleExplanation.timing }}</dd></div><div><dt>共同前提</dt><dd>{{ ruleExplanation.prerequisite }}</dd></div></dl><div class="actions"><button @click="resetRule">清空</button><button v-if="hasPermission('admin.content.draft')" class="primary" @click="saveRule">保存规则</button></div></template><article v-for="rule in awardRules" :key="rule.id" :class="{ inactive: !rule.active }"><div><b>{{ artById.get(rule.alternateArtId)?.displayName || rule.alternateArtId }}</b><span>{{ rule.kind === 'rank-reached' ? `赛季达段 · ${rule.seasonId} · 第 ${rule.minimumTierIndex + 1} 档及以上` : rule.kind === 'season-final' ? `赛季结算 · ${rule.seasonId} · 第 ${rule.minimumTierIndex + 1} 档及以上` : rule.kind === 'master-champion-season-final' ? `赛季最强主宰 · ${rule.seasonId} · ${rule.masterId || '全部主宰'}` : `活动派发 · ${rule.eventId}` }}</span><small>{{ rule.active ? '已启用' : '已停用' }}</small><dl class="rule-explanation" aria-label="已保存规则派发说明"><div><dt>达成条件</dt><dd>{{ explainRule(rule).condition }}</dd></div><div><dt>发放时机</dt><dd>{{ explainRule(rule).timing }}</dd></div></dl></div><button v-if="canWrite" @click="editRule(rule)">编辑</button></article><p v-if="!awardRules.length">尚未设置自动派发规则。</p></section>
    <section v-if="canWrite && rightArea === 'season'" class="event-dispatch"><h4>赛季排位参与者派发</h4><p>选择异画后先预览。默认只覆盖本赛季参与过排位的玩家；也可明确填写一个历史赛季。确认后同一异画、同一赛季只会派发一次。</p><div class="form-grid"><label>异画<button class="art-choice" type="button" @click="openArtPicker('participants')">{{ selectedParticipantArt ? `${selectedParticipantArt.artCode} · ${selectedParticipantArt.displayName}` : '打开异画卡查选择' }}</button></label><label>派发范围<select v-model="rankedParticipantScope" @change="betaGrantPreview = null"><option value="current">本赛季参与过排位的玩家</option><option value="specified">指定赛季参与过排位的玩家</option></select></label><label v-if="rankedParticipantScope === 'specified'">指定赛季<input v-model.trim="betaGrantForm.seasonId" maxlength="100" placeholder="例如：S01" @input="betaGrantPreview = null"></label></div><p v-if="betaGrantPreview">{{ betaGrantPreview.seasonId }} 赛季可参与 {{ betaGrantPreview.eligibleAccounts }} 人；已拥有同来源权益 {{ betaGrantPreview.alreadyGranted }} 人；本次新增 {{ betaGrantPreview.toGrant }} 人。</p><div class="actions"><button @click="previewBetaGrant">预览派发范围</button><button v-if="betaGrantPreview && hasPermission('admin.content.draft')" class="primary" @click="dispatchBetaGrant">确认派发</button></div></section>
    <p v-if="canWrite && rightArea === 'event' && !awardRules.some(rule => rule.active && rule.kind === 'event')">请先在自动规则中启用活动派发规则。</p>
    <section v-else-if="canWrite && rightArea === 'event'" class="event-dispatch"><h4>执行活动名单</h4><p>逐名从统一账号候选加入获奖玩家；重名账号以唯一玩家ID区分，系统提交前仍会校验账号状态。</p><AdminAccountPicker v-model="eventAccountId" label="加入获奖玩家" @change="addEventAccount"/><div class="event-accounts"><p v-if="!eventAccounts.length">尚未加入获奖玩家。</p><button v-for="account in eventAccounts" :key="account.id" type="button" @click="removeEventAccount(account.id)"><b>{{ account.username }}</b><code>{{ account.id }}</code><span>移除</span></button></div><div v-for="rule in awardRules.filter(rule => rule.active && rule.kind === 'event')" :key="rule.id" class="event-rule"><span>{{ artById.get(rule.alternateArtId)?.displayName || rule.alternateArtId }} · {{ rule.eventId }}</span><button v-if="hasPermission('admin.content.draft')" class="primary" @click="dispatchEvent(rule)">按此规则派发</button></div></section>
    <p v-if="rightArea === 'history' && grantError" role="alert">{{ grantError }} <button @click="searchGrantRegistry(1)">重试</button></p>
    <section v-else-if="rightArea === 'history'" class="grant-list" :aria-busy="grantRegistryBusy"><header><div><h4>派发记录</h4><p>由服务端按条件查询，共 {{ grantRegistry.total }} 条；当前只加载本页 {{ grantRegistry.items.length }} 条。</p></div><button v-if="grantFilters.query || grantFilters.sourceKind || grantFilters.state" type="button" @click="resetGrantFilters">清除筛选</button></header><form class="grant-filters" @submit.prevent="searchGrantRegistry(1)"><label>搜索<input v-model.trim="grantFilters.query" type="search" maxlength="160" placeholder="玩家、异画或派发原因"></label><label>来源<select v-model="grantFilters.sourceKind"><option value="">全部来源</option><option value="manual">后台直接派发</option><option value="rank-reached">赛季达到段位</option><option value="season-final">赛季结算</option><option value="master-champion-season-final">赛季最强主宰</option><option value="ranked-participants">排位参与者</option><option value="event">活动派发</option></select></label><label>状态<select v-model="grantFilters.state"><option value="">全部状态</option><option value="active">有效</option><option value="revoked">已撤回</option></select></label><button class="primary" type="submit" :disabled="grantRegistryBusy">查询</button></form><article v-for="grantRow in grantRegistry.items" :key="grantRow.id" :class="{ revoked: grantRow.revokedAt }"><div><b>{{ grantRow.username }}</b><span>{{ artById.get(grantRow.alternateArtId)?.displayName || grantRow.alternateArtId }}</span><small>{{ grantRow.sourceKind }}{{ grantRow.sourceReference ? ` · ${grantRow.sourceReference}` : '' }} · {{ new Date(grantRow.grantedAt).toLocaleString() }}</small></div><button v-if="!grantRow.revokedAt && hasPermission('admin.content.draft')" class="danger" @click="revoke(grantRow)">撤回</button><em v-else-if="grantRow.revokedAt">已撤回</em></article><p v-if="!grantRegistryBusy && !grantRegistry.total">没有符合当前筛选条件的派发记录。</p><footer v-if="grantRegistry.total" role="navigation" aria-label="派发记录分页"><span>第 {{ grantRegistry.page }} / {{ grantRegistryPages }} 页 · 共 {{ grantRegistry.total }} 条</span><div><button :disabled="grantRegistryBusy || grantRegistry.page <= 1" @click="searchGrantRegistry(grantRegistry.page - 1)">上一页</button><button :disabled="grantRegistryBusy || grantRegistry.page >= grantRegistryPages" @click="searchGrantRegistry(grantRegistry.page + 1)">下一页</button></div></footer></section>
      </template>
    </div>
    <Teleport to="body">
      <div v-if="imageDialogOpen && imageTarget && canWrite" class="registry-mask" @click.self="closeImageEditor">
        <section class="image-dialog ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="alternate-art-image-title"><header><div><small>REPLACE ARTWORK</small><h2 id="alternate-art-image-title">更换卡图</h2><p>{{ imageTarget.artCode }} · {{ imageTarget.displayName }}</p></div><button aria-label="关闭" @click="closeImageEditor">×</button></header><div class="image-compare"><figure><figcaption>当前卡图</figcaption><CardImage v-if="imageTarget.builtIn" :card-id="imageTarget.cardImageId" :legacy-url="imageTarget.imageUrl" :alt="imageTarget.displayName" intent="detail"/><img v-else :src="imageTarget.imageUrl" :alt="imageTarget.displayName"></figure><figure><figcaption>待替换卡图</figcaption><img v-if="replacementMedia" :src="replacementMedia.desktopUrl" :alt="replacementMedia.altText"><div v-else class="empty-preview">上传或选择素材后在此预览</div></figure></div><label>已上传卡图<SiteMediaPicker v-model="imageMediaAssetId" kind="card-art" :selected-media="replacementMedia" @selected="replacementUploaded"/></label><MediaUploadField v-if="canWrite" kind="card-art" :initial-alt="`${imageTarget.displayName} 新卡图`" @uploaded="replacementUploaded" @notice="notice"/><p class="identity-note">保存只会替换图片。卡牌身份、编号、卡效、产品、罕贵、构筑与权益记录不会改变。</p><footer><button v-if="imageTarget.builtIn && imageTarget.mediaAssetId" class="danger" @click="restoreCatalogImage">恢复系统卡图</button><span></span><button @click="closeImageEditor">取消</button><button v-if="canWrite" class="primary" :disabled="!imageMediaAssetId" @click="saveReplacementImage">确认更换</button></footer></section>
      </div>
      <div v-if="productDialogOpen" class="registry-mask" @click.self="productDialogOpen = false">
        <section class="product-dialog ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="alternate-art-product-title"><header><div><small>GALLERY PRODUCT</small><h2 id="alternate-art-product-title">新建画廊收录产品</h2></div><button aria-label="关闭" @click="productDialogOpen = false">×</button></header><p>用于画廊的卡片归属、筛选与排序，可直接选用。</p><label>收录产品名称<input v-model.trim="productForm.title" maxlength="100" placeholder="例如：联动纪念卡系列"></label><p v-if="pendingProductId" class="draft-state">收录产品已创建。列表刷新失败时可重试回选。</p><footer><button @click="productDialogOpen = false">取消</button><button v-if="canWrite" class="primary" :disabled="productSaving" @click="saveGalleryProduct">{{ pendingProductId ? '重试回选已建产品' : productSaving ? '保存中…' : '保存并选用' }}</button></footer></section>
      </div>
      <div v-if="productFilterDialogOpen && canWrite" class="registry-mask" @click.self="productFilterDialogOpen = false">
        <section class="product-dialog product-filter-dialog ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="gallery-product-filter-title"><header><div><small>GALLERY FILTERS</small><h2 id="gallery-product-filter-title">管理收录产品</h2></div><button aria-label="关闭" @click="productFilterDialogOpen = false">×</button></header><p>发布顺序数字越小越靠前。停用或隐藏筛选不会删除卡片归属；改名仅更新画廊标签。</p><form class="managed-product-form" @submit.prevent="saveManagedProduct"><label>产品名称<input v-model.trim="managedProductForm.name" maxlength="100" :disabled="managedProductSaving" required></label><label class="inline-check"><input v-model="managedProductForm.active" type="checkbox" :disabled="managedProductSaving">启用</label><button type="submit" :disabled="!canWrite || managedProductSaving">{{ managedProductSaving ? '保存中…' : managedProductForm.id ? '保存产品' : '新建产品' }}</button><button v-if="managedProductForm.id" type="button" :disabled="managedProductSaving" @click="editManagedProduct()">取消编辑</button></form><div class="product-filter-list"><article v-for="item in products" :key="item.id" class="product-settings-row"><label class="product-filter-toggle"><input type="checkbox" :checked="productFilterChecked(item)" :disabled="!canWrite || productFilterPending[item.id] !== undefined" @change="onProductFilterChange(item, $event)"><span><b>{{ item.name }}</b><small>{{ item.categoryName || '未分类' }} · {{ item.source === 'catalog' ? '卡牌目录' : '画廊资料' }}</small><small>{{ item.active ? '已启用' : '已停用' }}</small></span></label><button type="button" :disabled="!canWrite || managedProductSaving" @click="editManagedProduct(item)">编辑产品</button><div class="product-order-controls"><label>发布顺序<input :value="productOrderDrafts[item.id] ?? item.releaseOrder ?? 0" type="number" min="0" max="100000" step="1" :disabled="!canWrite || productFilterPending[item.id] !== undefined" @input="productOrderDrafts[item.id] = Number(($event.target as HTMLInputElement).value)"></label><button type="button" :disabled="!canWrite || productFilterPending[item.id] !== undefined" @click="saveProductOrder(item)">保存顺序</button></div></article></div><footer><button @click="productFilterDialogOpen = false">完成</button></footer></section>
      </div>
      <div v-if="productMergeDialogOpen && canWrite" class="registry-mask" @click.self="productMergeDialogOpen = false">
        <section class="product-dialog product-merge-dialog ui-state-scope" role="dialog" aria-modal="true" aria-labelledby="alternate-art-product-merge-title"><header><div><small>MERGE PRODUCTS</small><h2 id="alternate-art-product-merge-title">合并重复产品</h2></div><button aria-label="关闭" @click="productMergeDialogOpen = false">×</button></header><p>保留一个画廊收录产品，迁移卡片归属并隐藏重复来源。商品稿件与商品链接保持独立。</p><label>保留产品<select v-model="productMergeForm.targetProductId"><option value="">请选择最终保留的产品</option><option v-for="item in products.filter(product => product.active)" :key="item.id" :value="item.id">{{ item.name }} · {{ item.categoryName || '未分类' }} · {{ item.source === 'catalog' ? '卡牌目录' : '画廊资料' }}</option></select></label><fieldset class="merge-sources"><legend>合并这些重复来源</legend><label v-for="item in products.filter(product => product.id !== productMergeForm.targetProductId)" :key="item.id"><input v-model="productMergeForm.sourceProductIds" type="checkbox" :value="item.id"><span><b>{{ item.name }}</b><small>{{ item.categoryName || '未分类' }} · {{ item.source === 'catalog' ? '卡牌目录' : '画廊资料' }}</small></span></label></fieldset><footer><button @click="productMergeDialogOpen = false">取消</button><button v-if="canWrite" class="primary" :disabled="!productMergeForm.targetProductId || !productMergeForm.sourceProductIds.length" @click="mergeProducts">核对并合并</button></footer></section>
      </div>
      <SingleCardPicker v-if="artPickerTarget" :title="artPickerTarget === 'base' ? '选择异画绑定的原卡' : '选择异画'" :items="artPickerTarget === 'base' ? basePickerItems : artPickerItems" @select="choosePickerItem" @close="artPickerTarget = null"/>
    </Teleport>
    </template>
  </section>
</template>

<style scoped>
.cross-search,.rights-tabs{display:flex;flex-wrap:wrap;align-items:center;gap:8px;margin:10px 0;overflow-wrap:anywhere}
.cross-search input{min-width:0;max-width:100%;flex:1 1 160px}.cross-search small,.metadata small{color:#f0cf8c}
.rights-tabs button[aria-pressed=true]{background:#3c2d10;color:#ffdc98;border-color:#bba362}
.metadata{padding:14px 0;overflow-wrap:anywhere}.metadata .chips,.metadata .row-actions{display:flex;gap:6px;flex-wrap:wrap;margin:12px 0}
.metadata em{font-style:normal;padding:5px;border:1px solid #486073}

.shared-gallery-source{margin-bottom:16px}.shared-gallery-source>div{min-width:0}.shared-gallery-source>a{display:flex;align-items:center;justify-content:center;box-sizing:border-box;min-height:44px;flex-shrink:0;padding:10px 14px;border:1px solid #8b773c;background:#221d11;color:#efd27b;font-weight:900;text-align:center;text-decoration:none}.shared-gallery-source>a:focus-visible{outline:2px solid #60d2d9;outline-offset:3px}
.alternate-admin{padding:22px;border:1px solid #35424a;background:#0e161d}.alternate-admin>header{display:flex;justify-content:space-between;gap:18px;margin:-22px -22px 20px;padding:22px;border-bottom:1px solid #35424a;background:#101821}.alternate-admin h3,.alternate-admin h4{margin:5px 0 10px}.alternate-admin p,.alternate-admin span,.alternate-admin small{color:#93a0a6;font-size:14px;line-height:1.65}.alternate-admin small{color:#56c4cc;font-family:monospace;letter-spacing:.08em}.alternate-admin button,.alternate-admin input,.alternate-admin select{box-sizing:border-box;min-height:38px;padding:8px 10px;border:1px solid #4a5860;background:#070d12;color:#fff;font-size:14px}.art-editor,.art-list,.grant-panel,.grant-list,.product-editor{margin-top:16px;padding:16px;border:1px solid #35424a;background:#091016}.form-grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:10px}.form-grid label{display:grid;gap:5px;color:#c4ccce;font-size:13px;font-weight:800}.form-grid .check{display:flex;align-items:center;gap:8px}.actions{display:flex;justify-content:flex-end;gap:8px;margin-top:12px}.primary{border-color:#d8ba68!important;background:#d8ba68!important;color:#080b0d!important;font-weight:900}.art-list article,.grant-list article,.product-editor article{display:flex;align-items:center;gap:12px;margin-top:8px;padding:9px;border:1px solid #35424a;background:#101820}.art-list img,.art-list :deep(.l12-card-image){width:46px;height:64px;flex:0 0 46px;object-fit:cover}.art-list article div,.grant-list article div{display:grid;min-width:0;gap:3px;flex:1}.art-list button,.grant-list button,.product-editor button{margin-left:auto}.grant-panel>p{margin-top:-4px}.grant-list article.revoked{opacity:.58}.danger{border-color:#81434c!important;background:#281117!important;color:#eea6ae!important}@media(max-width:760px){.alternate-admin>header{align-items:flex-start;flex-direction:column}.form-grid{grid-template-columns:1fr}}
.award-rules,.event-dispatch{margin-top:16px;padding:16px;border:1px solid #35424a;background:#091016}.award-rules article{display:flex;align-items:center;gap:12px;margin-top:8px;padding:9px;border:1px solid #35424a;background:#101820}.award-rules article div{display:grid;min-width:0;gap:3px;flex:1}.award-rules article.inactive{opacity:.58}.event-dispatch textarea{box-sizing:border-box;width:100%;margin:8px 0;padding:10px;border:1px solid #4a5860;background:#070d12;color:#fff;font:14px/1.5 ui-monospace,monospace}.event-rule{display:flex;align-items:center;justify-content:space-between;gap:10px;margin-top:8px;padding:9px;border:1px solid #35424a}.event-rule span{color:#c4ccce}.art-choice{text-align:left;font-weight:800}.art-picker-mask{position:fixed;z-index:3400;inset:0;display:grid;padding:36px;background:var(--l12-scrim-modal,rgba(1,4,7,.86));place-items:center}.art-picker{display:grid;width:min(1080px,96vw);height:min(780px,90vh);grid-template-rows:auto auto minmax(0,1fr);border:1px solid #66572b;background:#0b1116;color:#eff2ef;box-shadow:0 30px 100px #000}.art-picker>header{display:flex;align-items:center;justify-content:space-between;padding:15px 18px;border-bottom:1px solid #374147}.art-picker h2{margin:4px 0 0;font-size:22px}.art-picker small{color:#cfad43;font:900 12px monospace;letter-spacing:.08em}.art-picker>header button{border:0;background:transparent;color:#fff;font-size:28px}.art-picker>input{margin:12px;padding:10px;border:1px solid #445159;background:#070c10;color:#fff;font-weight:800}.art-picker-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(150px,1fr));gap:11px;overflow:auto;padding:14px;align-content:start}.art-picker-card{display:grid;gap:6px;padding:8px;border:1px solid #39464d;background:#111a21;color:#fff;text-align:left}.art-picker-card:hover{border-color:#e1bd50;box-shadow:0 0 14px #c598383d}.art-picker-card img{width:100%;aspect-ratio:5/7;object-fit:cover;background:#050708}.art-picker-card b,.art-picker-card small,.art-picker-card span{overflow:hidden;text-overflow:ellipsis;white-space:nowrap}.art-picker-card span{color:#93a0a6;font-size:12px}@media(max-width:760px){.art-picker-mask{padding:8px}.art-picker{width:100%;height:96vh}.art-picker-grid{grid-template-columns:repeat(auto-fill,minmax(110px,1fr))}}
.event-accounts{display:grid;gap:6px;margin:10px 0}.event-accounts>button{display:grid;grid-template-columns:minmax(0,1fr) auto;gap:3px;text-align:left}.event-accounts>button code{overflow-wrap:anywhere;color:#7bcbd0}.event-accounts>button span{grid-column:2;grid-row:1/3;align-self:center;color:#e8b0b6}
.grant-list>header,.grant-list>footer{display:flex;align-items:flex-start;justify-content:space-between;gap:12px}.grant-list>header h4,.grant-list>header p{margin:0}.grant-list>footer{align-items:center;margin-top:12px;padding-top:12px;border-top:1px solid #35424a}.grant-list>footer>div{display:flex;gap:8px}.grant-filters{display:grid;grid-template-columns:minmax(220px,2fr) repeat(2,minmax(150px,1fr)) auto;align-items:end;gap:8px;margin-top:14px}.grant-filters label{display:grid;gap:5px;color:#c4ccce;font-size:13px;font-weight:800}.field-error{color:#eea6ae!important;letter-spacing:0!important}@media(max-width:760px){.grant-list>header,.grant-list>footer{align-items:stretch;flex-direction:column}.grant-list>footer>div,.grant-list>footer button{width:100%}.grant-filters{grid-template-columns:1fr}}
.art-registry-entry{display:flex;align-items:center;justify-content:space-between;gap:18px}.art-registry-entry h4,.art-registry-entry p{margin:0}.registry-mask{position:fixed;z-index:3500;inset:0;display:grid;place-items:center;padding:32px;background:var(--l12-scrim-modal,rgba(1,4,7,.86))}.registry-modal{display:grid;width:min(1040px,94vw);height:min(760px,90vh);grid-template-rows:auto auto minmax(0,1fr) auto;border:1px solid #66572b;background:#0b1116;color:#eff2ef;box-shadow:0 30px 100px #000}.registry-modal>header,.registry-modal>footer{display:flex;align-items:center;justify-content:space-between;gap:14px;padding:14px 18px;border-bottom:1px solid #374147}.registry-modal>header h2{margin:4px 0 0}.registry-modal>header small{color:#cfad43;font:900 12px monospace;letter-spacing:.08em}.registry-modal>header button{border:0;background:transparent;color:#fff;font-size:28px}.registry-filters{display:grid;grid-template-columns:repeat(3,minmax(0,1fr)) auto auto;align-items:end;gap:8px;padding:12px 18px;border-bottom:1px solid #283238}.registry-filters label{display:grid;gap:5px;color:#aeb8bb;font-size:13px;font-weight:900}.registry-filters input,.registry-filters button,.registry-modal>footer button{box-sizing:border-box;min-height:38px;padding:8px 10px;border:1px solid #4a5860;background:#070d12;color:#fff}.registry-results{overflow:auto;padding:12px 18px}.registry-results article{display:grid;grid-template-columns:46px minmax(0,1fr) auto;align-items:center;gap:12px;margin-bottom:8px;padding:9px;border:1px solid #35424a;background:#101820}.registry-results img,.registry-results :deep(.l12-card-image){width:46px;height:64px;object-fit:cover}.registry-results article>div{display:grid;gap:3px}.registry-results span,.registry-results small{color:#93a0a6;font-size:13px}.registry-results article>button{min-height:34px;padding:7px 10px;border:1px solid #4a5860;background:#070d12;color:#fff}.registry-modal>footer{border-top:1px solid #374147;border-bottom:0}.registry-modal>footer span{color:#93a0a6}.registry-modal>footer div{display:flex;gap:8px}.registry-modal button:disabled{cursor:not-allowed;opacity:.42}@media(max-width:760px){.art-registry-entry{align-items:stretch;flex-direction:column}.registry-mask{padding:8px}.registry-modal{width:100%;height:96dvh}.registry-filters{grid-template-columns:1fr 1fr}.registry-filters label:first-child{grid-column:1/-1}.registry-results{padding:9px}.registry-results article{grid-template-columns:38px minmax(0,1fr)}.registry-results img,.registry-results :deep(.l12-card-image){width:38px;height:54px}.registry-results article>button{grid-column:1/-1}.registry-modal>footer{align-items:flex-start;flex-direction:column}.registry-modal>footer div,.registry-modal>footer button{width:100%}}
.alternate-admin,.alternate-admin>*,.product-editor,.art-editor,.grant-panel,.award-rules,.event-dispatch,.form-grid,.form-grid>*{box-sizing:border-box;min-width:0;max-width:100%}.alternate-admin button,.alternate-admin input,.alternate-admin select,.alternate-admin textarea{max-width:100%;min-width:0;white-space:normal}@media(max-width:380px){.alternate-admin{padding:14px}.alternate-admin>header{margin:-14px -14px 14px;padding:14px}.product-editor,.art-editor,.grant-panel,.art-list,.grant-list,.award-rules,.event-dispatch{padding:10px}}
.full-field,.metadata-choice{grid-column:1/-1}.metadata-choice{display:grid;grid-template-columns:repeat(auto-fill,minmax(220px,1fr));gap:7px;padding:12px;border:1px solid #35424a}.metadata-choice legend{padding:0 6px;color:#d9c176;font-weight:900}.metadata-choice .check{justify-content:flex-start;padding:7px;background:#101820}.metadata-choice small{margin-left:auto}.product-groups{display:grid;grid-template-columns:repeat(auto-fill,minmax(280px,1fr));gap:6px;max-height:220px;overflow:auto}.product-groups article{margin:0}.form-grid textarea{width:100%;resize:vertical}@media(max-width:760px){.full-field,.metadata-choice{grid-column:auto}}
.workspace-tabs{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:1px;margin-bottom:16px;border:1px solid #35424a;background:#35424a}.workspace-tabs button{border:0;background:#0a1117;color:#aab4b7;font-weight:900}.workspace-tabs button.active{background:#273039;color:#f0ce67;box-shadow:inset 0 -3px #d7b64c}.task-strip{display:flex;align-items:center;justify-content:space-between;gap:18px;padding:18px;border:1px solid #5b4e2c;background:linear-gradient(110deg,#15170f,#0a1218 58%)}.task-strip h4,.task-strip p{margin:2px 0}.gallery-filters{display:grid;grid-template-columns:2fr repeat(6,minmax(120px,1fr));gap:8px;margin-top:14px;padding:14px;border:1px solid #35424a;background:#091016}.gallery-filters label,.image-dialog>label,.product-dialog>label{display:grid;gap:5px;color:#c4ccce;font-size:13px;font-weight:800}.filter-actions{display:flex;grid-column:1/-1;justify-content:flex-end;gap:8px}.gallery-list{margin-top:14px;border:1px solid #35424a;background:#091016}.gallery-list>header,.gallery-list>footer{display:flex;align-items:center;justify-content:space-between;gap:12px;padding:14px 16px;border-bottom:1px solid #35424a}.gallery-list>footer{border-top:1px solid #35424a;border-bottom:0}.gallery-list>footer>div{display:flex;gap:8px}.gallery-list article{display:grid;grid-template-columns:64px minmax(0,1fr) auto;align-items:center;gap:14px;padding:12px 16px;border-bottom:1px solid #29343a}.gallery-list .gallery-card-open{width:64px;height:90px;overflow:hidden}.gallery-list .gallery-card-open>img,.gallery-list .gallery-card-open>:deep(.l12-card-image){display:block;width:100%;height:100%;object-fit:contain;background:#050708}.gallery-list .gallery-card-open>:deep(.l12-card-image__img){object-fit:contain!important}.art-summary{display:grid;gap:5px}.art-summary>b{font-size:17px}.chips{display:flex;flex-wrap:wrap;gap:5px}.chips em{display:inline-flex;gap:4px;padding:3px 7px;border:1px solid #4a555a;background:#111a20;color:#cdd4d5;font-size:12px;font-style:normal}.chips small{padding-left:4px;border-left:1px solid #776a3d;color:#e2c360;font-family:inherit;letter-spacing:0}.row-actions{display:flex;gap:8px}.editor-heading,.image-dialog>header,.product-dialog>header{display:flex;align-items:center;justify-content:space-between;gap:14px}.editor-heading h4,.image-dialog h2,.product-dialog h2{margin:3px 0}.inline-manager{grid-column:1/-1;margin-top:14px;padding:14px;border:1px solid #35424a;background:#0e171e}.inline-manager article{display:flex;align-items:center;gap:10px;margin-top:7px;padding:8px;border:1px solid #2f3a40}.inline-manager article button{margin-left:auto}.image-dialog,.product-dialog{width:min(900px,94vw);max-height:92vh;overflow:auto;padding:18px;border:1px solid #66572b;background:#0b1116;color:#eff2ef;box-shadow:0 30px 100px #000}.product-dialog{width:min(560px,94vw)}.image-dialog>header,.product-dialog>header{margin:-18px -18px 18px;padding:16px 18px;border-bottom:1px solid #374147}.image-dialog>header button,.product-dialog>header button{border:0;background:transparent;color:#fff;font-size:28px}.image-compare{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:16px;margin-bottom:16px}.image-compare figure{display:grid;justify-items:center;gap:8px;margin:0;padding:12px;border:1px solid #35424a;background:#070d12}.image-compare figcaption{justify-self:start;color:#cdd4d5;font-weight:900}.image-compare img,.image-compare :deep(.l12-card-image),.empty-preview{width:min(250px,100%);aspect-ratio:5/7;object-fit:contain;background:#020405}.empty-preview{display:grid;align-items:center;padding:15px;color:#78868c;text-align:center}.identity-note,.draft-state{padding:10px;border-left:3px solid #d1b34e;background:#17160e}.image-dialog>footer,.product-dialog>footer{display:flex;align-items:center;justify-content:flex-end;gap:8px;margin-top:16px}.image-dialog>footer>span{flex:1}.product-dialog>label{margin-top:12px}.rights-workspace>.grant-panel:first-child{margin-top:0}
@media(max-width:1050px){.gallery-filters{grid-template-columns:repeat(3,minmax(0,1fr))}.gallery-filters label:first-child{grid-column:span 2}}
@media(max-width:760px){.task-strip,.gallery-list>header,.gallery-list>footer{align-items:stretch;flex-direction:column}.gallery-filters{grid-template-columns:1fr}.gallery-filters label:first-child{grid-column:auto}.gallery-list article{grid-template-columns:52px minmax(0,1fr);padding:10px}.gallery-list .gallery-card-open{width:52px;height:74px}.row-actions{grid-column:1/-1}.row-actions button{flex:1}.image-compare{grid-template-columns:1fr}.image-compare img,.image-compare :deep(.l12-card-image),.empty-preview{width:min(210px,100%)}.image-dialog,.product-dialog{width:calc(100vw - 16px);max-height:96dvh;padding:14px}.image-dialog>header,.product-dialog>header{margin:-14px -14px 14px;padding:14px}.image-dialog>footer,.product-dialog>footer{align-items:stretch;flex-direction:column}.image-dialog>footer button,.product-dialog>footer button{width:100%}.workspace-tabs{position:sticky;z-index:3;top:0}}
.gallery-filters{grid-template-columns:repeat(3,minmax(120px,1fr))}.art-editor{position:fixed;z-index:3300;inset:4vh max(16px,5vw);overflow:auto;margin:0;padding:20px;border-color:#66572b;box-shadow:0 30px 100px #000}.art-editor>.editor-heading{position:sticky;z-index:2;top:-20px;margin:-20px -20px 18px;padding:16px 20px;border-bottom:1px solid #374147;background:#0b1116}@media(max-width:760px){.gallery-filters{grid-template-columns:1fr}.art-editor{inset:8px;padding:14px}.art-editor>.editor-heading{top:-14px;margin:-14px -14px 14px;padding:14px}}
/* Teleported dialogs are outside .alternate-admin and need their own control baseline. */
.image-dialog>footer>button,.product-dialog>footer>button,.product-dialog>label>input,.product-dialog>label>select{box-sizing:border-box;min-height:38px;padding:8px 10px;border:1px solid #4a5860;background:#070d12;color:#fff;font:inherit}
@media(max-width:900px),(pointer:coarse){.image-dialog>header>button,.product-dialog>header>button{box-sizing:border-box;min-width:44px;min-height:44px;flex:0 0 44px;padding:0}.image-dialog>footer>button,.product-dialog>footer>button,.product-dialog>label>input,.product-dialog>label>select{min-height:44px}.product-dialog>label>select{height:44px}}
.task-actions{display:flex;flex-wrap:wrap;justify-content:flex-end;gap:8px}.merge-sources{display:grid;gap:7px;max-height:320px;overflow:auto;margin:14px 0 0;padding:12px;border:1px solid #35424a}.merge-sources legend{padding:0 6px;color:#d9c176;font-weight:900}.merge-sources label{display:flex;align-items:center;gap:9px;padding:8px;background:#101820}.merge-sources label span{display:grid;gap:2px}.merge-sources label small{color:#93a0a6}.product-merge-dialog{width:min(720px,94vw)}
.product-filter-dialog{width:min(720px,94vw)}.product-filter-list{display:grid;gap:7px;max-height:min(58vh,520px);overflow:auto;margin-top:14px}.product-filter-list label{display:flex;align-items:center;gap:10px;padding:10px;border:1px solid #35424a;background:#101820;color:#e2e7e7}.product-filter-list label>span{display:grid;gap:2px}.product-filter-list small{color:#93a0a6}
@media(max-width:760px){.task-actions{width:100%;justify-content:stretch}.task-actions button{flex:1}.merge-sources label{align-items:flex-start}.product-merge-dialog,.product-filter-dialog{width:calc(100vw - 16px)}}
.gallery-list .gallery-card-open{display:block;min-width:0;padding:0;border:0;background:transparent;cursor:zoom-in}.gallery-card-open:focus-visible{outline:2px solid #54c7cf;outline-offset:3px}.product-settings-row{display:flex;align-items:center;justify-content:space-between;gap:16px;padding:10px;border-bottom:1px solid #35424a}.product-filter-toggle{flex:1;min-width:0}.product-order-controls{display:flex;align-items:end;gap:8px}.product-order-controls label{display:grid;gap:4px}.product-order-controls input{box-sizing:border-box;width:100px;min-height:38px}.product-order-controls button{min-height:38px}@media(max-width:680px){.product-settings-row{align-items:stretch;flex-direction:column}.product-order-controls input{min-height:44px}.product-order-controls button{min-height:44px}}
.managed-product-form{display:flex;flex-wrap:wrap;align-items:end;gap:10px;margin:16px 0}.managed-product-form>label:first-child{flex:1;min-width:160px}.managed-product-form .inline-check{display:flex;align-items:center;gap:6px}.managed-product-form input:not([type=checkbox]){width:100%;min-height:38px}.managed-product-form button{min-height:38px}
.managed-product-form input:not([type=checkbox]),.product-order-controls input{box-sizing:border-box;border:1px solid #52616a;background:#101820;color:#edf1ef;padding:8px;font:inherit}.managed-product-form button,.product-settings-row>button,.product-order-controls button{border:1px solid #52616a;background:#18252c;color:#edf1ef;padding:8px 12px;cursor:pointer;font:inherit}.managed-product-form button:disabled,.product-settings-row button:disabled{opacity:.5;cursor:wait}.managed-product-form :focus-visible,.product-settings-row :focus-visible{outline:2px solid #64d7d0;outline-offset:2px}
.rule-explanation{display:grid;gap:8px;margin:10px 0;min-width:0;color:#c8d1d4;font-size:13px;line-height:1.6}.rule-explanation>div{display:grid;grid-template-columns:5em minmax(0,1fr);gap:10px;min-width:0}.rule-explanation dt{font-weight:800;color:#e2c360}.rule-explanation dd{min-width:0;margin:0;overflow-wrap:anywhere}.rule-draft-explanation{padding:12px;border:1px solid #4b4933;background:#121811}.award-rules article>div{min-width:0;flex:1}.award-rules article>button{flex-shrink:0}@media(max-width:480px){.rule-explanation>div{grid-template-columns:1fr;gap:2px}.award-rules article{align-items:flex-start}}
</style>
