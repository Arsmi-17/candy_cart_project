"""
Candy Kart - procedural 3D kart + rider, toon shaded, rendered to a sprite.

Run inside Blender (5.0+):
    blender --background --python Tools/kart3d/build_kart.py -- --out <dir>
or from an open Blender:  exec(open(r"<repo>/Tools/kart3d/build_kart.py").read())

Builds everything from code (no imported meshes), so colours and proportions live here as data.
The render is a transparent PNG of the rear three-quarter-above view the game uses; finish_sprite.py
then adds the white sticker border and writes Assets/_Game/Art/Sprites/Kart/kart_classic.png.

Recolourable karts (M2): every frame is rendered in three passes.
    raw     the kart as designed (kept for checking the other two against)
    detail  everything except the tintable surfaces, which are cut out with a holdout
    mask    only the tintable surfaces, as codes the game's KartTint shader turns back into colour:
              R = kart body tone, G = helmet tone (255 lit, 128 shadow), B = highlight, A = coverage
Holdouts split each pixel's coverage exactly between detail and mask, so detail + tinted mask
reproduces the raw render pixel for pixel when the tint is the original colour.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

# ---------------------------------------------------------------------------------------------
# Data
# ---------------------------------------------------------------------------------------------
PALETTE = {
    "ink":       "#1E1A2E",
    "body":      "#FF4D8D",   # candy pink
    "body_trim": "#FF8FBE",   # bubblegum
    "white":     "#FFF8EC",
    "mint":      "#43D9AD",
    "aqua":      "#2EC5FF",
    "lemon":     "#FFD43B",
    "lilac":     "#A592FF",
    "tyre":      "#3A3354",
    "tread":     "#5A4F7A",
    "chrome":    "#D6D2E8",
    "seat":      "#7B61FF",
    "skin":      "#FFE3CC",
}
# Which pass is being built: "raw", "detail" or "mask" (see the docstring).
PASS = "raw"
PASSES = ("raw", "detail", "mask")
# Mask tone codes, linear: 1.0 encodes as 255, 0.2140 as 128 after the sRGB view transform.
MASK_LIT = 1.0
MASK_SHADOW = 0.2140
OUTLINE = 0.028           # inverted-hull thickness, metres
CAM_ELEVATION_DEG = 24.0  # look-down angle from behind (matches the game camera's read)
RENDER_PX = (864, 992)    # 2x of the final 432x496 sprite
SUPERSAMPLE = 2

# Idle-drive loop: FRAMES images played at the fps the game's SpriteFrameAnimator uses.
FRAMES = 12
TREAD_BANDS = 16          # light/dark blocks around each tyre
TREAD_BANDS_PER_LOOP = 3  # wheel turn per loop, in bands: < half a band per frame, so it reads as rolling
HEAD_BOB = 0.025          # metres
HEAD_ROLL_DEG = 3.0
ARM_WAVE_DEG = 11.0
LOLLY_WIGGLE_DEG = 9.0


def args_out():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    if "--out" in argv:
        return argv[argv.index("--out") + 1]
    here = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd()
    return os.path.join(here, "out")


def lin(hex_):
    h = hex_.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c) + (1.0,)


def mix(a, b, t):
    return tuple(a[i] * (1 - t) + b[i] * t for i in range(3)) + (1.0,)


# ---------------------------------------------------------------------------------------------
# Scene
# ---------------------------------------------------------------------------------------------
_mats = {}


def holdout_mat(outline=False):
    """Cuts the surface out of the render: transparent, and it hides whatever is behind it.
    outline=True for an ink hull: it must keep the hull's backface culling, or the hull's outer
    shell would cut out the whole object inside it."""
    key = "holdout_outline" if outline else "holdout"
    if key in _mats:
        return _mats[key]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    ho = nt.nodes.new("ShaderNodeHoldout")
    nt.links.new(ho.outputs[0], out.inputs[0])
    if outline:
        m.use_backface_culling = True
        if hasattr(m, "use_backface_culling_shadow"):
            m.use_backface_culling_shadow = True
    _mats[key] = m
    return m


def reset():
    bpy.context.scene.eevee.taa_render_samples = 64
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    _mats.clear()
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras, bpy.data.curves):
        for d in list(coll):
            if d.users == 0:
                coll.remove(d)
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.render.resolution_x, sc.render.resolution_y = RENDER_PX
    sc.render.resolution_percentage = 100
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.filter_size = 1.2
    sc.render.dither_intensity = 0.0 if PASS == "mask" else 1.0   # mask codes must stay exact
    if sc.world is None:
        sc.world = bpy.data.worlds.new("World")
    sc.world.use_nodes = True
    bg = next(n for n in sc.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (0.6, 0.6, 0.65, 1)
    bg.inputs[1].default_value = 0.0


def toon(key, shade=0.70, spec=0.30, hard_spec=0.62, stripe=None, tread=None, tint=None):
    """Two-tone cel shade + hard highlight, all emission so colours land exactly on the palette.
    stripe=(key2, half_width): paints a band |object x| < half_width in a second colour.
    tint="kart" | "helmet": the base colour (not the stripe) is recoloured in game; see PASS."""
    if PASS == "mask" and tint is None:
        return holdout_mat()
    mkey = key if stripe is None else f"{key}+{stripe[0]}"
    if tread is not None:
        mkey = f"{key}~{tread[0]}"
    if tint is not None:
        mkey += "#" + tint
    if key == "tyre":
        spec = 0.0
    if mkey in _mats:
        return _mats[mkey]
    base = lin(PALETTE[key])
    shadow = mix(tuple(c * shade for c in base[:3]), lin(PALETTE["lilac"]), 0.18)
    m = bpy.data.materials.new("toon_" + mkey)
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    diff = nt.nodes.new("ShaderNodeBsdfDiffuse")
    s2r = nt.nodes.new("ShaderNodeShaderToRGB")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].color = shadow
    ramp.color_ramp.elements[1].position = 0.28
    ramp.color_ramp.elements[1].color = base
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(diff.outputs[0], s2r.inputs[0])
    nt.links.new(s2r.outputs[0], ramp.inputs[0])
    colour_out = ramp.outputs[0]
    if tread is not None:
        # Blocks around the wheel axis (object Z), so turning the wheel scrolls them.
        stripe = (tread[0], None)
    if stripe is not None:
        base2 = lin(PALETTE[stripe[0]])
        shadow2 = mix(tuple(c * shade for c in base2[:3]), lin(PALETTE["lilac"]), 0.18)
        rampb = nt.nodes.new("ShaderNodeValToRGB")
        rampb.color_ramp.interpolation = "CONSTANT"
        rampb.color_ramp.elements[0].color = shadow2
        rampb.color_ramp.elements[1].position = 0.28
        rampb.color_ramp.elements[1].color = base2
        nt.links.new(s2r.outputs[0], rampb.inputs[0])
        tc = nt.nodes.new("ShaderNodeTexCoord")
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        lt = nt.nodes.new("ShaderNodeMath"); lt.operation = "LESS_THAN"
        mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"
        nt.links.new(tc.outputs["Object"], sep.inputs[0])
        if tread is None:
            ab = nt.nodes.new("ShaderNodeMath"); ab.operation = "ABSOLUTE"
            lt.inputs[1].default_value = stripe[1]
            nt.links.new(sep.outputs[0], ab.inputs[0])
            nt.links.new(ab.outputs[0], lt.inputs[0])
        else:
            at = nt.nodes.new("ShaderNodeMath"); at.operation = "ARCTAN2"
            mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"
            mul.inputs[1].default_value = tread[1] / (2 * math.pi)
            fr = nt.nodes.new("ShaderNodeMath"); fr.operation = "FRACT"
            lt.inputs[1].default_value = 0.5
            nt.links.new(sep.outputs[1], at.inputs[0])
            nt.links.new(sep.outputs[0], at.inputs[1])
            nt.links.new(at.outputs[0], mul.inputs[0])
            nt.links.new(mul.outputs[0], fr.inputs[0])
            nt.links.new(fr.outputs[0], lt.inputs[0])
        nt.links.new(lt.outputs[0], mx.inputs["Factor"])
        nt.links.new(ramp.outputs[0], mx.inputs[6])
        nt.links.new(rampb.outputs[0], mx.inputs[7])
        colour_out = mx.outputs[2]
    nt.links.new(colour_out, em.inputs[0])
    final = em.outputs[0]
    if spec > 0:
        gl = nt.nodes.new("ShaderNodeBsdfGlossy" if "ShaderNodeBsdfGlossy" in dir(bpy.types) else "ShaderNodeBsdfAnisotropic")
        gl.inputs["Roughness"].default_value = 0.22
        s2 = nt.nodes.new("ShaderNodeShaderToRGB")
        r2 = nt.nodes.new("ShaderNodeValToRGB")
        r2.color_ramp.interpolation = "CONSTANT"
        r2.color_ramp.elements[0].color = (0, 0, 0, 1)
        r2.color_ramp.elements[1].position = hard_spec
        r2.color_ramp.elements[1].color = (spec, spec, spec, 1)
        e2 = nt.nodes.new("ShaderNodeEmission")
        add = nt.nodes.new("ShaderNodeAddShader")
        nt.links.new(gl.outputs[0], s2.inputs[0])
        nt.links.new(s2.outputs[0], r2.inputs[0])
        nt.links.new(r2.outputs[0], e2.inputs[0])
        nt.links.new(em.outputs[0], add.inputs[0])
        nt.links.new(e2.outputs[0], add.inputs[1])
        final = add.outputs[0]
    if tint is not None and PASS != "raw":
        if PASS == "mask":
            # Same shading, but the colours become codes: tone in the tint's channel, highlight in B.
            ch = 0 if tint == "kart" else 1
            code = lambda v: tuple(v if i == ch else 0.0 for i in range(3)) + (1.0,)
            ramp.color_ramp.elements[0].color = code(MASK_SHADOW)
            ramp.color_ramp.elements[1].color = code(MASK_LIT)
            if spec > 0:
                r2.color_ramp.elements[1].color = (0.0, 0.0, 1.0, 1.0)
        # The stripe (lt = 1) is never tinted: it belongs to the detail pass.
        ho = nt.nodes.new("ShaderNodeHoldout")
        ms = nt.nodes.new("ShaderNodeMixShader")
        if stripe is not None:
            nt.links.new(lt.outputs[0], ms.inputs[0])
        else:
            ms.inputs[0].default_value = 0.0
        if PASS == "mask":
            nt.links.new(final, ms.inputs[1])    # base -> codes
            nt.links.new(ho.outputs[0], ms.inputs[2])   # stripe -> cut out
        else:
            nt.links.new(ho.outputs[0], ms.inputs[1])   # base -> cut out
            nt.links.new(final, ms.inputs[2])    # stripe -> drawn
        final = ms.outputs[0]
    nt.links.new(final, out.inputs[0])
    _mats[mkey] = m
    return m


def ink_mat():
    if PASS == "mask":
        return holdout_mat(outline=True)
    if "ink_outline" in _mats:
        return _mats["ink_outline"]
    m = bpy.data.materials.new("ink_outline")
    m.use_nodes = True
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs[0].default_value = lin(PALETTE["ink"])
    nt.links.new(em.outputs[0], out.inputs[0])
    m.use_backface_culling = True
    if hasattr(m, "use_backface_culling_shadow"):
        m.use_backface_culling_shadow = True
    _mats["ink_outline"] = m
    return m


def finish(o, key, bevel=0.0, segs=4, subsurf=0, outline=OUTLINE, smooth=True, stripe=None, tread=None, tint=None):
    o.data.materials.clear()
    o.data.materials.append(toon(key, stripe=stripe, tread=tread, tint=tint))
    o.data.materials.append(ink_mat())
    if bevel > 0:
        b = o.modifiers.new("Bevel", "BEVEL")
        b.width = bevel
        b.segments = segs
        b.limit_method = "NONE"
    if subsurf:
        s = o.modifiers.new("Subsurf", "SUBSURF")
        s.levels = s.render_levels = subsurf
    if smooth:
        for p in o.data.polygons:
            p.use_smooth = True
    if outline > 0:
        h = o.modifiers.new("Outline", "SOLIDIFY")
        h.thickness = outline
        h.offset = 1.0
        h.use_flip_normals = True
        h.use_rim = False
        h.material_offset = 1
    return o


def apply_scale(o):
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)


def box(name, size, loc, key, bevel=0.08, **kw):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.active_object
    o.name = name
    o.scale = size
    apply_scale(o)
    return finish(o, key, bevel=bevel, **kw)


def ball(name, radius, loc, key, scale=(1, 1, 1), **kw):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=radius, location=loc, segments=40, ring_count=20)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    apply_scale(o)
    return finish(o, key, **kw)


def cyl(name, radius, depth, loc, rot, key, bevel=0.0, verts=48, **kw):
    bpy.ops.mesh.primitive_cylinder_add(radius=radius, depth=depth, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object
    o.name = name
    return finish(o, key, bevel=bevel, **kw)


def capsule(name, a, b, radius, key, **kw):
    a, b = Vector(a), Vector(b)
    d = b - a
    bpy.ops.mesh.primitive_uv_sphere_add(radius=1, location=(a + b) / 2, segments=32, ring_count=16)
    o = bpy.context.active_object
    o.name = name
    o.scale = (radius, radius, d.length / 2 + radius * 0.6)
    apply_scale(o)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = d.normalized().to_track_quat("Z", "Y")
    return finish(o, key, **kw)


def tyre(name, outer, minor, loc, width_scale):
    """Chunky rounded tyre: a torus around the X axis, fattened sideways."""
    bpy.ops.mesh.primitive_torus_add(major_radius=outer - minor, minor_radius=minor, location=loc,
                                     rotation=(0, math.radians(90), 0), major_segments=48, minor_segments=20)
    o = bpy.context.active_object
    o.name = name
    o.scale = (1, 1, width_scale)
    apply_scale(o)
    return finish(o, "tyre", tread=("tread", TREAD_BANDS))


def torus(name, major, minor, loc, rot, key, **kw):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, location=loc, rotation=rot,
                                     major_segments=48, minor_segments=16)
    o = bpy.context.active_object
    o.name = name
    return finish(o, key, **kw)


# ---------------------------------------------------------------------------------------------
# The karts.  X right, Y forward (away from camera), Z up.  Wheels sit on z = 0.
# One rider, shared by every body: the seat is always at SEAT, so the rider's rig, animation and
# helmet are the same whatever the body. Each body only has to put a cockpit, a steering wheel
# (or handlebars) and wheels around that point.
# ---------------------------------------------------------------------------------------------
BODIES = ("tub", "scooter", "buggy", "pod", "luxe")
SEAT = (0, -0.15, 1.10)   # rider torso centre
R90Y = (0, math.radians(90), 0)
R90X = (math.radians(90), 0, 0)


def wheel(P, name, outer, minor, loc, width_scale, hub):
    """A tyre and its lemon hub. Names Wheel<name> / Hub<name> are what rig() spins."""
    P(tyre(f"Wheel{name}", outer, minor, loc, width_scale))
    P(cyl(f"Hub{name}", hub, minor * width_scale * 1.6, loc, R90Y, "lemon", bevel=0.03, outline=0.018))


def steering_wheel(P):
    P(torus("Steering", 0.20, 0.04, (0, 0.38, 1.02), (math.radians(60), 0, 0), "ink", outline=0.0))


def flat_ring(name, major, minor, loc, scale, key, **kw):
    """A torus squashed into an oval (cockpit rims, the pod's bumper)."""
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, location=loc,
                                     major_segments=64, minor_segments=16)
    o = bpy.context.active_object
    o.name = name
    o.scale = scale
    apply_scale(o)
    return finish(o, key, **kw)


