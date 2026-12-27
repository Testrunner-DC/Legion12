<script setup lang="ts">
import { opposingSeat } from "../variantAccess"
import CardChoiceField from '../CardChoiceField.vue'
import { vHorizontalScrollArrows } from '../horizontalScrollArrows'
import BattleDockPortal from './BattleDockPortal.vue'
import BattleOverlayPortal from './BattleOverlayPortal.vue'
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { gmAction, refereeGmAction, l12State } from '@/l12/net'
import { platformRequest, platformState } from '../platform'
import type { Card, GameState } from '@/l12/types'
import SingleCardPicker, { type SingleCardPickerItem } from '../SingleCardPicker.vue'
import CardImage from '../CardImage.vue'

const props = withDefaults(defineProps<{ game: GameState; initiallyOpen?: boolean; refereeMode?: boolean; refereeReason?: string; sandboxMode?: boolean }>(), { initiallyOpen: true, refereeMode: false, sandboxMode: false, refereeReason: '' })
const emit = defineEmits<{
  armPlacement: [request: {
    type: 'placeCard' | 'playHandCard'
    targetPlayer: number
    cardId?: string
    cardInstanceId?: string
    cardName: string
    cardType: string
    triggerEffects: boolean
  }]
  openChange: [open: boolean]
}>()
const open = ref(props.initiallyOpen)
watch(open, value => emit('openChange', value), { immediate: true })
const targetMode = ref<'self' | 'opponent'>('self')
const selectedCatalogCard = ref<SingleCardPickerItem | null>(null)
const pickerOpen = ref(false)
const destination = ref('hand')
const handDestination = ref('graveyard')

const triggerEffects = ref(true)
const selectedInstanceId = ref('')
const selectedHandInstanceId = ref('')
const attackerInstanceId = ref('')
const attackTargetInstanceId = ref('')
const count = ref(1)
const troops = ref(5000)
const life = ref(props.game.players[props.game.you]?.master.hp ?? 10)
const disaster = ref(props.game.disasterValue)
const phase = ref('Main')
const placementRow = ref(0)
const placementSlot = ref(0)

const targetSeat = ref(0)
const targetPlayer = computed(() => props.game.variant ? targetSeat.value : targetMode.value === 'self' ? props.game.you : 1 - props.game.you)
watch(() => props.game.matchId, () => { targetSeat.value = 0; placementSlot.value = 0 })
const target = computed(() => props.game.players[targetPlayer.value])
const targetHand = computed(() => target.value?.hand ?? [])
const selectedHandCard = computed(() => targetHand.value.find(card => card.instanceId === selectedHandInstanceId.value) ?? null)
const publicCards = computed(() => {
  const player = target.value
  if (!player) return [] as Card[]
  return [...player.field.flat().filter((card): card is Card => Boolean(card)), ...(player.relic ? [player.relic] : []), ...(player.extraRelics || [])]
})
const fieldLegions = computed(() => target.value?.field.flat()
  .filter((card): card is Card => card !== null && card.cardType === 'legion') || [])
const defendingLegions = computed(() => props.game.players[opposingSeat(props.game, targetPlayer.value)]?.field.flat()
  .filter((card): card is Card => card !== null && card.cardType === 'legion' && !card.hidden) || [])

