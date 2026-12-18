import { computed, shallowRef, watch } from 'vue'
import type { Tournament, TournamentMatch } from '../platform'
import { directorTournament } from './directorMode'

interface Score {
  rank?: number
  masterId?: string
  wins:number
  losses:number
  draws:number
  byes:number
}

export function tableRecord(s?:Score) {
  const rank = s?.rank ? '第'+s.rank+'名' : '未排名'
  const record = (s?.wins??0)+'胜 '+(s?.losses??0)+'负'+(s?.draws?' '+s.draws+'平':'')
  return { rank, record }
}

export function tableScores(event:Tournament | null) {
  const scores = new Map<string,Score>()
  const score = (id:string) => {
    let row = scores.get(id)
    if (!row) {
      row = {wins:0,losses:0,draws:0,byes:0}
      scores.set(id,row)
    }
    return row
  }
  if (!event) return scores
  // Swiss snapshots already include byes and all settled results through their round.
  const latest = [...event.rounds].reverse().find(r=>r.standings?.length)
  const standings = latest?.standings ?? event.finalSwissStandings ?? []
  const through = new Map<string,number>()
  for (const s of standings) {
    const row = score(s.accountId)
    Object.assign(row,{rank:s.rank,wins:s.wins??0,losses:s.losses??0,draws:s.draws??0,byes:s.byes??0})
    through.set(s.accountId,s.roundNumber ?? latest?.number ?? 0)
  }
  for (const p of event.participants ?? []) {
    const row = score(p.accountId)
    row.masterId = p.deck?.masterId
    row.rank = p.finish?.finalRank ?? row.rank ?? p.finish?.swissRank
  }
  for (const r of event.rounds) for (const m of r.matches) {
    if (m.status!=='completed') continue
    function add(id:string|undefined,field:'wins'|'losses'|'draws'|'byes') {
      if (id && (r.stage==='elimination' || r.number>(through.get(id)??0))) score(id)[field]++
    }
    const a=m.playerAAccountId, b=m.playerBAccountId
    if (!b) {
      if (m.result==='bye') { add(a,'wins'); add(a,'byes') }
    } else if (m.result==='player-a' || m.result==='no-show-b') {
      add(a,'wins'); add(b,'losses')
    } else if (m.result==='player-b' || m.result==='no-show-a') {
      add(b,'wins'); add(a,'losses')
    } else if (m.result==='draw') {
      add(a,'draws'); add(b,'draws')
    }
  }
  return scores
}

export function bestTable(matches:TournamentMatch[], scores:Map<string,Score>, byNumber:boolean) {
  function rate(id?:string) {
    const row = id && scores.get(id)
    if (!row) return
    const wins = Math.max(0,row.wins-row.byes)
    const played = wins+row.losses+row.draws
    if (played) return wins/played
  }
  const candidates = matches.filter(m=>m.status==='running' && m.canSpectate && !m.paused && m.playerBAccountId)
  return candidates.map(m=>{
    const a=rate(m.playerAAccountId), b=rate(m.playerBAccountId)
    return {match:m, value:byNumber || a==null || b==null ? -1 : (a+b)/2}
  }).sort((a,b)=>b.value-a.value || a.match.table-b.match.table)[0]?.match
}

export function useTableInfo() {
  const names=shallowRef(new Map<string,string>())
  const scores=computed(()=>tableScores(directorTournament.value))
  watch(()=>!!directorTournament.value?.participants?.some(p=>p.deck?.masterId),async needed=>{
    if (!needed) return
    try {
      const {loadDeckCatalog}=await import('../decks')
      const cards=await loadDeckCatalog()
      names.value=new Map(cards.filter(c=>c.cardType==='master').map(c=>[c.id,c.nameZh]))
    } catch { /* A missing catalogue must not block table selection. */ }
  },{immediate:true})
  function players(m:TournamentMatch, clean=false) {
    const event=directorTournament.value
    const visible=!clean || event?.rules?.deckVisibility==='always' ||
      (event?.rules?.deckVisibility==='after' && event.status==='completed')
    return [m.playerAAccountId,m.playerBAccountId].map((id,i)=>{
      if (!id) return {name:'轮空',rank:'',master:'',record:'',masterId:undefined}
      if (clean && (event?.visibility!=='public' || event.registrationVisibility!=='public'))
        return {name:i?'B 方':'A 方',rank:'',record:'',master:'',masterId:undefined}
      const s = scores.value.get(id)
      const masterId = visible ? s?.masterId : undefined
      const master = masterId ? names.value.get(masterId) || masterId : '主宰未公开'
      const { rank, record } = tableRecord(s)
      return {name:i?m.playerBName:m.playerAName,rank,record,master,masterId}
    })
  }
  function summary(m:TournamentMatch) {
    return players(m).map(p=>[p.name,p.rank,p.master,p.record].join(' ')).join('　对　')
  }
  return {scores,players,summary}
}
