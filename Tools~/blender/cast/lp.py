# LEVANTA, BOI! cast kit (MODELADOR): low-poly skinned PSX characters built from code in Blender 5.1 (background).
# Geometry is lofted from rings (each ring is rigidly bound to ONE bone -> authentic PSX stretch at the joints),
# textures are painted per texel in 3D (rasterised UV -> rest-pose position/normal/part), with baked AO and light,
# quantised to palette ramps with a 4x4 Bayer dither. Everything is procedural (CC0, no external assets).
# Conventions: Blender Z up, character front = -Y (glTF +Z), character LEFT = -X (same as the protoF rig).
# Bones point +Z with roll 0 -> identity rest rotation in glTF, the same contract as the old Empty pivots.
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

# ------------------------------------------------------------------ palette (protoF textures.js, A1 §2)
PAL = {
    'breu': '#0E0B1F', 'anilNoite': '#1D1838', 'anil': '#2E2A55', 'lilas': '#4A4778', 'lavanda': '#7473A0', 'taipa': '#8F7A6E',
    'areia': '#B79F86', 'calQ': '#D9C4A3', 'cal': '#F1E6CC', 'telha': '#8E4436', 'folhaS': '#1F3B32', 'folha': '#3F6E45',
    'encS': '#5C0F24', 'enc': '#C21E3A', 'rosaChita': '#F0506A', 'ouroS': '#8A5A00', 'ouro': '#F2B822', 'ouroL': '#FFE58A',
    'anilT': '#0E2A7A', 'azul': '#2457D6', 'azulC': '#6FA8FF', 'verde': '#138A4A', 'rosa': '#E8409A', 'laranja': '#FF7A1A',
    'peleS': '#3A1E16', 'pele': '#7A4A30', 'peleL': '#B47A52', 'marrom': '#5A3424', 'espelho': '#FFFFFF', 'branco': '#FFFFFF',
}
RAMP = {  # dark -> mid -> light (all palette entries)
    'enc': ['encS', 'enc', 'rosaChita'], 'ouro': ['ouroS', 'ouro', 'ouroL'], 'cal': ['lavanda', 'calQ', 'cal'],
    'pele': ['peleS', 'pele', 'peleL'], 'cabelo': ['breu', 'anilNoite', 'anil'], 'azul': ['anilT', 'azul', 'azulC'],
    'verde': ['folhaS', 'verde', 'verde'], 'rosa': ['encS', 'rosa', 'rosaChita'], 'laranja': ['telha', 'laranja', 'ouroL'],
    'breu': ['breu', 'peleS', 'marrom'], 'sola': ['taipa', 'areia', 'calQ'], 'aco': ['anil', 'azulC', 'cal'],
    'anil': ['breu', 'anilT', 'azul'], 'marrom': ['peleS', 'marrom', 'telha'],
    'anilT': ['breu', 'anilT', 'azul'], 'lilas': ['anil', 'lilas', 'lavanda'], 'folha': ['folhaS', 'folha', 'verde'],
    'azulC': ['azul', 'azulC', 'cal'], 'lavanda': ['lilas', 'lavanda', 'calQ'], 'telha': ['peleS', 'telha', 'laranja'],
}
FITAS = ['enc', 'ouro', 'verde', 'azul', 'rosa', 'cal']

def srgb(h):
    h = PAL.get(h, h).lstrip('#'); return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]

