# Build context: the repository root (see compose.yaml). Directory.Build.props, global.json and data/ live there.
FROM mcr.microsoft.com/dotnet/sdk:8.0.425-bookworm-slim AS build
WORKDIR /repo

# Restore first, so the layer is cached until a project file changes.
COPY global.json Directory.Build.props ./
COPY src/GenAiDocsAssistant.Domain/*.csproj src/GenAiDocsAssistant.Domain/
COPY src/GenAiDocsAssistant.Application/*.csproj src/GenAiDocsAssistant.Application/
COPY src/GenAiDocsAssistant.Infrastructure/*.csproj src/GenAiDocsAssistant.Infrastructure/
COPY src/GenAiDocsAssistant.Api/*.csproj src/GenAiDocsAssistant.Api/
RUN dotnet restore src/GenAiDocsAssistant.Api/GenAiDocsAssistant.Api.csproj

COPY src/ src/
COPY data/ data/
RUN dotnet publish src/GenAiDocsAssistant.Api/GenAiDocsAssistant.Api.csproj \
    -c Release --no-restore -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0.34-bookworm-slim AS runtime
WORKDIR /app
COPY --from=build /out .

# SQLite lives in /data (a volume). The image's non-root user "app" (UID 1654) must own it.
RUN mkdir /data && chown app:app /data
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    Sqlite__Path=/data/genai-docs.db
VOLUME /data
USER app
EXPOSE 8080

# The aspnet image has no curl or wget; bash /dev/tcp is enough to read the status line.
HEALTHCHECK --interval=10s --timeout=3s --start-period=10s --retries=5 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && head -n1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["dotnet", "GenAiDocsAssistant.Api.dll"]
