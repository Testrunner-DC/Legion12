<script setup lang="ts">
import AnalyticsCard from './AnalyticsCard.vue'
import AnalyticsSort from './AnalyticsSort.vue'
import AnalyticsDeck from './AnalyticsDeck.vue'
import { rankRows, sortParams } from './analyticsOrder'
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { adminApi } from '../platform'
import { percent, points, rate, type BalanceReport, type BalanceScope } from './balanceOverview'
import { asDuration, comparisonBlock, type Overview } from './environmentScope'

type Score = { n:number; wins:number }
type Master = {
  masterId:string; score:Score; nonMirror:Score; first:Score; second:Score
  playerRate?:number; peak:number; known:number; players:number; variants:number
  head:Score; rest:Score; tied:boolean; seconds?:number; opponents:number; top?:string
  contribution:number; favored:number; unfavored:number; qualified:number
}
type Study = {
  tempo:{matches:number; timed:number; median?:number; short:number; long:number; mirrors:number
    roundSamples:number; averageRound?:number; rounds:{round:number;n:number}[]
    concessions:number; known:number; early:number}
  before?: Overview & { masters:{masterId:string;samples:number;nonMirror:number;wins:number}[] }
  masters:Master[]; variants:number; cards:number; topFive?:number; combinations:number
}
type Opponent = { masterId:string;score:Score;first:Score;second:Score }
type Source = {masterId:string; opponents:Opponent[]; tiers:{label:string;score:Score}[]
  core:(Score & {id:string;copies:number})[]; headCards:string[]}
type Build = { masterId:string; score:Score; cards:{section:string;cardId:string;quantity:number}[]
  players:number; seconds?:number; opponents:{masterId:string;score:Score}[] }
type Pair = { masterId:string; pair:{a:string;b:string;both:Score;onlyA:Score;onlyB:Score;neither:Score;gap:number} }
type Card = Score & { id:string; masters:number; previous?:number; previousWins?:number }
type Page<T> = { items:T[]; page:number; total:number }

const props = defineProps<{ report:BalanceReport; scope:BalanceScope; name:(id:string)=>string; tab:string }>()
defineEmits<{ card:[id:string]; master:[id:string]; masterCards:[id:string] }>()
const study = shallowRef<Study>()
const source = shallowRef<Source>()
const selected = ref('')
const active = computed(()=>study.value?.masters.find(x=>x.masterId===selected.value))
const builds = shallowRef<Page<Build>>()
const pairs = shallowRef<Page<Pair>>()
const cards = shallowRef<Page<Card>>()
const mode = ref<'builds'|'combinations'>('builds')
const page = computed(()=>cards.value || pairs.value || builds.value)
const busy = ref(false)
const error = ref('')
const min = computed(()=>props.report.minimum)
const samples = computed(()=>props.report.environment.samples)
const tempo = computed(()=>study.value?.tempo)
const oldN = computed(()=>study.value?.before?.environment?.samples || 0)
const block = computed(()=>comparisonBlock(props.report,study.value?.before || {},
  (Date.parse(props.scope.to)-Date.parse(props.scope.from))/86400000+1,min.value))
const score = (s:Score)=>percent(rate(s.wins,s.n,min.value))+' · '+s.wins+'胜 / '+s.n+'份'
function diff(a:Score,b:Score) {
  return Math.min(a.n,b.n)>=min.value ? points(a.wins/a.n-b.wins/b.n) : '样本不足'
}
function shift(n:number,prev?:number) {
  if(block.value || !oldN.value || !prev || Math.min(n,prev)<min.value) return '—'
  return points(n/samples.value-prev/oldN.value)
}
function previousCarried(c:Card) {
  if (block.value || c.previous==null || c.previousWins==null || c.n<min.value) return null
  return rate(c.previousWins,c.previous,min.value)
}
function reversal(o:Opponent) {
  if(Math.min(o.first.n,o.second.n)<min.value) return false
  const a=o.first.wins/o.first.n, b=o.second.wins/o.second.n
  return Math.max(a,b)>=.55 && Math.min(a,b)<=.45
}
const order = ref('')
const coreOrder = ref('')
const opponentOrder = ref('')
const tierOrder = ref('')
const win = (s:Score)=>rate(s.wins,s.n,min.value)
const oldMetrics = computed<Record<string,string>>(()=>block.value ? {} as Record<string,string> :
  {'usage-change':props.tab==='单卡热度'?'收录变化':'使用变化','win-change':props.tab==='单卡热度'?'携带胜率变化':'非镜像胜率变化'})
