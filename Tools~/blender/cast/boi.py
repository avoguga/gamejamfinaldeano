# LEVANTA, BOI! - the Boi (MODELADOR). Built by build_cast.py:  blender --background --factory-startup --python build_cast.py -- boi
# Rigid PSX parts under the SAME node tree DancePlayer.PoseBoi drives (rig, body, neck, neck2, head, jaw, eyeL/R > lidL/R, earL/R,
# hornL/R, star, skirtG, dancer_th/sh/ft L/R, ribbon_00..23, tailRibbon..tailRibbon.012). Every node is an Empty (pure translation,
# except the ribbon anchors that face outward and tailRibbon.012 whose rest keeps z = 0.5 rad, as PoseBoi expects).
# Blender coords: Z up, Boi front = +X, Boi LEFT = +Y (glTF -Z, same as the old boi.glb).
# Design (PERSONAGENS_REF 5.3): low long velvet barrel (anil/breu) covered in mirror rosettes, zebu hump, striped back band,
# velvet hem with a gold galloon + a verlet fringe of coloured cloth (ribbon_NN), chita skirt over the brincante, white trousers and
# dark shoes always visible, small trapezoid head with a shiny dark-brown coat, big eyes with lids, jaw, mirror star, fringed scarf,
# ivory lyre horns with bows and ribbons (tailRibbon..003), scarf tassels (tailRibbon.004..011), tail = tailRibbon.012.
import bpy, math
from mathutils import Vector, Matrix
import lp
from lp import Kit

V = Vector
# ------------------------------------------------------------------ node tree (world positions, Blender coords)
NODES = [  # name, parent, world position
    ('boi', None, (0, 0, 0)), ('rig', 'boi', (0, 0, 0)), ('body', 'rig', (0, 0, 1.12)),
    ('neck', 'body', (0.78, 0, 1.40)), ('neck2', 'neck', (1.00, 0, 1.58)), ('head', 'neck2', (1.22, 0, 1.74)),
    ('jaw', 'head', (1.38, 0, 1.655)),
    ('eyeL', 'head', (1.405, 0.178, 1.87)), ('eyeR', 'head', (1.405, -0.178, 1.87)),
    ('earL', 'head', (1.25, 0.15, 1.90)), ('earR', 'head', (1.25, -0.15, 1.90)),
    ('hornL', 'head', (1.27, 0.11, 1.95)), ('hornR', 'head', (1.27, -0.11, 1.95)),
    ('seat', 'body', (-0.06, 0, 1.515)),          # garupa: Tonho sits here (top of the barrel, behind the hump); read by FinaleSystem
    ('skirtG', 'rig', (0, 0, 0.90)),
    ('dancer_thL', 'rig', (0.05, 0.20, 0.62)), ('dancer_shL', 'dancer_thL', (0.05, 0.20, 0.32)), ('dancer_ftL', 'dancer_shL', (0.05, 0.20, 0.06)),
    ('dancer_thR', 'rig', (0.05, -0.20, 0.62)), ('dancer_shR', 'dancer_thR', (0.05, -0.20, 0.32)), ('dancer_ftR', 'dancer_shR', (0.05, -0.20, 0.06)),
]
EYE_R = 0.082
HEAD_SCALE = 1.22                 # lead: the antagonist must read from the roda's top shots (node scale, like the old 1.7)
def eye_c(s): return V((1.405, 0.178 * s, 1.87))
EYE_D = lambda s: V((0.50, 0.84 * s, 0.22)).normalized()     # eyes look forward-sideways (prey animal, reads from the side)
LID_TOP = lambda s: eye_c(s) + V((0, 0, EYE_R * 1.16))      # lid pivot: scaling its Y (glTF) folds the lid up to this line

# ------------------------------------------------------------------ body barrel (rings along +X: (x, zc, half height, half width))
BARREL = [(-0.98, 1.17, 0.20, 0.26), (-0.86, 1.17, 0.29, 0.42), (-0.60, 1.17, 0.33, 0.52), (-0.20, 1.17, 0.34, 0.56),
          (0.20, 1.18, 0.35, 0.56), (0.46, 1.22, 0.40, 0.54), (0.70, 1.21, 0.35, 0.47), (0.88, 1.19, 0.26, 0.34)]
BN = 14
def barrel_point(x, a):
    """surface point at length x and ring angle a (0 = bottom, pi/2 = right side -Y, pi = top), with its outward normal"""
    for (x0, z0, h0, w0), (x1, z1, h1, w1) in zip(BARREL, BARREL[1:]):
        if x0 <= x <= x1:
            t = (x - x0) / (x1 - x0); zc, h, w = z0 + (z1 - z0) * t, h0 + (h1 - h0) * t, w0 + (w1 - w0) * t
            p = V((x, -math.sin(a) * w, zc - math.cos(a) * h))
            n = V((0, -math.sin(a) / w, -math.cos(a) / h)).normalized()
            return p, n
    raise ValueError(x)

