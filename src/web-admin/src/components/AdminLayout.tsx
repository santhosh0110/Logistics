import { useState } from 'react';
import {
  BarChart3, Bell, Boxes, Building2, ClipboardList, CreditCard, FileText, GitBranch, Globe2,
  LayoutDashboard, LogOut, Menu, Navigation, PackageCheck, PackagePlus, Receipt,
  ScrollText, Settings, Shield, Truck, UserCog, Users, Warehouse
} from 'lucide-react';
import { Link, NavLink, Outlet } from 'react-router-dom';
import { useAuth } from '../auth/AuthContext';
import { GlobalControls, useGlobal } from '../i18n/globalContext';

export function AdminLayout() {
  const { user, activeBranchId, setActiveBranchId, logout } = useAuth();
  const { t } = useGlobal();
  const [collapsed, setCollapsed] = useState(false);

  const navLinkClass = ({ isActive }: { isActive: boolean }) => `sf-nav-link${isActive ? ' active' : ''}`;

  return (
    <div className="sf-shell">
      <aside className={`sf-sidebar${collapsed ? ' collapsed' : ''}`}>
        <div className="sf-sidebar-brand">
          {!collapsed && <span>ShipFlow Admin</span>}
          <button type="button" aria-label="Toggle sidebar" onClick={() => setCollapsed((v) => !v)} style={{ background: 'transparent', border: 'none', color: '#fff', cursor: 'pointer' }}>
            <Menu size={16} />
          </button>
        </div>

        <NavLink to="/" end className={navLinkClass}><LayoutDashboard size={15} />{!collapsed && 'Dashboard'}</NavLink>

        {!collapsed && <div className="sf-sidebar-section">Operations</div>}
        <NavLink to="/book" className={navLinkClass}><PackagePlus size={15} />{!collapsed && 'Book Shipment'}</NavLink>
        <NavLink to="/shipments" className={navLinkClass}><ClipboardList size={15} />{!collapsed && 'Shipments'}</NavLink>
        <NavLink to="/pickups" className={navLinkClass}><PackageCheck size={15} />{!collapsed && 'Pickups'}</NavLink>
        <NavLink to="/warehouse" className={navLinkClass}><Warehouse size={15} />{!collapsed && 'Warehouse'}</NavLink>
        <NavLink to="/bags" className={navLinkClass}><Boxes size={15} />{!collapsed && 'Bagging'}</NavLink>
        <NavLink to="/manifests" className={navLinkClass}><FileText size={15} />{!collapsed && 'Manifests'}</NavLink>
        <NavLink to="/dispatch" className={navLinkClass}><Truck size={15} />{!collapsed && 'Dispatch'}</NavLink>
        <NavLink to="/transit" className={navLinkClass}><Navigation size={15} />{!collapsed && 'Transit'}</NavLink>
        <NavLink to="/deliveries" className={navLinkClass}><PackageCheck size={15} />{!collapsed && 'Deliveries & POD'}</NavLink>

        {!collapsed && <div className="sf-sidebar-section">Master & Finance</div>}
        <NavLink to="/customers" className={navLinkClass}><Users size={15} />{!collapsed && 'Customers'}</NavLink>
        <NavLink to="/vehicles" className={navLinkClass}><Truck size={15} />{!collapsed && 'Vehicles'}</NavLink>
        <NavLink to="/drivers" className={navLinkClass}><UserCog size={15} />{!collapsed && 'Drivers'}</NavLink>
        <NavLink to="/rates" className={navLinkClass}><CreditCard size={15} />{!collapsed && 'Rate Cards'}</NavLink>
        <NavLink to="/invoices" className={navLinkClass}><Receipt size={15} />{!collapsed && 'Invoices'}</NavLink>
        <NavLink to="/payments" className={navLinkClass}><CreditCard size={15} />{!collapsed && 'Payments & COD'}</NavLink>
        <NavLink to="/reports" className={navLinkClass}><BarChart3 size={15} />{!collapsed && 'Reports'}</NavLink>

        {!collapsed && <div className="sf-sidebar-section">Administration</div>}
        <NavLink to="/company" className={navLinkClass}><Building2 size={15} />{!collapsed && 'Company'}</NavLink>
        <NavLink to="/branches" className={navLinkClass}><GitBranch size={15} />{!collapsed && 'Branches'}</NavLink>
        <NavLink to="/users" className={navLinkClass}><Users size={15} />{!collapsed && 'Users'}</NavLink>
        <NavLink to="/roles" className={navLinkClass}><Shield size={15} />{!collapsed && 'Roles & RBAC'}</NavLink>
        <NavLink to="/notifications" className={navLinkClass}><Bell size={15} />{!collapsed && 'Notifications'}</NavLink>
        <NavLink to="/global" className={navLinkClass}><Globe2 size={15} />{!collapsed && t('globalHub')}</NavLink>
        <NavLink to="/settings" className={navLinkClass}><Settings size={15} />{!collapsed && 'Settings'}</NavLink>
        <NavLink to="/audit-logs" className={navLinkClass}><ScrollText size={15} />{!collapsed && 'Audit Logs'}</NavLink>
      </aside>

      <div className="sf-main">
        <header className="sf-topbar">
          <div className="sf-row">
            <strong>{user?.companyName ?? 'Tenant'}</strong>
            <select
              aria-label="Active Branch"
              className="sf-select"
              style={{ width: 'auto', minWidth: '190px' }}
              value={activeBranchId}
              onChange={(e) => setActiveBranchId(e.target.value)}
            >
              {(user?.branches ?? []).map((b) => (
                <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>
              ))}
            </select>
          </div>
          <div className="sf-row">
            <GlobalControls />
            <Link to="/notifications" aria-label="Notifications" className="sf-btn sf-btn-secondary sf-btn-sm">
              <Bell size={14} /> {t('alerts')}
            </Link>
            <span style={{ fontSize: '0.84rem', color: 'var(--sf-text-muted)' }}>{user?.fullName}</span>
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
