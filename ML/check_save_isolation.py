"""Fingerprint production saves without copying or printing their contents."""
import argparse
import hashlib
import json
import os
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument("action", choices=("capture", "verify"))
args = parser.parse_args()
folder = Path(os.environ["USERPROFILE"]) / "AppData/LocalLow/DefaultCompany/TetIsHome/Saves"
snapshot = Path("ML/.local/production-save-hashes.json")
hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in folder.glob("*") if p.is_file()}
if args.action == "capture":
    snapshot.write_text(json.dumps(hashes, sort_keys=True), encoding="utf-8")
    print(f"Fingerprinted {len(hashes)} production save files; no contents copied.")
else:
    previous = json.loads(snapshot.read_text(encoding="utf-8"))
    assert hashes == previous, "Production save fingerprint changed; inspect before proceeding."
    print(f"PASS: {len(hashes)} production save files unchanged.")
