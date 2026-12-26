<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { GameState } from '@/l12/types'
import type { TeamFrame } from '@/l12/variantAccess'
import TeamActions from '@/l12/TeamActions.vue'

const props = defineProps<{
  game: GameState
  seat: number
  sandbox: boolean
  readOnly: boolean
  team: TeamFrame | null
  canAct: boolean
}>()

const emit = defineEmits<{
  (e: 'seat', player: number): void
  (e: 'operate', op: string, revision: number): void
  (e: 'refresh'): void
  (e: 'city', source: string, ability: string): void
}>()

const openArmor = ref<number | null>(null)
const openPlayer = ref<number | null>(null)
const inspected = computed(() => openPlayer.value === null ? null : props.game.players[openPlayer.value])
function inspect(seat: number) {
  const next = seat !== openPlayer.value
  closeLayers()
  if (next) openPlayer.value = seat
}
function toggleArmor(side: number) {
  const next = side !== openArmor.value
  closeLayers()
  if (next) openArmor.value = side
}
watch(() => [props.seat, props.game.matchId], () => closeLayers())
const openComm = ref(false)
const variant = computed(() => props.game.variant)
const teams = computed(() => {
  const v = variant.value
  if (!v) return []
  return [...new Set(v.seats)].sort((a, b) => a - b).map(id => ({
    id,
    players: props.game.players.map((p, index) => ({ p, index })).filter(x => v.seats[x.index] === id),
  }))
})
const city = (id: number) => variant.value?.cities?.[id] ?? null
const armor = (id: number) => variant.value?.armor?.[id] ?? []
const cities = computed(() => variant.value?.cityStates ?? [])
function activateCity(seat: number, ability: string) {
  const card = cities.value[seat]
  if (!card || props.readOnly || props.seat !== seat || !props.canAct || card.tapped
    || !card.abilities.some(view => view.id === ability && !view.triggerOnly && view.enabled)) return
  closeLayers()
  emit('city', card.instanceId, ability)
}
const hp = (t: { players: { p: GameState['players'][number] }[] }) => t.players[0]?.p.master ?? { hp: 0, maxHp: 0 }
const userName = (p: GameState['players'][number]) => p.name || p.master.masterName || '未知'
const morale = (p: GameState['players'][number]) => p.morale?.length ?? 0
const hand = (p: GameState['players'][number]) => p.handCount ?? p.hand?.length ?? 0
const waiting = (i: number) => props.game.waitingPrompt?.playerIndex === i || props.game.prompts?.some(p => p.playerIndex === i)
const voted = (i: number) => Boolean(((variant.value?.endMask ?? 0) >> i) & 1)
const ownsLock = computed(() => !!props.team && props.team.state.owner === props.team.me)
const now = ref(Date.now())
watch(() => props.team?.state.ownerUntil, (until, _, cleanup) => {
  if (!until) return
  now.value = Date.now()
  const id = window.setInterval(() => { now.value = Date.now() }, 250)
  cleanup(() => window.clearInterval(id))
}, { immediate: true })
const seconds = computed(() => props.team?.state.ownerUntil
  ? Math.max(0, Math.ceil((Date.parse(props.team.state.ownerUntil) - now.value - props.team.offsetMs) / 1000)) : 0)
const primaryLabel = computed(() => ownsLock.value ? '取消锁定'
  : props.team?.state.owner != null ? '队友行动中' : '我要行动')
const primaryDisabled = computed(() => !props.team || props.readOnly
  || (!ownsLock.value && (!props.canAct || props.team.state.owner !== null)))
function primaryClick() {
  const frame = props.team
  if (frame && !primaryDisabled.value) emit('operate', ownsLock.value ? 'free' : 'claim', frame.state.revision)
}
function selectSeat(player: number) {
  if (!props.sandbox || props.readOnly) return
  emit('seat', player)
}
function closeLayers() {
  openArmor.value = null
  openPlayer.value = null
  openComm.value = false
}
function onKey(e: KeyboardEvent) {
  if (e.key === 'Escape') closeLayers()
}
onMounted(() => window.addEventListener('keydown', onKey))
onBeforeUnmount(() => window.removeEventListener('keydown', onKey))
</script>

