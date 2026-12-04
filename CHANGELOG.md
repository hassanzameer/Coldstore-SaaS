# Changelog

All notable changes are documented here. Format: [Keep a Changelog](https://keepachangelog.com/en/1.1.0/);
versions follow SemVer, with `-rc.N` for release candidates.

## [Unreleased]

### Milestone 1 — foundation, tenants and facilities
- .NET 10 solution: `ColdStore.Domain`, `ColdStore.Infrastructure`, `ColdStore.Api`, unit and integration test projects.
- Core entities: Tenant, SubscriptionPlan, User/Role (ASP.NET Core Identity), Facility, Chamber, Commodity.
- Multi-tenancy: tenant from JWT claim, EF Core global query filters, cross-tenant write guard, Postgres row-level
  security on tenant tables.
- Auth: `POST /api/auth/login`, `POST /api/auth/register` (self sign-up, Starter trial), `GET /api/auth/me`;
  lockout and rate limiting.
- Endpoints: facilities and chambers (CRUD), commodities, users, `GET /api/plans`, `GET /api/subscription`.
- Subscription tier limits for facilities, chambers and users.
- Seed data: Starter/Pro plans, roles, super admin (dev), demo tenant with 2 facilities, 5 chambers, potato commodity
  and owner/manager/operator users.
- Web (React + TS): login, facilities and chambers page.
- Mobile (Expo): login with secure token storage, facilities dashboard, offline outbox module.
- Docker Compose stack (Postgres, API, web via nginx), GitHub Actions CI, ADRs and decision log.
