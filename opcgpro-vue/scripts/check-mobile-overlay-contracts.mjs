import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'

// Static guards for the battle overlay chrome.  They encode the two defects that
// shipped because the visual harness could not see the landscape host at all:
// a Teleport host that outranks every other floating layer, and compact drawers
// stretched to the full host while their own centring transform still applied.
const root = resolve(import.meta.dirname, '..')
const read = path => readFileSync(resolve(root, path), 'utf8')
const css = read('src/l12/mobileViewport.css')
const globalStyle = read('src/style.css')
const board = read('src/l12/game/GameBoard.vue')
const gamePage = read('src/l12/GamePage.vue')

const failures = []
const check = (condition, message) => { if (!condition) failures.push(message) }

// 1. One stacking scale, and the battle host must stay below the page-level modal.
const scale = Object.fromEntries([...globalStyle.matchAll(/--l12-z-([\w-]+):\s*(\d+)/g)].map(m => [m[1], Number(m[2])]))
check(Object.keys(scale).length >= 5, 'style.css must define the --l12-z-* stacking scale')
check(scale['battle-overlay'] !== undefined && scale.toast !== undefined && scale.gm !== undefined,
  'the stacking scale must cover battle-overlay, toast and gm')
check(scale['battle-overlay'] < scale['battle-control'] && scale['battle-control'] < scale.toast && scale.toast < scale.modal,
  'stacking order must be battle-overlay < battle-control < toast < modal')

const hostRule = css.match(/#l12-landscape-teleports\s*\{[^}]*\}/)?.[0] ?? ''
check(hostRule !== '', '#l12-landscape-teleports must keep a single host rule')
check(!/z-index:\s*\d{4,}/.test(hostRule), 'the Teleport host must not hard-code a large z-index')
check(/z-index:\s*var\(--l12-z-battle-overlay/.test(hostRule), 'the Teleport host must use the battle-overlay token')

// 2. Compact drawers own their geometry; the full-host rule must skip them.
const fullHostRule = css.match(/html\[data-l12-viewport\] #l12-landscape-teleports \.mobile-safe-overlay:not\(\.minimized\)[^{]*\{[^}]*\}/)?.[0] ?? ''
check(fullHostRule !== '', 'the full-host overlay rule must exist for genuine full-screen overlays')
for (const drawer of ['.mobile-record-overlay', '.mobile-morale-overlay']) {
  check(fullHostRule.includes(`:not(${drawer})`), `${drawer} must be excluded from the full-host overlay rule`)
  check(board.includes(drawer), `${drawer} must still be rendered by GameBoard.vue`)
}
const centred = [...board.matchAll(/transform:\s*translate\(-50%,\s*-50%\)/g)].length
check(centred > 0, 'the compact drawers are expected to centre themselves with translate(-50%,-50%)')

// 3. Every compact drawer needs a keyboard exit.
check(/event\.key\s*!==\s*'Escape'|event\.key\s*===\s*'Escape'/.test(board),
  'GameBoard.vue must handle Escape for its compact drawers')
check(/removeEventListener\('keydown'/.test(board), 'the Escape listener must be removed on unmount')

// 4. Page-level chrome keeps using the scale.
check(/--l12-z-modal/.test(gamePage), 'the battle settings mask must use the modal token')
check(!/z-index:\s*2100/.test(read('src/l12/game/GmPanel.vue')), 'GmPanel must not hard-code z-index 2100')

// 5. The confirm bars must not live inside the scaled stage any more.
check(board.includes('class="board-target-controls'), 'the board confirm bars must still exist')
const stageStart = board.indexOf('<div class="board-stage"')
// The PromptOverlay is the last child inside .board-stage; anything after it and
// before the closing tag of .board-viewport is a sibling of the scaled stage.
const stageEnd = board.indexOf('@response-targets-change="responseTargetIds = $event" />')
check(stageStart >= 0 && stageEnd > stageStart, 'unable to locate the scaled stage boundaries')
const stageBody = stageStart >= 0 && stageEnd > stageStart ? board.slice(stageStart, stageEnd) : ''
check(!stageBody.includes('class="board-target-controls'),
  'the confirm bars must be siblings of the scaled stage, not scaled with it')

if (failures.length) {
  console.error('Battle overlay contract failures:')
  for (const failure of failures) console.error(' - ' + failure)
  process.exit(1)
}
console.log('Battle overlay contracts passed: single z scale, compact drawers excluded from the full-host rule, Escape exit wired, confirm bars outside the scaled stage.')
