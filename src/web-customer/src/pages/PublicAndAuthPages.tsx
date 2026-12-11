import { useState, type FormEvent } from 'react';
import { useQuery } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { z } from 'zod';
import { apiRequest, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { ErrorBanner, LoadingState, ShipmentStatusBadge } from '../components/ui';
import { useGlobal } from '../i18n/globalContext';
import type { PublicTracking } from '../types/api';

const loginSchema = z.object({
  email: z.string().email('Valid email required'),
  password: z.string().min(1, 'Password required'),
});

export function PublicTrackingPage() {
  const { awb: paramAwb } = useParams<{ awb: string }>();
  const navigate = useNavigate();
  const { t, formatDateTime } = useGlobal();
  const [awbInput, setAwbInput] = useState(paramAwb ?? '');
  const activeAwb = (paramAwb ?? '').trim().toUpperCase();

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['public-track', activeAwb],
    enabled: activeAwb.length > 0,
    queryFn: () => apiRequest<PublicTracking>(`/api/v1/tracking/public/${encodeURIComponent(activeAwb)}`),
    retry: false,
  });

  const handleSearch = (e: FormEvent) => {
    e.preventDefault();
    const cleaned = awbInput.trim().toUpperCase();
    if (cleaned) {
      navigate(`/track/${encodeURIComponent(cleaned)}`);
    }
  };

  const heroStyle = data?.brandPrimaryColor
    ? { background: `linear-gradient(135deg, ${data.brandPrimaryColor}, ${data.brandAccentColor ?? '#0284C7'})` }
    : undefined;

  return (
    <div>
      <section className="sf-hero" style={heroStyle}>
        {data?.brandDisplayName && (
          <div className="sf-row" style={{ marginBottom: '0.5rem' }}>
            {data.brandLogoUrl && <img src={data.brandLogoUrl} alt={data.brandDisplayName} style={{ height: '28px', borderRadius: '4px' }} />}
            <span style={{ fontWeight: 700, fontSize: '0.95rem' }}>{data.brandDisplayName}</span>
          </div>
        )}
        <h1 style={{ margin: 0, fontSize: '1.85rem' }}>{t('trackTitle')}</h1>
        <p style={{ margin: '0.4rem 0 1.1rem', opacity: 0.9 }}>{t('trackSubtitle')}</p>
        <form onSubmit={handleSearch} className="sf-row" style={{ maxWidth: '540px' }}>
          <input
            aria-label="AWB Number"
            className="sf-input"
            placeholder="e.g. SF2600000001"
            value={awbInput}
            onChange={(e) => setAwbInput(e.target.value)}
            style={{ flex: 1 }}
          />
          <button type="submit" className="sf-btn sf-btn-primary">{t('trackBtn')}</button>
        </form>
      </section>

      {isLoading && <LoadingState message={`Looking up AWB ${activeAwb}...`} />}
      {error && <ErrorBanner message={error instanceof ApiError ? error.detail : 'Tracking lookup failed'} onRetry={() => void refetch()} />}

      {data && (
        <section className="sf-card">
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: '0.75rem' }}>
            <div>
              <h2 style={{ margin: 0, color: data.brandPrimaryColor ?? 'var(--sf-brand-primary)' }}>AWB {data.awbNumber}</h2>
              <p style={{ margin: '0.25rem 0 0', color: 'var(--sf-text-muted)' }}>
                {data.originCity}{data.originCountryCode ? ` (${data.originCountryCode})` : ''} → {data.destinationCity}{data.destinationCountryCode ? ` (${data.destinationCountryCode})` : ''} • {data.serviceTypeName}
                {data.isInternational && data.customsStatus ? ` • Customs: ${data.customsStatus}` : ''}
              </p>
            </div>
            <ShipmentStatusBadge status={data.currentStatus} />
          </div>

          <div style={{ marginTop: '1.25rem', borderTop: '1px solid var(--sf-border)', paddingTop: '1rem' }}>
            <h3 style={{ margin: '0 0 0.75rem', fontSize: '1rem' }}>Tracking Timeline</h3>
            <ul style={{ listStyle: 'none', padding: 0, margin: 0, display: 'grid', gap: '0.65rem' }}>
              {data.timeline.map((m, idx) => (
                <li key={`${m.status}-${idx}`} style={{ display: 'flex', justifyContent: 'space-between', gap: '1rem', padding: '0.6rem 0.75rem', background: 'var(--sf-bg-canvas)', borderRadius: '0.45rem' }}>
                  <div>
                    <ShipmentStatusBadge status={m.status} />
                    <span style={{ marginInlineStart: '0.6rem', fontWeight: 500 }}>{m.locationSummary}</span>
                  </div>
                  <span style={{ fontSize: '0.82rem', color: 'var(--sf-text-muted)' }}>{formatDateTime(m.eventUtc)}</span>
                </li>
              ))}
            </ul>
          </div>
        </section>
      )}
    </div>
  );
}

