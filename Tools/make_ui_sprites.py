"""
Regenerates the rounded-rect and circle sprites used by the HUD stickers.

Every sticker in this game is rotated a few degrees. A sprite that is opaque out to
its texture boundary has no gradient for the hardware to filter, so a rotated edge
comes out as a staircase - and MSAA cannot help, because the visible outline is
texture alpha, not a polygon edge.

So the shape is inset PAD pixels inside the texture and the edge is supersampled.
Corner radius is (border - PAD) so the curve stays inside the 9-slice border.

    python Tools/make_ui_sprites.py

Requires Pillow. Sprite .meta files are left alone: sizes and borders do not change.
"""
from PIL import Image, ImageDraw

SS = 8    # supersample factor
PAD = 2   # transparent margin, in final pixels
OUT = "Assets/_Game/Art/Sprites/UI"


def aa_mask(size, draw_fn):
    big = Image.new("L", (size * SS, size * SS), 0)
    draw_fn(ImageDraw.Draw(big))
    return big.resize((size, size), Image.LANCZOS)


def white(mask):
    img = Image.new("RGBA", mask.size, (255, 255, 255, 255))
    img.putalpha(mask)
    return img


def rounded(radius):
    """ui_round_<radius>.png - size is 2*radius + 8, 9-slice border is radius."""
    size = 2 * radius + 8
    r = radius - PAD

    def draw(d):
        d.rounded_rectangle(
            [PAD * SS, PAD * SS, (size - PAD) * SS - 1, (size - PAD) * SS - 1],
            radius=r * SS, fill=255)

    white(aa_mask(size, draw)).save(f"{OUT}/ui_round_{radius}.png")
    return size, r


def circle(name, outer, inner=None):
    """128x128, centred. inner carves a ring."""
    def draw(d):
        c = 64 * SS
        d.ellipse([c - outer * SS, c - outer * SS, c + outer * SS, c + outer * SS], fill=255)
        if inner:
            d.ellipse([c - inner * SS, c - inner * SS, c + inner * SS, c + inner * SS], fill=0)

    white(aa_mask(128, draw)).save(f"{OUT}/{name}.png")


if __name__ == "__main__":
    for radius in (8, 15, 20, 28, 38):
        size, r = rounded(radius)
        print(f"ui_round_{radius}.png  {size}x{size}  inset {PAD}px  corner radius {r}")
    circle("ui_circle", 62)
    circle("ui_circle_ring", 62, 52)
    print("ui_circle.png / ui_circle_ring.png  128x128  outer radius 62, ring thickness 10")
