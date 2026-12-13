# Support module

## What it does

**When something is wrong with a delivery.**

1. Within **24 hours** of a delivery, the buyer reports a problem with a product on the website (`/complaints`): the reason, how much was bad, what happened, and optionally a **photo**.
2. **Ops** look at the complaint and its photo on the admin page "Complaints". They either **credit** money back to the buyer's wallet (at most what the bad produce cost) or **reject** it with a note the buyer sees.
3. Within a minute, [Money](money.md) books the credit into the wallet, and [Notifications](notifications.md) sends the buyer an SMS with the outcome. Both read resolved complaints through `IComplaintLookup`.

4. The **complaint report** (admin page "Complaint report") groups a period's complaints per product, packing hub and **farmer**, to find quality problems at the source. Farmers are found through the harvest weighed at the delivery's hub that week ([Fulfillment traceability](fulfillment.md)): a farmer who was the **only source** of a complained product is certainly the source; otherwise they are a **possible source**. It also gives **rates**: complaints about a product as a share of the quantity buyers accepted in the period, and complaints per 100 deliveries of each hub; plus a 6-month trend and CSV downloads. Rejected complaints count only in the totals and as "rejected" in the trend, since they were judged unfounded.

Buyers pay only for what they accepted at the door (see [Fulfillment](fulfillment.md)), so a complaint is about produce they **accepted** and found bad later.

## Entities and rules

### Complaint (`Domain/Support/Complaint.cs`)

| Field | Meaning |
|---|---|
| `OrganizationId` | The buyer organization; staff of the same organization see its complaints |
| `DeliveryId`, `OrderId` | The delivery (Fulfillment) and its order (Ordering) |
| `ProductId`, `ProductNameBn`, `ProductNameEn`, `Unit`, `UnitPrice` | The product, **copied in** from the delivery |
| `DeliveredAt` | When the delivery was handed over (UTC) |
| `Reason` | `BadQuality`, `Damaged`, `ShortWeight`, `Other` |
| `Quantity` | How much was bad |
| `Description` | The buyer's words (optional, up to 500 characters) |
| `PhotoFileName` | The photo in the private photo folder, or null |
| `Status` | `Open` → `Credited` or `Rejected` |
| `CreditAmount`, `ResolutionNote` | The money given back and ops' note to the buyer |
| `CreatedByUserId`, `CreatedAt`, `ResolvedByUserId`, `ResolvedAt` | Who and when |

Computed: `ClaimedAmount` = quantity × unit price, rounded to 2 decimals. It is the most that can be credited.

Rules:

- **Time limit:** only up to 24 hours after `DeliveredAt` (`complaint.window_closed`). The rule lives on the entity, and the service passes `now` in.
- **Quantity:** above 0, at most the accepted quantity, at most 3 decimals (`complaint.invalid_quantity`). Pieces and dozens must be whole numbers (`complaint.whole_units_only`).
- **Description:** at most 500 characters (`complaint.description_too_long`). It is required when the reason is `Other` (`complaint.description_required`).
- **One complaint per product per delivery** (`complaint.already_reported`, plus a unique index).
- The buyer can only complain about **their organization's** deliveries (`delivery.not_yours`, 403), and only about products in the delivery (`delivery_line.not_found`).
- **Credit** (`Credit`): above 0, at most `ClaimedAmount`, at most 2 decimals (`complaint.invalid_credit`). The note is optional.
- **Reject** (`Reject`): needs a note of 2–500 characters (`complaint.note_required`).
- A complaint can be resolved **only once** (`complaint.already_resolved`). It has an `xmin` row version, so two ops resolving it at the same moment can't both succeed (`request.conflict`).

### Photos

