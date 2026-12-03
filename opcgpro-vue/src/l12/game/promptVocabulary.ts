/**
 * Player-facing labels for prompt kinds.
 *
 * The battle UI used to print `prompt.kind` verbatim above the prompt title,
 * which leaked implementation identifiers such as "active-target" or "hand-card"
 * to players.  Every kind the server can emit must have an entry here; the
 * unknown case falls back to a neutral Chinese label instead of the raw value.
 */
export const PROMPT_KIND_LABELS: Record<string, string> = {
  activation: '发动确认',
  'active-target': '选择目标',
  'agreed-draw': '和局确认',
  'artifact-hash': '圣物结算',
  baseline: '状态同步',
  'both-disconnect-timeout': '双方断线',
  card: '选择卡牌',
  cards: '选择卡牌',
  'cavalry-slot': '选择骑兵位',
  'composite-ordinary-payment': '支付费用',
  'declared-card': '已宣告卡牌',
  discard: '选择弃置卡牌',
  'discard-cost': '支付弃牌费用',
  'disconnect-timeout': '断线判负',
  'effect-entry-battlefield': '效果登场',
  'enemy-legion': '选择对方军团',
  'enemy-unselected-required': '选择对方未选目标',
  'field-legion': '选择场上军团',
  'field-legion-cost': '选择登场军团',
  'grave-card': '选择墓地卡牌',
  'grave-faction-count': '墓地阵营数量',
  'hand-card': '选择手牌',
  'information-confirm': '信息确认',
  initiative: '先后攻决定',
  maintenance: '维护中断',
  'maintenance-invalidated': '维护中断',
  mulligan: '起始调度',
  news: '公告',
  none: '无需操作',
  'opponent-hand-card': '选择对方手牌',
  option: '效果选择',
  optional: '效果发动',
  'optional-target': '发动并选择目标',
  'optional-targets': '发动并选择目标',
  order: '排列顺序',
  'prospective-entry-slot': '预选登场位置',
  'prospective-grave-card': '预选墓地卡牌',
  publish: '公开卡牌',
  'resource-payment': '支付士气',
  'resource-return': '返还士气',
  response: '响应',
  'response-target': '选择响应目标',
  rollback: '回滚确认',
  search: '检索选择',
  slot: '选择位置',
  target: '选择目标',
  targets: '选择目标',
  'target-morale': '选择士气',
  'trigger-order': '发动顺序',
  unknown: '选择',
  'unused-slot': '选择空位',
  'disaster-ban': '天灾禁用',
  'disaster-pick': '天灾选择',
  'disaster-reveal': '随机公开天灾',
  'disaster-trigger': '天灾触发',
}

export function promptKindLabel(kind: string | null | undefined, fallback = '选择'): string {
  const key = kind?.trim().toLowerCase()
  return (key && PROMPT_KIND_LABELS[key]) || fallback
}
