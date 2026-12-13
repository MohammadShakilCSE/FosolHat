# Fulfillment module

## What it does

**Getting the food to the buyer.** After the cut-off, every locked order becomes a **delivery**:

1. **Ops** create the week's deliveries and choose, for each one, the **hub** that packs it and the **driver** who delivers it (admin page "Deliveries").
2. The **hub agent** packs it into crates. Each crate has a pre-printed **QR sticker**: the agent scans (or types) its code, then presses "Packing done" (field app, Packing tab).
3. **Shipments** (optional, for hubs outside Dhaka): ops create a **truck run** for the hub (admin page "Shipments"). The **hub agent** loads it by **scanning every crate** as it goes on the truck (field app, Loading tab), or ops load it from the admin page. When the truck **leaves**, its buyers get an SMS ([Notifications](notifications.md)); at the Dhaka depot ops mark it **arrived**. A delivery on a truck can only be picked up after the truck arrived. Ops can print a **loading list** for each truck.
4. The **driver** sees their route, marks the delivery **picked up**, and at the buyer's door records **who received it** and **how much of each product the buyer accepted** (field app for drivers).
5. **Traceability:** ops can see where each product of a delivery came from: the farmers whose harvest of it was accepted at the delivery's hub that week ([Supply](supply.md) weighings). One farmer means certain; several means one or more of them, because crates aren't linked to individual weighings. Used to follow up complaints.
6. **Proof of delivery:** the driver takes a **photo at the door** and the phone sends its **GPS position** with the hand-over. Ops see both on the delivery (photo, and a Google Maps link).

The buyer pays for the accepted quantities only (`DeliveredTotal`). [Money](money.md) charges it to the buyer's wallet once the delivery is delivered: it reads delivered orders through `IDeliveryLookup`.

Status: `Pending` (packing) → `Packed` → `OutForDelivery` → `Delivered`.

## Entities and rules

### Delivery (`Domain/Fulfillment/Delivery.cs`)

| Field | Meaning |
|---|---|
| `CycleId`, `OrderId` | The cycle and the locked order (Ordering). **One delivery per order** (unique `order_id`) |
| `OrganizationId`, `OrganizationName`, `ContactPhone`, `DeliveryAddress`, `Area` | The buyer, **copied in** from Identity when the delivery is created |
| `DeliverySlot` | `Morning` (6–10 am) or `Afternoon` (2–8 pm), copied from the order. Lists and the driver's route show morning deliveries first, then by area |
| `HubId` | The hub that packs it (Supply), or null until ops choose one |
| `DriverUserId` | The driver (Identity user with the Driver role), or null |
| `ShipmentId` | The truck run it travels on to Dhaka, or null (picked up at the hub) |
| `Status` | `Pending`, `Packed`, `OutForDelivery`, `Delivered` |
| `Lines` | `DeliveryLine`: product id and names, `Unit`, `OrderedQuantity`, `UnitPrice` (copied from the order), `AcceptedQuantity` (null before delivery) |
| `Crates` | `Crate`: `QrCode` (capital letters), `CycleId`, `PackedByUserId`, `PackedAt` |
| `ReceiverName`, `Note` | Filled in at delivery |
| `ProofPhotoFileName` | The driver's photo at the door (a private file, see below), or null |
| `DeliveredLatitude`, `DeliveredLongitude` | Where the driver's phone was at hand-over (degrees, 6 decimals), or null when the driver didn't share it |
| `PackedAt`, `PickedUpAt`, `DeliveredAt`, `CreatedAt`, `UpdatedAt` | UTC |

Computed: `OrderedTotal` (Σ ordered × price) and `DeliveredTotal` (Σ accepted × price, null before delivery), each line rounded to 2 decimals.

Rules:

