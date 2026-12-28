"""
Candy Kart - procedural 3D scenery (candy mountains + roadside candy trees), toon shaded and
rendered to layered sprites, the same pipeline as the kart (Tools/kart3d).

Run inside Blender 5.0+:
    blender --background --python Tools/world3d/build_scenery.py
or from an open Blender:  exec(open(r"<repo>/Tools/world3d/build_scenery.py").read())

Each prop renders in LAYERS so the game can keep tinting it per zone:
    tint  near-white toon shading; the game multiplies the zone colour in (mountain body, canopy)
    base  untinted, drawn under the tint layer (tree trunks)
    top   untinted, drawn over it (frosting, sprinkles, swirls, cherry, star)
A layer is rendered with lower layers as Blender holdouts (so things in front still cut it) and
upper layers hidden (they are drawn over it anyway), so the layers stack back seamlessly.
finish_scenery.py then adds the white sticker border and writes the sprites into Assets.
"""
import math
import os
import random

import bpy
import bmesh
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
OUT = os.path.join(HERE, "out")

# Reuse the kart's toon + outline helpers (materials, primitives, palette).
_k = {"__name__": "kart3d", "__file__": os.path.join(REPO, "Tools", "kart3d", "build_kart.py")}
exec(compile(open(_k["__file__"], encoding="utf8").read(), _k["__file__"], "exec"), _k)
PALETTE = _k["PALETTE"]
lin, mix, ink_mat, toon, finish = _k["lin"], _k["mix"], _k["ink_mat"], _k["toon"], _k["finish"]
ball, box, cyl, torus, apply_scale = _k["ball"], _k["box"], _k["cyl"], _k["torus"], _k["apply_scale"]

PALETTE.update({
    "tint": "#FFFFFF",        # multiplied by the zone colour in game
    "choc": "#7A4A35",
    "cherry": "#E8264F",
    "frost": "#FFF8EC",
})
SPRINKLES = ["body", "aqua", "lemon", "mint", "lilac", "white"]

OUTLINE = 0.028
TREE_PX = (720, 1040)         # 2x of the 360x520 sprite
MOUNTAIN_PX = (1680, 680)     # 2x of the 840x340 sprite (old hill: 420x170 at 100 ppu)
TREE_ELEVATION_DEG = 10.0
MOUNTAIN_ELEVATION_DEG = 6.0
LIGHT_DIR = (0.45, 1.0, -0.9)  # light travels this way: from the camera's upper left

LAYER_ORDER = ["base", "tint", "top"]


# ---------------------------------------------------------------------------------------------
# helpers
# ---------------------------------------------------------------------------------------------
def tag(o, layer, group):
    o["layer"] = layer
    o["group"] = group
    return o


def link_mesh(name, me):
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def blob(name, elems, res=0.06, threshold=0.6):
    """Metaball cluster -> mesh: smooth, candy-like gumdrop shapes."""
    mb = bpy.data.metaballs.new(name + "_mb")
    mb.resolution = res
    mb.render_resolution = res
    mb.threshold = threshold
    for co, r, size in elems:
        e = mb.elements.new()
        e.type = "ELLIPSOID"
        e.co = co
        e.radius = r
        e.size_x, e.size_y, e.size_z = size
    tmp = bpy.data.objects.new(name + "_mbobj", mb)
    bpy.context.scene.collection.objects.link(tmp)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.metaballs.remove(mb)
    me.name = name
    return link_mesh(name, me)


def cut_below(o, z=0.0):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < z], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()


