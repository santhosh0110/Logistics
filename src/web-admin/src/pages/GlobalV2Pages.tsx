import { useEffect, useState, type FormEvent } from 'react';
import { apiRequest } from '../api/client';
import { ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import { LANG_OPTIONS, TIMEZONE_OPTIONS, useGlobal } from '../i18n/globalContext';
import type {
  CompanyBranding,
  CurrencyExchangeRate,
  TenantApiKey,
  WebhookDeliveryLog,
  WebhookSubscription,
} from '../types/api';

export function AdminGlobalV2Page() {
  const { formatDateTime } = useGlobal();
  const [rates, setRates] = useState<CurrencyExchangeRate[]>([]);
  const [branding, setBranding] = useState<CompanyBranding | null>(null);
  const [webhooks, setWebhooks] = useState<WebhookSubscription[]>([]);
  const [logs, setLogs] = useState<WebhookDeliveryLog[]>([]);
  const [apiKeys, setApiKeys] = useState<TenantApiKey[]>([]);
  const [revealedKey, setRevealedKey] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const [quoteCurrency, setQuoteCurrency] = useState('EUR');
  const [fxRate, setFxRate] = useState('0.92');

  const [whName, setWhName] = useState('');
  const [whUrl, setWhUrl] = useState('');
  const [whEvents, setWhEvents] = useState('shipment.booked,shipment.status_updated');

  const [keyName, setKeyName] = useState('');
  const [keyScopes, setKeyScopes] = useState('shipment.book,shipment.view,rate.view');

  const loadAll = async () => {
    setLoading(true);
    setError('');
    try {
      const [fxRes, brRes, whRes, keyRes] = await Promise.all([
        apiRequest<CurrencyExchangeRate[]>('/api/v1/fx-rates'),
        apiRequest<CompanyBranding>('/api/v1/companies/branding'),
        apiRequest<WebhookSubscription[]>('/api/v1/webhooks'),
        apiRequest<TenantApiKey[]>('/api/v1/api-keys'),
      ]);
      setRates(fxRes);
      setBranding(brRes);
      setWebhooks(whRes);
      setApiKeys(keyRes);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load global enterprise settings.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadAll();
  }, []);

  const saveFx = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest('/api/v1/fx-rates', {
        method: 'POST',
        body: JSON.stringify({ quoteCurrencyCode: quoteCurrency.trim().toUpperCase(), rate: Number(fxRate), isActive: true }),
      });
      setNotice(`FX rate for ${quoteCurrency.toUpperCase()} saved.`);
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to save FX rate.');
    }
  };

  const saveBranding = async (e: FormEvent) => {
    e.preventDefault();
    if (!branding) return;
    setError('');
    try {
      const updated = await apiRequest<CompanyBranding>('/api/v1/companies/branding', {
        method: 'PUT',
        body: JSON.stringify(branding),
      });
      setBranding(updated);
      setNotice('White-label branding & global defaults updated.');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update branding.');
    }
  };

  const addWebhook = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest('/api/v1/webhooks', {
        method: 'POST',
        body: JSON.stringify({ name: whName.trim(), targetUrl: whUrl.trim(), subscribedEvents: whEvents.trim() }),
      });
      setWhName('');
      setWhUrl('');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create webhook.');
    }
  };

  const inspectLogs = async (id: string) => {
    try {
      setLogs(await apiRequest<WebhookDeliveryLog[]>(`/api/v1/webhooks/${id}/deliveries`));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load delivery logs.');
    }
  };

  const createApiKey = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    setRevealedKey(null);
    try {
      const res = await apiRequest<{ key: TenantApiKey; plaintextKey: string }>('/api/v1/api-keys', {
        method: 'POST',
        body: JSON.stringify({ name: keyName.trim(), scopes: keyScopes.trim(), expiresInDays: 365 }),
      });
      setRevealedKey(res.plaintextKey);
      setKeyName('');
      await loadAll();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to issue API key.');
    }
  };

  const revokeKey = async (id: string) => {
    await apiRequest(`/api/v1/api-keys/${id}`, { method: 'DELETE' });
    await loadAll();
  };

  return (
    <div style={{ display: 'grid', gap: '1.25rem' }}>
      <PageHeader title="Global Currency FX, Branding, Webhooks & API Keys" subtitle="Configure cross-border defaults, white-label portals, ERP webhooks, and API credentials" />
      {error && <ErrorBanner message={error} onRetry={() => void loadAll()} />}
      {notice && <div className="sf-card" style={{ borderColor: '#10B981', background: '#ECFDF5', color: '#047857' }}>{notice}</div>}
      {loading && <LoadingState />}

      {branding && (
        <form onSubmit={(e) => void saveBranding(e)} className="sf-card">
          <h2 style={{ margin: '0 0 0.85rem', fontSize: '1.05rem', color: 'var(--sf-brand-primary)' }}>White-Label Branding & Regional Defaults</h2>
          <div className="sf-form-grid">
            <div className="sf-field"><label>Primary Color</label><input type="color" className="sf-input" value={branding.brandPrimaryColor} onChange={(e) => setBranding({ ...branding, brandPrimaryColor: e.target.value })} /></div>
            <div className="sf-field"><label>Accent Color</label><input type="color" className="sf-input" value={branding.brandAccentColor} onChange={(e) => setBranding({ ...branding, brandAccentColor: e.target.value })} /></div>
            <div className="sf-field"><label>Logo URL</label><input className="sf-input" value={branding.brandLogoUrl ?? ''} onChange={(e) => setBranding({ ...branding, brandLogoUrl: e.target.value })} placeholder="https://..." /></div>
            <div className="sf-field"><label>Custom Tracking Domain</label><input className="sf-input" value={branding.supportDomain ?? ''} onChange={(e) => setBranding({ ...branding, supportDomain: e.target.value })} placeholder="track.yourcompany.com" /></div>
            <div className="sf-field">
              <label>Default Language</label>
              <select className="sf-select" value={branding.defaultLanguage} onChange={(e) => setBranding({ ...branding, defaultLanguage: e.target.value })}>
                {LANG_OPTIONS.map((l) => <option key={l.code} value={l.code}>{l.label}</option>)}
              </select>
            </div>
            <div className="sf-field">
              <label>Default Unit System</label>
              <select className="sf-select" value={branding.defaultUnitSystem} onChange={(e) => setBranding({ ...branding, defaultUnitSystem: e.target.value })}>
                <option value="METRIC">METRIC (kg / cm)</option>
                <option value="IMPERIAL">IMPERIAL (lb / in)</option>
              </select>
            </div>
            <div className="sf-field">
              <label>Default TimeZone</label>
              <select className="sf-select" value={branding.defaultTimeZoneId} onChange={(e) => setBranding({ ...branding, defaultTimeZoneId: e.target.value })}>
                {TIMEZONE_OPTIONS.map((tz) => <option key={tz} value={tz}>{tz}</option>)}
              </select>
            </div>
            <div className="sf-field"><label>Default Customs Duty %</label><input type="number" step="0.1" className="sf-input" value={branding.customsDutyDefaultPercent} onChange={(e) => setBranding({ ...branding, customsDutyDefaultPercent: Number(e.target.value) })} /></div>
          </div>
          <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.9rem' }}>Save Global Branding</button>
        </form>
      )}

      <div className="sf-card">
        <h2 style={{ margin: '0 0 0.85rem', fontSize: '1.05rem', color: 'var(--sf-brand-primary)' }}>Multi-Currency Exchange Rates</h2>
        <form onSubmit={(e) => void saveFx(e)} className="sf-form-grid" style={{ marginBottom: '0.9rem' }}>
          <div className="sf-field"><label>Quote Currency (ISO 3)</label><input className="sf-input" value={quoteCurrency} onChange={(e) => setQuoteCurrency(e.target.value)} maxLength={3} required /></div>
          <div className="sf-field"><label>Rate (1 Base = X Quote)</label><input type="number" step="0.000001" className="sf-input" value={fxRate} onChange={(e) => setFxRate(e.target.value)} required /></div>
          <div style={{ display: 'flex', alignItems: 'flex-end' }}><button type="submit" className="sf-btn sf-btn-accent">Upsert FX Rate</button></div>
        </form>
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>Pair</th><th>Rate</th><th>Effective</th><th>Action</th></tr></thead>
            <tbody>
              {rates.map((r) => (
                <tr key={r.id}>
                  <td><strong>{r.baseCurrencyCode} / {r.quoteCurrencyCode}</strong></td>
                  <td>{r.rate}</td>
                  <td>{formatDateTime(r.effectiveUtc)}</td>
                  <td><button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => void apiRequest(`/api/v1/fx-rates/${r.id}`, { method: 'DELETE' }).then(() => loadAll())}>Remove</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>

      <div className="sf-card">
        <h2 style={{ margin: '0 0 0.85rem', fontSize: '1.05rem', color: 'var(--sf-brand-primary)' }}>Outbound Signed Webhooks (HMAC-SHA256)</h2>
        <form onSubmit={(e) => void addWebhook(e)} className="sf-form-grid" style={{ marginBottom: '0.9rem' }}>
          <div className="sf-field"><label>Name</label><input className="sf-input" value={whName} onChange={(e) => setWhName(e.target.value)} required placeholder="Shopify Fulfillment" /></div>
          <div className="sf-field"><label>Target URL</label><input className="sf-input" value={whUrl} onChange={(e) => setWhUrl(e.target.value)} required placeholder="https://..." /></div>
          <div className="sf-field"><label>Events</label><input className="sf-input" value={whEvents} onChange={(e) => setWhEvents(e.target.value)} required /></div>
          <div style={{ display: 'flex', alignItems: 'flex-end' }}><button type="submit" className="sf-btn sf-btn-primary">Register Webhook</button></div>
        </form>
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>Name</th><th>URL</th><th>Events</th><th>Actions</th></tr></thead>
            <tbody>
              {webhooks.map((w) => (
                <tr key={w.id}>
                  <td><strong>{w.name}</strong></td>
                  <td>{w.targetUrl}</td>
                  <td>{w.subscribedEvents}</td>
                  <td className="sf-row">
                    <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void inspectLogs(w.id)}>Logs</button>
                    <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => void apiRequest(`/api/v1/webhooks/${w.id}`, { method: 'DELETE' }).then(() => loadAll())}>Delete</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {logs.length > 0 && (
          <div style={{ marginTop: '0.75rem', fontSize: '0.84rem' }}>
            <strong>Recent Delivery Attempts:</strong>
            {logs.map((l) => (
              <div key={l.id} style={{ padding: '0.35rem 0', borderBottom: '1px solid var(--sf-border)' }}>
                {l.eventType} — HTTP {l.httpStatusCode} — {l.succeeded ? 'OK' : l.responseSummary ?? 'Failed'} ({formatDateTime(l.attemptedAtUtc)})
              </div>
            ))}
          </div>
        )}
      </div>

      <div className="sf-card">
        <h2 style={{ margin: '0 0 0.85rem', fontSize: '1.05rem', color: 'var(--sf-brand-primary)' }}>Enterprise REST API Keys (X-Api-Key)</h2>
        {revealedKey && (
          <div className="sf-card" style={{ marginBottom: '0.85rem', background: '#FEF3C7', color: '#92400E' }}>
            <strong>Copy Plaintext Key Now (shown once):</strong> <code>{revealedKey}</code>
          </div>
        )}
        <form onSubmit={(e) => void createApiKey(e)} className="sf-form-grid" style={{ marginBottom: '0.9rem' }}>
          <div className="sf-field"><label>Key Name</label><input className="sf-input" value={keyName} onChange={(e) => setKeyName(e.target.value)} required placeholder="SAP Connector" /></div>
          <div className="sf-field"><label>Permission Scopes</label><input className="sf-input" value={keyScopes} onChange={(e) => setKeyScopes(e.target.value)} required /></div>
          <div style={{ display: 'flex', alignItems: 'flex-end' }}><button type="submit" className="sf-btn sf-btn-primary">Issue API Key</button></div>
        </form>
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>Name</th><th>Prefix</th><th>Scopes</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              {apiKeys.map((k) => (
                <tr key={k.id}>
                  <td><strong>{k.name}</strong></td>
                  <td><code>{k.keyPrefix}...</code></td>
                  <td>{k.scopes}</td>
                  <td><ShipmentStatusBadge status={k.isActive ? 'ACTIVE' : 'CANCELLED'} /></td>
                  <td>{k.isActive && <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => void revokeKey(k.id)}>Revoke</button>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </div>
    </div>
  );
}
