<script setup lang="ts">
import BattleWindowActions from './BattleWindowActions.vue'
import { useMobileBattleDock } from './mobileBattleDock'
const mobileDock = useMobileBattleDock()
import BattleDockPortal from './BattleDockPortal.vue'
import ActiveAbilityPanel from './ActiveAbilityPanel.vue'
defineOptions({ inheritAttrs: false })
import { computed, nextTick, onBeforeUnmount, ref, watch } from 'vue'
import { captureDialogOpener, focusDialog, handleDialogKeydown, restoreDialogOpener } from '../dialogFocus'
import CardTile from '../CardTile.vue'
import type { Card, PlayerView } from '../types'
import { trialByInstance } from './board/trialAbility'
import { vTargetPress } from './targetPress'
import { activeMoraleCount, isBlackLotusMorale, moraleResourceLabel, moraleState, orderedMorale, resetLockLabel, temporaryMoraleCount } from './board/moraleDecision'
import { battlefieldSlotLabel, canShowCardFace } from './battlefieldTargetPresentation'
import { canopicRelicPresentation } from './canopicRelicPresentation'
import { canReplaceOwnCoveredCounter, isCounterTacticCard } from '../cardPresentation'
import './moraleTokens.css'
import { getFactionPresentation } from '../factionPresentation'
import { blackLotusLogoUrl, godPowerLogoUrl, siteBrandIconUrl } from '../specialAssets'
import CardImage from '../CardImage.vue'
import RoundCardImage from '../RoundCardImage.vue'
import nezhaTokens from './nezhaTokens.json'
import { landscapeTeleportTarget } from '../mobileViewport'

const props = defineProps<{
  player: PlayerView
  shortCards?: boolean
  formationOnly?: boolean
  movingFaces?: { master: boolean; library: boolean; graveyard: boolean }
  side: 'my' | 'opponent'
  controllable?: boolean
  viewerPlayerIndex?: number
  opposingInfiltratorId?: string | null
  selectedId?: string | null
  supportSelection?: boolean
  publicTargetIds?: string[]
  attackMode?: boolean
  moveMode?: boolean
  freeMoveMode?: boolean
  cavalryMoveMode?: boolean
  placementMode?: boolean
  placementRow?: number | null
  legionPlacementRows?: number[]
  placementCanReplaceCounter?: boolean
  actionsEnabled?: boolean
  round?: number
  turnSerial?: number
  active?: boolean
  targetableIds?: string[]
  selectedTargetIds?: string[]
  damageByTarget?: ReadonlyMap<string, number>
  damageUnit?: number
  responseTargetIds?: string[]
  decisionSourceId?: string
  moraleDecision?: boolean
  moraleSource?: string
  masterTargetable?: boolean
  attackableIds?: string[]
  counterChoice?: string
  counterSource?: string
  responsePlayableIds?: string[]
  selectionMode?: boolean
  promptSlotIds?: string[]
  combatAttackerId?: string | null
  combatTargetId?: string | null
  combatTargetMaster?: boolean
  paymentChoiceIds?: string[]
  paymentSelectedIds?: string[]
  mobileMoralePicker?: boolean
  markerHost?: HTMLElement | null
  hiddenRevealCard?: Card | null
  interactionPromptActive?: boolean
  masterOpen?: boolean
  canActivateOsiris?: boolean
  osirisVictoryDisabledReason?: string
  mobileLayout?: boolean
}>()
const emit = defineEmits<{
  slot: [row: number, slot: number, card: Card | null]
  master: []
  focus: [card: Card]
  inspect: [card: Card]
  graveyard: [playerIndex: number]
  cardAction: [action: 'attack' | 'move' | 'freeMove' | 'cavalryMove', card: Card]
  ability: [card: Card, ability: string]
  factionAbility: [ability: string]
  selectCard: [card: Card]
  paymentResource: [instanceId: string]
  openMoralePayment: []
}>()
function focusPopupCard(card:Card){
  emit('focus',card)
  if(!props.mobileLayout)emit('inspect',card)
}
const isSelected = (instanceId?: string) => Boolean(instanceId
  && props.selectedId === instanceId)

const factionOpen = ref(false)
const factionMinimized = ref(false)
const abilityCardOpen = ref<Card | null>(null)
const trialOpening = ref(0)
const abilityCardMinimized = ref(false)
// Both popups share the project keyboard contract: Escape closes, focus moves in.
// Declared after the state they read: the watch source is evaluated eagerly.
const factionOverlay = ref<HTMLElement | null>(null)
const abilityOverlay = ref<HTMLElement | null>(null)
function onFactionKeydown(event: KeyboardEvent) {
  handleDialogKeydown(event, factionOverlay.value, () => { factionOpen.value = false })
}
function onAbilityCardKeydown(event: KeyboardEvent) {
  handleDialogKeydown(event, abilityOverlay.value, () => { abilityCardOpen.value = null })
}
watch(abilityCardMinimized, folded => {
  if (folded && abilityZone.value) focusDialog(abilityOverlay.value)
}, { flush: 'post' })
let popupOpener: HTMLElement | null = null
watch([factionOpen, () => Boolean(abilityCardOpen.value)], async ([open, cardOpen], [wasOpen, wasCardOpen]) => {
  if (open || cardOpen) {
    if (!wasOpen && !wasCardOpen) popupOpener = captureDialogOpener()
    await nextTick()
    focusDialog(open ? factionOverlay.value : abilityOverlay.value)
    return
  }
  // Both popups closed: hand focus back to whatever opened them.
  void restoreDialogOpener(popupOpener)
  popupOpener = null
})
// Track the selected instance itself. The array can be edited in place.
const liveTrial = computed(() => {
  const opened = abilityCardOpen.value
  if (opened?.cardType !== 'trial' || !props.controllable) return null
  const current = trialByInstance(props.player.specialZones?.trials, opened.instanceId)
  return current?.cardType === 'trial' && current.cardId === opened.cardId
    && !current.hidden && canShowCardFace(current) ? current : null
})
watch([abilityCardOpen, liveTrial], ([opened, current]) => {
  if (opened?.cardType === 'trial' && opened !== current) abilityCardOpen.value = current
})
function closeSeatWindows() {
  factionOpen.value = false
  factionMinimized.value = false
  abilityCardOpen.value = null
  abilityCardMinimized.value = false
}
watch(() => props.interactionPromptActive, active => { if (active) closeSeatWindows() })
watch(() => props.player.playerIndex, closeSeatWindows)
const relicPresentation = computed(() => canopicRelicPresentation(props.player))
// The bottom edges of a stack can share a single touch pixel. Keep the
// original cards in place and offer each live instance a full-size target.
const relicPicker = ref<HTMLElement | null>(null)
const relicTrigger = ref<HTMLButtonElement | null>(null)
const pickingRelic = ref(false)
watch(() => [props.player.playerIndex, props.interactionPromptActive,
  ...relicPresentation.value.retained.map(card => card.instanceId)].join('|'), () => {
  pickingRelic.value = false
})
watch(pickingRelic, open => {
  if (open) focusDialog(relicPicker.value)
  else relicTrigger.value?.focus({preventScroll:true})
}, { flush:'post' })
function pickRetainedRelic(id: string) {
  const live = relicPresentation.value.retained.find(card => card.instanceId === id)
  pickingRelic.value = false
  if (live) selectZoneCard(live)
}
// A clock update or a payment can replace the entire projection while the
// player reads the effect. Only the exact card in its original zone can act.
const abilityZone = ref<'field' | 'relic' | null>(null)
const liveSource = computed(() => {
  const opened = abilityCardOpen.value
  if (!opened || !abilityZone.value || !props.controllable) return null
  const cards = abilityZone.value === 'field' ? props.player.field.flat()
    : [relicPresentation.value.primary, ...relicPresentation.value.retained]
  return cards.find(card => card && canShowCardFace(card) && card.instanceId === opened.instanceId && card.cardId === opened.cardId) ?? null
})
const manualEntries = computed(() => liveSource.value
  ? modalAbilities(liveSource.value).filter(entry => !entry.triggerOnly) : [])
watch(abilityCardOpen, card => { if (!card) abilityZone.value = null }, { flush: 'sync' })
watch([manualEntries, () => props.masterOpen, () => props.selectedId], ([entries, master, id]) => {
  if (abilityZone.value && (!entries.length || master || (id && id !== liveSource.value?.instanceId))) abilityCardOpen.value = null
})
function confirmActive(id: string) {
  const card = liveSource.value
  if (!card || !props.actionsEnabled || props.interactionPromptActive
    || !manualEntries.value.some(entry => entry.id === id && entry.enabled !== false)) return
  emit('ability', card, id)
  abilityCardOpen.value = null
}
const currentMoraleLimit = computed(() => props.player.morale.length)
const actionGuidanceActive = computed(() => Boolean(
  props.targetableIds?.length
  || props.promptSlotIds?.some(choice => choice !== 'skip' && choice !== 'cancel')
  || props.paymentChoiceIds?.length
  || props.responseTargetIds?.length,
))
const visibleLibraryTop = computed(() => canShowCardFace(props.player.libraryTop) ? props.player.libraryTop : null)
const topGraveyard = computed(() => {
  const card = props.player.graveyard?.at(-1)
  return canShowCardFace(card) ? card : null
})
type MoraleResource = PlayerView['morale'][number]
const visibleTemporaryMoraleCount = computed(() => temporaryMoraleCount(props.player))
const choosingMorale = computed(() => props.moraleDecision && props.controllable)
const displayMoraleSlots = computed(() => orderedMorale(props.player, props.paymentChoiceIds))
const visibleMoraleCount = computed(() => visibleTemporaryMoraleCount.value + displayMoraleSlots.value.length)
function moraleLockLabel(card: MoraleResource) {
  return resetLockLabel(card, props.round ?? 0)
}
function moraleLocked(card: MoraleResource) {
  return moraleLockLabel(card) !== null
}
function moraleLabel(card: MoraleResource) {
  return moraleResourceLabel(card, props.round ?? 0)
}
const activeMorale = computed(() => activeMoraleCount(props.player))
const currentTrialInstanceId = computed(() => props.player.specialZones?.trials
  ?.find(card => !card.trialCompleted && (card.trialProgress ?? 0) < 8)?.instanceId ?? null)
const spendableMorale = computed(() => props.player.spendableResourceCount ?? (activeMorale.value
  + (props.active ? props.player.field.flat().filter(card => card?.cardId === 'S01-0212' && !card.tapped && !card.hidden).length : 0)))
type AbilityEntry = { id: string; label: string; enabled?: boolean; disabledReason?: string; triggerOnly?: boolean }
const factionActions = computed<AbilityEntry[]>(() => {
  if (props.player.factionEffect?.abilities?.length) return props.player.factionEffect.abilities
  if (props.player.factionEffect?.cardId === 'S01-01C1') return [
    { id: 'factionAddActive', label: '我方 回合1次 可消耗2士气：从士气牌库追加1张活跃的士气。' },
  ]
  if (props.player.factionEffect?.cardId === 'S01-04C1') return [
    { id: 'factionDrawMove', label: '我方 回合1次 可消耗2士气：抽取1张牌。随后可选择我方1张活跃的军团进行1格位移。' },
  ]
  return []
})
const masterCard = computed<Card>(() => ({
  instanceId: `master-${props.player.playerIndex}`,
  cardId: props.player.master.masterId,
  name: props.player.master.masterName,
  cardType: 'master',
  faction: props.player.faction,
  imageUrl: props.player.master.masterImageUrl,
  effectText: props.player.master.effectText,
  cost: 0,
  baseTroops: 0,
  troops: 0,
  disasterLevel: 0,
  tapped: Boolean(props.player.master.tapped),
  summonRound: 0,
  abilities: props.player.master.abilities,
}))
const nezha = computed(() => props.player.specialZones?.nezha)
type NezhaFace = typeof nezhaTokens[number]
function nezhaLabel(id: string, name: string) {
  const state = nezha.value
  if (!state?.attached) return name + '，未叠放'
  if (!state.cardId) return name + '，已叠放一张背面衍生卡，身份未公开'
  if (id !== state.cardId) return name + '，未叠放'
  return name + (state.revealed ? '，已翻开' : '，背面叠放') + '，查看详情'
}
// All three printed faces are public. Only an authorized matching instance can supply an action.
function nezhaCard(face: NezhaFace): Card {
  const state = nezha.value
  const current = state?.attached && state.cardId === face.id && props.controllable ? state : null
  const action = current?.revealed ? current.ability : current
    ? props.player.master.abilities?.find(a => a.id === 'nezhaReveal') : null
  return {
    instanceId: current?.instanceId || 'preview-' + face.id,
    cardId: face.id, name: face.name, cardType: 'token', faction: face.faction,
    effectText: face.effectText, traits: face.traits, hasPrintedCost: false,
    cost: 0, baseTroops: 0, troops: 0, disasterLevel: 0, tapped: false, summonRound: 0,
    abilities: current?.instanceId && action ? [{ ...action, enabled: action.enabled === true,
      label: current.revealed ? '发动' + face.name : '返还 3 士气，翻开' + face.name }] : [],
  }
}
function openNezha(face: NezhaFace) {
  const card = nezhaCard(face)
  emit('focus', card)
  if (props.interactionPromptActive) return
  abilityZone.value = null
  abilityCardOpen.value = card
  abilityCardMinimized.value = false
}
// Capture each rendered action's source. Re-resolve its enabled state at click time.
const zoneActions = computed(() => {
  const opened = abilityCardOpen.value
  const seat = props.player.playerIndex
  const opening = trialOpening.value
  return opened ? activeAbilities(opened).map(entry => {
    const id = entry.id
    return { entry, run: () => {
      if (opening === trialOpening.value) confirmZoneAbility(opened, seat, id)
    } }
  }) : []
})
function confirmZoneAbility(card: Card, seat: number, id: string) {
  if (props.player.playerIndex !== seat || abilityCardOpen.value?.instanceId !== card.instanceId
    || !props.actionsEnabled || props.interactionPromptActive) return
  if (card.cardType === 'trial') {
    const current = liveTrial.value
    const entry = current && activeAbilities(current).find(item => item.id === id)
    if (!current || !entry || entry.enabled === false || entry.triggerOnly) return
    emit('ability', current, id)
    abilityCardOpen.value = null
    return
  }
  const face = nezhaTokens.find(t => t.id === card.cardId)
  if (face) {
    const fresh = nezhaCard(face)
    const entry = fresh.abilities?.find(a => a.id === id)
    if (!props.actionsEnabled || props.interactionPromptActive || fresh.instanceId !== card.instanceId
      || !entry?.enabled || entry.triggerOnly) return
    emit('ability', id === 'nezhaReveal' ? masterCard.value : fresh, id)
  } else emit('ability', card, id)
  abilityCardOpen.value = null
}
// Both the master and the orb can initiate the reveal. Wait for the same instance to
// actually turn face up, including across morale selection and response prompts.
const afterReveal = ref<string | null>(null)
watch(() => [nezha.value?.instanceId, nezha.value?.revealed, props.turnSerial, props.player.playerIndex] as const,
  ([id, up, turn, seat], [oldId, wasUp, oldTurn, oldSeat]) => {
    if (id !== oldId || turn !== oldTurn || seat !== oldSeat) {
      afterReveal.value = null
      if (abilityCardOpen.value?.cardType === 'token') abilityCardOpen.value = null
    } else if (props.controllable && id && up && wasUp === false) afterReveal.value = id
  })
