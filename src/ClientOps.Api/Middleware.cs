using System.Diagnostics;
using ClientOps.Infrastructure;

namespace ClientOps.Api;

/// <summary>Counts requests, errors and latency for GET /api/metrics; logs each request.</summary>
public class RequestMetricsMiddleware(RequestDelegate next, InMemoryStore store, ILogger<RequestMetricsMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var timer = Stopwatch.StartNew();
        var isError = false;
        try
        {
            await next(context);
            isError = context.Response.StatusCode >= 500;
        }
        catch
        {
            isError = true;
            throw;
        }
        finally
        {
            timer.Stop();
            store.RecordRequest(timer.ElapsedMilliseconds, isError);
            logger.LogInformation("HTTP {Method} {Path} -> {StatusCode} in {ElapsedMs} ms",
                context.Request.Method, context.Request.Path,
                context.Response.StatusCode, timer.ElapsedMilliseconds);
        }
    }
}

/// <summary>Global exception handler: every failure is JSON { message }.</summary>
public class ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (FormatException ex)
        {
            // Bad client payload (invalid CSV/JSON): 400 with a clear message.
            logger.LogWarning(ex, "Bad request payload on {Path}", context.Request.Path);
            await WriteJson(context, StatusCodes.Status400BadRequest, ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled exception on {Path}", context.Request.Path);
            await WriteJson(context, StatusCodes.Status500InternalServerError,
                "An unexpected error occurred. Check the pipeline run logs or contact support.");
        }
    }

    private static async Task WriteJson(HttpContext context, int status, string message)
    {
        if (context.Response.HasStarted) return;
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { message });
    }
}
