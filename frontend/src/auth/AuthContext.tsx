import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, getToken, setSelectedTerm, setToken, setUnauthorizedHandler } from '../api/client';
import type { LoginResponse, Role, User } from '../api/types';

/** Giriş sayfasındaki iki seçenek; personelin rolü hesabından gelir. */
export type LoginKind = 'Student' | 'Staff';

interface AuthState {
  user: User | null;
  loading: boolean;
  login: (username: string, password: string, kind: LoginKind) => Promise<User>;
  /** Kişinin görevleri arasında geçiş (ör. bölüm başkanı ↔ öğretim elemanı). */
  switchRole: (role: Role) => Promise<void>;
  /** Kişinin bilgileri değişince üst çubuktaki ad vb. yenilenir. */
  refresh: () => Promise<void>;
  logout: () => void;
}

const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [user, setUser] = useState<User | null>(null);
  const [loading, setLoading] = useState(true);

  const logout = useCallback(() => {
    setToken(null);
    setSelectedTerm(null);
    setUser(null);
  }, []);

  useEffect(() => {
    setUnauthorizedHandler(logout);
    if (!getToken()) {
      setLoading(false);
      return;
    }
    api
      .get<User>('/api/auth/me')
      .then(setUser)
      .catch(() => setToken(null))
      .finally(() => setLoading(false));
  }, [logout]);

  const login = useCallback(async (username: string, password: string, kind: LoginKind) => {
    setSelectedTerm(null);
    const res = await api.post<LoginResponse>('/api/auth/login', { username, password, kind });
    setToken(res.accessToken);
    setUser(res.user);
    return res.user;
  }, []);

  const switchRole = useCallback(async (role: Role) => {
    const res = await api.post<LoginResponse>('/api/auth/switch-role', { role });
    setToken(res.accessToken);
    // Her rolün menüsü ve ekranları farklıdır: ana sayfadan temiz başlanır.
    window.location.assign('/');
  }, []);

  const refresh = useCallback(() => api.get<User>('/api/auth/me').then(setUser), []);

  const value = useMemo(() => ({ user, loading, login, switchRole, refresh, logout }), [user, loading, login, switchRole, refresh, logout]);
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth(): AuthState {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('AuthProvider eksik');
  return ctx;
}
