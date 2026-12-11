# LEVANTA, BOI! crowd variants for the roda (onlookers), built from scratch in Blender (own work, CC0).
#   blender --background --factory-startup --python Tools~/blender/crowd_variants.py -- [filter]
# Output: Assets/_Project/Art/Models/Characters/povo_<variant>.glb, Docs/previews/povo_<variant>.png,
#         Docs/previews/povo_variantes.png (lineup: baked colours on top, random role recolour below).
# Same contract as povo.glb (ActorRig Kind.Povo): nodes body, armL, armR (palm pivots at the shoulder), 0..n optional hat_*
# (ActorRig shows 0 or 1). Material M_crowd_vc borrowed from povo.glb (white 4x4 x vertex colour).
# TEXCOORD_1 = (ink 12/255, role/255): role 0 skin, 1 shirt, 2 hair, 3 trousers/skirt, 4 detail (recoloured per instance by
# ActorRig.VaryCrowd); role 5 = FIXED colour (VaryCrowd skips roles >= 5): straw, leather, cane, white hair, eyes, shoes.
# Blender is Z-up, front = -Y (glTF +Z). The importer/exporter flips V, so uv1.v is written as 1 - role/255.
import bpy, os, sys, math, json, random

# RETIRED (11/12/2026): the povo variants are now built by MODELADOR's Tools~/blender/cast/povo.py (same contract, new craft).
# Running this file would overwrite them with the old crowd, so it stops unless --force is given.
if '--force' not in sys.argv:
    print('crowd_variants.py is retired: the povo glbs are produced by  blender --background --factory-startup --python '
          'Tools~/blender/cast/build_cast.py -- povo   (see Tools~/blender/cast/OWNED.txt). Pass --force to run the old builder anyway.')
    sys.exit(0)
from mathutils import Vector

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
CHAR = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Models', 'Characters')
PREV = os.path.join(ROOT, 'Docs', 'previews')
ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
INK = 12  # the ink id povo.glb carries
FIX = 5

def srgb(h):
    h = h.lstrip('#'); return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))

# ------------------------------------------------------------------ mesh kit
class Kit:
    def __init__(self): self.v, self.f, self.role, self.col = [], [], [], []
    def face(self, idx, role, col):
        self.f.append(tuple(idx)); self.role.append(role); self.col.append(srgb(col))
    def add(self, pts):
        o = len(self.v); self.v += [tuple(p) for p in pts]; return o
    def prism(self, cx, cy, z0, z1, r0, r1, n, role, col, top=False, bot=False, rot=0.0, sh=(0, 0)):
        """n-sided frustum; r = (rx, ry); sh shifts the top ring (lean)"""
        b = [(cx + r0[0] * math.cos(rot + 2 * math.pi * i / n), cy + r0[1] * math.sin(rot + 2 * math.pi * i / n), z0) for i in range(n)]
        t = [(cx + sh[0] + r1[0] * math.cos(rot + 2 * math.pi * i / n), cy + sh[1] + r1[1] * math.sin(rot + 2 * math.pi * i / n), z1) for i in range(n)]
        ob = self.add(b); ot = self.add(t)
        for i in range(n):
            j = (i + 1) % n; self.face((ob + i, ob + j, ot + j, ot + i), role, col)
        if top: self.face([ot + i for i in range(n)], role, col)
        if bot: self.face([ob + i for i in reversed(range(n))], role, col)
    def box(self, x0, x1, y0, y1, z0, z1, role, col, drop=()):
        o = self.add([(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)])
        F = {'-z': (0, 3, 2, 1), '+z': (4, 5, 6, 7), '-y': (0, 1, 5, 4), '+x': (1, 2, 6, 5), '+y': (2, 3, 7, 6), '-x': (3, 0, 4, 7)}
        for k, f in F.items():
            if k not in drop: self.face([o + i for i in f], role, col)
    def disc2(self, cx, cy, z, rx, ry, n, role, col, rot=0.0):
        """flat n-gon, both faces (brims)"""
        ring = [(cx + rx * math.cos(rot + 2 * math.pi * i / n), cy + ry * math.sin(rot + 2 * math.pi * i / n), z) for i in range(n)]
        self.tri2(ring, role, col)
    def tri2(self, pts, role, col):
        """polygon with both faces; the back face gets its own vertices (from_pydata drops a face that reuses a vertex set)"""
        o = self.add(pts); self.face([o + i for i in range(len(pts))], role, col)
        o = self.add(pts); self.face([o + i for i in reversed(range(len(pts)))], role, col)
    def quad2(self, a, b, c, d, role, col):
        self.tri2([a, b, c, d], role, col)
    def tris(self): return sum(len(f) - 2 for f in self.f)

