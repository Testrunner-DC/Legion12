<script setup lang="ts">
import type { DeckCard } from '@/l12/decks'
import type { ArticleSeasonBlock } from './articleBlocks'
import RulesCardSummary from './RulesCardSummary.vue'

defineProps<{ block: ArticleSeasonBlock; cards?: readonly DeckCard[] }>()
</script>

<template>
  <section class="article-season-summary" data-ui-contract="article-season-summary"
    :aria-label="block.seasonName + (block.type === 'seasonDisasters' ? ' · 赛季天灾' : ' · 赛季禁限')">
    <header class="article-season-source">
      <strong>{{ block.seasonName }}</strong>
      <span v-if="block.seasonId">{{ block.seasonId }}</span>
      <span>版本 r{{ block.revision }}</span>
      <span>{{ block.sourceSlot === 'next' ? '截取时为下赛季草稿' : '截取时为当前赛季' }}</span>
    </header>
    <RulesCardSummary v-if="block.type === 'seasonDisasters'" :cards="cards"
      :disaster-card-ids="block.disasterCardIds" disaster-title="赛季天灾" :show-restrictions="false"/>
    <RulesCardSummary v-else :cards="cards" :card-restrictions="block.cardRestrictions"
      restriction-title="赛季禁限" :show-disasters="false"/>
  </section>
</template>

<style scoped>
.article-season-summary {
  display: grid;
  min-width: 0;
  gap: 14px;
  margin-block: 1em;
  padding: clamp(10px, 2vw, 18px);
  border: 1px solid var(--l12-ui-line, #3b4a55);
  background: var(--l12-ui-panel, #101b25);
  color: var(--l12-ui-text, #eef1ed);
  font-family: var(--l12-ui-font, 'Microsoft YaHei', '微软雅黑', sans-serif);
  line-height: 1.5;
  overflow-wrap: anywhere;
}
.article-season-source {
  display: flex;
  flex-wrap: wrap;
  align-items: baseline;
  gap: 4px 12px;
  color: var(--l12-ui-text-soft, #b5c0c4);
  font-size: 13px;
}
.article-season-source strong { color: var(--l12-ui-text, #eef1ed); font-size: 16px; }
</style>
