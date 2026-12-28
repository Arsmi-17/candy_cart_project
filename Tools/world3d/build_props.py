"""
Blender: the track and ground pieces for Candy Kart, in the same toon + ink look as the kart.

    gate       a chunky candy arch: body (white, tinted per door in game), doorway mask, and an
               untinted top layer of icing pearls + gloss
    road       one 6 x 8 m road tile, top-down: a chocolate bar with one block per lane (tinted)
    kerb       a candy-cane kerb tile, top-down: shaded rod (tinted) + its helix stripes (untinted)
    grass      a 4 x 4 m seamless ground tile, top-down (tinted with the zone's ground colour)
    decor_*    roadside ground props: grass tufts, bushes, flowers, candy mushrooms, gumdrop rocks

Run inside Blender (MCP or the Text editor):
    p = r".../Tools/world3d/build_props.py"; g = {"__name__": "__main__", "__file__": p}
    exec(compile(open(p, encoding="utf8").read(), p, "exec"), g)

Writes Tools/world3d/out/*.png; finish_props.py turns them into game sprites.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
_s = {"__name__": "world3d_helpers", "__file__": os.path.join(HERE, "build_scenery.py")}
exec(compile(open(_s["__file__"], encoding="utf8").read(), _s["__file__"], "exec"), _s)

PALETTE = _s["PALETTE"]
PALETTE.update({"groove": "#9C9C9C", "leaf": "#FFFFFF", "petal_pink": "#FF8FBE", "petal_white": "#FFF8EC",
                "cap": "#E8264F", "patch": "#E6E6E6"})
ball, toon, dress, tag, blob, curve_tube, cut_below, link_mesh = (
    _s[k] for k in ("ball", "toon", "dress", "tag", "blob", "curve_tube", "cut_below", "link_mesh"))
OUT = _s["OUT"]

GATE_PX = (560, 900)           # raw; finish_props fits it onto the 448 x 744 gate canvas
DECOR_PX = (640, 520)          # raw, at one fixed scale for every decor prop so their sizes stay true
DECOR_ORTHO = 1.6              # metres across the raw width: 400 px per metre
DECOR_AIM_Z = 0.56             # metres: the height the decor camera looks at
ROAD_SIZE = (6.0, 8.0)         # metres: road width x segment length (GameConfig)
ROAD_PX = (480, 640)           # 80 px per metre
LANES, LANE_W = 4, 1.5
BLOCK_ROWS = 4                 # chocolate blocks per tile along the road
KERB_SIZE = (0.18, 1.0)        # metres: kerb width x one tile
KERB_PX = (48, 266)
KERB_TURNS = 2                 # stripes per tile: whole turns so the tile repeats seamlessly
GRASS_SIZE = 4.0
GRASS_PX = 320


def emit_white():
    m = bpy.data.materials.get("flat_white")
    if m:
        return m
    m = bpy.data.materials.new("flat_white")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[0].default_value = (1, 1, 1, 1)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs[0], out.inputs[0])
    return m


def mesh_obj(name, bm):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return link_mesh(name, me)


def soft_bevel(o, width, segs=4, angle=30):
    b = o.modifiers.new("Soft", "BEVEL")
    b.width = width
    b.segments = segs
    b.limit_method = "ANGLE"
    b.angle_limit = math.radians(angle)
    b.harden_normals = True
    return b


# ------------------------------------------------------------------------------ gate

GATE = dict(outer=1.08, inner=0.62, leg=2.55, depth=0.5, n_leg=10, n_arc=28)


def arch_loop(hw, leg, n_leg, n_arc):
    pts = [(-hw, leg * i / n_leg) for i in range(n_leg)]
    pts += [(hw * math.cos(a), leg + hw * math.sin(a))
            for a in (math.pi * (1 - k / n_arc) for k in range(n_arc + 1))]
    pts += [(hw, leg * (n_leg - i) / n_leg) for i in range(1, n_leg + 1)]
    return pts


def gate(group="gate"):
    g = GATE
    outer = arch_loop(g["outer"], g["leg"], g["n_leg"], g["n_arc"])
    inner = arch_loop(g["inner"], g["leg"], g["n_leg"], g["n_arc"])
    bm = bmesh.new()
    vo = [bm.verts.new((x, 0, z)) for x, z in outer]
    vi = [bm.verts.new((x, 0, z)) for x, z in inner]
    faces = [bm.faces.new((vi[i], vi[i + 1], vo[i + 1], vo[i])) for i in range(len(vo) - 1)]
    ret = bmesh.ops.extrude_face_region(bm, geom=faces)
    for v in (e for e in ret["geom"] if isinstance(e, bmesh.types.BMVert)):
        v.co.y += g["depth"]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    body = mesh_obj(group + "_body", bm)
    soft_bevel(body, 0.11, segs=5)
    dress(body, toon("tint", spec=0.28), outline=0.03)
    parts = [tag(body, "tint", group)]

    # Doorway: a flat mask at the back, so the arch (a lower layer) holds it out where it overlaps.
    bm = bmesh.new()
    vd = [bm.verts.new((x, g["depth"] - 0.03, z)) for x, z in inner]
    bm.faces.new(vd)
    door = mesh_obj(group + "_door", bm)
    door.data.materials.append(emit_white())
    parts.append(tag(door, "opening", group))

    # Icing pearls down the middle of the arch face, and a gloss streak near the outer edge.
    mid = [((a[0] + b[0]) / 2, (a[1] + b[1]) / 2) for a, b in zip(outer, inner)]
    lengths = [0.0]
    for p, q in zip(mid, mid[1:]):
        lengths.append(lengths[-1] + math.dist(p, q))
    count = 15
    for k in range(count):
        target = lengths[-1] * (0.04 + 0.92 * k / (count - 1))
        j = max(i for i, L in enumerate(lengths) if L <= target)
        j = min(j, len(mid) - 2)
        t = (target - lengths[j]) / max(1e-6, lengths[j + 1] - lengths[j])
        x = mid[j][0] + (mid[j + 1][0] - mid[j][0]) * t
        z = mid[j][1] + (mid[j + 1][1] - mid[j][1]) * t
        p = ball(f"{group}_pearl{k}", 0.085, (x, -0.04, z), "white", scale=(1, 0.75, 1), outline=0.014)
        parts.append(tag(p, "top", group))
    rr = g["inner"] + (g["outer"] - g["inner"]) * 0.8
    pts = [(-rr, -0.035, z) for z in (1.15, 1.6, 2.1, g["leg"])]
    pts += [(rr * math.cos(a), -0.035, g["leg"] + rr * math.sin(a))
            for a in (math.radians(180 - 6 * i) for i in range(1, 9))]
    gloss = curve_tube(group + "_gloss", pts, 0.032)
    gloss.scale = (1, 0.4, 1)
    gloss.data.materials.append(emit_white())
    parts.append(tag(gloss, "top", group))
    return parts


# ------------------------------------------------------------------------------ road, kerb, grass

def road(group="road"):
    parts = []
    w, l = ROAD_SIZE
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
    floor = bpy.context.active_object
    floor.name = group + "_floor"
    floor.scale = (w + 0.4, l + 0.4, 1)
    floor.data.materials.append(toon("groove", shade=0.8, spec=0.0))
    parts.append(tag(floor, "tint", group))
    bl = l / BLOCK_ROWS
    gap = 0.11
    for c in range(LANES):
        for r in range(BLOCK_ROWS + 1):          # one extra row straddles the seam: tiles repeat cleanly
            x = -w / 2 + LANE_W * (c + 0.5)
            y = -l / 2 + bl * r
            bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, 0.09))
            b = bpy.context.active_object
            b.name = f"{group}_block{c}_{r}"
            b.scale = (LANE_W - gap, bl - gap, 0.18)
            _s["apply_scale"](b)
            soft_bevel(b, 0.07, segs=4)
            b.data.materials.append(toon("tint", spec=0.35))
            parts.append(tag(b, "tint", group))
    return parts


def kerb(group="kerb"):
    w, l = KERB_SIZE
    r = w / 2
    rod = _s["_k"]["cyl"](group + "_rod", r, l * 3, (0, 0, 0), (math.radians(90), 0, 0), "white", outline=0.0)
    rod.data.materials.clear()
    rod.modifiers.clear()
    rod.data.materials.append(toon("tint", spec=0.4))
    tag(rod, "tint", group)
    # Stripes as a thin helical ribbon just over the rod, KERB_TURNS whole turns per tile.
    pts = []
    turns = KERB_TURNS * 3
    for i in range(turns * 40 + 1):
        t = i / (turns * 40)
        a = t * turns * 2 * math.pi
        pts.append((r * 1.01 * math.cos(a), -1.5 * l + 3 * l * t, r * 1.01 * math.sin(a)))
    stripe = curve_tube(group + "_stripe", pts, r * 0.42)
    stripe.data.materials.append(toon("white", spec=0.4))
    tag(stripe, "top", group)
    return [rod, stripe]


def grass(group="grass", seed=21):
    rng = random.Random(seed)
    S = GRASS_SIZE
    parts = []
    bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0))
    base = bpy.context.active_object
    base.name = group + "_base"
    base.scale = (S + 1, S + 1, 1)
    base.data.materials.append(toon("tint", spec=0.0))
    parts.append(tag(base, "tint", group))

    def wrapped(x, y, reach):
        """The point plus its copies across the tile edges it is near: the tile repeats seamlessly."""
        out = [(x, y)]
        for dx in (-S, 0, S):
            for dy in (-S, 0, S):
                if (dx or dy) and abs(x + dx) < S / 2 + reach and abs(y + dy) < S / 2 + reach:
                    out.append((x + dx, y + dy))
        return out

    # Soft lighter and darker patches.
    for i in range(14):
        x, y = rng.uniform(-S / 2, S / 2), rng.uniform(-S / 2, S / 2)
        rad = rng.uniform(0.25, 0.6)
        for (px, py) in wrapped(x, y, rad):
            bpy.ops.mesh.primitive_circle_add(vertices=24, radius=rad, fill_type="NGON", location=(px, py, 0.002 + i * 1e-4))
            d = bpy.context.active_object
            d.name = f"{group}_patch{i}"
            d.scale = (1, rng.uniform(0.6, 1.0), 1)
            d.data.materials.append(toon("patch", shade=1.0, spec=0.0))
            parts.append(tag(d, "tint", group))
    # Little tufts: three short blades each.
    for i in range(90):
        x, y = rng.uniform(-S / 2, S / 2), rng.uniform(-S / 2, S / 2)
        for (px, py) in wrapped(x, y, 0.1):
            for k in range(3):
                a = rng.uniform(0, 2 * math.pi)
                bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.022, radius2=0.0, depth=0.12,
                                                location=(px + 0.03 * math.cos(a), py + 0.03 * math.sin(a), 0.05),
                                                rotation=(0.5 * math.cos(a), 0.5 * math.sin(a), 0))
                c = bpy.context.active_object
                c.name = f"{group}_blade{i}_{k}"
                c.data.materials.append(toon("tint", spec=0.0))
                parts.append(tag(c, "tint", group))
    return parts


# ------------------------------------------------------------------------------ decor props

def blade_mesh(name, base, bend, height, width, lean, thick=0.025):
    """A tapered, curved grass blade as a thin solid ribbon."""
    bm = bmesh.new()
    n = 8
    rows = []
    for i in range(n + 1):
        t = i / n
        cx = base[0] + lean * t * t
        cz = base[2] + height * t
        hw = width * (1 - t) ** 0.85 * 0.5 + 0.003
        rows.append((bm.verts.new((cx - hw, base[1] + bend * t * t, cz)),
                     bm.verts.new((cx + hw, base[1] + bend * t * t, cz))))
    for a, b in zip(rows, rows[1:]):
        bm.faces.new((a[0], a[1], b[1], b[0]))
    o = mesh_obj(name, bm)
    s = o.modifiers.new("T", "SOLIDIFY")
    s.thickness = thick
    s.offset = 0
    return o


def decor_tuft(group, seed=1):
    rng = random.Random(seed)
    parts = []
    for i in range(11):
        a = (i / 10 - 0.5) * 1.7 + rng.uniform(-0.1, 0.1)
        b = blade_mesh(f"{group}_blade{i}", (math.sin(a) * 0.12, rng.uniform(-0.05, 0.05), 0),
                       rng.uniform(-0.1, 0.1), rng.uniform(0.45, 0.8), 0.11, math.sin(a) * 0.35)
        dress(b, toon("leaf", spec=0.25), outline=0.012)
        parts.append(tag(b, "tint", group))
    return parts


def decor_bush(group, seed=2, berries=("cherry", "lemon", "white")):
    rng = random.Random(seed)
    elems = []
    for i in range(8):
        x = rng.uniform(-0.45, 0.45)
        z = 0.42 + rng.uniform(0.0, 0.4) * (1 - abs(x) * 1.6)
        elems.append(((x, rng.uniform(-0.12, 0.12), z), rng.uniform(0.36, 0.48), (1, 0.85, 1.0)))
    elems.append(((0, 0, 0.3), 0.55, (1.3, 0.85, 0.8)))   # a full skirt down to the ground
    body = blob(group + "_body", elems, res=0.04, threshold=0.3)
    cut_below(body, 0.0)
    dress(body, toon("leaf", spec=0.3), outline=0.022)
    parts = [tag(body, "tint", group)]
    verts = [body.matrix_world @ v.co for v in body.data.vertices if v.normal.y < -0.55 and v.co.z > 0.15]
    for k in range(9):
        p = rng.choice(verts)
        b = ball(f"{group}_berry{k}", 0.05, (p.x, p.y - 0.03, p.z), berries[k % len(berries)], outline=0.01)
        parts.append(tag(b, "top", group))
    return parts


def decor_flowers(group, seed=3, petals=("petal_pink", "petal_white", "aqua")):
    rng = random.Random(seed)
    parts = []
    for i, (x, h) in enumerate(((-0.3, 0.55), (0.05, 0.78), (0.33, 0.5))):
        stem = blade_mesh(f"{group}_stem{i}", (x, 0, 0), 0, h, 0.035, rng.uniform(-0.06, 0.06), thick=0.03)
        dress(stem, toon("leaf", spec=0.0), outline=0.01)
        parts.append(tag(stem, "tint", group))
        for side in (-1, 1):
            lf = blade_mesh(f"{group}_leaf{i}{side}", (x, 0.01, 0.02), 0, h * 0.45, 0.12, side * 0.18)
            dress(lf, toon("leaf", spec=0.2), outline=0.01)
            parts.append(tag(lf, "tint", group))
        cx, cz = x, h
        key = petals[i % len(petals)]
        for k in range(6):
            a = 2 * math.pi * k / 6
            p = ball(f"{group}_petal{i}_{k}", 0.075, (cx + 0.09 * math.cos(a), -0.02, cz + 0.09 * math.sin(a)),
                     key, scale=(1, 0.45, 1), outline=0.01)
            parts.append(tag(p, "top", group))
        c = ball(f"{group}_eye{i}", 0.06, (cx, -0.06, cz), "lemon", scale=(1, 0.6, 1), outline=0.01)
        parts.append(tag(c, "top", group))
    return parts


def decor_mushroom(group, seed=4):
    rng = random.Random(seed)
    parts = []
    for i, (x, s) in enumerate(((-0.18, 1.0), (0.3, 0.65))):
        stem = _s["_k"]["capsule"](f"{group}_stem{i}", (x, 0, 0.05 * s), (x, 0, 0.42 * s), 0.11 * s, "white",
                                   outline=0.014)
        parts.append(tag(stem, "top", group))
        cap = ball(f"{group}_cap{i}", 0.32 * s, (x, 0, 0.42 * s), "cap", scale=(1, 1, 0.72), outline=0.02)
        cut_below(cap, -0.05)   # mesh-local: the ball sits at its location
        parts.append(tag(cap, "top", group))
        for k in range(5):
            a = rng.uniform(0.35, math.pi - 0.35)
            d = ball(f"{group}_dot{i}_{k}", 0.045 * s,
                     (x + 0.26 * s * math.cos(a), -0.2 * s, 0.42 * s + 0.17 * s * math.sin(a)),
                     "white", scale=(1, 0.4, 1), outline=0)
            parts.append(tag(d, "top", group))
    return parts


def decor_gumdrops(group, seed=5):
    rng = random.Random(seed)
    parts = []
    for i, (x, s, key) in enumerate(((-0.32, 0.9, "mint"), (0.02, 1.15, "body"), (0.36, 0.8, "lemon"))):
        g = ball(f"{group}_drop{i}", 0.25 * s, (x, rng.uniform(-0.05, 0.08), 0.12 * s), key,
                 scale=(1, 1, 1.15), outline=0.018)
        cut_below(g, -0.12 * s)   # mesh-local: flat on the ground
        parts.append(tag(g, "top", group))
        for k in range(10):
            a = rng.uniform(0.2, math.pi - 0.2)
            q = ball(f"{group}_sugar{i}_{k}", 0.014 * s,
                     (x + 0.22 * s * math.cos(a) * rng.uniform(0.3, 1), -0.2 * s, 0.12 * s + 0.26 * s * math.sin(a) * rng.uniform(0.3, 1)),
                     "white", outline=0)
            parts.append(tag(q, "top", group))
    return parts


DECOR = {
    "decor_tuft_0": lambda g: decor_tuft(g, 1),
    "decor_tuft_1": lambda g: decor_tuft(g, 8),
    "decor_bush_0": lambda g: decor_bush(g, 2),
    "decor_bush_1": lambda g: decor_bush(g, 9, berries=("lilac", "white", "aqua")),
    "decor_flowers_0": lambda g: decor_flowers(g, 3),
    "decor_flowers_1": lambda g: decor_flowers(g, 10, petals=("lemon", "petal_white", "body")),
    "decor_mushroom_0": decor_mushroom,
    "decor_gumdrops_0": decor_gumdrops,
}


# ------------------------------------------------------------------------------ rendering

def render_top_down(group, objs, size, px, name=None):
    """Straight-down ortho render of exactly `size` metres (centred on the origin) for tiles."""
    sc = bpy.context.scene
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o.get("group") != group
            o.is_holdout = False
    cam = sc.camera
    cam.rotation_mode = "XYZ"
    cam.rotation_euler = (0, 0, 0)
    cam.location = (0, 0, 20)
    cam.data.ortho_scale = max(size)
    sc.render.resolution_x, sc.render.resolution_y = px
    sc.render.resolution_percentage = 100
    sc.render.pixel_aspect_x = sc.render.pixel_aspect_y = 1
    layers = sorted({o["layer"] for o in objs}, key=_s["LAYER_ORDER"].index)
    order = _s["LAYER_ORDER"]
    for L in layers:
        for o in objs:
            r, rank = order.index(o["layer"]), order.index(L)
            o.hide_render = r > rank          # upper layers draw over this one in game
            o.is_holdout = r < rank           # lower layers still hide what is behind them
        sc.render.filepath = os.path.join(OUT, f"{name or group}_{L}.png")
        bpy.ops.render.render(write_still=True)
        print("[world3d] wrote", sc.render.filepath)
    for o in objs:
        o.hide_render = False
        o.is_holdout = False


def render_fixed(cam, group, objs, centre_x):
    """Like render_layers, but at a fixed scale and aim, so every decor prop keeps its real size."""
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = DECOR_PX
    sc.render.resolution_percentage = 100
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o.get("group") != group
            o.is_holdout = False
    el = math.radians(9.0)
    view = Vector((0, math.cos(el), -math.sin(el)))
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = view.to_track_quat("-Z", "Y")
    cam.data.ortho_scale = DECOR_ORTHO
    cam.location = Vector((centre_x, 0, DECOR_AIM_Z)) - view * 50.0
    order = _s["LAYER_ORDER"]
    for L in [l for l in order if any(o["layer"] == l for o in objs)]:
        for o in objs:
            r, rank = order.index(o["layer"]), order.index(L)
            o.hide_render = r > rank
            o.is_holdout = r < rank
        sc.render.filepath = os.path.join(OUT, f"{group}_{L}.png")
        bpy.ops.render.render(write_still=True)
        print("[world3d] wrote", sc.render.filepath)
    for o in objs:
        o.hide_render = False
        o.is_holdout = False


def build_all(do_render=True, only=None):
    cam = _s["setup_scene"]()
    want = lambda n: not only or n in only
    groups = {}
    centres = {}
    x = 0.0
    if want("gate"):
        groups["gate"] = gate()
    for name, fn in DECOR.items():
        if want(name):
            x += 3.0
            objs = fn(name)
            for o in objs:
                o.location.x += x
            groups[name] = objs
            centres[name] = x
    bpy.context.view_layer.update()
    if do_render:
        _s["LAYER_ORDER"][:] = ["base", "tint", "opening", "top"]
        for name, objs in groups.items():
            if name == "gate":
                _s["render_layers"](cam, name, objs, GATE_PX, 8.0, 1.06)
            else:
                render_fixed(cam, name, objs, centres[name])
    # Top-down tiles are built one at a time at the origin (each fills the camera exactly).
    for name, fn, size, px in (("road", road, ROAD_SIZE, ROAD_PX), ("kerb", kerb, KERB_SIZE, KERB_PX),
                               ("grass", grass, (GRASS_SIZE, GRASS_SIZE), (GRASS_PX, GRASS_PX))):
        if not want(name):
            continue
        for objs in groups.values():
            for o in objs:
                o.hide_render = o.hide_viewport = True
        objs = fn(name)
        groups[name] = objs
        bpy.context.view_layer.update()
        if do_render:
            render_top_down(name, objs, size, px)
        for o in objs:
            o.hide_viewport = True
    return groups


if __name__ == "__main__":
    build_all()
