"""
Draws the shop's extra icons in the same style as Art/Sprites/Icons (64 px, white, tinted in UI):

  Icons/icon_lock.png    padlock: an item locked by level or by the calendar
  Icons/icon_check.png   tick: an owned item
  Icons/icon_boost.png   up arrow: a power-up upgrade

    python Tools/make_shop_icons.py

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


def lock():
    p = canvas()
    # Shackle: a thick arch, open at the bottom where the body covers it.
    arch = Painter.quad((20, 32), (20, 6), (32, 6), 20) + Painter.quad((32, 6), (44, 6), (44, 32), 20)[1:]
    p.poly(arch, stroke=WHITE, width=7, closed=False)
    p.rrect(11, 28, 42, 30, 8, fill=WHITE)
    return p.finish(shadow=None)


def check():
    p = canvas()
    p.poly([(12, 34), (26, 48), (52, 17)], stroke=WHITE, width=10, closed=False)
    return p.finish(shadow=None)


def boost():
    p = canvas()
    p.poly([(32, 6), (56, 32), (42, 32), (42, 58), (22, 58), (22, 32), (8, 32)], fill=WHITE)
    return p.finish(shadow=None)


if __name__ == "__main__":
    for name, draw in (("lock", lock), ("check", check), ("boost", boost)):
        path = os.path.join(OUT, f"icon_{name}.png")
        draw().save(path)
        print("[shop-icons] wrote", path)
