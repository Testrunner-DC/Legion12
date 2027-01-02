import type { CutIn } from './cutInArt'
import type { Card } from '../types'
import './cutIn.css'

type Size = { width: number; height: number }
export type ReadyCutIn = { art: CutIn; image: HTMLImageElement }

export async function prepareCutIn(card: Card, art: CutIn): Promise<ReadyCutIn | undefined> {
  const image = new Image()
  image.alt = ''
  image.decoding = 'async'
  image.fetchPriority = 'low'
  image.src = import.meta.env.BASE_URL + 'assets/l12/cinema/v1/' + card.cardId + '.webp'
  await image.decode()
  if (image.naturalWidth) return { image, art }
}

const trim: Record<string, [string, string]> = {
  tianting: ['#f4c678', 'M0 28H90a9 9 0 1 0-9-9q-1 5 5 5 M58 33H120a13 13 0 1 1 15-18a10 10 0 1 1 10 14H124q-9 0-6-6t9-1 M150 25H265 M153 31H222'],
  taiyangcheng: ['#efb152', 'M0 33H270 M77 33a49 49 0 0 1 98 0M86 33a41 41 0 0 1 80 0M98 6l-4-6M154 6l4-6M50 39H208'],
  asgard: ['#96c2da', 'M0 32H86L107 5L135 37L155 13L172 32H270M50 39H84L113 2L119 13L129 0L148 24M175 39H224M74 25L96 2M158 1L184 28'],
  gaotianyuan: ['#ff8160', 'M0 36Q152-3 248 4L199 8L237 7Q128 15 0 36M39 38Q149 15 272 14M30 26L151 2'],
  olympus: ['#aecdfa', 'M0 25Q110 41 250 5M90 30Q72 10 66 13Q72 26 90 30M116 28Q94 49 91 39ZM140 26Q129 10 115 10Q121 23 140 26M166 23Q154 40 142 39ZM191 18Q176 2 169 4Z'],
  otherworld: ['#71dab4', 'M0 20C88 55 93-32 166 0C210 17 120 61 105 18C93-11 144-14 174 11Q210 39 276 2M0 32C101 58 103-17 147 15Q199 50 260 11'],
  universal: ['#bdd0d9', 'M0 30H96L120 17L144 30H270M44 37H95L120 25L146 37H226M112 10L120 1L128 10L120 19Z'],
}

function ornament(path: string) {
  const ns = 'http://www.w3.org/2000/svg'
  const svg = document.createElementNS(ns, 'svg')
  svg.setAttribute('viewBox', '0 0 270 44')
  const line = document.createElementNS(ns, 'path')
  line.setAttribute('d', path)
  svg.append(line)
  return svg
}

// Use the already decoded image, never a second copy of the moving card.
// The stage and the card share the logical landscape host and one clock.
export function cutInWidth(viewport: Size) {
  return Math.min(viewport.width * .93, viewport.height * 1.68, 1140)
}

export function mountCutIn(wrapper: HTMLElement, ready: ReadyCutIn, card: Card,
  viewport: Size, focus: Size, duration: number) {
  const { art, image } = ready
  const stage = document.createElement('div')
  stage.className = 'l12-cut-in'
  stage.ariaHidden = 'true'
  stage.inert = true
  stage.dataset.cue = art.motif ?? 'legion'
  const width = cutInWidth(viewport)
  const scale = width / 1000
  const style = stage.style
  style.setProperty('--span', width + 'px')
  style.setProperty('--time', duration + 'ms')
  style.setProperty('--skew', Math.atan(art.slope ?? -.095) + 'rad')
  const face = wrapper.querySelector<HTMLImageElement>('.disaster-reveal-front')
  const faceWidth = face?.naturalHeight ? Math.min(focus.width, focus.height * face.naturalWidth / face.naturalHeight) : focus.width
  style.setProperty('--fold', String(faceWidth / width))
  const band = document.createElement('div')
  band.className = 'rift-edge'
  const aperture = document.createElement('div')
  aperture.className = 'rift-art'
  const detail = document.createElement('i')
  const aspect = image.naturalHeight / image.naturalWidth
  const crop = art.motif ? 1 : 1.02
  const imageWidth = crop * width
  image.style.width = imageWidth + 'px'
  image.style.height = (imageWidth * aspect) + 'px'
  image.style.left = Math.min(0, Math.max(width - imageWidth, width * .46 - imageWidth * art.x)) + 'px'
  image.style.top = (art.motif ? (width * .625 - imageWidth * aspect) / 2 : Math.min(width * .075, width * .291 - imageWidth * art.y)) + 'px'
  style.setProperty('--focus', (art.x * 100) + '% ' + (art.y / aspect * 100) + '%')
  if (art.motif) {
    // Align the focal point inside the open tear, then ease back to the
    // original framing as the art converges on the printed 8:5 face.
    const focusY = width * .3125 + (art.y - aspect * .5) * imageWidth
    style.setProperty('--drift', Math.max(-width * .105, Math.min(width * .135, width * .292 - focusY)) + 'px')
    style.setProperty('--tone', art.tint!)
    detail.style.left = (art.x * 100) + '%'
    detail.style.top = '47%'
  } else {
    const [tone, path] = trim[art.faction!] ?? trim.universal!
    style.setProperty('--tone', tone)
    const title = document.createElement('strong')
    title.textContent = card.name
    title.style.fontSize = Math.min(47, 320 / Math.max(1, card.name.length)) * scale + 'px'
    const rank = document.createElement('span')
    rank.textContent = '◆ '.repeat(Math.max(0, Math.min(3, card.disasterLevel)))
    title.append(rank, ornament(path))
    stage.append(title, ornament(path))
  }
  aperture.append(image, detail)
  band.append(aperture)
  stage.prepend(band)
  wrapper.before(stage)
  wrapper.classList.add('l12-cut-in-face')
  return stage
}
