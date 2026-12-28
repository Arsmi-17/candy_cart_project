"""
Turns the Blender scenery layers (Tools/world3d/out) into game sprites.

    python Tools/world3d/finish_scenery.py

Every group's layers share ONE crop and ONE scale, so they stack pixel-exact in game:

  mountains  mountain_<i>_tint.png  white body: the game tints it per zone (SpriteRenderer.color)
             mountain_<i>_top.png   frosting + sprinkles + the white sticker rim, never tinted
             840 x 340 at 200 ppu = 4.2 x 1.7 units, the old hill_fill's world size, so the scene's
             hill scales keep working. Content fills the canvas; bottom cut flush (pivot 0.5, 0).

  trees      tree_<v>_base.png      trunk / stick + the white sticker rim around the whole tree
             tree_<v>_tint.png      canopy, white: tinted per zone
             tree_<v>_top.png       sprinkles, cherry, star, swirl ... never tinted
             360 x 520 at 200 ppu = 1.8 x 2.6 units; pivot on the trunk's foot.

  sky        sun.png (white sticker rim, 320 x 320) and cloud.png / cloud_1.png / cloud_2.png
             (440 x 220), 200 ppu: the old sprites' world sizes. sun.png and cloud.png are rewritten
             in place, so the scene keeps its references. Centre pivot.
"""
import os
import re
import uuid

import numpy as np
from PIL import Image, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(HERE, "out")
WORLD = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites", "World")
PPU = 200

MOUNTAIN_CANVAS = (840, 340)
MOUNTAIN_BORDER_RAW = 10          # sticker rim in raw pixels (the raw is 2x the sprite)
TREE_CANVAS = (360, 520)
TREE_BORDER_RAW = 14
TREE_BOTTOM_PAD = 4
LAYERS = ("base", "tint", "top")


def load(group):
    found = {}
    for L in LAYERS:
        p = os.path.join(OUT, f"{group}_{L}.png")
        if os.path.exists(p):
            found[L] = Image.open(p).convert("RGBA")
    if not found:
        raise SystemExit(f"no renders for {group} - run build_scenery.py in Blender first")
    return found


def union_alpha(layers):
    a = None
    for im in layers.values():
        a = im.getchannel("A") if a is None else Image.fromarray(
            np.maximum(np.asarray(a), np.asarray(im.getchannel("A"))))
    return a


def rim(alpha, radius):
    """Round dilation of alpha: blur, threshold, soften one pixel for anti-aliasing."""
    a = alpha.filter(ImageFilter.GaussianBlur(radius / 2))
    return a.point(lambda v: 255 if v > 8 else 0).filter(ImageFilter.GaussianBlur(1.2))


def white(alpha):
    im = Image.new("RGBA", alpha.size, (255, 255, 255, 0))
    im.putalpha(alpha)
    return im


def pad_all(layers, pad):
    out = {}
    for k, im in layers.items():
        big = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), (0, 0, 0, 0))
        big.alpha_composite(im, (pad, pad))
        out[k] = big
    return out


def write_meta(png, pivot, template):
    meta = png + ".meta"
    if os.path.exists(meta):
        m = open(meta, encoding="utf8").read()
    else:
        m = open(template, encoding="utf8").read()
        m = re.sub(r"^guid: \w+", "guid: " + uuid.uuid4().hex, m, flags=re.M)
        m = re.sub(r"spriteID: \w+", "spriteID: " + uuid.uuid4().hex, m)
    m = re.sub(r"spritePixelsToUnits: [\d.]+", f"spritePixelsToUnits: {PPU}", m)
    m = re.sub(r"(\n  )alignment: \d+", r"\1alignment: 9", m, count=1)
    m = re.sub(r"spritePivot: \{x: [\d.]+, y: [\d.]+\}", f"spritePivot: {{x: {pivot[0]:.4f}, y: {pivot[1]:.4f}}}", m)
    m = re.sub(r"maxTextureSize: \d+", "maxTextureSize: 1024", m)
    open(meta, "w", encoding="utf8").write(m)


