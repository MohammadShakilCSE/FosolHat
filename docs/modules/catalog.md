# Catalog module

**Status:** admin API, product photos, public product list and weekly price lists done.

## What it does

Catalog keeps the **master list of what Fosol Hat can sell**: products (Tomato, Egg, …) grouped into categories (Vegetables, Eggs, …). Every name exists in Bangla and English.

It also keeps the **weekly prices**. Products carry no price themselves: every cycle (week) gets one **price list per market** with, for each product, what the farmer gets and what the buyer pays. Ops prepare it as a draft and publish it; published prices never change, because orders will lock at them.

**Who uses it:** the Fosol Hat team, through the admin app, and the buyer website, which shows the active products and this week's prices (`GET /catalog`). Other modules (Ordering, Supply, Money) will use product ids and prices, but never Catalog's tables directly.

## Entities and rules

### Category (`Domain/Catalog/Category.cs`)

| Field | Type | Notes |
|---|---|---|
| `Id` | Guid | Created in C# |
| `NameBn` | text, max 100 | Bangla name, e.g. "সবজি" |
| `NameEn` | text, max 100 | English name, **unique (case-insensitive)** |
| `SortOrder` | int 0–10000 | Lower numbers are shown first |

**Rules:**
- The English name must be unique, ignoring case and surrounding spaces ("Vegetables" = " vegetables "). Otherwise: `category.name_taken`.
- Names are trimmed when saved.
- Categories can't be deleted while products use them (the database blocks it). There is no delete endpoint.

### Product (`Domain/Catalog/Product.cs`)

| Field | Type | Notes |
|---|---|---|
| `Id` | Guid | Created in C# |
| `NameBn` | text, max 150 | Bangla name, e.g. "টমেটো" |
| `NameEn` | text, max 150 | English name |
| `CategoryId` | Guid | Must be an existing category |
| `Unit` | `Kg`, `Piece` or `Dozen` | How it is sold; stored and sent as text |
| `IsActive` | bool | New products are active |
| `ImageFileName` | text, max 100, optional | File name of the product photo in the image storage; the API sends the full address as `imageUrl` |

**Rules:**
- **Products are never deleted.** Old orders and harvest logs will point to them. Use deactivate instead: inactive products are hidden from buyers.
- The category must exist when creating or updating. Otherwise: `category.not_found`.
- Names are trimmed when saved. Product names don't have to be unique, so the same vegetable can be listed in two grades later.

### PriceList (`Domain/Catalog/PriceList.cs`) and PriceItem (`PriceItem.cs`)

