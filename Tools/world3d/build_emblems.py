"""
Blender: the six door emblems in 3D (toon + ink), the same fruits and colours as the flat icons:

    blueberry  glossy berry with a dark crown        cherry  strawberry with seeds and a leaf crown
    grape      a flower-shaped bunch of grapes        lemon   a thick citrus slice
    mint       a striped peppermint drop              orange  a thick citrus slice

Run inside Blender:
    p = r".../Tools/world3d/build_emblems.py"; g = {"__name__": "__main__", "__file__": p}
    exec(compile(open(p, encoding="utf8").read(), p, "exec"), g)

Writes Tools/world3d/out/emblem_<name>_top.png; finish_props.py makes the sprites (in place).
"""
import math
import os

import bmesh
import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
_s = {"__name__": "world3d_helpers", "__file__": os.path.join(HERE, "build_scenery.py")}
exec(compile(open(_s["__file__"], encoding="utf8").read(), _s["__file__"], "exec"), _s)

PALETTE = _s["PALETTE"]
PALETTE.update({
    "berry": "#3D6BFF", "berry_crown": "#1E2F96",
    "straw": "#FF3B5C", "leafgreen": "#2FBF71", "seed": "#FFE14D",
    "grape": "#7B61FF",
    "lemon_rind": "#FFC53D", "lemon_flesh": "#FFF3A0",
    "orange_rind": "#FF8A3D", "orange_flesh": "#FFD19A",
    "mint": "#43D9AD",
})
ball, toon, dress, tag, link_mesh = (_s[k] for k in ("ball", "toon", "dress", "tag", "link_mesh"))
cyl = _s["_k"]["cyl"]
OUT = _s["OUT"]

EMBLEM_PX = (440, 440)
EMBLEM_ORTHO = 1.1          # metres across: 400 px per metre, the same for all six
ELEVATION_DEG = 6.0
INK = 0.022


def berry(g):
    parts = [ball(g + "_ball", 0.4, (0, 0, 0), "berry", outline=INK)]
    crown = _s["star"](g + "_crown", 0.2, 0.09, 0.12, (0, -0.31, 0.17))
    crown.scale = (1.15, 1, 0.85)
    crown.rotation_euler = (math.radians(-28), 0, 0)   # follows the berry's curve
    dress(crown, toon("berry_crown", spec=0.2), outline=0.012)
    parts.append(crown)
    parts.append(ball(g + "_shine", 0.09, (-0.17, -0.37, -0.12), "white", scale=(1.4, 0.3, 0.8), outline=0))
    return parts


def strawberry(g):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.36, segments=48, ring_count=24, location=(0, 0, 0))
    body = bpy.context.active_object
    body.name = g + "_body"
    for v in body.data.vertices:                       # taper to a point at the bottom
        if v.co.z < 0.1:
            k = 1.0 - min(1.0, (0.1 - v.co.z) / 0.5) * 0.55
            v.co.x *= k
            v.co.y *= k
        if v.co.z < 0:
            v.co.z *= 1.25
    dress(body, toon("straw", spec=0.4), outline=INK)
    parts = [body]
    for i, (x, z) in enumerate(((-0.14, 0.08), (0.12, 0.1), (0.0, -0.08), (-0.18, -0.12), (0.17, -0.1),
                                (-0.06, -0.26), (0.08, -0.25), (0.0, 0.22))):
        y = -math.sqrt(max(0.0, 0.33 ** 2 - x * x - (z * 0.85) ** 2)) - 0.005
        parts.append(ball(f"{g}_seed{i}", 0.032, (x, y, z), "seed", scale=(0.8, 0.5, 1.1), outline=0.008))
    for i in range(5):
        a = math.radians(90 + 72 * i)
        lf = ball(f"{g}_leaf{i}", 0.1, (0.13 * math.cos(a), -0.05, 0.33 + 0.08 * math.sin(a)), "leafgreen",
                  scale=(1.0, 0.4, 0.55), outline=0.012)
        lf.rotation_euler = (0, -a + math.pi / 2, 0)
        parts.append(lf)
    parts.append(ball(g + "_shine", 0.07, (-0.15, -0.31, 0.13), "white", scale=(1.3, 0.3, 0.8), outline=0))
    return parts


def grapes(g):
    parts = []
    spots = [(0, 0, 0.18)] + [(0.27 * math.cos(math.radians(90 + 60 * i)), 0.04,
                                0.27 * math.sin(math.radians(90 + 60 * i))) for i in range(6)]
    for i, (x, y, z) in enumerate(spots):
        r = 0.19 if i else 0.17
        parts.append(ball(f"{g}_grape{i}", r, (x, y - (0.1 if i == 0 else 0), z if i else 0.0), "grape", outline=INK))
        parts.append(ball(f"{g}_shine{i}", 0.04, (x - 0.06, y - r - 0.02 - (0.1 if i == 0 else 0), (z if i else 0.0) + 0.06),
                          "white", scale=(1.2, 0.3, 0.8), outline=0))
    return parts