def lin(h):
    return tuple((v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in srgb(h))

BAYER = [[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]
def bayer(x, y): return (BAYER[y % 4][x % 4] + 0.5) / 16.0

# ------------------------------------------------------------------ geometry kit
class Kit:
    """verts with one bone each; faces with material key, part name, optional explicit uvs (for planar materials)."""
    def __init__(s):
        s.V, s.VB, s.F = [], [], []

    def v(s, p, bone):
        s.V.append(Vector(p)); s.VB.append(bone); return len(s.V) - 1

    def f(s, idx, mat, part, uv=None, smooth=True):
        s.F.append({'v': tuple(idx), 'mat': mat, 'part': part, 'uv': uv, 'smooth': smooth}); return len(s.F) - 1

    def fo(s, idx, mat, part, out, uv=None, smooth=True):
        """face whose winding is chosen so that its normal agrees with the hint direction 'out'"""
        n = face_normal([s.V[i] for i in idx])
        if n.dot(Vector(out)) < 0: idx = tuple(idx)[::-1]; uv = list(uv)[::-1] if uv else None
        return s.f(idx, mat, part, uv, smooth)

    def centroid(s, idx):
        c = Vector((0, 0, 0))
        for i in idx: c += s.V[i]
        return c / len(idx)

    def ring(s, c, n, rx, ry, bone, ax=Vector((1, 0, 0)), ay=Vector((0, -1, 0)), phase=0.0, shape=None):
        """n verts around centre c in the plane (ax, ay). Angle 0 = +ax; with the defaults angle 90deg = front (-Y).
        shape(a) -> (kx, ky) multiplies the radii per angle (a in radians, 0 = +ax)."""
        out = []
        for i in range(n):
            a = phase + 2 * math.pi * i / n
            kx, ky = shape(a) if shape else (1, 1)
            out.append(s.v(Vector(c) + Vector(ax) * math.cos(a) * rx * kx + Vector(ay) * math.sin(a) * ry * ky, bone))
        return out

    def bridge(s, r0, r1, mat, part, flip=False, smooth=True, v0=None, v1=None, per=None):
        """quads between two rings; with v0/v1/per the quads get a cylindrical unwrap (u = i/n * per, v = path length)"""
        n = len(r0); out = []
        for i in range(n):
            j = (i + 1) % n
            q = (r0[i], r1[i], r1[j], r0[j])   # outward when the rings run along the loft direction
            uv = None
            if v0 is not None:
                ua, ub = per * i / n, per * (i + 1) / n
                uv = [(ua, v0), (ua, v1), (ub, v1), (ub, v0)]
            out.append(s.f(q[::-1] if flip else q, mat, part, uv[::-1] if (uv and flip) else uv, smooth=smooth))
        return out

    def perimeter(s, r):
        return sum((s.V[r[i]] - s.V[r[(i + 1) % len(r)]]).length for i in range(len(r)))

    def cap(s, r, mat, part, apex=None, bone=None, flip=False, smooth=True):
        """close a ring with a fan to an apex point (or an n-gon when apex is None); planar unwrap, one island"""
        c = s.centroid(r); n = face_normal([s.V[i] for i in r])
        t = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
        ua = t.cross(n).normalized(); ub = n.cross(ua).normalized()
        def uv(i): return ((s.V[i] - c).dot(ua), (s.V[i] - c).dot(ub))
        if apex is None:
            idx = tuple(r[::-1]) if not flip else tuple(r)
            return [s.f(idx, mat, part, [uv(i) for i in idx], smooth=smooth)]
        a = s.v(apex, bone or s.VB[r[0]]); out = []
        for i in range(len(r)):
            j = (i + 1) % len(r)
            t3 = (r[j], r[i], a)
            if flip: t3 = t3[::-1]
            out.append(s.f(t3, mat, part, [uv(x) for x in t3], smooth=smooth))
        return out

    def loft(s, rings, mat, part, cap0=None, cap1=None, smooth=True):
        """rings: list of (centre, rx, ry, bone[, kw]) along a path; ring planes perpendicular to the path.
        cap0/cap1: 'flat', a Vector apex, or None (open)."""
        ids = []
        n = rings[0][4].get('n', 8) if len(rings[0]) > 4 else 8
        for k, rg in enumerate(rings):
            c, rx, ry, bone = Vector(rg[0]), rg[1], rg[2], rg[3]
            kw = rg[4] if len(rg) > 4 else {}
            d = (Vector(rings[min(k + 1, len(rings) - 1)][0]) - Vector(rings[max(k - 1, 0)][0])).normalized()
            ax, ay = frame(d, kw.get('up'))
            ids.append(s.ring(c, kw.get('n', n), rx, ry, bone, ax, ay, kw.get('phase', 0.0), kw.get('shape')))
        per = sum(s.perimeter(r) for r in ids) / len(ids)
        vv = [0.0]
        for a, b in zip(rings, rings[1:]): vv.append(vv[-1] + (Vector(b[0]) - Vector(a[0])).length + 1e-4)
        for k2, (a, b) in enumerate(zip(ids, ids[1:])): s.bridge(a, b, mat, part, smooth=smooth, v0=vv[k2], v1=vv[k2 + 1], per=per)
        if cap0 is not None: s.cap(ids[0], mat, part, None if cap0 == 'flat' else cap0, flip=True, smooth=smooth)
        if cap1 is not None: s.cap(ids[-1], mat, part, None if cap1 == 'flat' else cap1, smooth=smooth)
        return ids

    def box(s, c, size, bone, mat, part, rot=None, smooth=False):
        """axis box (optionally rotated by a Matrix) -> 6 quads"""
        c = Vector(c); hx, hy, hz = (x / 2 for x in size); R = rot or Matrix.Identity(3)
        P = [c + R @ Vector((sx * hx, sy * hy, sz * hz)) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
        i = [s.v(p, bone) for p in P]
        # 0 (-,-,-) 1 (+,-,-) 2 (-,+,-) 3 (+,+,-) 4..7 same at +z
        for q in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (1, 3, 7, 5), (3, 2, 6, 7), (2, 0, 4, 6)):
            s.f(tuple(i[k] for k in q), mat, part, smooth=smooth)
        return i

    def double(s, faces, inset=0.004):
        """duplicate faces reversed (backfaces as geometry, robust whatever the material cull is)"""
        for fi in list(faces):
            f = s.F[fi]; n = face_normal([s.V[k] for k in f['v']])
            nv = [s.v(s.V[k] - n * inset, s.VB[k]) for k in f['v']]
            s.f(tuple(nv[::-1]), f['mat'], f['part'] + '_in', None if f['uv'] is None else f['uv'][::-1], f['smooth'])

    def auto_uv(s):
        """planar unwrap (metres) for every face still without uvs: one island per face"""
        for f in s.F:
            if f['uv'] is not None: continue
            ps = [s.V[i] for i in f['v']]; n = face_normal(ps)
            t = Vector((0, 0, 1)) if abs(n.z) < 0.9 else Vector((0, 1, 0))
            a = t.cross(n).normalized(); b = n.cross(a).normalized()
            f['uv'] = [(p.dot(a), p.dot(b)) for p in ps]

    def split(s, mats):
        """(kit with faces of materials in mats, kit with the rest); vertices re-indexed.
        glTFast 6.10.2 bug: a skinned mesh with >1 primitive loses a bone-weight job handle -> import fails.
        So every skinned mesh must carry ONE material; other materials go to rigid meshes under a bone."""
        out = []
        for want in (True, False):
            k = Kit(); remap = {}
            for f in s.F:
                if (f['mat'] in mats) != want: continue
                idx = []
                for i in f['v']:
                    if i not in remap: remap[i] = k.v(s.V[i], s.VB[i])
                    idx.append(remap[i])
                k.f(tuple(idx), f['mat'], f['part'], f['uv'], f['smooth'])
            out.append(k)
        return out

    def tris(s):
        return sum(len(f['v']) - 2 for f in s.F)

def frame(d, up=None):
    d = Vector(d).normalized()
    ref = Vector(up) if up is not None else (Vector((0, -1, 0)) if abs(d.y) < 0.9 else Vector((0, 0, 1)))
    ax = d.cross(ref).normalized()  # for d = +Z and ref = -Y -> ax = +X
    ay = ax.cross(d).normalized()   # -> -Y (front)
    return ax, ay

def face_normal(ps):
    n = Vector((0, 0, 0))
    for i in range(len(ps)):
        a, b = ps[i], ps[(i + 1) % len(ps)]
        n.x += (a.y - b.y) * (a.z + b.z); n.y += (a.z - b.z) * (a.x + b.x); n.z += (a.x - b.x) * (a.y + b.y)
    return n.normalized() if n.length > 1e-12 else Vector((0, 0, 1))

# ------------------------------------------------------------------ scene helpers
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def make_armature(name, bones):
    """bones: list of (name, parent or None, head xyz). Every bone points +Z (roll 0) -> identity rest rotation in glTF."""
    arm = bpy.data.armatures.new(name); ao = bpy.data.objects.new(name, arm)
    bpy.context.scene.collection.objects.link(ao)
    bpy.context.view_layer.objects.active = ao; bpy.ops.object.mode_set(mode='EDIT')
    eb = {}
    for n, par, h in bones:
        b = arm.edit_bones.new(n); b.head = Vector(h); b.tail = Vector(h) + Vector((0, 0, 0.06)); b.roll = 0
        if par: b.parent = eb[par]; b.use_connect = False
        eb[n] = b
    bpy.ops.object.mode_set(mode='OBJECT')
    return ao

def parent_to_bone(o, ao, bone, world):
    o.parent = ao; o.parent_type = 'BONE'; o.parent_bone = bone
    bpy.context.view_layer.update()
    o.matrix_world = world
    bpy.context.view_layer.update()

def new_image(name, w, h):
    img = bpy.data.images.get(name)
    if img: bpy.data.images.remove(img)
    return bpy.data.images.new(name, w, h, alpha=True)

def material(name, img=None, color=None, mapping_scale=None, vcol=False, uvmap='UVMap'):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree
    bsdf = nt.nodes.get('Principled BSDF'); bsdf.inputs['Roughness'].default_value = 1.0
    try: bsdf.inputs['Specular IOR Level'].default_value = 0.0
    except Exception: pass
    if img is not None:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.interpolation = 'Closest'
        uvn = nt.nodes.new('ShaderNodeUVMap'); uvn.uv_map = uvmap
        if mapping_scale:
            mp = nt.nodes.new('ShaderNodeMapping'); mp.vector_type = 'POINT'
            mp.inputs['Scale'].default_value = (mapping_scale[0], mapping_scale[1], 1)
            nt.links.new(uvn.outputs['UV'], mp.inputs['Vector']); nt.links.new(mp.outputs['Vector'], t.inputs['Vector'])
        else:
            nt.links.new(uvn.outputs['UV'], t.inputs['Vector'])
        if vcol:
            vc = nt.nodes.new('ShaderNodeVertexColor'); vc.layer_name = 'Color'
            mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1.0
            nt.links.new(t.outputs['Color'], mix.inputs[6]); nt.links.new(vc.outputs['Color'], mix.inputs[7]); nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
        else:
            nt.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
    elif color is not None:
        bsdf.inputs['Base Color'].default_value = tuple(lin(color)) + (1.0,)
    m.use_backface_culling = True
    return m

# ------------------------------------------------------------------ kit -> skinned Blender mesh
def build_mesh(kit, name, mats, arm, ink=2):
    """mats: {key: bpy material}. Returns the mesh object, skinned to arm with rigid weights."""
    keys = list(mats.keys())
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in kit.V], [], [f['v'] for f in kit.F])
    for m in keys: me.materials.append(mats[m])
    parts = sorted({f['part'] for f in kit.F}); s_part = {p: i for i, p in enumerate(parts)}
    pa = me.attributes.new('part', 'INT', 'FACE')
    for i, (p, f) in enumerate(zip(me.polygons, kit.F)):
        p.material_index = keys.index(f['mat']); p.use_smooth = f['smooth']; pa.data[i].value = s_part[f['part']]
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    for p, f in zip(me.polygons, kit.F):
        for k, li in enumerate(p.loop_indices):
            l1.data[li].uv = (ink / 255.0, 0.0)
            if f['uv'] is not None: l0.data[li].uv = f['uv'][k]
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    groups = {}
    for vi, b in enumerate(kit.VB):
        if b not in groups: groups[b] = o.vertex_groups.new(name=b)
        groups[b].add([vi], 1.0, 'REPLACE')
    o.parent = arm; md = o.modifiers.new('Armature', 'ARMATURE'); md.object = arm
    o['parts'] = parts
    return o

