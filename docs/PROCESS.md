# How this was built

The project was developed with AI agents working under a specification, acceptance criteria and verification gates that I defined
and checked myself. This page records the process and what the reviews found, including what is still open. It states only what
was observed in this repository.

## Method

1. **Specification first.** Scope, layers, ports, API contract and limits were written before the code (see
   [ARCHITECTURE.md](ARCHITECTURE.md) and [API.md](API.md)). Each slice (domain and use cases, infrastructure, API, frontend,
   Docker and CI, documentation) had its own acceptance criteria.
2. **One slice at a time.** A slice was handed over with its goal, allowed scope and completion criteria. I checked the delivery
   against those criteria before opening the next slice.
3. **Gates before every commit.** `dotnet build -warnaserror`, `dotnet test`, the Angular tests and build, `prettier --check`,
   and an architecture test that reads the project files and compiled assemblies to enforce the dependency rule. The architecture
   test has a recorded negative control (see [EVALUATION.md](EVALUATION.md#architecture-test-negative-control)).
4. **Independent review.** A separate agent, given only the repository and no conclusions of mine, read it as a hiring engineer would,
   re-ran the build, the tests and the evaluation, and listed what a reader would doubt. Its findings drove the changes below.
5. **Run it for real.** The Docker stack is brought up and `scripts/smoke.sh` calls the live endpoints; the screenshots are captured
   from that running stack, not mocked.

## Review findings and status

| Finding | Status |
|---|---|
| Evaluation too easy: 16 of 16 on questions written in the documents' own words, no off-topic cases | Fixed: 8 paraphrases and 12 off-topic questions added; hit@1, MRR and refusal rate reported; failures shown and explained |
| Relevance cutoff at 0: off-topic questions got an answer with citations | Fixed: per-provider cutoff (`MinScoreByProvider`), Local `0.12`. Tuned on the sample dataset, which is stated in the docs |
| Screenshots said 8 documents but showed 9 | Fixed: recaptured from the Docker stack with exactly 8 |
| Web image rewrote `environment.ts` at build time | Fixed: the default production build uses relative URLs and works behind nginx unchanged |
| Duplicate document titles could be ingested twice | Fixed: rejected with 409 |
| Portuguese summary only at the end of the README | Fixed: moved to the top |
| Commit author metadata exposed a local address | Fixed: history rewritten to the public noreply address; the tree was verified identical |
| Evaluation numbers checked independently: build, 189 + 37 tests and both K runs reproduced exactly | Confirmed |
| Extractive answers can start mid-sentence or be off-topic while still counting as cited | **Open**: `citedRate` checks the marker only; answer quality is not scored automatically. For Ollama a manual review of 26 answers found 1 wrong and 1 embellished answer, both with a valid `[1]` (EVALUATION.md) |
| Bedrock adapter never run against AWS | **Resolved by replacement**: removed for cost; open-source adapter (Ollama) executed for real, with measured numbers and a manual review of the answers |
| Decision (2026-12-02): nothing paid in this project | Done: the paid-cloud provider code, tests, package and docs were deleted and replaced by a local open-source one behind the same ports; the Ollama adapter was run against the real server (timeouts and 429 only with a fake handler) |
| CI on GitHub | **Verified after publication** — [GitHub Actions](https://github.com/BersaneV/genai-docs-assistant/actions/runs/49374927166) passed the backend, Angular and Docker smoke jobs. |
| Local and Ollama cutoffs not validated outside the sample dataset | **Open**: listed in the roadmap |

## What this process does not prove

- It does not prove the answers are correct: answer faithfulness is not scored.
- It does not prove behaviour beyond one small local model (`qwen2.5:1.5b`) and one embedding model on 8 short documents.
- Passing tests show that the checks I wrote pass, not that no other defect exists.