def body_kit():
    k = Kit()
    rings = [((x, 0, zc), h, w, 'body', {'n': BN}) for x, zc, h, w in BARREL]
    k.loft(rings, 'veludo', 'barrel', cap0=V((-1.04, 0, 1.17)), cap1=V((0.95, 0, 1.19)))
    # velvet hem (the cover hangs past the barrel): horizontal ellipse band, doubled
    n = 20; zt, zb = 1.075, 0.965
    top = [V((0.93 * math.cos(2 * math.pi * i / n), 0.545 * math.sin(2 * math.pi * i / n), zt)) for i in range(n)]
    bot = [V((0.99 * math.cos(2 * math.pi * i / n), 0.605 * math.sin(2 * math.pi * i / n), zb)) for i in range(n)]
    per = sum((top[i] - top[(i + 1) % n]).length for i in range(n)); faces = []
    for i in range(n):
        j = (i + 1) % n; q = [k.v(top[i], 'body'), k.v(top[j], 'body'), k.v(bot[j], 'body'), k.v(bot[i], 'body')]
        out = (top[i] + top[j]) * 0.5; out.z = 0
        ua, ub = per * i / n, per * (i + 1) / n
        faces.append(k.fo(q, 'veludo', 'manta', out, uv=[(ua, 0.12), (ub, 0.12), (ub, 0.0), (ua, 0.0)]))
    k.double(faces)
    return k

ROSETTES = []   # (centre, normal) of the relief discs; painted rosettes are in ROSE_PAINT
def rosette_kit():
    k = Kit(); ROSETTES.clear()
    spots = [(x, a) for x in (-0.62, -0.18, 0.26) for a in (math.radians(118), math.radians(242))] + \
            [(0.60, math.radians(128)), (0.60, math.radians(232)), (0.46, math.pi)]
    for x, a in spots:
        p, nrm = barrel_point(x, a); c = p + nrm * 0.014; ROSETTES.append((c, nrm))
        t = V((1, 0, 0)); b1 = nrm.cross(t).normalized(); b2 = nrm.cross(b1)
        r = 0.095; ring = [k.v(c + (b1 * math.cos(2 * math.pi * i / 6) + b2 * math.sin(2 * math.pi * i / 6)) * r, 'body') for i in range(6)]
        rim = [k.v(p - nrm * 0.01 + (b1 * math.cos(2 * math.pi * i / 6) + b2 * math.sin(2 * math.pi * i / 6)) * r * 1.08, 'body') for i in range(6)]
        ctr = k.v(c + nrm * 0.006, 'body')
        for i in range(6):
            j = (i + 1) % 6
            k.fo((ring[i], ring[j], ctr), 'veludo', 'roseta', nrm, smooth=False)
            k.fo((rim[i], rim[j], ring[j], ring[i]), 'veludo', 'rosetaL', nrm, smooth=False)
    return k

def neck_kits():
    a = Kit(); a.loft([((0.62, 0, 1.28), 0.25, 0.27, 'neck', {'n': 10, 'up': (0, 0, 1)}), ((0.86, 0, 1.47), 0.205, 0.215, 'neck', {'n': 10, 'up': (0, 0, 1)})],
                      'veludo', 'neck')
    b = Kit(); b.loft([((0.95, 0, 1.54), 0.195, 0.20, 'neck2', {'n': 10, 'up': (0, 0, 1)}), ((1.18, 0, 1.72), 0.16, 0.165, 'neck2', {'n': 10, 'up': (0, 0, 1)})],
                      'veludo', 'neck2')
    # fringed scarf (lenco) at the head joint: band + gold zigzag fringe, both doubled
    c = V((1.07, 0, 1.635)); d = V((0.22, 0, 0.16)).normalized(); ax, ay = lp.frame(d, (0, 0, 1))
    n = 10; faces = []
    def rp(rr, off, i): a_ = 2 * math.pi * i / n; return c + d * off + ax * math.cos(a_) * rr * 1.0 + ay * math.sin(a_) * rr * 1.05
    per = 2 * math.pi * 0.21
    for i in range(n):
        j = (i + 1) % n
        q = [b.v(rp(0.205, 0.035, i), 'neck2'), b.v(rp(0.205, 0.035, j), 'neck2'), b.v(rp(0.225, -0.035, j), 'neck2'), b.v(rp(0.225, -0.035, i), 'neck2')]
        out = rp(1, 0, i) + rp(1, 0, j) - c * 2
        faces.append(b.fo(q, 'veludo', 'lenco', out, uv=[(per * i / n, 0.07), (per * (i + 1) / n, 0.07), (per * (i + 1) / n, 0), (per * i / n, 0)]))
        m = rp(0.235, -0.035, i + 0.5) + V((0, 0, -0.075)) - d * 0.02
        faces.append(b.fo((b.v(rp(0.225, -0.035, i), 'neck2'), b.v(rp(0.225, -0.035, j), 'neck2'), b.v(m, 'neck2')), 'veludo', 'lencoF', out, smooth=False))
    b.double(faces)
    return a, b

# ------------------------------------------------------------------ head
def head_kit():
    k = Kit(); up = (0, 0, 1)
    kw = {'n': 12, 'up': up}
    k.loft([((1.17, 0, 1.80), 0.14, 0.15, 'head', kw), ((1.29, 0, 1.83), 0.175, 0.195, 'head', kw),
            ((1.40, 0, 1.80), 0.16, 0.18, 'head', kw), ((1.49, 0, 1.735), 0.135, 0.15, 'head', kw),
            ((1.56, 0, 1.675), 0.115, 0.14, 'head', kw), ((1.625, 0, 1.63), 0.112, 0.158, 'head', kw),
            ((1.665, 0, 1.61), 0.10, 0.148, 'head', kw)], 'cabeca', 'head', cap0=V((1.12, 0, 1.81)), cap1='flat')
    for s in (1, -1):   # heavy brow over each eye: the face can frown / widen (eye scale) and read from above
        c = eye_c(s) + V((0.0, -0.01 * s, EYE_R * 1.05)); d = EYE_D(s)
        k.box(c, (0.11, 0.05, 0.03), 'head', 'cabeca', 'brow', rot=Matrix.Rotation(math.atan2(d.y, d.x), 3, 'Z') @ Matrix.Rotation(-0.25 * s, 3, 'X'))
    return k

