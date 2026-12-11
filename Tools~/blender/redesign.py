# LEVANTA, BOI! -> Unity: REV_ARTE passes done in Blender (the parts not done in protoF), called by refine.py.
#   pre(name, ctx)  : before decimation (pivots, material swaps, imports of borrowed parts, decimation exemptions)
#   post(name, ctx) : after decimation (added low-poly parts; their tris are reserved in the budget via EXTRA)
# Blender scene is Z-up after glTF import; character front = -Y (glTF +Z); Boi front = +X.
# Node names of the protoF14 rig are never renamed: everything here only ADDS child nodes or moves pivots.
import bpy, bmesh, math, os
from mathutils import Vector, Matrix

INK = {'env': 0, 'breu': 1, 'enc': 2, 'pele': 3, 'ouro': 4, 'azul': 5, 'cal': 6, 'boi': 7, 'boiHead': 8, 'raw': 13, 'mirror': 15}
# tris added in post(), reserved before decimation
EXTRA = {'tonho': 84 + 60, 'mateus': 48, 'zefa': 72 + 60, 'biluca': 0, 'dede': 50, 'kel': 70,
         'masc1': 48, 'masc2': 48, 'boi': 84}  # feet now come from protoF (arte fixed actors.js:66); add_feet() is only a fallback
CAST = ('tonho', 'mateus', 'zefa', 'biluca', 'dede', 'kel', 'masc1', 'masc2')

def hex2lin(h, a=1.0):
    h = h.lstrip('#'); c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c) + (a,)

def ob(n): return bpy.data.objects.get(n)

def uv_names():
    for o in bpy.data.objects:
        if o.type == 'MESH' and len(o.data.uv_layers) >= 2: return [l.name for l in o.data.uv_layers]
    return ['UVMap', 'UVMap.001']

def set_pivot(e, world_pos):
    """move an Empty (rig node) without moving its children"""
    kids = [(c, c.matrix_world.copy()) for c in e.children]
    m = e.matrix_world.copy(); m.translation = Vector(world_pos); e.matrix_world = m
    bpy.context.view_layer.update()
    for c, w in kids: c.matrix_world = w
    bpy.context.view_layer.update()

def tex_image(name, w, h, fn):
    """procedural PSX texture: fn(x, y) -> hex; packed into the .glb"""
    img = bpy.data.images.get(name)
    if img: return img
    img = bpy.data.images.new(name, w, h, alpha=True)
    px = []
    for y in range(h):
        for x in range(w): px.extend(_srgb(fn(x, y)))
    img.pixels = px; img.pack(); return img

def _srgb(h):  # image pixels are stored in the image colourspace (sRGB): raw values
    h = h.lstrip('#'); return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)] + [1.0]

def tex_material(name, img, ink, double=False, vcol=False):
    m = bpy.data.materials.get(name)
    if m: return m
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF'); bsdf.inputs['Roughness'].default_value = 1.0
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Closest'
    uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = uv_names()[0]; nt.links.new(uvn.outputs['UV'], t.inputs['Vector'])
    if vcol:
        vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Color'
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1.0
        nt.links.new(t.outputs['Color'], mix.inputs[6]); nt.links.new(vc.outputs['Color'], mix.inputs[7]); nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
    else:
        nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    m.use_backface_culling = not double
    m['ink'] = ink; m['inkName'] = [k for k, v in INK.items() if v == ink][0]
    return m

def add_mesh(name, parent, origin, verts, faces, uvs, mat, ink, role=0, cols=None, smooth=False):
    """verts/origin in world space; uvs: per-face list of per-corner (u,v); cols: per-vertex RGBA (linear)"""
    me = bpy.data.meshes.new(name)
    me.from_pydata([Vector(v) - Vector(origin) for v in verts], [], faces)
    names = uv_names()
    l0 = me.uv_layers.new(name=names[0]); l1 = me.uv_layers.new(name=names[1] if len(names) > 1 else 'UVMap.001')
    li = 0
    for fi, f in enumerate(me.polygons):
        for k, loop in enumerate(f.loop_indices):
            l0.data[loop].uv = uvs[fi][k]; l1.data[loop].uv = (ink / 255.0, role / 255.0)
    if cols:
        ca = me.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT')
        for i, c in enumerate(cols): ca.data[i].color = c
    for p in me.polygons: p.use_smooth = smooth
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    w = Matrix.Translation(Vector(origin))
    o.parent = parent; o.matrix_world = w
    bpy.context.view_layer.update()
    return o

