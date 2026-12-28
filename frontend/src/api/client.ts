// Typed API client for the ClientOps backend.
// No silent demo fallback: failures surface as real errors so the live
// site never pretends to work when it does not.
export interface Health { status: string; azureOpenAI?: string | boolean }
export interface Connector {
  id: string | number; name: string; type: string; status: string;
  lastRun?: string | null; recordsIngested?: number;
}
export interface Dataset {
  id: string | number; name: string; source: string;
  recordCount: number; qualityScore: number; createdAt?: string;
}
export interface DataRecord {
  id: string | number;
  fields: Record<string, unknown>;
  issues: string[];
}
export interface Quality {
  totalRecords: number; completeness: number; duplicateRate: number;
  invalidRate: number; qualityScore: number;
  trend: { run: string | number; score: number }[];
}
export interface RunStage { name: string; status: string }
export interface PipelineRun {
  id: string | number; datasetName: string; status: string;
  startedAt?: string; durationMs?: number;
  recordsIn?: number; recordsOut?: number; recordsRejected?: number;
  stages: RunStage[]; logs: string[];
}
export interface Metrics {
  uptimeSeconds: number; totalRequests: number; avgLatencyMs: number;
  datasets: number; recordsProcessed: number; errors: number;
}
export interface Citation { source: string; snippet: string; score?: number }
export interface AssistantAnswer { answer: string; citations: Citation[] }
export interface EvalCheck { name: string; passed: boolean; detail?: string }
export interface Evals { score: number; total: number; passed: number; checks: EvalCheck[] }
export interface IngestResult {
  datasetName?: string; name?: string; status?: string; message?: string;
  recordsIn?: number; recordsOut?: number; recordsRejected?: number;
  recordCount?: number; qualityScore?: number;
  [key: string]: unknown;
}

const API_BASE = (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '');
const TOKEN_KEY = 'clientops_token';
export const isLoggedIn = () => !!localStorage.getItem(TOKEN_KEY);
export const saveToken = (t: string) => localStorage.setItem(TOKEN_KEY, t);
export const clearToken = () => localStorage.removeItem(TOKEN_KEY);
const token = () => localStorage.getItem(TOKEN_KEY) ?? '';

// 90s timeout: the free-tier backend sleeps when idle and can take
// 30-60s to wake on the first request.
async function req<T>(path: string, init?: RequestInit): Promise<T> {
  const ctrl = new AbortController();
  const timer = setTimeout(() => ctrl.abort(), 90_000);
  let res: Response;
  try {
    res = await fetch(`${API_BASE}${path}`, {
      ...init, signal: ctrl.signal,
      headers: { Authorization: `Bearer ${token()}`, ...(init?.headers ?? {}) },
    });
  } catch {
    throw new Error(ctrl.signal.aborted
      ? 'The API did not respond in 90 seconds. It may still be waking up from a cold start — please retry.'
      : 'Could not reach the API. The backend may be waking up from a cold start (up to a minute) — please retry.');
  } finally { clearTimeout(timer); }
  if (res.status === 401 && !path.includes('/auth/login')) {
    clearToken();
    throw new Error('Session expired or not signed in. Please sign in again.');
  }
  if (!res.ok) {
    let message = '';
    try {
      const body = await res.clone().json();
      message = body?.message ?? body?.error ?? '';
    } catch { /* non-JSON error body */ }
    throw new Error(message || `API error ${res.status}. Please try again.`);
  }
  return res.json() as Promise<T>;
}

const asArray = <T,>(v: unknown, key: string): T[] => {
  if (Array.isArray(v)) return v as T[];
  if (v && typeof v === 'object' && Array.isArray((v as Record<string, unknown>)[key])) {
    return (v as Record<string, unknown>)[key] as T[];
  }
  return [];
};

function normalizeRecord(r: Record<string, unknown>, i: number): DataRecord {
  const rawFields = (r.fields ?? r.data ?? r.values ?? {}) as Record<string, unknown>;
  const fields = rawFields && typeof rawFields === 'object' && !Array.isArray(rawFields)
    ? rawFields
    : {};
  // If the API returns flat records, treat everything except id/issues as fields.
  const finalFields = Object.keys(fields).length > 0 ? fields : Object.fromEntries(
    Object.entries(r).filter(([k]) => !['id', 'issues', 'fields'].includes(k)),
  );
  const issues = Array.isArray(r.issues)
    ? r.issues.map((x) => (typeof x === 'string' ? x : JSON.stringify(x)))
    : [];
  return { id: (r.id as string | number) ?? i + 1, fields: finalFields, issues };
}

function normalizeRun(r: Record<string, unknown>, i: number): PipelineRun {
  return {
    id: (r.id as string | number) ?? i + 1,
    datasetName: String(r.datasetName ?? r.dataset ?? r.name ?? 'Dataset'),
    status: String(r.status ?? 'unknown'),
    startedAt: r.startedAt as string | undefined,
    durationMs: r.durationMs as number | undefined,
    recordsIn: r.recordsIn as number | undefined,
    recordsOut: r.recordsOut as number | undefined,
    recordsRejected: r.recordsRejected as number | undefined,
    stages: asArray<RunStage>(r.stages, 'stages').map((s) => ({
      name: String((s as RunStage)?.name ?? 'stage'),
      status: String((s as RunStage)?.status ?? 'unknown'),
    })),
    logs: asArray<unknown>(r.logs, 'logs').map((l) =>
      typeof l === 'string' ? l : JSON.stringify(l)),
  };
}

