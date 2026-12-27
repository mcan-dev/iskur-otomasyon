import { useEffect, useRef } from 'react';

const titles = ['Öğrenci', 'Ad soyad', 'Personel'];

/**
 * Telefonda tablolar kart olarak gösterilir (styles.css, "Telefonda tablolar"). Kartta başlık satırı
 * görünmediği için her hücreye kendi sütununun adı yazılır; ad sütunu kartın başlığı olur.
 */
function labelTables(root: HTMLElement) {
  root.querySelectorAll<HTMLTableElement>('table.table').forEach((table) => {
    const heads = [...(table.tHead?.rows[0]?.cells ?? [])].map((x) => x.textContent?.trim() ?? '');
    const named = heads.findIndex((h) => titles.includes(h));
    const title = named >= 0 ? named : heads.findIndex((h) => h !== '');
    for (const body of table.tBodies) {
      for (const row of body.rows) {
        [...row.cells].forEach((cell, i) => {
          const isTitle = i === title;
          const label = cell.colSpan > 1 || (isTitle && named >= 0) ? '' : heads[i] ?? '';
          if (cell.dataset.label !== label) cell.dataset.label = label;
          cell.classList.toggle('cell-title', isTitle);
        });
      }
    }
  });
}

/** Bağlandığı alandaki tabloları, içerik değiştikçe etiketler. */
export function useCardTables<T extends HTMLElement>() {
  const ref = useRef<T>(null);
  useEffect(() => {
    const root = ref.current;
    if (!root) return;
    let frame = 0;
    const run = () => {
      cancelAnimationFrame(frame);
      frame = requestAnimationFrame(() => labelTables(root));
    };
    run();
    const observer = new MutationObserver(run);
    observer.observe(root, { childList: true, subtree: true });
    return () => {
      cancelAnimationFrame(frame);
      observer.disconnect();
    };
  }, []);
  return ref;
}
