import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { api, getSelectedTerm, setSelectedTerm } from '../api/client';
import type { ProgramTerm } from '../api/types';
import { useAuth } from './AuthContext';

interface TermState {
  terms: ProgramTerm[];
  /** Dönem listesi yüklendi mi? Sayfalar bundan sonra açılır; yoksa arşivde yanlış ayla başlarlar. */
  ready: boolean;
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
 * Üst çubuktan seçilen program dönemi. Öğrenci yalnızca kayıtlı olduğu dönemleri görür. Seçim oturum boyunca saklanır ve her isteğe eklenir;
 * değişince sayfa yeniden yüklenir, böylece tüm listeler seçili dönemin verisiyle gelir.
 */
export function TermProvider({ children }: { children: ReactNode }) {
  const { user } = useAuth();
  const [terms, setTerms] = useState<ProgramTerm[]>([]);
  const [loadedFor, setLoadedFor] = useState<number | null>(null);

  const reload = useCallback(async () => {
    if (!user) {
      setTerms([]);
      setLoadedFor(null);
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
        return;
      }
      if (!getSelectedTerm() && list.length > 0 && !list.some((t) => t.isActive)) {
        // Etkin dönemde kaydı olmayan (geçmiş dönem) öğrenci: son kayıtlı olduğu dönem açılır.
        setSelectedTerm(list[0].id);
        setTerms([...list]);
      }
    } catch {
      setTerms([]);
    } finally {
      setLoadedFor(user.id);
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
      ready: !user || loadedFor === user.id,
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
  }, [terms, reload, user, loadedFor]);

  return <TermContext.Provider value={value}>{children}</TermContext.Provider>;
}

export function useTerm(): TermState {
  const ctx = useContext(TermContext);
  if (!ctx) throw new Error('TermProvider eksik');
  return ctx;
}

/**
 * Dönemler akademik yıldır (Eylül–Haziran). Ay seçicilerin varsayılanı: etkin dönemde bugünün ayı,
 * arşiv dönemde dönemin son ayı. monthYear(m), seçili dönem içindeki bir ayın takvim yılını verir.
 */
export function useTermMonth() {
  const { selected, isArchive } = useTerm();
  const now = new Date();
  const end = isArchive && selected ? new Date(selected.endDate) : null;
  const start = selected ? new Date(selected.startDate) : null;
  return {
    year: end ? end.getFullYear() : now.getFullYear(),
    month: end ? end.getMonth() + 1 : now.getMonth() + 1,
    /** Seçili dönemde verilen ayın takvim yılı (Eylül 2026-2027 → 2026, Mart → 2027). */
    yearOfMonth: (m: number) => {
      if (!start) return now.getFullYear();
      return m >= start.getMonth() + 1 ? start.getFullYear() : start.getFullYear() + 1;
    },
    label: selected?.label ?? '',
  };
}