def jaw_kit():
    k = Kit(); up = (0, 0, 1)
    k.loft([((1.38, 0, 1.655), 0.045, 0.115, 'jaw', {'n': 8, 'up': up}), ((1.52, 0, 1.58), 0.045, 0.115, 'jaw', {'n': 8, 'up': up}),
            ((1.645, 0, 1.55), 0.036, 0.12, 'jaw', {'n': 8, 'up': up})], 'cabeca', 'jaw', cap0='flat', cap1='flat')
    return k

def hemi(k, c, d, r, bone, mat, part, n=6, depth=0.55):
    """low dome facing d (ring of n + apex)"""
    ax, ay = lp.frame(d)
    ring = [k.v(c + (ax * math.cos(2 * math.pi * i / n) + ay * math.sin(2 * math.pi * i / n)) * r, bone) for i in range(n)]
    ap = k.v(c + d * r * depth, bone)
    for i in range(n):
        j = (i + 1) % n; k.fo((ring[i], ring[j], ap), mat, part, d)
    return ring

def eye_kit(s):
    k = Kit(); hemi(k, eye_c(s) - EYE_D(s) * 0.02, EYE_D(s), EYE_R, 'eye', 'cabeca', 'eye', n=7, depth=0.7); return k

def lid_kit(s):
    """upper lid: a slightly bigger dome over the eye. At lidL scale y = 1 it closes the eye; PoseBoi squashes it towards LID_TOP."""
    k = Kit(); hemi(k, eye_c(s) - EYE_D(s) * 0.012, EYE_D(s), EYE_R * 1.16, 'lid', 'cabeca', 'lid', n=7, depth=0.75); return k

def ear_kit(s):
    k = Kit(); r = V((1.25, 0.15 * s, 1.90))
    pts = [r + V((0.03, 0, 0.035)), r + V((0.0, 0.20 * s, -0.01)), r + V((-0.035, 0.11 * s, -0.06)), r + V((0.025, 0, -0.03))]
    q = [k.v(p, 'ear') for p in pts]
    f = [k.fo((q[0], q[1], q[2], q[3]), 'cabeca', 'ear', V((0.35, 0, 0.94)))]
    k.double(f, 0.01)
    return k

def horn_kit(s):
    k = Kit(); P = [V((1.27, 0.11 * s, 1.94)), V((1.26, 0.25 * s, 1.995)), V((1.245, 0.345 * s, 2.12)), V((1.26, 0.345 * s, 2.27))]
    R = [0.047, 0.042, 0.033, 0.024]
    k.loft([(p, r, r, 'horn', {'n': 5}) for p, r in zip(P, R)], 'cabeca', 'horn', cap1=V((1.29, 0.30 * s, 2.37)))
    # ribbon bow at the base: two tilted loops (4 quads) + knot box
    b = V((1.27, 0.16 * s, 1.965)); faces = []
    for sg in (-1, 1):
        tip = b + V((0.0, 0.0, 0.0)) + V((0.07 * sg, 0.015 * s, 0.035)); tip2 = b + V((0.07 * sg, 0.015 * s, -0.035))
        q = [k.v(b + V((0, 0, 0.012)), 'horn'), k.v(tip, 'horn'), k.v(tip2, 'horn'), k.v(b + V((0, 0, -0.012)), 'horn')]
        faces.append(k.fo(q, 'cabeca', 'laco', V((0, s, 0)), smooth=False))
    k.double(faces, 0.006)
    k.box(b, (0.03, 0.03, 0.03), 'horn', 'cabeca', 'laco')
    return k

def fringe_kit():
    """gold fringed forehead band between the horns (doubled)"""
    k = Kit(); faces = []; n = 6
    for i in range(n):
        y0 = -0.13 + 0.26 * i / n; y1 = -0.13 + 0.26 * (i + 1) / n
        A = V((1.33, y0, 1.985 - abs(y0) * 0.35)); Bv = V((1.33, y1, 1.985 - abs(y1) * 0.35))
        C = V((1.37, (y0 + y1) / 2, 1.905 - abs((y0 + y1) / 2) * 0.3))
        faces.append(k.fo((k.v(A, 'head'), k.v(Bv, 'head'), k.v(C, 'head')), 'cabeca', 'franja', V((0.9, 0, 0.3)), smooth=False))
    k.double(faces, 0.006)
    return k

FLOWERS = [((1.24, 0.0), 'rosa'), ((1.27, 0.075), 'ouro'), ((1.27, -0.075), 'cal'), ((1.21, 0.06), 'rosaChita'), ((1.21, -0.06), 'ouroL')]
def flower_kit():
    """little crown of paper flowers on top of the head, between the horns: the roda top-down camera reads it"""
    k = Kit()
    for (x, y), col in FLOWERS:
        c = V((x, y, 1.985 - abs(y) * 0.4)); r = 0.04
        pts = [k.v(c + V((math.cos(a) * r, math.sin(a) * r, 0.01)), 'head') for a in [2 * math.pi * i / 5 for i in range(5)]]
        ctr = k.v(c + V((0, 0, 0.02)), 'head')
        for i in range(5): k.fo((pts[i], pts[(i + 1) % 5], ctr), 'cabeca', 'flor_' + col, V((0, 0, 1)), smooth=False)
    return k

