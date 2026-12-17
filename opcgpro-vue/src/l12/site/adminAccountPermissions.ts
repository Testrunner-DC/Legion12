import type { PlatformAccount } from '@/l12/platform'

// Display names only. The query response supplies the searchable keys and each account's permissions.
const labels: Record<string, string> = {
  'sessions.read.own': '查看本人会话',
  'sessions.revoke.own': '撤销本人会话',
  'admin.accounts.read': '查看账号',
  'admin.accounts.roles.write': '管理账号身份与导播资格',
  'admin.accounts.status.write': '管理账号状态',
  'admin.sessions.read': '查看登录会话',
  'admin.sessions.revoke': '撤销登录会话',
  'admin.bugs.read': '查看 Bug',
  'admin.bugs.write': '处理 Bug',
  'admin.match-governance.read': '查看对局治理',
  'admin.match-governance.write': '执行对局治理',
  'admin.content.read': '查看站点内容',
  'admin.content.draft': '编辑内容草稿',
  'admin.content.publish': '发布内容',
  'admin.content.rollback': '回退内容',
  'admin.effects.read': '查看卡效',
  'admin.effects.review': '审核卡效',
  'admin.matches.read': '查看对局档案',
  'admin.analytics.read': '查看数据分析',
  'admin.audit.read': '查看审计日志',
  'admin.audit.archive': '归档审计日志',
  'admin.security.read': '查看安全状态',
  'admin.commands.read': '查看操作记录',
  'admin.approvals.read': '查看审批',
  'admin.approvals.review': '处理审批',
  'admin.operations.read': '查看运营配置',
  'admin.operations.write': '修改运营配置',
  'admin.runtime.read': '查看运行状态',
  'tournaments.read': '查看赛事',
  'tournaments.create': '创建赛事（需赛事资质）',
  'tournaments.register': '报名赛事',
  'tournaments.manage': '管理赛事与赛事资质',
  'tournaments.rulings.write': '执行赛事裁定',
  'tournaments.import-legacy': '导入历史赛事',
  'releases.read': '查看软件发布',
  'releases.execute': '执行软件发布',
  'releases.approvals.review': '审核软件发布',
  'releases.runtime.read': '查看发布运行状态',
}

export function permissionLabel(key: string) {
  return Object.hasOwn(labels, key) ? labels[key] : key
}

export const independentDirectorScope = '可观战的公开或自办赛事、公开排位、公开休闲和公开好友房。'

export function directorScope(account: PlatformAccount) {
  if (account.role === 'admin') return {
    name: '完全导播', source: '管理员自带',
    detail: '可观战赛事、公开排位、公开休闲和公开好友房。' +
      (account.directorGranted ? '另有独立授权，改为玩家后仍保留。' : ''),
  }
  if (account.directorGranted) return {
    name: '完全导播', source: '独立授权',
    detail: independentDirectorScope,
  }
  if (account.organizerOfTournament) return {
    name: '仅本人赛事', source: '赛事主办者', detail: '仅能导播本人主办赛事中可观战的桌次。',
  }
  if (account.tournamentEligibilityStatus === 'approved') return {
    name: '仅本人赛事', source: '尚未主办赛事', detail: '拥有赛事资质。主办赛事后，仅能导播本人主办的赛事。',
  }
  return { name: '无导播资格', source: '', detail: '未获独立授权，当前没有本人主办的赛事。' }
}
