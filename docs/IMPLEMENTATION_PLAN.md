# Implementation plan

Last updated: 2026-12-05. This plan covers getting from the current state
([CURRENT_STATE_AUDIT.md](CURRENT_STATE_AUDIT.md)) to a first pilot with one real cold store, and then
beyond it. Items marked **Hassan** need his approval, an account or a decision. Everything else is
engineering work that can proceed on its own.

## Done in this round (branch `claude/project-thread-ta9awq`)

| Phase | Work | Status |
|---|---|---|
| A. Current truth | Audit, requirement matrix, this plan, open decisions | Done |
| B. Critical corrections | Bounced-cheque recovery; ownership transfer; immediate session revocation; inward cancel guard; override audit everywhere | Done, tested |
| C. Operational completeness | Setup screens (staff, commodities, seasons, facilities, audit log, password); chamber moves; stock counts; printable slips | Done, tested, checked in a browser |
| D. Mobile readiness | Clear sync states, Sync screen with retry, sign-in on expired session, server number after sync | Done in code and unit tests; **not run on a real phone** |
| E. Security | Staff rules (owner protection, last owner, no self-demotion); audit log viewer | Done |
| F. Verification and docs | Full test suites; docs; ADR 0011; decision log | Done |

## Next: before the first pilot (in order)

1. **Hassan: answer D1** (rent at the gate under on-outward billing). If "collect at gate", add a rent-due
   line to the outward pass and treat it like dues (block, with override). About 1–2 days.
2. **Hassan: create an Expo account** (free tier is enough) so we can produce an Android preview APK with
   EAS. Then install it on a gate phone and run the gate phone field test (section 7 of `docs/deployment.md`):
   - airplane mode and entries;
   - an app restart;
   - reconnecting;
   - an expired session;
   - a duplicate resend.
3. **Hassan: provide a server** (or approve one) and the domain. Then:
   - deploy with `REGISTRATION_ENABLED=false`;
   - create the pilot store from the platform portal;
   - run a backup **and a restore drill** and record the result.
4. **Off-server backups**: pick a target (another VPS, or object storage — a paid service needs Hassan's
   approval), then schedule `rclone` after the nightly dump.
5. **Urdu review** with the pilot store's munshi (D9). Collect wording changes in one pass.
6. **Pilot data entry**: enter opening stock as inward passes dated on the real arrival day.

## After the pilot starts

| Item | Why | Needs |
|---|---|---|
| Mobile screens for in-store sales, trucks and cheque receipts | Gate and office staff often use phones | Engineering |
| SMS/WhatsApp reminders and pass receipts | Farmers expect a message | Paid provider + **Hassan** approval |
| Error monitoring (Sentry or self-hosted GlitchTip) | Know about failures before the store calls | Account + **Hassan** approval |
| General API rate limiting | Abuse protection beyond login | Engineering |
| Thermal-printer slip layout (58/80 mm) | Gates often use small printers | A test printer |
| 2FA for Owner/Admin | Money-moving roles | Engineering |
| Encrypt CNIC at rest | Data minimisation | Engineering; key management decision |
| Tax invoicing (PRA/FBR) | Only if a pilot store is registered | Tax adviser (D10) |
| iOS build | Only if a pilot store uses iPhones | Apple developer account (paid) |

## Change rules (from Hassan)

- Work on feature branches only, then open a PR and wait for CI. Hassan merges; we never push to `main` directly.
- No force-push, no rewriting history, and no deleting working features.
- No production deploy, secret change, paid service or store publication without Hassan's explicit approval.
- No demo data or demo credentials on production.
- Report only what was actually run and verified.
