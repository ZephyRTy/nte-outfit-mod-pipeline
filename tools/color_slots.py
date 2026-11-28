# -*- coding: utf-8 -*-
"""按 SKIN7 的目标材质槽着色渲染，用于确认每个部件落在哪个槽。
用法：blender --background --python color_slots.py -- <out.png>
"""
import bpy
import math
import os
import sys

BLEND = r"D:\project\mod\work\rigged_outfit\Akane_Straps_Hotpants.blend"
MESH_NAME = 'Akane_Fashion3_Straps_Hotpants'

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]
out = argv[0] if argv else r"D:\project\mod\work\island_render\slots.png"

bpy.ops.wm.open_mainfile(filepath=BLEND)
mesh = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name == MESH_NAME)
me = mesh.data

SLOT_NAMES = ["hair2", "shadow", "face", "lash", "eyes", "light", "hair1",
              "cloth1(body)", "shoe", "strap", "denim", "metal", "bow"]
COLORS = [
    (0.95, 0.85, 0.35, 1),  # 0 hair2 黄
    (0.2, 0.25, 0.3, 1),    # 1 shadow 深灰
    (1.0, 0.75, 0.65, 1),   # 2 face 肤色
    (0.3, 0.15, 0.15, 1),   # 3 lash
    (0.2, 0.4, 0.8, 1),     # 4 eyes 蓝
    (1, 1, 1, 1),           # 5 light 白
    (0.85, 0.8, 0.4, 1),    # 6 hair1 浅黄
    (0.9, 0.55, 0.45, 1),   # 7 body 皮肤
    (0.95, 0.95, 0.95, 1),  # 8 shoe 白
    (0.05, 0.05, 0.05, 1),  # 9 strap 黑
    (0.1, 0.2, 0.6, 1),     # 10 denim 蓝
    (0.7, 0.7, 0.75, 1),    # 11 metal 银
    (0.5, 0.0, 0.5, 1),     # 12 bow 紫
]


def map_slot(name):
    if name.startswith("Akane_Straps_Sneaker"):
        return 8
    if name.startswith("Akane_Straps_Black_Webbing"):
        return 9
    if name.startswith("Akane_Straps_Denim"):
        return 10
    if name.startswith("Akane_Straps_Buckle"):
        return 11
    if name.startswith("NTE_SW_118e"):
        return 12
    if name.startswith("MI_player_057_Akane_fashion3_a"):
        return 7
    if name.startswith("NTE_SW_9166"):
        return 7
    table = {
        "MaterialSlot_0": 0,
        "eye_bantou": 1,
        "MI_player_057_Akane_face_new": 2,
        "MI_player_057_Akane_eyelash": 3,
        "MI_player_057_Akane_eyes": 4,
        "MI_player_057_Akane_gaoguang": 5,
        "MI_player_057_Akane_hair1": 6,
    }
    return table.get(name, 7)


new_mats = []
for i, c in enumerate(COLORS):
    m = bpy.data.materials.new("SLOT_%d_%s" % (i, SLOT_NAMES[i]))
    m.diffuse_color = c
    new_mats.append(m)

cur_names = [m.name for m in me.materials]
# 先记录每个面原来的材质名（清空材质槽会重置 material_index，必须先存）
poly_names = [cur_names[p.material_index] if p.material_index < len(cur_names) else "" for p in me.polygons]
me.materials.clear()
for m in new_mats:
    me.materials.append(m)
for p, old in zip(me.polygons, poly_names):
    p.material_index = map_slot(old)

scene = bpy.context.scene
cam = bpy.data.objects.get("RENDER_CAM")
if cam is None:
    cd = bpy.data.cameras.new("RENDER_CAM"); cam = bpy.data.objects.new("RENDER_CAM", cd)
    scene.collection.objects.link(cam)
cam.location = (0, -420, 100); cam.rotation_euler = (math.radians(90), 0, 0)
cam.data.lens = 50
scene.camera = cam
if not any(o.type == 'LIGHT' for o in scene.objects):
    l = bpy.data.lights.new("Sun", type='SUN'); l.energy = 3.0
    lo = bpy.data.objects.new("Sun", l); lo.rotation_euler = (math.radians(45), 0, math.radians(30))
    scene.collection.objects.link(lo)
scene.render.engine = 'BLENDER_WORKBENCH'
scene.display.shading.color_type = 'MATERIAL'
scene.render.resolution_x = 520; scene.render.resolution_y = 780
scene.render.filepath = out
bpy.ops.render.render(write_still=True)
print("SLOT_RENDER_DONE", out)
