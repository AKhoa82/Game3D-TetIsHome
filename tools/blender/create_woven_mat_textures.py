"""Draw original woven-mat textures for the open and rolled 3D models.

Requires Pillow. Run: python create_woven_mat_textures.py --output FOLDER
"""

import argparse
import math
from pathlib import Path

from PIL import Image, ImageDraw


STRAW = (219, 207, 171)
STRAW_LIGHT = (232, 220, 187)
STRAW_DARK = (195, 181, 146)
RED = (162, 39, 49)
RED_LIGHT = (188, 67, 75)
RED_DARK = (112, 27, 38)
GREEN = (32, 104, 63)
GREEN_LIGHT = (66, 132, 78)
PINK = (212, 123, 125)


def woven_background(size):
    image = Image.new("RGB", size, STRAW)
    draw = ImageDraw.Draw(image)
    width, height = size
    for x in range(0, width, 4):
        color = STRAW_LIGHT if (x // 4) % 2 == 0 else STRAW_DARK
        draw.line((x, 0, x, height), fill=color, width=1)
    for y in range(0, height, 4):
        color = (226, 213, 179) if (y // 4) % 2 == 0 else (204, 191, 157)
        draw.line((0, y, width, y), fill=color, width=1)
    return image


def leaf(draw, x, y, direction, scale=1):
    length = 40 * scale
    width = 19 * scale
    dx, dy = math.cos(direction), math.sin(direction)
    px, py = -dy, dx
    tip = (x + dx * length, y + dy * length)
    polygon = [
        (x, y),
        (x + dx * length * 0.52 + px * width, y + dy * length * 0.52 + py * width),
        tip,
        (x + dx * length * 0.52 - px * width, y + dy * length * 0.52 - py * width),
    ]
    draw.polygon(polygon, fill=GREEN)
    draw.line((x, y, *tip), fill=GREEN_LIGHT, width=max(1, round(2 * scale)))


def rose(draw, x, y, radius=32):
    draw.ellipse((x-radius, y-radius, x+radius, y+radius), fill=RED_DARK)
    for index in range(7):
        angle = index * math.tau / 7
        px = x + math.cos(angle) * radius * 0.48
        py = y + math.sin(angle) * radius * 0.48
        r = radius * 0.45
        draw.ellipse((px-r, py-r, px+r, py+r), fill=RED_LIGHT)
        draw.arc((px-r, py-r, px+r, py+r), 30, 250, fill=PINK, width=max(2, round(radius * 0.09)))
    r = radius * 0.35
    draw.ellipse((x-r, y-r, x+r, y+r), fill=RED)
    draw.arc((x-r*0.8, y-r*0.8, x+r*0.8, y+r*0.8), 30, 305,
             fill=PINK, width=max(2, round(radius * 0.1)))


def bouquet(draw, x, y, scale=1, flip=1):
    stem_width = max(2, round(6 * scale))
    draw.line((x, y+75*scale*flip, x, y-50*scale*flip), fill=GREEN, width=stem_width)
    draw.line((x, y+30*scale*flip, x-83*scale, y-12*scale*flip), fill=GREEN, width=stem_width)
    draw.line((x, y+30*scale*flip, x+82*scale, y-17*scale*flip), fill=GREEN, width=stem_width)
    leaf(draw, x-20*scale, y+26*scale*flip, math.pi*1.05 if flip > 0 else math.pi*.95, scale)
    leaf(draw, x+22*scale, y+22*scale*flip, -.15 if flip > 0 else .15, scale)
    leaf(draw, x-56*scale, y+8*scale*flip, math.pi*1.25 if flip > 0 else math.pi*.75, scale*.75)
    leaf(draw, x+53*scale, y+5*scale*flip, -.75 if flip > 0 else .75, scale*.75)
    rose(draw, x, y-32*scale*flip, round(32*scale))
    rose(draw, x-85*scale, y-17*scale*flip, round(25*scale))
    rose(draw, x+83*scale, y-22*scale*flip, round(24*scale))
    for offset in (-112, 112):
        draw.ellipse((x+offset*scale-7*scale, y+20*scale*flip-7*scale,
                      x+offset*scale+7*scale, y+20*scale*flip+7*scale), fill=RED)


def create_open_texture(path):
    width, height = 1024, 2048
    image = woven_background((width, height))
    draw = ImageDraw.Draw(image)
    for inset, band_width, color in ((8, 57, RED), (88, 12, RED_DARK),
                                     (116, 7, RED_LIGHT), (136, 5, RED_DARK)):
        draw.rectangle((inset, inset, width-inset-1, height-inset-1),
                       outline=color, width=band_width)
    # Rosettes at each end and the small fruit-and-leaf motif at the centre.
    bouquet(draw, width//2, 315, 1.30, 1)
    bouquet(draw, width//2, height-315, 1.30, -1)
    draw.line((500, 850, 500, 1240), fill=GREEN, width=14)
    draw.ellipse((440, 885, 575, 1030), fill=(208, 110, 59))
    draw.ellipse((485, 900, 625, 1050), fill=(192, 69, 62))
    draw.ellipse((435, 1050, 572, 1200), fill=(220, 170, 62))
    draw.ellipse((480, 1080, 615, 1220), fill=(180, 64, 70))
    leaf(draw, 500, 920, -2.4, 1.45)
    leaf(draw, 540, 900, -.55, 1.5)
    leaf(draw, 472, 1085, 2.7, 1.25)
    leaf(draw, 590, 1135, .4, 1.15)
    image.save(path)
    return image


def create_rolled_texture(path):
    width, height = 1024, 1024
    image = woven_background((width, height))
    draw = ImageDraw.Draw(image)
    draw.rectangle((0, 0, width, 74), fill=RED)
    draw.rectangle((0, height-74, width, height), fill=RED)
    for y, thickness in ((90, 9), (113, 5), (height-91, 9), (height-115, 5)):
        draw.line((0, y, width, y), fill=RED_DARK, width=thickness)
    draw.line((0, 142, width, 142), fill=RED_LIGHT, width=3)
    draw.line((0, height-143, width, height-143), fill=RED_LIGHT, width=3)
    bouquet(draw, 235, 415, 1.2, 1)
    bouquet(draw, 720, 655, 1.1, -1)
    for x in (75, 505, 960):
        leaf(draw, x, 560, math.pi/4, 1.05)
    image.save(path)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, required=True)
    output = parser.parse_args().output
    output.mkdir(parents=True, exist_ok=True)
    front = create_open_texture(output / "WovenMat_Open_Pattern.png")
    # The back has the same artwork and weave, with slightly softer ink colours.
    reverse = Image.blend(front, Image.new("RGB", front.size, STRAW), 0.22)
    reverse.save(output / "WovenMat_Reverse_Pattern.png")
    create_rolled_texture(output / "WovenMat_Rolled_Pattern.png")
    print("Created front, reverse, and rolled woven mat textures in", output)
