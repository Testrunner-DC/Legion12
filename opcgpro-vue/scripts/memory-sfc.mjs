import { readFileSync } from 'node:fs'
import ts from 'typescript'
import { parse, compileScript } from '@vue/compiler-sfc'
import * as vue from 'vue'

// Compile once, execute once per fixture. Never share mocks or component state.
export function compileMemorySfc(url, id) {
  const source = readFileSync(url, 'utf8')
  const filename = url.pathname.split('/').pop()
  const { descriptor, errors } = parse(source, { filename })
  if (errors.length) throw errors[0]
  const compiled = compileScript(descriptor, { id, inlineTemplate: true })
  const { outputText } = ts.transpileModule(compiled.content, {
    compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 },
  })
  const execute = new Function('require', 'module', 'exports', outputText)
  function load(resolve) {
    const module = { exports: {} }
    execute(resolve, module, module.exports)
    return module.exports.default
  }
  return { source, imports: compiled.imports, load }
}

export function createMemoryHost({ allowStatic = false } = {}) {
  const element = (tag, text = '') => Object.assign(new EventTarget(), { tag, text, props: {}, children: [], parent: null })
  const body = element('body')
  const renderer = vue.createRenderer({
    createElement: tag => element(tag), createText: text => element('#text', text),
    createComment: text => element('#comment', text),
    setText: (node, text) => { node.text = text },
    setElementText: (node, text) => { node.text = text; node.children = [] },
    insert(child, parent, anchor) {
      if (child.parent) { const index = child.parent.children.indexOf(child); if (index >= 0) child.parent.children.splice(index, 1) }
      child.parent = parent
      const index = anchor ? parent.children.indexOf(anchor) : -1
      if (index < 0) parent.children.push(child); else parent.children.splice(index, 0, child)
    },
    remove(child) {
      if (child.parent) { const index = child.parent.children.indexOf(child); if (index >= 0) child.parent.children.splice(index, 1) }
      child.parent = null
    },
    patchProp: (node, key, _old, value) => { node.props[key] = value },
    parentNode: node => node.parent,
    nextSibling: node => node.parent?.children[node.parent.children.indexOf(node) + 1],
    querySelector: selector => selector === 'body' ? body : null,
    setScopeId() {},
    insertStaticContent(content, parent, anchor) {
      if (!allowStatic) throw Error('Unexpected static-content host operation')
      const node = element('#static', content)
      node.parent = parent
      const index = anchor ? parent.children.indexOf(anchor) : -1
      if (index < 0) parent.children.push(node); else parent.children.splice(index, 0, node)
      return [node, node]
    },
  })
  return { renderer, element, body }
}

export function importTs(relative, imports = {}) {
  const module = { exports: {} }
  const source = readFileSync(new URL('../src/l12/' + relative, import.meta.url), 'utf8')
  const output = ts.transpileModule(source, { compilerOptions: {
    module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022,
  } }).outputText
  new Function('require', 'module', 'exports', output)(id => {
    if (Object.hasOwn(imports, id)) return imports[id]
    throw new Error('Unexpected helper dependency ' + id)
  }, module, module.exports)
  return module.exports
}
