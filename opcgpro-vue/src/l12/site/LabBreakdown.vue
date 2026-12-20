<script setup lang="ts">
import { computed, ref } from 'vue'
import { family, percent, stat, type LabReport } from './balanceLab'
const props=defineProps<{report:LabReport;name:(id:string)=>string;focus:string[];builds:boolean}>()
const cutoff=ref(80)
const base=ref<Record<string,number>>({})
const families=computed(()=>props.report.masters.map(m=>{
  const team=family(m.variants,base.value[m.master]||0,cutoff.value)
  const core=Object.fromEntries(Object.keys(team[0]?.cards||{}).map(id=>[id,Math.min(...team.map(x=>x.cards[id]||0))]))
  const list=(cards:Record<string,number>,shared:Record<string,number>={})=>Object.entries(cards)
    .filter(([k,v])=>v>(shared[k]||0)).map(([k,v])=>props.name(k)+' ×'+(v-(shared[k]||0))).join('、')
  return {m,core:list(core),team:team.map(x=>({...x,diff:list(x.cards,core)}))}
}))
const d=computed(()=>props.report.details)
const usage=['opening','changed','redraw','draw','search','never','played','twice','three','twoInstances','threeInstances','activated','resolved','negated','fizzled'] as const
const origin=(s:string)=>({public:'公共天灾',choose:'选择',pick:'选取',ban:'禁用',random:'随机'} as Record<string,string>)[s]||s
const order=['未知','先手','后手']
</script>
<template>
  <div class="lab" v-if="builds">
    <template v-if="focus.length">
      <h4>张数组合　{{focus.map(name).join(' / ')}}</h4>
      <p>包含零张对照。结合单卡组判断，联合胜率不能单独证明协同。</p>
      <div class="scroll"><table><thead><tr><th>主宰</th><th>各卡张数</th><th>胜场 / 份数</th><th>玩家</th></tr></thead>
        <tbody><tr v-for="r in report.combos" :key="r.master+r.key"><th>{{name(r.master)}}</th><td>{{r.key}}</td><td>{{stat(r.score)}}</td><td>{{r.score.players}}</td></tr></tbody></table></div>
    </template>
    <h4>相似构筑</h4>
    <label>与基准重合至少 {{cutoff}}% <input type="range" v-model.number="cutoff" min="50" max="100" step="5"></label>
    <p>每位主宰取出场最多的六套完整构筑。按主牌重复张数交集除以较大的主牌总张数，列出共同最低张数和各套额外用牌。相似分组可以重叠。</p>
    <details v-for="{m,team,core} in families" :key="m.master" :open="families.length===1">
      <summary>{{name(m.master)}} · 相似 {{team.length}} / 展示 {{m.variants.length}} / 全部 {{m.decks}} 套</summary>
      <div class="tools"><button v-for="(v,i) in m.variants" :key="i" :aria-pressed="(base[m.master]||0)===i" @click="base[m.master]=i">基准 {{i+1}} · {{v.score.n}} 份</button></div>
      <p>共同主牌　{{core||'—'}}</p>
      <p v-for="v in team" :key="v.i">第 {{v.i+1}} 套 · 重合 {{percent(v.overlap)}} · {{stat(v.score)}} · {{v.score.players}} 人<br>{{v.diff||'无额外用牌'}}</p>
    </details>
  </div>
  <div class="lab" v-else-if="d">
    <h4>{{focus.map(name).join(' + ')||'全部完整构筑'}}　{{stat(d.total)}} · {{d.total.players}} 人</h4>
    <p>下表按出场份数统计，同一份可进入多个事件组。— 表示没有观察样本。细查不同主宰、对手及手序请使用上方条件。</p>
    <template v-if="d.usage.length">
      <div class="scroll"><table><thead><tr><th>主牌</th><th>完整手牌路径</th><th>首次打出平均回合</th><th>有打出明细</th>
        <th v-for="label in ['起手','换出','换入','抽到','检索','从未上手','打出','至少两次','至少三次','至少两实例','至少三实例','发动','结算','无效','落空']" :key="label">{{label}}</th>
      </tr></thead><tbody><tr v-for="r in d.usage" :key="r.id"><th>{{name(r.id)}}</th><td>{{r.complete}}</td><td>{{r.turn?.toFixed(1)??'—'}}</td><td>{{r.detailed}}</td>
        <td v-for="k in usage" :key="k">{{stat(r[k])}}</td></tr></tbody></table></div>
      <p>首次打出来自摘要或精确事件。重复与实例数仅看保留的精确打出明细，生成和回收可能改变实例数，不能直接认定用到牌库第三张。仅完整路径可判从未上手。</p>
    </template>
    <h4>回合差值　战报覆盖 {{d.covered}} / {{d.total.n}} 份</h4>
    <p>按最终胜负分组，取己方减对手的平均值。末轮可能未完整，已剔除。手牌数、士气、总兵力没有完整历史记录。后期只剩打到该轮的样本。</p>
    <div class="scroll" v-if="d.curves.length"><table><thead><tr><th>回合</th><th>结果</th><th>份数</th><th>血量</th><th>军团数</th><th>出牌</th><th>主宰伤害</th><th>军团伤害</th></tr></thead><tbody>
      <tr v-for="c in d.curves" :key="c.round+String(c.won)"><th>{{c.round}}</th><td>{{c.won?'胜':'负'}}</td><td>{{c.n}}</td>
        <td v-for="(v,i) in [c.hp,c.legions,c.played,c.damage,c.legionDamage]" :key="i"><meter min="-10" max="10" :value="v"></meter> {{v.toFixed(2)}}</td>
      </tr></tbody></table></div>
    <h4>终局与存续</h4>
    <p v-for="o in d.outcomes" :key="o.reason">{{o.reason}} · {{stat(o.score)}} · 已知结束回合 {{o.known}} 份 · 前三回合落败 {{o.earlyLoss}} 份</p>
    <div v-if="d.survival.length" class="scroll"><table><thead><tr><th>有终局的回合</th><th>进入本轮</th><th>占已知终局</th><th>本轮结束</th></tr></thead>
      <tbody><tr v-for="v in d.survival" :key="v.round"><th>{{v.round}}</th><td>{{v.reached}}</td><td>{{percent(v.reached/d.survival[0]!.reached)}}</td><td>{{v.finished}}</td></tr></tbody></table></div>
    <h4>天灾　精确记录 {{d.disasterCoverage}} / {{d.total.n}} 份</h4>
    <div v-if="d.disasters.length" class="scroll"><table><thead><tr><th>天灾</th><th>主宰</th><th>记录</th><th>来源</th><th>手序</th><th>胜场 / 份数</th><th>玩家</th></tr></thead><tbody>
      <tr v-for="(r,i) in d.disasters" :key="i"><th>{{name(r.id)}}</th><td>{{name(r.master)}}</td><td>{{origin(r.action)}}</td><td>{{origin(r.origin)||'—'}}</td><td>{{order[r.initiative]}}</td><td>{{stat(r.score)}}</td><td>{{r.score.players}}</td></tr>
    </tbody></table></div>
  </div>
  <p v-else>请勾选细查后重新计算。可选择 1 至 3 张主牌缩小范围。</p>
</template>
<style scoped src="./balanceLab.css"></style>
