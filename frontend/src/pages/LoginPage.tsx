import { useState, type FormEvent } from 'react';
import { useNavigate } from 'react-router-dom';
import { api, saveToken } from '../api/client';
import { ErrorBanner } from '../components/ui';

export default function LoginPage() {
  const navigate = useNavigate();
  const [email, setEmail] = useState('demo@fde.io');
  const [password, setPassword] = useState('demo1234');
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  const [slow, setSlow] = useState(false);

  async function submit(e: FormEvent) {
    e.preventDefault();
    setError(''); setBusy(true); setSlow(false);
    const t = setTimeout(() => setSlow(true), 6000);
    try {
      const { token } = await api.login(email.trim(), password);
      saveToken(token);
      navigate('/', { replace: true });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Sign-in failed. Please try again.');
    } finally {
      clearTimeout(t); setBusy(false); setSlow(false);
    }
  }

  return (
    <div className="login-page">
      <div className="login-wrap">
        <section className="login-hero">
          <div className="brand" style={{ padding: 0 }}>
            <div className="brand-mark">C</div>
            <div>
              <div className="brand-name">ClientOps</div>
              <div className="brand-sub">FDE Deployment Platform</div>
            </div>
          </div>
          <h1>Deploy client data pipelines with <span className="grad-text">confidence</span>.</h1>
          <p>
            The forward deployed engineer's cockpit: ingest messy client data,
            measure its quality, ask the AI assistant what it found, and watch
            every run from the ops console.
          </p>
          <ul className="login-features">
            <li><span className="feat-icon">⇪</span> Connectors, CSV &amp; JSON ingestion with run tracking</li>
            <li><span className="feat-icon">✓</span> Data-quality scoring with per-record issue flags</li>
            <li><span className="feat-icon">✦</span> AI assistant grounded in your datasets, with citations</li>
            <li><span className="feat-icon">◎</span> Ops metrics, pipeline stages, logs and eval checks</li>
          </ul>
        </section>

        <section className="card login-card">
          <h2>Sign in</h2>
          <p className="muted small" style={{ marginTop: 0 }}>
            Use the demo account below to explore the platform.
          </p>
          {error && <ErrorBanner message={error} />}
          <form onSubmit={submit}>
            <label className="field">
              Email
              <input type="email" value={email} required autoComplete="username"
                onChange={(e) => setEmail(e.target.value)} />
            </label>
            <label className="field">
              Password
              <input type="password" value={password} required autoComplete="current-password"
                onChange={(e) => setPassword(e.target.value)} />
            </label>
            <button className="btn btn-primary" type="submit" disabled={busy}>
              {busy ? 'Signing in…' : 'Sign in to ClientOps'}
            </button>
          </form>
          {slow && (
            <p className="muted small" style={{ marginTop: 12 }}>
              Still signing in — the free-tier backend may be waking up from a
              cold start. This can take up to a minute.
            </p>
          )}
          <div className="demo-hint">
            <strong>Demo account</strong> — prefilled above:
            <br /><span className="mono">demo@fde.io</span> / <span className="mono">demo1234</span>
          </div>
        </section>
      </div>
    </div>
  );
}
