import type { ActionEvent, GameState } from '../types'
import { face, finalCaption } from './directorBattle'
import { CAST_SIDES } from './directorClash'
import { createNarrator, spokenNumber } from './directorNarrator'
import type { DirectorAudioScene } from './useDirectorAudio'
import type { RankingPage } from './useDirectorRankingsFeed'

export interface Call {
  priority: number
  options: string[]
}

// Only pass aggregate public facts to the narrator, never hands or prompt text.
export function position(g:GameState, narrator=createNarrator()):Call|undefined {
  if (g.players.length!==2 || g.phase!=='Main' || g.pendingDefense) return
  return narrator.position(g.players.map(p=>{
    const slots=p.field.flat()
    const visible=slots.filter(face)
    const [first,second]=visible.slice().sort((a,b)=>b.troops-a.troops)
    return {
      front:p.field[0].filter(face).length, back:p.field[1].filter(face).length,
      anchor:first && first.troops>(second?.troops??0)
        ? {id:first.instanceId,name:first.name,power:first.troops} : undefined,
      power:visible.reduce((sum,c)=>sum+c.troops,0),
      hidden:slots.some(c=>c && !face(c)), hand:p.handCount,
    }
  }),performance.now())
}

// Keep only public IDs from the previous displayed frame. A covered row has
// no reliable count, so it cannot support a claim about the last defender.
export function formation(g:GameState) {
  return g.players.map(p=>({
    front:p.field[0]?.some(c=>c && !face(c)) ? undefined : p.field[0]?.filter(face).map(c=>c.instanceId),
    back:p.field[1]?.some(face),
  }))
}

function attacker(e:ActionEvent, g:GameState) {
  const combat=e.playerCombat
  if (!combat?.combatId) return
  const root=g.recentEvents?.find(a=>a.type==='attack' && a.sequence<e.sequence &&
    a.playerCombat?.combatId===combat.combatId && a.playerCombat?.outcomeCode!=='aborted')
  const card=root?.cards?.[0]
  if (!root || !face(card) || (root.playerIndex!==0 && root.playerIndex!==1)) return
  if (combat.attackerInstanceId && combat.attackerInstanceId!==card.instanceId) return
  if (root.playerCombat?.attackerInstanceId && root.playerCombat.attackerInstanceId!==card.instanceId) return
  return {side:root.playerIndex,name:card.name}
}

export function action(e:ActionEvent, g:GameState, narrator=createNarrator(), before?:ReturnType<typeof formation>):Call|undefined {
  const actor=e.playerIndex
  if (actor!==0 && actor!==1) return
  const unit=e.cards?.[0], combat=e.playerCombat
  if (e.type==='attack' && face(unit)) {
    if (combat?.outcomeCode==='aborted') return
    const pending=g.pendingDefense
    const target=pending?.attackerInstanceId===unit.instanceId &&
      (!combat?.combatId || !pending.combatId || combat.combatId===pending.combatId) ? pending.target : undefined
    if (target?.type==='master') {
      return narrator.attackMaster(g.turnSerial,actor,unit.instanceId,unit.name)
    }
    const id=target?.instanceId??combat?.targetInstanceId
    const opponent=id ? g.players[1-actor].field.flat().find(c=>face(c) && c.instanceId===id) : undefined
    if (face(opponent)) return narrator.exchange('duel',actor,unit.name,opponent.name)
    return narrator.event('attack',actor,unit.name)
  }
  if (e.type==='play' && face(unit) && unit.cardType==='tactic')
    return narrator.event('tactic',actor,unit.name)
  if (e.type==='defense' && combat?.outcomeCode==='blocked') {
    const source=attacker(e,g)
    if (source && source.side!==actor) return narrator.exchange('block',actor,source.name)
    return narrator.event('block',actor)
  }
  if (e.type==='combat' && (combat?.outcomeCode==='defeated' || combat?.outcomeCode==='not-defeated')) {
    const defender=combat.targetInstanceId ? e.cards?.find(c=>c.instanceId===combat.targetInstanceId) : undefined
    const source=attacker(e,g)
    const defeated=combat.outcomeCode==='defeated'
    if (source && face(defender)) {
      const side=1-source.side, prior=before?.[side]?.front
      if (defeated && prior?.length===1 && prior[0]===defender.instanceId &&
          g.players[side].field[0]?.every(c=>!c))
        return narrator.exchange('lastFront',side,undefined,defender.name)
      return narrator.exchange(defeated?'broken':'held',source.side,source.name,defender.name)
    }
    if (defeated) return narrator.event('defeat',actor,face(defender)?defender.name:undefined)
  }
  if ((e.type==='enter' || e.type==='play') && face(unit) &&
      g.players[actor].field.flat().some(c=>face(c) && c.instanceId===unit.instanceId)) {
    const prior=before?.[actor]
    if (prior?.back && prior.front?.length===0 &&
        g.players[actor].field[0]?.some(c=>face(c) && c.instanceId===unit.instanceId))
      return narrator.exchange('reinforce',actor,unit.name)
    return narrator.event('deploy',actor,unit.name)
  }
}