def star_kit():
    k = Kit(); c = V((1.465, 0, 1.92)); nrm = V((0.62, 0, 0.78)).normalized()
    a1 = V((0, 1, 0)); a2 = nrm.cross(a1).normalized()
    pts = []
    for i in range(8):
        a = 2 * math.pi * i / 8; r = 0.062 if i % 2 == 0 else 0.026
        pts.append(k.v(c + (a1 * math.cos(a) + a2 * math.sin(a)) * r, 'star'))
    ctr = k.v(c + nrm * 0.008, 'star')
    for i in range(8): k.fo((pts[i], pts[(i + 1) % 8], ctr), 'mirror', 'star', nrm, smooth=False)
    return k

# ------------------------------------------------------------------ skirt + brincante
def skirt_kit():
    k = Kit(); n = 24
    def ell(rx, ry, z, i, wav=0.0): a = 2 * math.pi * i / n; return V((rx * math.cos(a), ry * math.sin(a), z + (wav if i % 2 else -wav)))
    R = [(0.92, 0.55, 1.01, 0.0), (1.06, 0.66, 0.70, 0.0), (1.20, 0.78, 0.395, 0.03)]
    rows = [[k.v(ell(rx, ry, z, i, w), 'skirtG') for i in range(n)] for rx, ry, z, w in R]
    per = 2 * math.pi * 0.8; vv = [0, 0.31, 0.62]; faces = []
    for r in range(2):
        for i in range(n):
            j = (i + 1) % n; q = (rows[r][i], rows[r][j], rows[r + 1][j], rows[r + 1][i])
            out = k.V[rows[r][i]] + k.V[rows[r][j]]; out.z = 0
            faces.append(k.fo(q, 'chita', 'saia', out, uv=[(per * i / n, -vv[r]), (per * (i + 1) / n, -vv[r]), (per * (i + 1) / n, -vv[r + 1]), (per * i / n, -vv[r + 1])]))
    k.double(faces, 0.012)   # inner skirt = its own dark lining texels (the fall / rodopio show the inside)
    # belly cloth: dark disc closing the skirt top under the barrel, faces down (seen only when the Boi rolls)
    ring = rows[0]; c = k.v(V((0, 0, 0.985)), 'skirtG')
    for i in range(n): k.fo((ring[i], ring[(i + 1) % n], c), 'chita', 'saia_in', V((0, 0, -1)))
    return k

def leg_kits(s):
    y = 0.20 * s
    th = Kit(); th.loft([((0.05, y, 0.66), 0.095, 0.095, 'th', {'n': 6}), ((0.05, y, 0.33), 0.088, 0.088, 'th', {'n': 6})], 'chita', 'calca')
    sh = Kit(); sh.loft([((0.05, y, 0.35), 0.088, 0.088, 'sh', {'n': 6}), ((0.05, y, 0.20), 0.078, 0.078, 'sh', {'n': 6}),
                         ((0.05, y, 0.085), 0.064, 0.064, 'sh', {'n': 6})], 'chita', 'calca', cap1='flat')
    ft = Kit(); ft.loft([((-0.035, y, 0.07), 0.055, 0.062, 'ft', {'n': 6, 'up': (0, 0, 1)}), ((0.06, y, 0.06), 0.06, 0.07, 'ft', {'n': 6, 'up': (0, 0, 1)}),
                         ((0.165, y, 0.04), 0.042, 0.058, 'ft', {'n': 6, 'up': (0, 0, 1)})], 'chita', 'sapato', cap0='flat', cap1=V((0.225, y, 0.03)))
    return th, sh, ft

def hand_kit(s):
    k = Kit(); c = V((0.34, 0.56 * s, 0.975))
    k.box(c, (0.07, 0.05, 0.075), 'hand', 'chita', 'mao', rot=Matrix.Rotation(0.4 * s, 3, 'Z'))
    k.box(c + V((0.0, 0.0, 0.05)), (0.03, 0.03, 0.035), 'hand', 'chita', 'mao')
    return k

