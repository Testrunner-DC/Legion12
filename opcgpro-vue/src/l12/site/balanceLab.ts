export type Score={n:number;wins:number;players:number}
export type Limit={master:string;card:string;copies:number;excludedMasterIds?:string[]}
export type LabOptions={
  master:string;opponent:string;top:number;field:'all'|'hot'|'rest';initiative:number
  tier:string;sameTier:boolean;experience:number;mirrors:boolean;exclude:string[]
  focus:string[];plans:Limit[][];details:boolean
}
export type Variant={score:Score;cards:Record<string,number>}
export type MasterRow={
  master:string;all:Score;first:Score;second:Score;popular:Score;rest:Score
  known:number;peak:number;withoutOne:Score;withoutThree:Score;equal:number|null
  matched:number;personalDelta:number|null;decks:number;deckSamples:number;topDeck:number
  variants:Variant[];breadth:number;opponents:{id:string;score:Score}[]
}
type Evidence={players:number;plus:number;minus:number;samples:number;delta:number|null;p:number|null;q:number|null}
type CardRow={master:string;id:string;buckets:Score[];withoutOne:Score[];carry:Evidence;third:Evidence}
type PlanImpact={total:Score;decks:number;replacements:number;breakdown:{master:string;score:Score;decks:number;alternatives:{id:string;n:number}[]}[]}
type Usage={id:string;complete:number;turn:number|null;detailed:number}
  & Record<'opening'|'changed'|'redraw'|'draw'|'search'|'never'|'played'|'twice'|'three'|'twoInstances'|'threeInstances'|'activated'|'resolved'|'negated'|'fizzled',Score>
