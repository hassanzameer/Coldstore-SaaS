# Decision log — business assumptions

Assumptions made to keep building. Each is easy to change; items marked **Ask** need Hassan's confirmation before
the milestone that depends on them.

| # | Date | Assumption | Affects | Status |
|---|------|-----------|---------|--------|
| A1 | 2026-12-04 | One login per person, email globally unique. Phone-number login comes later. | M1 auth | Assumed |
| A2 | 2026-12-04 | Hierarchy is Tenant → Facility (site/branch) → Chamber. Chambers have capacity in bags, optionally kg. | M1 | Assumed |
| A3 | 2026-12-04 | Self sign-up gets the Starter plan with a 30-day trial. Prices in ADR 0005 are hypotheses. | Subscriptions | Assumed |
| A4 | 2026-12-04 | Commodities are per tenant (Potato/Seed, Potato/Table, Kinnow…), with a typical bag weight. | M1, M2 | Assumed |
| A5 | 2026-12-04 | Stock is counted in **bags only**; weight is not tracked. | M2, M3 | **Confirmed** by Hassan 2026-12-04 |
| A6 | 2026-12-04 | An inward gate pass creates a lot (one customer + commodity) of any size. Outward gate passes can take anything from 1 bag to the whole lot. | M2, M3 | **Confirmed** by Hassan 2026-12-04 |
| A7 | 2026-12-04 | Rent is charged **per bag per season** (default). Per month / per day stay available as options for other segments. | M4 | **Confirmed** by Hassan 2026-12-04 |
| A8 | 2026-12-04 | Bags withdrawn mid-season still owe the full seasonal rent (no pro rata refund). | M4 | **Confirmed** by Hassan 2026-12-04 |
| A9 | 2026-12-04 | Owners lend cash advances to farmers against stored stock; these are customer ledger debits. An unpaid balance blocks an outward gate pass, with an Owner/Admin override that is recorded in the audit log. | M3, M4 | **Confirmed** by Hassan 2026-12-04 (override is our addition) |
| A10 | 2026-12-04 | Selling stored bags to another party inside the store (ownership transfer, no physical movement) is needed but after Milestone 3. | Later | **Ask** |
