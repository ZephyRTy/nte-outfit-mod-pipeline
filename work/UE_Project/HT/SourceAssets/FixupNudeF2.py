# -*- coding: utf-8 -*-
"""fashion2 裸模版 fixup：8 材质槽 + 绑定游戏共享骨架 + 统一肤色 MIC_SkinBody。

材质槽（8 个）：
  0: player_057_Akane_hair_02 -> MI_player_057_Akane_fashion2_hair2
  1: shadowglass              -> eye_bantou
  2: face                     -> MI_player_057_Akane_face_new
  3:  eyelash                 -> MI_player_057_Akane_eyelash
  4: eyes                     -> MI_player_057_Akane_eyes
  5: eyelight                 -> MI_player_057_Akane_gaoguang
  6: player_057_Akane_hair_01 -> MI_player_057_Akane_hair1
  7: skin_body                -> MIC_SkinBody（父材质=MI_player_057_Akane_fashion2_a，覆盖 4 张皮肤贴图）
"""
import os
import unreal

MESH = "/Game/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin"
SKEL = "/Game/Characters/Player/057_Akane_fashion2/player_057_Akane_fashion2_skin_Skeleton"
F2_DIR = "/Game/Characters/Player/057_Akane_fashion2/ter/cloth_ter"
PARENT_PATH = "/Game/Characters/Player/057_Akane_fashion2/ter/cloth_ter/MI_player_057_Akane_fashion2_a"
PARENT_FALLBACK = "/Game/CoreMaterials/Character/ToonMaterial/Instances/MI_CharacterToon_Lit_MatCap"
PLACEHOLDER_PNG = r"D:\project\mod\work\base_master\placeholder\T_player_057_Akane_fashion2_01_d.png"
REPORT = os.environ.get("NUDE_FIXUP_REPORT", r"D:\project\mod\work\builds\nude_f2\fixup_report.txt")

eal = unreal.EditorAssetLibrary
asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
mel = unreal.MaterialEditingLibrary
lines = []


def log(m):
    lines.append(str(m))


mesh = eal.load_asset(MESH)
log("mesh=" + str(mesh))

skel = eal.load_asset(SKEL)
if skel is not None:
    try:
        cur = mesh.get_editor_property("skeleton")
        if cur is None or cur.get_name() != skel.get_name():
            mesh.set_editor_property("skeleton", skel)
            log("已显式绑定骨架")
    except Exception as e:
        log("骨架处理失败: %s" % e)
else:
    log("!! 警告：未找到共享骨架 " + SKEL)

parent = eal.load_asset(PARENT_PATH)
if parent is None:
    log("父材质不存在，退回: " + PARENT_FALLBACK)
    parent = eal.load_asset(PARENT_FALLBACK)
if parent is None:
    pkg, nm = PARENT_FALLBACK.rsplit("/", 1)
    f = unreal.MaterialInstanceConstantFactoryNew()
    parent = asset_tools.create_asset(nm, pkg, unreal.MaterialInstanceConstant, f)
    base = unreal.load_asset("/Engine/EngineMaterials/WorldGridMaterial")
    try:
        mel.set_material_instance_parent(parent, base)
    except Exception:
        pass
    eal.save_loaded_asset(parent)
    log("创建占位父材质")
else:
    log("父材质 = " + parent.get_path_name())

SKIN_TEX_MAP = [
    ("d", "BaseColor"),
    ("id", "ID_Tex"),
    ("m", "LightMap"),
    ("n", "NomralMap"),
]
skin_texs = {}
for suf, _param in SKIN_TEX_MAP:
    tex_name = "T_player_057_Akane_fashion2_01_" + suf
    tex_path = F2_DIR + "/" + tex_name
    tex = eal.load_asset(tex_path)
    if tex is None:
        task = unreal.AssetImportTask()
        task.filename = PLACEHOLDER_PNG
        task.destination_path = F2_DIR
        task.destination_name = tex_name
        task.automated = True
        task.replace_existing = True
        task.save = True
        opt = unreal.TextureFactory()
        opt.set_editor_property("CompressionSettings", unreal.TextureCompressionSettings.TC_DEFAULT)
        task.options = opt
        asset_tools.import_asset_tasks([task])
        tex = eal.load_asset(tex_path)
    skin_texs[suf] = tex
    log("skin placeholder tex %s = %s" % (suf, tex))

skin_mic = eal.load_asset(F2_DIR + "/MIC_SkinBody")
if skin_mic is None:
    f = unreal.MaterialInstanceConstantFactoryNew()
    skin_mic = asset_tools.create_asset("MIC_SkinBody", F2_DIR, unreal.MaterialInstanceConstant, f)
try:
    mel.set_material_instance_parent(skin_mic, parent)
    for suf, param in SKIN_TEX_MAP:
        tex = skin_texs.get(suf)
        if tex is None:
            continue
        try:
            mel.set_material_instance_texture_parameter_value(skin_mic, param, tex)
            log("skin MIC %s <- %s" % (param, tex.get_name()))
        except Exception as e:
            log("skin MIC %s 设置失败: %s" % (param, e))
    mel.set_material_instance_vector_parameter_value(skin_mic, "BaseColor", unreal.LinearColor(1, 1, 1, 1))
    eal.save_loaded_asset(skin_mic)
    log("skin MIC 就绪")
    for param in ("BaseColor", "ID_Tex", "LightMap", "NomralMap"):
        try:
            got = mel.get_material_instance_texture_parameter_value(skin_mic, param)
            log("   verify %-10s = %s" % (param, got))
        except Exception as e:
            log("   verify %-10s 读取失败: %s" % (param, e))
except Exception as e:
    log("skin MIC 失败: %s" % e)

SPECS = [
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
    f = unreal.MaterialInstanceConstantFactoryNew()
    m2 = asset_tools.create_asset(nm, pkg, unreal.MaterialInstanceConstant, f)
    base = unreal.load_asset("/Engine/EngineMaterials/WorldGridMaterial")
    try:
        mel.set_material_instance_parent(m2, base)
    except Exception:
        pass
    eal.save_loaded_asset(m2)
    log("占位 MIC: " + mpath)
    return m2


mats = list(mesh.get_editor_property("materials"))
log("槽位数=" + str(len(mats)))
for i, (slot, mpath) in enumerate(SPECS):
    if i >= len(mats):
        break
    obj = resolve(mpath)
    m = mats[i]
    m.set_editor_property("material_slot_name", unreal.Name(slot))
    m.set_editor_property("material_interface", obj)
    mats[i] = m
mesh.set_editor_property("materials", mats)
eal.save_loaded_asset(mesh)

for i, m in enumerate(eal.load_asset(MESH).get_editor_property("materials")):
    log("  slot%d %s -> %s" % (i, m.get_editor_property("material_slot_name"),
                               m.get_editor_property("material_interface")))

import os
os.makedirs(os.path.dirname(REPORT), exist_ok=True)
with open(REPORT, "w", encoding="utf-8") as f:
    f.write("\n".join(lines))
print("FIXUP_NUDE_F2 DONE")
