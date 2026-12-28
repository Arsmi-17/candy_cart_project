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
    Assets/_Game/Art/Sprites/Kart/Masks/<frame>_mask.png   the tint mask of every frame above

Recolourable karts (M2): build_kart.py renders each frame three times (raw, detail, mask). The
sprites written here are the DETAIL pass with the sticker border; each one's tint mask goes to
Kart/Masks and becomes the sprite's _MaskTex secondary texture in Unity (KartFxBuilder). The
"Candy Kart/Kart Tint" shaders add the two back together. As a check, every frame is recomposed
here with the original colours and compared against the raw render; the script fails if they
drift apart.
"""
import glob
import os
import re
import uuid

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(HERE, "out")
SPRITES = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites")
STILL = os.path.join(SPRITES, "Kart", "kart_classic.png")
ANIM_DIR = os.path.join(SPRITES, "Kart", "Anim")
PUFF = os.path.join(SPRITES, "World", "fx_puff.png")
MASK_DIR = os.path.join(SPRITES, "Kart", "Masks")

# The toon material's colours and constants (build_kart.py), for the recomposition check.
KART_BODY = "#FF4D8D"
HELMET = "#43D9AD"
LILAC = "#A592FF"
SHADE, SHADOW_MIX, HIGHLIGHT = 0.70, 0.18, 0.30
MASK_SHADOW = 0.2140
MAX_MEAN_ERROR = 1.5      # 0..255, averaged over the visible pixels
MAX_P99_ERROR = 24.0      # 99th percentile: allows the odd anti-aliased edge pixel

CANVAS = (432, 496)        # final sprite, pixels
PPU = 200                  # 432 px / 200 = 2.16 world units wide: the old sprite's size
CONTENT_WIDTH = 420        # bordered kart width on the canvas
BORDER_RAW = 18            # white sticker border, in raw-render pixels
BOTTOM_PAD = 6             # transparent rows under the border


def border_alpha(alpha, pad):
    """The white sticker border's alpha for a silhouette (round dilation, softened one pixel)."""
    big = Image.new("L", (alpha.width + pad * 2, alpha.height + pad * 2), 0)
    big.paste(alpha, (pad, pad))
    a = big.filter(ImageFilter.GaussianBlur(BORDER_RAW / 2))
    return a.point(lambda v: 255 if v > 8 else 0).filter(ImageFilter.GaussianBlur(1.2))


def premul(im):
    a = np.asarray(im, dtype=np.float64) / 255.0
    return np.dstack([a[..., :3] * a[..., 3:4], a[..., 3]])


def straight(p):
    """Premultiplied float RGBA -> straight-alpha PIL image."""
    a = np.clip(p[..., 3:4], 0.0, 1.0)
    rgb = np.where(a > 1e-6, p[..., :3] / np.maximum(a, 1e-6), 0.0)
    out = np.dstack([np.clip(rgb, 0, 1), a]) * 255.0
    return Image.fromarray(np.round(out).astype(np.uint8), "RGBA")


def pad_to(im, pad):
    big = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2), (0, 0, 0, 0))
    big.paste(im, (pad, pad))
    return big


def layers(raw, detail, mask):
    """
    The three passes of one frame, cropped alike, as sticker sprites:
      full    raw over the white border (what the game showed before M2)
      detail  detail pass over the border, the border kept only where no tintable surface is
      mask    mask pass, no border
    """
    pad = BORDER_RAW * 2
    rp, dp, mp = premul(pad_to(raw, pad)), premul(pad_to(detail, pad)), premul(pad_to(mask, pad))
    border = np.asarray(border_alpha(raw.getchannel("A"), pad), dtype=np.float64) / 255.0
    white = np.dstack([border, border, border, border])

    full = rp + white * (1.0 - rp[..., 3:4])
    covered = np.clip(dp[..., 3:4] + mp[..., 3:4], 0.0, 1.0)
    det = dp + white * (1.0 - covered)
    return straight(full), straight(det), straight(mp)


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0.0, 1.0)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def hex_rgb(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)])


