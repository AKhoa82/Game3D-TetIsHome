"""Run the same 100 held-out seeds for both methods in the actual Unity player.

No Python surrogate navigation and no fallback are used in either benchmark.
"""
import argparse
import csv
import json
import pathlib
import subprocess
import os
import time
from statistics import mean


def summarize(path, seed_start=30001):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        rows = list(csv.DictReader(stream))
    assert len(rows) == 100, f"Expected 100 real Unity episodes, got {len(rows)} in {path}"
    assert sorted(int(r["seed"]) for r in rows) == list(range(seed_start, seed_start + 100))
    pure = [r for r in rows if int(r["fallback"]) == 0]
    successes = [r for r in pure if int(r["success"]) == 1]
    return {
        "episodes": len(rows), "pure_policy_episodes": len(pure),
        "successes": len(successes), "failures": len(rows) - len(successes),
        "success_rate": len(successes) / len(rows),
        "collision_episode_rate": mean(int(r["collision_steps"]) > 0 for r in rows),
        "mean_collision_steps": mean(int(r["collision_steps"]) for r in rows),
        "hazard_entry_rate": mean(int(r["hazard_entries"]) > 0 for r in rows),
        "mean_episode_seconds": mean(float(r["seconds"]) for r in rows),
        "mean_success_seconds": mean(float(r["seconds"]) for r in successes) if successes else None,
        "mean_reward": mean(float(r["reward"]) for r in rows),
        "fallback_episodes": len(rows) - len(pure),
    }


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--player", type=pathlib.Path, default=pathlib.Path("ML/builds/FireTraining.exe"))
    parser.add_argument("--output", type=pathlib.Path, default=pathlib.Path("docs/ai-fire-evacuation/evidence"))
    parser.add_argument("--existing", action="store_true")
    parser.add_argument("--seed-start", type=int, default=30001)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    results = {}
    for method in ("waypoint", "ppo"):
        csv_path = (args.output / f"{method}-100.csv").resolve()
        if not args.existing:
            started = time.perf_counter()
            log = pathlib.Path("ML/logs") / f"evaluate-{method}.log"
            subprocess.run([str(args.player.resolve()), "-batchmode", "-nographics", "--burst-disable-compilation",
                            "--fire-evacuation-training", "--evacuation-evaluate", method,
                            "--evacuation-output", str(csv_path), "--evacuation-evaluation-seed", str(args.seed_start), "-logFile", str(log.resolve())],
                           check=True, timeout=1800)
            text = log.read_text(encoding="utf-8", errors="replace")
            assert "Exception:" not in text and "No reachable scenario" not in text, f"Unity runtime error: inspect {log}"
        results[method] = summarize(csv_path, args.seed_start)
        if not args.existing:
            results[method]["benchmark_wall_seconds"] = time.perf_counter() - started
    (args.output / "evaluation.json").write_text(json.dumps(results, indent=2), encoding="utf-8")
    os.environ.setdefault("MPLCONFIGDIR", str(pathlib.Path("ML/.local/matplotlib").resolve()))
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, axes = plt.subplots(1, 3, figsize=(11, 3.7))
    for ax, key, title in zip(axes,
        ("success_rate", "hazard_entry_rate", "mean_episode_seconds"),
        ("Success rate (100 held-out episodes)", "Hazard entry rate", "Mean episode time (seconds)")):
        ax.bar(list(results), [r[key] for r in results.values()], color=["#a37654", "#bd3035"])
        ax.set_title(title, fontsize=9)
        if key.endswith("rate"): ax.set_ylim(0, 1)
    fig.tight_layout()
    fig.savefig(args.output / "comparison.png", dpi=160)
    print(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