- JPEG, PNG or WebP, at most 5 MB. The first bytes are checked, not the file name (`Application/Common/ImageFormat.cs`, shared with Catalog's product photos), and only a clean copy is saved, without metadata such as the buyer's GPS position (`IImageSanitizer`, see [Catalog](catalog.md)). Errors: `complaint.photo_invalid`, `complaint.photo_too_large`.
- Photos are **private**. Unlike product photos, they are never served as public files.
  - `LocalComplaintPhotoStorage` saves them in a folder the API doesn't serve: `ComplaintPhotos:Folder`, default `private-uploads/complaints`, which is git-ignored.
  - The API reads them only for the buyer's organization (`GET /complaints/{id}/photo`) or ops (`GET /admin/complaints/{id}/photo`).
- The photo is checked **before** the complaint is created, so a bad file never leaves half a complaint behind.

## API

### Buyer (`[Authorize(Roles = Buyer)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/complaints/deliveries` | The organization's deliveries of the last 3 days, newest first. Each has `complaintDeadline`, `canComplain`, and its products with `alreadyReported` |
| GET | `/complaints` | The organization's complaints, newest first |
| POST | `/complaints` | **multipart/form-data**: `deliveryId`, `productId`, `reason`, `quantity`, `description?`, `photo?`. 201 with the complaint |
| GET | `/complaints/{complaintId}/photo` | The photo (`image/jpeg`, `image/png` or `image/webp`) |

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/complaints?status=` | At most 200, with the buyer's name. Open complaints oldest first (first come, first served); others newest first |
| GET | `/admin/complaints/{complaintId}/photo` | The photo |
| POST | `/admin/complaints/{complaintId}/credit` | Body `{ amount, note? }`. Returns the complaint |
| POST | `/admin/complaints/{complaintId}/reject` | Body `{ note }`. Returns the complaint |
| GET | `/admin/complaints/report?from=&to=` | Bangladesh dates, both included; default the last 30 days. `{ from, to, summary, products, hubs, farmers, months }`: totals (total, open, credited, rejected, claimed and credited amounts, complaints not traced to a farmer); per product (count, quantity, `deliveredQuantity` accepted in the period, `complaintRatePercent` = quantity / delivered × 100, null when nothing was delivered, reasons, credited) most first; per hub (`deliveries` in the period, complaints, `complaintRatePercent` per 100 deliveries) highest rate first; per farmer (`complaints` = possible source, `onlySource` = certain, products) certain ones first; `months`: the 6 calendar months up to the last day (complaints, rejected, credited), empty months included |

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `complaint.no_organization` | 404 | The buyer hasn't set up a business or household |
| `delivery.not_found` | 404 | No **delivered** delivery with this id |
| `delivery_line.not_found` | 404 | The product isn't in the delivery |
| `delivery.not_yours` | 403 | Another buyer's delivery |
| `complaint.already_reported` | 409 | This product of this delivery already has a complaint |
| `complaint.window_closed` | 409 | More than 24 hours after delivery |
| `complaint.invalid_quantity` / `complaint.whole_units_only` | 409 | Quantity out of range / not whole for pieces and dozens |
| `complaint.description_required` / `complaint.description_too_long` | 409 | `Other` without a description / more than 500 characters |
| `complaint.photo_invalid` / `complaint.photo_too_large` | 400 | Not a JPEG, PNG or WebP image / over 5 MB |
| `complaint.not_found` | 404 | No complaint with this id |
| `complaint.not_yours` | 403 | Another buyer's complaint photo |
| `complaint.no_photo` | 404 | The complaint has no photo |
| `complaint.invalid_credit` | 409 | Credit of 0, above the claimed amount, or more than 2 decimals |
| `complaint.note_required` / `complaint.note_too_long` | 409 | Rejecting without a note / note over 500 characters |
| `complaint.already_resolved` | 409 | Credited or rejected already |
| `request.conflict` | 409 | Someone else resolved it at the same moment |
| `report.invalid_period` | 400 | Report period with the first day after the last, or longer than 366 days |
| *(validation)* | 400 | A field missing or out of range |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`support`**. Migrations are in `FosolHat.Infrastructure/Support/Migrations/` (`InitialSupport`), and the history table is `support.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `support.complaints` | `id`, `organization_id`, `delivery_id`, `order_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `unit_price` (12,2), `delivered_at`, `reason` (text), `quantity` (12,3), `description`, `photo_file_name` (both nullable), `status` (text), `credit_amount` (12,2, nullable), `resolution_note` (nullable), `created_by_user_id`, `created_at`, `resolved_by_user_id`, `resolved_at` (both nullable), `xmin` (row version) | PK `id`; **unique** (`delivery_id`, `product_id`); index (`organization_id`, `created_at`); index (`status`, `created_at`); index `resolved_at`; no foreign keys to other schemas |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Support/Complaint.cs`, `ComplaintProduct.cs`, `ComplaintReason.cs`, `ComplaintStatus.cs` | The complaint and its rules |
| `FosolHat.Application/Support/Dtos/ComplaintDtos.cs` | Request and response shapes |
| `FosolHat.Application/Support/Interfaces/IComplaintRepository.cs`, `ISupportUnitOfWork.cs`, `IComplaintPhotoStorage.cs` | Interfaces the services use |
| `FosolHat.Application/Support/Services/IComplaintService.cs`, `ComplaintService.cs` | Buyers: deliveries, report, list, photo |
| `FosolHat.Application/Support/Services/IAdminComplaintService.cs`, `AdminComplaintService.cs` | Ops: list, credit, reject, photo |
| `FosolHat.Application/Support/Services/IComplaintReportService.cs`, `ComplaintReportService.cs`, `Dtos/ComplaintReportDtos.cs` | Ops: the complaint report |
| `FosolHat.Application/Support/Services/ComplaintPhotoReader.cs` | Checks uploads and loads photos (shared by both services) |
| `FosolHat.Application/Common/IDeliveryLookup.cs` | How Support reads delivered orders (`ListDeliveredForOrganizationAsync`, `GetDeliveredAsync`, `ListPlacesAsync`: each delivery's week and hub for the report, and `ListDeliveredBetweenAsync`: deliveries and accepted quantities in the period, for the rates; implemented by Fulfillment) |
| `FosolHat.Application/Common/IHarvestSourceLookup.cs`, `IHubLookup.cs` | How the report finds the farmers of a product at a hub that week, and hub names (implemented by Supply) |
| `FosolHat.Application/Common/IComplaintLookup.cs`, `FosolHat.Infrastructure/Support/ComplaintLookup.cs` | How Money and Notifications read resolved complaints |
| `FosolHat.Application/Common/ImageFormat.cs` | Which images are accepted (shared with Catalog) |
| `FosolHat.Infrastructure/Support/SupportDbContext.cs` | EF Core context for schema `support`; also the unit of work |
| `FosolHat.Infrastructure/Support/ComplaintRepository.cs`, `ComplaintConfiguration.cs` | Queries and the table |
| `FosolHat.Infrastructure/Support/LocalComplaintPhotoStorage.cs`, `ComplaintPhotoSettings.cs` | The private photo folder |
| `FosolHat.Api/Controllers/Support/ComplaintsController.cs`, `AdminComplaintsController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`. The DbContext, unit of work, repository, photo storage and lookup are in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests:
- `backend/tests/FosolHat.Domain.Tests/Support/ComplaintTests.cs`
- `backend/tests/FosolHat.Application.Tests/Support/`: `ComplaintServiceTests`, `AdminComplaintServiceTests`, `ComplaintReportServiceTests`

Frontend:

- Admin app (`apps/admin/src/pages/complaints/`):
  - `ComplaintsPage`: Open, Credited and Rejected lists; open a row for the buyer's words and our note. "Source" shows the farmers the complained product came from ([Fulfillment](fulfillment.md) traceability), with their harvest photo to compare with the buyer's.
  - `ComplaintPhotoModal`: fetches the private photo with the login token.
  - `ResolveComplaintModal`: credit or reject.
  - `ComplaintReportPage` (`/admin/complaint-report`): period picker (last 7, 30, 90 days), totals, a "Last 6 months" column chart (`ComplaintTrend`), and tables per product (with rate), farmer ("only source" in red) and packing hub (per 100 deliveries). Per product and per farmer download as CSV (`complaintReportCsv.ts`, using `common/csv.ts`).
- Buyer website (`apps/web`):
  - `/complaints`: recent deliveries with "Report a problem" per product (`ReportProblemForm`, server action `src/complaints/actions.ts`), and "My reports" with the outcome.
  - The account page links there.
  - Server actions accept bodies up to 6 MB (`next.config.ts`) because of the photo.

## What's next

- **Showing the photo to the buyer** on the website (a server route that forwards it with the login token).
- **Replacement deliveries** as a resolution, besides credit.
- **Complaint report, more:** a complaint rate per farmer (complaints against the quantity they supplied), once crates are linked to exact harvests.

More detail: [docs/architecture.md](../architecture.md), sections 3, 5 and 6.
