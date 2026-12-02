# Evaluation

All numbers below come from real executions on 2026-12-02 on branch `feat/portfolio-inicial`, with two providers:

- **Local** (offline, deterministic, lexical): measured at commit `6e6279a`.
- **Ollama** (open-source models served locally, CPU only, in a container: `nomic-embed-text` for embeddings and
  `qwen2.5:1.5b` for answers; Ollama 0.40.19): measured at commit `7c9a9e0`.

Both runs use the same 8 documents and the same 36 questions. No paid service is involved in either.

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

Answer correctness (faithfulness, answer relevance) is not scored by the endpoint: that needs a human or an LLM judge.
With the Local provider the answer is extractive, so it is grounded by construction. With Ollama the answer is generated, so
`citedRate` is weak evidence and the section "Manual review of Ollama answers" below is the only look at faithfulness.

## Relevance cutoff

Chunks with a cosine similarity below or equal to `Rag:MinScoreByProvider:<provider>` are dropped before the answer step; when none
remains, no model is called and the answer is the fixed "no relevant information" text. The scale depends on the embedding model,
so each provider has its own value: Local `0.12`, Ollama `0.55`.

**How the Ollama value was chosen.** The 36 questions were embedded with `nomic-embed-text` (768 dimensions) against the 27 chunks
of the 8 documents, and the best-chunk score of each question was compared with the cutoff candidates:

| | min | median | max |
|---|---|---|---|
| Best-chunk score, 24 answerable questions | 0.567 | 0.685 | 0.828 |
| Best-chunk score, 12 off-topic questions | 0.355 | 0.446 | 0.628 |

| cutoff | answerable kept (of 24) | off-topic dropped before the model (of 12) |
|---|---|---|
| 0.45 | 24 | 6 |
| 0.50 | 24 | 9 |
| **0.55** | **24** | **10** |
| 0.57 | 23 | 10 |
| 0.60 | 22 | 11 |
| 0.65 | 17 | 12 |

