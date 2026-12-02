# genai-docs-assistant

[![CI](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/BersaneV/genai-docs-assistant/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**What it shows:** a generative-AI feature engineered end to end in C# / .NET 8 and Angular: layered architecture enforced by a test,
a swappable provider, an evaluation that reports its own failures, 189 backend and 37 frontend tests, and a Docker stack with a smoke test.
What it does not show: a run against a real LLM (the Bedrock adapter is untested against AWS).

A question-answering assistant over your own documents, built with retrieval-augmented generation (RAG): documents are split into
chunks, embedded and stored; a question retrieves the most similar chunks and an answer is produced with `[n]` citations that point
back to those chunks. Backend in C# / .NET 8 (clean architecture), frontend in Angular.

It runs **fully offline** with a deterministic local provider, so anyone can clone it and try the whole pipeline without an account
or a key. An **Amazon Bedrock** adapter (Titan embeddings, Converse API, optional Guardrail) sits behind the same ports.
**The Bedrock adapter has not been exercised against AWS in this repository**; see [Using Amazon Bedrock](#using-amazon-bedrock).

**Resumo em português**

O genai-docs-assistant é um assistente de perguntas e respostas sobre documentos próprios, usando RAG: os documentos são divididos
em trechos, vetorizados e guardados em SQLite, e cada pergunta recupera os trechos mais próximos e devolve uma resposta com citações
`[n]` que apontam para a origem.
O backend é em C# / .NET 8 com arquitetura em camadas (Domínio, Aplicação, Infraestrutura, API) e o frontend em Angular.
Roda totalmente offline com um provedor local determinístico; existe também um adaptador para o Amazon Bedrock, que não foi
exercitado contra a AWS neste repositório (só testes unitários com cliente falso).
Para subir tudo: `docker compose up --build` e abrir http://localhost:8080.
A avaliação offline (provedor local, 8 documentos, 36 perguntas: 24 com resposta e 12 fora do assunto) deu hit@4 de 83,3%, hit@1 de 75%,
MRR de 0,79 e 83,3% de recusas corretas; os erros são mostrados, e o embedder é lexical, então paráfrases são o ponto fraco.
O desenvolvimento foi assistido por agentes de IA sob especificação, critérios de aceite e gates de verificação definidos por mim
(testes por camada, teste de arquitetura com controle negativo, build sem warnings, avaliação e jornada de ponta a ponta).
Limitações conhecidas: não há autenticação (não exponha publicamente), a busca é em memória e o CI ainda não rodou no GitHub (o stack Docker foi validado localmente com `scripts/smoke.sh`).

> The CI badge only works after this repository is pushed to GitHub; the workflow has not been run there yet.

## Why it exists

I built it as a portfolio project to show, end to end and in a small codebase, how a generative-AI feature can be engineered rather
than demoed: explicit layers and ports, a provider that can be swapped without touching the use cases, input validation, rate
limiting, structured logs without document text, prompt-injection mitigation in the Bedrock prompt, an evaluation endpoint with honest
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
        BED["Amazon Bedrock provider"]
    end
    Api --> App
    Api --> Infra
    Infra --> App
    App --> Dom
    Infra --> Dom
    Api --> Dom
```

Dependencies point inward only, and an architecture test enforces it. Details, the request flow, design decisions and the
Bedrock prompt-injection mitigation are in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); the HTTP contract is in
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
dotnet test                               # backend: 189 tests
cd web && npx ng test --watch=false       # frontend: 37 tests
cd web && npx ng build                    # production build
```

The backend suite has one xUnit project per layer: domain rules, use cases against in-memory port doubles, infrastructure adapters
(SQLite temp files, a fake Bedrock client), the HTTP API (`WebApplicationFactory`), and an architecture test that reads the project
files and the compiled assemblies to enforce the dependency rule.

## Evaluation results

Real numbers from `POST /api/evaluations/run`, measured on 2026-12-02 with the **Local** provider (offline), 8 sample documents and
36 questions (24 answerable, of which 8 are paraphrases, and 12 off-topic that must be refused). Nothing here was measured against Bedrock.

| K | hit@K | hit@1 | MRR | cited rate | correct refusals |
|---|---|---|---|---|---|
| 4 (default) | 20 of 24 (83.3%) | 18 of 24 (75.0%) | 0.79 | 87.5% | 10 of 12 (83.3%) |
| 1 | 18 of 24 (75.0%) | 18 of 24 (75.0%) | 0.75 | 87.5% | 10 of 12 (83.3%) |

Six of the 36 cases fail at K=4 and the Evaluation screen and [docs/EVALUATION.md](docs/EVALUATION.md) show each one with its cause:
paraphrases the lexical embedder cannot match, and two off-topic questions that share words with a document. Read the numbers with care:

- The dataset is small and was written by the same person who wrote the documents. The 8 paraphrases and 12 off-topic questions were
  added after the first, easier 16-question version scored 16 of 16.
- The Local similarity cutoff (`0.12`) was chosen by looking at this dataset's scores, so it is tuned on the data it is reported on.
- `citedRate` only says the answer contains a valid `[n]` marker; answer correctness is not scored.

## Using Amazon Bedrock

The Bedrock provider needs your own AWS account, a region, and a model enabled for it. There is deliberately no default answer model.

| Variable (Docker) | Configuration key | Meaning |
|---|---|---|
| `AI_PROVIDER=Bedrock` | `Ai:Provider` | switch from `Local` |
| `BEDROCK_REGION` | `Bedrock:Region` | for example `us-east-1` |
| `BEDROCK_ANSWER_MODEL_ID` | `Bedrock:AnswerModelId` | model or inference-profile id enabled in **your** account and region |
| `BEDROCK_EMBEDDING_MODEL_ID` | `Bedrock:EmbeddingModelId` | default `amazon.titan-embed-text-v2:0` |
| `BEDROCK_GUARDRAIL_ID` + `BEDROCK_GUARDRAIL_VERSION` | `Bedrock:GuardrailId` / `GuardrailVersion` | optional; set both or neither |
| `AWS_ACCESS_KEY_ID`, `AWS_SECRET_ACCESS_KEY`, `AWS_SESSION_TOKEN` | AWS SDK credential chain | passed from your shell, never stored in the repository |

With Docker, export the credentials in your shell (or put them in your private, git-ignored `.env`) and start from a fresh volume,
because vectors from different models are not comparable and the seed skips titles that already exist:

```bash
docker compose down -v
AI_PROVIDER=Bedrock BEDROCK_REGION=us-east-1 BEDROCK_ANSWER_MODEL_ID=<your model or profile id> \
  docker compose up --build
```

Without Docker, set `Ai__Provider=Bedrock`, `Bedrock__Region`, `Bedrock__AnswerModelId` (and the optional keys) as environment
variables and run the API as above. Misconfiguration fails at startup, not at the first request.

**Status:** the adapter is covered by unit tests with a fake `IAmazonBedrockRuntime` only. Request and response formats, throttling,
Guardrail behaviour and latency are unverified against the real service. If you run it, please record the outcome in
`docs/EVALUATION.md` in a new section with the date, region, model ids, K, the `/api/evaluations/run` totals and any problem
found, and keep the Local results as they are. Running the evaluation calls the model once per case and costs tokens.

## How it was built

Development was assisted by AI agents working to a specification I wrote. I defined the scope, the layer rules and the acceptance
criteria for each slice, and the work was only accepted when the verification gates passed:

- tests per layer (domain, use cases with port doubles, adapters, HTTP API), 189 backend and 37 frontend tests;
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
- Chunk embeddings are requested sequentially, so large documents are slow with Bedrock.
- Changing provider or embedding model leaves earlier documents unsearchable until they are re-ingested.
- Rate limiting is per client IP; behind the bundled nginx all clients share the proxy's address, so it acts as one global bucket
  unless forwarded headers are configured.
- The Local provider is lexical and English-only. The Bedrock adapter is untested against AWS.
- No pagination, no document update endpoint. The CI workflow has not run on GitHub yet; the Docker stack passes `scripts/smoke.sh` locally.

More in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md#known-limits).

## Roadmap

- Run and record the evaluation with the Bedrock provider (needs your own AWS credentials) and validate the cutoff on questions outside this dataset.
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
compose.yaml  api + web, SQLite volume
```

## License

[MIT](LICENSE). Security notes in [SECURITY.md](SECURITY.md).

## Author

Victor Bersane Jasaitis, Full Stack Developer, AWS Certified Generative AI Developer – Professional.
[GitHub](https://github.com/BersaneV) · [LinkedIn](https://www.linkedin.com/in/victor-bersane)
