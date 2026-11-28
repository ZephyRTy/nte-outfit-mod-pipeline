import bpy, math, sys, os
argv = sys.argv
if "--" in argv: argv = argv[argv.index("--")+1:]
fbx = argv[0]; out = argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
print("IMPORTED_MESHES", [(o.name, len(o.data.vertices), len(o.data.polygons)) for o in meshes])
for o in meshes:
    print("  Z_RANGE", o.name, min(v.co.z for v in o.data.vertices), max(v.co.z for v in o.data.vertices))
    print("  SLOTS", [ (i, (o.data.materials[i].name if o.data.materials[i] else None)) for i in range(len(o.data.materials))])
sc = bpy.context.scene
cd = bpy.data.cameras.new("C"); cam = bpy.data.objects.new("C", cd); sc.collection.objects.link(cam)
cam.location=(0,-420,100); cam.rotation_euler=(math.radians(90),0,0); cam.data.lens=50
sc.camera=cam
l = bpy.data.lights.new("S", type='SUN'); l.energy=3.0
lo = bpy.data.objects.new("S", l); lo.rotation_euler=(math.radians(45),0,math.radians(30)); sc.collection.objects.link(lo)
sc.render.engine='BLENDER_WORKBENCH'
sc.display.shading.color_type='MATERIAL'
sc.render.resolution_x=520; sc.render.resolution_y=780
sc.render.filepath=out
bpy.ops.render.render(write_still=True)
print("PREVIEW_DONE", out)
