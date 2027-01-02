<script setup lang="ts">
import CardChoiceField from './CardChoiceField.vue'
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import CardImage from './CardImage.vue'
import { selectDeckCoverCardIds } from './deckCover'
import DeckCover from './DeckCover.vue'
import { deckCountSummary, loadPrivateDeckSummaryPage, validateDeck, type DeckCard, type L12DeckPickerScope,
  type PrivateDeckSummary, type PrivateDeckSummaryPage, type SavedL12Deck } from './decks'
import { platformState, type OperationsCardRestriction } from './platform'
import { landscapeTeleportTarget } from './mobileViewport'

type DeckSelectionCandidate = PrivateDeckSummary | SavedL12Deck

const props = withDefaults(defineProps<{
  open: boolean
  teleportTarget?: string | HTMLElement
  mode: L12DeckPickerScope
  guestDecks?: SavedL12Deck[]
  catalog: DeckCard[]
  lounge?: boolean
  lobbyDeck?: SavedL12Deck
  currentDeckId?: string
  currentDeckRevision?: number
  currentDeckName?: string
  withCity?: boolean
  restrictions?: readonly OperationsCardRestriction[]
  usesSeasonRestrictions?: boolean
  loading?: boolean
  loadFailed?: boolean
  disabled?: boolean
  confirming?: boolean
  actionError?: string
}>(), {
  guestDecks: () => [],
  currentDeckId: '',
  currentDeckRevision: 0,
  currentDeckName: '',
  restrictions: () => [],
  usesSeasonRestrictions: false,
  loading: false,
  disabled: false,
  confirming: false,
  actionError: '',
})

const dialog = ref<HTMLElement | null>(null)
let dialogOpener: HTMLElement | null = null

function onDialogKeydown(event: KeyboardEvent) {
  const root = dialog.value
  if (!props.open || !root || event.defaultPrevented || event.isComposing) return
  if (event.target instanceof Element && event.target !== document.body && !root.contains(event.target)) return
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopPropagation()
    cancel()
    return
  }
  if (event.key !== 'Tab') return
  const controls = root.querySelectorAll<HTMLElement>('button:enabled,input:enabled,select:enabled')
  const first = controls[0]
  const last = controls[controls.length - 1]
  if (!first || !last) return
  if (!root.contains(document.activeElement) || document.activeElement === (event.shiftKey ? first : last)) {
    event.preventDefault()
    const target = event.shiftKey ? last : first
    target.focus()
  }
}

function releaseDialogFocus() {
  if (typeof document === 'undefined') return
  document.removeEventListener('keydown', onDialogKeydown)
  const opener = dialogOpener
  dialogOpener = null
  if (!opener) return
  nextTick(() => {
    if (!dialog.value && opener.isConnected && opener.getClientRects().length
      && !opener.matches(':disabled') && !opener.closest('[inert]')) opener.focus({ preventScroll: true })
  })
}

const emit = defineEmits<{
  cancel: []
  retry: []
  confirm: [deck: DeckSelectionCandidate]
}>()

const comparing = ref(false)
const draftName = ref('')
const draftId = ref('')
const draftRevision = ref(0)
const keywordDraft = ref('')
const keyword = ref('')
const masterId = ref('')
const legal = ref<'' | 'legal' | 'illegal'>('')
const sort = ref<'latest' | 'name'>('latest')
const directoryPage = ref<PrivateDeckSummaryPage | null>(null)
const directoryLoading = ref(false)
const directoryError = ref('')
const pageSize = 30
let selectorEpoch = 0
let requestEpoch = 0
let selectorAlive = true

const authenticated = computed(() => Boolean(platformState.account?.id && platformState.token))

function resetDraftSelection() {
  comparing.value = false
  draftName.value = props.currentDeckName
  draftId.value = props.currentDeckId
  draftRevision.value = props.currentDeckRevision
}

function selectorContextCurrent(epoch: number, accountId: string | undefined, token: string,
    mode: L12DeckPickerScope) {
  return selectorAlive && props.open && selectorEpoch === epoch && props.mode === mode
    && platformState.account?.id === accountId && platformState.token === token
}

