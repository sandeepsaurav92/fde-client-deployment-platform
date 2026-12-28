import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  api, type Connector, type Dataset, type PipelineRun, type Quality,
} from '../api/client';
import {
  EmptyState, ErrorBanner, Loading, PageHeader, StatCard, StatusBadge,
  TrendChart, fmtDate, fmtDuration, fmtNum, fmtPct,
} from '../components/ui';

interface Data {
  quality: Quality; connectors: Connector[]; runs: PipelineRun[]; datasets: Dataset[];
}

export default function DashboardPage() {
  const [data, setData] = useState<Data | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);

  const load = useCallback(async () => {
    setLoading(true); setError('');
    try {
      const [quality, connectors, runs, datasets] = await Promise.all([
        api.quality(), api.connectors(), api.runs(), api.datasets(),
      ]);
      setData({ quality, connectors, runs, datasets });
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load the dashboard.');
    } finally { setLoading(false); }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <>
      <PageHeader
        title="Dashboard"
        subtitle="Client deployment health at a glance — ingestion, quality and recent pipeline runs."
        action={<Link className="btn btn-primary" to="/ingestion">+ Ingest data</Link>}
      />
      {error && <ErrorBanner message={error} onRetry={() => void load()} />}
      {loading && !data && <Loading label="Loading dashboard…" />}
      {data && (
        <>
          <div className="grid grid-4">
            <StatCard label="Quality score" value={fmtPct(data.quality.qualityScore)}
              sub={`${fmtNum(data.quality.totalRecords)} records checked`} accent="purple" />
            <StatCard label="Datasets" value={fmtNum(data.datasets.length)}
              sub="ingested client datasets" accent="cyan" />
            <StatCard label="Connectors" value={fmtNum(data.connectors.length)}
              sub={`${data.connectors.filter((c) => c.status.toLowerCase() === 'connected' || c.status.toLowerCase() === 'healthy').length} connected / healthy`}
              accent="green" />
            <StatCard label="Pipeline runs" value={fmtNum(data.runs.length)}
              sub={data.runs[0] ? `latest: ${data.runs[0].datasetName}` : 'no runs yet'}
              accent="amber" />
          </div>

          <div className="grid split-2-1 section-gap">
            <div className="card">
              <div className="card-head">
                <h2>Quality trend</h2>
                <Link to="/quality" className="small">View quality →</Link>
              </div>
              <TrendChart points={data.quality.trend} />
            </div>
            <div className="card">
              <div className="card-head">
                <h2>Connector status</h2>
                <Link to="/ingestion" className="small">Manage →</Link>
              </div>
              {data.connectors.length === 0 ? (
                <EmptyState title="No connectors yet"
                  hint="Connectors will appear here once the backend registers them." />
              ) : (
                <div className="table-wrap">
                  <table>
                    <thead><tr><th>Connector</th><th>Status</th><th>Records</th></tr></thead>
                    <tbody>
                      {data.connectors.map((c) => (
                        <tr key={String(c.id)}>
                          <td><strong>{c.name}</strong><div className="muted small">{c.type}</div></td>
                          <td><StatusBadge status={c.status} /></td>
                          <td>{fmtNum(c.recordsIngested)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </div>
          </div>

          <div className="card section-gap">
            <div className="card-head">
              <h2>Recent pipeline runs</h2>
              <Link to="/ops" className="small">Open ops console →</Link>
            </div>
            {data.runs.length === 0 ? (
              <EmptyState title="No pipeline runs yet"
                hint="Load the sample dataset or upload a file from the Ingestion page to create the first run." />
            ) : (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Dataset</th><th>Status</th><th>Started</th>
                      <th>Duration</th><th>Records in</th><th>Out</th><th>Rejected</th>
                    </tr>
                  </thead>
                  <tbody>
                    {data.runs.slice(0, 6).map((r) => (
                      <tr key={String(r.id)}>
                        <td><strong>{r.datasetName}</strong></td>
                        <td><StatusBadge status={r.status} /></td>
                        <td>{fmtDate(r.startedAt)}</td>
                        <td>{fmtDuration(r.durationMs)}</td>
                        <td>{fmtNum(r.recordsIn)}</td>
                        <td>{fmtNum(r.recordsOut)}</td>
                        <td>{fmtNum(r.recordsRejected)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </>
      )}
    </>
  );
}
