import { inject, provide, shallowRef, watch, type InjectionKey } from 'vue'
import { rankedApi, type RankedLeaderboardEntry, type RankedSeasonHistory } from '../platform'

type Scoreboard = Awaited<ReturnType<typeof rankedApi.leaderboard>>
type Player = RankedLeaderboardEntry & { favoriteMasterId?: string | null; favoriteMasterName?: string | null }
type Sample<T> = { at: number; value: T }

// Snapshot the public tables on the same monotonic clock as the delayed game.
// Never infer a safe timestamp from summary.updatedAt (last match, not read time).
function buffer<T>(intervalMs: number, loadPage: () => Promise<T>) {
  const samples = shallowRef<Sample<T>[]>([])
  function run() {
    let disposed = false
    let timer = 0
    async function update() {
      try {
        const value = await loadPage()
        if (!disposed) samples.value = [...samples.value.slice(-2), { at: performance.now(), value }]
      } catch {
        // A failed table must not prevent the other programs from airing.
      } finally {
        if (!disposed) timer = window.setTimeout(update, intervalMs)
      }
    }
    void update()
    return () => {
      disposed = true
      window.clearTimeout(timer)
      samples.value = []
    }
  }
  function read(delay: number) {
    const until = performance.now() - Math.max(0, delay) * 1000
    return samples.value.filter(s => s.at <= until && s.at >= until - intervalMs * 2).at(-1)?.value
  }
  return { run, read }
}

function seasonPages(data: Scoreboard) {
  if (data.rangeLimited || data.analytics?.range !== 'season') return []
  const { masters, matchups, seasonName } = data.analytics
  const season = seasonName || '本赛季'
  const players: Player[] = data.players.slice(0, 10)
  const byMaster = new Map(masters.map(m => [m.masterId, m.masterName]))
  // A match contributes one row in each direction. Skip mirror matches, whose
  // denominator counts both appearances, and never count a pair twice.
  const pairs = matchups.filter(m => m.masterId < m.opponentMasterId && m.games > 0 &&
    byMaster.has(m.masterId) && byMaster.has(m.opponentMasterId) && Number.isFinite(m.winRate))
    .sort((a, b) => b.games - a.games).slice(0, 4)
    .map(m => ({ ...m, left: byMaster.get(m.masterId), right: byMaster.get(m.opponentMasterId) }))
  // Same sorting and sample policy as RankingsPage. Rates are already percentages.
  const top = (key: 'usageRate' | 'winRate') => masters.filter(m => m.games > 0 && Number.isFinite(m[key]))
    .sort((a, b) => b[key] - a[key] || b.games - a.games ||
      (key === 'usageRate' ? b.winRate - a.winRate : 0) || a.masterName.localeCompare(b.masterName, 'zh-CN'))
    .slice(0, 5).map(m => ({ ...m, rate: m[key] }))
  return [
    { kind: 'players', title: '天梯排位榜', season, rows: players },
    { kind: 'usage', title: '主宰使用榜', season, rows: top('usageRate') },
    { kind: 'wins', title: '主宰胜率榜', season, rows: top('winRate') },
    { kind: 'matchups', title: '热门对阵', season, rows: pairs },
  ] as const
}

function honorPages(data: RankedSeasonHistory) {
  const honors = data.honors.filter(row => row.winners.length)
  const season = honors[0]?.seasonName
  if (!season) return []
  const rows = honors.filter(row => row.seasonName === season).slice(0, 5)
  return [{ kind: 'honors', title: '历史荣誉', season, rows }] as const
}

function createFeed(enabled: () => boolean) {
  const season = buffer(60_000, async () => seasonPages(await rankedApi.leaderboard('', 'season')))
  const archive = buffer(300_000, async () => honorPages(await rankedApi.history()))
  watch(enabled, (on, _, cleanup) => {
    if (!on) return
    const stopSeason = season.run()
    const stopArchive = archive.run()
    cleanup(() => { stopSeason(); stopArchive() })
  }, { immediate: true })
  return (delay: number) => [...season.read(delay) ?? [], ...archive.read(delay) ?? []].filter(p => p.rows.length)
}

const feedKey: InjectionKey<ReturnType<typeof createFeed>> = Symbol('director-rankings')
export type RankingPage = ReturnType<ReturnType<typeof createFeed>>[number]

export function useDirectorRankingsFeed(enabled: () => boolean) {
  provide(feedKey, createFeed(enabled))
}

export function useRankingsPages() {
  return inject(feedKey, () => createFeed(() => true), true)
}
