"""Validate offline ranking and abstention independently of machine timings."""
import json
import sys
from pathlib import Path


def stable(rows):
    return [{k: v for k, v in row.items() if k not in ("p50Ms", "p95Ms")} for row in rows]


expected = json.loads(Path("data/extended/compare.json").read_text())
expected = [row for row in expected if row["model"] == "local"]
actual = json.loads(Path(sys.argv[1]).read_text())
if len(expected) != 3 or stable(expected) != stable(actual):
    raise SystemExit("Local ranking regression: inspect cutoffs, errors and case counts")
print("All three local retrieval configurations match the recorded results.")
