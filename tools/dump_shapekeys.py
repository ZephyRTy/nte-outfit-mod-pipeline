# -*- coding: utf-8 -*-
"""导出指定 FBX 的全部形态键名称与每个键的最大位移（cm）。
用法： blender -b --factory-startup --python dump_shapekeys.py -- <in.fbx> <out.txt>
"""
import bpy
import sys
import numpy as np

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]
src, out = argv[0], argv[1]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, automatic_bone_orientation=False)
obj = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data.shape_keys)
kbs = obj.data.shape_keys.key_blocks
base = np.array([v.co for v in kbs[0].data], dtype=np.float32)
lines = []
lines.append("FILE %s" % src)
lines.append("KEYS %d VERTS %d" % (len(kbs), len(base)))
for kb in kbs:
    arr = np.array([v.co for v in kb.data], dtype=np.float32)
    d = np.linalg.norm(arr - base, axis=1)
    lines.append("%s\t%.4f\t%.4f" % (kb.name, float(d.max()), float(d.mean())))
with open(out, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("DUMPED", out, len(kbs))
