# Supply module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

**Where the food comes from.** Village hubs, the farmers they serve, how much each farmer is asked to grow and harvest each week, and what was actually harvested.

## Planned scope

- **Hubs and farmers:** hub agents register farmers. Farmers have no login and get SMS only. `POST|GET /field/farmers`.
- **Demand** (`BuildDemand` job, Wed 08:00): total ordered quantity per hub × product × grade, plus a suggested allocation per farmer.
- **Allocations:** a hub agent confirms how much each farmer supplies, at the agreed price. Each farmer then gets an SMS (`NotifyFarmers`). `GET /field/hub/allocations?cycleId=`.
- **Harvest logs:** weight, grade (`A`, `B`, `Reject`), photo and crate QR, logged by the agent on harvest day. `POST /field/harvest-logs`. **Append-only**: corrections are new rows, never edits. The id is created by the client (the future offline field app).
- **Shortfall or surplus** adjusts order lines (through events to Ordering and Fulfillment).
- **Tables (schema `supply`):** hubs, farmers, farmer_crops, allocations, harvest_logs.

## Depends on

- **Cycles**, **Catalog** (products), **Identity** (hub agents), **Notifications** (farmer SMS), and **Money** (accepted harvest becomes farmer payable, via events).

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 4.4, 5 and 6.
