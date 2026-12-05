import { jpegSize, jpegToPdf } from './pdf'

function dataUrlBytes(url: string): Uint8Array {
  const bin = atob(url.slice(url.indexOf(',') + 1))
  const out = new Uint8Array(bin.length)
  for (let i = 0; i < bin.length; i++) out[i] = bin.charCodeAt(i)
  return out
}

/** Draws the element (without its no-print parts) and wraps the picture in a one-page PDF. */
export async function elementToPdf(el: HTMLElement, title: string): Promise<Blob> {
  const { toJpeg } = await import('html-to-image')
  const url = await toJpeg(el, {
    quality: 0.92, pixelRatio: 2, backgroundColor: '#ffffff',
    // A centred slip keeps its auto margins in the copy and would be drawn off to one side: pin it to the frame.
    width: el.offsetWidth, height: el.offsetHeight, style: { margin: '0', maxWidth: 'none' },
    filter: (node) => !(node instanceof HTMLElement && node.classList.contains('no-print')),
  })
  const jpeg = dataUrlBytes(url)
  const { width, height } = jpegSize(jpeg)
  return new Blob([jpegToPdf(jpeg, width, height, title) as BlobPart], { type: 'application/pdf' })
}

/**
 * Opens the phone's share sheet (WhatsApp and the rest) with the file where the browser allows it; otherwise downloads
 * it so it can be attached by hand. Returns how the file left.
 */
export async function shareOrDownload(blob: Blob, fileName: string, title: string): Promise<'shared' | 'downloaded' | 'cancelled'> {
  const file = new File([blob], fileName, { type: blob.type })
  if (typeof navigator.canShare === 'function' && navigator.canShare({ files: [file] })) {
    try {
      await navigator.share({ files: [file], title })
      return 'shared'
    } catch (e) {
      if (e instanceof DOMException && e.name === 'AbortError') return 'cancelled'
    }
  }
  const a = document.createElement('a')
  a.href = URL.createObjectURL(blob)
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(a.href), 10_000)
  return 'downloaded'
}
