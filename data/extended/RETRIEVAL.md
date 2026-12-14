# Retrieval and citation experiments

## Design

All runs use a new SQLite index with eight original documents and two extra ones, 800-character chunks, 120-character overlap and four returned passages. The first 36 cases calibrate a strict threshold for each configuration on a 0.01 grid. The objective is the mean of positive hit rate and correct abstention rate. Ties favor the lowest cutoff. Cases 37–100 score the resulting configurations on 54 positives and 10 negatives. These authored cases appeared in the earlier chunk experiment, so they are not a blind external sample.

Vector uses cosine. Hybrid scores every eligible chunk with 75% cosine and 25% coverage of distinct stemmed query terms. With no useful terms it retains cosine. HybridReranked takes up to twelve candidates, filters by threshold, prioritizes one passage per document and fills remaining slots in score order. This is a diversity heuristic, not a neural cross-encoder. Indexing and search remain in memory for small corpora with SQLite persistence. Do not extrapolate throughput to a large collection.

## Measured results

| Embedder | Ranking | Cutoff | Hit@1 /54 | Hit@4 /54 | MRR | Abstain /10 | p50 / p95 ms |
|---|---|---:|---:|---:|---:|---:|---|
| local | Vector | 0.19 | 39 | 40 | 0.7315 | 10 | 1.05 / 2.39 |
| local | Hybrid | 0.16 | 51 | 53 | 0.963 | 9 | 2.36 / 4.31 |
| local | HybridReranked | 0.16 | 51 | 53 | 0.963 | 9 | 2.4 / 4.84 |
| qwen3-embedding:0.6b | Vector | 0.38 | 51 | 51 | 0.9444 | 10 | 15.37 / 19.92 |
| qwen3-embedding:0.6b | Hybrid | 0.36 | 53 | 53 | 0.9815 | 10 | 16.25 / 20.88 |
| qwen3-embedding:0.6b | HybridReranked | 0.36 | 53 | 53 | 0.9815 | 10 | 15.97 / 20.34 |
| mxbai-embed-large:latest | Vector | 0.57 | 45 | 49 | 0.8704 | 10 | 20.39 / 36.26 |
| mxbai-embed-large:latest | Hybrid | 0.48 | 51 | 51 | 0.9444 | 10 | 21.18 / 38.5 |
| mxbai-embed-large:latest | HybridReranked | 0.48 | 51 | 51 | 0.9444 | 10 | 21.15 / 37.97 |

Latency uses nearest ranks over 64 warm queries on a Mac with concurrent workloads. Embedding and full SQLite search times are shared per query across the three strategies. Ranking time includes a zero-cutoff selection for timing only. The reported metrics apply each learned threshold **before** diversity selection. No answer generation is timed here. Hit@1 and MRR use distinct document titles. The [report](compare.json) includes one-based failed case numbers. The embeddings saw identical raw text without model-specific query prefixes.

The best observed configuration was Qwen3 hybrid. Diversity changed no aggregate scores here. Its additional sources may displace useful passages from the best document. It stays optional. The default remains Vector. Thresholds apply to this corpus only.

## Citation check through the API

With Qwen3 embeddings, Hybrid at 0.36 and Granite 4 3B, cases 79–90 cover 12 questions about the two new documents. Eleven returned the expected fact with a marker referencing the expected document. Case 86 (“How long is the loan period?”) returned no passages even though the handbook specifies twenty-one days. This failure precedes generation. All ten unrelated cases 91–100 were refused. The scripted checks test target text and citation destinations. They cannot establish entailment for arbitrary answers. The author reviewed these short answers against the two fixtures. The trial reuses evaluation cases, so this is a diagnostic and not a separate quality estimate.

[Full answers and source titles](citations.json) · [Print handbook](extra/print.md) · [Lending rules](extra/library.md)

## Reproduce

Run at repository root with .NET 8, Python 3, curl and Ollama on loopback. The recorded Ollama model IDs start with ac6da0dfba84 (Qwen3), 468836162de7 (MXBAI) and 89962fcc7523 (Granite). Tags may change. Models must already be installed. No application database is reused.

```bash
dotnet build tools/Compare -c Release
dotnet run --no-build -c Release --project tools/Compare > comparison.json
bash scripts/citation-trial.sh > trial.json
```

For an offline smoke check append `-- local` to the dotnet run command. To update the Angular snapshot after reviewing a complete report, replace data/extended/compare.json, run `python3 scripts/export-comparison.py` then `cd web && npx prettier --write src/app/features/evaluation/recorded.ts`. The UI displays a static comparison, independent of the user's live data.
