import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, ProtectedRoute } from './auth/AuthContext';
import { AdminLayout } from './components/AdminLayout';
import { GlobalProvider } from './i18n/globalContext';
import { AdminDashboardPage, AdminLoginPage, RegisterCompanyPage } from './pages/AuthAndDashboardPages';
import { AdminGlobalV2Page } from './pages/GlobalV2Pages';
import {
  AdminAuditLogsPage,
  AdminDeliveriesPage,
  AdminInvoicesPage,
  AdminNotificationsPage,
  AdminPaymentsAndCodPage,
  AdminRatesPage,
  AdminReportsPage,
  AdminSettingsPage,
} from './pages/DeliveryBillingAndAdminPages';
import { BranchesPage, CompanyPage, CustomersPage, RolesPage, UsersPage } from './pages/OrgAndCustomerPages';
import { AdminBookShipmentPage, AdminPickupsPage, AdminShipmentsPage } from './pages/ShipmentAndPickupPages';
import {
  AdminBagsPage,
  AdminDispatchPage,
  AdminDriversPage,
  AdminManifestsPage,
  AdminTransitPage,
  AdminVehiclesPage,
  AdminWarehousePage,
} from './pages/WarehouseAndDispatchPages';
import './styles/tokens.css';

const queryClient = new QueryClient();

export function App() {
  return (
    <GlobalProvider>
      <QueryClientProvider client={queryClient}>
        <AuthProvider>
          <BrowserRouter>
            <Routes>
              <Route path="/login" element={<AdminLoginPage />} />
              <Route path="/register-company" element={<RegisterCompanyPage />} />
              <Route
                element={
                  <ProtectedRoute>
                    <AdminLayout />
                  </ProtectedRoute>
                }
              >
                <Route path="/" element={<AdminDashboardPage />} />
                <Route path="/book" element={<AdminBookShipmentPage />} />
                <Route path="/shipments" element={<AdminShipmentsPage />} />
                <Route path="/pickups" element={<AdminPickupsPage />} />
                <Route path="/warehouse" element={<AdminWarehousePage />} />
                <Route path="/bags" element={<AdminBagsPage />} />
                <Route path="/manifests" element={<AdminManifestsPage />} />
                <Route path="/dispatch" element={<AdminDispatchPage />} />
                <Route path="/transit" element={<AdminTransitPage />} />
                <Route path="/deliveries" element={<AdminDeliveriesPage />} />
                <Route path="/customers" element={<CustomersPage />} />
                <Route path="/vehicles" element={<AdminVehiclesPage />} />
                <Route path="/drivers" element={<AdminDriversPage />} />
                <Route path="/rates" element={<AdminRatesPage />} />
                <Route path="/invoices" element={<AdminInvoicesPage />} />
                <Route path="/payments" element={<AdminPaymentsAndCodPage />} />
                <Route path="/reports" element={<AdminReportsPage />} />
                <Route path="/company" element={<CompanyPage />} />
                <Route path="/branches" element={<BranchesPage />} />
                <Route path="/users" element={<UsersPage />} />
                <Route path="/roles" element={<RolesPage />} />
                <Route path="/notifications" element={<AdminNotificationsPage />} />
                <Route path="/global" element={<AdminGlobalV2Page />} />
                <Route path="/settings" element={<AdminSettingsPage />} />
                <Route path="/audit-logs" element={<AdminAuditLogsPage />} />
              </Route>
              <Route path="*" element={<Navigate to="/" replace />} />
            </Routes>
          </BrowserRouter>
        </AuthProvider>
      </QueryClientProvider>
    </GlobalProvider>
  );
}

export default App;
