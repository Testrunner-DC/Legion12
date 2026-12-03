import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

// 2026-12-03 人类要求写入总原则：**不得对术语做二次翻译**。
// 起因：更新公告里把 otherworld 写成「异世界」（官方为「彼界」），把 Osiris 写成
// 「欧西里斯」（官方为「奥西里斯」）。玩家读到的名字和游戏里、规则里对不上。
// 这里以 docs/l12/术语表.json 为准，扫描玩家可见文案与源码字符串。

const root = path.resolve(import.meta.dirname, '..')
const repoRoot = path.resolve(root, '..')
const glossary = JSON.parse(fs.readFileSync(path.join(repoRoot, 'docs/l12/术语表.json'), 'utf8'))

let assertions = 0
const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }

const forbidden = []
for (const entry of glossary.entries) for (const variant of entry.forbidden) forbidden.push({ variant, canonical: entry.canonical })
check(forbidden.length > 0, '术语表必须至少登记一条禁用译名')

const collect = (directory, extensions) => {
  const files = []
  const walk = current => {
    for (const item of fs.readdirSync(current, { withFileTypes: true })) {
      if (item.name === 'node_modules' || item.name === 'dist' || item.name === 'dist-testrun') continue
      const full = path.join(current, item.name)
      if (item.isDirectory()) walk(full)
      else if (extensions.some(extension => item.name.endsWith(extension))) files.push(full)
    }
  }
  if (fs.existsSync(directory)) walk(directory)
  return files
}

// 官方原文文件是术语的**来源**，扫描它们等于用自己校验自己，必须排除。
const officialSources = new Set((glossary.officialTextSources ?? []).map(item => path.join(repoRoot, item)))
const targets = [
  ...collect(path.join(repoRoot, 'release-ledger/entries'), ['.json']),
  ...collect(path.join(root, 'src'), ['.vue', '.ts', '.json']),
].filter(file => !officialSources.has(file))
check(targets.length > 0, '未找到需要检查的文案文件')

const violations = []
for (const file of targets) {
  const lines = fs.readFileSync(file, 'utf8').split('\n')
  lines.forEach((line, index) => {
    for (const { variant, canonical } of forbidden)
      if (line.includes(variant)) violations.push(`${path.relative(repoRoot, file)}:${index + 1} 「${variant}」应为「${canonical}」`)
  })
}

check(violations.length === 0, '发现二次翻译的术语：\n  ' + violations.slice(0, 12).join('\n  '))

console.log(`L12 terminology passed: ${assertions} assertions; ${targets.length} files checked against ${forbidden.length} forbidden variants`)
