import { createContext, useContext, useState, type ReactNode } from 'react';
import { Navigate } from 'react-router-dom';
import { apiRequest, getStoredSession, saveStoredSession } from '../api/client';
import type { AuthTokenResponse, UserProfile } from '../types/api';

interface AuthContextValue {
  user: UserProfile | null;
  accessToken: string | null;
  activeBranchId: string;
  setActiveBranchId: (branchId: string) => void;
  hasPermission: (perm: string) => boolean;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AuthTokenResponse | null>(() => getStoredSession());
  const [activeBranchId, setActiveBranchId] = useState<string>(() => getStoredSession()?.user.branches[0]?.id ?? '');

  const login = async (email: string, password: string) => {
    const res = await apiRequest<AuthTokenResponse>('/api/v1/auth/login', {
      method: 'POST',
      body: JSON.stringify({ email, password, portalScope: 'Admin' }),
    });
    saveStoredSession(res);
    setSession(res);
    setActiveBranchId(res.user.branches[0]?.id ?? '');
  };

  const logout = async () => {
    if (session?.refreshToken) {
      try {
        await apiRequest<void>('/api/v1/auth/logout', {
          method: 'POST',
          body: JSON.stringify({ refreshToken: session.refreshToken }),
        });
      } catch {
        // ignore
      }
    }
    saveStoredSession(null);
    setSession(null);
    setActiveBranchId('');
  };

  const hasPermission = (perm: string) =>
    session?.user.permissions.includes(perm) ?? false;

  return (
    <AuthContext.Provider
      value={{
        user: session?.user ?? null,
        accessToken: session?.accessToken ?? null,
        activeBranchId,
        setActiveBranchId,
        hasPermission,
        login,
        logout,
      }}
    >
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
  if (!user || user.portalScope !== 'Admin') {
    return <Navigate to="/login" replace />;
  }
  return <>{children}</>;
}