watch([nezha, afterReveal, () => props.interactionPromptActive, () => props.controllable, () => props.actionsEnabled,
  () => props.player.master.abilities], () => {
  const state = nezha.value
  if (!props.controllable || !state?.revealed || state.instanceId !== afterReveal.value) afterReveal.value = null
  if (props.interactionPromptActive) return
  const follow = Boolean(afterReveal.value && props.actionsEnabled)
  const face = nezhaTokens.find(t => t.id === (follow ? state?.cardId : abilityCardOpen.value?.cardId))
  if (!face) return
  if (follow) {
    afterReveal.value = null
    openNezha(face)
  } else abilityCardOpen.value = nezhaCard(face)
}, { flush: 'post' })
function canAttack(card: Card, row: number) {
  if (!props.controllable) return false
  if (props.attackableIds) return props.attackableIds.includes(card.instanceId)
  return Boolean(props.actionsEnabled && !card.cannotAttack && (row === 0 || card.hasRangeBonus) && !card.tapped && !card.hidden && (card.summonRound < (props.round ?? 0) || card.hasCharge))
}
function isCounterTactic(card: Card | null) {
  return isCounterTacticCard(card)
}
function isBattlefieldLegionCard(card: Card) {
  if (!canShowCardFace(card)) return false
  return card.cardType === 'legion' || card.isMasterLegion === true || card.cardId === 'S01-0417' && card.troops > 0
}
function counterState(card: Card | null) {
  if (!canShowCardFace(card)) return ''
  if (card && (props.counterChoice === card.instanceId || (props.counterChoice && props.responsePlayableIds?.includes(card.instanceId)))) return 'counter-ready'
  if (card?.hidden && card.identityKnown) return 'hidden-dormant'
  if (props.side !== 'my' || !isCounterTactic(card) || !card?.hidden) return ''
  return props.responsePlayableIds?.includes(card.instanceId) ? 'counter-ready' : 'counter-dormant'
}
function isPlacementDestination(row: number, card: Card | null) {
  if (!props.placementMode || (props.placementRow !== null && props.placementRow !== undefined && props.placementRow !== row)) return false
  return !card || Boolean(props.placementCanReplaceCounter && props.controllable
    && canReplaceOwnCoveredCounter(card, props.player.playerIndex, props.player.playerIndex, row))
}
function isResponseTarget(card: Card | null) {
  // Empty slots have no response identity. Never coerce a missing instanceId to
  // an empty-string target: optional response metadata may itself contain an
  // empty value while an attack/defense prompt is changing stages.
  return Boolean(card?.instanceId && props.responseTargetIds?.includes(card.instanceId))
}
function slotAccessibilityLabel(row: number, slot: number, card: Card | null) {
  const location = battlefieldSlotLabel(props.side === 'my' ? 'self' : 'opponent', row, slot, props.player.field[row].length)
  const assigned = card && props.damageByTarget?.get(card.instanceId)
  if (assigned && card) {
    const current = props.selectedTargetIds?.includes(card.instanceId) && props.damageUnit
    return `${location}，${current ? '本次分配 ' + current + '，合计' : '已分配'}伤害 ${assigned}`
  }
  if (isResponseTarget(card)) return `${location}，当前效果目标`
  if (card && canShowCardFace(card) && props.selectedTargetIds?.includes(card.instanceId) && props.supportSelection)
    return `${card.name}，${location}，已选支援，贡献兵力 ${card.troops}`
  if (props.selectedTargetIds?.includes(card?.instanceId ?? '')) return `${location}，已选择`
  if (props.targetableIds?.includes(card?.instanceId ?? '')) return `${location}，可选择`
  return card && canShowCardFace(card) ? `${card.name}，${location}` : location
}
function isCombatCard(card: Card | null, instanceId?: string | null) {
  return Boolean(card && instanceId && card.instanceId === instanceId)
}
function canMove(card: Card, row: number, slot: number) {
  if (!props.controllable || !props.actionsEnabled || card.tapped || card.hidden) return false
  // An ordinary move cannot rest its own source to pay for the move. Mirror
  // the legacy resource fallback above only when no projected count exists.
  const selfResource = card.spendableResourceType || (props.player.spendableResourceCount == null
    && props.active && card.cardId === 'S01-0212')
  if (spendableMorale.value < (selfResource ? 2 : 1)) return false
  return [[row - 1, slot], [row + 1, slot], [row, slot - 1], [row, slot + 1]]
    .some(([nextRow, nextSlot]) => nextRow >= 0 && nextRow < 2 && nextSlot >= 0 && nextSlot < 3
      && props.legionPlacementRows?.includes(nextRow) !== false && !props.player.field[nextRow][nextSlot])
}
function canCavalryMove(card: Card) {
  const authority = card.ruleActions?.find(action => action.id === 'cavalryMove')
  if (authority) return Boolean(props.controllable && authority.enabled !== false)
  if (!props.controllable || !props.actionsEnabled || card.tapped || card.hidden || card.profession !== '骑兵') return false
  if (card.lastCavalryMoveTurn === props.turnSerial) return false
  return props.player.field.some(row => row.some(slotCard => !slotCard))
}
function cavalryMoveAction(card: Card) {
  return card.ruleActions?.find(action => action.id === 'cavalryMove')
}
function cavalryMoveActionLabel(card: Card) {
  const label = cavalryMoveAction(card)?.label?.split(/[：:]/, 1)[0]?.trim()
  return label || '骑兵位移'
}
function freeMoveAction(card: Card) {
  return card.ruleActions?.find(action => action.id === 'freeMove')
}
function canFreeMove(card: Card) {
  const authority = freeMoveAction(card)
  return Boolean(props.controllable && props.actionsEnabled && !card.tapped && !card.hidden
    && authority?.enabled !== false && authority?.targetKeys?.length)
}
function isMoveTarget(row: number, slot: number) {
  if ((!props.moveMode && !props.freeMoveMode && !props.cavalryMoveMode) || !props.selectedId || props.player.field[row][slot]) return false
  for (let sourceRow = 0; sourceRow < 2; sourceRow++) {
    for (let sourceSlot = 0; sourceSlot < 3; sourceSlot++) {
      if (props.player.field[sourceRow][sourceSlot]?.instanceId !== props.selectedId) continue
      if (props.freeMoveMode) return Boolean(freeMoveAction(props.player.field[sourceRow][sourceSlot]!)
        ?.targetKeys?.includes(`${row}:${slot}`))
      if (props.cavalryMoveMode) {
        const authority = cavalryMoveAction(props.player.field[sourceRow][sourceSlot]!)
        return authority?.targetKeys
          ? authority.targetKeys.includes(`${row}:${slot}`)
          : true
      }
      return props.legionPlacementRows?.includes(row) !== false
        && Math.abs(sourceRow - row) + Math.abs(sourceSlot - slot) === 1
    }
  }
  return false
}
function abilities(card: Card): AbilityEntry[] {
  if (card.abilities) return card.abilities
  const map: Record<string, Array<[string, string]>> = {
    'S01-0105': [['searchBrothers', '检索关羽/张飞']],
    'S01-0109': [['addMorale', '追加士气']],
    'S01-0117': [['artifactDraw', '返还士气·抽牌'], ['artifactSearch', '弃牌·检索']],
    'S01-0417': [['kusanagiDebuff', '对方费用-1'], ['kusanagiStrong', '赋予强攻']],
  }
  return (map[card.cardId] ?? []).map(([id, label]) => ({ id, label }))
}
function activeAbilities(card: Card) {
  return abilities(card).filter(entry => entry.id !== 'freeMove')
}
function trialAbility(card: Card) {
  return activeAbilities(card).find(entry => entry.id === 'trialAdvance')
}
function modalAbilities(card: Card) {
  return activeAbilities(card).filter(entry => entry.id !== 'trialAdvance')
}
function canTrial(card: Card) {
  const entry = trialAbility(card)
  return Boolean(entry && entry.enabled !== false && !entry.triggerOnly && props.actionsEnabled && !card.tapped
    && card.summonRound < (props.round ?? 0) && currentTrialInstanceId.value)
}
function canUseAbilities(card: Card) {
  return Boolean(props.controllable) || (card.cardId === 'S01-0004' && card.ownerIndex === props.viewerPlayerIndex)
}
// Keep the dock empty when a card can only be inspected. The inspector still
// follows focus, independently of whether this card has any legal actions.
const fieldMenu = computed(() => {
  if (liveSource.value || !props.selectedId || !props.actionsEnabled || props.attackMode || props.moveMode
    || props.freeMoveMode || props.cavalryMoveMode) return null
  for (const [row, cards] of props.player.field.entries()) {
    const slot = cards.findIndex(card => card?.instanceId === props.selectedId)
    const card = cards[slot]
    if (!card) continue
    const usable = canUseAbilities(card)
    const actions = {
      attack: usable && canAttack(card, row),
      move: usable && canMove(card, row, slot),
      freeMove: usable && canFreeMove(card),
      cavalry: usable && canCavalryMove(card),
      ability: usable && canShowCardFace(card) && modalAbilities(card).some(entry => entry.enabled !== false && !entry.triggerOnly),
      trial: canTrial(card),
    }
    return Object.values(actions).some(Boolean) ? { card, ...actions } : null
  }
  return null
})
// Match the portal destination. Only menus rendered inside a cell need to
// escape the stacking order of the other isolated cells.
const inlineActionId = computed(() => mobileDock?.context ? null
  : fieldMenu.value?.card.instanceId ?? (!props.controllable ? props.opposingInfiltratorId : null))

