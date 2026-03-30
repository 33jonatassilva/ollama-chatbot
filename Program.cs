using System.Text;
using Microsoft.Extensions.AI;
using OllamaSharp;
using OllamaChatbot.Services;

var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };

const string ollamaUrl = "http://localhost:11434";
const string chatModel = "llama3.2:latest";
const string embeddingModel = "nomic-embed-text";
const string chromaUrl = "http://localhost:8000/api/v1/";
const string docsPath = @".\docs"; // Usando documentação local do projeto

var forceReindex = args.Contains("--reindex");

// --- Setup dos clientes Ollama (reutilizando HttpClient para melhor performance) ---
var httpClient = new HttpClient { BaseAddress = new Uri(ollamaUrl), Timeout = TimeSpan.FromMinutes(10) };
var ollamaChat = new OllamaApiClient(httpClient, chatModel);
var ollamaEmbed = new OllamaApiClient(httpClient, embeddingModel);

IChatClient chatClient = ollamaChat;
IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator = ollamaEmbed;

// --- ChromaDB Vector Store ---
await using var vectorStore = new ChromaVectorStore(chromaUrl);
await vectorStore.InitializeAsync();

var ragEngine = new RagEngine(chatClient, embeddingGenerator, vectorStore);

Console.ForegroundColor = ConsoleColor.DarkYellow;
Console.WriteLine("╔══════════════════════════════════════════════════╗");
Console.WriteLine("║     Ollama RAG Chatbot - Market Technologies     ║");
Console.WriteLine("║  Modelo: llama3.2:latest | Embeddings: nomic     ║");
Console.WriteLine("║  VectorDB: ChromaDB                              ║");
Console.WriteLine("╠══════════════════════════════════════════════════╣");
Console.WriteLine("║  Comandos:                                       ║");
Console.WriteLine("║    adicionar <caminho> - Adiciona documentos .md  ║");
Console.WriteLine("║    reindexar           - Reindexa todos os docs   ║");
Console.WriteLine("║    debug               - Ativa/desativa debug     ║");
Console.WriteLine("║    sair                - Encerra o chatbot        ║");
Console.WriteLine("╚══════════════════════════════════════════════════╝");
Console.ResetColor();
Console.WriteLine();

Console.WriteLine("Carregando e indexando documentos...");
await ragEngine.IngestDocumentsAsync(docsPath, forceReindex, cts.Token);
Console.WriteLine();

// --- Chat loop interativo ---
Console.WriteLine("Digite sua pergunta (ou 'sair' para encerrar):");
Console.WriteLine(new string('─', 50));
Console.WriteLine();

var conversationHistory = new List<ChatMessage>();
var debugMode = false;

while (!cts.Token.IsCancellationRequested)
{
    Console.ForegroundColor = ConsoleColor.Green;
    Console.Write("Você: ");
    Console.ResetColor();

    var question = Console.ReadLine()?.Trim();
    if (string.IsNullOrEmpty(question))
        continue;
    if (question.Equals("sair", StringComparison.OrdinalIgnoreCase))
        break;

    if (question.Equals("debug", StringComparison.OrdinalIgnoreCase))
    {
        debugMode = !debugMode;
        Console.ForegroundColor = ConsoleColor.DarkYellow;
        Console.WriteLine($"  Modo debug: {(debugMode ? "ATIVADO" : "DESATIVADO")}");
        Console.ResetColor();
        Console.WriteLine();
        continue;
    }

    if (question.Equals("reindexar", StringComparison.OrdinalIgnoreCase))
    {
        Console.WriteLine("Reindexando todos os documentos...");
        await ragEngine.IngestDocumentsAsync(docsPath, forceReindex: true, cts.Token);
        Console.WriteLine();
        continue;
    }

    if (question.StartsWith("adicionar ", StringComparison.OrdinalIgnoreCase))
    {
        var path = question[10..].Trim().Trim('"');
        Console.WriteLine($"Adicionando documentos de: {path}");
        await ragEngine.IngestNewDocumentsAsync(path, cts.Token);
        Console.WriteLine();
        continue;
    }

    Console.ForegroundColor = ConsoleColor.DarkGray;
    Console.Write("\n  Pensando");
    Console.ResetColor();

    var responseBuilder = new StringBuilder();
    var isThinking = false;
    var thinkingDone = false;
    var buffer = new StringBuilder();

    try
    {
        await foreach (var token in ragEngine.QueryStreamingAsync(question, conversationHistory, debugMode, cts.Token))
        {
            buffer.Append(token);
            var bufferStr = buffer.ToString();

            // Detecta inicio do bloco <think>
            if (!thinkingDone && bufferStr.Contains("<think>"))
            {
                isThinking = true;
                buffer.Clear();
                continue;
            }

            // Dentro do bloco <think> - mostra spinner e descarta conteudo
            if (isThinking)
            {
                if (bufferStr.Contains("</think>"))
                {
                    isThinking = false;
                    thinkingDone = true;
                    buffer.Clear();

                    // Limpa a linha "Pensando..." e mostra header da resposta
                    Console.Write("\r" + new string(' ', 40) + "\r");
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.Write("Assistente: ");
                    Console.ResetColor();
                    Console.Out.Flush();
                    continue;
                }

                // Animacao de pensamento
                Console.ForegroundColor = ConsoleColor.DarkGray;
                Console.Write(".");
                Console.ResetColor();
                Console.Out.Flush();
                buffer.Clear();
                continue;
            }

            // Se nunca entrou em <think>, mostra header na primeira vez
            if (!thinkingDone && responseBuilder.Length == 0)
            {
                Console.Write("\r" + new string(' ', 40) + "\r");
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("Assistente: ");
                Console.ResetColor();
                thinkingDone = true;
            }

            // Streaming real do token para o console
            var content = buffer.ToString();
            Console.Write(content);
            Console.Out.Flush();
            responseBuilder.Append(content);
            buffer.Clear();
        }
        Console.WriteLine("\n");

        // Manter historico de conversa (limitado a 10 mensagens)
        conversationHistory.Add(new ChatMessage(ChatRole.User, question));
        conversationHistory.Add(new ChatMessage(ChatRole.Assistant, responseBuilder.ToString()));

        if (conversationHistory.Count > 10)
            conversationHistory.RemoveRange(0, 2);
    }
    catch (OperationCanceledException)
    {
        Console.WriteLine("\n[Cancelado]");
        break;
    }
}

Console.WriteLine("Até logo!");
