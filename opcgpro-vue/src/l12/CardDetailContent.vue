<script setup lang="ts">
import { computed } from 'vue'
import { useCardText } from './i18n/useCardText'
import { cardTypeLabel, isHorizontalCardType } from './cardPresentation'
import type { DeckCard } from './decks'
import { factionLabel, isOfficialFaction } from './factionPresentation'
import CardImage from './CardImage.vue'

type DetailCard = DeckCard & { galleryStandalone?: boolean; artist?: string }

const props = withDefaults(defineProps<{
  card: DetailCard
  layout?: 'panel' | 'modal'
  showCatalogOnly?: boolean
  titleId?: string
  focusableCopy?: boolean
  battleCost?: { play: number; printed: number }
}>(), {
  layout: 'panel',
  showCatalogOnly: true,
})

const { offered, preferred, loading, failed, changeLanguage, copy, label } = useCardText(() => props.card)
const standalone = computed(() => props.card.galleryStandalone === true)
const traits = computed(() => {
  const values = (props.card.traits ?? []).map(value => {
    const trimmed = value.trim()
    return isOfficialFaction(trimmed) ? factionLabel(trimmed) : trimmed
  }).filter(Boolean)
  const faction = factionLabel(props.card.faction)
  const needsCollaboration = standalone.value || Boolean(props.card.collaboration?.trim()) || values.includes('联动')
  return [...new Set([faction, needsCollaboration ? '联动' : '', ...values].filter(Boolean))]
})
const tags = computed(() => {
  const values = [...traits.value]
  if (!standalone.value || props.card.cardType !== 'gallery-card') values.push(cardTypeLabel(props.card.cardType, props.card.isCounterTactic))
  if (props.card.profession) values.push(props.card.profession)
  if (props.card.rarity) values.push(props.card.rarity)
  return [...new Set(values.filter(Boolean))]
})
const products = computed(() => props.card.products ?? [])

function hasCostDimension(card: DeckCard) {
  return (standalone.value || card.cardType !== 'master') && card.cost !== undefined
}
</script>

<template>
  <div :class="[layout === 'modal' ? 'archive-modal-image' : 'archive-detail-image', { horizontal: isHorizontalCardType(card.cardType) }]">
    <CardImage :card-id="card.id" :legacy-url="card.imageUrl" :alt="card.nameZh" intent="detail" eager/>
    <slot name="image-overlay"/>
  </div>
  <div class="card-detail-copy" :tabindex="focusableCopy ? 0 : undefined" :class="{ 'archive-modal-detail': layout === 'modal' }"
    :data-card-detail-context="showCatalogOnly ? 'catalog' : 'builder'" :data-card-detail-layout="layout">
    <p class="archive-number">
      {{ card.number }}<template v-if="showCatalogOnly && card.product"> · {{ card.product }}</template>
    </p>
    <h2 :id="titleId" :lang="copy?.lang">{{ copy?.title ?? card.nameZh }}</h2>
    <div class="archive-tags">
      <span v-for="tag in tags" :key="tag">{{ label(tag) }}</span>
    </div>
    <p v-if="card.artist" class="archive-artist" data-gallery-artist><b>画师</b><span>{{ card.artist }}</span></p>
    <p v-if="card.collaboration" class="archive-artist" data-gallery-collaboration><b>联动</b><span>{{ card.collaboration }}</span></p>
    <dl v-if="!standalone || [card.cost, card.troops, card.hp, card.disasterLevel, card.trialValue, card.deckLimit].some(value => value !== undefined)">
      <template v-if="battleCost">
        <dt>{{ label('打出费用') }}</dt><dd class="play-cost">{{ battleCost.play }}</dd>
        <dt>{{ label('卡面费用') }}</dt><dd>{{ battleCost.printed }}</dd>
      </template>
      <template v-else-if="hasCostDimension(card)"><dt>{{ label('费用') }}</dt><dd>{{ card.cost }}</dd></template>
      <template v-if="card.troops !== undefined"><dt>{{ label('兵力') }}</dt><dd>{{ card.troops }}</dd></template>
      <template v-if="card.hp !== undefined"><dt>{{ label('血量') }}</dt><dd>{{ card.hp }}</dd></template>
      <template v-if="card.disasterLevel !== undefined"><dt>{{ label('天灾等级') }}</dt><dd>{{ card.disasterLevel }}</dd></template>
      <template v-if="card.trialValue !== undefined"><template v-if="copy"><dt>{{ label('试炼值') }}</dt></template><template v-else><dt>试炼值</dt></template><dd>{{ card.trialValue }}</dd></template>
      <template v-if="standalone && card.deckLimit !== undefined"><dt>{{ label('同名卡上限') }}</dt><dd>{{ card.deckLimit }}</dd></template>
    </dl>
    <section class="archive-effect" :data-gallery-card-effect="standalone ? '' : undefined">
      <select v-if="offered" class="card-text-language" aria-label="卡牌语言 / Card language / カード言語"
        :value="preferred" :aria-busy="loading" @change="changeLanguage" @click.stop @pointerdown.stop>
        <option value="zh">中文</option><option value="en">English</option><option value="ja">日本語</option>
      </select>
      <template v-if="copy">
        <b>{{ copy.lang === 'ja' ? '効果' : 'Effect' }}</b>
        <p class="l12-effect-body" :lang="copy.lang">{{ copy.effect }}</p>
        <small v-if="card.id === 'S01-DS03'">{{ copy.lang === 'ja' ? '公式訂正' : 'Errata' }} · FAQ 25</small>
      </template>
      <template v-else>
        <b>效果</b>
        <small v-if="offered && failed" role="status">译文加载失败，请重新选择语言</small>
        <small v-else-if="offered && !loading && preferred !== 'zh'" role="status">{{ preferred === 'ja' ? '原文を表示中' : 'Showing original text' }}</small>
        <p class="l12-effect-body">{{ card.effect || '无效果文字' }}</p>
      </template>
    </section>
    <template v-if="showCatalogOnly">
      <section v-if="products.length" class="archive-decks"><b>收录产品</b><p v-for="(name, index) in products" :key="`${index}:${name}`">{{ name }}</p></section>
      <slot name="catalog-extra"/>
    </template>
  </div>
</template>

<style scoped>
.card-text-language{float:inline-end;max-width:100%;min-height:30px;margin:0 0 4px 4px;border:1px solid #b497607d;border-radius:4px;background:#122333;color:#ffe1a5;font:inherit;font-size:13px;cursor:pointer}
.card-text-language:focus-visible{outline:2px solid #ffe1a5}
.card-text-language ~ .l12-effect-body{clear:both}
.card-detail-copy :is(h2[lang],p[lang]),.card-detail-copy:has(p[lang]) :is(dt,.archive-tags span){overflow-wrap:anywhere;white-space:normal}
.card-detail-copy .l12-effect-body[lang]{white-space:pre-line}

/* 同一图鉴详情复用于窄侧栏时，横卡的固定理想宽度不能超过宿主容器。 */
.archive-detail-image,.archive-modal-image{box-sizing:border-box;max-width:100%;min-width:0;overflow:hidden}
.archive-artist{display:flex;align-items:baseline;gap:8px;margin:10px 0;color:#cbd3d4}.archive-artist b{color:#54c7cf}.archive-artist span{overflow-wrap:anywhere}
</style>
