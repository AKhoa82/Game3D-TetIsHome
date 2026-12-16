"""Tao du lieu tong hop: viet 5 chu bang cac font thu phap / viet tay co san trong may, bien dang ngau nhien.

Chay: .venv/Scripts/python make_synthetic.py [so_mau_moi_chu_moi_font]
Ket qua: data/synthetic/{nhan}/*.png (64x64, muc trang nen den, da qua preprocess.to_input).
Font chi dung de tao du lieu train, KHONG dua vao game.
"""
import os
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

from preprocess import LABEL_KEYS, LABEL_WORDS, to_input

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "data", "synthetic")
FONT_DIRS = [r"C:\Windows\Fonts", os.path.expandvars(r"%LOCALAPPDATA%\Microsoft\Windows\Fonts")]
FONT_NAMES = [
    # Thu phap Viet
    "UTM Ong Do Gia.ttf", "UTM Ong Do Tre.ttf", "UTM ThuPhap Thien An.ttf", "UTM Brushtip-C.ttf",
    "UTM Bitsumishi Pro.ttf", "UTM Bustamalaka.ttf", "UTM Cookies.ttf", "UTM Fleur.ttf",
    "UTM Scriptina KT.ttf", "UTM Silk Script.ttf", "UTM Wedding K&T.ttf", "UTM A&S Signwriter.ttf",
    # Viet tay / but long
    "Inkfree.ttf", "LHANDW.TTF", "LCALLIG.TTF", "BRUSHSCI.TTF", "MTCORSVA.TTF", "SCRIPTBL.TTF", "segoepr.ttf",
    "segoesc.ttf", "comic.ttf",
]
CANVAS = 512


def find_font(name):
    for d in FONT_DIRS:
        p = os.path.join(d, name)
        if os.path.exists(p):
            return p
    return None


def supports(font, text):
    """Font co du glyph (ca dau tieng Viet) khong: so voi glyph cua ky tu khong ton tai."""
    def glyph(ch):
        img = Image.new("L", (200, 200), 0)
        ImageDraw.Draw(img).text((20, 20), ch, fill=255, font=font)
        return np.asarray(img)

    missing = glyph("\u0378")
    for ch in set(text):
        if ch.isspace():
            continue
        g = glyph(ch)
        if g.max() == 0 or np.array_equal(g, missing):
            return False
    return True


def render(font_path, text, rng):
    size = rng.randint(90, 150)
    font = ImageFont.truetype(font_path, size)
    img = Image.new("L", (CANVAS, CANVAS), 0)
    d = ImageDraw.Draw(img)
    bbox = d.textbbox((0, 0), text, font=font)
    tw, th = bbox[2] - bbox[0], bbox[3] - bbox[1]
    if tw <= 0 or th <= 0 or tw > CANVAS * 0.95 or th > CANVAS * 0.95:
        return None
    x = (CANVAS - tw) / 2 - bbox[0] + rng.uniform(-30, 30)
    y = (CANVAS - th) / 2 - bbox[1] + rng.uniform(-30, 30)
    d.text((x, y), text, fill=255, font=font)

    # Nghieng / xoay / keo nhu viet chuot
    angle = rng.uniform(-10, 10)
    shear = rng.uniform(-0.25, 0.25)
    sx = rng.uniform(0.85, 1.15)
    img = img.rotate(angle, resample=Image.BILINEAR, center=(CANVAS / 2, CANVAS / 2))
    img = img.transform((CANVAS, CANVAS), Image.AFFINE,
                        (1 / sx, shear, -shear * CANVAS / 2 + (1 - 1 / sx) * CANVAS / 2, 0, 1, 0),
                        resample=Image.BILINEAR)
    # Do day net: but chuot thuong deu va day hon font
    k = rng.choice([1, 3, 3, 5, 5, 7])
    if k > 1:
        img = img.filter(ImageFilter.MaxFilter(k))
    if rng.random() < 0.2:
        img = img.filter(ImageFilter.MinFilter(3))
    img = img.filter(ImageFilter.GaussianBlur(rng.uniform(0.3, 1.2)))
    ink = np.asarray(img, dtype=np.float32) / 255.0
    return to_input(ink)


def variants(word):
    return [word, word.lower(), word.upper()]


def main():
    per_font = int(sys.argv[1]) if len(sys.argv) > 1 else 40
    rng = random.Random(2026)
    fonts = []
    for name in FONT_NAMES:
        p = find_font(name)
        if p is None:
            print("  bo qua (khong co):", name)
            continue
        f = ImageFont.truetype(p, 100)
        if not all(supports(f, w) for w in LABEL_WORDS):
            print("  bo qua (thieu dau tieng Viet):", name)
            continue
        fonts.append(p)
    print("Dung", len(fonts), "font")

    total = 0
    for key, word in zip(LABEL_KEYS, LABEL_WORDS):
        folder = os.path.join(OUT, key)
        os.makedirs(folder, exist_ok=True)
        for old in os.listdir(folder):
            os.remove(os.path.join(folder, old))
        n = 0
        for fi, fp in enumerate(fonts):
            for i in range(per_font):
                text = rng.choice(variants(word))
                arr = render(fp, text, rng)
                if arr is None:
                    continue
                Image.fromarray((arr * 255).astype(np.uint8)).save(os.path.join(folder, f"{key}_f{fi:02d}_{i:03d}.png"))
                n += 1
        print(f"  {word}: {n} mau")
        total += n
    print("Tong:", total, "->", OUT)


if __name__ == "__main__":
    main()
