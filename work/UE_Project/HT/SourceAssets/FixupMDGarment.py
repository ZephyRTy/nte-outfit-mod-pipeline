# -*- coding: utf-8 -*-
"""Generic fashion2 MD garment fixup:
  - Binds shared skeleton player_057_Akane_fashion2_skin_Skeleton
  - Keeps slots 0..7 identical to nude baseline (MIC_SkinBody parent = MI_player_057_Akane_fashion2_a)
  - Assigns garment slot(s) 8..N to MIC_Custom_MDGarment (parent = MI_player_057_Akane_fashion2_a)
    with BaseColor + NomralMap imported from env MD_GARMENT_BC / MD_GARMENT_N.
"""
import os
import unreal

MESH = "/Game/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin"
SKEL = "/Game/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin_Skeleton"
F2_DIR = "/Game/Characters/Player/057_Akane_fashion2/ter/cloth_ter"
F3_DIR = "/Game/Characters/Player/057_Akane_fashion3/ter/cloth_ter"
PARENT_PATH = "/Game/Characters/Player/057_Akane_fashion2/ter/cloth_ter/MI_player_057_Akane_fashion2_a"
PARENT_FALLBACK = "/Game/CoreMaterials/Character/ToonMaterial/Instances/MI_CharacterToon_Lit_MatCap"
PLACEHOLDER_PNG = r"D:\project\mod\work\base_master\placeholder\T_player_057_Akane_fashion2_01_d.png"

GARMENT_BC_PNG = os.environ.get("MD_GARMENT_BC", "")
GARMENT_N_PNG = os.environ.get("MD_GARMENT_N", "")
GARMENT_MIC_NAME = os.environ.get("MD_GARMENT_MIC", "MIC_Custom_MDGarment")
GARMENT_BC_NAME = os.environ.get("MD_GARMENT_BC_NAME", "T_MD_Garment_BC")
GARMENT_N_NAME = os.environ.get("MD_GARMENT_N_NAME", "T_MD_Garment_N")
REPORT = os.environ.get("MD_FIXUP_REPORT", r"D:\project\mod\work\builds\md_pack\fixup_report.txt")

eal = unreal.EditorAssetLibrary
asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
mel = unreal.MaterialEditingLibrary
lines = []


def log(m):
    lines.append(str(m))


def import_tex(png_path, dest_dir, dest_name, is_normal=False):
    if not png_path or not os.path.isfile(png_path):
        return None
    task = unreal.AssetImportTask()
    task.filename = png_path
    task.destination_path = dest_dir
    task.destination_name = dest_name
    task.automated = True
    task.replace_existing = True
    task.save = True
    opt = unreal.TextureFactory()
    if is_normal:
        opt.set_editor_property("CompressionSettings", unreal.TextureCompressionSettings.TC_NORMALMAP)
    else:
        opt.set_editor_property("CompressionSettings", unreal.TextureCompressionSettings.TC_DEFAULT)
    task.options = opt
    asset_tools.import_asset_tasks([task])
    tex = eal.load_asset(dest_dir + "/" + dest_name)
    if tex is not None:
        if is_normal:
            try:
                tex.set_editor_property("srgb", False)
                tex.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_NORMALMAP)
            except Exception:
                pass
        eal.save_loaded_asset(tex)
    return tex


def load_if_exists(asset_path):
    if eal.does_asset_exist(asset_path):
        return eal.load_asset(asset_path)
    return None


mesh = load_if_exists(MESH)
if mesh is None:
    raise RuntimeError("Mesh not found: " + MESH)
log("mesh=" + str(mesh))

skel = load_if_exists(SKEL)
if skel is not None:
    cur = mesh.get_editor_property("skeleton")
    if cur is None or cur.get_name() != skel.get_name():
        mesh.set_editor_property("skeleton", skel)
        log("bound skeleton=" + skel.get_name())
else:
    log("!! WARNING skeleton missing: " + SKEL)

parent = load_if_exists(PARENT_PATH) or load_if_exists(PARENT_FALLBACK)
log("parent = " + (parent.get_path_name() if parent else "None"))

# 1) Skin MIC (identical to FixupNudeF2.py)
SKIN_TEX_MAP = [("d", "BaseColor"), ("id", "ID_Tex"), ("m", "LightMap"), ("n", "NomralMap")]
skin_texs = {}
for suf, _param in SKIN_TEX_MAP:
    tname = "T_player_057_Akane_fashion2_01_" + suf
    tpath = F2_DIR + "/" + tname
    tex = load_if_exists(tpath)
    if tex is None:
        tex = import_tex(PLACEHOLDER_PNG, F2_DIR, tname, is_normal=False)
    skin_texs[suf] = tex