<template>
  <div v-if="variant" class="variant-bar" :aria-label="`${variant.variantId} 变体状态条`">
    <span v-if="variant.variantId === 'deity'" class="shared" :class="{ on: variant.sharedAvailable }">
      挑战者共用士气 {{ variant.sharedAvailable ? '可用' : '不可用' }}
    </span>
    <div v-for="t in teams" :key="t.id" class="team-block">
      <div class="team-summary">
        <span class="team-name">{{ variant.variantId === 'deity' ? (t.id === 0 ? '主神' : '挑战者') : '队伍' + (t.id + 1) }}</span>
        <span class="hp" :title="`队伍生命 ${hp(t).hp}/${hp(t).maxHp}`">血量 {{ hp(t).hp }}/{{ hp(t).maxHp }}</span>
        <span v-if="city(t.players[0]?.index ?? -1)" class="city">
          <span v-if="city(t.players[0]?.index ?? -1)" class="city-icon" :title="`主城 ${city(t.players[0]?.index ?? -1)}`"><slot name="card" :cardId="city(t.players[0]?.index ?? -1) || ''" /></span>
          <button type="button" class="mini" :aria-expanded="openArmor === t.id" @click="toggleArmor(t.id)">
            {{ cities[t.players[0]?.index ?? -1]?.tapped ? '已休整' : '主城' }} · 城甲 {{ armor(t.players[0]?.index ?? -1).length }} ▾
          </button>
        </span>
      </div>
      <div class="seats">
        <div v-for="s in t.players" :key="s.index" class="seat-pair">
          <button type="button" class="master-thumb" :aria-expanded="openPlayer === s.index"
            :aria-label="userName(s.p) + '的公开信息'" :title="s.p.master.masterName + ' · 查看公开信息'" @click="inspect(s.index)">
            <slot name="card" :cardId="s.p.master.masterId" />
          </button>
          <button type="button" class="seat" :class="{ me: seat === s.index, active: game.activePlayer === s.index, waiting: waiting(s.index) }"
          :disabled="!sandbox || readOnly" :title="`${userName(s.p)}｜主宰 ${s.p.master.masterName}｜士气 ${morale(s.p)}｜手牌 ${hand(s.p)}`" @click="selectSeat(s.index)">
          <span class="uname" :title="userName(s.p)">{{ userName(s.p) }}</span>
          <span class="mname" :title="s.p.master.masterName">{{ s.p.master.masterName }}</span>
          <span class="stat">士气{{ morale(s.p) }} 手牌{{ hand(s.p) }}</span>
          <span v-if="waiting(s.index)" class="tag wait">待选择</span>
          <span v-else-if="voted(s.index)" class="tag curr">已结束</span>
          <span v-else-if="sandbox" class="tag sb">{{ s.index === seat ? '操控中' : '换席' }}</span>
          <span v-else-if="game.variant?.seats[game.activePlayer] === t.id" class="tag curr">行动方</span>
          </button>
        </div>
      </div>
      <section v-if="openPlayer !== null && inspected && variant.seats[openPlayer] === t.id"
        class="layer armor-layer player-layer" :class="{ right: t.id === 1 }" aria-label="席位公开信息">
        <header><button class="mini" type="button" @click="closeLayers">关闭</button>
          <b>{{ userName(inspected) }}</b> · {{ inspected.master.masterName }} · {{ inspected.master.tapped ? '已休整' : '活跃' }}
        </header>
        <p>{{ inspected.master.effectText }}</p>
        <p>手牌 {{ hand(inspected) }}　牌库 {{ inspected.libraryCount }}　可用士气 {{ inspected.morale.filter(c => !c.tapped).length }}/{{ morale(inspected) }}</p>
        <div v-if="inspected.relic || inspected.extraRelics?.length" class="armor-list">
          <span v-for="card in [inspected.relic, ...(inspected.extraRelics ?? [])]" :key="card?.instanceId">
            <span v-if="card && !card.hidden" class="armor-card" :title="card.name"><slot name="card" :cardId="card.cardId" /></span>
          </span>
        </div>
        <div class="layer-title">墓地 · {{ inspected.graveyardCount ?? inspected.graveyard?.length ?? 0 }}</div>
        <div class="armor-list">
          <span v-for="card in inspected.graveyard?.filter(c => !c.hidden)" :key="card.instanceId" class="armor-card" :title="card.name">
            <slot name="card" :cardId="card.cardId" />
          </span>
        </div>
      </section>
      <div v-if="openArmor === t.id" class="layer armor-layer" role="region" aria-label="公开城甲">
        <template v-for="s in t.players" :key="s.index">
          <div v-if="cities[s.index]" class="city-info">
            <header><b>{{ cities[s.index]?.name }}</b> · {{ cities[s.index]?.tapped ? '已休整' : '活跃' }}
              <button class="mini" type="button" @click="closeLayers">关闭</button>
            </header>
            <p>{{ cities[s.index]?.effectText }}</p>
            <template v-if="s.index === seat && !readOnly">
              <button v-for="a in cities[s.index]?.abilities.filter(v => !v.triggerOnly)" :key="a.id" class="city-ability"
                type="button" :disabled="!a.enabled || !canAct || cities[s.index]?.tapped" :title="a.disabledReason || a.label"
                @click="activateCity(s.index, a.id)">{{ a.label }}</button>
            </template>
          </div>
        </template>
        <div class="layer-title">公开城甲 · 队伍{{ t.id + 1 }} · 余 {{ armor(t.players[0]?.index ?? -1).length }}</div>
        <div v-if="armor(t.players[0]?.index ?? -1).length" class="armor-list">
          <div v-for="a in armor(t.players[0]?.index ?? -1)" :key="a.instanceId" class="armor-card" :title="a.cardId"><slot name="card" :cardId="a.cardId" /></div>
        </div>
        <div v-else class="empty">暂无城甲</div>
      </div>
    </div>
    <div v-if="team && !readOnly" class="comm-wrap">
      <button type="button" class="comm-btn" :aria-expanded="openComm" @click="openComm = !openComm">
        队内沟通<span v-if="team.state.notice" class="new-msg" title="有新消息">新消息</span>
      </button>
      <button type="button" class="action-btn" :disabled="primaryDisabled" :title="primaryLabel" @click="primaryClick">{{ primaryLabel }}<span v-if="seconds"> {{ seconds }}s</span></button>
      <div class="comm-layer" :class="{ open: openComm }">
        <TeamActions :me="team.me" :teammate="team.teammate" :state="team.state" :can-act="canAct && !readOnly" :disabled="readOnly" :server-offset-ms="team.offsetMs"
          @operate="(op, rev) => emit('operate', op, rev)" @refresh="emit('refresh')" />
      </div>
    </div>
  </div>
