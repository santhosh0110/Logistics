import { useState, type FormEvent } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useNavigate } from 'react-router-dom';
import { apiRequest, ApiError } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { Drawer, EmptyState, ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import { useGlobal } from '../i18n/globalContext';
import type {
  Branch,
  CustomerItem,
  PagedResult,
  PickupItem,
  RateEstimateResponse,
  ServiceType,
  ShipmentDetail,
  ShipmentSummary,
  UserItem,
} from '../types/api';

export function AdminBookShipmentPage() {
  const navigate = useNavigate();
  const { activeBranchId } = useAuth();
  const { data: customers } = useQuery({ queryKey: ['admin-customers'], queryFn: () => apiRequest<PagedResult<CustomerItem>>('/api/v1/customers?page=1&pageSize=100') });
  const { data: branches } = useQuery({ queryKey: ['admin-branches'], queryFn: () => apiRequest<Branch[]>('/api/v1/branches') });
  const { data: services } = useQuery({ queryKey: ['admin-services'], queryFn: () => apiRequest<ServiceType[]>('/api/v1/rates/service-types') });

  const [customerId, setCustomerId] = useState('');
  const [originBranchId, setOriginBranchId] = useState(activeBranchId);
  const [destinationBranchId, setDestinationBranchId] = useState('');
  const [serviceTypeId, setServiceTypeId] = useState('');
  const [paymentMode, setPaymentMode] = useState('CASH_ON_PICKUP');
  const [codAmount, setCodAmount] = useState('0');
  const [weightKg, setWeightKg] = useState('2');
  const [lengthCm, setLengthCm] = useState('20');
  const [widthCm, setWidthCm] = useState('20');
  const [heightCm, setHeightCm] = useState('20');
  const [senderName, setSenderName] = useState('');
  const [senderPhone, setSenderPhone] = useState('');
  const [senderCity, setSenderCity] = useState('');
  const [receiverName, setReceiverName] = useState('');
  const [receiverPhone, setReceiverPhone] = useState('');
  const [receiverCity, setReceiverCity] = useState('');
  const [isInternational, setIsInternational] = useState(false);
  const [originCountryCode, setOriginCountryCode] = useState('US');
  const [destinationCountryCode, setDestinationCountryCode] = useState('DE');
  const [hsCode, setHsCode] = useState('');
  const [incoterm, setIncoterm] = useState('DAP');
  const [declaredCustomsValue, setDeclaredCustomsValue] = useState('100');
  const [transactionCurrencyCode, setTransactionCurrencyCode] = useState('');
  const [quote, setQuote] = useState<RateEstimateResponse | null>(null);
  const [error, setError] = useState<string | null>(null);

  const runEstimate = async () => {
    setError(null);
    try {
      const res = await apiRequest<RateEstimateResponse>('/api/v1/rates/estimate', {
        method: 'POST',
        body: JSON.stringify({
          originBranchId, destinationBranchId, serviceTypeId, paymentMode, codAmount: Number(codAmount),
          packages: [{ description: 'Parcel', quantity: 1, weightKg: Number(weightKg), lengthCm: Number(lengthCm), widthCm: Number(widthCm), heightCm: Number(heightCm) }],
        }),
      });
      setQuote(res);
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Rate quote failed');
    }
  };

  const onBook = async (e: FormEvent) => {
    e.preventDefault();
    setError(null);
    try {
      await apiRequest<ShipmentDetail>('/api/v1/shipments', {
        method: 'POST',
        headers: { 'Idempotency-Key': crypto.randomUUID() },
        body: JSON.stringify({
          customerId, originBranchId, destinationBranchId, serviceTypeId,
          senderName, senderPhone, senderAddress: { addressLine1: 'Origin Address', city: senderCity, state: 'NA', postalCode: '00000', country: originCountryCode },
          receiverName, receiverPhone, receiverAddress: { addressLine1: 'Dest Address', city: receiverCity, state: 'NA', postalCode: '00000', country: destinationCountryCode },
          paymentMode, codAmount: Number(codAmount),
          packages: [{ description: 'Parcel', quantity: 1, weightKg: Number(weightKg), lengthCm: Number(lengthCm), widthCm: Number(widthCm), heightCm: Number(heightCm) }],
          transactionCurrencyCode: transactionCurrencyCode.trim() || null,
          isInternational,
          originCountryCode: isInternational ? originCountryCode.trim().toUpperCase() : null,
          destinationCountryCode: isInternational ? destinationCountryCode.trim().toUpperCase() : null,
          incoterm: isInternational ? incoterm : null,
          hsCode: isInternational ? hsCode.trim() : null,
          declaredCustomsValue: isInternational ? Number(declaredCustomsValue) : null,
          contentDescription: isInternational ? 'Commercial Parcel' : null,
        }),
      });
      navigate('/shipments');
    } catch (err) {
      setError(err instanceof ApiError ? err.detail : 'Booking failed');
    }
  };

  return (
    <div>
      <PageHeader title="Admin-Assisted Shipment Booking" subtitle="Create bookings on behalf of retail or B2B customers" />
      {error && <div style={{ marginBottom: '1rem' }}><ErrorBanner message={error} /></div>}
      <form className="sf-card" onSubmit={(e) => void onBook(e)}>
        <div className="sf-form-grid">
          <div className="sf-field">
            <label>Customer</label>
            <select className="sf-select" value={customerId} onChange={(e) => setCustomerId(e.target.value)} required>
              <option value="">Select customer</option>
              {(customers?.items ?? []).map((c) => <option key={c.id} value={c.id}>{c.customerCode} — {c.name}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Origin Branch</label>
            <select className="sf-select" value={originBranchId} onChange={(e) => setOriginBranchId(e.target.value)} required>
              <option value="">Select origin</option>
              {(branches ?? []).map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Destination Branch</label>
            <select className="sf-select" value={destinationBranchId} onChange={(e) => setDestinationBranchId(e.target.value)} required>
              <option value="">Select destination</option>
              {(branches ?? []).map((b) => <option key={b.id} value={b.id}>{b.name}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Service Type</label>
            <select className="sf-select" value={serviceTypeId} onChange={(e) => setServiceTypeId(e.target.value)} required>
              <option value="">Select service</option>
              {(services ?? []).map((s) => <option key={s.id} value={s.id}>{s.name}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label>Payment Mode</label>
            <select className="sf-select" value={paymentMode} onChange={(e) => setPaymentMode(e.target.value)}>
              <option value="CASH_ON_PICKUP">CASH_ON_PICKUP</option>
              <option value="PREPAID_ONLINE">PREPAID_ONLINE</option>
              <option value="COD">COD</option>
              <option value="CREDIT_ACCOUNT">CREDIT_ACCOUNT</option>
            </select>
          </div>
          {paymentMode === 'COD' && <div className="sf-field"><label>COD Amount</label><input className="sf-input" type="number" step="0.01" value={codAmount} onChange={(e) => setCodAmount(e.target.value)} /></div>}
          <div className="sf-field"><label>Weight (kg)</label><input className="sf-input" type="number" step="0.01" value={weightKg} onChange={(e) => setWeightKg(e.target.value)} required /></div>
          <div className="sf-field"><label>L x W x H (cm)</label><div className="sf-row"><input className="sf-input" type="number" value={lengthCm} onChange={(e) => setLengthCm(e.target.value)} /><input className="sf-input" type="number" value={widthCm} onChange={(e) => setWidthCm(e.target.value)} /><input className="sf-input" type="number" value={heightCm} onChange={(e) => setHeightCm(e.target.value)} /></div></div>
          <div className="sf-field"><label>Sender Name</label><input className="sf-input" value={senderName} onChange={(e) => setSenderName(e.target.value)} required /></div>
          <div className="sf-field"><label>Sender Phone</label><input className="sf-input" value={senderPhone} onChange={(e) => setSenderPhone(e.target.value)} required /></div>
          <div className="sf-field"><label>Sender City</label><input className="sf-input" value={senderCity} onChange={(e) => setSenderCity(e.target.value)} required /></div>
          <div className="sf-field"><label>Receiver Name</label><input className="sf-input" value={receiverName} onChange={(e) => setReceiverName(e.target.value)} required /></div>
          <div className="sf-field"><label>Receiver Phone</label><input className="sf-input" value={receiverPhone} onChange={(e) => setReceiverPhone(e.target.value)} required /></div>
          <div className="sf-field"><label>Receiver City</label><input className="sf-input" value={receiverCity} onChange={(e) => setReceiverCity(e.target.value)} required /></div>
          <div className="sf-field"><label>Currency (ISO, optional)</label><input className="sf-input" placeholder="e.g. EUR" value={transactionCurrencyCode} onChange={(e) => setTransactionCurrencyCode(e.target.value)} /></div>
          <div className="sf-field" style={{ justifyContent: 'flex-end' }}>
            <label><input type="checkbox" checked={isInternational} onChange={(e) => setIsInternational(e.target.checked)} /> International Customs Shipment</label>
          </div>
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
        <div className="sf-row" style={{ marginTop: '1rem' }}>
          <button type="button" className="sf-btn sf-btn-accent" onClick={() => void runEstimate()}>Preview Quote</button>
          <button type="submit" className="sf-btn sf-btn-primary">Create Booking</button>
        </div>
        {quote && <p style={{ marginTop: '0.75rem' }}><strong>Quote:</strong> {quote.currencyCode} {quote.grandTotal.toFixed(2)} ({quote.chargeableWeightKg.toFixed(3)} kg)</p>}
      </form>
    </div>
  );
}

export function AdminShipmentsPage() {
  const qc = useQueryClient();
  const { formatWeight, formatDateTime } = useGlobal();
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState('');
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [actionReason, setActionReason] = useState('Operations action');
  const [actionError, setActionError] = useState<string | null>(null);

  const { data, isLoading, error, refetch } = useQuery({
    queryKey: ['admin-shipments', search, statusFilter],
    queryFn: () => apiRequest<PagedResult<ShipmentSummary>>(`/api/v1/shipments?search=${encodeURIComponent(search)}&status=${encodeURIComponent(statusFilter)}&page=1&pageSize=50`),
  });

  const { data: detail } = useQuery({
    queryKey: ['admin-shipment-detail', selectedId],
    enabled: Boolean(selectedId),
    queryFn: () => apiRequest<ShipmentDetail>(`/api/v1/shipments/${selectedId}`),
  });

  const mutateState = useMutation({
    mutationFn: ({ id, action }: { id: string; action: 'hold' | 'release-hold' | 'cancel' | 'customs-clearance' | 'customs-hold' | 'customs-release' }) =>
      apiRequest<ShipmentDetail>(`/api/v1/shipments/${id}/${action}`, {
        method: 'POST',
        body: JSON.stringify({ reason: actionReason }),
      }),
    onSuccess: () => {
      setActionError(null);
      void qc.invalidateQueries({ queryKey: ['admin-shipments'] });
      void qc.invalidateQueries({ queryKey: ['admin-shipment-detail', selectedId] });
    },
    onError: (err) => setActionError(err instanceof ApiError ? err.detail : 'State action failed'),
  });

  const exportCsv = () => {
    if (!data?.items.length) return;
    const rows = [
      ['AWB', 'Status', 'PaymentMode', 'PaymentStatus', 'Currency', 'Total', 'WeightKg', 'International', 'CustomsStatus'].join(','),
      ...data.items.map((s) =>
        [s.awbNumber, s.currentStatus, s.paymentMode, s.paymentStatus, s.currencyCode ?? 'USD', s.totalAmount.toFixed(2), s.chargeableWeightKg.toFixed(3), String(Boolean(s.isInternational)), s.customsStatus ?? 'NOT_REQUIRED'].join(',')
      ),
    ];
    const blob = new Blob([rows.join('\n')], { type: 'text/csv;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = `shipflow-shipments-${Date.now()}.csv`;
    link.click();
  };

  const openHtml = (html: string) => {
    const blob = new Blob([html], { type: 'text/html;charset=utf-8' });
    window.open(URL.createObjectURL(blob), '_blank', 'noopener');
  };

  return (
    <div>
      <PageHeader
        title="Shipment Operations"
        subtitle="Master shipment directory, cross-border customs, thermal labels & CSV export"
        actions={
          <div className="sf-row">
            <input className="sf-input" style={{ width: '210px' }} placeholder="Search AWB / Name" value={search} onChange={(e) => setSearch(e.target.value)} />
            <select className="sf-select" style={{ width: '190px' }} value={statusFilter} onChange={(e) => setStatusFilter(e.target.value)}>
              <option value="">All Statuses</option>
              <option value="BOOKED">BOOKED</option>
              <option value="ORIGIN_RECEIVED">ORIGIN_RECEIVED</option>
              <option value="CUSTOMS_CLEARANCE">CUSTOMS_CLEARANCE</option>
              <option value="CUSTOMS_HELD">CUSTOMS_HELD</option>
              <option value="IN_TRANSIT">IN_TRANSIT</option>
              <option value="OUT_FOR_DELIVERY">OUT_FOR_DELIVERY</option>
              <option value="DELIVERED">DELIVERED</option>
              <option value="ON_HOLD">ON_HOLD</option>
            </select>
            <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={exportCsv}>Export CSV</button>
          </div>
        }
      />

      {isLoading && <LoadingState />}
      {error && <ErrorBanner message={(error as Error).message} onRetry={() => void refetch()} />}
      {!isLoading && data && data.items.length === 0 && <EmptyState message="No shipments match your filter." />}
      {data && data.items.length > 0 && (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead><tr><th>AWB</th><th>Status</th><th>Payment</th><th>Weight</th><th>Total</th><th>Action</th></tr></thead>
            <tbody>
              {data.items.map((s) => (
                <tr key={s.id}>
                  <td><strong>{s.awbNumber}</strong> {s.isInternational && <span className="sf-badge sf-badge-indigo">INTL</span>}</td>
                  <td><ShipmentStatusBadge status={s.currentStatus} /></td>
                  <td>{s.paymentMode} / {s.paymentStatus}</td>
                  <td>{formatWeight(s.chargeableWeightKg)}</td>
                  <td>{s.currencyCode ?? 'USD'} {s.totalAmount.toFixed(2)}</td>
                  <td><button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => setSelectedId(s.id)}>Inspect</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}

      <Drawer title={detail ? `AWB ${detail.awbNumber}` : 'Shipment Timeline'} open={Boolean(selectedId)} onClose={() => setSelectedId(null)}>
        {detail && (
          <div style={{ display: 'grid', gap: '0.9rem' }}>
            {actionError && <ErrorBanner message={actionError} />}
            <div><ShipmentStatusBadge status={detail.currentStatus} /> <span style={{ marginInlineStart: '0.5rem' }}>{detail.senderName} → {detail.receiverName}</span></div>
            <div className="sf-row">
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void apiRequest<{ html4x6Document: string }>(`/api/v1/shipments/${detail.id}/thermal-label`).then((r) => openHtml(r.html4x6Document))}>Print 4x6 Label</button>
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => void apiRequest<{ htmlDocument: string }>(`/api/v1/shipments/${detail.id}/commercial-invoice`).then((r) => openHtml(r.htmlDocument))}>Commercial Invoice</button>
            </div>
            <div className="sf-row">
              <input className="sf-input" value={actionReason} onChange={(e) => setActionReason(e.target.value)} placeholder="Reason / remarks" />
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'hold' })}>Hold</button>
              <button type="button" className="sf-btn sf-btn-accent sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'release-hold' })}>Release</button>
              <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'customs-clearance' })}>Customs In</button>
              <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'customs-hold' })}>Customs Hold</button>
              <button type="button" className="sf-btn sf-btn-accent sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'customs-release' })}>Customs Release</button>
              <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => mutateState.mutate({ id: detail.id, action: 'cancel' })}>Cancel</button>
            </div>
            <div>
              <h3 style={{ fontSize: '0.95rem' }}>Immutable Tracking History</h3>
              {detail.trackings.map((t) => (
                <div key={t.id} style={{ padding: '0.45rem 0', borderBottom: '1px solid var(--sf-border)', fontSize: '0.84rem' }}>
                  <ShipmentStatusBadge status={t.status} /> <strong>{t.locationSummary}</strong>
                  <div style={{ color: 'var(--sf-text-muted)' }}>{t.remarks} • {formatDateTime(t.eventUtc)}</div>
                </div>
              ))}
            </div>
          </div>
        )}
      </Drawer>
    </div>
  );
}

export function AdminPickupsPage() {
  const qc = useQueryClient();
  const [agentId, setAgentId] = useState('');
  const { data: pickups, isLoading } = useQuery({ queryKey: ['admin-pickups'], queryFn: () => apiRequest<PagedResult<PickupItem>>('/api/v1/pickups?page=1&pageSize=50') });
  const { data: users } = useQuery({ queryKey: ['admin-users'], queryFn: () => apiRequest<PagedResult<UserItem>>('/api/v1/users?page=1&pageSize=100') });

  const assignMutation = useMutation({
    mutationFn: (pickupId: string) => apiRequest<PickupItem>(`/api/v1/pickups/${pickupId}/assign`, {
      method: 'POST',
      body: JSON.stringify({ agentUserId: agentId, remarks: 'Assigned by branch' }),
    }),
    onSuccess: () => void qc.invalidateQueries({ queryKey: ['admin-pickups'] }),
  });

  if (isLoading) return <LoadingState />;

  return (
    <div>
      <PageHeader
        title="Pickup Management"
        subtitle="Assign pickup agents and monitor field collection status"
        actions={
          <select className="sf-select" style={{ minWidth: '220px' }} value={agentId} onChange={(e) => setAgentId(e.target.value)}>
            <option value="">Select Pickup Agent...</option>
            {(users?.items ?? []).map((u) => <option key={u.id} value={u.id}>{u.fullName}</option>)}
          </select>
        }
      />
      <div className="sf-table-wrap">
        <table className="sf-table">
          <thead><tr><th>AWB</th><th>Status</th><th>Agent</th><th>Failure Reason</th><th>Action</th></tr></thead>
          <tbody>
            {(pickups?.items ?? []).map((p) => (
              <tr key={p.id}>
                <td><strong>{p.awbNumber}</strong></td>
                <td><ShipmentStatusBadge status={p.status} /></td>
                <td>{p.assignedAgentUserId ?? 'Unassigned'}</td>
                <td>{p.failureReasonCode ?? '—'}</td>
                <td>
                  <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" disabled={!agentId} onClick={() => assignMutation.mutate(p.id)}>
                    Assign Agent
                  </button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </div>
  );
}
