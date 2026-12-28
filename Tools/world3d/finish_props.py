"""
Turns the Blender track and ground renders (build_props.py) into game sprites.

    python Tools/world3d/finish_props.py

  Gates/gate_fill.png     arch body, white: tinted per door        } 448 x 744 at 200 ppu
  Gates/gate_opening.png  doorway mask: tinted dark per door        } = 2.24 x 3.72 units, the old
  Gates/gate_stroke.png   pearls, gloss + white sticker rim         } gate's size. Rewritten in place
                                                                      (GUIDs kept). Pivot on the feet.
  World/road_tile.png     6 x 8 m road tile (tinted per zone)         80 ppu, tiled
  World/kerb_tile.png     candy-cane kerb rod (tinted)                 tiled, 0.18 m wide
  World/kerb_stripe.png   its white helix stripes
  World/grass_tile.png    4 x 4 m seamless ground (tinted)            80 ppu, tiled
  World/decor_<name>_{base,tint,top}.png   ground props, 320 x 240 at 200 ppu, one shared scale
"""
import glob
import os

import numpy as np
from PIL import Image

import finish_scenery as fs

fs.LAYERS = ("base", "tint", "opening", "top")   # the gate has a doorway layer too

HERE = fs.HERE
OUT = fs.OUT
SPRITES = os.path.dirname(fs.WORLD)
GATES = os.path.join(SPRITES, "Gates")
WORLD = fs.WORLD

GATE_CANVAS = (448, 744)
GATE_BORDER_RAW = 12
GATE_BOTTOM_PAD = 3
DECOR_CANVAS = (320, 240)
DECOR_RAW_PX_PER_M = 640 / 1.6        # build_props: DECOR_PX[0] / DECOR_ORTHO
DECOR_BORDER_RAW = 9
DECOR_BOTTOM_PAD = 3
TILE_TEMPLATE = os.path.join(WORLD, "dash_pattern.png.meta")


