<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import type { GameState, Prompt } from '../types'
import { sideOf } from '../variantAccess'
import DraftFace from './DisasterDraftFace.vue'
import { draftChoice, draftHistory, effectLines } from './disasterDraft'

const props = defineProps<{
  game: GameState
  viewer: number
  prompt: Prompt | null
  kind: string
  selected: string[]
  busy: boolean
  ready: boolean
  readOnly?: boolean
}>()
const emit = defineEmits<{ toggle: [id: string]; confirm: []; minimize: [] }>()
function clearTouch() { start = undefined }
const stage = ref<HTMLElement>()
const grid = ref<HTMLElement>()
const page = ref(0)
const cols = ref(5)
const rows = ref(3)
const review = ref<number | null>(null)
const ban = computed(() => props.kind === 'disaster-ban')
const pick = computed(() => props.kind === 'disaster-pick')
const reveal = computed(() => props.kind === 'disaster-reveal')
const waiting = computed(() => !props.prompt || props.readOnly || props.viewer !== props.prompt.playerIndex)
const need = computed(() => props.prompt?.maxChoose ?? 0)
const first = computed(() => sideOf(props.game, props.game.firstPlayer) === sideOf(props.game, props.viewer))
const history = computed(() => draftHistory(props.game, props.viewer, props.prompt, props.kind))
const current = computed(() => history.value.find(entry => entry.current))
const reviewed = computed(() => review.value == null ? undefined : history.value[review.value]?.card)
const choices = computed(() => {
  const prompt = props.prompt
  if (!prompt || waiting.value || reveal.value) return []
  return prompt.validChoices.map(id => draftChoice(prompt, id))
})
const selectedCard = computed(() => choices.value.find(card => card.id === props.selected.at(-1)))
const focus = ref<string>()
const focused = computed(() => choices.value.find(card => card.id === focus.value) ?? selectedCard.value)
const compare = computed(() => Boolean(reviewed.value && pick.value && focused.value))
const card = computed(() => reviewed.value ?? (reveal.value ? current.value?.card : focused.value)
  ?? (waiting.value ? history.value.filter(entry => entry.card).at(-1)?.card : undefined))
const title = computed(() => waiting.value
  ? '等待' + (reveal.value ? '对方确认' : current.value?.label ?? '选择')
  : reveal.value ? '随机公开天灾' : ban.value ? '禁用 ' + need.value + ' 张天灾'
  : '天灾 ' + choices.value.length + ' 选 ' + need.value)
const action = computed(() => {
  if (reviewed.value) return waiting.value || reveal.value ? '返回' : '返回当前选择'
  if (reveal.value) return '确认'
  const verb = ban.value ? '禁用' : '选用'
  if (need.value > 1) return '确认选用 ' + props.selected.length + ' / ' + need.value
  return selectedCard.value ? verb + selectedCard.value.name : '确认' + verb
})

const capacity = computed(() => cols.value * rows.value)
const pages = computed(() => Math.max(1, Math.ceil(choices.value.length / capacity.value)))
const shown = computed(() => choices.value.slice(page.value * capacity.value, (page.value + 1) * capacity.value))
const away = computed(() => selectedCard.value && !shown.value.includes(selectedCard.value))
function locate() {
  if (selectedCard.value) page.value = Math.floor(choices.value.indexOf(selectedCard.value) / capacity.value)
}
function changePage(next: number) {
  page.value = Math.max(0, Math.min(pages.value - 1, next))
}

// offset dimensions use the logical battlefield axes even after a portrait rotation.
function measure() {
  if (!grid.value?.clientWidth || !stage.value) return
  const compact = stage.value.clientHeight <= 580 || stage.value.clientWidth <= 960
  const previous = page.value * capacity.value
  const columns = Math.max(3, Math.min(compact ? 8 : 5, Math.floor(grid.value.clientWidth / (compact ? 78 : 158))))
  cols.value = ban.value ? columns : Math.max(1, Math.min(choices.value.length, columns))
  rows.value = ban.value ? Math.max(1, Math.min(4, Math.floor(grid.value.clientHeight / (compact ? 83 : 141)))) : 1
  changePage(Math.floor(previous / capacity.value))
}
let observer: ResizeObserver | undefined
onMounted(() => {
  if (!grid.value) return
  measure()
  observer = new ResizeObserver(measure)
  observer.observe(grid.value)
})
onBeforeUnmount(() => observer?.disconnect())
watch(() => props.prompt?.validChoices.slice(), () => {
  if (!choices.value.some(c => c.id === focus.value)) focus.value = undefined
  changePage(page.value)
  measure()
})
function choose(id: string) {
  if (waiting.value || props.busy) return
  if (!pick.value) review.value = null
  focus.value = id
  if (need.value > 1 && props.selected.length === need.value && !props.selected.includes(id)) return
  emit('toggle', id)
}
function confirm() {
  if (reviewed.value) { review.value = null; return }
  if (props.ready && !waiting.value && !props.busy) emit('confirm')
}
const rotated = () => document.documentElement.dataset.l12Rotated === 'true'
let start: { x: number; y: number; top: number; element: HTMLElement } | undefined
function startTouch(e: TouchEvent) {
  const t = e.touches[0]
  start = e.touches.length === 1 && t ? { x:t.clientX, y:t.clientY, top:(e.currentTarget as HTMLElement).scrollTop,
    element:e.currentTarget as HTMLElement } : undefined
}
function moveTouch(e: TouchEvent) {
  if (!start || !e.touches[0] || !rotated() || start.element === grid.value) return
  if (e.cancelable) e.preventDefault()
  start.element.scrollTop = start.top + e.touches[0].clientX - start.x
}
function swipe(e: TouchEvent) {
  const t = e.changedTouches[0]
  if (!start || !t || pages.value < 2) return
  const dx = t.clientX - start.x, dy = t.clientY - start.y
  const delta = rotated() ? dy : dx
  start = undefined
  if (Math.abs(delta) < 34 || Math.abs(delta) < Math.abs(rotated() ? dx : dy)) return
  if (e.cancelable) e.preventDefault()
  changePage(page.value + (delta > 0 ? -1 : 1))
}
</script>

