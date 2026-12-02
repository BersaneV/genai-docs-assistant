#!/usr/bin/env bash
# Smoke test of the running stack (docker compose up) through the nginx front.
# Usage: scripts/smoke.sh [base-url]   (default http://127.0.0.1:8080; WAIT_SECONDS overrides the 120 s health timeout)
# Needs only curl and python3. Exits non-zero on the first failed check.
set -euo pipefail

BASE="${1:-http://127.0.0.1:8080}"
BASE="${BASE%/}"
WAIT_SECONDS="${WAIT_SECONDS:-120}"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT

pass() { printf 'PASS  %s\n' "$1"; }
fail() { printf 'FAIL  %s\n' "$1" >&2; exit 1; }

# Prints the HTTP status and stores the body in $TMP/body.
http() { curl -sS -o "$TMP/body" -w '%{http_code}' --max-time 60 "$@"; }

# Evaluates a Python expression against the last body (as `d`, parsed JSON); true means pass.
json_check() { python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); sys.exit(0 if eval(sys.argv[2]) else 1)' "$TMP/body" "$1"; }

echo "Smoke test against $BASE"

deadline=$((SECONDS + WAIT_SECONDS))
until [ "$(http "$BASE/health" 2>/dev/null || true)" = "200" ] && json_check "d.get('status') == 'ok'" 2>/dev/null; do
  [ "$SECONDS" -lt "$deadline" ] || fail "GET /health not ok within ${WAIT_SECONDS}s"
  sleep 2
done
pass "GET /health -> 200 status=ok"

code=$(http "$BASE/")
[ "$code" = "200" ] && grep -qi '<app-root' "$TMP/body" || fail "GET / -> $code (expected the SPA HTML)"
pass "GET / -> 200 HTML (SPA shell)"

code=$(http "$BASE/ask")
[ "$code" = "200" ] && grep -qi '<app-root' "$TMP/body" || fail "GET /ask -> $code (expected the SPA fallback)"
pass "GET /ask -> 200 HTML (SPA fallback)"

code=$(http "$BASE/api/documents")
[ "$code" = "200" ] && json_check "isinstance(d, list) and len(d) >= 1" || fail "GET /api/documents -> $code (expected >= 1 document)"
pass "GET /api/documents -> 200, $(python3 -c 'import json,sys; print(len(json.load(open(sys.argv[1]))))' "$TMP/body") document(s)"

code=$(http -X POST -H 'Content-Type: application/json' -d '{"question":"What is an error budget?"}' "$BASE/api/ask")
[ "$code" = "200" ] && json_check "len(d['citations']) >= 1 and d['answer']" || fail "POST /api/ask -> $code (expected an answer with citations)"
pass "POST /api/ask -> 200, $(python3 -c 'import json,sys; print(len(json.load(open(sys.argv[1]))["citations"]))' "$TMP/body") citation(s)"

code=$(http -X POST "$BASE/api/evaluations/run")
[ "$code" = "200" ] && json_check "d['total'] > 0 and 'hitRate' in d" || fail "POST /api/evaluations/run -> $code (expected total > 0 and hitRate)"
pass "POST /api/evaluations/run -> 200, $(python3 -c 'import json,sys; d=json.load(open(sys.argv[1])); print("total=%s hitRate=%s" % (d["total"], d["hitRate"]))' "$TMP/body")"

# Body larger than the API limit (1 MiB): must be rejected with 413 (nginx allows up to 2 MiB, so the API answers).
python3 -c 'import sys; sys.stdout.write("{\"title\":\"big\",\"content\":\"" + "a" * (1024 * 1024 + 1024) + "\"}")' > "$TMP/big.json"
code=$(http -X POST -H 'Content-Type: application/json' --data-binary "@$TMP/big.json" "$BASE/api/documents")
[ "$code" = "413" ] || fail "POST /api/documents with a body > 1 MB -> $code (expected 413)"
pass "POST /api/documents body > 1 MB -> 413"

echo "All smoke checks passed."
