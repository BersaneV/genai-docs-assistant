# Evaluation

All numbers below come from real executions on 2026-12-01 (commit `437e12d`, branch `feat/portfolio-inicial`),
with the **Local** provider, fully offline. Nothing in this document was measured against Amazon Bedrock.

## What is measured

`POST /api/evaluations/run` runs every case of `data/eval/dataset.json` through the same path as `POST /api/ask`
(embed the question, retrieve top-K chunks, generate the answer) against the documents that are **currently indexed**.

| Metric | Definition |
|---|---|
| `hitAtK` / `hitRate` | Cases whose expected document is among the documents of the K retrieved chunks / that count divided by `total`. K is `Rag:DefaultTopK` (default 4). |
| `citedRate` | Share of answers that contain a marker `[n]` where `n` is the index of a passage actually returned (1..number of citations). It checks that the answer points at its sources; it does **not** check that the answer is correct. |

Answer correctness (faithfulness, answer relevance) is not scored: that needs a human or an LLM judge and is out of scope
for the offline provider. With the Local provider the answer is extractive, so it is grounded by construction.

## How to reproduce

```bash
# from the repository root
Seed__Enabled=true Sqlite__Path=/tmp/genai-eval.db ASPNETCORE_URLS=http://127.0.0.1:5082 \
  dotnet run --project src/GenAiDocsAssistant.Api &
curl -s -X POST http://127.0.0.1:5082/api/evaluations/run | python3 -m json.tool
# a different K:  add  Rag__DefaultTopK=1  to the environment of the command above
```

The same flow also runs as an automated test (`SeedAndEvaluationTests`), which guards `hitRate >= 0.75`.

## Results (Local provider, 8 sample documents, 27 chunks, 16 questions)

| Run | K | total | hitAtK | hitRate | citedRate |
|---|---|---|---|---|---|
| default | 4 | 16 | 16 | 1.0000 | 1.0000 |
| `Rag__DefaultTopK=1` | 1 | 16 | 15 | 0.9375 | 1.0000 |

At K=1 the single miss is *"How does a canary release work?"*: the best-scoring chunk belongs to *Site Reliability Basics*,
not to *Continuous Integration and Delivery* (which is the expected document and is found at K=4).
Counting only the first retrieved document in the K=4 run gives the same result: 15 of 16 (derived from the response, not an API field).

### Per case (K = 4 run)

| # | Question | Expected document | First retrieved document | Distinct documents retrieved | Hit | Cited |
|---|---|---|---|---|---|---|
| 1 | How small should a pull request be so reviewers can examine it carefully? | Code Review Best Practices | Code Review Best Practices | 2 | yes | yes |
| 2 | What does the nit prefix mean in a review comment? | Code Review Best Practices | Code Review Best Practices | 2 | yes | yes |
| 3 | What is the difference between continuous delivery and continuous deployment? | Continuous Integration and Delivery | Continuous Integration and Delivery | 2 | yes | yes |
| 4 | How does a canary release work? | Continuous Integration and Delivery | Site Reliability Basics | 2 | yes | yes |
| 5 | What is an error budget and what happens when it is exhausted? | Site Reliability Basics | Site Reliability Basics | 3 | yes | yes |
| 6 | How many minutes of downtime does a 99.9 percent SLO allow in 30 days? | Site Reliability Basics | Site Reliability Basics | 3 | yes | yes |
| 7 | Which pricing model suits fault-tolerant batch jobs? | Cloud Cost Optimization | Cloud Cost Optimization | 3 | yes | yes |
| 8 | Why should every cloud resource be tagged? | Cloud Cost Optimization | Cloud Cost Optimization | 4 | yes | yes |
| 9 | Why does the column order matter in a composite index? | Database Indexing Fundamentals | Database Indexing Fundamentals | 2 | yes | yes |
| 10 | Why can lower-casing a column in a filter prevent index usage? | Database Indexing Fundamentals | Database Indexing Fundamentals | 2 | yes | yes |
| 11 | How do I prevent SQL injection when building queries? | Secure Coding Checklist | Secure Coding Checklist | 2 | yes | yes |
| 12 | How should passwords be stored? | Secure Coding Checklist | Secure Coding Checklist | 3 | yes | yes |
| 13 | What is the role of the incident commander? | Incident Response Playbook | Incident Response Playbook | 1 | yes | yes |
| 14 | Why should a postmortem avoid blaming individuals? | Incident Response Playbook | Incident Response Playbook | 2 | yes | yes |
| 15 | Why are structured logs better than free text logs? | Observability: Logs, Metrics and Traces | Observability: Logs, Metrics and Traces | 4 | yes | yes |
| 16 | What is high cardinality in metrics labels and why is it a problem? | Observability: Logs, Metrics and Traces | Observability: Logs, Metrics and Traces | 2 | yes | yes |

