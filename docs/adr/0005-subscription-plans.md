# 0005 — Subscription plans and tier limits

**Decision.** `subscription_plans` is a platform table with per-plan limits (`max_facilities`, `max_chambers`,
`max_users`; 0 = unlimited) and a monthly PKR price. `PlanLimitService` counts the tenant's current usage and calls
`SubscriptionPlan.EnsureCanAdd` before creating a facility, chamber or user. A breach returns
`403` with problem code `plan_limit_reached`. Inactive facilities/chambers still count (deactivating is not a way
around the plan); inactive users do not.

**Launch plans (hypotheses to validate with pilot customers, not final pricing):**

| Plan | Facilities | Chambers | Users | PKR / month |
|---|---|---|---|---|
| Starter | 1 | 6 | 5 | 4,999 |
| Pro | 5 | 50 | 30 | 14,999 |

Reasoning: a typical Punjab potato cold store is a single site with a handful of chambers, run by the owner, a
munshi/accountant and a few gate staff. Pricing must sit well below one clerk's monthly salary to compete with
registers and Excel. Billing cycles, payment collection (JazzCash/Easypaisa/bank transfer) and seasonal plans are
part of the subscription milestone.