type Detail={
  total:Score;covered:number;disasterCoverage:number;usage:Usage[]
  disasters:{master:string;id:string;action:string;origin:string;initiative:number;score:Score}[]
  survival:{round:number;reached:number;finished:number}[]
  outcomes:{reason:string;score:Score;earlyLoss:number;known:number}[]
  curves:{round:number;won:boolean;n:number;hp:number;legions:number;played:number;damage:number;legionDamage:number}[]
}
export type LabReport={
  generated:string;hot:string[];tiers:string[];scope:number;selected:number;matches:number;mirrors:number
  missing:number;versions:number;masters:MasterRow[];cards:CardRow[];combos:{master:string;key:string;score:Score}[]
  plans:PlanImpact[];details?:Detail|null
}
export function ratio(s?:Pick<Score,'wins'|'n'>){return s?.n?s.wins/s.n:null}
export function gap(a:number|null,b:number|null){return a==null||b==null?null:a-b}
export const percent=(v?:number|null)=>v==null?'—':(100*v).toFixed(1)+'%'
export const points=(v?:number|null)=>v==null?'—':(v>0?'+':'')+(100*v).toFixed(1)
export const stat=(s?:Pick<Score,'wins'|'n'>)=>s?.n?s.wins+'/'+s.n+' · '+percent(ratio(s)):'—'
function groups(a:Score[],kind:string){
  if(kind==='carry')return [a.slice(1).reduce((v,s)=>({n:v.n+s.n,wins:v.wins+s.wins}),{n:0,wins:0}),a[0]!] as const
  const n=Number(kind)
  return [a[n]!,a[n-1]!] as const
}
export function compare(r:CardRow,kind:string){
  const [a,b]=groups(r.buckets,kind),[c,d]=groups(r.withoutOne,kind)
  return {...r,a,b,change:gap(ratio(a),ratio(b)),omit:gap(ratio(c),ratio(d)),
    test:kind==='carry'?r.carry:kind==='3'?r.third:null}
}
export function warnings(rows:MasterRow[],min:number,low:number,high:number){
  return rows.flatMap(r=>{
    const notes:string[]=[]
    for(const [label,val] of [['当前范围',r.all],['对非热门',r.rest]] as const){
      const rate=ratio(val)
      if(rate!=null && val.n>=min && (rate*100>=high||rate*100<low))notes.push(label+' '+stat(val))
    }
    const d=gap(ratio(r.first),ratio(r.second))
    if(Math.min(r.first.n,r.second.n)>=min&&d!=null&&Math.abs(d)>=.12)notes.push('先后手差 '+points(d)+' 个百分点')
    if(r.known&&r.peak/r.known>.25)notes.push('单人占已知样本 '+percent(r.peak/r.known))
    if(r.known<.8*r.all.n)notes.push('玩家识别低于 80%')
    return notes.length?[{id:r.master,notes}]:[]
  })
}
export function family(variants:Variant[],base:number,cutoff:number){
  const anchor=variants[base]?.cards
  if(!anchor)return []
  const sum=(v:Record<string,number>)=>Object.values(v).reduce((a,b)=>a+b,0)
  return variants.map((v,i)=>{
    const common=Object.keys(v.cards).reduce((n,k)=>n+Math.min(v.cards[k]!,anchor[k]||0),0)
    return {...v,i,overlap:common/Math.max(1,sum(anchor),sum(v.cards))}
  }).filter(v=>v.overlap*100>=cutoff)
}
export function threshold(master:string,card:string,rules:Limit[]){
  return rules.find(x=>x.master===master&&x.card===card)?.copies??rules.find(x=>!x.master&&x.card===card&&!x.excludedMasterIds?.includes(master))?.copies??3
}
export function reviewText(r:LabReport,options:LabOptions,label:string,name:(id:string)=>string,
  min:number,low:number,high:number,prior?:LabReport){
  const out=['# 排位平衡研究',label,'读取时间 '+r.generated,
    '有效 '+r.matches+' 场 · '+r.selected+' 份 · 缺主牌 '+r.missing+' 份 · 卡效版本 '+r.versions+' 个',
    '热门组 '+r.hot.map(name).join('、'),'条件 '+JSON.stringify(options),
    '样本门槛 '+min+'，观察范围 '+low+'% 至 '+high+'%。关联不能确定调整后的胜率。','',
    '|主宰|当前|对热门|对其他|去最高频|对照期|','|---|---|---|---|---|---|']
  for(const m of r.masters)out.push('|'+[name(m.master),stat(m.all),stat(m.popular),stat(m.rest),stat(m.withoutOne),stat(prior?.masters.find(a=>a.master===m.master)?.all)].join('|')+'|')
  out.push('','## 关注项',...warnings(r.masters,min,low,high).map(a=>'- '+name(a.id)+' '+a.notes.join('，')))
  for(const kind of ['carry','3']){
    out.push('',kind==='3'?'## 3 张对 2 张':'## 携带对未带')
    for(const x of r.cards.map(c=>compare(c,kind)).filter(c=>Math.min(c.a.n,c.b.n)>=min)
      .sort((a,b)=>Math.abs(b.change!)-Math.abs(a.change!)).slice(0,20))
      out.push('- '+name(x.master)+' · '+name(x.id)+' '+stat(x.a)+' 对 '+stat(x.b)+'，去最高频差 '+points(x.omit)+'，同人可比 '+x.test?.players+' 人，q '+(x.test?.q??'—'))
  }
  r.plans.forEach((p,i)=>out.push('','## 方案 '+(i+1),'涉及 '+p.total.n+' 份、'+p.decks+' 套、'+p.total.players+' 名已知玩家，需替换 '+p.replacements+' 张',
    ...options.plans[i]!.map(t=>'- '+(t.master?name(t.master):'全局')+' · '+name(t.card)+' 上限 '+t.copies)))
  if(options.focus?.length)out.push('','## 组合 '+options.focus.map(name).join(' / '),
    ...r.combos.map(c=>'- '+name(c.master)+' '+c.key+' · '+stat(c.score)+' · '+c.score.players+' 人'))
  if(r.details){
    const d=r.details
    out.push('','## 事件覆盖','细查 '+d.total.n+' 份，闭合回合 '+d.covered+' 份，精确天灾 '+d.disasterCoverage+' 份',
      ...d.usage.map(u=>'- '+name(u.id)+' 起手 '+stat(u.opening)+'，打出 '+stat(u.played)+'，至少两次 '+stat(u.twice)+'，至少三实例 '+stat(u.threeInstances)),
      ...d.outcomes.map(x=>'- '+x.reason+' '+stat(x.score)+'，已知终局 '+x.known+'，前三轮落败 '+x.earlyLoss))
  }
  return out.join('\n')
}
export function readPlans(text:string,masters:{id:string}[],cards:{id:string}[]):Limit[][]{
  const data=JSON.parse(text)
  if(data?.v!==1||!Array.isArray(data.plans)||data.plans.length!==3)throw Error()
  return data.plans.map((list:Limit[])=>{
    if(!Array.isArray(list)||list.length>12)throw Error()
    const keys=new Set<string>()
    return list.map(({master,card,copies})=>{
      const key=master+'/'+card
      if(keys.has(key)||!Number.isInteger(copies)||copies<0||copies>3||
        (master!==''&&!masters.some(m=>m.id===master))||!cards.some(c=>c.id===card))throw Error()
      keys.add(key)
      return {master,card,copies}
    })
  })
}
export function atPreviousCap(r:LabReport,rule:Limit,qty:number){
  return r.cards.find(c=>c.master===rule.master&&c.id===rule.card)?.buckets[qty]
}
