"""
Draws the trail particles the kart's exhaust throws (M2 shop: TRAILS tab):

  World/fx_trail_sprinkle.png   a sprinkle
  World/fx_trail_bubble.png     a bubblegum bubble
  World/fx_trail_star.png       a sugar star
  World/fx_trail_heart.png      a candy heart

All are drawn white with a lilac shade, like fx_puff.png, because the particle system tints
them with the trail's two colours (ShopCatalog primary / secondary). No outline: they are
small, fast and behind the kart.

    python Tools/make_trail_sprites.py

Requires Pillow. Run from the project root; ShopBuilder sets the import settings.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_kit_sprites import Painter  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites", "World")
PX = 1.28          # 100 design units -> 128 px
SS = 4
LIT = "#FFFFFF"
SHADE = "#E4DCFF"  # fx_puff's shade


def rotated(pts, deg, cx=50, cy=50):
    a = math.radians(deg)
    return [(cx + (x - cx) * math.cos(a) - (y - cy) * math.sin(a),
             cy + (x - cx) * math.sin(a) + (y - cy) * math.cos(a)) for x, y in pts]


def shaded(p, pts, dx=-4, dy=-4):
    """The shape in shade, with the lit shape nudged up-left over it: the puff's two-tone look."""
    p.poly(pts, fill=SHADE)
    lit = [(x + dx, y + dy) for x, y in pts]
    lay = p.layer()
    from PIL import ImageChops, ImageDraw
    d = ImageDraw.Draw(lay)
    d.polygon([p.p(x, y) for x, y in lit], fill=(255, 255, 255, 255))
    clip = p.layer()
    ImageDraw.Draw(clip).polygon([p.p(x, y) for x, y in pts], fill=(255, 255, 255, 255))
    a = ImageChops.multiply(lay.getchannel("A"), clip.getchannel("A"))
    lay.putalpha(a)
    p.img.alpha_composite(lay)


def sprinkle():
    p = Painter(0, 0, 100, 100, PX, SS)
    shaded(p, rotated(Painter.rrect_pts(14, 36, 72, 28, 14), -30), dx=-3, dy=-3)
    return p.finish(shadow=None)


def bubble():
    p = Painter(0, 0, 100, 100, PX, SS)
    p.circle(50, 50, 40, fill=LIT, alpha=0.30)
    p.circle(50, 50, 40, stroke=LIT, width=7)
    p.ellipse(36, 34, 10, 6, fill=LIT)
    return p.finish(shadow=None)


def star():
    p = Painter(0, 0, 100, 100, PX, SS)
    pts = []
    for i in range(10):
        r = 44 if i % 2 == 0 else 20
        a = math.radians(-90 + 36 * i)
        pts.append((50 + r * math.cos(a), 53 + r * math.sin(a)))
    shaded(p, pts)
    return p.finish(shadow=None)


def heart():
    p = Painter(0, 0, 100, 100, PX, SS)
    pts = []
    for i in range(96):
        t = 2 * math.pi * i / 96
        x = 16 * math.sin(t) ** 3
        y = 13 * math.cos(t) - 5 * math.cos(2 * t) - 2 * math.cos(3 * t) - math.cos(4 * t)
        pts.append((50 + x * 2.6, 48 - y * 2.6))
    shaded(p, pts)
    return p.finish(shadow=None)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, draw in (("sprinkle", sprinkle), ("bubble", bubble), ("star", star), ("heart", heart)):
        path = os.path.join(OUT, f"fx_trail_{name}.png")
        draw().save(path)
        print("[trails] wrote", path)
