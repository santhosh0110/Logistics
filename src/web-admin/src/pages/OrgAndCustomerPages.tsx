import { useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { apiRequest, ApiError } from '../api/client';
import { ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import type {
  Branch,
  CompanyProfile,
  CompanySubscription,
  CustomerItem,
  PagedResult,
  PermissionItem,
  RoleItem,
  UserItem,
  Warehouse,
} from '../types/api';

export function CompanyPage() {
  const qc = useQueryClient();
  const { data: company, isLoading } = useQuery({ queryKey: ['company-profile'], queryFn: () => apiRequest<CompanyProfile>('/api/v1/companies/current') });
  const { data: sub } = useQuery({ queryKey: ['company-sub'], queryFn: () => apiRequest<CompanySubscription>('/api/v1/companies/subscription') });
  const [displayName, setDisplayName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [targetPlan, setTargetPlan] = useState('GROWTH');

  const updateProfile = useMutation({
    mutationFn: () => apiRequest<CompanyProfile>('/api/v1/companies/current', {
      method: 'PUT',
      body: JSON.stringify({
        displayName: displayName || company?.displayName,
        contactEmail: contactEmail || company?.contactEmail,
        contactPhone: contactPhone || company?.contactPhone,
        taxRegistrationNo: company?.taxRegistrationNo ?? null,
      }),
    }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['company-profile'] }),
  });

  const upgradeSub = useMutation({
    mutationFn: () => apiRequest<CompanySubscription>('/api/v1/companies/subscription/upgrade', {
      method: 'POST',
      body: JSON.stringify({ targetPlanCode: targetPlan, billingCycle: 'MONTHLY' }),
    }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['company-sub'] }),
  });

  if (isLoading || !company) return <LoadingState />;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <PageHeader title="Company Profile & Subscription" subtitle={`${company.companyCode} • AWB Prefix: ${company.awbPrefix} • Currency: ${company.currencyCode}`} />
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); updateProfile.mutate(); }}>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Display Name</label><input className="sf-input" defaultValue={company.displayName} onChange={(e) => setDisplayName(e.target.value)} /></div>
          <div className="sf-field"><label>Contact Email</label><input className="sf-input" defaultValue={company.contactEmail} onChange={(e) => setContactEmail(e.target.value)} /></div>
          <div className="sf-field"><label>Contact Phone</label><input className="sf-input" defaultValue={company.contactPhone} onChange={(e) => setContactPhone(e.target.value)} /></div>
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.9rem' }}>Save Profile</button>
      </form>

      {sub && (
        <section className="sf-card">
          <h2 style={{ margin: '0 0 0.5rem', fontSize: '1.05rem' }}>Subscription: {sub.planName} ({sub.planCode})</h2>
          <p style={{ margin: '0 0 0.85rem', color: 'var(--sf-text-muted)' }}>
            Status: <ShipmentStatusBadge status={sub.status} /> | Quotas: {sub.maxBranches} branches, {sub.maxUsers} users, {sub.maxMonthlyShipments} shipments/mo
          </p>
          <div className="sf-row">
            <select className="sf-select" style={{ maxWidth: '200px' }} value={targetPlan} onChange={(e) => setTargetPlan(e.target.value)}>
              <option value="STARTER">STARTER</option>
              <option value="GROWTH">GROWTH</option>
              <option value="ENTERPRISE">ENTERPRISE</option>
            </select>
            <button type="button" className="sf-btn sf-btn-accent" onClick={() => upgradeSub.mutate()}>Change / Renew Plan</button>
          </div>
        </section>
      )}
    </div>
  );
}

