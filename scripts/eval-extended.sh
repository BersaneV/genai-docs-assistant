#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
port=${PORT:-51873}
mkdir "$tmp/corpus"
cp data/sample-docs/*.md data/extended/extra/*.md "$tmp/corpus/"
api=src/GenAiDocsAssistant.Api
dotnet build "$api" -c Release -p:NuGetAudit=false >&2
base="http://127.0.0.1:$port"
ASPNETCORE_CONTENTROOT="$PWD/$api" Seed__Enabled=true Seed__Path="$tmp/corpus" Evaluation__DatasetPath="$PWD/data/extended/dataset.json" Sqlite__Path="$tmp/db.sqlite" Ai__Provider=Local Rag__ChunkSize="${SIZE:-800}" Rag__ChunkOverlap="${OVERLAP:-120}" ASPNETCORE_URLS="$base" dotnet "$api/bin/Release/net8.0/GenAiDocsAssistant.Api.dll" > "$tmp/api.log" 2>&1 &
pid=$!
trap 'kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; rm -rf "$tmp"' EXIT
for i in {1..60}; do
  kill -0 "$pid" || { cat "$tmp/api.log" >&2; exit 1; }
  if curl -fs "$base/health" >/dev/null && grep -q 'Now listening' "$tmp/api.log"; then
    curl -fsS -X POST "$base/api/evaluations/run"
    exit
  fi
  sleep 0.25
done
cat "$tmp/api.log" >&2
exit 1
