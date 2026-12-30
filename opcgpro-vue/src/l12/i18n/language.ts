import { ref, shallowRef } from 'vue'

export type Language = 'zh' | 'en' | 'ja'
type Copy = Record<Language, string[]>
type Lexicon = Record<string, string[]>
interface Resources {
  cards: Record<string, Copy>
  labels: Lexicon
  text: Map<string, string[]>
  editions: Record<string, Lexicon>
  rules: Map<string, string[]>
}
const storageKey = 'l12-language-v1'
export const resources = shallowRef<Resources>()
export const preferred = ref<Language>('zh')
export const loading = ref(false)
export const failed = ref(false)
export const sessionOnly = ref(false)
let pending: Promise<Resources> | undefined
let revision = 0
// The guest key never contains a signed-in player's choice.
export const accountLanguage = ref<Language>()
export const languageSync = ref<'idle' | 'saving' | 'failed'>('idle')
let owner: string | undefined
let guest: Language = 'zh'

async function loadResources(): Promise<Resources> {
  const { cards, labels, ui, handbook, rulings, editions, ruleLabels } = await import('./editionResources')
  const text = new Map<string, string[]>(Object.entries(labels))
  for (const row of Object.values(cards)) text.set(row.zh[0], [row.en[0], row.ja[0]])
  for (const [key, value] of Object.entries(ui)) text.set(key, value)
  const rules = new Map<string, string[]>(Object.entries(handbook))
  for (const [key, value] of Object.entries(rulings)) rules.set(key, value)
  for (const [key, value] of Object.entries(ruleLabels)) rules.set(key, value)
  return { cards, labels, text, rules, editions }
}

// Commit the whole edition at once. A slow load must never override a later choice.
export async function setLanguage(choice: string, save = true) {
  if (choice !== 'zh' && choice !== 'en' && choice !== 'ja') return
  const ticket = ++revision
  failed.value = false
  loading.value = choice !== 'zh' && !resources.value
  try {
    if (loading.value) {
      const pack = await (pending ??= loadResources().finally(() => { pending = undefined }))
      if (ticket !== revision) return
      resources.value = pack
    }
    preferred.value = choice
    if (typeof document !== 'undefined') document.documentElement.lang = choice === 'zh' ? 'zh-CN' : choice
    if (save && owner) {
      accountLanguage.value = choice
    } else if (save) {
      guest = choice
      try {
        localStorage.setItem(storageKey, choice)
        sessionOnly.value = false
      } catch { sessionOnly.value = true }
    }
  } catch {
    if (ticket === revision) failed.value = true
  } finally {
    if (ticket === revision) loading.value = false
  }
}

export function changeLanguage(event: Event) {
  const input = event.currentTarget as HTMLSelectElement
  const choice = input.value
  input.value = preferred.value
  return setLanguage(choice)
}

// Applying a projection is read-only. Invalidate an earlier lazy import even
// when the new account has no stored preference, or logout restores Chinese.
export function applyPlayerLanguage(id?: string, value?: string) {
  const changed = owner !== id
  owner = id
  if (changed) languageSync.value = 'idle'
  if (id) {
    sessionOnly.value = false
    const choice = value === 'en' || value === 'ja' ? value : 'zh'
    if (!changed && accountLanguage.value === choice && !failed.value) return
    accountLanguage.value = choice
    void setLanguage(choice, false)
  } else {
    accountLanguage.value = undefined
    try {
      const stored = localStorage.getItem(storageKey)
      if (stored === 'en' || stored === 'ja' || stored === 'zh') guest = stored
    } catch { /* Guest settings still work in memory. */ }
    void setLanguage(guest, false)
  }
}

export function ui(value: unknown): string {
  const key = String(value ?? '')
  if (preferred.value === 'zh' || !resources.value) return key
  const found = resources.value.text.get(key)?.[preferred.value === 'ja' ? 1 : 0]
  if (found) return found
  const status = key.match(/^请求失败（(\d{3})）$/)
  if (status) return ui('请求失败') + ' (' + status[1] + ')'
  const invitation = /^正在向 (.+) 发送对战邀请…$/.exec(key)
  if (invitation) return preferred.value === 'ja' ? invitation[1] + 'に対戦招待を送信中…' : 'Inviting ' + invitation[1] + ' to play…'
  const link = /^已复制第 (\d+) 步链接，需有本场回放权限才能查看$/.exec(key)
  if (link) return preferred.value === 'ja'
    ? 'ステップ' + link[1] + 'のリンクをコピーしました。閲覧にはこのリプレイの権限が必要です。'
    : 'Link to step ' + link[1] + ' copied. Replay access is required.'
  return key
}

export function matchResultText(value: string) {
  if (preferred.value === 'zh') return value
  const winner = /^(.+) 胜$/.exec(value)
  if (!winner) return ui(value)
  return winner[1] + (preferred.value === 'ja' ? 'の勝利' : ' won')
}

// Look up a published field as a whole. Never manufacture a publication from a local source.
export function ruleText(value?: string) {
  const key = value ?? ''
  if (preferred.value === 'zh' || !resources.value) return key
  const translated = resources.value.rules.get(key.replace(/\r\n/g, '\n'))?.[preferred.value === 'ja' ? 1 : 0]
  return translated ?? ui(key)
}

