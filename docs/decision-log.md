# Decision log — business assumptions

Assumptions made to keep building. Each is easy to change; items marked **Ask** need Hassan's confirmation before
the milestone that depends on them.

| # | Date | Assumption | Affects | Status |
|---|------|-----------|---------|--------|
| A1 | 2026-12-04 | One login per person, email globally unique. Phone-number login comes later. | M1 auth | Assumed |
| A2 | 2026-12-04 | Hierarchy is Tenant → Facility (site/branch) → Chamber. Chambers have capacity in bags, optionally kg. | M1 | Assumed |
| A3 | 2026-12-04 | Self sign-up gets the Starter plan with a 30-day trial. Prices in ADR 0005 are hypotheses. | Subscriptions | Assumed |
| A4 | 2026-12-04 | Commodities are per tenant (Potato/Seed, Potato/Table, Kinnow…), with a typical bag weight. | M1, M2 | Assumed |
| A5 | 2026-12-04 | Stock is counted in **bags**; weight is recorded at intake (weighbridge) and estimated on partial withdrawals pro rata. | M2, M3 | **Ask** |
| A6 | 2026-12-04 | Each inward gate pass creates one **lot** for one customer + commodity, placed in one or more chambers. | M2 | **Ask** |
| A7 | 2026-12-04 | Rent basis must support **per bag per season** (common for potatoes in Punjab), per bag per month, and per bag per day. Default: per season. | M4 | **Ask** |
| A8 | 2026-12-04 | Bags withdrawn mid-season still owe the full seasonal rent (no pro rata refund). | M4 | **Ask** |
| A9 | 2026-12-04 | Owners' cash advances/loans to farmers against stored stock are recorded as customer ledger debits and can block an outward pass until cleared (configurable). | M3, M4 | **Ask** |
| A10 | 2026-12-04 | Selling stored bags to another party inside the store (ownership transfer, no physical movement) is needed but after Milestone 3. | Later | **Ask** |