def eyes(k, yf, z, dx, hw, hh=0.016):
    for s in (-1, 1):
        o = k.add([(s * dx - hw, yf, z - hh), (s * dx + hw, yf, z - hh), (s * dx + hw, yf, z + hh), (s * dx - hw, yf, z + hh)])
        k.face((o, o + 1, o + 2, o + 3), FIX, '#0E0B1F')

def arm(k, x, ztop, zelbow, zhand, rs, rf, sleeve_role, sleeve_col, skin_col, y=0.0):
    """sleeve (shoulder cap) + forearm/hand (hand cap); prisms are built bottom-up so the winding faces out"""
    k.prism(x, y, zelbow, ztop, (rs * 0.9, rs * 0.9), (rs, rs), 4, sleeve_role, sleeve_col, top=True, rot=math.pi / 4)
    k.prism(x, y, zhand, zelbow, (rf * 0.85, rf * 0.85), (rf, rf), 4, 0, skin_col, bot=True, rot=math.pi / 4)

# ------------------------------------------------------------------ variants
SKIN = '#A0684A'

def v_leque():
    """woman with a hand fan (leque) in the right hand; long skirt, hair bun. Hats: lenco (headscarf), flor (flower)."""
    P = {'body': Kit(), 'armL': Kit(), 'armR': Kit(), 'hat_lenco': Kit(), 'hat_flor': Kit()}
    b = P['body']
    for s in (-1, 1): b.box(s * 0.07 - 0.045, s * 0.07 + 0.045, -0.09, 0.04, 0, 0.06, FIX, '#2A1A14', drop=('-z',))
    b.prism(0, 0, 0.05, 0.80, (0.27, 0.24), (0.15, 0.12), 8, 3, '#4A4778')
    b.prism(0, 0, 0.78, 1.12, (0.15, 0.11), (0.19, 0.12), 6, 1, '#C21E3A', top=True)
    b.prism(0, 0, 1.12, 1.36, (0.10, 0.105), (0.105, 0.11), 6, 0, SKIN, top=True)
    eyes(b, -0.0975, 1.265, 0.036, 0.012)
    b.box(-0.115, 0.115, -0.11, 0.12, 1.31, 1.41, 2, '#1D1838')
    b.box(-0.11, 0.11, 0.06, 0.125, 1.16, 1.33, 2, '#1D1838', drop=('+z',))
    b.box(-0.06, 0.06, 0.11, 0.20, 1.29, 1.40, 2, '#1D1838', drop=('-y',))
    piv = {'armL': (-0.23, 0, 1.09), 'armR': (0.23, 0, 1.09)}
    for nm, (x, y, z) in piv.items():
        arm(P[nm], x, 1.11, 0.86, 0.60, 0.05, 0.04, 1, '#C21E3A', SKIN)
    # fan: 5 pleats in the frontal plane, fanning up from the right hand, alternating detail (recoloured) / cream (fixed)
    a = P['armR']; hx, hy, hz = 0.25, -0.07, 0.60; R = 0.21
    for i in range(5):
        a0 = math.radians(35 + i * 22); a1 = math.radians(35 + (i + 1) * 22)
        p0 = (hx, hy, hz); p1 = (hx + R * math.cos(a0), hy, hz + R * math.sin(a0)); p2 = (hx + R * math.cos(a1), hy, hz + R * math.sin(a1))
        role, col = (4, '#E8409A') if i % 2 == 0 else (FIX, '#F1E6CC')
        a.tri2([p0, p1, p2], role, col)
    h = P['hat_lenco']
    h.box(-0.125, 0.125, -0.12, 0.13, 1.33, 1.43, 4, '#F2B822', drop=('-z',))
    h.box(-0.03, 0.03, 0.12, 0.17, 1.20, 1.34, 4, '#F2B822', drop=('-y',))
    f = P['hat_flor']; cx, cy, cz, r = 0.10, 0.07, 1.38, 0.045
    f.quad2((cx - r, cy, cz - r), (cx + r, cy, cz - r), (cx + r, cy, cz + r), (cx - r, cy, cz + r), 4, '#E8409A')
    f.quad2((cx, cy - r, cz - r), (cx, cy + r, cz - r), (cx, cy + r, cz + r), (cx, cy - r, cz + r), 4, '#E8409A')
    return P, piv

