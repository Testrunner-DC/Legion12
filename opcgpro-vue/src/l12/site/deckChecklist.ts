export type CorrectionTarget = 'name' | 'master' | 'main' | 'extra' | 'deck'
type DeckStatus = {
  name: string
  hasMaster: boolean
  counted: number
  trialCount: number
  trialCapacity: number
  validation: string
  entryErrors: string[]
}

// Only explain an invalid deck. validateDeck remains the authority for saving.
export function deckCorrections(state: DeckStatus) {
  const rows: { target: CorrectionTarget; text: string; action: string }[] = []
  if (!state.validation) return rows
  const name = state.name.trim()
  if (!name || name.length > 24) rows.push({ target:'name', text:'牌库名称须为 1–24 个字符', action:'修改名称' })
  if (!state.hasMaster) rows.push({ target:'master', text:'尚未选择主宰', action:'选择主宰' })
  if (state.counted < 40) rows.push({ target:'main', text:`主牌库还差 ${40 - state.counted} 张`, action:'选主牌' })
  if (state.counted > 50) rows.push({ target:'deck', text:`主牌库超出 ${state.counted - 50} 张`, action:'调整牌表' })
  if (state.hasMaster && state.trialCount !== state.trialCapacity) {
    const missing = state.trialCapacity - state.trialCount
    rows.push({ target:missing > 0 ? 'extra' : 'deck', text:missing > 0
      ? `试炼区还差 ${missing} 张` : `试炼区超出 ${-missing} 张`, action:missing > 0 ? '选试炼' : '调整牌表' })
  }
  for (const text of state.entryErrors) rows.push({ target:'deck', text, action:'调整牌表' })
  if (!rows.length) rows.push({ target:'deck', text:state.validation, action:'查看牌表' })
  return rows
}

// Only a public competition code is eligible, never a player identity or a private deck id.
export function awardCopyTitle(code: string) {
  return /^[a-z0-9_-]{1,12}$/i.test(code) ? `参赛牌库副本 · ${code}` : '参赛牌库副本'
}
