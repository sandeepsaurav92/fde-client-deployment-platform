using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ClientOps.Core;
using Microsoft.Extensions.Logging;

namespace ClientOps.Infrastructure;

/// <summary>
/// Grounded assistant over the client documentation plus live dataset
/// summary facts. Retrieval is local TF-IDF (zero keys). When Azure OpenAI
/// is configured via environment it rephrases the retrieved context only;
/// the grounding rule and citations are identical either way.
/// </summary>
public class AssistantService(
    InMemoryStore store,
    ILogger<AssistantService> logger,
    string? azureEndpoint = null,
    string? azureApiKey = null,
    string? azureChatDeployment = null)
{
    public bool AzureConfigured =>
        !string.IsNullOrWhiteSpace(azureEndpoint) && !string.IsNullOrWhiteSpace(azureApiKey);

    public async Task<AssistantAnswer> AskAsync(string question, CancellationToken ct = default)
    {
        var chunks = new List<KnowledgeChunk>(KnowledgeBase.Chunks);
        chunks.AddRange(DatasetFacts());
        var hits = new TfIdfIndex(chunks).Search(question, topK: 4);
        var citations = hits.Select(h => new Citation(
            h.Chunk.Source,
            h.Chunk.Text.Length > 260 ? h.Chunk.Text[..260] + "..." : h.Chunk.Text,
            Math.Round(h.Score, 3))).ToList();

        if (hits.Count == 0)
        {
            return new AssistantAnswer(
                "I could not find that in the client documentation or dataset summaries. " +
                "Try asking about onboarding, data quality, the deployment runbook or support SLA.",
                citations, Grounded: false);
        }

        string answer;
        if (AzureConfigured)
        {
            answer = await AskAzureAsync(question, hits.Select(h => h.Chunk).ToList(), ct)
                     ?? ExtractiveAnswer(hits);
        }
        else
        {
            answer = ExtractiveAnswer(hits);
        }
        logger.LogInformation("Assistant answered Question={Question} Citations={Citations} Azure={Azure}",
            question, citations.Count, AzureConfigured);
        return new AssistantAnswer(answer, citations, Grounded: true);
    }

    /// <summary>Extractive fallback: answer is composed only from retrieved text.</summary>
    internal static string ExtractiveAnswer(
        IReadOnlyList<(KnowledgeChunk Chunk, double Score)> hits)
    {
        var top = hits[0].Chunk;
        var builder = new StringBuilder();
        builder.Append("Based on the ").Append(top.Source).Append(": ").Append(top.Text);
        if (hits.Count > 1 && hits[1].Score >= hits[0].Score * 0.6)
            builder.Append(' ').Append(hits[1].Chunk.Text);
        return builder.ToString();
    }

    private IEnumerable<KnowledgeChunk> DatasetFacts()
    {
        foreach (var dataset in store.Datasets.Take(5))
        {
            yield return new KnowledgeChunk(
                $"Dataset Summary: {dataset.Name}",
                $"Dataset '{dataset.Name}' from connector {dataset.Source} contains " +
                $"{dataset.RecordsCleaned} cleaned records out of {dataset.RecordsIn} ingested, " +
                $"with {dataset.RecordsRejected} rejected and {dataset.DuplicatesRemoved} duplicates removed. " +
                $"Its quality score is {dataset.QualityScore} out of 100 and completeness is " +
                $"{dataset.Completeness} percent. Duplicate rate {dataset.DuplicateRate} percent, " +
                $"invalid rate {dataset.InvalidRate} percent.");
        }
    }

    private async Task<string?> AskAzureAsync(
        string question, IReadOnlyList<KnowledgeChunk> context, CancellationToken ct)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(25) };
            var deployment = string.IsNullOrWhiteSpace(azureChatDeployment) ? "gpt-4o-mini" : azureChatDeployment;
            var url = $"{azureEndpoint!.TrimEnd('/')}/openai/deployments/{deployment}" +
                      "/chat/completions?api-version=2024-02-01";
            var contextText = string.Join("\n\n", context.Select(c => $"[{c.Source}] {c.Text}"));
            var payload = JsonSerializer.Serialize(new
            {
                messages = new[]
                {
                    new
                    {
                        role = "system",
                        content = "You are the client deployment assistant. Answer ONLY from the " +
                                  "provided context. If the context does not cover the question, say so. " +
                                  "Be concise and mention the source document names.",
                    },
                    new { role = "user", content = $"Context:\n{contextText}\n\nQuestion: {question}" },
                },
                temperature = 0.1,
            });
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            };
            request.Headers.Add("api-key", azureApiKey);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Azure OpenAI returned {Status}; using extractive fallback.",
                    (int)response.StatusCode);
                return null;
            }
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return document.RootElement
                .GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Azure OpenAI call failed; using extractive fallback.");
            return null;
        }
    }
}
