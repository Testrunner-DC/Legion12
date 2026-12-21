<script setup lang="ts">
import { computed, ref, shallowRef, onMounted, onBeforeUnmount, watch } from 'vue'
import { adminApi, adminSample, hasPermission } from '../platform'
import { MAIN_DECK_TYPES, isDerivedSpecialCard, type DeckCard } from '../decks'
import CardChoiceField from '../CardChoiceField.vue'
import AnalyticsCard from './AnalyticsCard.vue'
import LabLimits from './LabLimits.vue'
import LabBreakdown from './LabBreakdown.vue'
import type { BalanceScope } from './balanceOverview'
import { compare, gap, percent, points, ratio, reviewText, stat, warnings, type LabOptions, type LabReport, type Limit } from './balanceLab'

const props=defineProps<{scope:BalanceScope;catalog:Map<string,DeckCard>;expected:number}>()
const emit=defineEmits<{card:[id:string]}>()
const cards=computed(()=>[...props.catalog.values()].filter(c=>MAIN_DECK_TYPES.has(c.cardType)&&!isDerivedSpecialCard(c)))
const masters=computed(()=>[...props.catalog.values()].filter(c=>c.cardType==='master'&&c.id!=='S01-02M2'))
const name=(id:string)=>props.catalog.get(id)?.nameZh||id
const view=ref('环境')
const filter=ref<LabOptions>({master:'',opponent:'',exclude:[],initiative:0,top:4,field:'all',experience:0,tier:'',sameTier:false,mirrors:false,focus:[],plans:[[],[],[]],details:false})
const exclude=ref(''), slots=ref(['','',''])
const low=ref(40),high=ref(60),min=ref(Math.max(30,props.scope.minimumSample))
const significant=ref(false)
const priorScope=ref({...props.scope,from:'',to:'',seasonId:'',effectVersion:'all'})
const change=ref(''),period=ref(false)
const result=shallowRef<LabReport>(),previous=shallowRef<LabReport>(),tiers=ref<string[]>([])
const busy=ref(false),message=ref(''),priorError=ref('')
const conditions=computed(()=>JSON.stringify({...filter.value,focus:slots.value.filter(Boolean)}))
const priorKey=computed(()=>JSON.stringify([period.value,priorScope.value]))
let serial=0
let pending:AbortController|undefined
function clear(){
  pending?.abort()
  serial++;result.value=previous.value=undefined;busy.value=false;message.value=priorError.value=''
}
watch([conditions,priorKey],clear,{flush:'sync'})
onBeforeUnmount(clear)
async function run(){
  clear()
  pending=new AbortController()
  const signal=pending.signal
  const request=serial, o:LabOptions=JSON.parse(conditions.value)
  if(!hasPermission('admin.analytics.read'))return
  if(!Number.isInteger(o.top)||!Number.isInteger(o.experience)||new Set(o.focus).size!==o.focus.length){message.value='请核对热门数量、熟练场次和重复单卡';return}
  if(period.value&&(!priorScope.value.from||!priorScope.value.to||priorScope.value.to<priorScope.value.from)){message.value='请填写完整对照期';return}
  busy.value=true
  const current=()=>request===serial&&hasPermission('admin.analytics.read')
  try{
    const data=await adminApi.balanceLab(props.scope,o,signal)
    if(!current())return
    if(!Array.isArray(data.masters)||!Array.isArray(data.plans))throw Error('当前服务端暂不支持禁限研究')
    result.value=data; tiers.value=data.tiers
    if(period.value){
      const prior=await adminApi.balanceLab(priorScope.value,{...o,details:false},signal)
      if(current())previous.value=prior
    }
  }catch(error){
    if(current())(result.value?priorError:message).value=error instanceof Error?error.message:'读取失败，请缩小范围后重试'
  }finally{if(current())busy.value=false}
}
onMounted(run)
const invalid=computed(()=>![min.value,low.value,high.value].every(Number.isFinite)||!Number.isInteger(min.value)||min.value<1||min.value>10000||low.value<0||high.value>100||low.value>=high.value)
const alerts=computed(()=>warnings(result.value?.masters||[],min.value,low.value,high.value))
const previousMaster=(id:string)=>previous.value?.masters.find(m=>m.master===id)
const sort=ref('差值'),kind=ref('3'),term=ref(''),page=ref(1),enough=ref(false)
const rows=computed(()=>{
  const base=result.value?.cards||[]
  return base.filter(r=>!term.value||(name(r.id)+r.id).toLowerCase().includes(term.value.trim().toLowerCase()))
    .map(r=>compare(r,kind.value)).filter(r=>!enough.value||Math.min(r.a.n,r.b.n)>=min.value)
    .filter(r=>!significant.value||!['3','carry'].includes(kind.value)||(r.test?.q!=null&&r.test.q<.05&&(r.test.delta??0)>0&&r.test.plus>r.test.minus&&Math.min(r.a.n,r.b.n)>=min.value))
    .sort((a,b)=>{
      const metric=(r:typeof a)=>sort.value==='差值'?r.change:sort.value==='去最高频'?r.omit:sort.value==='严格人数'?r.test?.players:sort.value==='前组份数'?r.a.n:r.test?.q==null?null:-r.test.q
      return (metric(b)??-Infinity)-(metric(a)??-Infinity)
    })
})
watch([rows,min],()=>page.value=1)

