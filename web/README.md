# Web frontend

Angular app (standalone components, signals, lazy routes) for the API in [../docs/API.md](../docs/API.md). Screens: Documents, Ask, Evaluation.

```bash
npm ci
npm start          # http://localhost:4200, /api and /health proxied to http://localhost:5080 (proxy.conf.json)
npm test -- --watch=false
npm run build      # production build in dist/
```

Start the API first (see the root README). The API base URL comes from `src/environments`: empty in development (proxy, no CORS),
`http://localhost:5080` in the production build; change it for your deployment and add the front's origin to the API's
`Cors__AllowedOrigins__0`.

With Docker (`docker compose up --build` at the repository root) nginx serves the build and proxies `/api` and `/health` to the API, so the image is
built with the relative-URL environment (`web/Dockerfile` copies `environment.development.ts` over `environment.ts`); see `nginx.conf`.

Layout: `src/app/core` (typed API client, error interceptor, base URL), `src/app/features` (one folder per screen),
`src/app/shared` (alert, loading, empty state).