function instanceChoices(cards: Card[], playerIndex: number): SingleCardPickerItem[] {
  const player = props.game.players[playerIndex]
  return cards.filter(c => !c.hidden && c.instanceId).map(c => {
    const row = player.field.findIndex(line => line.some(item => item?.instanceId === c.instanceId))
    const slot = row < 0 ? -1 : player.field[row].findIndex(item => item?.instanceId === c.instanceId)
    const position = row < 0 ? '遗物' : (row === 0 ? '前排' : '后排') + (player.field[row].length === 4 ? ['左格', '左中格', '右中格', '右格'] : ['左格', '中格', '右格'])[slot]
    return {
      id: c.instanceId, cardId: c.cardId, number: c.cardId, name: c.name, nameZh: c.name,
      cardImageId: c.cardId, imageUrl: c.imageUrl, cardType: c.cardType, faction: c.faction,
      cost: c.cost, subtitle: [position, c.cardType === 'legion' ? '兵力 ' + c.troops : '', c.instanceId].filter(Boolean).join(' · '),
    }
  })
}
const fieldChoices = computed(() => instanceChoices(publicCards.value, targetPlayer.value))
const attackChoices = computed(() => instanceChoices(fieldLegions.value, targetPlayer.value))
const defenseChoices = computed(() => instanceChoices(defendingLegions.value, opposingSeat(props.game, targetPlayer.value)))
const hasTarget = computed(() => fieldChoices.value.some(c => c.id === selectedInstanceId.value))
const hasAttacker = computed(() => attackChoices.value.some(c => c.id === attackerInstanceId.value))
// An expired target must never silently redirect an attack to the opposing master.
const hasDefender = computed(() => !attackTargetInstanceId.value || defenseChoices.value.some(c => c.id === attackTargetInstanceId.value))
const refereeBlocked = computed(() => props.refereeMode && (!l12State.rankedClock?.paused || !props.refereeReason.trim() || l12State.pendingAction))

watch(targetPlayer, () => {
  selectedInstanceId.value = ''
  selectedHandInstanceId.value = ''
  attackerInstanceId.value = ''
  attackTargetInstanceId.value = ''
  life.value = target.value?.master.hp ?? 10
})
watch(() => props.game.disasterValue, value => { disaster.value = value })

function run(type: string, extra: Record<string, unknown> = {}) {
  if (refereeBlocked.value) return
  if (type === 'setTroops' || type === 'startAttack') {
    if (!hasAttacker.value || extra.cardInstanceId !== attackerInstanceId.value) return
    if (type === 'startAttack' && (!hasDefender.value || extra.targetInstanceId !== (attackTargetInstanceId.value || null))) return
  } else if (['setCardState', 'returnCardToHand', 'resetCardEffects', 'destroyCard'].includes(type)) {
    if (!hasTarget.value || extra.cardInstanceId !== selectedInstanceId.value) return
  }
  const command = { type, targetPlayer: targetPlayer.value, ...extra }
  // A sandbox action is dispatched by the engine command switch, which only knows player
  // commands (playCard/attack/...).  GM commands such as addCard/placeCard live in the GM
  // handler, which authorises through the same CanControlSandbox flag the sandbox creator
  // already holds - so the panel keeps using gmAction there as well.
  if (props.refereeMode) refereeGmAction({ ...command, refereeReason: props.refereeReason })
  else gmAction(command)
}
function addCard() { if (selectedCatalogCard.value) run('addCard', { cardId: selectedCatalogCard.value.id, destination: destination.value, value: count.value }) }
function placeCard() {
  const card = selectedCatalogCard.value
  if (!card) return
  if (card.cardType === 'legion') {
    if (props.refereeMode || props.sandboxMode) { run('placeCard', { cardId: card.id, row: placementRow.value, slot: placementSlot.value, triggerEffects: triggerEffects.value }); return }
    emit('armPlacement', { type: 'placeCard', targetPlayer: targetPlayer.value, cardId: card.id, cardName: card.nameZh, cardType: card.cardType, triggerEffects: triggerEffects.value })
    open.value = false
    return
  }
  run('placeCard', { cardId: card.id, triggerEffects: triggerEffects.value })
}
function moveHandCard() { if (selectedHandCard.value) run('moveHandCard', { cardInstanceId: selectedHandCard.value.instanceId, destination: handDestination.value }) }
// Runs through the real play pipeline so the animation layers have something to present; the
// other GM commands mutate state directly and therefore animate nothing.
function enginePlayHandCard() {
  const card = selectedHandCard.value
  if (!card) return
  run('enginePlayCard', { cardInstanceId: card.instanceId, row: placementRow.value, slot: placementSlot.value })
}
function playHandCard() {
  const card = selectedHandCard.value
  if (!card) return
  // A sandbox action reaches the engine command switch, which only knows player commands and
  // therefore re-validates cost - so the GM "ignore cost" button must stay on the GM channel
  // (gmAction), whose handler is the one that actually bypasses payment.
  if (props.sandboxMode) {
    run('playHandCard', { cardInstanceId: card.instanceId, row: placementRow.value, slot: placementSlot.value, triggerEffects: triggerEffects.value })
    return
  }
  if (card.cardType === 'legion') {
    if (props.refereeMode) { run('playHandCard', { cardInstanceId: card.instanceId, row: placementRow.value, slot: placementSlot.value, triggerEffects: triggerEffects.value }); return }
    emit('armPlacement', { type: 'playHandCard', targetPlayer: targetPlayer.value, cardInstanceId: card.instanceId, cardName: card.name, cardType: card.cardType, triggerEffects: triggerEffects.value })
    open.value = false
    return
  }
  run('playHandCard', { cardInstanceId: card.instanceId, triggerEffects: triggerEffects.value })
}
function selectCatalogCard(card: SingleCardPickerItem) { selectedCatalogCard.value = card; pickerOpen.value = false }
function onKeydown(event: KeyboardEvent) {
  // Escape closes the GM panel like every other battle dialog.  The panel is a
  // developer surface, so it stays out of the player keyboard contract helper.
  if (event.key === 'Escape' && open.value) {
    const target = event.target as HTMLElement | null
    if (target?.closest('.single-card-picker-mask')) return
    event.preventDefault()
    open.value = false
    return
  }
  if (event.key.toLowerCase() !== 't' || event.ctrlKey || event.metaKey || event.altKey) return
  if ((event.target as HTMLElement | null)?.closest('input,select,textarea,button')) return
  open.value = !open.value
}
const exportingRecord = ref(false)
let exportRecordController: AbortController | null = null
function stopRecordExport() {
  exportRecordController?.abort()
  exportRecordController = null
  exportingRecord.value = false
}
watch([() => props.game.matchId, () => platformState.token], stopRecordExport)
async function exportRecord() {
  if (exportingRecord.value) return
  const controller = new AbortController()
  const matchId = props.game.matchId
  const identity = platformState.token
  exportRecordController = controller
  exportingRecord.value = true
  try {
    const data = await platformRequest<unknown>(`/api/matches/${encodeURIComponent(matchId)}`, { signal: controller.signal })
    if (controller.signal.aborted || exportRecordController !== controller
      || props.game.matchId !== matchId || platformState.token !== identity) return
    const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' })
    const href = URL.createObjectURL(blob)
    const anchor = document.createElement('a')
    anchor.href = href
    anchor.download = `L12-sandbox-${matchId.slice(0, 12)}.json`
    anchor.click()
    URL.revokeObjectURL(href)
  } catch (error) {
    if (controller.signal.aborted || exportRecordController !== controller
      || props.game.matchId !== matchId || platformState.token !== identity) return
    l12State.notice = error instanceof Error ? error.message : '导出失败'
  } finally {
    if (exportRecordController === controller) {
      exportRecordController = null
      exportingRecord.value = false
    }
  }
}

