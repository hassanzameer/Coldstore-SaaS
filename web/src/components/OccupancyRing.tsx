import { pct } from '../lib/format'

/** Overall space used, as a ring. Same colour rule as the bars: amber from 85%, red when full. */
export function OccupancyRing({ percent, label, caption }: { percent: number | null; label: string; caption?: string }) {
  const r = 52
  const c = 2 * Math.PI * r
  const value = Math.min(Math.max(percent ?? 0, 0), 100)
  const level = percent == null ? 'none' : percent >= 100 ? 'full' : percent >= 85 ? 'high' : 'ok'
  return (
    <figure className="ring" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent ?? 0} aria-label={label}>
      <svg viewBox="0 0 128 128" aria-hidden>
        <circle cx="64" cy="64" r={r} className="ring-track" />
        <circle cx="64" cy="64" r={r} className={`ring-fill occ-${level}`} strokeDasharray={`${(value / 100) * c} ${c}`} transform="rotate(-90 64 64)" />
      </svg>
      <span className="ring-center">
        <strong>{pct(percent)}</strong>
        <span>{label}</span>
      </span>
      {caption && <figcaption className="muted">{caption}</figcaption>}
    </figure>
  )
}
