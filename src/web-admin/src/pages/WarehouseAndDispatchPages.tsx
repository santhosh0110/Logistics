import { useEffect, useState, type FormEvent } from 'react';
import { apiRequest } from '../api/client';
import { useAuth } from '../auth/AuthContext';
import { EmptyState, ErrorBanner, LoadingState, PageHeader, ShipmentStatusBadge } from '../components/ui';
import type {
  BagItem,
  Branch,
  DriverItem,
  ManifestItem,
  PagedResult,
  TransitEvent,
  VehicleItem,
  WarehouseDiscrepancy,
  WarehouseScanResult,
} from '../types/api';

const SCAN_CONDITIONS = ['GOOD', 'DAMAGED', 'PARTIAL', 'MISROUTED'] as const;
const SORT_CATEGORIES = ['LOCAL', 'INTRA_STATE', 'INTER_STATE', 'EXPRESS', 'HOLD'] as const;
const TRANSIT_EVENTS = ['CHECKPOINT', 'DEPARTED_HUB', 'ARRIVED_HUB', 'DELAY', 'CUSTOMS_HOLD', 'WEATHER_DELAY'] as const;

export function AdminWarehousePage() {
  const { activeBranchId } = useAuth();
  const [branches, setBranches] = useState<Branch[]>([]);
  const [discrepancies, setDiscrepancies] = useState<WarehouseDiscrepancy[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [scanResult, setScanResult] = useState<WarehouseScanResult | null>(null);

  const [mode, setMode] = useState<'origin' | 'destination' | 'sort'>('origin');
  const [awbNumber, setAwbNumber] = useState('');
  const [branchId, setBranchId] = useState(activeBranchId);
  const [condition, setCondition] = useState<string>('GOOD');
  const [sortingCategory, setSortingCategory] = useState<string>('EXPRESS');
  const [notes, setNotes] = useState('');
  const [markAsDamaged, setMarkAsDamaged] = useState(false);

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [brData, discData] = await Promise.all([
        apiRequest<Branch[]>('/api/v1/branches'),
        apiRequest<PagedResult<WarehouseDiscrepancy>>('/api/v1/warehouse/discrepancies?page=1&pageSize=50'),
      ]);
      setBranches(brData);
      setDiscrepancies(discData.items);
      if (!branchId && brData.length > 0) setBranchId(brData[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load warehouse workspace.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  useEffect(() => {
    if (activeBranchId) setBranchId(activeBranchId);
  }, [activeBranchId]);

  const handleScan = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    setScanResult(null);
    try {
      let res: WarehouseScanResult;
      if (mode === 'origin') {
        res = await apiRequest<WarehouseScanResult>('/api/v1/warehouse/receive-origin', {
          method: 'POST',
          body: JSON.stringify({
            awbNumber: awbNumber.trim(),
            branchId,
            condition,
            discrepancyNotes: notes || null,
            markAsDamaged,
          }),
        });
      } else if (mode === 'destination') {
        res = await apiRequest<WarehouseScanResult>('/api/v1/warehouse/receive-destination', {
          method: 'POST',
          body: JSON.stringify({
            awbNumber: awbNumber.trim(),
            branchId,
            condition,
            discrepancyNotes: notes || null,
          }),
        });
      } else {
        res = await apiRequest<WarehouseScanResult>('/api/v1/warehouse/sort', {
          method: 'POST',
          body: JSON.stringify({
            awbNumber: awbNumber.trim(),
            branchId,
            sortingCategory,
            remarks: notes || null,
          }),
        });
      }
      setScanResult(res);
      setAwbNumber('');
      setNotes('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Warehouse scan failed.');
    }
  };

  return (
    <div>
      <PageHeader title="Warehouse Hub Receiving & Sorting" subtitle="Origin receive, duplicate scan protection, sorting, and destination inbound intake" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      {scanResult && (
        <div
          className="sf-card"
          style={{
            marginBottom: '1rem',
            borderColor: scanResult.isDuplicateScan ? '#F59E0B' : '#10B981',
            background: scanResult.isDuplicateScan ? '#FFFBEB' : '#ECFDF5',
          }}
        >
          <strong>{scanResult.isDuplicateScan ? 'Duplicate Scan Notice: ' : 'Scan Recorded: '}</strong>
          {scanResult.awbNumber} — <ShipmentStatusBadge status={scanResult.currentStatus} /> ({scanResult.scanStage} / {scanResult.condition}). {scanResult.message}
        </div>
      )}

      <div className="sf-card" style={{ marginBottom: '1rem' }}>
        <div className="sf-row" style={{ marginBottom: '0.85rem' }}>
          <button type="button" className={`sf-btn ${mode === 'origin' ? 'sf-btn-primary' : 'sf-btn-secondary'} sf-btn-sm`} onClick={() => setMode('origin')}>
            Origin Receive
          </button>
          <button type="button" className={`sf-btn ${mode === 'sort' ? 'sf-btn-primary' : 'sf-btn-secondary'} sf-btn-sm`} onClick={() => setMode('sort')}>
            Sort Shipment
          </button>
          <button type="button" className={`sf-btn ${mode === 'destination' ? 'sf-btn-primary' : 'sf-btn-secondary'} sf-btn-sm`} onClick={() => setMode('destination')}>
            Destination Receive
          </button>
        </div>

        <form onSubmit={handleScan} className="sf-form-grid">
          <div className="sf-field">
            <label htmlFor="wh-awb">AWB Number</label>
            <input id="wh-awb" className="sf-input" value={awbNumber} onChange={(e) => setAwbNumber(e.target.value)} required placeholder="Scan or enter AWB" />
          </div>
          <div className="sf-field">
            <label htmlFor="wh-branch">Branch</label>
            <select id="wh-branch" className="sf-select" value={branchId} onChange={(e) => setBranchId(e.target.value)} required>
              <option value="">Select branch</option>
              {branches.map((b) => (
                <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>
              ))}
            </select>
          </div>
          {mode !== 'sort' ? (
            <div className="sf-field">
              <label htmlFor="wh-condition">Condition</label>
              <select id="wh-condition" className="sf-select" value={condition} onChange={(e) => setCondition(e.target.value)}>
                {SCAN_CONDITIONS.map((c) => <option key={c} value={c}>{c}</option>)}
              </select>
            </div>
          ) : (
            <div className="sf-field">
              <label htmlFor="wh-sort-cat">Sorting Category</label>
              <select id="wh-sort-cat" className="sf-select" value={sortingCategory} onChange={(e) => setSortingCategory(e.target.value)}>
                {SORT_CATEGORIES.map((c) => <option key={c} value={c}>{c}</option>)}
              </select>
            </div>
          )}
          <div className="sf-field">
            <label htmlFor="wh-notes">Notes / Remarks</label>
            <input id="wh-notes" className="sf-input" value={notes} onChange={(e) => setNotes(e.target.value)} />
          </div>
          {mode === 'origin' && (
            <div className="sf-field" style={{ justifyContent: 'flex-end' }}>
              <label style={{ display: 'flex', alignItems: 'center', gap: '0.45rem' }}>
                <input type="checkbox" checked={markAsDamaged} onChange={(e) => setMarkAsDamaged(e.target.checked)} />
                Flag as DAMAGED
              </label>
            </div>
          )}
          <div style={{ display: 'flex', alignItems: 'flex-end' }}>
            <button type="submit" className="sf-btn sf-btn-primary">Submit Scan</button>
          </div>
        </form>
      </div>

      {loading ? (
        <LoadingState message="Loading discrepancies..." />
      ) : discrepancies.length === 0 ? (
        <EmptyState message="No warehouse scan discrepancies recorded." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>AWB</th>
                <th>Stage</th>
                <th>Condition</th>
                <th>Notes</th>
                <th>Scanned UTC</th>
              </tr>
            </thead>
            <tbody>
              {discrepancies.map((d) => (
                <tr key={d.scanId}>
                  <td><strong>{d.awbNumber}</strong></td>
                  <td>{d.scanStage}</td>
                  <td><ShipmentStatusBadge status={d.condition} /></td>
                  <td>{d.discrepancyNotes ?? '—'}</td>
                  <td>{new Date(d.scannedAtUtc).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function AdminBagsPage() {
  const [bags, setBags] = useState<BagItem[]>([]);
  const [branches, setBranches] = useState<Branch[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [bagCode, setBagCode] = useState('');
  const [originBranchId, setOriginBranchId] = useState('');
  const [destinationBranchId, setDestinationBranchId] = useState('');
  const [awbInputs, setAwbInputs] = useState<Record<string, string>>({});

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [bagRes, brRes] = await Promise.all([
        apiRequest<PagedResult<BagItem>>('/api/v1/bags?page=1&pageSize=50'),
        apiRequest<Branch[]>('/api/v1/branches'),
      ]);
      setBags(bagRes.items);
      setBranches(brRes);
      if (!originBranchId && brRes.length > 0) setOriginBranchId(brRes[0].id);
      if (!destinationBranchId && brRes.length > 1) setDestinationBranchId(brRes[1].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load bags.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const branchName = (id: string) => branches.find((b) => b.id === id)?.branchCode ?? id.slice(0, 8);

  const createBag = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<BagItem>('/api/v1/bags', {
        method: 'POST',
        body: JSON.stringify({
          originBranchId,
          destinationBranchId,
          bagCode: bagCode.trim() || null,
        }),
      });
      setBagCode('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create bag.');
    }
  };

  const addShipment = async (bagId: string) => {
    const awb = (awbInputs[bagId] ?? '').trim();
    if (!awb) return;
    setError('');
    try {
      await apiRequest<BagItem>(`/api/v1/bags/${bagId}/shipments`, {
        method: 'POST',
        body: JSON.stringify({ awbNumber: awb }),
      });
      setAwbInputs((prev) => ({ ...prev, [bagId]: '' }));
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to add shipment to bag.');
    }
  };

  const sealBag = async (bagId: string) => {
    setError('');
    try {
      await apiRequest<BagItem>(`/api/v1/bags/${bagId}/seal`, {
        method: 'POST',
        headers: { 'Idempotency-Key': `seal-${bagId}-${Date.now()}` },
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to seal bag.');
    }
  };

  const reopenBag = async (bagId: string) => {
    const reason = window.prompt('Reason to reopen sealed bag:') ?? '';
    if (!reason.trim()) return;
    setError('');
    try {
      await apiRequest<BagItem>(`/api/v1/bags/${bagId}/reopen`, {
        method: 'POST',
        body: JSON.stringify({ reason: reason.trim() }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to reopen bag.');
    }
  };

  return (
    <div>
      <PageHeader title="Bag Consolidation & Sealing" subtitle="Group sorted shipments into route-bound bags and apply tamper-evident seals" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={createBag} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="bag-origin">Origin Branch</label>
          <select id="bag-origin" className="sf-select" value={originBranchId} onChange={(e) => setOriginBranchId(e.target.value)} required>
            {branches.map((b) => <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="bag-dest">Destination Branch</label>
          <select id="bag-dest" className="sf-select" value={destinationBranchId} onChange={(e) => setDestinationBranchId(e.target.value)} required>
            {branches.map((b) => <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="bag-code">Optional Bag Code</label>
          <input id="bag-code" className="sf-input" value={bagCode} onChange={(e) => setBagCode(e.target.value)} placeholder="Auto-generated if empty" />
        </div>
        <div style={{ display: 'flex', alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Create Bag</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : bags.length === 0 ? (
        <EmptyState message="No bags created yet." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Bag Code</th>
                <th>Lane</th>
                <th>Status</th>
                <th>Seal #</th>
                <th>Count</th>
                <th>Add AWB</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {bags.map((bag) => (
                <tr key={bag.id}>
                  <td><strong>{bag.bagCode}</strong></td>
                  <td>{branchName(bag.originBranchId)} → {branchName(bag.destinationBranchId)}</td>
                  <td><ShipmentStatusBadge status={bag.status} /></td>
                  <td>{bag.sealNumber ?? '—'}</td>
                  <td>{bag.shipmentCount}</td>
                  <td>
                    <div className="sf-row">
                      <input
                        className="sf-input"
                        style={{ width: '150px' }}
                        placeholder="AWB"
                        value={awbInputs[bag.id] ?? ''}
                        onChange={(e) => setAwbInputs((prev) => ({ ...prev, [bag.id]: e.target.value }))}
                      />
                      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => addShipment(bag.id)}>Add</button>
                    </div>
                  </td>
                  <td>
                    <div className="sf-row">
                      {bag.status === 'OPEN' ? (
                        <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => sealBag(bag.id)}>Seal</button>
                      ) : (
                        <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => reopenBag(bag.id)}>Reopen</button>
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

export function AdminVehiclesPage() {
  const [vehicles, setVehicles] = useState<VehicleItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [registrationNumber, setRegistrationNumber] = useState('');
  const [vehicleType, setVehicleType] = useState('BOX_TRUCK');
  const [capacityKg, setCapacityKg] = useState('1500');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      setVehicles(await apiRequest<VehicleItem[]>('/api/v1/vehicles'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load fleet vehicles.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const addVehicle = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<VehicleItem>('/api/v1/vehicles', {
        method: 'POST',
        body: JSON.stringify({
          registrationNumber: registrationNumber.trim(),
          vehicleType: vehicleType.trim(),
          capacityKg: Number(capacityKg),
        }),
      });
      setRegistrationNumber('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to register vehicle.');
    }
  };

  return (
    <div>
      <PageHeader title="Fleet Vehicles" subtitle="Manage line-haul trucks, vans, and capacity constraints" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={addVehicle} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="veh-reg">Registration Number</label>
          <input id="veh-reg" className="sf-input" value={registrationNumber} onChange={(e) => setRegistrationNumber(e.target.value)} required placeholder="KA01AB1234" />
        </div>
        <div className="sf-field">
          <label htmlFor="veh-type">Vehicle Type</label>
          <select id="veh-type" className="sf-select" value={vehicleType} onChange={(e) => setVehicleType(e.target.value)}>
            <option value="VAN">VAN</option>
            <option value="BOX_TRUCK">BOX_TRUCK</option>
            <option value="LINE_HAUL_TRUCK">LINE_HAUL_TRUCK</option>
            <option value="BIKE">BIKE</option>
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="veh-cap">Capacity (kg)</label>
          <input id="veh-cap" type="number" className="sf-input" value={capacityKg} onChange={(e) => setCapacityKg(e.target.value)} required />
        </div>
        <div style={{ display: 'flex', alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Register Vehicle</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : vehicles.length === 0 ? (
        <EmptyState message="No vehicles registered." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Registration</th>
                <th>Type</th>
                <th>Capacity</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {vehicles.map((v) => (
                <tr key={v.id}>
                  <td><strong>{v.registrationNumber}</strong></td>
                  <td>{v.vehicleType}</td>
                  <td>{v.capacityKg} kg</td>
                  <td><ShipmentStatusBadge status={v.isActive ? 'ACTIVE' : 'CANCELLED'} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function AdminDriversPage() {
  const [drivers, setDrivers] = useState<DriverItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [driverName, setDriverName] = useState('');
  const [licenseNumber, setLicenseNumber] = useState('');
  const [phone, setPhone] = useState('');

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      setDrivers(await apiRequest<DriverItem[]>('/api/v1/drivers'));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load drivers.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const addDriver = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<DriverItem>('/api/v1/drivers', {
        method: 'POST',
        body: JSON.stringify({
          driverName: driverName.trim(),
          licenseNumber: licenseNumber.trim(),
          phone: phone.trim(),
          userId: null,
        }),
      });
      setDriverName('');
      setLicenseNumber('');
      setPhone('');
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to register driver.');
    }
  };

  return (
    <div>
      <PageHeader title="Drivers & Field Couriers" subtitle="Manage licensed drivers available for manifest dispatch" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={addDriver} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="drv-name">Driver Name</label>
          <input id="drv-name" className="sf-input" value={driverName} onChange={(e) => setDriverName(e.target.value)} required />
        </div>
        <div className="sf-field">
          <label htmlFor="drv-lic">License Number</label>
          <input id="drv-lic" className="sf-input" value={licenseNumber} onChange={(e) => setLicenseNumber(e.target.value)} required />
        </div>
        <div className="sf-field">
          <label htmlFor="drv-phone">Phone</label>
          <input id="drv-phone" className="sf-input" value={phone} onChange={(e) => setPhone(e.target.value)} required />
        </div>
        <div style={{ display: 'flex', alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Register Driver</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : drivers.length === 0 ? (
        <EmptyState message="No drivers registered." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Name</th>
                <th>License #</th>
                <th>Phone</th>
                <th>Status</th>
              </tr>
            </thead>
            <tbody>
              {drivers.map((d) => (
                <tr key={d.id}>
                  <td><strong>{d.driverName}</strong></td>
                  <td>{d.licenseNumber}</td>
                  <td>{d.phone}</td>
                  <td><ShipmentStatusBadge status={d.isActive ? 'ACTIVE' : 'CANCELLED'} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

export function AdminManifestsPage() {
  const [manifests, setManifests] = useState<ManifestItem[]>([]);
  const [branches, setBranches] = useState<Branch[]>([]);
  const [vehicles, setVehicles] = useState<VehicleItem[]>([]);
  const [drivers, setDrivers] = useState<DriverItem[]>([]);
  const [bags, setBags] = useState<BagItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [originBranchId, setOriginBranchId] = useState('');
  const [destinationBranchId, setDestinationBranchId] = useState('');
  const [manifestType, setManifestType] = useState('BAG');
  const [vehicleId, setVehicleId] = useState('');
  const [driverId, setDriverId] = useState('');
  const [itemValues, setItemValues] = useState<Record<string, string>>({});

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const [mRes, brRes, vRes, dRes, bRes] = await Promise.all([
        apiRequest<PagedResult<ManifestItem>>('/api/v1/manifests?page=1&pageSize=50'),
        apiRequest<Branch[]>('/api/v1/branches'),
        apiRequest<VehicleItem[]>('/api/v1/vehicles'),
        apiRequest<DriverItem[]>('/api/v1/drivers'),
        apiRequest<PagedResult<BagItem>>('/api/v1/bags?page=1&pageSize=50'),
      ]);
      setManifests(mRes.items);
      setBranches(brRes);
      setVehicles(vRes);
      setDrivers(dRes);
      setBags(bRes.items);
      if (!originBranchId && brRes.length > 0) setOriginBranchId(brRes[0].id);
      if (!destinationBranchId && brRes.length > 1) setDestinationBranchId(brRes[1].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load manifests.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const createManifest = async (e: FormEvent) => {
    e.preventDefault();
    setError('');
    try {
      await apiRequest<ManifestItem>('/api/v1/manifests', {
        method: 'POST',
        body: JSON.stringify({
          originBranchId,
          destinationBranchId,
          manifestType,
          vehicleId: vehicleId || null,
          driverId: driverId || null,
        }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create manifest.');
    }
  };

  const addItem = async (m: ManifestItem) => {
    const val = (itemValues[m.id] ?? '').trim();
    if (!val) return;
    setError('');
    try {
      const matchedBag = bags.find((b) => b.bagCode === val || b.id === val);
      await apiRequest<ManifestItem>(`/api/v1/manifests/${m.id}/items`, {
        method: 'POST',
        body: JSON.stringify(matchedBag ? { bagId: matchedBag.id, awbNumber: null } : { bagId: null, awbNumber: val }),
      });
      setItemValues((prev) => ({ ...prev, [m.id]: '' }));
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to add manifest item.');
    }
  };

  const closeManifest = async (m: ManifestItem) => {
    setError('');
    try {
      await apiRequest<ManifestItem>(`/api/v1/manifests/${m.id}/close`, {
        method: 'POST',
        body: JSON.stringify({
          vehicleId: m.vehicleId || vehicleId || null,
          driverId: m.driverId || driverId || null,
        }),
      });
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to close manifest.');
    }
  };

  const branchCode = (id: string) => branches.find((b) => b.id === id)?.branchCode ?? id.slice(0, 8);

  return (
    <div>
      <PageHeader title="Line-Haul Manifests" subtitle="Create manifests, attach sealed bags or AWBs, assign fleet, and close for dispatch" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}

      <form onSubmit={createManifest} className="sf-card sf-form-grid" style={{ marginBottom: '1rem' }}>
        <div className="sf-field">
          <label htmlFor="mf-origin">Origin Branch</label>
          <select id="mf-origin" className="sf-select" value={originBranchId} onChange={(e) => setOriginBranchId(e.target.value)} required>
            {branches.map((b) => <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="mf-dest">Destination Branch</label>
          <select id="mf-dest" className="sf-select" value={destinationBranchId} onChange={(e) => setDestinationBranchId(e.target.value)} required>
            {branches.map((b) => <option key={b.id} value={b.id}>{b.branchCode} — {b.name}</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="mf-type">Manifest Type</label>
          <select id="mf-type" className="sf-select" value={manifestType} onChange={(e) => setManifestType(e.target.value)}>
            <option value="BAG">BAG</option>
            <option value="DIRECT_AWB">DIRECT_AWB</option>
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="mf-veh">Vehicle (optional)</label>
          <select id="mf-veh" className="sf-select" value={vehicleId} onChange={(e) => setVehicleId(e.target.value)}>
            <option value="">Assign later</option>
            {vehicles.map((v) => <option key={v.id} value={v.id}>{v.registrationNumber} ({v.vehicleType})</option>)}
          </select>
        </div>
        <div className="sf-field">
          <label htmlFor="mf-drv">Driver (optional)</label>
          <select id="mf-drv" className="sf-select" value={driverId} onChange={(e) => setDriverId(e.target.value)}>
            <option value="">Assign later</option>
            {drivers.map((d) => <option key={d.id} value={d.id}>{d.driverName}</option>)}
          </select>
        </div>
        <div style={{ display: 'flex', alignItems: 'flex-end' }}>
          <button type="submit" className="sf-btn sf-btn-primary">Create Manifest</button>
        </div>
      </form>

      {loading ? (
        <LoadingState />
      ) : manifests.length === 0 ? (
        <EmptyState message="No manifests found." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Manifest #</th>
                <th>Type</th>
                <th>Lane</th>
                <th>Items</th>
                <th>Status</th>
                <th>Attach Bag Code / AWB</th>
                <th>Close</th>
              </tr>
            </thead>
            <tbody>
              {manifests.map((m) => (
                <tr key={m.id}>
                  <td><strong>{m.manifestNumber}</strong></td>
                  <td>{m.manifestType}</td>
                  <td>{branchCode(m.originBranchId)} → {branchCode(m.destinationBranchId)}</td>
                  <td>{m.itemCount}</td>
                  <td><ShipmentStatusBadge status={m.status} /></td>
                  <td>
                    <div className="sf-row">
                      <input
                        className="sf-input"
                        style={{ width: '160px' }}
                        placeholder="Bag Code or AWB"
                        value={itemValues[m.id] ?? ''}
                        onChange={(e) => setItemValues((prev) => ({ ...prev, [m.id]: e.target.value }))}
                      />
                      <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={() => addItem(m)}>Attach</button>
                    </div>
                  </td>
                  <td>
                    {m.status === 'OPEN' && (
                      <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => closeManifest(m)}>Close</button>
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

export function AdminDispatchPage() {
  const { activeBranchId } = useAuth();
  const [manifests, setManifests] = useState<ManifestItem[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');
  const [notice, setNotice] = useState('');
  const [receiveAwbs, setReceiveAwbs] = useState<Record<string, string>>({});

  const loadData = async () => {
    setLoading(true);
    setError('');
    try {
      const res = await apiRequest<PagedResult<ManifestItem>>('/api/v1/manifests?page=1&pageSize=50');
      setManifests(res.items);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load dispatch queue.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    void loadData();
  }, []);

  const dispatchManifest = async (id: string) => {
    setError('');
    setNotice('');
    try {
      const res = await apiRequest<ManifestItem>(`/api/v1/manifests/${id}/dispatch`, { method: 'POST' });
      setNotice(`Dispatched manifest ${res.manifestNumber}. Shipments transitioned to DISPATCHED.`);
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to dispatch manifest.');
    }
  };

  const receiveManifest = async (m: ManifestItem) => {
    setError('');
    setNotice('');
    try {
      const scannedAwbs = (receiveAwbs[m.id] ?? '')
        .split(',')
        .map((x) => x.trim())
        .filter(Boolean);
      const res = await apiRequest<ManifestItem>(`/api/v1/manifests/${m.id}/receive`, {
        method: 'POST',
        body: JSON.stringify({
          branchId: activeBranchId || m.destinationBranchId,
          scannedAwbs,
          damagedAwbs: [],
          discrepancyNotes: null,
        }),
      });
      setNotice(`Received manifest ${res.manifestNumber} at destination hub.`);
      await loadData();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to receive manifest.');
    }
  };

  return (
    <div>
      <PageHeader title="Dispatch & Inbound Receive" subtitle="Release closed manifests for line-haul and reconcile destination arrival scans" />
      {error && <ErrorBanner message={error} onRetry={loadData} />}
      {notice && <div className="sf-card" style={{ marginBottom: '1rem', background: '#ECFDF5', borderColor: '#10B981' }}>{notice}</div>}

      {loading ? (
        <LoadingState />
      ) : manifests.length === 0 ? (
        <EmptyState message="No manifests queued for dispatch or receiving." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Manifest #</th>
                <th>Type</th>
                <th>Items</th>
                <th>Status</th>
                <th>Dispatch</th>
                <th>Destination Receive (comma-separated AWBs)</th>
              </tr>
            </thead>
            <tbody>
              {manifests.map((m) => (
                <tr key={m.id}>
                  <td><strong>{m.manifestNumber}</strong></td>
                  <td>{m.manifestType}</td>
                  <td>{m.itemCount}</td>
                  <td><ShipmentStatusBadge status={m.status} /></td>
                  <td>
                    {m.status === 'CLOSED' && (
                      <button type="button" className="sf-btn sf-btn-primary sf-btn-sm" onClick={() => dispatchManifest(m.id)}>Dispatch Now</button>
                    )}
                  </td>
                  <td>
                    {(m.status === 'DISPATCHED' || m.status === 'IN_TRANSIT') && (
                      <div className="sf-row">
                        <input
                          className="sf-input"
                          style={{ width: '210px' }}
                          placeholder="AWB1, AWB2 (optional)"
                          value={receiveAwbs[m.id] ?? ''}
                          onChange={(e) => setReceiveAwbs((prev) => ({ ...prev, [m.id]: e.target.value }))}
                        />
                        <button type="button" className="sf-btn sf-btn-accent sf-btn-sm" onClick={() => receiveManifest(m)}>Receive Manifest</button>
                      </div>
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

export function AdminTransitPage() {
  const { activeBranchId } = useAuth();
  const [manifests, setManifests] = useState<ManifestItem[]>([]);
  const [selectedManifestId, setSelectedManifestId] = useState('');
  const [events, setEvents] = useState<TransitEvent[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState('');

  const [eventType, setEventType] = useState<string>('CHECKPOINT');
  const [locationName, setLocationName] = useState('');
  const [remarks, setRemarks] = useState('');

  const loadManifests = async () => {
    setLoading(true);
    setError('');
    try {
      const res = await apiRequest<PagedResult<ManifestItem>>('/api/v1/manifests?page=1&pageSize=50');
      setManifests(res.items);
      if (!selectedManifestId && res.items.length > 0) {
        setSelectedManifestId(res.items[0].id);
      }
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load manifests.');
    } finally {
      setLoading(false);
    }
  };

  const loadEvents = async (manifestId: string) => {
    if (!manifestId) return;
    try {
      setEvents(await apiRequest<TransitEvent[]>(`/api/v1/transit/manifests/${manifestId}/events`));
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load transit events.');
    }
  };

  useEffect(() => {
    void loadManifests();
  }, []);

  useEffect(() => {
    if (selectedManifestId) void loadEvents(selectedManifestId);
  }, [selectedManifestId]);

  const recordEvent = async (e: FormEvent) => {
    e.preventDefault();
    if (!selectedManifestId) return;
    setError('');
    try {
      await apiRequest<TransitEvent>(`/api/v1/transit/manifests/${selectedManifestId}/events`, {
        method: 'POST',
        body: JSON.stringify({
          eventType,
          branchId: activeBranchId || null,
          locationName: locationName.trim(),
          latitude: null,
          longitude: null,
          remarks: remarks || null,
        }),
      });
      setLocationName('');
      setRemarks('');
      await loadEvents(selectedManifestId);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to record transit event.');
    }
  };

  return (
    <div>
      <PageHeader title="Transit Monitoring & Checkpoints" subtitle="Track dispatched line-haul manifests across intermediate hubs and exception delays" />
      {error && <ErrorBanner message={error} onRetry={loadManifests} />}

      <div className="sf-card" style={{ marginBottom: '1rem' }}>
        <div className="sf-field" style={{ maxWidth: '380px', marginBottom: '0.85rem' }}>
          <label htmlFor="tr-mf">Manifest</label>
          <select id="tr-mf" className="sf-select" value={selectedManifestId} onChange={(e) => setSelectedManifestId(e.target.value)}>
            {manifests.map((m) => (
              <option key={m.id} value={m.id}>{m.manifestNumber} ({m.status})</option>
            ))}
          </select>
        </div>

        <form onSubmit={recordEvent} className="sf-form-grid">
          <div className="sf-field">
            <label htmlFor="tr-type">Event Type</label>
            <select id="tr-type" className="sf-select" value={eventType} onChange={(e) => setEventType(e.target.value)}>
              {TRANSIT_EVENTS.map((ev) => <option key={ev} value={ev}>{ev}</option>)}
            </select>
          </div>
          <div className="sf-field">
            <label htmlFor="tr-loc">Checkpoint Location</label>
            <input id="tr-loc" className="sf-input" value={locationName} onChange={(e) => setLocationName(e.target.value)} required placeholder="Highway Toll Hub #4" />
          </div>
          <div className="sf-field">
            <label htmlFor="tr-rem">Remarks</label>
            <input id="tr-rem" className="sf-input" value={remarks} onChange={(e) => setRemarks(e.target.value)} />
          </div>
          <div style={{ display: 'flex', alignItems: 'flex-end' }}>
            <button type="submit" className="sf-btn sf-btn-primary">Log Transit Event</button>
          </div>
        </form>
      </div>

      {loading ? (
        <LoadingState />
      ) : events.length === 0 ? (
        <EmptyState message="No transit events logged for selected manifest." />
      ) : (
        <div className="sf-table-wrap">
          <table className="sf-table">
            <thead>
              <tr>
                <th>Event</th>
                <th>Location</th>
                <th>Remarks</th>
                <th>Time (UTC)</th>
              </tr>
            </thead>
            <tbody>
              {events.map((ev) => (
                <tr key={ev.id}>
                  <td><ShipmentStatusBadge status={ev.eventType} /></td>
                  <td>{ev.locationName}</td>
                  <td>{ev.remarks ?? '—'}</td>
                  <td>{new Date(ev.eventUtc).toLocaleString()}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}