def tris_of(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)

# ---------------------------------------------------------------- textures (PSX, procedural, CC0)
def bayer(x, y): return [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]][y % 4][x % 4] / 16.0

def T_alpargata():  # 8x8: cream jute sole (2 rows), dark leather upper with a lighter strap row
    def f(x, y):
        if y < 2: return '#D9C4A3' if bayer(x, y) < 0.7 else '#B79F86'
        if y == 5: return '#7A4A30'
        return '#3A1E16' if bayer(x, y) < 0.8 else '#2A1A14'
    return tex_image('T_Alpargata', 8, 8, f)

def T_calca():  # 16x16 anil trousers, dithered fold shading
    def f(x, y):
        t = 0.5 + 0.35 * math.sin(x * 0.9) * 0.5
        if bayer(x, y) < t * 0.35: return '#1D1838'
        if bayer(x, y) > 0.93: return '#4A4778'
        return '#2E2A55'
    return tex_image('T_Calca', 16, 16, f)

def T_ouro():  # 8x8 gold with dark-gold dither
    return tex_image('T_OuroPeca', 8, 8, lambda x, y: '#8A5A00' if bayer(x, y) > 0.86 else ('#FFE58A' if bayer(x, y) < 0.08 else '#F2B822'))

def T_branco():
    return tex_image('T_Branco4', 4, 4, lambda x, y: '#FFFFFF')

# ---------------------------------------------------------------- parts
def box_faces():
    return [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]

def add_feet(name):
    """REV_ARTE c0 alpargata (0.10 x 0.08 x 0.20), only where protoF has no foot mesh"""
    mat = tex_material('M_breu_alpargata', T_alpargata(), INK['breu'])
    out = []
    for side in ('L', 'R'):
        f = ob('foot' + side)
        if f is None or any(c.type == 'MESH' for c in f.children): continue
        p = f.matrix_world.translation; s = max(0.7, min(1.12, abs(p.x) / 0.1))
        w, hz, heel, toe = 0.05 * s, 0.08 * s, 0.05 * s, -0.15 * s
        tw, th = w * 0.85, hz * 0.6
        v = [(p.x - w, p.y + heel, 0), (p.x + w, p.y + heel, 0), (p.x + tw, p.y + toe, 0), (p.x - tw, p.y + toe, 0),
             (p.x - w, p.y + heel, hz), (p.x + w, p.y + heel, hz), (p.x + tw, p.y + toe, th), (p.x - tw, p.y + toe, th)]
        faces = box_faces()
        uv = []
        for fc in faces:
            uv.append([(0.1 + 0.8 * (k in (1, 2)), 0.05 if v[i][2] < 1e-6 else 0.95) for k, i in enumerate(fc)])
        out.append(add_mesh('foot' + side + '_mesh', f, (p.x, p.y, 0), v, faces, uv, mat, INK['breu']))
    return out

def tonho_trousers():
    mat = tex_material('M_breu_calca', T_calca(), INK['breu'])
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.parent and o.parent.name in ('thighL', 'thighR', 'shinL', 'shinR'):
            o.data.materials.clear(); o.data.materials.append(mat)
            if len(o.data.uv_layers) > 1:
                for d in o.data.uv_layers[1].data: d.uv = (INK['breu'] / 255.0, d.uv[1])