# ------------------------------------------------------------------ ribbons
FRINGE_COLS = ['enc', 'ouro', 'verde', 'azul', 'rosa', 'cal', 'laranja', 'azulC', 'enc', 'ouroL', 'verde', 'rosaChita']
def ribbon_anchors():
    """(name, parent, world pos, outward dir, spec)"""
    out = []
    for i in range(24):   # fringe on the velvet hem
        a = 2 * math.pi * (i + 0.5) / 24
        p = V((0.99 * math.cos(a), 0.605 * math.sin(a), 0.975)); d = V((math.cos(a) / 0.99, math.sin(a) / 0.605, 0)).normalized()
        c = lp.PAL[FRINGE_COLS[i % 12]].lower()
        out.append(('ribbon_%02d' % i, 'body', p, d, {'len': 0.46, 'width': 0.16, 'colors': [c, c, c, c], 'stiff': 0, 'dir': [0.0, -1.0, 0.12]}))
    names = ['tailRibbon'] + ['tailRibbon.%03d' % i for i in range(1, 12)]
    for k, s in enumerate((1, 1, -1, -1)):   # horn ribbons (2 per horn, at the bow)
        p = V((1.27 + (0.012 if k % 2 else -0.012), 0.16 * s, 1.955)); c = lp.PAL[['enc', 'verde', 'ouro', 'azul'][k]].lower()
        out.append((names[k], 'hornL' if s > 0 else 'hornR', p, V((0, s, 0)), {'len': 0.34, 'width': 0.055, 'colors': [c, c, c, c], 'stiff': 0, 'dir': [0, -1, 0]}))
    c0 = V((1.07, 0, 1.635)); dd = V((0.22, 0, 0.16)).normalized(); ax, ay = lp.frame(dd, (0, 0, 1))
    for m in range(8):   # scarf tassels round the lower half of the scarf
        a = math.radians(-70 + 140 * m / 7)
        p = c0 - dd * 0.05 + (ax * math.cos(a) + ay * math.sin(a)) * 0.22
        p = c0 - dd * 0.05 + ax * math.cos(a) * 0.225 + ay * math.sin(a) * 0.235
        c = lp.PAL[['ouro', 'enc', 'azulC', 'rosa', 'verde', 'ouroL', 'enc', 'azul'][m]].lower()
        o = p - c0; o.z = 0
        out.append((names[4 + m], 'neck2', p, o.normalized() if o.length > 1e-4 else V((1, 0, 0)),
                    {'len': 0.24, 'width': 0.06, 'colors': [c, c, c, c], 'stiff': 0, 'dir': [0, -1, 0]}))
    out.append(('tailRibbon.012', 'body', V((-0.98, 0, 1.46)), None,
                {'len': 0.62, 'width': 0.09, 'colors': ['#2a1a14', '#2a1a14', '#c21e3a', '#f2b822'], 'stiff': 0.25, 'dir': [0, -1, 0]}))
    return out

# ------------------------------------------------------------------ painting
LINING = ['breu', 'anilNoite', 'encS']           # dark cloth lining: skirt inside + belly (the fall shows them)
VEL = ['anilT', 'azul', 'azulC']                 # royal-blue velvet (lead: must not read as a dark blob from the roda camera)           # velvet: deep, sheen only where the key light grazes
COURO = ['marrom', 'telha', 'peleL']                # warm mid brown (boi-arte: the head was the darkest, least readable part)           # shiny dark brown coat
MARFIM = ['calQ', 'cal', 'cal']
ROSE_PAINT = []    # (centre, normal, petal colour) painted rosettes on the velvet
ROSE_TEXEL = {}    # rosette index -> (x, y) texel nearest its centre (white 2x2 block anchor)

def plan_rosettes():
    ROSE_PAINT.clear(); cols = ['rosaChita', 'ouroL', 'cal', 'laranja', 'rosa', 'enc']
    k = 0
    for ix, x in enumerate([-0.80 + 0.215 * i for i in range(8)]):
        for ia in range(6):
            a = math.radians(66 + 228 * (ia + 0.5 * (ix % 2)) / 6)
            if not (math.radians(55) < a < math.radians(305)): continue
            try: p, n = barrel_point(x, a)
            except ValueError: continue
            if abs(math.degrees(a) - 180) < 22: continue     # leave the spine for the striped band
            ROSE_PAINT.append((p, n, cols[k % 6])); k += 1
    for x, z in ((0.70, 1.38), (0.82, 1.47), (0.96, 1.56), (1.08, 1.66)):   # a few on the neck sides
        for s in (1, -1): ROSE_PAINT.append((V((x, 0.21 * s, z - 0.02)), V((0, s, 0.2)).normalized(), cols[k % 6])); k += 1

def locate_rose_texels(tex):
    ROSE_TEXEL.clear(); best = {}
    for key, (part, p, n, fi, ins) in tex.items():
        if part not in ('barrel', 'neck', 'neck2', 'roseta'): continue
        if part == 'roseta':
            for i, (c, nr) in enumerate(ROSETTES):
                d = (p - c).length
                if d < 0.05 and d < best.get(('g', i), (9,))[0]: best[('g', i)] = (d, key)
        else:
            for i, (c, nr, col) in enumerate(ROSE_PAINT):
                d = (p - c).length
                if d < 0.05 and d < best.get(('p', i), (9,))[0]: best[('p', i)] = (d, key)
    for k_, (d, key) in best.items(): ROSE_TEXEL[k_] = (key[0] & ~1, key[1] & ~1)

def mirror_block(kind, i, x, y):
    t = ROSE_TEXEL.get((kind, i)); return t is not None and t[0] <= x <= t[0] + 1 and t[1] <= y <= t[1] + 1

