<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { DeckCard } from './decks'
import SingleCardPicker, { type SingleCardPickerItem } from './SingleCardPicker.vue'

// A form control only. SingleCardPicker owns search, previews and selection.
// A restricted/empty source must never fall back to the entire catalogue.
const props = withDefaults(defineProps<{
  modelValue: string
  label: string
  hint?: string
  placeholder: string
  cards?: readonly DeckCard[]
  items?: readonly SingleCardPickerItem[]
  facets?: { id: string; subtitle?: string }[]
  allowArchiveId?: boolean
  masterOnly?: boolean
  excludeId?: string
  emptyValue?: string
  required?: boolean
  disabled?: boolean
  compact?: boolean
  clearLabel?: string
}>(), { emptyValue: '' })
const emit = defineEmits<{ 'update:modelValue': [id: string]; change: [id: string] }>()
const open = ref(false)
const title = computed(() => props.hint || '选择' + props.label)
const catalog = computed(() => {
  const cards = props.cards ?? []
  if (!props.masterOnly && !props.excludeId) return cards
  return cards.filter(c => (!props.masterOnly || c.cardType === 'master') && c.id !== props.excludeId)
})
const options = computed(() => {
  if (!props.facets) return props.items
  const byId = new Map(catalog.value.map(c => [c.id, c]))
  return props.facets.map(({ id, subtitle }) => {
    const c = byId.get(id)
    const name = c?.nameZh || id
    return { id, cardId: id, name, nameZh: name, number: c?.number || id,
      cardType: c?.cardType || '', faction: c?.faction, product: c?.product,
      effect: c?.effect, disasterLevel: c?.disasterLevel, imageUrl: c?.imageUrl,
      cardImageId: c?.id, detailCard: c, subtitle }
  })
})
const candidates = computed(() => options.value ?? catalog.value)
const selected = computed(() => candidates.value.find(c => c.id === props.modelValue))
const filled = computed(() => props.modelValue !== props.emptyValue)
const caption = computed(() => {
  const item = selected.value
  if (props.items && !item && filled.value) return '已失效，请重新选择'
  if (item && 'subtitle' in item && item.subtitle) return item.nameZh + ' · ' + item.subtitle
  return item?.nameZh || (filled.value ? props.modelValue : props.placeholder)
})
function commit(id: string) {
  if (props.disabled || !open.value || !candidates.value.some(c => c.id === id)) return
  update(id)
}
function update(id: string) {
  open.value = false
  if (props.disabled || id === props.modelValue) return
  emit('update:modelValue', id)
  emit('change', id)
}
watch(() => props.disabled, blocked => { if (blocked) open.value = false })
</script>

<template>
  <div class="card-choice-field" :class="{ compact }">
    <span v-if="!compact" class="choice-label">{{ label }}</span>
    <div class="choice-actions">
      <button class="choice-open" type="button" aria-haspopup="dialog" :aria-label="title"
        :data-choice-id="props.items && !selected ? undefined : modelValue" :title="caption" :aria-description="caption" :disabled="disabled || (!allowArchiveId && !candidates.length)" @click="open = true">
        <svg width="15" height="15" viewBox="0 0 20 20" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true"><circle cx="8" cy="8" r="6"/><path d="m13 13 5 5"/></svg>
        <span>{{ caption }}</span>
      </button>
      <button v-if="!required && filled" type="button" class="choice-clear" :disabled="disabled"
        :aria-label="clearLabel || '清除' + label" @click="update(emptyValue)">{{ clearLabel || '清除' }}</button>
    </div>
    <SingleCardPicker v-if="open" :title="title" :items="options" :cards="catalog"
      :allow-archive-id="allowArchiveId" @archive-id="allowArchiveId && open && update($event)"
      @select="commit($event.id)" @close="open = false"/>
  </div>
</template>

<style scoped>
.card-choice-field{display:grid;align-content:start;gap:5px;min-width:0;max-width:100%;text-align:left}
.choice-label{font-size:14px;color:inherit}
.choice-actions{display:flex;align-items:stretch;gap:4px;min-width:0}
.choice-actions button{display:flex;align-items:center;justify-content:center;min-height:40px;min-width:0;padding:6px 10px;background:#142735;color:#eaf3f6;border:1px solid #536b78;border-radius:5px;font:inherit;line-height:1.35;cursor:pointer}
.choice-actions .choice-open{flex:1 1 auto;gap:7px}
.choice-open svg{flex:none}
.choice-open span{overflow-wrap:anywhere;white-space:normal}
.choice-actions .choice-clear{flex:0 0 auto;color:#edcd88}
.choice-actions button:hover:not(:disabled),.choice-actions button:focus-visible{border-color:#e5c57d}
.choice-actions button:disabled{opacity:.68;cursor:default}
@media(max-width:820px),(pointer:coarse){.choice-actions button{min-height:44px;min-width:44px}}
</style>
