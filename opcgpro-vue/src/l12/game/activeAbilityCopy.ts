// Presentation only. Ability identity, eligibility, targets and payments stay with
// the projected entry and the existing activateAbility flow.
type AbilityCopy = { cost: string; description: string; rule?: string }

const onceEach = '我方回合 · 每项各限 1 次'
const onceChoose = '我方回合 · 每回合限选 1 项'
const restChoose = '主动休整 · 选择一项'

// Printed active clauses for abbreviated menu labels and shared costs. Do not
// pull in unrelated entry, death or passive effects from the card's full text.
const details: Readonly<Record<string, AbilityCopy>> = {
  'S01-01M1/drawCycle': { rule: onceEach, cost: '消耗 1 张活跃士气', description: '抽 1 张牌，再将 1 张手牌放回牌库顶部或底部。' },
  'S01-01M1/nonLethal': { rule: onceEach, cost: '返还 4 张士气', description: '使对方主宰受到 1 点非致命伤害，血量最低为 1。' },
  'S01-0117/artifactDraw': { rule: restChoose, cost: '返还 1 张活跃士气', description: '抽 1 张牌。' },
  'S01-0117/artifactSearch': { rule: restChoose, cost: '弃置 1 张手牌', description: '查看牌库顶 3 张牌，选择其中 1 张【天廷】卡牌，展示并加入手牌。其余牌按你指定的顺序，全部放回牌库顶部或全部放回底部。' },
  'S01-0105/searchBrothers': { rule: '主动休整', cost: '返还 1 张士气', description: '从我方牌库选择 1 张〈关羽〉或〈张飞〉，展示并加入手牌，随后重洗牌库。' },
  'S01-0109/addMorale': { cost: '主动休整', description: '从士气牌库追加 1 张休整的士气。' },
  'S01-0116/xishiExchange': { rule: '我方回合', cost: '弃置此军团并返还 1 张士气', description: '可从手牌中选择最多 1 张〈西施〉以外、兵力不高于 2000 的军团活跃登场。随后抽 1 张牌。' },
  'S01-0003/extendedRange': { rule: '位于后排', cost: '消耗 2 张士气', description: '此军团本回合可进攻对方后排和主宰。' },
  'S01-0113/extendedRange': { rule: '位于后排', cost: '返还 1 张士气', description: '此军团本回合可进攻对方后排。' },
  'S01-0215/ankhReady': { rule: restChoose, cost: '弃置 1 张手牌', description: '选择我方 1 张休整的〈陵墓守卫〉转为活跃。' },
  'S01-0215/ankhDraw': { rule: restChoose, cost: '将我方 1 张〈陵墓守卫〉转为休整', description: '抽 1 张牌。' },
  'S01-0417/kusanagiDebuff': { rule: onceChoose, cost: '消耗 1 张士气', description: '选择对方 1 张军团，本回合费用 −1。' },
  'S01-0417/kusanagiStrong': { rule: onceChoose, cost: '消耗 1 张士气', description: '选择我方 1 张【高天原】军团，本回合获得强攻。进攻对主宰造成额外 1 点伤害。' },
  'S02-0603/merlinRune': { rule: '主动休整', cost: '消耗 1 符文', description: '选择一项。选择对方 1 张军团，本回合兵力 −3000。或查看我方牌库，选择 1 张费用不高于 4 的〈主动战术〉展示并加入手牌，随后重洗牌库。' },
  'S02-05D1/divinityPower': { cost: '我方回合 1 次 · 消耗并翻转 2 神力', description: '选择一项。将墓地 1 张【奥林匹斯】卡牌加入手牌，随后可将手牌或墓地 1 张费用不高于 4 的军团活跃登场。或对对方所有军团造成合计 6000 兵力的伤害。' },
  'S02-0205/scarabDebuff': { cost: '我方回合 1 次 · 弃置 1 张手牌', description: '选择对方最多 2 张军团，本回合兵力 −1000。' },
  'S02-02M1/nephthysSacrifice': { rule: '我方回合 · 每回合限 1 次', cost: '弃置我方战场上任意数量军团', description: '每弃置 1 张，本回合我方下 1 张带有天灾等级的【太阳城】军团登场费用 −1。' },
  'S03-01M1/nezhaReveal': { rule: '我方回合', cost: '返还 3 张士气', description: '将此主宰叠放的 1 张衍生卡翻至正面。' },
}

// These entries already have a complete “condition / cost：effect” projection.
// Only change typography; retain its wording, including subsequent clauses.
const splitLabels = new Set([
  'revealHidden', 'divinityFreePromotion', 'avalonRecover',
  'destroyInfiltrator', 'cleopatraGuard', 'alvidaSummon', 'olgaDebuff', 'gramDamage', 'gramReady',
  'mengpoSilence', 'mengpoMorale', 'isisCanopic', 'medjedDebuff', 'valkyrieRecover', 'lokiCycle', 'lokiHeal',
  'amaterasuKill', 'amaterasuReady', 'frontBuff', 'kusanagi', 'disableCounters', 'shennongReset',
  'prometheusTopThree', 'wukongTransform', 'thorCharge', 'artemisBuff', 'hippolytaRevive', 'morriganReadyOnKill',
  'forgePromotionDiscount', 'forgeReadyOnKill', 'imhotepDiscount', 'aristotleDiscount', 'scarabSummon',
  'galahadGrailReward', 'amakineTop', 'magatamaMove', 'magatamaImmortal',
  'horusRevive', 'sifCycle', 'athenaFrontBuff', 'lightSwordActive', 'nuadaReadyMorale',
])

export function activeAbilityCopy(cardId: string, entry: { id: string; label: string }, effectText?: string): AbilityCopy {
  const key = `${cardId}/${entry.id}`
  const detail = details[key]
  if (detail) return { ...detail }

  const label = entry.label?.trim() || ''
  if (['S03-01S1/nezhaSpear', 'S03-01S2/nezhaSash', 'S03-01S3/nezhaRing'].includes(key) && effectText?.trim()) {
    return { cost: '', description: effectText.trim() }
  }
  if (!label) return { cost: '', description: effectText?.trim() || '' }
  const separator = label.indexOf('：')
  if (splitLabels.has(entry.id) && separator > 0 && separator < label.length - 1) {
    const copy: AbilityCopy = { cost: label.slice(0, separator), description: label.slice(separator + 1) }
    if (cardId === 'S01-01M2' || cardId === 'S01-03M2') copy.rule = onceChoose
    return copy
  }
  if (label.startsWith('主动休整 ') && ['oasisDancerBuff', 'christinaFreeTactic', 'kaneMillOne',
    'oiranTransfer', 'telemachusTopThree', 'avalonDebuff'].includes(entry.id)) {
    return { cost: '主动休整', description: label.slice(5) }
  }
  return { cost: '', description: label }
}
