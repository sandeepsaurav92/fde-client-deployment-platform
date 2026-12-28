# Solution Walkthrough — Client Deployment Platform (FDE Capstone)

This document explains the project the way you would walk a hiring manager
through it: the problem, the decisions, how each part works, and the
questions you should expect.

## 1. The problem (what an FDE actually does)

A Forward Deployed Engineer sits between the product team and one specific
customer. The customer's reality is never the demo: their data arrives as
messy CSV exports, half-documented JSON, and a CRM API nobody owns. Names
are inconsistently cased, emails are duplicated or missing, dates come in
three formats, amounts mix currencies and thousand separators.

The job is to make the product work **in that environment**, prove it works,
and leave behind something the customer (and the next engineer) can operate.
This platform simulates that whole loop:

1. **Connect** the client's sources (CSV, JSON, REST pull, sample data).
2. **Clean** the data through an auditable pipeline — never silently.
3. **Measure** quality so "is the data good enough to go live?" has a number.
4. **Assist** the client team with answers grounded in their own docs.
5. **Observe** runs, logs, and metrics so failures are diagnosable on site.
6. **Prove** readiness with evals before anyone signs off.

## 2. Architecture

```mermaid
flowchart LR
    subgraph Client sources
        CSV[CSV export]
        JSON[JSON feed]
        REST[CRM REST API]
    end
    CSV --> ING[Ingestion pipeline]
    JSON --> ING
    REST --> ING
    ING -->|parse → validate → clean → dedupe → score| STORE[(Dataset store)]
    STORE --> API[ASP.NET Core API]
    KB[Client docs: onboarding, runbook, FAQ] --> RAG[Assistant: TF-IDF retrieval + citations]
    STORE --> RAG
    API --> UI[React dashboard]
    RAG --> API
    API --> OBS[Runs, logs, metrics, evals]
```

Clean architecture, three backend projects:

- **ClientOps.Core** — pure domain logic, no framework dependencies:
  models, cleaning rules, CSV/JSON parsers, TF-IDF text search. This is
  where the business rules live, so they are unit-testable without HTTP.
- **ClientOps.Infrastructure** — the store, ingestion service, sample data,
  knowledge base, assistant, and eval service. Implements Core's rules
  against real (in-memory) storage.
- **ClientOps.Api** — ASP.NET Core controllers, JWT auth, middleware
  (request metrics/logging, global exception → JSON), Swagger, `/health`.

The frontend is a separate React + TypeScript app that only talks to the
API. That separation is deliberate: at a customer site the UI, the API, and
the data pipeline often deploy on different cadences and different networks.

## 3. Key decisions and why

**Cleaning is rule-based and explainable, not ML.** Every transformation
(trim, case-normalize, dedupe by normalized email, date/currency parsing)
is deterministic and produces a per-record issue list. A client can audit
exactly why a record changed — critical when the data is theirs.

**Quality is a score with a go-live threshold.** Completeness, duplicate
rate, and invalid rate combine into one score; the onboarding doc sets 85
as the go-live bar. The seeded messy dataset scores 92 after cleaning
(64 in → 54 clean, 8 duplicates, 2 rejected), which tells a concrete story.

**The assistant works with zero API keys.** Retrieval is local TF-IDF over
the client documentation plus live dataset facts; answers are extractive
and always cited. Azure OpenAI, when configured, only *rephrases retrieved
context* — it never answers from its own knowledge. On a locked-down
customer network with no outbound AI access, the product still works.

**No silent fallbacks.** API failures surface as errors in the UI and JSON
`{message}` from the backend. A demo that quietly shows fake data destroys
trust on site; this one would rather show an honest error banner.

**Evals are a first-class endpoint.** `GET /api/evals` runs golden
questions (does the assistant answer rollback/SLA/onboarding questions
correctly, with citations?) plus data-quality assertions. 16/16 passing is
the go-live evidence you show the customer, not a vibe.

**Observability is built in, not bolted on.** Every ingestion is a run
with stage statuses and log lines; `/api/metrics` tracks requests, latency,
and errors; logs are structured single-line console output that any log
shipper can ingest.

