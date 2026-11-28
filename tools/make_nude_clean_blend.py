# -*- coding: utf-8 -*-
"""从 Akane_Straps_Hotpants.blend 恢复干净裸模：
1) 删除全部自制服装与原 mod 残留服装/头饰，只保留身体主岛、腿部、头/脸/发/眼
2) 重建标准 8 材质槽（0-6 头脸发，7 cloth1 身体+腿）并清理孤立顶点与未用材质
3) 在 index 1 插入 MORPH_DUMMY 保护第一个有效形态键（look_U）不被 FBX 导出丢弃
4) 保存干净裸模工程 work\\rigged_outfit\\Akane_Nude_Base.blend
5) 导出裸模 FBX work\\variants\\nude_body_morph_v2.fbx（用于下一步 prune_morphs.py）
"""
import os
import bpy
import bmesh
from collections import Counter

SRC_BLEND = r"D:\project\mod\work\rigged_outfit\Akane_Straps_Hotpants.blend"
MESH_NAME = "Akane_Fashion3_Straps_Hotpants"
OUT_BLEND = r"D:\project\mod\work\rigged_outfit\Akane_Nude_Base.blend"
OUT_FBX = r"D:\project\mod\work\variants\nude_body_morph_v2.fbx"

bpy.ops.wm.open_mainfile(filepath=SRC_BLEND)
mesh = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.name == MESH_NAME)
arm = mesh.find_armature()
me = mesh.data
print("INIT verts", len(me.vertices), "polys", len(me.polygons),
      "shape_keys", len(me.shape_keys.key_blocks) if me.shape_keys else 0)

# 1) 删除自制服装 + 原 mod 残留服装/头饰
KILL_PREFIX = ("Akane_Straps_", "MI_player_057_Akane_fashion3_b", "NTE_SW_118e")
bm = bmesh.new()
bm.from_mesh(me)
bm.faces.ensure_lookup_table()
dead = [
    f for f in bm.faces
    if (f.material_index < len(me.materials)
        and me.materials[f.material_index]
        and me.materials[f.material_index].name.startswith(KILL_PREFIX))
]
print("KILL_GARMENT_FACES", len(dead))
bmesh.ops.delete(bm, geom=dead, context='FACES')
bm.to_mesh(me)
bm.free()
me.update()

# 2) fashion3_a 中只保留最大 X 跨度的"躯干+手臂"身体主岛
BODY_MAT = "MI_player_057_Akane_fashion3_a"
bm = bmesh.new()
bm.from_mesh(me)
bm.verts.ensure_lookup_table()
bm.faces.ensure_lookup_table()
body_verts = set()
for f in bm.faces:
    nm = me.materials[f.material_index].name if (f.material_index < len(me.materials) and me.materials[f.material_index]) else ""
    if nm.startswith(BODY_MAT):
        body_verts.update(v.index for v in f.verts)

seen = set()
islands = []
for v in bm.verts:
    if v.index not in body_verts or v.index in seen:
        continue
    st = [v]
    comp = set()
    seen.add(v.index)
    while st:
        cur = st.pop()
        comp.add(cur.index)
        for e in cur.link_edges:
            o2 = e.other_vert(cur)
            if o2.index in body_verts and o2.index not in seen:
                seen.add(o2.index)
                st.append(o2)
    xs = [bm.verts[i].co.x for i in comp]
    islands.append((max(xs) - min(xs), len(comp), comp))

islands.sort(key=lambda t: -t[0])
drop = set()
for dx, n, comp in islands[1:]:
    drop |= comp
drop_faces = [
    f for f in bm.faces
    if (f.material_index < len(me.materials)
        and me.materials[f.material_index]
        and me.materials[f.material_index].name.startswith(BODY_MAT))
    and any(v.index in drop for v in f.verts)
]
print("DROP_ISLAND_FACES", len(drop_faces), "islands", [(round(a, 1), b) for a, b, _ in islands])
bmesh.ops.delete(bm, geom=drop_faces, context='FACES')
bm.to_mesh(me)
bm.free()
me.update()

# 3) 清理孤立点
bpy.context.view_layer.objects.active = mesh
mesh.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.delete_loose()
bpy.ops.object.mode_set(mode='OBJECT')

