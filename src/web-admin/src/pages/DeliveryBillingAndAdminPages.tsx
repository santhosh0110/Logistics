import { useEffect, useState, type FormEvent } from 'react';
import { apiRequest } from '../api/client';
import { EmptyState, ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import type {
  AuditLogItem,
  BranchPerformance,
  CodSummary,
  CodTransaction,
  CompanySetting,
  CustomerItem,
  DashboardKpis,
  DeliveryAssignment,
  InvoiceItem,
  NotificationItem,
  PagedResult,
  PaymentItem,
  RateCard,
  ServiceType,
  ShipmentSummary,
  UserItem,
} from '../types/api';

export function AdminDeliveriesPage() {
  const [deliveries, setDeliveries] = useState<DeliveryAssignment[]>([]);
  const [shipments, setShipments] = useState<ShipmentSummary[]>([]);
  const [users, setUsers] = useState<UserItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');

  const [assignShipmentId, setAssignShipmentId] = useState('');
  const [assignAgentId, setAssignAgentId] = useState('');

  const [podShipmentId, setPodShipmentId] = useState('');
  const [receiverName, setReceiverName] = useState('');
  const [otpCode, setOtpCode] = useState('');
  const [codCollectedAmount, setCodCollectedAmount] = useState('0');
  const [codMethod, setCodMethod] = useState('CASH');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [delRes, shipRes, usrRes] = await Promise.all([
        apiRequest<PagedResult<DeliveryAssignment>>('/api/v1/deliveries?page=1&pageSize=50'),
        apiRequest<PagedResult<ShipmentSummary>>('/api/v1/shipments?page=1&pageSize=50'),
        apiRequest<PagedResult<UserItem>>('/api/v1/users?page=1&pageSize=50'),
      ]);
      setDeliveries(delRes.items);
      setShipments(shipRes.items);
      setUsers(usrRes.items);
      if (!assignAgentId && usrRes.items.length > 0) setAssignAgentId(usrRes.items[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load deliveries.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const assignOutForDelivery = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    setNotice('');
    try {
      await apiRequest('/api/v1/deliveries/assign', {
        method: 'POST',
        body: JSON.stringify({ shipmentId: assignShipmentId, agentUserId: assignAgentId }),
      });
      setNotice('Assigned delivery agent and transitioned shipment to OUT_FOR_DELIVERY.');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to assign delivery.');
    }
  };

  const completePod = async (e: FormEvent) => {
    e.preventDefault();
    if (!podShipmentId) return;
    setError('');
    setNotice('');
    try {
      await apiRequest(`/api/v1/proof-of-delivery/${podShipmentId}/complete`, {
        method: 'POST',
        body: JSON.stringify({
          receiverName: receiverName.trim(),
          otpCode: otpCode.trim() || null,
          signaturePath: 'web-admin/signature-captured',
          photoPath: 'web-admin/pod-photo-captured',
          latitude: 12.9716,
          longitude: 77.5946,
          codCollectedAmount: Number(codCollectedAmount),
          codCollectionMethod: Number(codCollectedAmount) > 0 ? codMethod : null,
        }),
      });
      setReceiverName('');
      setOtpCode('');
      setPodShipmentId('');
      setNotice('Proof of Delivery verified and shipment marked DELIVERED.');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to complete POD.');
    }
  };

  const failDelivery = async (shipmentId: string) => {
    const code = window.prompt('Failure reason code (e.g. CUSTOMER_UNAVAILABLE, WRONG_ADDRESS):', 'CUSTOMER_UNAVAILABLE');
    if (!code) return;
    setError('');
    try {
      await apiRequest(`/api/v1/deliveries/${shipmentId}/fail`, {
        method: 'POST',
        body: JSON.stringify({ failureReasonCode: code.trim(), remarks: 'Recorded from Admin Console' }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record delivery failure.');
    }
  };

  const reattemptDelivery = async (shipmentId: string) => {
    setError('');
    try {
      await apiRequest(`/api/v1/deliveries/${shipmentId}/reattempt`, {
        method: 'POST',
        body: JSON.stringify({ agentUserId: assignAgentId, remarks: 'Reattempt scheduled', isManagerOverride: false }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to schedule reattempt.');
    }
  };

  const initiateRto = async (shipmentId: string) => {
    const reason = window.prompt('Reason for Return-to-Origin (RTO):', 'Max attempts reached');
    if (!reason) return;
    setError('');
    try {
      await apiRequest(`/api/v1/deliveries/${shipmentId}/rto`, {
        method: 'POST',
        body: JSON.stringify({ reason: reason.trim() }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to initiate RTO.');
    }
  };

  return (
    <div>
      <PageHeader title="Last-Mile Deliveries, POD, Failed Attempts & RTO" subtitle="Assign OFD runs, capture configurable POD + COD, reattempt failures, or initiate RTO" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}
      {notice && <div className="sf-card" style={{ marginBottom: '1rem', background: '#ECFDF5', borderColor: '#10B981' }}>{notice}</div>}

      <div className="sf-grid" style={{ marginBottom: '1rem' }}>
        <form onSubmit={assignOutForDelivery} className="sf-card">
          <h3 style={{ marginTop: 0 }}>Assign Out for Delivery</h3>
          <div className="sf-form-grid">
            <div className="sf-field">
              <label htmlFor="del-ship">Shipment (Destination Received / Failed)</label>
              <select id="del-ship" className="sf-select" value={assignShipmentId} onChange={(e) => setAssignShipmentId(e.target.value)} required>
                <option value="">Select shipment</option>
                {shipments.map((s) => <option key={s.id} value={s.id}>{s.awbNumber} ({s.currentStatus})</option>)}
              </select>
            </div>
            <div className="sf-field">
              <label htmlFor="del-agent">Delivery Agent</label>
              <select id="del-agent" className="sf-select" value={assignAgentId} onChange={(e) => setAssignAgentId(e.target.value)} required>
                {users.map((u) => <option key={u.id} value={u.id}>{u.fullName}</option>)}
              </select>
            </div>
          </div>
          <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.85rem' }}>Assign Agent</button>
        </form>

        <form onSubmit={completePod} className="sf-card">
          <h3 style={{ marginTop: 0 }}>Complete Proof of Delivery (POD)</h3>
          <div className="sf-form-grid">
            <div className="sf-field">
              <label htmlFor="pod-ship">Shipment</label>
              <select id="pod-ship" className="sf-select" value={podShipmentId} onChange={(e) => setPodShipmentId(e.target.value)} required>
                <option value="">Select delivery</option>
                {deliveries.map((d) => <option key={d.shipmentId} value={d.shipmentId}>{d.awbNumber} ({d.currentStatus})</option>)}
              </select>
            </div>
            <div className="sf-field">
              <label htmlFor="pod-recv">Receiver Name</label>
              <input id="pod-recv" className="sf-input" value={receiverName} onChange={(e) => setReceiverName(e.target.value)} required />
            </div>
            <div className="sf-field">
              <label htmlFor="pod-otp">OTP Code (if required)</label>
              <input id="pod-otp" className="sf-input" value={otpCode} onChange={(e) => setOtpCode(e.target.value)} />
            </div>
            <div className="sf-field">
              <label htmlFor="pod-cod">COD Collected</label>
              <input id="pod-cod" type="number" step="0.01" className="sf-input" value={codCollectedAmount} onChange={(e) => setCodCollectedAmount(e.target.value)} />
            </div>
            <div className="sf-field">
              <label htmlFor="pod-codm">COD Method</label>
              <select id="pod-codm" className="sf-select" value={codMethod} onChange={(e) => setCodMethod(e.target.value)}>
                <option value="CASH">CASH</option>
                <option value="UPI">UPI</option>
                <option value="CARD">CARD</option>
              </select>
            </div>
          </div>
          <button type="submit" className="sf-btn sf-btn-accent" style={{ marginTop: '0.85rem' }}>Complete POD</button>
        </form>
      </div>

      {loading ? (
        <LoadingState />
      ) : deliveries.length === 0 ? (
        <EmptyState message="No active delivery assignments." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>AWB</th>
                <th>Status</th>
                <th>Attempts</th>
                <th>OTP Req</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {deliveries.map((d) => (
                <tr key={d.id}>
                  <td><strong>{d.awbNumber}</strong></td>
                  <td><ShipmentStatusBadge status={d.currentStatus} /></td>
                  <td>{d.attemptCount}</td>
                  <td>{d.requiresOtp ? 'Yes' : 'No'}</td>
                  <td>
                    <div className="sf-row">
                      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => setPodShipmentId(d.shipmentId)}>Select POD</button>
                      <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => failDelivery(d.shipmentId)}>Fail</button>
                      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => reattemptDelivery(d.shipmentId)}>Reattempt</button>
                      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => initiateRto(d.shipmentId)}>RTO</button>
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

export function AdminRatesPage() {
  const [serviceTypes, setServiceTypes] = useState<ServiceType[]>([]);
  const [rateCards, setRateCards] = useState<RateCard[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [stCode, setStCode] = useState('');
  const [stName, setStName] = useState('');
  const [minDays, setMinDays] = useState('1');
  const [maxDays, setMaxDays] = useState('3');

  const [rcServiceTypeId, setRcServiceTypeId] = useState('');
  const [originZone, setOriginZone] = useState('SOUTH');
  const [destinationZone, setDestinationZone] = useState('WEST');
  const [fuelSurchargePercent, setFuelSurchargePercent] = useState('10');
  const [handlingFee, setHandlingFee] = useState('25');
  const [slabMaxWeightKg, setSlabMaxWeightKg] = useState('5');
  const [baseCharge, setBaseCharge] = useState('120');
  const [perAdditionalKgCharge, setPerAdditionalKgCharge] = useState('30');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [stData, rcData] = await Promise.all([
        apiRequest<ServiceType[]>('/api/v1/rates/service-types'),
        apiRequest<RateCard[]>('/api/v1/rates/rate-cards'),
      ]);
      setServiceTypes(stData);
      setRateCards(rcData);
      if (!rcServiceTypeId && stData.length > 0) setRcServiceTypeId(stData[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load rates configuration.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const createServiceType = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<ServiceType>('/api/v1/rates/service-types', {
        method: 'POST',
        body: JSON.stringify({
          code: stCode.trim().toUpperCase(),
          name: stName.trim(),
          volumetricDivisorOverride: null,
          estimatedDaysMin: Number(minDays),
          estimatedDaysMax: Number(maxDays),
        }),
      });
      setStCode('');
      setStName('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create service type.');
    }
  };

  const createRateCard = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<RateCard>('/api/v1/rates/rate-cards', {
        method: 'POST',
        body: JSON.stringify({
          serviceTypeId: rcServiceTypeId,
          originZone: originZone.trim().toUpperCase(),
          destinationZone: destinationZone.trim().toUpperCase(),
          fuelSurchargePercent: Number(fuelSurchargePercent),
          handlingFee: Number(handlingFee),
          codFeePercent: 2.0,
          minCodFee: 25.0,
          slabs: [
            {
              minWeightKg: 0,
              maxWeightKg: Number(slabMaxWeightKg),
              baseCharge: Number(baseCharge),
              perAdditionalKgCharge: Number(perAdditionalKgCharge),
            },
          ],
        }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create rate card.');
    }
  };

  return (
    <div>
      <PageHeader title="Service Types & Rate Cards" subtitle="Configure zone-to-zone pricing matrices, weight slabs, fuel surcharge, and COD fees" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <div className="sf-grid" style={{ marginBottom: '1rem' }}>
        <form onSubmit={createServiceType} className="sf-card">
          <h3 style={{ marginTop: 0 }}>New Service Type</h3>
          <div className="sf-form-grid">
            <div className="sf-field"><label htmlFor="st-code">Code</label><input id="st-code" className="sf-input" value={stCode} onChange={(e) => setStCode(e.target.value)} required placeholder="AIR_EXP" /></div>
            <div className="sf-field"><label htmlFor="st-name">Name</label><input id="st-name" className="sf-input" value={stName} onChange={(e) => setStName(e.target.value)} required placeholder="Air Express" /></div>
            <div className="sf-field"><label htmlFor="st-min">Min Days</label><input id="st-min" type="number" className="sf-input" value={minDays} onChange={(e) => setMinDays(e.target.value)} /></div>
            <div className="sf-field"><label htmlFor="st-max">Max Days</label><input id="st-max" type="number" className="sf-input" value={maxDays} onChange={(e) => setMaxDays(e.target.value)} /></div>
          </div>
          <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '0.85rem' }}>Add Service Type</button>
        </form>

        <form onSubmit={createRateCard} className="sf-card">
          <h3 style={{ marginTop: 0 }}>New Zone Rate Card</h3>
          <div className="sf-form-grid">
            <div className="sf-field">
              <label htmlFor="rc-st">Service Type</label>
              <select id="rc-st" className="sf-select" value={rcServiceTypeId} onChange={(e) => setRcServiceTypeId(e.target.value)} required>
                {serviceTypes.map((st) => <option key={st.id} value={st.id}>{st.code} — {st.name}</option>)}
              </select>
            </div>
            <div className="sf-field"><label htmlFor="rc-oz">Origin Zone</label><input id="rc-oz" className="sf-input" value={originZone} onChange={(e) => setOriginZone(e.target.value)} required /></div>
            <div className="sf-field"><label htmlFor="rc-dz">Dest Zone</label><input id="rc-dz" className="sf-input" value={destinationZone} onChange={(e) => setDestinationZone(e.target.value)} required /></div>
            <div className="sf-field"><label htmlFor="rc-fuel">Fuel %</label><input id="rc-fuel" type="number" step="0.1" className="sf-input" value={fuelSurchargePercent} onChange={(e) => setFuelSurchargePercent(e.target.value)} /></div>
            <div className="sf-field"><label htmlFor="rc-hand">Handling Fee</label><input id="rc-hand" type="number" step="0.01" className="sf-input" value={handlingFee} onChange={(e) => setHandlingFee(e.target.value)} /></div>
            <div className="sf-field"><label htmlFor="rc-maxw">Slab Max Kg</label><input id="rc-maxw" type="number" step="0.1" className="sf-input" value={slabMaxWeightKg} onChange={(e) => setSlabMaxWeightKg(e.target.value)} /></div>
            <div className="sf-field"><label htmlFor="rc-base">Base Charge</label><input id="rc-base" type="number" step="0.01" className="sf-input" value={baseCharge} onChange={(e) => setBaseCharge(e.target.value)} /></div>
            <div className="sf-field"><label htmlFor="rc-add">Per Extra Kg</label><input id="rc-add" type="number" step="0.01" className="sf-input" value={perAdditionalKgCharge} onChange={(e) => setPerAdditionalKgCharge(e.target.value)} /></div>
          </div>
          <button type="submit" className="sf-btn sf-btn-accent" style={{ marginTop: '0.85rem' }}>Create Rate Card</button>
        </form>
      </div>

      {loading ? (
        <LoadingState />
      ) : rateCards.length === 0 ? (
        <EmptyState message="No rate cards configured yet." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Service</th>
                <th>Lane</th>
                <th>Fuel %</th>
                <th>Handling</th>
                <th>COD Fee</th>
                <th>Slabs</th>
              </tr>
            </thead>
            <tbody>
              {rateCards.map((rc) => (
                <tr key={rc.id}>
                  <td><strong>{rc.serviceTypeName}</strong></td>
                  <td>{rc.originZone} → {rc.destinationZone}</td>
                  <td>{rc.fuelSurchargePercent}%</td>
                  <td>{rc.handlingFee.toFixed(2)}</td>
                  <td>{rc.codFeePercent}% (min {rc.minCodFee.toFixed(2)})</td>
                  <td>{rc.slabs.map((s) => `0-${s.maxWeightKg}kg: ${s.baseCharge} (+${s.perAdditionalKgCharge}/kg)`).join('; ')}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function AdminInvoicesPage() {
  const [invoices, setInvoices] = useState<InvoiceItem[]>([]);
  const [customers, setCustomers] = useState<CustomerItem[]>([]);
  const [shipments, setShipments] = useState<ShipmentSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [customerId, setCustomerId] = useState('');
  const [selectedShipmentId, setSelectedShipmentId] = useState('');
  const [dueDays, setDueDays] = useState('15');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [invRes, custRes, shipRes] = await Promise.all([
        apiRequest<PagedResult<InvoiceItem>>('/api/v1/invoices?page=1&pageSize=50'),
        apiRequest<PagedResult<CustomerItem>>('/api/v1/customers?page=1&pageSize=50'),
        apiRequest<PagedResult<ShipmentSummary>>('/api/v1/shipments?page=1&pageSize=50'),
      ]);
      setInvoices(invRes.items);
      setCustomers(custRes.items);
      setShipments(shipRes.items);
      if (!customerId && custRes.items.length > 0) setCustomerId(custRes.items[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load invoices.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const generateSingleInvoice = async (e: FormEvent) => {
    e.preventDefault();
    if (!customerId || !selectedShipmentId) return;
    setError('');
    try {
      await apiRequest<InvoiceItem>('/api/v1/invoices', {
        method: 'POST',
        body: JSON.stringify({ customerId, shipmentIds: [selectedShipmentId], dueDays: Number(dueDays) }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to generate invoice.');
    }
  };

  const consolidateCustomerInvoices = async () => {
    if (!customerId) return;
    setError('');
    try {
      await apiRequest<InvoiceItem>('/api/v1/invoices/consolidate', {
        method: 'POST',
        body: JSON.stringify({ customerId, dueDays: Number(dueDays) }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to consolidate invoice.');
    }
  };

  const voidInvoice = async (id: string) => {
    const reason = window.prompt('Reason to void invoice:');
    if (!reason) return;
    setError('');
    try {
      await apiRequest(`/api/v1/invoices/${id}/void`, {
        method: 'POST',
        body: JSON.stringify({ reason: reason.trim() }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to void invoice.');
    }
  };

  return (
    <div>
      <PageHeader title="Billing & Invoices" subtitle="Generate per-shipment or consolidated customer invoices and manage voids" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={generateSingleInvoice} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="inv-cust">Customer</label>
          <select id="inv-cust" className="sf-select" value={customerId} onChange={(e) => setCustomerId(e.target.value)} required>
            {customers.map((c) => <option key={c.id} value={c.id}>{c.customerCode} — {c.name}</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="inv-ship">Shipment</label>
          <select id="inv-ship" className="sf-select" value={selectedShipmentId} onChange={(e) => setSelectedShipmentId(e.target.value)}>
            <option value="">Select shipment (for single invoice)</option>
            {shipments.map((s) => <option key={s.id} value={s.id}>{s.awbNumber} ({s.totalAmount.toFixed(2)})</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="inv-due">Due Days</label>
          <input id="inv-due" type="number" className="sf-input" value={dueDays} onChange={(e) => setDueDays(e.target.value)} />
        </div>
        <div className="sf-row" style={{ alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Create Invoice</button>
          <button type="button" className="sf-btn sf-btn-accent" onClick={consolidateCustomerInvoices}>Consolidate Unbilled</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : invoices.length === 0 ? (
        <EmptyState message="No invoices generated yet." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Invoice #</th>
                <th>Grand Total</th>
                <th>Paid</th>
                <th>Status</th>
                <th>Issued UTC</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {invoices.map((inv) => (
                <tr key={inv.id}>
                  <td><strong>{inv.invoiceNumber}</strong></td>
                  <td>{inv.grandTotal.toFixed(2)}</td>
                  <td>{inv.paidAmount.toFixed(2)}</td>
                  <td><ShipmentStatusBadge status={inv.status} /></td>
                  <td>{new Date(inv.issuedAtUtc).toLocaleDateString()}</td>
                  <td>
                    {inv.status !== 'VOID' && (
                      <button type="button" className="sf-btn sf-btn-danger sf-btn-sm" onClick={() => voidInvoice(inv.id)}>Void</button>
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

export function AdminPaymentsAndCodPage() {
  const [payments, setPayments] = useState<PaymentItem[]>([]);
  const [invoices, setInvoices] = useState<InvoiceItem[]>([]);
  const [cods, setCods] = useState<CodTransaction[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [invoiceId, setInvoiceId] = useState('');
  const [amount, setAmount] = useState('');
  const [paymentMethod, setPaymentMethod] = useState('BANK_TRANSFER');
  const [referenceNumber, setReferenceNumber] = useState('');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [payRes, invRes, codRes] = await Promise.all([
        apiRequest<PagedResult<PaymentItem>>('/api/v1/payments?page=1&pageSize=50'),
        apiRequest<PagedResult<InvoiceItem>>('/api/v1/invoices?page=1&pageSize=50'),
        apiRequest<PagedResult<CodTransaction>>('/api/v1/payments/cod?page=1&pageSize=50'),
      ]);
      setPayments(payRes.items);
      setInvoices(invRes.items);
      setCods(codRes.items);
      if (!invoiceId && invRes.items.length > 0) setInvoiceId(invRes.items[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load payments & COD ledger.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const recordPayment = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<PaymentItem>('/api/v1/payments', {
        method: 'POST',
        body: JSON.stringify({
          invoiceId,
          amount: Number(amount),
          paymentMethod,
          referenceNumber: referenceNumber.trim(),
        }),
      });
      setAmount('');
      setReferenceNumber('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record payment.');
    }
  };

  const settleBranch = async (id: string) => {
    const ref = window.prompt('Branch cash settlement reference:', `BR-SET-${Date.now()}`);
    if (!ref) return;
    setError('');
    try {
      await apiRequest(`/api/v1/payments/cod/${id}/settle-branch`, {
        method: 'POST',
        body: JSON.stringify({ branchSettlementRef: ref.trim() }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to settle COD at branch.');
    }
  };

  const remitToShipper = async (id: string) => {
    const ref = window.prompt('Shipper payout / NEFT reference:', `REM-${Date.now()}`);
    if (!ref) return;
    setError('');
    try {
      await apiRequest('/api/v1/payments/cod/remit-shipper', {
        method: 'POST',
        body: JSON.stringify({ codTransactionIds: [id], shipperRemittanceRef: ref.trim() }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to remit COD to shipper.');
    }
  };

  return (
    <div>
      <PageHeader title="Payments & 2-Step COD Reconciliation" subtitle="Record invoice payments, settle courier cash at branch, and remit funds to shippers" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={recordPayment} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="pay-inv">Invoice</label>
          <select id="pay-inv" className="sf-select" value={invoiceId} onChange={(e) => setInvoiceId(e.target.value)} required>
            {invoices.map((inv) => <option key={inv.id} value={inv.id}>{inv.invoiceNumber} (Due: {(inv.grandTotal - inv.paidAmount).toFixed(2)})</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="pay-amt">Amount</label>
          <input id="pay-amt" type="number" step="0.01" className="sf-input" value={amount} onChange={(e) => setAmount(e.target.value)} required />
        </div>
        <div className="sf-field">
          <label htmlFor="pay-meth">Method</label>
          <select id="pay-meth" className="sf-select" value={paymentMethod} onChange={(e) => setPaymentMethod(e.target.value)}>
            <option value="BANK_TRANSFER">BANK_TRANSFER</option>
            <option value="UPI">UPI</option>
            <option value="CASH">CASH</option>
            <option value="CARD">CARD</option>
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="pay-ref">Reference #</label>
          <input id="pay-ref" className="sf-input" value={referenceNumber} onChange={(e) => setReferenceNumber(e.target.value)} required />
        </div>
        <div style={{ display: 'flex', alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Record Payment</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}>
          <div className="sf-table-wrap">
            <table className="sf-table">
              <thead>
                <tr>
                  <th>COD AWB</th>
                  <th>Expected</th>
                  <th>Collected</th>
                  <th>Method</th>
                  <th>Status</th>
                  <th>Branch Ref / Remittance Ref</th>
                  <th>Reconcile</th>
                </tr>
              </thead>
              <tbody>
                {cods.length === 0 ? (
                  <tr><td colSpan={7}>No COD transactions recorded.</td></tr>
                ) : cods.map((c) => (
                  <tr key={c.id}>
                    <td><strong>{c.awbNumber}</strong></td>
                    <td>{c.expectedCodAmount.toFixed(2)}</td>
                    <td>{c.collectedAmount.toFixed(2)}</td>
                    <td>{c.collectionMethod}</td>
                    <td><ShipmentStatusBadge status={c.codStatus} /></td>
                    <td>{c.branchSettlementRef ?? '—'} / {c.shipperRemittanceRef ?? '—'}</td>
                    <td>
                      <div className="sf-row">
                        {c.codStatus === 'COLLECTED_BY_AGENT' && (
                          <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => settleBranch(c.id)}>Settle Branch</button>
                        )}
                        {c.codStatus === 'SETTLED_AT_BRANCH' && (
                          <button type="button" className="sf-btn sf-btn-accent sf-btn-sm" onClick={() => remitToShipper(c.id)}>Remit Shipper</button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>

          <div className="sf-table-wrap">
            <table className="sf-table">
              <thead>
                <tr>
                  <th>Payment Ref</th>
                  <th>Method</th>
                  <th>Amount</th>
                  <th>Status</th>
                  <th>Paid UTC</th>
                </tr>
              </thead>
              <tbody>
                {payments.length === 0 ? (
                  <tr><td colSpan={5}>No invoice payments recorded.</td></tr>
                ) : payments.map((p) => (
                  <tr key={p.id}>
                    <td><strong>{p.referenceNumber}</strong></td>
                    <td>{p.paymentMethod}</td>
                    <td>{p.amount.toFixed(2)}</td>
                    <td><ShipmentStatusBadge status={p.status} /></td>
                    <td>{new Date(p.paidAtUtc).toLocaleString()}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

export function AdminReportsPage() {
  const [summary, setSummary] = useState<DashboardKpis | null>(null);
  const [codSummary, setCodSummary] = useState<CodSummary | null>(null);
  const [branchPerf, setBranchPerf] = useState<BranchPerformance[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [sumRes, codRes, brRes] = await Promise.all([
        apiRequest<DashboardKpis>('/api/v1/reports/shipments-summary'),
        apiRequest<CodSummary>('/api/v1/reports/cod-summary'),
        apiRequest<BranchPerformance[]>('/api/v1/reports/branch-performance'),
      ]);
      setSummary(sumRes);
      setCodSummary(codRes);
      setBranchPerf(brRes);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load reports.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  return (
    <div>
      <PageHeader title="Operational & Financial Reports" subtitle="Shipment throughput, COD settlement funnel, and branch SLA metrics" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      {loading ? (
        <LoadingState />
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '1.2rem' }}>
          {summary && (
            <div className="sf-grid">
              <div className="sf-card"><div className="sf-kpi-label">Total Shipments</div><div className="sf-kpi-value">{summary.totalShipments}</div></div>
              <div className="sf-card"><div className="sf-kpi-label">In Transit</div><div className="sf-kpi-value">{summary.inTransitShipments}</div></div>
              <div className="sf-card"><div className="sf-kpi-label">Delivered</div><div className="sf-kpi-value">{summary.deliveredShipments}</div></div>
              <div className="sf-card"><div className="sf-kpi-label">Revenue</div><div className="sf-kpi-value">{summary.totalRevenue.toFixed(2)}</div></div>
            </div>
          )}

          {codSummary && (
            <div className="sf-grid">
              <div className="sf-card"><div className="sf-kpi-label">COD With Couriers ({codSummary.pendingCount})</div><div className="sf-kpi-value">{codSummary.pendingAmount.toFixed(2)}</div></div>
              <div className="sf-card"><div className="sf-kpi-label">Settled at Branch ({codSummary.settledAtBranchCount})</div><div className="sf-kpi-value">{codSummary.settledAtBranchAmount.toFixed(2)}</div></div>
              <div className="sf-card"><div className="sf-kpi-label">Remitted to Shippers ({codSummary.remittedCount})</div><div className="sf-kpi-value">{codSummary.remittedAmount.toFixed(2)}</div></div>
            </div>
          )}

          <div className="sf-table-wrap">
            <table className="sf-table">
              <thead>
                <tr>
                  <th>Branch Code</th>
                  <th>Branch Name</th>
                  <th>Origin Shipments</th>
                  <th>Destination Shipments</th>
                  <th>Delivered</th>
                </tr>
              </thead>
              <tbody>
                {branchPerf.map((b) => (
                  <tr key={b.branchId}>
                    <td><strong>{b.branchCode}</strong></td>
                    <td>{b.branchName}</td>
                    <td>{b.originCount}</td>
                    <td>{b.destinationCount}</td>
                    <td>{b.deliveredCount}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}
    </div>
  );
}

export function AdminNotificationsPage() {
  const [items, setItems] = useState<NotificationItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const res = await apiRequest<PagedResult<NotificationItem>>('/api/v1/notifications?page=1&pageSize=50');
      setItems(res.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load notifications.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const markRead = async (id: string) => {
    await apiRequest(`/api/v1/notifications/${id}/read`, { method: 'POST' });
    await loadData();
  };

  return (
    <div>
      <PageHeader title="Operational Alerts & Notifications" subtitle="Live exception notices, duplicate scan warnings, and billing updates" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}
      {loading ? (
        <LoadingState />
      ) : items.length === 0 ? (
        <EmptyState message="All caught up — no notifications." />
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: '0.75rem' }}>
          {items.map((n) => (
            <div key={n.id} className="sf-card" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', opacity: n.isRead ? 0.72 : 1 }}>
              <div>
                <strong>{n.title}</strong>
                <div style={{ color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>{n.message}</div>
                <div style={{ fontSize: '0.76rem', color: 'var(--sf-text-muted)' }}>{new Date(n.createdAtUtc).toLocaleString()}</div>
              </div>
              {!n.isRead && (
                <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => markRead(n.id)}>Mark Read</button>
              )}
            </div>
          ))}
        </div>
      )}
    </div>
  );
}

export function AdminSettingsPage() {
  const [settings, setSettings] = useState<CompanySetting | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [saved, setSaved] = useState(false);

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      setSettings(await apiRequest<CompanySetting>('/api/v1/companies/settings'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load company settings.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const saveSettings = async (e: FormEvent) => {
    e.preventDefault();
    if (!settings) return;
    setError('');
    setSaved(false);
    try {
      const updated = await apiRequest<CompanySetting>('/api/v1/companies/settings', {
        method: 'PUT',
        body: JSON.stringify(settings),
      });
      setSettings(updated);
      setSaved(true);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to update settings.');
    }
  };

  return (
    <div>
      <PageHeader title="Company Settings & POD Policy" subtitle="Configure volumetric divisor, tax profile, max delivery attempts, and POD requirements" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}
      {saved && <div className="sf-card" style={{ marginBottom: '1rem', background: '#ECFDF5', borderColor: '#10B981' }}>Settings saved.</div>}
      {loading || !settings ? (
        <LoadingState />
      ) : (
        <form onSubmit={saveSettings} className="sf-card">
          <div className="sf-form-grid">
            <div className="sf-field">
              <label htmlFor="set-vol">Volumetric Divisor</label>
              <input id="set-vol" type="number" className="sf-input" value={settings.volumetricDivisor} onChange={(e) => setSettings({ ...settings, volumetricDivisor: Number(e.target.value) })} />
            </div>
            <div className="sf-field">
              <label htmlFor="set-taxn">Tax Profile Name</label>
              <input id="set-taxn" className="sf-input" value={settings.taxProfileName} onChange={(e) => setSettings({ ...settings, taxProfileName: e.target.value })} />
            </div>
            <div className="sf-field">
              <label htmlFor="set-taxr">Tax Rate %</label>
              <input id="set-taxr" type="number" step="0.01" className="sf-input" value={settings.taxRatePercent} onChange={(e) => setSettings({ ...settings, taxRatePercent: Number(e.target.value) })} />
            </div>
            <div className="sf-field">
              <label htmlFor="set-att">Max Delivery Attempts</label>
              <input id="set-att" type="number" className="sf-input" value={settings.maxDeliveryAttempts} onChange={(e) => setSettings({ ...settings, maxDeliveryAttempts: Number(e.target.value) })} />
            </div>
          </div>

          <div className="sf-row" style={{ marginTop: '1rem' }}>
            <label><input type="checkbox" checked={settings.requirePodReceiverName} onChange={(e) => setSettings({ ...settings, requirePodReceiverName: e.target.checked })} /> Require Receiver Name</label>
            <label><input type="checkbox" checked={settings.requirePodOtp} onChange={(e) => setSettings({ ...settings, requirePodOtp: e.target.checked })} /> Require OTP</label>
            <label><input type="checkbox" checked={settings.requirePodSignature} onChange={(e) => setSettings({ ...settings, requirePodSignature: e.target.checked })} /> Require Signature</label>
            <label><input type="checkbox" checked={settings.requirePodPhoto} onChange={(e) => setSettings({ ...settings, requirePodPhoto: e.target.checked })} /> Require Photo</label>
            <label><input type="checkbox" checked={settings.requirePodGps} onChange={(e) => setSettings({ ...settings, requirePodGps: e.target.checked })} /> Require GPS</label>
          </div>

          <button type="submit" className="sf-btn sf-btn-primary" style={{ marginTop: '1rem' }}>Save Settings</button>
        </form>
      )}
    </div>
  );
}

export function AdminAuditLogsPage() {
  const [logs, setLogs] = useState<AuditLogItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const res = await apiRequest<PagedResult<AuditLogItem>>('/api/v1/reports/audit-logs?page=1&pageSize=50');
      setLogs(res.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load audit logs.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  return (
    <div>
      <PageHeader title="Immutable Audit Logs" subtitle="Tenant-isolated history of state transitions, billing changes, and security actions" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}
      {loading ? (
        <LoadingState />
      ) : logs.length === 0 ? (
        <EmptyState message="No audit logs recorded yet." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Action</th>
                <th>Entity Type</th>
                <th>Entity ID</th>
                <th>Actor User ID</th>
                <th>Timestamp UTC</th>
              </tr>
            </thead>
            <tbody>
              {logs.map((log) => (
                <tr key={log.id}>
                  <td><strong>{log.action}</strong></td>
                  <td>{log.entityType}</td>
                  <td>{log.entityId}</td>
                  <td>{log.actorUserId ?? 'SYSTEM'}</td>
                  <td>{new Date(log.createdAtUtc).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
