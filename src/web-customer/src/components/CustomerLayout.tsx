import { Package } from 'lucide-react';
import { Link, NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { GlobalControls, useGlobal } from '../i18n/globalContext';

export function CustomerLayout() {
  const { user, logout } = useAuth();
  const { t } = useGlobal();

  return (
    <div>
      <header className="sf-navbar">
        <div className="sf-row">
          <Link to="/" style={{ display: 'inline-flex', alignItems: 'center', gap: '0.45rem', fontWeight: 800, fontSize: '1.1rem', color: 'var(--sf-brand-primary)' }}>
            <Package size={20} /> ShipFlow
          </Link>
          <nav className="sf-nav-links">
            <NavLink to="/track" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('trackAwb')}</NavLink>
            {user && (
              <>
                <NavLink to="/dashboard" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('dashboard')}</NavLink>
                <NavLink to="/book" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('book')}</NavLink>
                <NavLink to="/rates" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('rates')}</NavLink>
                <NavLink to="/shipments" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('shipments')}</NavLink>
                <NavLink to="/addresses" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('addresses')}</NavLink>
                <NavLink to="/invoices" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('invoices')}</NavLink>
                <NavLink to="/support" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>{t('support')}</NavLink>
              </>
            )}
          </nav>
        </div>

        <div className="sf-row">
          <GlobalControls />
          {user ? (
            <>
              <span style={{ fontSize: '0.85rem', color: 'var(--sf-text-muted)' }}>
                {user.fullName} ({user.companyName})
              </span>
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void logout()}>{t('logout')}</button>
            </>
          ) : (
            <>
              <Link to="/login" className="sf-btn sf-btn-secondary sf-btn-sm">{t('signIn')}</Link>
              <Link to="/register" className="sf-btn sf-btn-primary sf-btn-sm">{t('register')}</Link>
            </>
          )}
        </div>
      </header>
      <main className="sf-container">
        <Outlet />
      </main>
    </div>
  );
}
