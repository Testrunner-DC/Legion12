import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { buildPlayerHistory, loadLedger } from '../../scripts/release-ledger.mjs'

export function localPlayerHistory() {
  // The release builder has already installed its commit-bound module.
  const placeholder = new URL('../src/l12/site/generatedPlayerRelease.ts', import.meta.url)
  if (!readFileSync(placeholder, 'utf8').includes('__L12_LOCAL_PLAYER_HISTORY__')) return []
  const ledger = loadLedger(fileURLToPath(new URL('../../', import.meta.url)))
  return buildPlayerHistory(ledger.config, ledger.entries)
}