function selectZoneCard(card: Card) {
  emit('focus', card)
  emit('selectCard', card)
  if (props.interactionPromptActive || !canUseAbilities(card) || !abilities(card).length) return
  if (card.cardType !== 'trial') { beginCardAbility(card, 'relic'); return }
  // Even A → B → A is a new opening. A projection refresh alone is not.
  trialOpening.value++
  abilityZone.value = null
  abilityCardOpen.value = card
  abilityCardMinimized.value = false
}
function previewSlot(card: Card | null) {
  if (card && !card.hidden) emit('focus', card)
}
function handleSlot(row: number, slot: number, card: Card | null) {
  if (props.promptSlotIds?.includes(`${row}:${slot}`)) {
    emit('slot', row, slot, card)
    return
  }
  if (card && props.paymentChoiceIds?.includes(card.instanceId)) {
    emit('focus', card)
    emit('paymentResource', card.instanceId)
    return
  }
  emit('slot', row, slot, card)
}
function selectMoralePayment(instanceId: string) {
  if (!props.paymentChoiceIds?.includes(instanceId)) return
  if (props.mobileMoralePicker) { emit('openMoralePayment'); return }
  emit('paymentResource', instanceId)
}
function openMoralePanel() {
  if (props.mobileMoralePicker) emit('openMoralePayment')
}
function inspectOrSelectMorale(instanceId: string) {
  if (props.mobileMoralePicker) {
    emit('openMoralePayment')
    return
  }
  selectMoralePayment(instanceId)
}
function temporaryMoraleChoiceId(index: number) {
  return `temporary-morale:${index}`
}
function temporaryMoralePayable(index: number) {
  return Boolean(props.controllable && props.paymentChoiceIds?.includes(temporaryMoraleChoiceId(index)))
}
function runePayable(index: number) {
  return Boolean(props.controllable && props.paymentChoiceIds?.includes('rune:' + index))
}
function runeLabel(index: number) {
  const status = index <= (props.player.specialZones?.runes ?? 0) ? '已获得' : '未获得'
  const selected = props.paymentSelectedIds?.includes('rune:' + index)
  const action = !runePayable(index) ? '' : props.mobileMoralePicker ? '，打开支付面板' : selected ? '，撤选' : '，选择支付'
  return '符文 ' + index + ' · ' + status + action
}
function selectRunePayment(index: number) {
  if (!runePayable(index)) return
  if (props.mobileMoralePicker) { emit('openMoralePayment'); return }
  const choiceId = `rune:${index}`
  emit('paymentResource', choiceId)
}
function beginCardAbility(card: Card, zone: 'field' | 'relic' = 'field') {
  if (!props.controllable || props.interactionPromptActive || !modalAbilities(card).some(entry => !entry.triggerOnly)) return
  abilityZone.value = zone
  abilityCardOpen.value = card
  abilityCardMinimized.value = false
}
// 动效时长跟随全局动画缩放（MOV-06）：只读 CSS 变量，不 import 设置模块
// （对局组件的依赖白名单不允许它们直连 audioPreferences，见批次六的回退记录）。
function deltaFloatDuration() {
  const raw = Number.parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--l12-animation-scale'))
  return Number.isFinite(raw) && raw > 0 ? Math.round(1100 * raw) : 1100
}
// 资源类变化此前只重绘数字（台账 EFF-02）：以数值前后差给牌库/墓地/活跃士气加一次浮标，
// 让"磨牌、抽取、费用扣除"这类原本只能从战报倒推的变化变得当场可见。只做可见性，不改规则。
function useCountDelta(source: () => number | null) {
  const delta = ref<number | null>(null)
  let timer: ReturnType<typeof setTimeout> | null = null
  watch(source, (next, previous) => {
    if (next === null || previous === null || next === previous) return
    delta.value = next - previous
    if (timer) clearTimeout(timer)
    timer = setTimeout(() => {
      delta.value = null
      timer = null
    }, deltaFloatDuration())
  })
  onBeforeUnmount(() => {
    if (timer) clearTimeout(timer)
    timer = null
  })
  return delta
}
const libraryCountDelta = useCountDelta(() => props.player.libraryCount ?? null)
const graveyardCountDelta = useCountDelta(() => props.player.graveyard?.length ?? props.player.graveyardCount ?? null)
const moraleCountDelta = useCountDelta(() => activeMorale.value)
const runesCountDelta = useCountDelta(() => props.player.specialZones?.runes ?? null)

// 主宰掉血/恢复此前只有一个静态数字，玩家看不到"刚才被打了多少"（台账 EFF-01）。
// 这里只做可见性：以权威 hp 的前后差驱动一次跳动与浮标，不推断原因、不改任何规则。
const masterHp = computed(() => props.player.master?.hp ?? null)
const masterHpDelta = ref<number | null>(null)
let masterHpDeltaTimer: ReturnType<typeof setTimeout> | null = null
watch(masterHp, (next, previous) => {
  if (next === null || previous === null || next === previous) return
  masterHpDelta.value = next - previous
  if (masterHpDeltaTimer) clearTimeout(masterHpDeltaTimer)
  masterHpDeltaTimer = setTimeout(() => {
    masterHpDelta.value = null
    masterHpDeltaTimer = null
  }, 1100)
})
onBeforeUnmount(() => {
  if (masterHpDeltaTimer) clearTimeout(masterHpDeltaTimer)
  masterHpDeltaTimer = null
})
</script>

