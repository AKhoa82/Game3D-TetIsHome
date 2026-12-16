"""Huan luyen model nhan dien 5 chu ong do (Phuc, Loc, An, Binh, Hieu) tu net viet chuot.

Chay: .venv/Scripts/python train.py [--epochs 18]
Du lieu:
  data/synthetic/{nhan}/*.png  - tao bang make_synthetic.py (font thu phap)
  data/real/{nhan}/*.png       - chu that viet bang chuot (Unity: Tools > TetIsHome > Calligraphy > Thu du lieu)
  data/unlabeled/*.png         - chu nguoi choi viet cho ong do cham (chua co nhan, chi dung cho pseudo-label o C)
Thi nghiem (cham tren cung tap chu THAT de rieng, khong dung de train):
  A. chi tong hop | B. tong hop + 20% that co nhan | C. ban giam sat: B + pseudo-label 80% that con lai
  D. tong hop + toan bo that co nhan (model dua vao game)
Ket qua: out/metrics.json, out/confusion_*.png, out/curves.png, out/CalligraphyNet.onnx
         + chep ONNX vao TetIsHome/Assets/Project/Resources/Calligraphy/CalligraphyNet.onnx
"""
import argparse
import glob
import json
import math
import os
import random
import shutil

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
import torch
import torch.nn as nn
import torch.nn.functional as F
from PIL import Image
from sklearn.metrics import confusion_matrix

from preprocess import LABEL_KEYS, LABEL_WORDS, SIZE

HERE = os.path.dirname(os.path.abspath(__file__))
DATA = os.path.join(HERE, "data")
OUT = os.path.join(HERE, "out")
UNITY_MODEL = os.path.join(HERE, "..", "..", "TetIsHome", "Assets", "Project", "Resources", "Calligraphy", "CalligraphyNet.onnx")
SEED = 2026
PSEUDO_CONFIDENCE = 0.9
LABELED_FRACTION = 0.2


# ------------------------------------------------------------------ du lieu

def load_folder(kind):
    xs, ys = [], []
    for li, key in enumerate(LABEL_KEYS):
        for f in sorted(glob.glob(os.path.join(DATA, kind, key, "*.png"))):
            img = np.asarray(Image.open(f).convert("L"), dtype=np.float32) / 255.0
            if img.shape != (SIZE, SIZE):
                continue
            xs.append(img)
            ys.append(li)
    if not xs:
        return np.zeros((0, SIZE, SIZE), np.float32), np.zeros((0,), np.int64)
    return np.stack(xs), np.array(ys, dtype=np.int64)


def load_unlabeled():
    xs = []
    for f in sorted(glob.glob(os.path.join(DATA, "unlabeled", "*.png"))):
        img = np.asarray(Image.open(f).convert("L"), dtype=np.float32) / 255.0
        if img.shape == (SIZE, SIZE):
            xs.append(img)
    return np.stack(xs) if xs else np.zeros((0, SIZE, SIZE), np.float32)


def stratified_split(y, fraction, rng):
    """Tra ve (chi so phan 'fraction', chi so phan con lai), chia deu tung nhan."""
    a, b = [], []
    for c in range(len(LABEL_KEYS)):
        idx = [i for i in range(len(y)) if y[i] == c]
        rng.shuffle(idx)
        k = max(1, int(round(len(idx) * fraction))) if idx else 0
        a += idx[:k]
        b += idx[k:]
    return np.array(a, dtype=int), np.array(b, dtype=int)


# ------------------------------------------------------------------ model