const changes = computed(()=>study.value?.masters.map(m=>{
  const old = study.value?.before?.masters.find(x=>x.masterId===m.masterId)
  const prior = old ? { n:old.nonMirror, wins:old.wins } : null
  const delta = !block.value && prior ? diff(m.nonMirror,prior) : '—'
  const reasons:string[]=[]
  if(!block.value && old && Math.min(old.samples,m.score.n)>=min.value &&
      m.score.n/samples.value-old.samples/oldN.value>=.05) reasons.push('使用上升')
  if(!block.value && prior && Math.min(prior.n,m.nonMirror.n)>=min.value &&
      Math.abs(m.nonMirror.wins/m.nonMirror.n-prior.wins/prior.n)>=.05) reasons.push('非镜像胜率波动')
  if(Math.min(m.first.n,m.second.n)>=min.value && Math.abs(m.first.wins/m.first.n-m.second.wins/m.second.n)>=.1)
    reasons.push('先后手差大')
  if(m.score.n>=min.value && m.known>=m.score.n*.8 && m.peak>m.known*.25) reasons.push('玩家集中')
  if(m.score.n>=min.value && m.head.n/m.score.n>=.6) reasons.push('构筑集中')
  if(m.nonMirror.n>=min.value && m.nonMirror.wins && m.contribution/m.nonMirror.wins>=.6) reasons.push('胜场集中')
  return { m,old,prior,delta,reasons }
}) || [])
const rankedChanges = computed(()=>rankRows(changes.value,order.value,{
  samples:x=>x.m.score.n, win:x=>win(x.m.nonMirror),
  'usage-change':x=>!block.value && oldN.value && x.old && Math.min(x.old.samples,x.m.score.n)>=min.value
    ? x.m.score.n/samples.value-x.old.samples/oldN.value : null,
  'win-change':x=>!block.value && x.prior && Math.min(x.m.nonMirror.n,x.prior.n)>=min.value
    ? win(x.m.nonMirror)!-win(x.prior)! : null,
  diff:x=>Math.min(x.m.first.n,x.m.second.n)>=min.value ? win(x.m.first)!-win(x.m.second)! : null,
  head:x=>x.m.head.n/x.m.score.n
}))
const diversity = computed(()=>rankRows(study.value?.masters || [],order.value,{
  variants:m=>m.variants, qualified:m=>m.qualified, favored:m=>m.favored, unfavored:m=>m.unfavored
}))
const core = computed(()=>rankRows(source.value?.core || [],coreOrder.value,{n:c=>c.n,copies:c=>c.copies/c.n}))
const opponents = computed(()=>rankRows(source.value?.opponents || [],opponentOrder.value,{
  wins:o=>o.score.wins, samples:o=>o.score.n, win:o=>win(o.score), first:o=>win(o.first), second:o=>win(o.second)
}))
const tiers = computed(()=>rankRows(source.value?.tiers || [],tierOrder.value,{samples:t=>t.score.n,win:t=>win(t.score)}))
function reorder(value:string) {
  order.value=value
  void load(1)
}
let ticket = 0
let pending:AbortController|undefined
let retryPage = 1
async function load(index=1) {
  pending?.abort()
  pending=new AbortController()
  const signal=pending.signal
  retryPage=index
  const request=++ticket
  error.value=''
  source.value=undefined
  builds.value=undefined
  pairs.value=undefined
  cards.value=undefined
  busy.value=true
  const fetchGroup=<T,>(group:string)=>adminApi.balanceResearch<T>(props.scope,group,index,props.report.snapshot,sortParams(order.value),signal)
  try {
    if(!study.value) {
      const data = await fetchGroup<Study>('research')
      if(ticket!==request) return
      if(data.tempo.matches!==props.report.environment.matches ||
          data.masters.reduce((sum,m)=>sum+m.score.n,0)!==props.report.environment.identifiedMasters)
        throw Error('样本范围已变化，请刷新总览')
      study.value=data
    }
    if(props.tab==='主宰分析' && selected.value){
      const value=await fetchGroup<Source>('source:'+selected.value)
      if(ticket===request && value.masterId===selected.value) source.value=value
    } else if(props.tab==='构筑与组合' && mode.value==='builds'){
      const value=await fetchGroup<Page<Build>>('builds')
      if(ticket===request) builds.value=value
    } else if(props.tab==='构筑与组合'){
      const value=await fetchGroup<Page<Pair>>('combinations')
      if(ticket===request) pairs.value=value
    } else if(props.tab==='单卡热度'){
      const value=await fetchGroup<Page<Card>>('card-trends')
      if(ticket===request) cards.value=value
    }
  } catch(cause) {
    if(ticket===request) error.value=cause instanceof Error ? cause.message : '暂时无法读取观察数据'
  } finally { if(ticket===request) busy.value=false }
}
watch([()=>props.report,()=>props.tab,mode],([now],[old])=>{
  if(now!==old) study.value=undefined
  selected.value=''
  order.value=''
  void load()
},{immediate:true})
onBeforeUnmount(()=>{ ticket++;pending?.abort() })
</script>