export function health(g:GameState, before:number[], narrator=createNarrator(), hasAction=false, fresh:ActionEvent[]=[]) {
  if (g.phase==='GameOver') return
  const hits=g.players.flatMap((p,i)=>p.master.hp<before[i]?[i]:[])
  if (hits.length!==1) return
  const i=hits[0]
  const hp=g.players[i].master.hp
  const line=narrator.damage(i,before[i],hp,performance.now(),hasAction)
  if (!line) return
  // Keep the damage cooldown even when the attacking unit can be named.
  const results=fresh.filter(e=>e.type==='defense' && e.playerIndex===i &&
    e.playerCombat?.outcomeCode==='unblocked' && e.playerCombat.masterDamage===before[i]-hp)
  const source=results.length===1 ? attacker(results[0],g) : undefined
  if (!source || source.side===i) return line
  if (line.priority===5) {
    const text=source.name+'命中，'+CAST_SIDES[i]+'主宰还剩'+spokenNumber(hp)+'点血量。'
    return text.length<=64 ? {...line,options:[text]} : line
  }
  return narrator.exchange('hit',source.side,source.name)??line
}

export function sceneCall(scene:DirectorAudioScene,g?:GameState|null,narrator=createNarrator()) {
  if (scene==='standby') return narrator.scene(scene)
  if (!g || g.players.length!==2) return
  if (scene==='draft') return narrator.scene(scene)
  if (scene==='intro') {
    const [l,r]=g.players.map(p=>p.master.masterName)
    return l && r ? narrator.scene(scene,undefined,l,r) : undefined
  }
  if (scene==='result' && g.phase==='GameOver' && (g.winner===0 || g.winner===1)) {
    const kind=g.winnerReason?.endsWith('投降')?'concede':finalCaption(g)?'zero':'win'
    return narrator.scene(kind,g.winner)
  }
}

function explain(a:string,b:string):Call {
  const options=[a,b].filter(s=>s.length<=64)
  return {priority:1,options:Math.random()<.5?options:options.reverse()}
}

export function rankingCall(page:RankingPage) {
  if (!page.rows.length) return
  if (page.kind==='wins' || page.kind==='usage') {
    const top=page.rows[0].masterName
    return explain('来看'+page.title+'，排在第一位的是'+top+'。',
      top+'排在这份'+page.title+'的首位。')
  }
  if(page.kind==='matchups') {
    const pair=page.rows[0]
    if(pair.left && pair.right) return explain('来看热门对阵，'+pair.left+'对上了'+pair.right+'。',
      '这组热门对阵是'+pair.left+'和'+pair.right+'。')
  }
  return explain('让我们一起看看'+page.title+'。','接下来是'+page.title+'。')
}
