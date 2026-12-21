import type { ActionEvent, GameState } from '../types'
import { face, finalCaption } from './directorBattle'
import type { DirectorAudioScene } from './useDirectorAudio'
import type { RankingPage } from './useDirectorRankingsFeed'

// Only these prewritten, fact-equivalent choices may leave the program window.
// Do not render logs, effect text, hand faces, user names or private prompts.
export interface Call {
  priority: number
  options: string[]
}
const side = ['左边','右边']
function n(value:number) {
  if (value < 0 || !Number.isInteger(value) || value >= 100) return String(value)
  const digits = '零一二三四五六七八九'
  return value < 10 ? digits[value] : (value < 20 ? '' : digits[Math.floor(value/10)]) +
    '十' + (value%10 ? digits[value%10] : '')
}
function count(value:number) { return value === 2 ? '两' : n(value) }
function call(priority:number, ...options:string[]): Call {
  return { priority, options:options.map(s=>s.replace(/\s+/g,' ').trim()).filter(s=>s.length<=64) }
}
const explain = (a:string,b:string) => call(1,a,b)

export function position(g:GameState):Call|undefined {
  if (g.players.length!==2 || g.phase!=='Main' || g.pendingDefense) return
  // A face-down unit can stay on the field for many turns. Compare only
  // public counters here, never infer an empty board or the hidden card's state.
  if(g.players.some(p=>p.field.flat().some(c=>c && !face(c)))) {
    const [l,r]=g.players
    if(l.handCount!=null && r.handCount!=null && l.handCount!==r.handCount) {
      const a=l.handCount>r.handCount?0:1
      const gap=count(Math.abs(l.handCount-r.handCount))
      if(g.players[a].master.hp<g.players[1-a].master.hp)
        return explain(side[a]+'多了'+gap+'张手牌，主宰血量却落后了。',
          side[1-a]+'的主宰血量领先，但手里少了'+gap+'张牌。')
      return explain(side[a]+'手里多了'+gap+'张牌。','手牌数量上，'+side[a]+'领先'+gap+'张。')
    }
    if(l.master.hp!==r.master.hp) {
      const a=l.master.hp>r.master.hp?0:1
      const gap=count(Math.abs(l.master.hp-r.master.hp))
      return explain(side[a]+'主宰的血量领先'+gap+'点。',side[1-a]+'主宰的血量落后'+gap+'点。')
    }
    return
  }
  const p = g.players.map(player=>{
    const cards=player.field.flat().filter(face)
    return { total:cards.length, ready:cards.filter(c=>!c.tapped).length,
      hand:player.handCount, hp:player.master.hp }
  })
  const a=p[0].total>p[1].total?0:1, b=1-a
  const front=p[a], other=p[b], x=side[a], y=side[b]
  if (front.total>other.total) {
    const gap=count(front.total-other.total)
    if (other.hand!=null && front.hand!=null && other.hand>front.hand) {
      const cards=count(other.hand-front.hand)
      return explain(x+'多了'+gap+'支军团，不过'+y+'手里多了'+cards+'张牌。',
        x+'军团更多，'+y+'则有'+cards+'张手牌的优势。')
    }
    if (!front.ready) return explain(x+'军团更多，但都在休整。', x+'虽然多了'+gap+'支军团，现在却都在休整。')
    if (front.hp<other.hp) return explain(x+'多了'+gap+'支军团，主宰血量却是'+y+'领先。',
      y+'的主宰血量更高，场上却少了'+gap+'支军团。')
    if (!other.total) return explain(y+'场上没有军团，'+x+'还有'+count(front.ready)+'支活跃。',
      x+'还有'+count(front.ready)+'支军团活跃，'+y+'场上已经空了。')
  }
  if (p[0].ready!==p[1].ready) {
    const i=p[0].ready>p[1].ready?0:1
    const gap=count(p[i].ready-p[1-i].ready)
    return explain(side[i]+'现在多了'+gap+'支活跃的军团。',
      '只看活跃的军团，'+side[i]+'比'+side[1-i]+'多'+gap+'支。')
  }
  if (p[0].hand!=null && p[1].hand!=null && Math.abs(p[0].hand-p[1].hand)>=2) {
    const i=p[0].hand>p[1].hand?0:1
    const gap=count(Math.abs(p[0].hand-p[1].hand))
    return explain('双方活跃军团一样多，'+side[i]+'手里多了'+gap+'张牌。',
      '活跃军团数量持平，手牌上'+side[i]+'领先'+gap+'张。')
  }
}

export function action(e:ActionEvent, g:GameState):Call|undefined {
  const actor=e.playerIndex
  if (actor!==0 && actor!==1) return
  const unit=e.cards?.[0], combat=e.playerCombat, who=side[actor]
  if (e.type==='attack' && face(unit)) {
    if (combat?.outcomeCode==='aborted') return
    const target=g.pendingDefense
    if(target?.attackerInstanceId===unit.instanceId && target.target.type==='master')
      return call(3,unit.name+(e.sequence%3===0?'进攻主宰。':'把目标对准了主宰。'))
    return call(3,unit.name+(e.sequence%2?'发起进攻。':'攻了过来。'))
  }
  if (e.type==='play' && face(unit) && unit.cardType==='tactic')
    return call(2,who+'打出'+unit.name+'。')
  if (e.type==='defense' && combat?.outcomeCode==='blocked')
    return call(4,who+'挡住了这一击。')
  if (e.type==='combat' && combat?.outcomeCode==='defeated') {
    const defender=e.cards?.find(c=>c.instanceId===combat.targetInstanceId)
    return call(4,face(defender)?defender.name+'被击破了。':'防守军团被击破了。')
  }
  if ((e.type==='enter' || e.type==='play') && face(unit) &&
      g.players[actor].field.flat().some(c=>face(c) && c.instanceId===unit.instanceId))
    return call(2,who+'派出了'+unit.name+'。')
}

export function health(g:GameState, before:number[]) {
  if (g.phase==='GameOver') return
  const hits=g.players.flatMap((p,i)=>p.master.hp<before[i]?[i]:[])
  if (hits.length!==1) return
  const i=hits[0], hp=g.players[i].master.hp
  if (hp<=0) return
  return call(5,side[i]+'的主宰还剩'+count(hp)+'点血量。')
}

export function sceneCall(scene:DirectorAudioScene,g?:GameState|null) {
  if (scene==='standby') return explain('这里是十二军团，比赛稍后继续。','稍事休息，我们很快回到战场。')
  if (!g || g.players.length!==2) return
  if (scene==='draft') return call(2,'双方进入天灾禁选。')
  if (scene==='intro') {
    const [l,r]=g.players.map(p=>p.master.masterName)
    return l && r ? call(2,'本局由'+l+'对阵'+r+'。') : undefined
  }
  if (scene==='result' && g.phase==='GameOver' && (g.winner===0 || g.winner===1)) {
    const won=side[g.winner]+'拿下这一局。'
    const lost=side[1-g.winner]
    if (g.winnerReason?.endsWith('投降')) return call(6,lost+'选择投降，'+won)
    if (finalCaption(g)) return call(6,lost+'的主宰血量归零，'+won)
    return call(6,won)
  }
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
