# LEVANTA, BOI! cast: generic 4-head person (MODELADOR). Used by the supporting cast (masc1/masc2, biluca, kel, dede).
# Pipeline: everything is modelled and PAINTED in Tonho's canonical space (head top 1.58, pivots as in tonho.py), then a
# per-character DEFORM (height, head size, stoop, head forward, knees out, overall width) moves the vertices and the pivots,
# and only then the armature (bones +Z, identity rest) is made and the meshes are skinned / parented. So paint rules stay simple
# and every character keeps the contract of tonho.glb: body/hips/chest/head/hatPivot/hat/uArm/fArm/hand/itemPivot/item/thigh/shin/foot.
# One material per skinned mesh (glTFast 6.10.2 bug): body = corpo only; face (rosto, 4 expressions 32x32) and props are rigid.
import bpy, math, os, json, time, importlib
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame

V = lambda *a: Vector(a)
def lerp(a, b, t): return Vector(a).lerp(Vector(b), t)
HSC, NECK = 1.38, 1.17
def hz(z): return NECK + (z - 1.29) * HSC
def HS(x, y, z): return V(x * HSC, y * HSC, hz(z))
HEAD_TOP = hz(1.588)

P0 = {
    'body': (0, 0, 0), 'hips': (0, 0, 0.76), 'chest': (0, 0, 0.86), 'head': (0, 0, NECK),
    'hatPivot': (0, 0, 1.56), 'hat': (0, 0, 1.56),
    'uArmL': (-0.215, 0, 1.08), 'fArmL': (-0.235, 0, 0.84), 'handL': (-0.245, 0, 0.615),
    'uArmR': (0.215, 0, 1.08), 'fArmR': (0.235, 0, 0.84), 'handR': (0.245, 0, 0.615),
    'itemPivot': (0.249, -0.016, 0.53), 'item': (0.249, -0.016, 0.53),
    'thighL': (-0.095, 0, 0.72), 'shinL': (-0.095, 0, 0.40), 'footL': (-0.095, 0, 0.075),
    'thighR': (0.095, 0, 0.72), 'shinR': (0.095, 0, 0.40), 'footR': (0.095, 0, 0.075),
}
BONES = [('body', None), ('hips', 'body'), ('chest', 'hips'), ('head', 'chest'), ('hatPivot', 'head'), ('hat', 'hatPivot'),
         ('uArmL', 'chest'), ('fArmL', 'uArmL'), ('handL', 'fArmL'), ('uArmR', 'chest'), ('fArmR', 'uArmR'), ('handR', 'fArmR'),
         ('itemPivot', 'handR'), ('item', 'itemPivot'),
         ('thighL', 'hips'), ('shinL', 'thighL'), ('footL', 'shinL'), ('thighR', 'hips'), ('shinR', 'thighR'), ('footR', 'shinR')]
HEADG = {'head', 'hatPivot', 'hat'}
UPPER = HEADG | {'chest', 'uArmL', 'fArmL', 'handL', 'uArmR', 'fArmR', 'handR', 'itemPivot', 'item'}
FW, FZ0 = 0.25 * HSC, hz(1.305); FH = FW
def face_uv(p): return ((p.x + FW / 2) / FW, (p.z - FZ0) / FH)

# ------------------------------------------------------------------ canonical body (C = character params dict)
def body_kit(C):
    k = Kit(); w = C.get('widths', (1, 1, 1))   # shoulder, waist, hip multipliers
    R = [(0.665, 0.125 * w[2], 0.090, 'hips'), (0.74, 0.160 * w[2], 0.106, 'hips'), (0.82, 0.138 * w[1], 0.094 * C.get('belly', 1), 'hips'),
         (0.90, 0.150 * w[1], 0.100 * C.get('belly', 1), 'chest'), (0.98, 0.188 * w[0], 0.112, 'chest'), (1.055, 0.205 * w[0], 0.102, 'chest'),
         (1.11, 0.110 * w[0], 0.080, 'chest')]
    k.loft([((0, 0, z), rx, ry, b, {'n': 8}) for z, rx, ry, b in R], 'corpo', 'torso', cap0='flat', cap1='flat')
    nk = {'n': 6, 'phase': math.radians(30)}
    nr = [((0, 0.006, 1.06), 0.058, 0.055, 'chest', nk), ((0, 0.006, NECK), 0.056, 0.053, 'head', nk), ((0, 0.0, 1.25), 0.052, 0.050, 'head', nk)]
    k.loft([nr[0], nr[2]] if C.get('lean') else nr, 'corpo', 'neck')
    head(k, C)
    for s, S in ((-1, 'L'), (1, 'R')):
        arm(k, s, S, C); hand(k, s, S, C); leg(k, s, S, C); foot(k, s, S, C)
    if C.get('skirt'): skirt(k, C['skirt'])
    return k

