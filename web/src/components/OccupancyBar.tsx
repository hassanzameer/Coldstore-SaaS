import { pct } from '../lib/format'

/** Horizontal fill bar; turns amber above 85% and red at 100%. */
export function OccupancyBar({ percent, label }: { percent: number | null; label?: string }) {
  const value = Math.min(percent ?? 0, 100)
  const level = percent == null ? 'none' : percent >= 100 ? 'full' : percent >= 85 ? 'high' : 'ok'
  return (
    <div className="occ" role="meter" aria-valuemin={0} aria-valuemax={100} aria-valuenow={percent ?? 0} aria-label={label ?? 'Occupancy'}>
      <div className={`occ-fill occ-${level}`} style={{ width: `${value}%` }} />
      <span className="occ-label">{pct(percent)}</span>
    </div>
  )
}
