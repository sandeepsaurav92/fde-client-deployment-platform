using ClientOps.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClientOps.Api.Controllers;

public record AskRequest(string Question);

[ApiController]
[Authorize]
[Route("api")]
public class AssistantController(AssistantService assistant, EvalService evals) : ControllerBase
{
    /// <summary>Grounded RAG answer over client docs + dataset summaries, with citations.</summary>
    [HttpPost("assistant/ask")]
    public async Task<IActionResult> Ask(AskRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Question))
            return BadRequest(new { message = "Question must not be empty." });
        var result = await assistant.AskAsync(request.Question.Trim(), ct);
        return Ok(new
        {
            answer = result.Answer,
            grounded = result.Grounded,
            citations = result.Citations.Select(c => new
            {
                source = c.Source,
                snippet = c.Snippet,
                score = c.Score,
            }),
        });
    }

    /// <summary>Runs the built-in eval suite: golden questions + data-quality assertions.</summary>
    [HttpGet("evals")]
    public async Task<IActionResult> Evals(CancellationToken ct)
    {
        var report = await evals.RunAsync(ct);
        return Ok(new
        {
            score = report.Score,
            passed = report.Passed,
            total = report.Total,
            ranAt = report.RanAt,
            checks = report.Checks.Select(c => new
            {
                name = c.Name,
                category = c.Category,
                passed = c.Passed,
                detail = c.Detail,
            }),
        });
    }
}
