import { useEffect, useState, type ReactNode } from 'react';
import {
  BrowserRouter, Navigate, NavLink, Route, Routes, useNavigate,
} from 'react-router-dom';
import { api, clearToken, isLoggedIn } from './api/client';
import LoginPage from './pages/LoginPage';
import DashboardPage from './pages/DashboardPage';
import IngestionPage from './pages/IngestionPage';
import QualityPage from './pages/QualityPage';
import AssistantPage from './pages/AssistantPage';
import OpsPage from './pages/OpsPage';

const NAV = [
  { to: '/', label: 'Dashboard', icon: '▦', end: true },
  { to: '/ingestion', label: 'Ingestion', icon: '⇪', end: false },
  { to: '/quality', label: 'Data Quality', icon: '✓', end: false },
  { to: '/assistant', label: 'AI Assistant', icon: '✦', end: false },
  { to: '/ops', label: 'Ops Console', icon: '◎', end: false },
];

function HealthPill() {
  const [state, setState] = useState<'checking' | 'up' | 'down'>('checking');
  const [detail, setDetail] = useState('');
  useEffect(() => {
    let alive = true;
    api.health()
      .then((h) => {
        if (!alive) return;
        setState('up');
        const ai = h.azureOpenAI;
        setDetail(ai === true || (typeof ai === 'string' && ai.toLowerCase() !== 'disabled' && ai !== '')
          ? 'API + Azure OpenAI' : 'API online');
      })
      .catch(() => { if (alive) setState('down'); });
    return () => { alive = false; };
  }, []);
  if (state === 'checking') {
    return <span className="health-pill" style={{ background: '#eceef6', color: '#64708c', borderColor: '#e3e8f4' }}>
      <span className="badge-dot" />Checking API…
    </span>;
  }
  return (
    <span className={`health-pill${state === 'down' ? ' down' : ''}`}>
      <span className="badge-dot" />
      {state === 'up' ? detail : 'API unreachable'}
    </span>
  );
}

function Shell({ children }: { children: ReactNode }) {
  const navigate = useNavigate();
  function signOut() {
    clearToken();
    navigate('/login', { replace: true });
  }
  return (
    <div className="shell">
      <aside className="sidebar">
        <div className="brand">
          <div className="brand-mark">C</div>
          <div>
            <div className="brand-name">ClientOps</div>
            <div className="brand-sub">FDE Deployment Platform</div>
          </div>
        </div>
        <nav className="nav" aria-label="Main">
          {NAV.map((item) => (
            <NavLink key={item.to} to={item.to} end={item.end}
              className={({ isActive }) => (isActive ? 'active' : '')}>
              <span className="nav-icon" aria-hidden="true">{item.icon}</span>
              {item.label}
            </NavLink>
          ))}
        </nav>
        <div className="sidebar-foot">
          Forward Deployed Engineering capstone — client ingestion, quality,
          AI assistant and ops in one deployment cockpit.
        </div>
      </aside>
      <div className="main">
        <header className="topbar">
          <div className="topbar-title">
            ClientOps <span>— FDE Deployment Platform</span>
          </div>
          <div className="topbar-actions">
            <HealthPill />
            <button className="btn btn-signout" onClick={signOut}>Sign out</button>
          </div>
        </header>
        <main className="content">{children}</main>
      </div>
    </div>
  );
}

function Guard({ children }: { children: ReactNode }) {
  if (!isLoggedIn()) return <Navigate to="/login" replace />;
  return <Shell>{children}</Shell>;
}

export default function App() {
  return (
    <BrowserRouter basename={import.meta.env.BASE_URL.replace(/\/$/, '') || '/'}>
      <Routes>
        <Route path="/login" element={<LoginPage />} />
        <Route path="/" element={<Guard><DashboardPage /></Guard>} />
        <Route path="/ingestion" element={<Guard><IngestionPage /></Guard>} />
        <Route path="/quality" element={<Guard><QualityPage /></Guard>} />
        <Route path="/assistant" element={<Guard><AssistantPage /></Guard>} />
        <Route path="/ops" element={<Guard><OpsPage /></Guard>} />
        <Route path="*" element={<Navigate to="/" replace />} />
      </Routes>
    </BrowserRouter>
  );
}