def build_tub():
    """Candy Classic: low, wide, rounded like a bath toy; chunky rear wheels."""
    parts = []
    P = parts.append
    # Wheels: chunky rear, smaller front; lemon hubs on the outside.
    for sx in (-1, 1):
        P(tyre(f"WheelRear{sx}", 0.44, 0.19, (sx * 0.98, -0.62, 0.44), 1.15))
        P(cyl(f"HubRear{sx}", 0.22, 0.30, (sx * 0.98, -0.62, 0.44), R90Y, "lemon", bevel=0.04, outline=0.018))
        P(tyre(f"WheelFront{sx}", 0.34, 0.15, (sx * 0.90, 0.95, 0.34), 1.1))
        P(cyl(f"HubFront{sx}", 0.17, 0.24, (sx * 0.90, 0.95, 0.34), R90Y, "lemon", bevel=0.03, outline=0.018))

    # Chassis tub: low, wide and rounded like a bath-toy.
    P(box("Chassis", (1.62, 2.30, 0.46), (0, 0.10, 0.50), "body", bevel=0.20, segs=6, stripe=("white", 0.13), tint="kart"))
    # Nose: a lower, narrower front.
    P(box("Nose", (1.16, 0.70, 0.30), (0, 1.25, 0.40), "body", bevel=0.14, segs=5, stripe=("white", 0.13), tint="kart"))
    # Rear bumper bar (the cream stripe across the back) + tail lights + side markers.
    P(box("Bumper", (1.36, 0.18, 0.20), (0, -1.08, 0.56), "white", bevel=0.09, segs=5))
    for sx in (-1, 1):
        P(cyl(f"TailLight{sx}", 0.12, 0.06, (sx * 0.50, -1.08, 0.33), R90X, "lemon", bevel=0.02, outline=0.02))
        P(capsule(f"Marker{sx}", (sx * 0.74, -1.07, 0.56), (sx * 0.86, -1.02, 0.56), 0.07, "aqua", outline=0.018))
        # Exhausts poking out underneath.
        P(cyl(f"Exhaust{sx}", 0.075, 0.30, (sx * 0.22, -1.15, 0.26), R90X, "chrome", bevel=0.02, outline=0.02))
    # Seat back, grape, behind the rider.
    P(box("SeatBack", (0.72, 0.20, 0.30), (0, -0.50, 0.84), "seat", bevel=0.09, segs=6))
    steering_wheel(P)
    # Front: headlights and a cream bumper on the nose.
    for sx in (-1, 1):
        P(cyl(f"HeadLight{sx}", 0.10, 0.05, (sx * 0.33, 1.61, 0.44), R90X, "lemon", bevel=0.02, outline=0.02))
    P(box("FrontBumper", (0.90, 0.12, 0.12), (0, 1.62, 0.29), "white", bevel=0.05, segs=4))
    return parts


