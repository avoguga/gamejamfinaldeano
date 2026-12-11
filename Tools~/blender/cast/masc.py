# MASCARADOS (masc1 stripes, masc2 lozenges) for LEVANTA, BOI! - ficha AbreARoda/ideias/v4/cast/mascarados.md. Built by person.py.
# 4 heads, 10% slimmer than Tonho (shoulder 0.92), longer legs, chin up. PYRAMIDAL hat (1.8 heads, the V1 shape; the cathedral
# stays Tonho's) with 3 layers of gold fringe, round mirrors and a red pompom; ribbon curtain with a 50 deg window (closer than
# Tonho's 100); friendly painted mask as its own prop under an extra node 'mask' (code can detach it on the hit), the brincante
# face smiling underneath; short wooden sword on itemPivot; white trousers, dark shoes; saiote of strips.
import math
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame
from person import V, HS, hz, HSC, P0, lerp

VAR = 'masc1'
C = {}; FACE = {}
def setup(name):
    global VAR, C, FACE
    VAR = name; one = name == 'masc1'
    strips = (['azul', 'ouro', 'cal', 'azul', 'enc'] * 2) if one else (['verde', 'ouro', 'rosa', 'verde', 'enc'] * 2)
    C = {'lean': True, 'widths': (0.92, 0.86, 0.9), 'leg': 1.05, 'arm': 0.95, 'hand': 1.25, 'height': 1.04, 'width': 0.95, 'stoop': -4.0,
         'skirt': {'cols': strips, 'zt': 0.84, 'zb': 0.57, 'rt': 0.160, 'rb': 0.25, 'tip': 0.035},
         'ink': 'azul' if one else 'verde', 'bg': '#2457D6' if one else '#138A4A'}
    FACE.clear(); FACE.update({'skin': 'pele', 'hair': 'short', 'brow': 'breu'})

HAT_H = 0.72; BR = 0.18; HZ = P0['hat'][2]
def hatcol(): return 'anilT' if VAR == 'masc1' else 'folha'

def props():
    out = []
    k = Kit(); b = 'hat'; z0 = HZ + 0.0
    # pyramid (4 sides, rotated 45 deg so a face looks forward), slightly concave profile
    k.loft([((0, 0, z0), 0.17, 0.17, b, {'n': 4, 'phase': math.pi / 4}), ((0, 0, z0 + HAT_H * 0.5), 0.10, 0.10, b, {'n': 4, 'phase': math.pi / 4})],
           'corpo', 'pyr', cap0='flat', cap1=V(0, 0, z0 + HAT_H))
    # 3 layers of gold zigzag fringe round the pyramid (doubled)
    faces = []
    for L, (zz, rr) in enumerate(((z0 + 0.02, 0.185), (z0 + 0.24, 0.145), (z0 + 0.44, 0.095))):
        n = 8
        for i in range(n):
            a0, a1 = 2 * math.pi * i / n, 2 * math.pi * (i + 1) / n; am = (a0 + a1) / 2
            p0 = V(math.cos(a0) * rr, math.sin(a0) * rr, zz); p1 = V(math.cos(a1) * rr, math.sin(a1) * rr, zz)
            pm = V(math.cos(am) * rr * 1.08, math.sin(am) * rr * 1.08, zz - 0.07)
            faces.append(k.fo((k.v(p0, b), k.v(p1, b), k.v(pm, b)), 'corpo', 'fringe%d' % L, V(math.cos(am), math.sin(am), 0), smooth=False))
    k.double(faces, 0.004)
    k.box(V(0, 0, z0 + HAT_H + 0.02), (0.06, 0.06, 0.06), b, 'corpo', 'pompom', rot=Matrix.Rotation(0.6, 3, 'Z'))
    out.append((k, 'hat_piramide', 'hat'))
    # mask: 8-sided low dome over the face (cal), its own node 'mask'
    m = Kit(); b = 'head'; c = HS(0, -0.128, 1.43); d = V(0, -1, 0.05).normalized()   # a little proud of the face
    ax, ay = V(1, 0, 0), V(0, 0, 1)
    ring = [m.v(c + ax * math.cos(2 * math.pi * i / 8 + math.pi / 8) * 0.112 * HSC + ay * math.sin(2 * math.pi * i / 8 + math.pi / 8) * 0.132 * HSC
                + V(0, 0.035 * HSC * abs(math.cos(2 * math.pi * i / 8 + math.pi / 8)), 0), b) for i in range(8)]
    ap = m.v(c + d * 0.03 * HSC, b)
    for i in range(8): m.fo((ring[i], ring[(i + 1) % 8], ap), 'corpo', 'mask', d)
    tip = m.v(HS(0, -0.150, 1.41), b); a1 = m.v(HS(-0.02, -0.138, 1.435), b); a2 = m.v(HS(0.02, -0.138, 1.435), b); a3 = m.v(HS(0, -0.138, 1.395), b)   # small round nose, no beak
    for q, o in (((a1, a2, tip), V(0, -0.3, 1)), ((a2, a3, tip), V(1, -0.5, -0.3)), ((a3, a1, tip), V(-1, -0.5, -0.3))):
        m.fo(q, 'corpo', 'masknose', o, smooth=False)
    out.append((m, 'mascara', 'head', 'mask'))
    # short wooden sword
    s = Kit(); p = V(*P0['itemPivot']); D = V(0, -0.891, -0.454).normalized(); ax2, ay2 = frame(D, V(1, 0, 0))
    def r4(cc, w, t): return [s.v(cc + ax2 * t * math.cos(a) + ay2 * w * math.sin(a), 'item') for a in (0, math.pi / 2, math.pi, 3 * math.pi / 2)]
    r0 = r4(p + D * 0.07, 0.024, 0.010); r1 = r4(p + D * 0.44, 0.020, 0.008)
    s.bridge(r0, r1, 'corpo', 'wood', smooth=False); s.cap(r1, 'corpo', 'wood', apex=p + D * 0.50, smooth=False); s.cap(r0, 'corpo', 'wood', flip=True, smooth=False)
    s.box(p + D * 0.065, (0.13, 0.025, 0.025), 'item', 'corpo', 'guard', rot=Matrix((ay2, ax2, D)).transposed())
    out.append((s, 'item_espada_pau', 'item'))
    return out

