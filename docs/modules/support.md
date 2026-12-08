# Support module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

**When something goes wrong with a delivery.** Buyers report a problem with a photo, and the team resolves it with a refund, a credit, or a rejection.

## Planned scope

- **Complaints** about an order line, with a photo and a reason: `POST /complaints`, `GET /complaints`; admin `GET|PUT /admin/complaints`.
- **Time limit:** complaints are accepted only within **24 hours of delivery** (`deadline_at`). Put this rule on the entity and pass `now` in.
- **Resolution:** `Refund`, `Credit` or `Rejected`. Refund and credit publish an event, and Money moves the money.
- The `CloseComplaintWindow` job (hourly) closes delivered orders older than 24 hours, so they can be settled.
- **Photos** are uploaded with pre-signed URLs (`POST /uploads/presign`).
- **Tables (schema `support`):** complaints.

## Depends on

- **Ordering** (the order line), **Identity** (the buyer), **Money** (refund or credit, via events).

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 3, 5 and 6.