def head(k, C):
    n, ph = 10, math.radians(18)
    rings = [(1.315, 0.042, 0.034, -0.040), (1.345, 0.092, 0.090, -0.014), (1.395, 0.108, 0.112, -0.006),
             (1.44, 0.116, 0.118, 0.0), (1.49, 0.117, 0.118, 0.006), (1.545, 0.100, 0.104, 0.012)]
    jaw = C.get('jaw', 1.0)
    def shape(a):
        s = math.sin(a); return (1.0, 1.0 + (0.12 if s < 0 else -0.02) * abs(s))
    ids = [k.ring(HS(0, yo, z), n, rx * HSC * (jaw if z < 1.40 else 1), ry * HSC, 'head', V(1, 0, 0), V(0, -1, 0), ph, shape) for z, rx, ry, yo in rings]
    per = 2 * math.pi * 0.16
    for r in range(len(ids) - 1):
        a, b = ids[r], ids[r + 1]
        for i in range(n):
            j = (i + 1) % n; q = (a[i], b[i], b[j], a[j])
            if i <= 3: k.f(q, 'rosto', 'face', uv=[face_uv(k.V[x]) for x in q])
            else: k.f(q, 'corpo', 'head', uv=[(uu / n * per, k.V[x].z) for uu, x in zip((i, i, i + 1, i + 1), q)])
    k.cap(ids[0], 'corpo', 'head', apex=HS(0, -0.018, 1.302), flip=True)
    k.cap(ids[-1], 'corpo', 'head', apex=HS(0, 0.018, 1.588))
    nz = C.get('nose', 1.0)
    t = k.v(HS(0, -0.117, 1.448), 'head'); tip = k.v(HS(0, -0.117 - 0.028 * nz, 1.398 - 0.006 * (nz - 1)), 'head')
    bl = k.v(HS(-0.021 * nz, -0.113, 1.392), 'head'); br = k.v(HS(0.021 * nz, -0.113, 1.392), 'head')
    for q, out in (((t, bl, tip), V(-1, -1, 0.2)), ((t, tip, br), V(1, -1, 0.2)), ((bl, br, tip), V(0, -0.3, -1))):
        k.fo(q, 'rosto', 'face', out, uv=[face_uv(k.V[x]) for x in q], smooth=False)
    for s in (-1, 1):
        k.box(HS(s * 0.116, 0.008, 1.425), (0.035, 0.05, 0.08 * C.get('ears', 1)), 'head', 'corpo', 'ear')

def arm(k, s, S, C):
    sh, el, wr = V(*P0['uArm' + S]), V(*P0['fArm' + S]), V(*P0['hand' + S]); t = C.get('arm', 1.0)
    u, f = 'uArm' + S, 'fArm' + S; sl = C.get('sleeve', 1.0)    # sleeve flare at the cuff (coat / tunic)
    kw = {'n': 6, 'phase': math.radians(30)}
    rings = [(sh + V(0, 0, 0.058), 0.032, 0.032, u), (sh + V(0, 0, 0.026), 0.072, 0.068, u), (lerp(sh, el, 0.5), 0.068, 0.064, u),
             (el + V(0, 0, 0.025), 0.060, 0.058, u), (el - V(0, 0, 0.022), 0.059, 0.057, f),
             (wr + V(0, 0, 0.045), 0.056 * sl, 0.053 * sl, f), (wr + V(0, 0, 0.004), 0.050 * sl, 0.048 * sl, f), (wr + V(0, 0, -0.002), 0.036, 0.034, f)]
    if C.get('lean'): rings = [rings[i] for i in (1, 2, 3, 4, 5, 7)]   # budget cast (mascarados): fewer joint rings
    k.loft([(c, rx * t, ry * t, b, kw) for c, rx, ry, b in rings], 'corpo', 'arm' + S, cap0=sh + V(0, 0, 0.07), cap1='flat')

