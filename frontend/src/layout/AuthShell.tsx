import type { ReactNode } from 'react';
import { Accessibility, Logo } from './SiteChrome';
import { Icon } from '../components/Icon';

/**
 * Giriş ve şifre sayfalarının ortak çerçevesi: üstte kurumsal şerit, solda Selçuk Üniversitesi
 * Teknoloji Fakültesi kapağı (Selçuklu yıldızı deseni), sağda işlem formu, altta kurum bilgisi.
 */
export default function AuthShell({ children }: { children: ReactNode; wide?: boolean }) {
  return (
    <div className="public">
      <div className="gov-strip">
        <span>T.C. Selçuk Üniversitesi</span>
        <a href="https://selcuk.edu.tr/birim/teknoloji/5348" target="_blank" rel="noreferrer">
          Teknoloji Fakültesi <Icon name="arrow" size={12} />
        </a>
      </div>
      <div className="public-body">
        <aside className="cover">
          <div className="cover-inner">
            <Logo size={128} />
            <p className="cover-kicker">T.C. SELÇUK ÜNİVERSİTESİ</p>
            <h2>Teknoloji Fakültesi</h2>
            <span className="cover-rule" aria-hidden />
            <p className="cover-title">İŞKUR Gençlik Programı<br />Öğrenci Takip Sistemi</p>
          </div>
        </aside>
        <main className="public-main">
          <div className="public-form">{children}</div>
          <footer className="public-foot">
            © {new Date().getFullYear()} Selçuk Üniversitesi Teknoloji Fakültesi · Konya
          </footer>
        </main>
      </div>
      <Accessibility />
    </div>
  );
}
