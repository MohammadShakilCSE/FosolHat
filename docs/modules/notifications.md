# Notifications module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

**Sending messages** by SMS (farmers, OTP codes) and WhatsApp (business buyers), through one interface, with retries.

## Planned scope

- **One interface for all channels**, e.g. `INotificationSender`, with SMS and WhatsApp implementations behind it. The providers (SMS gateway, WhatsApp Business BSP) are swappable.
- **Outbox:** other modules don't send directly; they add a row to `notification_outbox` (channel, recipient, template, payload). The `SendNotifications` job (every minute) sends pending rows, retries failures and records the delivery status. This way a slow SMS provider never blocks an order.
- **Templates** with Bangla and English text.
- **In Development:** log messages instead of sending them, so nobody gets real SMS from a laptop.
- **Tables (schema `notifications`):** templates, notification_outbox.

## Used by

- **Identity** (OTP), **Ordering** (confirmations, cut-off reminders), **Supply** (farmer allocation SMS), **Fulfillment** (delivery updates).

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 1, 5 and 7.