async function loadDirectoryPage(page = 1) {
  if (!props.open || !authenticated.value) return
  const epoch = selectorEpoch
  const call = ++requestEpoch
  const accountId = platformState.account?.id
  const token = platformState.token
  const mode = props.mode
  directoryLoading.value = true
  directoryError.value = ''
  try {
    const result = await loadPrivateDeckSummaryPage({
      page,
      pageSize,
      keyword: keyword.value || undefined,
      masterId: masterId.value || undefined,
      legal: legal.value ? legal.value === 'legal' : undefined,
      sort: sort.value,
    })
    if (call === requestEpoch && selectorContextCurrent(epoch, accountId, token, mode)) directoryPage.value = result
  } catch (error) {
    if (call === requestEpoch && selectorContextCurrent(epoch, accountId, token, mode))
      directoryError.value = error instanceof Error ? error.message : '牌库目录暂不可读取'
  } finally {
    if (call === requestEpoch && selectorContextCurrent(epoch, accountId, token, mode)) directoryLoading.value = false
  }
}

watch(() => [props.open, props.mode, platformState.account?.id, platformState.token] as const, ([open]) => {
  selectorEpoch++
  requestEpoch++
  directoryLoading.value = false
  directoryError.value = ''
  directoryPage.value = null
  resetDraftSelection()
  if (open && authenticated.value) void loadDirectoryPage(1)
}, { immediate: true, flush: 'sync' })

onBeforeUnmount(() => {
  selectorAlive = false
  selectorEpoch++
  requestEpoch++
})

// The host keeps the selector mounted between opens. Capture the trigger when
// the dialog opens, once all current-deck props for this mode are available.
watch(() => props.open, open => {
  if (!open) return releaseDialogFocus()
  resetDraftSelection()
  if (typeof document === 'undefined' || typeof HTMLElement === 'undefined') return
  dialogOpener = document.activeElement instanceof HTMLElement ? document.activeElement : null
  document.addEventListener('keydown', onDialogKeydown)
  nextTick(() => dialog.value?.querySelector('button')?.focus({ preventScroll: true }))
}, { immediate: true })
onBeforeUnmount(releaseDialogFocus)

watch([directoryError, () => props.actionError], ([directory, action]) => {
  if ((directory || action) && typeof HTMLElement !== 'undefined') {
    dialog.value?.querySelector('.directory-error')?.scrollIntoView({ block: 'nearest' })
  }
}, { flush: 'post' })

const selectorTitle = computed(() => props.mode === 'tournament'
  ? (props.currentDeckId ? '更换参赛牌库' : '选择参赛牌库') : '更换牌库')
const modeLabel = computed(() => ({
  ranked: '排位匹配',
  casual: '休闲匹配',
  friendly: '好友房',
  tournament: '赛事签到',
  'sandbox-player': '沙盒 · 我方',
  'sandbox-opponent': '沙盒 · 对手',
})[props.mode])
const byId = computed(() => new Map(props.catalog.map(card => [card.id, card])))
const guestRows = computed(() => props.guestDecks.map(deck => ({
  deck,
  error: props.loading ? '正在加载牌库规则' : validateDeck(deck, props.catalog, props.restrictions, props.withCity),
})))
const serverRows = computed(() => (directoryPage.value?.items ?? []).map(deck => ({ deck, error: '' })))
const rows = computed(() => authenticated.value ? serverRows.value : guestRows.value)
const noUsableGuestDeck = computed(() => !authenticated.value && !props.loading
  && rows.value.length > 0 && rows.value.every(row => Boolean(row.error)))
const selected = computed(() => authenticated.value
  ? serverRows.value.find(row => row.deck.id === draftId.value && row.deck.revision === draftRevision.value)
  : guestRows.value.find(row => row.deck.name === draftName.value))
