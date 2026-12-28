using ClientOps.Core;

namespace ClientOps.Infrastructure;

/// <summary>
/// Embedded client documentation the assistant answers from. In a real
/// deployment these chunks come from the client's onboarding pack, runbook
/// and FAQ; here they are seeded in code so the demo needs no files or keys.
/// </summary>
public static class KnowledgeBase
{
    public static IReadOnlyList<KnowledgeChunk> Chunks { get; } = new List<KnowledgeChunk>
    {
        new("Client Onboarding Guide",
            "Onboarding starts with a discovery workshop to map the client's source systems, " +
            "data owners and success criteria. The forward deployed engineer then agrees a data " +
            "mapping document that lists every source field, its target field, cleaning rules and " +
            "the identity key used for deduplication. Deduplication uses the normalized email " +
            "address as the identity key; when email is missing the source record id is used."),
        new("Client Onboarding Guide",
            "Required CSV columns for customer ingestion are id, name and email. Optional columns " +
            "are phone, city, country, status, amount and order_date. Column headers are matched " +
            "case-insensitively and common aliases such as customer_name, email_address and " +
            "order_amount are accepted. JSON uploads must be an array of objects with the same fields."),
        new("Data Quality Playbook",
            "Every ingestion run produces a quality score from 0 to 100 based on completeness, " +
            "duplicate rate, invalid rate and per-record issues. The go-live quality threshold is " +
            "a quality score of at least 85 with an invalid rate below 2 percent. Runs below the " +
            "threshold are reviewed with the client data owner before the dataset is promoted."),
        new("Data Quality Playbook",
            "Cleaning rules normalize name and city casing, trim whitespace, lower-case emails, " +
            "parse currency amounts such as $1,200.50, 1200 USD or the rupee symbol into a numeric " +
            "amount plus ISO currency code, and normalize dates to yyyy-MM-dd. Amounts above " +
            "1,000,000 are flagged as outliers for manual review instead of being dropped."),
        new("Deployment Runbook",
            "The go-live checklist covers: data mapping signed off, quality score at or above 85, " +
            "connector credentials stored in the secret vault, smoke tests passing in staging, " +
            "rollback plan rehearsed, support rota confirmed and the client sign-off recorded. " +
            "Deployments run in a low-traffic window agreed with the client."),
        new("Deployment Runbook",
            "Rollback procedure: stop the ingestion schedule, redeploy the previous container image " +
            "tag, restore the last known-good dataset snapshot, replay pipeline runs from the run " +
            "log, and notify the client channel with the rollback reason and next steps. Rollback " +
            "must complete within 30 minutes of the decision."),
        new("Deployment Runbook",
            "The API runs as a container on port 8080 and exposes a health endpoint at /health. " +
            "Configuration such as the JWT signing key and Azure OpenAI endpoint is supplied via " +
            "environment variables, never committed to source control. Structured logs go to the " +
            "console so the platform log collector can index them."),
        new("Support FAQ",
            "Support SLA: priority 1 incidents (ingestion down or data loss risk) get a first " +
            "response within 1 hour, priority 2 within 4 business hours, and priority 3 questions " +
            "within one business day. Escalation goes from the on-call engineer to the deployment " +
            "lead, then to the client success manager."),
        new("Support FAQ",
            "If a pipeline run fails, check the runs page for the failed stage and log lines, fix " +
            "the source data or connector credentials, then re-run ingestion; re-runs are idempotent " +
            "because deduplication by email prevents double-counting customers. Rejected records " +
            "are listed with their rejection reason in the run log."),
        new("Support FAQ",
            "Authentication uses JWT bearer tokens issued by POST /api/auth/login. Tokens expire " +
            "after 8 hours. The demo account is demo@fde.io with the Forward Deployed Engineer " +
            "role; production deployments replace the demo user store with the client identity provider."),
        new("Security and Compliance",
            "Client data stays inside the client's cloud subscription. Secrets live in the vault, " +
            "access is least-privilege, and every pipeline run is audit-logged with counts in, out " +
            "and rejected. Personal data such as emails and phone numbers is never sent to the " +
            "assistant model; the assistant only receives documentation chunks and dataset aggregates."),
        new("Assistant Guide",
            "The assistant answers only from retrieved client documentation and dataset summary " +
            "facts, and cites its sources for every answer. If the documentation does not cover a " +
            "question, the assistant says so instead of guessing. With Azure OpenAI configured the " +
            "model rephrases the retrieved context; without keys a local TF-IDF retriever and " +
            "extractive answers keep the assistant fully functional offline."),
    };
}
