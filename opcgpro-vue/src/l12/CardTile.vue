<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { paintShortArt, supportsShortArt } from './shortCardArt'
import { canShowCardFace } from './game/battlefieldTargetPresentation'
import type { Card, CardStatusEffect, CardStatusIconKind } from './types'
import { isHorizontalCardType } from './cardPresentation'
import CardImage from './CardImage.vue'
import { CARD_IMAGE_PLACEHOLDER } from './cardAssets'
import RoundCardImage from './RoundCardImage.vue'
const props = defineProps<{ card: Card; selected?: boolean; compact?: boolean; handThumbnail?: boolean; short?: boolean }>()
const emit = defineEmits<{ select: []; focusCard: [card: Card] }>()
// Touch hit adjustment can snap a tap on a small legion to a nearby attachment.
// Keep the original contact point so the card and its badge remain independently usable.
let snappedTouch = false
function trackAttachment(event: PointerEvent) {
  const orb = event.currentTarget as HTMLElement
  snappedTouch = !!props.short && event.pointerType === 'touch' &&
    ![orb, orb.querySelector('b')].some(el => {
      if (!el) return false
      const box = el.getBoundingClientRect()
      return event.clientX >= box.left && event.clientX < box.right && event.clientY >= box.top && event.clientY < box.bottom
    })
}
function selectAttachment(event: MouseEvent, card: Card) {
  if (snappedTouch) {
    snappedTouch = false
    return // Bubble to the tile and the formation slot just like a direct tap.
  }
  event.stopPropagation()
  emit('focusCard', card)
}
const displayCost = computed(() => Math.max(0, props.card.playCost ?? props.card.currentCost ?? props.card.cost))
const displayTroops = computed(() => Math.max(0, props.card.troops))
const costState = computed(() => displayCost.value < props.card.cost ? 'discounted' : displayCost.value > props.card.cost ? 'increased' : '')
const isBattlefieldLegion = computed(() => props.card.cardType === 'legion' || props.card.isMasterLegion === true || props.card.cardId === 'S01-0417' && props.card.troops > 0)
const displayBaseTroops = computed(() => Math.max(0, props.card.displayBaseTroops ?? props.card.baseTroops))
const attachedGroups = computed(() => {
  const groups = new Map<string, { card: Card; count: number }>()
  for (const card of props.card.attachedCards ?? []) {
    if (!canShowCardFace(card)) continue
    const current = groups.get(card.cardId)
    if (current) current.count += 1
    else groups.set(card.cardId, { card, count: 1 })
  }
  return [...groups.values()]
})
const showFace = computed(() => canShowCardFace(props.card))
const tile = ref<HTMLButtonElement | null>(null)
const surface = ref<HTMLCanvasElement | null>(null)
const shortFace = computed(() => props.short && showFace.value && supportsShortArt(props.card))
const painted = ref(false)
function updateShortArt() {
  if (!shortFace.value || !surface.value) return
  const image = tile.value?.querySelector<HTMLImageElement>(':scope > picture img')
  painted.value = Boolean(image && paintShortArt(surface.value, image, props.card.faction === 'universal'))
}
// Do not reuse a previous identity's pixels while CardImage resolves a new face.
watch([shortFace, () => props.card.cardId, () => props.card.imageUrl], () => { painted.value = false })
watch(surface, updateShortArt, { flush: 'post' })
type StatusIndicator = { kind: CardStatusIconKind; glyph: string; label: string }
const statusGlyphs: Record<CardStatusIconKind, string> = {
  lock: '🔒',
  'power-up': '🔥',
  'power-down': '↓',
  disabled: '×',
  shield: '🛡',
  'discard-end': '🗑',
  'extra-attack': '✊',
  'conditional-attack': '☾',
}
const defaultStatusLabels: Record<CardStatusIconKind, string> = {
  lock: '无法重置',
  'power-up': '临时兵力增加',
  'power-down': '临时兵力降低',
  disabled: '当前存在无法进攻、支援或响应发动的限制',
  shield: '免死、致命保护或暂不可被进攻',
  'discard-end': '回合结束时弃置',
  'extra-attack': '获得额外进攻对象权限或下次击杀后转为活跃',
  'conditional-attack': '进攻时兵力增加',
}
const statusAliases: Record<string, CardStatusIconKind> = {
  lock: 'lock', 'cannot-reset': 'lock', 'reset-locked': 'lock',
  'power-up': 'power-up', 'troops-up': 'power-up', 'temporary-power-up': 'power-up',
  'power-down': 'power-down', 'troops-down': 'power-down', 'temporary-power-down': 'power-down',
  disabled: 'disabled', 'cannot-attack': 'disabled', 'cannot-support': 'disabled', 'cannot-respond': 'disabled', 'cannot-activate': 'disabled',
  shield: 'shield', immortal: 'shield', 'lethal-protection': 'shield', 'cannot-be-attacked': 'shield',
  'discard-end': 'discard-end', 'discard-at-turn-end': 'discard-end',
  'extra-attack': 'extra-attack', 'extra-attack-target': 'extra-attack', 'next-kill-ready': 'extra-attack',
  'conditional-attack': 'conditional-attack',
}
function normalizedStatusKind(kind: string) { return statusAliases[kind.trim().toLowerCase()] }
function statusLabel(effect: CardStatusEffect, kind: CardStatusIconKind) {
  const label = effect.label?.trim() || defaultStatusLabels[kind]
  return effect.source?.trim() ? `${label}（来源：${effect.source.trim()}）` : label
}
const statusIndicators = computed<StatusIndicator[]>(() => {
  const result: StatusIndicator[] = []
  const seen = new Set<string>()
  const append = (kind: CardStatusIconKind | undefined, label?: string) => {
    if (!kind) return
    const resolvedLabel = label?.trim() || defaultStatusLabels[kind]
    const key = `${kind}\n${resolvedLabel}`
    if (seen.has(key)) return
    seen.add(key)
    result.push({ kind, glyph: statusGlyphs[kind], label: resolvedLabel })
  }
  for (const effect of props.card.statusEffects ?? []) {
    const kind = normalizedStatusKind(effect.kind)
    append(kind, kind ? statusLabel(effect, kind) : undefined)
  }
  for (const icon of props.card.statusIcons ?? []) {
    const kind = normalizedStatusKind(icon)
    if (kind && !result.some(entry => entry.kind === kind)) append(kind)
  }
  if (result.length || props.card.statusEffects?.length || props.card.statusIcons?.length) return result

  // Compatibility for snapshots created before structured statusEffects existed.
  const positiveTroops = (props.card.timedModifiers ?? []).filter(modifier => modifier.troopsDelta > 0)
  const negativeTroops = (props.card.timedModifiers ?? []).filter(modifier => modifier.troopsDelta < 0)
  if (positiveTroops.length) append('power-up', `临时兵力增加：${positiveTroops.map(modifier => modifier.source).filter(Boolean).join('、') || '效果修正'}`)
  if (negativeTroops.length) append('power-down', `临时兵力降低：${negativeTroops.map(modifier => modifier.source).filter(Boolean).join('、') || '效果修正'}`)
  if (props.card.cannotAttack) append('disabled', '当前无法进攻')
  if (props.card.cannotSupport) append('disabled', '当前无法支援')
  // 仅限前排的免死在后排仍保留次数，以服务端当前关键词为准。
  if (props.card.activeKeywords?.includes('免死') ??
    ((props.card.immortalUses ?? 0) > 0 || (props.card.immortalUntilTurn ?? 0) > 0))
    append('shield', '当前具有免死或致命伤害保护')
  if ((props.card.canAttackBackAndMasterUntilTurn ?? 0) > 0) append('extra-attack', '当前获得额外进攻对象权限')
  return result
})
const disabledKeywords = computed(() => (props.card.statusEffects ?? [])
  .filter(effect => effect.kind.trim().toLowerCase() === 'keyword-disabled')
  .map(effect => ({
    name: effect.label?.trim() || '关键词',
    title: `${effect.label?.trim() || '关键词'}已无效${effect.source?.trim() ? `（来源：${effect.source.trim()}）` : ''}`,
  })))