def smart_uv(o, mat_keys_idx, island_scale=None, margin=0.03):
    """smart-project only the faces of the given material indices; island_scale {part: k} enlarges parts before packing"""
    bpy.context.view_layer.objects.active = o
    for x in bpy.context.selected_objects: x.select_set(False)
    o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bm = bmesh.from_edit_mesh(o.data)
    for f in bm.faces: f.select = f.material_index in mat_keys_idx
    bmesh.update_edit_mesh(o.data)
    o.data.uv_layers.active_index = 0
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    if island_scale:
        bm = bmesh.from_edit_mesh(o.data); uvl = bm.loops.layers.uv[0]; pl = bm.faces.layers.int.get('part')
        parts = list(o['parts'])
        # scale each selected face's uvs about its island centre: approximate by per-face-part centroid groups
        groups = {}
        for f in bm.faces:
            if not f.select: continue
            k = island_scale.get(parts[f[pl]], 1.0)
            if k != 1.0: groups.setdefault(parts[f[pl]], []).append(f)
        for part, fs in groups.items():
            k = island_scale[part]
            for f in fs:
                for l in f.loops: l[uvl].uv *= k
        bmesh.update_edit_mesh(o.data)
    bpy.ops.uv.select_all(action='SELECT')
    try:
        bpy.ops.uv.pack_islands(udim_source='CLOSEST_UDIM', rotate=True, margin=margin, shape_method='CONCAVE')
    except TypeError:
        bpy.ops.uv.pack_islands(rotate=True, margin=margin)
    bpy.ops.object.mode_set(mode='OBJECT')

