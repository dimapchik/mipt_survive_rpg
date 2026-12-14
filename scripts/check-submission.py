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
version = (ROOT / "docs/submission-version.txt").read_text().strip()
game_version = re.search(r'Version="([^"]+)"', (ROOT / "Unity/Assets/Mipt/Scripts/MiptContent.cs").read_text(encoding="utf-8-sig")).group(1)
save_version = int(re.search(r'public int version=(\d+), minute=', (ROOT / "Unity/Assets/Mipt/Scripts/MiptModel.cs").read_text(encoding="utf-8-sig")).group(1))
if version != game_version:
    errors.append("Submission version must match the game version for release")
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
    if version not in reader.pages[0].extract_text():
        errors.append(f"PDF version mismatch: {name}")
    if not lower <= len(reader.pages) <= upper:
        errors.append(f"Unexpected page count for {name}: {len(reader.pages)}")
    for index, page in enumerate(reader.pages):
        for annotation in page.get("/Annots", []):
            link = annotation.get_object().get("/A", {}).get("/URI", "")
            if "github.com/dimapchik/mipt_survive_rpg/blob/main/" in link:
                errors.append(f"Unpinned PDF link: {link}")
            if "/mipt_survive_rpg/blob/v" in link and f"/blob/v{version}/" not in link:
                errors.append(f"Outdated PDF link: {link}")
        if len(page.extract_text().strip()) < 50:
            errors.append(f"Empty PDF page: {name} #{index+1}")
        if abs(float(page.mediabox.width) - 595.276) > 2 or abs(float(page.mediabox.height) - 841.89) > 2:
            errors.append(f"Non-A4 page: {name} #{index+1}")

envelope = json.loads((ROOT / "docs/demo/before-math.json").read_text(encoding="utf-8"))
digest = hashlib.sha256(envelope["state"].encode("utf-8")).hexdigest().upper()
state = json.loads(envelope["state"])
if envelope["version"] != save_version or envelope["digest"] != digest or state["version"] != save_version:
    errors.append("Demo save version or SHA-256 is invalid")
math = next(course for course in state["courses"] if course["id"] == "math")
if state["location"] != "study" or state["health"] != 100 or state["phase"] != "playing" or state["minute"] != 3360 or math["homework"] != 1 or math["knowledge"] != 5 or state["skills"] or not {"m1", "m2"} <= set(state["attended"]):
    errors.append("Demo does not start at the documented Wednesday preparation point")

report = json.loads((ROOT / "docs/native-model-checks.json").read_text(encoding="utf-8"))
if report["version"] != game_version or report["failed"] != 0:
    errors.append("Native test report version/failure mismatch")
if report["passed"] != len(report["checks"]) or any(not item.startswith("PASS ") for item in report["checks"]):
    errors.append("Native model report contains inconsistent results")
tour = (ROOT / "docs/native-tour-checks.txt").read_text(encoding="utf-8").splitlines()
if not tour or any(not item.startswith("PASS ") for item in tour):
    errors.append("Native UI report contains a failed or missing check")
for filename in ["docs/production-pipeline.md", "docs/defense-brief.html", "docs/playtest.md", "docs/balance.md", "docs/side-quests.md", "docs/qa.md"]:
    if version not in (ROOT / filename).read_text(encoding="utf-8-sig"):
        errors.append(f"Missing current version: {filename}")
for filename in ["README.md", "docs/submission.md", "docs/build-readme.md"]:
    content=(ROOT / filename).read_text(encoding="utf-8-sig")
    if f"releases/download/v{version}/" not in content:
        errors.append(f"Missing current build link: {filename}")
if errors:
    raise SystemExit("\n".join(errors))
print(f"PASS: {checked} local document links; PDF pages {counts}; demo save checksum and starting point.")
print("This check does not compile Unity or replace native player tests.")
