# 0009 — Billing engine and customer ledger

**Context.** Punjab cold stores charge rent per bag per season (confirmed A7), owe the full season even if bags
leave early (A8), and lend advances that must be repaid before stock leaves (A9). Hassan confirmed seasonal rent is
billed **when bags go out**. Other customers (dry warehouses, traders) pay per month or per day. Billing must be
safe to run twice and must never lose or double a rupee.

**Decision.**
- **Rates** (`storage_rates`): Rs per bag with a basis (per season, per 30 days, per day) and optional facility,
  commodity and season filters plus an effective date. The most specific active rate in effect on the lot's arrival
  date applies (season > commodity > facility, then latest date).
- **Seasonal rent timing** is a tenant setting (default: on outward) with a per-customer override. On outward,
  each outward pass line is billed bags × seasonal rate in the month it leaves. On inward, the whole lot is billed
  in its arrival month. A lot is never charged both ways.
- **Time-based rent** is by bag-days: a bag counts on the day it arrives and not on the day it leaves; a monthly
  rate is per 30 days. Billed only after the month ends. 500 bags × 30 days at Rs 2/day = Rs 30,000.
- **Billing run** (per month) is a pure calculation (`BillingCalculator`) over lots, movements and rates. Every
  charge has a stable key (e.g. `season:out:{pass}:{lot}:{chamber}`, `storage:{lot}:{yyyy-MM}`). A partial unique
  index on `invoice_lines(tenant_id, charge_key) WHERE NOT is_voided` makes a double charge impossible; a per-tenant
  advisory lock serialises runs. A repeat run only bills what is new, as a new invoice.
- **Corrections**: cancelled gate passes are not billed, or are credited back for exactly the amount charged.
  A wrong invoice is voided (ledger credit, charges freed) and billing is run again.
- **Customer ledger** (`ledger_entries`) is append-only (application guard + trigger). Invoices and advances are
  debits; payments and voids are credits. The balance is always Σ(debit − credit). Payments are applied
  balance-forward (oldest first), which is how stores keep farmer accounts; aging uses the same rule.
- **Dues block** now reads the ledger balance: anything above zero blocks an outward pass unless an Owner/Admin
  overrides (ADR 0008).
- Money is `numeric(14,2)`, rounded half away from zero per line.

**Consequences.** Rates can change at any time without touching issued invoices. Billing the current month
includes seasonal rent so far; storage by time waits for month end. A customer who pays at the gate before the
month is billed shows a temporary credit until the invoice lands.