def helix_toon(key, alt, turns, shade=0.70):
    """Candy-cane stripes: a helix around the object's Z axis."""
    name = f"toon_{key}_helix_{alt}"
    if name in bpy.data.materials:
        return bpy.data.materials[name]
    m = toon(key)  # start from the plain toon and rewire its colour through a helix mask
    m = m.copy()
    m.name = name
    nt = m.node_tree
    # The base colour path is ShaderToRGB -> ramp -> Emission; other ramps (the highlight) feed elsewhere.
    ramp = em = s2r = None
    for l in nt.links:
        if l.from_node.type == "VALTORGB" and l.to_node.type == "EMISSION":
            src = [k.from_node for k in nt.links if k.to_node.name == l.from_node.name]
            if src and src[0].type == "SHADERTORGB" and src[0].inputs[0].links[0].from_node.type == "BSDF_DIFFUSE":
                ramp, em, s2r = l.from_node, l.to_node, src[0]
                break
    assert ramp is not None, f"no base colour path in {name}"
    base2 = lin(PALETTE[alt])
    rampb = nt.nodes.new("ShaderNodeValToRGB")
    rampb.color_ramp.interpolation = "CONSTANT"
    rampb.color_ramp.elements[0].color = mix(tuple(c * shade for c in base2[:3]), lin(PALETTE["lilac"]), 0.18)
    rampb.color_ramp.elements[1].position = 0.28
    rampb.color_ramp.elements[1].color = base2
    nt.links.new(s2r.outputs[0], rampb.inputs[0])
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    at = nt.nodes.new("ShaderNodeMath"); at.operation = "ARCTAN2"
    div = nt.nodes.new("ShaderNodeMath"); div.operation = "DIVIDE"; div.inputs[1].default_value = 2 * math.pi
    zt = nt.nodes.new("ShaderNodeMath"); zt.operation = "MULTIPLY"; zt.inputs[1].default_value = turns
    add = nt.nodes.new("ShaderNodeMath"); add.operation = "ADD"
    fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "FRACT"
    lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"; lt.inputs[1].default_value = 0.5
    mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
    nt.links.new(tc.outputs["Object"], sep.inputs[0])
    nt.links.new(sep.outputs[1], at.inputs[0])
    nt.links.new(sep.outputs[0], at.inputs[1])
    nt.links.new(at.outputs[0], div.inputs[0])
    nt.links.new(sep.outputs[2], zt.inputs[0])
    nt.links.new(div.outputs[0], add.inputs[0])
    nt.links.new(zt.outputs[0], add.inputs[1])
    nt.links.new(add.outputs[0], fr.inputs[0])
    nt.links.new(fr.outputs[0], lt.inputs[0])
    nt.links.new(lt.outputs[0], mx.inputs["Factor"])
    nt.links.new(ramp.outputs[0], mx.inputs[6])
    nt.links.new(rampb.outputs[0], mx.inputs[7])
    nt.links.new(mx.outputs[2], em.inputs[0])
    return m


def dress(o, mat, outline=OUTLINE, bevel=0.0, segs=4, subsurf=0, thickness=0.0):
    o.data.materials.clear()
    o.data.materials.append(mat)
    o.data.materials.append(ink_mat())
    if thickness > 0:
        t = o.modifiers.new("Thick", "SOLIDIFY")
        t.thickness = thickness
        t.offset = 1.0
        t.use_rim = True
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL"); b.width = bevel; b.segments = segs; b.limit_method = "NONE"
    if subsurf:
        s = o.modifiers.new("Subsurf", "SUBSURF"); s.levels = s.render_levels = subsurf
    for p in o.data.polygons:
        p.use_smooth = True
    if outline > 0:
        h = o.modifiers.new("Outline", "SOLIDIFY")
        h.thickness = outline; h.offset = 1.0; h.use_flip_normals = True; h.use_rim = False; h.material_offset = 1
    return o


def sprinkles(name, surface, count, rng, size=1.0, facing=-0.15, zmin=-1e9):
    """Sprinkles scattered over the camera-facing side of `surface` (one mesh, six colours)."""
    src = surface.data
    mw = surface.matrix_world
    faces = [p for p in src.polygons if (mw.to_3x3() @ p.normal).normalized().y < facing and (mw @ p.center).z > zmin]
    if not faces:
        return None
    weights = [p.area for p in faces]
    bm = bmesh.new()
    for i in range(count):
        p = rng.choices(faces, weights)[0]
        n = (mw.to_3x3() @ p.normal).normalized()
        c = mw @ p.center + n * 0.035 * size
        t = n.cross(Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)))).normalized()
        rot = t.to_track_quat("Z", "Y").to_matrix().to_4x4()
        M = Matrix.Translation(c) @ rot @ Matrix.Diagonal((0.028 * size, 0.028 * size, 0.075 * size, 1))
        before = set(bm.faces)
        bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=1.0, matrix=M)
        k = rng.randrange(len(SPRINKLES))
        for f in set(bm.faces) - before:
            f.material_index = k
            f.smooth = True
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = link_mesh(name, me)
    for key in SPRINKLES:
        o.data.materials.append(toon(key, spec=0.4))
    o.data.materials.append(ink_mat())
    h = o.modifiers.new("Outline", "SOLIDIFY")
    h.thickness = 0.008 * size; h.offset = 1.0; h.use_flip_normals = True; h.use_rim = False
    h.material_offset = len(SPRINKLES)
    return o


