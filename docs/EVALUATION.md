# Evaluation

All numbers below come from real executions on 2026-12-02 (commit `6e6279a`, branch `feat/portfolio-inicial`),
with the **Local** provider, fully offline. Nothing in this document was measured against Amazon Bedrock.

## What is measured

`POST /api/evaluations/run` runs every case of `data/eval/dataset.json` through the same path as `POST /api/ask`
(embed the question, retrieve top-K chunks, generate the answer) against the documents that are **currently indexed**.
The dataset has two kinds of cases:

- **Positive** (24): a question and the document that must be retrieved. 16 reuse the vocabulary of the documents and 8 are paraphrases.
- **Negative** (12): off-topic questions with no answer in the corpus; the system must answer "no relevant information".

| Metric | Definition |
|---|---|
| `hitAtK` / `hitRate` | Positive cases whose expected document is among the documents of the K retrieved chunks, and that count divided by `positiveTotal`. K is `Rag:DefaultTopK` (default 4). |
| `hitAt1` / `hitRateAt1` | Positive cases whose expected document is the first retrieved one. |
| `mrr` | Mean reciprocal rank (1 / rank of the expected document, 0 on a miss) over the positive cases. |
| `citedRate` | Share of answers (positive cases) that contain a marker `[n]` where `n` is the index of a passage actually returned. It checks that the answer points at its sources; it does **not** check that the answer is correct. |
| `correctRefusals` / `refusalRate` | Negative cases answered with "no relevant information", and that count divided by `negativeTotal`. |

Answer correctness (faithfulness, answer relevance) is not scored: that needs a human or an LLM judge and is out of scope
for the offline provider. With the Local provider the answer is extractive, so it is grounded by construction.

## Relevance cutoff

Chunks with a cosine similarity below `Rag:MinScoreByProvider:<provider>` are dropped before the answer step; when none remains,
no model is called and the answer is the fixed "no relevant information" text. The Local value is `0.12`; the Bedrock value is `0.0`
because that scale has not been measured. The Local value was chosen by looking at the scores of this dataset, so it is **tuned on
the dataset it is reported on** (see the limits below).

## How to reproduce

```bash
# from the repository root
Seed__Enabled=true Sqlite__Path=/tmp/genai-eval.db ASPNETCORE_URLS=http://127.0.0.1:5082 \
  dotnet run --project src/GenAiDocsAssistant.Api &
curl -s -X POST http://127.0.0.1:5082/api/evaluations/run | python3 -m json.tool
# a different K:  add  Rag__DefaultTopK=1  to the environment of the command above
```

The same flow also runs as an automated test (`SeedAndEvaluationTests`), and the Docker stack runs it in `scripts/smoke.sh`.

## Results (Local provider, 8 sample documents, 36 questions)

| K | total | positive / negative | hit@K | hit@1 | MRR | citedRate | correct refusals |
|---|---|---|---|---|---|---|---|
| 4 | 36 | 24 / 12 | 20 (0.8333) | 18 (0.7500) | 0.7917 | 0.8750 | 10 (0.8333) |
| 1 | 36 | 24 / 12 | 18 (0.7500) | 18 (0.7500) | 0.7500 | 0.8750 | 10 (0.8333) |

Reading: with K=4 the expected document is among the retrieved ones for 20 of 24 answerable questions and first for 18 of 24;
10 of 12 off-topic questions are refused. The earlier 16-question version of this dataset (all questions in the documents' own
words, no negatives) scored 16 of 16 at K=4; adding paraphrases and off-topic questions is what lowered the numbers.

### Failures at K=4 (6 of 36), with the cause

