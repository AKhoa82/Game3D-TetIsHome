"""Reproduce the native Unity shared-policy benchmark and export its actual observations."""
import argparse
import csv
import hashlib
import json
import statistics
import subprocess
from collections import defaultdict
from pathlib import Path


def summarize(path, output, model, recovery=False):
    rows = list(csv.DictReader(path.open(encoding="utf-8-sig")))
    groups = defaultdict(list)
    for row in rows:
        groups[row["group_seed"]].append(row)
    if not rows or any(len(group) != 3 for group in groups.values()):
        raise ValueError("Incomplete group CSV; each seed must have exactly three actors")
    if any(int(r["decisions"]) == 0 for r in rows):
        raise ValueError("An actor did not execute policy decisions")
    scenarios = {}
    for name in sorted({r["scenario"] for r in rows}):
        sample = [r for r in rows if r["scenario"] == name]
        subset = [g for g in groups.values() if g[0]["scenario"] == name]
        scenarios[name] = {
            "actors": len(sample), "successful_actors": sum(int(r["success"]) for r in sample),
            "groups": len(subset), "all_safe_groups": sum(all(int(r["success"]) for r in g) for g in subset),
        }
    successes = [r for r in rows if int(r["success"])]
    if any(int(r["fallback_used"]) for r in rows) and not recovery:
        raise ValueError("This CSV uses fallback. Pass --recovery; do not label it PPO-only.")
    report = {
        "mode": "shared PPO + explicit gameplay recovery" if recovery else "PPO-only",
        "method": "Unity Windows development player, 3 actual humanoid agents, shared ONNX InferenceOnly, local safety mask",
        "fallback": "Actual adapter recovery enabled" if recovery else "Disabled in PPO-only benchmark",
        "model_sha256": hashlib.sha256(model.read_bytes()).hexdigest(),
        "source_csv_sha256": hashlib.sha256(path.read_bytes()).hexdigest(),
        "seed_first": min(map(int, groups)), "seed_last": max(map(int, groups)),
        "groups": len(groups), "actors": len(rows),
        "successful_actors": len(successes),
        "ppo_only_successful_actors": sum(int(r["success"]) and not int(r["fallback_used"]) for r in rows),
        "ppo_only_all_safe_groups": sum(all(int(r["success"]) and not int(r["fallback_used"]) for r in g) for g in groups.values()),
        "all_safe_groups": sum(all(int(r["success"]) for r in g) for g in groups.values()),
        "successful_actor_rate": len(successes) / len(rows),
        "all_safe_group_rate": sum(all(int(r["success"]) for r in g) for g in groups.values()) / len(groups),
        "mean_successful_evacuation_seconds": statistics.mean(float(r["seconds"]) for r in successes) if successes else None,
        "max_successful_evacuation_seconds": max((float(r["seconds"]) for r in successes), default=None),
        "blocked_motor_steps": sum(int(r["blocked_steps"]) for r in rows),
        "hazard_entries": sum(int(r["hazard_entries"]) for r in rows),
        "stationary_10s_periods": sum(int(r["stuck_periods"]) for r in rows),
        "fallback_uses": sum(int(r["fallback_used"]) for r in rows),
        "minimum_peer_center_distance_m": min(float(r["min_peer_separation"]) for r in rows),
        "policy_decisions": sum(int(r["decisions"]) for r in rows),
        "scenarios": scenarios,
        "limits": ["Synthetic representative arena, not 100 runs of the entire residential scene",
                   "Blocked steps are rejected motor moves, not physical collision contacts",
                   "Head-on and narrow-passage walls extend to arena boundaries; passage width 2.0-2.3m",
                   "CPU inference with seeded action sampling (DeterministicInference=false); no retraining or multi-agent reward optimization"],
    }
    output.mkdir(parents=True, exist_ok=True)
    (output / "group-summary.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (output / "group-100.csv").write_bytes(path.read_bytes())
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    names = list(scenarios)
    fig, axes = plt.subplots(1, 2, figsize=(12, 4), constrained_layout=True)
    axes[0].barh(names, [100 * scenarios[n]["all_safe_groups"] / scenarios[n]["groups"] for n in names], color="#c13c35")
    axes[0].set(xlabel="All three safe (%)", xlim=(0, 100), title="Shared PPO + explicit recovery" if recovery else "Held-out PPO-only group outcomes")
    axes[1].hist([float(r["seconds"]) for r in successes], bins=20, color="#ba8b29")
    axes[1].set(xlabel="Seconds after individual activation", ylabel="Successful actors", title=f"{len(successes)}/{len(rows)} actual successful evacuations")
    fig.savefig(output / "group-results.png", dpi=160)
    plt.close(fig)
    print(json.dumps(report, ensure_ascii=False, indent=2))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--player", type=Path)
    parser.add_argument("--csv", type=Path, default=Path("ML/logs/group-100.csv"))
    parser.add_argument("--output", type=Path, default=Path("docs/ai-fire-evacuation/evidence/group"))
    parser.add_argument("--groups", type=int, default=100)
    parser.add_argument("--seed", type=int, default=40001)
    parser.add_argument("--recovery", action="store_true", help="Enable and explicitly label gameplay fallback; never count it as PPO-only success")
    parser.add_argument("--model", type=Path, default=Path("TetIsHome/Assets/Project/AI/FireEvacuation/FireEvacuation.onnx"))
    args = parser.parse_args()
    if args.player:
        args.csv.parent.mkdir(parents=True, exist_ok=True)
        command = [str(args.player.resolve()), "-batchmode", "-nographics", "--fire-evacuation-training",
                        "--evacuation-evaluate", "group", "--evacuation-evaluation-seed", str(args.seed),
                        "--evacuation-group-count", str(args.groups), "--evacuation-group-output", str(args.csv.resolve()),
                        "-logFile", str(args.csv.with_suffix(".log").resolve())]
        if args.recovery: command += ["--evacuation-group-recovery", "true"]
        subprocess.run(command, check=True, timeout=max(600, args.groups * 30))
    summarize(args.csv, args.output, args.model, args.recovery)
