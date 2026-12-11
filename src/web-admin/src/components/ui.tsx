import type { ReactNode } from 'react';

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '1rem', marginBottom: '1.15rem', flexWrap: 'wrap' }}>
      <div>
        <h1 style={{ margin: 0, fontSize: '1.4rem', color: 'var(--sf-brand-primary)' }}>{title}</h1>
        {subtitle && <p style={{ margin: '0.2rem 0 0', color: 'var(--sf-text-muted)', fontSize: '0.88rem' }}>{subtitle}</p>}
      </div>
      {actions && <div className="sf-row">{actions}</div>}
    </div>
  );
}

export function ShipmentStatusBadge({ status }: { status: string }) {
  const s = status.toUpperCase();
  let cls = 'sf-badge-blue';
  if (['ORIGIN_RECEIVED', 'SORTED', 'BAGGED', 'CUSTOMS_CLEARANCE'].includes(s)) cls = 'sf-badge-indigo';
  else if (['DISPATCHED', 'IN_TRANSIT', 'DESTINATION_RECEIVED'].includes(s)) cls = 'sf-badge-cyan';
  else if (s === 'OUT_FOR_DELIVERY') cls = 'sf-badge-amber';
  else if (['DELIVERED', 'PAID', 'ACTIVE', 'REMITTED_TO_SHIPPER'].includes(s)) cls = 'sf-badge-emerald';
  else if (['DELIVERY_FAILED', 'ON_HOLD', 'CUSTOMS_HELD', 'DAMAGED', 'LOST', 'CANCELLED', 'VOID'].includes(s)) cls = 'sf-badge-rose';
  else if (['RETURN_INITIATED', 'RETURN_IN_TRANSIT', 'RETURNED'].includes(s)) cls = 'sf-badge-orange';
  return <span className={`sf-badge ${cls}`}>{status}</span>;
}

export function LoadingState({ message = 'Loading...' }: { message?: string }) {
  return <div className="sf-card" style={{ color: 'var(--sf-text-muted)' }}>{message}</div>;
}

export function ErrorBanner({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="sf-error-box" role="alert">
      <span>{message}</span>
      {onRetry && <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={onRetry}>Retry</button>}
    </div>
  );
}

export function EmptyState({ message }: { message: string }) {
  return <div className="sf-card" style={{ textAlign: 'center', color: 'var(--sf-text-muted)' }}>{message}</div>;
}

export function Drawer({ title, open, onClose, children }: { title: string; open: boolean; onClose: () => void; children: ReactNode }) {
  if (!open) return null;
  return (
    <div className="sf-drawer-backdrop" onClick={onClose}>
      <div className="sf-drawer" onClick={(e) => e.stopPropagation()}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem', borderBottom: '1px solid var(--sf-border)', paddingBottom: '0.65rem' }}>
          <h2 style={{ margin: 0, fontSize: '1.15rem', color: 'var(--sf-brand-primary)' }}>{title}</h2>
          <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={onClose}>Close</button>
        </div>
        {children}
      </div>
    </div>
  );
}
