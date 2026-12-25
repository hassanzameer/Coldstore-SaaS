// Copies the shared drawings in web/public/pictures into src/components/pictures.ts, so the phone app can draw them
// without a network. Run `npm run pictures` after adding or changing a drawing; a test fails if they drift apart.
import { readdirSync, readFileSync, writeFileSync } from 'node:fs'

const from = new URL('../../web/public/pictures/', import.meta.url)
const rows = readdirSync(from).filter((f) => f.endsWith('.svg')).sort().map((f) => {
  const xml = readFileSync(new URL(f, from), 'utf8').replace(/\n/g, '')
  return `  '${f.replace('.svg', '')}': '${xml}',`
})
writeFileSync(new URL('../src/components/pictures.ts', import.meta.url),
  `// Generated from web/public/pictures by \`npm run pictures\`. Do not edit by hand.\nexport const pictures = {\n${rows.join('\n')}\n} as const\n\nexport type PictureName = keyof typeof pictures\n`)