<template>
  <section ref="stage" class="disaster-stage" tabindex="-1" role="dialog" :aria-label="title"
    @keydown.esc="reviewed && ($event.stopPropagation(), review = null)">
    <div class="draft-layout">
      <header>
        <div>
          <span class="kicker">天灾禁选 · {{ first ? '我方先手' : '我方后手' }}</span>
          <h1>{{ title }}</h1>
        </div>
        <div class="clock"><slot /></div>
        <button class="fold prompt-minimize" type="button" aria-label="最小化弹框" @click="emit('minimize')">−</button>
      </header>
      <div class="history" aria-label="本局禁选记录" role="group" :style="{ '--steps': history.length }">
        <button v-for="(entry,i) in history" :key="i" type="button" class="slot"
          :class="{ current:entry.current, past:entry.done, banned:entry.banned && entry.done, public:entry.label === '随机公开',
            later:!entry.current && !entry.done, look:review === i }"
          :disabled="!entry.card || entry.current" :aria-current="entry.current ? 'step' : undefined"
          :aria-pressed="review === i" @click="review = review === i ? null : i">
          <DraftFace v-if="entry.card || entry.hidden" :card="entry.card" :hidden-face="entry.hidden" />
          <span v-else class="draft-face empty">{{ i + 1 }}</span>
          <span class="who" :title="entry.card?.name">
            <small>{{ entry.label }}</small>
            <b>{{ entry.card?.name ?? (entry.hidden ? '未公开' : entry.current ? waiting ? '进行中' : '待确认' : '—') }}</b>
          </span>
        </button>
      </div>
      <div class="body">
        <section class="pool" :class="{ pick:!ban || waiting, reveal:reveal || waiting, compare }">
          <div v-if="!waiting && !reveal && (ban || pages > 1)" class="tools">
            <h2 v-if="ban">可禁用<span>{{ choices.length }} 张</span></h2>
            <div v-if="pages > 1" class="pager">
              <button type="button" class="arrow draft-prev" aria-label="上一页" :disabled="page === 0" @click="changePage(page-1)">‹</button>
              <span aria-live="polite">{{ page+1 }} / {{ pages }}</span>
              <button type="button" class="arrow draft-next" aria-label="下一页" :disabled="page+1 >= pages" @click="changePage(page+1)">›</button>
            </div>
          </div>
          <div ref="grid" class="grid" :style="{ '--cols':waiting || reveal ? 1 : cols, '--rows':waiting ? 1 : rows }"
            @touchstart.passive="startTouch" @touchend="swipe" @touchcancel="clearTouch">
            <div v-if="waiting || reveal" class="option">
              <DraftFace :card="card" :hidden-face="!card" />
            </div>
            <button v-for="option in shown" :key="option.id" class="option draft-option" type="button"
              :aria-pressed="selected.includes(option.id)" :class="{ selected:selected.includes(option.id) }"
              :data-choice-id="option.id" :data-tutorial-choice="option.id" :title="option.name" :disabled="busy"
              @click="choose(option.id)">
              <DraftFace :card="option"/>
              <span class="name">{{ option.name }}</span>
            </button>
          </div>
          <div v-if="compare" :key="focused?.id" class="pair" tabindex="0" @touchstart.passive="startTouch" @touchmove="moveTouch">
            <b>{{ focused && selected.includes(focused.id) ? '暂选' : '候选' }} · {{ focused?.name }}</b>
            <p v-for="(line,i) in effectLines(focused)" :key="i"><i v-if="line.tag">{{ line.tag }}</i>{{ line.text }}</p>
          </div>
        </section>
        <aside class="details" :class="{ long:(card?.effect.length ?? 0)>75, compare }">
          <template v-if="card">
            <div class="detailHead">
              <DraftFace v-if="!reveal && !waiting" class="hero" :card="card" />
              <small v-if="reviewed && review !== null">{{ history[review]?.label }}</small>
              <h2>{{ card.name }}</h2>
            </div>
            <div :key="card.id" class="effect" tabindex="0" @touchstart.passive="startTouch" @touchmove="moveTouch">
              <p v-for="(line,i) in effectLines(card)" :key="i"><i v-if="line.tag">{{ line.tag }}</i>{{ line.text }}</p>
            </div>
          </template>
          <div v-else class="empty-details">
            <DraftFace v-if="!waiting" hidden-face />
            <span>{{ waiting ? '尚无公开天灾' : '点选天灾查看效果' }}</span>
          </div>
          <div class="foot">
            <button v-if="away && !reviewed" type="button" class="locate" @click="locate">定位 · {{ selectedCard?.name }}</button>
            <button v-if="reviewed || !waiting" type="button" class="cta draft-submit"
              :data-tutorial-action="reviewed ? 'return-draft' : 'confirm-prompt'"
              :disabled="!reviewed && (!ready || busy)" @click="confirm">{{ action }}</button>
          </div>
        </aside>
      </div>
    </div>
  </section>
</template>

<style scoped src="./DisasterDraft.css"></style>
