"""
Blender: the sky props for Candy Kart, rendered like the kart and the scenery (toon + ink outline).

    sun      a glossy lemon-drop sun with a smiley face and a ring of gumdrop rays
    cloud_N  puffy marshmallow clouds, three shapes (one per cloud in the sky)

Run inside Blender (MCP or the Text editor):
    p = r".../Tools/world3d/build_sky.py"; g = {"__name__": "__main__", "__file__": p}
    exec(compile(open(p, encoding="utf8").read(), p, "exec"), g)

Writes Tools/world3d/out/{sun,cloud_0,cloud_1,cloud_2}_top.png; finish_scenery.py makes the sprites.
"""
import math
import os
import random

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
_s = {"__name__": "world3d_helpers", "__file__": os.path.join(HERE, "build_scenery.py")}
exec(compile(open(_s["__file__"], encoding="utf8").read(), _s["__file__"], "exec"), _s)

PALETTE = _s["PALETTE"]
PALETTE.update({"tangerine": "#FF9F1C", "blush": "#FF8FBE", "cloud": "#FFFFFF", "sun": "#FFD43B"})
SUN_SHADE = 0.97          # a sun glows: its far side only dims a little
ball, toon, dress, tag, blob, curve_tube = (_s[k] for k in ("ball", "toon", "dress", "tag", "blob", "curve_tube"))
ink_mat = _s["ink_mat"]

SUN_PX = (640, 640)        # 2x of the 320x320 sprite (old sun: 160 px at 100 ppu)
CLOUD_PX = (880, 440)      # 2x of the 440x220 sprite (old cloud: 220x110 at 100 ppu)
SUN_RAYS = 12
SUN_DEPTH = 0.55           # the disc is a squashed sphere: candy-drop thick, not a ball


def sun(group="sun"):
    parts = []
    toon("sun", shade=SUN_SHADE, spec=0.5)
    toon("tangerine", shade=SUN_SHADE, spec=0.45)
    disc = ball(group + "_disc", 1.0, (0, 0, 0), "sun", scale=(1, SUN_DEPTH, 1), outline=0.03)
    parts.append(disc)

    def front(x, z, lift=0.0):
        """A point on the disc's camera-facing surface."""
        return (x, -SUN_DEPTH * math.sqrt(max(0.0, 1 - x * x - z * z)) - lift, z)

    # Gumdrop rays: rounded cones pointing out, alternating long lemon / short tangerine.
    for i in range(SUN_RAYS):
        a = 2 * math.pi * i / SUN_RAYS + math.pi / SUN_RAYS
        long_ = i % 2 == 0
        length = 0.55 if long_ else 0.4
        r0 = 0.2 if long_ else 0.17
        d = 1.0 + length * 0.5 - 0.05
        ray = ball(f"{group}_ray{i}", 1.0, (math.cos(a) * d, 0.12, math.sin(a) * d),
                   "sun" if long_ else "tangerine", scale=(r0, r0 * 0.7, length * 0.62), outline=0.024)
        ray.rotation_euler = (0, math.pi / 2 - a, 0)
        parts.append(ray)

    # Face.
    for side in (-1, 1):
        x, z = 0.3 * side, 0.17
        eye = ball(f"{group}_eye{side}", 0.1, front(x, z, 0.005), "ink", scale=(0.78, 0.45, 1.2), outline=0)
        parts.append(eye)
        gl = ball(f"{group}_glint{side}", 0.034, front(x + 0.03, z + 0.05, 0.05), "white", outline=0)
        parts.append(gl)
        ch = ball(f"{group}_cheek{side}", 0.14, front(0.56 * side, -0.14, -0.02), "blush",
                  scale=(1.25, 0.32, 0.8), outline=0)
        parts.append(ch)
    pts = []
    for i in range(25):
        t = math.radians(205 + 130 * i / 24)
        x, z = 0.36 * math.cos(t), -0.02 + 0.3 * math.sin(t)
        pts.append(front(x, z, 0.01))
    smile = curve_tube(group + "_smile", pts, 0.035)
    dress(smile, toon("ink", spec=0.0), outline=0)
    parts.append(smile)
    for o in parts:
        tag(o, "top", group)
    return parts


CLOUDS = {
    # (x, z, radius, squash) puffs; a flat-ish row along the bottom, big domes on top
    "cloud_0": [(-1.45, 0.0, 0.55, 0.8), (-0.6, 0.25, 0.85, 0.9), (0.45, 0.4, 0.95, 0.95),
                (1.35, 0.1, 0.65, 0.85), (2.0, -0.05, 0.42, 0.8), (-0.2, -0.2, 0.7, 0.6), (0.9, -0.2, 0.7, 0.6)],
    "cloud_1": [(-1.6, -0.05, 0.5, 0.8), (-0.85, 0.3, 0.75, 0.9), (0.15, 0.5, 0.9, 0.95),
                (1.1, 0.3, 0.75, 0.9), (1.85, 0.0, 0.48, 0.8), (-0.4, -0.2, 0.7, 0.6), (0.8, -0.2, 0.7, 0.6)],
    "cloud_2": [(-1.2, 0.0, 0.62, 0.85), (-0.45, 0.42, 0.9, 0.95), (0.7, 0.25, 0.8, 0.9),
                (1.6, -0.02, 0.5, 0.8), (0.1, -0.22, 0.75, 0.6)],
}


def cloud(group, puffs, seed):
    rng = random.Random(seed)
    elems = []
    for x, z, r, sq in puffs:
        elems.append(((x, rng.uniform(-0.1, 0.1), z), r, (1.0, 0.75, sq)))
        # a couple of small bumps on every puff, so the silhouette is lumpy like a marshmallow pile
        for _ in range(2):
            a = rng.uniform(0.3, math.pi - 0.3)
            elems.append(((x + math.cos(a) * r * 0.55, 0.0, z + math.sin(a) * r * 0.5 * sq),
                          r * rng.uniform(0.4, 0.55), (1.0, 0.75, 1.0)))
    body = blob(group + "_body", elems, res=0.04, threshold=0.3)
    dress(body, toon("cloud", spec=0.35), outline=0.03)
    tag(body, "top", group)
    return [body]


def build_all(do_render=True):
    cam = _s["setup_scene"]()
    groups = {"sun": sun()}
    x = 4.0
    for i, (name, puffs) in enumerate(CLOUDS.items()):
        objs = cloud(name, puffs, seed=300 + i)
        for o in objs:
            o.location.x += x
        groups[name] = objs
        x += 6.0
    bpy.context.view_layer.update()
    if do_render:
        for name, objs in groups.items():
            is_sun = name == "sun"
            _s["render_layers"](cam, name, objs, SUN_PX if is_sun else CLOUD_PX,
                                0.0 if is_sun else 4.0, 1.06)
    return groups


if __name__ == "__main__":
    build_all()
