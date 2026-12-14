import assert from 'node:assert/strict'
import { readdirSync, readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import path from 'node:path'
import { parse } from '@vue/compiler-sfc'

// Inspect the actual controls. Importing SingleCardPicker elsewhere in the page
// must not mask another select, completion list, or ad-hoc card combo box.
const root = fileURLToPath(new URL('../src/', import.meta.url))
const attr = (node, key) => node.props.find(p => p.name === key)?.value?.content
const cardBinding = /(?:\b(?:card|master|art|legion|city)\.(?:id|cardId|instanceId|nameZh)|\b(?:[\w.]*?(?:masterId|instanceId|cardId|homeCityFilter|masterFilter|alternateArtSelections|masterFacets|opponent|plazaMasters|homeCities)|cards|masters|publicCards|fieldLegions|defendingLegions|selectedAlternateArts)\b|\.nameZh\b|(?:v-model|:value)="(?:card|master)"|\bS\d{2}-\d+\w*)/i
const controlTags = /^(?:select|datalist|(?:el-|a-|v-)?(?:cascader|autocomplete|combobox)|.*(?:select|dropdown|combobox|autocomplete))$/i
function violations(source, filename) {
  const { descriptor, errors } = parse(source, { filename, sourceMap: false })
  assert.equal(errors.length, 0, filename)
  const hits = []
  function visit(n) {
    if (n.type === 1) {
      const props = n.props.map(p => p.loc.source).join(' ')
      const role = attr(n, 'role')
      const list = n.tag === 'input' && /(?:^|\s):?list=/.test(props)
      const custom = role === 'combobox' || role === 'listbox' || attr(n, 'aria-haspopup') === 'listbox'
      if (list || custom || controlTags.test(n.tag)) {
        const body = n.loc.source
        if (cardBinding.test(body) || /(?:选[择取]|全部|任意|指定)(?:对方|该方|目标)?(?:主宰|军团|单卡|卡牌)|卡名或编号|(?:card|master)(?:-?select|-?dropdown|-?combobox)/i.test(body))
          hits.push(filename + ':' + n.loc.start.line + ' ' + n.tag)
      }
    }
    for (const c of n.children ?? []) visit(c)
  }
  if (descriptor.template?.ast) visit(descriptor.template.ast)
  return hits
}
function check(html) {
  return violations('<template>' + html + '</template>', 'fixture.vue').length
}
assert.equal(check('<SingleCardPicker/><select v-model="filters.masterId"/>'), 1)
assert.equal(check('<input list="x" v-model="filters.cardId"><datalist id="x"><option v-for="c in cards" :value="c.id"/></datalist>'), 2)
assert.equal(check('<div role="listbox"><button v-for="c in candidates">{{c.nameZh}}</button></div>'), 1)
assert.equal(check('<CardDropdown v-model="chosen"/>'), 1)
assert.equal(check('<select v-model="sort"><option>主宰使用率</option></select><select v-model="cardType"><option>主宰</option></select>'), 0)
assert.equal(check('<div role="listbox"><button v-for="user in candidates">{{user.displayName}}</button></div>'), 0)
const bad = []
for (const file of readdirSync(root, { recursive: true })) {
  if (!/\.(?:vue|[jt]sx?)$/.test(file)) continue
  const s = readFileSync(path.join(root, file), 'utf8')
  if (file.endsWith('.vue')) bad.push(...violations(s, file))
  if (/(?:createElement|createVNode|\bh)\(\s*['"](?:select|datalist)['"]/.test(s) && cardBinding.test(s))
    bad.push(file + ' programmatic select')
}
assert.deepEqual(bad, [], 'Use SingleCardPicker for specific cards, masters, artwork and board instances:\n' + bad.join('\n'))
console.log('Single-card selection contract passed')