# ------------------------------------------------------------------ texel rasteriser + painter
def raster(o, mat_idx, W, H, uv_xform=None):
    """for every texel covered by faces of material mat_idx: (part, rest position, normal, face index).
    uv_xform(u, v) -> (u, v) maps mesh uv to texture uv (e.g. a face frame)."""
    me = o.data; me.calc_loop_triangles()
    parts = list(o['parts']); pa = me.attributes['part'].data
    uvl = me.uv_layers[0].data
    tex = {}
    for lt in me.loop_triangles:
        if me.polygons[lt.polygon_index].material_index != mat_idx: continue
        P = [me.vertices[me.loops[l].vertex_index].co.copy() for l in lt.loops]
        N = [me.vertices[me.loops[l].vertex_index].normal.copy() if me.polygons[lt.polygon_index].use_smooth else me.polygons[lt.polygon_index].normal.copy() for l in lt.loops]
        U = []
        for l in lt.loops:
            u, v = uvl[l].uv
            if uv_xform: u, v = uv_xform(u, v)
            U.append((u * W - 0.5, v * H - 0.5))
        x0 = max(0, int(math.floor(min(p[0] for p in U))) - 1); x1 = min(W - 1, int(math.ceil(max(p[0] for p in U))) + 1)
        y0 = max(0, int(math.floor(min(p[1] for p in U))) - 1); y1 = min(H - 1, int(math.ceil(max(p[1] for p in U))) + 1)
        (ax, ay), (bx, by), (cx, cy) = U
        den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
        if abs(den) < 1e-12: continue
        part = parts[pa[lt.polygon_index].value]
        for y in range(y0, y1 + 1):
            for x in range(x0, x1 + 1):
                w0 = ((by - cy) * (x - cx) + (cx - bx) * (y - cy)) / den
                w1 = ((cy - ay) * (x - cx) + (ax - cx) * (y - cy)) / den
                w2 = 1 - w0 - w1
                if min(w0, w1, w2) < -0.02: continue
                inside = min(w0, w1, w2) >= 0
                key = (x, y)
                if key in tex and (tex[key][4] or not inside): continue
                c0, c1, c2 = max(0, w0), max(0, w1), max(0, w2); ss = c0 + c1 + c2
                pos = (P[0] * c0 + P[1] * c1 + P[2] * c2) / ss
                nrm = (N[0] * c0 + N[1] * c1 + N[2] * c2).normalized()
                tex[key] = (part, pos, nrm, lt.polygon_index, inside)
    return tex

