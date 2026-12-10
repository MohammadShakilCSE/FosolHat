# Money module

## What it does

**Every taka in and out.** Part 1 covers:

1. **Buyer wallets.** Each buyer organization has a wallet.
   - Buyers **pay online** into their wallet with **bKash** or **Nagad** from the website ("Add money").
   - Money paid another way is **recorded by ops** as a top-up: cash, bKash, Nagad or bank transfer.
   - When a delivery is **delivered**, a background job **charges** its delivered total. The buyer pays only for what they accepted at the door, so no refund step is needed.
   - A negative balance means the buyer owes us.
   - A **prepaid** buyer needs enough in the wallet at the cut-off, or their order goes **on hold** until they pay ([Ordering](ordering.md)).
   - Ops can **adjust** a wallet by hand, for example a goodwill credit or a correction, and must give a reason.
   - When ops **credit a complaint** ([Support](support.md)), a background job puts the credit into the wallet.
2. **Credit terms and weekly invoices.** A buyer is **prepaid** (the default) or ops put them **on credit** with a credit limit and payment days.
   - Every Monday a background job sends each credit buyer an **invoice for the week before**: the opening balance, every wallet movement of that week, and the amount due.
   - An invoice is **paid** as soon as enough money comes into the wallet after the week ended.
   - The buyer gets an **SMS** when an invoice with money due is issued, a **reminder the day before it is due** if it is still unpaid, and once when it becomes overdue ([Notifications](notifications.md)). Each invoice can be **printed or saved as PDF** from the website, and by ops from the admin app.
   - The **aged-debt report** shows ops every buyer who owes money and how long ago it was charged.
   - While an invoice is **overdue**, or when an order would take them over their **credit limit**, a credit buyer can't add to their order ([Ordering](ordering.md)).
3. **Farmer payouts.** For each cycle, ops build a **payout batch** from the harvests the hub agents weighed. They download a **bKash bulk-payment CSV**, send the money, then **mark the batch paid**.
4. **Reports.** Per cycle: what buyers ordered and accepted (sales), what farmers earned for the weighed harvest (farmer purchases), and the gross margin, in total and per product, downloadable as CSV.

Everything is written to a **double-entry ledger**:
- Every money movement is a **journal** with two **ledger entries** that add up to 0.
- A balance is the **sum of entries** and is never stored as a number.
- Rows are only ever added. A mistake is fixed with a new adjustment, never by editing a row.

## Entities and rules

### Journal and LedgerEntry (`Domain/Money/Journal.cs`, `LedgerEntry.cs`)

| Field | Meaning |
|---|---|
| `Type` | `TopUp`, `DeliveryCharge`, `FarmerPayout`, `Adjustment`, `ComplaintCredit` |
| `ReferenceId` | What it is about: the delivery for a charge, the payout for a farmer payout, the complaint for a complaint credit, otherwise null |
| `Description` | Shown in the wallet history, e.g. "bKash · TX8F3K2L", "Delivery on 9 Dec 2026", or the adjustment reason |
| `CreatedByUserId` | The ops user who recorded it; null for the background job |
| `Entries` | Two `LedgerEntry` rows: `Account`, `OwnerId` (the organization or farmer, or null), `Amount` (negative = out, positive = in) |

The accounts (`LedgerAccount`) and the movements each journal type makes:

| Journal | From (−) | To (+) |
|---|---|---|
| `TopUp` | `PaymentsReceived` | `BuyerWallet` (organization) |
| `DeliveryCharge` | `BuyerWallet` (organization) | `Sales` |
| `FarmerPayout` | `PaymentsSent` | `FarmerPurchases` (farmer) |
| `Adjustment` (positive) | `Adjustments` | `BuyerWallet` (organization) |
| `Adjustment` (negative) | `BuyerWallet` (organization) | `Adjustments` |
| `ComplaintCredit` | `Refunds` | `BuyerWallet` (organization) |

A wallet balance is the sum of the `BuyerWallet` entries with that organization as owner. Over the whole ledger, all entries add up to 0.

Rules:

- **Amounts** must be above 0, at most 10,000,000 and have at most 2 decimals (`money.invalid_amount`). An adjustment can be negative but not 0, and needs a reason of 2–200 characters (`money.reason_required`).
- Journals are created only through the static methods `Journal.TopUp`, `DeliveryCharge`, `FarmerPayout`, `Adjustment` and `ComplaintCredit`, so every journal balances.
- **One journal per thing.** `(type, reference_id)` is unique, so a delivery can't be charged twice and a payout can't be paid twice, even if the job runs twice at once.

