# -*- coding: utf-8 -*-
import os
import unreal

MESH = "/Game/Characters/Player/036_zankou_nighty/player_036_zankou_nighty_skin"
LOCAL_SKEL = "/Game/Characters/Player/036_zankou_nighty/player_036_zankou_nighty_skin_Skeleton"
SHARED_SKEL = "/Game/Characters/Player/036_zankou/player_036_zankou_skin_Skeleton"
REPORT = r"D:\project\mod\work\zankou_nude\build\fixup_report.txt"

eal = unreal.EditorAssetLibrary
asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
mel = unreal.MaterialEditingLibrary
lines = []

def log(m):
    lines.append(str(m))
    unreal.log(str(m))

mesh = eal.load_asset(MESH)
if mesh is None:
    raise RuntimeError("Cannot load mesh: " + MESH)
log("Loaded mesh: " + str(mesh))

# Move/rename generated skeleton to the exact game shared skeleton path (never packed into mod!)
if eal.does_asset_exist(SHARED_SKEL):
    shared_skel = eal.load_asset(SHARED_SKEL)
    mesh.set_editor_property("skeleton", shared_skel)
    log("Bound existing shared skeleton: " + SHARED_SKEL)
elif eal.does_asset_exist(LOCAL_SKEL):
    ok = eal.rename_asset(LOCAL_SKEL, SHARED_SKEL)
    log("Renamed local skeleton -> shared skeleton: %s (ok=%s)" % (SHARED_SKEL, ok))
    shared_skel = eal.load_asset(SHARED_SKEL)
    mesh.set_editor_property("skeleton", shared_skel)
else:
    raise RuntimeError("No skeleton found for zankou!")

# Map 9 material slots to exact game material paths (placeholders only, never packed into mod!)
SPECS = [
    ("shadowglass", "/Game/Characters/Player/Common_ter/eye_bantou"),
    ("face", "/Game/Characters/Player/036_zankou/face_ter/MI_player_036_zankou_face"),
    ("eyelash", "/Game/Characters/Player/036_zankou/face_ter/MI_player_036_zankou_eyelash"),
    ("eyes", "/Game/Characters/Player/036_zankou/face_ter/MI_player_036_zankou_eyes"),
    ("eyelight", "/Game/Characters/Player/036_zankou/face_ter/MI_player_036_zankou_gaoguang"),
    ("hair_1", "/Game/Characters/Player/036_zankou_nighty/hair/MI_036_zankou_nighty_hair_01"),
    ("hair_2", "/Game/Characters/Player/036_zankou_nighty/hair/MI_036_zankou_nighty_hair_02"),
    ("cloth_1", "/Game/Characters/Player/036_zankou_nighty/cloth_ter/MI_player_036_zankou_nighty_1"),
    ("Common", "/Game/Characters/Player/Common_ter/common_face_mask/MI_common_face_mask"),
]

def resolve_mat(mpath):
    obj = unreal.load_asset(mpath)
    if obj is not None:
        return obj
    pkg, nm = mpath.rsplit("/", 1)
    f = unreal.MaterialInstanceConstantFactoryNew()
    m2 = asset_tools.create_asset(nm, pkg, unreal.MaterialInstanceConstant, f)
    base = unreal.load_asset("/Engine/EngineMaterials/WorldGridMaterial")
    try:
        mel.set_material_instance_parent(m2, base)
    except Exception:
        pass
    eal.save_loaded_asset(m2)
    log("Created placeholder MIC: " + mpath)
    return m2

mats = list(mesh.get_editor_property("materials"))
log("Material slot count = %d" % len(mats))
for i, (slot, mpath) in enumerate(SPECS):
    if i >= len(mats):
        break
    mobj = resolve_mat(mpath)
    m = mats[i]
    m.set_editor_property("material_slot_name", unreal.Name(slot))
    m.set_editor_property("material_interface", mobj)
    mats[i] = m
mesh.set_editor_property("materials", mats)
eal.save_loaded_asset(mesh)
eal.save_directory("/Game/Characters/Player/036_zankou", only_if_is_dirty=False, recursive=True)
eal.save_directory("/Game/Characters/Player/036_zankou_nighty", only_if_is_dirty=False, recursive=True)

# Verify saved slots and skeleton
mesh_chk = eal.load_asset(MESH)
log("VERIFY skeleton = " + str(mesh_chk.get_editor_property("skeleton")))
for i, m in enumerate(mesh_chk.get_editor_property("materials")):
    log("  slot%d %s -> %s" % (i, m.get_editor_property("material_slot_name"), m.get_editor_property("material_interface")))

os.makedirs(os.path.dirname(REPORT), exist_ok=True)
with open(REPORT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("FIXUP_ZANKOU_DONE")
