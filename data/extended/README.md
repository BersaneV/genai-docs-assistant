# When more retrieval hits mean fewer correct refusals

The local lexical provider ran through the .NET API on ten documents. Each run used a fresh SQLite database, a 120-character overlap, top four chunks and a 0.12 cutoff. Cases 1–36 are the original development set. The next 64 include 42 more questions on the original corpus, 12 on two new documents and ten unrelated questions. This is an authored extension, not a blinded independent sample. All runs index the two new documents, so the original eight-document scores are not directly comparable.

| Max characters | Hit@1 | Hit@4 | MRR | Correct refusals | New positives hit | New negatives refused |
|---|---|---|---|---|---|---|
| [400](local-400.json) | 69/78 | 73/78 | 0.91 | 14/22 | 51/54 | 8/10 |
| [800](local-800.json) | 65/78 | 71/78 | 0.87 | 19/22 | 51/54 | 9/10 |
| [1200](local-1200.json) | 63/78 | 66/78 | 0.827 | 18/22 | 46/54 | 9/10 |

The 400-character setting gained two positive hits over 800 but lost five correct refusals. The 800-character setting missed the continuous delivery paraphrase despite a relevant source. A retriever can also return the right document without finding an answer in its selected passage. Neither a hit nor a citation guarantees answer quality. This experiment leaves application defaults unchanged.

Run from the repository root with .NET 8, Bash and curl. Each JSON link above omits generated answers and retains case-level retrieval, refusal and citation data.

```bash
for size in 400 800 1200; do
  SIZE=$size bash scripts/eval-extended.sh > "results-$size.json"
done
```

The comparison measures offline retrieval only. No Ollama, paid API or remote corpus was used. Future comparisons should hold new questions apart from tuning and score citation support separately.
