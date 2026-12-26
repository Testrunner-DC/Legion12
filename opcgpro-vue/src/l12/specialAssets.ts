import { deploymentPath } from './deploymentBase'

const assetRoot = deploymentPath('/assets/l12/special')
// Public assets are served outside Vite's hashed bundle. Keep an explicit
// revision so a previously cached 404 for a newly added Profile cannot survive
// after the file has been deployed.
const masterProfileAssetRevision = '20261223-1'

const deckBannerMasterIds = new Set([
  'S03-01M1',
  'S01-01M1', 'S01-01M2', 'S01-02M1', 'S01-02M3', 'S01-03M1', 'S01-03M2', 'S01-04M1', 'S01-04M2',
  'S02-01M1', 'S02-02M1', 'S02-03M1', 'S02-04M1', 'S02-05M1', 'S02-05M2', 'S02-06M1', 'S02-06M2',
  'ST01-M1', 'ST02-M1', 'ST03-M1', 'ST04-M1', 'ST05-M1', 'ST06-M1',
])

const roundCardAssets: Record<string, string> = {
  'S01-0216': 'Round_S01-0216-卡诺匹斯箱.png',
  'S01-0217': 'Round_S01-0217-卡诺匹斯罐一.png',
  'S01-0218': 'Round_S01-0219-S01-0218-卡诺匹斯罐二.png',
  'S01-0219': 'Round_S01-0219-卡诺匹斯罐三.png',
  'S01-0220': 'Profile-S01-0220-卡诺匹斯罐四.png',
  'S02-06S1': 'Round_S02-06S1-符文.png',
  'S03-01S1': 'Round_S03-01S1-火尖枪.png',
  'S03-01S2': 'Round_S03-01S2-混天绫.png',
  'S03-01S3': 'Round_S03-01S3-乾坤圈.png',
}

const disasterRoundAssets: Record<string, string> = {
  'S01-DS01': 'S01-DS01.png',
  'S01-DS02': 'S01-DS02.png',
  'S01-DS03': 'S01-DS03.png',
  'S01-DS04': 'S01-DS04.png',
  'S01-DS05': 'S01-DS05.png',
  'S01-DS06': 'S01-DS06.png',
  'S01-DS07': 'S01-DS07.png',
  'S01-DS08': 'S01-DS08.png',
  'S01-DS09': 'S01-DS09.png',
  'S01-DS10': 'S01-DS10.png',
  'S02-DS01': 'S02-DS01.png',
  'S02-DS02': 'S02-DS02.png',
  'S02-DS03': 'S02-DS03.png',
  'S02-DS04': 'S02-DS04.png',
  'S02-DS05': 'S02-DS05.png',
  'S02-DS06': 'S02-DS06.png',
  'ST-DS01': 'ST-DS01.png',
  'ST-DS02': 'ST-DS02.png',
  'ST-DS03': 'ST-DS03.png',
}

export const factionLogoUrls: Record<string, string> = {
  tianting: `${assetRoot}/logo/tianting.png`,
  taiyangcheng: `${assetRoot}/logo/taiyangcheng.png`,
  olympus: `${assetRoot}/logo/olympus.png`,
  otherworld: `${assetRoot}/logo/otherworld.png`,
  asgard: `${assetRoot}/logo/asgard.png`,
  gaotianyuan: `${assetRoot}/logo/gaotianyuan.png`,
}

export const godPowerLogoUrl = `${assetRoot}/logo/olympus-god-power.png`
export const blackLotusLogoUrl = `${assetRoot}/logo/black-lotus.png`
export const siteBrandIconUrl = '/favicon.png'
export const defaultSiteLogoUrl = `${assetRoot}/logo/main.png`
export const transparentSiteLogoUrl = `${assetRoot}/logo/main-trans.png`

export function masterProfileUrl(masterId?: string, fallback?: string) {
  return masterId ? `${assetRoot}/master/${masterId}.png?v=${masterProfileAssetRevision}` : fallback
}

export function masterDeckBannerUrl(masterId?: string) {
  const normalized = masterId?.trim().toLocaleUpperCase('en-US') ?? ''
  return deckBannerMasterIds.has(normalized)
    ? deploymentPath(`/assets/l12/deck-banners/${normalized}.png`)
    : ''
}

export function roundCardUrl(cardId?: string, fallback?: string) {
  // 玩家已装备的后台异画必须优先于少数规则卡的圆形展示素材。
  if (fallback?.startsWith('/api/site/media/')) return deploymentPath(fallback)
  const asset = cardId ? roundCardAssets[cardId] : undefined
  return asset ? `${assetRoot}/round/${asset}` : fallback
}

const sessionIcons: Record<string, string> | undefined = import.meta.env.L12_SESSION_DISASTER_ICONS

export function sessionDisasterIconUrl(cardId?: string) {
  const file = cardId && sessionIcons?.[cardId]
  return file && typeof file === 'string' ? `${assetRoot}/round/${file}` : undefined
}

export function disasterRoundUrl(cardId?: string, fallback?: string) {
  const asset = cardId ? disasterRoundAssets[cardId] : undefined
  return asset ? `${assetRoot}/round/${asset}` : fallback
}

export const destructionRoundBackUrl = `${assetRoot}/round/Round_Cardback_Destruction.png`
