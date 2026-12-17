<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import type { AdminVersionScope } from '../platform'
import { versionName } from './balanceOverview'

const props = defineProps<{ scope?: AdminVersionScope | null; mode: string; subject: string; beijing?: boolean }>()
const emit = defineEmits<{ select: [version: string] }>()
const dialog = ref<HTMLDialogElement | null>(null)
const body = ref<HTMLDivElement | null>(null)
const focus = computed(() => props.scope?.carrying ?? props.scope?.environment)
const count = computed(() => focus.value?.versions ?? 0)
const reviewed = computed(() => props.scope?.appliedEffectVersion?.startsWith('env:'))
const cross = computed(() => !reviewed.value && (props.scope?.environment.versions ?? 0) > 1)
const two = (n: number) => String(n).padStart(2, '0')
function time(value?: string | null, seconds = false) {
  if (!value) return '—'
  const d = new Date(Date.parse(value) + (props.beijing ? 8 * 3600000 : 0))
  if (!Number.isFinite(d.getTime())) return '—'
  return `${d.getUTCFullYear()}-${two(d.getUTCMonth() + 1)}-${two(d.getUTCDate())} ${two(d.getUTCHours())}:${two(d.getUTCMinutes())}${seconds ? ':' + two(d.getUTCSeconds()) : ''}`
}
function identity(value: string) {
  const parts = /^l12-engine\/(.+)\/([0-9a-f]{24})$/i.exec(value)
  return parts ? { build: parts[1], pool: parts[2] } : null
}
function dimension(value?: string | null) {
  return value == null ? '多项或含缺失' : value || '未记录'
}
function canSelect(version: string) {
  return version.length <= 160 && version.trim() === version && !['', 'current', 'all', 'environment'].includes(version) && !version.startsWith('env:')
}
function show() {
  dialog.value?.showModal()
  body.value?.scrollTo(0, 0)
}
function select(version: string) {
  dialog.value?.close()
  emit('select', version)
}
watch(() => props.scope, () => dialog.value?.close())
</script>

<template>
  <section class="version-note" aria-label="样本覆盖" :class="{ mixed: cross }">
    <div aria-live="polite">
      <template v-if="focus?.matches">
        <span>{{ versionName(scope?.appliedEffectVersion ?? mode) }} · {{ subject }}实际开局（{{ beijing ? '北京时间' : 'UTC' }}）</span>
        <b>{{ time(focus.firstUtc) }} 至 {{ time(focus.lastUtc) }}</b>
        <strong>{{ focus.matches }} 局 · {{ count > 1 ? '跨 ' + count + ' 个卡效版本' : '单一卡效版本' }}</strong>
        <span v-if="cross" class="warning">{{ count === 1 ? '环境跨版本，携带样本仅一个版本' : '跨版本描述性观察，不能据此判断平衡变化' }}</span>
      </template>
      <strong v-else-if="focus">当前范围无样本</strong>
      <span v-else>{{ mode === 'all' ? '全部版本仅供跨版本描述性观察' : '样本首末时间未返回' }}</span>
    </div>
    <button type="button" aria-haspopup="dialog" @click="show">版本分布</button>
    <dialog ref="dialog" aria-label="观察周期与版本分布" @click.self="dialog?.close()">
      <div class="sheet">
        <header><h3>观察周期与版本分布</h3><button type="button" autofocus @click="dialog?.close()">关闭</button></header>
        <div ref="body" class="body">
          <p>{{ beijing ? '按北京时间 00:00 至次日 00:00 前统计。' : '按 UTC 开局日统计。北京时间当日 08:00 起，至次日 08:00 前。' }}跨日对局只计入开局日。首末开局之间可能有空白日期。镜像对局按一局计算，可有两份参赛方样本。</p>
          <template v-if="scope && focus">
            <div v-if="scope.carrying" class="context">
              <b>排位环境 · {{ scope.environment.matches }} 局 · {{ scope.environment.versions }} 个卡效版本</b>
              <span>{{ time(scope.environment.firstUtc) }} 至 {{ time(scope.environment.lastUtc) }}</span>
            </div>
            <h4>{{ subject }} · {{ focus.matches }} 局 · {{ focus.samples }} 份</h4>
            <p v-if="count > scope.groups.length" class="warning">共 {{ count }} 个卡效版本，仅列最近 {{ scope.groups.length }} 个。请缩小时间范围查看更多。</p>
            <p v-if="!count">当前版本或时段没有合格对局，可手动切换范围。</p>
            <article v-for="(group, index) in scope.groups" :key="group.effectVersion">
              <div class="row">
                <strong>{{ group.matches }} 局 · {{ group.samples }} 份</strong>
                <button type="button" :disabled="!canSelect(group.effectVersion) || mode === group.effectVersion"
                  :aria-label="'仅看版本 ' + (index + 1)" @click="select(group.effectVersion)">
                  {{ !canSelect(group.effectVersion) ? '标识不可选' : mode === group.effectVersion ? '已选版本' : '仅看此版本' }}
                </button>
              </div>
              <div class="bar"><i :style="{ width: focus.matches ? group.matches * 100 / focus.matches + '%' : '0%' }" /></div>
              <div>{{ time(group.firstUtc, true) }} 至 {{ time(group.lastUtc, true) }}</div>
              <dl>
                <dt>赛季</dt><dd>{{ dimension(group.seasonId) }}</dd>
                <dt>运营规则</dt><dd>{{ dimension(group.rulesVersion) }}</dd>
                <dt>引擎构建</dt><dd>{{ identity(group.effectVersion)?.build || '无法拆分' }}</dd>
                <dt>卡池摘要</dt><dd>{{ identity(group.effectVersion)?.pool || '无法拆分' }}</dd>
              </dl>
              <details><summary>完整卡效标识</summary>{{ group.effectVersion }}</details>
            </article>
          </template>
          <p v-else>尚无可核对的版本分布。</p>
          <p v-if="reviewed"><b>平衡环境已核准</b>。此处列出同一平衡环境内的不同程序构建。</p>
          <p v-else><b>平衡版本未确认</b>。卡效标识综合引擎构建与卡池信息。即使卡池相同，也不能确认两次构建的平衡影响一致。</p>
        </div>
        <footer><button type="button" :disabled="mode === 'current'" @click="select('current')">查询当前版本</button>
          <button type="button" :disabled="mode === 'environment'" @click="select('environment')">当前平衡环境</button>
          <button type="button" :disabled="mode === 'all'" @click="select('all')">全部已记录版本</button></footer>
      </div>
    </dialog>
  </section>
