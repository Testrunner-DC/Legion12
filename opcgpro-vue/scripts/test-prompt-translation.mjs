import assert from 'node:assert/strict'
import { parse, compileTemplate } from 'vue/compiler-sfc'
import * as Vue from 'vue'
import { playerLanguage } from './playerLanguage.ts'

// Render transformed markup. A callback must remain callable even if its name
// matches a display attribute. Literal option IDs must survive translation too.
const source = `<script setup>const choice = 'skip'</script>
<template><OtherPanel label="取消" :title="label" :[field]="label" :option="choice" />
<button :title="label(choice)" @click="answer(choice)">{{ label(choice) }}</button></template>`
const file = '/src/l12/game/GameBoard.vue'
const transformed = playerLanguage().transform(source, file).code
const template = parse(transformed).descriptor.template.content
const result = compileTemplate({ source:template, filename:file, id:'ownership', compilerOptions:{ mode:'function', prefixIdentifiers:true } })
assert.deepEqual(result.errors, [])
const render = new Function('Vue', result.code)({ ...Vue, resolveComponent: name => name })
const sent = []
const label = id => id === 'skip' ? '不发动' : '取消'
const view = render({ label, choice:'skip', field:'alt', answer:id=>sent.push(id),
  l12UiText: value => 'UI ' + value, l12BattleText: text => 'Battle ' + text }, [])
const [panel, button] = view.children
assert.equal(panel.props.title('skip'), '不发动')
assert.equal(panel.props.alt, label)
assert.equal(panel.props.label, '取消')
assert.equal(panel.props.option, 'skip')
assert.equal(button.props.title, 'Battle 不发动')
assert.equal(button.children, 'Battle 不发动')
button.props.onClick()
assert.deepEqual(sent, ['skip'])
