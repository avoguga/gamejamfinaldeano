# LEVANTA, BOI! -> Unity: refines the raw protoF .glb exports in Blender 5.1 (background).
#   "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" --background --factory-startup --python refine.py -- [filter]
# In:  LevantaBoi-Unity/Tools~/export/raw/*.glb   (tools: protoF/tools/unity_export/export_models.js)
# Out: LevantaBoi-Unity/Assets/_Project/Art/Models/<Characters|Props|Env>/*.glb
#      LevantaBoi-Unity/Docs/previews/<name>.png (4-view turntable, 1 frame each)
#      LevantaBoi-Unity/Tools~/export/refine_report.json
# Steps per asset: merge by distance, consistent normals on closed parts, PSX budget (planar + collapse decimate per mesh,
# never below a floor per part), smooth/flat shading by kind, pivots kept (Empties = rig nodes), 1 u = 1 m, Y up on export.
import bpy, bmesh, os, sys, json, math
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, redesign; importlib.reload(redesign)

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.path.abspath(os.path.join(HERE, '..', '..'))
RAW = os.path.join(UNITY, 'Tools~', 'export', 'raw')
OUT = os.path.join(UNITY, 'Assets', '_Project', 'Art', 'Models')
PREV = os.path.join(UNITY, 'Docs', 'previews')
os.makedirs(PREV, exist_ok=True)
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
FILT = argv[0] if argv else None

# PSX budgets (triangles for the whole asset), REV_ARTE c0: Tonho 700-800, Mateus 600-700, cast 450-550,
# crowd 60-120 per visible variant (the file carries 3 optional hats), Boi 900-1100.
BUDGET = {'tonho': 780, 'mateus': 680, 'zefa': 560, 'biluca': 540, 'dede': 520, 'kel': 520, 'masc1': 540, 'masc2': 540,
          'boi': 1100, 'povo': 200}
def budget_for(name, tris):
    if name in BUDGET: return BUDGET[name]
    if name.startswith('prop_'): return min(tris, 400)
    return tris  # env: already low-poly role geometry, keep
def folder_for(name):
    if name.startswith('prop_'): return 'Props'
    if name.startswith('env_'): return 'Env'
    return 'Characters'

def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def mesh_tris(o):
    return sum(len(p.vertices) - 2 for p in o.data.polygons)

def is_closed(bm):
    return all(e.is_manifold for e in bm.edges) if bm.edges else False

def clean_mesh(o, flat):
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0006)
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges, dist=1e-5)
    if is_closed(bm):
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(o.data); bm.free()
    for p in o.data.polygons: p.use_smooth = not flat

