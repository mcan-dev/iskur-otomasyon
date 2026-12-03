import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App';
import { AuthProvider } from './auth/AuthContext';
import { TermProvider } from './auth/TermContext';
import './styles.css';

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <BrowserRouter>
      <AuthProvider>
        <TermProvider>
          <App />
        </TermProvider>
      </AuthProvider>
    </BrowserRouter>
  </StrictMode>,
);
