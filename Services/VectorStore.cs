using System.Numerics.Tensors;
using OllamaChatbot.Models;

namespace OllamaChatbot.Services;

public sealed class InMemoryVectorStore
{
    private readonly List<DocumentChunk> _chunks = [];

    public void Add(DocumentChunk chunk) => _chunks.Add(chunk);

    public void AddRange(IEnumerable<DocumentChunk> chunks) => _chunks.AddRange(chunks);

    public int Count => _chunks.Count;

    public IReadOnlyList<ScoredChunk> Search(ReadOnlySpan<float> queryEmbedding, int topK = 5)
    {
        var scored = new List<ScoredChunk>(_chunks.Count);

        foreach (var chunk in _chunks)
        {
            var score = TensorPrimitives.CosineSimilarity(queryEmbedding, chunk.Embedding.AsSpan());
            scored.Add(new ScoredChunk(chunk, score));
        }

        scored.Sort((a, b) => b.Score.CompareTo(a.Score));
        return scored.Take(topK).ToList();
    }
}

public readonly record struct ScoredChunk(DocumentChunk Chunk, float Score);
