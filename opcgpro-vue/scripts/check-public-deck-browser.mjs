import fs from 'node:fs'
import path from 'node:path'
import { publicDeckConsumerTemplateContract } from './public-deck-consumer-template-contract.mjs'
import { publicDeckCounterBindingsContract } from './test-public-deck-counter-results.mjs'

const root = process.cwd()
const read = value => fs.readFileSync(path.join(root, value), 'utf8')
const library = read('src/l12/site/DeckLibraryPage.vue')
const detail = read('src/l12/site/PublicDeckDetailPage.vue')
const browser = read('src/l12/site/DeckConstructionBrowser.vue')
const router = read('src/router/index.ts')
const platform = read('src/l12/platform.ts')
const server = read('../服务端WebSocket/TwelveLegions/L12WebSocketServer.cs')
const detailsStore = read('../服务端WebSocket/TwelveLegions/L12PlatformStore.PublicDeckDetails.cs')
const content = read('src/l12/site/PublicDeckContentEditor.vue')
const catalogDetails = read('src/l12/CatalogCardDetails.vue')
const consumer = publicDeckConsumerTemplateContract({ publicDeckDetail: detail, deckConstructionBrowser: browser })

const checks = [
  ['公开牌库详情具备独立路由', router.includes("path: '/decks/:deckId'") && router.includes('PublicDeckDetailPage.vue')],
  ['公开牌库详情仅通过短码直读', platform.includes('get: (id: string)') && server.includes('_platform.PublishedDeckByPublicCode(id')],
  ['组合筛选完整', ['masterFilter', 'factionFilter', 'legalFilter', 'cardFilter', 'updatedFilter'].every(key => library.includes(key))],
  ['筛选状态写入URL', ['tab', 'q', 'master', 'faction', 'legal', 'card', 'updated', 'sort'].every(key => library.includes(`'${key}'`))],
  ['浏览器前进后退恢复筛选', library.includes('watch(() => route.query, restoreFiltersFromRoute')],
  ['列表返回位置可恢复', library.includes('l12:deck-library:scroll:') && library.includes('listScrollHost()?.scrollTo') && (library.includes("closest('.site-content')") || library.includes("closest<HTMLElement>('.site-content')"))],
  ['移动端使用筛选抽屉且详情不再嵌套列表', library.includes('MobileFilterSheet') && !library.includes('class="deck-detail"')],
  ['详情页展示完整构筑和摘要', consumer.detailSummaryHost && consumer.sharedBrowserConsumer],
  ['公开详情筛选移入摘要下方且原行移除', consumer.filterBridge],
  ['构筑筛选抽屉重置同时清空搜索、区域和类型', /function resetFilters\(\)\s*\{\s*query.value = '';\s*type.value = 'all';\s*section.value = 'all'/.test(browser) && browser.includes('@reset="resetFilters"')],
  ['公开详情在窄屏将筛选横排', /#public-deck-construction-filters :deep\(\.construction-filter-rail\)\s*\{[^}]*grid-template-columns:/.test(detail)],
  ['公开详情筛选顺序为搜索、区域、类型，宽屏默认纵排', browser.indexOf('aria-label="搜索卡名或编号"') < browser.indexOf('aria-label="按区域筛选"') && browser.indexOf('aria-label="按区域筛选"') < browser.indexOf('aria-label="按类型筛选"') && browser.includes('.construction-filter-rail{display:grid;gap:8px}')],
  ['构筑摘要只显示非零类别且试炼归入额外', consumer.summaryRows],
  ['详情页保留核心操作', ['toggleLike', 'copyToMine', 'copyCode', 'previewImage', 'editDeck', 'deleteDeck'].every(key => detail.includes(key))],
  ['构筑详情复用图鉴卡牌详情', consumer.uniqueDetailOwnership],
  ['窄屏详情使用安全区', catalogDetails.includes('safe-area-inset') && catalogDetails.includes('max-height:100%')],
  ['详情内容覆盖非空指南与对局建议', ['data-detail-section="guide"', 'data-detail-section="matchups"', 'hasGuide', 'hasMatchups'].every(key => detail.includes(key)) && content.includes('updateContent')],
  ['详情内容覆盖长期版本、准确对局与随机起手', ['data-detail-section="versions"', 'data-detail-section="matches"', 'data-detail-section="hands"'].every(key => detail.includes(key))],
  ['对局记录不拿作者总战绩替代', detailsStore.includes('不会用作者总战绩替代') && detailsStore.includes('"unavailable"')],
  ['对局区使用匿名聚合统计而非单局回放', detail.includes('match-stat-list') && detail.includes('matchStatisticsRange') && !detail.includes('recordedMatchId')],
  ['点赞复制与浏览计数更新不会清空已加载详情', publicDeckCounterBindingsContract({ detail, library, helper: read('src/l12/site/publicDeckEntry.ts') })],
  ['牌库界面对玩家只提供已实装主城，不开放 divinity 模式', content.includes("card.cardType === 'master'") && !content.includes("card.cardType === 'master' || card.cardType === 'divinity'")],
]

for (const [label, passed] of checks) if (!passed) throw new Error(`公开牌库浏览合同失败：${label}`)
console.log(`公开牌库浏览合同通过：${checks.length} 项`)
