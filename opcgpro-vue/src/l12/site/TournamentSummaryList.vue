<script setup lang="ts">
import type { TournamentSummary, PublicTournamentSummary } from '@/l12/platform'
import { tournamentFormatText, tournamentStatusText, tournamentViewerRoleText } from '@/l12/tournamentLabels'
import TournamentParticipantCounts from './TournamentParticipantCounts.vue'

import { computed } from 'vue'
import { eventScene, localTime } from './tournamentReview'
const props = defineProps<{ items: Array<TournamentSummary | PublicTournamentSummary>; loading: boolean }>()
const groups = computed(() => ([
  ['running','进行中'],['registration','即将举行'],['completed','已完赛'],['canceled','已取消'],
] as const).map(([status,title]) => ({ title,status,items:props.items.filter(item => item.status === status) }))
  .filter(group => group.items.length))
defineEmits<{ open: [code: string] }>()

const displayTime = localTime
</script>

<template>
  <div v-if="loading" class="empty" role="status" aria-live="polite"><strong>正在加载赛事</strong><span>正在同步最新报名与赛程状态…</span></div>
  <div v-else-if="!items.length" class="empty"><slot name="empty"><strong>这里暂时没有赛事</strong><span>可以调整筛选条件，或稍后再来查看。</span></slot></div>
  <div v-else class="phase-groups">
    <section v-for="group in groups" :key="group.status"><h2>{{ group.title }} <small>{{ group.items.length }}</small></h2>
    <div class="summary-grid">
    <button v-for="item in group.items" :key="item.code" class="summary-card" :data-status="item.status" :data-scene="eventScene(item.code)" type="button" @click="$emit('open', item.code)">
      <span class="summary-top"><span><small>{{ item.code }}</small><b>{{ item.name }}</b></span><i v-if="'requiresAction' in item && item.requiresAction">需要处理</i></span>
      <span class="summary-tags"><em>{{ tournamentStatusText(item.status) }}</em><em>{{ tournamentFormatText(item.format) }}</em><em v-if="item.operationMode === 'automated'">自动运行</em><em v-if="'viewerRole' in item" class="role">{{ tournamentViewerRoleText(item.viewerRole) }}</em></span>
      <span class="summary-facts"><span><small>计划开赛 · 当地时间</small><b>{{ displayTime(item.startAt) }}</b></span><span><small>主办者</small><b>{{ item.organizerName }}</b></span><span><small>参赛人数</small><TournamentParticipantCounts :counts="item.counts" :max-players="item.maxPlayers"/></span></span>
      <span class="open-cue">{{ item.status === 'completed' ? '查看赛果与回放' : item.status === 'registration' && item.counts.registered >= item.maxPlayers ? '报名已满 · 查看补录情况' : '查看赛事' }} <b aria-hidden="true">→</b></span>
    </button>
    </div></section>
  </div>
</template>

