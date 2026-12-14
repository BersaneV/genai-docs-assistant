"""Compare expected facts, citation targets and refusal on the two new documents."""
import json
import re
import sys
import time
import urllib.request
from pathlib import Path

corpus = json.loads(Path("data/extended/dataset.json").read_text())
facts = [
    "tuesday", "embedded", "three|3", "signed", "ninety|90", "coordinator",
    "four|4", "twenty.one|21", "reserv", "reading room", "blue", "two|2",
]
rows = []
for index, item in enumerate(corpus[78:]):
    req = urllib.request.Request("http://127.0.0.1:18589/api/ask",
        json.dumps({"question": item["question"]}).encode(), {"Content-Type":"application/json"})
    start = time.perf_counter()
    with urllib.request.urlopen(req, timeout=150) as resp:
        result = json.load(resp)
    text = result["answer"]
    sources = [c["title"] for c in result["citations"]]
    ids = [int(i) for i in re.findall(r"\[(\d+)\]", text)]
    rows.append(dict(case=index+79, question=item["question"], answer=text,
        sources=sources, seconds=round(time.perf_counter()-start, 3),
        expected_marker_only=bool(ids) and all(0<i<=len(sources) and sources[i-1]==item.get("expectedDocument") for i in ids) if index<12 else None,
        contains_target=bool(re.search(facts[index], text, re.I)) if index<12 else None,
        refused=text.strip()=="I could not find relevant information about this question in the indexed documents."))
    print(index+79, rows[-1]["seconds"], file=sys.stderr)
print(json.dumps(rows, indent=2))