// An edited field must never inherit the translation of an earlier ruling with the same ID.
export function ruleField(id: string, field: string, source = '') {
  const pack = resources.value
  if (preferred.value === 'zh' || !pack) return source
  const row = pack.editions[id]?.[field]
  if (!row) return ruleText(source)
  return row[0] === source.replace(/\r\n/g, '\n') ? row[preferred.value === 'en' ? 1 : 2] : source
}

export function distinctHeading(eyebrow: string, title: string) {
  const normalize = (text: string) => text.trim().replace(/\s+/g, ' ').toLowerCase()
  return normalize(eyebrow) !== normalize(ui(title))
}

// Numeric deck summaries are display text. Names, authors and user notes are separate fields.
export function deckCounts(value: string) {
  const counts = /^(\d+(?:\(\d+\))?) (?:张)?主牌 · (\d+) (?:张)?士气$/.exec(value)
  if (!counts || preferred.value === 'zh') return value
  const cost = preferred.value === 'en' ? 'Cost Cards' : '士気'
  return counts[1] + ' ' + ui('主牌') + ' · ' + counts[2] + ' ' + cost
}

export function searchFields(...values: (string | undefined)[]) {
  return values.flatMap(value => value ? [value, ruleText(value)] : []).join(' ')
}

export function navText(value: string) {
  return value === '牌库' && preferred.value === 'en' ? 'Decks' : ui(value)
}

export function phaseText(value: string) {
  if (preferred.value === 'en') {
    if (value === '天灾') return 'Phase'
    if (value === '触发') return 'Destr.'
  }
  if (preferred.value === 'ja' && value === '触发') return '天災'
  if (preferred.value === 'ja' && value === '天灾') return '誘発'
  return ui(value)
}

// Match complete, public presentation phrases. Do not translate player names,
// free-form messages, or anything used as a command or a replay record.
const counters: [RegExp, string, string][] = [
  [/^(?:抽取|摸)\s*(\d+)\s*张(?:牌)?$/, 'Draw $1', '$1枚引く'],
  [/^弃置\s*(\d+)\s*张(?:手牌|牌)$/, 'Discard $1', '$1枚捨てる'],
  [/^天灾值保持\s*(\d+)$/, 'Destruction progress stays at $1', '天災値 $1 のまま'],
  [/^天灾值\s*(\d+)→(\d+)$/, 'Destruction progress $1 → $2', '天災値 $1 → $2'],
  [/^试炼\s*(\d+)→(\d+)$/, 'Trial $1 → $2', '試練 $1 → $2'],
  [/^士气\s*([+−-]?\d+)$/, 'Cost $1', '士気 $1'],
  [/^符文\s*([+−-]?\d+)$/, 'Runes $1', 'ルーン $1'],
  [/^兵力\s*([+−-]?\d+)$/, 'Might $1', '兵力 $1'],
  [/^第\s*(\d+)\s*回合$/, 'Turn $1', '第$1ターン'],
  [/^第(\d+)\/(\d+)段$/, 'Step $1/$2', '第$1/$2段階'],
  [/^追加\s*(\d+)\s*张士气$/, 'Add $1 Cost', '士気を$1枚追加'],
  [/^主宰受到\s*(\d+)\s*点伤害$/, 'Master takes $1 damage', '主宰に$1点のダメージ'],
  [/^进攻值\s*(\d+)$/, 'Attack $1', '攻撃値 $1'],
  [/^目标兵力\s*(\d+)$/, 'Target Might $1', '対象の兵力 $1'],
  [/^顶部\s*(\d+)张$/, 'Top $1', '上から$1枚'],
  [/^底部\s*(\d+)张$/, 'Bottom $1', '下から$1枚'],
  [/^([+−-]?\d+)\s*点$/, '$1', '$1点'],
  [/^(\d+)\s*张$/, '$1', '$1枚'],
  [/^选择(\d+)张(?:卡牌)?$/, 'Choose $1', '$1枚選ぶ'],
  [/^选择最多(\d+)张(?:卡牌)?$/, 'Choose up to $1', '$1枚まで選ぶ'],
  [/^消耗(\d+)士气$/, 'Spend $1 Cost', '士気を$1枚消費'],
  [/^支付(\d+)士气$/, 'Pay $1 Cost', '士気を$1枚支払う'],
  [/^返还(\d+)士气$/, 'Return $1 Cost', '士気を$1枚戻す'],
]

export function battleText(value: unknown) {
  const key = String(value ?? '')
  if (preferred.value === 'zh') return key
  if (preferred.value === 'en' && key.trim() === '公开') return 'Reveal'
  const translated = ui(key.trim())
  if (translated !== key.trim()) return key.replace(key.trim(), () => translated)
  for (const [pattern, en, ja] of counters) {
    if (pattern.test(key)) return key.replace(pattern, preferred.value === 'ja' ? ja : en)
  }
  const quoted = key.match(/^〈([^〈〉]+)〉$/)
  return quoted ? '〈' + ui(quoted[1]) + '〉' : key
}
