import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import { posix as path } from 'node:path'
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

export function references(name, text) {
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
    for (const [kind, specifier] of references(from, load(from))) {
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
  return { nodes: [...nodes], edges, computed, unresolved, eager, includingLazy: cyclicEdges(edges) }
}

export function projectInventory() {
  const listed = (...options) => execFileSync('git', ['ls-files', '-z', ...options, '--', prefix, '*.csproj'],
    { cwd: root, encoding: 'utf8' }).split('\0').filter(Boolean)
  // An unstaged rename leaves the previous name in Git's index.
  const removed = new Set(listed('--deleted'))
  const files = listed('--cached', '--others', '--exclude-standard').filter(file => !removed.has(file))
  return inventory(files, read)
}