<template>
  <section v-bind="$attrs" class="l12-player-mat" :class="[`side-${side}`, `faction-${player.faction}`, { 'active-turn': active, 'action-guidance': actionGuidanceActive }]"
    :data-player-index="player.playerIndex" :data-tutorial-player-index="player.playerIndex">
    <template v-if="!formationOnly">
    <div class="commander-zone">
      <span v-if="mobileMoralePicker" class="mobile-hand-count" :aria-label="`${side === 'opponent' ? '对方' : '我方'}手牌 ${player.handCount ?? player.hand?.length ?? 0} 张`"><i>手牌</i><b>{{ player.handCount ?? player.hand?.length ?? 0 }}</b></span>
      <Teleport :to="markerHost || 'body'" :disabled="!markerHost">
      <div v-if="nezha || player.faction === 'otherworld' || player.specialZones?.canopicTrack?.length"
        class="master-marker-track" :data-marker-side="side" :class="{ compact: mobileMoralePicker, relocated: markerHost, runes: player.faction === 'otherworld' || Boolean(nezha), 'nezha-covered': nezha?.attached && !nezha.cardId, canopic: Boolean(player.specialZones?.canopicTrack?.length) }">
        <em v-if="runesCountDelta !== null" :key="`rune-delta-${player.specialZones?.runes ?? 0}`" class="value-delta rune-delta"
          :class="{ gain: runesCountDelta > 0 }" aria-hidden="true">{{ runesCountDelta > 0 ? `+${runesCountDelta}` : runesCountDelta }}</em>
        <template v-if="player.faction === 'otherworld'">
          <span v-for="index in 3" :key="index" class="rune-slot" :title="runeLabel(index)" @click.stop
            :tabindex="runePayable(index) ? undefined : 0" :data-hint="runeLabel(index)">
            <button type="button" class="rune-orb"
              :class="{ active: index <= (player.specialZones?.runes ?? 0), payable: runePayable(index) }"
              :disabled="!runePayable(index)" :aria-label="runeLabel(index)"
              :aria-pressed="runePayable(index) ? Boolean(paymentSelectedIds?.includes('rune:' + index)) : undefined"
              @click.stop="selectRunePayment(index)">
              <RoundCardImage card-id="S02-06S1" />
            </button>
          </span>
        </template>
        <template v-else-if="nezha">
          <span v-for="token in nezhaTokens" :key="token.id" class="rune-slot" :title="nezhaLabel(token.id, token.name)">
            <button type="button" class="rune-orb nezha-orb"
              :class="{ active: nezha.cardId === token.id, activatable: actionsEnabled && nezhaCard(token).abilities?.[0]?.enabled }"
              :aria-label="nezhaLabel(token.id, token.name)" aria-haspopup="dialog"
              @mouseenter="previewSlot(nezhaCard(token))" @focus="previewSlot(nezhaCard(token))"
              @click.stop="openNezha(token)">
              <RoundCardImage :card-id="token.id" />
            </button>
          </span>
          <span v-if="nezha.attached && !nezha.cardId" class="nezha-backed" role="status">已叠放</span>
        </template>
        <template v-else>
          <button v-for="card in player.specialZones?.canopicTrack ?? []" :key="card.cardId" type="button"
            class="canopic-orb" :class="{ completed: card.completed, activatable: controllable && canActivateOsiris }"
            :aria-label="card.name + (card.completed ? '，已置入' : '，未完成') + (controllable && canActivateOsiris ? '，发动特殊胜利' : '，查看')"
            :title="`${card.name}${card.completed ? '（已置入）' : '（未完成）'}${controllable && !canActivateOsiris ? `：${osirisVictoryDisabledReason || '当前不可发动特殊胜利'}` : ''}`"
            @mouseenter="emit('focus', card)" @focus="emit('focus', card)"
            @click.stop="emit('focus', card); controllable && canActivateOsiris && emit('ability', masterCard, 'isisVictory')">
            <RoundCardImage :card-id="card.cardId" :legacy-url="card.imageUrl" />
          </button>
        </template>
      </div>
      </Teleport>
      <div class="master-column" data-l12-zone="master" :class="{ 'face-in-motion': movingFaces?.master }">
        <button class="mini-master" data-l12-persistent-card-zone data-tutorial-anchor="master" :data-tutorial-player-index="player.playerIndex"
          :data-card-instance-id="`master-${player.playerIndex}`" :aria-label="`${player.master.masterName}，生命 ${player.master.hp}/${player.master.maxHp}`"
          :class="{ 'morale-source': choosingMorale && moraleSource === player.master.masterName, targetable: !controllable && attackMode && masterTargetable, tapped: player.master.tapped, 'combat-target': combatTargetMaster, 'master-legion-deployed': player.master.deployedAsLegion }"
          @mouseenter="emit('focus', masterCard)" @focus="emit('focus', masterCard)" @click="emit('master')">
          <i class="master-visual-body" data-l12-authoritative-card-visibility-surface aria-hidden="true">
            <CardImage v-if="!player.master.deployedAsLegion" class="master-art" :card-id="player.master.masterId" :legacy-url="player.master.masterImageUrl" :alt="player.master.masterName" intent="board" eager />
          </i>
          <span class="master-name">{{ player.master.masterName }}</span>
          <i v-if="player.master.statusIcons?.includes('shield')" class="master-protection-icon" role="img"
            :title="player.master.statusEffects?.find(effect => effect.kind === 'shield')?.label || '主宰暂时不可被进攻'" aria-label="主宰暂时不可被进攻">🛡</i>
          <b class="value-badge master-health" :class="{ 'master-health-hit': (masterHpDelta ?? 0) < 0, 'master-health-heal': (masterHpDelta ?? 0) > 0 }"
            :key="player.master.hp">{{ player.master.hp }}<small>/{{ player.master.maxHp }}</small>
            <em v-if="masterHpDelta !== null" :key="`hp-delta-${player.master.hp}`" class="master-health-delta"
              :class="{ heal: masterHpDelta > 0 }" aria-hidden="true">{{ masterHpDelta > 0 ? `+${masterHpDelta}` : masterHpDelta }}</em>
          </b>
        </button>
      </div>

      <div class="relic-zone" :class="{ 'has-retained-relics': relicPresentation.retained.length > 0 }" data-l12-zone="relic" @mouseenter="relicPresentation.primary && emit('focus', relicPresentation.primary)" @click="relicPresentation.primary && selectZoneCard(relicPresentation.primary)">
        <div v-if="relicPresentation.retained.length" class="retained-relics" role="group" aria-label="留在圣物区底层的圣物">
          <button v-for="(relic, index) in relicPresentation.retained" :key="relic.instanceId" type="button" class="retained-relic"
            :data-card-instance-id="relic.instanceId" :class="{ selected: isSelected(relic.instanceId) }" :title="canShowCardFace(relic) ? relic.name : '盖伏卡牌'" :aria-label="canShowCardFace(relic) ? relic.name : '盖伏卡牌'"
            :style="{ '--retained-fraction': (index + 1) / relicPresentation.retained.length, zIndex: relicPresentation.retained.length - index }"
            @mouseenter="emit('focus', relic)" @focus="emit('focus', relic)" @click.stop="selectZoneCard(relic)">
            <CardImage v-if="canShowCardFace(relic)" :card-id="relic.cardId" :legacy-url="relic.imageUrl" :alt="relic.name" intent="board" fit="contain" eager />
          </button>
        </div>
        <button v-if="relicPresentation.retained.length" ref="relicTrigger" type="button" class="relic-stack-count"
          :aria-label="'查看底层圣物 · ' + relicPresentation.retained.length + ' 张'" aria-haspopup="dialog"
          @click.stop="pickingRelic = true">{{ relicPresentation.retained.length }}</button>
        <CardTile v-if="relicPresentation.primary" :key="relicPresentation.primary.instanceId" :card="relicPresentation.primary" @focus-card="emit('focus', $event)" />
        <div v-else-if="!relicPresentation.retained.length" class="zone-placeholder"><i>✦</i><span>圣物区</span></div>
      </div>
    </div>
    <div class="special-lane" :class="{ visible: player.specialZones?.trials?.length, 'dual-trials': player.specialZones?.trials?.length === 2 }" data-ui-contract="mirrored-extra-zone">
        <div v-if="player.specialZones?.trials?.length" class="trial-zone" :class="{ opponent: side === 'opponent' }">
          <button v-for="trial in player.specialZones.trials" :key="trial.instanceId" type="button" class="trial-card"
            :class="{ concealed: trial.hidden, 'own-concealed': trial.hidden && side === 'my', inactive: !trial.hidden && !trial.trialCompleted }"
            :disabled="trial.hidden && side === 'opponent'"
            :title="canShowCardFace(trial) ? trial.name : '未揭示的试炼'"
            @mouseenter="canShowCardFace(trial) && emit('focus', trial)" @focus="canShowCardFace(trial) && emit('focus', trial)" @click.stop="canShowCardFace(trial) && selectZoneCard(trial)">
            <img v-if="trial.hidden" class="trial-card-back" src="/assets/l12/trial-back-v3.webp" :alt="side === 'my' ? '我方未揭示的试炼' : '试炼牌背'" />
            <CardImage v-else :card-id="trial.cardId" :legacy-url="trial.imageUrl" :alt="trial.name" intent="board" eager />
            <b v-if="trial.instanceId === currentTrialInstanceId" class="trial-progress" aria-label="当前试炼进度">{{ trial.trialProgress ?? player.specialZones?.trialLevel ?? 0 }}</b>
          </button>
        </div>
    </div>

    </template>
    <div class="battle-zone">
      <div class="formation" data-l12-zone="field" :class="{ 'variant-four': player.field[0]?.length === 4 }">
        <template v-for="row in (side === 'opponent' ? [1, 0] : [0, 1])" :key="row">
          <div v-for="(_,slot) in player.field[row]" :key="slot" class="formation-slot" role="button" tabindex="0" v-target-press
            :aria-pressed="selectionMode && targetableIds?.includes(player.field[row][slot]?.instanceId ?? '')
              ? selectedTargetIds?.includes(player.field[row][slot]?.instanceId ?? '') ?? false : undefined"
            @focus="previewSlot(player.field[row][slot])"
            data-ui-contract="actual-combat-target-only"
            data-tutorial-anchor="field-slot" :data-tutorial-player-index="player.playerIndex"
            :data-tutorial-row="row" :data-tutorial-slot="slot"
            :style="formationOnly ? { gridRow: slot + 1, gridColumn: side === 'my' ? 2 - row : row + 1 } : undefined"
            :data-tutorial-card-instance="!player.field[row][slot]?.hidden ? player.field[row][slot]?.instanceId : undefined"
            :aria-label="slotAccessibilityLabel(row, slot, player.field[row][slot])"
            :title="actionsEnabled && player.field[row][slot] && isSelected(player.field[row][slot]!.instanceId)
              ? cavalryMoveAction(player.field[row][slot]!)?.disabledReason : undefined"
            :class="{
              targetable: Boolean(player.field[row][slot]) && targetableIds?.includes(player.field[row][slot]!.instanceId) && (selectionMode || (!controllable && attackMode)),
              'prompt-selected': selectedTargetIds?.includes(player.field[row][slot]?.instanceId ?? ''),
              available: promptSlotIds?.includes(`${row}:${slot}`) || (placementMode && isPlacementDestination(row, player.field[row][slot])) || (controllable && isMoveTarget(row, slot)),
              source: isSelected(player.field[row][slot]?.instanceId),
              'inline-actions': !!inlineActionId && inlineActionId === player.field[row][slot]?.instanceId,
              'menu-right': slot === 0 || (slot === 1 && player.field[row][0] && !player.field[row][2]),
              'combat-attacker': isCombatCard(player.field[row][slot], combatAttackerId),
              'combat-target': isCombatCard(player.field[row][slot], combatTargetId),
              'counter-source': counterSource && counterSource === player.field[row][slot]?.instanceId,
              'counter-picked': counterChoice && counterChoice === player.field[row][slot]?.instanceId,
              'response-target': isResponseTarget(player.field[row][slot]),
              'decision-source': decisionSourceId && player.field[row][slot]?.instanceId === decisionSourceId,
              // 已声明效果的公开目标：对方在决定是否响应时必须能看到高亮（用户裁定 2026-12-11）。
              'declared-target': publicTargetIds?.includes(player.field[row][slot]?.instanceId ?? ''),
              'payment-resource': paymentChoiceIds?.includes(player.field[row][slot]?.instanceId ?? ''),
              'payment-selected': paymentSelectedIds?.includes(player.field[row][slot]?.instanceId ?? ''),
              'resource-ready': controllable && Boolean(player.field[row][slot]?.spendableResourceType),
              [counterState(player.field[row][slot])]: Boolean(counterState(player.field[row][slot]))
            }"
            @click="handleSlot(row, slot, player.field[row][slot])" @keydown.enter.self.prevent="!$event.repeat && handleSlot(row, slot, player.field[row][slot])"
            @keydown.space.self.prevent="!$event.repeat && handleSlot(row, slot, player.field[row][slot])">
            <i class="slot-engraving" aria-hidden="true"></i>
            <template v-if="player.field[row][slot]">
              <BattleDockPortal lane="context">
              <div v-if="fieldMenu && fieldMenu.card.instanceId === player.field[row][slot]!.instanceId"
                class="card-context-actions field-actions" :class="{ 'mobile-action-dock': mobileLayout }"
                role="group" :aria-label="fieldMenu.card.name + '行动'" @click.stop>
                <button v-if="fieldMenu.attack" type="button" data-tutorial-action="attack"
                  :data-tutorial-card-instance="fieldMenu.card.instanceId" @click.stop="emit('cardAction', 'attack', fieldMenu.card)">进攻</button>
                <button v-if="fieldMenu.move" type="button" data-tutorial-action="move"
                  :data-tutorial-card-instance="fieldMenu.card.instanceId" @click.stop="emit('cardAction', 'move', fieldMenu.card)">移动</button>
                <button v-if="fieldMenu.freeMove" type="button" @click.stop="emit('cardAction', 'freeMove', fieldMenu.card)">免费位移</button>
                <button v-if="fieldMenu.cavalry" type="button" :title="cavalryMoveAction(fieldMenu.card)?.text || '我方回合1次，可进行1次骑兵位移'"
                  @click.stop="emit('cardAction', 'cavalryMove', fieldMenu.card)">{{ cavalryMoveActionLabel(fieldMenu.card) }}</button>
                <button v-if="fieldMenu.ability" type="button" class="card-ability-action" @click.stop="beginCardAbility(fieldMenu.card)">发动</button>
                <button v-if="fieldMenu.trial" type="button" class="card-trial-action" data-ui-contract="independent-trial-action"
                  @click.stop="emit('ability', fieldMenu.card, 'trialAdvance')">试炼</button>
              </div>
              <div v-else-if="!controllable && opposingInfiltratorId === player.field[row][slot]!.instanceId"
                class="card-context-actions field-actions" :class="{ 'mobile-action-dock': mobileLayout }">
                <button type="button" class="card-ability-action"
                  @click.stop="emit('ability', player.field[row][slot]!, 'destroyInfiltrator')">消耗2士气击杀渗透者</button>
              </div>
              </BattleDockPortal>
              <CardTile tabindex="-1" :short="shortCards" @keydown.enter="$event.repeat && $event.preventDefault()" :card="hiddenRevealCard?.instanceId === player.field[row][slot]!.instanceId ? hiddenRevealCard : player.field[row][slot]!"
                :class="{ 'battlefield-legion-card': isBattlefieldLegionCard(player.field[row][slot]!) }"
                :selected="isSelected(player.field[row][slot]!.instanceId)"
                @focus-card="emit('focus', $event)"
                @mouseenter="emit('focus', hiddenRevealCard?.instanceId === player.field[row][slot]!.instanceId ? hiddenRevealCard : player.field[row][slot]!)">
                <template v-if="$slots.attachments" #attachments="{ card }"><slot name="attachments" :card="card" /></template>
              </CardTile>
              <span v-if="damageByTarget?.has(player.field[row][slot]!.instanceId)" class="damage-preview" aria-hidden="true">
                <template v-if="damageUnit && selectedTargetIds?.includes(player.field[row][slot]!.instanceId)">
                  <template v-if="damageByTarget.get(player.field[row][slot]!.instanceId)! > damageUnit">
                    <span><i>本次 </i>+{{ damageUnit }}</span>
                    <small>共{{ damageByTarget.get(player.field[row][slot]!.instanceId) }}</small>
                  </template>
                  <span v-else>本次 {{ damageUnit }}</span>
                </template>
                <span v-else>已分配 {{ damageByTarget.get(player.field[row][slot]!.instanceId) }}</span>
              </span>
            </template>
            <span v-else>{{ (player.field[row]?.length === 4 ? ['左格', '左中格', '右中格', '右格'] : ['左格', '中格', '右格'])[slot] }}</span>
          </div>
        </template>
      </div>
    </div>

    <template v-if="!formationOnly">
    <div class="mat-piles">
      <div class="pile deck" data-l12-zone="library" :class="{ 'face-in-motion': movingFaces?.library }" data-tutorial-anchor="library" :data-tutorial-player-index="player.playerIndex">
        <div class="pile-card" :class="{ 'card-back': !visibleLibraryTop }"><CardImage v-if="visibleLibraryTop" :card-id="visibleLibraryTop.cardId" :legacy-url="visibleLibraryTop.imageUrl" :alt="visibleLibraryTop.name" intent="thumb" eager @mouseenter="emit('focus', visibleLibraryTop)"/><i v-else>XII</i></div>
        <b class="value-badge pile-count" :key="player.libraryCount"
          :class="{ 'count-loss': (libraryCountDelta ?? 0) < 0, 'count-gain': (libraryCountDelta ?? 0) > 0 }">{{ player.libraryCount }}<em
            v-if="libraryCountDelta !== null" :key="`lib-delta-${player.libraryCount}`" class="value-delta"
            :class="{ gain: libraryCountDelta > 0 }" aria-hidden="true">{{ libraryCountDelta > 0 ? `+${libraryCountDelta}` : libraryCountDelta }}</em></b><span>牌库</span>
      </div>
      <button class="pile graveyard" data-l12-zone="graveyard" :class="{ 'face-in-motion': movingFaces?.graveyard }" @click="emit('graveyard', player.playerIndex)">
        <div class="pile-card">
          <CardImage v-if="topGraveyard" :card-id="topGraveyard.cardId" :legacy-url="topGraveyard.imageUrl" :alt="topGraveyard.name" intent="thumb" eager />
          <i v-else>墓</i>
        </div>
        <b :key="player.graveyard?.length ?? player.graveyardCount ?? 0" class="value-badge pile-count l12-swap-in"
          :class="{ 'count-loss': (graveyardCountDelta ?? 0) < 0, 'count-gain': (graveyardCountDelta ?? 0) > 0 }">{{ player.graveyard?.length ?? player.graveyardCount ?? 0 }}<em
            v-if="graveyardCountDelta !== null" :key="`gy-delta-${player.graveyard?.length ?? player.graveyardCount ?? 0}`" class="value-delta"
            :class="{ gain: graveyardCountDelta > 0 }" aria-hidden="true">{{ graveyardCountDelta > 0 ? `+${graveyardCountDelta}` : graveyardCountDelta }}</em></b><span>墓地</span>
      </button>
    </div>

    <div class="resource-zone" data-ui-contract="centered-resource-zone" data-tutorial-anchor="morale" :data-tutorial-player-index="player.playerIndex">
      <button class="faction-effect-trigger resource-faction-action" data-ui-contract="resource-faction-action"
        @click.stop="factionOpen = true; factionMinimized = false">阵营效果</button>
      <component :is="mobileMoralePicker ? 'button' : 'div'" :type="mobileMoralePicker ? 'button' : undefined" class="resource-morale-summary" data-ui-contract="resource-morale-summary" :aria-disabled="mobileMoralePicker ? false : undefined" @click.stop="mobileMoralePicker && openMoralePanel()">
        <span class="resource-morale-label" data-ui-contract="resource-morale-label">
          <span>士气</span>
        </span>
        <b class="morale-count resource-morale-count" data-ui-contract="resource-morale-count"
          :title="`当前活跃士气 ${activeMorale} / 当前士气上限 ${currentMoraleLimit}`"
          :class="{ 'count-loss': (moraleCountDelta ?? 0) < 0, 'count-gain': (moraleCountDelta ?? 0) > 0 }">{{ activeMorale }}/{{ currentMoraleLimit }}<em
            v-if="moraleCountDelta !== null" :key="`morale-delta-${activeMorale}`" class="value-delta"
            :class="{ gain: moraleCountDelta > 0 }" aria-hidden="true">{{ moraleCountDelta > 0 ? `+${moraleCountDelta}` : moraleCountDelta }}</em></b>
      </component>
      <div class="morale-stack resource-morale-stack" :style="{ '--resource-tint': getFactionPresentation(player.faction).color, '--morale-columns': Math.max(4, Math.ceil(visibleMoraleCount / 2)), '--morale-desktop-columns': Math.max(4, Math.ceil(visibleMoraleCount / 3)) }" data-ui-contract="resource-morale-stack"
        :class="{ 'choosing-morale': choosingMorale, 'morale-remainder-1': visibleMoraleCount % 3 === 1, 'morale-remainder-2': visibleMoraleCount % 3 === 2 }">
      <button v-for="index in visibleTemporaryMoraleCount" :key="`temporary-${index}`" type="button"
        class="morale-orb temporary-morale" data-ui-contract="temporary-morale-selectable-site-logo"
        :data-tutorial-payment-resource="temporaryMoralePayable(index) ? temporaryMoraleChoiceId(index) : undefined"
        :aria-pressed="paymentSelectedIds?.includes(temporaryMoraleChoiceId(index))"
        :class="{ payable: temporaryMoralePayable(index), selected: paymentSelectedIds?.includes(temporaryMoraleChoiceId(index)) }"
        :title="temporaryMoralePayable(index) ? '点击选择此临时士气支付；休整时消失' : '临时士气；休整时消失'"
        :aria-disabled="!temporaryMoralePayable(index)"
        @click.stop="temporaryMoralePayable(index) && inspectOrSelectMorale(temporaryMoraleChoiceId(index))">
        <span class="morale-token temporary"><img class="temporary-site-logo" :src="siteBrandIconUrl" alt="临时士气" /></span>
      </button>
      <button v-for="morale in displayMoraleSlots" :key="morale.instanceId" type="button" class="morale-orb"
        :class="[moraleState(morale), { 'black-lotus-morale': isBlackLotusMorale(morale), payable: paymentChoiceIds?.includes(morale.instanceId), selected: paymentSelectedIds?.includes(morale.instanceId), 'response-target': responseTargetIds?.includes(morale.instanceId) }]"
        :data-tutorial-payment-resource="!(mobileLayout && choosingMorale) && paymentChoiceIds?.includes(morale.instanceId) ? morale.instanceId : undefined"
        :aria-pressed="paymentSelectedIds?.includes(morale.instanceId)"
        :data-ui-contract="isBlackLotusMorale(morale) ? 'black-lotus-morale' : undefined"
        :title="moraleLabel(morale)" :aria-label="moraleLabel(morale)" :aria-disabled="!paymentChoiceIds?.includes(morale.instanceId)"
        @click.stop="inspectOrSelectMorale(morale.instanceId)">
        <span class="morale-token" :class="[morale.isGodPower ? 'god-power' : isBlackLotusMorale(morale) ? 'black-lotus' : 'morale', { spent: morale.tapped }]">
          <img v-if="morale.isGodPower" class="god-power-logo" :src="godPowerLogoUrl" alt="神力" />
          <img v-else-if="isBlackLotusMorale(morale)" class="black-lotus-logo" :src="blackLotusLogoUrl" alt="黑色莲花" />
          <em v-if="morale.tapped && (morale.isGodPower || isBlackLotusMorale(morale))" class="slash"></em>
        </span>
        <span v-if="choosingMorale && !mobileLayout && morale.tapped && paymentChoiceIds?.includes(morale.instanceId)" class="rested-mark">休</span>
        <span v-if="moraleLocked(morale)" class="morale-lock-icon" data-ui-contract="active-morale-lock"
          role="img" :title="moraleLockLabel(morale) ?? undefined" :aria-label="moraleLockLabel(morale) ?? undefined"></span>
      </button>
      <!-- On a phone the entire visible morale block opens one picker.  Individual
           on-board circles no longer make an immediate payment selection. -->
      <button v-if="mobileMoralePicker" type="button" class="mobile-morale-stack-trigger"
        aria-label="打开士气选择" title="打开士气选择" @click.stop="openMoralePanel"></button>
      </div>
    </div>
    </template>
  </section>

  <Teleport v-if="pickingRelic" :to="landscapeTeleportTarget()">
    <div class="faction-effect-overlay relic-picker" :class="{ 'mobile-safe-overlay': mobileLayout }" @click.self="pickingRelic = false">
      <section ref="relicPicker" class="battle-dialog relic-picker-dialog" role="dialog" aria-modal="true" aria-label="底层圣物"
        @keydown.stop="handleDialogKeydown($event, relicPicker, () => pickingRelic = false)">
        <header><strong>{{ side === 'my' ? '我方' : '对方' }} · 底层圣物</strong>
          <button type="button" aria-label="关闭底层圣物" @click="pickingRelic = false">关闭</button>
        </header>
        <div class="relic-options">
          <button v-for="(card, index) in relicPresentation.retained" :key="card.instanceId" type="button"
            :data-relic-id="card.instanceId" :aria-pressed="isSelected(card.instanceId)"
            @click="pickRetainedRelic(card.instanceId)">
            <span>{{ index + 1 }}</span>
            <CardImage v-if="canShowCardFace(card)" :card-id="card.cardId" :legacy-url="card.imageUrl" alt="" intent="board" fit="contain" eager />
            <span>{{ canShowCardFace(card) ? card.name : '盖伏卡牌' }}</span>
          </button>
        </div>
      </section>
    </div>
  </Teleport>
  <Teleport v-if="factionOpen" :to="factionMinimized && mobileDock?.inspections ? mobileDock.inspections : landscapeTeleportTarget()">
    <div ref="factionOverlay" class="faction-effect-overlay" :class="{ minimized: factionMinimized, 'mobile-safe-overlay': mobileLayout }"
      @keydown="onFactionKeydown" @click.self="factionOpen = false">
      <section v-if="factionMinimized" class="faction-minimized-bar">
        <button :aria-label="`展开：${player.factionEffect?.name || '阵营效果'}`" :title="player.factionEffect?.name || '阵营效果'" @click="factionMinimized = false">{{ side === 'my' ? '我方' : '对方' }}阵营</button>
      </section>
      <section v-else class="faction-effect-dialog" role="dialog" aria-modal="true">
        <CardImage v-if="player.factionEffect" :card-id="player.factionEffect.cardId" :legacy-url="player.factionEffect.imageUrl" :alt="player.factionEffect.name" intent="detail" eager
          role="button" tabindex="0" aria-label="选择阵营效果卡牌" @click="focusPopupCard({ ...masterCard, instanceId: `faction-${player.playerIndex}`, cardId: player.factionEffect.cardId, name: player.factionEffect.name, cardType: 'faction', imageUrl: player.factionEffect.imageUrl, effectText: player.factionEffect.effectText })" />
        <div class="faction-effect-content">
          <small>{{ side === 'my' ? '我方阵营效果' : '对方阵营效果' }}</small>
          <h2>{{ player.factionEffect?.name || '阵营效果' }}</h2>
          <p v-if="!factionActions.length" class="l12-effect-body">{{ player.factionEffect?.effectText || '暂无效果文字' }}</p>
          <div v-if="factionActions.length" class="faction-effect-actions" data-ui-contract="equal-option-group">
            <button v-for="entry in factionActions" :key="entry.id" class="l12-effect-body l12-effect-body--compact"
              :disabled="!controllable || !actionsEnabled || entry.enabled === false || entry.triggerOnly"
              :title="entry.disabledReason || (entry.triggerOnly ? '仅在触发时点发动' : '')"
              @click="emit('factionAbility', entry.id); factionOpen = false">
              {{ entry.label }}
            </button>
          </div>
          <span v-if="controllable && !actionsEnabled" class="faction-action-hint">仅在我方主要阶段可以发动</span>
        </div>
        <BattleWindowActions kind="faction" @minimize="factionMinimized = true" @close="factionOpen = false" />
      </section>
    </div>
  </Teleport>

  <Teleport v-if="abilityCardOpen" :to="abilityCardMinimized && mobileDock?.inspections ? mobileDock.inspections : landscapeTeleportTarget()">
    <div ref="abilityOverlay" class="faction-effect-overlay" :class="{ 'active-panel-host': !!liveSource, minimized: abilityCardMinimized, 'mobile-safe-overlay': mobileLayout }"
      @keydown="onAbilityCardKeydown" @click.self="abilityCardOpen = null">
      <section v-if="abilityCardMinimized" class="faction-minimized-bar">
        <button :aria-label="`展开：${abilityCardOpen.name}`" :title="abilityCardOpen.name" @click="abilityCardMinimized = false">
          {{ side === 'my' ? '我方' : '对方' }}{{ abilityCardOpen.cardType === 'trial' ? '试炼' : abilityZone === 'relic' ? '圣物' : '军团' }}
        </button>
      </section>
      <ActiveAbilityPanel v-else-if="liveSource" :kind="abilityZone === 'relic' ? '圣物' : '军团'"
        :card-id="liveSource.cardId" :instance-id="liveSource.instanceId" :name="liveSource.name" :image-url="liveSource.imageUrl"
        :effect-text="liveSource.effectText" :entries="manualEntries" :blocked-reason="actionsEnabled ? undefined : '当前无法发动'"
        @activate="confirmActive" @minimize="abilityCardMinimized = true" @close="abilityCardOpen = null" />
      <section v-else class="faction-effect-dialog" :class="{ 'trial-ability-dialog': abilityCardOpen.cardType === 'trial' }" role="dialog" aria-modal="true">
        <BattleWindowActions kind="faction" @minimize="abilityCardMinimized = true" @close="abilityCardOpen = null" />
        <CardImage :card-id="abilityCardOpen.cardId" :legacy-url="abilityCardOpen.imageUrl" :alt="abilityCardOpen.name" intent="detail" eager role="button" tabindex="0" aria-label="选择卡牌" @mouseenter="emit('focus', abilityCardOpen)" @click="focusPopupCard(abilityCardOpen)" />
        <div class="faction-effect-content">
          <small>卡牌效果</small><h2>{{ abilityCardOpen.name }}</h2>
          <p v-if="abilityCardOpen.cardType === 'token' || !activeAbilities(abilityCardOpen).length" class="l12-effect-body">{{ abilityCardOpen.effectText || '暂无效果文字' }}</p>
          <div v-if="actionsEnabled && abilityCardOpen.instanceId === nezha?.instanceId
            && nezha?.attackWarning && abilityCardOpen.abilities?.some(a => a.id === 'nezhaSpear' && a.enabled)"
            class="faction-attack-warning" role="status">{{ nezha.attackWarning }}</div>
          <div class="faction-effect-actions" data-ui-contract="equal-option-group">
            <button v-for="{ entry, run } in zoneActions" :key="entry.id" class="l12-effect-body l12-effect-body--compact"
              :data-tutorial-ability="entry.id" :data-tutorial-card-instance="abilityCardOpen.instanceId"
              :disabled="!actionsEnabled || entry.enabled === false || entry.triggerOnly"
              :title="entry.disabledReason || (entry.triggerOnly ? '仅在触发时点发动' : '')"
              @click="run()">{{ entry.label }}</button>
          </div>
          <span v-if="abilityCardOpen.cardType === 'token' && abilityCardOpen.abilities?.[0]?.disabledReason" class="faction-action-hint">{{ abilityCardOpen.abilities[0].disabledReason }}</span>
          <span v-else-if="!actionsEnabled && activeAbilities(abilityCardOpen).length" class="faction-action-hint">仅在可发动时点可以发动</span>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.formation.variant-four{grid-template-columns:repeat(4,minmax(0,1fr))!important}
