# Cycles module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

The **weekly rhythm** of the business. A *cycle schedule* (e.g. "Main: opens Sat 00:00, cut-off Tue 22:00, delivery Fri") produces one *cycle* per week. Orders, prices, harvests and deliveries all belong to a cycle.

## Planned scope

- **Schedules are data, not code:** `cycle_schedule` (open rule, cut-off rule, harvest day, delivery day). All times are in `Asia/Dhaka`.
- **Cycle state machine:** `Open → Locked → Allocated → Harvesting → InTransit → Delivered → Settled`. Put each transition in an entity method that checks the current state (see the Order example in the backend skill's templates, section 12).
- **Two cycles can be open at once** (Main and, later, Top-up).
- **Background job `OpenCycle`:** creates the cycle at the schedule's open time. It must be idempotent: running it twice must not create two cycles.
- **Endpoint:** `GET /cycles/current`; admin endpoints for schedules and the cycle dashboard.
- **Price lists** (one published per cycle and market) are planned with this module. Decide with the team whether they live here or in Catalog.

## Depends on

- Nothing for the basics. Other modules react to cycle events (cycle opened, cycle locked) through the outbox (not built yet).

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 4 and 7.
