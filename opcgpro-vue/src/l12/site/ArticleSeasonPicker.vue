<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import { adminApi, hasPermission, platformState } from '@/l12/platform'
import { landscapeTeleportTarget } from '@/l12/mobileViewport'
import { articleSeasonBlockFor, type ArticleSeasonBlock, type ArticleSeasonBlockType } from './articleBlocks'
import ArticleSeasonSummary from './ArticleSeasonSummary.vue'

const props = defineProps<{ kind: ArticleSeasonBlockType; current?: ArticleSeasonBlock }>()
const emit = defineEmits<{ select: [block: ArticleSeasonBlock]; close: [] }>()
const slots = ['current', 'next'] as const
type Source = ArticleSeasonBlock['sourceSlot']
const title = computed(() => props.kind === 'seasonDisasters' ? '赛季天灾' : '赛季禁限')
const slot = ref<Source>(props.current?.sourceSlot || 'current')
const snapshots = ref<Partial<Record<Source, ArticleSeasonBlock>>>({})
const errors = ref<Partial<Record<Source, string>>>({})
const selected = computed(() => snapshots.value[slot.value])
const loading = ref(false)
const failed = ref(false)
const closeButton = ref<HTMLButtonElement>()
const dialog = ref<HTMLElement>()
let opener: HTMLElement | null = null
let disposed = false
function allowed() { return hasPermission('admin.operations.read') }
function sourceName(value: Source) { return value === 'next' ? '下赛季草稿' : '当前赛季' }
function label(block: ArticleSeasonBlock) { return [block.seasonName, block.seasonId || '待编号', 'r' + block.revision].join(' · ') }

async function readSeasons() {
  if (loading.value || !allowed()) return
  loading.value = true
  snapshots.value = {}
  errors.value = {}
  failed.value = false
  try {
    const catalog = await adminApi.seasonCatalog()
    if (disposed || !allowed()) return
    for (const source of slots) {
      const definition = catalog[source]
      if (!definition) {
        errors.value[source] = source === 'next' ? '尚未保存下赛季草稿' : '暂无已保存赛季'
        continue
      }
      try {
        snapshots.value[source] = articleSeasonBlockFor(props.kind, source, definition, props.current?.id)
      } catch {
        errors.value[source] = '配置不完整，请先检查赛季设置'
      }
    }
  } catch {
    failed.value = true
  } finally {
    loading.value = false
  }
}

function handleKey(event: KeyboardEvent) {
  // The teleported card dialog listens on window while its trigger retains focus.
  if (document.querySelector('.catalog-detail-dialog')) return
  event.stopPropagation()
  if (event.key === 'Escape') { event.preventDefault(); emit('close'); return }
  if (event.key !== 'Tab') return
  const controls = Array.from(dialog.value?.querySelectorAll<HTMLElement>('button:not(:disabled),a[href],[tabindex="0"]') || [])
  const first = controls[0], last = controls.at(-1)
  if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus() }
  else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus() }
}

watch([allowed, () => platformState.account?.id, () => platformState.token], () => emit('close'), { flush: 'sync' })
onMounted(() => {
  opener = document.activeElement instanceof HTMLElement ? document.activeElement : null
  closeButton.value?.focus()
  void readSeasons()
})
onBeforeUnmount(() => {
  disposed = true
  if (opener?.isConnected) opener.focus({ preventScroll: true })
})
</script>

<template>
  <Teleport :to="landscapeTeleportTarget()">
    <div class="season-picker-mask" @mousedown.self="emit('close')">
      <section ref="dialog" class="season-picker" role="dialog" aria-modal="true" :aria-label="title" @keydown="handleKey">
        <header>
          <strong>{{ current ? '更新' : '插入' }}{{ title }}</strong>
          <button ref="closeButton" type="button" aria-label="关闭赛季选择" @click="emit('close')">关闭</button>
        </header>
        <div class="season-scroll">
          <p v-if="current">正文已用 · {{ sourceName(current.sourceSlot) }} · {{ label(current) }}</p>
          <p v-if="loading" role="status">正在读取已保存赛季…</p>
          <p v-else-if="failed" role="alert">读取赛季失败，请重试。正文未更改。</p>
          <template v-else>
            <div class="sources">
              <button v-for="source in slots" :key="source" type="button" :aria-pressed="slot === source"
                :disabled="!snapshots[source]" @click="slot = source">
                <b>{{ sourceName(source) }}</b>
                <span>{{ snapshots[source] ? label(snapshots[source]) : errors[source] }}</span>
              </button>
            </div>
            <p>仅插入下方预览的版本。赛季配置变更后，需在正文中手动更新。</p>
            <ArticleSeasonSummary v-if="selected" :block="selected"/>
            <p v-else role="status">请选择可用的赛季。</p>
          </template>
        </div>
        <footer>
          <button type="button" :disabled="loading" @click="readSeasons">刷新赛季</button>
          <button type="button" class="apply" :disabled="!selected" @click="selected && emit('select', selected)">
            {{ current ? '更新' : '插入' }}{{ title }}
          </button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<style scoped>
.season-picker-mask { position:fixed; inset:0; z-index:4200; display:grid; place-items:center; background:var(--l12-scrim-modal,rgba(1,4,7,.86)) }
.season-picker { box-sizing:border-box; display:grid; grid-template-rows:auto minmax(0,1fr) auto; width:min(880px,96vw); max-height:94dvh; background:var(--l12-ui-panel,#101b25); color:var(--l12-ui-text,#eff2ef); border:1px solid var(--l12-ui-line,#3b4a55); overflow-wrap:anywhere }
.season-picker header,.season-picker footer { display:flex; align-items:center; justify-content:space-between; gap:8px; padding:10px 16px }
.season-picker header { border-bottom:1px solid #3b4a55 }
.season-picker footer { border-top:1px solid #3b4a55 }
.season-picker :is(header,footer,.sources)>button { min-height:40px; padding:8px 12px; border:1px solid #526069; color:inherit; background:var(--l12-ui-control,#070d12); font:inherit; cursor:pointer }
.season-picker :is(header,footer,.sources)>button:disabled { opacity:.55; cursor:default }
.season-picker footer>.apply,.season-picker .sources>button[aria-pressed=true]:enabled { color:#f4d67e; border-color:#c4a44c; background:#2c2619 }
.season-scroll { overflow:auto; min-width:0; padding:14px 16px }
.season-scroll>p { margin:0 0 12px; font-size:14px; color:var(--l12-ui-text-soft,#bbc6cb) }
.sources { display:grid; grid-template-columns:repeat(2,minmax(0,1fr)); gap:8px; margin-bottom:12px }
.sources>button { text-align:left; overflow-wrap:anywhere }
.sources span { display:block; font-size:14px; margin-top:4px }
@media(max-width:560px) { .sources { grid-template-columns:minmax(0,1fr) } }
</style>
