<script setup lang="ts">
import { computed, ref } from 'vue'
import type { AdminCardAnalyticsItem } from '../platform'

const props = defineProps<{ item: AdminCardAnalyticsItem; name?: string }>()
const drawer = ref<HTMLDialogElement | null>(null)
function isCount(value: unknown): value is number {
  return typeof value === 'number' && Number.isSafeInteger(value) && value >= 0
}

function evidence(metric: 'activation' | 'settlement', label: string, observed: number) {
  const item = props.item
  const usage = item.usage?.metrics.find(row => row.metric === metric)
  const groups = usage?.participantCoverage
  const total = item.sampleSize
  const events = usage && [usage.eventCount, usage.exactFacts, usage.partialFacts, usage.inferredFacts].every(isCount)
    && usage.eventCount === usage.exactFacts + usage.partialFacts + usage.inferredFacts ? usage : null
  // Refuse to fill a missing group by subtraction on a mixed or older response.
  const valid = groups && events && [groups.exact, groups.partialOrInferredOnly, groups.unknown].every(isCount)
    && groups.exact === observed && observed === events.observedParticipantSamples
    && groups.exact <= events.exactFacts && groups.partialOrInferredOnly <= events.partialFacts + events.inferredFacts
    && groups.exact + groups.partialOrInferredOnly + groups.unknown === total
    && (groups.exact > 0) === (events.exactFacts > 0)
    && (groups.exact + groups.partialOrInferredOnly > 0) === (events.eventCount > 0)
  let value = '未知'
  if (valid && groups.exact) value = groups.exact + ' 份'
  else if (valid && groups.partialOrInferredOnly) {
    value = events.partialFacts && events.inferredFacts ? '仅部分或推断' : events.partialFacts ? '仅有部分记录' : '仅有推断记录'
  }
  return { label, metric, value, groups: valid ? groups : null, events }
}

const rows = computed(() => [
  evidence('activation', '发动', props.item.activatedSamples),
  evidence('settlement', '结算', props.item.settledSamples),
])
const outcomes = computed(() => {
  const item = props.item
  return [
    { label: '正常结算', samples: item.resolvedSamples, count: item.resolvedCount },
    { label: '被无效', samples: item.negatedSamples, count: item.negatedCount },
    { label: '失效或跳过', samples: item.fizzledSamples, count: item.fizzledCount },
  ]
})
function openEvidence() {
  drawer.value?.showModal()
  drawer.value?.scrollTo(0, 0)
}
</script>

<template>
  <div class="effect-scope">
    <section class="effect-overview" aria-label="发动与结算观察">
      <div class="effect-total">
        <h4>发动与结算</h4>
        <span>携带样本 {{ item.sampleSize }} 份</span>
      </div>
      <div v-for="row in rows" :key="row.metric" class="effect-reading" :data-metric="row.metric">
        <span>{{ row.label }} · 参赛方</span>
        <strong v-if="row.groups?.exact">{{ row.value }}<small> 已确认</small></strong>
        <strong v-else class="uncertain">{{ row.groups ? row.value : '分组不可用' }}</strong>
      </div>
      <button type="button" aria-haspopup="dialog" aria-label="发动与结算明细" @click="openEvidence">
        查看明细 <span aria-hidden="true">›</span>
      </button>
    </section>
  </div>
  <dialog ref="drawer" class="effect-drawer" aria-label="发动与结算明细">
    <div class="effect-title">
      <div><h3>发动与结算明细</h3><small>{{ name || item.cardId }} · 携带 {{ item.sampleSize }} 份</small></div>
      <button type="button" autofocus @click="drawer?.close()">关闭</button>
    </div>
    <table>
      <caption>参赛方分组（份）</caption>
      <thead><tr><th scope="col">指标</th><th scope="col">精确</th><th scope="col">仅部分或推断</th><th scope="col">未知</th></tr></thead>
      <tbody>
        <tr v-for="row in rows" :key="row.metric">
          <th scope="row">{{ row.label }}</th>
          <td>{{ row.groups?.exact ?? '—' }}</td>
          <td>{{ row.groups?.partialOrInferredOnly ?? '—' }}</td>
          <td>{{ row.groups?.unknown ?? '—' }}</td>
        </tr>
      </tbody>
    </table>
    <p v-if="rows.some(row => !row.groups)" class="uncertain">当前数据缺少完整分组或计数不一致，相关行暂不展示。</p>
    <p>同一参赛方每局每项只计一份。有精确记录就归入精确组，只有部分或推断证据时单列。未知表示缺少可判定的记录。</p>
    <table>
      <caption>记录到的事件（次）</caption>
      <thead><tr><th scope="col">指标</th><th scope="col">精确</th><th scope="col">部分</th><th scope="col">推断</th><th scope="col">合计</th></tr></thead>
      <tbody>
        <tr v-for="row in rows" :key="row.metric">
          <th scope="row">{{ row.label }}</th>
          <td>{{ row.events?.exactFacts ?? '—' }}</td>
          <td>{{ row.events?.partialFacts ?? '—' }}</td>
          <td>{{ row.events?.inferredFacts ?? '—' }}</td>
          <td>{{ row.events?.eventCount ?? '—' }}</td>
        </tr>
      </tbody>
    </table>
    <p>同一方可以多次发动或结算。两个指标独立计数，无法逐次配对，不能据此计算成功率。</p>
    <table>
      <caption>结算结果</caption>
      <thead><tr><th scope="col">类别</th><th scope="col">已确认份数</th><th scope="col">记录次数</th></tr></thead>
      <tbody>
        <tr v-for="outcome in outcomes" :key="outcome.label">
          <th scope="row">{{ outcome.label }}</th>
          <td v-if="isCount(outcome.samples) && outcome.samples > 0 && outcome.samples <= outcome.count && outcome.samples <= item.settledSamples">
            {{ outcome.samples }} 份
          </td>
          <td v-else-if="outcome.count > 0" class="uncertain">份数未确认</td>
          <td v-else>—</td>
          <td>{{ isCount(outcome.count) && outcome.count > 0 ? outcome.count + ' 次' : '—' }}</td>
        </tr>
      </tbody>
    </table>
    <p>同一方可出现多种结果，各行份数不能相加。次数包含部分和推断记录。“失效或跳过”包括目标失效、空结算、跳过及放弃。历史摘要无法逐类还原记录精度。</p>
    <p>0 表示该组没有记录，不能证明事件未发生。破折号表示没有可展示的数据。</p>
  </dialog>
