# genai-docs-assistant

[![CI](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**[Latest experiment](data/extended/RETRIEVAL.md)** · 10 documents, 100 questions, three embedding providers and three ranking strategies. After calibration on 36 questions, Qwen3 hybrid ranked the expected document first on 53 of 54 answerable cases and abstained on all ten unrelated cases. The additional diversity step tied the hybrid scores. In a separate [citation check](data/extended/citations.json), Granite returned the expected fact and source for 11 of 12 answerable cases. The missing loan-period passage caused a false refusal.

[260 automated tests](https://github.com/BersaneV/genai-docs-assistant/actions/runs/49344072230) cover the backend (222) and frontend (38). The Docker smoke test exercises the full stack.

A question-answering assistant over your own documents, built with retrieval-augmented generation (RAG): documents are split into
chunks, embedded and stored; a question retrieves the most similar chunks and an answer is produced with `[n]` citations that point
back to those chunks. Backend in C# / .NET 8 (clean architecture), frontend in Angular.

It runs **fully offline** with a deterministic local provider, so anyone can clone it and try the whole pipeline without an account
or a key. An **Ollama** adapter (open-source models served locally over its REST API, no SDK, no cost) sits behind the same ports and
was exercised for real; see [Using Ollama](#using-ollama) and [docs/EVALUATION.md](docs/EVALUATION.md).

**Resumo em português**

O genai-docs-assistant é um assistente de perguntas e respostas sobre documentos próprios, usando RAG: os documentos são divididos
em trechos, vetorizados e guardados em SQLite, e cada pergunta recupera os trechos mais próximos e devolve uma resposta com citações
`[n]` que apontam para a origem.
O backend é em C# / .NET 8 com arquitetura em camadas (Domínio, Aplicação, Infraestrutura, API) e o frontend em Angular.
Roda totalmente offline com um provedor local determinístico; existe também um adaptador para o Ollama (modelos open source rodando
localmente, sem custo e sem conta), que foi executado de verdade: embeddings `nomic-embed-text` e respostas `qwen2.5:1.5b`.
Para subir tudo: `docker compose up --build` e abrir http://localhost:8080.
Na [avaliação ampliada](data/extended/RETRIEVAL.md), comparei nove configurações com dez documentos. Das 100 perguntas, 36 serviram para calibrar o corte e 64 para avaliação. Com Qwen3 e busca híbrida, o documento esperado ficou em primeiro em 53 de 54 perguntas respondíveis, com dez recusas corretas em dez perguntas fora do escopo.

A avaliação original (8 documentos, 36 perguntas: 24 com resposta e 12 fora do assunto) deu, com o provedor local, hit@4 de 83,3%, hit@1 de 75%,
MRR de 0,79 e 83,3% de recusas corretas (o embedder é lexical, então paráfrases são o ponto fraco); com o Ollama deu hit@4 e hit@1 de 100%,
MRR 1,0, citações em 24 de 24 respostas e 12 de 12 recusas, cerca de 2,3 s por pergunta em CPU. Esses números do Ollama vêm de um conjunto
pequeno que também serviu para escolher o corte de relevância e o prompt. Uma revisão manual de 26 respostas (feita por uma IA, não por
uma pessoa) achou 1 resposta errada e 1 com trecho inventado, ambas com citação válida; o modelo de 1,5B também não é determinístico.
Os erros são mostrados, não escondidos.
O desenvolvimento foi assistido por agentes de IA sob especificação, critérios de aceite e gates de verificação definidos por mim
(testes por camada, teste de arquitetura com controle negativo, build sem warnings, avaliação e jornada de ponta a ponta).
Limitações conhecidas: não há autenticação (não exponha publicamente), a busca é em memória e o CI ainda não rodou no GitHub (o stack Docker foi validado localmente com `scripts/smoke.sh`).

> The CI badge only works after this repository is pushed to GitHub; the workflow has not been run there yet.

## Hybrid retrieval and source diversity

Open **Evaluation → Compare recorded retrieval experiments** to inspect nine recorded configurations. The live application still uses vector retrieval by default. Set `RAG_MODE=Hybrid RAG_MIN_SCORE=0.16` for a Compose run with the local provider or use `HybridReranked` to prioritize distinct sources. In .NET the keys are `Rag__Mode` and `Rag__MinScore`. Use a fresh index for each embedding model.

[Model comparison, citation audit and reproduction guide](data/extended/RETRIEVAL.md) · [Machine-readable results](data/extended/compare.json)

## Extended offline benchmark

[100 questions, ten documents and three chunk sizes](data/extended/README.md). Smaller chunks retrieved more expected sources but refused fewer unrelated questions. The original 36-case experiment remains unchanged.

## Why it exists

I built it as a portfolio project to show, end to end and in a small codebase, how a generative-AI feature can be engineered rather
than demoed: explicit layers and ports, a provider that can be swapped without touching the use cases, input validation, rate
limiting, structured logs without document text, prompt-injection mitigation in the prompt, an evaluation endpoint with honest
numbers, and tests at every layer. The method and what the reviews found, including what is still open, are in [docs/PROCESS.md](docs/PROCESS.md).

## Screenshots

| Documents | Ask (with citations) | Evaluation |
|---|---|---|
| ![Documents screen](docs/screenshots/documents.png) | ![Ask screen](docs/screenshots/ask.png) | ![Evaluation screen](docs/screenshots/evaluation.png) |

Captured against the running API with the Local provider and the 8 sample documents.

## Architecture

```mermaid
flowchart LR
    Browser["Browser"] --> Web["web (Angular, served by nginx)"]
    Web -- "/api, /health (same origin)" --> Api
    subgraph Api["Api: presentation + composition root"]
        EP["Minimal API endpoints, validation, ProblemDetails, rate limiting"]
    end
    subgraph App["Application: use cases + ports"]
        UC["Ingest / Delete / List / Ask / RunEvaluation"]
    end
    subgraph Dom["Domain: no framework, no IO"]
        ENT["Document, Chunk, EmbeddingVector, TextChunker"]
    end
    subgraph Infra["Infrastructure: implements the ports"]
        SQL[("SQLite: documents, chunks, vectors")]
        LOC["Local provider (offline)"]
        OLL["Ollama provider (HttpClient)"]
    end
    Api --> App
    Api --> Infra
    Infra --> App
    App --> Dom
    Infra --> Dom
    Api --> Dom
```

Dependencies point inward only, and an architecture test enforces it. Details, the request flow, design decisions and the
prompt-injection mitigation are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); the HTTP contract is in
[docs/API.md](docs/API.md).

## Quickstart with Docker

Requires Docker with the Compose plugin.

```bash
docker compose up --build
# open http://localhost:8080
```

This starts two containers: `api` (.NET 8, non-root, SQLite in a named volume, Local provider, the 8 sample documents seeded at
startup) and `web` (nginx serving the Angular build and proxying `/api` and `/health` to the API, so no CORS is needed). The port is
published on `127.0.0.1` only, because there is no authentication. Change it with `WEB_PORT`.

```bash
curl -s http://localhost:8080/health
curl -s http://localhost:8080/api/documents
curl -s -X POST http://localhost:8080/api/ask -H 'content-type: application/json' \
  -d '{"question":"What is an error budget?"}'
curl -s -X POST http://localhost:8080/api/evaluations/run
docker compose down -v   # stop and delete the SQLite volume
```

Variables are read from your shell or from a git-ignored `.env` (copy `.env.example`); `compose.yaml` documents each one.

## Run locally without Docker

Requires the .NET 8 SDK and Node.js 22.22+ or 24.15+.

```bash
# terminal 1: API on http://localhost:5080 (Swagger UI at /swagger in Development)
Seed__Enabled=true ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 \
  dotnet run --project src/GenAiDocsAssistant.Api

# terminal 2: frontend on http://localhost:4200 (the dev server proxies /api and /health to :5080)
cd web && npm ci && npm start
```

Configuration keys are listed in [docs/API.md](docs/API.md#configuration-reference) and `.env.example`.

## Tests

```bash
dotnet build -warnaserror                 # 0 warnings, 0 errors is the bar
dotnet test                               # backend: 222 tests
cd web && npx ng test --watch=false       # frontend: 38 tests
cd web && npx ng build                    # production build
```

The backend suite has one xUnit project per layer: domain rules, use cases against in-memory port doubles, infrastructure adapters
(SQLite temp files, a fake `HttpMessageHandler` for the Ollama adapter), the HTTP API (`WebApplicationFactory`), and an architecture test that reads the project
files and the compiled assemblies to enforce the dependency rule.

## Evaluation results

Real numbers from `POST /api/evaluations/run`, measured on 2026-12-02 with 8 sample documents and 36 questions (24 answerable, of which
8 are paraphrases, and 12 off-topic that must be refused). Local = offline lexical provider; Ollama = `nomic-embed-text` + `qwen2.5:1.5b`
on a laptop CPU.

| Provider | K | hit@K | hit@1 | MRR | cited rate | correct refusals |
|---|---|---|---|---|---|---|
| Local | 4 (default) | 20 of 24 (83.3%) | 18 of 24 (75.0%) | 0.79 | 87.5% | 10 of 12 (83.3%) |
| Local | 1 | 18 of 24 (75.0%) | 18 of 24 (75.0%) | 0.75 | 87.5% | 10 of 12 (83.3%) |
| Ollama | 4 (default) | 24 of 24 (100%) | 24 of 24 (100%) | 1.00 | 24 of 24 (100%) | 12 of 12 (100%) |
| Ollama | 1 | 24 of 24 (100%) | 24 of 24 (100%) | 1.00 | 23 of 24 (95.8%) | 12 of 12 (100%) |

Latency with Ollama (CPU only): about 2.3 s per question on average through `/api/ask` (3.1 s when the answer model runs, 0.04 s when the
cutoff refuses first, 6.7 s for the first call after the model was unloaded); the 36-case evaluation took 54.6 s at K=4.

Six of the 36 cases fail at K=4 with the Local provider; the Evaluation screen and [docs/EVALUATION.md](docs/EVALUATION.md) show each one
with its cause. Read the numbers with care:

- The dataset is small and was written by the same person who wrote the documents. The 8 paraphrases and 12 off-topic questions were
  added after the first, easier 16-question version scored 16 of 16.
- The similarity cutoffs (Local `0.12`, Ollama `0.55`) and the Ollama answer prompt were chosen by looking at this dataset, so they are
  tuned on the data they are reported on. The 100% rows are a favourable, small-sample result, not a general claim.
- `citedRate` only says the answer contains a valid `[n]` marker; it does not score correctness.
- **Manual review of the Ollama answers** (by an AI assistant, not a person; 24 answerable questions plus 2 off-topic that reached the
  model, one run): 18 faithful and complete, 4 faithful but incomplete, 1 with an invented clause, 1 wrong (it named the wrong role),
  0 ignoring the `[n]` rule. Both bad answers carry a valid `[1]`. Answers also differ between runs at temperature 0. Details and the
  prompt iterations (citations went from 4 of 24 to 24 of 24 after two prompt changes) are in [docs/EVALUATION.md](docs/EVALUATION.md).

## Using Ollama

[Ollama](https://ollama.com) is an open-source runtime that serves models locally; nothing here needs an account, a key or a paid
service. The adapter talks to its REST API (`/api/embed`, `/api/chat`) with `HttpClient`, no SDK.

| Variable (Docker) | Configuration key | Meaning |
|---|---|---|
| `AI_PROVIDER=Ollama` | `Ai:Provider` | switch from `Local` |
| `OLLAMA_BASE_URL` (Compose sets `http://ollama:11434`) | `Ollama:BaseUrl` | absolute http or https URL; default `http://127.0.0.1:11434` without Docker |
| `OLLAMA_EMBEDDING_MODEL` | `Ollama:EmbeddingModel` | default `nomic-embed-text` (768 dimensions; the model name is part of the stored vector's id) |
| `OLLAMA_ANSWER_MODEL` | `Ollama:AnswerModel` | default `qwen2.5:1.5b` |
| | `Ollama:TimeoutSeconds` / `MaxRetries` / `MaxOutputTokens` / `Temperature` | `120` / `2` / `512` / `0` |
| | `Rag:MinScoreByProvider:Ollama` | `0.55`, measured on the sample dataset (see EVALUATION.md) |

Without Docker for the API (Ollama installed on the host, or any container exposing port 11434 on loopback):

```bash
ollama pull nomic-embed-text && ollama pull qwen2.5:1.5b    # about 1.3 GB in total, once
Ai__Provider=Ollama Seed__Enabled=true ASPNETCORE_URLS=http://localhost:5080 dotnet run --project src/GenAiDocsAssistant.Api
```

With Docker Compose, the optional `ollama` service (profile `ollama`, named volume for the models, published on `127.0.0.1` only)
runs the server next to the API. Start from a fresh volume, because vectors from different models are not comparable and the seed
skips titles that already exist:

```bash
echo "AI_PROVIDER=Ollama" >> .env          # .env is git-ignored
docker compose down -v
docker compose --profile ollama up -d --build
docker compose exec ollama ollama pull nomic-embed-text
docker compose exec ollama ollama pull qwen2.5:1.5b
docker compose restart api                # the seed ran before the models existed; re-seed now
```

The default stack (`docker compose up --build`) is unchanged: Local provider, no Ollama container. Misconfiguration (bad `BaseUrl`,
blank model) fails at startup. A missing model or an unreachable server returns 503 from the API with a short, content-free message.
The Compose files were not run with the `ollama` profile in this environment (no Compose plugin available); the adapter itself was run
against a real Ollama container.

## How it was built

Development was assisted by AI agents working to a specification I wrote. I defined the scope, the layer rules and the acceptance
criteria for each slice, and the work was only accepted when the verification gates passed:

- tests per layer (domain, use cases with port doubles, adapters, HTTP API), 222 backend and 38 frontend tests;
- an architecture test that enforces the dependency rule, checked with a negative control (a forbidden package added to the Domain
  project made it fail, and reverting made it pass; recorded in [docs/EVALUATION.md](docs/EVALUATION.md));
- `dotnet build -warnaserror` with no warnings;
- an evaluation run with measured, reported numbers (including their limits);
- an end-to-end journey against the running application (the screenshots come from it), and a smoke test of the Docker stack through
  nginx (home page, SPA route, health, documents, ask, evaluation, non-root user).

Design decisions and trade-offs are written down in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). What the agents produced was
reviewed against that specification and corrected where it fell short.

## Known limitations

- **No authentication or authorisation.** Do not expose it publicly as it is; Compose publishes on loopback only.
- Similarity search is brute force in memory (fine up to some tens of thousands of chunks); a real deployment would use a vector index.
- Chunk embeddings are requested sequentially, so large documents are slow with Ollama on a CPU.
- Changing provider or embedding model leaves earlier documents unsearchable until they are re-ingested.
- Rate limiting is per client IP; behind the bundled nginx all clients share the proxy's address, so it acts as one global bucket
  unless forwarded headers are configured.
- The Local provider is lexical and English-only. The Ollama results come from a 1.5B model, one small English corpus and one run each:
  answers vary between runs, 2 of 24 reviewed answers were flawed, and there is no automated faithfulness check.
- No pagination, no document update endpoint. The CI workflow has not run on GitHub yet; the Docker stack passes `scripts/smoke.sh` locally.

More in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md#known-limits).

## Roadmap

- Validate the cutoffs and the Ollama prompt on documents and questions outside this dataset, and try a larger answer model.
- Authentication in front of the API, and forwarded-headers support for per-client rate limiting.
- A vector index instead of in-memory search, and batched embedding calls.
- An LLM-judge or human-reviewed score for answer faithfulness.

## Repository layout

```text
src/          Domain, Application, Infrastructure, Api (+ Dockerfile)
tests/        one xUnit project per layer, plus architecture tests
web/          Angular frontend (+ Dockerfile, nginx.conf)
data/         sample documents and the evaluation dataset
docs/         architecture, API contract, evaluation, screenshots
compose.yaml  api + web, SQLite volume (+ optional ollama service)
```

## License

[MIT](LICENSE). Security notes in [SECURITY.md](SECURITY.md).

## Author

Victor Bersane Jasaitis, Full Stack Developer, AWS Certified Generative AI Developer – Professional.
[GitHub](https://github.com/BersaneV) · [LinkedIn](https://www.linkedin.com/in/victor-bersane)
