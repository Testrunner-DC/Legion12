export interface RuleRulingOrderValue {
  id: string
  recordedAt: string
  main?: string
  scope?: string
  cardIds: readonly string[]
}

export type ResolveCardNumber = (cardId: string) => string | undefined

export function compareCardNumbers(left: string, right: string) {
  return left.localeCompare(right, 'zh-CN', { numeric: true, sensitivity: 'base' })
}

export function rulingCardSortKey(item: RuleRulingOrderValue, resolveCardNumber: ResolveCardNumber) {
  const primary = item.main && item.cardIds.includes(item.main) ? resolveCardNumber(item.main) : undefined
  return primary || item.cardIds.map(resolveCardNumber).filter((value): value is string => Boolean(value))
    .sort(compareCardNumbers)[0] || ''
}

export function compareCardRulingsByNumber(
  left: RuleRulingOrderValue,
  right: RuleRulingOrderValue,
  resolveCardNumber: ResolveCardNumber,
) {
  const leftCard = rulingCardSortKey(left, resolveCardNumber)
  const rightCard = rulingCardSortKey(right, resolveCardNumber)
  const leftGroup = leftCard ? 0 : left.cardIds.length ? 1 : 2
  const rightGroup = rightCard ? 0 : right.cardIds.length ? 1 : 2
  return leftGroup - rightGroup
    || (leftCard && rightCard ? compareCardNumbers(leftCard, rightCard) : 0)
    || Number(right.scope === 'errata') - Number(left.scope === 'errata')
    || right.recordedAt.localeCompare(left.recordedAt)
    || compareCardNumbers(left.id, right.id)
}

export function compareRulingsByScoreAndDate(
  left: Pick<RuleRulingOrderValue, 'id' | 'recordedAt'>,
  right: Pick<RuleRulingOrderValue, 'id' | 'recordedAt'>,
  leftScore: number,
  rightScore: number,
) {
  return rightScore - leftScore
    || right.recordedAt.localeCompare(left.recordedAt)
    || compareCardNumbers(left.id, right.id)
}
