using ClientOps.Core;

namespace ClientOps.Infrastructure;

/// <summary>
/// In-memory store for datasets, pipeline runs and request metrics.
/// Deliberately behind a small surface so a real deployment can swap in
/// PostgreSQL/Azure SQL without touching controllers or services.
/// </summary>
public class InMemoryStore
{
    private readonly object _lock = new();
    private readonly List<Dataset> _datasets = new();
    private readonly List<PipelineRun> _runs = new();
    private long _requests;
    private long _errors;
    private long _totalLatencyMs;

    public DateTime StartedAt { get; } = DateTime.UtcNow;

    public void Add(Dataset dataset, PipelineRun run)
    {
        lock (_lock)
        {
            _datasets.Add(dataset);
            _runs.Add(run);
        }
    }

    public IReadOnlyList<Dataset> Datasets
    {
        get { lock (_lock) return _datasets.OrderByDescending(d => d.CreatedAt).ToList(); }
    }

    public Dataset? GetDataset(Guid id)
    {
        lock (_lock) return _datasets.FirstOrDefault(d => d.Id == id);
    }

    public IReadOnlyList<PipelineRun> Runs
    {
        get { lock (_lock) return _runs.OrderByDescending(r => r.StartedAt).ToList(); }
    }

    public DateTime? LastRunFor(string connectorId)
    {
        lock (_lock)
            return _runs.Where(r => r.Connector == connectorId)
                        .Select(r => (DateTime?)r.StartedAt)
                        .Max();
    }

    public void RecordRequest(long latencyMs, bool isError)
    {
        Interlocked.Increment(ref _requests);
        Interlocked.Add(ref _totalLatencyMs, latencyMs);
        if (isError) Interlocked.Increment(ref _errors);
    }

    public (long Requests, long Errors, double AvgLatencyMs) RequestMetrics()
    {
        var requests = Interlocked.Read(ref _requests);
        var errors = Interlocked.Read(ref _errors);
        var avg = requests == 0 ? 0 : (double)Interlocked.Read(ref _totalLatencyMs) / requests;
        return (requests, errors, Math.Round(avg, 1));
    }

    /// <summary>Connector catalogue shown on the integrations page.</summary>
    public IReadOnlyList<ConnectorInfo> Connectors() => new List<ConnectorInfo>
    {
        new()
        {
            Id = "csv-upload", Name = "CSV Upload", Type = "file",
            Description = "Upload a customer/order CSV export from the client system.",
            Status = "ready", LastRun = LastRunFor("csv-upload"),
        },
        new()
        {
            Id = "json-upload", Name = "JSON Upload", Type = "file",
            Description = "Upload or POST a JSON array of customer/order records.",
            Status = "ready", LastRun = LastRunFor("json-upload"),
        },
        new()
        {
            Id = "rest-api-pull", Name = "REST API Pull (simulated)", Type = "api",
            Description = "Simulated pull from the client CRM REST API with the same messy payload shape.",
            Status = "simulated", LastRun = LastRunFor("rest-api-pull"),
        },
        new()
        {
            Id = "sample-dataset", Name = "Sample Messy Dataset", Type = "sample",
            Description = "Built-in messy client dataset: duplicates, missing emails, bad dates, mixed currencies and outliers.",
            Status = "ready", LastRun = LastRunFor("sample-dataset"),
        },
    };
}