def hand(k, s, S, C):
    HAND = C.get('hand', 1.3)
    wr = V(*P0['hand' + S]); b = 'hand' + S
    curl = (0.020 if S == 'R' else 0.010) * HAND
    def h(x, y, z): return wr + V(x, y, z) * HAND
    kw = {'n': 6, 'phase': 0.0}
    rings = [(h(0, 0, 0.010), 0.024, 0.033), (h(0, 0, -0.050), 0.027, 0.045), (h(-s * curl / HAND, -0.004, -0.100), 0.022, 0.042)]
    k.loft([(c, rx * HAND, ry * HAND, b, kw) for c, rx, ry in rings], 'corpo', 'hand', cap0='flat', cap1=h(-s * curl * 1.5 / HAND, -0.006, -0.124))
    if C.get('lean'): return
    q = {'n': 4, 'phase': math.radians(45)}
    k.loft([(h(-s * 0.012, -0.034, -0.030), 0.014 * HAND, 0.013 * HAND, b, q), (h(-s * 0.024, -0.050, -0.062), 0.011 * HAND, 0.010 * HAND, b, q)],
           'corpo', 'hand', cap1=h(-s * 0.03, -0.056, -0.078))

def leg(k, s, S, C):
    hp, kn, an = V(*P0['thigh' + S]), V(*P0['shin' + S]), V(*P0['foot' + S])
    t, sh = 'thigh' + S, 'shin' + S; th = C.get('leg', 1.2); bag = C.get('trouser', 1.0)   # baggy trousers widen the shin
    kw = {'n': 6, 'phase': math.radians(30)}
    rings = [(hp + V(0, 0, 0.06), 0.078, 0.078, t), (hp, 0.092, 0.088, t), (lerp(hp, kn, 0.5), 0.080, 0.078, t),
             (kn + V(0, 0, 0.030), 0.068, 0.066, t), (kn - V(0, 0, 0.020), 0.066 * bag, 0.065 * bag, sh),
             (lerp(kn, an, 0.4), 0.068 * bag, 0.070 * bag, sh), (an + V(0, 0, 0.045), 0.052 * bag, 0.052 * bag, sh)]
    if C.get('lean'): rings = [rings[i] for i in (0, 2, 3, 4, 6)]
    k.loft([(c, rx * th, ry * th, b, kw) for c, rx, ry, b in rings], 'corpo', 'leg' + S, cap1='flat')

def foot(k, s, S, C):
    x = P0['foot' + S][0]; b = 'foot' + S; F = C.get('foot', 1.0)
    kw = {'n': 6, 'phase': 0.0}
    rings = [((x, 0.062, 0.052), 0.044, 0.050), ((x, -0.025, 0.050), 0.052, 0.050), ((x, -0.115 * F, 0.036), 0.056, 0.036)]
    if C.get('lean'): rings = [rings[0], rings[2]]
    k.loft([(V(*c), rx * F, ry, b, kw) for c, rx, ry in rings], 'corpo', 'foot', cap0='flat', cap1=V(x, -0.185 * F, 0.024))

def skirt(k, sk):
    """sk: {'cols': [...], 'zt', 'zb', 'rt', 'rb', 'tip', 'bone'} panels like Tonho's saiote / a coat or dress hem"""
    cols = sk['cols']; N = len(cols); faces = []
    zt, zb, rt, rb = sk['zt'], sk['zb'], sk['rt'], sk['rb']; ztip = zb - sk.get('tip', 0.04); bone = sk.get('bone', 'hips')
    for p in range(N):
        ca = math.pi / 2 + p * 2 * math.pi / N; hw = math.pi / N * (1.2 if sk.get('tip', 0.04) > 0 else 1.0)
        kk = 1.0 if p % 2 == 0 else sk.get('alt', 1.035)
        def at(a, r, z): return (math.cos(a) * r * kk, -math.sin(a) * r * kk, z)
        t0 = k.v(at(ca - hw, rt, zt), bone); t1 = k.v(at(ca + hw, rt, zt), bone)
        b0 = k.v(at(ca - hw * 0.92, rb, zb), bone); b1 = k.v(at(ca + hw * 0.92, rb, zb), bone)
        out = V(math.cos(ca), -math.sin(ca), 0.25); part = 'skirt_%02d_%s' % (p, cols[p])
        T = V(-math.sin(ca), -math.cos(ca), 0)
        def uv(q): return [(k.V[x].dot(T), k.V[x].z) for x in q]
        faces.append(k.fo((t0, t1, b1, b0), 'corpo', part, out, uv=uv((t0, t1, b1, b0))))
        if sk.get('tip', 0.04) > 0:
            tp = k.v(at(ca, rb * 1.01, ztip), bone); faces.append(k.fo((b0, b1, tp), 'corpo', part, out, uv=uv((b0, b1, tp))))
    k.double(faces, 0.003)

