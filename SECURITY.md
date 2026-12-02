# Security policy

This is a portfolio project, not a hardened product.

- **Report a vulnerability** privately through GitHub's "Report a vulnerability" (Security tab) on this repository.
  Please do not open a public issue with exploit details.
- **Known limit, out of scope:** the API has **no authentication or authorisation**. Anyone who can reach it can ingest, list,
  delete and query documents. Do not expose it to the internet as it is (see `docs/ARCHITECTURE.md`, "Known limits").
  The Docker Compose setup publishes the web port on the loopback interface only.
- No secrets belong in this repository. AWS credentials come from the AWS SDK credential chain (environment or profile);
  if you find a committed secret, report it as above.
