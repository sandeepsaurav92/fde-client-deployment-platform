import { useEffect, useState, type ReactNode } from 'react';

/** Loading state that surfaces the cold-start wake-up hint after 6s. */
export function Loading({ label = 'Loading…' }: { label?: string }) {
  const [slow, setSlow] = useState(false);
  useEffect(() => {
    const t = setTimeout(() => setSlow(true), 6000);
    return () => clearTimeout(t);
  }, []);
  return (
    <div className="state-box" role="status">
      <div className="spinner" aria-hidden="true" />
      <p>{label}</p>
      {slow && (
        <p className="muted small">
          Still waiting — the free-tier backend may be waking up from a cold
          start. The first request can take up to a minute.
        </p>
      )}
    </div>
  );
}

export function ErrorBanner({ message, onRetry }: { message: string; onRetry?: () => void }) {
  return (
    <div className="error-banner" role="alert">
      <span className="error-icon" aria-hidden="true">!</span>
      <div className="error-text">
        <strong>Something went wrong.</strong>
        <span>{message}</span>
      </div>
      {onRetry && (
        <button className="btn btn-ghost-light" onClick={onRetry}>Retry</button>
      )}
    </div>
  );
}

export function EmptyState({ title, hint }: { title: string; hint?: string }) {
  return (
    <div className="state-box empty">
      <div className="empty-mark" aria-hidden="true">◇</div>
      <p><strong>{title}</strong></p>
      {hint && <p className="muted small">{hint}</p>}
    </div>
  );
}

export function PageHeader({ title, subtitle, action }: {
  title: string; subtitle: string; action?: ReactNode;
}) {
  return (
    <div className="page-header">
      <div>
        <h1>{title}</h1>
        <p className="muted">{subtitle}</p>
      </div>
      {action}
    </div>
  );
}

export function StatCard({ label, value, sub, accent }: {
  label: string; value: string; sub?: string; accent?: 'purple' | 'cyan' | 'green' | 'amber';
}) {
  return (
    <div className={`card stat-card accent-${accent ?? 'purple'}`}>
      <div className="stat-label">{label}</div>
      <div className="stat-value">{value}</div>
      {sub && <div className="stat-sub muted">{sub}</div>}
    </div>
  );
}

export function StatusBadge({ status }: { status: string }) {
  const s = status.toLowerCase();
  const kind =
    ['healthy', 'connected', 'success', 'succeeded', 'completed', 'passed', 'ok', 'active', 'online'].includes(s) ? 'ok'
    : ['running', 'processing', 'pending', 'queued', 'in_progress', 'in progress'].includes(s) ? 'run'
    : ['failed', 'error', 'rejected', 'disconnected', 'offline'].includes(s) ? 'bad'
    : ['warning', 'degraded', 'partial'].includes(s) ? 'warn'
    : 'neutral';
  return <span className={`badge badge-${kind}`}><span className="badge-dot" />{status}</span>;
}

export function ScorePill({ score }: { score: number }) {
  const pct = score; // API scores are already 0-100
  const kind = pct >= 90 ? 'ok' : pct >= 70 ? 'warn' : 'bad';
  return <span className={`badge badge-${kind}`}>{pct.toFixed(1)}%</span>;
}

