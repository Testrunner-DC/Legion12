import type { TutorialLessonId } from '../types'

// Descriptions of evidence only. Scoring requires confirmed commands and their
// matching authoritative outcomes. Never infer completion from the last frame.
export const soloObjectives = [
  {
    id: 'A1', title: '打出军团并支付费用', lesson: 'deploy',
    start: '手牌中有食铁兽，战场前排有空格。',
    goal: '从手牌打出食铁兽，支付 3 点费用，让它登场。',
    evidence: '同一次打出中，3 张活跃士气休整，选中的那张食铁兽从手牌进入所选格子。',
    retry: '费用不足时先检查活跃士气。若位置已被占用，重新选一个可用空格。',
  },
  {
    id: 'A2', title: '从后排移动到前排', lesson: 'move',
    start: '食铁兽在后排中格，正前方有空格。',
    goal: '使用普通移动，消耗 1 张士气，让食铁兽到正前方。',
    evidence: '同一军团通过移动指令从后排移到前排，并支付移动费用。',
    retry: '横移合法，但仍在后排。卡牌效果引起的移动也不满足这道题的条件。',
  },
  {
    id: 'A3', title: '选择进攻目标', lesson: 'breach',
    start: '两张食铁兽可以进攻，迦具土还剩 2 点血。',
    goal: '选择任意一张食铁兽，向对方主宰发起一次进攻。',
    evidence: '进攻指令被接受，所选军团进攻对方主宰。目标只要求这一次进攻。',
    retry: '若目标已失效，重新选择能进攻的军团，再查看当前可选的目标。',
  },
  {
    id: 'B1', title: '不抵挡，等待反击时机', lesson: 'ambush',
    start: '野猪王正在进攻嫦娥，后排已覆盖暗度陈仓。',
    goal: '这次选择不抵挡，观察进攻结束后何时能发动暗度陈仓。',
    evidence: '同一次进攻中，嫦娥受到 1 点伤害，进攻结束后出现发动反击的选择。',
    retry: '抵挡是另一条合法路线。重练时先确认嫦娥能承受这次伤害。',
  },
  {
    id: 'B2', title: '返还士气', lesson: 'response',
    start: '从山河社稷图的检索开始，准备暗度陈仓。',
    goal: '在进攻结束后发动暗度陈仓，完成返还 1 张士气的支付。',
    evidence: '选择军团和登场位置后，选中的士气在本次效果结算时回到士气牌库。',
    retry: '覆盖时休整士气和发动时返还士气是两次支付。仅选定士气还没有返还。',
  },
  {
    id: 'B3', title: '选择军团和登场位置', lesson: 'response',
    start: '从山河社稷图的检索开始，把聂隐娘加入手牌。',
    goal: '通过暗度陈仓选中聂隐娘，再选择合法的登场位置。',
    evidence: '在同一次效果中，选中的聂隐娘在指定位置活跃登场，先前的伤害保留。',
    retry: '选牌和选位必须属于同一次效果。若原位置不再可选，请以当前可用位置为准。',
  },
] as const satisfies readonly {
  id: string; title: string; lesson: TutorialLessonId; start: string
  goal: string; evidence: string; retry: string
}[]

export type SoloObjective = typeof soloObjectives[number]
export function soloObjective(id: unknown) {
  return soloObjectives.find(item => item.id === id)
}
export function findObjectives(filter: string) {
  const words = filter.trim().toLowerCase().split(/\s+/)
  return soloObjectives.filter(item => {
    const text = [item.id, item.title, item.start, item.goal, item.evidence, item.retry].join(' ').toLowerCase()
    return words.every(word => text.includes(word))
  })
}
