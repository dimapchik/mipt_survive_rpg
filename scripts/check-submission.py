"""Validate deliverable links, PDF page counts and the demo save (not Unity CI)."""
from pathlib import Path
from urllib.parse import unquote
import hashlib
import json
import re

from pypdf import PdfReader

ROOT = Path(__file__).resolve().parents[1]
errors = []
checked = 0
for source in [ROOT / "README.md", *sorted((ROOT / "docs").rglob("*.md"))]:
    text = source.read_text(encoding="utf-8-sig")
    for raw in re.findall(r"\[[^\]]+\]\(([^)]+)\)", text):
        target = unquote(raw.strip("<>"))
        if target.startswith(("https://", "http://", "#", "mailto:")):
            continue
        file = (source.parent / target.split("#")[0]).resolve()
        checked += 1
        if not file.exists():
            errors.append(f"Broken link in {source.relative_to(ROOT)}: {target}")

counts = {}
for name, lower, upper in [("production-pipeline", 8, 15), ("defense-brief", 1, 1)]:
    file = ROOT / "output/pdf" / (name + ".pdf")
    reader = PdfReader(file)
    counts[name] = len(reader.pages)
    if not lower <= len(reader.pages) <= upper:
        errors.append(f"Unexpected page count for {name}: {len(reader.pages)}")
    for index, page in enumerate(reader.pages):
        if len(page.extract_text().strip()) < 50:
            errors.append(f"Empty PDF page: {name} #{index+1}")
        if abs(float(page.mediabox.width) - 595.276) > 2 or abs(float(page.mediabox.height) - 841.89) > 2:
            errors.append(f"Non-A4 page: {name} #{index+1}")

envelope = json.loads((ROOT / "docs/demo/before-math.json").read_text(encoding="utf-8"))
digest = hashlib.sha256(envelope["state"].encode("utf-8")).hexdigest().upper()
state = json.loads(envelope["state"])
if envelope["version"] != 3 or envelope["digest"] != digest or state["version"] != 3:
    errors.append("Demo save version or SHA-256 is invalid")
math = next(course for course in state["courses"] if course["id"] == "math")
if state["location"] != "study" or state["health"] != 100 or state["phase"] != "playing" or state["minute"] != 3360 or math["homework"] != 1 or not {"m1", "m2"} <= set(state["attended"]):
    errors.append("Demo does not start at the documented Wednesday preparation point")

if errors:
    raise SystemExit("\n".join(errors))
print(f"PASS: {checked} local document links; PDF pages {counts}; demo save checksum and starting point.")
print("This check does not compile Unity or replace native player tests.")