// API ingest responses are nested: { dataset: {...}, run: {...} }.
// Flatten to the flat IngestResult shape the Ingestion page renders,
// with fallbacks so a flat response still works.
function normalizeIngestResult(raw: unknown): IngestResult {
  const root = (raw ?? {}) as Record<string, unknown>;
  const dataset = (root.dataset ?? {}) as Record<string, unknown>;
  const run = (root.run ?? {}) as Record<string, unknown>;
  const num = (...vals: unknown[]): number | undefined => {
    for (const v of vals) {
      const n = Number(v);
      if (v != null && Number.isFinite(n)) return n;
    }
    return undefined;
  };
  return {
    datasetName: (run.datasetName ?? dataset.name ?? root.datasetName ?? root.name) as string | undefined,
    name: (dataset.name ?? root.name) as string | undefined,
    status: (run.status ?? dataset.status ?? root.status) as string | undefined,
    message: root.message as string | undefined,
    recordsIn: num(run.recordsIn, dataset.recordsIn, root.recordsIn, root.recordCount),
    recordsOut: num(run.recordsOut, dataset.recordsCleaned, root.recordsOut),
    recordsRejected: num(run.recordsRejected, dataset.recordsRejected, root.recordsRejected),
    qualityScore: num(run.qualityScore, dataset.qualityScore, root.qualityScore),
  };
}

const upload = async (path: string, file: File): Promise<IngestResult> => {
  const form = new FormData();
  form.append('file', file);
  return normalizeIngestResult(await req(path, { method: 'POST', body: form }));
};

export const api = {
  login: (email: string, password: string) =>
    req<{ token: string }>('/api/auth/login', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ email, password }),
    }),
  health: (): Promise<Health> => req('/health'),
  connectors: async (): Promise<Connector[]> =>
    asArray<Connector>(await req('/api/connectors'), 'connectors'),
  ingestSample: async (): Promise<IngestResult> =>
    normalizeIngestResult(await req('/api/ingest/sample', { method: 'POST' })),
  ingestCsv: (file: File) => upload('/api/ingest/csv', file),
  ingestJson: (file: File) => upload('/api/ingest/json', file),
  datasets: async (): Promise<Dataset[]> =>
    asArray<Record<string, unknown>>(await req('/api/datasets'), 'datasets')
      .map((d) => ({
        id: (d.id as string | number) ?? '',
        name: String(d.name ?? 'Dataset'),
        source: String(d.source ?? ''),
        // API sends recordsCleaned/recordsIn, not recordCount.
        recordCount: Number(d.recordCount ?? d.recordsCleaned ?? d.recordsIn ?? 0),
        qualityScore: Number(d.qualityScore ?? 0),
        createdAt: d.createdAt as string | undefined,
      })),
  records: async (datasetId: string | number, take = 50): Promise<DataRecord[]> => {
    const raw = await req<unknown>(
      `/api/datasets/${encodeURIComponent(String(datasetId))}/records?take=${take}`);
    return asArray<Record<string, unknown>>(raw, 'records')
      .map((r, i) => normalizeRecord(r ?? {}, i));
  },
  quality: async (): Promise<Quality> => {
    const q = await req<Partial<Quality> & { trend?: unknown }>('/api/quality');
    // API trend items are { runId, datasetName, qualityScore, ... };
    // map them to the chart's { run, score } shape and drop bad points.
    const rawTrend = Array.isArray(q.trend) ? q.trend : [];
    const trend = rawTrend
      .map((t, i) => {
        const item = (t ?? {}) as Record<string, unknown>;
        const score = Number(item.qualityScore ?? item.score);
        const rawLabel = item.datasetName ?? item.run ?? item.runId;
        const label = rawLabel != null ? String(rawLabel).trim() : '';
        return {
          run: label !== '' && label !== 'undefined' && label !== 'null'
            ? label : `Run ${i + 1}`,
          score,
        };
      })
      .filter((p) => Number.isFinite(p.score));
    return {
      totalRecords: q.totalRecords ?? 0,
      completeness: q.completeness ?? 0,
      duplicateRate: q.duplicateRate ?? 0,
      invalidRate: q.invalidRate ?? 0,
      qualityScore: q.qualityScore ?? 0,
      trend,
    };
  },
  runs: async (): Promise<PipelineRun[]> =>
    asArray<Record<string, unknown>>(await req('/api/runs'), 'runs')
      .map((r, i) => normalizeRun(r ?? {}, i)),
  metrics: async (): Promise<Metrics> => {
    // API returns `requests`/`requestsCount`, not `totalRequests`.
    const m = await req<Partial<Metrics> & Record<string, unknown>>('/api/metrics');
    return {
      uptimeSeconds: m.uptimeSeconds ?? 0,
      totalRequests: Number(m.totalRequests ?? m.requests ?? m.requestsCount ?? 0),
      avgLatencyMs: m.avgLatencyMs ?? 0,
      datasets: m.datasets ?? 0,
      recordsProcessed: m.recordsProcessed ?? 0,
      errors: m.errors ?? 0,
    };
  },
  ask: async (question: string): Promise<AssistantAnswer> => {
    const a = await req<Partial<AssistantAnswer>>('/api/assistant/ask', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ question }),
    });
    return { answer: a.answer ?? '', citations: Array.isArray(a.citations) ? a.citations : [] };
  },
  evals: async (): Promise<Evals> => {
    const e = await req<Partial<Evals>>('/api/evals');
    const checks = Array.isArray(e.checks) ? e.checks : [];
    return {
      score: e.score ?? 0,
      total: e.total ?? checks.length,
      passed: e.passed ?? checks.filter((c) => c.passed).length,
      checks,
    };
  },
};
