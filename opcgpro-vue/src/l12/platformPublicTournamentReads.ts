import type { PublicTournamentDetail, PublicTournamentPage } from './platform'
import { readQuery } from './platformReadQuery.ts'

type TournamentQuery = { section?: 'discover' | 'history'; format?: string; search?: string; page?: number; pageSize?: number; startFrom?: string; startTo?: string }

// Identity and permission handling stay inside the injected transport.
export function createPublicTournamentReads(request: <T>(path: string, init?: Pick<RequestInit, 'cache'>) => Promise<T>) {
  return {
    summaries: (query: TournamentQuery = {}) =>
      request<PublicTournamentPage>('/api/public/tournaments/summaries' + readQuery(query)),
    getByCode: (code: string) =>
      request<PublicTournamentDetail>('/api/public/tournaments/code/' + encodeURIComponent(code), { cache: 'no-store' }),
  }
}
