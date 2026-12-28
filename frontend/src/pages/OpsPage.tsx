import { useCallback, useEffect, useState } from 'react';
import {
  api, type Evals, type Metrics, type PipelineRun,
} from '../api/client';
import {
  EmptyState, ErrorBanner, Loading, PageHeader, ScoreDonut, StatCard,
  StatusBadge, fmtDate, fmtDuration, fmtNum, fmtUptime,
} from '../components/ui';

function stageKind(status: string): 'ok' | 'run' | 'bad' | '' {
  const s = status.toLowerCase();
  if (['success', 'succeeded', 'completed', 'passed', 'ok'].includes(s)) return 'ok';
  if (['running', 'processing', 'in_progress', 'in progress'].includes(s)) return 'run';
  if (['failed', 'error', 'rejected'].includes(s)) return 'bad';
  return '';
}
const stageMark = (status: string) => {
  const k = stageKind(status);
  return k === 'ok' ? '✓' : k === 'bad' ? '✕' : k === 'run' ? '…' : '•';
};

interface Data { metrics: Metrics; runs: PipelineRun[]; evals: Evals }

export default function OpsPage() {
  const [data, setData] = useState<Data | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [openLogs, setOpenLogs] = useState<string | number | null>(null);

  const load = useCallback(async () => {
    setLoading(true); setError('');
    try {
      const [metrics, runs, evals] = await Promise.all([
        api.metrics(), api.runs(), api.evals(),
      ]);
      setData({ metrics, runs, evals });
      if (runs.length > 0) setOpenLogs(runs[0].id);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load ops data.');
    } finally { setLoading(false); }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <>
      <PageHeader
        title="Ops Console"
        subtitle="Service metrics, pipeline run stages and logs, and automated eval checks for this deployment."
        action={
          <button className="btn btn-outline" onClick={() => void load()} disabled={loading}>
            {loading ? 'Refreshing…' : '↻ Refresh'}
          </button>
        }
      />
      {error && <ErrorBanner message={error} onRetry={() => void load()} />}
      {loading && !data && <Loading label="Loading ops metrics…" />}

      {data && (
        <>
          <div className="grid grid-4">
            <StatCard label="Uptime" value={fmtUptime(data.metrics.uptimeSeconds)}
              sub="since last backend start" accent="green" />
            <StatCard label="API requests" value={fmtNum(data.metrics.totalRequests)}
              sub={`${fmtNum(data.metrics.errors)} errors`} accent="purple" />
            <StatCard label="Avg latency" value={`${fmtNum(Math.round(data.metrics.avgLatencyMs))} ms`}
              sub="mean response time" accent="cyan" />
            <StatCard label="Records processed" value={fmtNum(data.metrics.recordsProcessed)}
              sub={`across ${fmtNum(data.metrics.datasets)} datasets`} accent="amber" />
          </div>

          <div className="grid split-2-1 section-gap" style={{ alignItems: 'start' }}>
            <div>
              <h2 style={{ marginBottom: 14 }}>Pipeline runs</h2>
              {data.runs.length === 0 ? (
                <div className="card">
                  <EmptyState title="No pipeline runs yet"
                    hint="Runs appear here after an ingestion from the Ingestion page." />
                </div>
              ) : data.runs.map((run) => (
                <div className="card run-card" key={String(run.id)}>
                  <div className="run-head">
                    <strong>{run.datasetName}</strong>
                    <StatusBadge status={run.status} />
                  </div>
                  <div className="run-stats">
                    <span>Started <b>{fmtDate(run.startedAt)}</b></span>
                    <span>Duration <b>{fmtDuration(run.durationMs)}</b></span>
                    <span>In <b>{fmtNum(run.recordsIn)}</b></span>
                    <span>Out <b>{fmtNum(run.recordsOut)}</b></span>
                    <span>Rejected <b>{fmtNum(run.recordsRejected)}</b></span>
                  </div>
                  {run.stages.length > 0 ? (
                    <div className="stage-timeline">
                      {run.stages.map((stage, i) => (
                        <div className="stage" key={`${stage.name}-${i}`}>
                          {i > 0 && (
                            <div className={`stage-link${stageKind(run.stages[i - 1].status) === 'ok' ? ' ok' : ''}`} />
                          )}
                          <div className="stage-node">
                            <div className={`stage-dot ${stageKind(stage.status)}`}>
                              {stageMark(stage.status)}
                            </div>
                            <div className="stage-name">{stage.name}</div>
                            <div className="stage-status">{stage.status}</div>
                          </div>
                        </div>
                      ))}
                    </div>
                  ) : (
                    <p className="muted small">No stage detail reported for this run.</p>
                  )}
                  {run.logs.length > 0 && (
                    <>
                      <button className="btn btn-outline" style={{ marginTop: 10, padding: '7px 14px' }}
                        onClick={() => setOpenLogs(openLogs === run.id ? null : run.id)}>
                        {openLogs === run.id ? 'Hide logs' : `Show logs (${run.logs.length})`}
                      </button>
                      {openLogs === run.id && (
                        <div className="logs" style={{ marginTop: 12 }}>
                          {run.logs.join('\n')}
                        </div>
                      )}
                    </>
                  )}
                </div>
              ))}
            </div>

            <div>
              <div className="card">
                <div className="card-head"><h2>Eval checks</h2></div>
                <ScoreDonut score={data.evals.score} label="eval score" />
                <p className="muted small" style={{ textAlign: 'center', margin: '8px 0 10px' }}>
                  {fmtNum(data.evals.passed)} of {fmtNum(data.evals.total)} checks passing
                </p>
                {data.evals.checks.length === 0 ? (
                  <EmptyState title="No eval checks reported"
                    hint="The backend returned no checks for this deployment." />
                ) : data.evals.checks.map((check, i) => (
                  <div className="eval-row" key={`${check.name}-${i}`}>
                    <div className={`eval-mark ${check.passed ? 'pass' : 'fail'}`}>
                      {check.passed ? '✓' : '✕'}
                    </div>
                    <div>
                      <strong style={{ fontSize: '0.92rem' }}>{check.name}</strong>
                      <span className={`badge ${check.passed ? 'badge-ok' : 'badge-bad'}`}
                        style={{ marginLeft: 8 }}>
                        {check.passed ? 'passed' : 'failed'}
                      </span>
                      {check.detail && (
                        <div className="muted small" style={{ marginTop: 2 }}>{check.detail}</div>
                      )}
                    </div>
                  </div>
                ))}
              </div>

              <div className="card section-gap">
                <div className="card-head"><h2>Runbook</h2></div>
                <ol className="runbook">
                  <li><strong>Backend cold start:</strong> first request after idle can take 30–60s. The UI waits up to 90s — retry once before escalating.</li>
                  <li><strong>Failed run:</strong> open the run's logs here, note the failing stage, then re-ingest from the Ingestion page.</li>
                  <li><strong>Quality drop:</strong> check Data Quality for new issue badges; duplicates/invalid spikes usually mean an upstream schema change.</li>
                  <li><strong>Eval failure:</strong> a red check blocks client sign-off — fix the data or connector, re-run ingestion, confirm green.</li>
                  <li><strong>Assistant answers:</strong> every answer carries citations; if a citation looks wrong, re-ingest the source dataset.</li>
                </ol>
              </div>
            </div>
          </div>
        </>
      )}
    </>
  );
}