def build_scooter():
    """Sky Scooter: slim deck, one big front wheel under a leg shield, handlebars, little twin rear wheels."""
    parts = []
    P = parts.append
    for sx in (-1, 1):
        wheel(P, f"Rear{sx}", 0.36, 0.16, (sx * 0.78, -0.70, 0.36), 1.05, 0.18)
    wheel(P, "Front0", 0.44, 0.17, (0, 1.20, 0.44), 1.25, 0.20)
    # Mudguard over the front wheel and the fork up to the shield.
    P(box("Mudguard", (0.50, 0.86, 0.14), (0, 1.20, 0.94), "body", bevel=0.06, segs=4, tint="kart"))
    for sx in (-1, 1):
        P(cyl(f"Fork{sx}", 0.045, 0.62, (sx * 0.20, 1.05, 0.62), (math.radians(-18), 0, 0), "chrome", outline=0.016))
    # Deck and the round rump the rider sits on.
    P(box("Deck", (0.96, 2.00, 0.28), (0, -0.05, 0.50), "body", bevel=0.13, segs=5, stripe=("white", 0.11), tint="kart"))
    P(ball("Rump", 0.50, (0, -0.72, 0.70), "body", scale=(1.02, 0.85, 0.62), stripe=("white", 0.11), tint="kart"))
    P(box("Seat", (0.66, 0.50, 0.12), (0, -0.40, 0.86), "seat", bevel=0.05, segs=4))
    # Leg shield in front of the rider, with one big round headlight.
    P(box("Shield", (0.86, 0.20, 0.66), (0, 0.58, 0.86), "body", bevel=0.09, segs=5, stripe=("white", 0.11), tint="kart"))
    P(cyl("HeadLight0", 0.15, 0.06, (0, 0.69, 0.92), R90X, "lemon", bevel=0.02, outline=0.02))
    # Windscreen: a little aqua visor on the shield (kept low so the front view still shows the face).
    P(box("Windscreen", (0.70, 0.05, 0.30), (0, 0.66, 1.30), "aqua", bevel=0.02, segs=3))
    # Handlebars: a chrome bar with cream grips where the rider's hands are.
    P(capsule("Handlebar", (-0.52, 0.42, 1.14), (0.52, 0.42, 1.14), 0.045, "chrome", outline=0.016))
    for sx in (-1, 1):
        P(ball(f"Grip{sx}", 0.075, (sx * 0.56, 0.42, 1.14), "white", scale=(1.4, 1, 1)))
    # Back: tail light and one exhaust.
    P(cyl("TailLight0", 0.11, 0.05, (0, -1.13, 0.72), R90X, "lemon", bevel=0.02, outline=0.02))
    P(cyl("Exhaust1", 0.07, 0.34, (0.32, -1.02, 0.30), R90X, "chrome", bevel=0.02, outline=0.02))
    return parts


