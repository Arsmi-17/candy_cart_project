"""Renders the phone pad's kart pictures from the hero sprite layers.

Recreates the game's KartTint shader (Assets/_Game/Shaders/KartTint.hlsl) on the hero
layers (back + driver + front). The kart gets the classic pink paint and the helmet the
seat colour (the same list as PartyRules.cs SeatColors and controller.js SEAT_COLORS).

Writes {tub,scooter,buggy,pod,luxe}_p{1..4}.png (happy driver) and dizzy_p{1..4}.png
(tub body, dizzy driver), each cropped to its content, scaled to --width and palette-
quantized to keep the download small.

Usage: python Tools/pocket/render_heroes.py --kart Assets/_Game/Art/Sprites/Kart \
           --out PocketConsole/controller/img --width 320
"""
import argparse
import os

import numpy as np
from PIL import Image

KART_PINK = (1.0, 0.3019608, 0.5529412)
LILAC = (0.647, 0.573, 1.0)
SHADE, MIX, HIGH, CODE = 0.7, 0.18, 0.3, 0.2140
SEATS = {1: "#ff4d4d", 2: "#ffa233", 3: "#ffd633", 4: "#5ad469"}
BODIES = ["tub", "scooter", "buggy", "pod", "luxe"]


def lin(c):
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)


def srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def hex_rgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def load(path):
    return np.asarray(Image.open(path).convert("RGBA"), dtype=np.float64) / 255


def tint(detail_path, mask_path, kart, helmet):
    """One layer: the detail sprite over the mask recoloured as KartTint does."""
    d, m = load(detail_path), load(mask_path)
    is_kart = (m[..., 1] <= m[..., 0])[..., None]
    code = lin(np.maximum(m[..., 0], m[..., 1]))
    t = np.clip((code - CODE) / (1 - CODE), 0, 1)[..., None]
    base = lin(np.where(is_kart, np.array(kart), np.array(helmet)))
    shadow = base * SHADE * (1 - MIX) + lin(LILAC) * MIX
    col = shadow * (1 - t) + base * t + HIGH * lin(m[..., 2])[..., None]
    tinted = srgb(col)
    da, ma = d[..., 3:4], m[..., 3:4]
    premul = d[..., :3] * da + tinted * ma
    a = np.clip(da + ma, 0, 1)
    rgb = np.where(a > 0, premul / np.maximum(a, 1e-6), 0)
    return np.concatenate([np.clip(rgb, 0, 1), a], axis=-1)


def over(top, bottom):
    ta, ba = top[..., 3:4], bottom[..., 3:4]
    a = ta + ba * (1 - ta)
    rgb = np.where(a > 0, (top[..., :3] * ta + bottom[..., :3] * ba * (1 - ta)) / np.maximum(a, 1e-6), 0)
    return np.concatenate([rgb, a], axis=-1)


def save(arr, path, width):
    im = Image.fromarray((np.clip(arr, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")
    im = im.crop(im.getbbox())
    height = max(1, round(im.height * width / im.width))
    im = im.resize((width, height), Image.LANCZOS)
    im = im.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE)
    im.save(path, optimize=True)


def render(kart_dir, out_dir, width):
    hero, masks = os.path.join(kart_dir, "Hero"), os.path.join(kart_dir, "Masks")
    os.makedirs(out_dir, exist_ok=True)

    def layer(name, helmet):
        return tint(os.path.join(hero, name + ".png"), os.path.join(masks, name + "_mask.png"), KART_PINK, helmet)

    jobs = [(body, slot, "happy", f"{body}_p{slot}.png") for body in BODIES for slot in SEATS]
    jobs += [("tub", slot, "dizzy", f"dizzy_p{slot}.png") for slot in SEATS]
    for body, slot, mood, name in jobs:
        helmet = hex_rgb(SEATS[slot])
        back = layer(f"hero_{body}_back", helmet)
        driver = layer(f"hero_driver_{mood}_00", helmet)
        front = layer(f"hero_{body}_front", helmet)
        save(over(front, over(driver, back)), os.path.join(out_dir, name), width)
        print(name)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--kart", default="Assets/_Game/Art/Sprites/Kart", help="the Kart sprites folder (has Hero/ and Masks/)")
    parser.add_argument("--out", required=True, help="output folder")
    parser.add_argument("--width", type=int, default=320, help="output width in pixels")
    args = parser.parse_args()
    render(args.kart, args.out, args.width)


if __name__ == "__main__":
    main()
