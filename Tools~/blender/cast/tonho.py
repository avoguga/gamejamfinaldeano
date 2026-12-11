# TONHO (Guerreiro, hero) for LEVANTA, BOI! — PERSONAGENS_REF §5.3 + REV_ARTE c1. 4 heads (lead, 11/12), head top 1.60.
# Costume: encarnado tunic tapered at the waist, gold galao on collar/cuffs/belt, gold cross sash with 3 mirrors, ribbon saiote to
# mid-thigh (encarnado at most 1 in 14), white trousers with red garters, big dark slippers; cathedral hat with 3 towers in real
# volume (centre highest with a cross), mirror grid, niches with saints, stained glass, 10-sided brim with a gold fringe;
# 14 ribbon anchors (100 deg window on the face); sword with 4-sided blade, white tip, gold guard + mirror, 3 ribbons.
import math
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame

NAME = 'tonho'
V = lambda *a: Vector(a)
def lerp(a, b, t): return Vector(a).lerp(Vector(b), t)

# head built in the old 0.29 u design space, scaled to a 0.40 u head (4 heads at 1.60)
HSC, NECK = 1.38, 1.17
def hz(z): return NECK + (z - 1.29) * HSC
def HS(x, y, z): return V(x * HSC, y * HSC, hz(z))
HEAD_TOP = hz(1.588)

P = {
    'body': (0, 0, 0), 'hips': (0, 0, 0.76), 'chest': (0, 0, 0.86), 'head': (0, 0, NECK),
    'hatPivot': (0, 0, 1.56), 'hat': (0, 0, 1.56),
    'uArmL': (-0.222, 0, 1.08), 'fArmL': (-0.242, 0, 0.84), 'handL': (-0.252, 0, 0.615),
    'uArmR': (0.222, 0, 1.08), 'fArmR': (0.242, 0, 0.84), 'handR': (0.252, 0, 0.615),
    'itemPivot': (0.256, -0.016, 0.53), 'item': (0.256, -0.016, 0.53),
    'thighL': (-0.095, 0, 0.72), 'shinL': (-0.095, 0, 0.40), 'footL': (-0.095, 0, 0.075),
    'thighR': (0.095, 0, 0.72), 'shinR': (0.095, 0, 0.40), 'footR': (0.095, 0, 0.075),
}
BONES = [('body', None), ('hips', 'body'), ('chest', 'hips'), ('head', 'chest'), ('hatPivot', 'head'), ('hat', 'hatPivot'),
         ('uArmL', 'chest'), ('fArmL', 'uArmL'), ('handL', 'fArmL'), ('uArmR', 'chest'), ('fArmR', 'uArmR'), ('handR', 'fArmR'),
         ('itemPivot', 'handR'), ('item', 'itemPivot'),
         ('thighL', 'hips'), ('shinL', 'thighL'), ('footL', 'shinL'), ('thighR', 'hips'), ('shinR', 'thighR'), ('footR', 'shinR')]

# face cell (planar, front) -> uv [0,1]^2 of one 32x32 atlas cell
FW, FZ0 = 0.25 * HSC, hz(1.305)
FH = FW
def face_uv(p): return ((p.x + FW / 2) / FW, (p.z - FZ0) / FH)

SKIRT = ['ouro', 'verde', 'azul', 'rosa', 'cal', 'laranja', 'ouro', 'azul', 'enc', 'verde', 'cal', 'rosa', 'azul', 'laranja']
Z_BELT = (0.80, 0.85); Z_COLLAR = 1.088

# ------------------------------------------------------------------ body (skinned)
def body_kit():
    k = Kit()
    R = [(0.665, 0.125, 0.090, 'hips', 0.0), (0.74, 0.160, 0.106, 'hips', 0.0), (0.82, 0.138, 0.094, 'hips', 0.0),
         (0.88, 0.146, 0.098, 'chest', 0.0), (0.97, 0.190, 0.115, 'chest', -0.008), (1.055, 0.212, 0.104, 'chest', 0.0),
         (1.11, 0.112, 0.080, 'chest', 0.006)]
    k.loft([((0, y, z), rx, ry, b, {'n': 8}) for z, rx, ry, b, y in R], 'corpo', 'torso', cap0='flat', cap1='flat')
    nk = {'n': 6, 'phase': math.radians(30)}
    k.loft([((0, 0.006, 1.06), 0.058, 0.055, 'chest', nk), ((0, 0.006, NECK), 0.056, 0.053, 'head', nk),
            ((0, 0.0, 1.25), 0.052, 0.050, 'head', nk)], 'corpo', 'neck')
    head(k)
    for s, S in ((-1, 'L'), (1, 'R')):
        arm(k, s, S); hand(k, s, S); leg(k, s, S); foot(k, s, S)
    skirt(k)
    return k

