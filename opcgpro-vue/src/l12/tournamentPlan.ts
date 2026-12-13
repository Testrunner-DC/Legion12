import type { PublicTournamentDetail, Tournament, TournamentCreateInput, TournamentStartCheck } from './platform'

type Saved = Tournament | PublicTournamentDetail
export type PlanSource = Saved | TournamentCreateInput

export function planOf(item: PlanSource, check?: TournamentStartCheck) {
  const rules = 'swissRounds' in item ? item : item.rules
  const supplement = 'status' in item ? item.supplement : undefined
  return {
    format: check?.format ?? item.format,
    maxPlayers: item.maxPlayers,
    swissRounds: check ? check.swissRounds : rules.swissRounds,
    cutSize: check ? check.cutSize : rules.cutSize,
    supplementMinutes: supplement?.minutes ?? ('supplementMinutes' in item ? item.supplementMinutes : undefined),
    registrationOpensAt: item.registrationOpensAt,
    registrationClosesAt: item.registrationClosesAt,
    startAt: item.startAt,
    lateGraceMinutes: rules.lateGraceMinutes,
    timeControl: rules.timeControl,
  }
}

export function planTime(value?: string | null, empty = '待定') {
  if (!value) return empty
  const date = new Date(value)
  if (!Number.isFinite(date.getTime())) return '请检查时间'
  return date.toLocaleString('zh-CN', { year: 'numeric', month: '2-digit', day: '2-digit', hour: '2-digit', minute: '2-digit',
    second: date.getSeconds() ? '2-digit' : undefined, hourCycle: 'h23', timeZoneName: 'short' })
}

export function supplementDuration(minutes?: number) {
  if (minutes == null) return '未公布'
  return minutes === 0 ? '由主办者手动结束' : minutes + ' 分钟'
}

type Snapshot = Pick<ReturnType<typeof planOf>, 'maxPlayers' | 'swissRounds' | 'supplementMinutes'
  | 'registrationOpensAt' | 'registrationClosesAt' | 'startAt'>
export function planDifferences(before: Snapshot, after: Snapshot) {
  const changes: string[] = []
  function compare(label: string, from: string, to: string) {
    if (from !== to) changes.push(label + ' ' + from + ' → ' + to)
  }
  compare('人数上限', before.maxPlayers + ' 人', after.maxPlayers + ' 人')
  if (before.swissRounds && after.swissRounds)
    compare('瑞士轮数', before.swissRounds + ' 轮', after.swissRounds + ' 轮')
  if (before.supplementMinutes != null && after.supplementMinutes != null)
    compare('补录时长', supplementDuration(before.supplementMinutes), supplementDuration(after.supplementMinutes))
  compare('开放报名', planTime(before.registrationOpensAt, '不限'), planTime(after.registrationOpensAt, '不限'))
  compare('报名截止', planTime(before.registrationClosesAt, '未设置'), planTime(after.registrationClosesAt, '未设置'))
  compare('计划开赛', planTime(before.startAt), planTime(after.startAt))
  return changes
}

// Keep only the public, editable values in memory, never a previous roster or permission-scoped DTO.
export type PlanHistory = { code: string; snapshot: Snapshot; changes: string[] }
export function updatePlanHistory(item: Saved, previous?: PlanHistory): PlanHistory {
  const { maxPlayers, swissRounds, supplementMinutes, registrationOpensAt, registrationClosesAt, startAt } = planOf(item)
  const snapshot = { maxPlayers, swissRounds, supplementMinutes, registrationOpensAt, registrationClosesAt, startAt }
  if (!previous || item.code !== previous.code || item.status !== 'registration')
    return { code: item.code, snapshot, changes: [] }
  const changes = planDifferences(previous.snapshot, snapshot)
  return { code: item.code, snapshot, changes: changes.length ? changes : previous.changes }
}

const integer = (value: number | undefined, min: number, max: number) =>
  typeof value === 'number' && Number.isInteger(value) && value >= min && value <= max

export function scheduleError(input: Pick<TournamentCreateInput, 'format' | 'maxPlayers' | 'swissRounds' | 'cutSize'>) {
  if (!integer(input.maxPlayers, 2, 256)) return '人数上限请填 2 至 256 的整数'
  if (input.format !== 'single' && !integer(input.swissRounds, 1, 20)) return '瑞士轮数请填 1 至 20 的整数'
  if (input.format === 'swiss-cut' && !integer(input.cutSize, 2, input.maxPlayers))
    return '晋级人数请填 2 至 ' + input.maxPlayers + ' 的整数，不能超过人数上限'
  return ''
}

export function timingError(form: TournamentCreateInput) {
  if (!integer(form.lateGraceMinutes, 0, 60)) return '迟到宽限请填 0 至 60 的整数'
  if (form.operationMode === 'automated' && !integer(form.intermissionMinutes, 0, 60))
    return '轮间准备请填 0 至 60 的整数'
  const t = form.timeControl
  if (!integer(t.totalTimeSeconds, 300, 7200)) return '总时限应为 5 至 120 分钟'
  if (!integer(t.operationTimeSeconds, 15, Math.min(t.totalTimeSeconds, 900))) return '单次操作应为 0.25 至 15 分钟，且不得超过总时限'
  if (!integer(t.reconnectGraceSeconds, 15, 900)) return '断线宽限应为 0.25 至 15 分钟'
  if (!integer(t.disasterDecisionSeconds, 10, 300) || !integer(t.mulliganDecisionSeconds, 10, 300))
    return '请检查天灾和调度决定时限'
  return ''
}
