import { battleSceneUrl } from '../battleScene'
import { getFactionPresentation } from '../factionPresentation'
import { bannerImageUrl } from '../bannerImages'
import { masterDeckBannerUrl } from '../specialAssets'
import cornerUrl from '@/assets/l12/scenes/corner.svg?url'
import crownUrl from '@/assets/l12/scenes/crown.svg?url'
import dialUrl from '@/assets/l12/scenes/dial.svg?url'
import starUrl from '@/assets/l12/scenes/star.svg?url'

type Context = CanvasRenderingContext2D
type PosterCard = { name: string; image: ImageBitmap | null; aspect: number }
type PosterGroup = PosterCard & { count: number; edition?: string }
interface Poster {
  name: string
  master: PosterCard
  faction?: string
  mainCount: string
  morale: number
  distinct: number
  breakdown: string
  groups: PosterGroup[]
  extras: PosterCard[]
  qr: HTMLImageElement | null
}

const gold = '#ebcd96'
const ivory = '#fff6e5'
const mist = '#c4d4d8'
const font = '"Microsoft YaHei", "PingFang SC", "Noto Sans CJK SC", sans-serif'

// Optional scenery must never prevent a deck from being saved.
async function decoration(url: string) {
  if (!url) return null
  const image = new Image()
  image.src = url
  try { await image.decode(); return image } catch { return null }
}

export async function posterArt(masterId: string, faction?: string) {
  const banner = masterDeckBannerUrl(masterId)
  const scaled = banner && bannerImageUrl(masterId.toUpperCase())
  const [scene, portrait, dial] = await Promise.all([
    decoration(battleSceneUrl(faction)),
    decoration(scaled).then(image => image || decoration(banner)),
    decoration(dialUrl),
  ])
  const [corner, crown, star] = await Promise.all([
    decoration(cornerUrl), decoration(crownUrl), decoration(starUrl),
  ])
  return { scene, portrait, dial, corner, crown, star }
}

// Fit by measured width, including Latin names and suffixes on different printings.
function label(ctx: Context, value: string, x: number, y: number, width: number, size: number,
  color = ivory, align: CanvasTextAlign = 'left', weight = 700, minimum = Math.ceil(size * .72)) {
  ctx.font = `${weight} ${size}px ${font}`
  const measured = ctx.measureText(value).width
  if (measured > width) {
    size = Math.max(minimum, Math.floor(size * width / measured))
    ctx.font = `${weight} ${size}px ${font}`
    if (ctx.measureText(value).width > width) {
      const chars = Array.from(value)
      while (chars.length && ctx.measureText(chars.join('') + '…').width > width) chars.pop()
      value = chars.join('') + '…'
    }
  }
  ctx.textAlign = align
  ctx.textBaseline = 'middle'
  ctx.fillStyle = color
  ctx.fillText(value, x, y)
}

function line(ctx: Context, x: number, y: number, end: number, bottom: number, color = '#eacc915c') {
  ctx.strokeStyle = color
  ctx.beginPath()
  ctx.moveTo(x, y)
  ctx.lineTo(end, bottom)
  ctx.stroke()
}

function drawCard(ctx: Context, card: PosterCard, cx: number, cy: number, w: number, h: number) {
  const ratio = card.image ? card.image.width / card.image.height : card.aspect
  const width = Math.min(w, h * ratio)
  const height = width / ratio
  const x = cx - width / 2, y = cy - height / 2
  ctx.save()
  ctx.beginPath()
  ctx.roundRect(x, y, width, height, Math.min(width * .055, 13))
  ctx.fillStyle = '#152534'
  ctx.shadowColor = '#000c'
  ctx.shadowOffsetY = 6
  ctx.shadowBlur = 14
  ctx.fill()
  ctx.shadowColor = 'transparent'
  ctx.clip()
  if (card.image) ctx.drawImage(card.image, x, y, width, height)
  else label(ctx, '暂无卡图', cx, cy, width - 8, 18, mist, 'center')
  ctx.restore()
}

