# Deployment Runbook - Client Deployment Platform

Audience: forward deployed engineer (FDE), client platform team, on-call.
Scope: deploying, verifying, rolling back and supporting the ClientOps API
and dashboard for a client engagement.

## 1. Architecture summary

- `ClientOps.Api` - ASP.NET Core 8 API (JWT auth, ingestion, quality,
  observability, assistant, evals). Container port 8080.
- `ClientOps.Core` - cleaning/validation rules, quality scoring, CSV/JSON
  parsers, TF-IDF retrieval. No framework dependencies.
- `ClientOps.Infrastructure` - ingestion pipeline, in-memory store, seeded
  client knowledge base, assistant and eval services.
- Frontend (`frontend/`) - React dashboard consuming the API.
- Azure OpenAI is optional. With `AzureOpenAI__Endpoint` and
  `AzureOpenAI__ApiKey` set, the assistant rephrases retrieved context with
  the model; without them it runs fully offline on local TF-IDF retrieval
  and extractive answers. Grounding and citations are identical either way.

## 2. Configuration

All configuration is environment-driven; never commit secrets.

| Variable | Purpose | Default |
| --- | --- | --- |
| `ASPNETCORE_HTTP_PORTS` | HTTP listen port | `8080` in Docker |
| `Jwt__Key` | JWT signing key (32+ chars, from vault) | dev-only placeholder |
| `Jwt__Issuer` / `Jwt__Audience` | Token issuer/audience | `clientops` |
| `AzureOpenAI__Endpoint` | Azure OpenAI endpoint | empty (offline mode) |
| `AzureOpenAI__ApiKey` | Azure OpenAI key (from vault) | empty |
| `AzureOpenAI__ChatDeployment` | Chat deployment name | `gpt-4o-mini` |

## 3. Deploy

```bash
docker compose build
docker compose up -d
curl http://localhost:8080/health
# {"status":"ok","azureOpenAI":false,"version":"1.0.0"}
```

Local development without Docker:

```bash
dotnet run --project src/ClientOps.Api   # http://localhost:5000 by default profile
dotnet test ClientOps.sln
```

On startup the API seeds the sample messy dataset through the real pipeline,
so the dashboard, quality page and evals have data immediately.

## 4. Smoke tests (post-deploy)

1. `GET /health` returns `status: ok`.
2. `POST /api/auth/login` with the demo account returns a token.
3. `GET /api/datasets` (bearer token) lists the seeded dataset.
4. `POST /api/ingest/sample` creates a new run; `GET /api/runs` shows stage
   logs with counts in/out/rejected.
5. `POST /api/assistant/ask` ("What is the rollback procedure?") returns a
   grounded answer with citations.
6. `GET /api/evals` score is at or above the agreed threshold (target 100,
   minimum 90) before client sign-off.

## 5. Go-live checklist

- [ ] Discovery notes and data mapping document signed off by client data owner
- [ ] Identity key for deduplication agreed (default: normalized email)
- [ ] Quality score >= 85 and invalid rate < 2% on a production-shaped extract
- [ ] Connector credentials and JWT key stored in the client secret vault
- [ ] Smoke tests pass in staging; eval suite green
- [ ] Rollback rehearsed in staging (previous image tag + dataset snapshot)
- [ ] Support rota, escalation path and client channel confirmed
- [ ] Deployment window agreed (low-traffic) and client sign-off recorded

## 6. Rollback

Trigger: failed smoke tests, quality score collapse, or client-impacting
errors after deploy. Target: complete within 30 minutes of the decision.

1. Stop the ingestion schedule / connector triggers.
2. Redeploy the previous container image tag.
3. Restore the last known-good dataset snapshot.
4. Replay or discard pipeline runs from the run log (`GET /api/runs`).
5. Notify the client channel: reason, impact, next steps, new ETA.
6. Open a follow-up incident review within one business day.

Re-running ingestion after a fix is safe: deduplication by normalized email
makes re-runs idempotent for customer identity.

## 7. Observability and support

- `GET /api/metrics` - uptime, request count, average latency, datasets,
  records processed, error count.
- `GET /api/runs` - every pipeline run with stage status, duration and logs.
- `GET /api/quality` - aggregate completeness, duplicate/invalid rates and
  quality-score trend per run.
- Structured single-line logs go to stdout for the platform log collector.
- All API errors return JSON `{ "message": "..." }`.

Support SLA:

| Priority | Definition | First response |
| --- | --- | --- |
| P1 | Ingestion down or data-loss risk | 1 hour |
| P2 | Degraded quality/connectors, workaround exists | 4 business hours |
| P3 | Questions, minor defects | 1 business day |

Escalation: on-call engineer -> deployment lead -> client success manager.

## 8. Known limitations

- Storage is in-memory: datasets and runs reset on restart (the sample
  dataset re-seeds). The store sits behind a small surface so PostgreSQL /
  Azure SQL can replace it without API changes.
- Demo auth is a single seeded user; production uses the client identity
  provider (OIDC/Entra ID) or ASP.NET Core Identity with hashed passwords.
- REST API pull connector is simulated with the sample payload shape.
- Currency parsing assumes `.` as the decimal separator; European
  `1.200,50` style amounts need a mapping rule agreed during onboarding.
- Ambiguous dates (`03/04/2026`) are read as `dd/MM/yyyy`; confirm the
  client's convention in the data mapping document.
- Assistant retrieval is TF-IDF over seeded documentation; large client
  document sets should move to Azure AI Search / pgvector embeddings.