/** Inline-SVG area/line chart for the quality trend. */
export function TrendChart({ points: rawPoints }: { points: { run: string | number; score: number }[] }) {
  const points = (rawPoints ?? []).filter((p) => p && Number.isFinite(Number(p.score)));
  if (points.length === 0) {
    return <EmptyState title="No quality trend yet" hint="Run an ingestion to start building the trend." />;
  }
  const w = 640, h = 220, padL = 44, padR = 16, padT = 16, padB = 34;
  const scores = points.map((p) => Number(p.score)); // API scores are already 0-100
  const min = Math.max(0, Math.floor((Math.min(...scores) - 5) / 5) * 5);
  const max = Math.min(100, Math.ceil((Math.max(...scores) + 5) / 5) * 5);
  const span = Math.max(1, max - min);
  const x = (i: number) => padL + (points.length === 1 ? (w - padL - padR) / 2
    : (i / (points.length - 1)) * (w - padL - padR));
  const y = (v: number) => padT + (1 - (v - min) / span) * (h - padT - padB);
  const line = scores.map((v, i) => `${x(i)},${y(v)}`).join(' ');
  const area = `${padL},${h - padB} ${line} ${x(scores.length - 1)},${h - padB}`;
  const ticks = [min, min + span / 2, max];
  return (
    <svg className="trend-chart" viewBox={`0 0 ${w} ${h}`} role="img"
      aria-label={`Quality score trend across ${points.length} runs`}>
      <defs>
        <linearGradient id="trendLine" x1="0" y1="0" x2="1" y2="0">
          <stop offset="0%" stopColor="#7c3aed" />
          <stop offset="100%" stopColor="#06b6d4" />
        </linearGradient>
        <linearGradient id="trendArea" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#7c3aed" stopOpacity="0.28" />
          <stop offset="100%" stopColor="#06b6d4" stopOpacity="0.03" />
        </linearGradient>
      </defs>
      {ticks.map((t) => (
        <g key={t}>
          <line x1={padL} x2={w - padR} y1={y(t)} y2={y(t)} className="chart-grid" />
          <text x={padL - 8} y={y(t) + 4} textAnchor="end" className="chart-label">
            {t.toFixed(0)}%
          </text>
        </g>
      ))}
      <polygon points={area} fill="url(#trendArea)" />
      <polyline points={line} fill="none" stroke="url(#trendLine)" strokeWidth="3"
        strokeLinejoin="round" strokeLinecap="round" />
      {scores.map((v, i) => (
        <g key={i}>
          <circle cx={x(i)} cy={y(v)} r="4.5" fill="#fff" stroke="#7c3aed" strokeWidth="2.5" />
          {(points.length <= 5 || i === 0 || i === points.length - 1) && (
            <text x={x(i)} y={h - 12} textAnchor="middle" className="chart-label">
              {(() => {
                const label = points[i].run != null ? String(points[i].run).trim() : '';
                return label !== '' && label !== 'undefined' && label !== 'null'
                  ? label : `Run ${i + 1}`;
              })()}
            </text>
          )}
        </g>
      ))}
    </svg>
  );
}

/** Inline-SVG donut for a 0-100 score. */
export function ScoreDonut({ score, label }: { score: number; label: string }) {
  const pct = Math.max(0, Math.min(100, score)); // API scores are already 0-100
  const r = 52, c = 2 * Math.PI * r;
  return (
    <div className="donut-wrap">
      <svg viewBox="0 0 128 128" className="donut" role="img" aria-label={`${label}: ${pct.toFixed(1)}%`}>
        <defs>
          <linearGradient id="donutGrad" x1="0" y1="0" x2="1" y2="1">
            <stop offset="0%" stopColor="#7c3aed" />
            <stop offset="100%" stopColor="#06b6d4" />
          </linearGradient>
        </defs>
        <circle cx="64" cy="64" r={r} className="donut-track" />
        <circle cx="64" cy="64" r={r} className="donut-value" stroke="url(#donutGrad)"
          strokeDasharray={`${(pct / 100) * c} ${c}`} transform="rotate(-90 64 64)" />
      </svg>
      <div className="donut-center">
        <div className="donut-pct">{pct.toFixed(1)}%</div>
        <div className="muted small">{label}</div>
      </div>
    </div>
  );
}

export const fmtNum = (n?: number | null) =>
  n == null || Number.isNaN(n) ? '—' : n.toLocaleString('en-US');

// API rates/scores are already on a 0-100 percent scale (e.g. invalidRate
// 0.3 means 0.3%, not 30%), so never rescale small values.
export const fmtPct = (n?: number | null) => {
  if (n == null || Number.isNaN(n)) return '—';
  return `${n.toFixed(1)}%`;
};

export const fmtDate = (iso?: string | null) => {
  if (!iso) return '—';
  const d = new Date(iso);
  return Number.isNaN(d.getTime()) ? iso : d.toLocaleString('en-GB', {
    day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit',
  });
};

export const fmtDuration = (ms?: number | null) => {
  if (ms == null || Number.isNaN(ms)) return '—';
  if (ms < 1000) return `${Math.round(ms)} ms`;
  return `${(ms / 1000).toFixed(1)} s`;
};

export const fmtUptime = (s?: number | null) => {
  if (s == null || Number.isNaN(s)) return '—';
  const d = Math.floor(s / 86400), h = Math.floor((s % 86400) / 3600),
    m = Math.floor((s % 3600) / 60);
  if (d > 0) return `${d}d ${h}h`;
  if (h > 0) return `${h}h ${m}m`;
  return `${m}m ${Math.floor(s % 60)}s`;
};