const pageCount = computed(() => Math.max(1, Math.ceil((directoryPage.value?.total ?? 0) / pageSize)))
const pair = computed(() => {
  const other = selected.value?.deck
  if (!props.lounge || !props.lobbyDeck || !other || isCurrent(other)) return []
  return [props.lobbyDeck, other].map(deck => ({
    deck, ids: 'counts' in deck ? deck.coverCardIds ?? []
      : deck.representativeCardIds?.length ? deck.representativeCardIds : selectDeckCoverCardIds(deck.cardIds, byId.value),
    source: 'counts' in deck ? undefined : deck.cardIds,
  }))
})
const selectedOutsidePage = computed(() => authenticated.value && Boolean(draftId.value) && !selected.value)
const masterFacets = computed(() => (directoryPage.value?.facets.masters ?? []).map(item => ({
  id: item.masterId, subtitle: item.count + ' 个牌库',
})))

function summaryCountLabel(deck: PrivateDeckSummary) {
  return deck.counts.uncountedMain ? `${deck.counts.main}(${deck.counts.uncountedMain})` : String(deck.counts.main)
}

function rowMeta(deck: DeckSelectionCandidate) {
  return 'counts' in deck
    ? `${summaryCountLabel(deck)} 张主牌 · ${deck.counts.morale} 张士气${deck.counts.special ? ` · ${deck.counts.special} 张特殊区` : ''}`
    : `${deckCountSummary(deck.cardIds, byId.value).label} 张主牌 · ${deck.moraleIds.length} 张士气`
}

function rowStatus(deck: DeckSelectionCandidate, error: string) {
  if (error) return error
  if (!('counts' in deck)) return '符合当前模式规则'
  if (!props.usesSeasonRestrictions) return '当前赛季禁限不用于此模式'
  if (deck.legal) return '当前赛季可用'
  return deck.legalityReason
    ? `当前赛季：${deck.legalityReason}`
    : '当前赛季不可用'
}

function isCurrent(deck: DeckSelectionCandidate) {
  return 'counts' in deck
    ? deck.id === props.currentDeckId && deck.revision === props.currentDeckRevision
    : deck.name === props.currentDeckName
}

function choose(deck: DeckSelectionCandidate) {
  if (props.disabled || props.confirming) return
  draftName.value = deck.name
  if ('counts' in deck) {
    draftId.value = deck.id
    draftRevision.value = deck.revision
  }
}

function applySearch() {
  keyword.value = keywordDraft.value.trim()
  void loadDirectoryPage(1)
}

function cancel() {
  resetDraftSelection()
  emit('cancel')
}

function confirm() {
  if (props.disabled || props.loading || props.confirming || !selected.value || selected.value.error) return
  emit('confirm', selected.value.deck)
}
</script>