- **Creating** (`DeliveryService.GenerateAsync`): one delivery for each locked order of the cycle that has none yet, so it is **safe to run again**. Orders are read through `IOrderLookup`, buyers' addresses through `IOrganizationLookup` (both in `Application/Common`).
- **Assigning** (`Delivery.Assign`): the hub must be open (`hub.inactive`) and the driver an active user with the Driver role (`delivery.driver_not_driver`). The **hub can't change once packed** (`delivery.already_packed`); the driver can change until pick-up. Nothing can change after pick-up (`delivery.already_picked_up`).
- **Crates** (`AddCrate`, `RemoveCrate`): codes are 3–50 letters, digits or dashes, stored in capitals (`crate.invalid_code`). Stickers are reused every week, so a code is unique **per cycle**: the same code on another buyer's delivery that week is refused (`crate.in_use`, plus a unique index on `(cycle_id, qr_code)`). Crates can only change while packing (`delivery.already_packed`).
- **Packing done** (`MarkPacked`) needs at least one crate (`delivery.no_crates`). **Reopen** (`ReopenPacking`) goes back to packing until the driver picks it up.
- **Pick-up** (`PickUp`) only when packed (`delivery.not_packed`). A delivery on a truck only after that truck **arrived** (`delivery.shipment_not_arrived`). **Reopening** a delivery that is on a truck is refused (`delivery.on_shipment`): take it off the truck first.
- **Delivering** (`Complete`): only after pick-up (`delivery.not_out_for_delivery`); a receiver name of 2–100 characters (`delivery.receiver_required`); an accepted quantity for **every** product (`delivery.line_missing`), between 0 and the ordered quantity (`delivery_line.invalid_quantity`), whole for pieces and dozens (`delivery_line.whole_units_only`).
- **Proof photo** (`SetProofPhoto`): only after pick-up (`delivery.not_out_for_delivery`); it can also be added or retaken after delivery, and the old file is deleted. JPEG, PNG or WebP up to 5 MB, checked by the file's first bytes and saved as a clean copy without metadata (see [Catalog](catalog.md); `delivery.photo_invalid`, `delivery.photo_too_large`). With the setting **`fulfillment.proof_photo_required`** on (default off), completing needs a photo first (`delivery.photo_required`).
- **GPS position** at hand-over: optional (the driver may refuse the browser's question); latitude and longitude are sent together (`delivery.location_incomplete`) and must be on Earth (`delivery.invalid_location`). Rounded to 6 decimals (about 10 cm).
- **Photos are private:** they show buyers' doors, so they are kept outside the public files (`DeliveryPhotos:Folder` in appsettings, default `private-uploads/deliveries`) and served only through the API to the delivery's driver and to ops.
- Agents only see and pack **their hub's** deliveries (`delivery.not_in_your_hub`, 403; `field.no_hub` without a hub). Drivers only handle **their own** (`delivery.not_yours`, 403).

### Shipment (`Domain/Fulfillment/Shipment.cs`)

One truck run from a hub to the Dhaka depot.

| Field | Meaning |
|---|---|
| `CycleId`, `HubId` | The week and the hub the truck leaves from |
| `VehicleNumber`, `TruckDriverName`, `TruckDriverPhone` | The truck and who drives it (often a hired driver, not an app user) |
| `Status` | `Loading` → `InTransit` → `Arrived` |
| `DispatchedAt`, `ArrivedAt`, `CreatedAt`, `UpdatedAt` | UTC |

Rules:

- Truck details are required: number plate 2–50 characters (`shipment.vehicle_required`), driver's name 2–100 (`shipment.driver_required`), phone 5–20 (`shipment.driver_phone_required`). The hub must be open (`hub.inactive`).
- **Loading** (`Shipment.Load`): only **packed** deliveries (`delivery.not_packed`) of the **same hub** (`shipment.wrong_hub`) and **cycle** (`shipment.wrong_cycle`), and not already on a truck (`delivery.already_on_shipment`). "Load all packed" loads every packed delivery of the hub and cycle that isn't on a truck. **Unloading** only takes off a delivery that is on this truck (`shipment.delivery_not_on_it`).
- **Loading by crate scan** (`Shipment.LoadCrate`, field app): the crate must belong to the delivery (`crate.not_found`). The first scanned crate of a delivery loads the delivery (same checks as `Load`); each crate then gets `Crate.LoadedAt`. Scanning a crate twice is fine (the first time is kept). Taking a delivery off clears its crates' `LoadedAt`. Dispatch doesn't require every crate to be scanned: the field app warns about unscanned crates, and the loading list ticks a buyer only when all their crates were scanned.
- Loading, unloading and changing the truck only while `Loading` (`shipment.already_dispatched`).
- **Dispatch** needs at least one delivery (`shipment.empty`). **Arrive** only when `InTransit` (`shipment.not_in_transit`).
- **Delete** a truck created by mistake: only while loading and empty (`shipment.not_empty`).
- Shipments are optional: deliveries without one are picked up at their hub, as before.

## API

### Admin (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/deliveries?cycleId=&hubId=` | A cycle's deliveries (optionally one hub's), by area and buyer |
| GET | `/admin/deliveries/{deliveryId}/photo` | The driver's photo at the door (image file) |
| POST | `/admin/deliveries/generate` | Body `{ cycleId }`. Creates the missing deliveries. Returns `{ created }` |
| PUT | `/admin/deliveries/{deliveryId}/assignment` | Body `{ hubId, driverUserId }` (null = not chosen). Returns the delivery |
| GET | `/admin/deliveries/{deliveryId}/sources` | Where each product came from: `{ deliveryId, hubId, products: [{ productId, names, unit, farmers: [{ farmerName, farmerPhone, village, gradeAQuantity, gradeBQuantity, lastWeighedAt, allocationId, photoHarvestLogId }] }] }`. Farmers largest quantity first; empty when nothing was weighed at the hub, or no hub was chosen |
| GET | `/admin/deliveries/drivers` | Active users with the Driver role: `{ userId, phoneNumber }` |

### Shipments (`[Authorize(Roles = OpsOrAdmin)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/admin/shipments?cycleId=&hubId=` | A cycle's trucks (optionally one hub's), oldest first, with the deliveries and crate codes on each (`crateCodes`, and `loadedCrateCodes` scanned onto the truck) |
| GET | `/admin/shipments/{shipmentId}` | One truck (the printed loading list uses it) |
| POST | `/admin/shipments` | Body `{ cycleId, hubId, vehicleNumber, truckDriverName, truckDriverPhone }`. 201 with the shipment |
| PUT | `/admin/shipments/{shipmentId}` | Body `{ vehicleNumber, truckDriverName, truckDriverPhone }`, while loading |
| DELETE | `/admin/shipments/{shipmentId}` | Only while loading and empty. 204 |
| POST | `/admin/shipments/{shipmentId}/deliveries` | Body `{ deliveryId }`. Loads one packed delivery |
| POST | `/admin/shipments/{shipmentId}/load-packed` | Loads every packed delivery of the hub and cycle that isn't on a truck |
| DELETE | `/admin/shipments/{shipmentId}/deliveries/{deliveryId}` | Takes a delivery off |
| POST | `/admin/shipments/{shipmentId}/dispatch` | The truck left the hub (its buyers get an SMS) |
| POST | `/admin/shipments/{shipmentId}/arrive` | The truck reached Dhaka |

`DeliveryDto` has `shipmentId` and `shipmentStatus` (null when not on a truck), so the driver's app knows whether the delivery can be picked up yet.

### Field: hub agents (`[Authorize(Roles = HubAgent)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/field/packing-list?cycleId=` | The hub's deliveries. Without `cycleId`: the cycle of the hub's latest delivery (empty list if none) |
| POST | `/field/packing-list/{deliveryId}/crates` | Body `{ qrCode }`. Adds a crate |
| DELETE | `/field/packing-list/{deliveryId}/crates/{qrCode}` | Removes a crate |
| POST | `/field/packing-list/{deliveryId}/packed` | Packing done |
| POST | `/field/packing-list/{deliveryId}/reopen` | Back to packing |
| GET | `/field/loading` | `{ cycleId, trucks, waiting }`: the hub's trucks of its latest cycle and the packed deliveries not on a truck yet |
| POST | `/field/loading/{shipmentId}/crates` | Body `{ qrCode }`. A crate scanned at the truck: loads its delivery if needed and marks the crate loaded. Returns the truck |
| DELETE | `/field/loading/{shipmentId}/deliveries/{deliveryId}` | Takes a delivery off the truck. Returns the truck |
| POST | `/field/loading/{shipmentId}/dispatch` | The truck left (its buyers get an SMS). Returns the truck |

The loading endpoints only accept trucks of the agent's own hub (`shipment.not_in_your_hub`).

### Field: drivers (`[Authorize(Roles = Driver)]`)

| Method | Path | What it does |
|---|---|---|
| GET | `/field/deliveries` | The driver's deliveries not yet delivered, plus those delivered in the last 12 hours |
| POST | `/field/deliveries/{deliveryId}/pick-up` | Takes the packed crates |
| POST | `/field/deliveries/{deliveryId}/complete` | Body below. Hands it over |
| POST | `/field/deliveries/{deliveryId}/photo` | multipart/form-data, field `photo`. Adds or replaces the photo at the door |
| GET | `/field/deliveries/{deliveryId}/photo` | The photo (image file) |

Every change returns the delivery (`DeliveryDto`). Example of a hand-over where the buyer refused 1.5 kg of tomatoes:

```json
POST /field/deliveries/01a2.../complete
{
  "receiverName": "Rahim",
  "lines": [
    { "productId": "0193...", "acceptedQuantity": 8.5 },
    { "productId": "0194...", "acceptedQuantity": 5 }
  ],
  "note": "1.5 kg tomatoes soft",
  "latitude": 23.793561,
  "longitude": 90.404412
}
```

## Error codes

| Code (`title` in the response) | HTTP | Meaning |
|---|---|---|
| `cycle.not_found` | 404 | Creating deliveries for a cycle that doesn't exist |
| `delivery.not_found` | 404 | No delivery with this id |
| `hub.not_found` / `hub.inactive` | 404 / 409 | Assigning a hub that doesn't exist / is closed |
| `delivery.driver_not_found` / `delivery.driver_not_driver` | 404 / 409 | Assigning a user who doesn't exist / isn't an active driver |
| `delivery.already_packed` | 409 | Changing crates or the hub after packing is done |
| `delivery.already_picked_up` | 409 | Assigning after pick-up |
| `crate.invalid_code` | 409 | Not 3–50 letters, digits or dashes |
| `crate.already_added` / `crate.not_found` | 409 | Adding a crate twice / removing one that isn't there, or scanning at the truck a code no delivery of the week has |
| `crate.in_use` | 409 | The crate is on another buyer's delivery this cycle |
| `delivery.no_crates` | 409 | "Packing done" without crates |
| `delivery.not_packed` | 409 | Picking up (or reopening) a delivery that isn't packed |
| `delivery.not_out_for_delivery` | 409 | Completing (or adding a photo) before pick-up |
| `delivery.shipment_not_arrived` | 409 | Picking up a delivery whose truck hasn't reached Dhaka |
| `delivery.on_shipment` | 409 | Reopening packing of a delivery that is on a truck |
| `delivery.already_on_shipment` | 409 | Loading a delivery that is already on a truck |
| `shipment.not_found` | 404 | No shipment with this id |
| `shipment.vehicle_required` / `shipment.driver_required` / `shipment.driver_phone_required` | 409 | Truck details missing or too long |
| `shipment.wrong_hub` / `shipment.wrong_cycle` | 409 | Loading another hub's or another week's delivery |
| `shipment.delivery_not_on_it` | 409 | Taking off a delivery that isn't on this truck |
| `shipment.already_dispatched` | 409 | Changing a truck that has left |
| `shipment.empty` | 409 | Dispatching an empty truck |
| `shipment.not_in_transit` | 409 | Arriving a truck that isn't on the way |
| `shipment.not_empty` | 409 | Deleting a truck with deliveries on it |
| `delivery.photo_required` | 409 | Completing without a photo while `fulfillment.proof_photo_required` is on |
| `delivery.photo_invalid` / `delivery.photo_too_large` | 400 | Not a JPEG, PNG or WebP image / over 5 MB |
| `delivery.no_photo` | 404 | Reading the photo of a delivery that has none |
| `delivery.location_incomplete` | 400 | Only one of latitude and longitude sent |
| `delivery.invalid_location` | 409 | A position that isn't on Earth |
| `delivery.receiver_required` | 409 | Receiver name missing or too long |
| `delivery.line_missing` / `delivery_line.not_found` | 409 | A product without an accepted quantity / a product that isn't in the delivery |
| `delivery_line.invalid_quantity` / `delivery_line.whole_units_only` | 409 | Below 0, above the ordered quantity, or too many decimals / not whole for pieces and dozens |
| `delivery.not_in_your_hub` | 403 | An agent touching another hub's delivery |
| `shipment.not_in_your_hub` | 403 | An agent loading another hub's truck |
| `delivery.not_yours` | 403 | A driver touching another driver's delivery |
| `field.no_hub` | 403 | The agent hasn't been added to a hub |
| *(validation)* | 400 | A field missing or too long (receiver name, note, crate code) |
| *(no body)* | 401 / 403 | No valid access token / wrong role |

## Database

Schema **`fulfillment`**. Migrations are in `FosolHat.Infrastructure/Fulfillment/Migrations/` (`InitialFulfillment`, `AddProofOfDelivery`, `AddShipments`, `AddDeliverySlot`, `CrateLoadedAt`), and the history table is `fulfillment.__ef_migrations_history`.

| Table | Columns | Keys and indexes |
|---|---|---|
| `fulfillment.deliveries` | `id`, `cycle_id`, `order_id`, `organization_id`, `organization_name`, `contact_phone`, `delivery_address`, `area`, `delivery_slot` (text), `hub_id`, `driver_user_id`, `shipment_id` (nullable), `status` (text), `receiver_name`, `note`, `proof_photo_file_name` (nullable), `delivered_latitude`, `delivered_longitude` (9,6, nullable), `packed_at`, `picked_up_at`, `delivered_at` (nullable), `created_at`, `updated_at`, `xmin` (row version) | PK `id`; **unique** `order_id`; index (`cycle_id`, `hub_id`); index `driver_user_id`; no foreign keys to other schemas |
| `fulfillment.shipments` | `id`, `cycle_id`, `hub_id`, `vehicle_number`, `truck_driver_name`, `truck_driver_phone`, `status` (text), `dispatched_at`, `arrived_at` (nullable), `created_at`, `updated_at`, `xmin` (row version) | PK `id`; index (`cycle_id`, `hub_id`); FK `deliveries.shipment_id → shipments.id` (restrict) |
| `fulfillment.delivery_lines` | `id`, `delivery_id`, `product_id`, `product_name_bn`, `product_name_en`, `unit`, `ordered_quantity` (12,3), `unit_price` (12,2), `accepted_quantity` (12,3, nullable) | PK `id`; FK `delivery_id → deliveries.id` (cascade) |
| `fulfillment.crates` | `id`, `delivery_id`, `cycle_id`, `qr_code`, `packed_by_user_id`, `packed_at`, `loaded_at` (nullable: scanned onto the truck) | PK `id`; FK `delivery_id → deliveries.id` (cascade); **unique** (`cycle_id`, `qr_code`) |

## Files

All paths are under `backend/src/`.

| File | Purpose |
|---|---|
| `FosolHat.Domain/Fulfillment/Delivery.cs`, `DeliveryLine.cs`, `Crate.cs`, `DeliveryStatus.cs`, `DeliveryBuyer.cs`, `DeliveryOrderLine.cs`, `DeliveryLocation.cs`, `Shipment.cs`, `ShipmentStatus.cs` | The business objects and their rules |
| `FosolHat.Application/Fulfillment/Dtos/DeliveryDtos.cs` | Request and response shapes |
| `FosolHat.Application/Fulfillment/Interfaces/IDeliveryRepository.cs`, `IFulfillmentUnitOfWork.cs` | Interfaces the services use |
| `FosolHat.Application/Fulfillment/Services/IDeliveryService.cs`, `DeliveryService.cs` | Ops: create, assign, list drivers |
| `FosolHat.Application/Fulfillment/Services/IPackingService.cs`, `PackingService.cs` | Hub agents: packing list, crates, packing done, reopen |
| `FosolHat.Application/Fulfillment/Services/IDriverService.cs`, `DriverService.cs` | Drivers: route, pick-up, hand-over |
| `FosolHat.Application/Fulfillment/Services/IShipmentService.cs`, `ShipmentService.cs`, `Dtos/ShipmentDtos.cs`, `Interfaces/IShipmentRepository.cs` | Ops: truck runs |
| `FosolHat.Application/Fulfillment/Services/IFieldLoadingService.cs`, `FieldLoadingService.cs` | Hub agents: loading their hub's trucks by crate scan, dispatch |
| `FosolHat.Application/Fulfillment/Services/ShipmentDtoBuilder.cs` | Builds `ShipmentDto`s with hub names and deliveries (shared by the two shipment services) |
| `FosolHat.Application/Fulfillment/Services/DeliveryPhotos.cs`, `Interfaces/IDeliveryPhotoStorage.cs` | Checking, saving and reading proof photos (shared by the driver and admin services) |
| `FosolHat.Application/Fulfillment/FulfillmentRuntimeSettings.cs` | `fulfillment.proof_photo_required` |
| `FosolHat.Infrastructure/Fulfillment/LocalDeliveryPhotoStorage.cs`, `DeliveryPhotoSettings.cs` | Photos as files in a private folder (replace with private object storage when there are several servers) |
| `FosolHat.Application/Fulfillment/Services/ITraceabilityService.cs`, `TraceabilityService.cs`, `Dtos/TraceabilityDtos.cs` | Ops: a delivery's products traced to farmers (reads Supply through `IHarvestSourceLookup`) |
| `FosolHat.Application/Fulfillment/Services/DeliveryDtoBuilder.cs` | Builds `DeliveryDto`s with hub names and driver phone numbers (shared by the three services) |
| `FosolHat.Application/Common/IOrderLookup.cs`, `IHubLookup.cs` | How Fulfillment reads locked orders (implemented by Ordering) and hubs (implemented by Supply) |
| `FosolHat.Application/Common/IOrganizationLookup.cs`, `IUserLookup.cs` | Buyers' addresses and drivers (implemented by Identity) |
| `FosolHat.Infrastructure/Fulfillment/DeliveryLookup.cs` | Implements `IDeliveryLookup` (`Application/Common`): how Money reads delivered orders to charge them, how Notifications reads picked-up deliveries and deliveries on trucks that left (`ListOnDispatchedTrucksAsync`) to SMS buyers, how Support reads a buyer's delivered products for complaints and the deliveries of a period for the complaint report rates (`ListPlacesAsync`, `ListDeliveredBetweenAsync`), how Ordering shows delivery progress on the buyer's orders (`ListForOrdersAsync`), and how Money's cycle report reads a cycle's delivered products (`ListDeliveredForCycleAsync`) |
| `FosolHat.Infrastructure/Fulfillment/FulfillmentDbContext.cs` | EF Core context for schema `fulfillment`; also the unit of work |
| `FosolHat.Infrastructure/Fulfillment/DeliveryRepository.cs`, `ShipmentRepository.cs`, `*Configuration.cs` | Queries and tables |
| `FosolHat.Api/Controllers/Fulfillment/AdminDeliveriesController.cs`, `AdminShipmentsController.cs`, `FieldPackingController.cs`, `FieldLoadingController.cs`, `FieldDeliveriesController.cs` | The endpoints above |

Registration: services in `FosolHat.Application/DependencyInjection.cs`; DbContext, unit of work and repository in `FosolHat.Infrastructure/DependencyInjection.cs`.

Tests: `backend/tests/FosolHat.Domain.Tests/Fulfillment/DeliveryTests.cs` and `backend/tests/FosolHat.Application.Tests/Fulfillment/` (`DeliveryServiceTests`, `PackingServiceTests`, `DriverServiceTests`, `ShipmentServiceTests`, `FieldLoadingServiceTests`, `TraceabilityServiceTests`); entity tests also in `ShipmentTests.cs`.

Frontend (admin app, `apps/admin/src/`):

- `pages/deliveries/`: pick a cycle (and hub), "Create deliveries", counts per status, the table (open a row for address, crates, accepted quantities, the photo in `DeliveryPhotoModal`, a map link and "Where it came from" in `DeliverySources`, also used by the complaints page), and `AssignDeliveryModal` (drivers searchable by phone number).
- `pages/shipments/`: `ShipmentsPage` (cycle and hub, "New truck"), `ShipmentCard` (load one or all packed, take off, "Truck left", "Arrived in Dhaka", "Loading list"; scanned crates are green), `ShipmentFormModal`, and `ShipmentPrintPage` at `/print/shipments/:shipmentId` (A4 loading list: buyers, crate codes, a tick box, signature lines for the hub agent, truck driver and depot). The deliveries table shows the truck's status next to packed deliveries.
- `field/FieldPackingPage.tsx`: the hub agent's Packing tab.
- `field/CameraScanButton.tsx`: "Scan with camera" on the Packing and Loading tabs. Opens the back camera ([qr-scanner](https://github.com/nimiq/qr-scanner)) and sends every sticker it reads to the same endpoint as the typed code box (the same code is ignored for 3 seconds; the phone buzzes on each read). The camera stays open for the next crate until "Done". Needs https (or localhost).
- `field/FieldLoadingPage.tsx`: the hub agent's Loading tab. One card per truck still loading: scan box, "crates scanned: x of y", each buyer's crates (green when scanned), "Take off", and "Truck left" (warns about unscanned crates). Below: the packed deliveries waiting for a truck and the trucks that already left.
- `field/FieldDeliveriesPage.tsx` and `CompleteDeliveryModal.tsx`: the driver's page at `/field` (the login page sends drivers there). A delivery on a truck that hasn't arrived shows "On the truck" instead of the pick-up button. The modal opens the back camera for the photo (sent at once) and asks the phone for its position.

## What's next

- **Proof of delivery, more:** the buyer's signature. Clean up photos after some months.
- **Shipments, more:** an SMS to the buyer when the truck arrives in Dhaka is not needed yet (the driver's "on the way" follows soon); hub agents creating the truck themselves.
- **Exact traceability:** linking each crate to the weighings packed into it, so a product with several farmers points to one. Today the hub agent would have to record it at packing; worth it only if complaints show the need.

More detail: [docs/architecture.md](../architecture.md), sections 4.3, 4.4 and 5.