def v_crianca():
    """child, ~1.0 u, big head, shorts. Hats: bone (cap with visor), palha (small straw hat, fixed colour)."""
    P = {'body': Kit(), 'armL': Kit(), 'armR': Kit(), 'hat_bone': Kit(), 'hat_palha': Kit()}
    b = P['body']
    for s in (-1, 1):
        b.box(s * 0.06 - 0.04, s * 0.06 + 0.04, -0.075, 0.035, 0, 0.05, FIX, '#3A1E16', drop=('-z',))
        b.prism(s * 0.06, 0, 0.05, 0.36, (0.04, 0.04), (0.042, 0.042), 4, 0, SKIN, rot=math.pi / 4)
    b.prism(0, 0, 0.32, 0.50, (0.13, 0.09), (0.13, 0.09), 6, 3, '#2E2A55', bot=True)
    b.prism(0, 0, 0.48, 0.72, (0.13, 0.09), (0.14, 0.09), 6, 1, '#F2B822', top=True)
    b.prism(0, 0, 0.72, 0.98, (0.115, 0.12), (0.115, 0.12), 6, 0, SKIN, top=True)
    eyes(b, -0.107, 0.845, 0.042, 0.014, 0.019)
    b.box(-0.125, 0.125, -0.125, 0.13, 0.92, 1.00, 2, '#0E0B1F')
    b.box(-0.12, 0.12, 0.07, 0.135, 0.78, 0.93, 2, '#0E0B1F', drop=('+z',))
    piv = {'armL': (-0.165, 0, 0.70), 'armR': (0.165, 0, 0.70)}
    for nm, (x, y, z) in piv.items(): arm(P[nm], x, 0.71, 0.60, 0.43, 0.04, 0.035, 1, '#F2B822', SKIN)
    h = P['hat_bone']
    h.box(-0.13, 0.13, -0.13, 0.135, 0.95, 1.03, 4, '#2457D6', drop=('-z',))
    h.box(-0.09, 0.09, -0.24, -0.13, 0.95, 0.97, 4, '#2457D6', drop=('+y',))
    p = P['hat_palha']
    p.disc2(0, 0, 0.95, 0.20, 0.20, 8, FIX, '#D8B868', rot=math.pi / 8)
    p.prism(0, 0, 0.95, 1.05, (0.125, 0.125), (0.10, 0.10), 6, FIX, '#C8A452', top=True)
    return P, piv