def build_buggy():
    """Berry Buggy: balloon tyres, raised open chassis, side roll bars, a spare on the back."""
    parts = []
    P = parts.append
    for sx in (-1, 1):
        wheel(P, f"Rear{sx}", 0.54, 0.23, (sx * 0.90, -0.70, 0.54), 1.28, 0.24)
        wheel(P, f"Front{sx}", 0.46, 0.20, (sx * 0.86, 1.05, 0.46), 1.22, 0.20)
    P(box("Chassis", (1.16, 2.10, 0.34), (0, 0.12, 0.64), "body", bevel=0.15, segs=5, stripe=("white", 0.12), tint="kart"))
    P(box("Nose", (0.86, 0.56, 0.24), (0, 1.36, 0.60), "body", bevel=0.10, segs=4, stripe=("white", 0.12), tint="kart"))
    # Skid plate under the belly: shows the clearance.
    P(box("Skid", (0.80, 1.60, 0.08), (0, 0.15, 0.42), "tread", bevel=0.03, segs=2))
    # Side roll bars: arches beside the rider, never across the helmet.
    for sx in (-1, 1):
        x = sx * 0.62
        P(capsule(f"BarBack{sx}", (x, -0.66, 0.80), (x, -0.42, 1.46), 0.055, "lemon", outline=0.018))
        P(capsule(f"BarTop{sx}", (x, -0.42, 1.46), (x, 0.40, 1.28), 0.055, "lemon", outline=0.018))
        P(capsule(f"BarFront{sx}", (x, 0.40, 1.28), (x, 0.62, 0.80), 0.055, "lemon", outline=0.018))
        # Exhaust stacks behind.
        P(cyl(f"Stack{sx}", 0.07, 0.56, (sx * 0.40, -1.00, 0.98), (0, 0, 0), "chrome", bevel=0.02, outline=0.02))
    # Spare wheel on the back (does not spin: not named Wheel*).
    P(torus("SpareTyre", 0.22, 0.12, (0, -1.10, 0.80), R90X, "tyre"))
    P(cyl("SpareHub", 0.13, 0.16, (0, -1.10, 0.80), R90X, "lemon", bevel=0.02, outline=0.018))
    # Bull bar and roof-style spotlights on the nose.
    P(capsule("BullBar", (-0.52, 1.66, 0.56), (0.52, 1.66, 0.56), 0.06, "white", outline=0.018))
    for sx in (-1, 1):
        P(cyl(f"HeadLight{sx}", 0.12, 0.07, (sx * 0.32, 1.52, 0.80), R90X, "lemon", bevel=0.02, outline=0.02))
    P(box("SeatBack", (0.72, 0.20, 0.30), (0, -0.50, 0.90), "seat", bevel=0.09, segs=6))
    steering_wheel(P)
    return parts


def build_pod():
    """Mochi Max: a round egg of a car, tiny wheels, a squishy cream bumper ring all round."""
    parts = []
    P = parts.append
    for sx in (-1, 1):
        wheel(P, f"Rear{sx}", 0.27, 0.12, (sx * 0.76, -0.62, 0.27), 1.0, 0.13)
        wheel(P, f"Front{sx}", 0.27, 0.12, (sx * 0.72, 0.82, 0.27), 1.0, 0.13)
    P(ball("Shell", 1.0, (0, 0.08, 0.56), "body", scale=(0.82, 1.32, 0.46), stripe=("white", 0.13), tint="kart"))
    P(flat_ring("Bumper", 1.0, 0.10, (0, 0.08, 0.42), (0.86, 1.36, 1.0), "white"))
    P(flat_ring("CockpitRim", 0.48, 0.06, (0, -0.12, 0.97), (1.0, 1.12, 1.0), "white"))
    # Big round headlight "eyes" and a round tail light.
    for sx in (-1, 1):
        P(cyl(f"HeadLight{sx}", 0.13, 0.05, (sx * 0.30, 1.30, 0.64), (math.radians(80), 0, 0), "lemon", bevel=0.02, outline=0.02))
    P(cyl("TailLight0", 0.12, 0.05, (0, -1.22, 0.62), (math.radians(100), 0, 0), "lemon", bevel=0.02, outline=0.02))
    P(cyl("Exhaust1", 0.07, 0.28, (0.30, -1.18, 0.32), R90X, "chrome", bevel=0.02, outline=0.02))
    # Antenna with a lemon ball, beside the rider.
    P(cyl("Antenna", 0.025, 0.80, (0.42, -0.86, 1.25), (math.radians(-12), 0, 0), "chrome", outline=0.012))
    P(ball("AntennaBall", 0.09, (0.42, -0.94, 1.66), "lemon"))
    steering_wheel(P)
    return parts


