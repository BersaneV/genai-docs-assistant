# Debian (glibc) rather than Alpine for the build stage: musl's resolver failed with EAI_AGAIN during npm ci on a colima host.
FROM node:24.15.0-bookworm-slim AS build
WORKDIR /web
COPY package.json package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY . .
# The production environment points at http://localhost:5080. Behind nginx the API is same-origin, so build with
# the development environment values (relative URLs) instead; no CORS is involved.
RUN cp src/environments/environment.development.ts src/environments/environment.ts \
    && npx ng build --configuration production

FROM nginxinc/nginx-unprivileged:1.28.0-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /web/dist/web/browser /usr/share/nginx/html
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=3s --start-period=5s --retries=5 \
  CMD ["wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/"]
