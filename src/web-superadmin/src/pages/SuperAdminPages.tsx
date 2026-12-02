import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { z } from 'zod';
import { apiRequest, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { EmptyState, ErrorBanner, LoadingState, PageHeader, StatusBadge } from '../components/ui';
import type {
  CompanySummary,
  HealthSummary,
  PagedResult,
  PlatformAnalytics,
  SubscriptionPlan,
  SupportTicket,
} from '../types/api';

const loginSchema = z.object({
  email: z.string().email('Valid email required'),
  password: z.string().min(1, 'Password required'),
});

export function LoginPage() {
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
      setError(parsed.error.errors[0]?.message ?? 'Invalid input');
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
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)', fontSize: '1.4rem' }}>ShipFlow Super Admin Portal</h1>
        <p style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem', marginTop: '0.35rem' }}>
          Sign in with your ShipFlow Platform Administrator account.
        </p>

        {error && <div style={{ marginBottom: '1rem' }}><ErrorBanner message={error} /></div>}

        <div className="sf-field" style={{ marginBottom: '0.85rem' }}>
          <label htmlFor="sa-email">Email</label>
          <input id="sa-email" className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
        </div>
        <div className="sf-field" style={{ marginBottom: '1.1rem' }}>
          <label htmlFor="sa-password">Password</label>
          <input id="sa-password" className="sf-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ width: '100%' }} disabled={submitting}>
          {submitting ? 'Signing in...' : 'Sign In'}
        </button>
      </form>
    </main>
  );
}

export function DashboardPage() {
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['platform-analytics'],
    queryFn: () => apiRequest<PlatformAnalytics>('/api/v1/platform/analytics'),
  });

  if (isLoading) return <LoadingState message="Loading platform analytics..." />;
  if (error || !data) return <ErrorBanner message={(error as Error)?.message ?? 'Failed to load analytics'} onRetry={() => void refetch()} />;

  return (
    <div>
      <PageHeader title="Platform Analytics" subtitle="Cross-tenant SaaS health, active tenants, and MRR overview" />
      <div className="sf-grid">
        <div className="sf-card"><div className="sf-kpi-label">Total Companies</div><div className="sf-kpi-value">{data.totalCompanies}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Active Companies</div><div className="sf-kpi-value">{data.activeCompanies}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Pending Approval</div><div className="sf-kpi-value">{data.pendingCompanies}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Suspended</div><div className="sf-kpi-value">{data.suspendedCompanies}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Active Subscriptions</div><div className="sf-kpi-value">{data.activeSubscriptions}</div></div>
        <div className="sf-card"><div className="sf-kpi-label">Estimated MRR</div><div className="sf-kpi-value">${data.estimatedMonthlyRecurringRevenue.toFixed(2)}</div></div>
      </div>
    </div>
  );
}

