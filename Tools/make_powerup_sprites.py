"""
Draws the road pickups and their HUD icons (M1 power-ups, Docs/PRODUCTION_PLAN.md section 3.3):

  Pickups/powerup_shield.png   Sprinkle Shield  - pink badge, sprinkled shield
  Pickups/powerup_taffy.png    Taffy Time       - mint badge, wrapped taffy (the road goes slow)
  Pickups/powerup_magnet.png   Coin Magnet      - aqua badge, horseshoe magnet
  Pickups/powerup_double.png   Double Coins     - sunshine badge, "x2"
  Pickups/powerup_specs.png    Truth Specs      - lilac badge, round glasses (the ink stops lying)
  Pickups/gumdrop_tint.png     gumdrop body, white: tinted per candy colour in game
  Pickups/gumdrop_top.png      sugar, gloss and rim on top of it: never tinted
  Pickups/fx_shield_bubble.png bubble round the kart while the shield is up
  Pickups/fx_pickup_shadow.png soft contact shadow under a floating pickup

Same Sticker Pop look as the kit: white die-cut rim, ink outline, hard offset shadow. Every
pixel is drawn here. The badges double as the HUD's power-up icons, so a pickup and its timer
read as the same thing.

    python Tools/make_powerup_sprites.py

Requires Pillow. Run from the project root; RoadItemBuilder sets the import settings.
"""
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_kit_sprites import Painter, hex_rgba, INK, WHITE, FONT  # noqa: E402

OUT = "Assets/_Game/Art/Sprites/Pickups"
PX = 2.56            # 100 design units -> 256 px
SS = 4

PINK, BUBBLEGUM, AQUA, SUNSHINE, MINT, LILAC, VIOLET = (
    "#FF4D8D", "#FF8FBE", "#2EC5FF", "#FFC53D", "#43D9AD", "#A592FF", "#7B61FF")
CX, CY = 50, 48


def badge(face):
    """Round sticker: ink outline, white rim, coloured face, gloss. Returns the painter."""
    p = Painter(0, 0, 100, 100, PX, SS)
    p.circle(CX, CY, 45, fill=INK)
    p.circle(CX, CY, 42.5, fill=WHITE)
    p.circle(CX, CY, 36, fill=face)
    p.ellipse(CX - 13, CY - 19, 15, 8, fill=WHITE, alpha=0.35)
    return p


def line(p, a, b, colour, width):
    p.poly([a, b], stroke=colour, width=width, closed=False)


def shield():
    p = badge(PINK)
    body = (Painter.quad((32, 30), (50, 20), (68, 30))
            + Painter.quad((68, 30), (70, 56), (50, 72))
            + Painter.quad((50, 72), (30, 56), (32, 30)))
    p.poly(body, fill=WHITE, stroke=INK, width=3)
    for (x, y, a, c) in ((43, 37, 30, AQUA), (56, 35, -25, SUNSHINE), (48, 49, 70, MINT),
                         (58, 49, 10, VIOLET), (44, 56, -40, SUNSHINE), (51, 62, 20, AQUA)):
        dx, dy = 3.4 * math.cos(math.radians(a)), 3.4 * math.sin(math.radians(a))
        line(p, (x - dx, y - dy), (x + dx, y + dy), c, 3.2)
    return p.finish()


def taffy():
    p = badge(MINT)
    for s in (-1, 1):
        end = [(CX + s * 12, CY), (CX + s * 27, CY - 12), (CX + s * 23, CY), (CX + s * 27, CY + 12)]
        p.poly(end, fill=WHITE, stroke=INK, width=3)
    p.ellipse(CX, CY, 15, 11, fill=WHITE, stroke=INK, width=3)
    for i in (-1, 0, 1):
        line(p, (CX + i * 7 - 3, CY + 6 - abs(i) * 1.5), (CX + i * 7 + 3, CY - 6 + abs(i) * 1.5), PINK, 3.6)
    p.ellipse(CX, CY, 15, 11, stroke=INK, width=3)
    return p.finish()