# ------------------------------------------------------------------ face painting (generic, per-character options)
def face_px(z): return (z - FZ0) / FH * 32
EYE_X = (8, 20)
EYE_Y = int(round(face_px(hz(1.442)))) - 3
MOUTH_Y = int(round(face_px(hz(1.368))))
def face_features(F, e, x, y):
    """F: {'brow': colour, 'old': bool (heavy lids/bags), 'kid': bool (bigger eyes, no brow corner), 'moustache': colour or None,
    'cheeks': colour or None, 'wrinkles': bool}"""
    kid = F.get('kid'); old = F.get('old')
    for k2, ex in enumerate(EYE_X):
        ey = EYE_Y - (1 if kid else 0); inward = 1 if k2 == 0 else 0; eh = 5 if kid else 4
        if e == 3:
            if y == ey + 1 and ex <= x <= ex + 3: return 'breu'
            if y == ey + 2 and (x == ex - 1 or x == ex + 4): return 'breu'
        else:
            top = ey + eh - (1 if old and e != 2 else 0)
            if ex <= x <= ex + 3 and ey <= y <= ey + eh:
                if y >= top: return 'breu' if y == top else F.get('lid', 'peleS')
                px0 = ex + 1 + inward - (1 if kid and k2 == 1 else 0)
                if px0 <= x <= px0 + 1 and ey <= y <= ey + 2 + (1 if (e == 2 or kid) else 0):
                    return 'cal' if (x == px0 + (0 if k2 == 0 else 1) and y == ey + 2 + (1 if kid else 0)) else 'breu'
                return 'cal'
            if old and y == ey - 1 and ex <= x <= ex + 3 and (x + k2) % 2 == 0: return 'peleS'     # under-eye bag
        by = ey + eh + 2 + (1 if e == 2 else 0)
        if y == by and ex - 1 <= x <= ex + 4: return F.get('brow', 'breu')
        if F.get('bushy') and y == by + 1 and ex <= x <= ex + 3: return F.get('brow', 'breu')
        if not kid and e == 0 and y == by - 1 and x == (ex + 4 if k2 == 0 else ex - 1): return F.get('brow', 'breu')
    if F.get('wrinkles') and y == EYE_Y + 9 and 11 <= x <= 20 and x % 3 != 0: return 'peleS'
    my = MOUTH_Y
    mo = F.get('moustache')
    if mo and y == my + 2 and 13 <= x <= 18: return mo        # small: one row, never reads as a big white mouth/eyes
    ch = F.get('cheeks')
    if ch and my + 2 <= y <= my + 3 and (x in (5, 6, 25, 26)): return ch
    if e == 0:
        if y == my and 14 <= x <= 17: return 'encS'
    elif e == 1:
        if y == my and 12 <= x <= 19: return 'encS' if x in (12, 19) else 'cal'
        if y == my - 1 and 13 <= x <= 18: return 'encS'
        if y == my - 2 and 14 <= x <= 17: return 'encS'
    elif e == 2:
        if my - 2 <= y <= my + 1 and 14 <= x <= 17:
            if (y in (my - 2, my + 1)) and (x in (14, 17)): return None
            return 'encS'
    else:
        if y == my and 14 <= x <= 17: return 'encS'
    return None

def hair_at(F, p):
    """hair mask in canonical space (front cell + head): 'short', 'bald' (fringe round the back), 'long' (kid), 'none' (hat covers)"""
    st = F.get('hair', 'short')
    if st == 'none': return False
    if st == 'bald': return hz(1.39) < p.z < hz(1.465) and p.y > 0.055 * HSC   # white fringe low round the back only
    if st == 'long': return p.z > hz(1.49) or p.y > 0.02 * HSC and p.z > hz(1.30) or (abs(p.x) > 0.095 * HSC and p.z > hz(1.40))
    return p.z > hz(1.505) or (p.y > 0.035 * HSC and p.z > hz(1.36)) or (abs(p.x) > 0.095 * HSC and p.z > hz(1.47))

# ------------------------------------------------------------------ deform canonical -> character
def make_T(C):
    S = C.get('height', 1.0); SW = C.get('width', 1.0); K = C.get('head', 1.0)
    st = math.radians(C.get('stoop', 0.0)); fwd = C.get('head_fwd', 0.0); ko = C.get('knees_out', 0.0)
    chest = V(*P0['chest']); neck = V(*P0['head'])
    R = Matrix.Rotation(st, 3, 'X')
    def T(v, bone):
        v = Vector(v)
        if bone in HEADG: v = neck + (v - neck) * K + V(0, -fwd, 0)
        if bone in UPPER and st: v = chest + R @ (v - chest)
        if ko and bone[:-1] in ('shin', 'foot'):
            s = -1 if bone.endswith('L') else 1; v = v + V(s * ko * (1.0 if bone.startswith('shin') else 1.0), 0, 0)
        return V(v.x * SW, v.y * SW, v.z * S)
    return T

