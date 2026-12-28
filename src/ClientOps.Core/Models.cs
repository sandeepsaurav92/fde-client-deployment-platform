namespace ClientOps.Core;

/// <summary>One cleaned customer/order record after the ingestion pipeline.</summary>
public class ClientRecord
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string Status { get; set; } = "unknown";
    public decimal? Amount { get; set; }
    public string Currency { get; set; } = "USD";
    /// <summary>Normalized to yyyy-MM-dd, or null when unparseable/missing.</summary>
    public string? OrderDate { get; set; }
    public string Source { get; set; } = "";
    /// <summary>Data-quality issues found (and where possible fixed) on this record.</summary>
    public List<string> Issues { get; set; } = new();
}

/// <summary>A dataset produced by one ingestion run, with quality summary.</summary>
public class Dataset
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Source { get; set; } = "";
    public string Status { get; set; } = "ready";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public int RecordsIn { get; set; }
    public int RecordsCleaned { get; set; }
    public int RecordsRejected { get; set; }
    public int DuplicatesRemoved { get; set; }
    /// <summary>0-100 composite score (completeness, duplicates, invalid, issues).</summary>
    public double QualityScore { get; set; }
    /// <summary>Percentage of core fields populated across cleaned records.</summary>
    public double Completeness { get; set; }
    public double DuplicateRate { get; set; }
    public double InvalidRate { get; set; }
    public List<ClientRecord> Records { get; set; } = new();
}

public class PipelineStage
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "completed";
    public long DurationMs { get; set; }
    public string Message { get; set; } = "";
}

/// <summary>Observability record for one ingestion pipeline execution.</summary>
public class PipelineRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? DatasetId { get; set; }
    public string DatasetName { get; set; } = "";
    public string Connector { get; set; } = "";
    public string Status { get; set; } = "completed";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public long DurationMs { get; set; }
    public int RecordsIn { get; set; }
    public int RecordsOut { get; set; }
    public int RecordsRejected { get; set; }
    public int DuplicatesRemoved { get; set; }
    public double QualityScore { get; set; }
    public List<PipelineStage> Stages { get; set; } = new();
    public List<string> Logs { get; set; } = new();
}

public class ConnectorInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Description { get; set; } = "";
    public string Status { get; set; } = "ready";
    public DateTime? LastRun { get; set; }
}

/// <summary>One chunk of client documentation the assistant can cite.</summary>
public record KnowledgeChunk(string Source, string Text);

public record Citation(string Source, string Snippet, double Score);

public record AssistantAnswer(string Answer, List<Citation> Citations, bool Grounded);

public record EvalCheck(string Name, string Category, bool Passed, string Detail);

public record EvalReport(
    double Score, int Passed, int Total, DateTime RanAt, List<EvalCheck> Checks);
