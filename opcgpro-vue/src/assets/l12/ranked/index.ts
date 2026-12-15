// Include the asset URLs in the lobby chunk. Only visible emblems request an SVG.
const rankedArt = import.meta.glob<string>('./*.svg', {
  eager: true, query: '?url', import: 'default',
})

export default rankedArt
