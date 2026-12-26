// 双骰按座位 0、1 写入。先按完整昵称切分，避免把昵称中的数字、标点当成点数。
export function diceValuesFromEventText(text: string, names: readonly string[] = []): number[] {
  const roll = text.match(/^(?:〈[^〉]+〉)?掷骰[：:]\s*(.*)$/)?.[1]
  if (roll == null) {
    const single = text.match(/(?:掷骰结果为|^结果为|^点数[：:]?)\s*([1-6])点?(?=[，,。；;]|$)/)
    return single ? [Number(single[1])] : []
  }
  if (names.length === 3 || names.length === 4) {
    const teams = roll.match(/^第一队 ([1-6])，第二队 ([1-6])，最低队伍依次选择执行者$/)
    if (teams) return [Number(teams[1]), Number(teams[2])]
  }
  const single = roll.match(/^([1-6])点?。?$/)
  if (single) return [Number(single[1])]
  const bare = roll.match(/^([1-6])\s*[,，]\s*([1-6])。?$/)
  if (bare) return [Number(bare[1]), Number(bare[2])]
  if (names[0] && names[1]) {
    const prefix = names[0] + ' '
    if (!roll.startsWith(prefix)) return []
    const rest = roll.slice(prefix.length)
    const secondPlayer = names[1] + ' '
    if (!/^[1-6][，,]/.test(rest) || !rest.startsWith(secondPlayer, 2)) return []
    const second = rest.slice(2 + secondPlayer.length)
    return /^[1-6](?:[；;。]|$)/.test(second) ? [Number(rest[0]), Number(second[0])] : []
  }
  const pair = roll.match(/^.+?\s([1-6])[，,].+?\s([1-6])(?:[；;。]|$)/)
  return pair ? [Number(pair[1]), Number(pair[2])] : []
}

export function presentDice(text: string, names: readonly string[], you: number, neutral: boolean) {
  const values = diceValuesFromEventText(text, names)
  if (values.length !== 2) return { values, labels: [], outcome: '' }
  const labels = neutral ? ['下方', '上方'] : ['我方', '对方']
  const teamRoll = names.length > 2 && text.endsWith('，最低队伍依次选择执行者')
  if (teamRoll ? you >= (names.length === 4 ? 2 : 1) : you === 1) values.reverse()
  if (values[0] !== values[1]) {
    const lowest = values[0] < values[1] ? 0 : 1
    return { values, labels, outcome: labels[lowest] + '最低' }
  }

  if (teamRoll) return { values, labels, outcome: '同为最低，双方依次选择执行者' }
  // 不能用当前快照的回合方倒推历史顺序。同名时只给出可确认的规则。
  let order = '当前回合玩家先处理'
  if (names[0] && names[1] && names[0] !== names[1]) {
    for (const seat of [0, 1]) {
      if (text.endsWith(`平点，双方均为最低玩家，当前回合玩家${names[seat]}先处理，再由${names[1 - seat]}处理`)) {
        const first = seat === you ? 0 : 1
        order = labels[first] + '先处理，' + labels[1 - first] + '后处理'
        break
      }
    }
  }
  return { values, labels, outcome: '同为最低，' + order }
}
