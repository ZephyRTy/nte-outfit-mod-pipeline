import bpy, sys, os
argv=sys.argv
if "--" in argv: argv=argv[argv.index("--")+1:]
fbx=argv[0]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, automatic_bone_orientation=False)
for o in bpy.context.scene.objects:
    if o.type=='MESH':
        kb = o.data.shape_keys.key_blocks if o.data.shape_keys else []
        print("MESH", o.name, "verts", len(o.data.vertices), "shape_keys", len(kb))
        names=[k.name for k in kb][:8]
        print("  KEYNAMES", names)
        if len(kb)>1:
            # 检查第 1 个 key 是否有实际位移
            basis=kb[0]; k1=kb[1]
            d=sum(1 for i in range(min(2000,len(o.data.vertices))) if (k1.data[i].co-basis.data[i].co).length>1e-4)
            print("  KEY1_NONZERO(first 2000 verts)", d)
print("CHECK_DONE")
