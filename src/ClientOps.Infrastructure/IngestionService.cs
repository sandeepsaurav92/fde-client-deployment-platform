using System.Diagnostics;
using ClientOps.Core;
using Microsoft.Extensions.Logging;

namespace ClientOps.Infrastructure;

/// <summary>
/// The ingestion pipeline: parse -> validate -> clean -> deduplicate -> score.
/// Every execution is recorded as a PipelineRun with stage timings and log
/// lines so the client can see exactly what happened to their data.
/// </summary>
public class IngestionService(InMemoryStore store, ILogger<IngestionService> logger)
{
    public (Dataset Dataset, PipelineRun Run) Ingest(
        string name, string connector, IReadOnlyList<Dictionary<string, string?>> rawRecords)
    {
        var total = Stopwatch.StartNew();
        var run = new PipelineRun
        {
            DatasetName = name,
            Connector = connector,
            RecordsIn = rawRecords.Count,
        };
        var logs = run.Logs;
        logs.Add($"[{DateTime.UtcNow:HH:mm:ss}] Ingestion started via connector '{connector}' for dataset '{name}'.");
        logger.LogInformation("Ingestion started Connector={Connector} Dataset={Dataset} RecordsIn={RecordsIn}",
            connector, name, rawRecords.Count);

        // Stage 1: parse (payload already materialized by the connector/parser).
        run.Stages.Add(Stage("parse", total, $"{rawRecords.Count} raw records parsed."));

        // Stage 2+3: validate and clean each record.
        var cleanTimer = Stopwatch.StartNew();
        var cleaned = new List<ClientRecord>();
        var rejected = 0;
        for (var i = 0; i < rawRecords.Count; i++)
        {
            var result = RecordCleaner.Clean(rawRecords[i], i, connector);
            if (result.Rejected || result.Record is null)
            {
                rejected++;
                logs.Add($"Record #{i + 1} rejected: {result.RejectReason}.");
            }
            else cleaned.Add(result.Record);
        }
        var withIssues = cleaned.Count(r => r.Issues.Count > 0);
        run.Stages.Add(new PipelineStage
        {
            Name = "validate",
            DurationMs = cleanTimer.ElapsedMilliseconds,
            Message = $"{cleaned.Count} records passed validation, {rejected} rejected.",
        });
        run.Stages.Add(new PipelineStage
        {
            Name = "clean",
            DurationMs = cleanTimer.ElapsedMilliseconds,
            Message = $"{withIssues} records had issues fixed or flagged (casing, currency, dates, emails).",
        });
        logs.Add($"Validation complete: {cleaned.Count} kept, {rejected} rejected, {withIssues} with issues.");

        // Stage 4: deduplicate by normalized email (fallback: record id).
        var dedupeTimer = Stopwatch.StartNew();
        var (kept, duplicatesRemoved) = RecordCleaner.Deduplicate(cleaned);
        run.Stages.Add(new PipelineStage
        {
            Name = "deduplicate",
            DurationMs = dedupeTimer.ElapsedMilliseconds,
            Message = $"{duplicatesRemoved} duplicate records removed by email/id identity key.",
        });
        logs.Add($"Deduplication removed {duplicatesRemoved} duplicate records.");

        // Stage 5: quality scoring.
        var scoreTimer = Stopwatch.StartNew();
        var quality = QualityScorer.Score(rawRecords.Count, rejected, duplicatesRemoved, kept);
        run.Stages.Add(new PipelineStage
        {
            Name = "quality-score",
            DurationMs = scoreTimer.ElapsedMilliseconds,
            Message = $"Quality score {quality.Score}/100, completeness {quality.Completeness}%.",
        });
        logs.Add($"Quality score {quality.Score}/100 (completeness {quality.Completeness}%, " +
                 $"duplicate rate {quality.DuplicateRate}%, invalid rate {quality.InvalidRate}%).");

        var dataset = new Dataset
        {
            Name = name,
            Source = connector,
            RecordsIn = rawRecords.Count,
            RecordsCleaned = kept.Count,
            RecordsRejected = rejected,
            DuplicatesRemoved = duplicatesRemoved,
            QualityScore = quality.Score,
            Completeness = quality.Completeness,
            DuplicateRate = quality.DuplicateRate,
            InvalidRate = quality.InvalidRate,
            Records = kept,
        };

        total.Stop();
        run.DatasetId = dataset.Id;
        run.RecordsOut = kept.Count;
        run.RecordsRejected = rejected;
        run.DuplicatesRemoved = duplicatesRemoved;
        run.QualityScore = quality.Score;
        run.DurationMs = total.ElapsedMilliseconds;
        logs.Add($"[{DateTime.UtcNow:HH:mm:ss}] Ingestion completed in {run.DurationMs} ms: " +
                 $"{kept.Count} records ready in dataset '{name}'.");

        store.Add(dataset, run);
        logger.LogInformation(
            "Ingestion completed Dataset={Dataset} RecordsOut={RecordsOut} Rejected={Rejected} " +
            "Duplicates={Duplicates} QualityScore={QualityScore} DurationMs={DurationMs}",
            name, kept.Count, rejected, duplicatesRemoved, quality.Score, run.DurationMs);
        return (dataset, run);
    }

    public (Dataset Dataset, PipelineRun Run) IngestSample() =>
        Ingest("Sample Messy Client Dataset", "sample-dataset", SampleData.Generate());

    public (Dataset Dataset, PipelineRun Run) IngestRestPull() =>
        Ingest("CRM REST API Pull (simulated)", "rest-api-pull", SampleData.Generate());

    private static PipelineStage Stage(string name, Stopwatch timer, string message) => new()
    {
        Name = name,
        DurationMs = timer.ElapsedMilliseconds,
        Message = message,
    };
}
