import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, getSelectedTerm, setSelectedTerm } from '../api/client';
import type { ProgramTerm } from '../api/types';
import { useAuth } from './AuthContext';

interface TermState {
  terms: ProgramTerm[];
  active: ProgramTerm | null;
  /** Görüntülenen dönem (seçim yoksa etkin dönem). */
  selected: ProgramTerm | null;
  /** Geçmiş (arşiv) dönem görüntüleniyor mu? Arşivde değişiklik yapılamaz. */
  isArchive: boolean;
  select: (termId: number) => void;
  reload: () => Promise<void>;
}

const TermContext = createContext<TermState | null>(null);

/**
 * Personelin üst çubuktan seçtiği program dönemi. Seçim oturum boyunca saklanır ve her isteğe eklenir;
 * değişince sayfa yeniden yüklenir, böylece tüm listeler seçili dönemin verisiyle gelir.
 */
export function TermProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const [terms, setTerms] = useState<ProgramTerm[]>([]);

  const reload = useCallback(async () => {
    if (!user || user.role === 'Student') {
      setTerms([]);
      return;
    }
    try {
      const list = await api.get<ProgramTerm[]>('/api/terms');
      setTerms(list);
      const stored = getSelectedTerm();
      if (stored && !list.some((t) => t.id === stored && !t.isActive)) {
        // Saklanan seçim artık geçerli değil (ya da etkin döneme dönüştü): etkin döneme dön.
        setSelectedTerm(null);
        if (list.some((t) => t.id === stored)) return;
        window.location.reload();
      }
    } catch {
      setTerms([]);
    }
  }, [user]);

  useEffect(() => {
    void reload();
  }, [reload]);

  const value = useMemo<TermState>(() => {
    const active = terms.find((t) => t.isActive) ?? null;
    const storedId = getSelectedTerm();
    const selected = terms.find((t) => t.id === storedId) ?? active;
    return {
      terms,
      active,
      selected,
      isArchive: !!selected && !selected.isActive,
      select: (termId: number) => {
        setSelectedTerm(termId === active?.id ? null : termId);
        window.location.reload();
      },
      reload,
    };
  }, [terms, reload]);

  return <TermContext.Provider value={value}>{children}</TermContext.Provider>;
}

export function useTerm(): TermState {
  const ctx = useContext(TermContext);
  if (!ctx) throw new Error('TermProvider eksik');
  return ctx;
}