def decimate(o, ratio):
    if ratio >= 0.999: return
    bpy.context.view_layer.objects.active = o
    for ob in bpy.context.selected_objects: ob.select_set(False)
    o.select_set(True)
    # 1) planar dissolve of near-coplanar faces (cheap, keeps silhouettes); 2) collapse to the target ratio
    t0 = mesh_tris(o)
    m = o.modifiers.new('pl', 'DECIMATE'); m.decimate_type = 'DISSOLVE'; m.angle_limit = math.radians(4); m.delimit = {'UV', 'MATERIAL', 'SEAM'}
    bpy.ops.object.modifier_apply(modifier=m.name)
    t1 = max(1, mesh_tris(o))
    want = t0 * ratio
    if t1 > want * 1.05:
        m = o.modifiers.new('co', 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = max(0.05, want / t1); m.use_collapse_triangulate = True
        m.delimit = {'UV', 'MATERIAL'} if hasattr(m, 'delimit') else m.delimit
        bpy.ops.object.modifier_apply(modifier=m.name)

def render_preview(name, objs, kind):
    # simple 4-view sheet with the Workbench (texture colour, flat studio light); falls back to EEVEE
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 4
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = 256; scn.render.resolution_y = 320; scn.render.film_transparent = False
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get('Background'); bg.inputs[0].default_value = (0.36, 0.34, 0.48, 1); bg.inputs[1].default_value = 1.0
    sun_d = bpy.data.lights.new('sun', 'SUN'); sun_d.energy = 2.2; sun = bpy.data.objects.new('sun', sun_d); scn.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(50), 0, math.radians(30))
    for o in objs:  # nearest filtering in the preview too
        for ms in o.material_slots:
            if ms.material and ms.material.node_tree:
                for n in ms.material.node_tree.nodes:
                    if n.type == 'TEX_IMAGE': n.interpolation = 'Closest'
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    ctr = (mn + mx) / 2; size = max((mx - mn).length, 0.2)
    cam_d = bpy.data.cameras.new('cam'); cam_d.type = 'ORTHO'; cam_d.ortho_scale = max(mx.z - mn.z, (mx - mn).xy.length) * 1.15
    cam = bpy.data.objects.new('cam', cam_d); scn.collection.objects.link(cam); scn.camera = cam
    paths = []
    for i, yaw in enumerate([0, 45, 90, 180]):
        a = math.radians(yaw)
        # Blender is Z-up after glTF import; character front = glTF +Z = Blender -Y
        d = Vector((math.sin(a), -math.cos(a), 0.18)).normalized()
        if kind == 'boi': d = Vector((math.cos(a) * 1, math.sin(a) * -1, 0.18)).normalized()  # Boi front = +X
        cam.location = ctr + d * size * 3
        cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(PREV, '_tmp_%s_%d.png' % (name, i)); scn.render.filepath = p
        bpy.ops.render.render(write_still=True); paths.append(p)
    # stitch the 4 views side by side
    imgs = [bpy.data.images.load(p) for p in paths]
    W, H = imgs[0].size; sheet = bpy.data.images.new('sheet_' + name, W * 4, H)
    px = [0.0] * (W * 4 * H * 4)
    for k, im in enumerate(imgs):
        src = list(im.pixels)
        for y in range(H):
            row = src[y * W * 4:(y + 1) * W * 4]; o0 = (y * W * 4 + k * W) * 4
            px[o0:o0 + W * 4] = row
    sheet.pixels = px; sheet.filepath_raw = os.path.join(PREV, name + '.png'); sheet.file_format = 'PNG'; sheet.save()
    for p in paths:
        try: os.remove(p)
        except Exception: pass
    bpy.data.objects.remove(cam)

def ensure_uv_export(mat):
    # Blender's glTF exporter writes UV layers only for materials that sample a texture. Env/crowd materials are vertex-colour
    # only, so TEXCOORD_1 (ink, role) would be dropped: multiply the vertex colour by a 4x4 white texture on UVMap.
    if mat is None or not mat.use_nodes or mat.get('lb_uvfix'): return
    nt = mat.node_tree
    img = bpy.data.images.get('lb_white4') or bpy.data.images.new('lb_white4', 4, 4)
    img.pixels = [1.0] * 64; img.pack()
    vc_links = [l for l in nt.links if l.from_node.type == 'VERTEX_COLOR']
    if not vc_links: return
    tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img; tex.interpolation = 'Closest'
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = 'UVMap'; nt.links.new(uvn.outputs['UV'], tex.inputs['Vector'])
    for l in vc_links:
        to = l.to_socket; frm = l.from_socket; nt.links.remove(l)
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1.0
        nt.links.new(frm, mix.inputs[6]); nt.links.new(tex.outputs['Color'], mix.inputs[7]); nt.links.new(mix.outputs[2], to)
    mat['lb_uvfix'] = 1

