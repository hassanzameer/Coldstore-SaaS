# 0002 — Technology stack

| Concern | Choice | Why |
|---|---|---|
| API | ASP.NET Core on .NET 10 (LTS, supported to Nov 2028) | Requested; strong typing, fast, mature Identity, cheap Linux hosting. |
| ORM | EF Core 10 + Npgsql, snake_case naming | Migrations, global query filters for tenancy, LINQ. |
| Database | PostgreSQL 16 | Free, row-level security, `numeric` for money, JSONB for future audit payloads. Available managed on every cloud near Pakistan. |
| Web | React 19 + TypeScript + Vite, TanStack Query | Fast builds, small bundle, server-state caching. |
| Mobile | React Native via Expo (SDK 58), Expo Router | One codebase for Android and iOS, OTA updates, shares TypeScript types and habits with web. Android dominates in Pakistan, so Android is the primary test target. |
| Tests | xUnit (unit + integration against a real Postgres), Vitest + Testing Library, Jest (jest-expo) | Integration tests run against Postgres, not an in-memory fake, because tenancy relies on Postgres RLS. |
| CI | GitHub Actions | Builds/tests all three apps, checks migrations are in sync, builds Docker images. |

Money is stored as `numeric(…, 2)` and handled as `decimal` in C#. IDs are UUIDv7 (time-ordered, so index friendly,
and safe for mobile to generate offline).

**Why not Flutter?** Viable, but React Native lets the web and mobile teams share TypeScript, API types and
validation logic, which matters more for a small team than Flutter's rendering advantages.
