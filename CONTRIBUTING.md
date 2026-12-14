# Contributing

Start from a clean branch and describe a reproducible question or user action. Include the expected behaviour, the actual result, the provider and the smallest synthetic document that shows the problem. Do not attach private documents, database files or model credentials.

## Choose checks for the change

- Backend: install the .NET 8 SDK, run `dotnet build -warnaserror` and `dotnet test` from the root. Keep the domain independent of the persistence and AI adapters.
- Web: use Node 22 or 24. From `web/` run `npm ci`, `npm run format:check`, `npx ng test --watch=false` and `npm run build`.
- Retrieval: follow the [evaluation protocol](data/extended/RETRIEVAL.md). Report hits and refusals separately. Preserve the original cases and label any tuning set.
- Full stack: in a disposable checkout run `docker compose up -d --build --wait`, then `bash scripts/smoke.sh`. Run `docker compose down` to stop it.

For a pull request, list changed behaviour, tests run, failures or skipped checks and any re-indexing needed. Include a screenshot for visible UI changes. Keep generated results separate from source data.

[Development guide](DEVELOPMENT.md) · [Security notes](SECURITY.md)
