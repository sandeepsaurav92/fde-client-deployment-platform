using ClientOps.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientOps.Api.Controllers;

/// <summary>Observability: data-quality aggregates, pipeline runs, service metrics.</summary>
[ApiController]
[Authorize]
[Route("api")]
public class OpsController(InMemoryStore store) : ControllerBase
{
    [HttpGet("quality")]
    public IActionResult Quality()
    {
        var datasets = store.Datasets;
        var runs = store.Runs.OrderBy(r => r.StartedAt).ToList();
        var totalIn = datasets.Sum(d => d.RecordsIn);
        var totalCleaned = datasets.Sum(d => d.RecordsCleaned);
        double Weighted(Func<ClientOps.Core.Dataset, double> pick) =>
            totalIn == 0 ? 0 : Math.Round(datasets.Sum(d => pick(d) * d.RecordsIn) / totalIn, 1);

        return Ok(new
        {
            totalRecords = totalCleaned,
            totalIngested = totalIn,
            datasets = datasets.Count,
            completeness = Weighted(d => d.Completeness),
            duplicateRate = Weighted(d => d.DuplicateRate),
            invalidRate = Weighted(d => d.InvalidRate),
            averageQualityScore = Weighted(d => d.QualityScore),
            qualityScore = Weighted(d => d.QualityScore),
            trend = runs.Select(r => new
            {
                runId = r.Id,
                datasetId = r.DatasetId,
                datasetName = r.DatasetName,
                connector = r.Connector,
                ranAt = r.StartedAt,
                qualityScore = r.QualityScore,
                recordsIn = r.RecordsIn,
                recordsOut = r.RecordsOut,
            }),
        });
    }

    [HttpGet("runs")]
    public IActionResult Runs() => Ok(store.Runs.Select(Dtos.RunSummary));

    [HttpGet("metrics")]
    public IActionResult Metrics()
    {
        var (requests, errors, avgLatencyMs) = store.RequestMetrics();
        var uptime = DateTime.UtcNow - store.StartedAt;
        return Ok(new
        {
            status = "ok",
            startedAt = store.StartedAt,
            uptimeSeconds = Math.Round(uptime.TotalSeconds),
            uptime = uptime.ToString(@"d\.hh\:mm\:ss"),
            requests,
            requestsCount = requests,
            avgLatencyMs,
            averageLatencyMs = avgLatencyMs,
            datasets = store.Datasets.Count,
            recordsProcessed = store.Datasets.Sum(d => d.RecordsIn),
            recordsCleaned = store.Datasets.Sum(d => d.RecordsCleaned),
            pipelineRuns = store.Runs.Count,
            errorCount = errors,
            errors,
        });
    }
}