function drawGrid(ctx: Context, groups: PosterGroup[]) {
  const x = 421, y = 293, w = 1448, h = 694
  const editions = groups.some(group => group.edition)
  const caption = editions ? 61 : 40
  // Balance the final row without changing the editor's ordering.
  const rows = groups.length <= 5 ? 1 : Math.max(2, Math.ceil(groups.length / (groups.length > 27 ? 10 : 9)))
  const cols = Math.max(5, Math.ceil(groups.length / rows))
  const pitch = w / cols, row = h / rows
  const width = Math.max(1, Math.min(pitch - 14, (row - caption - 10) / 1.4))
  const height = width * 1.4
  const nameSize = cols >= 9 ? 18 : 20
  groups.forEach((group, i) => {
    const r = Math.floor(i / cols), n = Math.min(cols, groups.length - r * cols)
    const cx = x + w / 2 + (i % cols - (n - 1) / 2) * pitch
    const cy = y + row * (r + .5) - caption / 2
    drawCard(ctx, group, cx, cy, width, height)
    const bottom = cy + height / 2
    // Keep the gold quantity attached to its own name, even on a sparse row.
    const count = '×' + group.count
    ctx.font = `900 ${nameSize + 2}px ${font}`
    const badge = Math.ceil(ctx.measureText(count).width)
    ctx.font = `700 ${nameSize}px ${font}`
    const nameWidth = Math.min(ctx.measureText(group.name).width, pitch - badge - 34)
    const span = (nameWidth + badge + 12) / 2
    label(ctx, group.name, cx - span, bottom + 22, nameWidth, nameSize)
    label(ctx, count, cx + span, bottom + 22, badge, nameSize + 2, gold, 'right', 900)
    if (group.edition) label(ctx, group.edition, cx, bottom + 45, pitch - 14, 15, mist, 'center')
  })
  if (!groups.length) label(ctx, '暂无主牌', x + w / 2, y + h / 2, w, 32, mist, 'center')
}

function drawExtras(ctx: Context, extras: PosterCard[]) {
  if (!extras.length) return
  const cols = Math.min(2, extras.length)
  const rows = Math.ceil(extras.length / cols)
  const pitch = 316 / cols, row = 232 / rows
  label(ctx, '额外区', 60, 738, 98, 23, gold)
  line(ctx, 150, 738, 299, 738)
  label(ctx, extras.length + ' 张', 359, 738, 60, 18, mist, 'right')
  extras.forEach((card, i) => {
    const cx = 210 + (i % cols - (cols - 1) / 2) * pitch
    const ratio = card.image ? card.image.width / card.image.height : card.aspect
    const height = Math.min(row - 38, (pitch - 12) / ratio)
    const cy = 756 + row * (Math.floor(i / cols) + .5) - 14
    drawCard(ctx, card, cx, cy, pitch - 12, height)
    label(ctx, card.name, cx, cy + height / 2 + 21, pitch - 8, 17, ivory, 'center')
  })
}

