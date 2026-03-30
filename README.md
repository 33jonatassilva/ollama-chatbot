# Ollama RAG Chatbot

Chatbot com RAG (Retrieval-Augmented Generation) usando .NET 10, Ollama e ChromaDB. Indexe qualquer documentacao em Markdown e converse com ela localmente.

## Arquitetura

```
Pergunta do usuario
       |
       v
 +---------------+    +------------------+
 |  Embedding    |--->|  ChromaDB         |
 |  (nomic)      |    |  (cosine search)  |
 +---------------+    +--------+---------+
                               | Top K chunks (filtrados por relevancia)
                               v
                      +------------------+
                      |   Prompt + RAG   |
                      |   Context        |
                      +--------+---------+
                               |
                               v
                      +------------------+
                      |  llama3.2 (chat) |
                      |  via Ollama      |
                      +--------+---------+
                               |
                               v
                        Resposta streamed
```

**Fluxo RAG:**
1. Arquivos `.md` do diretorio `docs/` sao carregados e divididos por secoes (`##`)
2. Chunks grandes sao subdivididos com overlap de 200 caracteres para manter continuidade semantica
3. Cada chunk recebe um embedding via `nomic-embed-text`
4. Os embeddings sao armazenados no ChromaDB (persistente via Docker)
5. Na pergunta, o embedding da query e comparado com os chunks por distancia coseno
6. Resultados sao filtrados por threshold de relevancia (distancia maxima 0.80)
7. Os chunks relevantes sao injetados como contexto no prompt do modelo
8. O modelo responde **exclusivamente** com base no contexto fornecido, citando as fontes

## Tecnologias

- **.NET 10** com top-level statements e C# 13
- **Microsoft.Extensions.AI** - abstracoes unificadas de IA (`IChatClient`, `IEmbeddingGenerator`)
- **OllamaSharp** - provider Ollama para Microsoft.Extensions.AI
- **ChromaDB** - banco de dados vetorial persistente
- **Ollama** - runtime local para LLMs

## Pre-requisitos

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [Ollama](https://ollama.com) rodando localmente
- [Docker](https://www.docker.com/) para o ChromaDB

## Setup

```bash
# Subir o ChromaDB via Docker
docker compose up -d

# Baixar os modelos necessarios no Ollama
ollama pull llama3.2
ollama pull nomic-embed-text

# Clonar e executar
git clone <repo-url>
cd ollama-chatbot
dotnet run
```

## Uso

```
+----------------------------------------------------+
|     Ollama RAG Chatbot - Market Technologies        |
|  Modelo: llama3.2:latest | Embeddings: nomic        |
|  VectorDB: ChromaDB                                 |
|  Comandos:                                          |
|    adicionar <caminho> - Adiciona documentos .md     |
|    reindexar           - Reindexa todos os docs      |
|    debug               - Ativa/desativa debug        |
|    sair                - Encerra o chatbot           |
+----------------------------------------------------+

Voce: O que e o Apache Kafka?
  [3 resultado(s) relevante(s) | melhor: 85% | pior: 72%]
Assistente: Apache Kafka e uma plataforma de event streaming...
  [Fonte: kafka/01-introducao | Secao: O que e o Apache Kafka]
```

### Comandos

| Comando | Descricao |
|---------|-----------|
| `adicionar <caminho>` | Adiciona novos documentos `.md` (arquivo ou diretorio) sem perder os existentes |
| `reindexar` | Reindexa todos os documentos do diretorio `docs/` |
| `debug` | Ativa/desativa modo debug (mostra distancias, fontes, query enriquecida) |
| `sair` | Encerra o chatbot |

### Adicionando sua propria documentacao

Coloque seus arquivos `.md` no diretorio `docs/` e execute com `--reindex`:

```bash
dotnet run --reindex
```

Ou adicione em tempo de execucao sem reiniciar:

```bash
# Dentro do chatbot:
Voce: adicionar .\meus-docs\
  15 chunks criados a partir de 3 arquivo(s)
  Gerando embeddings...
  15 chunks adicionados com sucesso!
```

A estrutura recomendada e organizar por topico:

```
docs/
  meu-topico/
    01-introducao.md
    02-conceitos.md
    ...
```

> **Nota:** Arquivos `README.md` e diretorios `node_modules/` sao ignorados automaticamente durante a indexacao.

## Estrutura do Projeto

```
OllamaChatbot.csproj          # Projeto .NET 10
Program.cs                    # Entry point, chat loop e comandos
docker-compose.yml            # ChromaDB container
Models/
  DocumentChunk.cs            # Modelo de chunk com embedding
Services/
  RagEngine.cs                # Pipeline RAG (ingestao, chunking, query, filtro)
  ChromaVectorStore.cs        # Integracao com ChromaDB
  VectorStore.cs              # Vector store in-memory (legado)
docs/                         # Documentacao para indexacao (qualquer .md)
```

## Configuracao

Constantes configuráveis em `Services/RagEngine.cs`:

| Constante | Valor | Descricao |
|-----------|-------|-----------|
| `TopK` | 5 | Numero de candidatos buscados no ChromaDB |
| `MaxDistanceThreshold` | 0.80 | Distancia coseno maxima para considerar relevante |
| `MaxChunkLength` | 2000 | Tamanho maximo de cada chunk (caracteres) |
| `ChunkOverlapLength` | 200 | Sobreposicao entre chunks consecutivos |
| `EmbeddingBatchSize` | 20 | Chunks por batch na geracao de embeddings |

Modelos e URLs em `Program.cs`:

| Constante | Valor | Descricao |
|-----------|-------|-----------|
| `chatModel` | `llama3.2:latest` | Modelo LLM para respostas |
| `embeddingModel` | `nomic-embed-text` | Modelo para gerar embeddings |
| `ollamaUrl` | `http://localhost:11434` | URL do servidor Ollama |
| `chromaUrl` | `http://localhost:8000/api/v1/` | URL do ChromaDB |
