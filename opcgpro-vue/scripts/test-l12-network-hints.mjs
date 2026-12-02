import assert from 'node:assert/strict'
import fs from 'node:fs'
import path from 'node:path'

// 2026-12-02：网络卫生守卫。
// 起因：正式站 HTML 里有两条指向 fonts.googleapis.com / fonts.gstatic.com 的 preconnect，
// 但站点字体走系统中文黑体栈、从不加载 Google Fonts——每访问一次都白开两条 TCP+TLS 连接。
// 这里把「预连接必须真有用户」钉成契约，并检查 LCP 主图是否声明了抓取优先级。

const root = path.resolve(import.meta.dirname, '..')
const indexHtml = fs.readFileSync(path.join(root, 'index.html'), 'utf8')
const homeSource = fs.readFileSync(path.join(root, 'src/l12/site/OfficialHomePage.vue'), 'utf8')

let assertions = 0
const check = (condition, message) => { assertions += 1; assert.ok(condition, message) }

const preconnects = [...indexHtml.matchAll(/<link[^>]+rel="preconnect"[^>]*>/g)].map(match => match[0])
const preconnectOrigins = preconnects.map(tag => (tag.match(/href="(https:\/\/[^/"]+)/) || [])[1]).filter(Boolean)

check(!preconnectOrigins.some(origin => /fonts\.(googleapis|gstatic)\.com$/.test(origin)),
  'index.html 不得预连接 Google Fonts（站点使用系统字体栈，预连接只会白开连接）：' + preconnectOrigins.join(', '))

// 每条预连接的域名都必须在源码里真的被引用，否则就是死连接。
const sources = []
const walk = directory => {
  for (const entry of fs.readdirSync(directory, { withFileTypes: true })) {
    const full = path.join(directory, entry.name)
    if (entry.isDirectory()) { if (entry.name !== 'node_modules') walk(full) }
    else if (/\.(vue|ts|css|json)$/.test(entry.name)) sources.push(fs.readFileSync(full, 'utf8'))
  }
}
walk(path.join(root, 'src'))
const corpus = sources.join('\n')
// 内容驱动的图床不在源码里出现（资讯正文由后台录入，图片直连图床），
// 它们属于「有意保留」，显式登记而不是靠规则漏过。新增域名必须先分类。
const contentDrivenOrigins = new Set(['steamusercontent-a.akamaihd.net'])
const orphanOrigins = preconnectOrigins.filter(origin => {
  const host = origin.replace(/^https:\/\//, '')
  if (contentDrivenOrigins.has(host)) return false
  return !corpus.includes(host)
})
check(orphanOrigins.length === 0, '预连接域名必须在源码中被真实引用，否则是死连接：' + orphanOrigins.join(', '))

check(/fetchpriority="high"/.test(homeSource), '首页主图（LCP 元素）必须声明 fetchpriority="high"')

console.log('L12 network hints passed: ' + assertions + ' assertions; preconnects=' + preconnectOrigins.join(', '))
