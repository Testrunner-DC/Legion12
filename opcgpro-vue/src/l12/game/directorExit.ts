import type { VNode } from 'vue'

// CardImage clears src before Vue completes the leave animation. Hold only
// already displayed public pixels on the departing node, never a hand panel.
export function retainDirectorFace(vnode: VNode) {
  const el = vnode.el as HTMLElement | null
  el?.querySelectorAll('picture img').forEach(node => {
    const img = node as HTMLImageElement
    if (!img.naturalWidth || !img.currentSrc || !img.parentElement) return
    img.parentElement.style.background = 'center / contain no-repeat url(' + JSON.stringify(img.currentSrc) + ')'
    img.style.visibility = 'hidden'
  })
}