def ribbon_strips(only_parent=('hat', 'item'), segs=3):
    """static rest-pose strips under each ribbon anchor (Unity can replace them with its verlet ribbons)"""
    mat = tex_material('M_raw_fita_vc', T_branco(), INK['raw'], double=True, vcol=True)
    out = []
    hats = [o for o in bpy.data.objects if o.name == 'hat']
    hc = hats[0].matrix_world.translation if hats else Vector((0, 0, 0))
    for a in [o for o in bpy.data.objects if o.type == 'EMPTY' and 'ribbon' in o.keys()]:
        anc, q = set(), a.parent
        while q is not None: anc.add(q.name); q = q.parent
        if not anc & set(only_parent): continue
        r = a['ribbon'].to_dict() if hasattr(a['ribbon'], 'to_dict') else dict(a['ribbon'])
        L, W = float(r.get('len', 0.5)), float(r.get('width', 0.1)); cols = list(r.get('colors', ['#ffffff'] * 4))
        p = a.matrix_world.translation
        out_dir = Vector((p.x - hc.x, p.y - hc.y, 0))
        out_dir = out_dir.normalized() if out_dir.length > 1e-4 else Vector((0, -1, 0))
        tang = Vector((-out_dir.y, out_dir.x, 0))
        v, c = [], []
        for i in range(segs + 1):
            t = i / segs; drop = L * t; flare = 0.06 * t * t + 0.01 * t
            ctr = p + Vector((0, 0, -drop)) + out_dir * flare
            for sgn in (-1, 1): v.append(tuple(ctr + tang * (W * 0.5 * sgn)))
            col = hex2lin(cols[min(len(cols) - 1, int(round(t * (len(cols) - 1))))])
            c.extend([col, col])
        faces = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(segs)]
        uv = [[(0, 1 - i / segs), (1, 1 - i / segs), (1, 1 - (i + 1) / segs), (0, 1 - (i + 1) / segs)] for i in range(segs)]
        o = add_mesh(a.name + '_strip', a, tuple(p), v, faces, uv, mat, INK['raw'], cols=c)
        o['staticStrip'] = 1; out.append(o)
    return out

def _dp(pts, eps):
    if len(pts) < 3: return pts
    a, b = Vector(pts[0]), Vector(pts[-1]); ab = b - a; best, bi = -1, 0
    for i in range(1, len(pts) - 1):
        p = Vector(pts[i])
        d = abs(ab.x * (a.y - p.y) - ab.y * (a.x - p.x)) / max(1e-9, ab.length) if ab.length > 1e-9 else (p - a).length
        if d > best: best, bi = d, i
    if best <= eps: return [pts[0], pts[-1]]
    return _dp(pts[:bi + 1], eps)[:-1] + _dp(pts[bi:], eps)

