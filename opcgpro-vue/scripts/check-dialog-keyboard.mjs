import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'

// Site-wide keyboard contract for dialogs.  A dialog that cannot be closed with Escape
// strands keyboard users; the six exceptions below are deliberate and must keep their
// stated reason, so this guard fails both on a NEW offender and on a stale exception.
const root = process.cwd()
const allowed = new Map([
  ['src/l12/site/FriendRequestNotifications.vue', 'persistent friend request notice, dismissed by its own action'],
  ['src/l12/site/FriendChallengeNotifications.vue', 'persistent challenge notice, dismissed by its own action'],
  ['src/l12/site/RankedIntegrityNotice.vue', 'penalty notice the player must read'],
  ['src/l12/site/SeasonSummaryNotice.vue', 'season settlement announcement'],
  ['src/l12/site/ProfilePage.vue', 'mandatory username-change gate, must not be bypassed'],
  ['src/l12/tutorial/TutorialGuidanceOverlay.vue', 'tutorial guidance, Escape would skip the lesson'],
])

const found = new Set()
const walk = dir => {
  for (const name of readdirSync(dir)) {
    const full = join(dir, name)
    if (statSync(full).isDirectory()) { walk(full); continue }
    if (!name.endsWith('.vue')) continue
    const src = readFileSync(full, 'utf8')
    if (!src.includes('role="dialog"')) continue
    const rel = relative(root, full).replace(/\\/g, '/')
    const helper = /from '[^']*bugFeedbackEntry'/.test(src) && src.includes('handleDialogKeydown')
    const local = /addEventListener\('keydown'/.test(src) && /event\.key (?:===|!==) 'Escape'/.test(src)
    const modifier = /@keydown(?:\.[a-z]+\.)*\.esc|@keydown\.esc/.test(src)
    const boundKeydown = /@keydown=/.test(src) && /event\.key (?:===|!==) 'Escape'/.test(src)
    if (!helper && !local && !modifier && !boundKeydown) found.add(rel)
  }
}
walk(join(root, 'src/l12'))

const unexpected = [...found].filter(f => !allowed.has(f))
const stale = [...allowed.keys()].filter(f => !found.has(f))
if (unexpected.length || stale.length) {
  if (unexpected.length) console.error('Dialogs without a keyboard exit: ' + unexpected.join(', '))
  if (stale.length) console.error('Stale dialog allowlist entries (now fixed): ' + stale.join(', '))
  process.exit(1)
}
console.log(`Dialog keyboard contract passed: ${found.size} deliberate exceptions, no new offenders.`)
