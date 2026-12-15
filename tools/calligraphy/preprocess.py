"""Tien xu ly GIONG HET TetIsHome/Assets/Project/Scripts/Calligraphy/CalligraphyPreprocess.cs.

ink: mang numpy float HxW gia tri 0..1, hang 0 = dong tren cung (nhu anh).
Tra ve mang 64x64 float32 (muc = 1, giay = 0) hoac None neu khong co net.
"""
import numpy as np

SIZE = 64
MARGIN_RATIO = 0.12
SUB = 4

LABEL_KEYS = ["phuc", "loc", "an", "binh", "hieu"]       # THU TU = dau ra model (CalligraphyLabels.Keys)
LABEL_WORDS = ["Phúc", "Lộc", "An", "Bình", "Hiếu"]


def to_input(ink):
    h, w = ink.shape
    ys, xs = np.nonzero(ink >= 0.5)
    if len(xs) == 0:
        return None
    min_x, max_x = xs.min(), xs.max()
    min_y, max_y = ys.min(), ys.max()
    box_w, box_h = max_x - min_x + 1, max_y - min_y + 1
    side = max(box_w, box_h) * (1 + 2 * MARGIN_RATIO)
    cx, cy = (min_x + max_x + 1) * 0.5, (min_y + max_y + 1) * 0.5
    x0, y0 = cx - side * 0.5, cy - side * 0.5
    step = side / SIZE

    offs = (np.arange(SUB) + 0.5) / SUB
    grid = (np.arange(SIZE)[:, None] + offs[None, :]).reshape(-1)  # SIZE*SUB toa do con
    px = np.floor(x0 + grid * step).astype(int)
    py = np.floor(y0 + grid * step).astype(int)
    valid_x = (px >= 0) & (px < w)
    valid_y = (py >= 0) & (py < h)
    sampled = np.zeros((len(py), len(px)), dtype=np.float32)
    sampled[np.ix_(valid_y, valid_x)] = ink[np.ix_(py[valid_y], px[valid_x])]
    out = sampled.reshape(SIZE, SUB, SIZE, SUB).mean(axis=(1, 3))
    return out.astype(np.float32)