def recompose(detail, mask):
    """The Kart Tint shader in numpy, with the original colours. Returns straight RGBA 0..255."""
    d = np.asarray(detail, dtype=np.float64) / 255.0
    m = np.asarray(mask, dtype=np.float64) / 255.0
    is_kart = (m[..., 0] >= m[..., 1])[..., None]
    code = to_linear(np.maximum(m[..., 0], m[..., 1]))[..., None]
    t = np.clip((code - MASK_SHADOW) / (1 - MASK_SHADOW), 0, 1)
    base = np.where(is_kart, to_linear(hex_rgb(KART_BODY)), to_linear(hex_rgb(HELMET)))
    shadow = base * SHADE * (1 - SHADOW_MIX) + to_linear(hex_rgb(LILAC)) * SHADOW_MIX
    lin = shadow + (base - shadow) * t + HIGHLIGHT * to_linear(m[..., 2:3])
    tinted = to_srgb(lin)
    rgb = d[..., :3] * d[..., 3:4] + tinted * m[..., 3:4]
    a = np.clip(d[..., 3:4] + m[..., 3:4], 0, 1)
    return np.dstack([rgb, a]) * 255.0   # premultiplied, like the shader's output


def check(full, detail, mask, label):
    want = premul(full) * 255.0
    got = recompose(detail, mask)
    seen = want[..., 3] > 8
    err = np.abs(got - want)[seen].max(axis=1)
    mean, p99 = float(err.mean()), float(np.percentile(err, 99))
    print(f"[kart3d] {label}: recomposed vs raw, mean {mean:.2f}, p99 {p99:.1f} (0..255)")
    if mean > MAX_MEAN_ERROR or p99 > MAX_P99_ERROR:
        raise SystemExit(f"[kart3d] {label}: detail + mask no longer rebuild the raw render")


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


def load_passes(name):
    """(raw, detail, mask) image lists for one loop, e.g. name='kart_classic' or 'hero_happy'."""
    def frames(which):
        paths = sorted(glob.glob(os.path.join(OUT, f"{name}_{which}_[0-9][0-9].png")))
        return [Image.open(p).convert("RGBA") for p in paths]
    raws, details, masks = frames("raw"), frames("detail"), frames("mask")
    if not raws:
        return None
    if not (len(raws) == len(details) == len(masks)):
        raise SystemExit(f"[kart3d] {name}: {len(raws)} raw, {len(details)} detail, {len(masks)} mask renders - "
                         "re-run build_kart.py for every pass")
    return raws, details, masks


def finished(name, fit):
    """Crops, borders and scales every frame of a loop alike. fit(w, h) -> (k, x, y) on the canvas."""
    passes = load_passes(name)
    if passes is None:
        return None
    raws, details, masks = passes
    box = union_bbox(raws)
    trip = [layers(r.crop(box), d.crop(box), m.crop(box)) for r, d, m in zip(raws, details, masks)]
    sbox = union_bbox([t[0] for t in trip])
    trip = [tuple(im.crop(sbox) for im in t) for t in trip]
    w, h = trip[0][0].size
    return trip, (w, h)


def place(im, k, size, xy, canvas_size):
    canvas = Image.new("RGBA", canvas_size, (0, 0, 0, 0))
    canvas.alpha_composite(im.resize(size, Image.LANCZOS), xy)
    return canvas


BODIES = ("tub", "scooter", "buggy", "pod", "luxe")


def kart_name(body):
    return "kart_classic" if body == "tub" else f"kart_{body}"


