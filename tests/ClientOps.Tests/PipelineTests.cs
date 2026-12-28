using ClientOps.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClientOps.Tests;

public class PipelineTests
{
    private static (InMemoryStore Store, IngestionService Ingestion) Setup()
    {
        var store = new InMemoryStore();
        return (store, new IngestionService(store, NullLogger<IngestionService>.Instance));
    }

    [Fact]
    public void SampleDataset_IsMessyAndPipelineCleansIt()
    {
        var (store, ingestion) = Setup();
        var (dataset, run) = ingestion.IngestSample();

        Assert.True(dataset.RecordsIn >= 55, $"expected ~60 messy records, got {dataset.RecordsIn}");
        Assert.True(dataset.DuplicatesRemoved >= 8);
        Assert.True(dataset.RecordsRejected >= 2);
        Assert.True(dataset.RecordsCleaned < dataset.RecordsIn);
        Assert.InRange(dataset.QualityScore, 1, 100);
        Assert.Equal(dataset.RecordsCleaned, run.RecordsOut);
        Assert.True(run.Stages.Count >= 5);
        Assert.NotEmpty(run.Logs);
        Assert.Single(store.Datasets);

        // No duplicate emails survive deduplication.
        var emails = dataset.Records.Where(r => r.Email is not null).Select(r => r.Email!).ToList();
        Assert.Equal(emails.Count, emails.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        // Issues are surfaced per record instead of hidden.
        Assert.Contains(dataset.Records, r => r.Issues.Count > 0);
    }

    [Fact]
    public async Task Assistant_AnswersFromDocsWithCitations()
    {
        var (store, ingestion) = Setup();
        ingestion.IngestSample();
        var assistant = new AssistantService(store, NullLogger<AssistantService>.Instance);

        var answer = await assistant.AskAsync("What is the rollback procedure?");
        Assert.True(answer.Grounded);
        Assert.NotEmpty(answer.Citations);
        Assert.Contains("rollback", answer.Answer, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(answer.Citations, c => c.Source.Contains("Runbook"));
    }

    [Fact]
    public async Task Assistant_UnknownTopicIsNotGrounded()
    {
        var (store, _) = Setup();
        var assistant = new AssistantService(store, NullLogger<AssistantService>.Instance);
        var answer = await assistant.AskAsync("zzqqxxyy nonexistenttopicword");
        Assert.False(answer.Grounded);
        Assert.Empty(answer.Citations);
    }

    [Fact]
    public async Task Assistant_CanCiteDatasetSummaryFacts()
    {
        var (store, ingestion) = Setup();
        var (dataset, _) = ingestion.IngestSample();
        var assistant = new AssistantService(store, NullLogger<AssistantService>.Instance);

        var answer = await assistant.AskAsync(
            "What is the quality score and completeness of the sample messy client dataset?");
        Assert.True(answer.Grounded);
        Assert.Contains(dataset.QualityScore.ToString(), answer.Answer + string.Join(" ",
            answer.Citations.Select(c => c.Snippet)));
    }

    [Fact]
    public async Task Evals_PassOnSeededSampleData()
    {
        var (store, ingestion) = Setup();
        ingestion.IngestSample();
        var assistant = new AssistantService(store, NullLogger<AssistantService>.Instance);
        var evals = new EvalService(assistant, store);

        var report = await evals.RunAsync();
        Assert.True(report.Total >= 12);
        Assert.True(report.Score >= 90,
            "Failing checks: " + string.Join("; ",
                report.Checks.Where(c => !c.Passed).Select(c => $"{c.Name}: {c.Detail}")));
    }

    [Fact]
    public void Connectors_ListAllFourWithLastRunAfterIngestion()
    {
        var (store, ingestion) = Setup();
        ingestion.IngestSample();
        var connectors = store.Connectors();
        Assert.Equal(4, connectors.Count);
        Assert.Contains(connectors, c => c.Id == "csv-upload");
        Assert.Contains(connectors, c => c.Id == "rest-api-pull" && c.Status == "simulated");
        Assert.NotNull(connectors.Single(c => c.Id == "sample-dataset").LastRun);
    }
}
