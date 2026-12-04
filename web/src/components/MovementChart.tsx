import { useState } from 'react'
import type { DailyMovement } from '../api/types'
import { bags, date } from '../lib/format'
import { useT } from '../i18n/useT'

const H = 160
const PAD_TOP = 8

/** Daily bags in and out, as paired bars. Hover or focus a day for exact numbers; a table view follows for screen readers. */
export function MovementChart({ days }: { days: DailyMovement[] }) {
  const { t } = useT()
  const [active, setActive] = useState<number | null>(null)
  const peak = Math.max(0, ...days.map((d) => Math.max(d.inwardBags, d.outwardBags)))
  const max = Math.max(1, peak)
  const slot = 24
  const bar = 8
  const width = days.length * slot
  const y = (v: number) => H - (v / max) * (H - PAD_TOP)
  const hovered = active == null ? null : days[active]

  return (
    <figure className="chart">
      <div className="chart-legend" aria-hidden>
        <span><i className="swatch in" />{t('Bags in')}</span>
        <span><i className="swatch out" />{t('Bags out')}</span>
        <span className="chart-readout">
          {hovered
            ? `${date(hovered.day)}: ${t('{n} in', { n: bags(hovered.inwardBags) })}, ${t('{n} out', { n: bags(hovered.outwardBags) })}`
            : t('Peak day: {n} bags', { n: bags(peak) })}
        </span>
      </div>
      <svg viewBox={`0 0 ${width} ${H + 18}`} role="img" aria-label={t('Bags in and out over the last 30 days')}
        onMouseLeave={() => setActive(null)}>
        <line x1={0} x2={width} y1={H} y2={H} className="chart-axis" />
        {days.map((d, i) => {
          const x = i * slot + (slot - 2 * bar - 2) / 2
          return (
            <g key={d.day} onMouseEnter={() => setActive(i)} onFocus={() => setActive(i)} onBlur={() => setActive(null)} tabIndex={0}
              className={active === i ? 'chart-day active' : 'chart-day'}>
              <rect x={i * slot} y={0} width={slot} height={H + 18} className="chart-hit" />
              {d.inwardBags > 0 && <rect x={x} y={y(d.inwardBags)} width={bar} height={H - y(d.inwardBags)} rx={2} className="bar in" />}
              {d.outwardBags > 0 && <rect x={x + bar + 2} y={y(d.outwardBags)} width={bar} height={H - y(d.outwardBags)} rx={2} className="bar out" />}
              {(i === 0 || i === days.length - 1 || i % 7 === 0) && (
                <text x={i * slot + slot / 2} y={H + 14} className="chart-tick" textAnchor="middle">{d.day.slice(8)}</text>
              )}
            </g>
          )
        })}
      </svg>
      <details>
        <summary className="muted">{t('Show as table')}</summary>
        <table>
          <thead><tr><th>{t('Day')}</th><th className="num">{t('Bags in')}</th><th className="num">{t('Bags out')}</th></tr></thead>
          <tbody>
            {days.filter((d) => d.inwardBags || d.outwardBags).map((d) => (
              <tr key={d.day}><td>{date(d.day)}</td><td className="num">{bags(d.inwardBags)}</td><td className="num">{bags(d.outwardBags)}</td></tr>
            ))}
          </tbody>
        </table>
      </details>
    </figure>
  )
}