### Delivery charges (`MoneyJobService.ChargeDeliveredOrdersAsync`)

- `MoneyJobsBackgroundService` runs the job **every minute**.
- It reads the deliveries delivered in the **last 30 days** through `IDeliveryLookup`, which Fulfillment implements.
- It charges each one that has no `DeliveryCharge` journal yet. Deliveries with a delivered total of 0 are skipped.
- The description is "Delivery on d MMM yyyy", using the delivery date in Bangladesh time.

### Complaint credits (`MoneyJobService.CreditComplaintsAsync`)

- The same background job, every minute.
- It reads complaints resolved in the **last 30 days** through `IComplaintLookup`, which Support implements.
- It books each **credited** complaint that has no `ComplaintCredit` journal yet, with the description "Complaint credit: {product}".

### Online top-ups (`Domain/Money/OnlineTopUp.cs`)

A buyer pays into their wallet with bKash or Nagad. Each attempt is an `OnlineTopUp` row:

| Field | Meaning |
|---|---|
| `OrganizationId`, `RequestedByUserId` | Whose wallet, and which buyer user started it |
| `Provider` | `Bkash` or `Nagad` |
| `Amount` | 10 to 50,000 taka, at most 2 decimals (`top_up.invalid_amount`) |
| `Status` | `Pending` → `Completed`, `Cancelled` or `Failed`. Only `Pending` can change (`top_up.already_finished`) |
| `ProviderPaymentId` | The provider's id (bKash `paymentID`, Nagad `paymentReferenceId`), set once the provider accepted the start |
| `TransactionId` | The provider's transaction id once paid (bKash `trxID`, Nagad `issuerPaymentRefNo`) |
| `FailureReason` | For ops, e.g. "Expired: not finished within 2 hours." |

**How a payment goes:**

```
Website "Pay with bKash"   POST /wallet/top-ups {provider, amount, language}
   → API saves a Pending top-up, then asks the provider to start      (IPaymentGateway.StartAsync)
   ← { topUpId, redirectUrl }; the browser goes to bKash's or Nagad's page
Buyer pays (or cancels)
   → the provider sends the browser to {WebsiteUrl}[/bn]/wallet/top-up?id={topUpId}&status=...
Website return page       POST /wallet/top-ups/{id}/confirm {returnedStatus}
   → API asks the provider what happened                             (IPaymentGateway.CheckAsync)
   → Paid: top-up Completed + a TopUp journal, saved together; the page says "৳500 added to your wallet"
```

Rules:
- **The browser is never trusted.** The `status` in the return address is only a hint. The API always asks the provider server to server.
  - bKash: the money is only taken when we **execute** the payment.
  - Nagad: the **verify** call decides.
- **Booked once.** The journal's reference is the top-up (`Journal.OnlineTopUp`, type `TopUp`), and (`type`, `reference_id`) is unique. Calling confirm again just returns the finished top-up without asking the provider. The `xmin` row version stops the return page and the job from both booking it at the same moment (the loser gets `request.conflict`).
- **Amount check.** If the provider reports a different amount than the top-up's, nothing is booked: the top-up is marked `Failed` ("Amount mismatch … check it by hand") and an error is logged.
- **The buyer never came back** (closed the browser, lost the connection): `OnlineTopUpJobService`, run every minute by `MoneyJobsBackgroundService`, asks the provider about every top-up that has been pending for more than **5 minutes**. Paid ones are booked. Ones still pending after **2 hours** are marked `Failed` ("Expired").
- **Provider down:**
  - When starting: the top-up is marked `Failed`, and the buyer gets `top_up.provider_unavailable` (503).
  - When confirming: the top-up stays `Pending` and the job finishes it later. The page says "We're checking your payment".

### Payment providers (`Infrastructure/Money/Payments/`)

Each provider implements `IPaymentGateway` (`Application/Money/Interfaces`). Only providers that aren't `Off` are registered, so `GET /wallet/top-ups/options` (and the website's buttons) show only those.