<style scoped>
.summary-grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(310px,1fr));gap:12px}.summary-card{display:flex;min-width:0;min-height:244px;flex-direction:column;gap:14px;padding:18px;text-align:left;border:1px solid var(--l12-ui-line);border-radius:0;background:linear-gradient(145deg,var(--l12-ui-panel-raised),var(--l12-ui-panel));color:var(--l12-ui-text);box-shadow:var(--l12-ui-shadow-panel);cursor:pointer;transition:border-color .16s ease,transform .16s ease,background .16s ease}.summary-card:hover{border-color:var(--l12-ui-accent-line);background:linear-gradient(145deg,#13212a,var(--l12-ui-panel));transform:translateY(-2px)}.summary-top{display:flex;min-width:0;align-items:flex-start;justify-content:space-between;gap:12px}.summary-top>span{display:grid;min-width:0;gap:5px}.summary-top small{color:var(--l12-ui-info);font-size:12px;font-weight:800;letter-spacing:.09em}.summary-top b{overflow-wrap:anywhere;font-size:18px;line-height:1.35}.summary-top i{flex:0 0 auto;padding:4px 7px;border:1px solid var(--l12-ui-accent-line);border-radius:0;background:#2f2814;color:#f0d47d;font-size:12px;font-style:normal;font-weight:900}.summary-tags{display:flex;flex-wrap:wrap;gap:6px}.summary-tags em{padding:4px 7px;border:1px solid var(--l12-ui-line-strong);border-radius:0;background:var(--l12-ui-control);color:var(--l12-ui-text-soft);font-size:12px;font-style:normal}.summary-tags .role{border-color:#32767a;color:#87dce0}.summary-facts{display:grid;grid-template-columns:1fr 1fr;gap:10px 14px}.summary-facts>span{display:grid;min-width:0;gap:3px}.summary-facts>span:first-child{grid-column:1/-1}.summary-facts small{color:var(--l12-ui-text-muted);font-size:12px}.summary-facts b{overflow-wrap:anywhere;color:var(--l12-ui-text-soft);font-size:13px;font-weight:700}.open-cue{display:flex;align-items:center;justify-content:space-between;margin-top:auto;padding-top:12px;border-top:1px solid var(--l12-ui-line);color:var(--l12-ui-accent);font-size:13px;font-weight:900}.open-cue b{font-size:18px}.empty{display:grid;min-height:190px;place-items:center;align-content:center;gap:7px;padding:28px;border:1px dashed var(--l12-ui-line-strong);border-radius:0;background:rgba(11,18,24,.62);text-align:center}.empty strong{color:var(--l12-ui-text-soft)}.empty span{color:var(--l12-ui-text-muted);font-size:13px}
@media(max-width:700px){.summary-grid{grid-template-columns:1fr;gap:8px}.summary-card{min-height:0;padding:14px;box-shadow:none}.summary-card:hover{transform:none}.summary-facts{grid-template-columns:1fr 1fr}.open-cue{min-height:44px}.empty{min-height:150px}}
@media(max-width:390px){.summary-facts{grid-template-columns:1fr}.summary-facts>span:first-child{grid-column:auto}.summary-top{align-items:flex-start}.summary-top i{max-width:76px;text-align:center}}

.summary-grid { grid-template-columns: repeat(auto-fill,minmax(min(100%,325px),1fr)) }
.summary-card {
  min-height: 0; gap: 10px; padding: 16px 18px 12px; border: 0; border-radius: 0;
  background: linear-gradient(115deg,#162932ef,#0d1921e0); box-shadow: inset 0 1px #628e984d;
}
.summary-top > span { gap: 3px }
.summary-top small { font-family: inherit; font-size: 12px; line-height: 1.4; color: #97b7bf }
.summary-top i,.summary-tags em { background: none; border: none; padding: 0 }
.summary-tags { gap: 6px 12px; align-items: center }
.summary-tags em { color: #bccbd0; font-size: 13px }
.summary-tags em:first-child { color: #85ded6; font-weight: 800 }
.summary-card[data-status=registration] .summary-tags em:first-child { color: #eed18c }
.summary-card[data-status=completed] .summary-tags em:first-child { color: #aebbc4 }
.summary-card .summary-facts { grid-template-columns: minmax(0,1fr) minmax(145px,1fr); gap: 8px; align-items:start }
.summary-card .summary-facts > span:first-child { grid-column:1/-1; display: flex; gap: 10px; align-items: baseline; flex-wrap:wrap }
.summary-card .open-cue { width: 100%; gap: 10px; border: 0; padding-top: 2px; min-height: 24px; color: #8cd9d9 }
.empty { background: transparent; border: none }
@media(max-width:700px) {
  .summary-grid { grid-template-columns:minmax(0,1fr); gap: 0 }
  .summary-card { padding: 14px 10px; gap: 7px; background: linear-gradient(100deg,#11212bce,#0b192149) }
  .summary-card .summary-top b { font-size:17px }
  .summary-card .summary-tags { gap: 5px 9px }
}
.phase-groups{min-width:0}.phase-groups h2{display:flex;align-items:center;gap:10px;margin:16px 0 10px;font-size:19px;color:#f0d28e}.phase-groups h2 small{color:#8dc8c8;font-size:14px}.summary-grid{grid-template-columns:repeat(auto-fill,minmax(min(310px,100%),1fr))}
</style>
