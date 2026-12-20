// This is the complete export schema. Never pass DOM nodes, network payloads or
// arbitrary labels through it. Both serializers use the same closed vocabulary.
const stages = new Map<string, string>([
  ['response-artifact', '开局'], ['response-search-cost', '支付代价'],
  ['response-search-pick', '检索选牌'], ['response-search-order', '排序'],
  ['response-cover', '盖牌'], ['response-end-turn', '回合结束'],
  ['response-pass', '放行'], ['response-defend', '防御'], ['response-choose', '响应'],
  ['response-return', '返还士气'], ['response-summon', '登场选牌'],
  ['response-position', '选择站位'], ['response-retry', '重试'], ['completed', '完成'],
])

const actions = ['手牌', '展开详情', '收起详情', '候选', '取消选择', '切换目标', '主动取消',
  '最小化', '恢复', '确认', '防御决定', '结束回合', '打开士气', '士气', '站位', '返回',
  '翻页', '面板空白', '场上操作', '滑动'] as const
export type SampleAction = typeof actions[number]
type Outcome = '本地操作' | '取消' | '返回' | '待确认' | '已推进' | '未推进'
export interface SampleRow {
  session: string
  viewport: string
  layout: string
  mode: '完整卡图'
  stage: string
  intervalMs: number
  action: SampleAction
  outcome: Outcome
  cancelReason: string
}

export function canvasLayout(rotated: boolean, mobile: boolean) {
  return rotated ? '旋转画布' : mobile ? '移动画布' : '桌面画布'
}

export const limit = 1000

export class SampleLog {
  rows: SampleRow[] = []
  enabled = false
  private session = ''
  private since = 0
  private pending = -1

  start() {
    if (this.enabled || this.rows.length >= limit) return
    this.session = 'r' + Array.from(crypto.getRandomValues(new Uint8Array(8)),
      b => b.toString(16).padStart(2, '0')).join('')
    this.enabled = true
    this.resetClock()
  }

  stop() {
    this.enabled = false
    this.pending = -1
    this.session = ''
    this.since = 0
  }

  clear() {
    this.stop()
    this.rows = []
  }

  resetClock() { this.since = performance.now() }

  input(step: string, action: SampleAction, width: number, height: number, rotated: boolean, mobile: boolean) {
    const stage = stages.get(step)
    if (!this.enabled || !stage || !actions.includes(action) || this.rows.length >= limit
      || !Number.isFinite(width) || !Number.isFinite(height) || width <= 0 || height <= 0) return
    const cancel = action === '主动取消' || action === '取消选择' || action === '切换目标'
    const back = action === '返回' || action === '收起详情' || action === '最小化'
    const now = performance.now()
    this.rows.push({
      session: this.session, viewport: Math.round(width) + 'x' + Math.round(height),
      layout: canvasLayout(rotated, mobile),
      mode: '完整卡图', stage, intervalMs: Math.max(0, Math.round(now - this.since)), action,
      outcome: cancel ? '取消' : back ? '返回' : '本地操作', cancelReason: cancel ? action : '',
    })
    this.since = now
    if (this.rows.length >= limit) this.stop()
  }

  // Only a command sent during this input may own its subsequent acknowledgement.
  submitted() {
    if (!this.enabled || !this.rows.length) return
    const row = this.rows[this.rows.length - 1]
    if (row.outcome !== '本地操作') return
    this.pending = this.rows.length - 1
    row.outcome = '待确认'
  }

  settled(step: string) {
    if (!this.enabled || this.pending < 0) return
    const row = this.rows[this.pending]
    row.outcome = stages.get(step) && row.stage !== stages.get(step) ? '已推进' : '未推进'
    this.pending = -1
  }

  serialize(format: 'csv' | 'json') {
    if (format === 'json') return JSON.stringify(this.rows, null, 2)
    const keys: (keyof SampleRow)[] = ['session', 'viewport', 'layout', 'mode', 'stage',
      'intervalMs', 'action', 'outcome', 'cancelReason']
    const lines = this.rows.map(row => keys.map(key => row[key]).join(','))
    return '\uFEFF' + [keys.join(','), ...lines].join('\r\n')
  }
}