# ------------------------------------------------------------------ build
def new_obj(kit, name, mats, ink=2):
    """world-space mesh (no parent yet); faces carry 'part'; returns object"""
    kit.auto_uv()
    keys = [k for k in mats if any(f['mat'] == k for f in kit.F)]
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in kit.V], [], [f['v'] for f in kit.F])
    for k in keys: me.materials.append(mats[k])
    parts = sorted({f['part'] for f in kit.F}); sp = {p: i for i, p in enumerate(parts)}
    pa = me.attributes.new('part', 'INT', 'FACE')
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    for i, (pl, f) in enumerate(zip(me.polygons, kit.F)):
        pl.material_index = keys.index(f['mat']); pl.use_smooth = f['smooth']; pa.data[i].value = sp[f['part']]
        for c, li in enumerate(pl.loop_indices):
            l1.data[li].uv = (ink / 255.0, 0.0)
            if f['uv'] is not None: l0.data[li].uv = f['uv'][c]
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o['parts'] = parts
    return o

def build(B, OUT, PREV, name):
    t0 = time.time()
    modname = 'masc' if name.startswith('masc') else name.split('_')[0]   # kel_papelao -> kel.setup('kel_papelao')
    D = importlib.import_module(modname); importlib.reload(D)
    if hasattr(D, 'setup'): D.setup(name)
    C = D.C; F = D.FACE
    lp.reset()
    I_body = lp.new_image('T_%s_corpo' % name, 128, 128); I_face = lp.new_image('T_%s_rosto' % name, 128, 32)
    M = {'corpo': lp.material('M_%s_%s_corpo' % (C.get('ink', 'enc'), name), I_body),
         'rosto': lp.material('M_pele_%s_head_rosto' % name, I_face, mapping_scale=(0.25, 1.0)),
         'espelho': lp.material('M_mirror_%s_unlit' % name, color='#FFFFFF')}
    M['espelho']['ink'] = 15; M['espelho']['inkName'] = 'mirror'
    kb = body_kit(C)
    kface, kb = kb.split({'rosto'})
    body = new_obj(kb, name + '_corpo', M); face = new_obj(kface, 'headMesh', M)
    props = []   # (obj, kit, bone)
    nodes = {}   # extra non-bone nodes (e.g. 'mask' under head, so the code can detach it)
    for pr in D.props():
        kit, oname, bone = pr[:3]
        o = new_obj(kit, oname, M); props.append((o, kit, bone))
        if len(pr) > 3: nodes[o.name] = pr[3]
    # UVs (one 128 atlas for body + props on 'corpo'), paint in canonical space
    pairs = [(body, M['corpo'])] + [(o, M['corpo']) for o, _, _ in props if B.mat_index(o, M['corpo'])]
    def scale_parts(p):
        if p in ('head', 'ear'): return 1.4
        if p.startswith('skirt') and p.endswith('_in'): return 0.35
        if p.endswith('_in'): return 0.5
        return D.uv_scale(p) if hasattr(D, 'uv_scale') else 1.0
    B.multi_smart_uv(pairs, 0.012, scale_parts)
    solids = [body, face] + [o for o, _, _ in props]
    import bmesh
    bvh = []
    for o in solids:
        bm = bmesh.new(); bm.from_mesh(o.data); bvh.append(lp.BVHTree.FromBMesh(bm)); bm.free()
    def paint_any(part, p, n, ao, x, y):
        r = D.paint(part, p, n, ao, x, y)
        if r is not None: return r
        if part == 'neck': return ('ramp', F.get('skin', 'pele'), -0.4 if p.z < 1.10 else 0.0)
        if part == 'ear': return ('ramp', F.get('skin', 'pele'), 0.0)
        if part == 'head': return ('ramp', F.get('hairc', 'cabelo'), 0.3) if hair_at(F, p) else ('ramp', F.get('skin', 'pele'), 0.0)
        if part == 'hand': return ('ramp', F.get('glove', F.get('skin', 'pele')), 0.0)
        return ('ramp', C.get('ink', 'enc'), 0.0)
    tb = B.raster_many(pairs, 128, 128)
    lp.paint(I_body, tb, lp.ao_bake(bvh, tb, rays=20), paint_any, 128, 128, dilate=4, bg=C.get('bg', '#2E2A55'))
    for o, kit, bone in props:
        for mk in ('espelho',):
            pass
    tfa = B.raster_many([(face, M['rosto'])], 128, 32, uv_xform=lambda u, v: (u * 0.25, v))
    aof = lp.ao_bake(bvh, tfa, rays=20)
    tmp = lp.new_image('_face0', 32, 32); t32 = {k: v for k, v in tfa.items() if k[0] < 32}
    def face_base(part, p, n, ao, x, y):
        if hair_at(F, p): return ('ramp', F.get('hairc', 'cabelo'), 0.3)
        return ('ramp', F.get('skin', 'pele'), -0.25)
    lp.paint(tmp, t32, aof, face_base, 32, 32, dilate=3, bg='#7A4A30')
    base = list(tmp.pixels); px = [0.0] * (128 * 32 * 4)
    for e in range(4):
        for y in range(32):
            for x in range(32):
                c = base[(y * 32 + x) * 4:(y * 32 + x) * 4 + 4]
                f = face_features(F, e, x, y)
                if f: c = lp.srgb(f) + [1.0]
                o_ = (y * 128 + e * 32 + x) * 4; px[o_:o_ + 4] = c
    I_face.pixels = px; I_face.pack()
    # deform canonical -> character, then rig
    T = make_T(C)
    P = {n_: T(V(*p), n_) for n_, p in P0.items()}
    def deform(o, kit, bone=None):
        me = o.data
        for i, v in enumerate(me.vertices): v.co = T(v.co, bone or kit.VB[i])
        me.update()
    deform(body, kb); deform(face, kface)
    for o, kit, bone in props: deform(o, kit)
    arm = lp.make_armature('Armature', [(n_, p_, P[n_]) for n_, p_ in BONES])
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root); arm.parent = root
    root['asset'] = name; root['kind'] = 'char'
    groups = {}
    for vi, b in enumerate(kb.VB):
        if b not in groups: groups[b] = body.vertex_groups.new(name=b)
        groups[b].add([vi], 1.0, 'REPLACE')
    body.parent = arm; md = body.modifiers.new('Armature', 'ARMATURE'); md.object = arm
    def rigid(o, bone):
        org = P[bone]
        for v in o.data.vertices: v.co = v.co - org
        o.data.update(); lp.parent_to_bone(o, arm, bone, Matrix.Translation(org))
    rigid(face, 'head')
    for o, kit, bone in props:
        if o.name in nodes:   # mesh under an Empty named nodes[o] that sits at the bone pivot
            e = bpy.data.objects.new(nodes[o.name], None); bpy.context.scene.collection.objects.link(e)
            lp.parent_to_bone(e, arm, bone, Matrix.Translation(P[bone]))
            org = P[bone]
            for v in o.data.vertices: v.co = v.co - org
            o.data.update(); o.parent = e; o.matrix_parent_inverse = Matrix.Identity(4); o.location = (0, 0, 0)
        else: rigid(o, bone)
    # ribbons (canonical positions -> deformed)
    strips = []
    for an, pos, bone, spec, outd in D.ribbons():
        e = bpy.data.objects.new(an, None); bpy.context.scene.collection.objects.link(e)
        lp.parent_to_bone(e, arm, bone, Matrix.Translation(T(pos, bone))); e['ribbon'] = spec
        strips.append(lp.ribbon_strip(e, spec['len'], spec['width'], spec['colors'], outd))
    bpy.context.view_layer.update()
    tris = {'body': kb.tris() + kface.tris(), 'props': sum(k_.tris() for _, k_, _ in props)}
    tris['total'] = tris['body'] + tris['props']; root['tris'] = tris['total']
    for o in bpy.data.objects: o.select_set(False)
    dst = os.path.join(OUT, name + '.glb'); lp.export_glb(dst)
    lp.render_sheet(os.path.join(PREV, name + '.png'), [body, face] + [o for o, _, _ in props] + strips)
    lp.save_png(I_body, os.path.join(PREV, name + '_tex_corpo.png'), 4); lp.save_png(I_face, os.path.join(PREV, name + '_tex_rosto.png'), 4)
    rec = {'name': name, 'tris': tris, 'file': dst, 'seconds': round(time.time() - t0, 1)}
    print('BUILT', json.dumps(rec))
    return rec
