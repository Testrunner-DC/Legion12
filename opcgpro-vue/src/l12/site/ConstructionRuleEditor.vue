<script setup lang="ts">
import CardImage from '@/l12/CardImage.vue'
import { computed, ref, watch } from 'vue'
import SingleCardPicker, { type SingleCardPickerItem } from '@/l12/SingleCardPicker.vue'
import RulesCardSummary from './RulesCardSummary.vue'
import type { DeckCard } from '@/l12/decks'
import type { OperationsCardRestriction } from '@/l12/platform'

const props = withDefaults(defineProps<{ cards: DeckCard[]; modelValue: OperationsCardRestriction[]; allowMasterRules?: boolean }>(), { allowMasterRules: true })
const emit = defineEmits<{ 'update:modelValue': [value: OperationsCardRestriction[]] }>()
const selectedCardId = ref('')
const pickerOpen = ref(false)
const scope = ref<'general'|'specific'>('general')
const selectedMasters = ref<string[]>([])
const exceptions = ref<string[]>([])
const search = ref('')
const expanded = ref(false)
const editing = ref(false)
const builder = ref<HTMLElement>()
const reasonEdited = ref(false)
const maxCopies = ref(3)
const reason = ref('')
const byId = computed(() => new Map(props.cards.map(card => [card.id, card])))
const masters = computed(() => props.cards.filter(card => card.cardType === 'master' && card.id !== 'S01-02M2'))
const pickerItems = computed<SingleCardPickerItem[]>(() => props.cards
  .filter(card => !['destruction', 'disaster'].includes(card.cardType))
  .map(card => ({ id: card.id, cardId: card.id, number: card.number, name: card.nameZh, nameZh: card.nameZh,
    cardType: card.cardType, faction: card.faction, product: card.product, cost: card.cost,
    disasterLevel: card.disasterLevel, effect: card.effect, imageUrl: card.imageUrl, cardImageId: card.id,
    detailCard: card })))
const selected = computed({
  get: () => scope.value === 'general' ? exceptions.value : selectedMasters.value,
  set: ids => { if (scope.value === 'general') exceptions.value = ids; else selectedMasters.value = ids },
})
const visibleMasters = computed(() => {
  const key = search.value.trim().toLowerCase()
  return masters.value.filter(card => !key || [card.id, card.number, card.nameZh, card.faction].join(' ').toLowerCase().includes(key))
})
const related = computed(() => props.modelValue.filter(rule => rule.cardId === selectedCardId.value))
const existing = (id: string) => related.value.find(rule => (rule.masterId || '') === id)
const targets = computed(() => scope.value === 'specific' ? selectedMasters.value : [''])
const ready = computed(() => !!selectedCardId.value && targets.value.length > 0)
const nameOf = (id: string) => byId.value.get(id)?.nameZh || id
function reset() {
  selectedCardId.value = ''
  selectedMasters.value = []
  exceptions.value = []
  scope.value = 'general'
  maxCopies.value = 3
  search.value = reason.value = ''
  expanded.value = editing.value = reasonEdited.value = false
}
watch(() => props.modelValue, () => {
  pickerOpen.value = false
  reset()
})
function loadRule(rule?: OperationsCardRestriction) {
  reason.value = rule?.reason || ''
  reasonEdited.value = false
  maxCopies.value = rule?.maxCopies ?? 3
}
function choose(card: SingleCardPickerItem) {
  if (selectedCardId.value && selectedCardId.value !== card.cardId) reset()
  selectedCardId.value = card.cardId
  pickerOpen.value = false
  const general = existing('')
  if (general) {
    exceptions.value = [...(general.excludedMasterIds || [])]
    if (scope.value === 'general') loadRule(general)
  }
}
function setScope(value: 'general'|'specific') {
  if (scope.value === value) return
  scope.value = value
  search.value = ''
  expanded.value = true
  loadRule(value === 'general' ? existing('') : undefined)
}
function edit(rule: OperationsCardRestriction) {
  reset()
  selectedCardId.value = rule.cardId
  exceptions.value = [...(existing('')?.excludedMasterIds || [])]
  if (rule.masterId) {
    scope.value = 'specific'
    selectedMasters.value = [rule.masterId]
  }
  loadRule(rule)
  editing.value = true
  expanded.value = !rule.masterId
  builder.value?.scrollIntoView?.({ block: 'nearest' })
}
function save() {
  if (!ready.value) return
  const changes = targets.value.map(masterId => {
    const prior = existing(masterId)
    const next: OperationsCardRestriction = {
      cardId: selectedCardId.value, maxCopies: maxCopies.value, masterId: masterId || undefined,
      reason: !reasonEdited.value && scope.value === 'specific' && !editing.value
        ? prior?.reason : reason.value.trim() || undefined,
    }
    if (!masterId && exceptions.value.length) next.excludedMasterIds = [...new Set(exceptions.value)].sort()
    return next
  })
  const next = [...props.modelValue]
  for (const change of changes) {
    const index = next.findIndex(item => item.cardId === change.cardId && (item.masterId || '') === (change.masterId || ''))
    if (index < 0) next.push(change)
    else next[index] = change
  }
  emit('update:modelValue', next)
  reset()
}
function remove(rule: OperationsCardRestriction) {
  emit('update:modelValue', props.modelValue.filter(item => !(item.cardId === rule.cardId && (item.masterId ?? '') === (rule.masterId ?? ''))))
  if (rule.cardId === selectedCardId.value) reset()
}
</script>