</template>

<style scoped>
.variant-bar { position: relative; z-index: 20; display: flex; align-items: stretch; gap: 6px; box-sizing: border-box; max-height: 60px; padding: 4px 6px; overflow: visible; border: 1px solid #b8912f; border-radius: 0; background: #0c2b2d; color: #e6c45a; font-size: 12px; line-height: 1.2; white-space: nowrap; }
.team-block { position: relative; display: flex; align-items: center; gap: 6px; min-width: 0; padding: 2px 5px; border: 1px solid #2f6461; background: #103638; }
.team-summary, .seats, .city { display: flex; align-items: center; gap: 4px; min-width: 0; }
.team-name { color: #f0d27a; font-weight: 700; }
.hp { color: #ffd76a; font-weight: 700; }
.shared { padding: 2px 5px; border: 1px solid #7a5c1d; color: #c9a85a; }
.shared.on { border-color: #2d7d54; color: #8ee6b0; }
.city-icon { display: inline-flex; align-items: center; justify-content: center; flex: 0 0 22px; width: 22px; height: 22px; overflow: hidden; border: 1px solid #b8912f; }
.city-icon :deep(img), .armor-card :deep(img) { display: block; max-width: 100%; max-height: 100%; }
.mini, .seat, .comm-btn, .action-btn { font: inherit; color: inherit; border-radius: 0; cursor: pointer; }
.mini { padding: 2px 5px; border: 1px solid #b8912f; background: #173f40; color: #f0d27a; }
.seat { display: flex; align-items: center; gap: 3px; max-width: 230px; padding: 2px 4px; overflow: hidden; border: 1px solid #356765; background: #0f3032; color: #d9c27a; text-overflow: ellipsis; }
.seat.me { border-color: #e2bd52; }
.seat.active { box-shadow: inset 0 0 0 1px #e2bd52; }
.seat.waiting { border-color: #e08a3c; }
.seat:disabled { cursor: default; opacity: 1; }
.uname { max-width: 74px; overflow: hidden; color: #ffe39a; font-weight: 600; text-overflow: ellipsis; }
.mname { max-width: 74px; overflow: hidden; color: #bfae78; text-overflow: ellipsis; }
.stat { color: #9bd5c9; }
.tag { padding: 0 3px; border: 1px solid currentColor; font-size: 10px; }
.tag.curr { color: #ffe07a; }
.tag.wait { color: #ffab5e; }
.tag.sb { color: #7fd6e6; }
.layer { position: absolute; top: 100%; left: 0; z-index: 50; margin-top: 3px; padding: 6px; border: 1px solid #b8912f; background: #0b282a; box-shadow: 0 6px 18px rgba(0, 0, 0, .55); color: #e6c45a; white-space: normal; }
.layer-title { margin-bottom: 4px; font-weight: 700; }
.armor-layer { width:min(480px, 45vw); max-height:calc(100vh - 138px); overflow:auto; white-space:normal; padding:12px }
.city-info { margin-bottom:10px; font-size:14px; line-height:1.5 }
.city-info header .mini { float:right }
.city-info p { color:#e1eaeb; white-space:pre-line; margin:8px 0 }
.city-ability { margin:3px 4px 3px 0; padding:5px 8px; border:1px solid #b8912f; background:#173f40; color:#f0d27a; font:inherit }
.city-ability:disabled { opacity:.65; cursor:default }
.armor-list { display: flex; flex-wrap: wrap; gap: 4px; }
.armor-card { display: flex; align-items: center; justify-content: center; width: 70px; height: 98px; overflow: hidden; border: 1px solid #6f8f65; background: #12383a; }
.empty { color: #9db8a0; }
.comm-wrap { position: relative; display: flex; align-items: center; gap: 4px; margin-left: auto; }
.comm-btn, .action-btn { padding: 3px 7px; border: 1px solid #b8912f; background: #173f40; color: #f0d27a; }
.action-btn:disabled { cursor: not-allowed; opacity: .55; }
.new-msg { margin-left: 4px; padding: 0 3px; background: #b63a2e; color: #fff; font-size: 10px; }
.comm-layer { position: absolute; top: 100%; right: 0; z-index: 60; width: 360px; max-width: calc(100vw - 24px); margin-top: 4px; white-space: normal; }
.comm-layer.open { padding: 4px; border: 1px solid #b8912f; background: #0b282a; box-shadow: 0 8px 22px rgba(0, 0, 0, .6); }
.comm-layer:not(.open) { width: 0; height: 0; overflow: visible; }
.comm-layer:not(.open) :deep(.team-actions > :not(dialog)) { display: none; }
.comm-layer:not(.open) :deep(.team-actions) { width: 0; height: 0; min-height: 0; margin: 0; padding: 0; overflow: visible; border: 0; background: transparent; box-shadow: none; }
.comm-layer :deep(.primary-action) { display: none; }
@media (max-width: 1280px) {
  .variant-bar { gap: 4px; padding: 3px 4px; font-size: 11px; }
  .seat { max-width: 190px; }
  .uname, .mname { max-width: 60px; }
}
.action-btn,.comm-btn { min-height:36px; white-space:nowrap; font-size:14px }
.team-block { flex:1 }
.team-summary { flex:none }
.seats { flex:1 }
.seat { flex:1; display:grid; grid-template-columns:minmax(0,1fr) auto; grid-template-rows:18px 16px; min-width:0; max-width:none; text-align:left; line-height:1.2 }
.seat :is(.uname,.mname) { overflow:hidden; text-overflow:ellipsis; max-width:none; white-space:nowrap }
.seat .uname { font-size:14px }
.seat .tag { justify-self:end }
.seat .stat { white-space:nowrap }
.team-summary { flex-wrap:wrap; justify-content:center; max-width:120px }
.seat :is(.mname,.stat) { font-size:12px }
.seat:disabled { opacity:1 }
.city-icon :deep(img),.armor-card :deep(img) { width:100%; height:100%; object-fit:contain }
.seat-pair { display:flex; align-items:stretch; flex:1; min-width:0 }
.master-thumb { flex:none; width:30px; height:42px; padding:0; border:1px solid #356765; background:#091b20; cursor:pointer }
.master-thumb:focus-visible,.master-thumb:hover,.master-thumb[aria-expanded="true"] { border-color:#ffe39a }
.master-thumb :deep(img) { display:block; width:100%; height:100%; object-fit:contain }
.player-layer { color:#eee8d7; line-height:1.6; font-size:14px; overflow-wrap:anywhere }
.player-layer.right { left:auto; right:0 }
.player-layer header,.player-layer .layer-title { color:#f0d27a }
.player-layer header .mini { float:right }
.player-layer p { margin:6px 0; white-space:pre-line }
</style>
