import { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import { api, type Connector, type IngestResult } from '../api/client';
import {
  EmptyState, ErrorBanner, Loading, PageHeader, StatusBadge,
  fmtDate, fmtNum, fmtPct,
} from '../components/ui';

const TYPE_ICON: Record<string, string> = {
  csv: '▦', json: '{ }', api: '⇄', database: '⛁', sql: '⛁', rest: '⇄',
  file: '▤', sample: '✦', sftp: '⇪', webhook: '⚡',
};
const iconFor = (type: string) => TYPE_ICON[type.toLowerCase()] ?? '⬡';

export default function IngestionPage() {
  const [connectors, setConnectors] = useState<Connector[] | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState<string>('');
  const [result, setResult] = useState<{ title: string; data: IngestResult } | null>(null);
  const [drag, setDrag] = useState<string>('');
  const csvRef = useRef<HTMLInputElement>(null);
  const jsonRef = useRef<HTMLInputElement>(null);

  const load = useCallback(async () => {
    setLoading(true); setError('');
    try {
      setConnectors(await api.connectors());
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load connectors.');
    } finally { setLoading(false); }
  }, []);

  useEffect(() => { void load(); }, [load]);

  async function runIngest(kind: string, title: string, fn: () => Promise<IngestResult>) {
    setBusy(kind); setError(''); setResult(null);
    try {
      const data = await fn();
      setResult({ title, data });
      await load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Ingestion failed. Please try again.');
    } finally { setBusy(''); }
  }

  function onFile(kind: 'csv' | 'json', file: File | undefined) {
    if (!file) return;
    void runIngest(kind, `${kind.toUpperCase()} upload — ${file.name}`,
      () => (kind === 'csv' ? api.ingestCsv(file) : api.ingestJson(file)));
  }

  const r = result?.data;
  const resultItems: { label: string; value: string }[] = r ? [
    { label: 'Dataset', value: String(r.datasetName ?? r.name ?? '—') },
    { label: 'Status', value: String(r.status ?? 'completed') },
    { label: 'Records in', value: fmtNum(r.recordsIn ?? r.recordCount) },
    { label: 'Records out', value: fmtNum(r.recordsOut) },
    { label: 'Rejected', value: fmtNum(r.recordsRejected) },
    { label: 'Quality score', value: fmtPct(r.qualityScore) },
  ] : [];

  return (
    <>
      <PageHeader
        title="Ingestion"
        subtitle="Bring client data in through connectors, file uploads, or the built-in sample dataset."
        action={
          <button className="btn btn-primary" disabled={busy !== ''}
            onClick={() => void runIngest('sample', 'Sample dataset', () => api.ingestSample())}>
            {busy === 'sample' ? 'Loading sample…' : '✦ Load sample data'}
          </button>
        }
      />
      {error && <ErrorBanner message={error} onRetry={() => void load()} />}

      {result && (
        <div className="card" style={{ marginBottom: 18, borderColor: '#bdeeda' }}>
          <div className="card-head">
            <h2>Run result — {result.title}</h2>
            <Link to="/quality" className="small">Check data quality →</Link>
          </div>
          {r?.message && <p className="muted" style={{ marginTop: 0 }}>{r.message}</p>}
          <div className="result-grid">
            {resultItems.map((item) => (
              <div className="result-item" key={item.label}>
                <div className="stat-label">{item.label}</div>
                <div className="result-value">{item.value}</div>
              </div>
            ))}
          </div>
        </div>
      )}

      <h2 style={{ marginBottom: 14 }}>Connectors</h2>
      {loading && !connectors && <Loading label="Loading connectors…" />}
      {connectors && (connectors.length === 0 ? (
        <div className="card">
          <EmptyState title="No connectors registered"
            hint="The backend has not registered any connectors yet. You can still upload files below." />
        </div>
      ) : (
        <div className="grid grid-3">
          {connectors.map((c) => (
            <div className="card connector-card" key={String(c.id)}>
              <div className="connector-top">
                <div style={{ display: 'flex', gap: 12, alignItems: 'center' }}>
                  <div className="connector-icon" aria-hidden="true">{iconFor(c.type)}</div>
                  <div>
                    <strong>{c.name}</strong>
                    <div className="muted small">{c.type}</div>
                  </div>
                </div>
                <StatusBadge status={c.status} />
              </div>
              <div className="connector-meta">
                <span>Last run</span><b>{fmtDate(c.lastRun)}</b>
              </div>
              <div className="connector-meta">
                <span>Records ingested</span><b>{fmtNum(c.recordsIngested)}</b>
              </div>
            </div>
          ))}
        </div>
      ))}

      <h2 style={{ margin: '28px 0 14px' }}>Upload client files</h2>
      <div className="grid grid-2">
        {(['csv', 'json'] as const).map((kind) => (
          <div key={kind}
            className={`upload-zone${drag === kind ? ' drag' : ''}`}
            onDragOver={(e) => { e.preventDefault(); setDrag(kind); }}
            onDragLeave={() => setDrag('')}
            onDrop={(e) => {
              e.preventDefault(); setDrag('');
              onFile(kind, e.dataTransfer.files?.[0]);
            }}>
            <div className="connector-icon" style={{ margin: '0 auto 10px' }} aria-hidden="true">
              {kind === 'csv' ? '▦' : '{ }'}
            </div>
            <h3>{kind.toUpperCase()} upload</h3>
            <p className="muted small">
              Drag &amp; drop a .{kind} file here, or choose one from your computer.
              The pipeline validates, cleans and scores every record.
            </p>
            <input type="file" accept={kind === 'csv' ? '.csv,text/csv' : '.json,application/json'}
              ref={kind === 'csv' ? csvRef : jsonRef}
              onChange={(e) => { onFile(kind, e.target.files?.[0]); e.target.value = ''; }} />
            <button className="btn btn-outline" disabled={busy !== ''}
              onClick={() => (kind === 'csv' ? csvRef : jsonRef).current?.click()}>
              {busy === kind ? `Uploading ${kind.toUpperCase()}…` : `Choose .${kind} file`}
            </button>
          </div>
        ))}
      </div>
      {busy && (
        <p className="muted small" style={{ marginTop: 14 }}>
          Pipeline running — on a cold start the backend can take up to a minute to wake.
        </p>
      )}
    </>
  );
}
