import bpy, math, os, sys
argv=sys.argv
if "--" in argv: argv=argv[argv.index("--")+1:]
fbx=argv[0]; out=argv[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False)
ob = next(o for o in bpy.context.scene.objects if o.type=='MESH')
me = ob.data
# 给每个槽一个高对比视口色：7=皮肤(蓝) 8=短裤(红) 其它=灰
colors = {7:(0.1,0.3,1.0,1), 8:(1.0,0.1,0.1,1), 0:(0.5,0.5,0.5,1), 6:(0.5,0.5,0.5,1),
          2:(0.5,0.5,0.5,1), 1:(0.5,0.5,0.5,1), 3:(0.5,0.5,0.5,1), 4:(0.5,0.5,0.5,1), 5:(0.5,0.5,0.5,1)}
for i, m in enumerate(me.materials):
    if m is None: continue
    m.diffuse_color = colors.get(i, (0.5,0.5,0.5,1))
sc=bpy.context.scene
cd=bpy.data.cameras.new("C"); cam=bpy.data.objects.new("C",cd); sc.collection.objects.link(cam)
cd.type='ORTHO'; cd.ortho_scale=62; sc.camera=cam
l=bpy.data.lights.new("S",type='SUN'); l.energy=4.0
lo=bpy.data.objects.new("S",l); lo.rotation_euler=(math.radians(50),0,math.radians(30)); sc.collection.objects.link(lo)
sc.render.engine='BLENDER_WORKBENCH'
sc.display.shading.color_type='MATERIAL'
sc.display.shading.light='FLAT'
sc.render.resolution_x=520; sc.render.resolution_y=680
for name,(loc,rot) in {'back':((0,300,95),(math.radians(90),0,math.radians(180))),
                       'sideback':((-220,220,95),(math.radians(90),0,math.radians(-135)))}.items():
    cam.location=loc; cam.rotation_euler=rot
    sc.render.filepath=os.path.join(out, name+'.png')
    bpy.ops.render.render(write_still=True)
print("SLOT_PREVIEW_DONE")
