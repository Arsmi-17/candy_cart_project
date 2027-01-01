"""
Draws the art the Party big screen needs (design-ref/big boards, Pocket Console Party):

  UI/party_crown.png       the winner's crown over 1st place on the podium (BigResults)
  UI/party_dash_seat.png   dashed outline of an open seat card, 284x388, radius 26, 5 px (BigLobby)
  UI/party_dash_tall.png   the same for the taller garage card, 284x440 (BigGarage)
  UI/party_dash_code.png   dashed outline of the join-code slot, 132x132, radius 18, 4 px (BigLobby)
  UI/party_dots.png        the boards' backdrop tile: cream with a white dot every 20 px

The dashed outlines are white so the UI tints them. Both are drawn at twice their size on screen.
The crown is transcribed from the board's SVG (viewBox 0 0 100 86), also at 2x (78 px on screen).

    python Tools/make_party_sprites.py

Requires Pillow. UIKitBuilder sets the import settings.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from make_kit_sprites import Painter  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "Sprites", "UI")
WHITE = "#FFFFFF"
INK = "#2C2641"


def crown():
    # 78 px on screen for 100 units; drawn at 2x.
    p = Painter(0, 0, 100, 86, 156 / 100, 4)
    body = [(14, 34), (34, 48), (50, 18), (66, 48), (86, 34), (78, 76), (22, 76)]
    p.poly([(x + 3, y + 6) for x, y in body], fill=INK, alpha=0.25)
    p.poly(body, fill=WHITE, stroke=WHITE, width=14)
    p.poly(body, fill="#FFD43B", stroke=INK, width=4)
    p.poly([(25, 66), (75, 66), (75, 74), (25, 74)], fill="#F5A623")
    p.poly([(22, 40), (32, 47)], stroke="#FFF3A0", width=4, closed=False)
    p.circle(50, 16, 7, fill="#FF4D8D", stroke=INK, width=3.5)
    p.circle(14, 32, 6, fill="#43D9AD", stroke=INK, width=3.5)
    p.circle(86, 32, 6, fill="#2EC5FF", stroke=INK, width=3.5)
    p.circle(50, 58, 6, fill="#FF4D8D", stroke=INK, width=3)
    p.circle(48, 56, 1.8, fill=WHITE)
    return p.finish(shadow=None)


def dashed(w, h, r, width, scale=2):
    """A CSS 'border: dashed' inside a w x h box: dashes about 2x the width, gaps about 1x."""
    p = Painter(0, 0, w, h, scale, 4)
    # The stroke's centre line, inset by half the width.
    x0, y0, x1, y1 = width / 2, width / 2, w - width / 2, h - width / 2
    rc = r - width / 2
    path = []
    # Clockwise from the middle of the top edge, so the pattern is symmetric left and right.
    path.append(((x0 + x1) / 2, y0))
    for cx, cy, a0 in ((x1 - rc, y0 + rc, -90), (x1 - rc, y1 - rc, 0), (x0 + rc, y1 - rc, 90), (x0 + rc, y0 + rc, 180)):
        for i in range(33):
            a = math.radians(a0 + 90 * i / 32)
            path.append((cx + rc * math.cos(a), cy + rc * math.sin(a)))
    path.append(((x0 + x1) / 2, y0))
    lengths = [0.0]
    for a, b in zip(path, path[1:]):
        lengths.append(lengths[-1] + math.dist(a, b))
    total = lengths[-1]
    period = width * 3
    count = max(1, round(total / period))
    period = total / count
    dash = period * 2 / 3 - width  # the round caps add half a width at each end

    def at(s):
        for i in range(1, len(lengths)):
            if lengths[i] >= s:
                t = (s - lengths[i - 1]) / max(1e-6, lengths[i] - lengths[i - 1])
                (ax, ay), (bx, by) = path[i - 1], path[i]
                return ax + (bx - ax) * t, ay + (by - ay) * t
        return path[-1]

    for k in range(count):
        # Centre each dash on its period so the top middle is the middle of a dash.
        start = k * period - dash / 2
        pts = [at((start + dash * j / 12) % total) for j in range(13)]
        p.poly(pts, stroke=WHITE, width=width, closed=False)
    return p.finish(shadow=None)


def dots(scale=2):
    """CSS: background #FFF1C9, radial-gradient(#FFFFFF 2px, transparent 2.6px) 20px tiles."""
    p = Painter(0, 0, 20, 20, scale, 8)
    p.rrect(0, 0, 20, 20, 0, fill="#FFF1C9")
    p.circle(10, 10, 2.3, fill=WHITE)
    return p.finish(shadow=None)


if __name__ == "__main__":
    for name, draw in (("party_crown", crown),
                       ("party_dash_seat", lambda: dashed(284, 388, 26, 5)),
                       ("party_dash_tall", lambda: dashed(284, 440, 26, 5)),
                       ("party_dash_code", lambda: dashed(132, 132, 18, 4)),
                       ("party_dots", dots)):
        path = os.path.join(OUT, name + ".png")
        draw().save(path)
        print("[party-sprites] wrote", path)
