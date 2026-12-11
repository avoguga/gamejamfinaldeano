# LEVANTA, BOI! cast builder (MODELADOR). Blender 5.1, background:
#   "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" --background --factory-startup --python build_cast.py -- tonho [--out DIR] [--prev DIR]
# Default out: Assets/_Project/Art/Models/Characters/<name>.glb ; preview: Docs/previews/<name>.png (+ <name>_tex.png)
# Characters are generated from code (no external assets, CC0): see lp.py (kit) and <name>.py (definition + paint).
import bpy, bmesh, sys, os, math, json, importlib, time
from mathutils import Vector, Matrix
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import lp; importlib.reload(lp)

UNITY = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
names = [a for a in argv if not a.startswith('--') and not os.path.isabs(a) and ':' not in a]
def opt(k, d):
    return argv[argv.index(k) + 1] if k in argv else d
OUT = opt('--out', os.path.join(UNITY, 'Assets', '_Project', 'Art', 'Models', 'Characters'))
PREV = opt('--prev', os.path.join(UNITY, 'Docs', 'previews'))
os.makedirs(OUT, exist_ok=True); os.makedirs(PREV, exist_ok=True)

def static_obj(kit, name, mats, arm, bone, origin):
    """rigid mesh parented to a bone (no skin): PSXVfx finds mirrors per MeshFilter, hats/props stay crisp"""
    kit.auto_uv()
    keys = [k for k in mats if any(f['mat'] == k for f in kit.F)]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v - origin) for v in kit.V], [], [f['v'] for f in kit.F])
    for k in keys: me.materials.append(mats[k])
    parts = sorted({f['part'] for f in kit.F}); sp = {p: i for i, p in enumerate(parts)}
    pa = me.attributes.new('part', 'INT', 'FACE')
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    for i, (p, f) in enumerate(zip(me.polygons, kit.F)):
        p.material_index = keys.index(f['mat']); p.use_smooth = f['smooth']; pa.data[i].value = sp[f['part']]
        for c, li in enumerate(p.loop_indices):
            l1.data[li].uv = (2 / 255.0, 0.0)
            if f['uv'] is not None: l0.data[li].uv = f['uv'][c]
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o['parts'] = parts
    lp.parent_to_bone(o, arm, bone, Matrix.Translation(origin))
    return o

def mat_index(o, m):
    return [i for i, x in enumerate(o.data.materials) if x == m]

def multi_smart_uv(pairs, margin=0.02, scale_parts=None):
    """pairs: [(obj, material)] -> smart project + pack those faces together into one UV space (multi-object edit)"""
    objs = list({o for o, m in pairs})
    for x in bpy.context.selected_objects: x.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.mode_set(mode='EDIT')
    for o in objs:
        bm = bmesh.from_edit_mesh(o.data)
        idx = set(i for oo, m in pairs if oo == o for i in mat_index(o, m))
        for f in bm.faces: f.select = f.material_index in idx
        bmesh.update_edit_mesh(o.data)
    if scale_parts:
        for o in objs:
            bm = bmesh.from_edit_mesh(o.data); uvl = bm.loops.layers.uv[0]; pl = bm.faces.layers.int.get('part'); parts = list(o['parts'])
            for f in bm.faces:
                if not f.select: continue
                kf = scale_parts(parts[f[pl]])
                if kf != 1.0:
                    for l in f.loops: l[uvl].uv *= kf
            bmesh.update_edit_mesh(o.data)
    bpy.context.scene.tool_settings.use_uv_select_sync = True
    try:
        bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, rotate_method='CARDINAL', scale=True, merge_overlap=False,
                                margin_method='FRACTION', margin=margin, shape_method='CONCAVE')
    except TypeError as e:
        print('pack_islands fallback', e); bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    bpy.ops.object.mode_set(mode='OBJECT')