def head(k):
    n, ph = 10, math.radians(18)
    rings = [(1.315, 0.042, 0.034, -0.040), (1.345, 0.092, 0.090, -0.014), (1.395, 0.108, 0.112, -0.006),
             (1.44, 0.116, 0.118, 0.0), (1.49, 0.117, 0.118, 0.006), (1.545, 0.100, 0.104, 0.012)]
    def shape(a):
        s = math.sin(a)
        return (1.0, 1.0 + (0.12 if s < 0 else -0.02) * abs(s))   # occiput bulges back, face slightly flat
    ids = [k.ring(HS(0, yo, z), n, rx * HSC, ry * HSC, 'head', V(1, 0, 0), V(0, -1, 0), ph, shape) for z, rx, ry, yo in rings]
    per = 2 * math.pi * 0.16
    for r in range(len(ids) - 1):
        a, b = ids[r], ids[r + 1]
        for i in range(n):
            j = (i + 1) % n; q = (a[i], b[i], b[j], a[j])
            if i <= 3: k.f(q, 'rosto', 'face', uv=[face_uv(k.V[x]) for x in q])
            else: k.f(q, 'corpo', 'head', uv=[(uu / n * per, k.V[x].z) for uu, x in zip((i, i, i + 1, i + 1), q)])
    k.cap(ids[0], 'corpo', 'head', apex=HS(0, -0.018, 1.302), flip=True)
    k.cap(ids[-1], 'corpo', 'head', apex=HS(0, 0.018, 1.588))
    t = k.v(HS(0, -0.117, 1.448), 'head'); tip = k.v(HS(0, -0.145, 1.398), 'head')
    bl = k.v(HS(-0.021, -0.113, 1.392), 'head'); br = k.v(HS(0.021, -0.113, 1.392), 'head')
    for q, out in (((t, bl, tip), V(-1, -1, 0.2)), ((t, tip, br), V(1, -1, 0.2)), ((bl, br, tip), V(0, -0.3, -1))):
        k.fo(q, 'rosto', 'face', out, uv=[face_uv(k.V[x]) for x in q], smooth=False)
    for s in (-1, 1):
        k.box(HS(s * 0.116, 0.008, 1.425), (0.035, 0.05, 0.08), 'head', 'corpo', 'ear')

def arm(k, s, S):
    sh, el, wr = V(*P['uArm' + S]), V(*P['fArm' + S]), V(*P['hand' + S])
    u, f = 'uArm' + S, 'fArm' + S
    kw = {'n': 6, 'phase': math.radians(30)}
    rings = [(sh + V(0, 0, 0.058), 0.032, 0.032, u), (sh + V(0, 0, 0.030), 0.070, 0.066, u), (sh, 0.082, 0.075, u),
             (lerp(sh, el, 0.5), 0.068, 0.064, u), (el + V(0, 0, 0.030), 0.060, 0.058, u),
             (el - V(0, 0, 0.022), 0.059, 0.057, f), (lerp(el, wr, 0.42), 0.064, 0.058, f),
             (wr + V(0, 0, 0.050), 0.056, 0.053, f), (wr + V(0, 0, 0.004), 0.068, 0.065, f), (wr + V(0, 0, -0.002), 0.038, 0.036, f)]
    k.loft([(c, rx, ry, b, kw) for c, rx, ry, b in rings], 'corpo', 'arm' + S, cap0=sh + V(0, 0, 0.07), cap1='flat')

HAND = 1.33   # big gloved hands (PaRappa rule)
def hand(k, s, S):
    wr = V(*P['hand' + S]); b = 'hand' + S
    curl = (0.020 if S == 'R' else 0.010) * HAND
    def h(x, y, z): return wr + V(x, y, z) * HAND
    kw = {'n': 6, 'phase': 0.0}
    rings = [(h(0, 0, 0.010), 0.024, 0.033), (h(0, 0, -0.045), 0.027, 0.045), (h(-s * curl * 0.4 / HAND, 0, -0.082), 0.025, 0.046),
             (h(-s * curl / HAND, -0.004, -0.110), 0.021, 0.041)]
    k.loft([(c, rx * HAND, ry * HAND, b, kw) for c, rx, ry in rings], 'corpo', 'hand', cap0='flat', cap1=h(-s * curl * 1.5 / HAND, -0.006, -0.128))
    q = {'n': 4, 'phase': math.radians(45)}
    k.loft([(h(-s * 0.012, -0.034, -0.030), 0.014 * HAND, 0.013 * HAND, b, q), (h(-s * 0.024, -0.050, -0.062), 0.011 * HAND, 0.010 * HAND, b, q)],
           'corpo', 'hand', cap1=h(-s * 0.03, -0.056, -0.078))