def hat_walls():
    """REV_ARTE c1 + review: give the alpha-cut cathedral facade real thickness: gold walls that follow the cut-out
    skyline between the front and back quads (replaces the old partial side strips)."""
    planes = [o for o in bpy.data.objects if o.type == 'MESH' and any(m and 'hatFront' in m.name for m in o.data.materials)]
    if len(planes) < 2: return []
    planes.sort(key=lambda o: min((o.matrix_world @ v.co).y for v in o.data.vertices))
    front, back = planes[0], planes[-1]
    yF = min((front.matrix_world @ v.co).y for v in front.data.vertices); yB = max((back.matrix_world @ v.co).y for v in back.data.vertices)
    if yB - yF < 0.03:  # thicken to ~4 cm if the quads are too close
        back.matrix_world.translation.y += 0.04 - (yB - yF); yB = yF + 0.04
    img = None
    for n in front.active_material.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image: img = n.image
    if img is None: return []
    W, H = img.size; px = list(img.pixels)
    # quad corners: world (x, z) <-> uv (u, v), assuming an axis-aligned quad (the facade is)
    me = front.data; uvl = me.uv_layers[0].data
    corners = {}
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index; w = front.matrix_world @ me.vertices[vi].co; corners[vi] = (w.x, w.z, uvl[li].uv[0], uvl[li].uv[1])
    xs = [c[0] for c in corners.values()]; zs = [c[1] for c in corners.values()]
    cx0 = min(corners.values(), key=lambda c: (c[0], c[1])); cx1 = max(corners.values(), key=lambda c: (c[0], -c[1]))
    u0, u1 = cx0[2], cx1[2]
    lo = min(corners.values(), key=lambda c: c[1]); hi = max(corners.values(), key=lambda c: c[1])
    v0, v1 = lo[3], hi[3]
    # KHR_texture_transform may have been folded into a Mapping node: read offset/scale if present
    mp = [n for n in front.active_material.node_tree.nodes if n.type == 'MAPPING']
    def uv2px(u, v):
        if mp:
            s = mp[0].inputs['Scale'].default_value; o = mp[0].inputs['Location'].default_value
            u, v = u * s[0] + o[0], v * s[1] + o[1]
        return u * W, v * H
    def alpha(ix, iy):
        ix = int(ix) % W; iy = int(iy) % H; return px[(iy * W + ix) * 4 + 3]
    N = 48; sky = []
    xmin, xmax, zmin, zmax = min(xs), max(xs), min(zs), max(zs)
    for i in range(N + 1):
        t = i / N; x = xmin + (xmax - xmin) * t; u = u0 + (u1 - u0) * t
        top = None
        for j in range(H, -1, -1):
            s = j / H; v = v0 + (v1 - v0) * s
            ixy = uv2px(u, v)
            if alpha(min(W - 1, max(0, ixy[0])), min(H - 1, max(0, ixy[1]))) > 0.5: top = zmin + (zmax - zmin) * s; break
        if top is not None: sky.append((x, top))
    if len(sky) < 4: return []
    sky = _dp(sky, 0.012)
    outline = [(sky[0][0], zmin)] + sky + [(sky[-1][0], zmin)]
    verts, faces, uvs = [], [], []
    for k in range(len(outline) - 1):
        (x0, z0), (x1, z1) = outline[k], outline[k + 1]
        b = len(verts)
        verts += [(x0, yF, z0), (x1, yF, z1), (x1, yB, z1), (x0, yB, z0)]
        faces.append((b, b + 3, b + 2, b + 1))  # outward (CCW seen from outside the skyline)
        uvs.append([(0.2, 0.2), (0.8, 0.2), (0.8, 0.8), (0.2, 0.8)])
    mat = tex_material('M_ouro_hatRim', T_ouro(), INK['ouro'], double=True)
    o = add_mesh('hat_rim', ob('hat'), (0, (yF + yB) / 2, zmin), verts, faces, uvs, mat, INK['ouro'])
    # drop the old partial side strips (gold mesh between the quads that stops below the gables)
    for m in [x for x in bpy.data.objects if x.type == 'MESH' and x.parent and x.parent.name == 'hat' and x is not o]:
        bb = [m.matrix_world @ Vector(c) for c in m.bound_box]
        if all(yF - 1e-3 <= w.y <= yB + 1e-3 for w in bb) and any(mm and 'gold' in mm.name for mm in m.data.materials) and max(w.z for w in bb) > zmin + 0.2:
            bpy.data.objects.remove(m)
    return [o]

def star5(cx, cy, cz, R, r, th, front=-1):
    """5-point star in the XZ plane facing -Y; returns verts, faces, uvs"""
    pts = []
    for i in range(10):
        a = math.pi / 2 + i * math.pi / 5; rr = R if i % 2 == 0 else r
        pts.append((cx + math.cos(a) * rr, cz + math.sin(a) * rr))
    verts = [(cx, cy - th / 2, cz), (cx, cy + th / 2, cz)] + [(x, cy - th / 2, z) for x, z in pts] + [(x, cy + th / 2, z) for x, z in pts]
    faces, uvs = [], []
    def uvp(x, z): return (0.5 + (x - cx) / (2 * R), 0.5 + (z - cz) / (2 * R))
    for i in range(10):
        a, b = 2 + i, 2 + (i + 1) % 10
        faces.append((0, b, a)); uvs.append([uvp(cx, cz), uvp(*pts[(i + 1) % 10]), uvp(*pts[i])])
        faces.append((1, 10 + a, 10 + b)); uvs.append([uvp(cx, cz), uvp(*pts[i]), uvp(*pts[(i + 1) % 10])])
        faces.append((a, b, 10 + b, 10 + a)); uvs.append([(0, 0), (1, 0), (1, 1), (0, 1)])
    return verts, faces, uvs

