import { createContext, useContext, useState, type ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { apiRequest, getStoredSession, saveStoredSession } from '../api/client';
import type { AuthTokenResponse, UserProfile } from '../types/api';

interface AuthContextValue {
  user: UserProfile | null;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthTokenResponse | null>(() => getStoredSession());

  const login = async (email: string, password: string) => {
    const res = await apiRequest<AuthTokenResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password, portalScope: 'SuperAdmin' }),
    });
    saveStoredSession(res);
    setSession(res);
  };

  const logout = async () => {
    if (session?.refreshToken) {
      try {
        await apiRequest<void>('/api/v1/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken: session.refreshToken }),
        });
      } catch {
        // ignore logout failure
      }
    }
    saveStoredSession(null);
    setSession(null);
  };

  return (
    <AuthContext.Provider value={{ user: session?.user ?? null, login, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used inside AuthProvider');
  return ctx;
}

export function ProtectedRoute({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  if (!user || user.portalScope !== 'SuperAdmin') {
    return <Navigate to="/login" replace />;
  }
  return <>{children}</>;
}
