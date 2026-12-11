import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { apiRequest, ApiError } from '../api/client';
import { EmptyState, ErrorBanner, LoadingState, ShipmentStatusBadge } from '../components/ui';
import { useGlobal } from '../i18n/globalContext';
import type {
  Branch,
  CommercialInvoice,
  CustomerAddress,
  CustomerGdprExport,
  Invoice,
  NotificationItem,
  OnlineCheckoutResponse,
  PagedResult,
  RateEstimateResponse,
  ServiceType,
  ShipmentDetail,
  ShipmentLabel,
  ShipmentSummary,
  SupportTicket,
  ThermalLabel,
} from '../types/api';

function openPrintDocument(html: string) {
  const blob = new Blob([html], { type: 'text/html;charset=utf-8' });
  const url = URL.createObjectURL(blob);
  window.open(url, '_blank', 'noopener');
}

export function CustomerDashboardPage() {
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['cust-shipments'],
    queryFn: () => apiRequest<PagedResult<ShipmentSummary>>('/api/v1/shipments?page=1&pageSize=10'),
  });

  if (isLoading) return <LoadingState />;
  if (error) return <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />;

  const items = data?.items ?? [];
  const inFlight = items.filter((s) => !['DELIVERED', 'CANCELLED', 'RETURNED'].includes(s.currentStatus)).length;

  return (
    <div>
      <div className="sf-row" style={{ justifyContent: 'space-between', marginBottom: '1.25rem' }}>
        <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)' }}>Customer Dashboard</h1>
        <Link to="/book" className="sf-btn sf-btn-primary">New Shipment Booking</Link>
      </div>
      <div className="sf-grid" style={{ marginBottom: '1.5rem' }}>
        <div className="sf-card"><div style={{ color: 'var(--sf-text-muted)', fontSize: '0.8rem' }}>TOTAL SHIPMENTS</div><div style={{ fontSize: '1.6rem', fontWeight: 700, color: 'var(--sf-brand-primary)' }}>{data?.totalCount ?? 0}</div></div>
        <div className="sf-card"><div style={{ color: 'var(--sf-text-muted)', fontSize: '0.8rem' }}>ACTIVE IN-FLIGHT</div><div style={{ fontSize: '1.6rem', fontWeight: 700, color: 'var(--sf-brand-accent)' }}>{inFlight}</div></div>
      </div>

      {items.length === 0 ? (
        <EmptyState message="You have not booked any shipments yet." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>AWB</th><th>Status</th><th>Payment</th><th>Weight</th><th>Total</th><th>Booked</th></tr></thead>
            <tbody>
              {items.map((s) => (
                <tr key={s.id}>
                  <td><Link to={`/shipments/${s.id}`}><strong>{s.awbNumber}</strong></Link></td>
                  <td><ShipmentStatusBadge status={s.currentStatus} /></td>
                  <td>{s.paymentMode} ({s.paymentStatus})</td>
                  <td>{s.chargeableWeightKg.toFixed(3)} kg</td>
                  <td>${s.totalAmount.toFixed(2)}</td>
                  <td>{new Date(s.bookedAtUtc).toLocaleDateString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function BookAndRatePage({ estimateOnly = false }: { estimateOnly?: boolean }) {
  const navigate = useNavigate();
  const { data: branches } = useQuery({ queryKey: ['branches'], queryFn: () => apiRequest<Branch[]>('/api/v1/branches') });
  const { data: services } = useQuery({ queryKey: ['service-types'], queryFn: () => apiRequest<ServiceType[]>('/api/v1/rates/service-types') });
  const { data: addresses } = useQuery({ queryKey: ['my-addresses'], queryFn: () => apiRequest<CustomerAddress[]>('/api/v1/customers/me/addresses') });

  const [originBranchId, setOriginBranchId] = useState('');
  const [destinationBranchId, setDestinationBranchId] = useState('');
  const [serviceTypeId, setServiceTypeId] = useState('');
  const [paymentMode, setPaymentMode] = useState('PREPAID_ONLINE');
  const [codAmount, setCodAmount] = useState('0');
  const [weightKg, setWeightKg] = useState('2');
  const [lengthCm, setLengthCm] = useState('25');
  const [widthCm, setWidthCm] = useState('20');
  const [heightCm, setHeightCm] = useState('15');
  const [pkgDesc, setPkgDesc] = useState('Standard Parcel');

  const [senderName, setSenderName] = useState('');
  const [senderPhone, setSenderPhone] = useState('');
  const [senderCity, setSenderCity] = useState('');
  const [senderLine1, setSenderLine1] = useState('');
  const [receiverName, setReceiverName] = useState('');
  const [receiverPhone, setReceiverPhone] = useState('');
  const [receiverCity, setReceiverCity] = useState('');
  const [receiverLine1, setReceiverLine1] = useState('');
  const [isInternational, setIsInternational] = useState(false);
  const [originCountryCode, setOriginCountryCode] = useState('US');
  const [destinationCountryCode, setDestinationCountryCode] = useState('DE');
  const [hsCode, setHsCode] = useState('');
  const [incoterm, setIncoterm] = useState('DAP');
  const [declaredCustomsValue, setDeclaredCustomsValue] = useState('100');
  const [transactionCurrencyCode, setTransactionCurrencyCode] = useState('');

  const [estimate, setEstimate] = useState<RateEstimateResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const runEstimate = async () => {
    setError(null);
    try {
      const res = await apiRequest<RateEstimateResponse>('/api/v1/rates/estimate', {
        method: 'POST',
        body: JSON.stringify({
          originBranchId,
          destinationBranchId,
          serviceTypeId,
          paymentMode,
          codAmount: Number(codAmount),
          packages: [{ description: pkgDesc, quantity: 1, weightKg: Number(weightKg), lengthCm: Number(lengthCm), widthCm: Number(widthCm), heightCm: Number(heightCm) }],
        }),
      });
      setEstimate(res);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Failed to calculate rate');
    }
  };

  const submitBooking = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      const created = await apiRequest<ShipmentDetail>('/api/v1/shipments', {
        method: 'POST',
        headers: { 'Idempotency-Key': crypto.randomUUID() },
        body: JSON.stringify({
          originBranchId,
          destinationBranchId,
          serviceTypeId,
          senderName,
          senderPhone,
          senderAddress: { addressLine1: senderLine1, city: senderCity, state: 'NA', postalCode: '00000', country: originCountryCode },
          receiverName,
          receiverPhone,
          receiverAddress: { addressLine1: receiverLine1, city: receiverCity, state: 'NA', postalCode: '00000', country: destinationCountryCode },
          paymentMode,
          codAmount: Number(codAmount),
          packages: [{ description: pkgDesc, quantity: 1, weightKg: Number(weightKg), lengthCm: Number(lengthCm), widthCm: Number(widthCm), heightCm: Number(heightCm) }],
          transactionCurrencyCode: transactionCurrencyCode.trim() || null,
          isInternational,
          originCountryCode: isInternational ? originCountryCode.trim().toUpperCase() : null,
          destinationCountryCode: isInternational ? destinationCountryCode.trim().toUpperCase() : null,
          incoterm: isInternational ? incoterm : null,
          hsCode: isInternational ? hsCode.trim() : null,
          declaredCustomsValue: isInternational ? Number(declaredCustomsValue) : null,
          contentDescription: isInternational ? pkgDesc : null,
        }),
      });
      navigate(`/shipments/${created.id}`);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Booking failed');
    }
  };

  return (
    <div>
      <h1 style={{ margin: '0 0 1rem', color: 'var(--sf-brand-primary)' }}>
        {estimateOnly ? 'Shipping Rate Calculator' : 'Create Shipment Booking'}
      </h1>
      {error && <div style={{ marginBottom: '1rem' }}><ErrorBanner message={error} /></div>}

      <form className="sf-card" onSubmit={(e) => void submitBooking(e)}>
        <div className="sf-form-grid">
          <div className="sf-field">
            <label>Origin Branch</label>
            <select className="sf-select" value={originBranchId} onChange={(e) => setOriginBranchId(e.target.value)} required>
              <option value="">Select origin</option>
              {(branches ?? []).map((b) => <option key={b.id} value={b.id}>{b.name} ({b.city})</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Destination Branch</label>
            <select className="sf-select" value={destinationBranchId} onChange={(e) => setDestinationBranchId(e.target.value)} required>
              <option value="">Select destination</option>
              {(branches ?? []).map((b) => <option key={b.id} value={b.id}>{b.name} ({b.city})</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Service Type</label>
            <select className="sf-select" value={serviceTypeId} onChange={(e) => setServiceTypeId(e.target.value)} required>
              <option value="">Select service</option>
              {(services ?? []).map((s) => <option key={s.id} value={s.id}>{s.name} ({s.estimatedDaysMin}-{s.estimatedDaysMax}d)</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Payment Mode</label>
            <select className="sf-select" value={paymentMode} onChange={(e) => setPaymentMode(e.target.value)}>
              <option value="PREPAID_ONLINE">PREPAID_ONLINE</option>
              <option value="CASH_ON_PICKUP">CASH_ON_PICKUP</option>
              <option value="COD">COD</option>
              <option value="CREDIT_ACCOUNT">CREDIT_ACCOUNT</option>
            </select>
          </div>
          {paymentMode === 'COD' && (
            <div className="sf-field"><label>COD Amount</label><input className="sf-input" type="number" step="0.01" value={codAmount} onChange={(e) => setCodAmount(e.target.value)} /></div>
          )}
        </div>

        <h3 style={{ margin: '1.25rem 0 0.6rem', fontSize: '1rem' }}>Package Dimensions & Weight</h3>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Description</label><input className="sf-input" value={pkgDesc} onChange={(e) => setPkgDesc(e.target.value)} required /></div>
          <div className="sf-field"><label>Weight (kg)</label><input className="sf-input" type="number" step="0.01" value={weightKg} onChange={(e) => setWeightKg(e.target.value)} required /></div>
          <div className="sf-field"><label>Length (cm)</label><input className="sf-input" type="number" value={lengthCm} onChange={(e) => setLengthCm(e.target.value)} required /></div>
          <div className="sf-field"><label>Width (cm)</label><input className="sf-input" type="number" value={widthCm} onChange={(e) => setWidthCm(e.target.value)} required /></div>
          <div className="sf-field"><label>Height (cm)</label><input className="sf-input" type="number" value={heightCm} onChange={(e) => setHeightCm(e.target.value)} required /></div>
        </div>

        <div className="sf-row" style={{ marginTop: '1rem' }}>
          <button type="button" className="sf-btn sf-btn-accent" onClick={() => void runEstimate()}>Calculate Rate Quote</button>
        </div>

        {estimate && (
          <div style={{ marginTop: '1rem', padding: '0.9rem', background: '#F1F5F9', borderRadius: '0.45rem' }}>
            <strong>Chargeable Weight:</strong> {estimate.chargeableWeightKg.toFixed(3)} kg |{' '}
            <strong>Subtotal:</strong> {estimate.currencyCode} {estimate.subtotal.toFixed(2)} |{' '}
            <strong>Tax:</strong> {estimate.taxAmount.toFixed(2)} |{' '}
            <strong>Grand Total:</strong> {estimate.currencyCode} {estimate.grandTotal.toFixed(2)}
          </div>
        )}

        {!estimateOnly && (
          <>
            <h3 style={{ margin: '1.25rem 0 0.6rem', fontSize: '1rem' }}>Sender & Receiver</h3>
            {(addresses ?? []).length > 0 && (
              <div className="sf-row" style={{ marginBottom: '0.75rem' }}>
                <select
                  className="sf-select"
                  style={{ maxWidth: '280px' }}
                  onChange={(e) => {
                    const addr = addresses?.find((a) => a.id === e.target.value);
                    if (addr) {
                      setSenderName(addr.contactName);
                      setSenderPhone(addr.contactPhone);
                      setSenderLine1(addr.addressLine1);
                      setSenderCity(addr.city);
                    }
                  }}
                >
                  <option value="">Fill Sender from Address Book...</option>
                  {addresses?.map((a) => <option key={a.id} value={a.id}>{a.label} — {a.city}</option>)}
                </select>
              </div>
            )}
            <div className="sf-form-grid">
              <div className="sf-field"><label>Sender Name</label><input className="sf-input" value={senderName} onChange={(e) => setSenderName(e.target.value)} required /></div>
              <div className="sf-field"><label>Sender Phone</label><input className="sf-input" value={senderPhone} onChange={(e) => setSenderPhone(e.target.value)} required /></div>
              <div className="sf-field"><label>Sender Address</label><input className="sf-input" value={senderLine1} onChange={(e) => setSenderLine1(e.target.value)} required /></div>
              <div className="sf-field"><label>Sender City</label><input className="sf-input" value={senderCity} onChange={(e) => setSenderCity(e.target.value)} required /></div>
              <div className="sf-field"><label>Receiver Name</label><input className="sf-input" value={receiverName} onChange={(e) => setReceiverName(e.target.value)} required /></div>
              <div className="sf-field"><label>Receiver Phone</label><input className="sf-input" value={receiverPhone} onChange={(e) => setReceiverPhone(e.target.value)} required /></div>
              <div className="sf-field"><label>Receiver Address</label><input className="sf-input" value={receiverLine1} onChange={(e) => setReceiverLine1(e.target.value)} required /></div>
              <div className="sf-field"><label>Receiver City</label><input className="sf-input" value={receiverCity} onChange={(e) => setReceiverCity(e.target.value)} required /></div>
            </div>

            <div style={{ marginTop: '1rem', paddingTop: '0.85rem', borderTop: '1px solid var(--sf-border)' }}>
              <label style={{ display: 'inline-flex', alignItems: 'center', gap: '0.45rem', fontWeight: 600 }}>
                <input type="checkbox" checked={isInternational} onChange={(e) => setIsInternational(e.target.checked)} />
                International Cross-Border Customs Shipment
              </label>
              <div className="sf-form-grid" style={{ marginTop: '0.65rem' }}>
                <div className="sf-field"><label>Transaction Currency (ISO, optional)</label><input className="sf-input" placeholder="e.g. EUR, GBP" value={transactionCurrencyCode} onChange={(e) => setTransactionCurrencyCode(e.target.value)} /></div>
                {isInternational && (
                  <>
                    <div className="sf-field"><label>Origin Country</label><input className="sf-input" value={originCountryCode} onChange={(e) => setOriginCountryCode(e.target.value)} required /></div>
                    <div className="sf-field"><label>Dest Country</label><input className="sf-input" value={destinationCountryCode} onChange={(e) => setDestinationCountryCode(e.target.value)} required /></div>
                    <div className="sf-field"><label>HS Tariff Code</label><input className="sf-input" value={hsCode} onChange={(e) => setHsCode(e.target.value)} required placeholder="8517.13" /></div>
                    <div className="sf-field">
                      <label>Incoterm</label>
                      <select className="sf-select" value={incoterm} onChange={(e) => setIncoterm(e.target.value)}>
                        <option value="DAP">DAP</option>
                        <option value="DDP">DDP</option>
                        <option value="DDU">DDU</option>
                        <option value="EXW">EXW</option>
                      </select>
                    </div>
                    <div className="sf-field"><label>Declared Customs Value</label><input className="sf-input" type="number" step="0.01" value={declaredCustomsValue} onChange={(e) => setDeclaredCustomsValue(e.target.value)} required /></div>
                  </>
                )}
              </div>
            </div>
            <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '1.1rem' }}>Confirm & Book Shipment</button>
          </>
        )}
      </form>
    </div>
  );
}

export function CustomerShipmentsPage() {
  const { formatWeight, formatDateTime } = useGlobal();
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['cust-shipments-list'],
    queryFn: () => apiRequest<PagedResult<ShipmentSummary>>('/api/v1/shipments?page=1&pageSize=50'),
  });

  if (isLoading) return <LoadingState />;
  if (error) return <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />;
  if (!data || data.items.length === 0) return <EmptyState message="No shipments found." />;

  return (
    <div>
      <h1 style={{ margin: '0 0 1rem', color: 'var(--sf-brand-primary)' }}>My Shipments</h1>
      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>AWB</th><th>Status</th><th>Payment</th><th>Weight</th><th>Total</th><th>Booked</th></tr></thead>
          <tbody>
            {data.items.map((s) => (
              <tr key={s.id}>
                <td><Link to={`/shipments/${s.id}`}><strong>{s.awbNumber}</strong></Link></td>
                <td><ShipmentStatusBadge status={s.currentStatus} /></td>
                <td>{s.paymentMode} / {s.paymentStatus}</td>
                <td>{formatWeight(s.chargeableWeightKg)}</td>
                <td>{s.currencyCode ?? 'USD'} {s.totalAmount.toFixed(2)}</td>
                <td>{formatDateTime(s.bookedAtUtc)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}

export function CustomerShipmentDetailPage() {
  const { id } = useParams<{ id: string }>();
  const qc = useQueryClient();
  const [actionError, setActionError] = useState<string | null>(null);
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['cust-shipment', id],
    enabled: Boolean(id),
    queryFn: () => apiRequest<ShipmentDetail>(`/api/v1/shipments/${id}`),
  });
  const { data: label } = useQuery({
    queryKey: ['cust-shipment-label', id],
    enabled: Boolean(id),
    queryFn: () => apiRequest<ShipmentLabel>(`/api/v1/shipments/${id}/label`),
  });

  const cancelMutation = useMutation({
    mutationFn: () => apiRequest<ShipmentDetail>(`/api/v1/shipments/${id}/cancel`, {
      method: 'POST',
      body: JSON.stringify({ reason: 'Cancelled by customer via portal' }),
    }),
    onSuccess: () => {
      setActionError(null);
      void qc.invalidateQueries({ queryKey: ['cust-shipment', id] });
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.detail : 'Cancel failed'),
  });

  if (isLoading) return <LoadingState />;
  if (error || !data) return <ErrorBanner message={(error as Error)?.message ?? 'Not found'} onRetry={() => void refetch()} />;

  return (
    <div style={{ display: 'grid', gap: '1rem' }}>
      {actionError && <ErrorBanner message={actionError} />}
      <section className="sf-card">
        <div className="sf-row" style={{ justifyContent: 'space-between' }}>
          <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)' }}>AWB {data.awbNumber}</h1>
          <div className="sf-row">
            <ShipmentStatusBadge status={data.currentStatus} />
            <button
              type="button"
              className="sf-btn sf-btn-secondary sf-btn-sm"
              onClick={() => void apiRequest<ThermalLabel>(`/api/v1/shipments/${id}/thermal-label`).then((r) => openPrintDocument(r.html4x6Document))}
            >
              Print 4x6 Label
            </button>
            {data.isInternational && (
              <button
                type="button"
                className="sf-btn sf-btn-secondary sf-btn-sm"
                onClick={() => void apiRequest<CommercialInvoice>(`/api/v1/shipments/${id}/commercial-invoice`).then((r) => openPrintDocument(r.htmlDocument))}
              >
                Commercial Invoice
              </button>
            )}
            {['BOOKED', 'PICKUP_ASSIGNED'].includes(data.currentStatus) && (
              <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => cancelMutation.mutate()}>Cancel Shipment</button>
            )}
          </div>
        </div>
        <p style={{ color: 'var(--sf-text-muted)' }}>
          Sender: {data.senderName} ({data.senderPhone}) → Receiver: {data.receiverName} ({data.receiverPhone}) | Total: {data.currencyCode ?? 'USD'} {data.totalAmount.toFixed(2)}
          {data.hsCode ? ` | HS: ${data.hsCode} (${data.incoterm ?? 'DAP'})` : ''}
        </p>
        {label && (
          <div style={{ marginTop: '0.75rem' }}>
            <img alt={`AWB ${label.awbNumber} barcode`} src={`data:image/svg+xml;base64,${label.barcodeSvgBase64}`} style={{ border: '1px solid var(--sf-border)', borderRadius: '0.35rem' }} />
          </div>
        )}
      </section>

      <section className="sf-card">
        <h2 style={{ margin: '0 0 0.75rem', fontSize: '1.05rem' }}>Timeline</h2>
        {data.trackings.map((t) => (
          <div key={t.id} style={{ padding: '0.5rem 0', borderBottom: '1px solid var(--sf-border)', display: 'flex', justifyContent: 'space-between' }}>
            <div><ShipmentStatusBadge status={t.status} /> <span style={{ marginLeft: '0.5rem' }}>{t.locationSummary}</span>{t.remarks ? ` — ${t.remarks}` : ''}</div>
            <span style={{ fontSize: '0.82rem', color: 'var(--sf-text-muted)' }}>{new Date(t.eventUtc).toLocaleString()}</span>
          </div>
        ))}
      </section>
    </div>
  );
}

export function AddressBookPage() {
  const qc = useQueryClient();
  const [label, setLabel] = useState('');
  const [contactName, setContactName] = useState('');
  const [contactPhone, setContactPhone] = useState('');
  const [addressLine1, setAddressLine1] = useState('');
  const [city, setCity] = useState('');
  const [state, setState] = useState('');
  const [postalCode, setPostalCode] = useState('');
  const [country, setCountry] = useState('US');

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['my-addresses'],
    queryFn: () => apiRequest<CustomerAddress[]>('/api/v1/customers/me/addresses'),
  });

  const addMutation = useMutation({
    mutationFn: () => apiRequest<CustomerAddress>('/api/v1/customers/me/addresses', {
      method: 'POST',
      body: JSON.stringify({ label, contactName, contactPhone, addressLine1, city, state, postalCode, country, isDefault: false }),
    }),
    onSuccess: () => {
      setLabel('');
      setAddressLine1('');
      void qc.invalidateQueries({ queryKey: ['my-addresses'] });
    },
  });

  const deleteMutation = useMutation({
    mutationFn: (id: string) => apiRequest<void>(`/api/v1/customers/me/addresses/${id}`, { method: 'DELETE' }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['my-addresses'] }),
  });

  return (
    <div>
      <h1 style={{ margin: '0 0 1rem', color: 'var(--sf-brand-primary)' }}>Saved Address Book</h1>
      <form className="sf-card" style={{ marginBottom: '1rem' }} onSubmit={(e) => { e.preventDefault(); addMutation.mutate(); }}>
        <div className="sf-form-grid">
          <div className="sf-field"><label>Label</label><input className="sf-input" value={label} onChange={(e) => setLabel(e.target.value)} required /></div>
          <div className="sf-field"><label>Contact Name</label><input className="sf-input" value={contactName} onChange={(e) => setContactName(e.target.value)} required /></div>
          <div className="sf-field"><label>Contact Phone</label><input className="sf-input" value={contactPhone} onChange={(e) => setContactPhone(e.target.value)} required /></div>
          <div className="sf-field"><label>Address Line 1</label><input className="sf-input" value={addressLine1} onChange={(e) => setAddressLine1(e.target.value)} required /></div>
          <div className="sf-field"><label>City</label><input className="sf-input" value={city} onChange={(e) => setCity(e.target.value)} required /></div>
          <div className="sf-field"><label>State</label><input className="sf-input" value={state} onChange={(e) => setState(e.target.value)} required /></div>
          <div className="sf-field"><label>Postal Code</label><input className="sf-input" value={postalCode} onChange={(e) => setPostalCode(e.target.value)} required /></div>
          <div className="sf-field"><label>Country</label><input className="sf-input" value={country} onChange={(e) => setCountry(e.target.value)} required /></div>
        </div>
        <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.9rem' }}>Save Address</button>
      </form>

      {isLoading && <LoadingState />}
      {error && <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />}
      <div className="sf-grid">
        {(data ?? []).map((a) => (
          <div key={a.id} className="sf-card">
            <strong>{a.label}</strong>
            <div style={{ fontSize: '0.88rem', color: 'var(--sf-text-muted)', marginTop: '0.35rem' }}>
              {a.contactName} ({a.contactPhone})<br />{a.addressLine1}, {a.city}, {a.state} {a.postalCode}
            </div>
            <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" style={{ marginTop: '0.6rem' }} onClick={() => deleteMutation.mutate(a.id)}>Delete</button>
          </div>
        ))}
      </div>
    </div>
  );
}

export function CustomerInvoicesPage() {
  const [checkoutInfo, setCheckoutInfo] = useState<OnlineCheckoutResponse | null>(null);
  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['cust-invoices'],
    queryFn: () => apiRequest<PagedResult<Invoice>>('/api/v1/invoices?page=1&pageSize=30'),
  });

  const payMutation = useMutation({
    mutationFn: (invoiceId: string) => apiRequest<OnlineCheckoutResponse>('/api/v1/payments/online-checkout', {
      method: 'POST',
      body: JSON.stringify({ invoiceId }),
    }),
    onSuccess: (res) => setCheckoutInfo(res),
  });

  if (isLoading) return <LoadingState />;
  if (error) return <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />;

  return (
    <div>
      <h1 style={{ margin: '0 0 1rem', color: 'var(--sf-brand-primary)' }}>Invoices & Payments</h1>
      {checkoutInfo && (
        <div className="sf-card" style={{ marginBottom: '1rem', borderColor: 'var(--sf-brand-accent)' }}>
          <strong>Gateway Checkout Ready:</strong> Ref {checkoutInfo.gatewayReference} —{' '}
          <a href={checkoutInfo.checkoutUrl} target="_blank" rel="noreferrer">Open Checkout</a>
        </div>
      )}
      {(!data || data.items.length === 0) ? (
        <EmptyState message="No invoices available." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>Invoice #</th><th>Grand Total</th><th>Paid</th><th>Status</th><th>Action</th></tr></thead>
            <tbody>
              {data.items.map((inv) => (
                <tr key={inv.id}>
                  <td><strong>{inv.invoiceNumber}</strong></td>
                  <td>${inv.grandTotal.toFixed(2)}</td>
                  <td>${inv.paidAmount.toFixed(2)}</td>
                  <td><ShipmentStatusBadge status={inv.status} /></td>
                  <td>
                    {inv.status !== 'PAID' && inv.status !== 'VOID' && (
                      <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => payMutation.mutate(inv.id)}>Pay Online</button>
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

export function CustomerSupportAndNotificationsPage() {
  const qc = useQueryClient();
  const [subject, setSubject] = useState('');
  const [description, setDescription] = useState('');
  const [gdprStatus, setGdprStatus] = useState<string | null>(null);
  const { data: tickets } = useQuery({
    queryKey: ['cust-tickets'],
    queryFn: () => apiRequest<PagedResult<SupportTicket>>('/api/v1/support/tickets?page=1&pageSize=20'),
  });
  const { data: notifications } = useQuery({
    queryKey: ['cust-notifications'],
    queryFn: () => apiRequest<PagedResult<NotificationItem>>('/api/v1/notifications?page=1&pageSize=20'),
  });

  const createTicket = useMutation({
    mutationFn: () => apiRequest<SupportTicket>('/api/v1/support/tickets', {
      method: 'POST',
      body: JSON.stringify({ subject, description, priority: 'MEDIUM' }),
    }),
    onSuccess: () => {
      setSubject('');
      setDescription('');
      void qc.invalidateQueries({ queryKey: ['cust-tickets'] });
    },
  });

  const downloadGdprExport = async () => {
    const exported = await apiRequest<CustomerGdprExport>('/api/v1/customers/me/export-data');
    const blob = new Blob([JSON.stringify(exported, null, 2)], { type: 'application/json' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `shipflow-gdpr-${exported.customerCode}.json`;
    link.click();
    setGdprStatus(`Exported GDPR JSON archive for ${exported.email}.`);
  };

  const anonymizeAccount = async () => {
    if (!window.confirm('Redact personal contact identifiers for GDPR privacy compliance?')) return;
    const res = await apiRequest<{ message: string }>('/api/v1/customers/me/anonymize', { method: 'POST' });
    setGdprStatus(res.message);
  };

  return (
    <div style={{ display: 'grid', gap: '1.25rem' }}>
      <h1 style={{ margin: 0, color: 'var(--sf-brand-primary)' }}>Support, Notifications & GDPR Privacy</h1>
      <div className="sf-card">
        <h2 style={{ margin: '0 0 0.5rem', fontSize: '1.05rem' }}>Global Data Privacy (GDPR)</h2>
        {gdprStatus && <p style={{ color: '#047857', fontWeight: 600 }}>{gdprStatus}</p>}
        <div className="sf-row">
          <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void downloadGdprExport()}>
            Download My Data (JSON)
          </button>
          <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => void anonymizeAccount()}>
            Anonymize Personal Data
          </button>
        </div>
      </div>
      <form className="sf-card" onSubmit={(e) => { e.preventDefault(); createTicket.mutate(); }}>
        <h2 style={{ margin: '0 0 0.75rem', fontSize: '1.05rem' }}>Raise Support Ticket</h2>
        <div className="sf-field" style={{ marginBottom: '0.75rem' }}><label>Subject</label><input className="sf-input" value={subject} onChange={(e) => setSubject(e.target.value)} required /></div>
        <div className="sf-field" style={{ marginBottom: '0.75rem' }}><label>Description</label><textarea className="sf-textarea" rows={3} value={description} onChange={(e) => setDescription(e.target.value)} required /></div>
        <button type="submit" className="sf-btn sf-btn-primary">Submit Ticket</button>
      </form>

      <div className="sf-grid">
        <div className="sf-card">
          <h3 style={{ marginTop: 0 }}>My Support Tickets</h3>
          {(tickets?.items ?? []).map((t) => (
            <div key={t.id} style={{ padding: '0.5rem 0', borderBottom: '1px solid var(--sf-border)' }}>
              <strong>{t.subject}</strong> — <ShipmentStatusBadge status={t.status} />
            </div>
          ))}
        </div>
        <div className="sf-card">
          <h3 style={{ marginTop: 0 }}>Notifications</h3>
          {(notifications?.items ?? []).map((n) => (
            <div key={n.id} style={{ padding: '0.5rem 0', borderBottom: '1px solid var(--sf-border)' }}>
              <strong>{n.title}</strong><div style={{ fontSize: '0.84rem', color: 'var(--sf-text-muted)' }}>{n.message}</div>
            </div>
          ))}
        </div>
      </div>
    </div>
  );
}
