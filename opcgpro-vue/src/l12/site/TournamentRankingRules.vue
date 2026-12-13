<script setup lang="ts">
defineProps<{ official?: boolean }>()
const rankingOrder = [
  { name: '胜场', explanation: '胜场多者在前。轮空计 1 胜。' },
  { name: '对手胜场和', explanation: '把有对手的已结算桌次中对方的胜场相加，总和高者在前。轮空不产生对手。' },
  { name: '对手的对手胜场和', explanation: '把各位对手的对手胜场和相加，总和高者在前。' },
  { name: '最近直接交锋', explanation: '看双方最近一次已结算的交锋。分出胜负时胜者在前，否则继续比较。' },
  { name: '种子', explanation: '赛事种子号较小者在前。' },
  { name: '最终同分顺序', explanation: '以上条件仍相同时，系统按固定顺序确定先后。' },
]
</script>

<template>
  <section class="ranking-method" aria-label="瑞士轮排名顺序">
    <h3>瑞士轮排名顺序</h3>
    <p>正式榜依次比较，分出高低即停止。负场数和平局数仅展示。进入淘汰赛后，冠军和亚军由决赛结果决定。</p>
    <ol v-if="!official"><li v-for="step in rankingOrder" :key="step.name"><strong>{{ step.name }}</strong><span>{{ step.explanation }}</span></li></ol>
    <details class="trial-rules" :open="official">
      <summary>{{ official ? '瑞士排名办法 · 六项正式指标' : '六项试算规则 · 不影响正式排名和晋级' }}</summary>
      <p>依次看胜场、对手平均胜率、对手的对手平均胜率。每人的实战胜率最低按 1/3 计，无实战也按 1/3 计。轮空、缺席判胜保留胜场，不计入实战胜率。平局计一场实战，不计胜场。</p>
      <p>前三项相同的整组恰好两人，且实战分出胜负，才比较直接交锋。三人及以上整组跳过，避免循环胜负。再比较负场轮次平方和，例如第 1、3 轮失利计 1² + 3² = 10，数值大者在前。单方缺席记一负，双缺席不计。</p>
      <p>仍相同时按赛前固定的随机种子确定顺序。仅展示比较结果，不公开签值。<span v-if="!official">试算不改变配对、晋级和奖项。</span></p>
    </details>
  </section>
</template>

<style scoped>
.ranking-method{container-type:inline-size;display:grid;min-width:0;gap:10px;padding:16px;border:1px solid var(--l12-ui-line);background:var(--l12-ui-control);color:var(--l12-ui-text);overflow-wrap:anywhere}
.ranking-method h3{margin:0;font-size:16px}
.ranking-method p,.ranking-method li span{margin:0;color:var(--l12-ui-text-soft);font-size:14px;line-height:1.65}
.ranking-method ol{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:8px;margin:0;padding:0;list-style:none;counter-reset:ranking}
.ranking-method li{display:grid;grid-template-columns:23px minmax(0,1fr);align-content:start;gap:3px 6px;min-width:0;padding:10px;border:1px solid var(--l12-ui-line);counter-increment:ranking}
.ranking-method li::before{content:counter(ranking,decimal-leading-zero);grid-row:1/3;color:var(--l12-ui-accent);font-size:13px;font-weight:900}
.ranking-method li strong{font-size:14px}
.trial-rules summary{color:var(--l12-ui-accent);padding:10px 0;cursor:pointer;line-height:1.6;font-weight:700;font-size:14px}
.trial-rules p+p{margin-top:8px}
@container(max-width:760px){.ranking-method ol{grid-template-columns:repeat(2,minmax(0,1fr))}}
@container(max-width:470px){.ranking-method ol{grid-template-columns:minmax(0,1fr)}}
</style>