<template>
  <div class="rule-editor">
    <div ref="builder" class="rule-builder">
      <div class="rule-fields">
        <label>已选卡牌<button class="single-card-trigger" type="button" :disabled="editing" @click="pickerOpen = true">{{ selectedCardId ? nameOf(selectedCardId) + ' · ' + selectedCardId : '打开单卡卡查选择' }}</button></label>
        <label>构筑上限<select v-model.number="maxCopies"><option v-for="value in [0,1,2,3]" :key="value" :value="value">{{ value === 0 ? '禁用' : '限 ' + value + ' 张' }}</option></select></label>
        <label>说明<input v-model="reason" maxlength="500" :placeholder="scope === 'specific' && !editing ? '不填保留各自原说明' : '可选'" @input="reasonEdited = true"/></label>
      </div>
      <div v-if="allowMasterRules" class="scope-line">
        <template v-if="!editing">
          <button type="button" :aria-pressed="scope === 'general'" @click="setScope('general')">所有主宰</button>
          <button type="button" :aria-pressed="scope === 'specific'" @click="setScope('specific')">指定主宰</button>
        </template>
        <b v-else>{{ scope === 'specific' ? '编辑专属规则' : '编辑通用规则' }}</b>
        <button v-if="!editing || scope === 'general'" type="button" :aria-expanded="expanded" @click="expanded = !expanded">
          {{ scope === 'general' ? '例外主宰' : '适用主宰' }}（{{ selected.length }}）{{ expanded ? '收起' : '选择' }}
        </button>
        <span v-if="selected.length">{{ selected.map(nameOf).join('、') }}</span>
      </div>
      <div v-if="allowMasterRules && expanded" class="master-options">
        <p>{{ scope === 'general' ? '勾选的主宰免除本卡通用限制，已有专属规则仍生效。' : '已勾选的主宰将统一使用本次上限，未勾选的已有规则保持不变。' }}</p>
        <div class="scope-line">
          <input v-model="search" aria-label="筛选主宰" type="search" placeholder="按名称或编号搜索主宰"/>
          <button type="button" @click="selected = []" :disabled="!selected.length">清空勾选</button>
        </div>
        <div class="master-grid">
          <label v-for="master in visibleMasters" :key="master.id" :class="{chosen:selected.includes(master.id)}">
            <input v-model="selected" type="checkbox" :value="master.id" :aria-label="master.nameZh"/>
            <CardImage :card-id="master.id" :legacy-url="master.imageUrl" :alt="master.nameZh" intent="thumb" fit="contain"/>
            <span>{{ master.nameZh }}<small v-if="existing(master.id)">专属 · {{ existing(master.id)!.maxCopies ? '限 ' + existing(master.id)!.maxCopies + ' 张' : '禁用' }}</small></span>
          </label>
          <p v-if="!visibleMasters.length">没有匹配的主宰</p>
        </div>
      </div>
      <div class="scope-line actions">
        <button v-if="selectedCardId || editing" type="button" @click="reset">取消编辑</button>
        <button type="button" :disabled="!ready" @click="save">{{ editing ? '更新此项规则' : '添加 / 更新规则' }}</button>
      </div>
    </div>
    <SingleCardPicker v-if="pickerOpen" title="选择要设置构筑规则的卡牌" :items="pickerItems" @select="choose" @close="pickerOpen = false"/>
    <RulesCardSummary :cards="cards" :card-restrictions="modelValue" :show-disasters="false">
      <template #restriction-actions="{ rule }">
        <div class="scope-line">
          <button type="button" @click="edit(rule)">编辑</button>
          <button type="button" @click="remove(rule)">删除此项规则</button>
        </div>
      </template>
    </RulesCardSummary>
  </div>
</template>

<style scoped>
.rule-editor,.rule-builder,.master-options{display:grid;gap:10px;min-width:0;grid-template-columns:minmax(0,1fr)}
.rule-editor{container-type:inline-size}
.rule-fields{display:grid;grid-template-columns:minmax(0,1fr) 112px minmax(0,1fr);gap:10px;align-items:end}
.rule-fields label{display:grid;gap:5px;min-width:0}
.rule-editor .scope-line{display:flex;align-items:center;gap:6px;flex-wrap:wrap;overflow-wrap:anywhere;min-width:0}
.scope-line input{flex:1;min-width:110px}
.rule-editor button,.rule-fields select,.rule-fields input,.scope-line input{box-sizing:border-box;min-width:0;min-height:44px;max-width:100%;border:1px solid var(--l12-ui-line-strong,#46545d);background:var(--l12-ui-control,#070d12);color:var(--l12-ui-text,#eef1ed);font:inherit;padding:7px;white-space:normal;overflow-wrap:anywhere}
.rule-editor button:disabled{opacity:.6}.rule-editor button[aria-pressed=true],.master-grid label.chosen{border-color:#c8a95d;color:#edd895;background:#282516}
.master-options p{margin:0;font-size:14px;color:#bdcbd3}
.master-grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,168px),1fr));gap:6px;max-height:270px;overflow:auto}
.rule-editor .master-grid label{display:flex;align-items:center;flex-direction:row;gap:8px;min-width:0;border:1px solid #3b4a55;padding:6px;overflow-wrap:anywhere;cursor:pointer}
.rule-editor .master-grid input{flex:none;width:18px;height:18px;min-height:0;padding:0}
.master-grid .l12-card-image{width:32px;flex:none;aspect-ratio:5/7}
.master-grid small{display:block;color:#e5c37a}
.actions{justify-content:flex-end}
@container (max-width:560px){.rule-fields{grid-template-columns:minmax(0,1fr)}}
</style>