</template>

<style scoped>
.version-note,header,footer,.row,.version-note>div{display:flex;align-items:center;flex-wrap:wrap;gap:8px 14px}
.version-note,.row,header,footer{justify-content:space-between}
.version-note{min-width:0;padding:9px 12px;border:1px solid #34454f;background:#0d1921;color:#adc0cb;font-size:14px;line-height:1.55;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
b,h3,h4{color:#edf3f5}
strong,summary{color:#7bd4d0}
.mixed strong,.warning{color:#f4cc83}
.version-note button{min-height:42px;padding:7px 13px;background:#192d38;border:1px solid #506a75;font:inherit;font-weight:700;color:#edf3f5;cursor:pointer}
.version-note button:disabled{opacity:.55;cursor:default}
.version-note button:focus-visible,summary:focus-visible{outline:2px solid #65d3d7;outline-offset:2px}
dialog{box-sizing:border-box;position:fixed;inset:0 0 0 auto;margin:0;border:0;border-left:1px solid #435862;width:min(100%,500px);height:100dvh;max-height:100dvh;max-width:100%;background:#0e1a22;color:#c5d4da;padding:0;overflow:hidden}
dialog::backdrop{background:#0009}
.sheet{height:100%;display:grid;grid-template-rows:auto minmax(0,1fr) auto}
.body{padding:16px;overflow:auto;overscroll-behavior:contain;min-width:0}
header,footer{padding:12px 16px;background:#162631}
header{padding-top:max(12px,env(safe-area-inset-top))}
footer{padding-bottom:max(12px,env(safe-area-inset-bottom))}
p{margin:0 0 12px;color:#adbfca;font-size:13px;line-height:1.7}
h3,h4{margin:0;font-size:16px}
h4{margin:14px 0 10px}
.context{display:grid;gap:3px;padding:10px;border-left:3px solid #6dc7d1;background:#172c35}
article{border:1px solid #334954;background:#101f29;padding:12px;margin-bottom:12px}
.bar{height:4px;background:#30444f;margin:10px 0}
.bar i{display:block;height:100%;background:#72c7c9}
dl{display:grid;grid-template-columns:auto minmax(0,1fr);gap:4px 14px;margin:12px 0 4px}
dt{color:#9cb2c1}
dd{margin:0;color:#f0f2ef}
summary{cursor:pointer;padding:8px 0}
@media(max-width:400px){.version-note>div{display:grid}.version-note>button{width:100%}header,footer,.body{padding-inline:12px}.version-note button{padding-inline:8px}.body{font-size:13px}}
</style>
