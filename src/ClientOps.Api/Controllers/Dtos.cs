using ClientOps.Core;

namespace ClientOps.Api.Controllers;

/// <summary>Response shaping shared by controllers (camelCase via default JSON options).</summary>
public static class Dtos
{
    public static object DatasetSummary(Dataset d) => new
    {
        id = d.Id,
        name = d.Name,
        source = d.Source,
        status = d.Status,
        createdAt = d.CreatedAt,
        recordsIn = d.RecordsIn,
        recordsCleaned = d.RecordsCleaned,
        recordsRejected = d.RecordsRejected,
        duplicatesRemoved = d.DuplicatesRemoved,
        qualityScore = d.QualityScore,
        completeness = d.Completeness,
        duplicateRate = d.DuplicateRate,
        invalidRate = d.InvalidRate,
    };

    public static object RunSummary(PipelineRun r) => new
    {
        id = r.Id,
        datasetId = r.DatasetId,
        datasetName = r.DatasetName,
        connector = r.Connector,
        status = r.Status,
        startedAt = r.StartedAt,
        durationMs = r.DurationMs,
        recordsIn = r.RecordsIn,
        recordsOut = r.RecordsOut,
        recordsRejected = r.RecordsRejected,
        duplicatesRemoved = r.DuplicatesRemoved,
        qualityScore = r.QualityScore,
        stages = r.Stages.Select(s => new
        {
            name = s.Name,
            status = s.Status,
            durationMs = s.DurationMs,
            message = s.Message,
        }),
        logs = r.Logs,
    };

    public static object IngestResult(Dataset dataset, PipelineRun run) => new
    {
        dataset = DatasetSummary(dataset),
        run = RunSummary(run),
    };
}
