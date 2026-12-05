/**
 * The smallest useful PDF: one A4 page holding one JPEG picture of a slip. The slip is drawn by the browser first, so
 * Urdu Nastaliq text keeps its proper shaping, which PDF text libraries cannot do without bundling large fonts.
 */
const A4 = { w: 595.28, h: 841.89 }
const MARGIN = 28

export function jpegToPdf(jpeg: Uint8Array, widthPx: number, heightPx: number, title = 'Slip'): Uint8Array {
  const scale = Math.min((A4.w - 2 * MARGIN) / widthPx, (A4.h - 2 * MARGIN) / heightPx)
  const w = +(widthPx * scale).toFixed(2)
  const h = +(heightPx * scale).toFixed(2)
  const x = +((A4.w - w) / 2).toFixed(2)
  const y = +(A4.h - MARGIN - h).toFixed(2)
  const content = `q ${w} 0 0 ${h} ${x} ${y} cm /Im0 Do Q`
  const safeTitle = title.replace(/[^\x20-\x7e]/g, '').replace(/([()\\])/g, '\\$1')

  const enc = new TextEncoder()
  const parts: Uint8Array[] = []
  const offsets: number[] = []
  let length = 0
  const push = (b: Uint8Array) => { parts.push(b); length += b.length }
  const text = (s: string) => push(enc.encode(s))
  const object = (n: number, body: () => void) => { offsets[n] = length; text(`${n} 0 obj\n`); body(); text('\nendobj\n') }

  text('%PDF-1.4\n%\xe2\xe3\xcf\xd3\n')
  object(1, () => text('<< /Type /Catalog /Pages 2 0 R >>'))
  object(2, () => text('<< /Type /Pages /Kids [3 0 R] /Count 1 >>'))
  object(3, () => text(`<< /Type /Page /Parent 2 0 R /MediaBox [0 0 ${A4.w} ${A4.h}] /Resources << /XObject << /Im0 4 0 R >> >> /Contents 5 0 R >>`))
  object(4, () => {
    text(`<< /Type /XObject /Subtype /Image /Width ${widthPx} /Height ${heightPx} /ColorSpace /DeviceRGB /BitsPerComponent 8 /Filter /DCTDecode /Length ${jpeg.length} >>\nstream\n`)
    push(jpeg)
    text('\nendstream')
  })
  object(5, () => text(`<< /Length ${content.length} >>\nstream\n${content}\nendstream`))
  object(6, () => text(`<< /Title (${safeTitle}) /Producer (ColdStore) >>`))
  const xref = length
  text(`xref\n0 7\n0000000000 65535 f \n${offsets.slice(1).map((o) => `${String(o).padStart(10, '0')} 00000 n \n`).join('')}`)
  text(`trailer\n<< /Size 7 /Root 1 0 R /Info 6 0 R >>\nstartxref\n${xref}\n%%EOF\n`)

  const out = new Uint8Array(length)
  let at = 0
  for (const p of parts) { out.set(p, at); at += p.length }
  return out
}

/** Pixel size of a JPEG, read from its start-of-frame marker. */
export function jpegSize(jpeg: Uint8Array): { width: number; height: number } {
  let i = 2
  while (i + 9 < jpeg.length) {
    if (jpeg[i] !== 0xff) { i++; continue }
    const marker = jpeg[i + 1]
    const len = (jpeg[i + 2] << 8) | jpeg[i + 3]
    if (marker >= 0xc0 && marker <= 0xc3) return { height: (jpeg[i + 5] << 8) | jpeg[i + 6], width: (jpeg[i + 7] << 8) | jpeg[i + 8] }
    i += 2 + len
  }
  throw new Error('Not a JPEG image')
}