def leg(k, s, S):
    hp, kn, an = V(*P['thigh' + S]), V(*P['shin' + S]), V(*P['foot' + S])
    t, sh = 'thigh' + S, 'shin' + S
    kw = {'n': 6, 'phase': math.radians(30)}
    rings = [(hp + V(0, 0, 0.06), 0.078, 0.078, t), (hp, 0.092, 0.088, t), (lerp(hp, kn, 0.45), 0.082, 0.080, t),
             (kn + V(0, 0, 0.035), 0.068, 0.066, t), (kn - V(0, 0, 0.020), 0.065, 0.064, sh),
             (lerp(kn, an, 0.33) + V(0, 0.008, 0), 0.070, 0.072, sh), (an + V(0, 0, 0.075), 0.050, 0.049, sh), (an, 0.048, 0.048, sh)]
    k.loft([(c, rx * 1.2, ry * 1.2, b, kw) for c, rx, ry, b in rings], 'corpo', 'leg' + S, cap1='flat')   # thicker legs (run read)

def foot(k, s, S):
    x = P['foot' + S][0]; b = 'foot' + S
    kw = {'n': 6, 'phase': 0.0}
    rings = [((x, 0.062, 0.052), 0.044, 0.050), ((x, -0.025, 0.050), 0.052, 0.050), ((x, -0.115, 0.036), 0.056, 0.036), ((x, -0.170, 0.027), 0.045, 0.027)]
    k.loft([(V(*c), rx, ry, b, kw) for c, rx, ry in rings], 'corpo', 'foot', cap0='flat', cap1=V(x, -0.205, 0.022))

def skirt(k):
    N = len(SKIRT); faces = []
    zt, zb, ztip, rt, rb = 0.855, 0.505, 0.465, 0.172, 0.325
    for p in range(N):
        ca = math.pi / 2 + p * 2 * math.pi / N; hw = math.pi / N * 1.2
        kk = 1.0 if p % 2 == 0 else 1.035
        def at(a, r, z): return (math.cos(a) * r * kk, -math.sin(a) * r * kk, z)
        t0 = k.v(at(ca - hw, rt, zt), 'hips'); t1 = k.v(at(ca + hw, rt, zt), 'hips')
        b0 = k.v(at(ca - hw * 0.92, rb, zb), 'hips'); b1 = k.v(at(ca + hw * 0.92, rb, zb), 'hips')
        tp = k.v(at(ca, rb * 1.01, ztip), 'hips')
        out = V(math.cos(ca), -math.sin(ca), 0.25)
        part = 'skirt_%02d_%s' % (p, SKIRT[p])
        T = V(-math.sin(ca), -math.cos(ca), 0)
        def uv(q): return [(k.V[x].dot(T), k.V[x].z) for x in q]
        faces.append(k.fo((t0, t1, b1, b0), 'corpo', part, out, uv=uv((t0, t1, b1, b0))))
        faces.append(k.fo((b0, b1, tp), 'corpo', part, out, uv=uv((b0, b1, tp))))
    k.double(faces, 0.003)

# ------------------------------------------------------------------ hat (rigid, child of bone 'hat')
HW = 1.15                        # hat widening (lead: +15%)
BRIM_R, BRIM_Z = 0.46, 1.565
Z0 = 1.588                       # facade base (top of the brim)
_CEN = [(-0.17, 0.0), (0.17, 0.0), (0.17, 0.44), (0.022, 0.6315), (0.022, 0.72), (0.062, 0.72), (0.062, 0.76), (0.022, 0.76),
        (0.022, 0.82), (-0.022, 0.82), (-0.022, 0.76), (-0.062, 0.76), (-0.062, 0.72), (-0.022, 0.72), (-0.022, 0.6315), (-0.17, 0.44)]
CEN = [(-0.17 * HW, 0.0), (0.17 * HW, 0.0), (0.17 * HW, 0.44), (0.0, 0.66), (-0.17 * HW, 0.44)]
CROSS = [(-0.029, 0.60), (0.029, 0.60), (0.029, 0.72), (0.08, 0.72), (0.08, 0.76), (0.029, 0.76), (0.029, 0.82), (-0.029, 0.82),
         (-0.029, 0.76), (-0.08, 0.76), (-0.08, 0.72), (-0.029, 0.72)]
CROSS_Y = (-0.03, 0.03)
CEN_Y = (-0.17, 0.17)                 # real box depth: ~55% of the hat width
TW = 0.086; TCX = 0.27
def tower(cx): return [(cx - TW, 0.0), (cx + TW, 0.0), (cx + TW, 0.45), (cx, 0.62), (cx - TW, 0.45)]
TOW_Y = (-0.20, 0.19)
FX0, FXW, FHH = -0.36, 0.72, 0.84
# facade texture 128x128: left half = fronts/backs (planar x,h), right half = tower side panels (planar y,h)
def fac_uv(x, h, back=False): return ((((-x if back else x) - FX0) / FXW) * 0.5, h / FHH)
def side_uv(y, h): return (0.5 + (y - TOW_Y[0]) / (TOW_Y[1] - TOW_Y[0]) * 0.5, h / FHH)