def slice_(g, rind, flesh):
    rot = (math.radians(90), 0, 0)
    disc = cyl(g + "_rind", 0.42, 0.16, (0, 0, 0), rot, rind, bevel=0.03, outline=INK)
    parts = [disc]
    pith = cyl(g + "_pith", 0.37, 0.02, (0, -0.082, 0), rot, "white", outline=0)
    parts.append(pith)
    for i in range(8):
        a0, a1 = 2 * math.pi * i / 8 + 0.07, 2 * math.pi * (i + 1) / 8 - 0.07
        bm = bmesh.new()
        ring = [bm.verts.new((0.045 * math.cos(a0 + (a1 - a0) * t / 6), 0, 0.045 * math.sin(a0 + (a1 - a0) * t / 6)))
                for t in range(7)]
        outer = [bm.verts.new((0.33 * math.cos(a1 - (a1 - a0) * t / 10), 0, 0.33 * math.sin(a1 - (a1 - a0) * t / 10)))
                 for t in range(11)]
        bm.faces.new(ring + outer)
        ret = bmesh.ops.extrude_face_region(bm, geom=list(bm.faces))
        for v in (e for e in ret["geom"] if isinstance(e, bmesh.types.BMVert)):
            v.co.y -= 0.05
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(f"{g}_seg{i}")
        bm.to_mesh(me)
        bm.free()
        seg = link_mesh(f"{g}_seg{i}", me)
        seg.location = (0, -0.085, 0)
        b = seg.modifiers.new("Soft", "BEVEL")
        b.width, b.segments, b.limit_method = 0.018, 3, "ANGLE"
        dress(seg, toon(flesh, spec=0.5), outline=0.008)
        parts.append(seg)
    parts.append(ball(g + "_shine", 0.07, (-0.2, -0.16, 0.2), "white", scale=(1.4, 0.3, 0.7), outline=0))
    return parts


def peppermint(g):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1.0, segments=64, ring_count=32, location=(0, 0, 0))
    drop = bpy.context.active_object
    drop.name = g + "_drop"
    drop.scale = (0.42, 0.42, 0.16)                    # a lens; its local Z faces the camera
    _s["apply_scale"](drop)
    drop.rotation_euler = (math.radians(90), 0, 0)
    m = _s["helix_toon"]("white", "mint", turns=0.0)
    div = next(n for n in m.node_tree.nodes if n.type == "MATH" and n.operation == "DIVIDE")
    div.inputs[1].default_value = 2 * math.pi / 6      # six wedges: three mint, three white
    dress(drop, m, outline=INK)
    return [drop, ball(g + "_shine", 0.08, (-0.17, -0.2, 0.17), "white", scale=(1.5, 0.3, 0.8), outline=0)]


EMBLEMS = {
    "emblem_blueberry": berry,
    "emblem_cherry": strawberry,
    "emblem_grape": grapes,
    "emblem_lemon": lambda g: slice_(g, "lemon_rind", "lemon_flesh"),
    "emblem_mint": peppermint,
    "emblem_orange": lambda g: slice_(g, "orange_rind", "orange_flesh"),
}


def build_all(do_render=True):
    cam = _s["setup_scene"]()
    sc = bpy.context.scene
    groups = {}
    for i, (name, fn) in enumerate(EMBLEMS.items()):
        objs = fn(name)
        for o in objs:
            o.location.x += i * 1.5
            tag(o, "top", name)
        groups[name] = objs
    bpy.context.view_layer.update()
    if not do_render:
        return groups
    sc.render.resolution_x, sc.render.resolution_y = EMBLEM_PX
    sc.render.resolution_percentage = 100
    el = math.radians(ELEVATION_DEG)
    view = Vector((0, math.cos(el), -math.sin(el)))
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = view.to_track_quat("-Z", "Y")
    cam.data.ortho_scale = EMBLEM_ORTHO
    for i, (name, objs) in enumerate(groups.items()):
        for o in bpy.data.objects:
            if o.type == "MESH":
                o.hide_render = o.get("group") != name
        cam.location = Vector((i * 1.5, 0, 0)) - view * 50.0
        sc.render.filepath = os.path.join(OUT, f"{name}_top.png")
        bpy.ops.render.render(write_still=True)
        print("[world3d] wrote", sc.render.filepath)
    return groups


if __name__ == "__main__":
    build_all()
