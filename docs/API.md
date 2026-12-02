# API contract

Base URL in local development: `http://localhost:5080` (set with `ASPNETCORE_URLS`). JSON is `camelCase`.
All requests with a body must send `Content-Type: application/json`. In `Development` the OpenAPI document is served at
`/swagger/v1/swagger.json` and the UI at `/swagger`.

## Endpoints

| Method | Path | Success | Rate-limit policy |
|---|---|---|---|
| GET | `/health` | 200 | none |
| POST | `/api/documents` | 201 | `default` |
| GET | `/api/documents` | 200 | `default` |
| DELETE | `/api/documents/{id}` | 204 | `default` |
| POST | `/api/ask` | 200 | `ai` |
| POST | `/api/evaluations/run` | 200 | `ai` |

### GET /health

```json
{ "status": "ok", "provider": "local" }
```

`provider` is `local` or `ollama` (the value of `Ai:Provider`, lower-cased).

### POST /api/documents

Request:

```json
{ "title": "Site Reliability Basics", "content": "Full text of the document..." }
```

| Field | Rules |
|---|---|
| `title` | required, not blank, at most 200 characters after trimming |
| `content` | required, not blank, at most 100 000 characters |

`201 Created` (no `Location` header; there is no `GET /api/documents/{id}`):

```json
{ "id": "1840d603-abd0-45c6-af3e-1b336140c399", "title": "Site Reliability Basics", "chunkCount": 4 }
```

A document whose title already exists (compared ignoring case and surrounding spaces) is rejected with 409.

Errors: 400 (validation, or content without indexable text), 409 (duplicate title), 413, 429, 503 (Ollama only: embedding call failed).

### GET /api/documents

`200 OK`, ordered by `createdAt` ascending:

```json
[
  { "id": "1840d603-abd0-45c6-af3e-1b336140c399", "title": "Site Reliability Basics", "chunkCount": 4, "createdAt": "2026-12-02T01:03:36.365184+00:00" }
]
```

`createdAt` is an ISO 8601 timestamp in UTC.

### DELETE /api/documents/{id}

`{id}` is a GUID. `204 No Content` on success (the document and its chunks are removed).
`404` (`application/problem+json`) when the id does not exist, including when it is not a GUID.

### POST /api/ask

Request:

```json
{ "question": "What is an error budget?", "topK": 4 }
```

| Field | Rules |
|---|---|
| `question` | required, not blank, at most 1 000 characters |
| `topK` | optional integer 1..10; default is `Rag:DefaultTopK` (4) |

`200 OK`:

```json
{
  "answer": "The error budget is the amount of unreliability the SLO allows. [1] While budget remains, the team can ship changes and run experiments. [1]",
  "provider": "local",
  "citations": [
    {
      "documentId": "1840d603-abd0-45c6-af3e-1b336140c399",
      "title": "Site Reliability Basics",
      "chunkIndex": 1,
      "snippet": "...## Error budgets\n\nThe error budget is the amount of unreliability the SLO allows. An SLO of 99.9 percent...",
      "score": 0.309
    }
  ]
}
```

- `citations` lists the retrieved passages **in ranking order**. In `answer`, `[n]` refers to `citations[n - 1]`.
  Not every citation has to be referenced by a marker.
- `score` is the cosine similarity of the chunk with the question (higher is better).
- `snippet` is the beginning of the chunk, at most 240 characters followed by `...` when truncated.
- When no chunk reaches the cutoff `Rag:MinScoreByProvider:<provider>` (Local `0.12`, Ollama `0.55`), no model is called and the response is
  `"answer": "I could not find relevant information about this question in the indexed documents."` with `"citations": []`.

Errors: 400 (validation), 413, 429 (rate limit, or the provider answered 429), 503 (provider unavailable).

### POST /api/evaluations/run

No body. Runs `data/eval/dataset.json` against the documents currently indexed (use `Seed:Enabled=true` to load the sample
documents first), with K = `Rag:DefaultTopK`. A dataset case is `{"question", "expectedDocument"}` (positive) or
`{"question", "expectRefusal": true}` (negative: the system must answer "no relevant information").

`200 OK` (values from a real run, abbreviated):