def process(fn, report):
    name = os.path.splitext(fn)[0]
    clear()
    ctx = {}
    if name == 'biluca': ctx['sword'] = redesign.borrow_tonho_sword(RAW)  # REV_ARTE c2: long sword (before the import)
    bpy.ops.import_scene.gltf(filepath=os.path.join(RAW, fn), merge_vertices=False)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    kind = 'env' if name.startswith('env_') else ('prop' if name.startswith('prop_') else ('boi' if name == 'boi' else 'char'))
    flat = kind in ('env',) or name == 'povo'
    t_in = sum(mesh_tris(o) for o in meshes)
    for o in meshes:
        # meshes may be shared (instanced knots): make single user so modifiers apply
        if o.data.users > 1: o.data = o.data.copy()
        clean_mesh(o, flat)
        # env/crowd materials are vertex-colour only: keep TEXCOORD_0/1 (ink, role) in the export
        if kind == 'env' or name == 'povo':
            for ms in o.material_slots: ensure_uv_export(ms.material)
    exempt, protect = redesign.pre(name, ctx)  # REV_ARTE passes (pivots, materials, borrowed parts)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    t_clean = sum(mesh_tris(o) for o in meshes)
    tgt = budget_for(name, t_clean) - redesign.EXTRA.get(name, 0)
    if t_clean > tgt:
        # per-mesh ratio with a floor: tiny parts (eyes, knots, buttons) and exempt parts are not touched;
        # protected parts (hands, head) get sqrt(ratio)
        floor = 24
        big = [o for o in meshes if mesh_tris(o) > floor and o.name not in exempt]
        small_sum = sum(mesh_tris(o) for o in meshes if o not in big)
        bp = sum(mesh_tris(o) for o in big if o.name in protect); bn = sum(mesh_tris(o) for o in big if o.name not in protect)
        lo_r, hi_r = 0.05, 1.0
        for _ in range(40):
            r = (lo_r + hi_r) / 2
            if small_sum + bn * r + bp * math.sqrt(r) > tgt: hi_r = r
            else: lo_r = r
        r = max(0.08, lo_r)
        for o in big: decimate(o, math.sqrt(r) if o.name in protect else r)
    added = redesign.post(name, ctx)
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    t_out = sum(mesh_tris(o) for o in meshes)
    # export
    sub = os.path.join(OUT, folder_for(name)); os.makedirs(sub, exist_ok=True)
    dst = os.path.join(sub, name + '.glb')
    bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_yup=True, export_extras=True, export_apply=False,
                              export_vertex_color='ACTIVE', export_all_vertex_colors=True, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_animations=False, export_cameras=False, export_lights=False)
    try: render_preview(name, meshes, kind)
    except Exception as e: print('PREVIEW FAILED', name, e)
    if name == 'povo':  # REV_ARTE c4: back-row LOD (~24-40 tris), no hats, same pivots (armL/armR) and cloth roles
        # keep the 3 optional hats (Roda uses LOD1; unity-setup shows 0 or 1), each cut to ~10 tris; body ~40
        n_mesh = len(meshes)
        def under_hat(o):
            q = o
            while q is not None:
                if q.name.startswith('hat_'): return True
                q = q.parent
            return False
        lm = [o for o in bpy.data.objects if o.type == 'MESH']
        hm = [o for o in lm if under_hat(o)]; bm = [o for o in lm if o not in hm]
        for o in bm: decimate(o, (12.0 if o.parent and o.parent.name.startswith('arm') else 64.0) / max(1, mesh_tris(o)))
        for o in hm: decimate(o, 10.0 / max(1, mesh_tris(o)))
        bpy.ops.export_scene.gltf(filepath=os.path.join(sub, 'povo_lod1.glb'), export_format='GLB', export_yup=True, export_extras=True,
                                  export_vertex_color='ACTIVE', export_all_vertex_colors=True, export_texcoords=True, export_normals=True,
                                  export_animations=False, export_cameras=False, export_lights=False)
        report.append({'name': 'povo_lod1', 'kind': 'crowd', 'tris_out': sum(mesh_tris(o) for o in lm), 'file': 'Assets/_Project/Art/Models/Characters/povo_lod1.glb'})
    rec = {'name': name, 'kind': kind, 'tris_raw': t_in, 'tris_clean': t_clean, 'tris_out': t_out, 'budget': tgt,
           'nodes': len([o for o in bpy.data.objects if o.type == 'EMPTY']), 'meshes': n_mesh if name == 'povo' else len(meshes), 'added': [a.name for a in added], 'file': os.path.relpath(dst, UNITY).replace('\\', '/')}
    report.append(rec); print('REFINED', json.dumps(rec))

# names built by the skinned cast generator (Tools~/blender/cast/build_cast.py, owner: modelador) are never overwritten here
_owned = os.path.join(HERE, 'cast', 'OWNED.txt')
OWNED = {l.strip() for l in open(_owned, encoding='utf-8') if l.strip() and not l.startswith('#')} if os.path.exists(_owned) else set()
report = []
for fn in sorted(os.listdir(RAW)):
    if not fn.endswith('.glb'): continue
    if fn[:-4] in OWNED: print('SKIP (cast/OWNED.txt)', fn); continue
    if FILT and not __import__('re').search(FILT, fn): continue
    try: process(fn, report)
    except Exception as e:
        import traceback; traceback.print_exc(); report.append({'name': fn, 'error': str(e)})
rp = os.path.join(UNITY, 'Tools~', 'export', 'refine_report.json')
old = []
if FILT and os.path.exists(rp):
    old = [r for r in json.load(open(rp)) if r.get('name') not in {x.get('name') for x in report}]
json.dump(old + report, open(rp, 'w'), indent=1)
print('DONE', len(report))
