/**
 * Conditional downgrade of a binary effect decision (发动 / 不发动) from the modal
 * prompt panel to an in-battle confirm bar (user ruling 2026-11-23, option C).
 *
 * The modal stays for the three cases where an inline bar would lose information:
 * the source card is no longer on the field, the source is busy with a zone-move
 * animation, or the effect text needs more than two lines.
 */
export const INLINE_DECISION_MAX_LINES = 2

export type InlineDecisionFacts = {
  /** Exactly two choices, one activate and one decline, choose-one. */
  binary: boolean
  /** The card that produced the effect is still visible on its owner's field. */
  sourceOnField: boolean
  /** A zone-move or combat animation currently owns the source card. */
  sourceBusy: boolean
  /** Estimated rendered line count of the effect text at the current type scale. */
  estimatedLines: number
}

export type InlineDecisionReason = 'binary' | 'source-left-field' | 'source-busy' | 'long-text'

/** True when the decision may leave the modal and render as an inline confirm bar. */
export function canInlineConfirm(facts: InlineDecisionFacts): boolean {
  return inlineDecisionBlocker(facts) === null
}

/** The first reason the decision must stay modal, or null when it may inline. */
export function inlineDecisionBlocker(facts: InlineDecisionFacts): InlineDecisionReason | null {
  if (!facts.binary) return 'binary'
  if (!facts.sourceOnField) return 'source-left-field'
  if (facts.sourceBusy) return 'source-busy'
  if (facts.estimatedLines > INLINE_DECISION_MAX_LINES) return 'long-text'
  return null
}
