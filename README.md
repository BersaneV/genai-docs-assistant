# genai-docs-assistant

Question answering over documents with retrieval-augmented generation (RAG), in C# / .NET 8.
It runs fully offline with a deterministic local provider and can use Amazon Bedrock for embeddings and answers.
A fuller README (screenshots, frontend, deployment) comes in a later change; this one covers the backend only.

- Architecture and decisions: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- API contract: [docs/API.md](docs/API.md)
- Evaluation method and measured numbers: [docs/EVALUATION.md](docs/EVALUATION.md)

## Run

Requires the .NET 8 SDK.

```bash
Seed__Enabled=true ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS=http://localhost:5080 \
  dotnet run --project src/GenAiDocsAssistant.Api

curl -s http://localhost:5080/health
curl -s -X POST http://localhost:5080/api/ask -H 'content-type: application/json' \
  -d '{"question":"What is an error budget?"}'
curl -s -X POST http://localhost:5080/api/evaluations/run
```

`Seed__Enabled=true` loads the sample documents from `data/sample-docs`. Swagger UI is at `/swagger` in `Development`.
The default provider is `Local`; configuration keys are listed in [docs/API.md](docs/API.md#configuration-reference) and `.env.example`.

### Amazon Bedrock provider

Set `Ai__Provider=Bedrock`, `Bedrock__Region` and `Bedrock__AnswerModelId` (a model or inference-profile id that is enabled in your own
account and region; there is deliberately no default). AWS credentials come from the standard AWS SDK credential chain.
**The Bedrock adapter has not been exercised against AWS in this repository**; it is covered by unit tests with a fake client only.

## Test

```bash
dotnet build -warnaserror
dotnet test
```

The suite covers the domain, the use cases (with port doubles), the infrastructure adapters (SQLite temp files, Bedrock fake client),
the HTTP API (`WebApplicationFactory`) and an architecture test for the layer dependency rule.

## Layout

```text
src/   Domain, Application, Infrastructure, Api
tests/ one xUnit project per layer, plus architecture tests
data/  sample documents and the evaluation dataset
docs/  architecture, API contract, evaluation
```

There is no authentication: do not expose the API publicly as it is (see known limits in the architecture document).
