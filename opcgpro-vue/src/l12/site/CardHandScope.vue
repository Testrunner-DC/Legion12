<script setup lang="ts">
import { ref } from 'vue'
import type { AdminHandSources } from '../platform'

withDefaults(defineProps<{ sources?: AdminHandSources | null; minimum?: number }>(), { minimum: 30 })
const routes = [
  ['openingDirect', '起手直入'], ['openingDraw', '起手抽取'],
  ['exchanged', '调度换出'], ['redrawn', '调度补入'],
  ['drawn', '局中抽取'], ['searched', '检索入手'],
  ['returned', '回手'], ['generated', '同名生成牌'],
] as const

const drawer = ref<HTMLDialogElement | null>(null)
</script>

<template>
  <button type="button" class="hand-help" aria-haspopup="dialog" @click="drawer?.showModal()">上手数据口径</button>
  <dialog ref="drawer" class="hand-drawer" aria-label="上手数据口径">
    <div class="hand-title">
      <h3>上手数据口径</h3>
      <button type="button" autofocus @click="drawer?.close()">关闭</button>
    </div>
    <section v-if="sources" aria-label="本卡入手来源">
      <h4>本卡入手来源（参赛方份数）</h4>
      <dl class="hand-routes">
        <div v-for="[key, label] in routes" :key="key">
          <dt>{{ label }}</dt><dd>{{ sources[key] ?? '—' }}</dd>
        </div>
      </dl>
      <p>仅统计有新版来源记录的对局。每方每项只计一次，各项可能重叠，不能相加。换出是调度动作，同名生成牌单列，两者都不额外增加上手份数。</p>
    </section>
    <p>每局每位携带者对同一卡牌只计一次。镜像对局双方各计一份。下列四组相加等于携带样本数。</p>
    <dl>
      <dt>已上手</dt><dd>正式开打后，统计曾进入手牌的原构筑卡。含起手直入、抽取、检索及回手。调度前见过再换掉也计入。</dd>
      <dt>确认未上手</dt><dd>新排位局已开打，能核对原主牌实例和整局入手记录，且该卡所有原始副本都未进入手牌。旧局不计入此组。</dd>
      <dt>状态未知</dt><dd>开打、归属或入手证据不足。仅有打出记录也无法确认。旧局在明细清理后可能丢失入手依据，新局保留已核实的摘要。</dd>
      <dt>未正式开打</dt><dd>有明确的准备中断记录。与状态未知一样，保留在携带样本中，排除在两组胜率和差值之外。</dd>
    </dl>
    <h4>如何阅读</h4>
    <p>有效覆盖率 =（已上手 + 确认未上手）÷ 携带样本。它衡量能分组的比例。</p>
    <p>上手胜率差 = 上手胜率 − 确认未上手胜率，单位为百分点。每组满 {{ minimum }} 份才显示该组胜率，两组均达标才比较。</p>
    <p>局长、抽牌量和构筑都会影响结果。胜率差只能描述关联，不能单独作为调整卡牌的依据。</p>
    <p>跨版本查询可能混合旧局和新局。评估平衡性时，优先选择启用完整记录后的同版本日期范围。</p>
    <p>携带、上手、确认未上手各用本组份数。胜率排序先看达标项，低样本保留数量。达标后即使没有胜局也显示 0.0%。没有样本、缺记录或未达到门槛均显示“—”。</p>
  </dialog>
</template>

<style scoped>
.hand-help,.hand-title button{min-height:40px;padding:7px 12px;border:1px solid #516873;border-radius:6px;color:#cde7e9;background:#10212a;cursor:pointer;white-space:nowrap;font:inherit;font-size:13px}
.hand-help:focus-visible,.hand-title button:focus-visible{outline:2px solid #70d6d8;outline-offset:2px}
.hand-drawer{box-sizing:border-box;margin:0 0 0 auto;width:min(420px,100vw);max-width:100%;height:100dvh;max-height:100dvh;overflow:auto;overscroll-behavior:contain;padding:0 22px 28px;border:0;border-left:1px solid #415963;background:#0e1921;color:#d1dce1;font-size:14px;line-height:1.7;text-align:left}
.hand-drawer::backdrop{background:rgb(1 8 12 / 62%)}
.hand-title{position:sticky;top:0;display:flex;align-items:center;justify-content:space-between;gap:10px;padding:16px 0;background:#0e1921;border-bottom:1px solid #344953}
.hand-title h3{font-size:18px;margin:0}
.hand-drawer dt,.hand-drawer h4{color:#8de0dc;font-weight:700;margin:16px 0 4px}
.hand-routes{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));column-gap:18px;margin:6px 0}
.hand-routes div{display:flex;justify-content:space-between;align-items:baseline;gap:4px;padding:7px 0;border-bottom:1px solid #344953}
.hand-routes dt{color:#c2d1d8;font-weight:400;margin:0}
.hand-routes dd{font-weight:700;font-variant-numeric:tabular-nums;overflow-wrap:anywhere}
@media(max-width:350px){.hand-routes{grid-template-columns:1fr}}
.hand-drawer dd{margin:0}
.hand-drawer p{margin:12px 0;color:#c2d1d8;font-size:14px;line-height:1.7}
</style>
