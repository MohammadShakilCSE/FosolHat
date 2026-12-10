# Admin app

The web app for the Fosol Hat team (**Ops** and **Admin** roles): products and categories, weekly price lists, cycle schedules and cycles, orders, organizations, farm boxes, hubs, farmers and allocations, deliveries and shipments, users and runtime settings. **Hub agents** and **drivers** use the phone-sized `/field` pages of the same app: agents weigh harvests, pack crates and manage their hub's farmers; drivers pick up and deliver.

Stack: React 19 + TypeScript, [Vite](https://vite.dev), [Ant Design](https://ant.design) for the components, [TanStack Query](https://tanstack.com/query) for loading and caching API data, [React Router](https://reactrouter.com) for pages, [qr-scanner](https://github.com/nimiq/qr-scanner) for reading crate stickers with the phone camera. API calls go through the typed client in [`packages/api-client`](../../packages/api-client/README.md), generated from the backend's OpenAPI description.

The same rule as the backend: **a developer with about 2 years of experience must be able to read the code.** Plain components, one page per file, no state-management library beyond TanStack Query.

## Run it

1. Start PostgreSQL and the API (see [docs/backend/README.md](../../docs/backend/README.md) section 1). The API must run on http://localhost:5080.
2. Once, in the repo root: `npm install`.
3. In the repo root: `npm run admin`. Open http://localhost:5173.
4. Log in with `01700000000` (Admin in Development). The first time, click **No password yet, or forgot it?** and choose a password. No SMS is sent: the code is in the API console, `Login code for +8801700000000: 123456` (the code is always needed to set a password; at login only while OTP is switched on).

The app calls `/api/...`. Vite forwards those calls to http://localhost:5080 (see `vite.config.ts`), so no CORS setup is needed. In production the reverse proxy does the same.

| Command (in `apps/admin`) | What it does |
|---|---|
| `npm run dev` | Development server with instant reload |
| `npm run build` | Type-checks everything (`tsc`) and builds `dist/` |
| `npm run lint` | [oxlint](https://oxc.rs) |

## Structure

```
src/
├── main.tsx              providers: TanStack Query, Ant Design theme, App (message boxes); loads the fonts
├── theme.ts              colours and fonts (the same as the buyer website) and the Ant Design theme
├── index.css             the few global styles (tables on a light card)
├── App.tsx               every URL and its page
├── api.ts                the API client: adds the token to every call, refreshes it before it expires
├── auth/
│   ├── session.ts        the logged-in user and tokens (localStorage); useSession(), isAdmin(), isTeamMember(), isHubAgent(), isDriver(), isFieldUser()
│   ├── LoginPage.tsx     phone + password (→ SMS code) → logged in; or set a password with an SMS code
│   ├── ChangePasswordButton.tsx  "Change password" in the admin and field headers
│   ├── RequireTeamMember.tsx   sends anyone who isn't Ops or Admin to /login
│   └── RequireFieldUser.tsx    the same for the /field pages (HubAgent and Driver roles)
├── layout/
│   ├── AdminLayout.tsx   dark green menu on the left, date, user and "Log out" on top
│   ├── Brand.tsx         the logo: "ফ" badge and "Fosol Hat" name
│   └── PageHeader.tsx    the top of every page: title, one-line description, main buttons
├── common/
│   ├── csv.ts            downloadCsv(fileName, header, rows): a CSV file Excel opens with Bangla text
│   ├── errors.ts         getErrorMessage(error): API error → sentence for a message box
│   ├── format.ts         dates and times in Bangladesh time, week days, units, markets, taka amounts
│   ├── deliverySlot.ts   delivery slot labels and colours (deliveries table, driver stops)
│   ├── deliveryStatus.ts delivery status labels and colours (admin and field pages)
│   ├── FarmerCropsModal.tsx  what a farmer grows and usually brings a week (ops and field app)
│   ├── HarvestPhotoModal.tsx  a hub agent's private photo of a weighing (field app and Allocations page)
│   └── shipmentStatus.ts truck status labels and colours
└── pages/                one folder per area; a page lists, a *FormModal creates and edits
    ├── HomePage.tsx      cycles taking orders now, with the time left to the cut-off
    ├── categories/  products/  cycles/  users/
    ├── settings/         SettingsPage (grouped by area via settingGroups.ts, search, on/off switches, who changed what),
    │                     SettingFormModal (number settings)
    ├── price-lists/      PriceListsPage (pick cycle + market), CreatePriceListCard (new draft, by default
    │                     a copy of last week's), PriceListEditor (type prices per product, save, publish)
    ├── orders/           OrdersPage (pick a cycle: total ordered per product, and every order;
    │                     "Standing" / "Farm box" mark orders filled in automatically;
    │                     open a row to see its products in OrderLines; "On hold" orders show the
    │                     deadline with Release / Cancel in HeldOrderActions)
    ├── organizations/    OrganizationsPage (search), OrganizationDrawer (details, members, market switch),
    │                     OrganizationFormModal (correct the details)
    ├── farm-boxes/       FarmBoxesPage (boxes with subscriber counts, activate/deactivate), FarmBoxFormModal,
    │                     FarmBoxWeekModal (pick a cycle, choose products and quantities, estimate, send to subscribers)
    ├── hubs/             HubsPage, HubDrawer (details, open/close, add or remove hub agents), HubFormModal
    ├── farmers/          FarmersPage (hub filter in the address ?hubId=, search, show inactive, crops), FarmerFormModal
    ├── allocations/      AllocationsPage (pick cycle + hub: ordered vs planned per product, allocations with their
    │                     weighings and photos (HarvestPhotoModal), "SMS farmers"),
    │                     AllocationFormModal (plan or change), SuggestionsModal (from crops), supplyRows.ts (puts demand and allocations side by side)
    ├── deliveries/       DeliveriesPage (pick cycle + hub, create deliveries, status counts), DeliveryDetails
    │                     (with the proof photo in DeliveryPhotoModal, a map link and DeliverySources: which farmers each product
    │                     came from), AssignDeliveryModal (packing hub and driver)
    ├── shipments/        ShipmentsPage (trucks from a hub to Dhaka), ShipmentCard (load, take off, left, arrived,
    │                     loading list), ShipmentFormModal (number plate and truck driver),
    │                     ShipmentPrintPage (/print/shipments/:id: an A4 loading list with signature lines, no menu)
    ├── wallets/          WalletsPage (balances, lowest first), WalletDrawer (history, credit terms), TopUpModal,
    │                     AdjustWalletModal, CreditTermsModal (prepaid or credit: limit and payment days)
    ├── invoices/         InvoicesPage (weekly invoices of credit buyers, overdue filter, issue now), InvoiceDrawer (with Print),
    │                     InvoicePrintPage (/print/invoices/:id: an A4 invoice to print or save as PDF, no menu)
    ├── reports/          ReportsPage (one cycle: sales, farmer purchases, margin, per product; CSV download)
    ├── aged-debt/        AgedDebtPage (who owes money and how long ago it was charged; a row opens the wallet)
    ├── online-top-ups/   OnlineTopUpsPage (bKash/Nagad payments from the website, with status and provider ids)
    ├── payouts/          PayoutsPage (build a farmer payout batch per cycle, bKash CSV, mark paid, delete draft)
    ├── notifications/    NotificationsPage (the SMS outbox: filter by status and kind, send failed messages again)
    └── complaints/       ComplaintsPage (Open / Credited / Rejected, Source per complaint), ComplaintReportPage (with ComplaintTrend chart and CSV downloads)
                          (per product, farmer and hub), ComplaintPhotoModal (private photo),
                          ResolveComplaintModal (credit the wallet or reject with a note)
field/                    the hub agents' and drivers' pages at /field, made for a phone
├── FieldLayout.tsx       who is working, Log out; agents get Harvest / Packing / Loading / Farmers tabs
├── FieldHomePage.tsx     /field: the harvest page for agents, the deliveries page for drivers
├── FieldHarvestPage.tsx  this week's allocations per farmer; LogHarvestModal weighs or corrects,
│                         HarvestPhotoButton takes a photo of a weighing; without a connection, weighings wait
│                         on the phone (weighingQueue.ts, PendingWeighings, useOnline)
├── CameraScanButton.tsx  "Scan with camera": reads crate QR stickers one after another (packing and loading)
├── FieldPackingPage.tsx  one card per buyer: scan crate codes, "Packing done", reopen
├── FieldLoadingPage.tsx  load the hub's trucks: scan each crate onto the truck, take off, "Truck left"
├── FieldFarmersPage.tsx  search, register and edit the hub's farmers (FieldFarmerFormModal) and their crops
└── FieldDeliveriesPage.tsx  the driver's route: pick up, deliver (CompleteDeliveryModal: accepted quantities,
                          photo at the door, GPS position)
```

**The camera needs https.** Phones only open the camera on an `https://` site (or `localhost`). On a test phone over plain `http://` the "Scan with camera" dialog says the camera could not be opened; typing the code, or a USB/Bluetooth scanner that types into the code box, still works.

## How a page works

Every list page follows the same pattern (see `pages/categories/` for the smallest example):

```tsx
// Load: typed path, typed response. Cached and shared by every component that asks for the same thing.
const categories = api.useQuery("get", "/admin/categories");

// Change: a mutation per endpoint. Path parameters and body are type-checked.
const updateCategory = api.useMutation("put", "/admin/categories/{categoryId}");
await updateCategory.mutateAsync({ params: { path: { categoryId } }, body: values });

// Then reload every list that shows categories.
await queryClient.invalidateQueries({ queryKey: ["get", "/admin/categories"] });
```

- **Errors:** wrap `mutateAsync` in `try/catch` and show `message.error(getErrorMessage(error))`. The API's message (e.g. "A category named 'Fruit' already exists.") is shown as is.
- **Forms** are Ant Design `Form`s in a `Modal`. The form's type is the API's request type (`Schema<"SaveCategoryRequest">`), so a renamed field is a compile error.
- **Roles:** hide buttons the user can't use (`isAdmin(useSession())`). The API checks roles too, so hiding is for convenience, not security.
- **Times:** the API sends UTC. Always show them with `formatDateTime` (Bangladesh time), never `new Date().toLocaleString()`.

## Adding a page

1. Create `src/pages/<area>/<Name>Page.tsx` (copy `CategoriesPage.tsx`), and a `<Name>FormModal.tsx` if it creates or edits. Start it with `<PageHeader>`, and take colours from `theme.ts` instead of writing hex codes.
2. Add the route in `App.tsx` and the menu item in `layout/AdminLayout.tsx` (inside the `isAdmin` block if only Admins may use it).
3. If the page needs a new or changed endpoint, change the backend first, then regenerate the client (`npm run api-client:update` in the repo root, with the API running) and commit `openapi.json` and `schema.ts` with it.
4. `npm run build` and `npm run lint` must pass.

## Login and tokens

- After login the session (user, access token, refresh token) is kept in `localStorage`, so a reload keeps you logged in. Anything there can be read by scripts on the page: never add third-party scripts (analytics, chat widgets) to this app.
- The access token lives 15 minutes. `api.ts` refreshes it 30 seconds before it expires; parallel requests share one refresh, because each refresh token works only once.
- A 401 from the API (token revoked, user blocked) logs the user out.
- Only Ops and Admin can log in here. Users and Settings are visible to Admins only.