**In-memory store behind interfaces.** For a capstone this keeps setup at
zero. The store is isolated in Infrastructure, so swapping in PostgreSQL
(or the customer's warehouse) touches one project, not the domain logic.

## 4. How each part works

- **Ingestion** (`IngestionService`): parse → validate → clean → dedupe →
  score, each stage timed and logged into the run. Bad input returns 400
  with a message, never a bare 500.
- **Cleaning** (`Cleaning.cs`): normalizes names/emails/status/country,
  parses mixed currencies and date formats, flags outliers and missing
  fields as issues instead of dropping records silently. Only truly
  unusable records are rejected, and they are counted.
- **Quality** (`/api/quality`): aggregates completeness/duplicate/invalid
  rates and the score trend across runs, so you can show the client the
  data getting better run over run.
- **Assistant** (`AssistantService`): TF-IDF over 12 seeded doc chunks
  (onboarding, runbook, FAQ, SLA) plus dataset facts; returns the answer,
  a `grounded` flag, and citations with match scores.
- **Evals** (`EvalService`): 8 golden questions + 8 quality/observability
  checks, each pass/fail with detail.
- **Frontend pages**: Dashboard (stats, quality trend, connectors, recent
  runs), Ingestion (connectors, upload, sample load), Quality (metrics,
  dataset/record tables with issue badges), Assistant (chat + citations),
  Ops (metrics, run timelines + logs, eval panel, runbook summary).

## 5. Run it

```bash
docker compose up --build          # API on http://localhost:8080
# or
dotnet run --project src/ClientOps.Api
dotnet test ClientOps.sln

cd frontend && npm install && npm run dev   # UI on http://localhost:5173
```

Demo login: `demo@fde.io` / `demo1234`. The messy sample dataset is seeded
on startup, so the dashboard has data immediately. Try uploading
`sample-data/messy-customers.csv`, then ask the assistant
"What is the rollback procedure?" and open Ops to run the evals.

## 6. Interview Q&A

**"Walk me through a deployment you owned."**
Discovery first: what sources, what shape, who owns them. Then connect one
source, run the pipeline, and review quality *with the client* before
scaling. Go-live is gated on the quality score and eval suite, with a
runbook and rollback plan written before launch, not after.

**"The client's data is a mess. What do you do?"**
Never clean silently. Deterministic rules, per-record issue lists, counts
in/out/rejected per run. Show the client their duplicate rate and invalid
rate as numbers, agree thresholds, and let them decide what "good enough"
means for their use case.

**"How do you add AI without hallucinating on client data?"**
Retrieval over their docs, extractive answers, citations on every claim,
and a grounded flag. The LLM, if present, only rephrases retrieved text.
Golden-question evals run before go-live and after every change.

**"What if the customer network blocks external AI APIs?"**
The assistant runs fully locally by default — TF-IDF retrieval needs no
keys and no egress. Azure OpenAI is an optional enhancement, configured
per deployment.

**"How do you know it's working after you leave?"**
Runs with stage logs, metrics endpoint, health check, eval suite the
client can re-run, and a runbook covering deploy, smoke tests, rollback,
and SLA. Handover is a deliverable, not an afterthought.

**"What would you change for production?"**
Persistent store (PostgreSQL) behind the existing interfaces, real
connector credentials in a vault, scheduled ingestion with retries,
row-level audit history, and per-client tenancy. The architecture already
isolates each of those changes to one layer.

## 7. What to say in the FDE interview

- Lead with the customer loop, not the stack: connect → clean → measure →
  assist → observe → prove.
- Quote numbers: 64 messy records → 54 clean, quality 92 vs an 85 go-live
  bar, evals 16/16.
- Emphasize trust mechanics: auditable cleaning, cited answers, honest
  errors, rollback plan.
- Name the trade-offs yourself (in-memory store, rule-based cleaning,
  TF-IDF vs embeddings) before they ask — that is the FDE signal.