onMounted(() => window.addEventListener('keydown', onKeydown))
onBeforeUnmount(() => { stopRecordExport(); window.removeEventListener('keydown', onKeydown) })
</script>

<template>
  <BattleDockPortal lane="tools"><button v-if="!open" type="button" class="gm-open" aria-label="打开 GM 面板" title="打开 GM 面板（T）" @click="open = true">GM</button></BattleDockPortal>
  <BattleOverlayPortal><aside v-if="open" class="gm-panel" :class="{ 'referee-mode': refereeMode, 'variant-gm': !!game.variant }">
    <header><div><small>{{ refereeMode ? '裁判干预' : 'TEST AUTHORITY' }}</small><b>{{ refereeMode ? '赛事 GM 面板' : 'GM 调试面板' }}</b></div><button aria-label="收起 GM 面板" @click="open = false">×</button></header>
    <div class="gm-scroll">
      <p class="security">{{ refereeMode ? '调整前须暂停本桌，填写理由；操作留存于对局记录。' : '仅本次单人沙盒有效 · 所有操作由服务端校验并记录' }}</p>
      <slot name="referee-controls" />
      <fieldset class="gm-commands" :disabled="refereeBlocked">

      <div v-if="game.variant" class="target-tabs"><button v-for="p in game.players" :key="p.playerIndex" :class="{active: targetSeat === p.playerIndex}" :title="p.name" @click="targetSeat = p.playerIndex">第{{ p.playerIndex + 1 }}席</button></div>
      <div v-else class="target-tabs"><button :class="{ active: targetMode === 'self' }" @click="targetMode = 'self'">{{ refereeMode ? '玩家 A' : '我方' }}</button><button :class="{ active: targetMode === 'opponent' }" @click="targetMode = 'opponent'">{{ refereeMode ? '玩家 B' : '对方' }}</button></div>
      <section v-if="refereeMode || sandboxMode"><h3>军团放置格位</h3><div class="two"><select v-model.number="placementRow" aria-label="放置排"><option :value="0">前排</option><option :value="1">后排</option></select><select v-model.number="placementSlot" aria-label="放置列"><option v-for="(label, column) in (target?.field[0]?.length === 4 ? ['左格','左中格','右中格','右格'] : ['左格','中格','右格'])" :key="column" :value="column">{{ label }}</option></select></div></section>

      <section><h3>主宰、天灾与阶段</h3><div class="number-row"><input v-model.number="life" type="number" min="0" max="99"/><button @click="run('setLife', { value: life })">设置主宰血量</button></div><div class="number-row"><input v-model.number="disaster" type="number" min="0" max="99"/><button :disabled="game.disasterMode === 'none'" @click="run('setDisaster', { value: disaster })">设置天灾值</button></div><button class="wide" :disabled="game.disasterMode === 'none'" @click="run('triggerDisaster')">立即触发下一张天灾</button><select v-model="phase"><option value="Disaster">触发天灾</option><option value="Reset">重置阶段</option><option value="Draw">抽牌阶段</option><option value="Morale">士气阶段</option><option value="Main">主要阶段</option><option value="End">结束阶段</option></select><button class="primary wide" @click="run('setPhase', { phase })">将该方设为回合玩家并跳转</button><button class="wide" @click="run('nextPhase')">进入下一阶段</button></section>

      <section><h3>卡牌与区域</h3><button class="card-choice" @click="pickerOpen = true"><CardImage v-if="selectedCatalogCard" :card-id="selectedCatalogCard.id" :legacy-url="selectedCatalogCard.imageUrl" :alt="selectedCatalogCard.nameZh" intent="thumb"/><span><b>{{ selectedCatalogCard?.nameZh || '选择卡片' }}</b><small>{{ selectedCatalogCard?.number || '从完整卡牌图鉴筛选' }}</small></span></button><select v-model="destination"><option value="hand">加入手牌</option><option value="library-top">置于牌库顶部</option><option value="library-bottom">置于牌库底部</option><option value="graveyard">置入墓地</option><option value="removed">移出游戏</option></select><div class="number-row"><input v-model.number="count" type="number" min="1" max="20"/><button class="primary" :disabled="!selectedCatalogCard" @click="addCard">连续放置</button></div></section>

      <section><h3>无视费用打出</h3><label class="check"><input v-model="triggerEffects" type="checkbox"/>执行登场时/战术效果</label><button class="primary" :disabled="!selectedCatalogCard" @click="placeCard">打出所选卡片</button></section>

      <section><h3>{{ game.variant ? target?.name : targetMode === 'self' ? '我方' : '对方' }}手牌</h3><div v-horizontal-scroll-arrows="'管理手牌'" class="gm-hand"><button v-for="card in targetHand" :key="card.instanceId" :class="{ active: selectedHandInstanceId === card.instanceId }" @click="selectedHandInstanceId = card.instanceId"><CardImage :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" intent="thumb"/><span>{{ card.name }}</span></button><p v-if="!targetHand.length">该方没有手牌</p></div><select v-model="handDestination"><option value="graveyard">置入墓地</option><option value="library-top">置于牌库顶部</option><option value="library-bottom">置于牌库底部</option><option value="removed">移出游戏</option></select><button :disabled="!selectedHandCard" @click="moveHandCard">移动所选手牌</button><button class="primary" :disabled="!selectedHandCard" @click="playHandCard">无视费用打出所选手牌</button><button :disabled="!selectedHandCard" @click="enginePlayHandCard">按引擎规则出牌</button></section>

      <section><h3>场上卡牌</h3><CardChoiceField v-model="selectedInstanceId" label="场上目标" placeholder="选择目标卡牌" :items="fieldChoices" :key="'target-' + targetPlayer" :disabled="refereeBlocked"/><div class="two"><button :disabled="!hasTarget" @click="run('setCardState', { cardInstanceId: selectedInstanceId, destination: 'ready' })">活跃</button><button :disabled="!hasTarget" @click="run('setCardState', { cardInstanceId: selectedInstanceId, destination: 'rested' })">休整</button><button :disabled="!hasTarget" @click="run('returnCardToHand', { cardInstanceId: selectedInstanceId })">返回手牌</button><button :disabled="!hasTarget" @click="run('resetCardEffects', { cardInstanceId: selectedInstanceId })">重置效果</button><button class="danger" :disabled="!hasTarget" @click="run('destroyCard', { cardInstanceId: selectedInstanceId })">击杀/弃置</button></div><div class="two"><button @click="run('readyAll')">全场活跃</button><button @click="run('restAll')">全场休整</button></div><button class="danger wide" @click="run('destroyAll')">击杀该方全部军团</button></section>

      <section><h3>兵力与测试进攻</h3><CardChoiceField v-model="attackerInstanceId" label="进攻军团" placeholder="选择该方军团" :items="attackChoices" :key="'attacker-' + targetPlayer" :disabled="refereeBlocked"/><div class="number-row"><input v-model.number="troops" type="number" min="0" max="99999" step="1000"/><button :disabled="!hasAttacker" @click="run('setTroops', { cardInstanceId: attackerInstanceId, value: troops })">设置当前兵力</button></div><CardChoiceField v-model="attackTargetInstanceId" label="进攻目标" placeholder="对方主宰" :items="defenseChoices" :key="'defender-' + targetPlayer" :disabled="refereeBlocked" clear-label="对方主宰"/><button class="primary wide" :disabled="!hasAttacker || !hasDefender" @click="run('startAttack', { cardInstanceId: attackerInstanceId, targetInstanceId: attackTargetInstanceId || null })">发起规则内测试进攻</button></section>

      <section><h3>士气、抽牌与牌库</h3><div class="number-row"><input v-model.number="count" type="number" min="1" max="20"/><button @click="run('addMorale', { value: count })">追加活跃士气</button></div><div class="two"><button @click="run('readyMorale')">全部士气活跃</button><button @click="run('restMorale')">全部士气休整</button><button @click="run('draw', { value: count })">抽取 {{ count }} 张</button><button @click="run('mill', { value: count })">弃置牌库顶 {{ count }} 张</button></div><button class="wide" @click="run('shuffleLibrary')">洗切牌库</button></section>

      </fieldset>
      <footer><button v-if="!refereeMode" :disabled="exportingRecord" @click="exportRecord">{{ exportingRecord ? '导出中…' : '导出可复现 JSON' }}</button><span>快捷键 T</span></footer>
    </div>
  </aside></BattleOverlayPortal>
  <SingleCardPicker v-if="pickerOpen" title="选择要执行 GM 操作的卡片" @select="selectCatalogCard" @close="pickerOpen = false"/>