def ao_bake(objs_bvh, tex, rays=20, dist=0.28, seed=7):
    rnd = random.Random(seed)
    dirs = []
    for i in range(rays):  # cosine-ish hemisphere samples (z up), rotated per texel by the normal frame
        u1, u2 = (i + rnd.random()) / rays, rnd.random()
        r = math.sqrt(u1); t = 2 * math.pi * u2
        dirs.append(Vector((r * math.cos(t), r * math.sin(t), math.sqrt(max(0, 1 - u1)))))
    out = {}
    for k, (part, pos, n, fi, ins) in tex.items():
        t = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
        b1 = n.cross(t).normalized(); b2 = n.cross(b1)
        o = pos + n * 0.006; hit = 0.0
        for d in dirs:
            w = b1 * d.x + b2 * d.y + n * d.z
            for bvh in objs_bvh:
                loc, nn, idx, dd = bvh.ray_cast(o, w, dist)
                if loc is not None: hit += 1.0 - (dd / dist) * 0.6; break
        out[k] = 1.0 - hit / rays
    # 3x3 blur inside the same part (kills the ray noise that read as speckle)
    sm = {}
    for (x, y), v in out.items():
        part = tex[(x, y)][0]; acc, w = 0.0, 0.0
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                q = (x + dx, y + dy)
                if q in out and tex[q][0] == part:
                    ww = 2.0 if (dx == 0 and dy == 0) else 1.0; acc += out[q] * ww; w += ww
        sm[(x, y)] = acc / w
    return sm

def bvh_of(objs):
    out = []
    for o in objs:
        bm = bmesh.new(); bm.from_mesh(o.data); bm.transform(Matrix.Identity(4))
        out.append(BVHTree.FromBMesh(bm)); bm.free()
    return out

