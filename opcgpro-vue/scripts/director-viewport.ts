import type { Plugin } from 'postcss'

// OBS 30.2 embeds Chromium 103. Keep native query units in modern browsers,
// and allow only the director to supply a 16:9 viewport basis in older CEF.
// This runs on declarations (including keyframes), never on selectors or JS.
export const directorViewport: Plugin = {
  postcssPlugin: 'l12-director-viewport',
  Once(root) {
    const file = root.source?.input.file?.replaceAll('\\', '/').split('?')[0]
    if (!file || !/\/src\/l12\/game\/Director\w+\.(vue|css)$/.test(file)) return
    root.walkDecls(decl => {
      decl.value = decl.value.replace(/(-?(?:\d*\.)?\d+)(cqw|cqh|dvh)\b/g,
        (_, value, unit) => `calc(${value} * var(--dir-${unit}, 1${unit}))`)
    })
  },
}
