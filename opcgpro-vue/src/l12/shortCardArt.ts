import type { Card } from './types'

// C02 review: these low subjects lose their distinguishing detail in a short crop.
const retainFull = new Set(['S01-0003', 'S01-0018', 'S01-0006'])
export function supportsShortArt(card: Card) {
  return !card.isMasterLegion && !retainFull.has(card.cardId)
    && ['legion', 'tactic', 'artifact', 'counter-tactic'].includes(card.cardType)
}

// Read only the already authorized, decoded OL image. No second URL, pixel
// readback, new asset or per-card crop. Keep its original SAMPLE watermark.
export function paintShortArt(canvas: HTMLCanvasElement, image: HTMLImageElement, neutral: boolean) {
  const w = image.naturalWidth, h = image.naturalHeight
  if (!image.complete || !w || h <= w || image.closest('picture')?.dataset.source === 'placeholder') return false
  const ctx = canvas.getContext('2d')
  if (!ctx) return false
  const width = canvas.width, height = canvas.height
  const scaledHeight = width * h / w
  ctx.clearRect(0, 0, width, height)
  ctx.drawImage(image, 0, 0, width, scaledHeight)
  const shade = ctx.createLinearGradient(0, height * .57, 0, height * .76)
  shade.addColorStop(0, 'rgba(16,20,27,0)')
  shade.addColorStop(.28, 'rgba(16,20,27,.15)')
  shade.addColorStop(1, '#10141b')
  ctx.fillStyle = shade
  ctx.fillRect(0, 0, width, height)
  // Keep the faction strip and crest. The live power badge covers the
  // printed value, so a temporary change cannot show two competing numbers.
  ctx.save()
  ctx.beginPath()
  ctx.rect(0, height - scaledHeight * .089, width, scaledHeight * .089)
  if (!neutral) {
    ctx.moveTo(width * .96, height - scaledHeight * .085)
    ctx.ellipse(width * .858, height - scaledHeight * .085, width * .097, scaledHeight * .068, 0, 0, Math.PI * 2)
  }
  ctx.clip()
  ctx.drawImage(image, 0, height - scaledHeight, width, scaledHeight)
  ctx.restore()
  return true
}