def prism(k, out, ys, part, side_tex, b='hat'):
    m = len(out); y0, y1 = ys
    fr = [k.v((x, y0, Z0 + h), b) for x, h in out]; bk = [k.v((x, y1, Z0 + h), b) for x, h in out]
    k.fo(tuple(fr), 'fachada', part, V(0, -1, 0), uv=[fac_uv(x, h) for x, h in out], smooth=False)
    k.fo(tuple(bk), 'fachada', part + '_b', V(0, 1, 0), uv=[fac_uv(x, h, True) for x, h in out], smooth=False)
    area = sum(out[i][0] * out[(i + 1) % m][1] - out[(i + 1) % m][0] * out[i][1] for i in range(m)) / 2
    cx = sum(x for x, h in out) / m
    for i in range(m):
        j = (i + 1) % m; (x0, h0), (x1, h1) = out[i], out[j]
        ex, eh = x1 - x0, h1 - h0
        nrm = V(eh, 0, -ex) if area > 0 else V(-eh, 0, ex)
        q = (fr[i], fr[j], bk[j], bk[i])
        if side_tex and abs(ex) < 1e-6:   # vertical tower side: decorated like the front (tower reads as a box all round)
            uv = [side_uv(y0, h0), side_uv(y0, h1), side_uv(y1, h1), side_uv(y1, h0)]
            k.fo(q, 'fachada', part + '_s', nrm, uv=uv, smooth=False)
        else:
            L = math.hypot(ex, eh)
            k.fo(q, 'ouro', 'wall', nrm, uv=[(0, 0), (L, 0), (L, y1 - y0), (0, y1 - y0)], smooth=False)

def hat_kit():
    k = Kit(); b = 'hat'
    n = 10; ph = math.radians(18)
    def ang(i): return ph + 2 * math.pi * i / n
    def rg(r, z): return [k.v((math.cos(ang(i)) * r, math.sin(ang(i)) * r, z), b) for i in range(n)]
    ot, ob, it, ib = rg(BRIM_R, Z0 + 0.002), rg(BRIM_R, BRIM_Z), rg(0.175, Z0 + 0.008), rg(0.16, BRIM_Z - 0.004)
    per = 2 * math.pi * 0.29
    for i in range(n):
        j = (i + 1) % n; am = ang(i + 0.5)
        u0, u1 = i / n * per, (i + 1) / n * per
        k.fo((it[i], ot[i], ot[j], it[j]), 'ouro', 'brim_top', V(0, 0, 1), uv=[(u0, 0.175), (u0, BRIM_R), (u1, BRIM_R), (u1, 0.175)], smooth=False)
        k.fo((ot[i], ob[i], ob[j], ot[j]), 'ouro', 'brim_rim', V(math.cos(am), math.sin(am), 0), uv=[(u0 * 1.4, 0.025), (u0 * 1.4, 0.0), (u1 * 1.4, 0.0), (u1 * 1.4, 0.025)], smooth=False)
        k.fo((ob[i], ib[i], ib[j], ob[j]), 'ouro', 'brim_bot', V(0, 0, -1), uv=[(u0, BRIM_R), (u0, 0.16), (u1, 0.16), (u1, BRIM_R)], smooth=False)
    k.fo(tuple(it), 'ouro', 'brim_top', V(0, 0, 1), smooth=False)
    # gold fringe hanging from the brim edge (zigzag, both sides)
    ff = []
    for i in range(n):
        j = (i + 1) % n; am = ang(i + 0.5)
        a0, a1 = k.V[ob[i]], k.V[ob[j]]
        m = (a0 + a1) / 2 + V(math.cos(am), math.sin(am), 0) * 0.004
        p0 = k.v(a0 + V(math.cos(ang(i)), math.sin(ang(i)), 0) * 0.004, b); p1 = k.v(a1 + V(math.cos(ang(j)), math.sin(ang(j)), 0) * 0.004, b)
        tip = k.v(m + V(0, 0, -0.055), b)
        ff.append(k.fo((p0, p1, tip), 'ouro', 'fringe', V(math.cos(am), math.sin(am), 0), uv=[(0, 0.05), (0.13, 0.05), (0.065, 0)], smooth=False))
    k.double(ff, 0.002)
    prism(k, CEN, CEN_Y, 'fac_c', False)
    prism(k, CROSS, CROSS_Y, 'fac_x', False)
    for s in (-1, 1): prism(k, tower(s * TCX), TOW_Y, 'fac_t', True)
    for s in (-1, 1):   # pinnacle beads
        c = V(s * TCX, (TOW_Y[0] + TOW_Y[1]) / 2, Z0 + 0.645); r = 0.026
        pts = [k.v(c + d * r, b) for d in (V(1, 0, 0), V(-1, 0, 0), V(0, 1, 0), V(0, -1, 0), V(0, 0, 1.3), V(0, 0, -1))]
        for a1, a2 in ((0, 3), (3, 1), (1, 2), (2, 0)):
            for pole in (4, 5):
                q = (pts[a1], pts[a2], pts[pole]); k.fo(q, 'corpo', 'bead_enc', k.centroid(q) - c, smooth=False)
    return k

