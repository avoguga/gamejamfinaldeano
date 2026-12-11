# LEVANTA, BOI! prop kit (ARTISTA 3D, 12/2026): tiny face builder for rigid PSX props (keycaps, obstacles).
# Blender Z up; glTF export with Y up -> Blender -Y = glTF +Z.
# Faces carry a colour (linear) per face or per corner and optional UVs. One mesh object per node.
import bpy, math, os
from mathutils import Vector

PAL = {  # protoF palette (lp.py) + UI spec (ui_critica/SPEC_UI_GAME.md)
    'breu': '#0E0B1F', 'anilNoite': '#1D1838', 'anil': '#2E2A55', 'lilas': '#4A4778', 'lavanda': '#7473A0', 'taipa': '#8F7A6E',
    'areia': '#B79F86', 'calQ': '#D9C4A3', 'cal': '#F1E6CC', 'telha': '#8E4436', 'folhaS': '#1F3B32', 'folha': '#3F6E45',
    'encS': '#5C0F24', 'enc': '#C21E3A', 'rosaChita': '#F0506A', 'ouroS': '#8A5A00', 'ouro': '#F2B822', 'ouroL': '#FFE58A',
    'anilT': '#0E2A7A', 'azul': '#2457D6', 'azulC': '#6FA8FF', 'verde': '#138A4A', 'rosa': '#E8409A', 'laranja': '#FF7A1A',
    'peleS': '#3A1E16', 'pele': '#7A4A30', 'peleL': '#B47A52', 'marrom': '#5A3424', 'branco': '#FFFFFF',
    # UI spec
    'tinta': '#0B0E1A', 'creme': '#F2E2C4', 'exc': '#FFD23F', 'noite': '#1C1830', 'lima': '#C8FF3C',
}

def srgb(h):
    h = PAL.get(h, h).lstrip('#'); return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))

def lin(h):
    if not isinstance(h, str): return tuple(h)
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in srgb(h))

def mul(c, k): c = lin(c); return tuple(min(1.0, x * k) for x in c)

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

class MB:
    """mesh builder: verts + faces (idx, colours per corner (linear), uvs per corner or None)"""
    def __init__(s): s.V, s.F = [], []

    def v(s, p): s.V.append(Vector(p)); return len(s.V) - 1

    def poly(s, pts, col, uv=None, out=None):
        idx = [s.v(p) for p in pts]
        cols = col if (isinstance(col, list)) else [col] * len(idx)
        cols = [lin(c) for c in cols]
        if out is not None:
            n = normal([s.V[i] for i in idx])
            if n.dot(Vector(out)) < 0:
                idx = idx[::-1]; cols = cols[::-1]; uv = uv[::-1] if uv else None
        s.F.append((tuple(idx), cols, uv)); return len(s.F) - 1

    def quad(s, a, b, c, d, col, uv=None, out=None): return s.poly([a, b, c, d], col, uv, out)

    def box(s, c, sz, col, skip=(), shade=True):
        """axis box; col = colour or dict {+x,-x,+y,-y,+z,-z}; skip = face keys not to build"""
        cx, cy, cz = c; hx, hy, hz = sz[0] / 2, sz[1] / 2, sz[2] / 2
        P = lambda x, y, z: (cx + x * hx, cy + y * hy, cz + z * hz)
        faces = {
            '+x': [P(1, -1, -1), P(1, 1, -1), P(1, 1, 1), P(1, -1, 1)],
            '-x': [P(-1, -1, -1), P(-1, -1, 1), P(-1, 1, 1), P(-1, 1, -1)],
            '+y': [P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1)],
            '-y': [P(-1, -1, -1), P(1, -1, -1), P(1, -1, 1), P(-1, -1, 1)],
            '+z': [P(-1, -1, 1), P(1, -1, 1), P(1, 1, 1), P(-1, 1, 1)],
            '-z': [P(-1, -1, -1), P(-1, 1, -1), P(1, 1, -1), P(1, -1, -1)],
        }
        outs = {'+x': (1, 0, 0), '-x': (-1, 0, 0), '+y': (0, 1, 0), '-y': (0, -1, 0), '+z': (0, 0, 1), '-z': (0, 0, -1)}
        for k, pts in faces.items():
            if k in skip: continue
            cc = col[k] if isinstance(col, dict) else col
            s.quad(*pts, cc, out=outs[k])

    def prism(s, c, r0, r1, z0, z1, n, col_side, col_top=None, col_bot=None, rot=0.0, ry=None):
        """n-gon frustum around vertical axis at c (x,y), radius r0 at z0 -> r1 at z1 (ry scales Y)"""
        ry = ry or 1.0
        ring = lambda r, z: [(c[0] + math.cos(rot + i * 2 * math.pi / n) * r, c[1] + math.sin(rot + i * 2 * math.pi / n) * r * ry, z) for i in range(n)]
        a, b = ring(r0, z0), ring(r1, z1)
        for i in range(n):
            j = (i + 1) % n
            mid = Vector(((a[i][0] + a[j][0]) / 2 - c[0], (a[i][1] + a[j][1]) / 2 - c[1], 0))
            cs = col_side(i) if callable(col_side) else col_side
            s.quad(a[i], a[j], b[j], b[i], cs, out=mid)
        if col_top is not None and r1 > 1e-4: s.poly(b, col_top, out=(0, 0, 1))
        if col_bot is not None and r0 > 1e-4: s.poly(a, col_bot, out=(0, 0, -1))
        return a, b

    def tris(s): return sum(len(f[0]) - 2 for f in s.F)