<template>
  <Teleport :to="props.teleportTarget || landscapeTeleportTarget()">
    <div v-if="open" class="saved-deck-selector-mask" data-ui-contract="l12-saved-deck-selector"
      @click.self="cancel">
      <section ref="dialog" class="saved-deck-selector" :class="{ 'lounge-decks': lounge }" role="dialog" aria-modal="true" :aria-label="`${modeLabel} · ${selectorTitle}`">
        <header>
          <div><small>SAVED DECKS · {{ modeLabel }}</small><h2>{{ comparing && pair.length ? '牌库对照' : selectorTitle }}</h2></div>
          <button type="button" aria-label="取消更换牌库" @click="cancel">×</button>
        </header>

        <div v-if="comparing && pair.length" class="selector-content pair-view">
          <section v-for="({ deck, ids, source }, index) in pair" :key="index">
            <h3>{{ index ? '准备更换' : '当前使用' }}</h3>
            <DeckCover variant="compact" :name="deck.name" :master-id="deck.masterId" :catalog="catalog"
              :cover-card-ids="ids" :source-card-ids="source" :meta="rowMeta(deck)" />
            <div class="signature-cards">
              <figure v-for="id in [deck.masterId, ...ids.slice(0, 3)]" :key="id">
                <CardImage :card-id="id" :alt="byId.get(id)?.nameZh || id" intent="board" />
                <figcaption>{{ byId.get(id)?.nameZh || id }}</figcaption>
              </figure>
            </div>
          </section>
        </div>
        <div v-else class="selector-content">
        <form v-if="authenticated" class="selector-filters" @submit.prevent="applySearch">
          <label><span>搜索牌库</span><input v-model="keywordDraft" type="search" maxlength="64" placeholder="按名称搜索"></label>
          <CardChoiceField v-model="masterId" label="主宰" placeholder="全部主宰" :disabled="directoryLoading"
            :cards="catalog" :facets="masterFacets" @change="loadDirectoryPage(1)"/>
          <label><span>当前赛季</span><select v-model="legal" :disabled="directoryLoading" @change="loadDirectoryPage(1)"><option value="">全部</option><option value="legal">可用</option><option value="illegal">不可用</option></select></label>
          <label><span>排序</span><select v-model="sort" :disabled="directoryLoading" @change="loadDirectoryPage(1)"><option value="latest">最近更新</option><option value="name">名称</option></select></label>
          <button type="submit" :disabled="directoryLoading">搜索</button>
        </form>
        <p v-if="directoryError" role="alert" class="directory-error">{{ directoryError }} <button type="button" :disabled="directoryLoading" @click="loadDirectoryPage(directoryPage?.page || 1)">重新读取</button></p>
        <p v-if="actionError" role="alert" class="directory-error">{{ actionError }} <button v-if="authenticated" type="button" :disabled="directoryLoading" @click="loadDirectoryPage(directoryPage?.page || 1)">刷新当前页</button></p>
        <p v-if="selectedOutsidePage && !directoryLoading && !directoryError" class="selection-outside-page">已选牌库不在本页。取消不会更换当前牌库。</p>
        <div v-if="directoryLoading && !rows.length" class="selector-empty"><b class="l12-waiting" role="status">正在读取牌库…</b></div>
        <div v-else-if="!rows.length && !directoryError" class="selector-empty">
          <b>没有已保存牌库</b><span>请先在牌库页建立并保存牌库，再返回此大厅选择。</span>
        </div>
        <p v-if="noUsableGuestDeck" class="no-usable-deck">当前模式没有可用牌库，请调整构筑后重试。</p>
        <div v-if="rows.length" class="selector-list">
          <button v-for="row in rows" :key="'counts' in row.deck ? `${row.deck.id}:${row.deck.revision}` : row.deck.name" type="button"
            :class="{ selected: selected?.deck === row.deck, invalid: !!row.error }"
            :disabled="!!row.error || disabled || confirming" :aria-pressed="selected?.deck === row.deck"
            :aria-current="isCurrent(row.deck) ? 'true' : undefined" :title="row.deck.name"
            @click="choose(row.deck)">
            <DeckCover variant="compact" :name="row.deck.name" :master-id="row.deck.masterId"
              :master-name="byId.get(row.deck.masterId)?.nameZh" :catalog="catalog"
              :cover-card-ids="'counts' in row.deck ? row.deck.coverCardIds : row.deck.representativeCardIds"
              :source-card-ids="'counts' in row.deck ? undefined : row.deck.cardIds"
              :meta="rowMeta(row.deck)" :selected="selected?.deck === row.deck"/>
            <span class="row-status">
              <strong v-if="selected?.deck === row.deck" class="selection-label"><span aria-hidden="true">✓</span> 已选</strong>
              <span v-if="isCurrent(row.deck)" class="current-label">当前使用</span>
              <span class="legality" :class="{ valid: !row.error && (!('counts' in row.deck) || !usesSeasonRestrictions || row.deck.legal) }">{{ rowStatus(row.deck, row.error) }}</span>
            </span>
          </button>
        </div>

        <nav v-if="authenticated && directoryPage && directoryPage.total" class="selector-pages" aria-label="私人牌库分页">
          <button type="button" :disabled="directoryLoading || directoryPage.page <= 1" @click="loadDirectoryPage(directoryPage.page - 1)">上一页</button>
          <span>第 {{ directoryPage.page }} / {{ pageCount }} 页 · 共 {{ directoryPage.total }} 副</span>
          <button type="button" :disabled="directoryLoading || directoryPage.page >= pageCount" @click="loadDirectoryPage(directoryPage.page + 1)">下一页</button>
        </nav>
        </div>
        <footer>
          <span v-if="loading && loadFailed" role="alert">卡牌或规则加载失败</span>
          <span v-else-if="loading" class="l12-waiting" role="status">正在加载卡牌和规则…</span>
          <span v-else role="status">{{ selected && !isCurrent(selected.deck) ? '已选 ' + selected.deck.name : authenticated ? '选择要使用的牌库' : `${rows.length} 副本地牌库` }}</span>
          <button v-if="pair.length" type="button" @click="comparing = !comparing">{{ comparing ? '返回列表' : '牌库对照' }}</button>
          <button type="button" @click="cancel">取消</button>
          <button v-if="loading && loadFailed" type="button" class="confirm" :disabled="disabled || confirming" @click="emit('retry')">重试</button>
          <button v-else class="confirm" type="button" :disabled="disabled || loading || confirming || !selected || !!selected.error" @click="confirm">{{ confirming ? '正在校验…' : '确认使用' }}</button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.saved-deck-selector-mask {
  position:fixed;
  z-index:120;
  inset:0;
  display:grid;
  grid-template:minmax(0,1fr) / minmax(0,1fr);
  place-items:center;
  padding:max(10px,env(safe-area-inset-top)) max(10px,env(safe-area-inset-right))
    max(10px,env(safe-area-inset-bottom)) max(10px,env(safe-area-inset-left));
  background:#03080ec2;
  backdrop-filter:blur(5px);
}
.saved-deck-selector {
  --selector-line:#9bbec533;
  --selector-active:#72d7de;
  box-sizing:border-box;
  display:flex;
  flex-direction:column;
  width:min(1000px,100%);
  max-width:100%;
  max-height:min(760px,92dvh,100%);
  overflow:hidden;
  border-top:1px solid #90bfc2;
  background:linear-gradient(140deg,#1d303a,#0d181f 65%);
  box-shadow:0 22px 65px #000a;
  color:#f1eee5;
}
.saved-deck-selector > header,.saved-deck-selector > footer { display:flex;flex:none;gap:12px }
.saved-deck-selector > header { align-items:flex-start;justify-content:space-between;padding:19px 22px 16px;border-bottom:1px solid var(--selector-line) }
.saved-deck-selector small { color:var(--selector-active);font-size:11px;font-weight:900;letter-spacing:.14em }
.saved-deck-selector h2 { margin:5px 0 4px;font-size:24px }
.saved-deck-selector button { min-height:44px;padding:6px 12px;border:0;background:none;color:#d2e2e5;font-weight:800;cursor:pointer }
.saved-deck-selector header > button { flex:0 0 44px;padding:0;font-size:22px }
.saved-deck-selector button:disabled { opacity:.5;cursor:not-allowed }
.saved-deck-selector :is(button,input,select):focus-visible { outline:2px solid #f2d68a;outline-offset:3px }
.selector-content { flex:1 1 auto;min-height:0;overflow-y:auto;overscroll-behavior:contain;container-type:inline-size }
.selector-filters {
  display:grid;
  grid-template-columns:minmax(0,1.6fr) repeat(3,minmax(0,1fr)) auto;
  gap:10px;
  padding:14px 18px;
  border-bottom:1px solid var(--selector-line);
}
.selector-filters label { display:grid;gap:5px;min-width:0 }
.selector-filters span { color:#aec1c7;font-size:12px;font-weight:800 }
.selector-filters input,.selector-filters select { box-sizing:border-box;width:100%;min-width:0;min-height:44px;padding:8px 10px;border:1px solid #46545c;background:#070c10;color:#fff }
.selector-filters > button,.directory-error button,.selector-pages button { border:1px solid #52606a;background:#121b23 }
.selector-filters > button { align-self:end }
.directory-error,.selection-outside-page,.no-usable-deck { margin:12px 18px 0;padding:10px;border-left:3px solid #b53a47;background:#241118;color:#efb0b6;font-size:14px;line-height:1.55;overflow-wrap:anywhere }
.selection-outside-page { border-left-color:#c9a958;background:#211c10;color:#e8d28e }
.selector-empty { display:grid;min-height:160px;place-items:center;align-content:center;gap:8px;padding:24px;color:#aabcc2;text-align:center }
.selector-empty b { color:#d9dde0 }
.selector-empty span { font-size:14px }

.selector-list {
  display:grid;
  grid-template-columns:repeat(auto-fill,minmax(min(100%,255px),1fr));
  align-items:start;
  gap:18px;
  padding:22px 18px 18px;
}
.selector-list > button { min-width:0;padding:0;border-radius:0;text-align:left;transition:transform .2s var(--l12-deck-ease,ease-out) }
.selector-list > button.invalid { opacity:1 }
.selector-list > button.invalid :deep(.deck-cover) { opacity:.6 }
.selector-list > button :deep(.deck-cover) { border-color:transparent;box-shadow:none;transform:none }
.selector-list > button :deep(.deck-cover--compact::after) { height:65%;background:linear-gradient(0deg,#030608ed,#03060870 60%,transparent) }
.selector-list > button.selected :deep(.deck-cover) { border-color:transparent;box-shadow:0 2px var(--selector-active) }
.selector-list > button.selected {
  background:linear-gradient(0deg,#52c6cb1c,transparent 32%);
}
.selector-list > button.selected .row-status { padding-inline:6px }
.row-status { display:flex;flex-wrap:wrap;align-items:baseline;gap:3px 10px;padding-top:8px;font-size:13px;line-height:19px }
.selection-label,.current-label { white-space:nowrap }
.selection-label,.selected .legality.valid { color:var(--selector-active) }
.current-label { color:#f0d48f }
.legality { min-width:0;color:#ffbc8a;overflow-wrap:anywhere }
.legality.valid { color:#b3c5c9 }
.selector-pages { display:flex;align-items:center;justify-content:center;gap:10px;padding:0 14px 14px;color:#afc2ca;font-size:13px }
.selector-pages span { min-width:0;text-align:center }
.selector-pages button { flex:none;white-space:nowrap }
.saved-deck-selector > footer { align-items:center;padding:12px 20px;border-top:1px solid var(--selector-line) }
.saved-deck-selector footer > span { min-width:0;margin-right:auto;overflow:hidden;color:#adc0c6;font-size:14px;white-space:nowrap;text-overflow:ellipsis }
.saved-deck-selector footer button { flex:none;white-space:nowrap }
.saved-deck-selector footer .confirm {
  width:128px;
  min-height:46px;
  background:var(--l12-brass-face,#dfbf69);
  color:#211704;
  font-size:15px;
  font-weight:900;
  box-shadow:var(--l12-brass-depth);
}
.saved-deck-selector footer .confirm:disabled { background:#33424a;color:#bac5c9;box-shadow:none;opacity:1 }
.saved-deck-selector footer .confirm:active:not(:disabled) { box-shadow:inset 0 2px 5px #4c300d88 }

@container (max-width:700px) {
  .selector-filters { grid-template-columns:repeat(2,minmax(0,1fr));gap:8px;padding:12px 14px }
  .selector-filters > button { grid-column:1/-1 }
  .selector-list { gap:12px }
}
@media (max-width:640px) {
  .saved-deck-selector > header { padding:14px 16px 12px }
  .saved-deck-selector h2 { font-size:20px }
  .saved-deck-selector footer > span { font-size:12px }
  .saved-deck-selector > footer { gap:8px;padding:10px 14px }
  .saved-deck-selector footer button { padding-inline:6px;font-size:14px }
  .saved-deck-selector footer .confirm { width:102px }
  .selector-pages button { padding-inline:8px }
}
@media (max-height:460px) {
  .saved-deck-selector { max-height:100% }
  .saved-deck-selector > header,.saved-deck-selector > footer { padding:6px 12px }
  .selector-list { grid-template-columns:repeat(auto-fill,minmax(min(100%,224px),1fr));gap:10px;padding:10px 14px }
  .saved-deck-selector h2 { display:inline-block;margin-left:12px;font-size:18px }
}
@media(hover:hover) and (pointer:fine) {
  .selector-list > button:hover:not(:disabled) { transform:translateY(-2px) }
  .selector-list > button:hover:not(.selected):not(:disabled) :deep(.deck-cover) { border-color:#aec9cd }
  .saved-deck-selector :is(header,footer) button:not(.confirm):hover { background:#62d3dd16;color:#fff }
  .saved-deck-selector footer .confirm:hover:not(:disabled) { filter:brightness(1.08) }
}
</style>
