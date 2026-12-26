<script setup lang="ts">
import { computed } from 'vue'

type VariantId = 'fury' | 'doubleDragon' | 'deity'

interface RosterPlayer {
  playerIndex: number
  name: string
  ready: boolean
  connected: boolean
  masterName: string
}

interface RosterConflict {
  name: string
  copies: number
}

interface Props {
  variantId: VariantId
  seats: number[]
  sides: number[]
  revision: number
  players: RosterPlayer[]
  me: number
  sandbox?: boolean
  conflicts?: RosterConflict[]
  disabled?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  sandbox: false,
  conflicts: () => [],
  disabled: false,
})

const emit = defineEmits<{
  (e: 'move', seat: number, revision: number): void
  (e: 'pick', player: number): void
}>()

interface VariantMeta {
  name: string
  sideLabels: [string, string]
}

const VARIANT_META: Record<VariantId, VariantMeta> = {
  fury: { name: '狂暴', sideLabels: ['A 方', 'B 方'] },
  doubleDragon: { name: '双头龙', sideLabels: ['A队', 'B队'] },
  deity: { name: '主神', sideLabels: ['主神', '挑战者'] },
}

const FALLBACK_META: VariantMeta = { name: '对局', sideLabels: ['一方', '另一方'] }

const meta = computed<VariantMeta>(() => VARIANT_META[props.variantId] ?? FALLBACK_META)

interface SeatView {
  seat: number
  playerIndex: number
  player: RosterPlayer | null
  isEmpty: boolean
  isUnknown: boolean
  isCurrent: boolean
  sideIndex: 0 | 1
  sideLabel: string
}

const playerByIndex = computed(() => {
  const map = new Map<number, RosterPlayer>()
  for (const player of props.players) {
    if (Number.isInteger(player.playerIndex) && !map.has(player.playerIndex)) {
      map.set(player.playerIndex, player)
    }
  }
  return map
})

// seats 按物理席位（队列顺序）指向 playerIndex；-1 才代表空位。
const allSeats = computed<SeatView[]>(() =>
  props.seats.map((rawPlayerIndex, seat): SeatView => {
    const playerIndex = Number.isInteger(rawPlayerIndex) ? rawPlayerIndex : -1
    const isEmpty = playerIndex === -1
    const player = isEmpty ? null : (playerByIndex.value.get(playerIndex) ?? null)
    const sideIndex: 0 | 1 = props.sides[seat] === 1 ? 1 : 0
    return {
      seat,
      playerIndex,
      player,
      isEmpty,
      isUnknown: !isEmpty && player === null,
      isCurrent: !isEmpty && playerIndex === props.me,
      sideIndex,
      sideLabel: meta.value.sideLabels[sideIndex],
    }
  }),
)

interface ConflictView {
  key: string
  name: string
  copies: number
  excess: number
}

const conflictItems = computed<ConflictView[]>(() => {
  const totals = new Map<string, number>()
  for (const conflict of props.conflicts ?? []) {
    const name = (conflict.name ?? '').trim() || '未知卡牌'
    const rawCopies = Number(conflict.copies)
    const copies = Number.isFinite(rawCopies) ? Math.max(0, Math.floor(rawCopies)) : 0
    totals.set(name, (totals.get(name) ?? 0) + copies)
  }
  return Array.from(totals.entries()).map(([name, copies]) => ({
    key: name,
    name,
    copies,
    excess: Math.max(0, copies - 3),
  }))
})

function displayName(seat: SeatView): string {
  if (seat.isEmpty) return '空位'
  const username = seat.player?.name?.trim()
  if (username) return username
  if (seat.player) return `玩家 #${seat.playerIndex}`
  return `未知玩家 #${seat.playerIndex}`
}

function masterNameOf(seat: SeatView): string {
  const masterName = seat.player?.masterName?.trim()
  return masterName || '未选择'
}

// 沙盒用于本地调试，可替任意席选牌；正式对局只开放本人席位，绝不暴露或操作他人牌库。
function canManageDeck(playerIndex: number): boolean {
  return props.sandbox === true || playerIndex === props.me
}

function requestSeat(seat: SeatView): void {
  if (props.disabled || !seat.isEmpty) return
  emit('move', seat.seat, props.revision)
}

function requestPick(playerIndex: number): void {
  if (props.disabled || !canManageDeck(playerIndex)) return
  emit('pick', playerIndex)
}
</script>