def build_luxe():
    """Licorice Luxe: long and low, side pods, long nose, a rear wing on struts."""
    parts = []
    P = parts.append
    for sx in (-1, 1):
        wheel(P, f"Rear{sx}", 0.46, 0.21, (sx * 0.94, -0.85, 0.46), 1.22, 0.22)
        wheel(P, f"Front{sx}", 0.32, 0.14, (sx * 0.84, 1.40, 0.32), 1.1, 0.15)
    P(box("Chassis", (1.24, 2.90, 0.34), (0, 0.15, 0.48), "body", bevel=0.16, segs=6, stripe=("white", 0.10), tint="kart"))
    P(box("Nose", (0.78, 0.86, 0.22), (0, 1.86, 0.37), "body", bevel=0.10, segs=5, stripe=("white", 0.10), tint="kart"))
    for sx in (-1, 1):
        P(capsule(f"Pod{sx}", (sx * 0.78, -0.60, 0.52), (sx * 0.78, 0.85, 0.50), 0.19, "body", tint="kart"))
    P(flat_ring("CockpitRim", 0.46, 0.065, (0, -0.12, 0.68), (1.0, 1.25, 1.0), "white"))
    # Rear wing on two struts, with cream end plates.
    P(box("Wing", (1.78, 0.36, 0.08), (0, -1.40, 1.20), "body", bevel=0.03, segs=3, tint="kart"))
    for sx in (-1, 1):
        P(box(f"EndPlate{sx}", (0.06, 0.44, 0.30), (sx * 0.90, -1.40, 1.12), "white", bevel=0.025, segs=3))
        P(cyl(f"Strut{sx}", 0.04, 0.56, (sx * 0.34, -1.36, 0.92), (0, 0, 0), "chrome", outline=0.014))
        P(capsule(f"TailLight{sx}", (sx * 0.22, -1.30, 0.52), (sx * 0.52, -1.28, 0.52), 0.06, "lemon", outline=0.018))
        P(cyl(f"Exhaust{sx}", 0.065, 0.30, (sx * 0.16, -1.32, 0.30), R90X, "chrome", bevel=0.02, outline=0.02))
        P(capsule(f"HeadLight{sx}", (sx * 0.12, 2.27, 0.40), (sx * 0.30, 2.20, 0.40), 0.05, "lemon", outline=0.016))
    steering_wheel(P)
    return parts


BUILDERS = {"tub": build_tub, "scooter": build_scooter, "buggy": build_buggy, "pod": build_pod, "luxe": build_luxe}


def build_rider():
    parts = []
    P = parts.append
    R90X_ = R90X
    # Rider: chibi proportions, big helmet.
    P(ball("Torso", 0.40, SEAT, "aqua", scale=(1.0, 0.85, 1.05)))
    # Left arm on the wheel, right arm up waving a lollipop.
    P(capsule("ArmL", (-0.34, -0.08, 1.24), (-0.22, 0.28, 1.06), 0.11, "aqua"))
    P(capsule("ArmR", (0.34, -0.10, 1.28), (0.70, -0.05, 1.70), 0.11, "aqua"))
    P(ball("Glove", 0.13, (0.74, -0.05, 1.78), "white"))
    P(cyl("LollyStick", 0.03, 0.55, (0.78, -0.05, 2.04), (0, math.radians(-8), 0), "white", outline=0.015))
    P(cyl("Lolly", 0.25, 0.08, (0.82, -0.06, 2.38), R90X_, "lemon", bevel=0.03))
    P(torus("LollySwirl", 0.14, 0.035, (0.82, -0.115, 2.38), R90X_, "body", outline=0.0))
    P(ball("LollyDot", 0.05, (0.82, -0.12, 2.38), "body", outline=0.0))
    P(torus("LollySwirlF", 0.14, 0.035, (0.82, -0.005, 2.38), R90X_, "body", outline=0.0))
    P(ball("LollyDotF", 0.05, (0.82, 0.0, 2.38), "body", outline=0.0))
    # Helmet: mint dome, cream racing stripe front-to-back, pink ear pads, lemon pompom.
    P(ball("Helmet", 0.56, (0, -0.12, 1.80), "mint", scale=(1.0, 0.98, 0.95), stripe=("white", 0.11), tint="helmet"))
    for sx in (-1, 1):
        P(ball(f"EarPad{sx}", 0.17, (sx * 0.55, -0.12, 1.74), "body", scale=(0.55, 1.0, 1.1)))
    P(cyl("PomStem", 0.04, 0.14, (0, -0.12, 2.38), (0, 0, 0), "white", outline=0.0))
    P(ball("Pompom", 0.15, (0, -0.12, 2.50), "lemon"))

    # Face (only seen from the front: menu and game-over heroes). A raised cream window in the
    # helmet, big ink eyes with glints, blush, and two mouths / two eye sets swapped per mood.
    P(ball("Face", 0.36, (0, 0.30, 1.74), "skin", scale=(1.0, 0.45, 0.82)))
    for sx, side in ((-1, "L"), (1, "R")):
        P(ball(f"Eye{side}", 0.08, (sx * 0.13, 0.452, 1.80), "ink", scale=(0.75, 0.35, 1.2), outline=0.0))
        P(ball(f"Glint{side}", 0.026, (sx * 0.13 - 0.018, 0.485, 1.84), "white", outline=0.0))
        P(ball(f"Cheek{side}", 0.06, (sx * 0.22, 0.43, 1.68), "body", scale=(1.2, 0.3, 0.7), outline=0.0))
        for k, ang in (("a", 45), ("b", -45)):
            bpy.ops.mesh.primitive_cube_add(size=1, location=(sx * 0.13, 0.46, 1.80), rotation=(0, math.radians(ang), 0))
            o = bpy.context.active_object
            o.name = f"XEye{side}{k}"
            o.scale = (0.18, 0.03, 0.04)
            P(finish(o, "ink", bevel=0.0, outline=0.0))
    P(ball("Mouth", 0.07, (0, 0.455, 1.64), "ink", scale=(1.0, 0.3, 0.6), outline=0.0))
    P(ball("Tongue", 0.035, (0, 0.472, 1.625), "body", scale=(1.0, 0.3, 0.6), outline=0.0))
    P(torus("MouthO", 0.035, 0.013, (0, 0.455, 1.63), (math.radians(90), 0, 0), "ink", outline=0.0))
    return parts