def magnet():
    p = badge(AQUA)
    # A filled horseshoe (a thick stroke leaves ragged joints at this size).
    outer = [(50 + 20 * math.cos(math.radians(a)), 50 + 20 * math.sin(math.radians(a))) for a in range(180, -1, -6)]
    inner = [(50 + 6 * math.cos(math.radians(a)), 50 + 6 * math.sin(math.radians(a))) for a in range(0, 181, 6)]
    u = [(30, 31)] + outer + [(70, 31), (56, 31)] + inner + [(44, 31)]
    p.poly(u, fill=PINK, stroke=INK, width=3)
    for x in (37, 63):
        p.rrect(x - 8.5, 24, 17, 10, 2.5, fill=WHITE, stroke=INK, width=3)
    for (a, b) in (((22, 30), (27, 33)), ((78, 30), (73, 33)), ((20, 40), (26, 40))):
        line(p, a, b, WHITE, 2.4)
    return p.finish()


def double():
    p = badge(SUNSHINE)
    img = p.img
    d = ImageDraw.Draw(img)
    k = p.k
    font = ImageFont.truetype(FONT, int(40 * k))
    text = "x2"
    box = d.textbbox((0, 0), text, font=font, stroke_width=int(4 * k))
    w, h = box[2] - box[0], box[3] - box[1]
    d.text((CX * k - w / 2 - box[0], CY * k - h / 2 - box[1]), text, font=font,
           fill=hex_rgba(WHITE), stroke_width=int(4 * k), stroke_fill=hex_rgba(INK))
    return p.finish()


def specs():
    p = badge(LILAC)
    line(p, (44, 46), (56, 46), INK, 3)
    line(p, (27, 44), (21, 40), INK, 3)
    line(p, (73, 44), (79, 40), INK, 3)
    for x in (36, 64):
        p.circle(x, 49, 10, fill="#E8FBFF", stroke=INK, width=3.4)
        p.ellipse(x - 3, 45, 4, 2.4, fill=WHITE, alpha=0.9)
    # a sparkle: the truth comes out
    star = []
    for i in range(8):
        r = 7 if i % 2 == 0 else 2.2
        a = math.radians(-90 + 45 * i)
        star.append((70 + r * math.cos(a), 27 + r * math.sin(a)))
    p.poly(star, fill=WHITE, stroke=INK, width=1.6)
    return p.finish()


def gumdrop_outline():
    return (Painter.quad((20, 80), (16, 26), (50, 22))
            + Painter.quad((50, 22), (84, 26), (80, 80))
            + Painter.quad((80, 80), (50, 90), (20, 80)))


def gumdrop_tint():
    p = Painter(0, 0, 100, 100, PX, SS)
    p.poly(gumdrop_outline(), fill=WHITE)
    return p.finish(shadow=None)


def gumdrop_top():
    """Ink outline + sugar + gloss, transparent body, on the same canvas as the tint layer."""
    p = Painter(0, 0, 100, 100, PX, SS)
    p.poly(gumdrop_outline(), stroke=INK, width=3.4)
    p.ellipse(36, 38, 9, 6, fill=WHITE, alpha=0.65)
    import random
    rnd = random.Random(7)
    for _ in range(26):
        x, y = rnd.uniform(26, 74), rnd.uniform(32, 78)
        if (x - 50) ** 2 / 30 ** 2 + (y - 55) ** 2 / 28 ** 2 > 1:
            continue
        p.circle(x, y, rnd.uniform(1.0, 1.8), fill=WHITE, alpha=0.85)
    return p.finish(shadow=None)


def shield_bubble():
    p = Painter(0, 0, 100, 100, PX, SS)
    p.circle(50, 50, 47, fill="#BDEBFF", alpha=0.22)
    p.circle(50, 50, 46, stroke=WHITE, width=2.6, alpha=0.9)
    arc = [(50 + 40 * math.cos(math.radians(a)), 50 + 40 * math.sin(math.radians(a))) for a in range(200, 255, 3)]
    p.poly(arc, stroke=WHITE, width=4, closed=False, alpha=0.9)
    return p.finish(shadow=None)


def pickup_shadow():
    p = Painter(0, 0, 100, 40, PX, SS)
    for i, a in enumerate((0.10, 0.12, 0.16)):
        p.ellipse(50, 20, 42 - i * 9, 14 - i * 3, fill=INK, alpha=a)
    return p.finish(shadow=None)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, fn in (("powerup_shield", shield), ("powerup_taffy", taffy), ("powerup_magnet", magnet),
                     ("powerup_double", double), ("powerup_specs", specs), ("gumdrop_tint", gumdrop_tint),
                     ("gumdrop_top", gumdrop_top), ("fx_shield_bubble", shield_bubble),
                     ("fx_pickup_shadow", pickup_shadow)):
        fn().save(f"{OUT}/{name}.png")
        print(name)
