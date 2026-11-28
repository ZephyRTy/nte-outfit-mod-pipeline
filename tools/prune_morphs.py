# -*- coding: utf-8 -*-
"""把 FBX 里的 morph（形态键）做两件事，再导出：

1) 白名单过滤：只保留游戏原版 fashion2 网格里真实存在的 morph 名字
   （丢掉 NTE_SOFT_* / NTE_RIPPLE_* / fangda 这些作者工程里的软组织变形，
   它们不属于游戏面部表情系统）
2) 稀疏化：把 |位移| < THRESH 的顶点坐标吸附回 Basis。
   FBX 往返的浮点噪声会让每个形态键"每个顶点都有一点位移"，
   UE 导入后就变成稠密 morph（我们 0.70 的 45MB 就是这么来的）；
   吸附成精确 0 后，UE 只保留真正动了的顶点（作者原版就是这样，14.2MB）。

用法：
  blender -b -P prune_morphs.py -- <in.fbx> <out.fbx> <whitelist.txt> [thresh_cm]
"""
import bpy
import os
import sys

import numpy as np

argv = sys.argv
if "--" in argv:
    argv = argv[argv.index("--") + 1:]

in_fbx = argv[0]
out_fbx = argv[1]
whitelist = argv[2]
THRESH = float(argv[3]) if len(argv) > 3 else 0.01     # cm，0.1mm
# 'NULL' 会多导出一个 Armature Null Model 节点（UE 会当成多一根根骨 → 361 骨）；
# 换成 'ROOT' 可以不带这个节点，从而彻底不需要 fbx2json/json2fbx 往返
NODE_TYPE = argv[4] if len(argv) > 4 else 'NULL'
# OBJ_TYPES='MESH' 时不导出 Armature 对象本身（可能因此不再生成 Null Model 节点）
OBJ_TYPES = argv[5].split(',') if len(argv) > 5 else ['ARMATURE', 'MESH']

with open(whitelist, "r", encoding="utf-8") as f:
    KEEP = {ln.strip() for ln in f if ln.strip()}
print("WHITELIST %d names" % len(KEEP))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=in_fbx, automatic_bone_orientation=False)

body = next(o for o in bpy.context.scene.objects if o.type == 'MESH' and o.data.shape_keys)
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
me = body.data
kbs = me.shape_keys.key_blocks
print("IMPORTED keys=%d verts=%d" % (len(kbs), len(me.vertices)))
print("FIRST_KEYS " + ",".join(kb.name for kb in list(kbs)[:6]))

# ---------------- 1) 白名单过滤 ----------------
removed = []
for kb in list(kbs):
    if kb == kbs[0]:
        continue
    if kb.name == "MORPH_DUMMY":
        continue
    if kb.name not in KEEP:
        removed.append(kb.name)
        body.shape_key_remove(kb)
print("REMOVED %d: %s" % (len(removed), ",".join(removed)))

