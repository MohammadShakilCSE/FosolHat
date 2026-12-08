# Money module

**Status:** not started; no code yet. When you build it, add a folder for it in each layer (Domain, Application, Infrastructure, Api/Controllers) and replace the "Planned" sections here with real documentation, following [Catalog](catalog.md) as the model.

## Purpose

**Every taka in and out.** Buyer wallets, charges, refunds, credit terms, weekly invoices for credit buyers, and payouts to farmers.

## Planned scope

- **Ledger first:** every money movement is a pair of `ledger_entry` rows (double entry). A wallet's balance is the **sum of its entries**, never a stored number. Ledger rows are **append-only**: corrections are new rows.
- **Amounts:** `numeric(12,2)` in BDT (`HasPrecision(12, 2)`). Never use `double`.
- **Wallet top-ups** through bKash, Nagad and SSLCommerz: `POST /wallet/topups`, plus provider webhooks `POST /webhooks/bkash|nagad|sslcommerz`. Each provider sits behind an interface.
- **Reacting to events:** order locked → charge the wallet or check the credit limit; delivered less → refund the difference; complaint resolved → credit; harvest accepted → farmer payable.
- **Invoices** for `Credit7` buyers, weekly (`IssueInvoices` job). `GET /invoices`.
- **Farmer payouts** (`BuildPayoutBatch` job, Saturday): in the MVP, a CSV that ops uploads to the bKash bulk-payment portal, then marks as paid.
- **Reconciliation** (`ReconcilePayments` job, nightly): match provider records.
- **Concurrency:** wallets are charged by jobs and topped up by users at the same time. Add a row-version (`xmin`) concurrency token.
- **Tables (schema `money`):** ledger_accounts, ledger_entries, payments, invoices, payout_batches, payouts.

## Depends on

- Events from **Ordering**, **Fulfillment**, **Supply** and **Support**, through events (outbox, not built yet). **Identity**, for payment terms and credit limits.

More detail: [docs/architecture.md](../../../docs/architecture.md), sections 5 and 6.
