<script setup lang="ts">
import { ref, computed, onMounted } from 'vue'
import CardChoiceField from '../CardChoiceField.vue'
import { adminSample, getEffectiveOperationsPolicy } from '../platform'
import type { DeckCard } from '../decks'
import { stat, threshold, atPreviousCap, readPlans, type LabReport, type Limit } from './balanceLab'
const props=defineProps<{plans:Limit[][];cards:DeckCard[];masters:DeckCard[];name:(id:string)=>string;report?:LabReport}>()
const emit=defineEmits<{update:[plans:Limit[][]]}>()
const card=ref(''),master=ref(''),copies=ref(2),index=ref(0),error=ref('')
const current=ref<Limit[]>(),policy=ref('当前规则未读取')
onMounted(async()=>{
  if(adminSample.info){policy.value='固定样本不读取正式规则';return}
  try{
    const p=await getEffectiveOperationsPolicy()
    current.value=p.cardRestrictions.map(t=>({card:t.cardId,master:t.masterId||'',copies:t.maxCopies,excludedMasterIds:t.excludedMasterIds}))
    policy.value='现行规则 v'+p.version+'，仅供参考'
  }catch{policy.value='现行规则不可用'}
})
const printed=computed(()=>props.cards.find(c=>c.id===card.value)?.deckLimit??3)
function reference(rule:Limit){
  const n=current.value?Math.min(threshold(rule.master,rule.card,current.value),props.cards.find(c=>c.id===rule.card)?.deckLimit??3):null
  return n!=null&&n<rule.copies?n:rule.copies===3?2:null
}
const match=(r:Limit)=>r.master===master.value&&r.card===card.value
const existing=computed(()=>props.plans[index.value]?.find(match))
function assign(i:number,rules:Limit[]){
  emit('update',props.plans.map((p,j)=>j===i?rules:p))
}
function add(){
  if(!card.value)return
  const list=(props.plans[index.value]||[]).filter(x=>!match(x))
  if(list.length>=12)return
  assign(index.value,[...list,{master:master.value,card:card.value,copies:copies.value}])
}
function save(){
  const link=document.createElement('a')
  link.href=URL.createObjectURL(new Blob([JSON.stringify({v:1,plans:props.plans})],{type:'application/json'}))
  link.download='十二军团-禁限草案.json'
  link.click();setTimeout(()=>URL.revokeObjectURL(link.href),1000)
}
async function restore(e:Event){
  const target=e.target as HTMLInputElement,file=target.files?.[0]
  if(!file)return
  error.value=''
  try{
    if(file.size>16384)throw Error()
    const plans=readPlans(await file.text(),props.masters,props.cards)
    if(!props.plans.some(p=>p.length)||confirm('要覆盖当前三套草案吗？'))emit('update',plans)
  }catch{error.value='草案无效，请核对版本、卡池、重复规则与文件大小（最大 16 KB）'}
  finally{target.value=''}
}
</script>
<template>
  <div class="lab">
    <p>每套最多 12 条。只检查列出的规则，同卡主宰专属优先于全局。{{policy}}，不会自动合并或发布。若需保留全局规则的例外，请一并录入。</p>
    <div class="tools">
      <select v-model.number="index" aria-label="编辑草案"><option v-for="i in 3" :key="i" :value="i-1">方案 {{i}}</option></select>
      <CardChoiceField v-model="master" label="适用主宰" placeholder="全局" :cards="masters" compact/>
      <CardChoiceField v-model="card" label="主牌" placeholder="选择主牌" :cards="cards" compact/>
      <span v-if="current&&card">当前{{master?'有效':'全局'}}上限 {{Math.min(printed,threshold(master,card,current))}}</span>
      <span v-if="!master && card && current?.find(r=>r.card===card&&!r.master)?.excludedMasterIds?.length">
        通用例外 · {{ current.find(r=>r.card===card&&!r.master)?.excludedMasterIds?.map(name).join('、') }}（专属规则优先）
      </span>
      <select v-model.number="copies" aria-label="拟定张数"><option v-for="n in [0,1,2,3]" :value="n" :key="n">{{n?'限 '+n:'禁止'}}</option></select>
      <span v-if="card&&copies>printed">卡面上限仍为 {{printed}}</span><button :disabled="!card||(!existing&&plans[index]!.length>=12)" @click="add">{{existing?'更新':'加入'}}</button>
      <button @click="save">保存草案</button><label>导入 <input type="file" accept=".json" @change="restore"></label>
    </div>
    <p v-if="error" role="alert">{{error}}</p>
    <div class="plans"><article v-for="(plan,i) in plans" :key="i">
      <h4>方案 {{i+1}}　{{plan.length}} / 12</h4>
      <button v-for="(r,j) in plan" :key="j" @click="assign(i,plan.filter((_,k)=>k!==j))">{{r.master?name(r.master):'全局'}} · {{name(r.card)}} × {{r.copies}}　移除</button>
      <p v-if="!plan.length">未添加规则</p>
      <template v-else-if="report?.plans[i]">
        <p>受影响 {{report.plans[i]!.total.n}} / {{report.selected-report.missing}} 份<br>{{report.plans[i]!.total.players}} 人 · {{report.plans[i]!.decks}} 套 · 需替换 {{report.plans[i]!.replacements}} 张</p>
        <template v-for="(rule,j) in plan" :key="'ref'+j">
          <p v-if="rule.master&&reference(rule)!=null">{{name(rule.master)}} · {{name(rule.card)}}<br>历史带 {{reference(rule)}} 张　{{stat(atPreviousCap(report,rule,reference(rule)!))}} 出场胜率</p>
        </template>
        <details v-for="b in report.plans[i]!.breakdown" :key="b.master">
          <summary>{{name(b.master)}} · {{b.score.n}} 份</summary>
          <p>{{b.score.players}} 人 · {{b.decks}} 套 · 原胜场 {{stat(b.score)}}</p>
          <p>同主宰合规组常带　{{b.alternatives.map(a=>name(a.id)+' '+a.n+' 份').join('、')||'无对照'}}</p>
        </details>
      </template>
    </article></div>
    <p>按历史排位每次出场计算替换量，同一份只计一次。玩家按已知账号去重，套数按主宰及各区完整构筑去重。常带卡仅作备选线索。专属放宽显示现行上限组的胜场 / 份数与胜率。限 3 且未识别到更低上限时以 2 张作参考。当前规则可能与历史不同。放宽上限无法从旧构筑推算新采用率与胜率。</p>
  </div>
</template>
<style scoped src="./balanceLab.css"></style>