def ribbons():
    out = []; cols = ['azul', 'anilT', 'ouro', 'azulC', 'enc', 'azul'] if VAR == 'masc1' else ['verde', 'rosa', 'ouro', 'folha', 'verde', 'rosaChita']   # no cal: the mask is the only light thing in the curtain
    for i in range(12):   # 70 deg window on the face (lead: the mask must read and be seen flying off): -55 deg round the back to 235 deg
        a = math.radians(-55 + i * 290 / 11)
        pos = V(math.cos(a) * (BR - 0.005), math.sin(a) * (BR - 0.005), HZ + 0.01)
        front = max(0.0, -math.sin(a)); c = lp.PAL[cols[i % 6]].lower()
        spec = {'len': round(0.52 - 0.16 * front, 3), 'width': 0.09, 'colors': [c, c, c, c], 'stiff': 0, 'dir': [0, -1, 0]}
        out.append(('ribbon_%02d' % i, pos, 'hat', spec, V(pos.x, pos.y, 0)))
    return out

def uv_scale(p):
    if p in ('mask', 'masknose'): return 2.4
    if p in ('wood', 'guard', 'pompom') or p.endswith('_in'): return 0.5
    if p == 'pyr': return 1.3
    return 1.0

MIR = []   # round mirrors on the pyramid: (x, y, z) centres, painted 2x2 white on the even grid with a gold rim
def paint(part, p, n, ao, x, y):
    one = VAR == 'masc1'
    if part == 'mask':
        lx, lz = p.x / HSC, (p.z - hz(1.29)) / HSC + 1.29
        for sg in (-1, 1):
            ex = sg * 0.045
            if abs(lx - ex) < 0.018 and abs(lz - 1.448) < 0.013: return ('flat', 'breu')                      # eye holes
            if abs(lx - ex) < 0.03 and abs(lz - (1.478 + sg * (lx - ex) * 0.5)) < 0.006: return ('flat', 'breu')   # cheeky brows
            if abs(lx - ex * 1.4) < 0.02 and abs(lz - 1.39) < 0.016: return ('flat', 'rosaChita')                # cheeks
        if abs(lz - 1.36 - lx * lx * 5) < 0.007 and abs(lx) < 0.035: return ('flat', 'enc')                       # small smile
        if abs(lx) < 0.012 and abs(lz - 1.51) < 0.012: return ('flat', 'anilT' if one else 'enc')               # forehead mark
        if abs(lx) > 0.098 or lz > 1.545 or lz < 1.315: return ('ramp', 'azul' if one else 'verde', 0.0)   # thin rim in the curtain colour
        return ('ramp', 'cal', 0.2)   # bright face: the focal point through the curtain
    if part == 'masknose': return ('ramp', 'calQ', 0.0)
    if part == 'pyr':
        h = p.z - HZ
        if h < 0.015: return ('ramp', 'ouro', -0.6)
        # round mirrors: two per face (low, mid), 2x2 white + gold rim
        fx = (x // 4) % 3; fy = (y // 4) % 4
        if fx == 1 and fy in (1, 3) and h < 0.5:
            if x % 4 in (0, 1) and y % 4 in (0, 1): return ('flat', 'espelho')   # 2x2 on the even grid
            return ('ramp', 'ouro', 0.2)
        return ('ramp', hatcol(), 0.0)
    if part.startswith('fringe'): return ('ramp', 'ouro', -0.7 if part.endswith('_in') else (0.3 if x % 2 else -0.3))
    if part == 'pompom': return ('ramp', 'enc', 0.2)
    if part == 'wood': return ('ramp', 'marrom', 0.3 if y % 3 else -0.4)
    if part == 'guard': return ('ramp', 'ouro', 0.0)
    if part.startswith('skirt_'):
        col = part.split('_')[2]
        return ('ramp', col, -0.8 if part.endswith('_in') else 0.0)
    if part == 'torso':
        z = p.z
        if z > 1.088: return ('ramp', 'ouro', 0.0)
        if 0.80 < z < 0.85: return ('ramp', 'ouro', -0.4)
        if one:
            u = (math.atan2(p.y, p.x) + math.pi) / (2 * math.pi) * 14
            return ('ramp', 'cal', 0.0) if (u % 1.0) < 0.3 else ('ramp', 'azul', 0.0)
        u = p.x / 0.06; v = (z - 0.85) / 0.075
        return ('ramp', 'rosa', 0.0) if abs((u % 1.0) - 0.5) + abs((v % 1.0) - 0.5) < 0.32 else ('ramp', 'verde', 0.0)
    if part.startswith('arm'):
        S = part[3]; wr = V(*P0['hand' + S])
        if p.z < wr.z + 0.04: return ('ramp', 'ouro', 0.0)
        return ('ramp', 'azul' if one else 'verde', 0.0)
    if part.startswith('leg'): return ('ramp', 'cal', 0.0)
    if part == 'foot': return ('ramp', 'breu', 0.2) if p.z > 0.022 else ('ramp', 'sola', 0)
    if part == 'hand': return ('ramp', 'pele', 0.0)
    return None
