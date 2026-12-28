"""
Turns the Blender renders into game sprites: white sticker border (same look as the UI kit),
downsampled, laid out on the sprite canvas with the tyres on the pivot, and the import settings
(pixels-per-unit, pivot) written into each .meta so the kart keeps its world size.

All frames share ONE crop and ONE scale (the union of every frame's bounds), so nothing jitters
when the game flips through them.

    python Tools/kart3d/finish_sprite.py

Writes:
    Assets/_Game/Art/Sprites/Kart/kart_classic.png         frame 0 (the still the scene references)
    Assets/_Game/Art/Sprites/Kart/Anim/kart_classic_NN.png the idle-drive loop
    Assets/_Game/Art/Sprites/World/fx_puff.png             exhaust puff for the particle system
    Assets/_Game/Art/Sprites/Kart/Anim/hero_<mood>_NN.png  menu (happy) / game-over (dizzy) loops
    Assets/_Game/Art/Sprites/Kart/char_front_<mood>.png    frame 0 of each (what the screens reference)
"""
import glob
import os
import re
import uuid

from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
RAW_GLOB = os.path.join(HERE, "out", "kart_classic_raw_[0-9][0-9].png")
SPRITES = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites")
STILL = os.path.join(SPRITES, "Kart", "kart_classic.png")
ANIM_DIR = os.path.join(SPRITES, "Kart", "Anim")
PUFF = os.path.join(SPRITES, "World", "fx_puff.png")

CANVAS = (432, 496)        # final sprite, pixels
PPU = 200                  # 432 px / 200 = 2.16 world units wide: the old sprite's size
CONTENT_WIDTH = 420        # bordered kart width on the canvas
BORDER_RAW = 18            # white sticker border, in raw-render pixels
BOTTOM_PAD = 6             # transparent rows under the border


def sticker(raw):
    pad = BORDER_RAW * 2
    big = Image.new("RGBA", (raw.width + pad * 2, raw.height + pad * 2), (0, 0, 0, 0))
    big.alpha_composite(raw, (pad, pad))
    # Round dilation: blur the alpha, threshold, then soften one pixel for anti-aliasing.
    a = big.getchannel("A").filter(ImageFilter.GaussianBlur(BORDER_RAW / 2))
    a = a.point(lambda v: 255 if v > 8 else 0).filter(ImageFilter.GaussianBlur(1.2))
    out = Image.new("RGBA", big.size, (255, 255, 255, 0))
    out.putalpha(a)
    out.alpha_composite(big)
    return out


def union_bbox(images):
    boxes = [im.getbbox() for im in images]
    return (min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes))


def write_meta(png, pivot_y, ppu, template):
    meta = png + ".meta"
    if os.path.exists(meta):
        m = open(meta, encoding="utf8").read()
    else:
        m = open(template, encoding="utf8").read()
        m = re.sub(r"^guid: \w+", "guid: " + uuid.uuid4().hex, m, flags=re.M)
        m = re.sub(r"spriteID: \w+", "spriteID: " + uuid.uuid4().hex, m)
    m = re.sub(r"spritePixelsToUnits: [\d.]+", f"spritePixelsToUnits: {ppu}", m)
    m = re.sub(r"spritePivot: \{x: [\d.]+, y: [\d.]+\}", f"spritePivot: {{x: 0.5, y: {pivot_y:.4f}}}", m)
    m = re.sub(r"maxTextureSize: \d+", "maxTextureSize: 1024", m)
    open(meta, "w", encoding="utf8").write(m)


