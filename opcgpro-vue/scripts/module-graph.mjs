import { execFileSync } from 'node:child_process'
import { readFileSync, readdirSync } from 'node:fs'
import { isAbsolute, join, posix as path } from 'node:path'
import { fileURLToPath } from 'node:url'
import { parse } from '@vue/compiler-sfc'
import ts from 'typescript'

const root = fileURLToPath(new URL('../../', import.meta.url))
const prefix = 'opcgpro-vue/src/'
const read = file => readFileSync(root + file, 'utf8')
const extensions = ['.ts', '.tsx', '.js', '.jsx', '.mjs', '.mts', '.vue']
const isCode = name => extensions.includes(path.extname(name)) && !/\.d\.[cm]?ts$/.test(name)

// A reverse path makes an edge cyclic. Keep edges, not just totals, to detect swaps.
export function cyclicEdges(edges) {
  const outgoing = new Map()
  for (const [from, to] of edges) {
    if (!outgoing.has(from)) outgoing.set(from, new Set())
    outgoing.get(from).add(to)
  }
  const result = []
  for (const [from, targets] of outgoing) {
    for (const to of targets) {
      const seen = new Set([to])
      for (const node of seen) {
        if (node === from) { result.push(from + ' -> ' + to); break }
        for (const next of outgoing.get(node) ?? []) seen.add(next)
      }
    }
  }
  return result.sort()
}

export function references(name, text, answers = []) {
  const blocks = []
  if (name.endsWith('.vue')) {
    const { descriptor, errors } = parse(text, { filename: name, sourceMap: false })
    if (errors.length) throw errors[0]
    for (const script of [descriptor.script, descriptor.scriptSetup]) {
      if (script) blocks.push(script.src ? 'import ' + JSON.stringify(script.src) : script.content)
    }
  } else blocks.push(text)
  const refs = []
  for (const block of blocks) {
    const ast = ts.createSourceFile(name, block, ts.ScriptTarget.Latest, false,
      /\.[jt]sx$/.test(name) ? ts.ScriptKind.TSX : ts.ScriptKind.TS)
    if (ast.parseDiagnostics.length) throw Error(name + ': ' + ast.parseDiagnostics[0].messageText)
    function visit(node) {
      if (ts.isPropertyAssignment(node) && node.name.text === 'type'
          && ts.isStringLiteralLike(node.initializer) && node.initializer.text === 'resolvePrompt') answers.push(name)
      if (ts.isImportDeclaration(node) || ts.isExportDeclaration(node)) {
        const clause = node.importClause
        if (node.isTypeOnly || clause?.isTypeOnly) return
        // Vite retains import { type T } as a side-effect import, but emits
        // only export {} for a re-export whose specifiers are all type-only.
        const exported = node.exportClause?.elements
        if (exported?.length && exported.every(item => item.isTypeOnly)) return
        if (node.moduleSpecifier) refs.push(['static', node.moduleSpecifier.text])
      } else if (ts.isCallExpression(node)) {
        const dynamic = node.expression.kind === ts.SyntaxKind.ImportKeyword
        if (dynamic || (ts.isIdentifier(node.expression) && node.expression.text === 'require')) {
          const arg = node.arguments[0]
          refs.push([dynamic ? 'dynamic' : 'static', arg && ts.isStringLiteralLike(arg) ? arg.text : null])
        }
      }
      ts.forEachChild(node, visit)
    }
    visit(ast)
  }
  return refs
}

export function inventory(files, load) {
  const answers = []
  const nodes = new Set(files.filter(file => file.startsWith(prefix) && isCode(file) || file.endsWith('.csproj')))
  const edges = [], computed = [], unresolved = []
  for (const from of nodes) {
    if (from.endsWith('.csproj')) {
      for (const match of load(from).matchAll(/<ProjectReference\b[^>]*?\bInclude\s*=\s*["']([^"']+)["']/gi)) {
        const to = path.join(path.dirname(from), match[1].replaceAll('\\', '/'))
        if (nodes.has(to)) edges.push([from, to, 'project'])
        else unresolved.push([from, to])
      }
      continue
    }
    for (const [kind, specifier] of references(from, load(from), answers)) {
      if (specifier === null) { computed.push(from); continue }
      if (!/^(\.|@\/|\/src\/)/.test(specifier) || specifier.includes('?')) continue
      const target = specifier.startsWith('.') ? path.join(path.dirname(from), specifier)
        : prefix + specifier.replace(/^(@|\/src)\//, '')
      if (path.extname(target) && !isCode(target) && files.includes(target)) continue
      const to = [target, ...extensions.flatMap(ext => [target + ext, target + '/index' + ext])]
        .find(candidate => nodes.has(candidate))
      if (to) edges.push([from, to, kind])
      else if (!path.extname(target) || isCode(target)) unresolved.push([from, specifier])
    }
  }
  const eager = cyclicEdges(edges.filter(([, , kind]) => kind !== 'dynamic'))
  return { nodes: [...nodes], answers, edges, computed, unresolved, eager, includingLazy: cyclicEdges(edges) }
}

// Canonical builds copy the frontend without .git or backend projects. The
// generated player ledger may differ. Still parse its actual staged imports.
export function stagedInventory(files, staged, source, copy) {
  const expected = new Set(files.filter(file => file.startsWith(prefix)))
  for (const file of staged) {
    if (!expected.delete(file)) throw Error('Unexpected staged module input: ' + file)
  }
  if (expected.size) throw Error('Missing staged module input: ' + expected.values().next().value)
  return inventory(files, file => {
    if (!file.startsWith(prefix)) return source(file)
    const content = copy(file)
    if (file !== prefix + 'l12/site/generatedPlayerRelease.ts' && content !== source(file)) {
      throw Error('Changed staged module: ' + file)
    }
    return content
  })
}

function* stagedFiles(directory = prefix) {
  for (const item of readdirSync(root + directory, { withFileTypes: true })) {
    const file = directory + item.name
    if (item.isDirectory()) yield* stagedFiles(file + '/')
    else if (item.isFile()) yield file
    else throw Error('Invalid staged module input: ' + file)
  }
}

export function projectInventory() {
  const repo = process.env.L12_QA_SOURCE_REPO
  const commit = process.env.L12_QA_SOURCE_COMMIT
  if (repo !== undefined || commit !== undefined) {
    if (!repo || !isAbsolute(repo) || !/^[a-f0-9]{40}$/.test(commit ?? '')) {
      throw Error('Incomplete module graph source binding')
    }
    const git = (...args) => execFileSync('git', args, { cwd: repo, encoding: 'utf8', windowsHide: true })
    if (git('rev-parse', 'HEAD').trim() !== commit ||
        git('status', '--porcelain=v1', '--untracked-files=all', '--', prefix, '*.csproj')) {
      throw Error('Module graph source moved or changed')
    }
    const files = git('ls-files', '--cached', '-z', '--', prefix, '*.csproj').split('\0').filter(Boolean)
    return stagedInventory(files, stagedFiles(), file => readFileSync(join(repo, file), 'utf8'), read)
  }
  const listed = (...options) => execFileSync('git', ['ls-files', '-z', ...options, '--', prefix, '*.csproj'],
    { cwd: root, encoding: 'utf8' }).split('\0').filter(Boolean)
  // An unstaged rename leaves the previous name in Git's index.
  const removed = new Set(listed('--deleted'))
  const files = listed('--cached', '--others', '--exclude-standard').filter(file => !removed.has(file))
  return inventory(files, read)
}
