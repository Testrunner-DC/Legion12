import type { ActionEvent, GameState } from '../types'
import { face, finalCaption } from './directorBattle'
import { createNarrator } from './directorNarrator'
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
    return {
      front:p.field[0].filter(face).length, back:p.field[1].filter(face).length,
      ready:visible.filter(c=>!c.tapped).length,
      power:visible.reduce((sum,c)=>sum+c.troops,0),
      hidden:slots.some(c=>c && !face(c)), hand:p.handCount,
    }
  }),performance.now())
}

export function action(e:ActionEvent, g:GameState, narrator=createNarrator()):Call|undefined {
  const actor=e.playerIndex
  if (actor!==0 && actor!==1) return
  const unit=e.cards?.[0], combat=e.playerCombat
  if (e.type==='attack' && face(unit)) {
    if (combat?.outcomeCode==='aborted') return
    const target=g.pendingDefense
    const master=target?.attackerInstanceId===unit.instanceId && target.target.type==='master'
    return narrator.event(master?'master':'attack',actor,unit.name)
  }
  if (e.type==='play' && face(unit) && unit.cardType==='tactic')
    return narrator.event('tactic',actor,unit.name)
  if (e.type==='defense' && combat?.outcomeCode==='blocked')
    return narrator.event('block',actor)
  if (e.type==='combat' && combat?.outcomeCode==='defeated') {
    const defender=e.cards?.find(c=>c.instanceId===combat.targetInstanceId)
    return narrator.event('defeat',actor,face(defender)?defender.name:undefined)
  }
  if ((e.type==='enter' || e.type==='play') && face(unit) &&
      g.players[actor].field.flat().some(c=>face(c) && c.instanceId===unit.instanceId))
    return narrator.event('deploy',actor,unit.name)
}

export function health(g:GameState, before:number[], narrator=createNarrator(), hasAction=false) {
  if (g.phase==='GameOver') return
  const hits=g.players.flatMap((p,i)=>p.master.hp<before[i]?[i]:[])
  if (hits.length!==1) return
  const i=hits[0]
  return narrator.damage(i,before[i],g.players[i].master.hp,performance.now(),hasAction)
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
