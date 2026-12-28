import type { PlayerStatistics, PlayerStatisticsRange, TournamentReputationPage, TournamentReputationQuery } from './platform'

// Only send the three documented fields. The self-service path must never accept
// a target id, even when a caller supplies extra runtime properties.
function reputationParams(query: TournamentReputationQuery) {
  const params = new URLSearchParams({ page: String(query.page ?? 1), pageSize: String(query.pageSize ?? 20) })
  if (query.expectedRevision !== undefined) params.set('expectedRevision', String(query.expectedRevision))
  return params
}

type Read = <T>(path: string) => Promise<T>

export function createPlayerReads(request: Read) {
  return {
    tournamentReputation: (query: TournamentReputationQuery = {}) =>
      request<TournamentReputationPage>(`/api/me/tournament-reputation?${reputationParams(query)}`),
    statistics: (range: PlayerStatisticsRange = 'season') =>
      request<PlayerStatistics>(`/api/me/statistics?range=${encodeURIComponent(range)}`),
  }
}

export function createAccountReputationRead(request: Read) {
  return (id: string, query: TournamentReputationQuery = {}) =>
    request<TournamentReputationPage>(`/api/admin/accounts/${encodeURIComponent(id)}/tournament-reputation?${reputationParams(query)}`)
}