RIDER_NAMES = set()


def build(body="tub"):
    """The body's parts, then the rider's (the tub kept its original part order: body first)."""
    kart = BUILDERS[body]()
    rider = build_rider()
    RIDER_NAMES.clear()
    RIDER_NAMES.update(o.name for o in rider)
    return kart + rider


def light_and_camera(parts):
    sc = bpy.context.scene
    sun = bpy.data.lights.new("Key", "SUN")
    sun.energy = 3.0
    sun.angle = math.radians(2)
    so = bpy.data.objects.new("Key", sun)
    sc.collection.objects.link(so)
    so.rotation_mode = "QUATERNION"
    # Light from behind the camera, high and to the left: the faces we see are lit, shadows fall right.
    so.rotation_quaternion = Vector((0.55, 0.85, -1.1)).normalized().to_track_quat("-Z", "Y")

    cam_d = bpy.data.cameras.new("Cam")
    cam_d.type = "ORTHO"
    cam = bpy.data.objects.new("Cam", cam_d)
    sc.collection.objects.link(cam)
    sc.camera = cam
    view = drive_view()
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = view.to_track_quat("-Z", "Y")

    # Fit: every body shares one frame (frames.json), so the rider is the same size in all of them.
    right = cam.rotation_quaternion @ Vector((1, 0, 0))
    up = cam.rotation_quaternion @ Vector((0, 1, 0))
    x0, x1, y0, y1 = shared_extents("drive") or extents(parts, cam.rotation_quaternion)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, h = x1 - x0, y1 - y0
    aspect = RENDER_PX[0] / RENDER_PX[1]
    margin = 1.16  # head-room for the waving arm
    # ortho_scale spans the longer side of the frame.
    cam_d.ortho_scale = (max(w / aspect, h) if aspect < 1 else max(w, h * aspect)) * margin
    centre = right * cx + up * cy
    cam.location = centre - view * 20.0
    cam_d.clip_end = 100
    return cam


FRAMES_JSON = os.path.join(os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else os.getcwd(),
                           "frames.json")


def drive_view():
    el = math.radians(CAM_ELEVATION_DEG)
    return Vector((0, math.cos(el), -math.sin(el)))  # camera looks forward (+Y) and down


def extents(parts, quat):
    """(min x, max x, min y, max y) of the parts' evaluated vertices in a camera's right/up axes."""
    dg = bpy.context.evaluated_depsgraph_get()
    right = quat @ Vector((1, 0, 0))
    up = quat @ Vector((0, 1, 0))
    xs, ys = [], []
    for o in parts:
        if o.name not in bpy.data.objects:
            continue
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        for v in me.vertices:
            w = o.matrix_world @ v.co
            xs.append(w.dot(right))
            ys.append(w.dot(up))
        ev.to_mesh_clear()
    return min(xs), max(xs), min(ys), max(ys)


def shared_extents(view):
    import json
    if not os.path.exists(FRAMES_JSON):
        return None
    return tuple(json.load(open(FRAMES_JSON))[view])


def measure_frames():
    """Builds every body, unions their extents per view and writes frames.json."""
    import json
    union = {}
    views = {"drive": drive_view().to_track_quat("-Z", "Y"),
             "hero": Vector(HERO_VIEW).normalized().to_track_quat("-Z", "Y")}
    for body in BODIES:
        reset()
        parts = build(body)
        for name, quat in views.items():
            e = extents(parts, quat)
            u = union.get(name)
            union[name] = e if u is None else (min(u[0], e[0]), max(u[1], e[1]), min(u[2], e[2]), max(u[3], e[3]))
            print(f"[kart3d] {body} {name}: " + ", ".join(f"{v:.3f}" for v in e))
    json.dump({k: [round(v, 4) for v in e] for k, e in union.items()}, open(FRAMES_JSON, "w"), indent=2)
    print("[kart3d] wrote", FRAMES_JSON, union)


def pivot(name, loc, children):
    e = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(e)
    e.location = loc
    bpy.context.view_layer.update()
    for c in children:
        mw = c.matrix_world.copy()
        c.parent = e
        c.matrix_parent_inverse = e.matrix_world.inverted()
        c.matrix_world = mw
    return e


def rig():
    O = bpy.data.objects
    pick = lambda *names: [O[n] for n in names if n in O]
    rigs = {
        "head": pivot("HeadPivot", (0, -0.12, 1.32), pick(
            "Helmet", "EarPad-1", "EarPad1", "PomStem", "Pompom", "Face", "EyeL", "EyeR", "GlintL", "GlintR",
            "CheekL", "CheekR", "XEyeLa", "XEyeLb", "XEyeRa", "XEyeRb", "Mouth", "Tongue", "MouthO")),
        "arm": pivot("ShoulderR", (0.34, -0.10, 1.28), pick("ArmR", "Glove", "LollyStick", "Lolly", "LollySwirl", "LollyDot", "LollySwirlF", "LollyDotF")),
        "wheels": [],
    }
    rigs["lolly"] = pivot("LollyGrip", (0.76, -0.05, 1.80), pick("LollyStick", "Lolly", "LollySwirl", "LollyDot", "LollySwirlF", "LollyDotF"))
    rigs["lolly"].parent = rigs["arm"]
    rigs["lolly"].matrix_parent_inverse = rigs["arm"].matrix_world.inverted()
    for w in [o for o in O if o.name.startswith("Wheel")]:
        suffix = w.name[len("Wheel"):]
        rigs["wheels"].append(pivot(f"Axle{suffix}", w.location.copy(), [w] + pick(f"Hub{suffix}")))
    return rigs


