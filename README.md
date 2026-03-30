# Ollama RAG Chatbot - Apache Kafka

Chatbot com RAG (Retrieval-Augmented Generation) usando .NET 10, Ollama e documentação do Apache Kafka como base de conhecimento.

## Arquitetura

```
Pergunta do usuário
       │
       ▼
 ┌─────────────┐    ┌──────────────────┐
 │  Embedding   │───▶│  Vector Store     │
 │  (nomic)     │    │  (cosine search)  │
 └─────────────┘    └────────┬─────────┘
                             │ Top 5 chunks
                             ▼
                    ┌──────────────────┐
                    │   Prompt + RAG    │
                    │   Context         │
                    └────────┬─────────┘
                             │
                             ▼
                    ┌──────────────────┐
                    │  qwen3.5 (chat)   │
                    │  via Ollama       │
                    └────────┬─────────┘
                             │
                             ▼
                      Resposta streamed
```

**Fluxo RAG:**
1. Markdowns do Kafka sao carregados e divididos por secoes (`##`)
2. Cada chunk recebe um embedding via `nomic-embed-text`
3. Na pergunta, o embedding da query e comparado com os chunks (cosine similarity)
4. Os 5 chunks mais relevantes sao passados como contexto ao modelo `qwen3.5`
5. O modelo responde apenas com base no contexto fornecido

## Tecnologias

- **.NET 10** com top-level statements e C# 13
- **Microsoft.Extensions.AI** - abstracoes unificadas de IA (`IChatClient`, `IEmbeddingGenerator`)
- **OllamaSharp** - provider Ollama para Microsoft.Extensions.AI
- **System.Numerics.Tensors** - `TensorPrimitives.CosineSimilarity` para busca vetorial
- **Ollama** - runtime local para LLMs

## Pre-requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Ollama](https://ollama.com) rodando localmente

## Setup

```bash
# Baixar os modelos necessarios no Ollama
ollama pull qwen3.5
ollama pull nomic-embed-text

# Clonar e executar
git clone <repo-url>
cd ollama-chatbot
dotnet run
```

## Uso

```
╔══════════════════════════════════════════════╗
║     Ollama RAG Chatbot - Apache Kafka        ║
║     Modelo: qwen3.5 | Embeddings: nomic      ║
╚══════════════════════════════════════════════╝

Carregando e indexando documentos...
  92 chunks criados a partir dos documentos
  Gerando embeddings..........
  92 chunks indexados com sucesso!

Digite sua pergunta sobre Apache Kafka (ou 'sair' para encerrar):

Voce: O que e o Apache Kafka?
Assistente: O Apache Kafka e uma plataforma de event streaming...
```

## Estrutura

```
OllamaChatbot.csproj        # Projeto .NET 10
Program.cs                  # Entry point e chat loop
Models/
  DocumentChunk.cs          # Modelo de chunk com embedding
Services/
  VectorStore.cs            # Vector store in-memory com cosine similarity
  RagEngine.cs              # Pipeline RAG (ingestao + query)
```