def v_idoso():
    """elder, stooped, white hair and moustache, cane planted at the right side (body child). Hat: palha (fixed straw)."""
    P = {'body': Kit(), 'armL': Kit(), 'armR': Kit(), 'hat_palha': Kit()}
    b = P['body']; lean = -0.06
    for s in (-1, 1):
        b.box(s * 0.08 - 0.045, s * 0.08 + 0.045, -0.10, 0.04, 0, 0.06, FIX, '#2A1A14', drop=('-z',))
        b.prism(s * 0.08, 0, 0.05, 0.60, (0.065, 0.07), (0.075, 0.075), 4, 3, '#8F7A6E', rot=math.pi / 4)
    b.prism(0, 0, 0.56, 0.70, (0.17, 0.12), (0.17, 0.12), 6, 3, '#8F7A6E', bot=True)
    b.prism(0, 0, 0.68, 1.02, (0.17, 0.12), (0.19, 0.13), 6, 1, '#F1E6CC', top=True, sh=(0, lean))
    hy = lean - 0.01
    b.prism(0, hy, 1.02, 1.25, (0.10, 0.105), (0.10, 0.105), 6, 0, SKIN, top=True)
    yf = hy - 0.105 * math.sin(math.pi / 3)
    eyes(b, yf - 0.003, 1.165, 0.036, 0.012, 0.010)
    b.box(-0.045, 0.045, yf - 0.014, yf + 0.002, 1.10, 1.125, FIX, '#E8E2D8', drop=('+y',))
    b.box(-0.11, 0.11, hy + 0.035, hy + 0.115, 1.08, 1.20, FIX, '#E8E2D8', drop=('+z',))
    cx, cy = 0.31, -0.13  # cane
    b.prism(cx, cy, 0, 0.62, (0.016, 0.016), (0.016, 0.016), 4, FIX, '#5A3424', rot=math.pi / 4)
    b.box(cx - 0.016, cx + 0.07, cy - 0.016, cy + 0.016, 0.62, 0.65, FIX, '#5A3424')
    piv = {'armL': (-0.22, lean * 0.7, 0.98), 'armR': (0.22, lean * 0.7, 0.98)}
    for nm, (x, y, z) in piv.items(): arm(P[nm], x, 0.99, 0.76, 0.55, 0.05, 0.04, 1, '#F1E6CC', SKIN, y=y)
    p = P['hat_palha']
    p.disc2(0, hy, 1.21, 0.24, 0.24, 8, FIX, '#D8B868', rot=math.pi / 8)
    p.prism(0, hy, 1.21, 1.33, (0.12, 0.125), (0.10, 0.105), 6, FIX, '#C8A452', top=True)
    return P, piv

def v_vaqueiro():
    """cowhand in a leather gibao with a neck scarf (detail role); boots. Hat: couro (half-moon leather hat, gold star)."""
    P = {'body': Kit(), 'armL': Kit(), 'armR': Kit(), 'hat_couro': Kit()}
    b = P['body']; LEA = '#6B3F22'
    for s in (-1, 1):
        b.box(s * 0.08 - 0.05, s * 0.08 + 0.05, -0.11, 0.05, 0, 0.14, FIX, '#3A1E16', drop=('-z',))
        b.prism(s * 0.08, 0, 0.12, 0.62, (0.065, 0.065), (0.075, 0.075), 4, 3, '#1F3B32', rot=math.pi / 4)
    b.prism(0, 0, 0.58, 0.72, (0.18, 0.12), (0.18, 0.12), 6, 3, '#1F3B32', bot=True)
    b.prism(0, 0, 0.70, 1.08, (0.18, 0.12), (0.21, 0.13), 6, FIX, LEA, top=True)
    b.prism(0, 0, 1.04, 1.11, (0.10, 0.095), (0.085, 0.085), 6, 4, '#C21E3A')
    b.prism(0, 0, 1.10, 1.34, (0.10, 0.105), (0.10, 0.105), 6, 0, SKIN, top=True)
    eyes(b, -0.094, 1.235, 0.036, 0.012)
    b.box(-0.105, 0.105, 0.04, 0.11, 1.14, 1.32, 2, '#3A1E16', drop=('+z',))
    piv = {'armL': (-0.24, 0, 1.05), 'armR': (0.24, 0, 1.05)}
    for nm, (x, y, z) in piv.items(): arm(P[nm], x, 1.07, 0.82, 0.58, 0.055, 0.042, FIX, LEA, SKIN)
    h = P['hat_couro']
    h.prism(0, 0, 1.30, 1.46, (0.115, 0.12), (0.09, 0.10), 6, FIX, LEA, top=True)
    h.disc2(0, 0, 1.31, 0.20, 0.25, 8, FIX, '#5A3424', rot=math.pi / 8)
    # half-moon: the front brim turned up
    h.quad2((-0.17, -0.20, 1.31), (0.17, -0.20, 1.31), (0.13, -0.24, 1.44), (-0.13, -0.24, 1.44), FIX, '#5A3424')
    o = h.add([(-0.035, -0.247, 1.355), (0.035, -0.247, 1.355), (0.0, -0.257, 1.415)])  # gold star stamp on the flap
    h.face((o, o + 1, o + 2), FIX, '#E8B830')
    return P, piv

