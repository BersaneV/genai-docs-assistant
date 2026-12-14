# GenAI Docs Assistant

[Português](README.pt-BR.md) · [Interactive playground](https://bersanev.github.io/playground/?lang=en) · [Case study](https://bersanev.github.io/projects/genai-docs-assistant/?lang=en)

Ask questions about your own documents and check the passages behind each answer. The app uses .NET 8, Angular and SQLite. It runs offline with a deterministic provider or connects to local models through Ollama.

![A question, an answer and the source passages in the Angular app](docs/screenshots/ask.png)

[![CI](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml) · [MIT license](LICENSE)

## What you can try

- Add documents, ask a question and follow the numbered references back to the retrieved passages.
- Compare vector search, hybrid search and a ranking strategy that gives each document a first turn before repeating a source.
- Inspect missed answers and off-topic questions on the [evaluation screen](docs/screenshots/evaluation.png). The recorded comparison and the live evaluation of your own index are separate.

The browser playground replays 22 previously measured questions in English. It needs no installation. To ask a new question or index your own documents, run the app locally.

## Quick start

With Docker and the Compose plugin installed, run these commands from the repository root.

```sh
docker compose up -d --build --wait
curl -fsS http://localhost:8080/health
```

Open [localhost:8080](http://localhost:8080), choose **Ask** and try “What is an error budget?” The default deployment seeds eight sample documents. The local provider extracts sentences with matching terms. It does not download or run an LLM.

To stop the application while retaining the SQLite volume, run `docker compose down`. For native installation, configuration and model downloads, see the [development guide](DEVELOPMENT.md) and [Ollama setup](DEVELOPMENT.md#using-ollama).

## How it works

```mermaid
flowchart LR
    UI[Angular] --> API[ASP.NET Core]
    API --> Ingest[Ingest documents]
    API --> Ask[Ask a question]
    Ingest --> Embed[Local or Ollama embeddings]
    Embed --> Store[(SQLite)]
    Ask --> Rank[Retrieve and rank]
    Rank --> Store
    Rank --> Context[Selected passages]
    Context --> Answer[Extractive or Ollama answer]
```

The application layer owns the use cases and ports. Infrastructure supplies the SQLite and model adapters. [Architecture](docs/ARCHITECTURE.md) explains the dependency rules. The [API reference](docs/API.md) describes requests and responses.

Vector retrieval is the default. Hybrid combines cosine similarity with coverage of the question’s terms. HybridReranked prioritizes distinct sources after applying the cutoff. For a local hybrid run, set `RAG_MODE=Hybrid` and `RAG_MIN_SCORE=0.16` in the Compose environment. Recalibrate the threshold for other corpora and models.

## What the experiments showed

I compared nine combinations of embedding provider and retrieval strategy on ten documents. The first 36 questions calibrated the cutoff. The remaining 64 contained 54 answerable questions and ten unrelated ones.

| Retrieval | Hit@1 | Hit@4 | Correct abstentions |
|---|---:|---:|---:|
| Local vector | 39/54 | 40/54 | 10/10 |
| Local hybrid | 51/54 | 53/54 | 9/10 |
| Qwen3 hybrid | 53/54 | 53/54 | 10/10 |
| MXBAI hybrid | 51/54 | 51/54 | 10/10 |

With Qwen3 hybrid, the expected document ranked first on 53 questions. Diversity reranking did not improve aggregate results. These questions had already appeared in a chunk-size experiment, which limits how far the results generalize.

In a separate check of twelve answerable cases, Granite returned the expected fact and cited the right document eleven times. The remaining question asked about a loan period. Retrieval discarded the relevant passage, so the application declined to answer. A citation alone does not establish factual accuracy.

[All nine configurations and reproduction steps](data/extended/RETRIEVAL.md) · [Answers and sources](data/extended/citations.json) · [Chunk-size experiment](data/extended/README.md) · [Original evaluation](docs/EVALUATION.md)

## Testing and limits

The [verified CI run](https://github.com/BersaneV/genai-docs-assistant/actions/runs/49374927166) covers the .NET backend, Angular on Node 22 and 24, and a Docker smoke test. The suite includes 222 .NET tests and 38 frontend tests.

Keep the service on localhost. It has no authentication. SQLite stores embeddings and the application scores matching vectors in memory. Large collections need a different indexing strategy. Changing embedding models requires re-indexing documents.

I used AI agents during development. [Process notes](docs/PROCESS.md) describe the review criteria and checks. See [known limitations](DEVELOPMENT.md#known-limitations), [contributing](CONTRIBUTING.md), [change history](CHANGELOG.md) and [security notes](SECURITY.md).

## License

[MIT](LICENSE) · [Victor Bersane Jasaitis](https://github.com/BersaneV)
