<script lang="ts">
const pad = (n: number) => String(n).padStart(2, '0')
export function localTime(value?: string) {
  if (!value) return '未记录'
  const d = new Date(value)
  return Number.isFinite(d.getTime())
    ? `${d.getFullYear()}-${pad(d.getMonth()+1)}-${pad(d.getDate())} ${pad(d.getHours())}:${pad(d.getMinutes())}:${pad(d.getSeconds())}`
    : '未记录'
}
</script>
<script setup lang="ts">
defineProps<{ optional: string; total?: number; page?: number; count?: number }>()
const extra = defineModel<boolean>({ required: true })
</script>

<template>
  <div class="admin-list-bar">
    <span v-if="total != null" role="status">匹配 {{ total }} 条 · 第 {{ page }} 页 · 本页 {{ count }} 条</span>
    <slot/>
    <button type="button" :aria-pressed="extra" @click="extra = !extra">{{ extra ? '隐藏' : '显示' }}{{ optional }}</button>
  </div>
</template>

<style>
.admin-list-bar{display:flex;align-items:center;flex-wrap:wrap;gap:6px;padding:6px 0;color:#c5d2d8;font-size:14px;overflow-wrap:anywhere}
.admin-list-bar>button[type=button]{min-width:0;max-width:100%;min-height:32px;padding:5px 9px;cursor:pointer;white-space:normal;font:inherit;border:1px solid #716343;background:#241f13;color:#f2d78b}
.admin-list-bar>button[type=button]:last-child{margin-left:auto;background:#14212b;border-color:#506575;color:#c5d2d8}
.admin-list-bar>button[type=button]:focus-visible,.admin-grid:focus-visible{outline:2px solid #ebcf85;outline-offset:-2px}
.admin-list{container-type:inline-size;min-width:0}
.admin-list .admin-grid{box-sizing:border-box;display:grid;grid-template-columns:var(--cols);width:100%;align-items:center;gap:10px;min-width:0;padding:6px 8px;text-align:left;line-height:1.35;font-size:14px;border:0;border-top:1px solid #37464e;background:transparent;color:#f0f3f6;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.admin-list .admin-grid>*{min-width:0;overflow-wrap:anywhere;white-space:normal}
.admin-grid .numeric{text-align:right}
.admin-list .admin-grid small,.admin-list .admin-grid code{color:#b3c1c9}
.admin-list .admin-grid.headings{background:#182631;color:#bfccd4;font-weight:600}
.admin-list .admin-grid:not(.headings):is(:hover,:focus-within){background:#202d34}
.admin-list button.admin-grid{cursor:pointer;font-family:inherit}
.admin-list .history-nav{padding:4px 0 8px}
.admin-list-bar .history-nav{padding:4px 0;min-width:0}
.admin-list-bar .history-nav span{margin-right:8px}
@container (max-width:760px){
  .admin-list .admin-grid{grid-template-columns:repeat(2,minmax(0,1fr));gap:6px;padding:10px 0}
  .admin-list .admin-grid.headings{display:none}
  .admin-grid .numeric{text-align:left}
}
@container (max-width:420px){.admin-list .admin-grid{grid-template-columns:1fr}}
</style>
