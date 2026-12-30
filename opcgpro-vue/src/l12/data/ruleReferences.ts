import data from './ruleReferences.json'

interface Reference {
  number?: string
  rank?: number
  main?: string
  legacy?: number[]
  group?: string[]
  see?: string[]
  examples?: string[]
}
const references = new Map<string, Reference>(Object.entries(data))
export function reference(id: string): Reference {
  return references.get(id) || {}
}

export function matchesReference(id: string, term: string) {
  const ref = reference(id)
  const legacy = /^(?:legacy[- ]?)?faq[- ]?0*(\d+)$/i.exec(term)
  if (legacy) return ref.legacy?.includes(Number(legacy[1])) ?? false
  const short = /^q[- ]?(\d{1,3})$/i.exec(term)
  return short ? ref.number === 'Q-' + short[1].padStart(3, '0') : id.toLowerCase() === term.toLowerCase()
}

// Only the three checked image and caption pairs were offset in the published handbook.
const captions = new Map<string, [string, string]>([
  ['4f0ae970102d40fd9925010f45e9b486', ['主宰卡', '圣女贞德的天灾等级为2，登场时天灾值增加2']],
  ['ead01a4cdf434a5d870b7f70fa5159aa', ['军团卡', '主宰卡上的血量、卡牌名称、效果与阵营标志']],
  ['5e10f91772964eb193df9c07deb251e3', ['圣物卡', '军团卡上的费用、兵种职介、天灾等级、效果与兵力']],
])
export function ruleImageAlt(image: { id: string; altText: string }) {
  const pair = captions.get(image.id)
  return pair && image.altText === pair[0] ? pair[1] : image.altText
}