</template>

<style scoped>
.gm-scroll {
  min-height: 0;
  flex: 1;
  overflow: auto;
  overscroll-behavior: contain;
  scrollbar-width: thin;
  scrollbar-color: #679298 #102030;
}
.gm-commands{min-width:0;margin:0;padding:0;border:0}
.gm-panel.variant-gm{top:120px}
.referee-mode section button,.referee-mode section input,.referee-mode section select{min-height:44px}
.referee-mode header small,.referee-mode footer span{font-family:inherit}
.gm-panel,.gm-open{position:fixed;z-index:2100;right:12px;font-family:'Microsoft YaHei','微软雅黑',sans-serif}.gm-open{top:62px;width:46px;height:40px;border:1px solid #dfb746;background:#171208;color:#f2cf6d;font-weight:900}.gm-panel{top:60px;bottom:14px;width:320px;overflow:hidden;display:flex;flex-direction:column;border:1px solid #675825;background:#090d11f5;color:#edf0ed;box-shadow:0 22px 70px #000b}.gm-panel>header{flex:none;display:flex;align-items:center;justify-content:space-between;padding:13px 14px;border-bottom:1px solid #665724;background:#0c1115}.gm-panel header small,.gm-panel header b{display:block}.gm-panel header small{color:#c9a945;font-weight:900;font-size:var(--l12-board-copy,13px);letter-spacing:.17em}.gm-panel header b{margin-top:3px;font-size:var(--l12-board-copy,13px)}.gm-panel header button{border:0;background:transparent;color:#d9dedb;font-size:max(20px,var(--l12-board-copy,13px))}.security{margin:0;padding:9px 13px;background:#1f1909;color:#bda861;font-size:var(--l12-board-copy,13px);font-weight:800}.target-tabs{display:grid;grid-template-columns:1fr 1fr;padding:12px 12px 0}.target-tabs button{padding:9px;border:1px solid #3d4850;background:#111820;color:#89959a;font-weight:900}.target-tabs button.active{border-color:#d6ad3b;background:#d6ad3b;color:#111}.gm-panel section{padding:12px;border-bottom:1px solid #283139}.gm-panel h3{margin:0 0 9px;color:#d8c073;font-size:var(--l12-board-copy,13px)}.gm-panel input,.gm-panel select,.gm-panel section button{box-sizing:border-box;width:100%;min-height:34px;margin-top:6px;border:1px solid #44515a;background:#101820;color:#eef1ee;font-size:var(--l12-board-copy,13px);font-weight:800}.gm-panel input,.gm-panel select{padding:7px}.gm-panel button:disabled{cursor:not-allowed;opacity:.35}.gm-panel .primary{border-color:#d5ad3c;background:#d5ad3c;color:#111}.gm-panel .danger{border-color:#89313e;background:#3a1119;color:#f2b9c0}.compact,.two,.three,.number-row{display:grid;gap:6px}.compact,.two{grid-template-columns:1fr 1fr}.three{grid-template-columns:repeat(3,1fr)}.number-row{grid-template-columns:68px 1fr}.compact label{font-size:var(--l12-board-copy,13px)}.check{display:flex;align-items:center;gap:7px;margin-top:8px;color:#aab3b4;font-size:var(--l12-board-copy,13px)}.check input{width:14px;min-height:14px;margin:0}.gm-panel .wide{width:100%}.gm-panel footer{display:flex;align-items:center;justify-content:space-between;padding:12px}.gm-panel footer button{padding:8px 10px;border:1px solid #4e5b62;background:#111920;color:#fff;font-size:var(--l12-board-copy,13px);font-weight:900}.gm-panel footer span{color:#7c898e;font-weight:800;font-size:var(--l12-board-copy,13px)}@media(max-width:700px){.gm-panel{top:48px;right:5px;bottom:5px;width:min(320px,calc(100vw - 10px))}}
.hint{margin:7px 0 0;color:#859197;font-size:var(--l12-board-copy,13px);line-height:1.55}
.card-choice{display:flex!important;align-items:center;gap:9px;padding:6px!important;text-align:left}.card-choice .l12-card-image{width:38px;height:52px;background:#050708}.card-choice span,.card-choice b,.card-choice small{display:block;min-width:0}.card-choice span{flex:1}.card-choice small{margin-top:3px;color:#849196;font-size:var(--l12-board-copy,13px)}.gm-hand{display:flex;gap:5px;overflow-x:auto;padding:5px 0 8px}.gm-hand button{flex:0 0 62px!important;width:62px!important;padding:3px!important;border-color:#354148!important;background:#080d11!important}.gm-hand button.active{border-color:#e2bc49!important;box-shadow:0 0 9px #c7963a66}.gm-hand .l12-card-image{display:block;width:54px;height:75px}.gm-hand span{display:block;overflow:hidden;margin-top:3px;color:#fff;font-size:var(--l12-board-copy,13px);text-overflow:ellipsis;white-space:nowrap}.gm-hand p{margin:4px;color:#758187;font-size:var(--l12-board-copy,13px)}
</style>
<style src="../site/vaultSurfaces.css"></style>
<style scoped src="./gmSurfaces.css"></style>
<style scoped src="./gmSurfaces.mobile.css"></style>