class CalligraphyNet(nn.Module):
    def __init__(self, classes=len(LABEL_KEYS)):
        super().__init__()
        def block(i, o):
            return nn.Sequential(nn.Conv2d(i, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(inplace=True),
                                 nn.Conv2d(o, o, 3, padding=1), nn.BatchNorm2d(o), nn.ReLU(inplace=True),
                                 nn.MaxPool2d(2))
        self.features = nn.Sequential(block(1, 24), block(24, 48), block(48, 96))   # 64 -> 8
        self.head = nn.Sequential(nn.AdaptiveAvgPool2d(1), nn.Flatten(), nn.Dropout(0.3), nn.Linear(96, classes))

    def forward(self, x):
        return self.head(self.features(x))


def augment(x):
    """Bien dang ngau nhien tren batch (N,1,64,64): xoay, co gian, nghieng, dich, doi do day net."""
    n = x.shape[0]
    ang = (torch.rand(n) - 0.5) * math.radians(16)
    sc = 0.9 + torch.rand(n) * 0.2
    sh = (torch.rand(n) - 0.5) * 0.3
    tx = (torch.rand(n) - 0.5) * 0.16
    ty = (torch.rand(n) - 0.5) * 0.16
    cos, sin = torch.cos(ang) / sc, torch.sin(ang) / sc
    theta = torch.stack([torch.stack([cos, -sin + sh, tx], 1), torch.stack([sin, cos, ty], 1)], 1)
    grid = F.affine_grid(theta, x.shape, align_corners=False)
    x = F.grid_sample(x, grid, align_corners=False, padding_mode="zeros")
    r = torch.rand(n)
    thick = F.max_pool2d(x, 3, 1, 1)
    thin = -F.max_pool2d(-x, 3, 1, 1)
    x = torch.where((r < 0.3)[:, None, None, None], thick, x)
    x = torch.where((r > 0.85)[:, None, None, None], thin, x)
    return x.clamp(0, 1)


def train_model(x, y, epochs, log=None, seed=SEED):
    torch.manual_seed(seed)
    model = CalligraphyNet()
    opt = torch.optim.AdamW(model.parameters(), lr=2e-3, weight_decay=1e-4)
    sched = torch.optim.lr_scheduler.OneCycleLR(opt, max_lr=3e-3, total_steps=epochs * math.ceil(len(x) / 64))
    xt = torch.from_numpy(x).unsqueeze(1)
    yt = torch.from_numpy(y)
    for ep in range(epochs):
        model.train()
        perm = torch.randperm(len(xt))
        total, correct, loss_sum = 0, 0, 0.0
        for i in range(0, len(perm), 64):
            idx = perm[i:i + 64]
            xb, yb = augment(xt[idx]), yt[idx]
            out = model(xb)
            loss = F.cross_entropy(out, yb, label_smoothing=0.05)
            opt.zero_grad()
            loss.backward()
            opt.step()
            sched.step()
            loss_sum += loss.item() * len(idx)
            correct += (out.argmax(1) == yb).sum().item()
            total += len(idx)
        if log is not None:
            log.append({"epoch": ep + 1, "loss": loss_sum / total, "train_acc": correct / total})
    return model


@torch.no_grad()
def predict(model, x):
    model.eval()
    if len(x) == 0:
        return np.zeros((0, len(LABEL_KEYS)), np.float32)
    return F.softmax(model(torch.from_numpy(x).unsqueeze(1)), 1).numpy()


def accuracy(probs, y):
    return float((probs.argmax(1) == y).mean()) if len(y) else float("nan")


def save_confusion(probs, y, name, title):
    cm = confusion_matrix(y, probs.argmax(1), labels=list(range(len(LABEL_KEYS))))
    fig, ax = plt.subplots(figsize=(4.6, 4))
    ax.imshow(cm, cmap="Reds")
    ax.set_xticks(range(len(LABEL_WORDS)), LABEL_WORDS)
    ax.set_yticks(range(len(LABEL_WORDS)), LABEL_WORDS)
    ax.set_xlabel("Dự đoán")
    ax.set_ylabel("Thật")
    ax.set_title(title, fontsize=10)
    for i in range(cm.shape[0]):
        for j in range(cm.shape[1]):
            ax.text(j, i, int(cm[i, j]), ha="center", va="center",
                    color="white" if cm[i, j] > cm.max() * 0.5 else "black", fontsize=9)
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, name), dpi=150)
    plt.close(fig)
    return cm.tolist()


def export_onnx(model, path):
    model.eval()
    dummy = torch.zeros(1, 1, SIZE, SIZE)
    torch.onnx.export(model, dummy, path, input_names=["input"], output_names=["logits"],
                      opset_version=15, dynamo=False)


