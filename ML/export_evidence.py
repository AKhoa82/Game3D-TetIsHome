"""Export measured TensorBoard scalars/plots and fingerprint the trained ONNX.

Never interpolates a target success rate or substitutes synthetic episodes.
"""
import argparse
import csv
import hashlib
import json
import pathlib
import shutil
import os
from tensorboard.backend.event_processing.event_accumulator import EventAccumulator


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("run_id")
    parser.add_argument("--output", type=pathlib.Path, default=pathlib.Path("docs/ai-fire-evacuation/evidence"))
    args = parser.parse_args()
    root = pathlib.Path("ML/results") / args.run_id
    folder = root / "FireEvacuation"
    model = root / "FireEvacuation.onnx"
    assert model.is_file(), f"No completed ONNX export: {model}"
    args.output.mkdir(parents=True, exist_ok=True)
    events = EventAccumulator(str(folder), size_guidance={"scalars": 0}).Reload()
    tags = events.Tags()["scalars"]
    assert "Environment/Cumulative Reward" in tags, "No measured trainer reward summaries"
    rows = []
    for tag in tags:
        rows += [(x.step, tag, x.value, x.wall_time) for x in events.Scalars(tag)]
    with (args.output / "training-scalars.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.writer(stream)
        writer.writerow(("step", "metric", "value", "wall_time"))
        writer.writerows(sorted(rows))
    tb = args.output / "tensorboard"
    tb.mkdir(exist_ok=True)
    for index, path in enumerate(sorted(folder.glob("events.out.tfevents.*"))):
        # Avoid publishing workstation hostnames contained in the original filenames.
        shutil.copyfile(path, tb / f"events.out.tfevents.training.{index:03d}")
    shutil.copyfile(root / "configuration.yaml", args.output / "training-configuration.yaml")
    provenance = {
        "run_id": args.run_id,
        "model_sha256": hashlib.sha256(model.read_bytes()).hexdigest(),
        "model_bytes": model.stat().st_size,
        "last_summary_step": max(x[0] for x in rows),
        "onnx_export_step": max(int(path.stem.rsplit("-", 1)[1]) for path in folder.glob("FireEvacuation-*.onnx")),
        "trainer_configuration": "training-configuration.yaml",
        "seed": 42817,
        "evaluation_seed_range": [30001, 30100],
        "last_summary_values": {tag: events.Scalars(tag)[-1].value for tag in tags},
    }
    (args.output / "model-provenance.json").write_text(json.dumps(provenance, indent=2), encoding="utf-8")
    os.environ.setdefault("MPLCONFIGDIR", str(pathlib.Path("ML/.local/matplotlib").resolve()))
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    metrics = ["Environment/Cumulative Reward", "Environment/Episode Length", "Evacuation/SuccessRate",
               "Evacuation/CollisionSteps", "Evacuation/HazardEntryRate", "Evacuation/Seconds"]
    fig, axes = plt.subplots(2, 3, figsize=(12, 6.5))
    for ax, tag in zip(axes.flat, metrics):
        values = events.Scalars(tag)
        ax.plot([x.step for x in values], [x.value for x in values], color="#b72c35")
        ax.set_title(tag, fontsize=9)
        ax.set_xlabel("Actual decision steps")
        ax.ticklabel_format(axis="x", style="sci", scilimits=(3, 3))
        ax.grid(alpha=.2)
    fig.tight_layout()
    fig.savefig(args.output / "training.png", dpi=150)
    print(json.dumps(provenance, indent=2))


if __name__ == "__main__":
    main()