def dede_star():
    """REV_ARTE c2 Estrela de Ouro: 5-point star 0.5 u on the staff, mirror in the centre"""
    it = ob('item')
    staff = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent is it]
    if not staff: return []
    bb = [staff[0].matrix_world @ Vector(c) for c in staff[0].bound_box]
    top = max(w.z for w in bb); cx = sum(w.x for w in bb) / 8; cy = sum(w.y for w in bb) / 8
    cz = top + 0.2
    v, f, uv = star5(cx, cy - 0.02, cz, 0.25, 0.105, 0.04)
    o = add_mesh('item_star', it, (cx, cy, cz), v, f, uv, tex_material('M_ouro_estrela', T_ouro(), INK['ouro']), INK['ouro'])
    # mirror pentagon on the front face
    pv = [(cx, cy - 0.045, cz)] + [(cx + math.cos(math.pi / 2 + i * 2 * math.pi / 5) * 0.07, cy - 0.045, cz + math.sin(math.pi / 2 + i * 2 * math.pi / 5) * 0.07) for i in range(5)]
    pf = [(0, 1 + (i + 1) % 5, 1 + i) for i in range(5)]
    puv = [[(0.5, 0.5), (0.5, 1), (1, 0.5)] for _ in pf]
    m = add_mesh('item_star_mirror', it, (cx, cy, cz), pv, pf, puv, tex_material('M_mirror_estrela', T_branco(), INK['mirror']), INK['mirror'])
    return [o, m]

def tube_path(pts, r, sides=4):
    verts, faces, uvs = [], [], []
    n = len(pts)
    for i, p in enumerate(pts):
        p = Vector(p); d = (Vector(pts[min(n - 1, i + 1)]) - Vector(pts[max(0, i - 1)])).normalized()
        a = d.cross(Vector((0, 1, 0))).normalized(); b = d.cross(a).normalized()
        for k in range(sides):
            t = 2 * math.pi * (k + 0.5) / sides; verts.append(tuple(p + (a * math.cos(t) + b * math.sin(t)) * r))
    for i in range(n - 1):
        for k in range(sides):
            a0, a1 = i * sides + k, i * sides + (k + 1) % sides
            faces.append((a0, a1, a1 + sides, a0 + sides)); uvs.append([(0, 0), (1, 0), (1, 1), (0, 1)])
    return verts, faces, uvs

def kel_lyre():
    """REV_ARTE c2 Lira: golden lyre (U of 0.3 u) in the right hand"""
    ip = ob('itemPivot')
    if ip is None: return []
    it = ob('item')
    if it is None:
        it = bpy.data.objects.new('item', None); bpy.context.scene.collection.objects.link(it)
        it.parent = ip; it.matrix_world = ip.matrix_world.copy(); bpy.context.view_layer.update()
    h = ip.matrix_world.translation; base = Vector((h.x, h.y - 0.06, h.z - 0.02))
    H, Wd = 0.30, 0.2
    def arm(sg):
        ps = []
        for i in range(6):
            t = i / 5; ang = t * math.pi * 0.62
            x = sg * (0.025 + Wd * 0.5 * math.sin(ang) + 0.02 * t * t); z = H * t
            ps.append((base.x + x, base.y, base.z + z))
        return ps
    verts, faces, uvs = [], [], []
    for path in (arm(-1), arm(1),
                 [(base.x - Wd * 0.5, base.y, base.z + H * 0.82), (base.x + Wd * 0.5, base.y, base.z + H * 0.82)]):
        v, f, u = tube_path(path, 0.014)
        off = len(verts); verts += v; faces += [tuple(i + off for i in fc) for fc in f]; uvs += u
    # sound box at the bottom: a flat box
    off = len(verts); bx = [(-0.045, -0.015, -0.03), (0.045, -0.015, -0.03), (0.045, 0.015, -0.03), (-0.045, 0.015, -0.03),
                           (-0.045, -0.015, 0.03), (0.045, -0.015, 0.03), (0.045, 0.015, 0.03), (-0.045, 0.015, 0.03)]
    verts += [(base.x + a, base.y + b, base.z + c) for a, b, c in bx]
    faces += [tuple(i + off for i in fc) for fc in [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]]
    uvs += [[(0, 0), (1, 0), (1, 1), (0, 1)]] * 6
    o = add_mesh('item_lira', it, tuple(base), verts, faces, uvs, tex_material('M_ouro_lira', T_ouro(), INK['ouro']), INK['ouro'], smooth=True)
    # 3 strings: thin double-sided quads
    sv, sf, su = [], [], []
    for k, x in enumerate((-0.03, 0.0, 0.03)):
        b = len(sv); sv += [(base.x + x - 0.003, base.y - 0.002, base.z + 0.03), (base.x + x + 0.003, base.y - 0.002, base.z + 0.03),
                            (base.x + x + 0.003, base.y - 0.002, base.z + H * 0.82), (base.x + x - 0.003, base.y - 0.002, base.z + H * 0.82)]
        sf.append((b, b + 1, b + 2, b + 3)); su.append([(0, 0), (1, 0), (1, 1), (0, 1)])
    s = add_mesh('item_lira_cordas', it, tuple(base), sv, sf, su, tex_material('M_cal_cordas', T_branco(), INK['cal'], double=True), INK['cal'])
    return [o, s]

