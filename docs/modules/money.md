# Money module

## What it does

**Every taka in and out.** Part 1 covers:

1. **Buyer wallets.** Each buyer organization has a wallet.
   - Money the buyer pays us is **recorded by ops** as a top-up: cash, bKash or bank transfer.
   - When a delivery is **delivered**, a background job **charges** its delivered total. The buyer pays only for what they accepted at the door, so no refund step is needed.
   - A negative balance means the buyer owes us.
   - Ops can **adjust** a wallet by hand, for example a goodwill credit or a correction, and must give a reason.
   - When ops **credit a complaint** ([Support](support.md)), a background job puts the credit into the wallet.
2. **Farmer payouts.** For each cycle, ops build a **payout batch** from the harvests the hub agents weighed. They download a **bKash bulk-payment CSV**, send the money, then **mark the batch paid**.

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

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/wallets` | Every wallet with movements: `{ organizationId, organizationName, area, balance }`, lowest balance first |
| GET | `/admin/wallets/{organizationId}` | One wallet with its latest 100 entries (an empty wallet for a buyer without movements) |
| POST | `/admin/wallets/{organizationId}/top-ups` | Body `{ amount, method: Cash \| Bkash \| BankTransfer, reference? }`. Returns the wallet |
| POST | `/admin/wallets/{organizationId}/adjustments` | Body `{ amount (±), reason }`. Returns the wallet |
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
| `cycle.not_found` | 404 | Building a batch for a cycle that doesn't exist |
| `payout_batch.not_found` | 404 | No batch with this id |
| `payout_batch.already_exists` | 409 | The cycle already has a batch |
| `payout_batch.nothing_to_pay` | 409 | No farmer earned anything in the cycle |
| `payout_batch.already_paid` | 409 | Deleting or paying a batch that is already paid |
| `request.conflict` | 409 | Someone else changed the batch at the same moment |
| *(validation)* | 400 | A field missing, too long, or an unknown method |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`money`**. Migrations are in `FosolHat.Infrastructure/Money/Migrations/` (`InitialMoney`), and the history table is `money.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `money.journals` | `id`, `type` (text), `reference_id` (nullable), `description`, `created_by_user_id` (nullable), `created_at` | PK `id`; **unique** (`type`, `reference_id`); index `created_at` |
| `money.ledger_entries` | `id`, `journal_id`, `account` (text), `owner_id` (nullable), `amount` (12,2) | PK `id`; FK `journal_id → journals.id` (restrict); index (`account`, `owner_id`) |
| `money.payout_batches` | `id`, `cycle_id`, `status` (text), `created_by_user_id`, `created_at`, `paid_by_user_id`, `paid_at` (nullable), `xmin` (row version) | PK `id`; **unique** `cycle_id` |
| `money.payouts` | `id`, `payout_batch_id`, `farmer_id`, `farmer_name`, `phone_number`, `bkash_number` (nullable), `hub_name`, `amount` (12,2) | PK `id`; FK `payout_batch_id → payout_batches.id` (cascade) |

There are no foreign keys to other schemas.

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Money/Journal.cs`, `LedgerEntry.cs`, `LedgerAccount.cs`, `JournalType.cs`, `TopUpMethod.cs` | The ledger and its rules |
| `FosolHat.Domain/Money/PayoutBatch.cs`, `Payout.cs`, `PayoutBatchStatus.cs`, `PayoutFarmer.cs` | Farmer payouts |
| `FosolHat.Application/Money/Dtos/WalletDtos.cs`, `PayoutDtos.cs` | Request and response shapes |
| `FosolHat.Application/Money/Interfaces/ILedgerRepository.cs`, `IPayoutBatchRepository.cs`, `IMoneyUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Money/Services/IWalletService.cs`, `WalletService.cs` | The buyer's own wallet |
| `FosolHat.Application/Money/Services/IAdminWalletService.cs`, `AdminWalletService.cs`, `WalletDtoBuilder.cs` | Ops: wallets, top-ups, adjustments |
| `FosolHat.Application/Money/Services/IPayoutService.cs`, `PayoutService.cs` | Ops: payout batches and the bKash file |
| `FosolHat.Application/Money/Services/IMoneyJobService.cs`, `MoneyJobService.cs` | The job that charges delivered orders |
| `FosolHat.Application/Common/IDeliveryLookup.cs`, `FosolHat.Infrastructure/Fulfillment/DeliveryLookup.cs` | How Money reads delivered orders (implemented by Fulfillment) |
| `FosolHat.Application/Common/IFarmerEarningsLookup.cs`, `FosolHat.Infrastructure/Supply/FarmerEarningsLookup.cs` | How Money reads farmer earnings (implemented by Supply) |
| `FosolHat.Application/Common/IComplaintLookup.cs`, `FosolHat.Infrastructure/Support/ComplaintLookup.cs` | How Money reads credited complaints (implemented by Support) |
| `FosolHat.Application/Common/IOrganizationLookup.cs`, `ICycleLookup.cs` | Buyer names and cycle names |
| `FosolHat.Infrastructure/Money/MoneyDbContext.cs` | EF Core context for schema `money`; also the unit of work |
| `FosolHat.Infrastructure/Money/LedgerRepository.cs`, `PayoutBatchRepository.cs`, `*Configuration.cs` | Queries and tables |
| `FosolHat.Infrastructure/Money/MoneyJobsBackgroundService.cs` | Runs the charge and complaint-credit jobs every minute |
| `FosolHat.Api/Controllers/Money/WalletController.cs`, `AdminWalletsController.cs`, `AdminPayoutBatchesController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`. The DbContext, unit of work, repositories, lookups and background service are in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests:
- `backend/tests/FosolHat.Domain.Tests/Money/`: `JournalTests`, `PayoutBatchTests`.
- `backend/tests/FosolHat.Application.Tests/Money/`: `WalletServiceTests`, `AdminWalletServiceTests`, `PayoutServiceTests`, `MoneyJobServiceTests`.

Frontend:

- Admin app (`apps/admin/src/pages/`):
  - `wallets/`: `WalletsPage` (balances, search, "Record top-up" for any buyer), `WalletDrawer` (history), `TopUpModal`, `AdjustWalletModal`.
  - `payouts/PayoutsPage.tsx`: build a batch for a cycle, see the farmers, download the bKash file, mark it paid, or delete a draft.
- Buyer website (`apps/web`):
  - `/wallet`: balance, or "You owe", plus the history.
  - The account page shows the balance with a link to `/wallet`.

## What's next

- **Online top-ups** through bKash, Nagad and SSLCommerz: payment intents, provider webhooks behind an interface, and a nightly reconciliation.
- **Credit terms and weekly invoices** for `Credit7` buyers, with a credit limit checked when the order locks.
- **Reports:** sales and farmer purchases per cycle, built from the ledger accounts.

More detail: [docs/architecture.md](../architecture.md), sections 5 and 6.
