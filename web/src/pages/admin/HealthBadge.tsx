import type { SubscriptionHealth } from '../../api/types'
import { healthLabels } from './healthLabels'

const tone: Record<SubscriptionHealth, string> = {
  OnTrial: 'info',
  TrialEnded: 'warn',
  PaidUp: 'good',
  Overdue: 'bad',
  Suspended: 'bad',
  Cancelled: 'muted',
}

/** Status pill: the label always carries the meaning, colour only reinforces it. */
export function HealthBadge({ health }: { health: SubscriptionHealth }) {
  return <span className={`pill ${tone[health]}`}>{healthLabels[health]}</span>
}
