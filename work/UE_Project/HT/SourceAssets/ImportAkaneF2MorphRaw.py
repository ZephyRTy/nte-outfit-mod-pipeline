import unreal
import os

fbx_path = r"D:\project\mod\work\UE_Project\HT\SourceAssets\player_057_Akane_fashion3_skin.fbx"
destination = "/Game/Characters/Player/057_Akane_fashion2"
asset_name = "player_057_Akane_fashion2_skin"

if not os.path.isfile(fbx_path):
    raise FileNotFoundError(fbx_path)

ui = unreal.FbxImportUI()
ui.import_mesh = True
ui.import_as_skeletal = True
ui.import_animations = False
ui.import_materials = True
ui.import_textures = False
ui.create_physics_asset = True
ui.mesh_type_to_import = unreal.FBXImportType.FBXIT_SKELETAL_MESH
ui.skeletal_mesh_import_data.set_editor_property('import_morph_targets', True)
ui.skeletal_mesh_import_data.set_editor_property('use_t0_as_ref_pose', True)
ui.skeletal_mesh_import_data.set_editor_property('import_uniform_scale', 0.01)
ui.skeletal_mesh_import_data.set_editor_property('normal_import_method', unreal.FBXNormalImportMethod.FBXNIM_COMPUTE_NORMALS)
ui.skeletal_mesh_import_data.set_editor_property('import_rotation', unreal.Rotator(0.0, 0.0, 0.0))
try:
    ui.skeletal_mesh_import_data.set_editor_property('import_mesh_lods', False)
except Exception as _e:
    unreal.log_warning('import_mesh_lods 设置失败: %s' % _e)

# 删除已有网格资产，保证导入干净的 1 级 LOD
if unreal.EditorAssetLibrary.does_asset_exist(destination + "/" + asset_name):
    unreal.EditorAssetLibrary.delete_asset(destination + "/" + asset_name)
    unreal.log("已删除旧网格资产")

task = unreal.AssetImportTask()
task.filename = fbx_path
task.destination_path = destination
task.destination_name = asset_name
task.automated = True
task.replace_existing = True
task.save = True
task.options = ui

unreal.log("Importing skeletal mesh: %s -> %s/%s" % (fbx_path, destination, asset_name))
asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
asset_tools.import_asset_tasks([task])

unreal.log("Imported paths: %s" % task.imported_object_paths)
if not task.imported_object_paths:
    raise RuntimeError("FBX import did not create any asset")
for path in task.imported_object_paths:
    obj = unreal.load_asset(path)
    if obj:
        unreal.log("ASSET_OK %s class=%s" % (path, obj.get_class().get_name()))

unreal.EditorAssetLibrary.save_directory(destination, only_if_is_dirty=False, recursive=True)
unreal.log("AKANE_F2_IMPORT_DONE")
