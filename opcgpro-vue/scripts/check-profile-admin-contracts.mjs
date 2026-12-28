import { readFileSync } from 'node:fs'
import { analyzeSource } from './check-performance-architecture.mjs'

const read = path => readFileSync(new URL(path, import.meta.url), 'utf8').replace(/\r\n?/g, '\n')
const profile = read('../src/l12/site/ProfilePage.vue')
const platform = read('../src/l12/platform.ts')
const playerReads = read('../src/l12/platformPlayerReads.ts')
const admin = read('../src/l12/site/AdminPage.vue')
const adminAccounts = read('../src/l12/site/AdminAccountsPage.vue')
const adminReleases = read('../src/l12/site/AdminReleasesPage.vue')
const adminWorkbench = read('../src/l12/site/AdminWorkbenchPage.vue')
const router = read('../src/router/index.ts')
const adminNavigation = read('../src/l12/site/adminSections.ts')
const sandbox = read('../src/l12/site/SandboxPage.vue')
const game = read('../src/l12/GamePage.vue')
const siteContent = read('../src/l12/site/AdminSiteContentPanel.vue')
const alternateArts = read('../src/l12/site/AdminAlternateArtsPanel.vue')
const ruleReview = read('../src/l12/site/AdminRuleRulingsPanel.vue')
const governance = read('../src/l12/site/AdminMatchGovernancePanel.vue')
const ruleData = read('../src/l12/data/ruleCenterData.ts')
const riskDialog = read('../src/l12/site/AdminRiskActionDialog.vue')
const riskAction = read('../src/l12/site/useAdminRiskAction.ts')
const sectionScroll = read('../src/l12/site/useSectionScroll.ts')
const ruleCenter = read('../src/l12/site/RuleCenterPage.vue')

const alternateArtIdentityControls = source => source.includes('SingleCardPicker')
  && source.includes("openArtPicker('base')") && !source.includes('<label>原卡<select')
  && /<label v-if="artForm.kind === 'alternate-art'">卡名（随原卡）<input\b[^>]*:value="selectedBaseCard\?\.nameZh[^>]* disabled>/.test(source)
  && source.includes('if (base) artForm.displayName = base.nameZh')

