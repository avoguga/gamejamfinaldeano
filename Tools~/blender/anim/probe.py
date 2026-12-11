import bpy, sys
bpy.ops.wm.read_factory_settings(use_empty=True)
f = sys.argv[sys.argv.index('--')+1]
bpy.ops.import_scene.gltf(filepath=f)
for o in bpy.data.objects:
    if o.name.startswith(('ribbon','tailRibbon.0')): continue
    print('OBJ', o.name, o.type, o.parent.name if o.parent else None, tuple(round(v,3) for v in o.matrix_world.translation), tuple(round(v,3) for v in o.rotation_quaternion) if o.rotation_mode=='QUATERNION' else o.rotation_mode)