def curve_tube(name, points, bevel, closed=False):
    cu = bpy.data.curves.new(name, "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = bevel
    cu.bevel_resolution = 6
    cu.use_fill_caps = True
    sp = cu.splines.new("POLY")
    sp.points.add(len(points) - 1)
    for i, p in enumerate(points):
        sp.points[i].co = (p[0], p[1], p[2], 1.0)
    sp.use_cyclic_u = closed
    tmp = bpy.data.objects.new(name + "_cu", cu)
    bpy.context.scene.collection.objects.link(tmp)
    bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    me.name = name
    return link_mesh(name, me)


def star(name, r_out, r_in, depth, loc):
    bm = bmesh.new()
    front, back = [], []
    for i in range(10):
        a = math.pi / 2 + i * math.pi / 5
        r = r_out if i % 2 == 0 else r_in
        x, z = r * math.cos(a), r * math.sin(a)
        front.append(bm.verts.new((x, -depth / 2, z)))
        back.append(bm.verts.new((x, depth / 2, z)))
    bm.faces.new(front[::-1])
    bm.faces.new(back)
    for i in range(10):
        j = (i + 1) % 10
        bm.faces.new((front[i], front[j], back[j], back[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = link_mesh(name, me)
    o.location = loc
    return o


# ---------------------------------------------------------------------------------------------
# Mountains: gumdrop ranges with dripping frosting caps
# ---------------------------------------------------------------------------------------------
MOUNTAINS = {
    # name: peaks (x, y, height, half-width x, half-depth y); y > 0 is further from the camera
    "mountain_0": [(0.0, 0.3, 3.1, 2.3, 1.9), (-2.6, 0.0, 1.9, 1.9, 1.6), (2.5, 0.1, 2.3, 2.0, 1.7),
                   (-4.3, -0.2, 0.9, 1.3, 1.2), (4.4, -0.1, 1.0, 1.4, 1.2), (1.1, -0.6, 1.2, 1.3, 1.0)],
    "mountain_1": [(-1.1, 0.2, 2.9, 2.2, 1.8), (1.5, 0.4, 2.5, 2.1, 1.8), (-3.7, 0.0, 1.3, 1.6, 1.4),
                   (3.9, 0.0, 1.4, 1.6, 1.4), (0.3, -0.7, 1.0, 1.3, 1.0)],
    "mountain_2": [(0.7, 0.3, 3.3, 2.4, 2.0), (-2.1, 0.1, 2.2, 1.9, 1.6), (-4.2, -0.1, 1.0, 1.4, 1.2),
                   (3.4, 0.0, 1.6, 1.8, 1.5), (-0.6, -0.6, 1.1, 1.2, 1.0)],
}


HEIGHTS = {}


def ridge(name, peaks, seed, step=0.05, half_x=5.4, half_y=2.6, blend=0.45):
    """Heightfield range: rounded-top peaks joined by a smooth max, with soft noise."""
    rng = random.Random(seed)
    ph = [rng.uniform(0, 6.28) for _ in range(6)]
    nx, ny = int(2 * half_x / step) + 1, int(2 * half_y / step) + 1

    def smax(a, b):
        h = max(0.0, min(1.0, 0.5 + 0.5 * (a - b) / blend))
        return b + (a - b) * h + blend * h * (1 - h)

    def height(x, y):
        H = 0.0
        for px, py, ph_, wx, wy in peaks:
            r = math.sqrt(((x - px) / wx) ** 2 + ((y - py) / wy) ** 2)
            g = max(0.0, 1.0 - r)
            f = (g * g * (3 - 2 * g)) ** 1.25
            H = smax(H, ph_ * f) if H > 0 else ph_ * f
        H *= min(1.0, max(0.0, (half_x - abs(x)) / 1.1)) ** 0.8   # ends ease into the ground, no cut wall
        if H <= 0:
            return -0.05
        n = (0.07 * math.sin(x * 2.1 + ph[0]) * math.sin(y * 2.7 + ph[1])
             + 0.04 * math.sin(x * 4.9 + y * 1.3 + ph[2]) + 0.02 * math.sin(x * 9.7 - y * 5.1 + ph[3]))
        return H + n * min(1.0, H * 2.0)

    bm = bmesh.new()
    grid = []
    for j in range(ny):
        y = -half_y + j * step
        row = []
        for i in range(nx):
            x = -half_x + i * step
            row.append(bm.verts.new((x, y, height(x, y))))
        grid.append(row)
    for j in range(ny - 1):
        for i in range(nx - 1):
            q = (grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i])
            if max(v.co.z for v in q) > 0.0:
                bm.faces.new(q)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    for v in bm.verts:
        v.co.z = max(v.co.z, 0.0)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for poly in me.polygons:
        poly.use_smooth = True
    o = link_mesh(name, me)
    HEIGHTS[name] = height
    return o


def frosting_from(body, name, seed):
    """Copy the camera-facing top of each peak, with a wavy, dripping lower edge."""
    rng = random.Random(seed)
    ph = [rng.uniform(0, 6.28) for _ in range(3)]
    verts = body.data.vertices
    zmax = max(v.co.z for v in verts)
    bins = {}
    for v in verts:
        b = int(math.floor(v.co.x / 0.15))
        bins[b] = max(bins.get(b, -1e9), v.co.z)

    def hmax(x):
        b = int(math.floor(x / 0.15))
        return max(bins.get(k, -1e9) for k in range(b - 5, b + 6))

    def depth(x, h):
        d = 0.78 * math.sqrt(max(0.05, h / zmax))
        d += 0.12 * math.sin(x * 5.3 + ph[0]) + 0.06 * math.sin(x * 11.7 + ph[1])
        d += 0.55 * max(0.0, math.sin(x * 3.7 + ph[2])) ** 10   # the occasional long drip
        return d

    bm = bmesh.new()
    bm.from_mesh(body.data)
    keep = set()
    for v in bm.verts:
        h = hmax(v.co.x)
        if v.co.z > h - depth(v.co.x, h):
            keep.add(v)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not all(v in keep for v in f.verts)], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    # Grid faces leave a stair-stepped edge: relax the rim along itself, then drop it back on the hill.
    height = HEIGHTS.get(body.name)
    rim = [v for v in bm.verts if v.is_boundary]
    for _ in range(8):
        new = {}
        for v in rim:
            nb = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
            if len(nb) == 2:
                new[v] = (v.co.xy * 0.5 + (nb[0].co.xy + nb[1].co.xy) * 0.25)
        for v, xy in new.items():
            v.co.x, v.co.y = xy
    if height:
        for v in bm.verts:
            v.co.z = max(0.0, height(v.co.x, v.co.y))
    bm.normal_update()
    for v in bm.verts:
        v.co += v.normal * 0.03
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    return link_mesh(name, me)


def build_mountain(name, peaks, seed):
    body = ridge(name + "_body", peaks, seed)
    dress(body, toon("tint", spec=0.16))
    tag(body, "tint", name)

    frost = frosting_from(body, name + "_frost", seed)
    dress(frost, toon("frost", spec=0.45), thickness=0.04, outline=0.022)
    tag(frost, "top", name)

    spr = sprinkles(name + "_sprinkles", frost, 110, random.Random(seed + 1), size=0.95)
    if spr:
        tag(spr, "top", name)
    return [o for o in (body, frost, spr) if o]


# ---------------------------------------------------------------------------------------------
# Trees
# ---------------------------------------------------------------------------------------------
def tree_lollipop(group):
    parts = []
    stick = cyl(group + "_stick", 0.075, 1.9, (0, 0, 0.95), (0, 0, 0), "white", bevel=0.03, outline=0.0)
    dress_mat = helix_toon("white", "body", turns=2.2)
    stick.data.materials.clear(); stick.modifiers.clear()
    dress(stick, dress_mat, bevel=0.03)
    parts.append(tag(stick, "base", group))

    disc = cyl(group + "_disc", 0.66, 0.24, (0, 0, 2.02), (math.radians(90), 0, 0), "tint", bevel=0.10, outline=0.0)
    disc.data.materials.clear(); disc.modifiers.clear()
    dress(disc, toon("tint"), bevel=0.11, segs=6)
    parts.append(tag(disc, "tint", group))

    # Raised white spiral on the face, plus a glossy highlight.
    pts = []
    for i in range(220):
        t = i / 219
        a = t * 2.6 * 2 * math.pi
        r = 0.06 + 0.5 * t
        pts.append((r * math.cos(a), -0.13, 2.02 + r * math.sin(a)))
    sw = curve_tube(group + "_swirl", pts, 0.045)
    dress(sw, toon("white", spec=0.5), outline=0.012)
    parts.append(tag(sw, "top", group))
    hl = ball(group + "_shine", 0.12, (-0.32, -0.16, 2.3), "white", scale=(1.4, 0.3, 0.7), outline=0.0)
    parts.append(tag(hl, "top", group))
    bow = torus(group + "_bow", 0.09, 0.035, (0, -0.02, 1.33), (0, 0, 0), "aqua", outline=0.012)
    parts.append(tag(bow, "top", group))
    return parts


def tree_cotton(group, seed=7):
    rng = random.Random(seed)
    parts = []
    trunk = cyl(group + "_trunk", 0.10, 1.5, (0, 0, 0.75), (0, 0, 0), "choc", bevel=0.03)
    parts.append(tag(trunk, "base", group))
    # chocolate drips down the trunk
    for i, (x, h) in enumerate(((-0.06, 0.35), (0.07, 0.22))):
        d = ball(f"{group}_drip{i}", 0.045, (x, -0.085, 1.42 - h), "choc", scale=(1, 0.6, 2.2), outline=0.0)
        parts.append(tag(d, "base", group))
    elems = [((0, 0, 1.95), 0.55, (1.2, 1.0, 1.0)), ((-0.42, 0.05, 1.7), 0.42, (1, 1, 1)),
             ((0.45, 0.0, 1.72), 0.44, (1, 1, 1)), ((-0.25, -0.05, 2.25), 0.40, (1, 1, 1)),
             ((0.28, -0.03, 2.28), 0.40, (1, 1, 1)), ((0.0, -0.1, 1.55), 0.38, (1.3, 1, 0.8)),
             ((0.0, 0.0, 2.48), 0.30, (1, 1, 1))]
    canopy = blob(group + "_canopy", elems, res=0.04)
    dress(canopy, toon("tint"))
    parts.append(tag(canopy, "tint", group))
    spr = sprinkles(group + "_sprinkles", canopy, 55, rng, size=1.0, facing=-0.25)
    if spr:
        parts.append(tag(spr, "top", group))
    cherry = ball(group + "_cherry", 0.13, (0.05, -0.05, 2.78), "cherry")
    parts.append(tag(cherry, "top", group))
    stem = cyl(group + "_stem", 0.012, 0.16, (0.09, -0.05, 2.95), (0, math.radians(20), 0), "choc", outline=0.01)
    parts.append(tag(stem, "top", group))
    cs = ball(group + "_cherryshine", 0.035, (0.0, -0.17, 2.83), "white", outline=0.0)
    parts.append(tag(cs, "top", group))
    return parts


def tree_softserve(group, seed=11):
    rng = random.Random(seed)
    parts = []
    trunk = cyl(group + "_trunk", 0.11, 1.15, (0, 0, 0.58), (0, 0, 0), "choc", bevel=0.03)
    parts.append(tag(trunk, "base", group))
    pts = []
    turns, n, lead = 3.2, 260, 50
    # A short lead-in coils out from the centre on the base tier, so the tube's start is hidden inside.
    for i in range(lead):
        u = i / lead
        a = (u - 1.0) * 1.0 * 2 * math.pi
        r = 0.12 + 0.54 * u
        pts.append((r * math.cos(a), r * math.sin(a), 1.12))
    for i in range(n):
        t = i / (n - 1)
        a = t * turns * 2 * math.pi
        r = 0.62 * (1 - t) ** 0.9 + 0.04
        pts.append((r * math.cos(a), r * math.sin(a), 1.12 + 1.45 * t))
    swirl = curve_tube(group + "_swirl", pts, 0.26)
    dress(swirl, toon("tint"), outline=0.026)
    parts.append(tag(swirl, "tint", group))
    st = star(group + "_star", 0.24, 0.11, 0.09, (0, -0.02, 2.86))
    dress(st, toon("lemon", spec=0.5), bevel=0.02, outline=0.02)
    parts.append(tag(st, "top", group))
    spr = sprinkles(group + "_sprinkles", swirl, 45, rng, size=1.0, facing=-0.3)
    if spr:
        parts.append(tag(spr, "top", group))
    # white frosting dots around the tiers
    for i in range(7):
        a = -math.pi / 2 + rng.uniform(-1.0, 1.0)
        z = 1.25 + i * 0.2
        r = 0.62 * (1 - (z - 1.12) / 1.45) ** 0.9 + 0.3
        d = ball(f"{group}_dot{i}", 0.05, (r * math.cos(a) * 0.95, r * math.sin(a) * 0.95, z), "white", outline=0.008)
        parts.append(tag(d, "top", group))
    return parts


TREES = {"tree_0": tree_lollipop, "tree_1": tree_cotton, "tree_2": tree_softserve}


# ---------------------------------------------------------------------------------------------
# camera, light, layered render
# ---------------------------------------------------------------------------------------------
def setup_scene():
    _k["reset"]()
    _k["_mats"].clear()
    sc = bpy.context.scene
    sun = bpy.data.lights.new("Key", "SUN")
    sun.energy = 3.0
    so = bpy.data.objects.new("Key", sun)
    sc.collection.objects.link(so)
    so.rotation_mode = "QUATERNION"
    so.rotation_quaternion = Vector(LIGHT_DIR).normalized().to_track_quat("-Z", "Y")
    cam = bpy.data.objects.new("SceneryCam", bpy.data.cameras.new("SceneryCam"))
    cam.data.type = "ORTHO"
    cam.data.clip_end = 200
    sc.collection.objects.link(cam)
    sc.camera = cam
    return cam


def frame(cam, objs, elevation_deg, px, margin):
    el = math.radians(elevation_deg)
    view = Vector((0, math.cos(el), -math.sin(el)))
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = view.to_track_quat("-Z", "Y")
    right = cam.rotation_quaternion @ Vector((1, 0, 0))
    up = cam.rotation_quaternion @ Vector((0, 1, 0))
    dg = bpy.context.evaluated_depsgraph_get()
    xs, ys = [], []
    for o in objs:
        me = o.evaluated_get(dg).to_mesh()
        for v in me.vertices:
            w = o.matrix_world @ v.co
            xs.append(w.dot(right)); ys.append(w.dot(up))
        o.evaluated_get(dg).to_mesh_clear()
    w, h = max(xs) - min(xs), max(ys) - min(ys)
    aspect = px[0] / px[1]
    cam.data.ortho_scale = (max(w / aspect, h) if aspect < 1 else max(w, h * aspect)) * margin
    cam.location = right * (min(xs) + max(xs)) / 2 + up * (min(ys) + max(ys)) / 2 - view * 50.0


def render_layers(cam, group, objs, px, elevation, margin):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y = px
    sc.render.resolution_percentage = 100
    for o in bpy.data.objects:
        if o.type == "MESH":
            o.hide_render = o.get("group") != group
            o.is_holdout = False
    frame(cam, objs, elevation, px, margin)
    layers = [l for l in LAYER_ORDER if any(o["layer"] == l for o in objs)]
    os.makedirs(OUT, exist_ok=True)
    for L in layers:
        rank = LAYER_ORDER.index(L)
        for o in objs:
            r = LAYER_ORDER.index(o["layer"])
            o.hide_render = r > rank          # upper layers draw over this one in game
            o.is_holdout = r < rank           # lower layers still occlude it
        sc.render.filepath = os.path.join(OUT, f"{group}_{L}.png")
        bpy.ops.render.render(write_still=True)
        print("[world3d] wrote", sc.render.filepath)
    for o in objs:
        o.hide_render = False
        o.is_holdout = False


def build_all(do_render=True, only=None):
    cam = setup_scene()
    groups = {}
    x = 0.0
    for i, (name, elems) in enumerate(MOUNTAINS.items()):
        if only and name not in only:
            continue
        objs = build_mountain(name, elems, seed=100 + i)
        for o in objs:
            o.location.x += x
        groups[name] = objs
        x += 12.0
    for name, fn in TREES.items():
        if only and name not in only:
            continue
        objs = fn(name)
        for o in objs:
            o.location.x += x
        groups[name] = objs
        x += 3.0
    bpy.context.view_layer.update()
    if do_render:
        for name, objs in groups.items():
            is_m = name.startswith("mountain")
            render_layers(cam, name, objs, MOUNTAIN_PX if is_m else TREE_PX,
                          MOUNTAIN_ELEVATION_DEG if is_m else TREE_ELEVATION_DEG, 1.04 if is_m else 1.12)
    return groups


if __name__ == "__main__":
    build_all()
