import type { AdminVersionScope, EnvironmentSummary, AdminAnalyticsOutcomes } from '../platform'

export type StudyScope = {
  beijing?: boolean
  from: string; to: string; masterId: string; minimumSample: number; seasonId: string
  effectVersion: string; opponentMasterId: string; initiative: string; excludeOutcomes: string
}
export function studyQuery(s: StudyScope) {
  // Explicit allow-list: never send the local account/permission guard or display labels.
  return { beijing: s.beijing, from: s.from, to: s.to, masterId: s.masterId, minimumSample: s.minimumSample,
    seasonId: s.seasonId, effectVersion: s.effectVersion, opponentMasterId: s.opponentMasterId,
    initiative: s.initiative, excludeOutcomes: s.excludeOutcomes }
}
export type Overview = {
  environment?: EnvironmentSummary | null; versionScope?: AdminVersionScope | null
  outcomes?: AdminAnalyticsOutcomes | null
}
export type Previous = Overview & { shares: { masterId: string; participantSamples: number }[] }
const day = 86400000
export function previousWindow(scope: StudyScope, now = Date.now()) {
  const from = Date.parse(scope.from + 'T00:00:00Z')
  const end = Date.parse(scope.to + 'T00:00:00Z') + day
  const days = (end - from) / day
  const endInstant = end - (scope.beijing ? 8 * 3600000 : 0)
  if (scope.seasonId || ![7, 30].includes(days) || endInstant > now) return null
  const utc = (time: number) => new Date(time).toISOString().slice(0, 10)
  return { from: utc(from - days * day), to: utc(from - day), days }
}
export function comparisonBlock(a: Overview, b: Overview, days: number, threshold: number) {
  const [x, y] = [a.versionScope, b.versionScope]
  if (!x || !y || !a.environment || !b.environment) return '缺少版本或环境依据'
  // Only the server's applied, reviewed environment can cover multiple build IDs.
  const reviewed = x.appliedEffectVersion?.startsWith('env:') || y.appliedEffectVersion?.startsWith('env:')
  if (reviewed && (!x.appliedEffectVersion?.slice(4).trim() || x.appliedEffectVersion !== y.appliedEffectVersion))
    return '两期未使用同一已核准平衡环境'
  for (const report of [a, b]) {
    const env = report.environment!
    const version = report.versionScope!
    if (!env.samples) return '有一期无有效样本'
    if (!version.groups.length || version.groups.length !== version.environment.versions
      || new Set(version.groups.map(group => group.effectVersion)).size !== version.groups.length
      || (!reviewed && version.environment.versions !== 1)) return '存在未核准的版本或缺少版本记录'
    if (version.groups.some(g => !g.effectVersion?.trim() || ['unknown','all','current','environment'].includes(g.effectVersion)
      || g.effectVersion.startsWith('env:'))) return '卡效版本缺少一致性依据'
    if (env.samples < threshold) return '参赛方样本低于门槛'
    if (env.activeDays !== days || env.samples !== version.environment.samples || env.matches !== version.environment.matches
      || env.matches !== report.outcomes?.selected || env.knownPlayerSamples !== env.samples
      || env.identifiedMasters !== env.samples || env.firstSamples + env.secondSamples !== env.samples
      || env.timedMatches !== env.matches || report.outcomes.insufficient > 0 || report.outcomes.unfinished > 0)
      return '开局日、参赛方或结算记录覆盖不完整'
  }
  if (a.outcomes?.excluded !== b.outcomes?.excluded) return '结束原因筛选不同'
  for (const field of ['effectVersion', 'rulesVersion', 'seasonId'] as const) {
    if (field === 'effectVersion' && reviewed) continue
    const key = x.groups[0]?.[field]
    if (!key?.trim() || key.trim().toLowerCase() === 'unknown'
      || [...x.groups, ...y.groups].some(g => g[field] !== key)) return '卡效、规则或赛季不同，或缺少一致性依据'
  }
  return ''
}
export function share(n: number, total: number) {
  return total > 0 ? (100 * n / total).toFixed(1) + '%' : '—'
}
export function change(a: number, b: number, unit = '') {
  const d = Math.round((a - b) * 10) / 10
  return d === 0 ? '· 持平' : '· ' + (d > 0 ? '+' : '') + d + unit
}
export function asDuration(value?: number | null) {
  if (value == null) return '—'
  const n = Math.round(value)
  return Math.floor(n / 60) + '分' + String(n % 60).padStart(2, '0') + '秒'
}
