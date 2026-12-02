import { useEffect, useState, type FormEvent } from 'react';
import * as signalR from '@microsoft/signalr';
import { useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { apiRequest, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import type { DashboardKpis } from '../types/api';

const loginSchema = z.object({
  email: z.string().email('Valid email required'),
  password: z.string().min(1, 'Password required'),
});

interface LiveFeedEvent {
  shipmentId: string;
  awbNumber: string;
  newStatus: string;
  utc: string;
}

export function AdminLoginPage() {
  const { login } = useAuth();
  const navigate = useNavigate();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    const parsed = loginSchema.safeParse({ email, password });
    if (!parsed.success) {
      setError(parsed.error.errors[0]?.message ?? 'Invalid credentials');
      return;
    }

    setSubmitting(true);
    try {
      await login(email.trim(), password);
      navigate('/', { replace: true });
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Authentication failed');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <main style={{ minHeight: '100vh', display: 'grid', placeItems: 'center', padding: '1.5rem' }}>
      <form className="sf-card" style={{ width: '100%', maxWidth: '420px' }} onSubmit={(e) => void onSubmit(e)}>
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)', fontSize: '1.4rem' }}>ShipFlow Admin Portal</h1>
        <p style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem', marginTop: '0.3rem' }}>
          Sign in to manage shipments, branches, fleet, and billing.
        </p>
        {error && <div style={{ marginBottom: '0.85rem' }}><ErrorBanner message={error} /></div>}
        <div className="sf-field" style={{ marginBottom: '0.8rem' }}>
          <label htmlFor="adm-email">Email</label>
          <input id="adm-email" className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
        </div>
        <div className="sf-field" style={{ marginBottom: '1rem' }}>
          <label htmlFor="adm-password">Password</label>
          <input id="adm-password" className="sf-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ width: '100%' }} disabled={submitting}>
          {submitting ? 'Signing in...' : 'Sign In'}
        </button>
        <p style={{ fontSize: '0.85rem', marginTop: '0.9rem', textAlign: 'center' }}>
          New logistics company? <Link to="/register-company">Register Tenant Company</Link>
        </p>
      </form>
    </main>
  );
}

export function RegisterCompanyPage() {
  const [legalName, setLegalName] = useState('');
  const [displayName, setDisplayName] = useState('');
  const [awbPrefix, setAwbPrefix] = useState('SF');
  const [contactEmail, setContactEmail] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [country, setCountry] = useState('US');
  const [currencyCode, setCurrencyCode] = useState('USD');
  const [requestedPlanCode, setRequestedPlanCode] = useState('STARTER');
  const [adminFullName, setAdminFullName] = useState('');
  const [adminPassword, setAdminPassword] = useState('');
  const [initialBranchName, setInitialBranchName] = useState('Headquarters');
  const [initialBranchCode, setInitialBranchCode] = useState('HQ01');
  const [initialBranchCity, setInitialBranchCity] = useState('');
  const [initialBranchState, setInitialBranchState] = useState('');
  const [initialBranchPostalCode, setInitialBranchPostalCode] = useState('');
  const [submittedMsg, setSubmittedMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      const res = await apiRequest<{ message: string }>('/api/v1/auth/register-company', {
        method: 'POST',
        body: JSON.stringify({
          legalName, displayName, awbPrefix, contactEmail, contactPhone, country, currencyCode,
          taxRegistrationNo: null, requestedPlanCode, billingCycle: 'MONTHLY',
          adminFullName, adminPassword, initialBranchName, initialBranchCode,
          initialBranchCity, initialBranchState, initialBranchPostalCode,
        }),
      });
      setSubmittedMsg(res.message);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Registration failed');
    }
  };

  return (
    <main style={{ maxWidth: '760px', margin: '2rem auto', padding: '0 1rem' }}>
      <form className="sf-card" onSubmit={(e) => void onSubmit(e)}>
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)' }}>Register Logistics Company</h1>
        <p style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>Submits tenant onboarding for Super Admin approval.</p>
        {error && <div style={{ marginBottom: '0.85rem' }}><ErrorBanner message={error} /></div>}
        {submittedMsg && <div className="sf-card" style={{ background: '#D1FAE5', color: '#047857', marginBottom: '1rem' }}>{submittedMsg}</div>}
        <div className="sf-form-grid">
          <div className="sf-field"><label>Legal Name</label><input className="sf-input" value={legalName} onChange={(e) => setLegalName(e.target.value)} required /></div>
          <div className="sf-field"><label>Display Name</label><input className="sf-input" value={displayName} onChange={(e) => setDisplayName(e.target.value)} required /></div>
          <div className="sf-field"><label>AWB Prefix (2-5 chars)</label><input className="sf-input" value={awbPrefix} onChange={(e) => setAwbPrefix(e.target.value)} required /></div>
          <div className="sf-field"><label>Admin Email</label><input className="sf-input" type="email" value={contactEmail} onChange={(e) => setContactEmail(e.target.value)} required /></div>
          <div className="sf-field"><label>Phone</label><input className="sf-input" value={contactPhone} onChange={(e) => setContactPhone(e.target.value)} required /></div>
          <div className="sf-field"><label>Country</label><input className="sf-input" value={country} onChange={(e) => setCountry(e.target.value)} required /></div>
          <div className="sf-field"><label>Currency</label><input className="sf-input" value={currencyCode} onChange={(e) => setCurrencyCode(e.target.value)} required /></div>
          <div className="sf-field">
            <label>Plan</label>
            <select className="sf-select" value={requestedPlanCode} onChange={(e) => setRequestedPlanCode(e.target.value)}>
              <option value="STARTER">STARTER</option>
              <option value="GROWTH">GROWTH</option>
              <option value="ENTERPRISE">ENTERPRISE</option>
            </select>
          </div>
          <div className="sf-field"><label>Owner Full Name</label><input className="sf-input" value={adminFullName} onChange={(e) => setAdminFullName(e.target.value)} required /></div>
          <div className="sf-field"><label>Owner Password</label><input className="sf-input" type="password" value={adminPassword} onChange={(e) => setAdminPassword(e.target.value)} required /></div>
          <div className="sf-field"><label>HQ Branch Name</label><input className="sf-input" value={initialBranchName} onChange={(e) => setInitialBranchName(e.target.value)} required /></div>
          <div className="sf-field"><label>HQ Branch Code</label><input className="sf-input" value={initialBranchCode} onChange={(e) => setInitialBranchCode(e.target.value)} required /></div>
          <div className="sf-field"><label>City</label><input className="sf-input" value={initialBranchCity} onChange={(e) => setInitialBranchCity(e.target.value)} required /></div>
          <div className="sf-field"><label>State</label><input className="sf-input" value={initialBranchState} onChange={(e) => setInitialBranchState(e.target.value)} required /></div>
          <div className="sf-field"><label>Postal Code</label><input className="sf-input" value={initialBranchPostalCode} onChange={(e) => setInitialBranchPostalCode(e.target.value)} required /></div>
        </div>
        <div className="sf-row" style={{ marginTop: '1rem' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Submit Registration</button>
          <Link to="/login" className="sf-btn sf-btn-secondary">Back to Login</Link>
        </div>
      </form>
    </main>
  );
}

export function AdminDashboardPage() {
  const { accessToken } = useAuth();
  const qc = useQueryClient();
  const [liveEvents, setLiveEvents] = useState<LiveFeedEvent[]>([]);
  const [hubStatus, setHubStatus] = useState('Connecting');

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['admin-dashboard-kpis'],
    queryFn: () => apiRequest<DashboardKpis>('/api/v1/reports/dashboard-kpis'),
  });

  useEffect(() => {
    if (!accessToken) return;
    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/logistics', { accessTokenFactory: () => accessToken })
      .withAutomaticReconnect()
      .build();

    connection.on('ShipmentStatusUpdated', (evt: LiveFeedEvent) => {
      setLiveEvents((prev) => [evt, ...prev].slice(0, 12));
    });
    connection.on('DashboardKpiChanged', () => {
      void qc.invalidateQueries({ queryKey: ['admin-dashboard-kpis'] });
    });

    connection.start()
      .then(() => setHubStatus('Live'))
      .catch(() => setHubStatus('Offline'));

    return () => {
      void connection.stop();
    };
  }, [accessToken, qc]);

  if (isLoading) return <LoadingState message="Loading operations dashboard..." />;
  if (error || !data) return <ErrorBanner message={(error as Error)?.message ?? 'Failed to load KPIs'} onRetry={() => void refetch()} />;

  return (
    <div>
      <PageHeader
        title="Operations Control Tower"
        subtitle="Real-time KPIs, transit volume, and pending COD oversight"
        actions={<span className={`sf-badge ${hubStatus === 'Live' ? 'sf-badge-emerald' : 'sf-badge-amber'}`}>SignalR: {hubStatus}</span>}
      />
      <div className="sf-grid" style={{ marginBottom: '1.25rem' }}>
        <div className="sf-card"><div className="sf-kpi-label">Total Shipments</div><div className="sf-kpi-value">{data.totalShipments}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">In Transit / Dispatched</div><div className="sf-kpi-value">{data.inTransitShipments}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Delivered</div><div className="sf-kpi-value">{data.deliveredShipments}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Failed / RTO</div><div className="sf-kpi-value">{data.failedOrRtoShipments}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Total Revenue</div><div className="sf-kpi-value">${data.totalRevenue.toFixed(2)}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Pending COD</div><div className="sf-kpi-value">${data.pendingCodAmount.toFixed(2)}</div></div>
      </div>

      <section className="sf-card">
        <h2 style={{ margin: '0 0 0.75rem', fontSize: '1.05rem' }}>Live SignalR Shipment Feed</h2>
        {liveEvents.length === 0 ? (
          <p style={{ margin: 0, color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>Waiting for live shipment events...</p>
        ) : (
          liveEvents.map((e, i) => (
            <div key={`${e.shipmentId}-${i}`} style={{ padding: '0.45rem 0', borderBottom: '1px solid var(--sf-border)', display: 'flex', justifyContent: 'space-between' }}>
              <div><strong>{e.awbNumber}</strong> → <ShipmentStatusBadge status={e.newStatus} /></div>
              <span style={{ fontSize: '0.82rem', color: 'var(--sf-text-muted)' }}>{new Date(e.utc).toLocaleTimeString()}</span>
            </div>
          ))
        )}
      </section>
    </div>
  );
}
