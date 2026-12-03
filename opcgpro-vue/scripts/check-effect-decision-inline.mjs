import assert from 'node:assert/strict'
import { canInlineConfirm, inlineDecisionBlocker, INLINE_DECISION_MAX_LINES } from '../src/l12/game/effectDecisionInline.ts'

// User ruling 2026-11-23 (D1 = option C): a binary effect decision may leave the
// modal panel only when none of the three fallback conditions hold.
const base = { binary: true, sourceOnField: true, sourceBusy: false, estimatedLines: 2 }

assert.equal(INLINE_DECISION_MAX_LINES, 2)
assert.equal(canInlineConfirm(base), true, 'a short binary decision with a live source may inline')
assert.equal(inlineDecisionBlocker(base), null)

assert.equal(canInlineConfirm({ ...base, binary: false }), false, 'multi-choice decisions stay modal')
assert.equal(inlineDecisionBlocker({ ...base, binary: false }), 'binary')

assert.equal(canInlineConfirm({ ...base, sourceOnField: false }), false, 'a source that left the field must fall back to the modal')
assert.equal(inlineDecisionBlocker({ ...base, sourceOnField: false }), 'source-left-field')

assert.equal(canInlineConfirm({ ...base, sourceBusy: true }), false, 'a source busy with a zone animation must fall back to the modal')
assert.equal(inlineDecisionBlocker({ ...base, sourceBusy: true }), 'source-busy')

assert.equal(canInlineConfirm({ ...base, estimatedLines: 3 }), false, 'text longer than two lines must fall back to the modal')
assert.equal(inlineDecisionBlocker({ ...base, estimatedLines: 3 }), 'long-text')

assert.equal(canInlineConfirm({ ...base, estimatedLines: 1 }), true, 'a single-line effect still inlines')

console.log('Effect decision inline rules passed: 3 fallback conditions plus the binary gate.')
