using ClientOps.Core;
using ClientOps.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientOps.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public class IngestController(IngestionService ingestion, InMemoryStore store) : ControllerBase
{
    [HttpGet("connectors")]
    public IActionResult Connectors() => Ok(store.Connectors().Select(c => new
    {
        id = c.Id,
        name = c.Name,
        type = c.Type,
        description = c.Description,
        status = c.Status,
        lastRun = c.LastRun,
    }));

    /// <summary>Seeds the built-in messy client dataset through the full pipeline.</summary>
    [HttpPost("ingest/sample")]
    public IActionResult IngestSample()
    {
        var (dataset, run) = ingestion.IngestSample();
        return Ok(Dtos.IngestResult(dataset, run));
    }

    /// <summary>Simulated pull from the client CRM REST API.</summary>
    [HttpPost("ingest/rest-pull")]
    public IActionResult IngestRestPull()
    {
        var (dataset, run) = ingestion.IngestRestPull();
        return Ok(Dtos.IngestResult(dataset, run));
    }

    /// <summary>Multipart CSV upload (form field "file", optional "name").</summary>
    [HttpPost("ingest/csv")]
    public async Task<IActionResult> IngestCsv()
    {
        string content;
        string? name = Request.Query["name"];
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync();
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null)
                return BadRequest(new { message = "Upload a CSV file in the 'file' form field." });
            name ??= form["name"].FirstOrDefault() ?? Path.GetFileNameWithoutExtension(file.FileName);
            using var reader = new StreamReader(file.OpenReadStream());
            content = await reader.ReadToEndAsync();
        }
        else
        {
            using var reader = new StreamReader(Request.Body);
            content = await reader.ReadToEndAsync();
        }
        if (string.IsNullOrWhiteSpace(content))
            return BadRequest(new { message = "CSV payload is empty." });

        var records = RecordParsers.ParseCsv(content);
        if (records.Count == 0)
            return BadRequest(new { message = "No data rows found. Expected a header row plus records." });
        var (dataset, run) = ingestion.Ingest(
            string.IsNullOrWhiteSpace(name) ? "CSV Upload" : name, "csv-upload", records);
        return Ok(Dtos.IngestResult(dataset, run));
    }

    /// <summary>JSON upload: multipart file, or a raw JSON array/object body.</summary>
    [HttpPost("ingest/json")]
    public async Task<IActionResult> IngestJson()
    {
        string content;
        string? name = Request.Query["name"];
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync();
            var file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
            if (file is null)
                return BadRequest(new { message = "Upload a JSON file in the 'file' form field." });
            name ??= form["name"].FirstOrDefault() ?? Path.GetFileNameWithoutExtension(file.FileName);
            using var reader = new StreamReader(file.OpenReadStream());
            content = await reader.ReadToEndAsync();
        }
        else
        {
            using var reader = new StreamReader(Request.Body);
            content = await reader.ReadToEndAsync();
        }
        if (string.IsNullOrWhiteSpace(content))
            return BadRequest(new { message = "JSON payload is empty." });

        // FormatException from the parser becomes 400 { message } via middleware.
        var records = RecordParsers.ParseJson(content);
        if (records.Count == 0)
            return BadRequest(new { message = "No records found in the JSON payload." });
        var (dataset, run) = ingestion.Ingest(
            string.IsNullOrWhiteSpace(name) ? "JSON Upload" : name, "json-upload", records);
        return Ok(Dtos.IngestResult(dataset, run));
    }
}