- 3 paraphrases dropped to *nothing retrieved* because no chunk reached the cutoff (*"Explain the distinction between delivering
  continuously and deploying continuously"*, *"What can I do to stop attackers injecting SQL into my queries?"*, *"Which cloud purchasing
  option is cheapest for interruptible workloads?"*): the Local embedder is lexical and cannot match synonyms.
- 1 paraphrase retrieved the wrong document (*"How should user passwords be hashed and saved?"* returned *Site Reliability Basics*).
- 2 off-topic questions were answered because they share words with a document (*"best pizza recipe for a team incident"* matched
  *Incident Response Playbook*; *"How do I change a flat tire on my bicycle?"* matched *Code Review Best Practices*).

### Per case (K = 4 run)

| # | Question | Expected document | First retrieved document | Distinct documents retrieved | Rank | Result | Cited |
|---|---|---|---|---|---|---|---|
| 1 | How small should a pull request be so reviewers can examine it carefully? | Code Review Best Practices | Code Review Best Practices | 2 | 1 | hit | yes |
| 2 | What does the nit prefix mean in a review comment? | Code Review Best Practices | Code Review Best Practices | 1 | 1 | hit | yes |
| 3 | What is the difference between continuous delivery and continuous deployment? | Continuous Integration and Delivery | Continuous Integration and Delivery | 1 | 1 | hit | yes |
| 4 | How does a canary release work? | Continuous Integration and Delivery | Site Reliability Basics | 2 | 2 | hit | yes |
| 5 | What is an error budget and what happens when it is exhausted? | Site Reliability Basics | Site Reliability Basics | 1 | 1 | hit | yes |
| 6 | How many minutes of downtime does a 99.9 percent SLO allow in 30 days? | Site Reliability Basics | Site Reliability Basics | 1 | 1 | hit | yes |
| 7 | Which pricing model suits fault-tolerant batch jobs? | Cloud Cost Optimization | Cloud Cost Optimization | 1 | 1 | hit | yes |
| 8 | Why should every cloud resource be tagged? | Cloud Cost Optimization | Cloud Cost Optimization | 1 | 1 | hit | yes |
| 9 | Why does the column order matter in a composite index? | Database Indexing Fundamentals | Database Indexing Fundamentals | 1 | 1 | hit | yes |
| 10 | Why can lower-casing a column in a filter prevent index usage? | Database Indexing Fundamentals | Database Indexing Fundamentals | 1 | 1 | hit | yes |
| 11 | How do I prevent SQL injection when building queries? | Secure Coding Checklist | Secure Coding Checklist | 2 | 1 | hit | yes |
| 12 | How should passwords be stored? | Secure Coding Checklist | Secure Coding Checklist | 3 | 1 | hit | yes |
| 13 | What is the role of the incident commander? | Incident Response Playbook | Incident Response Playbook | 1 | 1 | hit | yes |
| 14 | Why should a postmortem avoid blaming individuals? | Incident Response Playbook | Incident Response Playbook | 1 | 1 | hit | yes |
| 15 | Why are structured logs better than free text logs? | Observability: Logs, Metrics and Traces | Observability: Logs, Metrics and Traces | 1 | 1 | hit | yes |
| 16 | What is high cardinality in metrics labels and why is it a problem? | Observability: Logs, Metrics and Traces | Observability: Logs, Metrics and Traces | 2 | 1 | hit | yes |
| 17 | What size should a code change be to get a thorough review? | Code Review Best Practices | Code Review Best Practices | 3 | 1 | hit | yes |
| 18 | Explain the distinction between delivering continuously and deploying continuously | Continuous Integration and Delivery | (nothing retrieved) | 0 | - | MISS | no |
| 19 | How should user passwords be hashed and saved? | Secure Coding Checklist | Site Reliability Basics | 1 | - | MISS | yes |
| 20 | What can I do to stop attackers injecting SQL into my queries? | Secure Coding Checklist | (nothing retrieved) | 0 | - | MISS | no |
| 21 | Who leads the response during an outage? | Incident Response Playbook | Incident Response Playbook | 2 | 1 | hit | yes |
| 22 | What does it mean when a service burns through its allowed unreliability? | Site Reliability Basics | Site Reliability Basics | 1 | 1 | hit | yes |
| 23 | Which cloud purchasing option is cheapest for interruptible workloads? | Cloud Cost Optimization | (nothing retrieved) | 0 | - | MISS | no |
| 24 | Why do JSON log lines make debugging easier? | Observability: Logs, Metrics and Traces | Continuous Integration and Delivery | 3 | 2 | hit | yes |
| 25 | best pizza recipe for a team incident | (none: should refuse) | Incident Response Playbook | 1 | - | ANSWERED | yes |
| 26 | What is the capital of France? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 27 | How do I train a neural network for image classification? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 28 | Who won the football world cup in 2018? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 29 | What is the recommended dosage of ibuprofen for adults? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 30 | How do I bake sourdough bread at home? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 31 | Which pizza topping goes best with a postmortem meeting? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 32 | How do I change a flat tire on my bicycle? | (none: should refuse) | Code Review Best Practices | 1 | - | ANSWERED | yes |
| 33 | What is the plot of the movie Inception? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 34 | What is the weather forecast for tomorrow in London? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 35 | Where can I buy cheap flights to Tokyo? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |
| 36 | What is the best way to cook a steak in a database? | (none: should refuse) | (nothing retrieved) | 0 | - | refused | no |

## How to read these numbers (honest limits)

- **Small and authored by the same person who wrote the documents.** 8 documents, 36 questions. The 8 paraphrases and 12 negatives
  were written after seeing that the first dataset was too easy, so they are harder, but they are still few.
- **Cutoff tuned on this dataset.** `MinScoreByProvider:Local = 0.12` separates the scores of this dataset's off-topic questions from
  the answerable ones. It has not been validated on questions from outside this set.
- **Lexical retrieval.** The Local embedder is hashed tokens with light stemming and stop words. It cannot match synonyms; a real
  semantic embedding model is expected to behave differently, better on paraphrases, and this repository has not measured it.
- **Retrieval, not generation.** `citedRate` only says that the extractive generator emits `[n]` markers. It would need a human or an
  LLM judge to say anything about the quality of answers from a generative model.

## Real API session (Local provider)

The Docker stack (`docker compose up --build`) was exercised on 2026-12-02 with `scripts/smoke.sh`, which checks `GET /health`,
the SPA shell and its fallback route, `GET /api/documents` (8 seeded documents), `POST /api/ask` (answer with citations),
`POST /api/evaluations/run` and a `413` for a body over 1 MiB. All seven checks passed.

## Automated test suite

`dotnet test` on 2026-12-02: **189 tests, 0 failures** (Domain 41, Application 34, Infrastructure 53, Api 50, Architecture 11).
`dotnet build -warnaserror` finished with 0 warnings and 0 errors. The Angular suite has **37 tests** (`npx ng test`), and the web build
and `npm run format:check` pass.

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