def kart_frames():
    raws = [Image.open(p).convert("RGBA") for p in sorted(glob.glob(RAW_GLOB))]
    if not raws:
        raise SystemExit("no renders in Tools/kart3d/out - run build_kart.py in Blender first")
    box = union_bbox(raws)
    stickers = [sticker(r.crop(box)) for r in raws]
    sbox = union_bbox(stickers)
    stickers = [s.crop(sbox) for s in stickers]
    w, h = stickers[0].size

    k = CONTENT_WIDTH / w
    max_h = CANVAS[1] - BOTTOM_PAD - 2
    if h * k > max_h:
        k = max_h / h
    size = (round(w * k), round(h * k))
    x = (CANVAS[0] - size[0]) // 2
    y = CANVAS[1] - BOTTOM_PAD - size[1]
    pivot_y = (BOTTOM_PAD + BORDER_RAW * k) / CANVAS[1]   # tyre contact line

    os.makedirs(ANIM_DIR, exist_ok=True)
    for i, s in enumerate(stickers):
        canvas = Image.new("RGBA", CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(s.resize(size, Image.LANCZOS), (x, y))
        path = os.path.join(ANIM_DIR, f"kart_classic_{i:02d}.png")
        canvas.save(path)
        if i == 0:
            canvas.save(STILL)
    write_meta(STILL, pivot_y, PPU, STILL + ".meta")
    for i in range(len(stickers)):
        write_meta(os.path.join(ANIM_DIR, f"kart_classic_{i:02d}.png"), pivot_y, PPU, STILL + ".meta")
    print(f"[kart3d] {len(stickers)} frames, content {size} on {CANVAS}, ppu {PPU}, pivot y {pivot_y:.4f}")


HERO_CANVAS = (576, 528)   # the UI hero's artboard (screens place it with preserveAspect)
HERO_FIT = (560, 512)


def hero_frames(mood):
    paths = sorted(glob.glob(os.path.join(HERE, "out", f"hero_{mood}_raw_[0-9][0-9].png")))
    if not paths:
        print(f"[kart3d] no hero_{mood} renders, skipped")
        return
    raws = [Image.open(p).convert("RGBA") for p in paths]
    box = union_bbox(raws)
    stickers = [sticker(r.crop(box)) for r in raws]
    sbox = union_bbox(stickers)
    stickers = [s.crop(sbox) for s in stickers]
    w, h = stickers[0].size
    k = min(HERO_FIT[0] / w, HERO_FIT[1] / h)
    size = (round(w * k), round(h * k))
    x = (HERO_CANVAS[0] - size[0]) // 2
    y = (HERO_CANVAS[1] - size[1]) // 2
    template = os.path.join(SPRITES, "Kart", "char_front_happy.png.meta")
    for i, s in enumerate(stickers):
        canvas = Image.new("RGBA", HERO_CANVAS, (0, 0, 0, 0))
        canvas.alpha_composite(s.resize(size, Image.LANCZOS), (x, y))
        path = os.path.join(ANIM_DIR, f"hero_{mood}_{i:02d}.png")
        canvas.save(path)
        write_meta(path, 0.5, 100, template)
        if i == 0:
            canvas.save(os.path.join(SPRITES, "Kart", f"char_front_{mood}.png"))
    print(f"[kart3d] hero_{mood}: {len(stickers)} frames, content {size}")


def puff(size=128, ss=4):
    """Cartoon exhaust puff: cream ball with a lilac shade crescent, no outline (it is smoke)."""
    S = size * ss
    shade = Image.new("L", (S, S), 0)
    ImageDraw.Draw(shade).ellipse([S * 0.06, S * 0.06, S * 0.94, S * 0.94], fill=255)
    lit = Image.new("L", (S, S), 0)
    ImageDraw.Draw(lit).ellipse([S * 0.02, S * 0.0, S * 0.84, S * 0.82], fill=255)
    lit = Image.composite(lit, Image.new("L", (S, S), 0), shade)
    out = Image.new("RGBA", (S, S), (0xE4, 0xDC, 0xFF, 0))
    out.putalpha(shade)
    top = Image.new("RGBA", (S, S), (255, 255, 255, 0))
    top.putalpha(lit)
    out.alpha_composite(top)
    out.resize((size, size), Image.LANCZOS).save(PUFF)
    print("[kart3d] fx_puff")


if __name__ == "__main__":
    kart_frames()
    hero_frames("happy")
    hero_frames("dizzy")
    puff()