<template>
  <section class="research" data-l12-tool>
    <p v-if="error" role="alert">{{ error }} <button @click="load(retryPage)">重试观察</button></p>
    <p v-if="busy" role="status">正在读取服务器摘要…</p>
    <template v-if="study && tempo">
      <template v-if="tab==='主宰分析'">
        <h3>主宰变化与强度来源</h3>
        <p>默认按使用份数排序。环比取紧邻的上一个等长周期。胜率与差值每组至少 {{ min }} 份，— 表示缺少可比数据。</p>
        <p v-if="block" class="warn">暂不计算环比 · {{ block }}</p>
        <details>
          <summary>来源提示口径</summary>
          环比使用上升或非镜像胜率变化至少 5 个百分点，先后手胜率相差至少 10 个百分点。单一牌表占比或单一对手贡献的非镜像胜场占比至少 60%，已知玩家覆盖至少 80% 且单人占其中超过 25%。以上均为复核提示。
        </details>
        <AnalyticsSort label="主宰变化" v-model="order" :options="{samples:'使用份数',win:'非镜像胜率',...oldMetrics,diff:'先后手差',head:'头部构筑占比'}"/>
        <template v-for="{m,old,prior,delta,reasons} in rankedChanges" :key="m.masterId">
          <div class="master-row">
            <button class="line" :aria-expanded="selected===m.masterId" @click="selected=selected===m.masterId?'':m.masterId;load()">
              <span><b><AnalyticsCard :id="m.masterId" :name="name(m.masterId)"/> {{ selected===m.masterId?'−':'＋' }}</b> 使用 {{ percent(m.score.n/samples) }} · {{ m.score.n }} 份
                <small class="warn" v-if="reasons.length">{{ reasons.join(' · ') }}</small>
                <small>上期 {{ old && oldN?percent(old.samples/oldN):'—' }} · 变化 {{ shift(m.score.n,old?.samples) }}</small></span>
              <span>非镜像 {{ score(m.nonMirror) }}
                <small>上期 {{ prior?score(prior):'—' }} · 变化 {{ delta }}</small></span>
              <span>先手减后手 {{ diff(m.first,m.second) }}
                <small>头部构筑 {{ percent(m.head.n/m.score.n) }} · 单人最高 {{ percent(m.peak/m.known) }}</small></span>
              <span :class="{warn:m.opponents===1 || reasons.length>0}">
                {{ m.opponents===1?'仅一种对手':m.opponents+' 种非镜像对手' }}
                <small v-if="m.top && m.nonMirror.wins">对 <AnalyticsCard :id="m.top" :name="name(m.top)"/> 贡献 {{ m.contribution }}/{{ m.nonMirror.wins }} 胜</small>
              </span>
            </button>
            <button :aria-label="'查看'+name(m.masterId)+'构筑单卡'" @click="$emit('masterCards',m.masterId)">看单卡</button>
          </div>
          <article v-if="source?.masterId===m.masterId && active===m">
            <h4><AnalyticsCard :id="m.masterId" :name="name(m.masterId)"/> · 含镜像 {{ score(m.score) }} · 平均 {{ asDuration(m.seconds) }}</h4>
            <p>先手 {{ score(m.first) }}　后手 {{ score(m.second) }}</p>
            <p>已知 {{ m.players }} 人 / {{ m.known }} 份 · 按玩家等权 {{ percent(m.known>=min ? m.playerRate:null) }} · 未知 {{ m.score.n-m.known }} 份不参与等权</p>
            <p>{{ m.variants }} 套构筑 · 最常用{{ m.tied?'（并列取一套）':'' }} {{ score(m.head) }} · 去除后 {{ score(m.rest) }} · 相对全部 {{ diff(m.rest,m.score) }}</p>
            <AnalyticsDeck label="头部构筑的主牌">
              <button v-for="id in source.headCards" :key="id" @click="$emit('card',id)"><AnalyticsCard :id="id" :name="name(id)"/></button>
            </AnalyticsDeck>
            <h4>最常收录的主牌</h4>
            <AnalyticsSort label="常用主牌" v-model="coreOrder" :options="{n:'收录率',copies:'平均张数'}"/>
            <button v-for="c in core" :key="c.id" @click="$emit('card',c.id)"><AnalyticsCard :id="c.id" :name="name(c.id)"/> {{ percent(c.n/m.score.n) }} · 均 {{ (c.copies/c.n).toFixed(1) }} 张</button>
            <h4>开局前段位 · 含镜像</h4>
            <AnalyticsSort label="开局段位" v-model="tierOrder" :options="{samples:'样本数',win:'胜率'}"/>
            <p v-for="t in tiers" :key="t.label">{{ t.label }}　{{ score(t.score) }} · 相对全部 {{ t.label==='未知'?'—':diff(t.score,m.score) }}</p>
            <h4>非镜像对手 · 默认按贡献胜场排序</h4>
            <AnalyticsSort label="非镜像对手" v-model="opponentOrder" :options="{wins:'贡献胜场',samples:'样本数',win:'胜率',first:'先手胜率',second:'后手胜率'}"/>
            <p v-for="o in opponents" :key="o.masterId"><AnalyticsCard :id="o.masterId" :name="name(o.masterId)"/>　{{ score(o.score) }} · 先手 {{ score(o.first) }} · 后手 {{ score(o.second) }} <b v-if="reversal(o)" class="warn">先后手优劣反转</b></p>
            <button @click="$emit('master',m.masterId)">查看主宰详情 ↗</button>
          </article>
        </template>
      </template>
      <template v-if="tab==='环境与节奏'">
        <h3>多样性与克制</h3>
        <p>{{ study.masters.length }} 名主宰 · {{ study.variants }} 套完整构筑 · 出现 {{ study.cards }} 种主牌 · 镜像 {{ tempo.mirrors }}/{{ tempo.matches }} 局（{{ percent(tempo.mirrors/tempo.matches) }}）</p>
        <p>前五套达标构筑占比 {{ percent(study.topFive==null?null:study.topFive/samples) }} · 不足五套时不显示。按主宰和完整牌表区分。</p>
        <p>非镜像对阵至少 {{ min }} 份，胜率 ≥55% 计优势，≤45% 计劣势。点开主宰分析可查看具体对手。</p>
        <AnalyticsSort label="多样性与克制" v-model="order" :options="{variants:'构筑数',qualified:'达标对手',favored:'优势对手',unfavored:'劣势对手'}"/>
        <div v-for="m in diversity" :key="m.masterId" class="line">
          <b><AnalyticsCard :id="m.masterId" :name="name(m.masterId)"/></b><span>{{ m.variants }} 套构筑</span><span>达标对手 {{ m.qualified }}/{{ m.opponents }}</span>
          <span :class="{warn:m.qualified>=3 && (!m.unfavored || m.unfavored*2>m.qualified)}">优势 {{ m.favored }} · 劣势 {{ m.unfavored }}</span>
        </div>
        <h3>对局节奏 · 每局只计一次</h3>
        <p>时长中位数 {{ asDuration(tempo.median) }} · 不足 5 分钟 {{ tempo.short }} 局 · 至少 20 分钟 {{ tempo.long }} 局 · 时长未知 {{ tempo.matches-tempo.timed }} 局</p>
        <p>投降 {{ tempo.concessions }} 局 · 前 3 回合 {{ tempo.early }} 局 · 投降回合未知 {{ tempo.concessions-tempo.known }} 局</p>
        <p>平均结束回合 {{ tempo.averageRound?.toFixed(1) ?? '—' }} · 已知 {{ tempo.roundSamples }} 局 · 未知 {{ tempo.matches-tempo.roundSamples }} 局</p>
        <div v-for="r in tempo.rounds" :key="r.round" class="bar">
          <span>{{ r.round }}{{ r.round===20?'+':'' }} 回合</span><meter :value="r.n" :max="tempo.roundSamples"/>{{ r.n }} 局
        </div>
      </template>
      <template v-if="tab==='构筑与组合'">
        <button :aria-pressed="mode==='builds'" @click="mode='builds'">完整构筑</button>
        <button :aria-pressed="mode==='combinations'" @click="mode='combinations'">双卡候选 · {{ study.combinations }}</button>
        <template v-if="mode==='builds'">
          <p>共 {{ study.variants }} 套完整牌表，按主宰与各区卡牌张数区分。以下为至少 {{ min }} 份的构筑，默认按使用量排序。</p>
          <AnalyticsSort label="完整构筑" :model-value="order" @update:model-value="reorder"
            :options="{samples:'使用量','win-rate':'胜率',players:'已知玩家数',seconds:'平均时长'}"/>
          <article v-for="(d,i) in builds?.items" :key="i">
            <h4><AnalyticsCard :id="d.masterId" :name="name(d.masterId)"/>　{{ score(d.score) }} · 占环境 {{ percent(d.score.n/samples) }}</h4>
            <p>{{ d.players }} 名已知玩家 · 平均 {{ asDuration(d.seconds) }}</p>
            <span v-for="o in d.opponents" :key="o.masterId">对 <AnalyticsCard :id="o.masterId" :name="name(o.masterId)"/> {{ score(o.score) }}　</span>
            <AnalyticsDeck label="查看完整构筑">
              <button v-for="c in d.cards" :key="c.section+c.cardId" @click="$emit('card',c.cardId)">{{ c.section==='main'?'主牌':c.section==='morale'?'士气':c.section==='special'?'特殊区':c.section }} · <AnalyticsCard :id="c.cardId" :name="name(c.cardId)"/> ×{{ c.quantity }}</button>
            </AnalyticsDeck>
          </article>
        </template>
        <template v-else>
          <p>同一主宰内，四组各至少 {{ min }} 份，双带胜率比其余三组中最高值至少高 5 个百分点。仅为关联筛查，尚未校正玩家、构筑和多重比较。</p>
          <AnalyticsSort label="双卡候选" :model-value="order" @update:model-value="reorder"
            :options="{gap:'双卡优势',samples:'同时携带份数','win-rate':'同时携带胜率'}"/>
          <article v-for="{masterId,pair:p} in pairs?.items" :key="masterId+p.a+p.b">
            <h4><AnalyticsCard :id="masterId" :name="name(masterId)"/> · {{ points(p.gap) }}</h4>
            <button @click="$emit('card',p.a)">A · <AnalyticsCard :id="p.a" :name="name(p.a)"/></button>
            <button @click="$emit('card',p.b)">B · <AnalyticsCard :id="p.b" :name="name(p.b)"/></button>
            <p>同时带 {{ score(p.both) }}　只带 A {{ score(p.onlyA) }}　只带 B {{ score(p.onlyB) }}　均不带 {{ score(p.neither) }}</p>
            <p>带 A 时携带 B {{ percent(p.both.n/(p.both.n+p.onlyA.n)) }} · 带 B 时携带 A {{ percent(p.both.n/(p.both.n+p.onlyB.n)) }}</p>
          </article>
        </template>
      </template>
      <template v-if="tab==='单卡热度'">
        <h3>主牌收录与使用广度</h3>
        <p>默认按收录份数排序，同一份构筑多张只计一次。每位主宰至少 {{ min }} 份才计入覆盖数。未核对可携带范围。</p>
        <p v-if="block" class="warn">暂不计算环比 · {{ block }}</p>
        <AnalyticsSort label="单卡热度" :model-value="order" @update:model-value="reorder"
          :options="{samples:'收录率 / 样本数','win-rate':'携带胜率',...oldMetrics,masters:'覆盖主宰数'}"/>
        <button v-for="c in cards?.items" :key="c.id" class="line" @click="$emit('card',c.id)">
          <b><AnalyticsCard :id="c.id" :name="name(c.id)"/></b>
          <span>收录 {{ percent(c.n/samples) }} <small>上期 {{ oldN && c.previous!=null?percent(c.previous/oldN):'—' }} · {{ shift(c.n,c.previous) }}</small></span>
          <span>携带 {{ score(c) }}
            <small v-if="previousCarried(c)!=null">上期 {{ percent(previousCarried(c)) }} · 变化 {{ points(c.wins/c.n-previousCarried(c)!) }}</small>
            <small v-else>暂无可比的上期携带胜率</small>
            <small class="warn" v-if="c.n>=min && c.n/samples>=.2 && c.wins/c.n<=.45">高收录 · 低胜率</small>
            <small class="warn" v-if="!block && oldN && c.n>=min && c.previous && c.previous>=min && c.n/samples-c.previous/oldN>=.05">收录上升至少 5 个百分点</small>
          </span>
          <span>覆盖 {{ c.masters }} 名达标主宰</span>
        </button>
      </template>
      <p v-if="page && !page.total">本期没有符合条件的记录。</p>
      <footer v-else-if="page">
        <button :disabled="page.page===1" @click="load(page.page-1)">上一页</button>
        {{ page.total }} 条 · 第 {{ page.page }}/{{ Math.ceil(page.total/10) }} 页
        <button :disabled="page.page*10>=page.total" @click="load(page.page+1)">下一页</button>
      </footer>
    </template>
  </section>
