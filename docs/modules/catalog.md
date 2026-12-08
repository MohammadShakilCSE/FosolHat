# Catalog module

**Status:** admin API, product photos and public product list done. Weekly prices come later (see [What's next](#whats-next)).

## What it does

Catalog keeps the **master list of what Fosol Hat can sell**: products (Tomato, Egg, …) grouped into categories (Vegetables, Eggs, …). Every name exists in Bangla and English.

It does **not** hold prices. Prices change every week, so they'll live in a price list per cycle, added together with the Cycles module.

**Who uses it:** the Fosol Hat team, through the admin app, and the buyer website, which shows the active products (`GET /catalog`). Other modules (Ordering, Supply) will use product ids, but never Catalog's tables directly.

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

### Product photos

- One optional photo per product. **JPEG, PNG or WebP, at most 5 MB** (`ProductImageFormat`). Square photos look best: the website crops them to fill the card.
- The type is checked from the **file's first bytes**, not its name or the content type the browser sends, so a renamed file is rejected (`product.image_invalid`). The stored file gets the matching extension.
- Every upload gets a **new file name** (`<productId>-<random>.jpg`), so the files never change and are served with a one-year cache. The old photo is deleted after the database points to the new one.
- Storage is behind `IProductImageStorage`. Today it is `LocalProductImageStorage`: files in `uploads/products/` next to the API, served at `/uploads/products/...` by `Program.cs` (with `X-Content-Type-Options: nosniff`). The folder is in `.gitignore`.
- **Setting:** `ProductImages:PublicBaseUrl` (required; the API's address as browsers see it, `http://localhost:5080` in Development). Optional: `ProductImages:Folder` (default `uploads/products`) and `ProductImages:RequestPath` (default `/uploads/products`).

## API

### Public

| Method | Path | What it does | Success | Errors |
|---|---|---|---|---|
| GET | `/catalog` | Active products grouped by category, for the buyer website. No login needed. Categories in sort order, then by English name; products by English name. Categories without active products are left out. No prices yet. | 200 | |

```json
200 OK
[ { "id": "01a2…", "nameBn": "সবজি", "nameEn": "Vegetables",
    "products": [ { "id": "01a2…", "nameBn": "টমেটো", "nameEn": "Tomato", "unit": "Kg",
                    "imageUrl": "http://localhost:5080/uploads/products/01a2…-c44bd35d.jpg" } ] } ]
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

Try them at http://localhost:5080/scalar.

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
| *(validation)* | 400 | A name is missing or too long, the sort order is out of range, or the unit isn't `Kg`, `Piece` or `Dozen` |
| *(no body)* | 401 / 403 | No valid access token / the user is not Ops or Admin |

## Database

Schema **`catalog`**. Migrations are in `FosolHat.Infrastructure/Catalog/Migrations/`, and the history table is `catalog.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `catalog.categories` | `id`, `name_bn`, `name_en`, `sort_order` | PK `id`; **unique** `name_en` (case-sensitive safety net; the real check is case-insensitive, in code) |
| `catalog.products` | `id`, `name_bn`, `name_en`, `category_id`, `unit`, `is_active`, `image_file_name` | PK `id`; FK `category_id → categories.id` (**restrict**: a used category can't be deleted); index on `category_id` |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Catalog/Category.cs`, `Product.cs`, `ProductUnit.cs` | The business objects |
| `FosolHat.Application/Catalog/Dtos/CategoryDtos.cs`, `ProductDtos.cs`, `CatalogDtos.cs` | API request and response shapes, with validation; `CatalogDtos` is the public list |
| `FosolHat.Application/Catalog/Interfaces/ICategoryRepository.cs`, `IProductRepository.cs`, `ICatalogUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Catalog/Services/ICategoryService.cs`, `CategoryService.cs` | Category use cases; the unique-name check |
| `FosolHat.Application/Catalog/Services/IProductService.cs`, `ProductService.cs` | Product use cases; the category-exists check; uploading and removing photos |
| `FosolHat.Application/Catalog/Services/ProductImageFormat.cs` | Which photos are accepted (type from the first bytes, 5 MB limit) |
| `FosolHat.Application/Catalog/Interfaces/IProductImageStorage.cs` | Where photos are kept (interface) |
| `FosolHat.Infrastructure/Catalog/LocalProductImageStorage.cs`, `ProductImageSettings.cs` | Photos as files in a folder; the `ProductImages` settings |
| `FosolHat.Application/Catalog/Services/ICatalogService.cs`, `CatalogService.cs` | The public list: active products grouped by category |
| `FosolHat.Infrastructure/Catalog/CatalogDbContext.cs` | EF Core context for schema `catalog`; also the unit of work |
| `FosolHat.Infrastructure/Catalog/CategoryRepository.cs`, `ProductRepository.cs` | The EF Core queries |
| `FosolHat.Infrastructure/Catalog/CategoryConfiguration.cs`, `ProductConfiguration.cs` | Table names, lengths, indexes, foreign key |
| `FosolHat.Api/Controllers/Catalog/AdminCategoriesController.cs`, `AdminProductsController.cs`, `CatalogController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work and repositories in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Catalog/` (`ProductTests`) and `backend/tests/FosolHat.Application.Tests/Catalog/` (`CategoryServiceTests`, `ProductServiceTests`, `CatalogServiceTests`, with fake repositories).

## What's next

- **Weekly price lists** (with Cycles): one published price list per cycle and market, with farmer price, buyer price and the grade-A premium. See `price_item` in [docs/architecture.md](../architecture.md).
- **Prices in the buyer catalogue:** extend `GET /catalog` (e.g. `?cycleId=&market=`) with this week's prices once price lists exist.
- **Photos in object storage** (S3, R2, …) for production with more than one server: a second `IProductImageStorage` implementation; nothing else changes. Resizing photos on upload would also make the website faster.