# 4) 重建 8 个标准材质槽
TARGET = [
    "player_057_Akane_hair_02",
    "shadowglass",
    "face",
    " eyelash",
    "eyes",
    "eyelight",
    "player_057_Akane_hair_01",
    "cloth1",
]


def map_slot(name):
    if name.startswith("MI_player_057_Akane_fashion3_a"):
        return 7
    if name.startswith("NTE_SW_9166"):
        return 7
    t = {
        "MaterialSlot_0": 0,
        "eye_bantou": 1,
        "MI_player_057_Akane_face_new": 2,
        "MI_player_057_Akane_eyelash": 3,
        "MI_player_057_Akane_eyes": 4,
        "MI_player_057_Akane_gaoguang": 5,
        "MI_player_057_Akane_hair1": 6,
    }
    return t.get(name, 7)


cur = [m.name if m else "" for m in me.materials]
polymap = [map_slot(cur[p.material_index] if p.material_index < len(cur) else "") for p in me.polygons]
existing = {m.name: m for m in bpy.data.materials}
tmats = []
for n in TARGET:
    if n not in existing:
        existing[n] = bpy.data.materials.new(n)
    tmats.append(existing[n])
me.materials.clear()
for m in tmats:
    me.materials.append(m)
for p, i in zip(me.polygons, polymap):
    p.material_index = i

cnt = Counter(p.material_index for p in me.polygons)
for i, n in enumerate(TARGET):
    print("  SLOT %d %-28s faces=%d" % (i, n, cnt.get(i, 0)))

# 5) 插入 MORPH_DUMMY 到 index 1，防止 FBX 导出丢弃第 1 个形态键（look_U）
if me.shape_keys and len(me.shape_keys.key_blocks) > 1:
    if me.shape_keys.key_blocks.find("MORPH_DUMMY") < 0:
        mesh.active_shape_key_index = 0
        mesh.shape_key_add(name="MORPH_DUMMY", from_mix=False)
    cur_idx = me.shape_keys.key_blocks.find("MORPH_DUMMY")
    guard = 0
    while cur_idx > 1 and guard < 200:
        mesh.active_shape_key_index = cur_idx
        bpy.ops.object.shape_key_move(type='UP')
        cur_idx = me.shape_keys.key_blocks.find("MORPH_DUMMY")
        guard += 1
    print("MORPH_DUMMY at", me.shape_keys.key_blocks.find("MORPH_DUMMY"),
          "total keys", len(me.shape_keys.key_blocks))

mesh.name = "player_057_Akane_fashion2_skin"
me.name = "player_057_Akane_fashion2_skin_Mesh"
arm.name = "player_057_Akane_fashion2_skin_Skeleton"
arm.data.name = "player_057_Akane_fashion2_skin_Skeleton"

# 清理未被引用的材质数据块
bpy.ops.outliner.orphans_purge(do_local_ids=True, do_linked_ids=True, do_recursive=True)

os.makedirs(os.path.dirname(OUT_BLEND), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
print("SAVED_BLEND", OUT_BLEND)

os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
mesh.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm
res = bpy.ops.export_scene.fbx(
    filepath=OUT_FBX,
    use_selection=True,
    object_types={'ARMATURE', 'MESH'},
    global_scale=1.0,
    apply_unit_scale=False,
    apply_scale_options='FBX_SCALE_NONE',
    axis_forward='-Z',
    axis_up='Y',
    bake_space_transform=False,
    use_mesh_modifiers=False,
    mesh_smooth_type='FACE',
    use_subsurf=False,
    use_mesh_edges=False,
    use_tspace=False,
    use_custom_props=False,
    add_leaf_bones=False,
    primary_bone_axis='Y',
    secondary_bone_axis='X',
    use_armature_deform_only=True,
    armature_nodetype='NULL',
    bake_anim=False,
    path_mode='AUTO',
    embed_textures=False,
)
print("EXPORTED_FBX", res, OUT_FBX, os.path.getsize(OUT_FBX),
      "verts", len(me.vertices), "polys", len(me.polygons),
      "slots", len(me.materials),
      "shape_keys", len(me.shape_keys.key_blocks) if me.shape_keys else 0)
