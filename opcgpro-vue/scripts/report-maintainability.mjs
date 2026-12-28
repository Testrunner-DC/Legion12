// Run from a checkout with history. Output contains paths and counts only.
import { execFileSync } from 'node:child_process'
import { fileURLToPath } from 'node:url'
import { projectInventory } from './module-graph.mjs'

const cwd = fileURLToPath(new URL('../../', import.meta.url))
const git = (...args) => execFileSync('git', ['-c', 'core.quotepath=false', ...args], { cwd, encoding: 'utf8', maxBuffer: 16 * 1024 * 1024 })
const client = 'opcgpro-vue/src/', server = '服务端WebSocket/TwelveLegions/'
const game = client + 'l12/game/'
const board = game + 'GameBoard.vue'
const pairs = [
  [game + 'PlayerMat.vue', board],
  [game + 'PromptOverlay.vue', board],
  [client + 'l12/L12DeckEditor.vue', client + 'l12/site/DeckLibraryPage.vue'],
  [client + 'l12/platform.ts', server + 'L12WebSocketServer.cs'],
  [server + 'L12GameEngine.cs', server + 'L12S1ExtendedEffects.cs'],
]
function summarize(commits) {
  return {
    count: commits.length,
    pairs: pairs.map(([a, b]) => ({
      a, b, touchesA: commits.filter(c => c.has(a)).length, touchesB: commits.filter(c => c.has(b)).length,
      together: commits.filter(c => c.has(a) && c.has(b)).length,
    })),
  }
}
function history(ref) {
  const version = git('rev-parse', '--verify', '--end-of-options', ref + '^{commit}').trim()
  const log = git('log', '-n', '150', '--no-merges', '--name-only', '--format=--%H', version, '--', client, server)
  const commits = log.split(/^--[a-f0-9]+$/m).slice(1).map(chunk => new Set(chunk.trim().split(/\r?\n/).filter(Boolean)))
  const small = commits.filter(files => files.size <= 10)
  const cross = files => [...files].some(f => f.startsWith(server)) && [...files].some(f => f.startsWith(client))
  return { version, all: summarize(commits), upToTenFiles: summarize(small),
    crossLayer: summarize(commits.filter(cross)), largerThanTenFiles: summarize(commits.filter(c => c.size > 10)) }
}
const graph = projectInventory()
const back = new Set(graph.includingLazy)
const lazy = graph.edges.filter(([, , kind]) => kind === 'dynamic')
const touched = new Set(pairs.flat())
const fan = Array.from(touched).filter(name => graph.nodes.includes(name)).map(name => ({
  name,
  importedBy: new Set(graph.edges.filter(([, to]) => to === name).map(([from]) => from)).size,
  imports: new Set(graph.edges.filter(([from]) => from === name).map(([, to]) => to)).size,
}))
console.log(JSON.stringify({
  graphScope: 'current checkout, frontend source modules and .NET project references',
  graph: { nodes: graph.nodes.length, references: graph.edges.length,
    eagerCycleEdges: graph.eager, lazy: lazy.length, returningLazy: lazy.filter(([from, to]) => back.has(from + ' -> ' + to)),
    computed: graph.computed, unresolved: graph.unresolved, fan },
  shallowHistory: git('rev-parse', '--is-shallow-repository').trim() === 'true',
  history: [history('HEAD'), ...process.argv.slice(2).map(history)],
}, null, 2))