export function CompaniesPage() {
  const qc = useQueryClient();
  const [statusFilter, setStatusFilter] = useState('');
  const [actionError, setActionError] = useState<string | null>(null);

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['platform-companies', statusFilter],
    queryFn: () => apiRequest<PagedResult<CompanySummary>>(`/api/v1/platform/companies?status=${encodeURIComponent(statusFilter)}&page=1&pageSize=50`),
  });

  const mutateAction = useMutation({
    mutationFn: ({ id, action, reason }: { id: string; action: 'approve' | 'reject' | 'suspend' | 'reactivate'; reason?: string }) =>
      apiRequest<void>(`/api/v1/platform/companies/${id}/${action}`, {
        method: 'POST',
        body: action === 'reject' || action === 'suspend' ? JSON.stringify({ reason: reason ?? 'Policy review' }) : undefined,
      }),
    onSuccess: () => {
      setActionError(null);
      void qc.invalidateQueries({ queryKey: ['platform-companies'] });
      void qc.invalidateQueries({ queryKey: ['platform-analytics'] });
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.detail : 'Operation failed'),
  });

  return (
    <div>
      <PageHeader
        title="Companies & Tenant Governance"
        subtitle="Approve registrations, suspend overdue tenants, or reactivate accounts"
        actions={
          <select className="sf-select" aria-label="Filter by status" value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
            <option value="">All Statuses</option>
            <option value="PENDING_APPROVAL">PENDING_APPROVAL</option>
            <option value="ACTIVE">ACTIVE</option>
            <option value="GRACE_PERIOD">GRACE_PERIOD</option>
            <option value="SUSPENDED">SUSPENDED</option>
            <option value="REJECTED">REJECTED</option>
          </select>
        }
      />

      {actionError && <div style={{ marginBottom: '1rem' }}><ErrorBanner message={actionError} /></div>}
      {isLoading && <LoadingState message="Loading companies..." />}
      {error && <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />}
      {!isLoading && !error && data?.items.length === 0 && <EmptyState message="No tenant companies match this filter." />}

      {data && data.items.length > 0 && (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Company</th>
                <th>Code / AWB</th>
                <th>Contact</th>
                <th>Plan</th>
                <th>Status</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {data.items.map((c) => (
                <tr key={c.id}>
                  <td><strong>{c.displayName}</strong><div style={{ fontSize: '0.8rem', color: 'var(--sf-text-muted)' }}>{c.legalName}</div></td>
                  <td>{c.companyCode} <span className="sf-badge sf-badge-slate">{c.awbPrefix}</span></td>
                  <td>{c.contactEmail}<div style={{ fontSize: '0.8rem', color: 'var(--sf-text-muted)' }}>{c.country} ({c.currencyCode})</div></td>
                  <td>{c.planCode ?? '—'} ({c.subscriptionStatus ?? '—'})</td>
                  <td><StatusBadge status={c.status} /></td>
                  <td>
                    <div className="sf-row">
                      {c.status === 'PENDING_APPROVAL' && (
                        <>
                          <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => mutateAction.mutate({ id: c.id, action: 'approve' })}>Approve</button>
                          <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => mutateAction.mutate({ id: c.id, action: 'reject', reason: 'Rejected by platform admin' })}>Reject</button>
                        </>
                      )}
                      {c.status === 'ACTIVE' && (
                        <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => mutateAction.mutate({ id: c.id, action: 'suspend', reason: 'Suspended by platform admin' })}>Suspend</button>
                      )}
                      {c.status === 'SUSPENDED' && (
                        <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => mutateAction.mutate({ id: c.id, action: 'reactivate' })}>Reactivate</button>
                      )}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function PlansPage() {
  const qc = useQueryClient();
  const [code, setCode] = useState('');
  const [name, setName] = useState('');
  const [monthlyPrice, setMonthlyPrice] = useState('99');
  const [annualPrice, setAnnualPrice] = useState('990');
  const [maxBranches, setMaxBranches] = useState('5');
  const [maxUsers, setMaxUsers] = useState('30');
  const [maxMonthlyShipments, setMaxMonthlyShipments] = useState('5000');
  const [formError, setFormError] = useState<string | null>(null);

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['platform-plans'],
    queryFn: () => apiRequest<SubscriptionPlan[]>('/api/v1/platform/plans'),
  });

  const createPlan = useMutation({
    mutationFn: () =>
      apiRequest<SubscriptionPlan>('/api/v1/platform/plans', {
        method: 'POST',
        body: JSON.stringify({
          code: code.trim(),
          name: name.trim(),
          monthlyPrice: Number(monthlyPrice),
          annualPrice: Number(annualPrice),
          maxBranches: Number(maxBranches),
          maxUsers: Number(maxUsers),
          maxMonthlyShipments: Number(maxMonthlyShipments),
        }),
      }),
    onSuccess: () => {
      setCode('');
      setName('');
      setFormError(null);
      void qc.invalidateQueries({ queryKey: ['platform-plans'] });
    },
    onError: (err) => setFormError(err instanceof ApiError ? err.detail : 'Failed to create plan'),
  });

  return (
    <div>
      <PageHeader title="Subscription Plans" subtitle="Configure SaaS tiers, pricing, and tenant resource quotas" />
      <form
        className="sf-card"
        style={{ marginBottom: '1.25rem' }}
        onSubmit={(e) => {
          e.preventDefault();
          createPlan.mutate();
        }}
      >
        <h2 style={{ margin: '0 0 0.85rem', fontSize: '1.05rem' }}>Create Plan</h2>
        {formError && <div style={{ marginBottom: '0.85rem' }}><ErrorBanner message={formError} /></div>}
        <div className="sf-form-grid">
          <div className="sf-field"><label>Code</label><input className="sf-input" value={code} onChange={(e) => setCode(e.target.value)} required /></div>
          <div className="sf-field"><label>Name</label><input className="sf-input" value={name} onChange={(e) => setName(e.target.value)} required /></div>
          <div className="sf-field"><label>Monthly Price</label><input className="sf-input" type="number" step="0.01" value={monthlyPrice} onChange={(e) => setMonthlyPrice(e.target.value)} required /></div>
          <div className="sf-field"><label>Annual Price</label><input className="sf-input" type="number" step="0.01" value={annualPrice} onChange={(e) => setAnnualPrice(e.target.value)} required /></div>
          <div className="sf-field"><label>Max Branches</label><input className="sf-input" type="number" value={maxBranches} onChange={(e) => setMaxBranches(e.target.value)} required /></div>
          <div className="sf-field"><label>Max Users</label><input className="sf-input" type="number" value={maxUsers} onChange={(e) => setMaxUsers(e.target.value)} required /></div>
          <div className="sf-field"><label>Max Monthly Shipments</label><input className="sf-input" type="number" value={maxMonthlyShipments} onChange={(e) => setMaxMonthlyShipments(e.target.value)} required /></div>
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '1rem' }} disabled={createPlan.isPending}>
          Add Subscription Plan
        </button>
      </form>

      {isLoading && <LoadingState />}
      {error && <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />}
      {data && (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr><th>Code</th><th>Name</th><th>Monthly</th><th>Annual</th><th>Branches</th><th>Users</th><th>Monthly Shipments</th><th>Status</th></tr>
            </thead>
            <tbody>
              {data.map((p) => (
                <tr key={p.id}>
                  <td><strong>{p.code}</strong></td>
                  <td>{p.name}</td>
                  <td>${p.monthlyPrice.toFixed(2)}</td>
                  <td>${p.annualPrice.toFixed(2)}</td>
                  <td>{p.maxBranches}</td>
                  <td>{p.maxUsers}</td>
                  <td>{p.maxMonthlyShipments}</td>
                  <td><StatusBadge status={p.isActive ? 'ACTIVE' : 'INACTIVE'} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function HealthPage() {
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['platform-health'],
    queryFn: () => apiRequest<HealthSummary>('/api/v1/platform/health-summary'),
  });

  if (isLoading) return <LoadingState message="Checking platform health..." />;
  if (error || !data) return <ErrorBanner message={(error as Error)?.message ?? 'Health check failed'} onRetry={() => void refetch()} />;

  return (
    <div>
      <PageHeader
        title="System Health Monitoring"
        subtitle={`Overall status: ${data.status} (${data.totalDurationMs.toFixed(1)} ms)`}
        actions={<button type="button" className="sf-btn sf-btn-secondary" onClick={() => void refetch()}>Refresh</button>}
      />
      <div className="sf-grid">
        {Object.entries(data.checks).map(([name, entry]) => (
          <div className="sf-card" key={name}>
            <div className="sf-kpi-label">{name}</div>
            <div style={{ marginTop: '0.5rem' }}><StatusBadge status={entry.status} /></div>
            <div style={{ marginTop: '0.4rem', fontSize: '0.82rem', color: 'var(--sf-text-muted)' }}>{entry.durationMs.toFixed(2)} ms</div>
          </div>
        ))}
      </div>
    </div>
  );
}

export function TicketsPage() {
  const qc = useQueryClient();
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['platform-tickets'],
    queryFn: () => apiRequest<PagedResult<SupportTicket>>('/api/v1/platform/support-tickets?page=1&pageSize=50'),
  });

  const resolveTicket = useMutation({
    mutationFn: ({ id, status }: { id: string; status: string }) =>
      apiRequest<SupportTicket>(`/api/v1/platform/support-tickets/${id}`, {
        method: 'PATCH',
        body: JSON.stringify({ status, resolutionNotes: `Updated to ${status} by Platform Admin` }),
      }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['platform-tickets'] }),
  });

  return (
    <div>
      <PageHeader title="Tenant Support Queue" subtitle="Review and resolve tenant support requests" />
      {isLoading && <LoadingState />}
      {error && <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />}
      {data && data.items.length === 0 && <EmptyState message="No support tickets found." />}
      {data && data.items.length > 0 && (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr><th>Subject</th><th>Priority</th><th>Status</th><th>Created</th><th>Action</th></tr>
            </thead>
            <tbody>
              {data.items.map((t) => (
                <tr key={t.id}>
                  <td><strong>{t.subject}</strong><div style={{ fontSize: '0.8rem', color: 'var(--sf-text-muted)' }}>{t.description}</div></td>
                  <td><StatusBadge status={t.priority} /></td>
                  <td><StatusBadge status={t.status} /></td>
                  <td>{new Date(t.createdAtUtc).toLocaleString()}</td>
                  <td>
                    {t.status !== 'RESOLVED' && (
                      <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => resolveTicket.mutate({ id: t.id, status: 'RESOLVED' })}>
                        Mark Resolved
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
