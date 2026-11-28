# -*- coding: utf-8 -*-
"""校验 skingltf 导出的 glTF：骨架 / 蒙皮 / 顶点组 / 摆姿势变形。

用法:
  blender -b -P verify_gltf_rig.py -- <file.gltf> <outdir> [tag]
输出:
  <outdir>/<tag>_rest.png      静止姿势
  <outdir>/<tag>_posed.png     摆姿势（抬臂/屈膝）
  <outdir>/<tag>_report.txt    结构核对
"""
import os
import re
import sys
import math

import bpy
import mathutils

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]

gltf = argv[0]
out_dir = argv[1] if len(argv) > 1 else os.path.dirname(gltf)
tag = argv[2] if len(argv) > 2 else os.path.splitext(os.path.basename(gltf))[0]
os.makedirs(out_dir, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
# guess_original_bind_pose 会从逆绑定矩阵反推骨骼位置，辅助骨会被放错；
# 我们的 glTF 里骨骼节点矩阵就是真绑定姿势，因此关闭它。
try:
    bpy.ops.import_scene.gltf(filepath=gltf, guess_original_bind_pose=False)
except TypeError:
    bpy.ops.import_scene.gltf(filepath=gltf)

arms = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']
# glTF 导入器会额外创建一个 Icosphere 作为骨骼显示形状，按「是否绑定到骨架」过滤
meshes = [o for o in bpy.context.scene.objects
          if o.type == 'MESH' and o.parent is not None and o.parent.type == 'ARMATURE']
if not meshes:
    meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
lines = []
lines.append("objects: armatures=%d meshes=%d" % (len(arms), len(meshes)))
if not arms:
    lines.append("!! 没有骨架，蒙皮导入失败")
    open(os.path.join(out_dir, tag + "_report.txt"), "w", encoding="utf-8").write("\n".join(lines))
    raise SystemExit("no armature")

arm = arms[0]
bones = arm.data.bones
lines.append("bones=%d" % len(bones))
total_v = 0
for m in meshes:
    total_v += len(m.data.vertices)
    lines.append("mesh '%s' verts=%d polys=%d vgroups=%d materials=%d" %
                 (m.name, len(m.data.vertices), len(m.data.polygons), len(m.vertex_groups), len(m.data.materials)))
lines.append("total verts=%d" % total_v)

# 权重抽查：每个顶点的影响数与权重和
import random
random.seed(0)
bad_sum = 0
max_inf = 0
checked = 0
for m in meshes:
    vs = list(m.data.vertices)
    sample = vs if len(vs) <= 3000 else random.sample(vs, 3000)
    for v in sample:
        s = sum(g.weight for g in v.groups)
        checked += 1
        max_inf = max(max_inf, len(v.groups))
        if abs(s - 1.0) > 0.02:
            bad_sum += 1
lines.append("weight check: sampled=%d badsum=%d max_influences=%d" % (checked, bad_sum, max_inf))

names = [b.name for b in bones]
lines.append("bone names sample: " + ", ".join(names[:12]))
lines.append("bone names tail: " + ", ".join(names[-8:]))

# 找可摆的骨（跳过 twist/roll/helper 这类辅助骨，否则摆错骨会产生假性拉伸）
BONE_EXCLUDE = ("twist", "roll", "helper", "ik_", "_ik", "nub", "dummy")


def find_bone(pat):
    rx = re.compile(pat, re.I)
    hits = [b for b in bones if rx.search(b.name) and not any(e in b.name.lower() for e in BONE_EXCLUDE)]
    if not hits:
        return None
    hits.sort(key=lambda b: (0 if b.name.lower().startswith("bip001") else 1, len(b.name)))
    return hits[0]

upper = find_bone(r"upperarm.*(_l$|\.l$|_left)") or find_bone(r"upperarm") or find_bone(r"shoulder")
thigh = find_bone(r"thigh.*(_l$|\.l$|_left)") or find_bone(r"thigh") or find_bone(r"upperleg")
lines.append("pose test bones: upperarm=%s thigh=%s" % (upper.name if upper else None, thigh.name if thigh else None))

scene = bpy.context.scene
try:
    scene.render.engine = 'BLENDER_EEVEE_NEXT'
except Exception:
    scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x = 900
scene.render.resolution_y = 1200
scene.view_settings.view_transform = 'Standard'

world = bpy.data.worlds.new("W")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs[0].default_value = (0.10, 0.10, 0.11, 1)
bpy.context.scene.world = world


def add_sun(name, rot, energy):
    d = bpy.data.lights.new(name, type='SUN')
    d.energy = energy
    o = bpy.data.objects.new(name, d)
    o.rotation_euler = rot
    bpy.context.collection.objects.link(o)


add_sun("key", (math.radians(55), 0, math.radians(35)), 4.0)
add_sun("fill", (math.radians(60), 0, math.radians(-120)), 2.0)
add_sun("rim", (math.radians(105), 0, math.radians(180)), 2.5)


def world_bbox():
    mn = mathutils.Vector((1e9, 1e9, 1e9))
    mx = mathutils.Vector((-1e9, -1e9, -1e9))
    bpy.context.view_layer.update()
    for m in meshes:
        for c in m.bound_box:
            w = m.matrix_world @ mathutils.Vector(c)
            for i in range(3):
                mn[i] = min(mn[i], w[i])
                mx[i] = max(mx[i], w[i])
    return mn, mx


mn, mx = world_bbox()
center = (mn + mx) * 0.5
height = max((mx - mn).z, 1.0)
lines.append("bbox min=(%.2f,%.2f,%.2f) max=(%.2f,%.2f,%.2f)" % (mn.x, mn.y, mn.z, mx.x, mx.y, mx.z))

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 55
cam = bpy.data.objects.new("Cam", cam_data)
bpy.context.collection.objects.link(cam)
scene.camera = cam
target = center + mathutils.Vector((0, 0, height * 0.02))
cam.location = target + mathutils.Vector((0.55, -1.0, 0.05)).normalized() * height * 1.6
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()


def render(path):
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    print("RENDER", path)


render(os.path.join(out_dir, tag + "_rest.png"))

def evaluated_coords(obj):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(dg)
    me = ev.to_mesh()
    co = [v.co.copy() for v in me.vertices]
    edges = [(e.vertices[0], e.vertices[1]) for e in me.edges]
    ev.to_mesh_clear()
    return co, edges


def edge_lengths(co, edges):
    out = []
    for a, b in edges:
        d = co[a] - co[b]
        out.append(d.length)
    return out


rest_co, edges = evaluated_coords(meshes[0])
rest_len = edge_lengths(rest_co, edges)

# 摆姿势：抬右臂 + 抬左腿
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
posed = 0
if upper is not None:
    pb = arm.pose.bones[upper.name]
    pb.rotation_mode = 'XYZ'
    pb.rotation_euler = (math.radians(-70), 0, 0)
    posed += 1
if thigh is not None:
    pb = arm.pose.bones[thigh.name]
    pb.rotation_mode = 'XYZ'
    pb.rotation_euler = (math.radians(-55), 0, 0)
    posed += 1
bpy.ops.object.mode_set(mode='OBJECT')
bpy.context.view_layer.update()
lines.append("posed bones=%d" % posed)

# 变形质量：边长比（权重若有跨骨污染，会出现极端拉伸）
posed_co, edges2 = evaluated_coords(meshes[0])
posed_len = edge_lengths(posed_co, edges2)
ratios = []
elong = []
for a, b in zip(rest_len, posed_len):
    if a > 0.5:  # 忽略退化短边（比值会被极小分母放大，无意义）
        ratios.append(b / a)
        elong.append(b - a)
ratios.sort()
elong.sort()


def pct(arr, p):
    if not arr:
        return 0.0
    i = min(len(arr) - 1, max(0, int(len(arr) * p)))
    return arr[i]


lines.append("edge stretch (edges > 0.5cm, n=%d): p50=%.3f p99=%.3f p999=%.3f max=%.3f" %
             (len(ratios), pct(ratios, 0.50), pct(ratios, 0.99), pct(ratios, 0.999), ratios[-1] if ratios else 0))
lines.append("edge elongation cm: p99=%.2f max=%.2f  (good skinning keeps p99 < 1.0cm)" %
             (pct(elong, 0.99), elong[-1] if elong else 0))

# 位移最大的顶点：定位异常绑定
disp = []
for i in range(min(len(rest_co), len(posed_co))):
    disp.append(((posed_co[i] - rest_co[i]).length, i))
disp.sort(reverse=True)
mesh0 = meshes[0]
vg = mesh0.vertex_groups
lines.append("top displacement vertices:")
for d, i in disp[:5]:
    v = mesh0.data.vertices[i]
    gl = sorted([(vg[g.group].name, round(g.weight, 3)) for g in v.groups], key=lambda x: -x[1])[:4]
    extra = ""
    if gl:
        bn = gl[0][0]
        db = arm.data.bones.get(bn)
        pb = arm.pose.bones.get(bn)
        if db is not None and pb is not None:
            extra = " | rest_head=(%.1f,%.1f,%.1f) posed_head=(%.1f,%.1f,%.1f) len=%.1f scale=(%.3f,%.3f,%.3f)" % (
                db.head_local.x, db.head_local.y, db.head_local.z,
                pb.head.x, pb.head.y, pb.head.z, db.length,
                db.matrix_local.to_scale().x, db.matrix_local.to_scale().y, db.matrix_local.to_scale().z)
    lines.append("  v%d moved %.1fcm  pos=(%.1f,%.1f,%.1f)  bones=%s%s" %
                 (i, d, rest_co[i].x, rest_co[i].y, rest_co[i].z, gl, extra))

# 变形检查：与静止姿势比较包围盒是否变化（说明蒙皮生效）
mn2, mx2 = world_bbox()
lines.append("posed bbox min=(%.2f,%.2f,%.2f) max=(%.2f,%.2f,%.2f)" % (mn2.x, mn2.y, mn2.z, mx2.x, mx2.y, mx2.z))
delta = max(abs(mn2.x - mn.x), abs(mn2.y - mn.y), abs(mx2.x - mx.x), abs(mx2.y - mx.y))
lines.append("bbox delta after posing = %.2f cm  (%s)" % (delta, "蒙皮生效" if delta > 0.5 else "!! 蒙皮未生效"))

render(os.path.join(out_dir, tag + "_posed.png"))

with open(os.path.join(out_dir, tag + "_report.txt"), "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("\n".join(lines))