const keywordRows = computed(() => {
  const entries = [
    ...(props.card.activeKeywords ?? []).map((name, index) => ({ key: `active:${index}:${name}`, name, disabled: false, title: '' })),
    ...disabledKeywords.value.map((keyword, index) => ({ key: `disabled:${index}:${keyword.name}`, name: keyword.name, disabled: true, title: keyword.title })),
  ]
  return Array.from({ length: Math.ceil(entries.length / 3) }, (_, index) => entries.slice(index * 3, index * 3 + 3))
})
const fieldNotes = computed(() => {
  if (!painted.value || !showFace.value || !isBattlefieldLegion.value) return []
  return [
    ...statusIndicators.value.map(status => ({ text: status.glyph, title: status.label })),
    ...keywordRows.value.flat().map(keyword => ({ text: keyword.name, title: keyword.title || keyword.name })),
  ]
})
</script>

<template>
  <button ref="tile" class="card-tile" :data-card-instance-id="card.instanceId" :class="[{ 'short-card': short && (!showFace || painted), selected, tapped: showFace && card.tapped, compact, 'horizontal-card': showFace && isHorizontalCardType(card.cardType), 'has-status-effects': showFace && statusIndicators.length }, showFace ? `type-${card.cardType}` : 'type-covered']" @click="$emit('select')">
    <CardImage v-if="showFace" :card-id="card.cardId" :legacy-url="card.imageUrl" :alt="card.name" :intent="handThumbnail ? 'thumb' : 'board'" eager @load="updateShortArt" @fallback="painted = false" />
    <img v-else class="covered-card-back" :src="CARD_IMAGE_PLACEHOLDER" alt="盖伏卡牌" loading="lazy" decoding="async" />
    <canvas v-if="shortFace" v-show="painted" ref="surface" width="252" height="288" class="short-art" aria-hidden="true" />
    <span v-if="showFace && card.hasPrintedCost !== false" class="card-cost" :class="costState" :title="displayCost === card.cost ? `印刷费用 ${card.cost}` : `当前费用 ${displayCost}；印刷费用 ${card.cost}`">{{ displayCost }}</span>
    <span v-if="fieldNotes.length" class="short-field-info effects" :aria-label="fieldNotes.map(note => note.title).join('、')">
      {{ fieldNotes[0]?.text }}<template v-if="fieldNotes.length > 1">+{{ fieldNotes.length - 1 }}</template>
    </span>
    <span v-if="showFace && statusIndicators.length" class="card-status-icons" data-ui-contract="status-icons-wrap-down" aria-label="当前结构化状态">
      <i v-for="status in statusIndicators" :key="`${status.kind}:${status.label}`" class="card-status-icon" :class="`status-${status.kind}`"
        role="img" :aria-label="status.label" :title="status.label">{{ status.glyph }}</i>
    </span>
    <span v-if="showFace && keywordRows.length" class="card-keyword-stack" data-ui-contract="keywords-three-per-row-upward" aria-label="当前关键词状态">
      <span v-for="(row, rowIndex) in keywordRows" :key="`keyword-row:${rowIndex}`" class="card-keyword-row">
        <b v-for="keyword in row" :key="keyword.key" class="card-keyword" :class="{ 'disabled-keyword': keyword.disabled }"
          :data-ui-contract="keyword.disabled ? 'disabled-keyword-red-x' : undefined" :aria-label="keyword.title || undefined" :title="keyword.title || undefined">
          <template v-if="keyword.disabled"><span>{{ keyword.name }}</span><i aria-hidden="true">×</i></template>
          <template v-else>{{ keyword.name }}</template>
        </b>
      </span>
    </span>
    <span v-if="showFace" class="card-name" :class="{ 'long-name': card.name.length > 6 }">{{ card.name }}</span>
    <span v-if="showFace && isBattlefieldLegion" class="card-power"
      :class="{ boosted: displayTroops > displayBaseTroops, weakened: displayTroops < displayBaseTroops }"
      :title="displayTroops === displayBaseTroops ? `当前兵力 ${displayTroops}` : `当前兵力 ${displayTroops}；比较基准 ${displayBaseTroops}`">{{ displayTroops }}</span>
    <span v-if="showFace && card.disasterLevel" :class="painted ? 'short-rank' : 'card-disaster'" :aria-label="`天灾等级 ${card.disasterLevel}`">
      <span v-if="painted" class="short-stars" aria-hidden="true">{{ '✦'.repeat(Math.max(0, Math.min(5, card.disasterLevel))) }}</span>
      <span :class="{ 'short-level': painted }">{{ card.disasterLevel }}</span>
    </span>
    <slot v-if="$slots.attachments && showFace" name="attachments" :card="card" />
    <span v-else-if="showFace && attachedGroups.length" class="attached-card-orbs" aria-label="叠放卡牌">
      <span v-for="group in attachedGroups" :key="group.card.cardId" class="attached-card-orb" role="button" tabindex="0"
        :data-attached-card-instance-ids="(card.attachedCards ?? []).filter(item => canShowCardFace(item) && item.cardId === group.card.cardId).map(item => item.instanceId).join(' ')"
        :aria-label="`${group.card.name}${group.count > 1 ? ` ×${group.count}` : ''}`"
        :title="`${group.card.name}${group.count > 1 ? ` ×${group.count}` : ''}`"
        @mouseenter.stop="!snappedTouch && emit('focusCard', group.card)" @focus.stop="!snappedTouch && emit('focusCard', group.card)"
        @pointerdown="trackAttachment" @pointercancel="snappedTouch = false"
        @click="selectAttachment($event, group.card)" @keyup.enter.stop="$emit('focusCard', group.card)">
        <RoundCardImage :card-id="group.card.cardId" :legacy-url="group.card.imageUrl" />
        <b v-if="group.count > 1">{{ group.count }}</b>
      </span>
    </span>
  </button>