export function drawDeckPoster(ctx: Context, deck: Poster, art: Awaited<ReturnType<typeof posterArt>>) {
  const theme = getFactionPresentation(deck.faction)
  const accent = theme.color
  ctx.imageSmoothingQuality = 'high'
  ctx.fillStyle = '#081421'
  ctx.fillRect(0, 0, 1920, 1080)
  if (art.scene) ctx.drawImage(art.scene, 0, 0, 1920, 1080)
  const wash = ctx.createLinearGradient(0, 0, 0, 1080)
  wash.addColorStop(0, '#07111cc9')
  wash.addColorStop(.5, '#0511209c')
  wash.addColorStop(1, '#040e1bed')
  ctx.fillStyle = wash
  ctx.fillRect(0, 0, 1920, 1080)

  const tint = ctx.createRadialGradient(190, 615, 40, 190, 615, 770)
  tint.addColorStop(0, accent + '4b')
  tint.addColorStop(1, accent + '00')
  ctx.fillStyle = tint
  ctx.fillRect(0, 0, 1000, 1080)
  if (art.dial) {
    ctx.save()
    ctx.globalAlpha = .17
    ctx.drawImage(art.dial, -222, 163, 864, 864)
    ctx.globalAlpha = .075
    ctx.drawImage(art.dial, 1090, -680, 1260, 1260)
    ctx.restore()
  }

  // The cover banner already has the faction wash. Fade its bottom into the scene.
  if (art.portrait) {
    const layer = document.createElement('canvas')
    layer.width = 744
    layer.height = 310
    const portrait = layer.getContext('2d')!
    portrait.drawImage(art.portrait, 0, 0, 744, 310)
    portrait.globalCompositeOperation = 'destination-in'
    const shade = portrait.createLinearGradient(0, 0, 744, 0)
    shade.addColorStop(.23, '#000')
    shade.addColorStop(.55, '#0004')
    shade.addColorStop(1, 'transparent')
    portrait.fillStyle = shade
    portrait.fillRect(0, 0, 744, 310)
    const edge = portrait.createLinearGradient(0, 0, 0, 310)
    edge.addColorStop(.36, '#000')
    edge.addColorStop(.73, '#0002')
    edge.addColorStop(1, 'transparent')
    portrait.fillStyle = edge
    portrait.fillRect(0, 0, 744, 310)
    ctx.drawImage(layer, 0, 0)
  }
  const headerX = art.portrait ? 354 : 68
  const statsEnd = deck.qr ? 1680 : 1870
  const metrics = [['主牌', deck.mainCount], ['士气', String(deck.morale)], ['额外区', String(deck.extras.length)]]
  const statsStart = statsEnd - 450
  label(ctx, 'L E G I O N   1 2     /     D E C K   A R C H I V E', headerX, 65, 600, 18, gold)
  label(ctx, deck.name || '未命名牌库', headerX - 2, 136, statsStart - headerX - 40, 65, ivory, 'left', 900, 26)
  metrics.forEach(([caption, value], i) => {
    const cx = statsStart + 75 + i * 150
    line(ctx, cx - 75, 76, cx - 75, 156)
    label(ctx, value, cx, 97, 130, 50, ivory, 'center', 900)
    label(ctx, caption, cx, 153, 130, 21, gold, 'center')
  })
  if (deck.qr) {
    ctx.imageSmoothingEnabled = false
    ctx.drawImage(deck.qr, 1712, 34, 162, 162)
    ctx.imageSmoothingEnabled = true
  }
  ctx.fillStyle = '#08131f94'
  ctx.fillRect(398, 222, 1498, 776)
  line(ctx, 40, 218, 1880, 218, '#ebcd96bb')
  line(ctx, 398, 218, 398, 999, '#ebcd9680')
  line(ctx, 40, 999, 1880, 999, '#ebcd9680')
  if (art.star) for (const y of [218, 999]) ctx.drawImage(art.star, 380, y - 18, 36, 36)

  const extra = !!deck.extras.length
  const masterY = extra ? 476 : 580
  if (art.crown) ctx.drawImage(art.crown, 54, 243, 30, 30)
  label(ctx, '主宰', 95, 259, 90, 26, gold, 'left', 900)
  label(ctx, 'M A S T E R', 163, 260, 156, 15, gold)
  drawCard(ctx, deck.master, 210, masterY, extra ? 236 : 292, extra ? 330 : 410)
  const nameY = masterY + (extra ? 207 : 256)
  label(ctx, deck.master.name, 210, nameY, 315, 32, ivory, 'center', 900)
  ctx.fillStyle = accent
  ctx.fillRect(55, 280, 304, 3)
  label(ctx, deck.faction ? theme.label : '', 359, 259, 124, 22, ivory, 'right')
  if (extra) drawExtras(ctx, deck.extras)
  else if (art.star) {
    line(ctx, 100, 893, 187, 893)
    ctx.drawImage(art.star, 194, 877, 32, 32)
    line(ctx, 233, 893, 320, 893)
  }

  label(ctx, '主牌', 429, 259, 90, 26, gold, 'left', 900)
  label(ctx, 'M A I N   D E C K', 502, 261, 180, 15, gold)
  label(ctx, deck.distinct + ' 种', 681, 259, 105, 21, mist)
  label(ctx, deck.breakdown, 1859, 259, 950, 21, ivory, 'right')
  drawGrid(ctx, deck.groups)

  label(ctx, '十 二 军 团', 61, 1029, 258, 21, gold)
  label(ctx, 'LEGION 12', 360, 1030, 150, 18, gold, 'right')
  label(ctx, deck.qr ? '扫描右上角二维码查看公开牌库' : '由十二军团网页平台生成 · 可使用牌库码导入', 429, 1030, 810, 17, mist, 'left', 500)
  label(ctx, 'LEGION-12.COM', 1859, 1030, 300, 18, gold, 'right')
  ctx.strokeStyle = '#e7ce8d77'
  ctx.strokeRect(20.5, 20.5, 1879, 1039)
  if (art.corner) {
    for (const sx of [1, -1]) for (const sy of [1, -1]) {
      ctx.save()
      ctx.translate(sx === 1 ? 16 : 1904, sy === 1 ? 16 : 1064)
      ctx.scale(sx, sy)
      ctx.drawImage(art.corner, 0, 0, 156, 89)
      ctx.restore()
    }
  }
}
