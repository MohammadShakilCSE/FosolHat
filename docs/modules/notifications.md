# Notifications module

## What it does

**Sending SMS to buyers and farmers.**

- **Buyers** get an SMS automatically when the driver picks up their order ("on the way", with the driver's number), and when it is delivered (with what they pay).
- **Buyers** also get an SMS when ops credit or reject their complaint ([Support](support.md)).
- **Prepaid buyers** get an SMS when their order is put on hold at the cut-off: how much to add to the wallet, and by when ([Ordering](ordering.md)).
- **Buyers on credit** get an SMS when their weekly invoice is issued (amount and last day to pay), and once when it is overdue ([Money](money.md)).
- **Farmers** get an SMS with what to bring to the hub this week. Ops send it from the Allocations page ("SMS farmers").

Messages are not sent straight away. They go into an **outbox** table, and a background job sends them every minute. This way a slow or broken SMS gateway never blocks a delivery or an admin page, and a failed send is **retried** later.

### The SMS gateway

Which gateway sends the messages is chosen in the `Sms` section of `appsettings.json`. Login codes from Identity go through the same gateway.

| Setting | Default | Notes |
|---|---|---|
| `Provider` | `Log` | `Log`: nothing is sent; `LogSmsSender` writes each text to the log (laptops, test servers). `BulkSmsBd`: send through [BulkSMSBD](https://bulksmsbd.com/bulksms-api-bangladesh.php) |
| `BulkSmsBd:Url` | `https://bulksmsbd.net/api/smsapi` | The single-SMS endpoint |
| `BulkSmsBd:ApiKey` | empty | **Required with `BulkSmsBd`. Set the environment variable `Sms__BulkSmsBd__ApiKey`; never commit it** |
| `BulkSmsBd:SenderId` | empty | **Required with `BulkSmsBd`.** The sender ID BulkSMSBD approved for the account |
| `BulkSmsBd:TimeoutSeconds` | 15 | How long to wait for the gateway |

The API **refuses to start** when `Provider` is unknown, or is `BulkSmsBd` without an API key and sender ID.

**How `BulkSmsBdSender` sends** (`Infrastructure/Common/Sms/`):
- It sends a form POST with `api_key`, `senderid`, `number` (`8801…`, without the `+`), `message` and `type=text`. With a POST, the key stays out of URLs and their logs.
- Answer code `202` means accepted. BulkSMSBD's documentation doesn't show the answer's format, so both JSON (`{"response_code": 202, ...}`) and a plain `202` are understood.
- Any other code, an HTTP error, a timeout or an answer without a code throws `SmsGatewayException`. Known codes come with their meaning, e.g. `1007 (balance insufficient)` or `1032 (this server's IP address is not whitelisted)`. In the outbox this becomes the message's `LastError`, and the message is retried later.
- The phone number and the text are never logged.

**Before going live**, test with a real account:
1. Whitelist the server's IP address in the BulkSMSBD dashboard (error 1032 otherwise).
2. Send one login code to your own phone.

To use another gateway, write a class that implements `ISmsSender` next to `BulkSmsBdSender`, add a provider name to `SmsProviders`, and register it in `Infrastructure/DependencyInjection.cs`.

Login codes (OTP) don't go through the outbox. They are sent immediately by Identity (`IOtpSender`), because the user is waiting for them.

## Entities and rules

### Notification (`Domain/Notifications/Notification.cs`)

| Field | Meaning |
|---|---|
| `Template` | `DeliveryOnTheWay`, `DeliveryCompleted`, `FarmerAllocation`, `ComplaintResolved`, `OrderOnHold`, `InvoiceIssued`, `InvoiceOverdue` |
| `RecipientPhone` | The number it goes to, e.g. "+8801712345678" |
| `Text` | The message, at most 500 characters |
| `DedupeKey` | Unique per message, so the same message is never queued twice (see below) |
| `Status` | `Pending` → `Sent`, or `Failed` after 5 failed sends |
| `Attempts`, `LastError` | Failed sends so far and the gateway's last error |
| `NextAttemptAt` | When the job may try (again) |
| `CreatedAt`, `SentAt` | UTC |

Rules:

- A message needs a phone number (`notification.recipient_required`) and a text of 1–500 characters (`notification.invalid_text`).
- **Retries** (`MarkFailed`): after a failure the job waits 1 minute, then 5 minutes, 15 minutes and 1 hour. After the **5th failure** the message is `Failed` and the job stops trying.
- **Send again** (`Retry`): ops can restart a `Failed` message, which starts over with 5 attempts. Other statuses are refused (`notification.not_failed`).

### Texts (`Application/Notifications/Services/SmsTexts.cs`)

All texts are in **Bangla**: farmers and most buyers read Bangla, and one short language keeps each SMS cheap (a Bangla SMS part holds 70 characters). Numbers use ordinary digits.

| Template | Example |
|---|---|
| `DeliveryOnTheWay` | ফসল হাট: আপনার অর্ডার পথে আছে। ড্রাইভার: 01946201001 |
| `DeliveryCompleted` | ফসল হাট: আপনার অর্ডার পৌঁছেছে। মোট ৳930। ধন্যবাদ! |
| `FarmerAllocation` | ফসল হাট: এই সপ্তাহে Dhamrai hub-এ আনুন: আলু 50 কেজি, ডিম 10 ডজন। |
| `ComplaintResolved` (credited) | ফসল হাট: টমেটো নিয়ে আপনার অভিযোগে ৳60 ওয়ালেটে ফেরত দেওয়া হয়েছে। |
| `ComplaintResolved` (rejected) | ফসল হাট: টমেটো নিয়ে আপনার অভিযোগটি গ্রহণ করা যায়নি। কারণ ওয়েবসাইটে দেখুন। |
| `OrderOnHold` | ফসল হাট: আপনার অর্ডার অপেক্ষায় আছে। 11/12 10:00-এর মধ্যে ওয়ালেটে ৳300 যোগ করুন, নইলে বাতিল হবে। (date and time in Bangladesh time) |
| `InvoiceIssued` | ফসল হাট: আপনার সাপ্তাহিক ইনভয়েস ৳2350। 17/12-এর মধ্যে পরিশোধ করুন। |
| `InvoiceOverdue` | ফসল হাট: ৳2350-এর ইনভয়েসের সময় পার হয়েছে। অর্ডারে কিছু যোগ করার আগে পরিশোধ করুন। |

### The job (`NotificationJobService`, run by `NotificationJobsBackgroundService` every minute)

1. **Queue delivery messages.**
   - Reads the deliveries picked up in the **last 12 hours** through `IDeliveryLookup.ListPickedUpAsync`, which Fulfillment implements. Older ones are not worth a message any more.
   - A delivery on the way gets `DeliveryOnTheWay`; the driver's number is read through `IUserLookup`.
   - A delivered one gets `DeliveryCompleted`. If it was already delivered by the time the job saw it, "on the way" is skipped.
   - Keys: `delivery-on-the-way:{deliveryId}` and `delivery-completed:{deliveryId}`.
2. **Queue complaint messages.**
   - Reads complaints resolved in the last 12 hours through `IComplaintLookup`, which Support implements.
   - Sends the message to the organization's contact phone, read through `IOrganizationLookup`.
   - Key: `complaint-resolved:{complaintId}`.
3. **Queue order-on-hold messages.**
   - Reads orders put on hold in the last 12 hours and still on hold through `IOrderLookup.ListHeldSinceAsync`, which Ordering implements.
   - The amount is what is missing **now** (`AmountMissing`: the order + the buyer's undelivered orders − the wallet balance, worked out by Ordering). If it is already paid, no message is sent.
   - Sends it to the organization's contact phone. Key: `order-on-hold:{orderId}`.
4. **Queue invoice messages.**
   - Reads invoices issued in the last 12 hours that are still open with money due, and open invoices that became overdue in the last 7 days, through `IInvoiceLookup` (Money).
   - `InvoiceIssued` (key `invoice-issued:{invoiceId}`) and `InvoiceOverdue` (key `invoice-overdue:{invoiceId}`), to the organization's contact phone.
5. **Send due messages.**
   - Sends up to 50 `Pending` messages whose `NextAttemptAt` has passed, through `ISmsSender`.
   - It saves after **every** message, so if the app stops halfway, messages already sent are not sent twice.

### Farmer messages (`AdminNotificationService.SendFarmerAllocationsAsync`)

- One message per farmer with allocations in the cycle (optionally one hub), listing every product. The data is read through `IAllocationLookup`, which Supply implements.
- The key is `farmer-allocation:{cycleId}:{farmerId}:{fingerprint}`, where the fingerprint is the first 12 hex characters of the text's SHA-256. As a result:
  - pressing "SMS farmers" twice sends nothing new;
  - after an allocation changes, only the farmers whose text changed get a new message.

## API

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/notifications?status=&template=` | The newest 200 messages, optionally one status and/or template |
| POST | `/admin/notifications/{notificationId}/retry` | Sends a failed message again. Returns the message |
| POST | `/admin/notifications/farmer-allocations` | Body `{ cycleId, hubId? }`. Queues the farmers' messages. Returns `{ queued, alreadySent }` |

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `notification.not_found` | 404 | No message with this id |
| `notification.not_failed` | 409 | "Send again" on a message that isn't `Failed` |
| `cycle.not_found` | 404 | "SMS farmers" for a cycle that doesn't exist |
| *(validation)* | 400 | `cycleId` missing, or an unknown status or template in the filter |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

`notification.recipient_required` and `notification.invalid_text` protect the entity; the services always pass valid values.

## Database

Schema **`notifications`**. Migrations are in `FosolHat.Infrastructure/Notifications/Migrations/` (`InitialNotifications`), and the history table is `notifications.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `notifications.notification_outbox` | `id`, `template` (text), `recipient_phone`, `text`, `dedupe_key`, `status` (text), `attempts`, `last_error` (nullable), `next_attempt_at`, `created_at`, `sent_at` (nullable) | PK `id`; **unique** `dedupe_key`; index (`status`, `next_attempt_at`); index `created_at` |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Notifications/Notification.cs`, `NotificationStatus.cs`, `NotificationTemplate.cs` | The outbox message and its retry rules |
| `FosolHat.Application/Notifications/Dtos/NotificationDtos.cs` | Request and response shapes |
| `FosolHat.Application/Notifications/Interfaces/INotificationRepository.cs`, `INotificationsUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Notifications/Interfaces/ISmsSender.cs` | The SMS gateway, implemented in Infrastructure |
| `FosolHat.Application/Notifications/Services/SmsTexts.cs` | The text of every message |
| `FosolHat.Application/Notifications/Services/INotificationJobService.cs`, `NotificationJobService.cs` | Queues delivery messages and sends due messages |
| `FosolHat.Application/Notifications/Services/IAdminNotificationService.cs`, `AdminNotificationService.cs` | Ops: list, send again, SMS farmers |
| `FosolHat.Application/Common/IDeliveryLookup.cs`, `FosolHat.Infrastructure/Fulfillment/DeliveryLookup.cs` | How Notifications reads picked-up deliveries (implemented by Fulfillment) |
| `FosolHat.Application/Common/IAllocationLookup.cs`, `FosolHat.Infrastructure/Supply/AllocationLookup.cs` | How Notifications reads farmers' allocations (implemented by Supply) |
| `FosolHat.Application/Common/IComplaintLookup.cs` | How Notifications reads resolved complaints (implemented by Support) |
| `FosolHat.Application/Common/IOrderLookup.cs`, `IInvoiceLookup.cs` | How Notifications reads held orders (Ordering) and invoices (Money) |
| `FosolHat.Infrastructure/Notifications/NotificationsDbContext.cs` | EF Core context for schema `notifications`; also the unit of work |
| `FosolHat.Infrastructure/Notifications/NotificationRepository.cs`, `NotificationConfiguration.cs` | Queries and the table |
| `FosolHat.Infrastructure/Notifications/LogSmsSender.cs` | Writes messages to the log when `Sms:Provider` is `Log` |
| `FosolHat.Infrastructure/Common/Sms/SmsSettings.cs`, `BulkSmsBdSender.cs`, `SmsGatewayException.cs` | The `Sms` settings and the BulkSMSBD gateway (shared with Identity's login codes) |
| `FosolHat.Infrastructure/Notifications/NotificationJobsBackgroundService.cs` | Runs the job every minute |
| `FosolHat.Api/Controllers/Notifications/AdminNotificationsController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`. The DbContext, unit of work, repository, SMS sender and background service are in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests:
- `backend/tests/FosolHat.Domain.Tests/Notifications/NotificationTests.cs`
- `backend/tests/FosolHat.Application.Tests/Notifications/`: `NotificationJobServiceTests`, `AdminNotificationServiceTests`
- `backend/tests/FosolHat.Infrastructure.Tests/Common/BulkSmsBdSenderTests.cs`: the form sent to BulkSMSBD, JSON and plain answers, refusals, and login codes (`otp.sms_failed`)

Frontend (admin app, `apps/admin/src/`):

- `pages/notifications/NotificationsPage.tsx`: the outbox, filtered by status and kind, with "Send again" on failed messages.
- `pages/allocations/AllocationsPage.tsx`: the "SMS farmers" button. It sends to the hub chosen in the filter, or to every hub.

## What's next

- **Delivery reports** from the gateway (delivered to the phone or not), and a low-balance warning for ops.
- **WhatsApp** for business buyers, through the same outbox with a channel column.
- **More messages:** cut-off reminders, order confirmations, payment received, and "your hold ends in an hour".
- **Language preference** per user, for English messages.

More detail: [docs/architecture.md](../architecture.md), sections 1, 5 and 7.
