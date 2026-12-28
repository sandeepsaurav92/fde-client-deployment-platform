using ClientOps.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientOps.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/datasets")]
public class DatasetsController(InMemoryStore store) : ControllerBase
{
    [HttpGet]
    public IActionResult List() => Ok(store.Datasets.Select(Dtos.DatasetSummary));

    [HttpGet("{id:guid}")]
    public IActionResult Get(Guid id)
    {
        var dataset = store.GetDataset(id);
        if (dataset is null)
            return NotFound(new { message = $"Dataset {id} was not found." });
        return Ok(new
        {
            id = dataset.Id,
            name = dataset.Name,
            source = dataset.Source,
            status = dataset.Status,
            createdAt = dataset.CreatedAt,
            recordsIn = dataset.RecordsIn,
            recordsCleaned = dataset.RecordsCleaned,
            recordsRejected = dataset.RecordsRejected,
            duplicatesRemoved = dataset.DuplicatesRemoved,
            quality = new
            {
                qualityScore = dataset.QualityScore,
                completeness = dataset.Completeness,
                duplicateRate = dataset.DuplicateRate,
                invalidRate = dataset.InvalidRate,
                recordsWithIssues = dataset.Records.Count(r => r.Issues.Count > 0),
            },
            // Flat copies for simple dashboard bindings.
            qualityScore = dataset.QualityScore,
            completeness = dataset.Completeness,
            duplicateRate = dataset.DuplicateRate,
            invalidRate = dataset.InvalidRate,
        });
    }

    [HttpGet("{id:guid}/records")]
    public IActionResult Records(Guid id, [FromQuery] int take = 50)
    {
        var dataset = store.GetDataset(id);
        if (dataset is null)
            return NotFound(new { message = $"Dataset {id} was not found." });
        var count = Math.Clamp(take, 1, 500);
        var records = dataset.Records.Take(count).Select(r => new
        {
            id = r.Id,
            name = r.Name,
            email = r.Email,
            phone = r.Phone,
            city = r.City,
            country = r.Country,
            status = r.Status,
            amount = r.Amount,
            currency = r.Currency,
            orderDate = r.OrderDate,
            source = r.Source,
            issues = r.Issues,
        });
        return Ok(new
        {
            datasetId = dataset.Id,
            total = dataset.Records.Count,
            count = Math.Min(count, dataset.Records.Count),
            records,
        });
    }
}