const changes=computed(()=>{
  const old=new Map(previous.value?.cards.map(c=>[c.master+'/'+c.id,c]))
  return (result.value?.cards||[]).map(r=>{
    const before=old.get(r.master+'/'+r.id)
    const now=compare(r,kind.value),then=before?compare(before,kind.value):undefined
    return {now,then,diff:gap(ratio(now.a),ratio(then?.a))}
  }).filter(x=>x.diff!=null&&Math.min(x.now.a.n,x.then?.a.n||0)>=min.value)
    .sort((a,b)=>Math.abs(b.diff!)-Math.abs(a.diff!))
})
function inspectMaster(id:string){filter.value.master=id;view.value='张数';void run()}
function excludeMaster(){
  if(exclude.value&&!filter.value.exclude.includes(exclude.value))filter.value.exclude.push(exclude.value)
  exclude.value=''
}
function updatePlans(plans:Limit[][]){filter.value.plans=plans}
function exportReport(){
  if(!result.value||!hasPermission('admin.analytics.read'))return
  const context=[adminSample.info?'固定样本':'排位',JSON.stringify(props.scope),period.value?'对照 '+JSON.stringify(priorScope.value)+' '+change.value:'',priorError.value].join(' ')
  const text=reviewText(result.value,JSON.parse(conditions.value),context,name,min.value,low.value,high.value,previous.value)
  const link=document.createElement('a')
  link.href=URL.createObjectURL(new Blob([text],{type:'text/markdown;charset=utf-8'}))
  link.download='十二军团-平衡复盘-'+result.value.generated.slice(0,10)+'.md'
  link.click();setTimeout(()=>URL.revokeObjectURL(link.href),1000)
}
const masterRows=computed(()=>[...(result.value?.masters||[])].sort((a,b)=>ratio(b.all)!-ratio(a.all)!))
const health=computed(()=>{
  const r=result.value
  if(!r?.selected)return ''
  const top=masterRows.value.map(m=>m.all.n).sort((a,b)=>b-a).slice(0,3).reduce((s,n)=>s+n,0)
  return '出场前三占 '+percent(top/r.selected)+' · 实际主牌 '+new Set(r.cards.map(c=>c.id)).size+' 种 · 完整构筑 '+r.masters.reduce((s,m)=>s+m.decks,0)+' 套'
})
</script>

