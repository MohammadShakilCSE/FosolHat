import { BrowserRouter, Navigate, Route, Routes } from "react-router";
import { LoginPage } from "./auth/LoginPage";
import { RequireTeamMember } from "./auth/RequireTeamMember";
import { AdminLayout } from "./layout/AdminLayout";
import { CategoriesPage } from "./pages/categories/CategoriesPage";
import { CycleSchedulesPage } from "./pages/cycles/CycleSchedulesPage";
import { CyclesPage } from "./pages/cycles/CyclesPage";
import { FarmersPage } from "./pages/farmers/FarmersPage";
import { HomePage } from "./pages/HomePage";
import { HubsPage } from "./pages/hubs/HubsPage";
import { OrdersPage } from "./pages/orders/OrdersPage";
import { OrganizationsPage } from "./pages/organizations/OrganizationsPage";
import { PriceListsPage } from "./pages/price-lists/PriceListsPage";
import { ProductsPage } from "./pages/products/ProductsPage";
import { SettingsPage } from "./pages/settings/SettingsPage";
import { UsersPage } from "./pages/users/UsersPage";

/** Every URL of the app. Pages under /admin need an Ops or Admin login. (/field comes later.) */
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
          <Route path="hubs" element={<HubsPage />} />
          <Route path="farmers" element={<FarmersPage />} />
          <Route path="cycles" element={<CyclesPage />} />
          <Route path="cycle-schedules" element={<CycleSchedulesPage />} />
          <Route path="users" element={<UsersPage />} />
          <Route path="settings" element={<SettingsPage />} />
        </Route>
        <Route path="*" element={<Navigate to="/admin" replace />} />
      </Routes>
    </BrowserRouter>
  );
}