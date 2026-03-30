using ChromaDB.Client;
using OllamaChatbot.Models;

namespace OllamaChatbot.Services;

public sealed class ChromaVectorStore : IAsyncDisposable
{
    private const string CollectionName = "documents";

    private readonly HttpClient _httpClient;
    private readonly ChromaConfigurationOptions _config;
    private ChromaCollectionClient? _collectionClient;

    public ChromaVectorStore(string chromaUrl = "http://localhost:8000/api/v1/")
    {
        _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        _config = new ChromaConfigurationOptions(uri: chromaUrl);
    }

    public async Task InitializeAsync()
    {
        var client = new ChromaClient(_config, _httpClient);
        var collection = await client.GetOrCreateCollection(CollectionName);
        _collectionClient = new ChromaCollectionClient(collection, _config, _httpClient);
    }

    public async Task<int> CountAsync()
    {
        if (_collectionClient is null)
            throw new InvalidOperationException("Call InitializeAsync first.");

        var results = await _collectionClient.Count();
        return (int)results;
    }

    public async Task AddRangeAsync(IReadOnlyList<DocumentChunk> chunks)
    {
        if (_collectionClient is null)
            throw new InvalidOperationException("Call InitializeAsync first.");

        const int batchSize = 100; // Batch maior para melhor throughput
        var tasks = new List<Task>();
        
        for (var i = 0; i < chunks.Count; i += batchSize)
        {
            var batch = chunks.Skip(i).Take(batchSize).ToList();

            var ids = batch.Select(c => c.Id).ToList();
            var embeddings = batch
                .Select(c => (ReadOnlyMemory<float>)c.Embedding.AsMemory())
                .ToList();
            var metadatas = batch
                .Select(c => new Dictionary<string, object>
                {
                    ["source"] = c.Source,
                    ["section"] = c.Section
                })
                .ToList();
            var documents = batch.Select(c => c.Text).ToList();

            await _collectionClient.Add(ids, embeddings, metadatas, documents);
        }
    }

    public async Task<IReadOnlyList<SearchResult>> SearchAsync(float[] queryEmbedding, int topK = 5)
    {
        if (_collectionClient is null)
            throw new InvalidOperationException("Call InitializeAsync first.");

        var results = await _collectionClient.Query(
            queryEmbeddings: new ReadOnlyMemory<float>(queryEmbedding),
            nResults: topK,
            include: ChromaQueryInclude.Documents | ChromaQueryInclude.Metadatas | ChromaQueryInclude.Distances);

        return results.Select(entry => new SearchResult
        {
            Id = entry.Id,
            Text = entry.Document ?? "",
            Source = entry.Metadata?.GetValueOrDefault("source")?.ToString() ?? "",
            Section = entry.Metadata?.GetValueOrDefault("section")?.ToString() ?? "",
            Distance = entry.Distance
        }).ToList();
    }

    public async Task ClearAsync()
    {
        var client = new ChromaClient(_config, _httpClient);
        try
        {
            await client.DeleteCollection(CollectionName);
        }
        catch
        {
            // Collection may not exist yet
        }

        var collection = await client.GetOrCreateCollection(CollectionName);
        _collectionClient = new ChromaCollectionClient(collection, _config, _httpClient);
    }

    public ValueTask DisposeAsync()
    {
        _httpClient.Dispose();
        return ValueTask.CompletedTask;
    }
}

public sealed class SearchResult
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required string Source { get; init; }
    public required string Section { get; init; }
    public required float Distance { get; init; }
}