def kart_frames():
    """Every body's drive loop. ONE crop and ONE scale for all bodies (the renders share a camera
    frame), so the rider is the same size in every kart; each body gets its own pivot (tyre line)."""
    loops = {b: load_passes(kart_name(b)) for b in BODIES}
    loops = {b: v for b, v in loops.items() if v is not None}
    if not loops:
        raise SystemExit("no renders in Tools/kart3d/out - run build_kart.py in Blender first")
    box = union_bbox([r for raws, _, _ in loops.values() for r in raws])
    trips = {b: [layers(r.crop(box), d.crop(box), m.crop(box)) for r, d, m in zip(*v)] for b, v in loops.items()}
    sbox = union_bbox([t[0] for trip in trips.values() for t in trip])
    w, h = sbox[2] - sbox[0], sbox[3] - sbox[1]

    k = CONTENT_WIDTH / w
    max_h = CANVAS[1] - BOTTOM_PAD - 2
    if h * k > max_h:
        k = max_h / h
    size = (round(w * k), round(h * k))
    xy = ((CANVAS[0] - size[0]) // 2, CANVAS[1] - BOTTOM_PAD - size[1])

    os.makedirs(ANIM_DIR, exist_ok=True)
    os.makedirs(MASK_DIR, exist_ok=True)
    for body, trip in trips.items():
        name = kart_name(body)
        placed = [tuple(place(im.crop(sbox), k, size, xy, CANVAS) for im in t) for t in trip]
        # This body's lowest bordered row, over all its frames: its tyres sit a border above it.
        bottom = max(f.getbbox()[3] for f, _, _ in placed)
        pivot_y = (CANVAS[1] - bottom + BORDER_RAW * k) / CANVAS[1]
        for i, (f, d, m) in enumerate(placed):
            check(f, d, m, f"{name}_{i:02d}")
            path = os.path.join(ANIM_DIR, f"{name}_{i:02d}.png")
            d.save(path)
            m.save(os.path.join(MASK_DIR, f"{name}_{i:02d}_mask.png"))
            write_meta(path, pivot_y, PPU, STILL + ".meta")
            if i == 0 and body == "tub":
                d.save(STILL)
                m.save(os.path.join(MASK_DIR, "kart_classic_mask.png"))
                write_meta(STILL, pivot_y, PPU, STILL + ".meta")
        print(f"[kart3d] {name}: {len(placed)} frames, content {size} on {CANVAS}, ppu {PPU}, pivot y {pivot_y:.4f}")


HERO_CANVAS = (576, 528)   # the UI hero's artboard (screens place it with preserveAspect)
HERO_FIT = (560, 512)
HERO_DIR = os.path.join(SPRITES, "Kart", "Hero")
HERO_JSON = os.path.join(HERO_DIR, "hero_layout.json")
HERO_PX = (1152, 1056)       # build_kart.py
HERO_BOUNCE = 0.03           # build_kart.py, metres
MOODS = ("happy", "dizzy")


def _open(name):
    p = os.path.join(OUT, name + ".png")
    return Image.open(p).convert("RGBA") if os.path.exists(p) else None


def _plain(raw, detail, mask):
    """Like layers(), but no sticker border: the same padding, so everything stays aligned."""
    pad = BORDER_RAW * 2
    return pad_to(raw, pad), pad_to(detail, pad), pad_to(mask, pad)


def _times(im, m):
    """Premultiplied scale of a whole image (all channels) by a 0..1 coverage map."""
    return straight(premul(im) * m[..., None])


def hero_layers():
    """
    Layered heroes (menu = happy, game over = dizzy), bottom to top:
      the driver's sticker border    drawn at run time from the driver sprite (UI outline shader)
      hero_<body>_back               the kart alone, with its own baked sticker border
      hero_driver_<mood>_NN          the shared rider loop, no border
      hero_<body>_front              the kart where it hides the rider
    All layers share one crop and scale, so they stack pixel for pixel on the 576x528 artboard.
    """
    drivers = {mood: load_passes(f"hero_driver_{mood}") for mood in MOODS}
    if any(v is None for v in drivers.values()):
        print("[kart3d] no hero_driver renders, heroes skipped")
        return
    bodies = {b: tuple(_open(f"hero_{b}_body_{p}") for p in ("raw", "detail", "mask")) for b in BODIES}
    bodies = {b: v for b, v in bodies.items() if None not in v}
    box = union_bbox([r for raws, _, _ in drivers.values() for r in raws] + [v[0] for v in bodies.values()])

    backs = {b: layers(*(im.crop(box) for im in v)) for b, v in bodies.items()}
    plains = {b: _plain(*(im.crop(box) for im in v)) for b, v in bodies.items()}
    driver = {mood: [_plain(r.crop(box), d.crop(box), m.crop(box)) for r, d, m in zip(*v)] for mood, v in drivers.items()}
    grow = BORDER_RAW * 2   # room for the run-time driver border
    dboxes = [t[0].getbbox() for v in driver.values() for t in v]
    sbox = union_bbox([t[0] for t in backs.values()])
    sbox = (min(sbox[0], min(b[0] for b in dboxes) - grow), min(sbox[1], min(b[1] for b in dboxes) - grow),
            max(sbox[2], max(b[2] for b in dboxes) + grow), max(sbox[3], max(b[3] for b in dboxes) + grow))
    w, h = sbox[2] - sbox[0], sbox[3] - sbox[1]
    k = min(HERO_FIT[0] / w, HERO_FIT[1] / h)
    size = (round(w * k), round(h * k))
    xy = ((HERO_CANVAS[0] - size[0]) // 2, (HERO_CANVAS[1] - size[1]) // 2)
    put = lambda im: place(im.crop(sbox), k, size, xy, HERO_CANVAS)

    os.makedirs(HERO_DIR, exist_ok=True)
    os.makedirs(MASK_DIR, exist_ok=True)
    template = os.path.join(SPRITES, "Kart", "char_front_happy.png.meta")

    def save(name, trio, checked=True):
        f, d, m = trio
        if checked:
            check(f, d, m, name)
        path = os.path.join(HERO_DIR, name + ".png")
        d.save(path)
        m.save(os.path.join(MASK_DIR, name + "_mask.png"))
        write_meta(path, 0.5, 100, template)
        return f

    for mood, frames in driver.items():
        for i, t in enumerate(frames):
            save(f"hero_driver_{mood}_{i:02d}", tuple(put(im) for im in t))

    for body in bodies:
        back = save(f"hero_{body}_back", tuple(put(im) for im in backs[body]))
        # Where the kart hides the rider: rider coverage minus rider-with-kart-held-out coverage,
        # the most over the sampled frames of both moods.
        hide = None
        for mood in MOODS:
            for i in range(0, 24, 4):
                held = _open(f"hero_{body}_occl_{mood}_{i:02d}")
                if held is None:
                    continue
                alone = drivers[mood][0][i].crop(box)
                a = np.asarray(pad_to(alone, BORDER_RAW * 2).getchannel("A"), dtype=np.float64) / 255
                b = np.asarray(pad_to(held.crop(box), BORDER_RAW * 2).getchannel("A"), dtype=np.float64) / 255
                d = np.clip((a - b - 0.05) / 0.95, 0, 1)   # 0.05: sample noise between the two renders
                hide = d if hide is None else np.maximum(hide, d)
        if hide is None:
            raise SystemExit(f"[kart3d] {body}: no occlusion renders - run build_kart.py --hero-layers")
        # Hard cut, grown 2 px: the front layer's visible edge is the kart's own anti-aliased
        # silhouette; this cut only runs where the rider ends behind the kart, where the back layer
        # carries the same pixels underneath, so it never shows.
        cut = Image.fromarray(((hide > 0.2) * 255).astype(np.uint8), "L").filter(ImageFilter.MaxFilter(5))
        hide = np.asarray(cut, dtype=np.float64) / 255
        front = tuple(put(_times(im, hide)) for im in plains[body])
        # Not checked on its own: its pixels are a subset of the back layer's (checked above), and
        # a mostly-tinted subset averages a higher error without any pixel being worse.
        front_full = save(f"hero_{body}_front", front, checked=False)

        # Stacked layers vs a real render of the whole kart (happy frame 0, rider + kart together).
        full = _open(f"hero_{body}_full_raw")
        if full is not None:
            want = put(_plain(full.crop(box), full.crop(box), full.crop(box))[0])
            got = back.copy()
            got.alpha_composite(put(driver["happy"][0][0]))
            got.alpha_composite(front_full)
            wa, ga = premul(want) * 255, premul(got) * 255
            seen = wa[..., 3] > 8
            err = np.abs(wa - ga)[seen].max(axis=1)
            print(f"[kart3d] hero_{body}: stacked layers vs full render, mean {err.mean():.2f}, "
                  f"p99 {np.percentile(err, 99):.1f}")
            got.save(os.path.join(OUT, f"stack_{body}.png"))

    # Layout for the UI: where the old camera moves (hop, roll) pivot, and the driver border width.
    import json
    ext = json.load(open(os.path.join(HERE, "frames.json")))["hero"]
    aspect = HERO_PX[0] / HERO_PX[1]
    ortho = max(ext[1] - ext[0], (ext[3] - ext[2]) * aspect) * 1.22
    px_per_m = HERO_PX[0] / ortho * k
    centre = ((HERO_PX[0] / 2 - box[0] + BORDER_RAW * 2 - sbox[0]) * k + xy[0],
              (HERO_PX[1] / 2 - box[1] + BORDER_RAW * 2 - sbox[1]) * k + xy[1])
    ring = backs[next(iter(backs))]
    layout = {
        "canvas": HERO_CANVAS,
        "pivot": [round(centre[0] / HERO_CANVAS[0], 4), round(1 - centre[1] / HERO_CANVAS[1], 4)],
        "hopPx": round(HERO_BOUNCE * px_per_m, 2),
        "borderPx": round(_border_px(ring[0]) * k, 2),
    }
    json.dump(layout, open(HERO_JSON, "w"), indent=2)
    print("[kart3d] hero layout", layout)


def _border_px(bordered):
    """How far the white sticker border reaches past the art: widest row gap, in raw pixels."""
    a = np.asarray(bordered, dtype=np.float64)
    alpha = a[..., 3] > 8
    white = alpha & (a[..., :3].min(axis=2) > 245)
    rows = np.where(alpha.any(axis=1))[0]
    mid = rows[len(rows) // 2]
    xs = np.where(alpha[mid])[0]
    left = xs[0]
    run = 0
    while left + run < alpha.shape[1] and white[mid, left + run]:
        run += 1
    return run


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
    import sys
    if "--heroes-only" not in sys.argv:
        kart_frames()
    if "--drive-only" not in sys.argv:
        hero_layers()
    puff()
