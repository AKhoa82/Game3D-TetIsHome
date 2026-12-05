"""Make a tileable, mottled dong leaf texture for a wrapped banh chung."""
from pathlib import Path
import argparse

import numpy as np
from PIL import Image, ImageFilter


def make_texture(path: Path, size: int = 1024) -> None:
    rng = np.random.default_rng(20261205)
    y, x = np.mgrid[0:size, 0:size].astype(np.float32)
    x /= size
    y /= size

    variation = np.zeros((size, size), dtype=np.float32)
    for grid, strength in ((8, 9), (23, 5), (71, 2.4), (240, 1.2)):
        noise = (rng.random((grid, grid)) * 255).astype(np.uint8)
        image = Image.fromarray(noise, "L").resize((size, size), Image.Resampling.BICUBIC)
        variation += (np.asarray(image, dtype=np.float32) - 127) / 127 * strength

    # Oblique secondary veins blend into the cloth-like leaf surface.
    vein_spacing = .074
    phase = np.mod(y + .54 * np.abs(x - .5), vein_spacing) / vein_spacing
    vein_distance = np.minimum(phase, 1 - phase)
    fine_veins = 4.8 * np.exp(-((vein_distance / .068) ** 2))
    main_vein = 8 * np.exp(-(((x - .5) / .009) ** 2))
    fine_grain = rng.normal(0, 1.8, (size, size)).astype(np.float32)
    shade = variation + fine_veins + main_vein + fine_grain

    rgb = np.empty((size, size, 3), dtype=np.uint8)
    rgb[..., 0] = np.clip(38 + shade * .62, 0, 255)
    rgb[..., 1] = np.clip(79 + shade * 1.05, 0, 255)
    rgb[..., 2] = np.clip(39 + shade * .62, 0, 255)
    image = Image.fromarray(rgb, "RGB").filter(ImageFilter.GaussianBlur(.35))
    path.parent.mkdir(parents=True, exist_ok=True)
    image.save(path, optimize=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    make_texture(args.output)