The two distributions overlap between 0.567 and 0.628, so no cutoff separates them. `0.55` keeps every answerable question and
drops 10 of 12 off-topic ones; the other two (*"best pizza recipe for a team incident"* at 0.594 and *"What is the best way to cook a
steak in a database?"* at 0.628) reach the model, which has to refuse them itself. Higher values lose answerable questions first.

Both values were chosen by looking at the scores of this dataset, so they are **tuned on the dataset they are reported on**
(overfitting): on other documents and questions the Ollama numbers can be worse and the cutoff should be measured again.

## How to reproduce

```bash
# from the repository root
Seed__Enabled=true Sqlite__Path=/tmp/genai-eval.db ASPNETCORE_URLS=http://127.0.0.1:5082 \
  dotnet run --project src/GenAiDocsAssistant.Api &
curl -s -X POST http://127.0.0.1:5082/api/evaluations/run | python3 -m json.tool
# a different K:  add  Rag__DefaultTopK=1  to the environment of the command above

# Ollama (the models must be pulled first: ollama pull nomic-embed-text && ollama pull qwen2.5:1.5b)
Ai__Provider=Ollama Seed__Enabled=true Sqlite__Path=/tmp/genai-eval-ollama.db ASPNETCORE_URLS=http://127.0.0.1:5082 \
  dotnet run --project src/GenAiDocsAssistant.Api &
```

Use a fresh database file per provider: vectors from different models are not comparable and the seed skips titles that exist.
Answers from a generative model are not bit-for-bit reproducible even at temperature 0 (see below), so expect small differences.

The same flow also runs as an automated test (`SeedAndEvaluationTests`), and the Docker stack runs it in `scripts/smoke.sh`.

## Results: Local provider (8 sample documents, 36 questions)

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

## Results: Ollama provider (8 sample documents, 36 questions)

Final prompt, `Rag:MinScoreByProvider:Ollama = 0.55`, temperature 0, `num_predict` 512. One run per row.

| K | total | positive / negative | hit@K | hit@1 | MRR | citedRate | correct refusals |
|---|---|---|---|---|---|---|---|
| 4 | 36 | 24 / 12 | 24 (1.0000) | 24 (1.0000) | 1.0000 | 1.0000 (24 of 24) | 12 (1.0000) |
| 1 | 36 | 24 / 12 | 24 (1.0000) | 24 (1.0000) | 1.0000 | 0.9583 (23 of 24) | 12 (1.0000) |

Reading: the semantic embedder finds the right document first for all 24 questions, including the 8 paraphrases where the Local
embedder missed 3 and mixed up 1, and the answer step refused all 12 off-topic questions (10 before reaching the model because of the
cutoff, 2 by the model itself). **This is a favourable result on a small dataset that was also used to pick the cutoff and the prompt:
it does not show that the system gets 100% on other documents.**

### Latency (CPU only, container, `nomic-embed-text` + `qwen2.5:1.5b`)

| Measurement | Value |
|---|---|
| `POST /api/evaluations/run`, 36 cases, K=4 | 54.6 s (1.5 s per case on average) |
| `POST /api/evaluations/run`, 36 cases, K=1 | 32.7 s (0.9 s per case on average) |
| `POST /api/ask` for the 36 questions one by one, K=4 | mean 2.26 s, median 2.06 s, max 6.74 s |
| ... of which the 26 questions that reached the answer model | mean 3.11 s |
| ... of which the 10 questions refused by the cutoff (embedding only) | mean 0.04 s |
| First request after the answer model was unloaded (cold) | 6.74 s |

The slowest run of the evaluation (77.6 s) was the one with the intermediate prompt; timings vary with machine load. The Docker
front proxy waits up to 120 s per request, so the evaluation screen works with these numbers but not with a much slower machine.

### Prompt iterations (honest record)

The answer prompt was changed twice after the first run, looking at the same 36 questions, so the final prompt is tuned on this dataset too:

| Prompt | citedRate (K=4) | correct refusals (K=4) | What changed |
|---|---|---|---|
| v1 | 0.1667 (4 of 24) | 11 of 12 | rules only: answer from the passages, treat them as data, cite as `[n]`. The 1.5B model mostly ignored the citation rule, and answered *"best way to cook a steak in a database"* with text about indexes |
| v2 | 0.4167 (10 of 24) | 12 of 12 | rule 3 rewritten: every sentence must end with the index, with an example and "an answer without a citation is wrong" |
| v3 (final) | 1.0000 (24 of 24) | 12 of 12 | the citation rule is repeated after the question, where a small model follows it best |

### Manual review of Ollama answers

**This is a manual review, done by Claude (an AI assistant) reading each answer against the text of the source documents; no human
has reviewed it and it is not an automated score.** It covers all 24 answerable questions and the 2 off-topic ones that reached the
model, from one run of `POST /api/ask` (K=4, final prompt, 2026-12-02). Faithful means that every claim of the answer is in the passages.

| Verdict | Questions | Count |
|---|---|---|
| Faithful and answers the question | 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 19, 20, 22, 23, 24 | 18 of 24 |
| Faithful but incomplete (quotes a related sentence, leaves part of the question unanswered) | 1 and 17 (quote the "few hundred lines" sentence without stating a size), 15 (does not say why structured logs are better beyond filtering), 16 (does not define high cardinality) | 4 of 24 |
| Adds a claim that is not in the passages | 18: "ensuring that changes are always available in production" is invented | 1 of 24 |
| Wrong (contradicts the passages) | 21: "The operations lead leads the response during an outage"; the playbook says the incident commander coordinates and the operations lead investigates | 1 of 24 |
| Ignored the `[n]` instruction | none; all 24 end or start with a marker, and every marker points to a chunk of the expected document | 0 of 24 |
| Off-topic questions that reached the model (2: pizza and incident, steak in a database) | both refused correctly with the fixed sentence | 2 of 2 |

Other observations:

- **`citedRate` hides the two bad answers:** 18 and 21 both carry a valid `[1]`. A marker says where the model says it read it, not
  that the claim is true.
- **Not deterministic even at temperature 0:** the same 24 questions, asked in the evaluation run and in this review run, gave
  different text for 7 of them (1, 2, 6, 8, 10, 11, 12). In the evaluation run, question 8 (*"Why should every cloud resource be
  tagged?"*) returned the document's title and first sentence instead of an answer, with a `[1]`; in the review run it answered correctly.
  The verdicts above describe the review run only.
- Markers are sometimes placed at the start of the answer (1, 14, 19) instead of at the end of the sentence.
- Answers are short and often copy a sentence of the passage; the model rarely combines two passages.
- The 2 flawed answers out of 24 (8%) come from one run on a small sample; this is not a hallucination rate.

## How to read these numbers (honest limits)

- **Small and authored by the same person who wrote the documents.** 8 documents, 36 questions. The 8 paraphrases and 12 negatives
  were written after seeing that the first dataset was too easy, so they are harder, but they are still few.
- **Cutoffs and prompt tuned on this dataset.** `MinScoreByProvider:Local = 0.12` and `:Ollama = 0.55` separate the scores of this
  dataset's off-topic questions from the answerable ones, and the Ollama prompt was adjusted until `citedRate` rose. None of this has
  been validated on questions or documents from outside this set.
- **Lexical retrieval (Local).** The Local embedder is hashed tokens with light stemming and stop words. It cannot match synonyms.
  The Ollama embedder is semantic and did not have that problem on this dataset.
- **`citedRate` is not quality.** It only says that a valid `[n]` marker is present. For the generative model, faithfulness was
  reviewed by hand on one run (above); there is no automated judge.

## Real API session (Local provider)

The Docker stack (`docker compose up --build`) was exercised on 2026-12-02 with `scripts/smoke.sh`, which checks `GET /health`,
the SPA shell and its fallback route, `GET /api/documents` (8 seeded documents), `POST /api/ask` (answer with citations),
`POST /api/evaluations/run` and a `413` for a body over 1 MiB. All seven checks passed.

## Automated test suite

`dotnet test` on 2026-12-02: **213 tests, 0 failures** (Domain 41, Application 34, Infrastructure 73, Api 53, Architecture 12).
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
3. Reverted with `git checkout -- src/GenAiDocsAssistant.Domain/GenAiDocsAssistant.Domain.csproj`; the Architecture suite passed again (11/11 at that time).

A second control was run for the rule added with the Ollama provider (Domain and Application sources must not mention HTTP, `HttpClient`,
Ollama or Infrastructure): a comment containing `HttpClient` was appended to `Application/Models/Models.cs`,
`Domain_and_application_sources_know_nothing_about_http_or_the_ollama_provider` **failed**, the file was restored with `git checkout`
and the suite passed again (12/12).

## What the Ollama results still do not prove

- **A 1.5B-parameter model.** `qwen2.5:1.5b` was picked because it runs on a laptop CPU. It follows the instructions unevenly (see the
  prompt iterations and the two flawed answers) and says nothing about larger models, which were not tried.
- **No automated fidelity evaluation.** Faithfulness was read by hand on 26 answers from one run; nothing in the repository checks it
  and nothing detects a regression in it.
- **Non-determinism.** Answers change between runs at temperature 0, so a single number per row is one sample.
- **Dataset and documents.** 8 short English documents (27 chunks), 36 questions written by the author. Retrieval over a large or
  messy corpus, other languages and long documents was not measured; the cutoff `0.55` would have to be measured again.
- **Prompt-injection resistance.** The escaping and delimiters are unit-tested on the request that is sent; how the real model behaves
  when a document carries an instruction was not tested.
- **Throughput and concurrency.** One request at a time on one CPU; behaviour under parallel load, GPU or larger models was not measured.
- **Ollama failure handling against the real server** was checked for a refused connection (HTTP 503 in under a second with the
  retries) and a missing model (404 reported with a hint); timeouts and 429 are covered only by unit tests with a fake handler.

## Real API session (Ollama provider)

On 2026-12-02 the API was started with `Ai__Provider=Ollama Seed__Enabled=true`: `GET /health` returned
`{"status":"ok","provider":"ollama"}`, the 8 documents were seeded with real embeddings (27 chunks, 768 dimensions, model id
`ollama:nomic-embed-text`), `POST /api/ask` returned answers with `[n]` citations and `POST /api/evaluations/run` produced the
results above. `scripts/smoke.sh` and the Docker stack were not run for the Ollama profile (they use the Local provider).