| Provider | Class | How it works |
|---|---|---|
| bKash | `BkashGateway` | [Tokenized checkout](https://developer.bka.sh). `token/grant` (token kept for its hour in `BkashTokenStore`) → `create` (returns `bkashURL`) → after the buyer approves: `execute`. If execute isn't `Completed`, `payment/status` says where it is. `cancel`/`failure` in the return address: nothing is executed, so no money moves |
| Nagad | `NagadGateway` | `check-out/initialize` and `check-out/complete`: the data is RSA-encrypted with Nagad's public key and signed (SHA-256) with our private key. Nagad's answer is decrypted with our private key, and its signature is checked against Nagad's key. Then `verify/payment/{paymentRefId}`. Nagad's order id is the first 20 characters of our top-up id |
| either | `FakePaymentGateway` | **Development** (`Fake` mode): sends the buyer straight back with `status=success`, and the payment counts as paid. No money moves. Change it to `status=cancel` in the address bar to try a cancel |

Settings: section `Payments` in `appsettings.json`.

| Setting | Default | Notes |
|---|---|---|
| `WebsiteUrl` | `http://localhost:3000` | Where providers send the buyer back (`/wallet/top-up`, or `/bn/wallet/top-up`) |
| `Bkash:Mode`, `Nagad:Mode` | `Off` (`Fake` in Development) | `Off`, `Fake` or `Live`. An unknown value stops the API at startup |
| `Bkash:BaseUrl` | the sandbox | Production: `https://tokenized.pay.bka.sh/v1.2.0-beta` |
| `Bkash:AppKey`, `AppSecret`, `Username`, `Password` | empty | **Required in `Live`. Set them as environment variables (`Payments__Bkash__AppSecret`, …); never commit them** |
| `Nagad:BaseUrl` | the sandbox | Production: the address Nagad gives you |
| `Nagad:MerchantId`, `MerchantPrivateKey`, `NagadPublicKey` | empty | **Required in `Live`.** Keys as PEM or bare base64. `MerchantNumber` is optional |
| `Nagad:ServerIp` | `127.0.0.1` | This server's public IPv4, sent in `X-KM-IP-V4` |

**Before going live** (neither provider has been called for real yet; the gateways are tested against fake answers):
1. Get sandbox accounts from bKash and Nagad and set `Mode` to `Live` with the sandbox `BaseUrl`.
2. Pay, cancel, and close the browser halfway, with each provider.
3. Check the transaction ids in their merchant portals.
4. Switch to the production addresses and keys.

To add a provider (e.g. Rocket or SSLCommerz):
1. Add it to `PaymentProvider`.
2. Write a class that implements `IPaymentGateway`.
3. Give it a `Mode` in `PaymentGatewaySettings` and register it in `Infrastructure/DependencyInjection.cs`.
4. Add its button text and colour on the website.

### CreditTerms (`Domain/Money/CreditTerms.cs`)

How one buyer organization pays. A buyer without a row is **prepaid**.

| Field | Meaning |
|---|---|
| `OrganizationId` | The buyer (unique: one row per buyer) |
| `Terms` | `Prepaid` or `Credit` |
| `CreditLimit` | How much they may owe. Credit: more than 0, at most 1,000,000, 2 decimals (`credit_terms.invalid_limit`). Prepaid: 0 |
| `PaymentDays` | Days to pay an invoice. Credit: 1 to 60 (`credit_terms.invalid_payment_days`). Prepaid: 0 |
| `UpdatedByUserId`, `UpdatedAt` | Who changed it last, and when |

**Available credit** = limit − what they owe now (never below 0). It is shown in the wallet (`terms.availableCredit`; null for prepaid). Other modules read it through `IBuyerCreditLookup` (`Application/Common`), implemented in `Infrastructure/Money/BuyerCreditLookup.cs`.

### Invoice and InvoiceLine (`Domain/Money/Invoice.cs`, `InvoiceLine.cs`)

A weekly **statement** for a credit buyer: Monday to Sunday, Bangladesh time.

| Field | Meaning |
|---|---|
| `Number` | `INV-<Monday yyyyMMdd>-<last 6 characters of the organization id>`, e.g. `INV-20261130-57CAE8` (unique) |
| `OrganizationId`, `PeriodStart`, `PeriodEnd` | Whose, and which week. `PeriodStart` must be a Monday (`invoice.period_not_a_week`); one invoice per buyer per week (unique) |
| `OpeningBalance` | The wallet balance at the start of the week |
| `Lines` | One per wallet movement in the week: `JournalId`, `Date`, `Type`, `Description`, `Amount` (negative = charged) |
| `Charges`, `PaymentsAndCredits` | The negative lines (as a positive number) and the positive lines, stored so lists don't need the lines |
| `ClosingBalance` | Opening balance + all lines |
| `AmountDue` | What they owe at the end of the week: −closing balance, or 0 |
| `IssuedAt`, `DueDate` | When it was issued; due = the issue day + the buyer's payment days |
| `Status`, `PaidAt` | `Open` → `Paid`. An invoice with nothing due is `Paid` straight away |

Rules (`InvoiceJobService`, run every minute by the background job, and by "Issue now" in the admin app):
- **Issuing:** for every credit buyer, an invoice for last week, unless it already exists. A week with no movements and nothing owed gets no invoice. The unique index stops a second invoice if two runs overlap.
- **Statement style:** the amount due includes whatever was still unpaid from earlier weeks (it is in the opening balance), so the newest invoice always says what the buyer owes in total.
- **Paid:** an open invoice becomes `Paid` when the money paid into the wallet since its week ended (top-ups, credits, positive adjustments) reaches its amount due.
- **Overdue:** open and today (Bangladesh) is after the due date. Computed, not stored.

### Aged debt (`Application/Money/Services/AgedDebtService.cs`, `DebtAging.cs`)

Who owes money, and for how long. Computed on request, nothing stored.

- **Who:** every buyer whose wallet balance is below zero, prepaid or on credit (a prepaid buyer can owe after a delivery is charged). Largest debt first.
- **How old:** payments pay off the **oldest charges first**, so what is still owed is made of the newest charges. `DebtAging.Age` walks the buyer's charges (delivery charges and negative adjustments) from the newest back until the debt is covered, and puts each part in a group by how many days ago it was charged (Bangladesh date): **0–7**, **8–30**, **31–60**, **over 60** days. Debt older than the last 500 wallet movements counts as over 60 days.
- **Why not add up open invoices:** each invoice is a statement that already includes earlier unpaid weeks, so adding them would count the same debt more than once.
- Each row also shows the terms and credit limit, the number of open invoices, the oldest one's due date and whether one is overdue.

### Cycle report (`Application/Money/Services/CycleReportService.cs`)

One cycle in money, computed on request (nothing stored). Money reads the other areas only through their lookups in `Application/Common`:

| Figure | Where it comes from |
|---|---|
| **Ordered** per product | `IOrderLookup.GetDemandAsync` (Ordering): draft, on hold and locked orders |
| **Delivered** and **sales** per product | `IDeliveryLookup.ListDeliveredForCycleAsync` (Fulfillment): accepted quantity × price, rounded per line like the charged delivered total |
| **Sales charged** | The ledger: which of those deliveries already have a `DeliveryCharge` journal (the Sales account) |
| **Bought**, **rejected** and **farmer purchases** per product | `IFarmerEarningsLookup.ListPurchasesByProductAsync` (Supply): grade A and B weighed (corrections count once), what farmers earned (grade A with premium, grade B; rejects earn nothing) |
| **Payout status** and **paid out** | The cycle's payout batch: none, `Draft`, or `Paid` with its total |

**Gross margin** = sales − farmer purchases (and as a % of sales). It leaves out delivery, packing and other costs. Farmer purchases use what farmers *earned*, so a weighing logged or corrected after the payout batch was built makes it differ from what was paid out; the admin page points this out.

### PayoutBatch and Payout (`Domain/Money/PayoutBatch.cs`, `Payout.cs`)

| Field | Meaning |
|---|---|
| `CycleId` | The cycle (week). **One batch per cycle** (unique) |
| `Status` | `Draft` → `Paid` |
| `Payouts` | One per farmer: `FarmerId`, and the `FarmerName`, `PhoneNumber`, `BkashNumber` (null = cash at the hub), `HubName` and `Amount` **copied in** when the batch is built |
| `CreatedByUserId`, `CreatedAt`, `PaidByUserId`, `PaidAt` | Who and when |

Computed: `Total` (Σ amounts).

Rules:

- **Building** (`PayoutService.CreateAsync`):
  - Earnings come from Supply through `IFarmerEarningsLookup`: grade A with its premium, grade B, nothing for rejects, and a corrected weighing counts only once.
  - Farmers who earned 0 are left out. If nobody earned anything, the batch is refused (`payout_batch.nothing_to_pay`).
  - A cycle that already has a batch is refused (`payout_batch.already_exists`).
- **A draft doesn't touch the ledger.** It can be deleted and built again, for example after a harvest correction.
- **Mark paid** (`PayoutBatch.MarkPaid`) writes one `FarmerPayout` journal per farmer, all in the same save. After that the batch can't be deleted or paid again (`payout_batch.already_paid`).
- **bKash CSV** (`BuildBkashCsvAsync`):
  - Columns `Wallet,Amount,Reference`, with the wallet number in local form (`01…`) and the reference "FosolHat" plus the first 8 characters of the payout id.
  - Farmers without a bKash number are left out of the file; they are paid in cash at the hub.
- The batch has an `xmin` row version, so two people marking it paid at once can't both succeed (`request.conflict`).

## API

### Buyer (`[Authorize(Roles = Buyer)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/wallet` | The caller's organization wallet: `balance` and the latest 100 `entries`, newest first |
| GET | `/wallet/top-ups/options` | `{ providers: ["Bkash", "Nagad"], minAmount, maxAmount }`: the switched-on providers |
| POST | `/wallet/top-ups` | Body `{ provider, amount, language: "en" \| "bn" }`. Creates a pending top-up. Returns `{ topUpId, redirectUrl }` |
| POST | `/wallet/top-ups/{topUpId}/confirm` | Body `{ returnedStatus? }`. Asks the provider and returns the top-up (`status`, `transactionId`). Safe to repeat |
| GET | `/invoices` | The caller's organization invoices, newest first (at most 52), with their lines |
| GET | `/invoices/{invoiceId}` | One of them with its lines and the buyer's name, address and phone (`InvoiceDocumentDto`), for the printable invoice. Another buyer's invoice: 404 `invoice.not_found` |

`/wallet` also returns `terms`: `{ terms, creditLimit, paymentDays, availableCredit, hasOverdueInvoice }`.

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/wallets` | Every wallet with movements: `{ organizationId, organizationName, area, balance }`, lowest balance first |
| GET | `/admin/wallets/{organizationId}` | One wallet with its latest 100 entries (an empty wallet for a buyer without movements) |
| POST | `/admin/wallets/{organizationId}/top-ups` | Body `{ amount, method: Cash \| Bkash \| Nagad \| BankTransfer, reference? }`. Returns the wallet |
| GET | `/admin/online-top-ups?status=` | The latest 200 online top-ups, newest first: the top-up, `organizationName`, `providerPaymentId`, `failureReason` |
| POST | `/admin/wallets/{organizationId}/adjustments` | Body `{ amount (±), reason }`. Returns the wallet |
| PUT | `/admin/wallets/{organizationId}/terms` | Body `{ terms: Prepaid \| Credit, creditLimit, paymentDays }` (limit and days are ignored for prepaid). Returns the terms |
| GET | `/admin/invoices?status=&overdueOnly=` | The latest 500 invoices, newest first, without lines: `{ invoice, organizationName }` |
| GET | `/admin/invoices/{invoiceId}` | One invoice with its lines and the buyer's name, phone, address and area (`AdminInvoiceDetailDto`), for the drawer and the printable invoice |
| GET | `/admin/reports/cycles/{cycleId}` | The cycle report: `{ cycleId, cycleName, openDate, summary: { deliveriesDelivered, sales, salesCharged, farmerPurchases, payoutStatus, farmerPayoutsPaid, grossMargin, grossMarginPercent }, products: [{ nameEn, nameBn, unit, orderedQuantity, deliveredQuantity, sales, boughtQuantity, rejectedQuantity, farmerPurchases, grossMargin }] }`, products by sales. 404 `cycle.not_found` |
| GET | `/admin/aged-debt` | The aged-debt report: `{ asOf, buyers: [{ organizationName, contactPhone, terms, creditLimit, amounts: { days0To7, days8To30, days31To60, over60Days, total }, openInvoices, oldestDueDate, isOverdue }], totals }` |
| POST | `/admin/invoices/issue` | Issues last week's invoices now (normally done by the job) and marks paid ones. Returns `{ issued, periodStart }` |
| GET | `/admin/payout-batches` | All batches, newest first, with their payouts |
| GET | `/admin/payout-batches/{batchId}` | One batch |
| POST | `/admin/payout-batches` | Body `{ cycleId }`. Builds a draft batch. 201 |
| DELETE | `/admin/payout-batches/{batchId}` | Deletes a draft. 204 |
| POST | `/admin/payout-batches/{batchId}/mark-paid` | Marks it paid and writes the ledger. Returns the batch |
| GET | `/admin/payout-batches/{batchId}/bkash.csv` | The bKash bulk-payment file (`text/csv`) |

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `wallet.no_organization` | 404 | `/wallet` for a buyer who hasn't set up a business or household |
| `organization.not_found` | 404 | Reading, topping up or adjusting the wallet of an organization that doesn't exist |
| `money.invalid_amount` | 409 | 0 or less (top-up), 0 (adjustment), above 10,000,000, or more than 2 decimals |
| `money.reason_required` | 409 | Adjustment reason missing, or not 2–200 characters |
| `top_up.invalid_amount` | 409 | Online top-up below 10 or above 50,000 taka, or more than 2 decimals |
| `top_up.provider_off` | 400 | That provider is switched off (`Mode` is `Off`) |
| `top_up.provider_unavailable` | 503 | The provider refused or isn't answering (start: the top-up is marked failed; confirm: it stays pending for the job) |
| `top_up.not_found` | 404 | Confirming a top-up that doesn't exist or belongs to another organization |
| `credit_terms.invalid_limit` | 409 | Credit with a limit of 0 or less, above 1,000,000, or more than 2 decimals |
| `credit_terms.invalid_payment_days` | 409 | Credit with payment days outside 1–60 |
| `invoice.not_found` | 404 | No invoice with this id |
| `cycle.not_found` | 404 | Building a batch for a cycle that doesn't exist |
| `payout_batch.not_found` | 404 | No batch with this id |
| `payout_batch.already_exists` | 409 | The cycle already has a batch |
| `payout_batch.nothing_to_pay` | 409 | No farmer earned anything in the cycle |
| `payout_batch.already_paid` | 409 | Deleting or paying a batch that is already paid |
| `request.conflict` | 409 | Someone else changed the batch at the same moment |
| *(validation)* | 400 | A field missing, too long, or an unknown method |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`money`**. Migrations are in `FosolHat.Infrastructure/Money/Migrations/` (`InitialMoney`, `AddOnlineTopUps`, `AddCreditTermsAndInvoices`), and the history table is `money.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `money.journals` | `id`, `type` (text), `reference_id` (nullable), `description`, `created_by_user_id` (nullable), `created_at` | PK `id`; **unique** (`type`, `reference_id`); index `created_at` |
| `money.ledger_entries` | `id`, `journal_id`, `account` (text), `owner_id` (nullable), `amount` (12,2) | PK `id`; FK `journal_id → journals.id` (restrict); index (`account`, `owner_id`) |
| `money.payout_batches` | `id`, `cycle_id`, `status` (text), `created_by_user_id`, `created_at`, `paid_by_user_id`, `paid_at` (nullable), `xmin` (row version) | PK `id`; **unique** `cycle_id` |
| `money.online_top_ups` | `id`, `organization_id`, `requested_by_user_id`, `provider` (text), `amount` (12,2), `status` (text), `provider_payment_id`, `transaction_id`, `failure_reason` (nullable), `created_at`, `finished_at` (nullable), `xmin` (row version) | PK `id`; index (`status`, `created_at`) |
| `money.credit_terms` | `id`, `organization_id`, `terms` (text), `credit_limit` (12,2), `payment_days`, `updated_by_user_id`, `updated_at`, `xmin` (row version) | PK `id`; **unique** `organization_id` |
| `money.invoices` | `id`, `number`, `organization_id`, `period_start`, `period_end`, `opening_balance`, `charges`, `payments_and_credits`, `closing_balance`, `amount_due` (all 12,2), `issued_at`, `due_date`, `status` (text), `paid_at` (nullable), `xmin` (row version) | PK `id`; **unique** `number`; **unique** (`organization_id`, `period_start`); index `status` |
| `money.invoice_lines` | `id`, `invoice_id`, `journal_id`, `date`, `type` (text), `description` (max 250), `amount` (12,2) | PK `id`; FK `invoice_id → invoices.id` (cascade) |
| `money.payouts` | `id`, `payout_batch_id`, `farmer_id`, `farmer_name`, `phone_number`, `bkash_number` (nullable), `hub_name`, `amount` (12,2) | PK `id`; FK `payout_batch_id → payout_batches.id` (cascade) |

There are no foreign keys to other schemas.

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Money/Journal.cs`, `LedgerEntry.cs`, `LedgerAccount.cs`, `JournalType.cs`, `TopUpMethod.cs` | The ledger and its rules |
| `FosolHat.Domain/Money/OnlineTopUp.cs`, `OnlineTopUpStatus.cs`, `PaymentProvider.cs` | Online top-ups |
| `FosolHat.Domain/Money/CreditTerms.cs`, `PaymentTerms.cs`, `Invoice.cs`, `InvoiceLine.cs`, `InvoiceStatus.cs` | Credit terms and invoices |
| `FosolHat.Domain/Money/PayoutBatch.cs`, `Payout.cs`, `PayoutBatchStatus.cs`, `PayoutFarmer.cs` | Farmer payouts |
| `FosolHat.Application/Money/Dtos/WalletDtos.cs`, `PayoutDtos.cs`, `OnlineTopUpDtos.cs`, `CreditDtos.cs`, `AgedDebtDtos.cs`, `ReportDtos.cs` | Request and response shapes |
| `FosolHat.Application/Money/Interfaces/ILedgerRepository.cs`, `IPayoutBatchRepository.cs`, `IOnlineTopUpRepository.cs`, `ICreditTermsRepository.cs`, `IInvoiceRepository.cs`, `IMoneyUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Money/Interfaces/IPaymentGateway.cs` | One payment provider: start a payment, check what happened |
| `FosolHat.Application/Money/OnlinePaymentSettings.cs` | `Payments:WebsiteUrl` |
| `FosolHat.Application/Money/Services/IOnlineTopUpService.cs`, `OnlineTopUpService.cs` | The buyer: options, start, confirm |
| `FosolHat.Application/Money/Services/OnlineTopUpChecker.cs` | Asks the provider and books a paid top-up (shared by confirm and the job) |
| `FosolHat.Application/Money/Services/IOnlineTopUpJobService.cs`, `OnlineTopUpJobService.cs` | The job: pending top-ups, expiry |
| `FosolHat.Application/Money/Services/IAdminOnlineTopUpService.cs`, `AdminOnlineTopUpService.cs` | Ops: the list |
| `FosolHat.Application/Money/Services/IWalletService.cs`, `WalletService.cs` | The buyer's own wallet |
| `FosolHat.Application/Money/Services/IAdminWalletService.cs`, `AdminWalletService.cs`, `WalletDtoBuilder.cs` | Ops: wallets, top-ups, adjustments |
| `FosolHat.Application/Money/Services/IAdminCreditTermsService.cs`, `AdminCreditTermsService.cs` | Ops: set a buyer's credit terms |
| `FosolHat.Application/Money/Services/IInvoiceJobService.cs`, `InvoiceJobService.cs` | Issue last week's invoices, mark paid ones |
| `FosolHat.Application/Money/Services/IAgedDebtService.cs`, `AgedDebtService.cs`, `DebtAging.cs` | The aged-debt report and its age groups |
| `FosolHat.Application/Money/Services/ICycleReportService.cs`, `CycleReportService.cs` | The cycle report: sales, farmer purchases, margin |
| `FosolHat.Application/Money/Services/IInvoiceService.cs`, `InvoiceService.cs`, `IAdminInvoiceService.cs`, `AdminInvoiceService.cs` | The buyer's invoices; ops: list, detail, issue now |
| `FosolHat.Application/Money/Services/IPayoutService.cs`, `PayoutService.cs` | Ops: payout batches and the bKash file |
| `FosolHat.Application/Money/Services/IMoneyJobService.cs`, `MoneyJobService.cs` | The job that charges delivered orders |
| `FosolHat.Application/Common/IDeliveryLookup.cs`, `FosolHat.Infrastructure/Fulfillment/DeliveryLookup.cs` | How Money reads delivered orders (implemented by Fulfillment) |
| `FosolHat.Application/Common/IFarmerEarningsLookup.cs`, `FosolHat.Infrastructure/Supply/FarmerEarningsLookup.cs` | How Money reads farmer earnings (implemented by Supply) |
| `FosolHat.Application/Common/IComplaintLookup.cs`, `FosolHat.Infrastructure/Support/ComplaintLookup.cs` | How Money reads credited complaints (implemented by Support) |
| `FosolHat.Application/Common/IBuyerCreditLookup.cs`, `FosolHat.Infrastructure/Money/BuyerCreditLookup.cs` | How Ordering reads a buyer's credit (implemented here) |
| `FosolHat.Application/Common/IInvoiceLookup.cs`, `FosolHat.Infrastructure/Money/InvoiceLookup.cs` | How Notifications reads issued and overdue invoices (implemented here) |
| `FosolHat.Application/Common/IWalletLookup.cs`, `FosolHat.Infrastructure/Money/WalletLookup.cs` | How Notifications reads payments into wallets, with the balance ("payment received" SMS) |
| `FosolHat.Application/Common/IOrganizationLookup.cs`, `ICycleLookup.cs` | Buyer names and cycle names |
| `FosolHat.Infrastructure/Money/MoneyDbContext.cs` | EF Core context for schema `money`; also the unit of work |
| `FosolHat.Infrastructure/Money/LedgerRepository.cs`, `PayoutBatchRepository.cs`, `*Configuration.cs` | Queries and tables |
| `FosolHat.Infrastructure/Money/OnlineTopUpRepository.cs`, `OnlineTopUpConfiguration.cs` | Online top-ups table |
| `FosolHat.Infrastructure/Money/CreditTermsRepository.cs`, `InvoiceRepository.cs`, `CreditTermsConfiguration.cs`, `InvoiceConfiguration.cs` | Credit terms and invoice tables |
| `FosolHat.Infrastructure/Money/Payments/` | `PaymentGatewaySettings`, `BkashGateway` (+ `BkashTokenStore`), `NagadGateway`, `FakePaymentGateway` |
| `FosolHat.Infrastructure/Money/MoneyJobsBackgroundService.cs` | Runs the charge, complaint-credit, online top-up and invoice jobs every minute |
| `FosolHat.Api/Controllers/Money/WalletController.cs`, `WalletTopUpsController.cs`, `AdminWalletsController.cs`, `AdminOnlineTopUpsController.cs`, `InvoicesController.cs`, `AdminInvoicesController.cs`, `AdminAgedDebtController.cs`, `AdminReportsController.cs`, `AdminPayoutBatchesController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`. The DbContext, unit of work, repositories, lookups and background service are in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests:
- `backend/tests/FosolHat.Domain.Tests/Money/`: `JournalTests`, `PayoutBatchTests`, `OnlineTopUpTests`, `InvoiceTests`.
- `backend/tests/FosolHat.Application.Tests/Money/`: `WalletServiceTests`, `AdminWalletServiceTests`, `PayoutServiceTests`, `MoneyJobServiceTests`, `OnlineTopUpServiceTests`, `OnlineTopUpJobServiceTests`, `InvoiceJobServiceTests`, `InvoiceServiceTests`.
- `backend/tests/FosolHat.Infrastructure.Tests/Money/`: `BkashGatewayTests` and `NagadGatewayTests` (fake provider answers; the Nagad test plays Nagad with its own RSA keys).

Frontend:

- Admin app (`apps/admin/src/pages/`):
  - `wallets/`: `WalletsPage` (balances, search, "Record top-up" for any buyer), `WalletDrawer` (balance, how they pay, available credit, history), `TopUpModal`, `AdjustWalletModal`, `CreditTermsModal` (Prepaid / Credit, limit, payment days).
  - `invoices/`: `InvoicesPage` (status and "Overdue only" filters, "Issue last week's invoices"), `InvoiceDrawer` (totals and lines, "Print"), `InvoicePrintPage` at `/print/invoices/:invoiceId` (an A4 invoice with the buyer's address, outside the admin layout so only the invoice prints; `invoicePrint.css`).
  - `reports/`: `ReportsPage` (pick a cycle, `?cycleId=` in the address: totals, payout status, a row per product; "Download CSV" in `reportCsv.ts`, UTF-8 with a byte order mark so Excel shows Bangla).
  - `aged-debt/`: `AgedDebtPage` (totals per age group, one row per buyer who owes; a row opens the wallet drawer).
  - `online-top-ups/OnlineTopUpsPage.tsx`: "Online payments": every bKash/Nagad top-up with status, transaction id, provider payment id and failure reason.
  - `payouts/PayoutsPage.tsx`: build a batch for a cycle, see the farmers, download the bKash file, mark it paid, or delete a draft.
- Buyer website (`apps/web`):
  - `/wallet`: balance, or "You owe", plus the history, and "Add money" (amount and a bKash/Nagad button) when a provider is switched on.
  - `/wallet/top-up?id=…&status=…`: where bKash and Nagad send the buyer back. It confirms with the API and shows paid, cancelled, failed, or "we're checking".
  - `/wallet` for a credit buyer also shows the terms, the available credit, an overdue warning and a link to `/invoices`.
  - `/invoices`: each invoice with its status (To pay, Overdue, Paid), totals, what to pay by when, its lines, and "Print or save as PDF".
  - `/invoices/print?id=…`: the invoice laid out like a paper invoice (Fosol Hat, bill to, week, lines, totals, amount due). "Print / Save as PDF" opens the browser's print dialog; the site header and footer are hidden when printing.
  - The account page shows the balance with a link to `/wallet`.

## What's next

- **Online top-ups, part 2:** test bKash and Nagad against their sandboxes, add SSLCommerz (cards) or Rocket behind `IPaymentGateway`, handle refunds through the providers' refund APIs, and run a nightly reconciliation against their settlement reports.
- **Reports, more:** a trend over several cycles, per hub and per buyer, and costs (delivery, packing) for a net margin.

More detail: [docs/architecture.md](../architecture.md), sections 5 and 6.
