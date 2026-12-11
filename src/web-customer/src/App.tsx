import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, ProtectedRoute } from './auth/AuthContext';
import { CustomerLayout } from './components/CustomerLayout';
import { GlobalProvider } from './i18n/globalContext';
import {
  AddressBookPage,
  BookAndRatePage,
  CustomerDashboardPage,
  CustomerInvoicesPage,
  CustomerShipmentDetailPage,
  CustomerShipmentsPage,
  CustomerSupportAndNotificationsPage,
} from './pages/CustomerPortalPages';
import { CustomerLoginPage, CustomerRegisterPage, PublicTrackingPage } from './pages/PublicAndAuthPages';

export function App() {
  return (
    <GlobalProvider>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            <Route path="/" element={<CustomerLayout />}>
              <Route index element={<PublicTrackingPage />} />
              <Route path="track" element={<PublicTrackingPage />} />
              <Route path="track/:awb" element={<PublicTrackingPage />} />
              <Route path="login" element={<CustomerLoginPage />} />
              <Route path="register" element={<CustomerRegisterPage />} />

              <Route path="dashboard" element={<ProtectedRoute><CustomerDashboardPage /></ProtectedRoute>} />
              <Route path="book" element={<ProtectedRoute><BookAndRatePage /></ProtectedRoute>} />
              <Route path="rates" element={<ProtectedRoute><BookAndRatePage estimateOnly /></ProtectedRoute>} />
              <Route path="shipments" element={<ProtectedRoute><CustomerShipmentsPage /></ProtectedRoute>} />
              <Route path="shipments/:id" element={<ProtectedRoute><CustomerShipmentDetailPage /></ProtectedRoute>} />
              <Route path="addresses" element={<ProtectedRoute><AddressBookPage /></ProtectedRoute>} />
              <Route path="invoices" element={<ProtectedRoute><CustomerInvoicesPage /></ProtectedRoute>} />
              <Route path="support" element={<ProtectedRoute><CustomerSupportAndNotificationsPage /></ProtectedRoute>} />
              <Route path="*" element={<Navigate to="/" replace />} />
            </Route>
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </GlobalProvider>
  );
}

export default App;
