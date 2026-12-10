import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { LoginPage } from "./auth/LoginPage";
import { RequireFieldUser } from "./auth/RequireFieldUser";
import { RequireTeamMember } from "./auth/RequireTeamMember";
import { FieldFarmersPage } from "./field/FieldFarmersPage";
import { FieldHomePage } from "./field/FieldHomePage";
import { FieldLayout } from "./field/FieldLayout";
import { FieldLoadingPage } from "./field/FieldLoadingPage";
import { FieldPackingPage } from "./field/FieldPackingPage";
import { AdminLayout } from "./layout/AdminLayout";
import { AllocationsPage } from "./pages/allocations/AllocationsPage";
import { CategoriesPage } from "./pages/categories/CategoriesPage";
import { CycleSchedulesPage } from "./pages/cycles/CycleSchedulesPage";
import { ComplaintReportPage } from "./pages/complaints/ComplaintReportPage";
import { ComplaintsPage } from "./pages/complaints/ComplaintsPage";
import { CyclesPage } from "./pages/cycles/CyclesPage";
import { DeliveriesPage } from "./pages/deliveries/DeliveriesPage";
import { ShipmentsPage } from "./pages/shipments/ShipmentsPage";
import { FarmersPage } from "./pages/farmers/FarmersPage";
import { HomePage } from "./pages/HomePage";
import { HubsPage } from "./pages/hubs/HubsPage";
import { NotificationsPage } from "./pages/notifications/NotificationsPage";
import { ReportsPage } from "./pages/reports/ReportsPage";
import { AgedDebtPage } from "./pages/aged-debt/AgedDebtPage";
import { InvoicePrintPage } from "./pages/invoices/InvoicePrintPage";
import { ShipmentPrintPage } from "./pages/shipments/ShipmentPrintPage";
import { InvoicesPage } from "./pages/invoices/InvoicesPage";
import { OnlineTopUpsPage } from "./pages/online-top-ups/OnlineTopUpsPage";
import { OrdersPage } from "./pages/orders/OrdersPage";
import { PayoutsPage } from "./pages/payouts/PayoutsPage";
import { OrganizationsPage } from "./pages/organizations/OrganizationsPage";
import { FarmBoxesPage } from "./pages/farm-boxes/FarmBoxesPage";
import { PriceListsPage } from "./pages/price-lists/PriceListsPage";
import { ProductsPage } from "./pages/products/ProductsPage";
import { SettingsPage } from "./pages/settings/SettingsPage";
import { UsersPage } from "./pages/users/UsersPage";
import { WalletsPage } from "./pages/wallets/WalletsPage";

/** Every URL of the app. Pages under /admin need an Ops or Admin login; pages under /field a HubAgent or Driver login. */
export function AppRoutes() {
  return (
    <BrowserRouter>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route
          path="/admin"
          element={
            <RequireTeamMember>
              <AdminLayout />
            </RequireTeamMember>
          }
        >
          <Route index element={<HomePage />} />
          <Route path="products" element={<ProductsPage />} />
          <Route path="categories" element={<CategoriesPage />} />
          <Route path="price-lists" element={<PriceListsPage />} />
          <Route path="orders" element={<OrdersPage />} />
          <Route path="organizations" element={<OrganizationsPage />} />
          <Route path="farm-boxes" element={<FarmBoxesPage />} />
          <Route path="hubs" element={<HubsPage />} />
          <Route path="farmers" element={<FarmersPage />} />
          <Route path="allocations" element={<AllocationsPage />} />
          <Route path="deliveries" element={<DeliveriesPage />} />
          <Route path="shipments" element={<ShipmentsPage />} />
          <Route path="wallets" element={<WalletsPage />} />
          <Route path="payouts" element={<PayoutsPage />} />
          <Route path="online-top-ups" element={<OnlineTopUpsPage />} />
          <Route path="invoices" element={<InvoicesPage />} />
          <Route path="aged-debt" element={<AgedDebtPage />} />
          <Route path="reports" element={<ReportsPage />} />
          <Route path="notifications" element={<NotificationsPage />} />
          <Route path="complaints" element={<ComplaintsPage />} />
          <Route path="complaint-report" element={<ComplaintReportPage />} />
          <Route path="cycles" element={<CyclesPage />} />
          <Route path="cycle-schedules" element={<CycleSchedulesPage />} />
          <Route path="users" element={<UsersPage />} />
          <Route path="settings" element={<SettingsPage />} />
        </Route>
        {/* Outside AdminLayout: pages with only the sheet to print, so the menu isn't printed. */}
        <Route
          path="/print/invoices/:invoiceId"
          element={
            <RequireTeamMember>
              <InvoicePrintPage />
            </RequireTeamMember>
          }
        />
        <Route
          path="/print/shipments/:shipmentId"
          element={
            <RequireTeamMember>
              <ShipmentPrintPage />
            </RequireTeamMember>
          }
        />
        <Route
          path="/field"
          element={
            <RequireFieldUser>
              <FieldLayout />
            </RequireFieldUser>
          }
        >
          <Route index element={<FieldHomePage />} />
          <Route path="packing" element={<FieldPackingPage />} />
          <Route path="loading" element={<FieldLoadingPage />} />
          <Route path="farmers" element={<FieldFarmersPage />} />
        </Route>
        <Route path="*" element={<Navigate to="/admin" replace />} />
      </Routes>
    </BrowserRouter>
  );
}