def borrow_tonho_sword(raw_dir):
    """Biluca (Contramestre): replace the tambourine by a LONG sword (Tonho's sword, blade x1.4). Must run before the
    character import: returns the sword objects (unparented, world space)."""
    bpy.ops.import_scene.gltf(filepath=os.path.join(raw_dir, 'tonho.glb'), merge_vertices=False)
    piv = ob('itemPivot').matrix_world.translation.copy(); it = ob('item')
    keep = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent is it]
    for o in keep:
        w = o.matrix_world.copy(); o.parent = None; o.matrix_world = w; o.name = 'sword_' + o.name
    for o in [x for x in bpy.data.objects if x not in keep]: bpy.data.objects.remove(o)
    for m in keep: m['__piv'] = list(piv)
    return keep

def attach_long_sword(sw):
    it = ob('item'); ip = ob('itemPivot')
    for o in [x for x in bpy.data.objects if x.type == 'MESH' and x.parent is it]: bpy.data.objects.remove(o)
    d0 = Vector(sw[0]['__piv']); d1 = ip.matrix_world.translation
    blade = None
    for o in sw:
        o.matrix_world = Matrix.Translation(d1 - d0) @ o.matrix_world; o.parent = it
        o.matrix_parent_inverse = it.matrix_world.inverted()
        del o['__piv']
        if any(m and 'blade' in m.name for m in o.data.materials): blade = o
    bpy.context.view_layer.update()
    if blade:
        ws = [blade.matrix_world @ v.co for v in blade.data.vertices]
        hilt = min(ws, key=lambda w: (w - d1).length); tip = max(ws, key=lambda w: (w - d1).length)
        ax = (tip - hilt).normalized(); inv = blade.matrix_world.inverted()
        for v, w in zip(blade.data.vertices, ws):
            t = (w - hilt).dot(ax); v.co = inv @ (w + ax * t * 0.4)
    for o in sw: o.name = o.name.replace('sword_item', 'item_espada')
    return sw

def boi_pre():
    # jaw hinge at the back-top of the jaw (opens by rotating about the Boi's lateral axis)
    j = ob('jaw'); jm = [c for c in j.children if c.type == 'MESH'] if j else []
    if jm:
        bb = [jm[0].matrix_world @ Vector(c) for c in jm[0].bound_box]
        set_pivot(j, (min(w.x for w in bb) + 0.02, 0.0, max(w.z for w in bb) - 0.02))
    # lids pivot on the eye centre (close = rotate down about the lateral axis)
    for s in ('L', 'R'):
        l, e = ob('lid' + s), ob('eye' + s)
        if l and e: set_pivot(l, e.matrix_world.translation.copy())
    # dancer legs visible 0.3 u below the fringe: raise the skirt group
    sk = ob('skirtG')
    if sk:
        fr = [c for c in sk.children if c.type == 'MESH']
        zb = min((c.matrix_world @ Vector(b)).z for c in fr for b in c.bound_box) if fr else 0.3
        if zb < 0.31:
            m = sk.matrix_world.copy(); m.translation.z += 0.31 - zb; sk.matrix_world = m; bpy.context.view_layer.update()
    # dark alpargatas on the dancer
    mat = tex_material('M_breu_alpargata', T_alpargata(), INK['breu'])
    for s in ('L', 'R'):
        f = ob('dancer_ft' + s)
        for c in (f.children if f else []):
            if c.type == 'MESH':
                c.data.materials.clear(); c.data.materials.append(mat)
    # velvet body + neck: no decimation, smooth
    keep = []
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.parent and o.parent.name in ('body', 'neck', 'neck2') and any(m and ('bordado' in m.name) for m in o.data.materials):
            keep.append(o.name)
            if o.parent.name == 'body':  # review: the velvet hump read faceted -> one Catmull-Clark level (108 -> ~430 tris)
                bpy.context.view_layer.objects.active = o
                m = o.modifiers.new('sub', 'SUBSURF'); m.levels = 1; m.render_levels = 1; m.uv_smooth = 'PRESERVE_BOUNDARIES'
                bpy.ops.object.modifier_apply(modifier=m.name)
                _collapse(o, 230)  # back to a PSX count, but now rounded
            else:
                keep.pop()  # necks: normal budget
            for p in o.data.polygons: p.use_smooth = True
    # 24 ribbon knots of 12 tris: halve them (they are tiny on screen)
    for o in bpy.data.objects:
        if o.type == 'MESH' and o.name.startswith('knot_') and tris_of(o) > 8: _collapse(o, 6)
    return keep