## How to read these numbers (honest limits)

- **Optimistic by construction.** The corpus is tiny (8 documents, 27 chunks) and K=4 retrieves 4 of the 27 chunks,
  so a hit is likely even for a mediocre retriever. The K=1 row is the more telling one.
- **Authored by the same person who wrote the documents.** Questions reuse the vocabulary of the documents, and the
  Local embedder is purely lexical (hashed tokens, light stemming, stop words). It cannot match paraphrases or synonyms.
  A real semantic embedding model is expected to behave differently, better on paraphrases, and this repository has not measured it.
- **No negative cases.** Every question has an answer in the corpus, so the "I could not find relevant information" path
  is covered by unit and API tests but not by the dataset.
- **Retrieval, not generation.** `citedRate = 1.0` only says that the extractive generator always emits `[n]` markers.
  It would need a human or an LLM judge to say anything about the quality of answers from a generative model.
- **Not tuned on this dataset.** The tokenizer (stop words, suffix stripping) and the chunking defaults were not adjusted after
  seeing evaluation numbers. The dataset was run for the first time after two fixes found in a manual smoke test on a single question:
  the chunk overlap is now joined with a paragraph break instead of a space, and Markdown headings are no longer used as answer sentences.

## Real API session (Local provider, summarised)

```text
GET  /health                    -> 200 {"status":"ok","provider":"local"}
GET  /api/documents (seeded)    -> 8 documents, chunkCount [3,4,3,3,4,3,4,3]
POST /api/documents             -> 201 {"id":"f151bc88-...","title":"Scratch note","chunkCount":1}
POST /api/ask {"question":"Why use feature flags?","topK":2}
                                -> 200 provider "local"; answer: "Feature flags let teams merge unfinished work safely. [1]
                                   Incomplete features are hidden behind feature flags so the code can be merged without
                                   being visible to users. [2]"; citations: Scratch note (0.333), Continuous Integration and Delivery (0.294)
DELETE /api/documents/{id}      -> 204 ; second DELETE -> 404
POST /api/ask {"topK":99,...}   -> 400 {"title":"One or more validation errors occurred.","status":400,"errors":{"topK":["topK must be between 1 and 10."]}}
restart with Seed:Enabled=true  -> still 8 documents (seed is idempotent by title)
```

## Automated test suite

`dotnet test` on 2026-12-01: **167 tests, 0 failures** (Domain 41, Application 26, Infrastructure 49, Api 40, Architecture 11).
`dotnet build -warnaserror` finished with 0 warnings and 0 errors.

## Architecture test: negative control

`ArchitectureTests` reads each layer's `.csproj` (project references, packages, framework references) and also checks the
references compiled into each assembly. A project cycle cannot be used as a control because the compiler already rejects it,
so the control uses the violation that can really slip in, a forbidden package in the innermost layer:

1. Mutation: `GenAiDocsAssistant.Domain.csproj` got `<PackageReference Include="Microsoft.Data.Sqlite" Version="8.0.34" />`.
2. `dotnet test tests/GenAiDocsAssistant.Architecture.Tests` **failed** as expected:
   `Project_references_and_packages_follow_the_dependency_rule(layer: "Domain", ...)` reported
   `Expected: []  Actual: ["Microsoft.Data.Sqlite"]`.
3. Reverted with `git checkout -- src/GenAiDocsAssistant.Domain/GenAiDocsAssistant.Domain.csproj`; the Architecture suite passed again (11/11).

## Not exercised

The Bedrock adapters (`BedrockEmbeddingGenerator`, `BedrockAnswerGenerator`) compile and are covered by unit tests with a fake
`IAmazonBedrockRuntime`. They have **not been exercised against AWS** in this environment (no credentials were available), so
request/response formats, throttling behaviour, guardrail interaction and real latency are unverified.
