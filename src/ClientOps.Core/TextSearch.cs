namespace ClientOps.Core;

/// <summary>
/// Local TF-IDF retrieval over the client knowledge base. This is the
/// zero-key fallback: the assistant answers from retrieved chunks with
/// citations even when Azure OpenAI is not configured. When Azure OpenAI
/// is configured it only rephrases the same retrieved context.
/// </summary>
public class TfIdfIndex
{
    private static readonly HashSet<string> StopWords = new()
    {
        "the", "a", "an", "and", "or", "of", "to", "in", "is", "are", "for",
        "on", "with", "how", "what", "when", "where", "who", "do", "does",
        "can", "i", "we", "you", "it", "this", "that", "be", "by", "at", "from",
    };

    private readonly IReadOnlyList<KnowledgeChunk> _chunks;
    private readonly List<Dictionary<string, double>> _vectors;
    private readonly Dictionary<string, double> _idf;

    public TfIdfIndex(IReadOnlyList<KnowledgeChunk> chunks)
    {
        _chunks = chunks;
        var tokenized = chunks.Select(c => Tokenize(c.Text)).ToList();
        var documentFrequency = new Dictionary<string, int>();
        foreach (var tokens in tokenized)
            foreach (var token in tokens.Distinct())
                documentFrequency[token] = documentFrequency.GetValueOrDefault(token) + 1;

        _idf = documentFrequency.ToDictionary(
            kv => kv.Key,
            kv => Math.Log((chunks.Count + 1.0) / (kv.Value + 1.0)) + 1.0);
        _vectors = tokenized.Select(Vectorize).ToList();
    }

    public IReadOnlyList<(KnowledgeChunk Chunk, double Score)> Search(string query, int topK = 4)
    {
        var queryVector = Vectorize(Tokenize(query));
        if (queryVector.Count == 0) return Array.Empty<(KnowledgeChunk, double)>();
        return _chunks
            .Select((chunk, i) => (Chunk: chunk, Score: Cosine(queryVector, _vectors[i])))
            .Where(hit => hit.Score > 0)
            .OrderByDescending(hit => hit.Score)
            .Take(topK)
            .ToList();
    }

    private Dictionary<string, double> Vectorize(List<string> tokens)
    {
        var vector = new Dictionary<string, double>();
        foreach (var token in tokens)
            if (_idf.TryGetValue(token, out var idf))
                vector[token] = vector.GetValueOrDefault(token) + idf;
        var norm = Math.Sqrt(vector.Values.Sum(v => v * v));
        if (norm > 0)
            foreach (var key in vector.Keys.ToList()) vector[key] /= norm;
        return vector;
    }

    private static double Cosine(Dictionary<string, double> a, Dictionary<string, double> b)
    {
        var sum = 0.0;
        foreach (var (token, weight) in a)
            if (b.TryGetValue(token, out var other)) sum += weight * other;
        return sum;
    }

    public static List<string> Tokenize(string text) =>
        text.ToLowerInvariant()
            .Split(new[] { ' ', '\n', '\r', '\t', '.', ',', ';', ':', '!', '?', '(', ')',
                           '"', '\'', '/', '-', '_', '[', ']', '{', '}' },
                StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length > 2 && !StopWords.Contains(w))
            .ToList();
}