# ---------------- 1b) 修复母本 Basis 误烘焙 look_U 导致的 1544 眼部幽灵偏移 ----------------
# 原理：jawOpen 与 mouthPucker 均为纯嘴部键，两者在头部眼眶区 (z > 151.5) 上若存在完全一致的
# 非零位移 (|a-b| < 1e-3)，说明 Basis 在该批顶点被误写成了 look_U 绝对坐标；
# 仅把 Basis 的这批眼部顶点还原为真正的中性坐标，即可同时复活 look_U 并彻底消除全部 82 键的眼部串扰。
kb_basis = me.shape_keys.key_blocks.get("Basis")
kb_jaw = me.shape_keys.key_blocks.get("jawOpen")
kb_puck = me.shape_keys.key_blocks.get("mouthPucker")
if kb_basis is not None and kb_jaw is not None and kb_puck is not None:
    n_v = len(me.vertices)
    b_co = np.empty(n_v * 3, dtype=np.float32)
    j_co = np.empty(n_v * 3, dtype=np.float32)
    p_co = np.empty(n_v * 3, dtype=np.float32)
    kb_basis.data.foreach_get("co", b_co)
    kb_jaw.data.foreach_get("co", j_co)
    kb_puck.data.foreach_get("co", p_co)
    b3 = b_co.reshape(-1, 3)
    j3 = j_co.reshape(-1, 3)
    p3 = p_co.reshape(-1, 3)
    dj = j3 - b3
    dp = p3 - b3
    # Pure eye-region vertices (z > 151.5, never touches vert0 or body) where jawOpen & mouthPucker share identical non-zero ghost delta
    ghost_mask = (
        (b3[:, 2] > 151.5)
        & (np.linalg.norm(dj, axis=1) >= THRESH)
        & (np.linalg.norm(dj - dp, axis=1) < 0.002)
    )
    g_cnt = int(ghost_mask.sum())
    if g_cnt > 500:
        # Preserve old Basis into look_U if look_U exists and is currently identical to Basis
        kb_lu = me.shape_keys.key_blocks.get("look_U")
        if kb_lu is not None:
            lu_co = np.empty(n_v * 3, dtype=np.float32)
            kb_lu.data.foreach_get("co", lu_co)
            lu3 = lu_co.reshape(-1, 3)
            if float(np.linalg.norm(lu3 - b3, axis=1).max()) < THRESH:
                # look_U already holds old Basis (= look_U absolute pose); updating Basis automatically restores look_U!
                pass
        b3[ghost_mask] = j3[ghost_mask]
        kb_basis.data.foreach_set("co", b3.reshape(-1))
        kb_dummy = me.shape_keys.key_blocks.get("MORPH_DUMMY")
        if kb_dummy is not None:
            kb_dummy.data.foreach_set("co", b3.reshape(-1))
        # Also update base mesh vertices to match restored Basis
        me.vertices.foreach_set("co", b3.reshape(-1))
        me.update()
        print("FIXED_BASIS_LOOK_U_GHOST verts=%d max_shift=%.3fcm vert0=(%.3f,%.3f,%.3f)" % (
            g_cnt, float(np.linalg.norm(dj[ghost_mask], axis=1).max()),
            b3[0, 0], b3[0, 1], b3[0, 2]))
    else:
        print("NO_BASIS_GHOST_DETECTED count=%d" % g_cnt)

# ---------------- 2) 稀疏化 ----------------
n = len(me.vertices)
basis = np.empty(n * 3, dtype=np.float32)
me.shape_keys.key_blocks["Basis"].data.foreach_get("co", basis)
basis3 = basis.reshape(-1, 3)

names = [kb.name for kb in me.shape_keys.key_blocks]
dropped_empty = []
for nm in names:
    if nm in ("Basis", "MORPH_DUMMY"):
        continue
    kb = me.shape_keys.key_blocks.get(nm)
    if kb is None:
        continue
    co = np.empty(n * 3, dtype=np.float32)
    kb.data.foreach_get("co", co)
    co3 = co.reshape(-1, 3)
    dist = np.linalg.norm(co3 - basis3, axis=1)
    keep_mask = dist >= THRESH
    moved = int(keep_mask.sum())
    maxd = float(dist.max()) if n else 0.0
    if moved == 0:
        dropped_empty.append(nm)
        print("  %-28s ALL-ZERO -> will remove (max=%.6f)" % (nm, maxd))
        continue
    # 只保留位移超过阈值的顶点，其余精确归位
    co3[~keep_mask] = basis3[~keep_mask]
    kb.data.foreach_set("co", co3.reshape(-1))
    print("  %-28s moved=%-6d (%.1f%% of %d) max=%.3fcm" % (
        nm, moved, 100.0 * moved / max(1, n), n, maxd))

for nm in dropped_empty:
    kb = me.shape_keys.key_blocks.get(nm)
    if kb is not None:
        body.shape_key_remove(kb)