<template>
  <section
    class="variant-roster"
    :class="{ 'is-disabled': disabled }"
    :aria-label="`${meta.name}席位队列`"
    :data-variant="variantId"
  >
    <header class="roster-head">
      <div class="head-main">
        <h2 class="roster-title">{{ meta.name }}席位</h2>
        <span v-if="sandbox" class="sandbox-tag" title="沙盒模式：可替任意席位选择牌库">沙盒</span>
      </div>
    </header>

    <p v-if="disabled" class="disabled-note" role="status">当前不可调整席位或牌库。</p>

    <section
      v-if="conflictItems.length"
      class="conflict-panel"
      role="alert"
      aria-live="assertive"
      aria-label="牌库冲突"
    >
      <div class="conflict-head">
        <span class="conflict-title">牌库冲突</span>
        <span class="conflict-limit">同名卡上限 3 张</span>
      </div>
      <ul class="conflict-list">
        <li v-for="item in conflictItems" :key="item.key" class="conflict-row">
          <span class="conflict-name" :title="item.name">{{ item.name }}</span>
          <span class="conflict-count" :class="{ 'is-over': item.excess > 0 }">
            合计 {{ item.copies }}/3<template v-if="item.excess > 0">，需减少 {{ item.excess }} 张</template>
          </span>
        </li>
      </ul>
    </section>

    <ol class="seat-list" aria-label="按队列排列的席位">
      <li
        v-for="seat in allSeats"
        :key="seat.seat"
        class="seat-card"
        :class="{
          'is-current': seat.isCurrent,
          'is-empty': seat.isEmpty,
          'is-unknown': seat.isUnknown,
        }"
        :aria-current="seat.isCurrent ? 'true' : undefined"
        :data-seat="seat.seat"
      >
        <div class="seat-meta">
          <span class="side-tag" :class="seat.sideIndex === 0 ? 'is-side-0' : 'is-side-1'">
            {{ seat.sideLabel }}
          </span>
          <span class="seat-no">席 {{ seat.seat + 1 }}</span>
          <span v-if="seat.isCurrent" class="current-tag">当前</span>
        </div>

        <p class="player-name" :title="displayName(seat)">{{ displayName(seat) }}</p>

        <template v-if="seat.player">
          <p class="master-name" :title="masterNameOf(seat)">主宰：{{ masterNameOf(seat) }}</p>
          <div class="seat-status">
            <span class="status-badge" :class="seat.player?.ready ? 'is-ready' : 'is-not-ready'">
              {{ seat.player?.ready ? '已准备' : '未准备' }}
            </span>
            <span class="status-badge" :class="seat.player?.connected ? 'is-online' : 'is-offline'">
              {{ seat.player?.connected ? '在线' : '离线' }}
            </span>
          </div>

          <div v-if="canManageDeck(seat.playerIndex)" class="seat-deck">
            <template v-if="$slots.deck">
              <slot
                name="deck"
                :player="seat.playerIndex"
                :seat="seat.seat"
                :is-self="seat.playerIndex === me"
                :disabled="disabled"
              />
            </template>
            <button
              type="button"
              class="seat-action pick-button"
              :disabled="disabled"
              :title="disabled ? '当前不可选择牌库' : '选择牌库'"
              :aria-label="`为${displayName(seat)}选择牌库`"
              @click="requestPick(seat.playerIndex)"
            >
              选择牌库
            </button>
          </div>
        </template>

        <template v-else-if="seat.isEmpty">
          <p class="empty-note">等待入座</p>
          <div class="seat-actions">
            <button
              type="button"
              class="seat-action sit-button"
              :disabled="disabled"
              :title="disabled ? '当前不可入座' : `入座席位 ${seat.seat + 1}`"
              :aria-label="`入座席位 ${seat.seat + 1}（${seat.sideLabel}）`"
              @click="requestSeat(seat)"
            >
              入座
            </button>
          </div>
        </template>

        <template v-else>
          <p class="unknown-note">席位数据未同步</p>
        </template>
      </li>
    </ol>
  </section>
</template>

