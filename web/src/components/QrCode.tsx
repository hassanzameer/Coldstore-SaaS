import { useEffect, useState } from 'react'

/** A QR code drawn in the browser, so nothing about the record is sent to a third-party service. */
export function QrCode({ text, size = 96, label }: { text: string; size?: number; label: string }) {
  const [src, setSrc] = useState<string | null>(null)
  useEffect(() => {
    let live = true
    import('qrcode')
      .then((q) => q.toDataURL(text, { margin: 1, width: size * 2, errorCorrectionLevel: 'M' }))
      .then((url) => { if (live) setSrc(url) })
      .catch(() => { if (live) setSrc(null) })
    return () => { live = false }
  }, [text, size])
  return src ? <img className="qr" src={src} width={size} height={size} alt={label} /> : <span className="qr" style={{ width: size, height: size }} aria-hidden />
}
