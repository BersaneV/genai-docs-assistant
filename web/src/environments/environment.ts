// Production build (default): empty base URL = relative URLs, i.e. the API is reached on the same origin as the front.
// The Docker image serves the build with nginx, which proxies /api and /health to the API (see nginx.conf), so no CORS.
// To call an API on another origin, set apiBaseUrl here (for example 'https://api.example.com') and list the front's
// origin in the API's Cors__AllowedOrigins__0.
export const environment = {
  apiBaseUrl: '',
};
