import type { SubscriptionHealth } from '../../api/types'

export const healthLabels: Record<SubscriptionHealth, string> = {
  OnTrial: 'On trial',
  TrialEnded: 'Trial ended',
  PaidUp: 'Paid up',
  Overdue: 'Overdue',
  Suspended: 'Suspended',
  Cancelled: 'Cancelled',
}
