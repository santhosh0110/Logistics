import { Activity, Building2, CreditCard, LayoutDashboard, LogOut, Ticket } from 'lucide-react';
import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

export function SuperAdminLayout() {
  const { user, logout } = useAuth();

  return (
    <div className="sf-shell">
      <aside className="sf-sidebar">
        <div className="sf-sidebar-brand">ShipFlow Platform</div>
        <NavLink to="/" end className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <LayoutDashboard size={16} /> Analytics
        </NavLink>
        <NavLink to="/companies" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Building2 size={16} /> Companies & Tenants
        </NavLink>
        <NavLink to="/plans" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <CreditCard size={16} /> Subscription Plans
        </NavLink>
        <NavLink to="/health" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Activity size={16} /> System Health
        </NavLink>
        <NavLink to="/tickets" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Ticket size={16} /> Support Tickets
        </NavLink>
      </aside>

      <div className="sf-main">
        <header className="sf-topbar">
          <span className="sf-badge sf-badge-blue">Platform Isolated Scope</span>
          <div className="sf-row">
            <span style={{ fontSize: '0.88rem', color: 'var(--sf-text-muted)' }}>{user?.email}</span>
            <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void logout()}>
              <LogOut size={14} /> Logout
            </button>
          </div>
        </header>
        <main className="sf-content">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
