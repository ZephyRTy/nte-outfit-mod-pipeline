# -*- coding: utf-8 -*-
"""Report mesh/material/morph inventory for a clean FBX baseline."""
import bpy
import sys
from collections import Counter

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]
path = argv[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path, automatic_bone_orientation=False)
print("FILE", path)
for obj in [o for o in bpy.context.scene.objects if o.type == 'MESH']:
    me = obj.data
    slots = [m.name if m else "<none>" for m in me.materials]
    counts = Counter(p.material_index for p in me.polygons)
    print("MESH", obj.name, "verts", len(me.vertices), "faces", len(me.polygons))
    print("SLOTS", len(slots), [(i, s, counts.get(i, 0)) for i, s in enumerate(slots)])
    print("SHAPE_KEYS", len(me.shape_keys.key_blocks) if me.shape_keys else 0)
    print("VERTEX_GROUPS", len(obj.vertex_groups), [g.name for g in obj.vertex_groups[:12]])
print("ARMATURES", [(o.name, len(o.data.bones)) for o in bpy.context.scene.objects if o.type == 'ARMATURE'])
print("BASELINE_INSPECTION_DONE")