```json
{
  "total": 36, "k": 4, "positiveTotal": 24, "negativeTotal": 12,
  "hitAtK": 20, "hitRate": 0.8333, "hitAt1": 18, "hitRateAt1": 0.75, "mrr": 0.7917,
  "citedRate": 0.875, "correctRefusals": 10, "refusalRate": 0.8333,
  "cases": [
    {
      "question": "How small should a pull request be so reviewers can examine it carefully?",
      "expectedDocument": "Code Review Best Practices",
      "expectRefusal": false,
      "retrievedDocuments": ["Code Review Best Practices", "Observability: Logs, Metrics and Traces"],
      "hit": true,
      "rank": 1,
      "refused": false,
      "cited": true,
      "answer": "Small pull requests are reviewed faster and more carefully. [1] ..."
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `total` / `positiveTotal` / `negativeTotal` | number of cases, and how many are answerable / off-topic |
| `k` | K used for retrieval |
| `hitAtK` / `hitRate` | **count** of positive cases whose expected document is among `retrievedDocuments`, and `hitAtK / positiveTotal` (0 when `positiveTotal` is 0) |
| `hitAt1` / `hitRateAt1` | positive cases whose expected document is ranked first, and the rate |
| `mrr` | mean reciprocal rank over the positive cases |
| `citedRate` | share of positive-case answers with a valid `[n]` marker (1 <= n <= number of citations) |
| `correctRefusals` / `refusalRate` | negative cases answered with "no relevant information", and the rate over `negativeTotal` |
| `cases[].retrievedDocuments` | distinct titles of the retrieved chunks, in ranking order |
| `cases[].rank` | 1-based position of the expected document; `null` on a miss or a negative case |
| `cases[].refused` / `cases[].cited` | the answer was "no relevant information" / it has a valid marker |

The metrics beyond `hitAtK`, `hitRate` and `citedRate` were added after the first version, together with negative cases. The endpoint runs one ask per case, so with Ollama it takes minutes on a CPU (the request stays open until the last case finishes; a reverse proxy needs a read timeout above that); it shares the strict `ai` rate limit. Errors: 429, 503, 500 if the dataset file is missing or invalid.

## Errors

Errors use RFC 7807 `application/problem+json`.

Validation (400):

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "topK": ["topK must be between 1 and 10."] }
}
```

Other errors have `status`, `title` and, for domain and provider errors, a constant `detail`. Titles produced by the framework (for example `Bad Request`, `Not Found`, `Unsupported Media Type`) follow the ASP.NET Core defaults and may differ slightly between environments, so clients should rely on `status`:

| Status | When | `title` |
|---|---|---|
| 400 | validation; missing body; malformed JSON; domain rule violated | `One or more validation errors occurred.` / `Bad Request` (malformed JSON or missing body, framework text) / `Invalid request` |
| 409 | a document with the same title already exists | `Document title already exists` |
| 404 | unknown document id or unknown route | `Document not found` / `Not Found` |
| 413 | body larger than `Limits:MaxRequestBodyBytes` (default 1 048 576) | `Request body too large` |
| 415 | body not sent as `application/json` | `Unsupported Media Type` |
| 429 | rate limit exceeded (has `Retry-After`) or the AI provider is throttling | `Too many requests` / `The AI provider is throttling requests` |
| 500 | unexpected error (no exception details returned) | `An error occurred while processing your request.` |
| 503 | the AI provider is unavailable (timeout, service, access or network error) | `The AI provider is unavailable` |

Rate limits (fixed window per client IP): `RateLimit:PermitLimit` (default 60) per `RateLimit:WindowSeconds` (default 60) for the
`default` policy, `RateLimit:AiPermitLimit` (default 20) for the `ai` policy.

## Configuration reference

Keys are read from `appsettings.json`, then environment variables (`__` replaces `:`). See `.env.example`.

| Key | Default | Notes |
|---|---|---|
| `Ai:Provider` | `Local` | `Local` or `Ollama` |
| `Sqlite:Path` | `genai-docs.db` | relative to the working directory |
| `Seed:Enabled` / `Seed:Path` | `false` / `data/sample-docs` | relative paths resolve against the application directory |
| `Evaluation:DatasetPath` | `data/eval/dataset.json` | same resolution rule |
| `Rag:ChunkSize` / `Rag:ChunkOverlap` | `800` / `120` | characters; overlap must be smaller than size |
| `Rag:DefaultTopK` | `4` | |
| `Rag:MinScoreByProvider:Local` / `:Ollama` | `0.12` / `0.55` | similarity cutoff per provider; both values were tuned on the sample dataset (see EVALUATION.md) |
| `Limits:MaxRequestBodyBytes` | `1048576` | |
| `RateLimit:PermitLimit` / `AiPermitLimit` / `WindowSeconds` | `60` / `20` / `60` | |
| `Cors:AllowedOrigins` | `[]` | e.g. `Cors__AllowedOrigins__0=http://localhost:4200` |
| `Ollama:BaseUrl` | `http://127.0.0.1:11434` | absolute http or https URL of the Ollama server |
| `Ollama:EmbeddingModel` / `AnswerModel` | `nomic-embed-text` / `qwen2.5:1.5b` | must be pulled in Ollama; the embedding model name is part of the stored vector's model id |
| `Ollama:TimeoutSeconds` / `MaxRetries` / `MaxOutputTokens` / `Temperature` | `120` / `2` / `512` / `0` | timeout per attempt; extra attempts; `num_predict`; sampling temperature |
| `Ollama:RetryDelayMilliseconds` | `250` | base pause between attempts, multiplied by the attempt number |
