import fs from 'node:fs'

const read = path => fs.readFileSync(new URL(path, import.meta.url), 'utf8')
const editor = read('../src/l12/L12DeckEditor.vue')
const library = read('../src/l12/site/DeckLibraryPage.vue')
const detail = read('../src/l12/site/PublicDeckDetailPage.vue')
const content = read('../src/l12/site/PublicDeckContentEditor.vue')
const share = read('../src/l12/site/deckShare.ts')
const poster = read('../src/l12/site/deckPoster.ts')
const image = read('../src/l12/CardImage.vue')
const catalogDetail = read('../src/l12/CatalogCardDetails.vue')
const construction = read('../src/l12/site/DeckConstructionBrowser.vue')

const checks = [
  ['我的牌库逐项删除', library.includes('deleteMine(deck)') && library.includes('删除本地牌库不会删除公开版本')],
  ['公开内容进入编辑器子页', editor.includes('PublicDeckContentEditor') && editor.includes("workspace === 'content'")],
  ['指南与对局建议保存闭环', content.includes('publicDeckReadApi.updateContent') && content.includes('publicDeckReadApi.current') && content.includes('validatePublicDeckContentCurrent') && content.includes('validatePublicDeckCurrent')],
  ['空指南与空对局建议不生成内容和锚点', detail.includes('const hasGuide = computed') && detail.includes('const hasMatchups = computed') && detail.includes('v-if="hasGuide" id="public-deck-guide"') && detail.includes('v-if="hasMatchups" id="public-deck-matchups"') && detail.includes('v-for="tab in sectionTabs"')],
  ['对局建议显示主宰头像且统一主宰用语', detail.includes('class="matchup-city"') && detail.includes('<DeckProfile compact :master-id="row.opponentMasterId"') && detail.includes('对阵 ${masterName(row.opponentMasterId)}') && !detail.includes('homeCityName') && content.includes('添加对方主宰')],
  ['导航与操作同栏', detail.includes('class="detail-toolbar"')],
  ['编辑器卡池按钮与其他筛选平级且其余筛选常驻', editor.includes('class="catalog-filter-bar"') && editor.indexOf('class="product-filter-control"') > editor.indexOf('class="catalog-filter-bar"') && !editor.includes('卡池（可多选）') && !editor.includes('mobileFiltersOpen')],
  ['编辑器统一保留牌库选择入口并通过弹框载入', editor.includes('class="saved-deck-entry grand-panel"') && editor.includes('aria-controls="mobile-saved-decks-dialog"') && editor.includes('@click="mobileSavedDecksOpen = true"') && !editor.includes('<label>已保存牌库<select') && editor.includes('detailCollapsed') && editor.includes('mobileSavedDecksOpen') && editor.includes('class="mobile-saved-decks-dialog"') && editor.includes('class="mobile-saved-decks-list"') && !editor.includes('class="saved-decks-panel grand-panel"')],
  ['对局建议复用共享单卡选择器并纵向排列', content.includes('SingleCardPicker') && content.includes('matchupPickerItems') && content.includes('.matchup-row{display:grid;grid-template-columns:1fr')],
  ['编辑器主宰候选排除 divinity', editor.includes("card.cardType === 'master'") && !editor.match(/card\.cardType === 'master'\s*\|\|\s*card\.cardType === 'divinity'/)],
  ['共享卡图不再旋转横卡', image.includes('l12-card-image--landscape') && !image.includes('rotate(90deg)')],
  ['构筑详情复用图鉴同一组件并隐藏图鉴专属信息', construction.includes('CatalogCardDetails') && construction.includes(':show-catalog-only="false"') && catalogDetail.includes('CardDetailContent') && catalogDetail.includes(':show-catalog-only="showCatalogOnly"')],
  ['构筑卡表随页面自然增长', construction.includes('.construction-grid{') && construction.includes('overflow:visible') && !construction.includes('max-height:58vh')],
  ['公开链接才生成二维码', share.includes('options.publicUrl') && /const qr = publicUrl\s*\? await QRCode\.toDataURL\(publicUrl,/.test(share) && poster.includes('if (deck.qr)')],
  ['二维码白边完整且固定在右上角标题区，不挤压卡表', share.includes("margin: 4, width: 162") && share.includes("light: '#ffffff'") && poster.includes('ctx.drawImage(deck.qr, 1712, 34, 162, 162)') && poster.includes('drawGrid(ctx, deck.groups)') && !poster.includes('reservedQrWidth')],
  ['我的牌库支持名称、主宰、合法性、排序和独立空状态', ['mineQuery', 'mineHomeCityFilter', 'mineLegalFilter', 'mineSort', 'filteredMine'].every(value => library.includes(value)) && library.includes('没有符合筛选条件的牌库') && library.includes('还没有自定义牌库')],
  ['公开牌库单卡筛选复用共享选择器', library.includes('SingleCardPicker') && library.includes('plazaCardPickerItems') && library.includes('choosePlazaCard')],
  ['首次公开可同步保存指南和对局建议且保留对战异画数据', library.includes('publicDeckApi.publish(deck)') && library.includes('publicDeckReadApi.updateContent(generation.publicCode, generation.readToken, submittedGuide, submittedMatchups)') && library.includes('publishDeckBodyKey') && library.includes('可在首次发布时同步填写公开内容')],
  ['移动端次要操作进入更多操作菜单', library.includes('<details :open="desktopActions"><summary>更多操作</summary>') && library.includes('deck-actions-menu') && editor.includes('class="more-actions-trigger"') && editor.includes('class="secondary-actions"')],
]

const failed = checks.filter(([, passed]) => !passed)
if (failed.length) throw new Error(`牌库界面收口合同失败：${failed.map(([name]) => name).join('、')}`)
console.log(`牌库界面收口合同通过：${checks.length}/${checks.length} 项`)