def pose(rigs, t):
    """t in [0, 1): one loop of the idle-drive animation."""
    tau = 2 * math.pi
    head = rigs["head"]
    head.location.z = 1.32 + HEAD_BOB * math.sin(tau * t)
    head.rotation_euler = (math.radians(1.5) * math.sin(tau * t + 1.0), math.radians(HEAD_ROLL_DEG) * math.sin(tau * t), 0)
    rigs["arm"].rotation_euler = (0, math.radians(ARM_WAVE_DEG) * math.sin(tau * t + 0.6), 0)
    rigs["lolly"].rotation_euler = (0, math.radians(LOLLY_WIGGLE_DEG) * math.sin(tau * t + 2.0), 0)
    spin = -tau * TREAD_BANDS_PER_LOOP / TREAD_BANDS * t
    for a in rigs["wheels"]:
        a.rotation_euler = (spin, 0, 0)


def kart_name(body):
    """Sprite name stem of a body's drive loop; the tub keeps the pre-bodies name."""
    return "kart_classic" if body == "tub" else f"kart_{body}"


def hero_name(body, mood):
    return f"hero_{mood}" if body == "tub" else f"hero_{body}_{mood}"


def render_frames(out_dir, rigs, body="tub", frames=None):
    os.makedirs(out_dir, exist_ok=True)
    paths = []
    for i in range(frames or FRAMES):
        pose(rigs, i / FRAMES)
        path = os.path.join(out_dir, f"{kart_name(body)}_{PASS}_{i:02d}.png")
        bpy.context.scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    pose(rigs, 0.0)
    return paths


def set_mood(mood):
    """happy: round eyes + open smile.  dizzy: X eyes + little 'o' mouth."""
    O = bpy.data.objects
    dizzy = mood == "dizzy"
    for n in ("EyeL", "EyeR", "GlintL", "GlintR", "Mouth", "Tongue"):
        if n in O:
            O[n].hide_render = O[n].hide_viewport = dizzy
    for n in ("XEyeLa", "XEyeLb", "XEyeRa", "XEyeRb", "MouthO"):
        if n in O:
            O[n].hide_render = O[n].hide_viewport = not dizzy


# --- Hero loops (menu = happy, game over = dizzy), three-quarter front view ---------------------
HERO_FRAMES = 24              # 2 s at 12 fps
HERO_PX = (1152, 1056)        # 2x of the 576x528 UI hero
HERO_VIEW = (-0.42, -1.0, -0.36)   # camera looks from front-right, a little above
HERO_WAVE_DEG = 20.0
HERO_LIGHT = (-0.75, -1.0, -1.1)   # key light for the front view: from over the camera's shoulder
HERO_BOUNCE = 0.03
BLINK_FRAMES = (18, 19)


def hero_camera(parts):
    sc = bpy.context.scene
    cam_d = bpy.data.cameras.new("HeroCam")
    cam_d.type = "ORTHO"
    cam = bpy.data.objects.new("HeroCam", cam_d)
    sc.collection.objects.link(cam)
    view = Vector(HERO_VIEW).normalized()
    cam.rotation_mode = "QUATERNION"
    cam.rotation_quaternion = view.to_track_quat("-Z", "Y")
    right = cam.rotation_quaternion @ Vector((1, 0, 0))
    up = cam.rotation_quaternion @ Vector((0, 1, 0))
    x0, x1, y0, y1 = shared_extents("hero") or extents(parts, cam.rotation_quaternion)
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w, h = x1 - x0, y1 - y0
    aspect = HERO_PX[0] / HERO_PX[1]
    cam_d.ortho_scale = (max(w / aspect, h) if aspect < 1 else max(w, h * aspect)) * 1.22
    cam.location = right * cx + up * cy - view * 20.0
    cam_d.clip_end = 100
    cam["base"] = list(cam.location)
    return cam


def pose_hero(rigs, cam, i, mood, fixed=False):
    """fixed=True (layered heroes): the camera never moves; the hop and the roll are done in the UI."""
    tau = 2 * math.pi
    t = i / HERO_FRAMES
    up = cam.rotation_quaternion @ Vector((0, 1, 0))
    fwd = cam.rotation_quaternion @ Vector((0, 0, -1))
    base = Vector(cam["base"])
    head = rigs["head"]
    O = bpy.data.objects
    if mood == "happy":
        w = 2 * tau * t                                    # two bob / wave cycles per loop
        if not fixed:
            cam.location = base - up * HERO_BOUNCE * abs(math.sin(w))  # kart hops = camera dips
            cam.rotation_quaternion = Vector(HERO_VIEW).normalized().to_track_quat("-Z", "Y")
        head.location.z = 1.32 + HEAD_BOB * math.sin(w)
        head.rotation_euler = (0, math.radians(HEAD_ROLL_DEG) * math.sin(w), math.radians(4) * math.sin(w * 0.5))
        rigs["arm"].rotation_euler = (0, math.radians(HERO_WAVE_DEG) * math.sin(w + 0.6), 0)
        rigs["lolly"].rotation_euler = (0, math.radians(LOLLY_WIGGLE_DEG) * math.sin(w + 2.0), 0)
        spin = -tau * 6 / TREAD_BANDS * t
        for a in rigs["wheels"]:
            a.rotation_euler = (spin, 0, 0)
        blink = i in BLINK_FRAMES
        for n in ("EyeL", "EyeR"):
            O[n].scale = (1, 1, 0.15 if blink else 1)
        for n in ("GlintL", "GlintR"):
            O[n].hide_render = blink
    else:
        w = tau * t
        roll = math.radians(7) + math.radians(3) * math.sin(w)          # kart slumped on one side
        q = Vector(HERO_VIEW).normalized().to_track_quat("-Z", "Y")
        from mathutils import Quaternion
        if not fixed:
            cam.rotation_quaternion = Quaternion(fwd, roll) @ q
            cam.location = base
        head.location.z = 1.28
        head.rotation_euler = (math.radians(7) * math.sin(w), math.radians(7) * math.cos(w), math.radians(5) * math.sin(w))
        rigs["arm"].rotation_euler = (0, math.radians(62) + math.radians(5) * math.sin(w + 1.0), 0)
        rigs["lolly"].rotation_euler = (0, math.radians(35) + math.radians(8) * math.sin(w + 2.0), 0)
        for a in rigs["wheels"]:
            a.rotation_euler = (0, 0, 0)
        for n in ("EyeL", "EyeR"):
            O[n].scale = (1, 1, 1)


