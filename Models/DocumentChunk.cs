namespace OllamaChatbot.Models;

public sealed class DocumentChunk
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required string Source { get; init; }
    public required string Section { get; init; }
    public float[] Embedding { get; set; } = [];
}