MIRRORS = ((0.0, CEN_Y[0], 0.27, 0.062), (-TCX, TOW_Y[0], 0.25, 0.046), (TCX, TOW_Y[0], 0.25, 0.046))
def hat_mirrors():
    k = Kit(); b = 'hat'
    for (cx, y, h, r) in MIRRORS:
        c = V(cx, y - 0.006, Z0 + h)
        q = [k.v(c + d, b) for d in (V(0, 0, -r), V(r * 0.8, 0, 0), V(0, 0, r), V(-r * 0.8, 0, 0))]
        k.fo(tuple(q), 'espelho', 'mirror', V(0, -1, 0), smooth=False)
    for sg in (-1, 1):   # one breath-mirror on each tower's outer side, one on each tower back
        c = V(sg * (TCX + TW + 0.006), (TOW_Y[0] + TOW_Y[1]) / 2, Z0 + 0.25); r = 0.05
        q = [k.v(c + d, b) for d in (V(0, 0, -r), V(0, r * 0.8, 0), V(0, 0, r), V(0, -r * 0.8, 0))]
        k.fo(tuple(q), 'espelho', 'mirror', V(sg, 0, 0), smooth=False)
        c = V(sg * TCX, TOW_Y[1] + 0.006, Z0 + 0.25); r = 0.042
        q = [k.v(c + d, b) for d in (V(0, 0, -r), V(r * 0.8, 0, 0), V(0, 0, r), V(-r * 0.8, 0, 0))]
        k.fo(tuple(q), 'espelho', 'mirror', V(0, 1, 0), smooth=False)
    return k

RIB_R, RIB_Z = BRIM_R - 0.015, BRIM_Z
def ribbon_anchors():
    """14 anchors from -40 deg (front right) through the back to 220 deg (front left): 100 deg window on the face"""
    return [('ribbon_%02d' % i, V(math.cos(math.radians(-40 + i * 260 / 13)) * RIB_R, math.sin(math.radians(-40 + i * 260 / 13)) * RIB_R, RIB_Z), 'hat')
            for i in range(14)]
def ribbon_len(pos):  # to the chest in front, to the waist at the back (REV_ARTE / ref)
    back = max(0.0, math.sin(math.atan2(pos.y, pos.x)))
    return 0.50 + 0.25 * back

# ------------------------------------------------------------------ sword (rigid, child of bone 'item')
D = V(0, -0.891, -0.454).normalized()
def sword_kit():
    k = Kit(); b = 'item'; p = V(*P['itemPivot'])
    ax, ay = frame(D, V(1, 0, 0))
    def ring4(c, w, t): return [k.v(c + ax * t * math.cos(a) + ay * w * math.sin(a), b) for a in (0, math.pi / 2, math.pi, 3 * math.pi / 2)]
    r0 = ring4(p + D * 0.085, 0.026, 0.009); r1 = ring4(p + D * 0.66, 0.020, 0.007)
    k.bridge(r0, r1, 'corpo', 'blade', smooth=False, v0=0.0, v1=0.58, per=0.1)
    k.cap(r1, 'corpo', 'blade', apex=p + D * 0.75, smooth=False)
    k.cap(r0, 'corpo', 'blade', flip=True, smooth=False)
    gk = {'n': 6, 'up': V(1, 0, 0)}
    k.loft([(p - D * 0.075, 0.019, 0.019, b, gk), (p + D * 0.066, 0.017, 0.017, b, gk)], 'corpo', 'grip', smooth=False)
    pc = p - D * 0.097; r = 0.027
    pts = [k.v(pc + d * r, b) for d in (ay, -ay, ax, -ax, D, -D * 1.2)]
    for a1, a2 in ((0, 2), (2, 1), (1, 3), (3, 0)):
        for pole in (4, 5):
            q = (pts[a1], pts[a2], pts[pole]); k.fo(q, 'ouro', 'sword_gold', k.centroid(q) - pc, smooth=False)
    g = p + D * 0.078
    k.box(g, (0.19, 0.03, 0.028), b, 'ouro', 'sword_gold', rot=Matrix((ay, ax, D)).transposed())
    return k

def sword_mirror():
    k = Kit(); b = 'item'; p = V(*P['itemPivot']); g = p + D * 0.078
    ax, ay = frame(D, V(1, 0, 0))
    c = g + ax * (-0.0165); r = 0.022
    q = [k.v(c + d, b) for d in (ay * r, D * r, -ay * r, -D * r)]
    k.fo(tuple(q), 'espelho', 'mirror', -ax, smooth=False)
    return k

def sword_anchors():
    pc = V(*P['itemPivot']) - D * 0.115
    return [('ribbon_%02d' % (14 + i), pc + V((i - 1) * 0.03, 0, 0), 'item') for i in range(3)]

# ------------------------------------------------------------------ painting
def hm(x, y):
    v = math.sin(x * 12.9898 + y * 78.233) * 43758.5453
    return v - math.floor(v)

SASH_C = V(0.0, 0, 0.95); SASH_N = V(0.638, 0, 0.771).normalized()

