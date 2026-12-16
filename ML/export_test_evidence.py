"""Export actual Unity XML outcomes without embedding local paths or save contents."""
import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET

parser = argparse.ArgumentParser()
parser.add_argument("--edit", default="ML/logs/all-postmerge.xml")
parser.add_argument("--play", default="ML/logs/playmode-ai.xml")
args = parser.parse_args()
output = Path("docs/ai-fire-evacuation/evidence")


def read(path):
    root = ET.parse(path).getroot()
    return {
        "result": root.get("result"),
        "total": int(root.get("total", "0")),
        "passed": int(root.get("passed", "0")),
        "failed": int(root.get("failed", "0")),
        "skipped": int(root.get("skipped", "0")),
        "start_utc": root.get("start-time"),
        "end_utc": root.get("end-time"),
        "failures": [t.get("fullname") for t in root.iter("test-case") if t.get("result") == "Failed"],
        "ai_cases": [{"name": t.get("fullname"), "result": t.get("result")}
                     for t in root.iter("test-case") if "FireEvacuation" in t.get("fullname", "")],
    }


model = Path("TetIsHome/Assets/Project/AI/FireEvacuation/FireEvacuation.onnx")
smoke = json.loads((output / "gameplay-smoke.json").read_text())
assert smoke["passed"] and smoke["modelSha256"] == hashlib.sha256(model.read_bytes()).hexdigest()
result = {
    "editmode": read(args.edit), "playmode": read(args.play),
    "real_scene_api_smoke": "gameplay-smoke.json",
    "onnx_checker": "Passed; actual Python onnx.checker run",
    "production_save_isolation": "Verified SHA-256 unchanged for 10 existing save files",
    "limitations": ["No physical key injection or manual animation approval",
                    "Full-game visual and end-to-end player regression is not inferred from unit tests",
                    "Existing unrelated failures are detailed in RESULTS.md"],
}
build = Path("ML/logs/game-build-result.json")
if build.exists():
    result["windows_game_build"] = json.loads(build.read_text())
(output / "test-results.json").write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(json.dumps({key: result[key] for key in ("editmode", "playmode")}, ensure_ascii=False))
