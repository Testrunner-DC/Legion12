import type { AdminAnalyticsOutcomes, AdminMasterAnalyticsReport, AdminVersionScope, EnvironmentSummary } from '../platform'

export interface BalanceScope {
  latest?: boolean
  closed?: boolean
  frozen?: boolean
  beijing?: boolean
  from: string; to: string; minimumSample: number; effectVersion: string; seasonId: string; excludeOutcomes: string
}
export interface BalanceTarget {
  view: 'list' | 'single' | 'master' | 'matrix' | 'disaster'
  scope: BalanceScope
  id?: string
  masterId?: string
  opponent?: string
}
type People = { known?: number; players?: number; peak?: number }
export interface BalanceCard extends People {
  cardId: string; sampleSize: number; wins: number; gihSamples: number; gnsSamples: number
  unknownHandSamples: number; notStartedSamples: number; inHandWinRateDelta?: number | null
  interval?: { low: number; high: number } | null; delta?: number | null
  gihWinRate?: number | null; gnsWinRate?: number | null; comparisonWinRate?: number | null
  carried?: number; compared?: number; excluded?: number; priority?: number
}
export interface BalanceSlice {
  items: BalanceCard[]; total: number; page: number; snapshot: string; group: string; generated: string
  masterId?: string | null; eligibleSamples: number; cardCount: number; commonCount: number
  handCount: number; carriedCount: number; alertCount: number
}
export type BalanceCardRow = ReturnType<typeof summarizeCards>[number]
export function emptyCards(rows: BalanceSlice, minimum: number, group: string) {
  if (!rows.eligibleSamples) return '当前范围没有该主宰的有效排位参赛记录。可更换主宰或调整日期、版本及排除条件。'
  if (!rows.cardCount) return '没有单卡达到最低携带份数。可在「样本质量与口径」调整门槛或扩大日期范围。'
  if (!rows.handCount && !rows.carriedCount)
    return '可比样本不足。上手与确认未上手、同条件携带与未携带，均未达到每组 ' + minimum + ' 份。'
  if (group === 'alerts' && !rows.alertCount)
    return '可比单卡均未达到关注门槛（携带差绝对值至少 5 个百分点，或上手差绝对值至少 8 个百分点）。'
  return '没有符合当前分组的单卡。'
}
type Evidence = { exact:number; inferred:number; partial:number }
export interface BalanceQuality {
  inclusions:number; handKnown:number; handUnknown:number; notStarted:number
  bothCount:number; strongCount:number; peak:number
  draw:Evidence; play:Evidence; activation:Evidence; settlement:Evidence
}
export type BalanceDay = { day:string; matches:number; firstSamples:number; firstWins:number }
export interface BalanceReport {
  fallbackFrom?: string | null
  quality?: BalanceQuality | null
  daily?: BalanceDay[] | null
  through?: string; previous?: boolean
  scheduled: boolean; snapshot: string; generated: string; alertCount: number; handCount: number; carriedCount: number
  environment: EnvironmentSummary
  masters: (People & { masterId: string; samples: number; wins: number })[]
  matchups: AdminMasterAnalyticsReport['matchups']
  cards: BalanceCard[]
  versionScope: AdminVersionScope
  outcomes: AdminAnalyticsOutcomes
  minimum: number
  total: number
}
export const percent = (x?: number | null) => x == null || !Number.isFinite(x) ? '—' : (100*x).toFixed(1) + '%'
export const compactPoints = (x?: number | null) => x == null ? '—' : (x > 0 ? '+' : '') + (100*x).toFixed(1)
export const points = (x?: number | null) => x == null ? '—' : compactPoints(x) + ' 个百分点'
export function rate(w: number, n: number, min: number) { return n >= min && w >= 0 && w <= n ? w/n : null }
function level(x: number, low: number, high: number) { return x >= high ? 2 : x >= low ? 1 : 0 }
function people(p: People, n: number) {
  const peak = p.known && p.peak != null ? p.peak/p.known : null
  const limited = peak == null || peak > .25 || (p.known ?? 0) < n * .8
  return { limited, label: (p.players ?? '—') + ' 名已知玩家 · 单人最高 ' + percent(peak) +
    (p.known !== n ? ' · 已识别 ' + (p.known ?? '—') + '/' + n : '') + (limited ? ' · 留意样本来源' : '') }
}
export function publishedWindow(r: BalanceReport, scope: BalanceScope): BalanceScope {
  if (!scope.latest) return scope
  const span=Date.parse(scope.to)-Date.parse(scope.from)
  if (!r.scheduled || !r.through || !/^\d{4}-\d{2}-\d{2}$/.test(r.through) ||
      !Number.isFinite(Date.parse(r.through)) || ![6,29].includes(span/86400000))
    throw new Error('服务器未返回完整的定时范围，请刷新')
  return {...scope,from:new Date(Date.parse(r.through)-span).toISOString().slice(0,10),to:r.through}
}
/** Keep filter dates as date-only values. The transport converts both endpoints. */
export function balanceDates(end:Date, days:1|7|30, beijing:boolean) {
  const shift = beijing ? 8 * 3600000 : 0
  const last = end.getTime() + shift - (days > 1 && beijing ? 86400000 : 0)
  const date = (ms:number) => new Date(ms).toISOString().slice(0,10)
  return {from:date(last - (days - 1)*86400000), to:date(last)}
}
function validVersion(request:string, version?:string|null) {
  if (request==='all') return version==null
  if (!version || version.trim()!==version || version.length>160 || ['all','current','environment'].includes(version)) return false
  if (request==='environment') return true
  if (request==='current') return !version.startsWith('env:')
  return version===request
}
export function versionName(id:string) {
  if (id==='all') return '全部已记录版本'
  if (id==='environment') return '当前平衡环境'
  if (id==='current') return '当前构建'
  if (id.startsWith('env:')) return '环境 ' + id.slice(4)
  const build = /^l12-engine\/([^/]+)\//.exec(id)?.[1]
  return '构建 ' + (build ? build.slice(0,8) : id.slice(0,16))
}
export function appliedBalance(r:BalanceReport, request:BalanceScope):BalanceScope {
  verifyBalance(r,request)
  const {latest, frozen, ...scope}=publishedWindow(r,request)
  return {...scope, ...(r.scheduled ? {frozen:true} : {}), effectVersion:r.versionScope.appliedEffectVersion ?? 'all'}
}
export function verifyBalance(r: BalanceReport, scope: BalanceScope) {
  const v = r.versionScope
  if (!r.environment || !v || !r.outcomes || !Array.isArray(r.cards) || !r.snapshot || !Number.isFinite(Date.parse(r.generated)) || !Number.isSafeInteger(r.total) ||
    !Number.isSafeInteger(r.alertCount) || r.alertCount < 0 || r.alertCount > r.total ||
    r.cards.length !== Math.min(5,r.alertCount) ||
    !Array.isArray(r.masters) || !Array.isArray(r.matchups) ||
    r.minimum !== Math.max(30,scope.minimumSample) || r.outcomes.excluded !== scope.excludeOutcomes ||
    r.environment.matches !== v.environment.matches || r.environment.samples !== v.environment.samples ||
    r.environment.matches !== r.outcomes.selected ||
    !validVersion(scope.effectVersion,v.appliedEffectVersion) ||
    (r.fallbackFrom != null && (!scope.latest || scope.effectVersion!=='environment' || !r.scheduled ||
      !r.environment.matches || !validVersion('environment',r.fallbackFrom) || r.fallbackFrom===v.appliedEffectVersion)))
    throw new Error('返回范围不完整或版本不一致，请刷新总览')
}
export function emptyReason(r:BalanceReport) {
  if (r.outcomes.eligible > 0 && r.outcomes.selected===0) return '结束原因筛选排除了全部可分析胜负。'
  if (r.outcomes.visible > 0) return '此范围已有对局，但暂无满足资料与结算要求的参赛方。'
  return '此范围没有有效排位。可查看其他环境或调整日期。'
}
export function summarizeCards(rows: BalanceCard[], min: number, name: (id: string) => string) {
  return rows.map(c=>{
    const observed = c.gihSamples+c.gnsSamples
    const valid = observed+c.unknownHandSamples+c.notStartedSamples===c.sampleSize && c.gihSamples>=min && c.gnsSamples>=min
    const hand = valid ? c.inHandWinRateDelta ?? null : null
    const delta = (c.carried ?? 0)>=min && (c.compared ?? 0)>=min ? c.delta ?? null : null
    const handLevel = level(Math.abs(hand ?? 0),.08,.12), deckLevel = level(Math.abs(delta ?? 0),.05,.08)
    const uncertain = !c.interval || (c.interval.low <= 0 && c.interval.high >= 0)
    const limited = observed < .8*c.sampleSize
    const sample = people(c,c.sampleSize)
    const reason = [handLevel ? hand! > 0 ? '上手偏高' : '上手偏低' : '',
      deckLevel ? delta! > 0 ? '携带偏高' : '携带偏低' : ''].filter(Boolean).join(' · ')
    const agrees = !!(handLevel && deckLevel && hand!*delta! > 0)
    const priority=Math.min(Math.max(handLevel,deckLevel),sample.limited || limited || uncertain || !handLevel || !deckLevel || hand!*delta!<0 ? 1 : 2)
    const evidence=sample.limited ? '玩家来源受限' : limited ? '覆盖偏低' : priority===2 ? '多指标同向异常'
      : priority===1 ? '初步异常' : hand!=null && delta!=null ? '双项可比' : hand!=null || delta!=null ? '单项可比' : '仅收录'
    const flags = [hand == null ? '上手对照不足' : uncertain ? '上手方向未定' : '',
      delta == null ? c.compared ? '携带对照不足' : '无同条件对照' : '携带差仅描述关联',
      limited ? '覆盖偏低' : '', handLevel && deckLevel && hand!*delta! < 0 ? '方向相反' : ''].filter(Boolean)
    return { ...c, id:c.cardId, kind:'单卡', title:name(c.cardId), n:c.sampleSize, hand, delta, reason,
      priority,evidence,agrees,
      metric:'上手差 '+points(hand)+' · 携带差 '+points(delta),
      note:c.sampleSize+' 份 · '+sample.label+' · '+flags.join(' · '), coverage:observed/c.sampleSize }
  })
}
export function summarize(r: BalanceReport, name: (id: string) => string) {
  const min = r.minimum, env = r.environment
  const pairs = r.matchups.filter(x => x.masterId && x.opponentMasterId && x.masterId !== x.opponentMasterId)
  const masters = r.masters.map(m => {
    const cells = pairs.filter(x => x.masterId === m.masterId)
    const n = cells.reduce((a,x) => a+x.samples,0), w = cells.reduce((a,x) => a+x.wins,0)
    const wr = rate(w,n,min), share = m.samples/env.samples
    const sample = people(m,m.samples)
    const strength = wr == null ? 0 : wr >= .58 || wr <= .42 ? 2 : wr >= .55 || wr <= .45 ? 1 : 0
    const hot = m.samples >= min ? level(share,.2,.3) : 0
    const reason = [strength ? wr! > .5 ? '非镜像偏高' : '非镜像偏低' : '', hot ? '使用集中' : ''].filter(Boolean).join(' · ')
    const evidence = sample.limited ? '玩家来源受限' : wr==null ? '非镜像样本不足' : cells.length<2 ? '对手单一'
      : strength && hot ? '使用与胜率均异常' : strength || hot ? '初步异常' : '可观察'
    return { ...m, evidence, id:m.masterId, kind:'主宰', title:name(m.masterId), n, w, wr, share, reason,
      priority: Math.min(Math.max(strength,hot),sample.limited || cells.length < 2 ? 1 : 2),
      metric:'非镜像 ' + percent(wr) + ' · 使用 ' + percent(share),
      note:n + ' 份非镜像 · ' + (cells.length === 1 ? '仅对阵' + name(cells[0]!.opponentMasterId) : cells.length+' 种对手') + ' · ' + sample.label }
  }).sort((a,b) => (b.wr ?? -1)-(a.wr ?? -1) || b.samples-a.samples || a.id.localeCompare(b.id))
  const duels = pairs.filter(x=>x.samples>=min && x.wins/x.samples >= .65).map(x=>{
    const wr = x.wins/x.samples
    return { wr, kind:'对阵', evidence:'未校正重复玩家', id:x.masterId, opponent:x.opponentMasterId, title:name(x.masterId)+' 对 '+name(x.opponentMasterId),
      n:x.samples, priority:level(wr,.65,.70), reason:'优势悬殊', metric:percent(wr)+' · '+x.wins+' 胜 '+(x.samples-x.wins)+' 负',
      note:'占有效局 '+percent(x.samples/env.matches)+' · 先手 '+percent(rate(x.firstWins ?? 0,x.firstSamples ?? 0,min))+
        ' / 后手 '+percent(rate(x.secondWins ?? 0,x.secondSamples ?? 0,min))+' · 未校正重复玩家' }
  }).sort((a,b)=>b.priority-a.priority || b.n-a.n)
  const cards = summarizeCards(r.cards,min,name)
  const alerts = [...masters,...duels,...cards].filter(x=>x.priority)
    .sort((a,b)=>b.priority-a.priority || b.n-a.n || a.id.localeCompare(b.id) || a.title.localeCompare(b.title))
  const topShare = env.samples && env.identifiedMasters === env.samples
    ? masters.map(x=>x.samples).sort((a,b)=>b-a).slice(0,3).reduce((a,b)=>a+b,0)/env.samples : null
  return { masters, cards, duels, alerts, topShare, first:rate(env.firstWins,env.firstSamples,min) }
}