def normal(pts):
    n = Vector((0, 0, 0))
    for i in range(len(pts)):
        a, b = pts[i], pts[(i + 1) % len(pts)]
        n.x += (a.y - b.y) * (a.z + b.z); n.y += (a.z - b.z) * (a.x + b.x); n.z += (a.x - b.x) * (a.y + b.y)
    return n.normalized() if n.length > 1e-12 else Vector((0, 0, 1))

def to_object(mb, name, mat, parent=None, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in mb.V], [], [f[0] for f in mb.F])
    me.update()
    ca = me.color_attributes.new('Color', 'FLOAT_COLOR', 'CORNER')
    uvl = me.uv_layers.new(name='UVMap')
    for pi, poly in enumerate(me.polygons):
        f = mb.F[pi]
        for k, li in enumerate(poly.loop_indices):
            c = f[1][k]; ca.data[li].color = (c[0], c[1], c[2], 1.0)
            uvl.data[li].uv = f[2][k] if f[2] else (0.5, 0.5)
        poly.use_smooth = False
    me.color_attributes.active_color = ca
    try: me.color_attributes.render_color_index = 0
    except Exception: pass
    if mat: me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    if parent: o.parent = parent
    o.location = loc
    return o

def empty(name, parent=None, loc=(0, 0, 0)):
    o = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(o)
    if parent: o.parent = parent
    o.location = loc; return o

def mat_vcol(name):
    """lit material, vertex colour -> base colour (props through WorldBuilder.SpawnProp keep COLOR_0)"""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF'); bsdf.inputs['Roughness'].default_value = 1.0
    try: bsdf.inputs['Specular IOR Level'].default_value = 0.0
    except Exception: pass
    vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Color'
    nt.links.new(vc.outputs['Color'], bsdf.inputs['Base Color'])
    m.use_backface_culling = True
    return m

def mat_unlit_tex(name, img):
    """KHR_materials_unlit: image colour straight into the output (the glTF exporter detects it), nearest"""
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes):
        if n.type != 'OUTPUT_MATERIAL': nt.nodes.remove(n)
    out = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL'][0]
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Closest'
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = 'UVMap'
    nt.links.new(uvn.outputs['UV'], t.inputs['Vector']); nt.links.new(t.outputs['Color'], out.inputs['Surface'])
    m.use_backface_culling = True
    return m

def export_glb(path, animations=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    kw = dict(filepath=path, export_format='GLB', export_yup=True, export_extras=True, export_apply=False,
              export_vertex_color='ACTIVE', export_all_vertex_colors=True, export_texcoords=True, export_normals=True,
              export_materials='EXPORT', export_animations=animations, export_cameras=False, export_lights=False)
    if animations:
        kw.update(export_animation_mode='ACTIONS', export_force_sampling=False, export_optimize_animation_size=False)
    bpy.ops.export_scene.gltf(**kw)

def glb_info(path):
    import json, struct
    b = open(path, 'rb').read(); l = struct.unpack('<I', b[12:16])[0]; j = json.loads(b[20:20 + l])
    tris = 0
    for m in j['meshes']:
        for p in m['primitives']: tris += j['accessors'][p['indices']]['count'] // 3
    return {'nodes': [n.get('name') for n in j['nodes']], 'tris': tris, 'materials': [m['name'] for m in j.get('materials', [])],
            'animations': [a.get('name') for a in j.get('animations', [])],
            'unlit': any('KHR_materials_unlit' in m.get('extensions', {}) for m in j.get('materials', []))}

# ------------------------------------------------------------------ preview rendering
def setup_render(w, h, bg=(0.36, 0.34, 0.48)):
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 1
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = w; scn.render.resolution_y = h; scn.render.film_transparent = False
    scn.render.filter_size = 0.0
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    b = scn.world.node_tree.nodes.get('Background'); b.inputs[0].default_value = tuple(lin(bg) if isinstance(bg, str) else bg) + (1,); b.inputs[1].default_value = 1.0
    return scn

def camera(name='cam', ortho=None, lens=35):
    cd = bpy.data.cameras.new(name)
    if ortho: cd.type = 'ORTHO'; cd.ortho_scale = ortho
    else: cd.lens = lens
    c = bpy.data.objects.new(name, cd); bpy.context.scene.collection.objects.link(c); bpy.context.scene.camera = c
    return c

def look(cam, eye, target):
    cam.location = Vector(eye)
    cam.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()

def render(path):
    bpy.context.scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