skin_mic = load_if_exists(F2_DIR + "/MIC_SkinBody")
if skin_mic is None:
    skin_mic = asset_tools.create_asset("MIC_SkinBody", F2_DIR, unreal.MaterialInstanceConstant,
                                        unreal.MaterialInstanceConstantFactoryNew())
mel.set_material_instance_parent(skin_mic, parent)
for suf, param in SKIN_TEX_MAP:
    if skin_texs.get(suf) is not None:
        mel.set_material_instance_texture_parameter_value(skin_mic, param, skin_texs[suf])
mel.set_material_instance_vector_parameter_value(skin_mic, "BaseColor", unreal.LinearColor(1, 1, 1, 1))
eal.save_loaded_asset(skin_mic)
log("MIC_SkinBody ready")

# 2) Garment MIC (stored in F3_DIR so it never collides with game fashion2 assets)
g_bc = import_tex(GARMENT_BC_PNG, F3_DIR, GARMENT_BC_NAME, is_normal=False)
g_n = import_tex(GARMENT_N_PNG, F3_DIR, GARMENT_N_NAME, is_normal=True)
log("garment BC=%s  N=%s" % (g_bc, g_n))

g_mic = load_if_exists(F3_DIR + "/" + GARMENT_MIC_NAME)
if g_mic is None:
    g_mic = asset_tools.create_asset(GARMENT_MIC_NAME, F3_DIR, unreal.MaterialInstanceConstant,
                                     unreal.MaterialInstanceConstantFactoryNew())
mel.set_material_instance_parent(g_mic, parent)
if g_bc is not None:
    mel.set_material_instance_texture_parameter_value(g_mic, "BaseColor", g_bc)
if g_n is not None:
    mel.set_material_instance_texture_parameter_value(g_mic, "NomralMap", g_n)
mel.set_material_instance_vector_parameter_value(g_mic, "BaseColor", unreal.LinearColor(1, 1, 1, 1))
eal.save_loaded_asset(g_mic)
log("garment MIC ready: " + g_mic.get_path_name())

# 3) Assign 8 body slots + all garment slots (8+)
BODY_SPECS = [
    ("player_057_Akane_hair_02", "/Game/Characters/Player/057_Akane_fashion2/ter/hair_ter/MI_player_057_Akane_fashion2_hair2"),
    ("shadowglass", "/Game/Characters/Player/Common_ter/eye_bantou"),
    ("face", "/Game/Characters/Player/057_Akane/ter/face/MI_player_057_Akane_face_new"),
    (" eyelash", "/Game/Characters/Player/057_Akane/ter/face/MI_player_057_Akane_eyelash"),
    ("eyes", "/Game/Characters/Player/057_Akane/ter/face/MI_player_057_Akane_eyes"),
    ("eyelight", "/Game/Characters/Player/057_Akane/ter/face/MI_player_057_Akane_gaoguang"),
    ("player_057_Akane_hair_01", "/Game/Characters/Player/057_Akane/ter/hair/MI_player_057_Akane_hair1"),
    ("skin_body", skin_mic),
]


def resolve(mpath):
    if not isinstance(mpath, str):
        return mpath
    obj = unreal.load_asset(mpath)
    if obj is not None:
        return obj
    pkg, nm = mpath.rsplit("/", 1)
    m2 = asset_tools.create_asset(nm, pkg, unreal.MaterialInstanceConstant,
                                  unreal.MaterialInstanceConstantFactoryNew())
    base = unreal.load_asset("/Engine/EngineMaterials/WorldGridMaterial")
    try:
        mel.set_material_instance_parent(m2, base)
    except Exception:
        pass
    eal.save_loaded_asset(m2)
    return m2


mats = list(mesh.get_editor_property("materials"))
log("mesh slots=" + str(len(mats)))
for i, m in enumerate(mats):
    if i < len(BODY_SPECS):
        slot_name, target = BODY_SPECS[i]
        m.set_editor_property("material_slot_name", unreal.Name(slot_name))
        m.set_editor_property("material_interface", resolve(target))
    else:
        m.set_editor_property("material_slot_name", unreal.Name("md_garment_%d" % (i - len(BODY_SPECS))))
        m.set_editor_property("material_interface", g_mic)
    mats[i] = m
mesh.set_editor_property("materials", mats)
eal.save_loaded_asset(mesh)

for i, m in enumerate(eal.load_asset(MESH).get_editor_property("materials")):
    log("  slot%d %s -> %s" % (i, m.get_editor_property("material_slot_name"),
                               m.get_editor_property("material_interface")))

os.makedirs(os.path.dirname(REPORT), exist_ok=True)
with open(REPORT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines) + "\n")
print("FIXUP_MD_GARMENT DONE")
