import { readFileSync, readdirSync } from 'node:fs'
import { dirname, join } from 'node:path'
import { fileURLToPath } from 'node:url'

const root = join(dirname(fileURLToPath(import.meta.url)), '..')
const read = path => readFileSync(join(root, path), 'utf8').replace(/\r\n?/g, '\n')
const siteDir = join(root, 'src/l12/site')
const adminPanels = readdirSync(siteDir).filter(name => /^Admin.*\.vue$/.test(name) || name === 'ImmediateMaintenancePanel.vue')
const adminSources = adminPanels.map(name => [name, read(`src/l12/site/${name}`)])
const accounts = read('src/l12/site/AdminAccountsPage.vue')
const access = read('src/l12/site/AdminAccountAccess.vue')
const detail = read('src/l12/site/AdminAccountDetailPage.vue')
const articles = read('src/l12/site/AdminArticlesPanel.vue')
const operations = read('src/l12/site/AdminOperationsPanel.vue')
const seasonEditor = read('src/l12/site/SeasonConfigurationEditor.vue')
const seasonActivation = read('src/l12/site/SeasonActivationManagement.vue')
const seasonPreview = read('src/l12/site/seasonDefinitionPreview.ts')
const maintenance = read('src/l12/site/ImmediateMaintenancePanel.vue')
const username = read('src/l12/site/AdminUsernameChangeRequestsPanel.vue')
const releases = read('src/l12/site/AdminReleasesPage.vue')
const security = read('src/l12/site/AdminSecurityPage.vue')
const riskDialog = read('src/l12/site/AdminRiskActionDialog.vue')
const riskAction = read('src/l12/site/useAdminRiskAction.ts')
const platform = read('src/l12/platform.ts')
const store = read('../服务端WebSocket/TwelveLegions/L12PlatformStore.EmailAuth.cs')
const passwordPreparation = read('../服务端WebSocket/TwelveLegions/L12PlatformStore.AdminPasswordWork.cs')
const server = read('../服务端WebSocket/TwelveLegions/L12WebSocketServer.cs')
const seasons = read('../服务端WebSocket/TwelveLegions/L12PlatformStore.Seasons.cs')

const securePreparedPassword = (preparation, result) =>
  preparation.includes('Convert.ToHexString(RandomNumberGenerator.GetBytes(action == "reset" ? 16 : 32))')
  && preparation.includes('credential = L12PasswordCredential.Create(raw)')
  && preparation.includes('temporaryPassword = action == "reset" ? raw : null')
  && result.includes('revokedIds.Length, prepared.TemporaryPassword')
  && !preparation.includes('"123456"') && !result.includes('"123456"')

// These must still fail after the generation moved into the prepared credential path.
const passwordMutations = [
  [passwordPreparation.replace('"reset" ? 16 : 32', '"reset" ? 8 : 32'), store],
  [passwordPreparation.replace('RandomNumberGenerator.GetBytes', 'FixedPassword.GetBytes'), store],
  [passwordPreparation.replace('L12PasswordCredential.Create(raw)', 'L12PasswordCredential.Create("fixed")'), store],
  [passwordPreparation.replace('"reset" ? raw : null', '"reset" ? "fixed" : null'), store],
  [passwordPreparation, store.replace('revokedIds.Length, prepared.TemporaryPassword', 'revokedIds.Length, "fixed"')],
]
for (const [preparation, result] of passwordMutations) {
  if ((preparation === passwordPreparation && result === store) || securePreparedPassword(preparation, result))
    throw new Error('Admin random temporary-password regression was not detected')
}

