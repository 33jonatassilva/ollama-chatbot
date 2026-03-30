using System.Text;
using Microsoft.Extensions.AI;
using OllamaChatbot.Models;

namespace OllamaChatbot.Services;

public sealed class RagEngine(
    IChatClient chatClient,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    ChromaVectorStore vectorStore)
{
    private const int TopK = 5;
    private const float MaxDistanceThreshold = 0.80f;
    private const int EmbeddingBatchSize = 20;
    private const int ChunkOverlapLength = 200;

    private static readonly string SystemPromptTemplate = """
        Você é um assistente técnico que responde EXCLUSIVAMENTE com base no contexto fornecido.

        REGRAS OBRIGATÓRIAS:
        1. Use SOMENTE as informações presentes no contexto abaixo para responder.
        2. NUNCA use conhecimento externo, treinamento prévio ou informações que não estejam explicitamente no contexto.
        3. Se a informação não estiver no contexto, responda APENAS: "Não encontrei essa informação na documentação disponível."
        4. Cite as fontes no final da resposta no formato [Fonte: X | Seção: Y].
        5. Responda em português brasileiro, de forma clara e direta.
        6. Use citações diretas ou paráfrases próximas do contexto quando possível.
        7. Se a pergunta for parcialmente respondível pelo contexto, responda apenas a parte que o contexto cobre e indique o que não foi encontrado.

        === CONTEXTO ===
        {0}
        === FIM DO CONTEXTO ===
        """;

    private static readonly string NoContextPrompt = """
        Nenhum contexto relevante foi encontrado na documentação para a pergunta do usuário.
        Responda APENAS: "Não encontrei essa informação na documentação disponível.
        Tente reformular sua pergunta ou perguntar sobre: Kafka, Bancos de Dados, RabbitMQ, Microsserviços, Testes, Logs e Monitoramento."
        """;

    public async Task IngestDocumentsAsync(string directoryPath, bool forceReindex = false, CancellationToken ct = default)
    {
        var existingCount = await vectorStore.CountAsync();

        if (existingCount > 0 && !forceReindex)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"  {existingCount} chunks já indexados no ChromaDB (usando cache)");
            Console.ResetColor();
            Console.WriteLine("  Use --reindex para forçar re-indexação");
            return;
        }

        var chunks = LoadAndChunk(directoryPath);
        Console.WriteLine($"  {chunks.Count} chunks criados a partir dos documentos");

        Console.Write("  Gerando embeddings");
        await GenerateEmbeddingsAsync(chunks, ct);
        Console.WriteLine();

        Console.Write("  Indexando no ChromaDB...");
        await vectorStore.ClearAsync();
        await vectorStore.AddRangeAsync(chunks);
        Console.WriteLine($" {chunks.Count} chunks indexados com sucesso!");
    }

    public async IAsyncEnumerable<string> QueryStreamingAsync(
        string question,
        IReadOnlyList<ChatMessage> conversationHistory,
        bool debugMode = false,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        // Fase 5: Enriquecer query com contexto da conversa
        var enrichedQuery = EnrichQueryWithContext(question, conversationHistory);

        var queryEmbeddings = await embeddingGenerator.GenerateAsync([enrichedQuery], cancellationToken: ct);
        var queryVector = queryEmbeddings[0].Vector.ToArray();
        var results = await vectorStore.SearchAsync(queryVector, TopK);

        // Fase 2: Filtrar por threshold de distância
        var filteredResults = results
            .Where(r => r.Distance <= MaxDistanceThreshold)
            .ToList();

        // Debug: mostrar scores dos resultados
        if (debugMode)
        {
            Console.ForegroundColor = ConsoleColor.DarkGray;
            if (!string.Equals(enrichedQuery, question, StringComparison.Ordinal))
                Console.WriteLine($"\n  [DEBUG] Query enriquecida: \"{enrichedQuery}\"");
            Console.WriteLine($"\n  [DEBUG] Top {results.Count} resultados (threshold: {MaxDistanceThreshold:F2}):");
            foreach (var r in results)
            {
                var passed = r.Distance <= MaxDistanceThreshold ? "✓" : "✗";
                Console.WriteLine($"    {passed} [{r.Source} > {r.Section}] distância: {r.Distance:F4} ({DistanceToRelevancePercent(r.Distance)}%)");
            }
            Console.ResetColor();
        }

        // Exibir resumo de relevância ao usuário
        Console.ForegroundColor = ConsoleColor.DarkYellow;
        if (filteredResults.Count > 0)
        {
            var best = DistanceToRelevancePercent(filteredResults[0].Distance);
            var worst = DistanceToRelevancePercent(filteredResults[^1].Distance);
            Console.WriteLine($"  [{filteredResults.Count} resultado(s) relevante(s) | melhor: {best}% | pior: {worst}%]");
        }
        else
        {
            Console.WriteLine("  [0 resultados relevantes encontrados]");
        }
        Console.ResetColor();

        string systemPrompt;
        if (filteredResults.Count == 0)
        {
            systemPrompt = NoContextPrompt;
        }
        else
        {
            var contextBuilder = new StringBuilder(4096);
            foreach (var result in filteredResults)
            {
                contextBuilder.AppendLine($"[Fonte: {result.Source} | Seção: {result.Section}]");
                contextBuilder.AppendLine(result.Text);
                contextBuilder.AppendLine();
            }
            systemPrompt = string.Format(SystemPromptTemplate, contextBuilder);
        }

        var messages = new List<ChatMessage>(conversationHistory.Count + 2)
        {
            new(ChatRole.System, systemPrompt)
        };
        messages.AddRange(conversationHistory);
        messages.Add(new(ChatRole.User, question));

        await foreach (var update in chatClient.GetStreamingResponseAsync(messages, cancellationToken: ct))
        {
            if (update.Text is { } text)
                yield return text;
        }
    }

    private static int DistanceToRelevancePercent(float cosineDistance)
    {
        // Cosine distance: 0 = idêntico, 2 = oposto
        return Math.Max(0, (int)((1 - cosineDistance / 2) * 100));
    }

    private static string EnrichQueryWithContext(string question, IReadOnlyList<ChatMessage> history)
    {
        if (history.Count < 2) return question;

        var isAmbiguous = question.Length < 30
            || question.Contains("isso", StringComparison.OrdinalIgnoreCase)
            || question.Contains("esse", StringComparison.OrdinalIgnoreCase)
            || question.Contains("essa", StringComparison.OrdinalIgnoreCase)
            || question.Contains("dele", StringComparison.OrdinalIgnoreCase)
            || question.Contains("dela", StringComparison.OrdinalIgnoreCase)
            || question.Contains("mais sobre", StringComparison.OrdinalIgnoreCase)
            || question.Contains("explique", StringComparison.OrdinalIgnoreCase)
            || question.Contains("detalhe", StringComparison.OrdinalIgnoreCase)
            || question.Contains("anterior", StringComparison.OrdinalIgnoreCase);

        if (!isAmbiguous) return question;

        var lastUserMsg = history
            .LastOrDefault(m => m.Role == ChatRole.User)?.Text;

        if (string.IsNullOrEmpty(lastUserMsg)) return question;

        return $"{lastUserMsg} {question}";
    }

    private const int MaxChunkLength = 2000; // Limite para evitar exceder contexto do embedding model

    public async Task IngestNewDocumentsAsync(string path, CancellationToken ct = default)
    {
        var files = new List<string>();
        if (Directory.Exists(path))
        {
            files.AddRange(Directory.GetFiles(path, "*.md", SearchOption.AllDirectories));
        }
        else if (File.Exists(path) && path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            files.Add(path);
        }
        else
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"  Caminho inválido ou sem arquivos .md: {path}");
            Console.ResetColor();
            return;
        }

        var basePath = Directory.Exists(path) ? path : Path.GetDirectoryName(path) ?? ".";
        var chunks = ChunkFiles(files, basePath);

        if (chunks.Count == 0)
        {
            Console.WriteLine("  Nenhum chunk gerado a partir dos documentos.");
            return;
        }

        Console.WriteLine($"  {chunks.Count} chunks criados a partir de {files.Count} arquivo(s)");
        Console.Write("  Gerando embeddings");

        await GenerateEmbeddingsAsync(chunks, ct);
        Console.WriteLine();

        Console.Write("  Indexando no ChromaDB...");
        await vectorStore.AddRangeAsync(chunks);
        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($" {chunks.Count} chunks adicionados com sucesso!");
        Console.ResetColor();
    }

    private async Task GenerateEmbeddingsAsync(List<DocumentChunk> chunks, CancellationToken ct)
    {
        var semaphore = new SemaphoreSlim(3);
        var batchTasks = new List<Task>();

        for (var i = 0; i < chunks.Count; i += EmbeddingBatchSize)
        {
            var batch = chunks.Skip(i).Take(EmbeddingBatchSize).ToList();

            await semaphore.WaitAsync(ct);
            var task = Task.Run(async () =>
            {
                try
                {
                    var texts = batch.Select(c => c.Text).ToList();
                    var embeddings = await embeddingGenerator.GenerateAsync(texts, cancellationToken: ct);

                    for (var j = 0; j < batch.Count; j++)
                        batch[j].Embedding = embeddings[j].Vector.ToArray();

                    Console.Write(".");
                }
                finally
                {
                    semaphore.Release();
                }
            }, ct);
            batchTasks.Add(task);
        }

        await Task.WhenAll(batchTasks);
    }

    private static readonly string[] ExcludedDirectories = ["node_modules", "bin", "obj", ".git"];

    private static List<DocumentChunk> LoadAndChunk(string directoryPath)
    {
        var files = Directory.GetFiles(directoryPath, "*.md", SearchOption.AllDirectories)
            .Where(f =>
            {
                var relativePath = Path.GetRelativePath(directoryPath, f);
                var fileName = Path.GetFileName(f);

                // Excluir node_modules e outros diretórios irrelevantes
                if (ExcludedDirectories.Any(dir =>
                    relativePath.Contains($"{dir}{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase) ||
                    relativePath.Contains($"{dir}/", StringComparison.OrdinalIgnoreCase)))
                    return false;

                // Excluir READMEs (são índices de navegação, não conteúdo)
                if (fileName.Equals("README.md", StringComparison.OrdinalIgnoreCase))
                    return false;

                return true;
            })
            .Order()
            .ToList();
        return ChunkFiles(files, directoryPath);
    }

    private static List<DocumentChunk> ChunkFiles(IEnumerable<string> files, string basePath)
    {
        var chunks = new List<DocumentChunk>();

        foreach (var file in files)
        {
            var content = File.ReadAllText(file);
            var relativePath = Path.GetRelativePath(basePath, file);
            var folderName = Path.GetDirectoryName(relativePath)?.Replace('\\', '/') ?? "";
            var fileName = Path.GetFileNameWithoutExtension(file);
            var source = string.IsNullOrEmpty(folderName) ? fileName : $"{folderName}/{fileName}";
            var sections = SplitBySections(content);

            foreach (var (title, text) in sections)
            {
                var trimmed = text.Trim();
                if (trimmed.Length < 20) continue;

                var fullText = $"# {title}\n\n{trimmed}";

                if (fullText.Length > MaxChunkLength)
                {
                    var subChunks = SplitLargeText(fullText, MaxChunkLength);
                    var partNum = 1;
                    foreach (var subChunk in subChunks)
                    {
                        chunks.Add(new DocumentChunk
                        {
                            Id = $"{source.Replace('/', '_')}_{Guid.NewGuid():N}",
                            Text = subChunk,
                            Source = source,
                            Section = $"{title} (parte {partNum})"
                        });
                        partNum++;
                    }
                }
                else
                {
                    chunks.Add(new DocumentChunk
                    {
                        Id = $"{source.Replace('/', '_')}_{Guid.NewGuid():N}",
                        Text = fullText,
                        Source = source,
                        Section = title
                    });
                }
            }
        }

        return chunks;
    }

    private static List<string> SplitLargeText(string text, int maxLength)
    {
        var result = new List<string>();
        var paragraphs = text.Split("\n\n", StringSplitOptions.RemoveEmptyEntries);
        var currentChunk = new StringBuilder();

        foreach (var paragraph in paragraphs)
        {
            if (currentChunk.Length + paragraph.Length + 2 > maxLength && currentChunk.Length > 0)
            {
                var chunkText = currentChunk.ToString().Trim();
                result.Add(chunkText);

                // Overlap: manter últimos ~200 chars para continuidade semântica
                currentChunk.Clear();
                if (ChunkOverlapLength > 0 && chunkText.Length > ChunkOverlapLength)
                {
                    var overlapStart = chunkText.Length - ChunkOverlapLength;
                    var overlapText = chunkText[overlapStart..];
                    var boundaryIdx = overlapText.IndexOf('\n');
                    if (boundaryIdx >= 0)
                        overlapText = overlapText[(boundaryIdx + 1)..];
                    currentChunk.Append(overlapText);
                    currentChunk.AppendLine();
                }
            }

            if (paragraph.Length > maxLength)
            {
                if (currentChunk.Length > 0)
                {
                    result.Add(currentChunk.ToString().Trim());
                    currentChunk.Clear();
                }

                var lines = paragraph.Split('\n');
                foreach (var line in lines)
                {
                    if (currentChunk.Length + line.Length + 1 > maxLength && currentChunk.Length > 0)
                    {
                        var chunkText = currentChunk.ToString().Trim();
                        result.Add(chunkText);
                        currentChunk.Clear();

                        if (ChunkOverlapLength > 0 && chunkText.Length > ChunkOverlapLength)
                        {
                            var overlapStart = chunkText.Length - ChunkOverlapLength;
                            var overlapText = chunkText[overlapStart..];
                            var boundaryIdx = overlapText.IndexOf('\n');
                            if (boundaryIdx >= 0)
                                overlapText = overlapText[(boundaryIdx + 1)..];
                            currentChunk.Append(overlapText);
                            currentChunk.AppendLine();
                        }
                    }
                    currentChunk.AppendLine(line);
                }
            }
            else
            {
                currentChunk.AppendLine(paragraph);
                currentChunk.AppendLine();
            }
        }

        if (currentChunk.Length > 0)
            result.Add(currentChunk.ToString().Trim());

        return result;
    }

    private static List<(string Title, string Text)> SplitBySections(string markdown)
    {
        var sections = new List<(string, string)>();
        var lines = markdown.Split('\n');
        var currentTitle = "Introdução";
        var currentText = new StringBuilder();
        var documentTitle = "";

        foreach (var line in lines)
        {
            if (line.StartsWith("## "))
            {
                if (currentText.Length > 0)
                    sections.Add((FormatTitle(documentTitle, currentTitle), currentText.ToString()));

                currentTitle = line[3..].Trim();
                currentText.Clear();
            }
            else if (line.StartsWith("# ") && currentText.Length == 0)
            {
                documentTitle = line[2..].Trim();
                currentTitle = documentTitle;
            }
            else
            {
                currentText.AppendLine(line);
            }
        }

        if (currentText.Length > 0)
            sections.Add((FormatTitle(documentTitle, currentTitle), currentText.ToString()));

        return sections;
    }

    private static string FormatTitle(string docTitle, string sectionTitle) =>
        string.IsNullOrEmpty(docTitle) || docTitle == sectionTitle
            ? sectionTitle
            : $"{docTitle} > {sectionTitle}";
}
