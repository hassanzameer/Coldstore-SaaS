# 0001 — Modular monolith with layered projects

**Context.** A small team must ship a reliable product to price-sensitive Pakistani businesses. Microservices would
multiply hosting cost, deployment work and failure modes without a scaling need: even a large tenant (a few cold
stores, tens of thousands of bags, a few hundred gate passes a day) is a tiny workload for one Postgres instance.

**Decision.** One deployable API and one database. The solution is split into projects to keep dependencies pointing
inwards:

- `ColdStore.Domain` — entities, enums, business rules and calculations (stock, billing, plan limits). No EF, no ASP.NET.
  Pure logic here is unit tested without a database.
- `ColdStore.Infrastructure` — EF Core `AppDbContext`, migrations, repositories, Identity, and the application services
  (`*Service`) that orchestrate use cases.
- `ColdStore.Api` — controllers, JWT issuing, error mapping, composition root.

Request flow is Controller → Service → Repository (`IRepository<T>` + `IUnitOfWork` over EF Core). Controllers hold no
logic; services own transactions and validation; repositories only expose tenant-filtered queries.

We deliberately did not add a separate `Application` project: services live in Infrastructure under `Services/`.
If the service layer grows large enough to want isolation from EF, it can be split out without changing the API.

**Consequences.** Simple to run (one container + Postgres), cheap to host, easy to debug. Module boundaries are by
folder/namespace rather than process, so discipline in code review matters.
