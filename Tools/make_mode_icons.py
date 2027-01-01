"""
Draws the Modes screen's extra icons in the style of Art/Sprites/Icons (64 px, white, tinted in UI):

  Icons/icon_clock.png   stopwatch: Time Attack
  Icons/icon_zen.png     leaf: Zen

Classic uses icon_play and the Daily Challenge icon_daily.

    python Tools/make_mode_icons.py

Requires Pillow. UIKitBuilder sets the import settings.
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_kit_sprites import Painter  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites", "Icons")
WHITE = "#FFFFFF"


def canvas():
    return Painter(0, 0, 64, 64, 1.0, 8)


def clock():
    p = canvas()
    p.rrect(26, 2, 12, 8, 3, fill=WHITE)                       # crown button
    p.circle(32, 36, 21, stroke=WHITE, width=8)                # body ring
    p.poly([(32, 36), (32, 22)], stroke=WHITE, width=6, closed=False)   # minute hand
    p.poly([(32, 36), (42, 42)], stroke=WHITE, width=6, closed=False)   # hour hand
    p.circle(32, 36, 4, fill=WHITE)
    return p.finish(shadow=None)


def zen():
    p = canvas()
    # A leaf: two arcs meeting at the tips, tilted, with a stem and a midrib cut out.
    tip, base = (54, 8), (12, 54)
    left = Painter.quad(base, (4, 10), tip, 28)
    right = Painter.quad(tip, (60, 50), base, 28)
    p.poly(left + right[1:], stroke=WHITE, width=7)
    p.poly([(14, 52), (44, 19)], stroke=WHITE, width=5, closed=False)   # midrib
    p.poly([(14, 52), (6, 60)], stroke=WHITE, width=6, closed=False)
    return p.finish(shadow=None)


if __name__ == "__main__":
    for name, draw in (("clock", clock), ("zen", zen)):
        path = os.path.join(OUT, f"icon_{name}.png")
        draw().save(path)
        print("[mode-icons] wrote", path)