const checks = [
  [profile.includes('class="identity-actions" aria-label="管理与测试"')
    && profile.includes('v-if="canUseSandbox" class="profile-action sandbox-button" to="/sandbox"')
    && profile.includes('v-if="canAccessAdmin" class="profile-action admin-button" to="/admin"')
    && profile.includes('v-if="canUseSandbox || canAccessAdmin"')
    && profile.includes('authState.verified && !!platformState.token && !!platformState.account?.id')
    && profile.includes('.profile-action{') && profile.includes('min-height:44px')
    && profile.includes('.identity-copy{min-width:0;overflow-wrap:anywhere}')
    && profile.includes('@media(max-width:360px){.identity-actions{grid-template-columns:minmax(0,1fr)}}'),
  '沙盒入口向有效登录玩家开放，后台入口仍仅管理员可见；窄屏自然换行并保留44px命中'],
  [!adminNavigation.includes("id: 'sandbox'")
    && router.includes("{ path: '/sandbox', name: 'sandbox', component: () => import('@/l12/site/SandboxPage.vue'), meta: { requiresAccount: true, landscapeCanvas: true } }")
    && router.includes("{ path: '/admin/operations/sandbox', name: 'admin-sandbox', redirect: to => ({ path: '/sandbox', query: to.query, hash: to.hash }) }")
    && router.includes("to.query.section === 'sandbox' ? '/sandbox' : adminSections.find(item => item.id === to.query.section)?.path")
    && router.includes("if (!canAccessAdmin.value) return { name: 'me', query: { redirect: to.fullPath } }")
    && sandbox.includes('authState.verified && !!platformState.token && !!platformState.account?.id')
    && sandbox.includes('!platformState.account.disabled && !platformState.account.deleted')
    && sandbox.includes('!platformState.account.mustChangePassword && !platformState.account.mustChangeUsername')
    && sandbox.includes('<router-link to="/me">← 返回我的</router-link>')
    && game.includes(": sandboxRoom ? '/sandbox'"),
  '玩家沙盒独立于后台，须有效登录且完成账号验证；旧地址兼容、后台权限和返回链保留'],
  [analyzeSource(profile, 'ProfilePage.vue').maximumParallelPageLoad <= 3 && analyzeSource(adminWorkbench, 'AdminWorkbenchPage.vue').maximumParallelPageLoad <= 3, '本批后台与个人页 AST 扇出必须不超过三路'],
  [profile.includes("{ id: 'overview', label: '排位与战绩' }")
    && !profile.includes("{ id: 'performance', label:")
    && profile.includes("{ id: 'collection'") && profile.includes("{ id: 'security'")
    && profile.includes("route.query.section === 'performance' ? 'overview'")
    && profile.includes("router.push({ path: '/me'"),
  '个人三分区必须以 URL 为状态来源，并将旧战绩链接映射至合并页'],
  [profile.includes('<small class="form-support">') && profile.indexOf('<small class="form-support">') > profile.indexOf('</label>\n          <button class="primary"')
    && profile.includes('grid-template-rows:auto var(--l12-form-control-height,44px)')
    && profile.includes('.account-form label input{box-sizing:border-box;height:var(--l12-form-control-height,44px)')
    && profile.includes('.account-form .primary{height:var(--l12-form-control-height,44px)')
    && profile.includes('@media(max-width:560px){.account-form{grid-template-columns:1fr}'),
  '登录用户名说明必须独占整行，输入框与提交按钮共用固定控件高度，并在窄屏退化为单列，禁止说明文字再次把用户名输入框顶高'],
  [profile.includes("{ id: '7d', label: '近 7 天' }") && profile.includes("{ id: '30d', label: '近 30 天' }")
    && profile.includes("{ id: 'season', label: '本赛季' }") && profile.includes('route.query.range')
    && profile.includes('playerApi.statistics(range)') && profile.includes('statisticsCache.get(range)')
    && platform.includes("...createPlayerReads(platformRequest)")
    && playerReads.includes("statistics: (range: PlayerStatisticsRange = 'season')")
    && playerReads.includes('/api/me/statistics?range=${encodeURIComponent(range)}'),
  '总体与主宰战绩必须由同一 URL 时间范围和服务端统计响应驱动，禁止前端切片伪筛选'],
  [profile.includes('!platformState.account || platformState.account.mustChangePassword') && profile.includes('pendingSection = pendingSection') && profile.includes('accountGeneration') && profile.includes('loadedResources.has(key)'), '个人资料必须拒绝访客、隔离账号旧响应、串行分区过渡并复用已读资源'],
  [admin.includes('visibleAdminSections(hasPermission)') && admin.includes('v-for="domain in visibleDomains"') && adminWorkbench.includes('visibleAdminSections(hasPermission)') && router.includes("meta: { adminSection: 'accounts' }"), '后台桌面、手机、工作台入口必须同源权限裁剪，并使用独立子路由'],
  [!router.includes('AdminModulePage.vue') && router.includes("import('@/l12/site/AdminAccountsPage.vue')") && router.includes("import('@/l12/site/AdminBugsPage.vue')") && router.includes("import('@/l12/site/AdminEffectsPage.vue')"), '后台不得首屏全域预载，每个业务路由必须延迟加载自己的组件'],
  [sectionScroll.includes("querySelector<HTMLElement>('.site-content')") && sectionScroll.includes('onBeforeRouteUpdate(save)') && sectionScroll.includes('ResizeObserver') && sectionScroll.includes('onBeforeRouteLeave(save)'), '分区回退必须恢复真正站点滚动容器并等待延迟内容'],
  [adminAccounts.includes('<AdminRiskActionDialog') && adminAccounts.includes('useAdminRiskAction()') && adminAccounts.includes('adminApi.revokeSessions(account.id)') && adminReleases.includes('<AdminRiskActionDialog') && riskAction.includes('if (!action || riskBusy.value) return') && riskAction.includes('riskError.value = riskFailure(error)') && riskDialog.includes('showModal()') && riskDialog.includes('trapFocus') && riskDialog.includes('trigger.focus()') && riskDialog.includes('@cancel="cancel"'), '后台风险操作必须共用确认框、锁定重复提交并支持焦点/Esc/失败复核'],

  [profile.includes("watch([() => platformState.account?.id, () => platformState.token, () => authState.verified], () => {")
    && /resetProfileAccountData\(\)\s+if \(authState\.verified && platformState\.account\) void loadAccountData\(\)\s+\}, \{ immediate: true, flush: 'sync' \}\)/.test(profile)
    && profile.includes("Object.assign(renameForm, { username: '', currentPassword: '', reason: '' })")
    && profile.includes('accountFormKey.value = ++accountGeneration') && profile.includes(':key="accountFormKey"')
    && profile.includes('await loadRenameStatus()') && profile.includes('renameStatus.value = null'),
  '改名状态必须随登录账号切换刷新，并在退出时清空'],
  [playerReads.includes("statistics: (range: PlayerStatisticsRange = 'season')")
    && profile.includes('<h2>战绩详情 · {{ statisticsRangeLabel }}</h2>') && profile.includes('<b>主宰战绩</b>')
    && profile.includes('playerStatistics.overall.firstGames') && profile.includes('masterProfileUrl(master.masterId)')
    && !profile.includes('统计摘要独立保留，不依赖录像文件') && !profile.includes('同时列出整体与排位表现'),
  '我的页面必须使用独立统计接口，以排行榜同源样式展示战绩和主宰战绩，不暴露存储实现说明'],
  [profile.includes('class="ranked-season-panel"') && profile.includes('class="stats season-stats"')
    && profile.indexOf('class="rank-overview"') < profile.indexOf('class="stats season-stats"')
    && profile.indexOf('class="stats season-stats"') < profile.indexOf('class="season-history"')
    && profile.includes('<span>赛季名称</span>') && !profile.includes('赛季名称（年份月份）')
    && profile.includes('<small v-if="item.seasonMonth">{{ item.seasonMonth }}</small>')
    && profile.includes('class="title-manager"'),
  '本季排位、总体战绩、已结算历史必须连续且保留实际年月与称号管理'],
  [profile.match(/<span>总场次<\/span>/g)?.length === 1
    && profile.match(/to="\/battle\/rankings"/g)?.length === 1
    && !profile.includes('openBugFeedback') && !profile.includes('feedback-banner')
    && profile.includes('近 7 天与近 30 天跨赛季统计；本赛季只统计当前赛季。')
    && profile.includes("section: 'overview', range: next")
    && profile.includes("else if (current === 'collection') await profileResource('arts'")
    && profile.includes('v-if="visitedPerformance"'),
  '合并页战绩四格与排行榜均只出现一次，个人页不再保留独立反馈入口；收藏不重复加载排位，判罚按需加载'],
  [router.includes("AdminRuleRulingsPanel.vue") && adminNavigation.includes("label: '规则审核'")
    && !siteContent.includes("section === 'rules'") && !siteContent.includes("id: 'rules'"),
  '规则中心审核必须与站点内容工作台平级'],
  [alternateArtIdentityControls(alternateArts),
  '原卡与异画选择必须复用筛选单卡组件，异画卡名不可单独编辑'],
  [!alternateArtIdentityControls(alternateArts.replace("openArtPicker('base')", "openWrongPicker('base')"))
    && !alternateArtIdentityControls(alternateArts.replace("'选择原卡后自动带入'\" disabled>", "'选择原卡后自动带入'\">"))
    && !alternateArtIdentityControls(alternateArts.replace('if (base) artForm.displayName = base.nameZh', '')),
  '异画身份守卫必须拒绝移除原卡选择器、开放名称编辑或跳过原卡名称绑定'],
  [ruleReview.includes('publishRuleItemsBatch') && ruleReview.includes('待审核 / 发布')
    && ruleReview.includes('发布待审核项') && !ruleReview.includes('审核并发布此项'),
  '规则与裁定必须由开关加入待发布队列，再通过一次批量发布更新'],
  [ruleReview.includes('withPendingRulingSeeds(parsedRulings)')
    && ruleData.includes("id: 'RULING-20260922-FENIAN-REPEAT'")
    && ruleData.includes("id: 'RULING-20260922-SIWA-KABA'")
    && ruleData.match(/RULING-20260922-(?:FENIAN-REPEAT|SIWA-KABA)[^\n]+status: 'pending'/g)?.length === 2
    && ruleCenter.includes('parsePublishedRulings') && !ruleCenter.includes('createRulingsDraft'),
  '新增芬尼亚与锡瓦卡巴裁定只能合并到后台待审核草稿，玩家页不得读取内置草稿'],
  [platform.includes("/api/admin/v1/content/draft-batch")
    && siteContent.includes('useActionGate') && siteContent.includes('saveContentDraftBatch')
    && siteContent.includes("runMutation('site-content:legal'")
    && ruleReview.includes('saveContentDraftBatch') && ruleReview.includes("runMutation('rule-center:save'")
    && governance.includes('const saving = reactive') && governance.includes("isSaving('draw'")
    && governance.includes("isSaving('report'"),
  '后台内容与规则多键草稿必须走单次批量事务；分类、规则审核和对局治理写入必须有共享/逐行重复提交闸门'],
]

const failures = checks.filter(([ok]) => !ok).map(([, message]) => message)
if (failures.length) {
  console.error(`玩家资料与后台契约检查失败：\n- ${failures.join('\n- ')}`)
  process.exit(1)
}
console.log(`玩家资料与后台契约检查通过（${checks.length} 项）`)