KEY = Vector((-0.35, -0.55, 0.76)).normalized()  # baked light: front-left-top (same side as the in-game key)

def tone(ramp, x, px, py, band=0.14):
    """x in [0, len-1] continuous; dithered threshold between neighbours inside a narrow band (painterly blocks)"""
    cols = RAMP.get(ramp, [ramp]) if isinstance(ramp, str) else ramp   # a bare palette key = one flat tone
    x = max(0.0, min(len(cols) - 1.0, x))
    i = int(math.floor(x)); f = x - i
    if i >= len(cols) - 1: return srgb(cols[-1])
    # inside the band around 0.5 the dither decides, outside it snaps
    t = (f - 0.5) / band + 0.5
    pick = i + (1 if t > bayer(px, py) else 0)
    return srgb(cols[min(len(cols) - 1, pick)])

def paint(img, tex, ao, fn, W, H, dilate=3, bg='#000000', light=True):
    """fn(part, pos, nrm, ao, px, py) -> ('ramp', ramp, x_offset) | ('flat', hex) | ('mix', ramp, x_abs).
    x_offset shifts the lit tone (negative = darker paint, e.g. folds)."""
    px = [0.0] * (W * H * 4)
    filled = set()
    for (x, y), (part, pos, n, fi, ins) in tex.items():
        a = ao.get((x, y), 1.0)
        r = fn(part, pos, n, a, x, y)
        if r is None: continue
        if r[0] == 'flat': c = srgb(r[1])
        else:
            lam = max(0.0, n.dot(KEY))
            base = r[2] if len(r) > 2 else 0.0
            if r[0] == 'abs': xx = base
            elif not light: xx = 1.0 + (a - 0.85) * 3.0 + base
            else:   # mid tone dominates; creases (AO) go dark, only the surfaces facing the key get the light tone
                xx = 1.0 + (a - 0.85) * 3.2 + max(0.0, lam - 0.84) * 3.5 + min(0.0, lam - 0.15) * 1.2 + base
            c = tone(r[1], xx, x, y)
        o = (y * W + x) * 4; px[o:o + 4] = c + [1.0]; filled.add((x, y))
    # dilation into empty texels (nearest filtering + mip-less PSX: avoid seams)
    for _ in range(dilate):
        add = {}
        for (x, y) in filled:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                q = (x + dx, y + dy)
                if 0 <= q[0] < W and 0 <= q[1] < H and q not in filled and q not in add: add[q] = (x, y)
        for q, s in add.items():
            o = (q[1] * W + q[0]) * 4; so = (s[1] * W + s[0]) * 4; px[o:o + 4] = px[so:so + 4]
        filled |= set(add)
    bgc = srgb(bg) + [1.0]
    for y in range(H):
        for x in range(W):
            if (x, y) not in filled: o = (y * W + x) * 4; px[o:o + 4] = bgc
    img.pixels = px; img.pack()

