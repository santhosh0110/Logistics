import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, ProtectedRoute } from './auth/AuthContext';
import { SuperAdminLayout } from './components/SuperAdminLayout';
import { GlobalProvider } from './i18n/globalContext';
import {
  CompaniesPage,
  DashboardPage,
  HealthPage,
  LoginPage,
  PlansPage,
  TicketsPage,
} from './pages/SuperAdminPages';

export function App() {
  return (
    <GlobalProvider>
      <AuthProvider>
        <BrowserRouter>
          <Routes>
            <Route path="/login" element={<LoginPage />} />
            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <SuperAdminLayout />
                </ProtectedRoute>
              }
            >
              <Route index element={<DashboardPage />} />
              <Route path="companies" element={<CompaniesPage />} />
              <Route path="plans" element={<PlansPage />} />
              <Route path="health" element={<HealthPage />} />
              <Route path="tickets" element={<TicketsPage />} />
            </Route>
            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
      </AuthProvider>
    </GlobalProvider>
  );
}

export default App;