def paint_body(part, p, n, ao, x, y):
    if part.startswith('skirt_'):
        bits = part.split('_'); col = bits[2]; idx = int(bits[1]); inner = part.endswith('_in')
        ca = math.pi / 2 + idx * 2 * math.pi / len(SKIRT)
        a = math.atan2(-p.y, p.x); da = (a - ca + math.pi) % (2 * math.pi) - math.pi
        edge = abs(da) / (math.pi / len(SKIRT) * 1.2)
        if p.z < 0.525: return ('ramp', 'ouro', -0.9 if (x % 2 == 0) else 0.0)   # gold fringe at the hem
        if p.z < 0.54: return ('ramp', 'ouro', -0.4)
        off = -0.8 if inner else 0.0
        if edge > 0.82: off -= 0.7
        return ('ramp', col, off)
    if part == 'torso':
        z = p.z
        if z > Z_COLLAR: return ('ramp', 'ouro', -0.6 if z < Z_COLLAR + 0.008 else 0.0)
        if Z_BELT[0] < z < Z_BELT[1]:
            if n.y < -0.6 and abs(p.x) < 0.028: return ('flat', 'cal') if Z_BELT[0] + 0.015 < z < Z_BELT[1] - 0.012 else ('ramp', 'ouro', -0.8)
            return ('ramp', 'ouro', -0.7 if (z < Z_BELT[0] + 0.008 or z > Z_BELT[1] - 0.008) else 0.0)
        d = (p - SASH_C).dot(SASH_N)
        if abs(d) < 0.036:
            if abs(d) > 0.027: return ('ramp', 'ouro', -0.9)
            along = (p - SASH_C).dot(V(-SASH_N.z, 0, SASH_N.x))
            if n.y < -0.3 and abs(d) < 0.02 and any(abs(along - a0) < 0.022 for a0 in (-0.12, 0.0, 0.12)):
                return ('flat', 'espelho') if (x // 2 + y // 2) % 1 == 0 else ('ramp', 'ouro', 0.0)
            if abs(d) < 0.009 and (int(math.floor(along / 0.036)) % 2 == 0): return ('flat', 'cal')
            return ('ramp', 'ouro', 0.0)
        off = 0.0
        if n.y < -0.4 and 0.90 < z < 0.93: off -= 0.6
        if n.y < -0.4 and abs(p.x) < 0.012 and z > Z_BELT[1]: off -= 0.5
        return ('ramp', 'enc', off)
    if part == 'neck': return ('ramp', 'pele', -0.4 if p.z < 1.10 else 0.0)
    if part == 'ear': return ('ramp', 'pele', 0.0)
    if part == 'head':
        if p.z > hz(1.505) or (p.y > 0.035 * HSC and p.z > hz(1.36)) or (abs(p.x) > 0.095 * HSC and p.z > hz(1.47)): return ('ramp', 'cabelo', 0.3)
        return ('ramp', 'pele', 0.0)
    if part.startswith('arm'):
        S = part[3]; wr = V(*P['hand' + S]); sh = V(*P['uArm' + S]); el = V(*P['fArm' + S])
        if p.z < wr.z + 0.052: return ('ramp', 'ouro', -0.8 if p.z < wr.z + 0.012 or p.z > wr.z + 0.046 else 0.0)
        if sh.z - 0.07 < p.z < sh.z - 0.045: return ('ramp', 'ouro', -0.5)
        if p.z > sh.z - 0.045: return ('ramp', 'enc', 0.2)
        off = 0.0
        inner = (n.x * (1 if S == 'L' else -1)) > 0.3
        if abs(p.z - el.z) < 0.06 and (math.sin(p.z * 160 + p.y * 40) > 0.55): off -= 0.8 if inner else 0.45
        return ('ramp', 'enc', off)
    if part == 'hand':
        wz = P['handL'][2]
        if p.z < wz - 0.11 and abs(n.y) < 0.75:
            g = abs(((p.y + 0.005) / 0.030) % 1.0 - 0.5)
            if g < 0.09: return ('ramp', 'pele', -1.0)
        return ('ramp', 'pele', 0.0)
    if part.startswith('leg'):
        z = p.z; kz = P['shinL'][2]
        if kz + 0.015 < z < kz + 0.052:
            if z < kz + 0.021 or z > kz + 0.046: return ('ramp', 'ouro', -0.3)
            return ('ramp', 'enc', 0.0)
        off = 0.0
        if z < 0.17 and math.sin(z * 210 + p.x * 30) > 0.7: off -= 0.6
        return ('ramp', 'cal', off)
    if part == 'foot':
        if p.z < 0.024: return ('ramp', 'sola', 0.0)
        if 0.058 < p.z < 0.068 and p.y < 0.03: return ('ramp', 'marrom', 0.3)
        return ('ramp', 'breu', 0.2)
    if part.startswith('brim'):
        if part == 'brim_rim':
            a = math.atan2(p.y, p.x); kk = int(math.floor((a + math.pi) / (2 * math.pi) * 56))
            if (x + y) % 2 == 0: return ('flat', ['enc', 'cal', 'verde', 'cal', 'azul', 'cal'][kk % 6])
            return ('ramp', 'ouro', -0.3)
        r = math.hypot(p.x, p.y)
        if part == 'brim_top' and BRIM_R - 0.045 < r < BRIM_R - 0.02 and (x % 3 == 0): return ('flat', 'cal')
        if part == 'brim_bot': return ('ramp', 'ouro', -0.9)
        return ('ramp', 'ouro', 0.0)
    if part.startswith('fringe'): return ('ramp', 'ouro', -0.8 if x % 2 else 0.3)
    if part == 'wall':   # roof slopes and box walls: gold with rows of beads (they carry the hat seen from behind)
        if (y % 4 == 0) and (x % 2 == 0): return ('flat', ['cal', 'enc', 'cal', 'verde', 'cal', 'azul'][(x // 2 + y // 4) % 6])
        return ('ramp', 'ouro', 0.1)
    if part.startswith('bead_'): return ('ramp', part[5:], 0.3)
    if part == 'blade':
        tip = V(*P['itemPivot']) + D * 0.75
        if (p - tip).length < 0.035: return ('flat', 'cal')
        return ('ramp', 'aco', 0.25)
    if part == 'grip': return ('ramp', 'marrom', -0.6 if (y % 2) else 0.2)
    if part == 'sword_gold': return ('ramp', 'ouro', 0.0)
    return ('ramp', 'enc', 0.0)

# face atlas: 4 cells of 32x32 (0 neutral, 1 smile, 2 "O", 3 closed); x right, y up from the chin
def face_px(z): return (z - FZ0) / FH * 32
EYE_X = (8, 20)                               # left column of each 4 px eye
EYE_Y = int(round(face_px(hz(1.442)))) - 3    # bottom row of the 5 px eye (4 sclera + 1 lid)
MOUTH_Y = int(round(face_px(hz(1.368))))
def face_features(e, x, y):
    for k2, ex in enumerate(EYE_X):
        ey = EYE_Y; inward = 1 if k2 == 0 else 0
        if e == 3:   # closed: lash line curved down
            if y == ey + 1 and ex <= x <= ex + 3: return 'breu'
            if y == ey + 2 and (x == ex - 1 or x == ex + 4): return 'breu'
        else:
            if ex <= x <= ex + 3 and ey <= y <= ey + 4:
                if y == ey + 4: return 'breu'                               # upper lid
                px0 = ex + 1 + inward - (1 if e == 2 else 0) * 0             # pupil 2x3 looking slightly inward
                if px0 <= x <= px0 + 1 and ey <= y <= ey + 2 + (1 if e == 2 else 0):
                    return 'cal' if (x == px0 + (0 if k2 == 0 else 1) and y == ey + 2) else 'breu'
                return 'cal'
        by = ey + 6 + (1 if e == 2 else 0)                                 # brow, 1-2 px
        if y == by and ex - 1 <= x <= ex + 4: return 'breu'
        if e == 0 and y == by - 1 and x == (ex + 4 if k2 == 0 else ex - 1): return 'breu'   # determined inner corner
    my = MOUTH_Y
    if e == 0:
        if y == my and 14 <= x <= 17: return 'encS'
        if y == my - 1 and 15 <= x <= 16: return 'peleS'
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

def paint_face_base(part, p, n, ao, x, y):
    if p.z > hz(1.505) or (abs(p.x) > 0.098 * HSC and p.z > hz(1.47)): return ('ramp', 'cabelo', 0.3)
    return ('ramp', 'pele', -0.25)   # no highlight speckle on the cheeks: the face reads flat and clean

def poly_dist(out, px_, ph_):
    best = 9.0; m = len(out)
    for i in range(m):
        (x0, h0), (x1, h1) = out[i], out[(i + 1) % m]
        ex, eh = x1 - x0, h1 - h0; L2 = ex * ex + eh * eh
        t = max(0.0, min(1.0, ((px_ - x0) * ex + (ph_ - h0) * eh) / L2)) if L2 > 0 else 0
        best = min(best, math.hypot(px_ - (x0 + ex * t), ph_ - (h0 + eh * t)))
    return best

def diamond(fx, h, cx, ch, r): return abs(fx - cx) + abs(h - ch) * 0.8 < r

def mirror_grid(x, y):   # 2x2 px mirrors on the even texel grid (ARTE shimmer contract: pure #FFFFFF = mirror)
    if (x % 4 < 2) and (y % 4 < 2): return ('flat', 'espelho')
    return ('ramp', 'ouro', -0.6)

def paint_side(p, x, y):
    """tower side panel (y, h): contour, bead border, lozenge window, mirror-grid band, niche; geometry mirror at h 0.25"""
    h = p.z - Z0; y0, y1 = TOW_Y; yc = (y0 + y1) / 2
    d = min(p.y - y0, y1 - p.y, h, 0.45 - h)
    if d < 0.011: return ('ramp', 'ouro', -1.0)
    if d < 0.026: return ('flat', 'cal') if (0.015 < d < 0.022 and (x + y) % 3 == 0) else ('ramp', 'ouro', 0.8)
    for wy in (yc - 0.10, yc + 0.10):
        if diamond(p.y, h, wy, 0.37, 0.042):
            if not diamond(p.y, h, wy, 0.37, 0.031): return ('flat', 'ouroS')
            return ('flat', 'verde' if p.y > wy else 'rosa')
    if abs(h - 0.185) < 0.006 or abs(h - 0.315) < 0.006: return ('ramp', 'ouro', -0.9)
    if 0.195 < h < 0.305 and abs(p.y - yc) > 0.065: return mirror_grid(x, y)
    if abs(p.y - yc) < 0.03 and 0.04 < h < 0.16:
        if h > 0.145 and abs(p.y - yc) > 0.018: return ('ramp', 'ouro', 0.0)
        return ('flat', 'anilT') if abs(p.y - yc) > 0.011 or h < 0.06 or h > 0.13 else ('flat', 'azul' if h < 0.11 else 'pele')
    return ('ramp', 'ouro', 0.0)

def paint_facade(part, p, n, ao, x, y):
    if part.endswith('_s'): return paint_side(p, x, y)
    if part.startswith('fac_x'): return ('ramp', 'ouro', 0.6 if (x + y) % 4 else -0.6)
    side = False
    fx = -p.x if part.endswith('_b') else p.x
    h = p.z - Z0
    tower_part = part.startswith('fac_t')
    out = tower(TCX if fx > 0 else -TCX) if tower_part else CEN
    d = poly_dist(out, fx, h)
    if d < 0.011: return ('ramp', 'ouro', -1.0)
    if d < 0.026:
        return ('flat', 'cal') if (0.015 < d < 0.022 and (x + y) % 3 == 0) else ('ramp', 'ouro', 0.8)
    if tower_part:
        tx = abs(fx) - TCX
        if diamond(tx, h, 0, 0.38, 0.046):                                   # stained-glass lozenge
            if not diamond(tx, h, 0, 0.38, 0.034): return ('flat', 'ouroS')
            q = (1 if tx > 0 else 0) + (2 if h > 0.38 else 0)
            return ('flat', ['rosa', 'verde', 'azul', 'rosaChita'][q])
        if abs(tx) < 0.032 and 0.04 < h < 0.17:                               # niche with a saint
            if h > 0.15 and abs(tx) > 0.020: return ('ramp', 'ouro', 0.0)
            if abs(tx) < 0.012 and 0.06 < h < 0.14: return ('flat', 'pele' if h > 0.12 else ('azul' if fx < 0 else 'enc'))
            return ('flat', 'anilT')
        if abs(h - 0.185) < 0.006 or abs(h - 0.315) < 0.006: return ('ramp', 'ouro', -0.9)
        if 0.195 < h < 0.305 and abs(tx) > 0.035: return mirror_grid(x, y)
        return ('ramp', 'ouro', 0.0)
    ax = abs(fx)
    if h > 0.64 and ax < 0.085: return ('ramp', 'ouro', 0.9)                  # cross
    if h > 0.45:                                                              # gable: rose window
        rw = math.hypot(fx, h - 0.53)
        if rw < 0.05:
            if rw > 0.038: return ('flat', 'ouroS')
            a6 = int((math.atan2(h - 0.53, fx) + math.pi) / (2 * math.pi) * 6)
            return ('flat', ['enc', 'azul', 'verde', 'rosa', 'azulC', 'ouroL'][a6 % 6])
        return ('ramp', 'ouro', 0.0)
    if ax < 0.048 and 0.03 < h < 0.18:                                        # central niche + saint
        if h > 0.16 and ax > 0.032: return ('ramp', 'ouro', 0.0)
        if ax < 0.017 and 0.055 < h < 0.145: return ('flat', 'pele' if h > 0.122 else 'cal')
        return ('flat', 'anilT')
    if abs(h - 0.195) < 0.006 or abs(h - 0.425) < 0.006: return ('ramp', 'ouro', -0.9)
    if 0.35 < h < 0.415 and ax < 0.16: return mirror_grid(x, y)               # 3 rows of mirrors over the big one
    if 0.205 < h < 0.34 and 0.085 < ax < 0.165: return mirror_grid(x, y)       # columns flanking the big mirror
    return ('ramp', 'ouro', 0.0)

def ribbon_spec(name, pos, bone):
    i = int(name.split('_')[1])
    if bone == 'hat': L, W, c = ribbon_len(pos), 0.11, lp.FITAS[i % 6]
    else: L, W, c = 0.36, 0.07, ['enc', 'verde', 'rosa'][i - 14]
    return {'len': round(L, 3), 'width': W, 'colors': [lp.PAL[c].lower()] * 3 + [lp.PAL[c].lower()], 'stiff': 0, 'dir': [0, -1, 0]}

def ribbon_colors(i):
    c = lp.FITAS[i % len(lp.FITAS)]
    return [c, c, c, c]
