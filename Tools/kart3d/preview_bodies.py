"""
All five kart bodies side by side in one scene, saved as a .blend to look around in Blender.

    blender --background --factory-startup --python Tools/kart3d/preview_bodies.py -- --out <file.blend>
"""
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_kart as K  # noqa: E402

SPACING = 3.2   # metres between kart centres

K.PASS = "raw"
K.reset()
for i, body in enumerate(K.BODIES):
    before = set(bpy.data.objects)
    K.build(body)
    root = bpy.data.objects.new(f"Kart_{body}", None)
    bpy.context.scene.collection.objects.link(root)
    root.location = ((i - (len(K.BODIES) - 1) / 2) * SPACING, 0, 0)
    for o in set(bpy.data.objects) - before - {root}:
        o.parent = root
K.light_and_camera([o for o in bpy.data.objects if o.type == "MESH"])
out = K.arg("--out", os.path.join(os.path.dirname(os.path.abspath(__file__)), "out", "kart_bodies.blend"))
bpy.ops.wm.save_as_mainfile(filepath=out)
print("[kart3d] saved", out)