</template>

<style scoped>
.research{background:#101f2b;border:1px solid #344b59;border-radius:12px;padding:14px;overflow-wrap:anywhere}
.research h3,.research h4{margin:8px 0;color:#f6e3b9}
.research p,small{color:#bfd2da;line-height:1.7;margin:6px 0}
small{display:block;font-size:13px}
button{background:#142b37;border:1px solid #41606d;color:inherit;border-radius:7px;padding:8px;margin:2px;max-width:100%;font:inherit;white-space:normal;cursor:pointer}
button:disabled{opacity:.55;cursor:default}
button:hover,button[aria-pressed=true],button[aria-expanded=true]{background:#204754;border-color:#70b9b5}
.master-row{display:grid;grid-template-columns:minmax(0,1fr) auto;align-items:center;gap:6px}
.line{display:grid;width:100%;text-align:left;grid-template-columns:repeat(4,minmax(0,1fr));gap:8px;align-items:center;padding:10px 6px;border-bottom:1px solid #314855;margin:3px 0}
article{background:#0d1a24;padding:12px;margin:6px 0;border-left:3px solid #6ecdc3}
.warn{color:#ffcf83}
summary{cursor:pointer;color:#a0e6de}
footer{display:flex;gap:6px;align-items:center;flex-wrap:wrap;justify-content:center}
.bar{display:grid;grid-template-columns:78px minmax(0,1fr) 62px;align-items:center;gap:10px}
meter{width:100%}
@media(max-width:980px){.line{grid-template-columns:repeat(2,minmax(0,1fr))}}
@media(max-width:600px){.line{grid-template-columns:minmax(0,1fr);gap:3px}.research,article{padding:8px}.bar{gap:3px}.line small{margin:0}}
</style>