def _collapse(o, target):
    t = tris_of(o)
    if t <= target: return
    bpy.context.view_layer.objects.active = o
    m = o.modifiers.new('co', 'DECIMATE'); m.decimate_type = 'COLLAPSE'; m.ratio = target / t; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=m.name)

def T_mao():
    """8x8 hand skin (CC0, procedural). Rows 0-3 (v 0..0.5): finger strip, 4 fingers across u, dark grooves, nails on row 0.
    Rows 4-7 (v 0.5..1): plain skin, one shade row."""
    def f(x, y):
        if y < 4:
            if x % 2 == 1 and x < 7: return '#5E3826'
            if y == 0: return '#C8967A'
            return '#7E4E32' if y == 1 else '#9A6440'
        return '#7E4E32' if (y == 4 and bayer(x, y) > 0.4) else '#9A6440'
    return tex_image('T_MaoMiolo', 8, 8, f)

def _box_uv(b, rects, drop=()):
    """b = (x0, x1, y0, y1, z0, z1). rects: {face: (u0, v0, u1, v1)}; faces -z +z -y +x +y -x.
    u runs along y on the x faces and top/bottom (finger order), along x on the y faces; v along z (x on top/bottom)."""
    x0, x1, y0, y1, z0, z1 = b
    V = [(x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)]
    F = {'-z': (0, 3, 2, 1), '+z': (4, 5, 6, 7), '-y': (0, 1, 5, 4), '+x': (1, 2, 6, 5), '+y': (2, 3, 7, 6), '-x': (3, 0, 4, 7)}
    ax = {'-z': (1, 0), '+z': (1, 0), '-y': (0, 2), '+y': (0, 2), '+x': (1, 2), '-x': (1, 2)}
    lo, hi = (x0, y0, z0), (x1, y1, z1)
    faces, uvs = [], []
    for k, f in F.items():
        if k in drop: continue
        ua, va = ax[k]; u0, v0, u1, v1 = rects.get(k, (0, 0.5, 1, 1))
        faces.append(f)
        uvs.append([(u0 + (u1 - u0) * (V[i][ua] - lo[ua]) / (hi[ua] - lo[ua]),
                     v0 + (v1 - v0) * (V[i][va] - lo[va]) / (hi[va] - lo[va])) for i in f])
    return V, faces, uvs

