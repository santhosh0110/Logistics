import type { ReactNode } from 'react';

export function PageHeader({ title, subtitle, actions }: { title: string; subtitle?: string; actions?: ReactNode }) {
  return (
    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '1rem', marginBottom: '1.25rem', flexWrap: 'wrap' }}>
      <div>
        <h1 style={{ margin: 0, fontSize: '1.45rem', color: 'var(--sf-brand-primary)' }}>{title}</h1>
        {subtitle && <p style={{ margin: '0.25rem 0 0', color: 'var(--sf-text-muted)', fontSize: '0.9rem' }}>{subtitle}</p>}
      </div>
      {actions && <div className="sf-row">{actions}</div>}
    </div>
  );
}

export function StatusBadge({ status }: { status: string }) {
  const normalized = status.toUpperCase();
  let cls = 'sf-badge-slate';
  if (['ACTIVE', 'RESOLVED', 'HEALTHY', 'PAID'].includes(normalized)) cls = 'sf-badge-emerald';
  else if (['PENDING_APPROVAL', 'GRACE_PERIOD', 'IN_PROGRESS', 'MEDIUM'].includes(normalized)) cls = 'sf-badge-amber';
  else if (['SUSPENDED', 'REJECTED', 'UNHEALTHY', 'HIGH', 'URGENT'].includes(normalized)) cls = 'sf-badge-rose';
  else if (['OPEN'].includes(normalized)) cls = 'sf-badge-blue';
  return <span className={`sf-badge ${cls}`}>{status}</span>;
}

export function LoadingState({ message = 'Loading...' }: { message?: string }) {
  return <div className="sf-card" style={{ color: 'var(--sf-text-muted)' }}>{message}</div>;
}

export function ErrorBanner({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="sf-error-box" role="alert">
      <span>{message}</span>
      {onRetry && (
        <button type="button" className="sf-btn sf-btn-secondary sf-btn-sm" onClick={onRetry}>
          Retry
        </button>
      )}
    </div>
  );
}

export function EmptyState({ message }: { message: string }) {
  return <div className="sf-card" style={{ textAlign: 'center', color: 'var(--sf-text-muted)' }}>{message}</div>;
}