| Field | Type | Notes |
|---|---|---|
| `Id` | Guid | Created in C# |
| `CycleId` | Guid | The cycle (week), owned by [Cycles](cycles.md). Checked through `ICycleLookup`, not a foreign key |
| `Market` | `Dhaka` or `HubLocal` | Stored and sent as text. The enum is in `Domain/Common/Market.cs`, because Identity (an organization's market) and Ordering use it too |
| `Status` | `Draft` or `Published` | |
| `PublishedAt` | timestamp, optional | Set when published |
| `UpdatedAt` | timestamp | Changes with every edit, including to an item (this also makes two edits at once conflict, see below) |
| `Items` | list of `PriceItem` | At most one per product |

`PriceItem`: `ProductId`, `FarmerPrice` (BDT per unit, grade B), `BuyerPrice` (BDT per unit), `GradeAPremiumPercent` (extra paid to the farmer for grade A, e.g. `10` = +10 %).

**Rules:**
- **One price list per cycle and market** (`price_list.already_exists`; the database also has a unique index).
- **Only drafts change.** Setting or removing an item, or publishing again, on a published list: `price_list.already_published`. There is no "unpublish".
- **Nothing changes after the cut-off.** Creating, editing and publishing are only allowed while the cycle is accepting orders (status `Open` and before `cutoff_at`): otherwise `price_list.cycle_closed`. An unknown cycle: `cycle.not_found`.
- **Publishing needs at least one product** (`price_list.empty`).
- **Prices** are more than 0 with at most 2 decimals (`price_item.invalid_price`). The buyer price can't be below the farmer price (`price_item.buyer_below_farmer`); equal is allowed. The premium is 0–100 % with at most 2 decimals (`price_item.invalid_premium`).
- **Only active products** can be priced (`price_list.product_inactive`). A product deactivated after publishing stays on the list but is hidden from buyers.
- **Copying:** a new draft can start from another list (`copyFromPriceListId`, e.g. last week's, any market). Products no longer active are left out.
- Prices are in the unit of the product (per Kg, per Piece, per Dozen).
- Two people saving the same list at the same moment: the second gets `request.conflict` (409) and should reload.

**Why draft → published, not "fixed when the cycle opens"?** Cycles are created by the job at their open time, already `Open`, so there is no earlier moment to attach prices to. Buyers simply see no products for a cycle until its price list is published.

### Product photos

- One optional photo per product. **JPEG, PNG or WebP, at most 5 MB** (`ImageFormat` in `Application/Common`, shared with Support's complaint photos). Square photos look best: the website crops them to fill the card.
- The type is checked from the **file's first bytes**, not its name or the content type the browser sends, so a renamed file is rejected (`product.image_invalid`). The stored file gets the matching extension.
- Only a **clean copy** is saved: the photo is decoded and encoded again in the same format (`IImageSanitizer` in `Application/Common`, SkiaSharp in `Infrastructure/Common/Images/SkiaImageSanitizer.cs`), turned upright from the phone's EXIF orientation. That drops anything hidden in the file and all metadata, such as the phone's GPS position. Files that are damaged, cut off or claim more than 40 megapixels are refused. Same for complaint, harvest and delivery photos.
- Every upload gets a **new file name** (`<productId>-<random>.jpg`), so the files never change and are served with a one-year cache. The old photo is deleted after the database points to the new one.
- Storage is behind `IProductImageStorage`. Today it is `LocalProductImageStorage`: files in `uploads/products/` next to the API, served at `/uploads/products/...` by `Program.cs` (with `X-Content-Type-Options: nosniff`). The folder is in `.gitignore`.
- **Setting:** `ProductImages:PublicBaseUrl` (required; the API's address as browsers see it, `http://localhost:5080` in Development). Optional: `ProductImages:Folder` (default `uploads/products`) and `ProductImages:RequestPath` (default `/uploads/products`).

## API

### Public

| Method | Path | What it does | Success | Errors |
|---|---|---|---|---|
| GET | `/catalog?cycleId=&market=` | Active products grouped by category, for the buyer website. No login needed. Categories in sort order, then by English name; products by English name. Categories without products are left out. **Without `cycleId`:** every active product, `buyerPrice` null. **With `cycleId`** (from `/cycles/current`): only the products on that cycle's **published** price list for `market` (`Dhaka` by default, or `HubLocal`), with `buyerPrice`; an empty list until one is published. The farmer price is never shown here. | 200 | 400 (unknown market) |

```json
200 OK   (GET /catalog?cycleId=01a3…&market=Dhaka)
[ { "id": "01a2…", "nameBn": "সবজি", "nameEn": "Vegetables",
    "products": [ { "id": "01a2…", "nameBn": "টমেটো", "nameEn": "Tomato", "unit": "Kg",
                    "imageUrl": "http://localhost:5080/uploads/products/01a2…-c44bd35d.jpg", "buyerPrice": 60.00 } ] } ]
```

### Admin

All admin endpoints are for the admin app and need an access token with the role **Ops or Admin** (`[Authorize(Roles = Roles.OpsOrAdmin)]`). Without a token: 401. With another role: 403. See [Identity](identity.md) for how to log in.

| Method | Path | What it does | Success | Errors |
|---|---|---|---|---|
| GET | `/admin/categories` | List categories (by sort order, then name) | 200 | |
| GET | `/admin/categories/{id}` | One category | 200 | 404 |
| POST | `/admin/categories` | Create | 201 + `Location` | 400, 409 |
| PUT | `/admin/categories/{id}` | Rename or re-order | 200 | 400, 404, 409 |
| GET | `/admin/products?categoryId=&includeInactive=` | List products (by English name); active only unless `includeInactive=true` | 200 | |
| GET | `/admin/products/{id}` | One product (active or not) | 200 | 404 |
| POST | `/admin/products` | Create (active) | 201 + `Location` | 400, 404 |
| PUT | `/admin/products/{id}` | Change names, category or unit | 200 | 400, 404 |
| POST | `/admin/products/{id}/deactivate` | Hide from buyers | 204 | 404 |
| POST | `/admin/products/{id}/activate` | Show again | 204 | 404 |
| PUT | `/admin/products/{id}/image` | Upload or replace the photo (multipart/form-data, field `file`); returns the product | 200 | 400, 404, 413 |
| DELETE | `/admin/products/{id}/image` | Remove the photo (safe without one); returns the product | 200 | 404 |
| GET | `/admin/price-lists?cycleId=` | Price lists without their items (`itemCount` instead), newest first, at most 200 | 200 | |
| GET | `/admin/price-lists/{id}` | One price list with its items (product names and unit included), by product name | 200 | 404 |
| POST | `/admin/price-lists` | Create a draft: `{ cycleId, market, copyFromPriceListId? }` | 201 + `Location` | 400, 404, 409 |
| PUT | `/admin/price-lists/{id}/items/{productId}` | Add a product or change its prices: `{ farmerPrice, buyerPrice, gradeAPremiumPercent }`; returns the list | 200 | 400, 404, 409 |
| DELETE | `/admin/price-lists/{id}/items/{productId}` | Take a product off a draft (safe if it isn't on it); returns the list | 200 | 404, 409 |
| POST | `/admin/price-lists/{id}/publish` | Publish: buyers see the prices, and they can't change any more | 200 | 404, 409 |

Try them at http://localhost:5080/scalar.

**Example: this week's prices**

```http
POST /admin/price-lists
{ "cycleId": "01a3…", "market": "Dhaka", "copyFromPriceListId": "01a2…(last week's list)" }

PUT /admin/price-lists/01a4…/items/01a25179-f1cc-7bac-bebc-5da82dd48817
{ "farmerPrice": 40, "buyerPrice": 60, "gradeAPremiumPercent": 10 }

POST /admin/price-lists/01a4…/publish
```

```json
200 OK
{ "id": "01a4…", "cycleId": "01a3…", "market": "Dhaka", "status": "Published",
  "publishedAt": "2026-12-05T04:12:00+00:00", "updatedAt": "2026-12-05T04:12:00+00:00",
  "items": [ { "productId": "01a25179-…", "productNameBn": "টমেটো", "productNameEn": "Tomato", "unit": "Kg",
               "farmerPrice": 40.00, "buyerPrice": 60.00, "gradeAPremiumPercent": 10.00 } ] }
```

**Example: create a product**

```http
POST /admin/products
Authorization: Bearer <access token of an Ops or Admin user>
Content-Type: application/json

{ "nameBn": "টমেটো", "nameEn": "Tomato", "categoryId": "01a25179-ef7b-79bc-a459-65af858fb7be", "unit": "Kg" }
```

```json
201 Created
{ "id": "01a25179-f1cc-7bac-bebc-5da82dd48817", "nameBn": "টমেটো", "nameEn": "Tomato",
  "categoryId": "01a25179-ef7b-79bc-a459-65af858fb7be", "unit": "Kg", "isActive": true, "imageUrl": null }
```

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `category.not_found` | 404 | No category with this id (also when creating or updating a product) |
| `category.name_taken` | 409 | Another category already has this English name |
| `product.not_found` | 404 | No product with this id |
| `product.image_invalid` | 400 | The uploaded file is not a JPEG, PNG or WebP image |
| `product.image_too_large` | 400 | The photo is over 5 MB (far bigger uploads are cut off with 413 before reaching the code) |
| `price_list.not_found` | 404 | No price list with this id (also the list to copy from) |
| `cycle.not_found` | 404 | Creating or changing a price list for a cycle that doesn't exist |
| `price_list.already_exists` | 409 | The cycle already has a price list for this market |
| `price_list.cycle_closed` | 409 | The cycle is past its cut-off (or no longer open); its price lists can't change |
| `price_list.already_published` | 409 | The list is published; it can't change any more |
| `price_list.empty` | 409 | Publishing a list without products |
| `price_list.product_inactive` | 409 | Pricing an inactive product |
| `price_item.invalid_price` | 409 | A price is 0 or less, or has more than 2 decimals |
| `price_item.buyer_below_farmer` | 409 | The buyer price is lower than the farmer price |
| `price_item.invalid_premium` | 409 | The grade A premium is outside 0–100 % or has more than 2 decimals |
| `request.conflict` | 409 | Someone else saved the same price list at the same moment. Reload and try again |
| *(validation)* | 400 | A name is missing or too long, the sort order is out of range, the unit isn't `Kg`, `Piece` or `Dozen`, the market isn't `Dhaka` or `HubLocal`, a price isn't above 0, or the premium is outside 0–100 |
| *(no body)* | 401 / 403 | No valid access token / the user is not Ops or Admin |

## Database

Schema **`catalog`**. Migrations are in `FosolHat.Infrastructure/Catalog/Migrations/`, and the history table is `catalog.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `catalog.categories` | `id`, `name_bn`, `name_en`, `sort_order` | PK `id`; **unique** `name_en` (case-sensitive safety net; the real check is case-insensitive, in code) |
| `catalog.products` | `id`, `name_bn`, `name_en`, `category_id`, `unit`, `is_active`, `image_file_name` | PK `id`; FK `category_id → categories.id` (**restrict**: a used category can't be deleted); index on `category_id` |
| `catalog.price_lists` | `id`, `cycle_id`, `market`, `status`, `published_at`, `updated_at` | PK `id`; **unique** (`cycle_id`, `market`); no FK to `cycles.cycles` (another area's schema); version = PostgreSQL's hidden `xmin` column |
| `catalog.price_items` | `id`, `price_list_id`, `product_id`, `farmer_price` numeric(12,2), `buyer_price` numeric(12,2), `grade_a_premium_percent` numeric(5,2) | PK `id`; FK `price_list_id → price_lists.id` (cascade); FK `product_id → products.id` (restrict); **unique** (`price_list_id`, `product_id`) |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Catalog/Category.cs`, `Product.cs`, `ProductUnit.cs` | The business objects |
| `FosolHat.Domain/Catalog/PriceList.cs`, `PriceItem.cs`, `PriceListStatus.cs` | Weekly prices and their rules (`Market` is in `FosolHat.Domain/Common/Market.cs`) |
| `FosolHat.Application/Catalog/Dtos/PriceListDtos.cs` | Price list request and response shapes |
| `FosolHat.Application/Catalog/Interfaces/IPriceListRepository.cs` | Price list queries (interface) |
| `FosolHat.Application/Catalog/Services/IPriceListService.cs`, `PriceListService.cs` | Price list use cases; the cycle and product checks |
| `FosolHat.Application/Common/ICycleLookup.cs` | How Catalog reads a cycle (implemented by Cycles in `Infrastructure/Cycles/CycleLookup.cs`) |
| `FosolHat.Infrastructure/Catalog/PriceListRepository.cs`, `PriceListConfiguration.cs`, `PriceItemConfiguration.cs` | Price list queries and tables |
| `FosolHat.Api/Controllers/Catalog/AdminPriceListsController.cs` | `/admin/price-lists/*` |
| `FosolHat.Application/Catalog/Dtos/CategoryDtos.cs`, `ProductDtos.cs`, `CatalogDtos.cs` | API request and response shapes, with validation; `CatalogDtos` is the public list |
| `FosolHat.Application/Catalog/Interfaces/ICategoryRepository.cs`, `IProductRepository.cs`, `ICatalogUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Catalog/Services/ICategoryService.cs`, `CategoryService.cs` | Category use cases; the unique-name check |
| `FosolHat.Application/Catalog/Services/IProductService.cs`, `ProductService.cs` | Product use cases; the category-exists check; uploading and removing photos |
| `FosolHat.Application/Common/ImageFormat.cs` | Which photos are accepted (type from the first bytes, 5 MB limit); shared with Support |
| `FosolHat.Application/Common/IImageSanitizer.cs`, `FosolHat.Infrastructure/Common/Images/SkiaImageSanitizer.cs` | Clean copy of every uploaded photo (decoded and encoded again, upright, no metadata); shared by all photo uploads |
| `FosolHat.Application/Catalog/Interfaces/IProductImageStorage.cs` | Where photos are kept (interface) |
| `FosolHat.Infrastructure/Catalog/LocalProductImageStorage.cs`, `ProductImageSettings.cs` | Photos as files in a folder; the `ProductImages` settings |
| `FosolHat.Application/Catalog/Services/ICatalogService.cs`, `CatalogService.cs` | The public list: active products grouped by category |
| `FosolHat.Infrastructure/Catalog/CatalogDbContext.cs` | EF Core context for schema `catalog`; also the unit of work |
| `FosolHat.Infrastructure/Catalog/CategoryRepository.cs`, `ProductRepository.cs` | The EF Core queries |
| `FosolHat.Infrastructure/Catalog/CategoryConfiguration.cs`, `ProductConfiguration.cs` | Table names, lengths, indexes, foreign key |
| `FosolHat.Api/Controllers/Catalog/AdminCategoriesController.cs`, `AdminProductsController.cs`, `CatalogController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work and repositories in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Catalog/` (`ProductTests`, `PriceListTests`) and `backend/tests/FosolHat.Application.Tests/Catalog/` (`CategoryServiceTests`, `ProductServiceTests`, `CatalogServiceTests`, `PriceListServiceTests`, with fake repositories).

## What's next

- **Ordering** reads the published buyer prices of the order's market through `ICatalogLookup` (`Infrastructure/Catalog/CatalogLookup.cs`) and copies each price into the order line. See [Ordering](ordering.md). The buyer website shows a logged-in buyer their organization's market; visitors see Dhaka.
- **Supply and Money** read the farmer price and grade A premium for allocations and payouts, through `ICatalogLookup.GetPricesAsync` (`Application/Common`): each `ProductPriceInfo` carries `FarmerPrice` and `GradeAPremiumPercent` next to the buyer price. Supply copies them into the allocation when it is planned.
- **Supply** also reads plain product facts for farmers' crops: `ICatalogLookup.GetActiveProductAsync` and `ListActiveProductsAsync` (active products only).
- **Photos in object storage** (S3, R2, …) for production with more than one server: a second `IProductImageStorage` implementation; nothing else changes. Resizing photos on upload would also make the website faster.
