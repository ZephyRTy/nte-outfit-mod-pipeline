# -*- coding: utf-8 -*-
"""只量身体皮肤岛（材质槽 body_slot）在各高度的 X/Y 宽度，用来对位衣服。

用法: blender -b -P measure_body.py -- <body.fbx> [body_slot] [z_lo] [z_hi]
"""
import bpy
import sys

import numpy as np

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]
body_fbx = argv[0]
slot = int(argv[1]) if len(argv) > 1 else 7
z_lo = float(argv[2]) if len(argv) > 2 else 70.0
z_hi = float(argv[3]) if len(argv) > 3 else 145.0

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=body_fbx, automatic_bone_orientation=False)
body = next(o for o in bpy.context.scene.objects if o.type == 'MESH')
me = body.data
n = len(me.vertices)
co = np.empty(n * 3, dtype=np.float32)
me.vertices.foreach_get("co", co)
co = co.reshape(-1, 3)
# 该材质槽涉及的顶点
used = set()
for p in me.polygons:
    if p.material_index == slot:
        used.update(p.vertices)
idx = np.array(sorted(used), dtype=np.int64)
print("BODY slot=%d verts=%d (total %d)" % (slot, len(idx), n))
sel = co[idx]
print("bbox X[%.2f,%.2f] Y[%.2f,%.2f] Z[%.2f,%.2f]" % (
    sel[:, 0].min(), sel[:, 0].max(), sel[:, 1].min(), sel[:, 1].max(), sel[:, 2].min(), sel[:, 2].max()))
print(" Zc      Xwidth  Ywidth  Xmin  Xmax  Ymin  Ymax  n")
z = sel[:, 2]
for zz in np.arange(z_lo, z_hi, 2.0):
    m = (z >= zz) & (z < zz + 2.0)
    if m.sum() < 6:
        continue
    s = sel[m]
    print("%5.1f   %6.2f  %6.2f  %6.2f %6.2f  %6.2f %6.2f  %d" % (
        zz + 1.0, s[:, 0].max() - s[:, 0].min(), s[:, 1].max() - s[:, 1].min(),
        s[:, 0].min(), s[:, 0].max(), s[:, 1].min(), s[:, 1].max(), m.sum()))
print("MEASURE_BODY_DONE")
