# Web frontend

Angular app (standalone components, signals, lazy routes) for the API in [../docs/API.md](../docs/API.md). Screens: Documents, Ask, Evaluation.

```bash
npm ci
npm start          # http://localhost:4200, /api and /health proxied to http://localhost:5080 (proxy.conf.json)
npm test -- --watch=false
npm run build      # production build in dist/
npm run format:check   # prettier --check on src/
```

Start the API first (see the root README). The API base URL comes from `src/environments`: empty (relative URLs, same origin) in both development and the production
build, so the front must be served from the same origin as `/api` (the dev-server proxy, or nginx in Docker). To call an API on another
origin instead, set `apiBaseUrl` in `src/environments/environment.ts` (for example `'https://api.example.com'`) and add the front's origin
to the API's `Cors__AllowedOrigins__0`.

With Docker (`docker compose up --build` at the repository root) nginx serves the build and proxies `/api` and `/health` to the API, so the default production
build (relative URLs) works unchanged; see `nginx.conf`.

Layout: `src/app/core` (typed API client, error interceptor, base URL), `src/app/features` (one folder per screen),
`src/app/shared` (alert, loading, empty state).
