#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
tmp=$(mktemp -d)
mkdir "$tmp/corpus"
cp data/sample-docs/*.md data/extended/extra/*.md "$tmp/corpus/"
api=src/GenAiDocsAssistant.Api
dotnet build "$api" -c Release -p:NuGetAudit=false >&2
ASPNETCORE_CONTENTROOT="$PWD/$api" Seed__Enabled=true Seed__Path="$tmp/corpus" Sqlite__Path="$tmp/db.sqlite" Ai__Provider=Ollama Ollama__EmbeddingModel=qwen3-embedding:0.6b Ollama__AnswerModel=granite4:3b Rag__Mode=Hybrid Rag__MinScore=0.36 RateLimit__AiPermitLimit=30 ASPNETCORE_URLS=http://127.0.0.1:18589 dotnet "$api/bin/Release/net8.0/GenAiDocsAssistant.Api.dll" > "$tmp/api.log" 2>&1 &
pid=$!
trap 'kill "$pid" 2>/dev/null || true; wait "$pid" 2>/dev/null || true; rm -rf "$tmp"' EXIT
for i in {1..180};do
  if ! kill -0 "$pid";then tail -4 "$tmp/api.log" >&2;exit 1;fi
  if grep -q 'Now listening' "$tmp/api.log";then
    python3 scripts/citation-trial.py
    exit
  fi
  sleep 1
done
exit 1