def gate():
    layers = fs.pad_all(fs.load("gate"), GATE_BORDER_RAW * 2)
    foot = layers["tint"].getbbox()[3]
    body = np.maximum(np.asarray(layers["tint"].getchannel("A")),
                      np.asarray(layers["opening"].getchannel("A"))).astype(np.int16)   # rim only outside
    rim = np.asarray(fs.rim(fs.union_alpha(layers), GATE_BORDER_RAW)).astype(np.int16)
    top = fs.white(Image.fromarray(np.clip(rim - body, 0, 255).astype(np.uint8)))
    if "top" in layers:
        top.alpha_composite(layers["top"])
    layers["top"] = top

    box = fs.union_alpha(layers).getbbox()
    w, h = box[2] - box[0], box[3] - box[1]
    k = min((GATE_CANVAS[0] - 2) / w, (GATE_CANVAS[1] - GATE_BOTTOM_PAD - 1) / h)
    size = (round(w * k), round(h * k))
    x = (GATE_CANVAS[0] - size[0]) // 2
    y = GATE_CANVAS[1] - GATE_BOTTOM_PAD - size[1]
    pivot_y = (GATE_BOTTOM_PAD + (box[3] - foot) * k) / GATE_CANVAS[1]
    names = {"tint": "gate_fill", "opening": "gate_opening", "top": "gate_stroke"}
    for L, name in names.items():
        canvas = Image.new("RGBA", GATE_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(layers[L].crop(box).resize(size, Image.LANCZOS), (x, y))
        path = os.path.join(GATES, name + ".png")
        canvas.save(path, optimize=True)
        fs.write_meta(path, (0.5, pivot_y), path + ".meta")
    print(f"[world3d] gate: content {size} on {GATE_CANVAS}, pivot y {pivot_y:.4f}")


def tile(src, dst, ppu):
    im = Image.open(os.path.join(OUT, src)).convert("RGBA")
    path = os.path.join(WORLD, dst)
    im.save(path, optimize=True)
    meta = path + ".meta"
    fs.PPU_saved = fs.PPU
    fs.PPU = ppu
    try:
        fs.write_meta(path, (0.5, 0.5), meta if os.path.exists(meta) else TILE_TEMPLATE)
    finally:
        fs.PPU = fs.PPU_saved
    print(f"[world3d] {dst}: {im.size} at {ppu} ppu")


def decor(group):
    layers = fs.pad_all(fs.load(group), DECOR_BORDER_RAW * 2)
    union = fs.union_alpha(layers)
    foot = union.getbbox()[3]
    base = fs.white(fs.rim(union, DECOR_BORDER_RAW))
    if "base" in layers:
        base.alpha_composite(layers["base"])
    layers["base"] = base

    k = fs.PPU / DECOR_RAW_PX_PER_M                     # one scale for every prop: true sizes
    raw_w = layers["base"].width
    box = fs.union_alpha(layers).getbbox()
    # Centre on the render's centre line (the prop's origin), not on its bounding box.
    half = max(raw_w / 2 - box[0], box[2] - raw_w / 2)
    box = (round(raw_w / 2 - half), box[1], round(raw_w / 2 + half), box[3])
    w, h = box[2] - box[0], box[3] - box[1]
    size = (round(w * k), round(h * k))
    if size[0] > DECOR_CANVAS[0] or size[1] > DECOR_CANVAS[1] - DECOR_BOTTOM_PAD:
        raise SystemExit(f"{group} is {size}, bigger than the decor canvas {DECOR_CANVAS}")
    x = (DECOR_CANVAS[0] - size[0]) // 2
    y = DECOR_CANVAS[1] - DECOR_BOTTOM_PAD - size[1]
    pivot_y = (DECOR_BOTTOM_PAD + (box[3] - foot) * k) / DECOR_CANVAS[1]
    template = os.path.join(WORLD, "lollipop_stick.png.meta")
    for L, im in layers.items():
        canvas = Image.new("RGBA", DECOR_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(im.crop(box).resize(size, Image.LANCZOS), (x, y))
        path = os.path.join(WORLD, f"{group}_{L}.png")
        canvas.save(path, optimize=True)
        fs.write_meta(path, (0.5, pivot_y), template)
    print(f"[world3d] {group}: content {size} on {DECOR_CANVAS}, layers {sorted(layers)}")


EMBLEM_CANVAS = (208, 208)       # 1.04 units at 200 ppu: the old 104 px emblems' size
EMBLEM_BORDER_RAW = 10


def emblems():
    """Door emblems: one untinted layer plus the white sticker rim, rewritten in place."""
    for path in sorted(glob.glob(os.path.join(OUT, "emblem_*_top.png"))):
        name = os.path.basename(path)[:-len("_top.png")]
        raw = fs.pad_all({"top": Image.open(path).convert("RGBA")}, EMBLEM_BORDER_RAW * 2)["top"]
        art = fs.white(fs.rim(raw.getchannel("A"), EMBLEM_BORDER_RAW))
        art.alpha_composite(raw)
        dst = os.path.join(GATES, name + ".png")
        box = art.getbbox()
        w, h = box[2] - box[0], box[3] - box[1]
        k = min((EMBLEM_CANVAS[0] - 2) / w, (EMBLEM_CANVAS[1] - 2) / h)
        size = (round(w * k), round(h * k))
        canvas = Image.new("RGBA", EMBLEM_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(art.crop(box).resize(size, Image.LANCZOS),
                               ((EMBLEM_CANVAS[0] - size[0]) // 2, (EMBLEM_CANVAS[1] - size[1]) // 2))
        canvas.save(dst, optimize=True)
        fs.write_meta(dst, (0.5, 0.5), dst + ".meta")
        print(f"[world3d] {name}: content {size} on {EMBLEM_CANVAS}")


if __name__ == "__main__":
    emblems()
    gate()
    tile("road_tint.png", "road_tile.png", 80)
    tile("kerb_tint.png", "kerb_tile.png", 266)
    tile("kerb_top.png", "kerb_stripe.png", 266)
    tile("grass_tint.png", "grass_tile.png", 80)
    groups = sorted({os.path.basename(p).rsplit("_", 1)[0] for p in glob.glob(os.path.join(OUT, "decor_*_*.png"))})
    for g in groups:
        decor(g)