<style scoped>
.variant-roster {
  --vr-bg: #06181b;
  --vr-panel: #0b2529;
  --vr-panel-2: #0e2e32;
  --vr-gold: #c9a65b;
  --vr-gold-bright: #e4c37a;
  --vr-gold-soft: #f0d9a6;
  --vr-line: rgba(201, 166, 91, 0.28);
  --vr-line-strong: rgba(201, 166, 91, 0.5);
  --vr-text: #e8f1ec;
  --vr-muted: #a6bdb6;
  --vr-teal: #4fc3b5;
  --vr-focus: #f5d98f;
  --vr-danger: #e06c62;

  box-sizing: border-box;
  border: 1px solid var(--vr-gold);
  border-radius: 0;
  padding: 10px 12px 12px;
  background: linear-gradient(180deg, #0b262a 0%, #07191c 100%);
  color: var(--vr-text);
  font-family: "Segoe UI", "Microsoft YaHei", "PingFang SC", "Noto Sans SC", sans-serif;
  font-size: 14px;
  line-height: 1.45;
}

.variant-roster *,
.variant-roster *::before,
.variant-roster *::after {
  box-sizing: border-box;
}

.roster-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  min-width: 0;
  margin-bottom: 9px;
  padding-bottom: 8px;
  border-bottom: 1px solid var(--vr-line);
}

.head-main {
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
}

.roster-title {
  margin: 0;
  color: var(--vr-gold-bright);
  font-size: 15px;
  font-weight: 700;
  letter-spacing: 0.04em;
  line-height: 1.3;
  white-space: nowrap;
}

.sandbox-tag {
  flex: 0 0 auto;
  border: 1px solid rgba(79, 195, 181, 0.6);
  border-radius: 0;
  padding: 0 5px;
  background: rgba(38, 105, 100, 0.24);
  color: #c8f2ec;
  font-size: 11px;
  font-weight: 700;
  line-height: 1.55;
  white-space: nowrap;
}

.revision-tag {
  flex: 0 0 auto;
  color: var(--vr-muted);
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}

.disabled-note {
  margin: 0 0 8px;
  border-left: 3px solid var(--vr-danger);
  padding: 4px 8px;
  background: rgba(120, 48, 44, 0.16);
  color: #f0c3bd;
  font-size: 12px;
  line-height: 1.45;
}

.conflict-panel {
  margin: 0 0 9px;
  border: 1px solid rgba(224, 108, 98, 0.62);
  border-left: 3px solid var(--vr-danger);
  border-radius: 0;
  padding: 7px 9px 8px;
  background: rgba(86, 28, 26, 0.28);
}

.conflict-head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 2px 10px;
  margin-bottom: 5px;
}

.conflict-title {
  color: #ffd4ce;
  font-size: 13px;
  font-weight: 700;
  letter-spacing: 0.02em;
}

.conflict-limit {
  color: #d9b3ad;
  font-size: 11px;
  white-space: nowrap;
}

.conflict-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 4px;
}

.conflict-row {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 4px 10px;
  min-width: 0;
  font-size: 12.5px;
  line-height: 1.45;
}

.conflict-name {
  flex: 1 1 auto;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--vr-text);
  font-weight: 600;
}

.conflict-count {
  flex: 0 0 auto;
  color: #f1d7c0;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
}

.conflict-count.is-over {
  color: #ffd0c9;
  font-weight: 700;
}

.seat-list {
  list-style: none;
  margin: 0;
  padding: 0;
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px;
  align-items: start;
}

.seat-card {
  position: relative;
  min-width: 0;
  border: 1px solid rgba(201, 166, 91, 0.22);
  border-left: 3px solid rgba(201, 166, 91, 0.3);
  border-radius: 0;
  padding: 7px 8px 8px 9px;
  background: linear-gradient(180deg, rgba(14, 46, 50, 0.94) 0%, rgba(8, 27, 30, 0.94) 100%);
}

.seat-card.is-current {
  border-color: var(--vr-gold-bright);
  border-left-color: var(--vr-gold-bright);
  background: linear-gradient(180deg, #164144 0%, #0b2b2f 100%);
  box-shadow:
    inset 0 0 0 1px rgba(228, 195, 122, 0.26),
    0 0 0 1px rgba(228, 195, 122, 0.12);
}

.seat-card.is-empty {
  border-style: dashed;
  border-left-style: solid;
  border-left-color: rgba(201, 166, 91, 0.26);
  background: rgba(6, 22, 25, 0.58);
}

.seat-card.is-unknown {
  border-left-color: var(--vr-danger);
}

.seat-meta {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 4px 6px;
  min-width: 0;
  margin-bottom: 3px;
}

.side-tag {
  flex: 0 0 auto;
  border: 1px solid currentColor;
  border-radius: 0;
  padding: 0 5px;
  font-size: 11px;
  font-weight: 700;
  line-height: 1.55;
  letter-spacing: 0.02em;
  white-space: nowrap;
}

.side-tag.is-side-0 {
  color: #f2d596;
  background: rgba(201, 166, 91, 0.14);
}

.side-tag.is-side-1 {
  color: #a9e7df;
  background: rgba(79, 195, 181, 0.12);
}

.seat-no {
  color: var(--vr-muted);
  font-size: 11px;
  font-variant-numeric: tabular-nums;
  line-height: 1.5;
  white-space: nowrap;
}

.current-tag {
  flex: 0 0 auto;
  margin-left: auto;
  border: 1px solid var(--vr-gold-bright);
  border-radius: 0;
  padding: 0 6px;
  background: var(--vr-gold-bright);
  color: #1a1304;
  font-size: 11px;
  font-weight: 700;
  line-height: 1.55;
  white-space: nowrap;
}

.player-name {
  margin: 0;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--vr-text);
  font-size: 14px;
  font-weight: 700;
  line-height: 1.4;
}

