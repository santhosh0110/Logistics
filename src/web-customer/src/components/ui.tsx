export function ShipmentStatusBadge({ status }: { status: string }) {
  const s = status.toUpperCase();
  let cls = 'sf-badge-blue';
  if (['ORIGIN_RECEIVED', 'SORTED', 'BAGGED', 'CUSTOMS_CLEARANCE'].includes(s)) cls = 'sf-badge-indigo';
  else if (['DISPATCHED', 'IN_TRANSIT', 'DESTINATION_RECEIVED'].includes(s)) cls = 'sf-badge-cyan';
  else if (s === 'OUT_FOR_DELIVERY') cls = 'sf-badge-amber';
  else if (['DELIVERED', 'PAID'].includes(s)) cls = 'sf-badge-emerald';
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
