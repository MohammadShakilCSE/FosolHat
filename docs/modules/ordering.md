# Ordering module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

The heart of the business: **what each buyer gets each week.** Business buyers set a *standing order* that repeats weekly; households subscribe to a *farm box*. Each cycle turns these into orders that buyers can edit or skip until cut-off.

## Planned scope

- **Standing orders:** a template of products and quantities per organization. `GET|PUT /standing-order`.
- **Weekly orders:** generated as `Draft` when a cycle opens. `GET /orders/current`, `PATCH /orders/{id}/lines`, `POST /orders/{id}/skip`, `GET /orders`, `GET /orders/{id}`.
- **Farm box subscriptions** for households: `GET|PUT /subscriptions/me`, plus skip and pause.
- **Order state machine:** `Draft → Locked → Packed → OutForDelivery → Delivered → Closed (→ Invoiced)`, with `Skipped`, `Cancelled` and `OnHold` side paths. **Rules live on the `Order` entity**: no edits after cut-off, price snapshot at lock.
- **At lock** (`LockOrders` job, Tue 22:00): copy each line's unit price (it never changes afterwards), then publish an event so Money charges the wallet or checks credit.
- **Prepaid but unpaid:** the order is `OnHold` until Wed 08:00, then cancelled (`ReleaseHeldOrders` job).
- **Concurrency:** buyers editing at 21:59 and the lock job at 22:00 can collide. Add a row-version (`xmin`) concurrency token to `Order`.
- **Tables (schema `ordering`):** standing_orders, standing_order_lines, orders, order_lines, subscriptions.

## Depends on

- **Cycles** (which cycle, cut-off time), **Catalog** (product ids, prices), **Identity** (organization, current user), and **Money** (charging, via events (outbox, not built yet)).

The backend skill's templates (section 12) already contain an `Order` entity example with cut-off rules and tests.

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 4.3, 4.4 and 5.