def raster_many(pairs, W, H, uv_xform=None):
    tex = {}
    for o, m in pairs:
        for mi in mat_index(o, m):
            t = lp.raster(o, mi, W, H, uv_xform)
            mw = o.matrix_world
            for k, (part, pos, n, fi, ins) in t.items():
                if k in tex and tex[k][4] and not ins: continue
                tex[k] = (part, mw @ pos, (mw.to_3x3() @ n).normalized(), fi, ins)
    return tex

def build(name):
    t0 = time.time()
    D = importlib.import_module(name); importlib.reload(D)
    lp.reset()
    arm = lp.make_armature('Armature', [(n, p, D.P[n]) for n, p in D.BONES])
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    arm.parent = root
    # images + materials
    I_body = lp.new_image('T_%s_corpo' % name, 128, 128)
    I_face = lp.new_image('T_%s_rosto' % name, 128, 32)
    I_fac = lp.new_image('T_%s_fachada' % name, 128, 128)
    M = {'corpo': lp.material('M_enc_%s_corpo' % name, I_body), 'ouro': lp.material('M_ouro_%s_ouro' % name, I_body),
         'rosto': lp.material('M_pele_%s_head_rosto' % name, I_face, mapping_scale=(0.25, 1.0)),
         'fachada': lp.material('M_ouro_%s_fachada' % name, I_fac), 'espelho': lp.material('M_mirror_%s_unlit' % name, color='#FFFFFF')}
    M['espelho']['ink'] = 15; M['espelho']['inkName'] = 'mirror'
    # body (skinned)
    kb = D.body_kit(); kb.auto_uv()
    kface, kb = kb.split({'rosto'})
    body = lp.build_mesh(kb, name + '_corpo', {'corpo': M['corpo']}, arm)
    face = static_obj(kface, 'headMesh', M, arm, 'head', Vector(D.P['head']))
    # hat + sword (rigid)
    hat = static_obj(D.hat_kit(), 'hat_mesh', M, arm, 'hat', Vector(D.P['hat']))
    hmir = static_obj(D.hat_mirrors(), 'hat_espelhos', M, arm, 'hat', Vector(D.P['hat']))
    swd = static_obj(D.sword_kit(), 'item_espada', M, arm, 'item', Vector(D.P['item']))
    smir = static_obj(D.sword_mirror(), 'item_espelho', M, arm, 'item', Vector(D.P['item']))
    tris = {'body': kb.tris() + kface.tris(), 'hat': sum(len(p.vertices) - 2 for p in hat.data.polygons),
            'sword': sum(len(p.vertices) - 2 for p in swd.data.polygons),
            'mirrors': sum(len(p.vertices) - 2 for o in (hmir, smir) for p in o.data.polygons)}
    # ribbon anchors (+ static strips for previews; Unity hides *_strip and runs its verlet ribbons)
    strips = []
    for an, pos, bone in D.ribbon_anchors() + D.sword_anchors():
        e = bpy.data.objects.new(an, None); bpy.context.scene.collection.objects.link(e)
        lp.parent_to_bone(e, arm, bone, Matrix.Translation(pos))
        if hasattr(D, 'ribbon_spec'): e['ribbon'] = D.ribbon_spec(an, pos, bone)
        i = int(an.split('_')[1])
        if bone == 'hat':
            a = math.atan2(pos.y, pos.x); back = max(0.0, math.sin(a))
            strips.append(lp.ribbon_strip(e, D.ribbon_len(pos), 0.11, D.ribbon_colors(i), Vector((pos.x, pos.y, 0))))
        else:
            strips.append(lp.ribbon_strip(e, 0.30, 0.06, D.ribbon_colors(i + 2), Vector((0, 1, 0))))
    bpy.context.view_layer.update()
    # UVs: body texture shared by the body (corpo) and the gold/rigid parts
    pairs = [(body, M['corpo']), (hat, M['ouro']), (hat, M['corpo']), (swd, M['corpo']), (swd, M['ouro'])]
    pairs = [(o, m) for o, m in pairs if mat_index(o, m)]
    def scale_parts(p):
        if p in ('head', 'ear'): return 1.5
        if p.startswith('skirt') and p.endswith('_in'): return 0.35
        if p in ('brim_bot', 'wall', 'grip', 'bead_enc', 'sword_gold') or p.startswith('fringe'): return 0.6
        if p.startswith('leg') or p == 'foot': return 0.85
        return 1.0
    multi_smart_uv(pairs, 0.012, scale_parts)
    # AO from every solid part (rest pose)
    solids = [body, face, hat, swd]
    bvh = []
    for o in solids:
        bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(o.matrix_world); bvh.append(lp.BVHTree.FromBMesh(bm)); bm.free()
    # body texture
    tb = raster_many(pairs, 128, 128)
    ao = lp.ao_bake(bvh, tb, rays=24)
    lp.paint(I_body, tb, ao, D.paint_body, 128, 128, dilate=4, bg='#2E2A55')
    # facade texture
    pf = [(hat, M['fachada'])]  # facade uvs are explicit (planar, front/back/tower sides)
    tf = raster_many(pf, 128, 128)
    lp.paint(I_fac, tf, lp.ao_bake(bvh, tf, rays=16), D.paint_facade, 128, 128, dilate=3, bg='#8A5A00')
    # face atlas: frame 0 rasterised, features drawn per expression cell
    tfa = raster_many([(face, M['rosto'])], 128, 32, uv_xform=lambda u, v: (u * 0.25, v))
    aof = lp.ao_bake(bvh, tfa, rays=24)
    tmp = lp.new_image('_face0', 32, 32)
    t32 = {k: v for k, v in tfa.items() if k[0] < 32}
    lp.paint(tmp, t32, aof, D.paint_face_base, 32, 32, dilate=3, bg='#7A4A30')
    base = list(tmp.pixels)
    px = [0.0] * (128 * 32 * 4)
    for e in range(4):
        for y in range(32):
            for x in range(32):
                c = base[(y * 32 + x) * 4:(y * 32 + x) * 4 + 4]
                f = D.face_features(e, x, y)
                if f: c = lp.srgb(f) + [1.0]
                o = (y * 128 + e * 32 + x) * 4; px[o:o + 4] = c
    I_face.pixels = px; I_face.pack()
    # export
    for o in bpy.data.objects: o.select_set(False)
    dst = os.path.join(OUT, name + '.glb')
    lp.export_glb(dst)
    # previews
    objs = [body, face, hat, hmir, swd, smir] + strips
    lp.render_sheet(os.path.join(PREV, name + '.png'), objs)
    lp.save_png(I_body, os.path.join(PREV, name + '_tex_corpo.png'), 4)
    lp.save_png(I_face, os.path.join(PREV, name + '_tex_rosto.png'), 4)
    lp.save_png(I_fac, os.path.join(PREV, name + '_tex_fachada.png'), 4)
    tris['total'] = sum(tris.values())
    rec = {'name': name, 'tris': tris, 'file': dst, 'seconds': round(time.time() - t0, 1)}
    print('BUILT', json.dumps(rec))
    return rec

for n in names or ['tonho']:
    if n == 'povo':   # every povo_* crowd variant (rigid, vertex colour roles)
        import povo; importlib.reload(povo); povo.build(sys.modules[__name__], OUT, PREV)
    elif n in ('masc1', 'masc2', 'biluca', 'kel', 'kel_papelao', 'dede'):   # supporting cast: canonical person + deform (person.py)
        import person; importlib.reload(person); person.build(sys.modules[__name__], OUT, PREV, n)
    elif n == 'boi':   # rigid parts under the PoseBoi node tree (boi.py owns its build)
        import boi; importlib.reload(boi); boi.build(sys.modules[__name__], OUT, PREV, time.time())
    else:
        build(n)