def boi_hands():
    """the dancer's (miolo) hands gripping the frame rim at the front, for close-ups. Parented to skirtG.
    Palm + thumb inside the frame, 4 fingers (one block, grooves in the texture) over the rim and down the outside,
    nails at the tips. 42 tris per hand (faces hidden against the rim are dropped)."""
    sk = ob('skirtG'); rim = [c for c in (sk.children if sk else []) if c.type == 'MESH' and any(m and 'gold' in m.name for m in c.data.materials)]
    if not rim: return []
    ws = [rim[0].matrix_world @ v.co for v in rim[0].data.vertices]
    top = max(w.z for w in ws)
    mat = tex_material('M_pele_miolo', T_mao(), INK['pele'])
    FIN = (0, 0, 1, 0.5); PLAIN = (0, 0.5, 1, 1)
    out = []
    for s, y in (('L', 0.42), ('R', -0.42)):
        cand = [w for w in ws if (w.y * y) > 0 and abs(w.y - y) < 0.2 and w.z > top - 0.08]
        if not cand: continue
        p = max(cand, key=lambda w: w.x); x, z = p.x - 0.03, top
        sg = 1 if y > 0 else -1  # thumb on the inner side (towards the Boi's centre line)
        parts = [
            # palm, inside the frame, below the rim
            ((x - 0.10, x - 0.025, y - 0.06, y + 0.06, z - 0.16, z + 0.01), {}, ()),
            # finger block over the top of the rim
            ((x - 0.025, x + 0.05, y - 0.058, y + 0.058, z + 0.0, z + 0.035), {'+z': (0, 0.12, 1, 0.5)}, ('-z',)),
            # fingers hanging down the outside, tips (nails) at the bottom
            ((x + 0.05, x + 0.08, y - 0.058, y + 0.058, z - 0.075, z + 0.035), {'+x': FIN, '-y': PLAIN, '+y': PLAIN}, ('-x',)),
            # thumb, inside, pressing the rim
            ((x - 0.075, x - 0.02, (y - 0.095) if sg > 0 else (y + 0.06), (y - 0.06) if sg > 0 else (y + 0.095), z - 0.085, z - 0.025),
             {}, ('+y',) if sg > 0 else ('-y',)),
        ]
        verts, faces, uvs = [], [], []
        for b, rects, drop in parts:
            V, F, U = _box_uv(b, rects, drop); o = len(verts); verts += V
            faces += [tuple(i + o for i in f) for f in F]; uvs += U
        out.append(add_mesh('dancer_hand' + s, sk, (x, y, z), verts, faces, uvs, mat, INK['pele'], smooth=False))
    return out

def estandarte_front():
    """the banner, fringe and ribbons hang IN FRONT of the pole (protoF put them on the pole plane, so the pole cut the star).
    Moves every vertex near the pole plane and below the crossbar 6 cm towards the front (glTF +Z = Blender -Y)."""
    n = 0
    for o in [o for o in bpy.data.objects if o.type == 'MESH']:
        mw = o.matrix_world; inv = mw.inverted()
        for v in o.data.vertices:
            w = mw @ v.co
            if abs(w.y) <= 0.025 and w.z < 2.5:
                w.y -= 0.06; v.co = inv @ w; n += 1
        o.data.update()
    print('[redesign] estandarte_front moved', n, 'verts')

# ---------------------------------------------------------------- entry points
def pre(name, ctx):
    """returns a set of mesh names exempt from decimation, and {name: weight} protected meshes"""
    exempt, protect = set(), set()
    if name in CAST:
        protect |= {o.name for o in bpy.data.objects if o.type == 'MESH' and o.parent and (o.parent.name.startswith('fArm') or o.name == 'headMesh')}
    if name == 'tonho': tonho_trousers()
    if name == 'zefa':  # queen crown (REV_ARTE a.5): 10-sided alpha-cut band + bead fringe, ~60 tris: never decimate it
        def under_hat(o):
            q = o.parent
            while q is not None:
                if q.name in ('hat', 'hatPivot'): return True
                q = q.parent
            return False
        exempt |= {o.name for o in bpy.data.objects if o.type == 'MESH' and under_hat(o)}
    if name == 'boi':
        exempt |= set(boi_pre())
        protect |= {o.name for o in bpy.data.objects if o.type == 'MESH' and o.parent and o.parent.name in ('head', 'jaw', 'eyeL', 'eyeR', 'lidL', 'lidR')}
    if name == 'biluca' and ctx.get('sword'): attach_long_sword(ctx['sword'])
    if name == 'env_estandarte': estandarte_front()
    return exempt, protect

def post(name, ctx):
    added = []
    if name in CAST:
        added += add_feet(name)
        added += ribbon_strips()
        added += hat_walls()
    if name == 'dede': added += dede_star()
    if name == 'kel': added += kel_lyre()
    if name == 'boi': added += boi_hands()
    return added
