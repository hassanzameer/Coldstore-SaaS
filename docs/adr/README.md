# Architecture Decision Records

Short records of decisions that are expensive to reverse. Each states the context, the decision and its consequences.
Assumptions about business rules live in [../decision-log.md](../decision-log.md).

| # | Decision | Status |
|---|----------|--------|
| [0001](0001-modular-monolith.md) | Modular monolith with layered projects | Accepted |
| [0002](0002-technology-stack.md) | .NET 10, EF Core, PostgreSQL, React, Expo | Accepted |
| [0003](0003-multi-tenancy.md) | Shared database, `tenant_id` + EF filters + Postgres RLS | Accepted |
| [0004](0004-authentication.md) | ASP.NET Core Identity + JWT with tenant claim | Accepted |
| [0005](0005-subscription-plans.md) | Plan limits enforced in the service layer | Accepted |
| [0006](0006-offline-mobile-sync.md) | Mobile outbox with idempotency keys; conflicts go to the user | Accepted |
| [0007](0007-stock-ledger.md) | Stock as an append-only ledger of bag movements | Accepted |
| [0008](0008-outward-passes-and-reservations.md) | Outward passes with lot locks, reservations, dues block, cancel by reversal | Accepted |
| [0009](0009-billing-and-customer-ledger.md) | Rerun-safe billing by charge keys; append-only customer ledger | Accepted |
| [0010](0010-security-and-pilot-deployment.md) | Security hardening; Caddy + Compose pilot deployment with nightly backups | Accepted |
| [0011](0011-stock-operations-and-ownership-transfer.md) | Ownership transfer as its own document; chamber moves; counts; bounced-cheque recovery; session revocation | Accepted |