export function BranchesPage() {
  const qc = useQueryClient();
  const [branchCode, setBranchCode] = useState('');
  const [name, setName] = useState('');
  const [branchType, setBranchType] = useState('ALL');
  const [city, setCity] = useState('');
  const [state, setState] = useState('');
  const [postalCode, setPostalCode] = useState('');
  const [selectedBranchId, setSelectedBranchId] = useState('');
  const [whCode, setWhCode] = useState('');
  const [whName, setWhName] = useState('');
  const [error, setError] = useState<string | null>(null);

  const { data: branches, isLoading } = useQuery({ queryKey: ['admin-branches'], queryFn: () => apiRequest<Branch[]>('/api/v1/branches') });
  const { data: warehouses } = useQuery({
    queryKey: ['admin-warehouses', selectedBranchId],
    enabled: Boolean(selectedBranchId),
    queryFn: () => apiRequest<Warehouse[]>(`/api/v1/branches/${selectedBranchId}/warehouses`),
  });

  const createBranch = useMutation({
    mutationFn: () => apiRequest<Branch>('/api/v1/branches', {
      method: 'POST',
      body: JSON.stringify({ branchCode, name, branchType, addressLine: 'Branch Facility', city, state, postalCode, zoneCode: 'DEFAULT', timeZoneId: 'UTC' }),
    }),
    onSuccess: () => { setBranchCode(''); setName(''); setError(null); void qc.invalidateQueries({ queryKey: ['admin-branches'] }); },
    onError: (err) => setError(err instanceof ApiError ? err.detail : 'Failed'),
  });

  const createWh = useMutation({
    mutationFn: () => apiRequest<Warehouse>(`/api/v1/branches/${selectedBranchId}/warehouses`, {
      method: 'POST',
      body: JSON.stringify({ warehouseCode: whCode, name: whName }),
    }),
    onSuccess: () => { setWhCode(''); setWhName(''); void qc.invalidateQueries({ queryKey: ['admin-warehouses', selectedBranchId] }); },
    onError: (err) => setError(err instanceof ApiError ? err.detail : 'Failed'),
  });

  if (isLoading) return <LoadingState />;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <PageHeader title="Branches & Warehouses" subtitle="Manage origin, hub, and destination branch locations" />
      {error && <ErrorBanner message={error} />}
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); createBranch.mutate(); }}>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Code</label><input className="sf-input" value={branchCode} onChange={(e) => setBranchCode(e.target.value)} required /></div>
          <div className="sf-field"><label>Name</label><input className="sf-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
          <div className="sf-field"><label>Type</label><select className="sf-select" value={branchType} onChange={(e) => setBranchType(e.target.value)}><option value="ALL">ALL</option><option value="ORIGIN">ORIGIN</option><option value="HUB">HUB</option><option value="DESTINATION">DESTINATION</option></select></div>
          <div className="sf-field"><label>City</label><input className="sf-input" value={city} onChange={(e) => setCity(e.target.value)} required /></div>
          <div className="sf-field"><label>State</label><input className="sf-input" value={state} onChange={(e) => setState(e.target.value)} required /></div>
          <div className="sf-field"><label>Postal Code</label><input className="sf-input" value={postalCode} onChange={(e) => setPostalCode(e.target.value)} required /></div>
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.85rem' }}>Add Branch</button>
      </form>

      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>Code</th><th>Name</th><th>Type</th><th>City/State</th><th>Zone</th><th>Warehouses</th></tr></thead>
          <tbody>
            {(branches ?? []).map((b) => (
              <tr key={b.id}>
                <td><strong>{b.branchCode}</strong></td>
                <td>{b.name}</td>
                <td>{b.branchType}</td>
                <td>{b.city}, {b.state}</td>
                <td>{b.zoneCode}</td>
                <td><button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => setSelectedBranchId(b.id)}>Manage Warehouses</button></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      {selectedBranchId && (
        <section className="sf-card">
          <h3 style={{ marginTop: 0 }}>Warehouses for Selected Branch</h3>
          <form className="sf-row" style={{ marginBottom: '0.8rem' }} onSubmit={(e) => { e.preventDefault(); createWh.mutate(); }}>
            <input className="sf-input" style={{ maxWidth: '160px' }} placeholder="WH Code" value={whCode} onChange={(e) => setWhCode(e.target.value)} required />
            <input className="sf-input" style={{ maxWidth: '240px' }} placeholder="Warehouse Name" value={whName} onChange={(e) => setWhName(e.target.value)} required />
            <button type="submit" className="sf-btn sf-btn-primary sf-btn-sm">Add Warehouse</button>
          </form>
          {(warehouses ?? []).map((w) => <div key={w.id}>{w.warehouseCode} — {w.name}</div>)}
        </section>
      )}
    </div>
  );
}

