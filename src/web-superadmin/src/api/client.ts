import type { AuthTokenResponse } from '../types/api';

export class ApiError extends Error {
  readonly status: number;
  readonly errorCode: string;
  readonly detail: string;
  readonly validationErrors?: Record<string, string[]>;

  constructor(status: number, errorCode: string, detail: string, validationErrors?: Record<string, string[]>) {
    super(detail);
    this.status = status;
    this.errorCode = errorCode;
    this.detail = detail;
    this.validationErrors = validationErrors;
  }
}

const STORAGE_KEY = 'shipflow_superadmin_auth';

export function getStoredSession(): AuthTokenResponse | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as AuthTokenResponse) : null;
  } catch {
    return null;
  }
}

export function saveStoredSession(session: AuthTokenResponse | null): void {
  if (!session) {
    localStorage.removeItem(STORAGE_KEY);
  } else {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  }
}

let refreshInFlight: Promise<AuthTokenResponse | null> | null = null;

async function refreshSession(): Promise<AuthTokenResponse | null> {
  if (refreshInFlight) return refreshInFlight;

  refreshInFlight = (async () => {
    const current = getStoredSession();
    if (!current?.refreshToken) return null;

    const res = await fetch('/api/v1/auth/refresh', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken: current.refreshToken }),
    });

    if (!res.ok) {
      saveStoredSession(null);
      return null;
    }

    const updated = (await res.json()) as AuthTokenResponse;
    saveStoredSession(updated);
    return updated;
  })().finally(() => {
    refreshInFlight = null;
  });

  return refreshInFlight;
}

export async function apiRequest<T>(path: string, init: RequestInit = {}): Promise<T> {
  const session = getStoredSession();
  const headers = new Headers(init.headers);
  if (!headers.has('Content-Type') && init.body && !(init.body instanceof FormData)) {
    headers.set('Content-Type', 'application/json');
  }
  if (session?.accessToken) {
    headers.set('Authorization', `Bearer ${session.accessToken}`);
  }

  let response = await fetch(path, { ...init, headers });

  if (response.status === 401 && session?.refreshToken && !path.includes('/auth/refresh')) {
    const refreshed = await refreshSession();
    if (refreshed?.accessToken) {
      headers.set('Authorization', `Bearer ${refreshed.accessToken}`);
      response = await fetch(path, { ...init, headers });
    }
  }

  if (!response.ok) {
    let errorCode = 'API_ERROR';
    let detail = response.statusText || 'Request failed';
    let errors: Record<string, string[]> | undefined;
    try {
      const problem = (await response.json()) as {
        errorCode?: string;
        detail?: string;
        title?: string;
        errors?: Record<string, string[]>;
      };
      errorCode = problem.errorCode ?? errorCode;
      detail = problem.detail ?? problem.title ?? detail;
      errors = problem.errors;
    } catch {
      // non-JSON body
    }
    throw new ApiError(response.status, errorCode, detail, errors);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}