def save_png(img, path, scale=1):
    W, H = img.size
    if scale == 1:
        c = img.copy(); c.filepath_raw = path; c.file_format = 'PNG'; c.save(); return
    src = list(img.pixels); big = bpy.data.images.new('big_' + img.name, W * scale, H * scale, alpha=True)
    out = [0.0] * (W * scale * H * scale * 4)
    for y in range(H * scale):
        for x in range(W * scale):
            i = ((y // scale) * W + (x // scale)) * 4; o = (y * W * scale + x) * 4; out[o:o + 4] = src[i:i + 4]
    big.pixels = out; big.filepath_raw = path; big.file_format = 'PNG'; big.save(); bpy.data.images.remove(big)

# ------------------------------------------------------------------ ribbons (static rest strips, Unity's verlet replaces them)
_white = None
def ribbon_strip(anchor, length, width, color_keys, out_dir, segs=3):
    global _white
    if _white is None:
        _white = new_image('T_Branco4', 4, 4); _white.pixels = [1.0] * 64; _white.pack()
    mat = bpy.data.materials.get('M_raw_fita_vc') or material('M_raw_fita_vc', _white, vcol=True)
    mat.use_backface_culling = False
    p = anchor.matrix_world.translation
    od = Vector((out_dir.x, out_dir.y, 0)); od = od.normalized() if od.length > 1e-5 else Vector((0, -1, 0))
    tang = Vector((-od.y, od.x, 0))
    V, C, Fc = [], [], []
    for i in range(segs + 1):
        t = i / segs; ctr = p + Vector((0, 0, -length * t)) + od * (0.05 * t * t + 0.01 * t)
        for sg in (-1, 1): V.append(ctr + tang * (width * 0.5 * sg) - p)
        col = lin(color_keys[min(len(color_keys) - 1, int(round(t * (len(color_keys) - 1))))])
        C += [col + (1.0,), col + (1.0,)]
    Fc = [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(segs)]
    me = bpy.data.meshes.new(anchor.name + '_strip'); me.from_pydata([tuple(v) for v in V], [], Fc)
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    for f in me.polygons:
        for li in f.loop_indices: l0.data[li].uv = (0.5, 0.5); l1.data[li].uv = (13 / 255.0, 0)
    ca = me.color_attributes.new('Color', 'FLOAT_COLOR', 'POINT')
    for i, c in enumerate(C): ca.data[i].color = c
    me.materials.append(mat)
    o = bpy.data.objects.new(anchor.name + '_strip', me); bpy.context.scene.collection.objects.link(o)
    o.parent = anchor; o.matrix_parent_inverse = Matrix.Identity(4); o.location = (0, 0, 0)
    o['staticStrip'] = 1
    return o

# ------------------------------------------------------------------ export + preview
def export_glb(path, objs=None):
    for o in bpy.context.selected_objects: o.select_set(False)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', export_yup=True, export_extras=True, export_apply=False,
                              export_vertex_color='ACTIVE', export_all_vertex_colors=True, export_texcoords=True, export_normals=True,
                              export_materials='EXPORT', export_animations=False, export_cameras=False, export_lights=False,
                              export_skins=True, export_def_bones=False, export_rest_position_armature=True)

def render_sheet(path, objs, kind='char', views=(0, 45, 90, 180), res=(256, 320), pose_fn=None, game_px=None):
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 4
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x, scn.render.resolution_y = res; scn.render.film_transparent = False
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    bg = scn.world.node_tree.nodes.get('Background'); bg.inputs[0].default_value = (0.30, 0.28, 0.42, 1); bg.inputs[1].default_value = 1.1
    if not bpy.data.objects.get('_sun'):
        sd = bpy.data.lights.new('_sun', 'SUN'); sd.energy = 2.4; sun = bpy.data.objects.new('_sun', sd); scn.collection.objects.link(sun)
        sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
    bpy.context.view_layer.update()
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        if o.type != 'MESH': continue
        dg = bpy.context.evaluated_depsgraph_get(); ev = o.evaluated_get(dg); me = ev.to_mesh()
        for v in me.vertices:
            w = o.matrix_world @ v.co; mn = Vector(map(min, mn, w)); mx = Vector(map(max, mx, w))
        ev.to_mesh_clear()
    ctr = (mn + mx) / 2; size = max((mx - mn).length, 0.2)
    cd = bpy.data.cameras.new('_cam'); cd.type = 'ORTHO'
    cd.ortho_scale = max(mx.z - mn.z, (mx - mn).xy.length * res[1] / res[0]) * 1.08
    cam = bpy.data.objects.new('_cam', cd); scn.collection.objects.link(cam); scn.camera = cam
    paths = []
    for i, yaw in enumerate(views):
        a = math.radians(yaw)
        d = Vector((math.sin(a), -math.cos(a), 0.12)).normalized()
        if kind == 'boi': d = Vector((math.cos(a), -math.sin(a), 0.15)).normalized()
        cam.location = ctr + d * size * 3
        cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
        p = path + '_tmp%d.png' % i; scn.render.filepath = p
        bpy.ops.render.render(write_still=True); paths.append(p)
    imgs = [bpy.data.images.load(p) for p in paths]
    W, H = imgs[0].size; n = len(imgs)
    sheet = bpy.data.images.new('sheet', W * n, H)
    px = [0.0] * (W * n * H * 4)
    for k, im in enumerate(imgs):
        src = list(im.pixels)
        for y in range(H):
            o0 = (y * W * n + k * W) * 4; px[o0:o0 + W * 4] = src[y * W * 4:(y + 1) * W * 4]
    sheet.pixels = px; sheet.filepath_raw = path; sheet.file_format = 'PNG'; sheet.save()
    for p, im in zip(paths, imgs):
        bpy.data.images.remove(im)
        try: os.remove(p)
        except Exception: pass
    bpy.data.images.remove(sheet)
    bpy.data.objects.remove(cam)