export function UsersPage() {
  const qc = useQueryClient();
  const [email, setEmail] = useState('');
  const [fullName, setFullName] = useState('');
  const [password, setPassword] = useState('');
  const [roleName, setRoleName] = useState('Booking Staff');
  const [branchId, setBranchId] = useState('');
  const [allBranches, setAllBranches] = useState(false);

  const { data: users, isLoading } = useQuery({ queryKey: ['admin-users'], queryFn: () => apiRequest<PagedResult<UserItem>>('/api/v1/users?page=1&pageSize=50') });
  const { data: branches } = useQuery({ queryKey: ['admin-branches'], queryFn: () => apiRequest<Branch[]>('/api/v1/branches') });
  const { data: roles } = useQuery({ queryKey: ['admin-roles'], queryFn: () => apiRequest<RoleItem[]>('/api/v1/roles') });

  const createUser = useMutation({
    mutationFn: () => apiRequest<UserItem>('/api/v1/users', {
      method: 'POST',
      body: JSON.stringify({
        email, fullName, phoneNumber: null, password,
        hasAllBranchAccess: allBranches,
        branchIds: branchId ? [branchId] : [],
        roleNames: [roleName],
      }),
    }),
    onSuccess: () => { setEmail(''); setFullName(''); setPassword(''); void qc.invalidateQueries({ queryKey: ['admin-users'] }); },
  });

  if (isLoading) return <LoadingState />;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <PageHeader title="Staff Users" subtitle="Manage tenant employees, branch scoping, and roles" />
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); createUser.mutate(); }}>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Full Name</label><input className="sf-input" value={fullName} onChange={(e) => setFullName(e.target.value)} required /></div>
          <div className="sf-field"><label>Email</label><input className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></div>
          <div className="sf-field"><label>Password</label><input className="sf-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required /></div>
          <div className="sf-field">
            <label>Role</label>
            <select className="sf-select" value={roleName} onChange={(e) => setRoleName(e.target.value)}>
              {(roles ?? []).map((r) => <option key={r.id} value={r.name}>{r.name}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Assigned Branch</label>
            <select className="sf-select" value={branchId} onChange={(e) => setBranchId(e.target.value)}>
              <option value="">None (if All Branches)</option>
              {(branches ?? []).map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          </div>
        </div>
        <label className="sf-row" style={{ marginTop: '0.65rem', fontSize: '0.86rem' }}>
          <input type="checkbox" checked={allBranches} onChange={(e) => setAllBranches(e.target.checked)} /> Grant All-Branch Access
        </label>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.8rem' }}>Create Staff User</button>
      </form>

      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>Name</th><th>Email</th><th>Roles</th><th>Branches</th><th>Status</th></tr></thead>
          <tbody>
            {(users?.items ?? []).map((u) => (
              <tr key={u.id}>
                <td><strong>{u.fullName}</strong></td>
                <td>{u.email}</td>
                <td>{u.roles.join(', ')}</td>
                <td>{u.hasAllBranchAccess ? 'All Branches' : u.branches.map((b) => b.branchCode).join(', ') || '—'}</td>
                <td><ShipmentStatusBadge status={u.isActive ? 'ACTIVE' : 'INACTIVE'} /></td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function RolesPage() {
  const qc = useQueryClient();
  const [name, setName] = useState('');
  const [selectedPerms, setSelectedPerms] = useState<string[]>(['shipment.view']);
  const { data: roles } = useQuery({ queryKey: ['admin-roles'], queryFn: () => apiRequest<RoleItem[]>('/api/v1/roles') });
  const { data: permissions } = useQuery({ queryKey: ['admin-permissions'], queryFn: () => apiRequest<PermissionItem[]>('/api/v1/permissions') });

  const createRole = useMutation({
    mutationFn: () => apiRequest<RoleItem>('/api/v1/roles', {
      method: 'POST',
      body: JSON.stringify({ name, description: 'Custom role', permissionCodes: selectedPerms }),
    }),
    onSuccess: () => { setName(''); void qc.invalidateQueries({ queryKey: ['admin-roles'] }); },
  });

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <PageHeader title="Roles & Permission Matrix" subtitle="Customize tenant roles mapped to system permission codes" />
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); createRole.mutate(); }}>
        <div className="sf-field" style={{ maxWidth: '320px', marginBottom: '0.75rem' }}>
          <label>New Role Name</label>
          <input className="sf-input" value={name} onChange={(e) => setName(e.target.value)} required />
        </div>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(190px, 1fr))', gap: '0.4rem' }}>
          {(permissions ?? []).map((p) => (
            <label key={p.id} style={{ fontSize: '0.82rem', display: 'flex', gap: '0.4rem', alignItems: 'center' }}>
              <input
                type="checkbox"
                checked={selectedPerms.includes(p.code)}
                onChange={(e) =>
                  setSelectedPerms((prev) => e.target.checked ? [...prev, p.code] : prev.filter((c) => c !== p.code))
                }
              />
              {p.code}
            </label>
          ))}
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.9rem' }}>Create Custom Role</button>
      </form>

      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>Role</th><th>System Template</th><th>Permissions Count</th></tr></thead>
          <tbody>
            {(roles ?? []).map((r) => (
              <tr key={r.id}><td><strong>{r.name}</strong></td><td>{r.isSystemRole ? 'Yes' : 'Custom'}</td><td>{r.permissions.length}</td></tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function CustomersPage() {
  const qc = useQueryClient();
  const [customerCode, setCustomerCode] = useState('');
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [customerType, setCustomerType] = useState('B2B');
  const [creditLimit, setCreditLimit] = useState('5000');

  const { data, isLoading } = useQuery({ queryKey: ['admin-customers'], queryFn: () => apiRequest<PagedResult<CustomerItem>>('/api/v1/customers?page=1&pageSize=50') });

  const createCustomer = useMutation({
    mutationFn: () => apiRequest<CustomerItem>('/api/v1/customers', {
      method: 'POST',
      body: JSON.stringify({
        customerCode, name, email, phone, customerType, taxId: null,
        isCreditApproved: customerType === 'B2B',
        creditLimit: Number(creditLimit),
      }),
    }),
    onSuccess: () => { setCustomerCode(''); setName(''); setEmail(''); void qc.invalidateQueries({ queryKey: ['admin-customers'] }); },
  });

  if (isLoading) return <LoadingState />;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      <PageHeader title="Customers & Credit Accounts" subtitle="Manage B2B contract accounts and retail shippers" />
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); createCustomer.mutate(); }}>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Code</label><input className="sf-input" value={customerCode} onChange={(e) => setCustomerCode(e.target.value)} required /></div>
          <div className="sf-field"><label>Name</label><input className="sf-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
          <div className="sf-field"><label>Email</label><input className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></div>
          <div className="sf-field"><label>Phone</label><input className="sf-input" value={phone} onChange={(e) => setPhone(e.target.value)} required /></div>
          <div className="sf-field"><label>Type</label><select className="sf-select" value={customerType} onChange={(e) => setCustomerType(e.target.value)}><option value="B2B">B2B</option><option value="RETAIL">RETAIL</option></select></div>
          <div className="sf-field"><label>Credit Limit</label><input className="sf-input" type="number" step="0.01" value={creditLimit} onChange={(e) => setCreditLimit(e.target.value)} /></div>
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.85rem' }}>Add Customer</button>
      </form>

      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>Code</th><th>Name</th><th>Type</th><th>Credit Approved</th><th>Balance / Limit</th></tr></thead>
          <tbody>
            {(data?.items ?? []).map((c) => (
              <tr key={c.id}>
                <td><strong>{c.customerCode}</strong></td>
                <td>{c.name}</td>
                <td>{c.customerType}</td>
                <td>{c.isCreditApproved ? 'Yes' : 'No'}</td>
                <td>${c.currentBalance.toFixed(2)} / ${c.creditLimit.toFixed(2)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