</template>

<style scoped>
.card-tile{container-type:inline-size;--l12-card-edge:clamp(1px,2.4cqw,4px);--l12-card-stat-font:clamp(8px,11cqw,18px);--l12-card-stat-line:clamp(8px,16cqw,24px);--l12-card-stat-pad-x:clamp(1px,3cqw,5px);--l12-card-stat-pad-y:clamp(0px,1.2cqw,2px);--l12-card-status-edge:3px;--l12-card-status-top:50px;--l12-card-status-size:19.5px;--l12-card-status-gap:2px;--l12-card-status-font:max(12px,var(--l12-board-micro,9px));--l12-card-keyword-bottom:40px;--l12-card-keyword-gap:4px;--l12-card-keyword-pad:4px;--l12-card-keyword-font:clamp(10px,var(--l12-board-micro,9px),11.25px);--l12-card-attached-size:22px;--l12-card-attached-bottom:27px}
.card-cost,.card-power,.card-disaster{padding:var(--l12-card-stat-pad-y) var(--l12-card-stat-pad-x)!important;font-size:var(--l12-card-stat-font)!important;line-height:var(--l12-card-stat-line)!important}
.card-cost{left:var(--l12-card-edge)!important;top:var(--l12-card-edge)!important}.card-disaster{right:var(--l12-card-edge)!important;top:var(--l12-card-edge)!important}.card-power{bottom:var(--l12-card-edge)!important}
.covered-card-back{position:absolute;inset:0;width:100%;height:100%;object-fit:cover;object-position:center center}
.card-status-icons{position:absolute;z-index:9;left:3px;right:3px;top:25px;display:flex;height:17px;align-items:center;gap:2px;pointer-events:auto}.card-status-icon{display:grid;width:15px;min-width:11px;height:15px;flex:0 1 15px;place-items:center;overflow:hidden;border:1px solid rgba(255,255,255,.82);border-radius:2px;background:rgba(8,11,12,.94);box-shadow:0 1px 4px rgba(0,0,0,.78);color:#fff;font-family:"Segoe UI Symbol","Microsoft YaHei",sans-serif;font-size:var(--l12-board-micro,9px);font-style:normal;font-weight:900;line-height:1}.card-status-icon.status-power-up{border-color:#ef9a48;color:#ffbd70}.card-status-icon.status-power-down{border-color:#749fcc;color:#a9d3ff}.card-status-icon.status-disabled{border-color:#da6269;color:#ff8d93}.card-status-icon.status-shield{border-color:#75c79c;color:#a4e7bd}.card-status-icon.status-discard-end{border-color:#a184bd;color:#d9b9ee}.card-status-icon.status-extra-attack{border-color:#e1b759;color:#ffe094}.card-keyword-stack{position:absolute;z-index:8;left:3px;top:25px;display:flex;max-width:calc(100% - 6px);flex-direction:column;align-items:flex-start;gap:2px;pointer-events:none}.card-tile.has-status-effects .card-keyword-stack{top:45px}.card-keyword{display:block;max-width:100%;padding:2px 5px;overflow:hidden;border:1px solid rgba(255,255,255,.86);border-radius:2px;background:rgba(17,24,24,.94);box-shadow:0 1px 4px rgba(0,0,0,.72);color:#fff;font-family:"Microsoft YaHei",sans-serif;font-size:var(--l12-board-meta,11px);font-weight:900;line-height:1.15;text-overflow:ellipsis;white-space:nowrap}.card-tile.compact .card-status-icons{top:21px;height:15px}.card-tile.compact .card-status-icon{height:13px;font-size:var(--l12-board-micro,9px)}.card-tile.compact .card-keyword-stack{top:21px;gap:1px}.card-tile.compact.has-status-effects .card-keyword-stack{top:38px}.card-tile.compact .card-keyword{padding:1px 3px;font-size:var(--l12-board-micro,9px)}
.card-cost.discounted{background:#174b31!important;color:#fff!important;border-color:#50b47d!important}.card-cost.increased{background:#651d28!important;color:#fff!important;border-color:#c85a67!important}
.card-status-icon.status-conditional-attack{border-color:#abb3ec;color:#d5d9ff}
.disabled-keyword{position:relative;border-color:#a6323a;background:rgba(38,12,15,.95);color:#c6b8b8}.disabled-keyword span{opacity:.72}.disabled-keyword i{position:absolute;inset:50% auto auto 50%;color:#ff4b58;font-size:max(22px,var(--l12-board-copy,13px));font-style:normal;font-weight:1000;line-height:1;text-shadow:0 0 5px #250005;transform:translate(-50%,-52%)}
.attached-card-orbs{position:absolute;z-index:9;right:var(--l12-card-status-edge);bottom:var(--l12-card-attached-bottom);display:flex;max-width:calc(100% - var(--l12-card-status-edge) - var(--l12-card-status-edge));flex-direction:row-reverse;align-items:center;gap:var(--l12-card-status-gap);pointer-events:auto}.attached-card-orb{position:relative;display:grid;width:var(--l12-card-attached-size);height:var(--l12-card-attached-size);min-width:var(--l12-card-attached-size);place-items:center;padding:0;overflow:visible;border:1px solid #d8d2bd;border-radius:50%;background:#090b0c;box-shadow:0 2px 7px #000;cursor:pointer}.attached-card-orb :deep(.l12-round-card-image){position:static!important;inset:auto!important;width:100%!important;height:100%!important;border-radius:50%;background:#090b0c;transform:scale(1.08)}.attached-card-orb b{position:absolute;z-index:2;left:50%;top:calc(0px - var(--l12-card-status-gap) - var(--l12-card-status-gap) - var(--l12-card-status-gap));display:grid;min-width:var(--l12-card-status-size);height:var(--l12-card-status-size);place-items:center;padding:0 var(--l12-card-status-gap);border:1px solid #f0e7c8;border-radius:50%;background:#111;color:#fff;font-size:var(--l12-card-status-font);line-height:1;transform:translateX(-50%)}.attached-card-orb:hover,.attached-card-orb:focus-visible{border-color:#72d9df;box-shadow:0 0 9px rgba(112,217,223,.8);outline:none}
.attached-card-orb{border-color:#f0f2ef;box-shadow:0 0 0 2px rgba(194,199,196,.72),0 2px 7px #000}
.card-status-icons{left:var(--l12-card-status-edge);right:auto;top:var(--l12-card-status-top);width:calc(100% - var(--l12-card-status-edge) - var(--l12-card-status-edge));height:auto;max-height:none;flex-flow:row wrap;align-content:flex-start;align-items:flex-start;gap:var(--l12-card-status-gap)}.card-status-icon{box-sizing:border-box;width:var(--l12-card-status-size);min-width:var(--l12-card-status-size);height:var(--l12-card-status-size);flex:0 0 var(--l12-card-status-size);font-size:var(--l12-card-status-font)}
.card-keyword-stack,.card-tile.has-status-effects .card-keyword-stack{left:50%;top:auto;bottom:var(--l12-card-keyword-bottom);display:flex;width:calc(100% - var(--l12-card-status-edge) - var(--l12-card-status-edge));max-width:calc(100% - var(--l12-card-status-edge) - var(--l12-card-status-edge));flex-direction:column-reverse;align-items:stretch;gap:var(--l12-card-keyword-gap);transform:translateX(-50%)}.card-keyword-row{display:flex;width:100%;min-width:0;align-items:center;justify-content:center;gap:var(--l12-card-status-gap)}.card-keyword-row>.card-keyword{box-sizing:border-box;min-width:0;max-width:calc((100% - var(--l12-card-status-gap) - var(--l12-card-status-gap))/3);padding:var(--l12-card-keyword-pad);font-size:var(--l12-card-keyword-font);text-align:center}
.card-tile.compact{--l12-card-status-top:34px;--l12-card-status-size:17px;--l12-card-keyword-bottom:34px;--l12-card-keyword-gap:2px;--l12-card-keyword-pad:2px;--l12-card-keyword-font:var(--l12-board-micro,9px)}.card-tile.compact .card-status-icons{height:auto}.card-tile.compact .card-keyword-stack,.card-tile.compact.has-status-effects .card-keyword-stack{top:auto}.card-tile.compact .card-keyword-row>.card-keyword{max-width:calc((100% - var(--l12-card-status-gap) - var(--l12-card-status-gap))/3)}
</style>
