<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import { platformRequest, PlatformRequestError, type Tournament } from '../platform'
import { tournamentResultText } from '../tournamentLabels'

type Game = { round: number; table: number; game: number; current: boolean; matchId?: string | null; availability?: string }
const props = defineProps<{ tournament: Tournament }>()
const route = useRoute()
const round = ref(Number(route.query?.round) || 0)
const search = ref('')
const retry = ref(0)
const loading = ref(false)
const failed = ref(false)
const denied = ref(false)
const games = ref<Game[]>([])
const rounds = computed(() => props.tournament.rounds.filter(r => r.matches.length))
watch([() => props.tournament.code, () => props.tournament.version, retry], async ([code], _, cleanup) => {
  const controller = new AbortController()
  cleanup(() => controller.abort())
  games.value = []
  failed.value = false
  denied.value = false
  loading.value = true
  try {
    const result = await platformRequest<Game[]>('/api/tournaments/code/' + encodeURIComponent(code) + '/replays',
      { signal: controller.signal, cache: 'no-store' })
    if (!controller.signal.aborted) games.value = result
  } catch (error) {
    if (!controller.signal.aborted) {
      denied.value = error instanceof PlatformRequestError && [401,403,404].includes(error.status)
      failed.value = true
    }
  } finally {
    if (!controller.signal.aborted) loading.value = false
  }
}, { immediate: true })

const index = computed(() => {
  const map = new Map<string, Game[]>()
  for (const item of games.value) {
    const key = item.round + '-' + item.table
    if (!map.has(key)) map.set(key, [])
    map.get(key)!.push(item)
  }
  return map
})
const groups = computed(() => {
  const query = search.value.trim().toLowerCase()
  return rounds.value.filter(r => !round.value || round.value === r.number).map(r => ({
    number: r.number, stage: r.stage,
    rows: r.matches.filter(m => !query || m.playerAName.toLowerCase().includes(query)
      || m.playerBName?.toLowerCase().includes(query) || String(m.table) === query)
      .map(m => ({ match: m, items: index.value.get(r.number + '-' + m.table) ?? [] })),
  })).filter(r => r.rows.length)
})
const playable = computed(() => games.value.filter(g => g.matchId).length)
</script>

<template>
  <section class="archive panel" aria-label="赛事对局回放">
    <div class="heading">
      <div><h2>对局回放 <span v-if="!loading && !failed">{{ playable }} 局可观看</span></h2></div>
      <div class="filters">
        <select v-model="round" aria-label="筛选轮次">
          <option :value="0">全部轮次</option>
          <option v-for="r in rounds" :key="r.number" :value="r.number">第 {{ r.number }} 轮</option>
        </select>
        <input v-model="search" type="search" placeholder="选手名或桌号" aria-label="搜索选手名或桌号">
      </div>
    </div>
    <p class="hint">观众视角 · 双方手牌及未公开信息均已隐藏</p>
    <p v-if="loading" role="status">正在读取赛事回放…</p>
    <p v-else-if="failed" role="alert">{{ denied ? '当前账号没有回放权限，或本场已停止公开。' : '暂时无法读取回放列表。' }}<button @click="retry++">重新读取</button></p>
    <p v-else-if="!rounds.length">本场赛事没有可查看的对局。</p>
    <p v-else-if="!groups.length">没有符合条件的对局。<button @click="round = 0; search = ''">清除筛选</button></p>
    <article v-for="group in groups" v-else :key="group.number">
      <h3>第 {{ group.number }} 轮 <small>{{ group.stage === 'elimination' ? '淘汰赛' : '瑞士轮' }}</small></h3>
      <div v-for="{match,items} in group.rows" :key="match.id" class="table">
        <span class="number">第 {{ match.table }} 桌</span>
        <div class="pair">
          <b :class="{winner:match.result === 'player-a'}">{{ match.playerAName }}</b>
          <template v-if="match.playerBAccountId"><small>VS</small><b :class="{winner:match.result === 'player-b'}">{{ match.playerBName }}</b></template>
        </div>
        <span class="result">{{ match.result === 'player-a' ? '左方胜' : match.result === 'player-b' ? '右方胜' : tournamentResultText(match.result) }}</span>
        <div class="links">
          <template v-for="item in items" :key="item.game">
            <router-link v-if="item.matchId" :to="{name:'tournament-replay',params:{code:tournament.code,matchId:item.matchId},query:{round:group.number,table:match.table}}">
              <span aria-hidden="true">▶</span> {{ item.game > 1 ? '重赛 ' + (item.game - 1) : item.current ? '观看回放' : '原局' }}
            </router-link>
            <span v-else>{{ item.game > 1 ? '重赛 ' + (item.game - 1) + ' ' : item.current ? '' : '原局' }}{{ item.availability === 'expired' ? '回放已过期' : '回放不可用' }}</span>
          </template>
          <span v-if="!items.some(i => i.current)">{{ match.result === 'bye' ? '轮空，无对局' : '未生成回放' }}</span>
        </div>
      </div>
    </article>
  </section>
</template>

<style scoped>
.archive{display:block;text-align:left;color:var(--l12-ui-text)}
.heading,.filters,.links,.pair,h2,h3{display:flex;align-items:center;gap:12px;flex-wrap:wrap}
.heading{justify-content:space-between}
h2,h3{margin:0}
h2{font-size:22px}
h2 span,.hint,.links>span,.number,small{font-size:13px;color:var(--l12-ui-text-muted);font-weight:400}
.heading small,.winner{color:var(--l12-ui-gold,#e5c878)}
.filters input,.filters select{width:auto;max-width:100%;padding:9px 12px;background:var(--l12-ui-panel,#10191e);color:inherit;border:1px solid var(--l12-ui-line-strong)}
.hint{margin:8px 0 18px}
article+article{margin-top:24px}
h3{font-size:16px;background:#72d4dc0d;padding:10px 14px;border-left:3px solid #64bcc6}
.table{display:grid;grid-template-columns:76px minmax(0,1fr) 80px minmax(124px,auto);gap:12px;padding:12px 14px;align-items:center;border-bottom:1px solid var(--l12-ui-line)}
.pair{display:grid;grid-template-columns:minmax(0,1fr) auto minmax(0,1fr);overflow-wrap:anywhere}
.pair b:first-child{text-align:right}
.result{font-size:14px;text-align:center}
.links{justify-content:flex-end;max-width:320px}
.links a{display:inline-flex;align-items:center;gap:8px;padding:8px 14px;color:#95e0e5;border:1px solid #66b8c277;background:#163039;text-decoration:none;font-weight:700}
.links a:hover,.links a:focus-visible{background:#25505b;color:white}
.links a span{font-size:11px}
@media(max-width:800px){
 .table{grid-template-columns:1fr 1fr;gap:9px;padding:12px 4px}
 .pair{grid-row:2;grid-column:1/-1}
 .result{text-align:right}
 .links{grid-column:1/-1;max-width:none}
 .filters{width:100%}.filters input{min-width:0;flex:1}
}
</style>
