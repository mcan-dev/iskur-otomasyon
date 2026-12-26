import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App';
import { AuthProvider } from './auth/AuthContext';
import { TermProvider } from './auth/TermContext';
import './styles.css';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    {/* React Router 7 davranışları şimdiden açık: konsoldaki "Future Flag" uyarıları çıkmaz. */}
    <BrowserRouter future={{ v7_startTransition: true, v7_relativeSplatPath: true }}>
      <AuthProvider>
        <TermProvider>
          <App />
        </TermProvider>
      </AuthProvider>
    </BrowserRouter>
  </StrictMode>,
);