def render_hero(out_dir, rigs, parts, mood, body="tub", frames=None):
    sc = bpy.context.scene
    game_cam = sc.camera
    cam = bpy.data.objects.get("HeroCam") or hero_camera(parts)
    sc.camera = cam
    rx, ry = sc.render.resolution_x, sc.render.resolution_y
    sc.render.resolution_x, sc.render.resolution_y = HERO_PX
    set_mood(mood)
    key = bpy.data.objects["Key"]
    key_rot = key.rotation_quaternion.copy()
    key.rotation_quaternion = Vector(HERO_LIGHT).normalized().to_track_quat("-Z", "Y")
    os.makedirs(out_dir, exist_ok=True)
    paths = []
    for i in range(frames or HERO_FRAMES):
        pose_hero(rigs, cam, i, mood)
        path = os.path.join(out_dir, f"{hero_name(body, mood)}_{PASS}_{i:02d}.png")
        sc.render.filepath = path
        bpy.ops.render.render(write_still=True)
        paths.append(path)
    set_mood("happy")
    pose(rigs, 0.0)
    for n in ("EyeL", "EyeR"):
        bpy.data.objects[n].scale = (1, 1, 1)
    sc.render.resolution_x, sc.render.resolution_y = rx, ry
    sc.camera = game_cam
    key.rotation_quaternion = key_rot
    return paths


# --- Layered heroes ------------------------------------------------------------------------------
# One driver loop per mood, shared by every body, plus per body: one still of the kart (the back
# layer; the front layer is cut from it in finish_sprite.py) and a few occlusion samples, which
# are the rider rendered with the kart as a holdout. Rider coverage minus that = where the kart
# hides the rider = where the kart's front layer goes.
OCCLUSION_FRAMES = (0, 4, 8, 12, 16, 20)


def hero_setup(body):
    reset()
    parts = build(body)
    light_and_camera(parts)
    rigs = rig()
    sc = bpy.context.scene
    cam = hero_camera(parts)
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = HERO_PX
    key = bpy.data.objects["Key"]
    key.rotation_quaternion = Vector(HERO_LIGHT).normalized().to_track_quat("-Z", "Y")
    set_mood("happy")
    pose(rigs, 0.0)
    rider = [o for o in parts if o.name in RIDER_NAMES]
    kart = [o for o in parts if o.name not in RIDER_NAMES]
    return rigs, cam, rider, kart


def shoot(out_dir, name):
    path = os.path.join(out_dir, name + ".png")
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    return path


def render_hero_layers(out_dir, body, passes, driver=False, frames=None, moods=("happy", "dizzy")):
    global PASS
    os.makedirs(out_dir, exist_ok=True)
    for which in passes:
        PASS = which
        rigs, cam, rider, kart = hero_setup(body)
        # Back layer: the kart alone (wheels at rest).
        for o in rider:
            o.hide_render = True
        print("[kart3d] wrote", shoot(out_dir, f"hero_{body}_body_{PASS}"))
        for o in rider:
            o.hide_render = False
        set_mood("happy")   # un-hiding the rider showed both faces; put the happy one back
        # Shared driver loops: the rider alone.
        if driver:
            for o in kart:
                o.hide_render = True
            for mood in moods:
                set_mood(mood)
                for i in range(frames or HERO_FRAMES):
                    pose_hero(rigs, cam, i, mood, fixed=True)
                    shoot(out_dir, f"hero_driver_{mood}_{PASS}_{i:02d}")
                set_mood("happy")
                for n in ("EyeL", "EyeR"):
                    bpy.data.objects[n].scale = (1, 1, 1)
                print("[kart3d] wrote driver", mood, PASS)
            for o in kart:
                o.hide_render = False
        # Occlusion samples (raw only): the rider with the kart as a holdout. First a full frame
        # (rider + kart, happy frame 0), which finish_sprite.py checks the stacked layers against.
        if PASS == "raw":
            pose_hero(rigs, cam, 0, "happy", fixed=True)
            shoot(out_dir, f"hero_{body}_full_{PASS}")
            bpy.context.scene.eevee.taa_render_samples = 16
            for o in kart:
                mats = o.data.materials
                mats[0] = holdout_mat()
                if len(mats) > 1:
                    mats[1] = holdout_mat(outline=True)
            for mood in moods:
                set_mood(mood)
                for i in OCCLUSION_FRAMES:
                    pose_hero(rigs, cam, i, mood, fixed=True)
                    shoot(out_dir, f"hero_{body}_occl_{mood}_{i:02d}")
                set_mood("happy")
                for n in ("EyeL", "EyeR"):
                    bpy.data.objects[n].scale = (1, 1, 1)
            print("[kart3d] wrote occlusion", body)


def main(do_render=True, passes=PASSES, body="tub", frames=None, moods=("happy", "dizzy")):
    global PASS
    rigs = parts = None
    for which in passes:
        PASS = which
        reset()
        parts = build(body)
        light_and_camera(parts)
        rigs = rig()
        set_mood("happy")
        if not do_render:
            continue
        out = args_out()
        for p in render_frames(out, rigs, body, frames):
            print("[kart3d] wrote", p)
        for mood in moods:
            render_hero(out, rigs, parts, mood, body, frames)
            print("[kart3d] wrote hero", mood, PASS)
    return rigs, parts


def arg(flag, default=None):
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return argv[argv.index(flag) + 1] if flag in argv else default


def args_passes():
    v = arg("--passes")
    return tuple(v.split(",")) if v else PASSES


if __name__ == "__main__" and "--measure" in sys.argv:
    measure_frames()
elif __name__ == "__main__" and "--hero-layers" in sys.argv:
    # --body X [--driver]: the kart still + occlusion samples, and with --driver the shared loops.
    render_hero_layers(args_out(), arg("--body", "tub"), args_passes(), driver="--driver" in sys.argv,
                       frames=int(arg("--frames", 0)) or None)
elif __name__ == "__main__":
    # --body tub|scooter|buggy|pod|luxe   --frames N (first N frames only, for previews)
    # --moods happy,dizzy
    main(do_render="--no-render" not in sys.argv, passes=args_passes(), body=arg("--body", "tub"),
         frames=int(arg("--frames", 0)) or None, moods=tuple(m for m in arg("--moods", "happy,dizzy").split(",") if m))
