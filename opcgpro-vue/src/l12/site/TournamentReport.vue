<script setup lang="ts">
import { masterBackdrop } from '@/l12/masterBackdrop'
import { computed, ref, shallowRef, watch } from 'vue'
import { useRouter } from 'vue-router'
import { publicTournamentApi, platformState, type PublicTournamentDetail, type AwardList } from '../platform'
import { loadDeckCatalog } from '../decks'
import { encodeDeckCode } from '../deckCodeCodec'
import { awardCopy, tournamentReport } from './tournamentReport'

const props = defineProps<{ code: string; version?: number; source?: PublicTournamentDetail }>()
const router = useRouter()
const data = shallowRef<PublicTournamentDetail>()
const error = ref(''), notice = ref(''), manual = ref('')
const names = shallowRef(new Map<string,string>())
const report = computed(() => data.value && tournamentReport(data.value))
const retry = ref(0)
watch(() => [props.code, props.version, props.source, retry.value, platformState.token] as const,
  async (_, __, cleanup) => {
    let current = true
    cleanup(() => { current = false })
    data.value = undefined; error.value = ''; notice.value = ''; manual.value = ''
    try {
      // Staff and players use the same anonymous projection for every shareable field.
      const value = props.source ?? await publicTournamentApi.getByCode(props.code)
      if (!current || value.code !== props.code) return
      data.value = value
      if (!report.value?.places.some(p => p.list) && !report.value?.total) return
      const cards = await loadDeckCatalog()
      if (current) names.value = new Map(cards.map(c => [c.id,c.nameZh]))
    } catch {
      if (current && !data.value) error.value = '战报暂不可用'
    }
  }, { immediate: true })
const name = (id: string) => names.value.get(id) || id
function group(ids: string[]) {
  const counts = new Map<string, number>()
  for (const id of ids) counts.set(id, (counts.get(id) ?? 0) + 1)
  return [...counts].map(([id, count]) => name(id) + ' ×' + count).join('、')
}
async function copy(list?: AwardList, rank = 0) {
  const current = data.value
  if (!current || !report.value) return
  manual.value = ''; notice.value = ''
  const link = router.resolve({ name: 'tournament-detail', params: { code: current.code }, query: { report: '1' } })
  const summary = report.value.masters.map(m => name(m.masterId) + ' ' + m.players + '人 ' + m.rate
    + (current.format === 'swiss-cut' ? ' 晋级' + m.advanced + '人' : '')).join('\n')
  let text: string
  try { text = list ? encodeDeckCode(awardCopy(list, rank)) : report.value.text + (summary ? '\n主宰使用率\n' + summary : '') + '\n' + new URL(link.href, location.href).href }
  catch { notice.value = '牌库码生成失败，请检查卡牌资料'; return }
  try {
    await navigator.clipboard.writeText(text)
    if (current === data.value) notice.value = list ? '牌库码已复制' : '战报和链接已复制'
  } catch {
    if (current === data.value) { manual.value = text; notice.value = '请手动复制下方内容' }
  }
}
</script>
<template>
  <section v-if="report" class="report" aria-label="赛事战报">
    <header><div><small>TOURNAMENT REPORT</small><h3>赛事战报</h3></div><button type="button" @click="copy()">复制战报与链接</button></header>
    <div v-if="report.places.length" class="places">
      <article v-for="p in report.places" :key="p.rank" :style="{ '--art': masterBackdrop(p.list?.masterId) }">
        <b>{{ p.label }}</b><strong>{{ p.name }}</strong>
        <details v-if="p.list"><summary>{{ name(p.list.masterId) }} · 获奖牌库</summary>
          <p>主牌 {{ p.list.cardIds.length }} 张　{{ group(p.list.cardIds) }}</p>
          <p>士气　{{ group(p.list.moraleIds) }}</p>
          <p v-if="p.list.specialIds.length">试炼　{{ group(p.list.specialIds) }}</p>
          <button type="button" @click="copy(p.list, p.rank)">复制牌库码</button>
          <router-link v-if="platformState.account" :to="{ name: 'sandbox', query: { award: code, rank: p.rank } }">带入沙盒练习 →</router-link>
          <span v-else>登录后可带入沙盒练习</span>
        </details>
        <small v-else>未公开牌库</small>
      </article>
    </div>
    <p v-else>暂无可确认的获奖名次，请查看下方赛事成绩。</p>
    <details v-if="report.total" class="usage">
      <summary>主宰使用率 · {{ report.total }} 人</summary>
      <small>统计已完成轮次中有对阵和锁定牌库的选手，含轮空，排除已移除者和候补。</small>
      <div v-for="m in report.masters" :key="m.masterId">
        <span>{{ name(m.masterId) }}</span>
        <meter min="0" :max="report.total" :value="m.players" :aria-label="name(m.masterId) + '使用人数'"/>
        <span>{{ m.players }} 人 · {{ m.rate }}<template v-if="data?.format === 'swiss-cut'"> · 晋级 {{ m.advanced }} 人</template></span>
      </div>
    </details>
    <div v-if="report.bracket.length" class="rounds" tabindex="0" aria-label="淘汰赛对阵">
      <div v-for="r in report.bracket" :key="r.number"><b>淘汰赛 · 第 {{ r.number }} 轮</b>
        <p v-for="(m,i) in r.matches" :key="i">{{ m }}</p>
      </div>
    </div>
    <small>仅展示选手授权的参赛构筑。撤回后，已复制的内容仍会保留。</small>
    <p v-if="notice" role="status">{{ notice }}</p>
    <textarea v-if="manual" readonly rows="5" aria-label="手动复制" :value="manual" @focus="($event.target as HTMLTextAreaElement).select()"/>
  </section>
  <p v-else-if="error">{{ error }} <button @click="retry++">重试</button></p>
</template>
<style scoped>
.usage{margin:14px 0}.usage>div{display:flex;align-items:center;gap:8px;flex-wrap:wrap;padding:8px 0;border-bottom:1px solid #ffffff19}.usage meter{min-width:48px;flex:1}
.report{padding:clamp(12px,2vw,22px);border:1px solid #756041;background:linear-gradient(135deg,#292823,#121d26 55%);margin:12px 0 20px;min-width:0;border-radius:12px;overflow-wrap:anywhere;color:#e5edf1}
header,.places,.rounds{display:flex;gap:12px;flex-wrap:wrap}
header{align-items:center;justify-content:space-between;margin-bottom:14px}h3,p{margin:6px 0}b,h3,a{color:#efca8e}strong{display:block;margin:8px 0;font-size:18px}
article,.rounds>div{flex:1 1 200px;min-width:0;padding:14px;background:#0d1721a8;border-radius:8px}
.rounds{flex-wrap:nowrap;overflow:auto;margin:12px 0}.rounds>div{min-width:min(220px,85%)}summary{cursor:pointer;color:#9cdacf}
button,a{display:inline-block;padding:8px 10px;border:1px solid #73644f;background:#18242d;color:#f0d39e;border-radius:6px;cursor:pointer;margin:4px 6px 4px 0}
small{display:block;color:#afbfca;margin-top:10px}textarea{box-sizing:border-box;width:100%;background:#101c25;color:inherit}
</style>
