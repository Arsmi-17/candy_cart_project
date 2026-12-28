"""
Generates the art the UI kit needs that the first sprite pass did not have:

  Kart/char_front_happy.png   kart + kid facing the camera (menu hero, shop preview)
  Kart/char_front_dizzy.png   same, X eyes and wobbly mouth (game over)
  UI/logo_<n>_<letter>.png    one sticker letter per file, so the logo can bob letter by letter
  UI/ui_candy_stripe.png      tileable 45 degree pink / bubblegum stripe (progress fills)
  UI/ui_candy_stripe_blue.png aqua / ice variant (loading bar)
  UI/ui_ring_38.png           9-slice ring for the "selected" state outline
  World/dash_pattern.png      tiled dash: white half, clear half (kerb candy stripes, lane dashes)

Geometry and colours are transcribed from the design spec (components.json -> worldArt.character,
design-tokens.json -> stickerStyle) and the numbers in the mockup sources. No image is copied: every
pixel is drawn here.

    python Tools/make_kit_sprites.py

Requires Pillow. Run from the project root. New sprites get their .meta from Unity on import;
UIKitBuilder fixes their import settings.
"""
import math
import os
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = "Assets/_Game/Art/Sprites"
FONT = "Assets/_Game/Art/Fonts/LilitaOne-Regular.ttf"

INK = "#1E1A2E"
WHITE = "#FFFFFF"


def hex_rgba(h, a=1.0):
    h = h.lstrip("#")
    return (int(h[0:2], 16), int(h[2:4], 16), int(h[4:6], 16), int(round(a * 255)))