VARIANTS = {'povo_leque': v_leque, 'povo_crianca': v_crianca, 'povo_idoso': v_idoso, 'povo_vaqueiro': v_vaqueiro}

# ------------------------------------------------------------------ build / export
def borrow_material():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(CHAR, 'povo.glb'))
    mat = bpy.data.materials['M_crowd_vc']; mat.use_fake_user = True
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    return mat

def kit_object(name, kit, parent, pivot, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(v) - Vector(pivot) for v in kit.v], [], kit.f)
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    ca = me.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER')
    me.update()
    for p in me.polygons:
        n = p.normal; lum = max(0.62, min(1.08, 0.80 + 0.20 * n.z - 0.10 * n.y + 0.04 * n.x))
        c = kit.col[p.index]; r = kit.role[p.index]
        for li in p.loop_indices:
            l0.data[li].uv = (0.0, 0.0); l1.data[li].uv = (INK / 255.0, 1.0 - r / 255.0)
            ca.data[li].color_srgb = (c[0] * lum, c[1] * lum, c[2] * lum, 1.0)
        p.use_smooth = False
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.parent = parent; o.location = (0, 0, 0)
    return o

def build(name, fn, mat):
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    P, piv = fn()
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    report = {'name': name, 'kind': 'crowd', 'parts': {}}
    for node, kit in P.items():
        e = bpy.data.objects.new(node, None); bpy.context.scene.collection.objects.link(e); e.parent = root
        pv = piv.get(node, (0, 0, 0)); e.location = pv
        kit_object(node + '_m0', kit, e, pv, mat)
        report['parts'][node] = kit.tris()
    bpy.context.view_layer.update()
    report['tris_out'] = sum(report['parts'].values())
    report['tris_max_visible'] = report['tris_out'] - sum(sorted([v for k, v in report['parts'].items() if k.startswith('hat_')])[:-1] or [0])
    dst = os.path.join(CHAR, name + '.glb')
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_yup=True, export_extras=True,
                              export_vertex_color='ACTIVE', export_all_vertex_colors=True, export_texcoords=True, export_normals=True,
                              export_animations=False, export_cameras=False, export_lights=False)
    report['file'] = os.path.relpath(dst, ROOT).replace('\\', '/')
    return report

# ------------------------------------------------------------------ previews
def setup_render(w, h):
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 4
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = w; scn.render.resolution_y = h
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get('Background'); bg.inputs[0].default_value = (0.36, 0.34, 0.48, 1); bg.inputs[1].default_value = 1.0
    if not bpy.data.objects.get('sun'):
        sd = bpy.data.lights.new('sun', 'SUN'); sd.energy = 2.2; s = bpy.data.objects.new('sun', sd); scn.collection.objects.link(s)
        s.rotation_euler = (math.radians(50), 0, math.radians(30))
    cam = bpy.data.objects.get('cam')
    if not cam:
        cd = bpy.data.cameras.new('cam'); cam = bpy.data.objects.new('cam', cd); scn.collection.objects.link(cam)
    scn.camera = cam
    return scn, cam

def stitch(paths, out, cols=None):
    imgs = [bpy.data.images.load(p) for p in paths]
    W, H = imgs[0].size; n = len(imgs); cols = cols or n; rows = (n + cols - 1) // cols
    sheet = bpy.data.images.new('sheet', W * cols, H * rows); px = [0.0] * (W * cols * H * rows * 4)
    for k, im in enumerate(imgs):
        src = list(im.pixels); cx = k % cols; cy = rows - 1 - k // cols
        for y in range(H):
            o0 = ((cy * H + y) * W * cols + cx * W) * 4; px[o0:o0 + W * 4] = src[y * W * 4:(y + 1) * W * 4]
    sheet.pixels = px; sheet.filepath_raw = out; sheet.file_format = 'PNG'; sheet.save()
    for p in paths: os.remove(p)

