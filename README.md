# Client Deployment Platform (FDE Capstone)

A Forward Deployed Engineer capstone simulating a customer deployment:
connect a client's messy data sources, run them through a
parse -> validate -> clean -> deduplicate -> quality-score pipeline, watch
pipeline runs and data quality, ask a grounded assistant over the client
documentation, and prove readiness with a built-in eval suite.

**Demo login:** `demo@fde.io` / `demo1234` — sample messy dataset is seeded on startup.
**Start here:** [SOLUTION.md](SOLUTION.md) — full walkthrough, decisions, interview Q&A.

![Dashboard](docs/screenshots/dashboard.png)

| Ingestion | Data Quality |
| --- | --- |
| ![Ingestion](docs/screenshots/ingestion.png) | ![Quality](docs/screenshots/quality.png) |
| **Assistant (grounded, cited)** | **Ops: runs, metrics, evals** |
| ![Assistant](docs/screenshots/assistant.png) | ![Ops](docs/screenshots/ops.png) |

## Architecture

```mermaid
flowchart LR
    CSV[CSV] --> ING[Ingestion pipeline]
    JSON[JSON] --> ING
    REST[CRM REST] --> ING
    ING -->|parse, validate, clean, dedupe, score| STORE[(Dataset store)]
    KB[Client docs] --> RAG[Assistant TF-IDF + citations]
    STORE --> API[ASP.NET Core API]
    RAG --> API
    API --> UI[React dashboard]
    API --> OBS[Runs / logs / metrics / evals]
```

## Stack

- Backend: ASP.NET Core 8, clean architecture
  (`ClientOps.Core` / `ClientOps.Infrastructure` / `ClientOps.Api`),
  xUnit tests, JWT auth, Swagger, structured console logging.
- Frontend: React dashboard in `frontend/`.
- Assistant: local TF-IDF retrieval + extractive answers with citations by
  default (zero keys); Azure OpenAI rephrases retrieved context when
  `AzureOpenAI__Endpoint`/`AzureOpenAI__ApiKey` are configured.

## Run

```bash
docker compose up --build        # API on http://localhost:8080
# or
dotnet run --project src/ClientOps.Api
dotnet test ClientOps.sln
```

Demo login: `demo@fde.io` / `demo1234` (role: Forward Deployed Engineer).
The sample messy dataset (~60 records: duplicates, missing emails, bad
dates, mixed currencies, outliers) is seeded on startup.

## API

| Endpoint | Description |
| --- | --- |
| `GET /health` | `{ status, azureOpenAI, version }` |
| `POST /api/auth/login` | `{ email, password }` -> `{ token, email, role }` |
| `GET /api/connectors` | CSV / JSON / REST pull (simulated) / sample connectors |
| `POST /api/ingest/sample` | Ingest the built-in messy dataset |
| `POST /api/ingest/csv` | Multipart CSV upload |
| `POST /api/ingest/json` | Multipart or raw-body JSON |
| `POST /api/ingest/rest-pull` | Simulated CRM REST pull |
| `GET /api/datasets`, `GET /api/datasets/{id}` | Dataset summaries + quality |
| `GET /api/datasets/{id}/records?take=50` | Cleaned records with per-record issues |
| `GET /api/quality` | Aggregate quality metrics + score trend per run |
| `GET /api/runs` | Pipeline runs with stage status and logs |
| `GET /api/metrics` | Uptime, requests, latency, records processed, errors |
| `POST /api/assistant/ask` | Grounded answer + citations |
| `GET /api/evals` | Golden-question + data-quality eval suite |

All `/api` endpoints except login require a JWT bearer token. Errors return
JSON `{ "message": "..." }`. Swagger UI is at `/swagger`.

## Docs

- `SOLUTION.md` - solution walkthrough + interview Q&A
- `docs/CLIENT_ONBOARDING.md` - discovery, data mapping, quality review, go-live
- `docs/DEPLOYMENT_RUNBOOK.md` - deploy, smoke tests, rollback, SLA, limitations
- `sample-data/` - messy CSV/JSON examples to upload