def mountain(i):
    group = f"mountain_{i}"
    layers = pad_all(load(group), MOUNTAIN_BORDER_RAW * 2)
    body = layers["tint"].getchannel("A")
    a = np.asarray(body)
    xs = np.where(a.max(axis=0) > 0)[0]
    x0, x1 = xs[0], xs[-1]
    # Flush ground line: the lowest row that is (almost) solid body across the middle of the range.
    mid = a[:, x0 + (x1 - x0) // 6: x1 - (x1 - x0) // 6] > 250
    solid = np.where(mid.mean(axis=1) > 0.98)[0]
    ground = int(solid[-1]) - 2

    border = np.asarray(rim(union_alpha(layers), MOUNTAIN_BORDER_RAW)).astype(np.int16)
    border = np.clip(border - a.astype(np.int16), 0, 255).astype(np.uint8)   # only outside the body
    top = white(Image.fromarray(border))
    if "top" in layers:
        top.alpha_composite(layers["top"])
    layers = {"tint": layers["tint"], "top": top}

    box = union_alpha(layers).getbbox()
    box = (box[0], box[1], box[2], ground)
    os.makedirs(WORLD, exist_ok=True)
    template = os.path.join(WORLD, "hill_fill.png.meta")
    for L, im in layers.items():
        sprite = im.crop(box).resize(MOUNTAIN_CANVAS, Image.LANCZOS)
        path = os.path.join(WORLD, f"{group}_{L}.png")
        sprite.save(path, optimize=True)
        write_meta(path, (0.5, 0.0), template)
    print(f"[world3d] {group}: crop {box[2] - box[0]}x{box[3] - box[1]} -> {MOUNTAIN_CANVAS}")


def tree(v):
    group = f"tree_{v}"
    layers = pad_all(load(group), TREE_BORDER_RAW * 2)
    foot = layers["base"].getbbox()[3]                     # trunk's lowest row, before the rim
    border = white(rim(union_alpha(layers), TREE_BORDER_RAW))
    border.alpha_composite(layers["base"])
    layers["base"] = border

    box = union_alpha(layers).getbbox()
    w, h = box[2] - box[0], box[3] - box[1]
    k = min((TREE_CANVAS[0] - 4) / w, (TREE_CANVAS[1] - TREE_BOTTOM_PAD - 2) / h)
    size = (round(w * k), round(h * k))
    x = (TREE_CANVAS[0] - size[0]) // 2
    y = TREE_CANVAS[1] - TREE_BOTTOM_PAD - size[1]
    pivot_y = (TREE_BOTTOM_PAD + (box[3] - foot) * k) / TREE_CANVAS[1]
    template = os.path.join(WORLD, "lollipop_stick.png.meta")
    for L, im in layers.items():
        canvas = Image.new("RGBA", TREE_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(im.crop(box).resize(size, Image.LANCZOS), (x, y))
        path = os.path.join(WORLD, f"{group}_{L}.png")
        canvas.save(path, optimize=True)
        write_meta(path, (0.5, pivot_y), template)
    print(f"[world3d] {group}: content {size} on {TREE_CANVAS}, pivot y {pivot_y:.4f}")


SUN_CANVAS = (320, 320)
SUN_BORDER_RAW = 12
CLOUD_CANVAS = (440, 220)


def fit_centre(im, canvas, path, template):
    box = im.getbbox()
    w, h = box[2] - box[0], box[3] - box[1]
    k = min((canvas[0] - 4) / w, (canvas[1] - 4) / h)
    size = (round(w * k), round(h * k))
    out = Image.new("RGBA", canvas, (0, 0, 0, 0))
    out.alpha_composite(im.crop(box).resize(size, Image.LANCZOS),
                        ((canvas[0] - size[0]) // 2, (canvas[1] - size[1]) // 2))
    out.save(path, optimize=True)
    write_meta(path, (0.5, 0.5), template)
    print(f"[world3d] {os.path.basename(path)}: content {size} on {canvas}")


def sky():
    raw = pad_all(load("sun"), SUN_BORDER_RAW * 2)["top"]
    sun = white(rim(raw.getchannel("A"), SUN_BORDER_RAW))
    sun.alpha_composite(raw)
    path = os.path.join(WORLD, "sun.png")
    fit_centre(sun, SUN_CANVAS, path, path + ".meta")
    template = os.path.join(WORLD, "cloud.png.meta")
    for i in range(3):
        name = "cloud.png" if i == 0 else f"cloud_{i}.png"   # cloud.png keeps its GUID for the scene
        fit_centre(load(f"cloud_{i}")["top"], CLOUD_CANVAS, os.path.join(WORLD, name), template)


if __name__ == "__main__":
    sky()
    for i in range(3):
        mountain(i)
    for v in range(3):
        tree(v)