</template>

<style scoped>
.effect-scope{container:effect-scope / inline-size}
.effect-overview,.effect-drawer{box-sizing:border-box;font-size:14px;font-variant-numeric:tabular-nums;color:#dce7eb;text-align:left;font-weight:400}
.effect-overview{display:grid;grid-template-columns:repeat(3,minmax(0,1fr)) auto;gap:14px;align-items:center;margin-top:10px;padding:14px 16px;border:1px solid #354a54;background:#0e1e27}
.effect-overview h4,.effect-title h3{font-size:16px;margin:0 0 4px;color:#edf6fa}
.effect-overview div,.effect-title div{min-width:0;overflow-wrap:anywhere}
.effect-reading{border-left:1px solid #344953;padding-left:16px}
.effect-overview div span,.effect-title small{font-size:13px;color:#b6c8d0}
.effect-reading strong{display:block;font-size:18px;margin-top:4px;color:#8de0dc}
.effect-reading small{font-size:12px;font-weight:400}
.effect-reading .uncertain,.effect-drawer .uncertain{color:#ecc681;font-size:14px}
.effect-overview button,.effect-drawer button{min-height:40px;padding:7px 13px;border:1px solid #516873;border-radius:6px;color:#cde7e9;background:#10212a;cursor:pointer;white-space:nowrap;font:inherit}
.effect-overview button:focus-visible,.effect-drawer button:focus-visible{outline:2px solid #70d6d8;outline-offset:2px}
.effect-drawer{margin:0 0 0 auto;width:min(490px,100vw);height:100dvh;max-width:100%;max-height:100dvh;overflow:auto;overscroll-behavior:contain;padding:0 clamp(14px,4vw,24px) 24px;border:0;border-left:1px solid #415963;background:#0e1921;line-height:1.6}
.effect-drawer::backdrop{background:rgb(1 8 12 / 62%)}
.effect-title{position:sticky;top:0;display:flex;align-items:center;justify-content:space-between;gap:10px;background:#0e1921;padding:16px 0;border-bottom:1px solid #344953}
.effect-drawer table{border-collapse:collapse;width:100%;table-layout:auto;font-size:14px}
.effect-drawer caption{text-align:left;font-weight:700;color:#8de0dc;font-size:15px;padding:20px 0 8px}
.effect-drawer th,.effect-drawer td{text-align:right;padding:8px 4px;overflow-wrap:anywhere;border-bottom:1px solid #2d414b}
.effect-drawer th:first-child{text-align:left}
.effect-drawer thead th{color:#b0c4cd;background:#142832;font-weight:500;font-size:13px}
.effect-drawer p{margin:10px 0 0;color:#b8cad2;font-size:13px;line-height:1.7}
@container effect-scope (max-width:700px){
  .effect-overview{grid-template-columns:1fr 1fr;gap:12px 8px;padding:12px}
  .effect-total{grid-column:1 / -1;display:flex;justify-content:space-between;align-items:baseline;gap:6px}
  .effect-reading{border-left:0;padding-left:0}
  .effect-overview button{grid-column:1 / -1}
}
</style>