def preview4(name):
    scn, cam = setup_render(256, 320)
    cam.data.type = 'ORTHO'; objs = [o for o in bpy.data.objects if o.type == 'MESH']
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c); mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
    ctr = (mn + mx) / 2; cam.data.ortho_scale = max(mx.z - mn.z, (mx - mn).xy.length) * 1.15
    paths = []
    for i, yaw in enumerate([0, 45, 90, 180]):
        a = math.radians(yaw); d = Vector((math.sin(a), -math.cos(a), 0.18)).normalized()
        cam.location = ctr + d * 6; cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        p = os.path.join(PREV, '_tmp_%s_%d.png' % (name, i)); scn.render.filepath = p; bpy.ops.render.render(write_still=True); paths.append(p)
    stitch(paths, os.path.join(PREV, name + '.png'))

PAL = {0: ['#7A4A30', '#B47A52', '#5C3A28', '#D09870', '#8E5A3A', '#A0684A'],
       1: ['#C21E3A', '#F2B822', '#2457D6', '#138A4A', '#E8409A', '#FF7A1A', '#F1E6CC', '#7B2CBF', '#2E7480', '#FFE58A', '#6FA8FF'],
       2: ['#0E0B1F', '#3A1E16', '#1D1838', '#5A3424', '#2A1A14'],
       3: ['#3A1E16', '#1F3B32', '#4A4778', '#8F7A6E', '#F1E6CC', '#2E2A55', '#5A3424']}
PAL[4] = PAL[1]

def recolour(objs, rng):
    """approximate ActorRig.VaryCrowd: per instance, one colour per role 0-4 (keeping baked shading), roles >= 5 untouched"""
    pick = {r: srgb(rng.choice(PAL[r])) for r in range(5)}
    for o in objs:
        me = o.data; uv1 = me.uv_layers[1].data; ca = me.color_attributes['Color'].data
        for p in me.polygons:
            for li in p.loop_indices:
                r = round(uv1[li].uv[1] * 255); r = 255 - r if r > 127 else r
                if r >= 5: continue
                n = p.normal; lum = max(0.62, min(1.08, 0.80 + 0.20 * n.z - 0.10 * n.y + 0.04 * n.x))
                c = pick[r]; ca[li].color_srgb = (c[0] * lum, c[1] * lum, c[2] * lum, 1)

def lineup(names):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    files = ['povo'] + names
    rng = random.Random(7)
    rows = []
    for row in range(2):
        for i, n in enumerate(files):
            before = set(bpy.data.objects)
            bpy.ops.import_scene.gltf(filepath=os.path.join(CHAR, n + '.glb'))
            new = [o for o in bpy.data.objects if o not in before]
            roots = [o for o in new if o.parent is None]
            for r in roots: r.location = (i * 0.75 - (len(files) - 1) * 0.375, row * -2.2, 0)
            # show one hat per figure (cycle), like ActorRig's 0-or-1 pick
            hats = sorted([o for o in new if o.type == 'EMPTY' and o.name.split('.')[0].startswith('hat_')], key=lambda o: o.name)
            keep = (i + row) % (len(hats) + 1) - 1 if hats else -1
            for k, hobj in enumerate(hats):
                for c in hobj.children_recursive: c.hide_render = (k != keep)
            if row == 1: recolour([o for o in new if o.type == 'MESH'], rng)
    bpy.context.view_layer.update()
    scn, cam = setup_render(1000, 520)
    cam.data.type = 'PERSP'; cam.data.lens = 40
    cam.location = Vector((0.0, -6.2, 2.4)); tgt = Vector((0.0, -1.1, 0.55))
    cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = os.path.join(PREV, 'povo_variantes.png'); bpy.ops.render.render(write_still=True)

if __name__ == '__main__':
    reports = []
    mat = borrow_material()
    names = []
    for name, fn in VARIANTS.items():
        if ARGS and not any(a in name for a in ARGS): continue
        r = build(name, fn, mat); preview4(name); reports.append(r); names.append(name)
        print('CROWD', json.dumps(r))
    rp = os.path.join(ROOT, 'Tools~', 'export', 'refine_report.json')
    old = [x for x in json.load(open(rp)) if x.get('name') not in {r['name'] for r in reports}] if os.path.exists(rp) else []
    json.dump(old + reports, open(rp, 'w'), indent=1)
    lineup(list(VARIANTS.keys()))
    print('DONE', len(reports))
