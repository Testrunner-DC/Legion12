export function sortParams(order: string): Record<string, string> {
  const [sort, direction] = order.split(':')
  return sort && (direction === 'asc' || direction === 'desc') ? { sort, direction } : {}
}

// The input is already in the report's deterministic default order. Preserve
// that order for ties and never reverse missing values into the first rows.
export function rankRows<T>(rows: readonly T[], order: string,
  metrics: Record<string, (row: T) => number | null | undefined>): T[] {
  const { sort, direction } = sortParams(order)
  const metric = sort && metrics[sort]
  if (!metric) return rows.slice()
  const key = (row: T) => {
    const n = metric(row)
    return n == null || !Number.isFinite(n) ? Infinity : direction === 'asc' ? n : -n
  }
  return rows.slice().sort((a,b) => key(a) - key(b))
}
