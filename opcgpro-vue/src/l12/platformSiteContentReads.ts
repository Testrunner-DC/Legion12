import type { Article, ArticleSummary, SiteCategory, SiteContentKind,
  SiteHomePayload, SiteHomeSummaryPayload } from './platformSiteContentContracts'

type ArticleQuery = { category?: string; search?: string; limit?: number; kind?: SiteContentKind }

function articleSearch(query: ArticleQuery) {
  const params = new URLSearchParams()
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== '') params.set(key, String(value))
  }
  return params.size ? '?' + params.toString() : ''
}

// Only supply paths. The platform client owns the session, cancellation and response handling.
export function createSiteContentReads(request: <T>(path: string) => Promise<T>) {
  return {
    articleApi: {
      get: (id: string) => request<Article>(`/api/articles/by-key/${encodeURIComponent(id)}`),
      summaries: (query: ArticleQuery = {}) => request<ArticleSummary[]>('/api/articles/summaries' + articleSearch(query)),
      list: (query: ArticleQuery = {}) => request<Article[]>('/api/articles' + articleSearch(query)),
    },
    siteContentApi: {
      home: () => request<SiteHomePayload>('/api/site/home'),
      homeSummary: () => request<SiteHomeSummaryPayload>('/api/site/home-summary'),
      categories: (kind?: SiteContentKind) => request<SiteCategory[]>(`/api/site/categories${kind ? `?kind=${encodeURIComponent(kind)}` : ''}`),
    },
  }
}
