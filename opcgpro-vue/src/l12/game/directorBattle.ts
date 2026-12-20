import type { ActionEvent, Card, GameState, PlayerView } from '../types'
import type { DirectorDetail } from './useDirectorStudio'

export type Duel = { side:number; attacker:string; defender:string; from:string; to?:string }
export function face(c?:Card|null): c is Card {
  return !!c?.cardId && c.cardId!=='hidden-card' && c.cardId!=='hidden-trial' && !c.hidden
}
export function participant(c:Card|undefined,value?:number){
  return c ? c.name+(value!=null?'  '+value:'') : '军团'
}
export function isAttack(e:ActionEvent) {
  return e.type==='attack' || e.playerCombat?.eventKind==='attack'
}

// Keep public combat facts together. The trailing attack-ended record often
// carries no cards, and the cards on a defense record can just be payments.
export function combatEnd(events:ActionEvent[],id?:string) {
  if(!id) return
  const related=events.filter(e=>e.playerCombat?.combatId===id).reverse()
  return related.find(e=>e.playerCombat?.outcomeCode==='aborted')
    ?? related.find(e=>['combat','defense','support'].includes(e.playerCombat?.eventKind??'')
      && ['blocked','unblocked','defeated','not-defeated','supported'].includes(e.playerCombat?.outcomeCode??''))
    ?? related.find(e=>e.playerCombat?.outcomeCode==='blocked')
}

function pair(g:GameState,root:ActionEvent,end?:ActionEvent) {
  const a=root.cards?.[0],side=root.playerIndex
  if(!face(a) || (side!==0 && side!==1)) return
  const declared=root.playerCombat
  const pending=declared?.combatId && g.pendingDefense?.combatId===declared.combatId ? g.pendingDefense.target : undefined
  const to=end?.playerCombat?.targetInstanceId || (!end && pending ? pending.instanceId :
    declared?.targetInstanceId || root.cards?.[1]?.instanceId)
  const b=to?[...(end?.cards??[]),...(root.cards??[]),...g.players[1-side].field.flat()]
    .filter(face).find(c=>c.instanceId===to):undefined
  return {a,b,side,to}
}

export function participants(g:GameState,root:ActionEvent,end?:ActionEvent):Duel|undefined{
  const sides=pair(g,root,end)
  if(!sides) return
  const {a,b,side,to}=sides
  // Once a result is shown the battlefield already reflects it. Show only
  // identities in the matchup, with explicit before → after in the caption.
  return {side,from:a.instanceId,to,
    attacker:participant(a,end?undefined:root.playerCombat?.attackerTroops??a.troops),
    defender:to?participant(b,end?undefined:b?.troops):g.players[1-side].master.masterName+' · 主宰'}
}

export function reviewDuel(g:GameState):{card:DirectorDetail;side:number;sequence:number}|undefined {
  const events=g.recentEvents??[]
  const root=events.slice().reverse().find(isAttack)
  if(!root) return
  const end=combatEnd(events,root.playerCombat?.combatId)
  if(end?.playerCombat?.outcomeCode==='aborted') return
  const sides=pair(g,root,end)
  if(!sides) return
  const {a,b,side,to}=sides
  if(to && !b || !to && (root.cards?.[1]?.hidden || end?.playerCombat?.eventKind==='combat')) return
  const m=g.players[1-side].master
  const opponent=b??{cardId:m.masterId,name:m.masterName,imageUrl:m.masterImageUrl}
  const action=end?.playerCombat?.outcomeCode
  const label=action==='blocked'?'抵挡成功':action==='supported'?'完成支援':
    action==='defeated'?'击破':action==='not-defeated'?'未击破':
    action==='unblocked'?'未抵挡':'进攻宣言'
  return {side,sequence:root.sequence,card:{cardId:a.cardId,name:a.name,imageUrl:a.imageUrl,opponent,effectText:label}}
}

export function finalCaption(g:GameState):string {
  if(g.phase!=='GameOver' || (g.winner!==0 && g.winner!==1)) return ''
  const side=1-g.winner, master=g.players[side].master
  if(master.hp>0 || !(g.winnerReason==='主宰血量归零' || g.winnerReason?.endsWith('血量降至0'))) return ''
  const events=g.recentEvents??[]
  const hit=events.slice().reverse().find(e=>e.type==='damage' && e.playerIndex===side)
  const result=hit && events.find(e=>e.sequence>hit.sequence && e.playerIndex===side &&
    e.playerCombat?.outcomeCode==='unblocked' && e.playerCombat.masterDamage!=null)
  const root=result?.playerCombat?.combatId ? events.find(e=>isAttack(e) &&
    e.playerCombat?.combatId===result.playerCombat?.combatId && e.playerIndex===g.winner) : undefined
  const attacker=root?.cards?.[0]
  const attack=attacker && face(attacker) ? attacker.name+' 进攻' : ''
  const damage=result?.playerCombat?.masterDamage??hit?.playerCombat?.masterDamage
  const from=attack || (hit?.playerCombat?.eventKind==='master-damage'?'效果伤害':'')
  return [from,master.masterName+(damage && damage>0?' 受到 '+damage+' 点伤害':''),'血量归零'].filter(Boolean).join(' · ')
}

// Aggregate public values only. Never queue a hidden trial name or card identity.
export function resources(p:PlayerView) {
  const zones=p.specialZones, trials=zones?.trials??[], track=zones?.canopicTrack??[]
  const divine=p.morale.filter(x=>x.isGodPower)
  const progress=trials.find(c=>!c.trialCompleted && (c.trialProgress??0)<8)?.trialProgress??zones?.trialLevel??0
  return {
    '符文':String(zones?.runes??0),
    '可用神力':divine.filter(x=>!x.tapped).length+'/'+divine.length,
    '试炼进度':trials.length && trials.every(c=>c.trialCompleted)?'完成':progress+'/8',
    '卡诺匹斯圣物':track.filter(c=>c.completed).length+'/'+track.length,
    '临时士气':String(p.temporaryMorale??0)
  }
}
