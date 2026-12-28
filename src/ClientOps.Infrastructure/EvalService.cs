using System.Text.RegularExpressions;
using ClientOps.Core;

namespace ClientOps.Infrastructure;

/// <summary>
/// Built-in evaluation suite an FDE runs before go-live: golden questions
/// against the assistant (expected keywords + citations) and data-quality
/// assertions against the ingested datasets. Deterministic and offline.
/// </summary>
public partial class EvalService(AssistantService assistant, InMemoryStore store)
{
    internal static readonly (string Question, string[] ExpectedKeywords)[] GoldenQuestions =
    {
        ("What is the rollback procedure if a deployment goes wrong?",
            new[] { "rollback", "previous" }),
        ("What quality score threshold is required before go-live?",
            new[] { "85", "quality" }),
        ("How fast is the priority 1 support SLA first response?",
            new[] { "1 hour", "sla" }),
        ("Which CSV columns are required for customer ingestion?",
            new[] { "email", "name" }),
        ("How does deduplication decide two records are the same customer?",
            new[] { "email", "deduplication" }),
        ("What does the go-live checklist cover?",
            new[] { "checklist", "sign-off" }),
        ("How are currency amounts and dates cleaned during ingestion?",
            new[] { "currency", "yyyy-mm-dd" }),
        ("What should I do when a pipeline run fails?",
            new[] { "run", "re-run" }),
    };

    public async Task<EvalReport> RunAsync(CancellationToken ct = default)
    {
        var checks = new List<EvalCheck>();

        foreach (var (question, keywords) in GoldenQuestions)
        {
            var result = await assistant.AskAsync(question, ct);
            var haystack = result.Answer + " " +
                           string.Join(" ", result.Citations.Select(c => c.Source + " " + c.Snippet));
            var missing = keywords
                .Where(k => !haystack.Contains(k, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var passed = missing.Count == 0 && result.Citations.Count > 0 && result.Grounded;
            checks.Add(new EvalCheck(
                $"Golden question: {question}", "assistant", passed,
                passed
                    ? $"Answer grounded with {result.Citations.Count} citation(s); keywords present."
                    : $"Missing keywords: {string.Join(", ", missing)}; citations: {result.Citations.Count}."));
        }

        checks.AddRange(DataQualityChecks());

        var passedCount = checks.Count(c => c.Passed);
        var score = checks.Count == 0 ? 0 : Math.Round(100.0 * passedCount / checks.Count, 1);
        return new EvalReport(score, passedCount, checks.Count, DateTime.UtcNow, checks);
    }

    private List<EvalCheck> DataQualityChecks()
    {
        var checks = new List<EvalCheck>();
        var datasets = store.Datasets;
        checks.Add(new EvalCheck("At least one dataset ingested", "data-quality",
            datasets.Count > 0, $"{datasets.Count} dataset(s) present."));
        if (datasets.Count == 0) return checks;

        var latest = datasets[0];
        checks.Add(new EvalCheck("Quality score within 0-100", "data-quality",
            latest.QualityScore is >= 0 and <= 100,
            $"Latest dataset '{latest.Name}' quality score {latest.QualityScore}."));
        checks.Add(new EvalCheck("Cleaning reduced the messy input", "data-quality",
            latest.RecordsCleaned < latest.RecordsIn || latest.RecordsIn == 0,
            $"{latest.RecordsIn} in, {latest.RecordsCleaned} cleaned, " +
            $"{latest.DuplicatesRemoved} duplicates, {latest.RecordsRejected} rejected."));
        checks.Add(new EvalCheck("Completeness above 50 percent", "data-quality",
            latest.Completeness > 50, $"Completeness {latest.Completeness}%."));

        var emails = latest.Records.Where(r => r.Email is not null).Select(r => r.Email!).ToList();
        checks.Add(new EvalCheck("No duplicate emails after deduplication", "data-quality",
            emails.Count == emails.Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            $"{emails.Count} records with email, all unique after dedupe."));
        checks.Add(new EvalCheck("All cleaned emails are valid and lower-case", "data-quality",
            emails.All(e => e == e.ToLowerInvariant() && EmailRegex().IsMatch(e)),
            "Email normalization holds for every cleaned record."));
        checks.Add(new EvalCheck("All cleaned dates normalized to yyyy-MM-dd", "data-quality",
            latest.Records.All(r => r.OrderDate is null || DateRegex().IsMatch(r.OrderDate)),
            "Date normalization holds for every cleaned record."));
        checks.Add(new EvalCheck("Every pipeline run has stage logs", "observability",
            store.Runs.All(r => r.Stages.Count >= 4 && r.Logs.Count > 0),
            $"{store.Runs.Count} run(s) recorded with stages and logs."));
        return checks;
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"^\d{4}-\d{2}-\d{2}$")]
    private static partial Regex DateRegex();
}