const checks = [
  [adminSources.every(([, source]) => !source.includes('window.confirm')), '后台模块不得继续使用浏览器原生 confirm'],
  [riskDialog.includes('dialog.value?.showModal()') && riskDialog.includes('trapFocus') && riskDialog.includes('trigger.focus()') && riskDialog.includes('role="alert"'), '共享风险弹窗必须支持模态焦点、焦点归还和局部错误'],
  [riskAction.includes('if (!action || riskBusy.value) return') && riskAction.includes('await action.run()') && riskAction.includes("riskError.value = riskFailure(error)"), '风险动作必须阻止重复提交，并在失败时保留错误和阻止原确认重交'],
  [accounts.includes('<AdminAccountAccess ') && detail.includes('<AdminAccountAccess ') && access.includes("hasPermission('admin.accounts.roles.write')") && access.includes("hasPermission('admin.accounts.status.write')") && accounts.includes("hasPermission('admin.sessions.revoke')") && accounts.includes("hasPermission('admin.accounts.status.write')"), '账号角色、会话与状态动作必须按精确权限裁剪'],
  [articles.includes("action === 'publish' || action === 'withdraw' ? 'admin.content.publish' : 'admin.content.draft'") && articles.includes("hasPermission('admin.content.draft')"), '稿件公开动作和草稿动作必须使用各自权限'],
  [operations.includes("hasPermission('admin.operations.write')") && maintenance.includes("hasPermission('admin.operations.write')"), '运营配置与即时维护必须受写权限保护'],
  [operations.includes('adminApi.seasonCatalog()') && operations.includes('previewSeasonDefinition') && operations.includes('applySeasonDefinition') && !operations.includes('saveRankedConfig('), '赛季、排位与构筑必须统一使用赛季定义契约'],
  [operations.includes('本地编辑已保留') && operations.includes('刷新并丢弃本地编辑'), '双槽冲突必须保留本地编辑并显式恢复'],
  [seasonPreview.includes('previewToken') && seasonPreview.includes('structuredClone(guard.snapshot)'), '赛季保存必须提交服务端冻结预览快照'],
  [seasonEditor.includes('current-season') && seasonEditor.includes('next-season'), '赛季编辑器必须明确区分双槽'],
  [operations.includes('SeasonActivationManagement') && seasonActivation.includes('previewSeasonActivation') && seasonActivation.includes('armSeasonActivation') && seasonActivation.includes('disarmSeasonActivation'), '自动切季管理必须与配置编辑分离且使用强类型接口'],
  [seasonActivation.includes('AdminRiskActionDialog') && seasonActivation.includes('snapshot.previewToken') && seasonActivation.includes("caught.status === 409") && seasonActivation.includes('本地双槽编辑未被覆盖'), '预约/取消必须经高风险确认，且冲突只刷新权威状态'],
  [seasonActivation.includes('const frozen = Object.freeze({') && seasonActivation.includes('frozen.expectedCurrentRevision') && seasonActivation.includes('frozen.expectedPlanGeneration') && seasonActivation.includes('frozen.disarmGuardToken'), '切季高风险弹框必须提交打开时冻结的预约/取消意图'],
  [seasonActivation.includes('截至本次预览，预计结算') && seasonActivation.includes('预约不会提前结算或锁定最终名单') && seasonActivation.includes('本赛季截止、在途排位全部完成结算后的实际数据为准') && seasonActivation.includes('<p>{{ settlementPreviewNotice }}</p>') && ['结算参与者（预估）', '历史档案（预估）', '赛季总结通知（预估）'].every(label => seasonActivation.includes(label)) && !seasonActivation.includes('切季影响已锁定'), '切季人数只能标为预估，预约不得被描述为提前结算或冻结最终名单'],
  [platform.includes('disarmGuardToken') && server.includes('ExpectedPlanGeneration') && seasons.includes('season_activation_plan_conflict') && seasons.includes('CreateSeasonActivationDisarmGuardToken'), '取消预约必须绑定精确计划代次和不透明守卫令牌'],
  [seasonActivation.includes("planOwner.value === 'next'") && seasonActivation.includes("current.value?.activationPlan?.status === 'completed'") && seasonActivation.includes('最近一次自动切季已完成'), '完成计划必须从 current 展示且不能作为可取消计划'],
  [platform.includes('SeasonActivationImpactPreview') && platform.includes('/activation-preview') && platform.includes('impactPreviewToken') && !seasonActivation.includes('as any'), '切季影响预览必须版本绑定且不允许弱类型逃逸'],
  [username.includes("hasPermission('admin.accounts.status.write')"), '用户名审核动作必须受账号状态写权限保护'],
  [securePreparedPassword(passwordPreparation, store), '后台重置必须生成至少 128 位随机一次性临时密码，禁止固定密码'],
  [server.includes('MapPost("/api/admin/security/audit-recovery-rehearsal"') && !server.includes('MapGet("/api/admin/security/audit-recovery-rehearsal"') && platform.includes("method: 'POST'"), '审计恢复演练必须使用 POST 语义'],
  [releases.includes('releasePreviewKey.value === releaseInputKey.value') && releases.includes('rollbackPreviewKey.value !== rollbackInputKey(run)') && security.includes('archivePreviewKey.value === archiveInputKey.value'), '发布、回滚与审计归档的执行资格必须绑定当前完整预演输入，任一输入变化都要使旧预演失效'],
]

const failures = checks.filter(([ok]) => !ok).map(([, message]) => message)
if (failures.length) {
  failures.forEach(message => console.error(`FAIL: ${message}`))
  process.exit(1)
}
console.log(`Admin safety contracts passed (${checks.length}).`)
console.log(`Admin prepared password negative controls passed (${passwordMutations.length}).`)

await import('./test-account-ranked-restriction.mjs')