def paint_corpo(part, p, n, ao, x, y):
    if part.startswith('manta'):
        h = p.z - 0.965
        if h < 0.028: return ('flat', 'cal') if (x % 3 == 0 and h > 0.012) else ('ramp', 'ouro', 0.3)
        if h < 0.036: return ('ramp', 'ouro', -0.9)
        if part.endswith('_in'): return ('ramp', LINING, 0.0)
        return ('flat', ['rosa', 'verde', 'azulC'][(x // 3) % 3]) if (abs(h - 0.07) < 0.008 and x % 3 == 1) else ('ramp', VEL, 0.0)
    if part in ('roseta', 'rosetaL'):
        for i, (c, nr) in enumerate(ROSETTES):
            if (p - c).length < 0.12:
                if mirror_block('g', i, x, y): return ('flat', 'espelho')
                d = (p - c).length
                if part == 'rosetaL' or d > 0.076: return ('ramp', 'ouro', 0.6)
                if d > 0.06: return ('flat', 'cal') if (x + y) % 2 == 0 else ('ramp', 'ouro', 0.4)
                return ('flat', ['enc', 'verde', 'azul', 'rosa'][i % 4])
        return ('ramp', 'ouro', 0.0)
    if part.startswith('lenco'):
        if part.startswith('lencoF'): return ('ramp', 'ouro', 0.0)
        if part.endswith('_in'): return ('ramp', 'azul', -0.8)
        rel = (p - V((1.07, 0, 1.635))).dot(V((0.22, 0, 0.16)).normalized())
        if rel < -0.022: return ('ramp', 'ouro', 0.2)
        return ('flat', 'cal') if ((x + 2 * y) % 5 == 0) else ('ramp', 'azul', 0.0)
    # velvet: barrel and neck (the belly is lining)
    if part == 'barrel' and n.z < -0.45: return ('ramp', LINING, 0.0)
    if part == 'barrel' and abs(p.y) < 0.105 and n.z > 0.55:     # striped back band
        if abs(abs(p.y) - 0.095) < 0.012: return ('ramp', 'ouro', 0.0)
        return ('ramp', ['enc', 'ouro', 'verde', 'ouro', 'azul', 'ouro'][int((p.x + 2) / 0.055) % 6], 0.2)
    for i, (c, nr, col) in enumerate(ROSE_PAINT):
        d = (p - c).length
        if d < 0.092:
            if mirror_block('p', i, x, y): return ('flat', 'espelho')
            if d < 0.03: return ('flat', 'ouroL')
            if d < 0.062: return ('flat', col)
            return ('ramp', 'ouro', 0.6)
    return ('ramp', VEL, 0.0)

def paint_cabeca(part, p, n, ao, x, y):
    if part == 'eye':
        for s in (1, -1):
            c = eye_c(s)
            if (p - c).length < 0.12:
                q = (p - c); f = q.dot(EYE_D(s)); lat = (q - EYE_D(s) * f)
                if lat.length < 0.036: return ('flat', 'cal') if (lat.z > 0.014 and abs(lat.x) < 0.014) else ('flat', 'breu')
                if lat.length < 0.048: return ('flat', 'marrom')
                return ('ramp', ['calQ', 'cal', 'cal'], 0.6)
        return ('ramp', ['calQ', 'cal', 'cal'], 0.6)
    if part == 'lid':
        for s in (1, -1):
            c = eye_c(s)
            if (p - c).length < 0.14:
                if p.z < c.z - 0.02 and (p - c).dot(EYE_D(s)) > 0.03: return ('flat', 'breu')   # lash rim
        return ('ramp', COURO, 0.1)
    if part == 'horn':
        if abs(p.y) < 0.15: return ('ramp', 'ouro', 0.0)                  # gold base cap
        if p.z > 2.30: return ('ramp', 'ouro', 0.3)                       # gold tip
        return ('ramp', MARFIM, 0.0)
    if part == 'laco': return ('ramp', 'enc', 0.2)
    if part.startswith('flor_'):
        col = part[5:]
        return ('flat', 'ouroL') if (x + y) % 4 == 0 else ('flat', col)
    if part.startswith('franja'): return ('ramp', 'ouro', 0.0) if (x + y) % 3 else ('flat', 'enc')
    if part.startswith('ear'):
        if part.endswith('_in'): return ('ramp', ['peleS', 'rosaChita', 'rosaChita'], 0.0)
        return ('ramp', COURO, 0.0)
    if part == 'jaw':
        if n.z > 0.5: return ('flat', 'encS')                             # inside the mouth (seen when it opens)
        if p.x > 1.58: return ('ramp', ['peleS', 'marrom', 'taipa'], 0.0)
        return ('ramp', COURO, 0.0)
    # head
    if part == 'brow': return ('ramp', 'breu', 0.0)
    if p.x > 1.60:   # muzzle plate: lighter, nostrils, mouth line
        if n.x > 0.6:
            if abs(abs(p.y) - 0.065) < 0.024 and abs(p.z - 1.645) < 0.024: return ('flat', 'breu')
            return ('ramp', ['areia', 'calQ', 'cal'], 0.0)
        return ('ramp', ['areia', 'calQ', 'cal'], -0.2)
    if p.x > 1.50 and p.z < 1.61: return ('flat', 'breu') if abs(p.z - 1.595) < 0.008 else ('ramp', ['peleS', 'marrom', 'taipa'], 0.0)
    if abs(p.y) < 0.085 - (p.x - 1.20) * 0.10 and (n.z > 0.15 or n.x > 0.5) and 1.18 < p.x: return ('flat', 'cal') if (x + y) % 7 else ('flat', 'calQ')   # BIG white blaze: crown to muzzle
    return ('ramp', COURO, 0.0)

def paint_saia(part, p, n, ao, x, y):
    if part == 'calca':
        if 0.31 < p.z < 0.345: return ('ramp', 'enc', 0.0)           # red garter at the knee
        return ('ramp', 'cal', 0.0)
    if part == 'sapato': return ('ramp', 'breu', 0.2)
    if part == 'mao': return ('ramp', 'pele', 0.2)
    if part == 'saia_in':   # dark chita lining: wine ground with sparse dull flowers, reads as fabric in shadow
        return ('flat', 'telha') if (x % 6 == 0 and y % 6 == 3) else ('ramp', LINING, 0.3)
    # chita: red ground, big cal/ouro flowers with green leaves, gold galloon at the hem, blue band at the top
    h = p.z
    if h < 0.46: return ('flat', 'cal') if (x % 3 == 0 and 0.415 < h < 0.44) else ('ramp', 'ouro', 0.0)
    if h > 0.95: return ('ramp', 'ouro', 0.0)
    a = math.atan2(p.y / 0.6, p.x / 1.0); u = a / (2 * math.pi) * 14; row = int((h - 0.46) / 0.165)
    fu = (u + (0.5 if row % 2 else 0)) % 1.0 - 0.5; fv = ((h - 0.46) / 0.165) % 1.0 - 0.5
    r = math.hypot(fu * 1.25, fv)
    if r < 0.10: return ('flat', 'ouro')
    if r < 0.27:
        ang = math.atan2(fv, fu); petal = math.cos(ang * 5) > -0.2
        return ('flat', ['cal', 'rosaChita', 'ouroL', 'cal'][(row + int(u)) % 4]) if petal else ('ramp', 'enc', 0.0)
    if 0.27 <= r < 0.4 and abs(fv + fu) < 0.06: return ('ramp', 'verde', 0.0)
    return ('ramp', 'enc', 0.0)

# ------------------------------------------------------------------ build
def build(B, OUT, PREV, t0):
    import os, json, time
    lp.reset()
    E = {}
    for name, par, pos in NODES:
        e = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(e)
        e.empty_display_size = 0.04
        if par: e.parent = E[par]
        e.matrix_world = Matrix.Translation(pos); E[name] = e
    for nm in ('lidL', 'lidR'):
        s = 1 if nm.endswith('L') else -1
        e = bpy.data.objects.new(nm, None); bpy.context.scene.collection.objects.link(e); e.parent = E['eye' + nm[-1]]
        e.matrix_world = Matrix.Translation(LID_TOP(s)); E[nm] = e
    E['boi']['asset'] = 'boi'; E['boi']['kind'] = 'boi'; E['boi']['front'] = '+X'
    bpy.context.view_layer.update()

    I_c = lp.new_image('T_boi_corpo', 128, 128); I_h = lp.new_image('T_boi_cabeca', 64, 64); I_s = lp.new_image('T_boi_chita', 128, 64)
    M = {'veludo': lp.material('M_boi_veludo', I_c), 'cabeca': lp.material('M_boi_cabeca', I_h),
         'chita': lp.material('M_boi_chita', I_s), 'mirror': lp.material('M_mirror_boi_unlit', color='#FFFFFF')}
    M['mirror']['ink'] = 15; M['mirror']['inkName'] = 'mirror'
    M['chita'].use_backface_culling = False

    def rigid(kit, name, node):
        kit.auto_uv(); org = E[node].matrix_world.translation.copy()
        keys = [k for k in M if any(f['mat'] == k for f in kit.F)]
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(v - org) for v in kit.V], [], [f['v'] for f in kit.F])
        for k in keys: me.materials.append(M[k])
        parts = sorted({f['part'] for f in kit.F}); sp = {p: i for i, p in enumerate(parts)}
        pa = me.attributes.new('part', 'INT', 'FACE')
        l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
        for i, (pl, f) in enumerate(zip(me.polygons, kit.F)):
            pl.material_index = keys.index(f['mat']); pl.use_smooth = f['smooth']; pa.data[i].value = sp[f['part']]
            for c, li in enumerate(pl.loop_indices):
                l1.data[li].uv = (2 / 255.0, 0.0)
                if f['uv'] is not None: l0.data[li].uv = f['uv'][c]
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o['parts'] = parts
        o.parent = E[node]; o.matrix_parent_inverse = Matrix.Identity(4); o.location = (0, 0, 0)
        return o

    OB = {}
    OB['corpo'] = rigid(body_kit(), 'boi_corpo', 'body')
    OB['rosetas'] = rigid(rosette_kit(), 'boi_rosetas', 'body')
    ka, kb = neck_kits(); OB['neck'] = rigid(ka, 'boi_pescoco', 'neck'); OB['neck2'] = rigid(kb, 'boi_pescoco2', 'neck2')
    OB['head'] = rigid(head_kit(), 'boi_cabeca', 'head'); OB['jaw'] = rigid(jaw_kit(), 'boi_queixo', 'jaw')
    for s, L in ((1, 'L'), (-1, 'R')):
        OB['eye' + L] = rigid(eye_kit(s), 'boi_olho' + L, 'eye' + L); OB['lid' + L] = rigid(lid_kit(s), 'boi_palpebra' + L, 'lid' + L)
        OB['ear' + L] = rigid(ear_kit(s), 'boi_orelha' + L, 'ear' + L); OB['horn' + L] = rigid(horn_kit(s), 'boi_chifre' + L, 'horn' + L)
        th, sh, ft = leg_kits(s)
        OB['th' + L] = rigid(th, 'brincante_coxa' + L, 'dancer_th' + L); OB['sh' + L] = rigid(sh, 'brincante_canela' + L, 'dancer_sh' + L)
        OB['ft' + L] = rigid(ft, 'brincante_pe' + L, 'dancer_ft' + L)
        OB['hand' + L] = rigid(hand_kit(s), 'dancer_hand' + L, 'skirtG')
    OB['star'] = rigid(star_kit(), 'star', 'head')
    OB['franja'] = rigid(fringe_kit(), 'boi_franja', 'head')
    OB['flores'] = rigid(flower_kit(), 'boi_flores', 'head')
    OB['saia'] = rigid(skirt_kit(), 'boi_saia', 'skirtG')
    tris = {}
    for k_, o in OB.items():
        o.data.calc_loop_triangles(); tris[k_] = len(o.data.loop_triangles)

    # ribbons
    strips = []
    for an, par, pos, d, spec in ribbon_anchors():
        e = bpy.data.objects.new(an, None); bpy.context.scene.collection.objects.link(e); e.empty_display_size = 0.02
        e.parent = E[par]
        if an == 'tailRibbon.012': R = Matrix.Rotation(-0.5, 4, 'Y')   # glTF rest z = +0.5 rad (glTF +Z = Blender -Y)
        else: R = Matrix.Rotation(math.atan2(d.x, -d.y), 4, 'Z')        # local glTF +Z (Blender -Y) faces outward
        e.matrix_world = Matrix.Translation(pos) @ R; e['ribbon'] = spec
        bpy.context.view_layer.update()
        od = d if d is not None else V((-1, 0, 0))
        strips.append(lp.ribbon_strip(e, spec['len'], spec['width'], ['#' + c.lstrip('#') for c in spec['colors']], od))

    # UV packing per texture, paint
    plan_rosettes()
    vel = [(OB[k], M['veludo']) for k in ('corpo', 'rosetas', 'neck', 'neck2')]
    cab = [(OB[k], M['cabeca']) for k in ('head', 'jaw', 'eyeL', 'eyeR', 'lidL', 'lidR', 'earL', 'earR', 'hornL', 'hornR', 'franja', 'flores')]
    sai = [(OB[k], M['chita']) for k in ('saia', 'thL', 'thR', 'shL', 'shR', 'ftL', 'ftR', 'handL', 'handR')]
    def sp_vel(pt): return 1.6 if pt.startswith('roseta') else (0.55 if pt.endswith('_in') or pt.startswith('lencoF') else 1.0)
    def sp_cab(pt): return {'eye': 2.2, 'lid': 1.1, 'head': 1.3, 'brow': 0.6, 'horn': 1.0, 'laco': 0.8}.get(pt.replace('_in', ''), 0.9)
    def sp_sai(pt): return 1.0 if pt == 'saia' else (0.45 if pt == 'saia_in' else 1.15)
    B.multi_smart_uv(vel, margin=0.012, scale_parts=sp_vel)
    B.multi_smart_uv(cab, margin=0.02, scale_parts=sp_cab)
    B.multi_smart_uv(sai, margin=0.015, scale_parts=sp_sai)
    allm = list(OB.values()); bvh = lp.bvh_of_world(allm) if hasattr(lp, 'bvh_of_world') else None
    if bvh is None:
        import bmesh
        from mathutils.bvhtree import BVHTree
        bm = bmesh.new()
        for o in allm:
            t = bmesh.new(); t.from_mesh(o.data); t.transform(o.matrix_world); me2 = bpy.data.meshes.new('tmp'); t.to_mesh(me2); t.free()
            bm.from_mesh(me2); bpy.data.meshes.remove(me2)
        bvh = [BVHTree.FromBMesh(bm)]; bm.free()
    tc = B.raster_many(vel, 128, 128); locate_rose_texels(tc)
    lp.paint(I_c, tc, lp.ao_bake(bvh, tc, rays=16, dist=0.3), paint_corpo, 128, 128, dilate=3, bg='#1D1838')
    th_ = B.raster_many(cab, 64, 64)
    lp.paint(I_h, th_, lp.ao_bake(bvh, th_, rays=16, dist=0.15), paint_cabeca, 64, 64, dilate=3, bg='#3A1E16')
    ts = B.raster_many(sai, 128, 64)
    lp.paint(I_s, ts, lp.ao_bake(bvh, ts, rays=16, dist=0.3), paint_saia, 128, 64, dilate=3, bg='#C21E3A')

    E['head'].scale = (HEAD_SCALE,) * 3   # whole head (eyes, lids, ears, horns, star) grows about its back pivot
    for nm in ('lidL', 'lidR'): E[nm].scale = (1, 1, 0.08)   # rest = open (old boi.glb lid y 0.08); painted unsquashed above
    bpy.context.view_layer.update()
    tris['total'] = sum(tris.values()); E['boi']['tris'] = tris['total']
    for o in bpy.data.objects: o.select_set(False)
    dst = os.path.join(OUT, 'boi.glb'); lp.export_glb(dst)
    lp.render_sheet(os.path.join(PREV, 'boi.png'), allm + strips, kind='boi', views=(0, 40, 90, 180))
    lp.save_png(I_c, os.path.join(PREV, 'boi_tex_corpo.png'), 4); lp.save_png(I_h, os.path.join(PREV, 'boi_tex_cabeca.png'), 6)
    lp.save_png(I_s, os.path.join(PREV, 'boi_tex_chita.png'), 4)
    rec = {'name': 'boi', 'tris': tris, 'file': dst, 'seconds': round(time.time() - t0, 1)}
    print('BUILT', json.dumps(rec))
    return rec
