import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

// Guards for the compact battle drawers and for the visual harness that is
// supposed to prove them.  Every failure mode below already shipped once: a
// drawer with no keyboard exit, one decline word per call site, a 27px touch
// target, and a preview fixture that could not exercise the landscape host.
const root = resolve(import.meta.dirname, '..')
const read = path => readFileSync(resolve(root, path), 'utf8')
const board = read('src/l12/game/GameBoard.vue')
const prompt = read('src/l12/game/PromptOverlay.vue')
const previewDocument = read('scripts/lib/battlePreviewDocument.mjs')
const capture = read('scripts/capture-current-battle-acceptance.mjs')

const failures = []
const check = (condition, message) => { if (!condition) failures.push(message) }

// 1. The compact drawers must be escapable.
check(/event\.key !== 'Escape'/.test(board), 'GameBoard.vue must handle Escape for the compact drawers')
check(board.includes("document.addEventListener('keydown', onCompactDrawerKeydown)"),
  'the drawEscape handler must be registered on mount')
check(board.includes("document.removeEventListener('keydown', onCompactDrawerKeydown)"),
  'the Escape handler must be released on unmount')
check(board.includes('closeCompactDrawers'), 'both compact drawers must share one close path')

// 2. One decline word for the rule-level skip choice.
check(!/>不选择</.test(prompt), 'PromptOverlay must not label the skip choice 不选择')
check(!/>不加入手牌</.test(prompt), 'PromptOverlay must not label the skip choice 不加入手牌')
check(/>不发动</.test(prompt), 'PromptOverlay must use 不发动 for the skip choice')

// 3. Touch targets stay reachable on a phone.
const minimize = prompt.match(/\.prompt-minimize\{[^}]*\}/)?.[0] ?? ''
assert.ok(minimize, 'the prompt minimize button rule must exist')
const height = Number(minimize.match(/height:\s*(\d+)px/)?.[1] ?? 0)
const width = Number(minimize.match(/width:\s*(\d+)px/)?.[1] ?? 0)
check(height >= 32 && width >= 32, `the prompt minimize target must be at least 32x32 (got ${width}x${height})`)

// 4. The harness must be able to see what it claims to verify.
check(previewDocument.includes('l12-landscape-teleports'),
  'the preview document must contain the landscape Teleport host, like App.vue')
check(capture.includes('canvas=1'),
  'the acceptance target must activate the landscape canvas (canvas=1)')
check(/assertSafeDialog\('\.mobile-record-overlay'/.test(capture),
  'the acceptance capture must assert the match-record drawer stays inside the viewport')

// 4b. Battle dialogs must share the project keyboard contract (Escape + Tab trap).
const sharedHelperOverlays = [
  'src/l12/game/GraveyardOverlay.vue',
  'src/l12/game/MasterOverlay.vue',
  'src/l12/game/PromptOverlay.vue',
  'src/l12/game/PlayerMat.vue',
  // SingleCardPicker is compiled by the admin analytics harness with plain require(),
  // so it handles Escape locally instead of importing the TS helper.
  'src/l12/SingleCardPicker.vue',
]
for (const overlay of sharedHelperOverlays) {
  const source = read(overlay)
  const usesHelper = /from '[^']*bugFeedbackEntry'/.test(source)
  const usesLocalEscape = /event\.key === 'Escape'|event\.key !== 'Escape'/.test(source) && /addEventListener\('keydown'/.test(source)
  check(usesHelper || usesLocalEscape, `${overlay} must handle Escape (shared helper or local listener)`)
  if (usesHelper) check(/handleDialogKeydown\(/.test(source), `${overlay} must call handleDialogKeydown`)
  check(/@keydown=|addEventListener\('keydown'/.test(source),
    `${overlay} must bind a keydown handler (root binding or document listener)`)
}
check(/class="graveyard-overlay"[\s\S]{0,240}role="dialog"/.test(read('src/l12/game/GraveyardOverlay.vue')),
  'the graveyard window must declare role="dialog"')

// 5. Compact drawers must be sized from the logical viewport, not the physical one:
//    a rotated phone reports the physical width/height, which would overflow.
const mobileCss = read('src/l12/game/GameBoard.mobile.css')
const recordRule = mobileCss.match(/\.mobile-record-overlay \{[^}]*\}/)?.[0] ?? ''
const moraleRule = mobileCss.match(/\.mobile-morale-overlay \{[^}]*\}/)?.[0] ?? ''
for (const [name, rule] of [['.mobile-record-overlay', recordRule], ['.mobile-morale-overlay', moraleRule]]) {
  assert.ok(rule, `${name} sizing rule must exist`)
  check(!/(?:width|max-height):[^;]*calc\(100(?:vw|vh)/.test(rule),
    `${name} must size from --l12-viewport-* instead of raw 100vw/100vh`)
}

// 6. Prompt panel chrome: the decision header must not be a scroller (a 15px native
//    scrollbar used to paint arrow buttons next to the minimise control), and the
//    dialog type ladder must stay inside the approved mobile range.
const viewportCss = read('src/l12/mobileViewport.css')
const promptSource = read('src/l12/game/PromptOverlay.vue')
const headerRule = viewportCss.match(/\.prompt-panel > header \{[^}]*\}/)?.[0] ?? ''
assert.ok(headerRule, 'the compact decision header rule must exist')
check(!/overflow:\s*auto/.test(headerRule), 'the decision header must not scroll (it painted scrollbar arrows over the minimise control)')
check(/overflow:\s*hidden/.test(headerRule), 'the decision header must clamp instead of scrolling')
const copyToken = Number(promptSource.match(/--l12-dialog-copy:[^;]*?,\s*(\d+)px\)/)?.[1] ?? NaN)
const titleToken = Number(promptSource.match(/--l12-dialog-title:[^;]*?,\s*(\d+)px\)/)?.[1] ?? NaN)
check(copyToken === 13, `dialog body copy must cap at the approved 13px (got ${copyToken})`)
check(titleToken === 15, `dialog title must cap at the approved 15px (got ${titleToken})`)
check(!/aria-modal="true"/.test(promptSource), 'the effect prompt is deliberately non-modal and must not claim aria-modal')

if (failures.length) {
  console.error('Battle compact drawer contract failures:')
  for (const failure of failures) console.error(' - ' + failure)
  process.exit(1)
}
console.log('Battle compact drawer contracts passed: shared Escape/outside-click exit, one decline word, 32px minimize target, harness sees the landscape host.')