.seat-card.is-empty .player-name {
  color: #c1d2cd;
  font-weight: 600;
}

.seat-card.is-unknown .player-name {
  color: #f0c3bd;
  font-weight: 600;
}

.master-name {
  margin: 1px 0 0;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  color: var(--vr-muted);
  font-size: 12px;
  line-height: 1.45;
}

.seat-status {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 6px;
  margin-top: 5px;
  min-width: 0;
}

.status-badge {
  display: inline-flex;
  align-items: center;
  border: 1px solid rgba(201, 166, 91, 0.26);
  border-radius: 0;
  padding: 1px 6px;
  background: rgba(3, 14, 16, 0.5);
  color: var(--vr-muted);
  font-size: 12px;
  font-weight: 600;
  line-height: 1.4;
  white-space: nowrap;
}

.status-badge.is-ready {
  border-color: rgba(111, 207, 151, 0.55);
  background: rgba(52, 120, 79, 0.2);
  color: #c9f2dc;
}

.status-badge.is-not-ready {
  border-color: rgba(224, 177, 90, 0.5);
  background: rgba(120, 88, 32, 0.18);
  color: #f3dcae;
}

.status-badge.is-online {
  border-color: rgba(79, 195, 181, 0.5);
  background: rgba(38, 105, 100, 0.2);
  color: #c4f0ea;
}

.status-badge.is-offline {
  border-color: rgba(224, 108, 98, 0.55);
  background: rgba(120, 48, 44, 0.2);
  color: #f4b9b2;
}

.empty-note,
.unknown-note {
  margin: 2px 0 0;
  color: var(--vr-muted);
  font-size: 12px;
  line-height: 1.45;
}

.unknown-note {
  color: #eab5ae;
}

.seat-actions {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 7px;
}

.seat-deck {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
  margin-top: 7px;
  padding-top: 7px;
  border-top: 1px solid rgba(201, 166, 91, 0.2);
  min-width: 0;
}

.seat-action {
  appearance: none;
  -webkit-appearance: none;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 30px;
  border: 1px solid var(--vr-gold);
  border-radius: 0;
  padding: 5px 11px;
  background: #123a3d;
  color: var(--vr-gold-soft);
  font: inherit;
  font-size: 12px;
  font-weight: 700;
  line-height: 1.2;
  letter-spacing: 0.02em;
  white-space: nowrap;
  cursor: pointer;
}

.seat-action:hover:not(:disabled) {
  border-color: var(--vr-gold-bright);
  background: #1a4b4e;
  color: #fff4d8;
}

.seat-action:active:not(:disabled) {
  background: #0d2c2f;
}

.seat-action:focus-visible {
  outline: 2px solid var(--vr-focus);
  outline-offset: 2px;
}

.seat-action:disabled {
  opacity: 0.45;
  cursor: not-allowed;
}

.sit-button {
  border-color: var(--vr-gold-bright);
  background: var(--vr-gold);
  color: #171102;
}

.sit-button:hover:not(:disabled) {
  border-color: #f1d596;
  background: #e2bf76;
  color: #140e02;
}

.pick-button {
  flex: 0 0 auto;
}

@media (max-width: 680px), (orientation: portrait) and (max-width: 820px) {
  .seat-list {
    grid-template-columns: minmax(0, 1fr);
  }
}

@media (max-width: 420px) {
  .variant-roster {
    padding: 9px 9px 10px;
  }

  .conflict-row {
    align-items: flex-start;
    flex-direction: column;
    gap: 1px;
  }

  .conflict-count {
    white-space: normal;
  }
}
</style>
