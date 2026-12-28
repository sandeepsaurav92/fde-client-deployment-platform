# Client Onboarding Guide - Client Deployment Platform

How a forward deployed engineer takes a client from first workshop to a
live, trusted dataset. This guide mirrors the documentation the in-product
assistant answers from.

## 1. Discovery

Goal: understand the client's systems and what "good data" means to them
before writing any mapping code.

- Source systems inventory: CRM, billing, spreadsheets, REST APIs; who owns
  each extract and how often it changes.
- Record identity: what makes two rows the same customer? Default identity
  key is the normalized email address; fall back to the source record id.
- Success criteria: target quality score (default >= 85), invalid rate
  (< 2%), refresh cadence, and who signs off.
- Constraints: data residency, PII handling, deployment window, support SLA.

Output: discovery notes + draft data mapping, reviewed with the data owner.

## 2. Data mapping

The mapping document is the contract. For every source field record the
target field, cleaning rule and an example of messy input -> cleaned output.

| Source field | Target | Cleaning rule |
| --- | --- | --- |
| `name` / `customer_name` | `name` | Trim, collapse spaces, Title Case |
| `email` / `email_address` | `email` | Trim, lower-case, format-validated; invalid -> null + issue |
| `city`, `country` | `city`, `country` | Title Case; aliases normalized (USA -> United States, UK -> United Kingdom) |
| `status` | `status` | Lower-case; known set only, otherwise `unknown` + issue |
| `amount` / `order_amount` | `amount` + `currency` | Parses `$1,200.50`, `1200 USD`, euro/pound/rupee symbols; > 1,000,000 flagged as outlier |
| `order_date` / `date` | `orderDate` | Normalized to `yyyy-MM-dd`; invalid -> null + issue |

Required CSV columns: `id`, `name`, `email`. Optional: `phone`, `city`,
`country`, `status`, `amount`, `order_date`. Headers match case-insensitively
and common aliases are accepted. JSON must be an array of objects (or an
object wrapping one under `records`/`data`/`customers`/`orders`).

Records with neither a name nor a valid email are rejected and listed with
their rejection reason in the pipeline run log. Everything else is kept,
cleaned, and annotated with per-record issues - nothing is silently dropped.

## 3. First ingestion and quality review

1. Ingest a production-shaped extract via CSV upload, JSON upload or the
   REST pull connector.
2. Review `GET /api/quality` and the run stages/logs with the data owner:
   counts in/out/rejected, duplicates removed, completeness, quality score.
3. Walk the per-record issues together; agree any new mapping rules
   (for example the client's date convention or currency format).
4. Re-run until the quality threshold is met. Re-runs are idempotent
   because deduplication uses the agreed identity key.

## 4. Assistant and evals

- The assistant answers only from the client's onboarding/runbook/FAQ
  documentation plus dataset summary facts, with citations on every answer.
  Personal data is never sent to the model.
- Before go-live, run `GET /api/evals`: golden questions with expected
  keywords plus data-quality assertions (no duplicate emails, normalized
  dates, completeness, run logs present). Minimum passing score: 90.

## 5. Go-live

Follow the go-live checklist in `docs/DEPLOYMENT_RUNBOOK.md`: mapping signed
off, quality threshold met, secrets in the vault, staging smoke tests and
evals green, rollback rehearsed, support rota confirmed, client sign-off
recorded.

## 6. Support and handover

- SLA: P1 first response 1 hour, P2 4 business hours, P3 one business day.
- Handover pack: this guide, the runbook, the signed data mapping, connector
  credentials location, and a walkthrough of the runs/quality/metrics pages.
- Known limitations are listed in the runbook (in-memory store, demo auth,
  simulated REST pull, TF-IDF retrieval) with the production upgrade path
  for each.
