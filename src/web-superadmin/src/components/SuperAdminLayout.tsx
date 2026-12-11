import { Activity, Building2, CreditCard, LayoutDashboard, LogOut, Ticket } from 'lucide-react';
import { NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { GlobalControls, useGlobal } from '../i18n/globalContext';

export function SuperAdminLayout() {
  const { user, logout } = useAuth();
  const { t } = useGlobal();

  return (
    <div className="sf-shell">
      <aside className="sf-sidebar">
        <div className="sf-sidebar-brand">ShipFlow Platform</div>
        <NavLink to="/" end className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <LayoutDashboard size={16} /> {t('analytics')}
        </NavLink>
        <NavLink to="/companies" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Building2 size={16} /> {t('companies')}
        </NavLink>
        <NavLink to="/plans" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <CreditCard size={16} /> {t('plans')}
        </NavLink>
        <NavLink to="/health" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Activity size={16} /> {t('health')}
        </NavLink>
        <NavLink to="/tickets" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>
          <Ticket size={16} /> {t('tickets')}
        </NavLink>
      </aside>

      <div className="sf-main">
        <header className="sf-topbar">
          <span className="sf-badge sf-badge-blue">{t('platformScope')}</span>
          <div className="sf-row">
            <GlobalControls />
            <span style={{ fontSize: '0.88rem', color: 'var(--sf-text-muted)' }}>{user?.email}</span>
            <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void logout()}>
              <LogOut size={14} /> {t('logout')}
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
