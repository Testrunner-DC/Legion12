import assert from 'node:assert/strict'
import { readFileSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'
import {
  profileUsesAggregatedStatisticsWithoutReplayHistory,
  replayEntryTemplateContract,
} from '../opcgpro-vue/scripts/replay-entry-template-contract.mjs'
import '../opcgpro-vue/scripts/test-a3-replay-entry-template-contract.mjs'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const source = readFileSync(join(root, 'opcgpro-vue', 'src', 'l12', 'MatchRecords.vue'), 'utf8')
const profile = readFileSync(join(root, 'opcgpro-vue', 'src', 'l12', 'site', 'ProfilePage.vue'), 'utf8')
const replayPage = readFileSync(join(root, 'opcgpro-vue', 'src', 'l12', 'ReplayPage.vue'), 'utf8')
const gameBoard = readFileSync(join(root, 'opcgpro-vue', 'src', 'l12', 'game', 'GameBoard.vue'), 'utf8')
const replayTemplate = replayEntryTemplateContract({ matchRecords: source, replayPage, gameBoard })

assert.match(source, /platformRequest<MatchSummary\[]>\('\/api\/matches\?limit=10',\s*\{\s*signal:\s*controller\.signal\s*\}\)/,
  'player replay entry must request the retained 10-match window with cancellation')
assert.doesNotMatch(source, /\/api\/matches\?limit=(?:1[1-9]|[2-9]\d|[1-9]\d{2,})/,
  'player replay entry must not request more than the retained window')
assert.equal(replayTemplate.recordsHeaderAndImport, true,
  'player replay entry must expose the real retention heading and JSON import control')
assert.equal(profileUsesAggregatedStatisticsWithoutReplayHistory(profile), true,
  'profile statistics must not recreate a second replay-history entry outside MatchRecords')

const model = readFileSync(join(root, 'opcgpro-vue', 'src', 'l12', 'replayModel.ts'), 'utf8')
assert.match(model, /compatibilityVersion:\s*replayCompatibilityVersion/,
  'exported JSON must declare the playback compatibility version')
assert.match(model, /throw new Error\('版本已更新'\)/,
  'incompatible imported JSON must use the requested concise player message')
assert.match(source, /await exportPlayerReplayBlob\(matchId, controller\.signal\)/,
  'export must use the cancellable player archive writer')
const { runPlayerReplayPagingTests } = await import('../opcgpro-vue/scripts/test-player-replay-paging.mjs')
const paging = await runPlayerReplayPagingTests()
assert.ok(paging.length > 0)
assert.deepEqual(paging.filter(test => !test.passed), [], 'player paging, compact JSON and privacy checks')

console.log('L12 player replay UI contract checks passed.')
