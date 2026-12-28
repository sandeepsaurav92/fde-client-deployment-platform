import { useCallback, useEffect, useState } from 'react';
import {
  api, type DataRecord, type Dataset, type Quality,
} from '../api/client';
import {
  EmptyState, ErrorBanner, Loading, PageHeader, ScoreDonut, ScorePill,
  TrendChart, fmtDate, fmtNum, fmtPct,
} from '../components/ui';

const SEVERE = ['invalid', 'missing required', 'duplicate', 'rejected', 'error'];

export default function QualityPage() {
  const [quality, setQuality] = useState<Quality | null>(null);
  const [datasets, setDatasets] = useState<Dataset[] | null>(null);
  const [selected, setSelected] = useState<string | number | null>(null);
  const [records, setRecords] = useState<DataRecord[] | null>(null);
  const [recordsLoading, setRecordsLoading] = useState(false);
  const [error, setError] = useState('');
  const [recordsError, setRecordsError] = useState('');
  const [loading, setLoading] = useState(true);

  const loadRecords = useCallback(async (id: string | number) => {
    setSelected(id); setRecordsLoading(true); setRecordsError(''); setRecords(null);
    try {
      setRecords(await api.records(id, 50));
    } catch (err) {
      setRecordsError(err instanceof Error ? err.message : 'Failed to load records.');
    } finally { setRecordsLoading(false); }
  }, []);

  const load = useCallback(async () => {
    setLoading(true); setError('');
    try {
      const [q, ds] = await Promise.all([api.quality(), api.datasets()]);
      setQuality(q); setDatasets(ds);
      if (ds.length > 0) void loadRecords(ds[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load quality data.');
    } finally { setLoading(false); }
  }, [loadRecords]);

  useEffect(() => { void load(); }, [load]);

  const columns = records && records.length > 0
    ? Array.from(new Set(records.flatMap((r) => Object.keys(r.fields)))).slice(0, 6)
    : [];
  const selectedName = datasets?.find((d) => String(d.id) === String(selected))?.name;

  const meters = quality ? [
    { label: 'Completeness', value: quality.completeness, good: true },
    { label: 'Duplicate rate', value: quality.duplicateRate, good: false },
    { label: 'Invalid rate', value: quality.invalidRate, good: false },
  ] : [];

  return (
    <>
      <PageHeader
        title="Data Quality"
        subtitle="Completeness, duplicates and invalid records across every ingested client dataset."
      />
      {error && <ErrorBanner message={error} onRetry={() => void load()} />}
      {loading && !quality && <Loading label="Loading quality metrics…" />}

      {quality && (
        <div className="grid split-2-1">
          <div className="card">
            <div className="card-head"><h2>Quality trend by run</h2></div>
            <TrendChart points={quality.trend} />
          </div>
          <div className="card">
            <div className="card-head"><h2>Overall quality</h2></div>
            <ScoreDonut score={quality.qualityScore} label="quality score" />
            <p className="muted small" style={{ textAlign: 'center', margin: '8px 0 18px' }}>
              {fmtNum(quality.totalRecords)} records checked
            </p>
            {meters.map((m) => {
              const pct = m.value; // API rates are already 0-100 percent
              return (
                <div className="meter-row" key={m.label}>
                  <div className="meter-head">
                    <span>{m.label}</span><b>{fmtPct(m.value)}</b>
                  </div>
                  <div className="meter">
                    <div style={{
                      width: `${Math.max(0, Math.min(100, pct))}%`,
                      background: m.good
                        ? undefined
                        : 'linear-gradient(90deg, #d97706, #f87171)',
                    }} />
                  </div>
                </div>
              );
            })}
          </div>
        </div>
      )}

      <div className="card section-gap">
        <div className="card-head"><h2>Datasets</h2></div>
        {datasets && datasets.length === 0 ? (
          <EmptyState title="No datasets yet"
            hint="Ingest the sample data or upload a CSV/JSON file from the Ingestion page." />
        ) : datasets ? (
          <div className="table-wrap">
            <table>
              <thead>
                <tr><th>Dataset</th><th>Source</th><th>Records</th><th>Quality</th><th>Created</th></tr>
              </thead>
              <tbody>
                {datasets.map((d) => (
                  <tr key={String(d.id)} className={`clickable${String(d.id) === String(selected) ? ' row-selected' : ''}`}
                    onClick={() => void loadRecords(d.id)} title="View records">
                    <td><strong>{d.name}</strong></td>
                    <td>{d.source}</td>
                    <td>{fmtNum(d.recordCount)}</td>
                    <td><ScorePill score={d.qualityScore} /></td>
                    <td>{fmtDate(d.createdAt)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        ) : null}
        {datasets && datasets.length > 0 && (
          <p className="muted small" style={{ marginBottom: 0 }}>
            Select a dataset row to inspect its records below.
          </p>
        )}
      </div>

      <div className="card section-gap">
        <div className="card-head">
          <h2>Records{selectedName ? ` — ${selectedName}` : ''}</h2>
          {records && <span className="muted small">showing {records.length} records</span>}
        </div>
        {recordsError && (
          <ErrorBanner message={recordsError}
            onRetry={selected != null ? () => void loadRecords(selected) : undefined} />
        )}
        {recordsLoading && <Loading label="Loading records…" />}
        {records && records.length === 0 && (
          <EmptyState title="This dataset has no records"
            hint="The dataset exists but contains zero records." />
        )}
        {records && records.length > 0 && (
          <div className="table-wrap">
            <table>
              <thead>
                <tr>
                  <th>#</th>
                  {columns.map((c) => <th key={c}>{c}</th>)}
                  <th>Issues</th>
                </tr>
              </thead>
              <tbody>
                {records.map((r) => (
                  <tr key={String(r.id)}>
                    <td className="muted">{String(r.id)}</td>
                    {columns.map((c) => (
                      <td key={c}>
                        {r.fields[c] == null || r.fields[c] === ''
                          ? <span className="muted">—</span>
                          : String(r.fields[c])}
                      </td>
                    ))}
                    <td>
                      {r.issues.length === 0
                        ? <span className="badge badge-ok">clean</span>
                        : r.issues.map((issue, i) => (
                          <span key={i}
                            className={`issue-badge${SEVERE.some((s) => issue.toLowerCase().includes(s)) ? ' severe' : ''}`}>
                            {issue}
                          </span>
                        ))}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
        {!records && !recordsLoading && !recordsError && datasets?.length === 0 && (
          <EmptyState title="Nothing to inspect yet"
            hint="Records with their quality-issue badges will appear here after ingestion." />
        )}
      </div>
    </>
  );
}