export function CustomerLoginPage() {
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
      navigate('/dashboard', { replace: true });
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Login failed');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div style={{ maxWidth: '420px', margin: '2rem auto' }}>
      <form className="sf-card" onSubmit={(e) => void onSubmit(e)}>
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)', fontSize: '1.35rem' }}>Customer Sign In</h1>
        <p style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>Book shipments, manage addresses, and download invoices.</p>
        {error && <div style={{ marginBottom: '0.85rem' }}><ErrorBanner message={error} /></div>}
        <div className="sf-field" style={{ marginBottom: '0.8rem' }}>
          <label htmlFor="cust-email">Email</label>
          <input id="cust-email" className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} />
        </div>
        <div className="sf-field" style={{ marginBottom: '1rem' }}>
          <label htmlFor="cust-pass">Password</label>
          <input id="cust-pass" className="sf-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} />
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ width: '100%' }} disabled={submitting}>
          {submitting ? 'Signing in...' : 'Sign In'}
        </button>
        <p style={{ fontSize: '0.85rem', marginTop: '0.9rem', textAlign: 'center' }}>
          New shipper? <Link to="/register">Create an account</Link>
        </p>
      </form>
    </div>
  );
}

export function CustomerRegisterPage() {
  const { register } = useAuth();
  const navigate = useNavigate();
  const [companyCode, setCompanyCode] = useState('');
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [phoneNumber, setPhoneNumber] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    if (!companyCode.trim() || !fullName.trim() || !email.trim() || password.length < 8) {
      setError('Company code, full name, valid email, and password (min 8 chars) are required.');
      return;
    }

    setSubmitting(true);
    try {
      await register({ companyCode: companyCode.trim(), fullName: fullName.trim(), email: email.trim(), phoneNumber: phoneNumber.trim(), password });
      navigate('/dashboard', { replace: true });
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Registration failed');
    } finally {
      setSubmitting(false);
    }
  };

  return (
    <div style={{ maxWidth: '480px', margin: '1.5rem auto' }}>
      <form className="sf-card" onSubmit={(e) => void onSubmit(e)}>
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)', fontSize: '1.35rem' }}>Customer Registration</h1>
        <p style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>Register with your carrier&apos;s Company Code.</p>
        {error && <div style={{ marginBottom: '0.85rem' }}><ErrorBanner message={error} /></div>}
        <div className="sf-form-grid">
          <div className="sf-field"><label>Carrier Company Code</label><input className="sf-input" value={companyCode} onChange={(e) => setCompanyCode(e.target.value)} required /></div>
          <div className="sf-field"><label>Full Name</label><input className="sf-input" value={fullName} onChange={(e) => setFullName(e.target.value)} required /></div>
          <div className="sf-field"><label>Email</label><input className="sf-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></div>
          <div className="sf-field"><label>Phone</label><input className="sf-input" value={phoneNumber} onChange={(e) => setPhoneNumber(e.target.value)} required /></div>
        </div>
        <div className="sf-field" style={{ marginTop: '0.85rem', marginBottom: '1rem' }}>
          <label>Password (min 8 chars, mixed case + digit)</label>
          <input className="sf-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ width: '100%' }} disabled={submitting}>
          {submitting ? 'Creating account...' : 'Create Customer Account'}
        </button>
      </form>
    </div>
  );
}
