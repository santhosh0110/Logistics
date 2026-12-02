import { Package } from 'lucide-react';
import { Link, NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';

export function CustomerLayout() {
  const { user, logout } = useAuth();

  return (
    <div>
      <header className="sf-navbar">
        <div className="sf-row">
          <Link to="/" style={{ display: 'inline-flex', alignItems: 'center', gap: '0.45rem', fontWeight: 800, fontSize: '1.1rem', color: 'var(--sf-brand-primary)' }}>
            <Package size={20} /> ShipFlow
          </Link>
          <nav className="sf-nav-links">
            <NavLink to="/track" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Track AWB</NavLink>
            {user && (
              <>
                <NavLink to="/dashboard" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Dashboard</NavLink>
                <NavLink to="/book" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Book Shipment</NavLink>
                <NavLink to="/rates" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Rate Calculator</NavLink>
                <NavLink to="/shipments" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>My Shipments</NavLink>
                <NavLink to="/addresses" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Address Book</NavLink>
                <NavLink to="/invoices" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Invoices</NavLink>
                <NavLink to="/support" className={({ isActive }) => `sf-nav-link${isActive ? ' active' : ''}`}>Support</NavLink>
              </>
            )}
          </nav>
        </div>

        <div className="sf-row">
          {user ? (
            <>
              <span style={{ fontSize: '0.85rem', color: 'var(--sf-text-muted)' }}>
                {user.fullName} ({user.companyName})
              </span>
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void logout()}>Logout</button>
            </>
          ) : (
            <>
              <Link to="/login" className="sf-btn sf-btn-secondary sf-btn-sm">Sign In</Link>
              <Link to="/register" className="sf-btn sf-btn-primary sf-btn-sm">Register</Link>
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