.formation.variant-four .formation-slot{min-width:0}

/* Desktop keeps the same formation scale across resolutions and column counts.
   Open inwards at the edges and prefer an empty neighbouring slot in the middle.
   Docked actions are teleported out of the slot and retain their touch layout. */
/* The slot engraving isolates each cell. Raise only the cell owning the
   inline menu, so later siblings cannot paint or receive input over it. */
.formation-slot.inline-actions { z-index: 2 }
.formation-slot.source.inline-actions > .card-tile {
  outline:3px solid #78e6e1;outline-offset:2px;
}
.formation-slot.source > .field-actions {
  --action-edge:calc(50% + 78px);
  top:21%;bottom:auto;left:auto;right:var(--action-edge);transform:translateY(-50%);
  display:flex;flex-wrap:wrap;width:max-content;max-width:382px;gap:2px;
  padding:5px;background:#0b1419;border:2px solid #53747a;
  box-shadow:0 8px 22px #0009;cursor:default;letter-spacing:normal;
}
.formation-slot.source.menu-right > .field-actions {left:var(--action-edge);right:auto}
.formation-slot.source:has(> .card-tile.tapped) > .field-actions {--action-edge:calc(50% + 102px)}
.formation-slot.source > .field-actions::before {
  content:'';position:absolute;top:50%;left:100%;width:14px;height:14px;
  border:solid #53747a;border-width:2px 2px 0 0;background:#0b1419;
  transform:translate(-45%,-50%) rotate(45deg);pointer-events:none;
}
.formation-slot.source.menu-right > .field-actions::before {
  left:0;transform:translate(-55%,-50%) rotate(225deg);
}
.formation-slot.source > .field-actions button {
  flex:1 0 auto;min-width:108px;min-height:60px;padding:0 18px;
  border:0;border-radius:0;background:#111f25;box-shadow:none;color:#faf6ec;
  font-size:23px;font-weight:700;line-height:1.2;
}
.formation-slot.source > .field-actions button:first-child {color:#89eee8;background:#15464c}
.formation-slot.source > .field-actions button:is(:hover,:focus-visible) {
  color:white;background:#216870;box-shadow:inset 0 0 0 2px #7cdcd8;
}
.formation-slot.source > .field-actions [data-tutorial-action]::after {
  margin-left:9px;font-size:.8em;font-weight:500;color:#bde3e1;
}
.formation-slot.source > .field-actions [data-tutorial-action="attack"]::after {content:'↗' / ''}
.formation-slot.source > .field-actions [data-tutorial-action="move"]::after {content:'⇄' / ''}
.damage-preview {
  position:absolute;z-index:13;top:48%;left:50%;transform:translate(-50%,-50%);
  display:grid;justify-items:center;width:max-content;max-width:98%;box-sizing:border-box;
  padding:3px 5px;pointer-events:none;background:#0b2327f5;border:1px solid #63bebc;
  color:#a0f2ec;box-shadow:0 2px 6px #000a;font-size:var(--l12-board-copy,13px);
  font-weight:800;font-variant-numeric:tabular-nums;line-height:1.25;text-align:center
}
.prompt-selected .damage-preview {background:#33210cf7;color:#ffe0a2;border-color:#eec376}
.damage-preview i {font-style:normal}
.damage-preview small {color:#fff6e7;font-size:.9em;font-weight:600}
/* Only the physical face yields to an animation. Keep count, health, frame
   and click targets in place, including the graveyard reader. */
.pile.face-in-motion > .pile-card,
.master-column.face-in-motion .master-visual-body { visibility:hidden; opacity:0 }
.l12-player-mat{--commander-area:300px;box-sizing:border-box;width:min(100%,1320px);margin-inline:auto;grid-template-columns:minmax(270px,300px) minmax(500px,1fr) 100px 132px;grid-template-rows:auto auto minmax(30px,1fr);justify-content:center;gap:6px 10px}
.commander-zone{position:relative;grid-column:1;grid-row:1/-1;align-self:center;grid-template-columns:140px 100px;min-height:200px}.battle-zone{grid-column:2;grid-row:1/-1;align-self:center;transform:none}.mat-piles{grid-column:3;grid-row:1/-1;align-self:center;width:100px;height:286px;grid-template-rows:repeat(2,140px);gap:6px;transform:none}.mat-piles .pile,.mat-piles .pile.deck{box-sizing:border-box;width:100px;height:140px;min-height:140px}.mat-piles .pile-card{width:96px;height:134px}.mat-piles .pile span{left:5px;bottom:5px;padding:3px 6px;border:1px solid rgba(238,238,228,.38);background:rgba(5,7,8,.78);line-height:1;white-space:nowrap}.mat-piles .pile .pile-count{right:5px;top:5px;min-width:34px!important;height:28px!important;padding:0 8px!important;font-size:max(17px,var(--l12-board-copy,13px))!important}.master-column .mini-master{width:140px;height:196px}.master-column .mini-master>span{left:8px;right:8px;bottom:40px;overflow:visible;white-space:nowrap;text-overflow:clip;line-height:1.35}.relic-zone{width:100px;height:140px}
.resource-zone{grid-column:4;grid-row:1/-1;display:flex;box-sizing:border-box;width:132px;max-width:132px;align-self:center;justify-self:start;flex-direction:column;gap:7px}.resource-faction-action,.resource-morale-summary,.resource-morale-stack{box-sizing:border-box;width:132px;max-width:132px;flex:none}.resource-faction-action{order:1;justify-self:start}.resource-morale-summary{order:2;display:grid;grid-template-columns:56px 76px;height:34px;align-items:stretch}.resource-morale-stack{order:3}.side-opponent .resource-morale-stack{order:1;flex-wrap:wrap-reverse;align-content:flex-end}.side-opponent .resource-morale-summary{order:2}.side-opponent .resource-faction-action{order:3}.resource-morale-label{display:grid;box-sizing:border-box;min-width:56px;height:34px;place-items:center;padding:0 5px;border:1px solid color-mix(in srgb,var(--resource-accent,#d2c8a5) 48%,#5b625f);border-right:0;background:rgba(7,10,11,.64);color:#d2d4cf;font-size:var(--l12-board-copy,13px);font-weight:900;letter-spacing:.08em;line-height:1;white-space:nowrap}.resource-morale-count{box-sizing:border-box;width:76px;max-width:76px;justify-self:stretch;margin:0}.resource-morale-stack{display:flex;min-height:46px;flex-flow:row wrap;align-content:flex-start;align-items:center;justify-content:flex-start;gap:6px;padding:5px 5px;border:1px solid color-mix(in srgb,var(--resource-accent,#d2c8a5) 38%,#454c49);background:linear-gradient(145deg,rgba(19,23,23,.78),rgba(5,8,9,.62));box-shadow:inset 3px 0 color-mix(in srgb,var(--resource-accent,#d2c8a5) 65%,transparent)}
.formation-slot.combat-attacker{box-shadow:none!important}
.formation-slot.combat-target,.mini-master.combat-target{z-index:8;border-color:#e0b85a!important;box-shadow:0 0 0 3px #e0b85a,0 0 24px rgba(224,184,90,.7)!important}
.formation-slot.counter-source {outline:2px solid #ec8876;outline-offset:-2px;box-shadow:inset 0 0 16px #b14f4055}
.formation-slot.counter-picked {outline:2px solid #f4cb7f;outline-offset:-2px;background:#ffcf6717}
.formation-slot.counter-ready.counter-picked :deep(.card-tile) {filter:none;box-shadow:0 0 0 2px #f4cb7f,0 0 16px #f4cb7f55}
.formation-slot.response-target{z-index:8;border-color:#e0b85a!important;box-shadow:0 0 0 3px #e0b85a,0 0 24px rgba(224,184,90,.7)!important}.morale-orb.response-target{z-index:2;border-color:#e0b85a!important;box-shadow:0 0 0 3px #e0b85a,0 0 18px rgba(224,184,90,.7)!important}
.formation-slot.combat-target :deep(.card-tile),.mini-master.combat-target{animation:l12-combat-target-cue .3s ease-out both}.card-power{transition:background-color .16s,color .16s,filter .16s}
@keyframes l12-combat-target-cue{0%,100%{filter:none}45%{filter:brightness(1.22)}}
:global(html[data-l12-animation="off"] .formation-slot.combat-target .card-tile),:global(html[data-l12-animation="off"] .mini-master.combat-target){animation:none}
.formation-slot.payment-resource{z-index:9;border-color:#52d58a!important;box-shadow:0 0 0 2px #52d58a,0 0 18px rgba(82,213,138,.55)!important;cursor:pointer}.formation-slot.payment-selected{border-color:#f1c75b!important;box-shadow:0 0 0 3px #f1c75b,0 0 22px rgba(241,199,91,.7)!important}
.formation-slot.resource-ready:not(.payment-resource):not(.combat-attacker):not(.combat-target){border-color:#8cdbad;box-shadow:0 0 0 1px rgba(140,219,173,.72),0 0 10px rgba(82,213,138,.28)}
/* Only unselected legal targets get corner cues. Preserve combat and payment feedback. */
:is(.formation-slot,.mini-master).targetable:not(.prompt-selected,.payment-selected,.payment-resource,.combat-target,.declared-target)::before {
  content:'';position:absolute;inset:0;z-index:8;pointer-events:none;
  --target-edge:linear-gradient(#ffaaa1 0 0);
  background:var(--target-edge) top left, var(--target-edge) top right,
    var(--target-edge) bottom left,var(--target-edge) bottom right,
    var(--target-edge) top left,var(--target-edge) top right,
    var(--target-edge) bottom left,var(--target-edge) bottom right;
  background-size:24% 3px,24% 3px,24% 3px,24% 3px,3px 18%,3px 18%,3px 18%,3px 18%;
  background-repeat:no-repeat;
}
.formation-slot.prompt-selected{z-index:10;border-color:#f1c75b!important;box-shadow:0 0 0 3px #f1c75b,0 0 22px rgba(241,199,91,.68)!important}.formation-slot.prompt-selected::after{content:'✓';position:absolute;z-index:12;right:0;top:50%;transform:translateY(-50%);display:grid;place-items:center;width:1.24em;height:1.24em;pointer-events:none;background:#f1c75b;color:#15120a;font-size:var(--l12-board-copy,13px);font-weight:900;line-height:1}
.l12-player-mat.action-guidance .formation-slot:not(.targetable):not(.available):not(.payment-resource):not(.payment-selected):not(.prompt-selected):not(.response-target):not(.declared-target){border-color:rgba(116,128,124,.34);background-color:rgba(7,10,11,.54);box-shadow:none}.l12-player-mat.action-guidance .formation-slot:is(.targetable,.available,.payment-resource,.payment-selected,.prompt-selected,.response-target,.declared-target){background-color:rgba(18,31,28,.76)}
.morale-orb{position:relative;box-sizing:border-box;width:22px;height:22px;min-width:22px;padding:0;border:1px solid #7d8581;border-radius:50%;display:grid;place-items:center;overflow:visible;background:#151a1a;transition:filter .16s,box-shadow .16s,border-color .16s}.morale-orb img{width:14px;height:14px;object-fit:contain}.morale-orb img.god-power-logo{filter:sepia(1) saturate(3.2) hue-rotate(352deg) brightness(1.18)}.morale-orb.active-morale{background:var(--faction-morale-active,#b4b2af);border-color:var(--faction-morale-border,#eee);box-shadow:inset 0 0 0 1px rgba(255,255,255,.36),0 0 6px color-mix(in srgb,var(--faction-morale-active,#b4b2af) 76%,transparent);filter:saturate(1.15) brightness(1.1)}.active-turn .morale-orb.active-morale{box-shadow:inset 0 0 0 1px rgba(255,255,255,.52),0 0 11px color-mix(in srgb,var(--faction-morale-active,#b4b2af) 92%,transparent);filter:saturate(1.25) brightness(1.2)}.morale-orb.rested-morale{background:var(--faction-morale-rested,#555);border-color:#4d5350;box-shadow:inset 0 0 0 3px rgba(0,0,0,.38);filter:saturate(.35) brightness(.52)}.morale-orb.active-god-power{background:#0091be;border-color:#f4dda1;box-shadow:inset 0 0 0 1px rgba(255,255,255,.35),0 0 9px rgba(0,145,190,.72);filter:saturate(1.18) brightness(1.12)}.active-turn .morale-orb.active-god-power{box-shadow:inset 0 0 0 1px rgba(255,255,255,.55),0 0 13px rgba(0,174,222,.9);filter:saturate(1.25) brightness(1.2)}.morale-orb.rested-god-power{background:#264c57;border-color:#7e7459;box-shadow:inset 0 0 0 3px rgba(0,0,0,.35);filter:saturate(.48) brightness(.56)}.morale-orb.unused{opacity:.25}.morale-orb.payable{cursor:pointer;border-color:#72e29f;box-shadow:0 0 9px rgba(82,213,138,.75)}.morale-orb.selected{border:3px solid #fff0a0;box-shadow:0 0 12px #f1c75b}.morale-orb:disabled:not(.payable){cursor:default}
.morale-lock-icon{position:absolute;z-index:3;right:-10px;top:-3px;box-sizing:border-box;width:12px;height:10px;border:1px solid rgba(218,221,214,.76);border-radius:2px;background:rgba(7,9,10,.82);box-shadow:0 1px 3px rgba(0,0,0,.72);opacity:.78;pointer-events:none;transition:opacity .16s,transform .16s}.morale-lock-icon::before{content:'';position:absolute;left:2px;top:-6px;box-sizing:border-box;width:6px;height:7px;border:2px solid rgba(7,9,10,.92);border-bottom:0;border-radius:5px 5px 0 0}.morale-lock-icon::after{content:'';position:absolute;left:4px;top:3px;width:2px;height:4px;border-radius:1px;background:rgba(225,227,219,.82)}.morale-orb.selected .morale-lock-icon,.morale-orb.payable .morale-lock-icon{opacity:.32;transform:translate(2px,-2px) scale(.84)}
.morale-orb.temporary-morale{position:relative;border-color:#f2f2ed;background:#050607;box-shadow:0 0 0 2px #121416,0 0 10px rgba(255,255,255,.35);cursor:default;opacity:1!important}.morale-orb.temporary-morale img{width:16px;height:16px;object-fit:contain}.morale-orb.temporary-morale.payable{cursor:pointer;border-color:#72e29f;box-shadow:0 0 0 2px #121416,0 0 12px rgba(82,213,138,.78)}
.faction-tianting{--faction-morale-active:#dbbc00;--faction-morale-rested:#665a08;--faction-morale-border:#fff0a0}.faction-otherworld{--faction-morale-active:#31873f;--faction-morale-rested:#173e20;--faction-morale-border:#9be5a7}.faction-gaotianyuan{--faction-morale-active:#db0d17;--faction-morale-rested:#681118;--faction-morale-border:#ffacb0}.faction-asgard{--faction-morale-active:#342f2f;--faction-morale-rested:#1c1919;--faction-morale-border:#b9aeae}.faction-taiyangcheng{--faction-morale-active:#74227e;--faction-morale-rested:#38123d;--faction-morale-border:#dfa3e6}.faction-universal{--faction-morale-active:#b4b2af;--faction-morale-rested:#555451;--faction-morale-border:#f0efeb}.faction-olympus{--faction-morale-active:#075b76;--faction-morale-rested:#173844;--faction-morale-border:#86d7ee}
.master-column{position:relative;display:grid;align-content:start;justify-items:center;gap:5px;min-width:88px}.master-column .mini-master{position:relative;inset:auto;display:grid;place-items:center;container-type:size}.master-column .mini-master.tapped{transform:none!important}.master-visual-body{position:absolute;inset:0;display:grid;place-items:center;overflow:hidden;border-radius:inherit;font-style:normal;pointer-events:none}.master-column .mini-master :deep(.master-art){grid-area:1/1;transform-origin:center}.master-column .mini-master.tapped :deep(.master-art){width:calc(100cqw * 5 / 7);height:100cqw;max-width:100cqh;max-height:100cqw;transform:rotate(90deg)}.master-marker-track{position:absolute;z-index:9;left:8px;top:-43px;display:flex;width:198px;height:36px;align-items:center;justify-content:flex-start;gap:5px;pointer-events:auto}.side-opponent .master-marker-track{top:auto;bottom:-43px}.special-lane{display:none;position:absolute;z-index:18;left:8px;right:auto;width:296px;height:168px;pointer-events:none}.special-lane.visible{display:grid;align-content:center;justify-items:center}.side-opponent .special-lane{top:auto;bottom:calc(100% + 8px)}.side-my .special-lane{left:12px;top:calc(100% + 8px);bottom:auto;width:140px}.trial-zone{position:relative;z-index:6;display:flex;width:max-content;max-width:100%;align-items:center;justify-content:center;gap:8px;pointer-events:auto}.trial-card{position:relative;width:112px;height:auto;aspect-ratio:1752/1255;padding:0;border:1px solid #8dc6b2;background:#080b0b;overflow:hidden;box-shadow:0 6px 16px #000}.side-my .trial-card{width:123.2px}.trial-card .l12-card-image,.trial-card-back{width:100%;height:100%;object-fit:contain;background:#080b0b}.trial-card.inactive .l12-card-image{filter:grayscale(.85) brightness(.52)}.trial-card.concealed .l12-card-image{filter:none}.trial-card b{position:absolute;left:50%;top:50%;display:grid;min-width:30px;height:30px;place-items:center;padding:0 6px;border:2px solid #79c889;border-radius:50%;background:#102e17ed;color:#fff;font-size:max(16px,var(--l12-board-copy,13px));box-shadow:0 0 11px rgba(49,135,63,.82);transform:translate(-50%,-50%)}
/* Both marker types use the same hit cell and circular image, including its fallback. */
.master-marker-track {
  --marker-step:36px;--marker-size:32px;--marker-hit:39px;
  width:max-content;height:var(--marker-hit);gap:0;
}
.master-marker-track.compact { --marker-step:24px;--marker-size:20px;--marker-hit:clamp(24px,calc(var(--l12-viewport-height,100vh) - 360px),30px) }
.master-marker-track.relocated {
  position:relative;inset:auto;display:grid;grid-template-columns:repeat(3,24px);
  --marker-hit:24px;height:auto;justify-content:start;
}
.rune-slot,.rune-orb,.canopic-orb {
  position:relative;display:grid;box-sizing:border-box;place-items:center;flex:none;
  width:var(--marker-step);min-width:0;height:var(--marker-hit);min-height:0;
  padding:0;border:0;background:none;box-shadow:none;opacity:1;
}
.master-marker-track :deep(.l12-round-card-image) {
  box-sizing:border-box;width:var(--marker-size);height:var(--marker-size);
  border:1px solid #738082;filter:grayscale(1) brightness(.54);pointer-events:none;
}
.master-marker-track :is(.active,.completed) :deep(.l12-round-card-image) { filter:none;border-color:#d9b972 }
.master-marker-track :is(.payable,.activatable) :deep(.l12-round-card-image) { outline:2px solid #79e5c0;outline-offset:-2px }
.master-marker-track :is(button,.rune-slot):focus-visible { outline:2px solid #8cebea;outline-offset:-2px }
.rune-orb:disabled { opacity:1;pointer-events:none }
.nezha-orb.active :deep(.l12-round-card-image) { box-shadow:0 0 7px #f4bb42 }
.nezha-orb { cursor:pointer }
.master-marker-track.nezha-covered { isolation:isolate }
.nezha-backed { position:absolute;inset:auto 0;top:50%;transform:translateY(-50%);text-align:center;white-space:nowrap;font-size:13px;line-height:1.45;color:#ffe3a1;background:#201913ed;border:1px solid #b69a64;border-radius:10px;pointer-events:none }
.rune-slot[tabindex]:focus::after {
  content:attr(data-hint);position:absolute;z-index:3;bottom:100%;left:0;padding:4px;
  color:#f2f3ed;background:#071419;font-size:13px;white-space:nowrap;pointer-events:none;
}
.relocated .rune-slot[tabindex]:focus::after {
  left:0;width:72px;box-sizing:border-box;white-space:normal;text-align:center;font-size:11px;
}
.relocated .rune-slot:nth-of-type(2):focus::after { left:-24px }
.relocated .rune-slot:nth-of-type(3):focus::after { left:-48px }
.rune-orb[aria-pressed=true]::after {
  content:'✓';position:absolute;bottom:1px;right:0;border-radius:50%;background:#f8d784;
  color:#101817;font-size:12px;font-weight:900;line-height:1.1;
}
.master-marker-track{top:-70px}.side-opponent .master-marker-track{top:auto;bottom:-70px}
.master-marker-track.relocated{inset:auto}
.value-badge{display:grid!important;min-width:25px!important;height:22px!important;place-items:center!important;padding:0 6px!important;border:1px solid #f2f0e6!important;border-radius:2px!important;background:#090b0d!important;color:#fff!important;box-shadow:0 2px 0 #000,0 0 0 1px rgba(0,0,0,.65)!important;font-weight:900!important;line-height:1!important}.value-badge small{margin-left:1px;color:#bfc3c0;font-size:.62em}.pile .pile-count{position:absolute;z-index:8;right:3px;top:3px}.mini-master .master-health{position:absolute;z-index:8;right:3px;bottom:3px;display:inline-flex!important;width:max-content;min-width:44px!important;align-items:center;justify-content:center;white-space:nowrap}.master-protection-icon{position:absolute;z-index:9;left:4px;top:4px;display:grid;width:18px;height:18px;place-items:center;border:1px solid #75c79c;border-radius:2px;background:rgba(8,11,12,.94);color:#a4e7bd;font-size:var(--l12-board-copy,13px);font-style:normal;line-height:1}.morale-count{display:grid;min-width:42px;height:24px;place-items:center;padding:0 7px;border:1px solid #cbc6b8;background:#080a0b;color:#fff;box-shadow:0 2px 0 #000;font-size:var(--l12-board-copy,13px);line-height:1;white-space:nowrap}.morale-orb[aria-disabled="true"]{cursor:default}.morale-orb.active-morale[aria-disabled="true"],.morale-orb.active-god-power[aria-disabled="true"]{opacity:1}
.master-column .mini-master .master-health{right:6px;bottom:5px;min-width:58px!important;height:32px!important;padding:0 8px!important;font-size:max(21px,var(--l12-board-copy,13px))!important}.master-column .mini-master .master-health small{margin-left:2px;font-size:var(--l12-board-copy,13px)!important}
.resource-morale-stack .morale-orb{width:32px;height:32px;min-width:32px}.resource-morale-stack .morale-orb img{width:21px;height:21px}.resource-morale-stack .morale-orb.temporary-morale img{width:23px;height:23px}
.resource-morale-stack .morale-orb.temporary-morale{border-color:#d8dde0;background:#15191b;box-shadow:0 0 8px rgba(232,238,240,.38)}.resource-morale-stack .morale-orb.temporary-morale .temporary-site-logo{filter:brightness(0) invert(1)}.resource-morale-stack .morale-orb.black-lotus-morale{border-color:#d4ae42;background:#080909;box-shadow:0 0 9px rgba(212,174,66,.45)}.resource-morale-stack .morale-orb.black-lotus-morale .black-lotus-logo{width:24px;height:24px}
.side-my{--resource-accent:#53bdc5}.side-opponent{--resource-accent:#c9505a}
.resource-morale-count{height:34px;min-height:34px;padding:0 5px;border-color:color-mix(in srgb,var(--resource-accent,#d2c8a5) 48%,#5b625f);background:rgba(7,10,11,.72);box-shadow:none;color:#f0eee6;font-size:max(16px,var(--l12-board-copy,13px))}
.l12-player-mat{grid-template-columns:minmax(270px,300px) minmax(500px,1fr) 100px 156px}.mat-piles{transform:none}
.resource-zone,.resource-faction-action,.resource-morale-summary,.resource-morale-stack{width:156px;max-width:156px}.resource-zone{gap:8px}.resource-morale-summary{grid-template-columns:68px 88px;height:38px}.resource-morale-label{min-width:68px;height:38px;padding:0 10px}.resource-morale-count{width:88px;max-width:88px;height:38px;min-height:38px;padding:0 12px}.resource-morale-stack{min-height:54px;justify-content:center;gap:8px 10px;padding:10px}
.resource-morale-stack.morale-remainder-1::after,.resource-morale-stack.morale-remainder-2::after{content:'';display:block;flex:none;height:32px;pointer-events:none;visibility:hidden}.resource-morale-stack.morale-remainder-1::after{width:74px}.resource-morale-stack.morale-remainder-2::after{width:32px}
.commander-zone{grid-template-columns:140px 132.25px}.battle-zone{transform:none}.mat-piles{transform:none}
.relic-zone{box-sizing:border-box;width:132.25px;height:185.15px;aspect-ratio:5/7;display:grid;place-items:center;overflow:hidden;container-type:size}
/* Fit the primary face inside the actual slot, not the nominal column.
   Rotation swaps the two available axes. Keep retained cards independently selectable. */
.relic-zone > :deep(.card-tile) {
  --relic-face-height:min(100cqh,140cqw);
  box-sizing:border-box;min-width:0;min-height:0;flex:none;
  width:calc(var(--relic-face-height) * 5 / 7);height:var(--relic-face-height);aspect-ratio:5/7;
}
.relic-zone > :deep(.card-tile.tapped) {--relic-face-height:min(100cqw,140cqh)}
.special-lane{left:6px;width:152px;height:286px}.special-lane.visible{align-content:start}.side-opponent .special-lane{top:auto;bottom:calc(100% + 11px);align-content:end}.side-my .special-lane{left:6px;top:calc(100% + 11px);bottom:auto;width:152px;align-content:start}
/* Both public faces fit the clear strip left of the hand, even on a full fan.
   Only the actual buttons receive input, including on the progress medallion. */
.special-lane.visible.dual-trials{left:-18px;width:198px}
.dual-trials .trial-zone{gap:6px;pointer-events:none}
.dual-trials .trial-zone .trial-card { width:96px;flex:none;pointer-events:auto }
.trial-zone .trial-card > * { pointer-events:none }
.trial-zone .trial-card:enabled:is(:focus-visible,:hover) {
  border-color:#ffe3ae;outline:2px solid #e8c38a;outline-offset:0;
}
.trial-zone .trial-card.inactive:enabled:is(:focus-visible,:hover) .l12-card-image { filter:brightness(.88) }
.dual-trials .trial-zone .trial-progress {
  inset:auto 2px 2px auto;transform:none;width:28px;min-width:28px;height:28px;min-height:28px;
  padding:0;font-size:18px;box-shadow:none;
}
.trial-zone{flex-direction:row}.trial-card,.side-my .trial-card{width:135.52px}
.morale-orb{transition:filter var(--l12-dur-2),box-shadow var(--l12-dur-2),border-color var(--l12-dur-2),background var(--l12-dur-2)}
.morale-orb.rested-morale,.morale-orb.rested-god-power{animation:l12-orb-rest var(--l12-dur-2) var(--l12-ease-standard)}
.rune-delta{right:auto;left:50%;transform:translateX(-50%);top:-14px}
.value-badge{position:relative}
.value-delta{position:absolute;right:-2px;top:-15px;font-style:normal;font-weight:900;font-size:var(--l12-board-copy,13px);color:#e26a6a;text-shadow:0 1px 4px rgba(0,0,0,.92);pointer-events:none;animation:l12-hp-delta ease-out both;animation-duration:calc(1100ms * var(--l12-animation-scale,1))}
.value-delta.gain{color:#6fcf97}
.count-loss{animation:l12-count-loss var(--l12-dur-2) var(--l12-ease-standard)}
.count-gain{animation:l12-count-gain var(--l12-dur-2) var(--l12-ease-standard)}
@keyframes l12-count-loss{0%{box-shadow:inset 0 0 0 2px rgba(226,106,106,.9)}100%{box-shadow:inset 0 0 0 0 rgba(226,106,106,0)}}
@keyframes l12-count-gain{0%{box-shadow:inset 0 0 0 2px rgba(111,207,151,.85)}100%{box-shadow:inset 0 0 0 0 rgba(111,207,151,0)}}
:global(html[data-l12-animation="off"] .value-delta),:global(html[data-l12-animation="off"] .count-loss),:global(html[data-l12-animation="off"] .count-gain){animation:none}
.master-health{position:relative}
.master-health-hit{animation:l12-master-hit var(--l12-dur-2) var(--l12-ease-standard)}
.master-health-heal{animation:l12-master-heal var(--l12-dur-2) var(--l12-ease-standard)}
.master-health-delta{position:absolute;right:2px;top:-15px;font-style:normal;font-weight:900;font-size:var(--l12-board-copy,13px);color:#e26a6a;text-shadow:0 1px 4px rgba(0,0,0,.92);pointer-events:none;animation:l12-hp-delta ease-out both;animation-duration:calc(1100ms * var(--l12-animation-scale,1))}
.master-health-delta.heal{color:#6fcf97}
@keyframes l12-master-hit{0%{box-shadow:inset 0 0 0 2px rgba(226,106,106,.95)}100%{box-shadow:inset 0 0 0 0 rgba(226,106,106,0)}}
@keyframes l12-master-heal{0%{box-shadow:inset 0 0 0 2px rgba(111,207,151,.9)}100%{box-shadow:inset 0 0 0 0 rgba(111,207,151,0)}}
@keyframes l12-hp-delta{0%{opacity:0;transform:translateY(4px)}18%{opacity:1}100%{opacity:0;transform:translateY(-16px)}}
:global(html[data-l12-animation="off"] .master-health-hit),:global(html[data-l12-animation="off"] .master-health-heal),:global(html[data-l12-animation="off"] .master-health-delta){animation:none}
@keyframes l12-orb-rest{0%{scale:1}45%{scale:.85}100%{scale:1}}
.faction-effect-actions{grid-auto-rows:96px}.faction-effect-actions button{box-sizing:border-box;height:96px;min-height:96px;max-height:96px;overflow:hidden}.faction-effect-actions button :is(strong,span){overflow:hidden}.faction-effect-actions button strong{display:block;text-overflow:ellipsis;white-space:nowrap}.faction-effect-actions button span{display:-webkit-box;-webkit-box-orient:vertical;-webkit-line-clamp:3}

.resource-zone :is(.resource-morale-stack,.resource-morale-label,.resource-morale-count,.resource-morale-summary) {
  border-color:transparent;background:transparent;box-shadow:none;
}
.resource-zone .resource-morale-summary { background:linear-gradient(90deg,#0711168c,#07111640) }
.resource-zone button.resource-morale-summary:focus-visible,.trial-card:focus-visible { outline:2px solid #80e4e1;outline-offset:-2px }
.mat-piles .pile:has(.pile-card .l12-card-image):not(:hover,:focus-visible,.face-in-motion),
.relic-zone:has(> .card-tile):not(:hover,:focus-within,.has-retained-relics) { border-color:transparent;box-shadow:none }
.formation-slot.decision-source .card-tile {outline:2px solid #79e0df;outline-offset:2px;box-shadow:0 0 16px #60dfd955}
/* Only ordinary field choices use this palette. Combat and mixed costs retain theirs. */
[data-field-decision] .formation-slot.targetable {
  border-color:transparent!important;box-shadow:none!important;background:transparent!important;
}
[data-field-decision] .formation-slot.targetable:not(.prompt-selected)::before {display:none}
[data-field-decision] .formation-slot.targetable .card-tile {
  outline:2px solid #76dddf;outline-offset:1px;box-shadow:0 0 10px #55dddf88;
}
[data-field-decision] .formation-slot.targetable:not(.prompt-selected):hover .card-tile {
  outline-color:#bdfffe;box-shadow:0 0 15px #76dddf;
}
[data-field-decision] .formation-slot.prompt-selected .card-tile {
  outline:2px solid #ffd278;outline-offset:1px;box-shadow:0 0 14px #f4bd5caa;
}
[data-field-decision] .formation-slot.prompt-selected::after {
  right:2px;top:1px;transform:none;border-radius:50%;font-weight:900;box-shadow:0 1px 5px #0009;
}
[data-field-decision="support"] .formation-slot.combat-target {
  border-color:transparent!important;box-shadow:none!important
}
[data-field-decision="support"] .formation-slot.combat-target .card-tile {
  outline:2px solid #7ce4dd;outline-offset:1px;box-shadow:0 0 13px #69ded97a
}
[data-field-decision="support"] .formation-slot.combat-attacker .card-tile {
  outline:2px solid #ff9184;outline-offset:1px;box-shadow:0 0 13px #f57d6a70
}
[data-field-decision="support"] .formation-slot.prompt-selected :deep(.card-power) {
  color:#ffdc91!important;background:#11191e!important;border-color:#dcba70!important
}
[data-field-decision="support"] .formation-slot.prompt-selected :deep(.card-power)::before {content:'+'}
[data-field-decision] .formation-slot:not(.targetable,.decision-source,.prompt-selected,.response-target,.declared-target,.combat-attacker,.combat-target) .card-tile {
  opacity:.52;filter:saturate(.58);
}
/* Keep the faction emblem and the reset lock legible under selection. */
.mini-master.morale-source { outline:2px solid #e9c987;box-shadow:0 0 16px #edc38250 }
.resource-morale-stack.choosing-morale .morale-orb.payable {
  border:1px solid #8fdccf;background:radial-gradient(#236749,#102a2a);box-shadow:none;filter:none;
}
.resource-morale-stack.choosing-morale .morale-orb.payable.rested-morale {background:#263136}
.resource-morale-stack.choosing-morale .rested-morale img {opacity:.55}
.resource-morale-stack.choosing-morale .morale-orb.payable.selected {
  background:radial-gradient(#806038,#322610);border-color:#ffe5a9;box-shadow:0 0 0 1px #22190b,0 0 0 2px #d9b171;
}
.resource-morale-stack.choosing-morale .morale-orb:not(.payable) {filter:saturate(.4) brightness(.65);box-shadow:none}
.resource-morale-stack.choosing-morale .morale-orb.payable .morale-lock-icon {opacity:1;right:-3px;top:-3px;transform:scale(.85)}
.resource-morale-stack.choosing-morale .morale-orb .rested-mark,
.resource-morale-stack.choosing-morale .morale-orb.selected::after {
  position:absolute;display:grid;place-items:center;bottom:-4px;font-weight:800;font-size:11px;width:14px;line-height:14px;pointer-events:none;
}
.resource-morale-stack.choosing-morale .morale-orb .rested-mark {left:-4px;color:#fff;background:#1b2a30}
.resource-morale-stack.choosing-morale .morale-orb.selected::after {content:'✓';right:-4px;border-radius:50%;background:#f6cd83;color:#131c19}
</style>

<style scoped>
.relic-zone.has-retained-relics{--retained-spread:6px;overflow:visible;isolation:isolate}
.relic-zone.has-retained-relics > :deep(.card-tile){position:relative;z-index:1}
.relic-stack-count {
  position:absolute;z-index:2;left:50%;top:0;transform:translate(-50%,-90%);
  box-sizing:border-box;width:min(64%,44px);height:min(54%,36px);min-height:0;
  display:grid;place-items:center;padding:0;border:1px solid var(--battle-line);
  color:var(--battle-gold);background:var(--battle-control);font-size:clamp(10px,1.2vw,18px);font-weight:800;
  line-height:1;cursor:pointer;box-shadow:2px 2px 0 #0a1522,3px 3px 0 #b69d70;
}
html[data-l12-mobile=true] .relic-stack-count { width:100%;height:min(64%,30px) }
html[data-l12-battle-portrait] .relic-zone.has-retained-relics > :deep(.card-tile) {
  --relic-face-height:min(100cqh,88cqw); left:17%;
}
html[data-l12-battle-portrait] .relic-zone.has-retained-relics > :deep(.card-tile.tapped) {
  --relic-face-height:min(62cqw,140cqh);
}
html[data-l12-battle-portrait] .relic-zone .relic-stack-count {
  top:50%;left:0;transform:translateY(-50%);width:32%;height:clamp(18px,100% - 4px,38px);
}
.relic-picker-dialog {
  width:min(480px,96%);max-height:96%;display:flex;flex-direction:column;
  box-sizing:border-box;background:var(--battle-panel);color:var(--battle-ink);
  border:1px solid var(--battle-line);padding:10px;gap:8px;
}
.relic-picker-dialog header,.relic-picker-dialog button {
  display:flex;align-items:center;gap:10px;font-size:14px;font-weight:700;
}
.relic-picker-dialog header {justify-content:space-between;color:var(--battle-gold)}
.relic-picker-dialog button {
  min-height:44px;padding:3px 12px;background:var(--battle-control);color:var(--battle-ink);
  border:1px solid #86a4ab;cursor:pointer;text-align:left;overflow-wrap:anywhere;
}
.relic-picker-dialog button:is(:hover,:focus-visible,[aria-pressed=true]) {border-color:var(--battle-gold);color:var(--battle-gold)}
.relic-options {display:grid;grid-auto-rows:max-content;gap:5px;overflow:auto;overscroll-behavior:contain}
.relic-options :deep(.l12-card-image) {width:35px;height:49px;flex:none}
.retained-relics{position:absolute;z-index:0;inset:0;pointer-events:none}
.retained-relic{position:absolute;inset:0;box-sizing:border-box;display:block;width:100%;height:100%;padding:0;border:1px solid #8e865e;border-radius:1px;background:#0b1112;transform:translate(calc(var(--retained-spread) * var(--retained-fraction)),calc(var(--retained-spread) * var(--retained-fraction)));pointer-events:auto;cursor:pointer}
.retained-relic :deep(.l12-card-image){width:100%;height:100%;object-fit:contain}
.retained-relic.selected,.retained-relic:focus-visible{outline:2px solid #e1bd5e;outline-offset:-2px}
.trial-card.own-concealed .l12-card-image{filter:grayscale(.85) brightness(.52)}
.trial-card .trial-progress{box-sizing:border-box;width:46px;min-width:46px;height:46px;min-height:46px;padding:0 7px;background:#102e17f2;font-size:max(20px,var(--l12-board-copy,13px));font-variant-numeric:tabular-nums;line-height:1;white-space:nowrap;box-shadow:0 0 0 2px rgba(4,22,10,.7),0 0 14px rgba(49,135,63,.88)}
.formation-slot.counter-dormant :deep(.card-tile),.formation-slot.hidden-dormant :deep(.card-tile){filter:brightness(.4) saturate(.55)}.formation-slot.counter-ready :deep(.card-tile){filter:brightness(1.08);box-shadow:0 0 0 2px #71e197,0 0 17px rgba(70,220,126,.7)}
.formation-slot :deep(.battlefield-legion-card){border:1px solid transparent;border-radius:0}.formation-slot:not(.counter-ready) :deep(.battlefield-legion-card),.formation-slot:not(.counter-ready) :deep(.battlefield-legion-card:hover),.formation-slot:not(.counter-ready) :deep(.battlefield-legion-card.selected),.formation-slot:not(.counter-ready) :deep(.battlefield-legion-card.tapped.selected){border-color:transparent;box-shadow:none}.formation-slot.source:not(.combat-target):not(.payment-resource):not(.payment-selected):not(.prompt-selected):not(.inline-actions){border-color:#62c5cc;box-shadow:inset 0 0 0 2px rgba(70,185,195,.5)}.formation-slot:focus-visible{outline:2px solid #f4f0df;outline-offset:2px}
.faction-effect-trigger{padding:3px 7px;border:1px solid rgba(238,238,228,.42);border-radius:1px;background:#111718;color:#e8e5dc;font-size:var(--l12-board-copy,13px);font-weight:900;white-space:nowrap}.faction-effect-trigger:hover{border-color:var(--cyan);color:#fff}
.faction-effect-trigger.resource-faction-action{min-height:38px;padding:7px 10px;border-color:color-mix(in srgb,var(--resource-accent,#d2c8a5) 58%,#737b77);background:linear-gradient(120deg,color-mix(in srgb,var(--resource-accent,#d2c8a5) 22%,#101415),rgba(8,11,12,.82));box-shadow:inset 3px 0 var(--resource-accent,#d2c8a5);color:#f0eee7;letter-spacing:.06em;text-align:center}.faction-effect-trigger.resource-faction-action:hover{border-color:var(--resource-accent,#d2c8a5);background:linear-gradient(120deg,color-mix(in srgb,var(--resource-accent,#d2c8a5) 34%,#101415),#111718)}
.faction-effect-overlay{position:fixed;z-index:1100;inset:0;display:grid;place-items:center;background:var(--l12-scrim-battle,rgba(2,4,5,.78));backdrop-filter:var(--l12-scrim-battle-blur,blur(7px))}
.faction-effect-dialog{position:relative;width:min(650px,calc(100vw - 32px));display:grid;grid-template-columns:220px 1fr;gap:24px;padding:22px 22px 64px;border:1px solid rgba(238,238,228,.7);background:linear-gradient(145deg,#171c1d,#07090a);box-shadow:0 24px 70px #000}
.faction-effect-dialog>.l12-card-image{width:220px;height:308px;background:#050708}
.faction-attack-warning{margin-top:10px;color:#ffda85;font-size:var(--l12-board-copy,13px);line-height:1.5}
.faction-effect-dialog small{color:var(--cyan);font-size:var(--l12-board-copy,13px);letter-spacing:.14em}.faction-effect-dialog h2{margin:8px 0 14px;color:#f0ede4;font-size:max(25px,var(--l12-board-copy,13px))}.faction-effect-dialog p{color:#d4d5cf;font-size:var(--l12-board-copy,13px);font-weight:800;line-height:1.85;white-space:pre-wrap}
.faction-effect-actions{display:grid;gap:8px;margin-top:20px}.faction-effect-actions button{padding:11px;border:1px solid var(--cyan);background:rgba(40,133,140,.2);color:#fff;font-weight:900;text-align:left}.faction-effect-actions button:disabled{cursor:not-allowed;border-color:#4a504e;background:#202423;color:#737a77;filter:saturate(.25)}.faction-action-hint{display:block;margin-top:18px;color:#777f7c;font-size:var(--l12-board-copy,13px)}
/* Override the portal host hit area only on folded shells. The restore button remains clickable. */
#l12-landscape-teleports > .faction-effect-overlay.minimized{pointer-events:none}
.faction-effect-overlay.minimized{z-index:2000;inset:auto 16px 66px auto;display:block;background:transparent;backdrop-filter:none;pointer-events:none}.faction-minimized-bar{display:block;pointer-events:auto}.faction-minimized-bar button{padding:6px 10px;border:1px solid var(--cyan);background:#174e54;color:#fff;box-shadow:0 12px 35px #000}
@media(max-width:650px){.faction-effect-dialog{grid-template-columns:1fr}.faction-effect-dialog>.l12-card-image{width:140px;height:196px;margin:auto}.faction-effect-overlay.minimized{right:10px;bottom:60px}}
.faction-effect-overlay.mobile-safe-overlay{z-index:2147483605;inset:var(--l12-viewport-top,0px) auto auto var(--l12-viewport-left,0px);box-sizing:border-box;width:var(--l12-viewport-width,100vw);height:var(--l12-viewport-height,100vh);padding:8px;overflow:hidden}.faction-effect-overlay.mobile-safe-overlay .faction-effect-dialog{box-sizing:border-box;width:min(560px,100%);max-height:100%;grid-template-columns:minmax(92px,118px) minmax(0,1fr);gap:12px;padding:13px;overflow:auto}.faction-effect-overlay.mobile-safe-overlay .faction-effect-dialog>.l12-card-image{width:118px;height:165px;align-self:start}.faction-effect-overlay.mobile-safe-overlay .faction-effect-dialog h2{margin:4px 0 8px;font-size:18px;line-height:1.25}.faction-effect-overlay.mobile-safe-overlay .faction-effect-dialog p{max-height:36vh;margin:0;overflow:auto;font-size:12px;line-height:1.55}.faction-effect-overlay.mobile-safe-overlay .faction-effect-actions{max-height:34vh;margin-top:10px;overflow:auto}.faction-effect-overlay.mobile-safe-overlay .faction-effect-actions button{padding:8px;font-size:12px;line-height:1.45}.faction-effect-overlay.mobile-safe-overlay.minimized{inset:auto calc(var(--l12-viewport-left,0px) + 8px) calc(var(--l12-viewport-top,0px) + 8px) auto;width:auto;height:auto;padding:0}
.faction-effect-overlay.mobile-safe-overlay.minimized{inset:auto calc(100vw - var(--l12-viewport-left,0px) - var(--l12-viewport-width,100vw) + 110px) calc(100vh - var(--l12-viewport-top,0px) - var(--l12-viewport-height,100vh) + var(--l12-mobile-hand-h,64px) + 5px) auto}

/* 已声明效果的公开目标（用户裁定 2026-12-11）：用 outline 而不是 border，避免被其它槽位边框规则覆盖。 */
.formation-slot.declared-target{z-index:9!important;outline:3px solid #7fd4ff!important;outline-offset:1px!important;box-shadow:0 0 22px rgba(127,212,255,.75)!important}
</style>