<template>
  <section class="lab" aria-label="禁限研究">
    <header><div><small>有效排位 · {{ scope.seasonId||'总览日期' }} · {{ scope.from }} — {{ scope.to }}</small><h3>禁限研究</h3></div>
      <button :disabled="busy||!result||invalid" @click="exportReport">导出复盘 .md</button></header>
    <p>沿用总览日期、版本及排除条件，按当前记录重算。热门按筛选前的主宰出场排序。默认剔除内战。研究条件变动后请重新计算。</p>
    <div class="tools">
      <CardChoiceField v-model="filter.master" label="主宰" placeholder="全部" :cards="masters" compact/>
      <CardChoiceField v-model="filter.opponent" label="对手" placeholder="全部" :cards="masters" compact/>
      <label>热门前 <input type="number" min="0" max="32" v-model.number="filter.top"></label>
      <select v-model="filter.field" aria-label="对手范围"><option value="all">全体对手</option><option value="hot">热门对手</option><option value="rest">非热门对手</option></select>
      <select v-model.number="filter.initiative" aria-label="先后手"><option :value="0">全部手序</option><option :value="1">先手</option><option :value="2">后手</option></select>
      <label><input type="checkbox" v-model="filter.mirrors">含内战</label>
    </div>
    <details><summary>玩家分层、排除对手与观察线</summary>
      <div class="tools">
        <label>赛前段位 <select v-model="filter.tier"><option value="">全部</option><option v-for="t in tiers" :key="t">{{t}}</option></select></label>
        <label><input type="checkbox" v-model="filter.sameTier">双方同段位，排除未知与定级</label>
        <label>所选期间此前使用本主宰 ≥ <input type="number" min="0" max="10000" v-model.number="filter.experience"> 场</label>
        <CardChoiceField v-model="exclude" label="排除对手" placeholder="选主宰" :cards="masters" compact/>
        <button @click="excludeMaster" :disabled="!exclude">加入排除</button>
        <button v-for="id in filter.exclude" :key="id" @click="filter.exclude=filter.exclude.filter(k=>k!==id)">{{name(id)}} ×</button>
      </div>
      <div class="tools"><label>观察下限 % <input type="number" v-model.number="low" min="0" max="100"></label>
        <label>上限 % <input type="number" v-model.number="high" min="0" max="100"></label>
        <label>每组样本 ≥ <input type="number" min="1" max="10000" v-model.number="min"></label>
      </div>
    </details>
    <p v-if="invalid" role="alert">请检查样本门槛及上下限（0 至 100）。</p><nav><button v-for="item in ['环境','张数','构筑与组合','战报与天灾','方案','历史复盘']" :key="item" :aria-pressed="item===view" @click="view=item">{{item}}</button></nav>
    <template v-if="view==='构筑与组合'||view==='战报与天灾'">
      <div class="tools"><CardChoiceField v-for="(_,i) in slots" :key="i" :model-value="slots[i]||''" @update:model-value="slots[i]=$event" :label="'主牌 '+(i+1)" placeholder="不限" :cards="cards" compact/>
      <label><input type="checkbox" v-model="filter.details">细查同时携带组的战报、用牌与天灾（最多 2,000 份）</label></div>
      <p>组合按所选顺序显示各卡张数。未选主牌时细查全部完整构筑。细查不会缩小其他页的样本。</p>
    </template>
    <LabLimits v-show="view==='方案'" :plans="filter.plans" :report="result" :cards="cards" :masters="masters" :name="name" @update="updatePlans"/>
    <div v-if="view==='历史复盘'" class="tools">
      <label><input type="checkbox" v-model="period">对比另一个时间段</label>
      <template v-if="period">
        <input type="date" v-model="priorScope.from" aria-label="对照开始"><input type="date" v-model="priorScope.to" aria-label="对照结束">
        <input v-model.trim="priorScope.seasonId" placeholder="对照赛季编号（可空）">
        <input v-model.trim="priorScope.effectVersion" placeholder="版本编号或 all">
        <input v-model="change" maxlength="240" placeholder="禁限生效日和同期变化">
      </template>
    </div>
    <div class="run"><button class="primary" :disabled="busy" @click="run">{{busy?'汇总中…':'重新计算'}}</button>
      <span v-if="result&&!invalid">{{result.matches}} 场 · {{result.selected}} 份 · 缺主牌 {{result.missing}} 份 · {{result.versions}} 个卡效版本</span>
      <span v-if="period">已启用历史对照</span><span v-if="filter.details">已启用战报细查</span>
    </div>
    <p v-if="message||priorError" role="alert">{{message||'对照读取失败 · '+priorError}}</p>
    <template v-if="result">
      <p v-if="result.scope!==expected" role="alert">重算前有 {{result.scope}} 份，与总览 {{expected}} 份不同。请核对迟到结算、主宰缺失和排除规则。</p>
      <p v-if="result.versions>1">跨版本只用于描述。严格对照按卡效版本分开。</p>
      <p v-if="!result.selected">该条件没有符合要求的排位样本。</p>
      <template v-else-if="view==='环境'">
        <p>{{health}} · 原范围内战 {{result.mirrors}} / {{result.scope}} 份 · 热门 {{result.hot.map(name).join('、')||'无'}}</p>
        <div class="alerts"><button v-for="a in alerts" :key="a.id" @click="inspectMaster(a.id)"><b>{{name(a.id)}}</b>　{{a.notes.join(' · ')}}</button></div>
        <div class="scroll"><table><thead><tr><th>主宰</th><th>胜场 / 场次</th><th>对热门</th><th>对其他</th><th>先手</th><th>后手</th><th>玩家</th><th>去最高频</th><th>去前三人</th><th>玩家等权</th><th>相对本人其他主宰</th><th>头部构筑</th><th>主牌种数</th></tr></thead>
        <tbody><tr v-for="m in masterRows" :key="m.master"><th><button @click="inspectMaster(m.master)"><AnalyticsCard :id="m.master" :name="name(m.master)" :url="catalog.get(m.master)?.imageUrl"/></button></th>
          <td v-for="(s,i) in [m.all,m.popular,m.rest,m.first,m.second]" :key="i" :class="{thin:s.n<min}">{{stat(s)}}</td>
          <td>{{m.all.players}}</td><td>{{stat(m.withoutOne)}}</td><td>{{stat(m.withoutThree)}}</td><td>{{percent(m.equal)}}</td>
          <td>{{points(m.personalDelta)}} · {{m.matched}} 人</td><td>{{m.topDeck}} / {{m.deckSamples}}</td><td>{{m.breadth}}</td>
        </tr></tbody></table></div>
        <p>点击主宰查看单卡。对照本人在同一筛选条件下使用其他主宰的胜率，按可比较玩家等权，差值单位为百分点。去最高频按本主宰出场次数剔除。灰色为样本不足。</p>
      </template>
      <template v-if="view==='张数'||view==='历史复盘'">
        <div class="tools"><select v-model="kind" aria-label="比较张数"><option value="3">3 张对 2 张</option><option value="2">2 张对 1 张</option><option value="1">1 张对 0 张</option><option value="carry">携带对未带</option></select>
          <template v-if="view==='张数'"><input type="search" v-model="term" placeholder="搜索单卡或编号">
          <select v-model="sort" aria-label="排序"><option v-for="k in ['差值','前组份数','去最高频','严格人数','校正 q']" :key="k">{{k}}</option></select>
          <label><input type="checkbox" v-model="enough">两组各满 {{min}} 份</label>
          <label v-if="kind==='3'||kind==='carry'"><input type="checkbox" v-model="significant">仅看两组达标、同人均差为正且正票过半（剔除平票，q &lt; 0.05）</label></template>
        </div>
      </template>
      <template v-if="view==='张数'">
        <p>差值为前组减后组，单位为百分点。各张数列显示胜场 / 份数、胜率及已知玩家数。点击卡牌进入原单卡详情，详情沿用日期、版本与结束原因，未带入本页额外筛选。</p>
        <div class="scroll"><table><thead><tr><th>主牌</th><th>主宰</th><th>差值</th><th>去最高频差</th><th v-for="i in 4" :key="i">{{i-1}} 张</th><th>同人差</th><th>严格玩家 / 份 · 正票 / 负票</th><th>校正 q</th></tr></thead>
          <tbody><tr v-if="!rows.length"><td colspan="11">没有符合当前筛选的单卡，证据不足不代表没有影响。</td></tr><tr v-for="r in rows.slice((page-1)*20,page*20)" :key="r.master+r.id"><th><button @click="emit('card',r.id)"><AnalyticsCard :id="r.id" :name="name(r.id)" :url="catalog.get(r.id)?.imageUrl"/></button></th><td>{{name(r.master)}}</td>
          <td :class="{thin:Math.min(r.a.n,r.b.n)<min}">{{points(r.change)}}</td><td>{{points(r.omit)}}</td>
          <td v-for="(s,i) in r.buckets" :key="i" :class="{thin:s.n<min}">{{stat(s)}}<small v-if="s.n">{{s.players}} 人</small></td>
          <td>{{points(r.test?.delta)}}</td><td>{{r.test?r.test.players+' / '+r.test.samples+' · '+r.test.plus+' / '+r.test.minus:'—'}}</td><td>{{r.test?.q?.toFixed(4)??'—'}}</td></tr></tbody>
        </table></div>
        <div class="tools"><button :disabled="page<=1" @click="page--">上一页</button>{{rows.length}} 项 · 第 {{page}} 页<button :disabled="page*20>=rows.length" @click="page++">下一页</button></div>
        <p>严格对照仅用于携带和 3 对 2。同一玩家、对手主宰、先后手、卡效版本组内比较，按两组份数乘积除以总份数加权，再按玩家等权。每人一票，平局不投票，双侧符号检验，按本次全部可检验项做 BH 校正。无对照显示 —。关联不足以预测调整结果。</p>
      </template>
      <LabBreakdown v-if="view==='构筑与组合'||view==='战报与天灾'" :report="result" :name="name" :focus="slots.filter(Boolean)" :builds="view==='构筑与组合'"/>
      <template v-if="view==='历史复盘'&&previous">
        <p>两期各按当时的出场排行分组。对照期热门 {{previous.hot.map(name).join('、')}}。请核对赛季、版本、时长及同期改动，不能直接归因于禁限。</p>
        <div class="scroll"><table><thead><tr><th>主宰或单卡前组</th><th>对照期</th><th>当前期</th><th>胜率差</th></tr></thead><tbody>
          <tr v-for="m in masterRows" :key="m.master"><th>{{name(m.master)}}</th><td>{{stat(previousMaster(m.master)?.all)}}</td><td>{{stat(m.all)}}</td><td>{{points(gap(ratio(m.all),ratio(previousMaster(m.master)?.all)))}}</td></tr>
          <tr v-for="x in changes.slice(0,20)" :key="x.now.id+x.now.master"><th>{{name(x.now.master)}} · {{name(x.now.id)}}</th><td>{{stat(x.then?.a)}}</td><td>{{stat(x.now.a)}}</td><td>{{points(x.diff)}}</td></tr>
        </tbody></table></div><p>单卡取两期前组各满 {{min}} 份的变化绝对值前 20 项。</p>
      </template>
    </template>
  </section>
</template>
<style scoped src="./balanceLab.css"></style>
