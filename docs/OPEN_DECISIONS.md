# Open decisions

Last updated: 2026-12-05. Each item is a money, stock, ownership or permission rule that only the owner
(Hassan) can settle. Until it is answered, the system follows the **current behaviour** column, and that
behaviour is recorded as "Assumed" in [decision-log.md](decision-log.md).

Routine engineering choices are not listed here; they are recorded in the ADRs.

| # | Question | Current behaviour (until answered) | Why it matters | Log |
|---|---|---|---|---|
| D1 | ~~Must season rent on bags going out be paid at the gate?~~ **Settled 2026-12-05**, see below. | | | A46 |
| D2 | Should any small balance be allowed at the gate (a tolerance, e.g. Rs 500)? | Any balance above Rs 0 blocks an outward pass; Owner/Admin may override with a reason. | Overrides for tiny balances will be common and noisy in the audit log. | A26 |
| D3 | What should a new cold store's default season dates be? | Calendar year (1 Jan–31 Dec). Admins can add or change seasons on **Setup → Seasons**. | Punjab potato storage runs roughly Feb/Mar–Nov; a wrong default puts lots in the wrong season. | A21 |
| D4 | Who may record an in-store sale (ownership transfer)? | Owner, Admin and Manager. Operators cannot. | A transfer moves ownership of stock; it is a supervisor action. | A41 |
| D5 | Should the seller's unpaid balance block an in-store sale, like an outward pass? | Yes, with the same Owner/Admin override and reason. | Consistent with A9: stock under advance is collateral. | A41 |
| D6 | Should the agreed sale price on an in-store sale post money to either account (e.g. credit seller, debit buyer)? | No. The price is recorded on the slip only; payment between buyer and seller goes through **Collections** if it passes through the store. | Posting it automatically would create balances the store may not be party to. | A41 |
| D7 | Should bags found missing or extra in a stock count change rent? | No. Counts adjust stock only; rent is computed from gate movements. | Missing bags may be the store's liability; extra bags may belong to someone. | A44 |
| D8 | When a lapsed trial or overdue subscription runs out, should the store be locked automatically? | No. The platform admin sees it flagged and suspends manually. | Automatic lock-out mid-season would stop a gate. | A33 |
| D9 | Who reviews the Urdu wording? | Unreviewed machine and developer wording, on web and mobile. | Gate staff rely on it; a wrong word on a money screen is costly. | A30, A36 |
| D10 | Is GST/PST registration or FBR/PRA e-invoicing needed for the pilot stores' rent invoices? | Invoices are plain (no tax lines, no FBR/PRA integration). | Depends on each store's registration status; needs a tax adviser. See "Compliance" in [CURRENT_STATE_AUDIT.md](CURRENT_STATE_AUDIT.md). | — |

## Recently settled

| Decision | Answer | Date |
|---|---|---|
| D1 / A46: is season rent collected at the gate when billed on outward? | **Yes, block until paid.** An outward pass (and each customer on a truck, and a sale where the seller pays the rent) is refused until the account covers the balance, the season rent on bags already out but not yet invoiced, and the season rent on these bags. Owner/Admin may override with a reason, as for dues. | 2026-12-05, Hassan |
| A47: when the store itself buys a customer's bags for cash, how does the price settle? | **Net against dues, pay the rest in cash.** The price is credited to the seller's account and clears the balance, unbilled season rent and the season rent on the sold bags first; only the remainder is paid out (and printed on the slip). The bags move to the store's own stock account, which is never billed and never blocked at the gate. Cancelling takes the price back; cash already paid out is then owed by the seller. | 2026-12-05, Hassan |
| A10: who pays season rent on bags sold inside the store? | The munshi chooses on each sale slip: the seller (billed on the sale day) or the buyer (billed when the bags go out). Default: buyer. | 2026-12-05 |
| A42: a bounced cheque whose shares were already paid out in cash | Never written off silently. The person voiding must choose who owes the cash back: the parties who received it, or the customer who gave the cheque. | 2026-12-05 (built under Hassan's instruction that a reversal must never create a wrong balance) |
