import os
import unreal

fbx_path = r"D:\project\mod\work\UE_Project\HT\SourceAssets\player_036_zankou_nighty_skin.fbx"
destination = "/Game/Characters/Player/036_zankou_nighty"
asset_name = "player_036_zankou_nighty_skin"

if not os.path.isfile(fbx_path):
    raise FileNotFoundError(fbx_path)

eal = unreal.EditorAssetLibrary
# Clean old mesh & generated skeleton in destination so import is 100% fresh
for old in (
    destination + "/" + asset_name,
    destination + "/" + asset_name + "_Skeleton",
    destination + "/" + asset_name + "_PhysicsAsset",
):
    if eal.does_asset_exist(old):
        eal.delete_asset(old)
        unreal.log("Deleted old asset: " + old)

ui = unreal.FbxImportUI()
ui.import_mesh = True
ui.import_as_skeletal = True
ui.import_animations = False
ui.import_materials = True
ui.import_textures = False
ui.create_physics_asset = False
ui.mesh_type_to_import = unreal.FBXImportType.FBXIT_SKELETAL_MESH
ui.skeletal_mesh_import_data.set_editor_property('import_morph_targets', False)
ui.skeletal_mesh_import_data.set_editor_property('use_t0_as_ref_pose', True)
ui.skeletal_mesh_import_data.set_editor_property('import_uniform_scale', 0.01)
ui.skeletal_mesh_import_data.set_editor_property('normal_import_method', unreal.FBXNormalImportMethod.FBXNIM_COMPUTE_NORMALS)
ui.skeletal_mesh_import_data.set_editor_property('import_rotation', unreal.Rotator(0.0, 0.0, 0.0))
try:
    ui.skeletal_mesh_import_data.set_editor_property('import_mesh_lods', False)
except Exception as _e:
    unreal.log_warning('import_mesh_lods failed: %s' % _e)

task = unreal.AssetImportTask()
task.filename = fbx_path
task.destination_path = destination
task.destination_name = asset_name
task.automated = True
task.replace_existing = True
task.save = True
task.options = ui

asset_tools = unreal.AssetToolsHelpers.get_asset_tools()
asset_tools.import_asset_tasks([task])

if not task.imported_object_paths:
    raise RuntimeError("FBX import did not create any asset")
for path in task.imported_object_paths:
    obj = unreal.load_asset(path)
    if obj:
        unreal.log("ASSET_OK %s class=%s" % (path, obj.get_class().get_name()))

eal.save_directory(destination, only_if_is_dirty=False, recursive=True)
unreal.log("ZANKOU_IMPORT_DONE")