# --------------------------------------------------------------------------------------------
# A tiny vector painter: shapes in design units, rendered supersampled, then downsized.
# Strokes are centred on the outline and drawn after the fill, which is what SVG does.
# --------------------------------------------------------------------------------------------
class Painter:
    def __init__(self, x0, y0, x1, y1, px_per_unit, ss=4):
        self.x0, self.y0 = x0, y0
        self.k = px_per_unit * ss
        self.ss = ss
        self.size = (int((x1 - x0) * self.k), int((y1 - y0) * self.k))
        self.img = Image.new("RGBA", self.size, (0, 0, 0, 0))
        self.transform = None  # (angle_deg) applied about origin

    def p(self, x, y):
        if self.transform:
            a = math.radians(self.transform)
            x, y = x * math.cos(a) - y * math.sin(a), x * math.sin(a) + y * math.cos(a)
        return ((x - self.x0) * self.k, (y - self.y0) * self.k)

    def layer(self):
        return Image.new("RGBA", self.size, (0, 0, 0, 0))

    def _blend(self, lay, alpha=1.0):
        if alpha < 1.0:
            r, g, b, a = lay.split()
            a = a.point(lambda v: int(v * alpha))
            lay = Image.merge("RGBA", (r, g, b, a))
        self.img.alpha_composite(lay)

    def poly(self, pts, fill=None, stroke=None, width=0, alpha=1.0, closed=True):
        lay = self.layer()
        d = ImageDraw.Draw(lay)
        q = [self.p(x, y) for x, y in pts]
        if fill and closed:
            d.polygon(q, fill=hex_rgba(fill))
        if stroke and width > 0:
            w = max(1, int(round(width * self.k)))
            line = q + [q[0]] if closed else q
            d.line(line, fill=hex_rgba(stroke), width=w, joint="curve")
            # round caps / joins
            r = w / 2
            for (x, y) in (q if closed else [q[0], q[-1]]):
                d.ellipse([x - r, y - r, x + r, y + r], fill=hex_rgba(stroke))
        self._blend(lay, alpha)

    # --- primitives as point lists -----------------------------------------------------------
    @staticmethod
    def ellipse_pts(cx, cy, rx, ry, n=96):
        return [(cx + rx * math.cos(2 * math.pi * i / n), cy + ry * math.sin(2 * math.pi * i / n)) for i in range(n)]

    @staticmethod
    def rrect_pts(x, y, w, h, r, n=16):
        r = min(r, w / 2, h / 2)
        pts = []
        for cx, cy, a0 in ((x + w - r, y + r, -90), (x + w - r, y + h - r, 0), (x + r, y + h - r, 90), (x + r, y + r, 180)):
            for i in range(n + 1):
                a = math.radians(a0 + 90 * i / n)
                pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        return pts

    @staticmethod
    def quad(p0, c, p1, n=24):
        return [((1 - t) ** 2 * p0[0] + 2 * (1 - t) * t * c[0] + t * t * p1[0],
                 (1 - t) ** 2 * p0[1] + 2 * (1 - t) * t * c[1] + t * t * p1[1])
                for t in (i / n for i in range(n + 1))]

    def circle(self, cx, cy, r, **kw):
        self.poly(self.ellipse_pts(cx, cy, r, r), **kw)

    def ellipse(self, cx, cy, rx, ry, **kw):
        self.poly(self.ellipse_pts(cx, cy, rx, ry), **kw)

    def rrect(self, x, y, w, h, r, **kw):
        self.poly(self.rrect_pts(x, y, w, h, r), **kw)

    def finish(self, shadow=(3, 5, 0.3)):
        """Adds the Sticker Pop hard drop shadow and downsamples."""
        out = self.img
        if shadow:
            dx, dy, a = shadow
            alpha = out.split()[3].point(lambda v: int(v * a))
            sh = Image.new("RGBA", out.size, hex_rgba(INK))
            sh.putalpha(alpha)
            base = Image.new("RGBA", out.size, (0, 0, 0, 0))
            base.alpha_composite(sh, (int(dx * self.k / 1), int(dy * self.k / 1)))
            base.alpha_composite(out)
            out = base
        w, h = out.size
        return out.resize((w // self.ss, h // self.ss), Image.LANCZOS)


# --------------------------------------------------------------------------------------------
# Front-facing kid in the kart. Units are the mockup's (kart body 96 wide).
# --------------------------------------------------------------------------------------------
def draw_character(dizzy):
    P = Painter(-70, -74, 74, 58, px_per_unit=4)
    sw = dict(stroke=WHITE, width=5)

    # torso, head, helmet - one white-stroked group, drawn in order
    P.rrect(-18, -18, 36, 32, 13, fill="#2EC5FF", **sw)
    P.circle(0, -36, 22, fill="#FFD9B8", **sw)
    helmet = [(-24 * math.cos(math.radians(a)), -36 - 24 * math.sin(math.radians(a))) for a in range(0, 181, 4)]
    helmet += P.quad((24, -36), (0, -48), (-24, -36))[1:]
    P.poly(helmet, fill="#43D9AD", **sw)
    P.poly(P.quad((-14, -50), (0, -60), (14, -50)), stroke=WHITE, width=4, closed=False)
    P.circle(0, -62, 6, fill="#FFD43B", stroke=WHITE, width=3)

    # goggles pushed up on the helmet
    P.circle(-10, -50, 6.5, fill="#BDEBFF", stroke=INK, width=2.5)
    P.circle(10, -50, 6.5, fill="#BDEBFF", stroke=INK, width=2.5)
    P.circle(-12, -52, 2, fill=WHITE)
    P.circle(8, -52, 2, fill=WHITE)

    # cheeks
    P.circle(-16, -24, 4.5, fill="#FF8FB0", alpha=0.85)
    P.circle(16, -24, 4.5, fill="#FF8FB0", alpha=0.85)

    if not dizzy:
        P.ellipse(-8, -32, 4, 5.5, fill=INK)
        P.ellipse(8, -32, 4, 5.5, fill=INK)
        P.circle(-6.6, -34, 1.7, fill=WHITE)
        P.circle(9.4, -34, 1.7, fill=WHITE)
        mouth = P.quad((-7, -23), (0, -12), (7, -23))
        P.poly(mouth, fill="#C2005F", stroke=INK, width=2)
    else:
        for a, b in (((-12, -36), (-4, -28)), ((-4, -36), (-12, -28)), ((4, -36), (12, -28)), ((12, -36), (4, -28))):
            P.poly([a, b], stroke=INK, width=3, closed=False)
        wobble = P.quad((-7, -21), (-3.5, -26), (0, -21)) + P.quad((0, -21), (3.5, -16), (7, -21))[1:]
        P.poly(wobble, stroke=INK, width=2.6, closed=False)

    # kart: wheels then body, white-stroked
    P.rrect(-62, 14, 20, 34, 8, fill=INK, **sw)
    P.rrect(42, 14, 20, 34, 8, fill=INK, **sw)
    P.rrect(-48, 2, 96, 40, 17, fill="#FF4D8D", **sw)
    P.rrect(-36, 10, 72, 7, 3.5, fill=WHITE, alpha=0.85)
    P.ellipse(-30, 28, 9, 6.5, fill="#FFF3A0", stroke=INK, width=2.5)
    P.ellipse(30, 28, 9, 6.5, fill="#FFF3A0", stroke=INK, width=2.5)
    P.rrect(-13, 30, 26, 8, 4, fill=WHITE, stroke=INK, width=2.5)
    P.circle(-52, 31, 4, fill="#2EC5FF")
    P.circle(52, 31, 4, fill="#2EC5FF")

    # steering wheel and hands
    P.ellipse(0, 2, 24, 8, stroke=INK, width=4)
    P.circle(-22, 3, 6, fill="#FFD9B8", stroke=INK, width=2)
    P.circle(22, 3, 6, fill="#FFD9B8", stroke=INK, width=2)

    return P.finish()


# --------------------------------------------------------------------------------------------
# Logo letters: Lilita One, flat candy fill, 14px white die-cut stroke, hard shadow.
# --------------------------------------------------------------------------------------------
LOGO = [("C", "#FF4D8D"), ("A", "#FFC53D"), ("N", "#2EC5FF"), ("D", "#43D9AD"), ("Y", "#A592FF"),
        ("K", "#FF8A3D"), ("A", "#FF4D8D"), ("R", "#7B61FF"), ("T", "#2EC5FF"), ("S", "#FFC53D")]


def draw_letter(ch, colour, size=92, stroke=14, ss=4):
    font = ImageFont.truetype(FONT, size * ss)
    pad = (stroke + 8) * ss
    l, t, r, b = font.getbbox(ch, stroke_width=stroke // 2 * ss)
    w, h = r - l + pad * 2, b - t + pad * 2
    img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    org = (pad - l, pad - t)
    d.text(org, ch, font=font, fill=hex_rgba(colour), stroke_width=stroke // 2 * ss, stroke_fill=hex_rgba(WHITE))
    # hard shadow 3,5 @ 30% ink
    a = img.split()[3].point(lambda v: int(v * 0.3))
    sh = Image.new("RGBA", img.size, hex_rgba(INK)); sh.putalpha(a)
    out = Image.new("RGBA", img.size, (0, 0, 0, 0))
    out.alpha_composite(sh, (3 * ss, 5 * ss))
    out.alpha_composite(img)
    bbox = out.getbbox()
    out = out.crop(bbox)
    return out.resize((max(1, out.width // ss), max(1, out.height // ss)), Image.LANCZOS)


# --------------------------------------------------------------------------------------------
# Fills and rings
# --------------------------------------------------------------------------------------------
def stripe_tile(c0, c1, perp_px=12, ss=8):
    # 45 degree stripes tile when the tile side is a whole multiple of the period along x+y.
    period = round(2 * perp_px * math.sqrt(2))  # 34 for 12px stripes
    n = period
    big = Image.new("RGBA", (n * ss, n * ss))
    px = big.load()
    a, b = hex_rgba(c0), hex_rgba(c1)
    for y in range(n * ss):
        for x in range(n * ss):
            v = ((x + y) / ss) % period
            px[x, y] = a if v < period / 2 else b
    return big.resize((n, n), Image.LANCZOS)


def ring(radius=38, thickness=4, pad=2, ss=8):
    size = 2 * radius + 8
    big = Image.new("L", (size * ss, size * ss), 0)
    d = ImageDraw.Draw(big)
    r = radius - pad
    d.rounded_rectangle([pad * ss, pad * ss, (size - pad) * ss - 1, (size - pad) * ss - 1], radius=r * ss, fill=255)
    i = pad + thickness
    d.rounded_rectangle([i * ss, i * ss, (size - i) * ss - 1, (size - i) * ss - 1], radius=max(1, r - thickness) * ss, fill=0)
    m = big.resize((size, size), Image.LANCZOS)
    img = Image.new("RGBA", (size, size), (255, 255, 255, 255))
    img.putalpha(m)
    return img


def retry_icon(size=64, ss=8):
    """Clockwise circular arrow, white, same stroke weight as icon_close. The arc leaves a gap at
    the upper right; the arrowhead sits on the 12 o'clock end, pointing along the arc into the gap."""
    import math
    S = size * ss
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    cx, cy, r, w = 32 * ss, 34 * ss, 18 * ss, 8 * ss
    start, end = -40, 262          # PIL degrees: 0 = 3 o'clock, clockwise
    d.arc([cx - r - w / 2, cy - r - w / 2, cx + r + w / 2, cy + r + w / 2], start, end, fill=255, width=w)
    a = math.radians(start)        # round cap on the tail end
    tx, ty = cx + r * math.cos(a), cy + r * math.sin(a)
    d.ellipse([tx - w / 2, ty - w / 2, tx + w / 2, ty + w / 2], fill=255)
    # Arrowhead at the arc end, tangent direction = clockwise.
    b = math.radians(end)
    hx, hy = cx + r * math.cos(b), cy + r * math.sin(b)
    ux, uy = -math.sin(b), math.cos(b)           # tangent (clockwise in screen space)
    nx, ny = math.cos(b), math.sin(b)            # outward normal
    L, H = 14 * ss, 13 * ss
    tip = (hx + ux * L, hy + uy * L)
    back = (hx - ux * 2 * ss, hy - uy * 2 * ss)
    p1 = (back[0] + nx * H, back[1] + ny * H)
    p2 = (back[0] - nx * H, back[1] - ny * H)
    d.polygon([tip, p1, p2], fill=255)
    # Round every corner the way the other icons are: blur, then re-threshold.
    im = im.filter(ImageFilter.GaussianBlur(1.0 * ss)).point(lambda v: 255 if v >= 128 else 0)
    mask = im.resize((size, size), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    out.putalpha(mask)
    return out


def fullscreen_icon(size=64, ss=8):
    """Four corner brackets (the universal 'expand' glyph), white, same stroke weight as
    icon_retry and icon_close, with the same rounded corners."""
    S = size * ss
    im = Image.new("L", (S, S), 0)
    d = ImageDraw.Draw(im)
    w = 7 * ss                       # stroke
    lo, hi = 12 * ss, 52 * ss        # outer extent of the brackets
    arm = 18 * ss                    # length of each bracket arm
    for cx, sx in ((lo, 1), (hi, -1)):
        for cy, sy in ((lo, 1), (hi, -1)):
            # horizontal arm and vertical arm, each starting flush with the corner
            x0, x1 = sorted((cx, cx + sx * arm))
            y0, y1 = sorted((cy, cy + sy * w))
            d.rectangle([x0, y0, x1, y1], fill=255)
            x0, x1 = sorted((cx, cx + sx * w))
            y0, y1 = sorted((cy, cy + sy * arm))
            d.rectangle([x0, y0, x1, y1], fill=255)
    im = im.filter(ImageFilter.GaussianBlur(0.7 * ss)).point(lambda v: 255 if v >= 128 else 0)
    mask = im.resize((size, size), Image.LANCZOS)
    out = Image.new("RGBA", (size, size), (255, 255, 255, 0))
    out.putalpha(mask)
    return out


if __name__ == "__main__":
    # char_front_happy / char_front_dizzy now come from the 3D kart (Tools/kart3d); the flat
    # draw_character() version is kept for reference only.

    for i, (ch, col) in enumerate(LOGO):
        draw_letter(ch, col).save(f"{ROOT}/UI/logo_{i:02d}_{ch}.png")
    print("logo letters x", len(LOGO))

    stripe_tile("#FF4D8D", "#FF8FBE").save(f"{ROOT}/UI/ui_candy_stripe.png")
    stripe_tile("#2EC5FF", "#BDEBFF").save(f"{ROOT}/UI/ui_candy_stripe_blue.png")
    ring().save(f"{ROOT}/UI/ui_ring_38.png")
    print("stripes + ring")

    # 8 x 64 px at 64 px/unit = one dash + one gap per world unit. Soft 2px ends so the dash edge
    # filters cleanly at an angle.
    dash = Image.new("RGBA", (8, 64), (255, 255, 255, 0))
    for y in range(64):
        a = 255 if 2 <= y < 30 else (128 if y in (1, 30) else 0)
        for x in range(8):
            dash.putpixel((x, y), (255, 255, 255, a))
    dash.save(f"{ROOT}/World/dash_pattern.png")
    print("dash pattern")

    retry_icon().save(f"{ROOT}/Icons/icon_retry.png")
    print("icon_retry")

    fullscreen_icon().save(f"{ROOT}/Icons/icon_fullscreen.png")
    print("icon_fullscreen")