# ------------------------------------------------------------------ chay

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--epochs", type=int, default=18)
    ap.add_argument("--final-only", action="store_true",
                    help="chi train model cho game (tong hop + toan bo chu that), khong chay thi nghiem A-D")
    args = ap.parse_args()
    os.makedirs(OUT, exist_ok=True)
    rng = random.Random(SEED)
    torch.set_num_threads(max(1, os.cpu_count() or 1))

    xs, ys = load_folder("synthetic")
    xr, yr = load_folder("real")
    print(f"Tong hop: {len(xs)} | That: {len(xr)} " +
          str({w: int((yr == i).sum()) for i, w in enumerate(LABEL_WORDS)}))
    if len(xs) == 0:
        raise SystemExit("Chua co du lieu tong hop: chay make_synthetic.py truoc")

    if args.final_only:
        x = np.concatenate([xs, xr]) if len(xr) else xs
        y = np.concatenate([ys, yr]) if len(yr) else ys
        model = train_model(x, y, args.epochs)
        if len(xr):
            print(f"  do dung tren chu that (da dung de train): {accuracy(predict(model, xr), yr):.3f}")
        onnx_path = os.path.join(OUT, "CalligraphyNet.onnx")
        export_onnx(model, onnx_path)
        os.makedirs(os.path.dirname(UNITY_MODEL), exist_ok=True)
        shutil.copyfile(onnx_path, UNITY_MODEL)
        print("Model cho game (final-only, train", len(x), "anh) ->", os.path.normpath(UNITY_MODEL))
        return

    # Tap kiem tra
    syn_val, syn_train = stratified_split(ys, 0.1, rng)
    have_real = len(xr) >= 5 * len(LABEL_KEYS)
    if have_real:
        real_test, real_pool = stratified_split(yr, 0.4, rng)
        lab_idx, unlab_idx = stratified_split(yr[real_pool], LABELED_FRACTION, rng)
        lab_idx, unlab_idx = real_pool[lab_idx], real_pool[unlab_idx]
    else:
        print("Chua du chu that (can >= 5 moi chu): chi chay thi nghiem A, cham tren tap tong hop")

    metrics = {"labels": LABEL_WORDS, "synthetic": int(len(xs)), "real": int(len(xr)), "experiments": {}}
    curves = {}

    def run(name, title, x_train, y_train):
        log = []
        model = train_model(x_train, y_train, args.epochs, log)
        curves[name] = log
        entry = {"title": title, "train_size": int(len(x_train)),
                 "synthetic_val_acc": accuracy(predict(model, xs[syn_val]), ys[syn_val])}
        if have_real:
            probs = predict(model, xr[real_test])
            entry["real_test_acc"] = accuracy(probs, yr[real_test])
            entry["real_test_size"] = int(len(real_test))
            entry["confusion"] = save_confusion(probs, yr[real_test], f"confusion_{name}.png", title)
        else:
            entry["confusion"] = save_confusion(predict(model, xs[syn_val]), ys[syn_val], f"confusion_{name}.png", title)
        metrics["experiments"][name] = entry
        acc = entry.get("real_test_acc", entry["synthetic_val_acc"])
        print(f"  {name}: {title} -> acc {acc:.3f} (train {len(x_train)})")
        return model

    final = run("A", "A. Chỉ tổng hợp", xs[syn_train], ys[syn_train])

    if have_real:
        xb = np.concatenate([xs[syn_train], xr[lab_idx]])
        yb = np.concatenate([ys[syn_train], yr[lab_idx]])
        model_b = run("B", f"B. Tổng hợp + {int(LABELED_FRACTION * 100)}% thật", xb, yb)

        # Ban giam sat: model B tu gan nhan cho phan that chua co nhan, giu cac mau tu tin cao
        probs_u = predict(model_b, xr[unlab_idx])
        keep = probs_u.max(1) >= PSEUDO_CONFIDENCE
        pseudo_y = probs_u.argmax(1)[keep]
        pseudo_acc = float((pseudo_y == yr[unlab_idx][keep]).mean()) if keep.any() else float("nan")
        metrics["pseudo_label"] = {"unlabeled": int(len(unlab_idx)), "kept": int(keep.sum()),
                                   "threshold": PSEUDO_CONFIDENCE, "pseudo_label_acc": pseudo_acc}
        print(f"  pseudo-label: giu {int(keep.sum())}/{len(unlab_idx)} mau (dung {pseudo_acc:.3f})")
        # Them chu nguoi choi viet trong game (khong co nhan that)
        xp = load_unlabeled()
        probs_p = predict(model_b, xp)
        keep_p = probs_p.max(1) >= PSEUDO_CONFIDENCE if len(xp) else np.zeros(0, bool)
        metrics["pseudo_label"]["player_unlabeled"] = int(len(xp))
        metrics["pseudo_label"]["player_kept"] = int(keep_p.sum())
        print(f"  chu nguoi choi chua nhan: giu {int(keep_p.sum())}/{len(xp)}")
        xc = np.concatenate([xb, xr[unlab_idx][keep], xp[keep_p]])
        yc = np.concatenate([yb, pseudo_y, probs_p.argmax(1)[keep_p]])
        run("C", "C. Bán giám sát (pseudo-label)", xc, yc)

        xd = np.concatenate([xs[syn_train], xr[real_pool]])
        yd = np.concatenate([ys[syn_train], yr[real_pool]])
        final = run("D", "D. Tổng hợp + toàn bộ thật", xd, yd)

    # Duong hoc
    fig, ax = plt.subplots(1, 2, figsize=(9, 3.4))
    for name, log in curves.items():
        ax[0].plot([l["epoch"] for l in log], [l["loss"] for l in log], label=name)
        ax[1].plot([l["epoch"] for l in log], [l["train_acc"] for l in log], label=name)
    ax[0].set_title("Loss (train)")
    ax[1].set_title("Độ chính xác (train)")
    for a in ax:
        a.set_xlabel("Epoch")
        a.legend()
    fig.tight_layout()
    fig.savefig(os.path.join(OUT, "curves.png"), dpi=150)
    plt.close(fig)

    metrics["final_model"] = "D" if have_real else "A"
    metrics["params"] = int(sum(p.numel() for p in final.parameters()))
    with open(os.path.join(OUT, "metrics.json"), "w", encoding="utf-8") as f:
        json.dump(metrics, f, ensure_ascii=False, indent=2)

    onnx_path = os.path.join(OUT, "CalligraphyNet.onnx")
    export_onnx(final, onnx_path)
    os.makedirs(os.path.dirname(UNITY_MODEL), exist_ok=True)
    shutil.copyfile(onnx_path, UNITY_MODEL)
    print("Model:", metrics["final_model"], f"({metrics['params']} tham so) ->", os.path.normpath(UNITY_MODEL))


if __name__ == "__main__":
    main()
