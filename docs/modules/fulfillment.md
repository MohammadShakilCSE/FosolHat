# Fulfillment module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

**Getting the food to the buyer.** Packing at the hub, crates with QR labels, the truck run to Dhaka, and delivery with proof.

## Planned scope

- **Packing lists** per hub and buyer: `GET /field/packing-list`. Pack a crate by scanning its pre-printed QR sticker: `POST /field/crates/{qr}/pack`.
- **Shipments:** the Thursday-night truck run that carries crates.
- **Deliveries:** the driver's route for today (`GET /field/deliveries/today`) and completing a delivery (`POST /field/deliveries/{id}/complete`) with receiver name, signature, photo, GPS and the **accepted quantity per line**.
- **After delivery:** the delivered quantity sets the final amount. An event tells Money to refund the difference to the wallet.
- **Delivery slots:** B2B 6–10 am, homes 2–8 pm.
- **Tables (schema `fulfillment`):** shipments, crates, crate_items, deliveries.

## Depends on

- **Ordering** (what to pack), **Supply** (harvest logs as the source of crate items), **Identity** (drivers, agents), and **Money** (final amounts, via events).

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 4.4 and 5.