print("DROPPED_EMPTY %d: %s" % (len(dropped_empty), ",".join(dropped_empty)))

# ---------------- 3) 保证 MORPH_DUMMY 在 index 1（FBX 导出会丢第一个形态键的数据） ----------------
kbs = me.shape_keys.key_blocks
idx = me.shape_keys.key_blocks.find("MORPH_DUMMY")
print("DUMMY_AT %d total_keys %d" % (idx, len(kbs)))
if idx > 1:
    body.active_shape_key_index = idx
    guard = 0
    while me.shape_keys.key_blocks.find("MORPH_DUMMY") > 1 and guard < 200:
        bpy.ops.object.shape_key_move(type='UP')
        guard += 1
print("DUMMY_AT_AFTER %d" % me.shape_keys.key_blocks.find("MORPH_DUMMY"))
print("FINAL_KEYS %d: %s" % (len(me.shape_keys.key_blocks),
                             ",".join(kb.name for kb in me.shape_keys.key_blocks)))

# ---------------- 4) 导出（参数与 build_shorts_mod_v6.py 完全一致） ----------------
body.name = 'player_057_Akane_fashion3_skin'
me.name = 'player_057_Akane_fashion3_skin_Mesh'
arm.name = 'player_057_Akane_fashion3_skin_Skeleton'
arm.data.name = 'player_057_Akane_fashion3_skin_Skeleton'
os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True)
arm.select_set(True)
bpy.context.view_layer.objects.active = arm

if out_fbx.lower().endswith((".glb", ".gltf")):
    # glTF：关节是显式 joint 列表，Armature 对象不会变成骨头；
    # morph 用 sparse accessor，天然稀疏；轴向/单位由格式显式声明
    #
    # 归一化：先把对象变换（FBX 导入带来的 -90° 旋转）烘进数据，再整体缩到"米"，
    # 这样 UE 的 glTF 导入（1 单位 = 1m → ×100 = cm）正好还原成游戏用的 cm，
    # 且根骨不带旋转（否则会和游戏共享骨架的 rest pose 对不上 → T-pose）
    for ob in (body, arm):
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    for ob in (body, arm):
        ob.scale = (0.01, 0.01, 0.01)
    for ob in (body, arm):
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bb = [v.co for v in me.vertices]
    print("NORMALIZED bbox Z[%.3f,%.3f] X[%.3f,%.3f]" % (
        min(v.z for v in bb), max(v.z for v in bb), min(v.x for v in bb), max(v.x for v in bb)))

    bpy.ops.object.select_all(action='DESELECT')
    body.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    res = bpy.ops.export_scene.gltf(
        filepath=out_fbx, export_format='GLB', use_selection=True,
        export_yup=True, export_apply=False,
        export_morph=True, export_morph_normal=True, export_morph_tangent=False,
        export_skins=True, export_def_bones=False, export_all_influences=False,
        export_animations=False, export_materials='EXPORT',
        export_normals=True, export_texcoords=True, export_tangents=False)
    print("EXPORT_GLB", res, out_fbx, os.path.getsize(out_fbx), "verts", len(me.vertices),
          "keys", len(me.shape_keys.key_blocks) if me.shape_keys else 0)
else:
    res = bpy.ops.export_scene.fbx(
        filepath=out_fbx, use_selection=True, object_types=set(OBJ_TYPES), global_scale=1.0,
        apply_unit_scale=False, apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y',
        bake_space_transform=False, use_mesh_modifiers=False, mesh_smooth_type='FACE', use_subsurf=False,
        use_mesh_edges=False, use_tspace=False, use_custom_props=False, add_leaf_bones=False,
        primary_bone_axis='Y', secondary_bone_axis='X', use_armature_deform_only=True,
        armature_nodetype=NODE_TYPE, bake_anim=False, path_mode='AUTO', embed_textures=False)
    print("EXPORT", res, out_fbx, os.path.getsize(out_fbx), "verts", len(me.vertices))
