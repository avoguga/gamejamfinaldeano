# BILUCA, the old Palhaco with the pandeiro - ficha AbreARoda/ideias/v4/cast/biluca.md. Built by person.py.
# 3.75 heads, back curved 10 deg, head forward, round belly (1.3x waist), knees out, big feet. Yellow shirt with red vertical
# stripes, wide red short trousers with cal dots, striped socks, green sash with a hanging tip, LOW wide blue hat with 3 pompoms
# and 2 short ribbons; NO sword, NO cone, NO cathedral. Face = the brincante's skin (no clown paint), thick white brows, 1 px
# wrinkles, big nose. Big light pandeiro (0.9 head) on itemPivot with 3 short ribbons on the rim: the brightest spot of the figure.
import math
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame
from person import V, HS, hz, HSC, P0, lerp

C = {'lean': True, 'widths': (0.96, 1.05, 1.10), 'belly': 1.35, 'leg': 1.15, 'arm': 1.02, 'hand': 1.36, 'foot': 1.35, 'trouser': 1.0,
     'height': 0.95, 'head': 1.07, 'stoop': 10.0, 'head_fwd': 0.035, 'knees_out': 0.03, 'nose': 1.6, 'jaw': 1.05, 'ears': 1.15,
     'ink': 'laranja', 'bg': '#8A5A00'}
FACE = {'skin': 'pele', 'hair': 'bald', 'hairc': 'cal', 'brow': 'calQ', 'bushy': False, 'old': True, 'wrinkles': True}

HZ = P0['hat'][2]
PAND_C = V(*P0['itemPivot']) + V(0.03, -0.07, 0.03)
PAND_N = V(0.35, -0.9, 0.2).normalized(); PAND_R = 0.18
def props():
    out = []
    k = Kit(); b = 'hat'; z0 = HZ - 0.045
    # low wide hat: brim ring (doubled) + low crown + 3 pompoms on top
    top = k.ring(V(0, 0, z0), 8, 0.27, 0.27, b); inn = k.ring(V(0, 0, z0), 8, 0.15, 0.155, b)
    f = [k.fo((top[i], top[(i + 1) % 8], inn[(i + 1) % 8], inn[i]), 'corpo', 'brim', V(0, 0, 1)) for i in range(8)]
    k.double(f, 0.006)
    k.loft([((0, 0, z0 - 0.01), 0.155, 0.16, b, {'n': 8}), ((0, 0, z0 + 0.10), 0.14, 0.145, b, {'n': 8})], 'corpo', 'crown', cap1='flat')
    for i, a in enumerate((-50, 90, 230)):
        c = V(math.cos(math.radians(a)) * 0.08, math.sin(math.radians(a)) * 0.08, z0 + 0.13)
        k.box(c, (0.065, 0.065, 0.065), b, 'corpo', 'pompom%d' % i, rot=Matrix.Rotation(0.4 * i, 3, 'Z'))
    out.append((k, 'hat_baixo', 'hat'))
    # pandeiro: 8-sided frame + skin on both faces
    t = Kit(); ax, ay = frame(PAND_N, V(0, 0, 1)); n = 8
    f0 = [t.v(PAND_C + (ax * math.cos(2 * math.pi * i / n) + ay * math.sin(2 * math.pi * i / n)) * PAND_R, 'item') for i in range(n)]
    f1 = [t.v(t.V[i] + PAND_N * 0.045, 'item') for i in f0]
    t.bridge(f0, f1, 'corpo', 'frame', smooth=False)
    t.cap(f0, 'corpo', 'skin', smooth=False); t.cap(f1, 'corpo', 'skin', smooth=False, flip=True)
    out.append((t, 'item_pandeiro', 'item'))
    return out

def ribbons():
    out = []
    for i, (a, c) in enumerate(((150, 'rosa'), (30, 'ouro'))):     # 2 short hat ribbons down to the shoulder
        pos = V(math.cos(math.radians(a)) * 0.25, math.sin(math.radians(a)) * 0.25, HZ - 0.05); col = lp.PAL[c].lower()
        out.append(('ribbon_%02d' % i, pos, 'hat', {'len': 0.22, 'width': 0.055, 'colors': [col] * 4, 'stiff': 0, 'dir': [0, -1, 0]}, V(pos.x, pos.y, 0)))
    ax, ay = frame(PAND_N, V(0, 0, 1))
    for j, (a, c) in enumerate(((250, 'enc'), (270, 'azul'), (290, 'verde'))):   # 3 short ribbons on the pandeiro rim (bottom)
        r = math.radians(a); pos = PAND_C + (ax * math.cos(r) + ay * math.sin(r)) * PAND_R + PAND_N * 0.02; col = lp.PAL[c].lower()
        out.append(('ribbon_%02d' % (2 + j), pos, 'item', {'len': 0.20, 'width': 0.045, 'colors': [col] * 4, 'stiff': 0, 'dir': [0, -1, 0]}, V(0, -1, 0)))
    return out

def uv_scale(p):
    if p.startswith('pompom'): return 0.5
    if p == 'skin': return 1.6
    return 1.0

def paint(part, p, n, ao, x, y):
    if part.startswith('brim'): return ('ramp', 'anilT' if part.endswith('_in') else 'azul', -0.3 if part.endswith('_in') else 0.0)
    if part == 'crown':
        if p.z - (HZ - 0.045) < 0.025: return ('ramp', 'anilT', 0.2)
        return ('ramp', 'azul', 0.0)
    if part.startswith('pompom'): return ('ramp', ['enc', 'ouro', 'verde'][int(part[-1])], 0.2)
    if part == 'frame':   # rim with 8 painted jingles (platinelas)
        return ('ramp', 'ouroL', 0.2) if (x // 2) % 3 == 0 else ('ramp', 'ouro', 0.0)
    if part == 'skin':
        if (p - PAND_C).length > PAND_R * 0.86: return ('ramp', 'ouro', 0.0)
        return ('flat', 'cal') if (x + y) % 6 else ('flat', 'calQ')   # flat: the two skins see each other, AO would grey them
    if part == 'torso':
        z = p.z
        if z > 1.088: return ('ramp', 'ouro', -0.4)
        if 0.79 < z < 0.86: return ('ramp', 'verde', 0.0)                                   # sash
        if z < 0.79:   # short trousers start at the waist: red with cal dots
            return ('flat', 'cal') if ((x + 2 * y) % 7 == 0) else ('ramp', 'enc', 0.0)
        u = (math.atan2(p.y, p.x) + math.pi) / (2 * math.pi) * 16
        return ('ramp', 'enc', 0.0) if (u % 1.0) < 0.28 else ('ramp', 'ouro', 0.0)          # yellow shirt, red vertical stripes
    if part.startswith('arm'):
        S = part[3]; wr = V(*P0['hand' + S])
        if p.z < wr.z + 0.045: return ('ramp', 'cal', 0.0)
        u = (math.atan2(p.y, p.x - wr.x) + math.pi) / (2 * math.pi) * 8
        return ('ramp', 'enc', 0.0) if (u % 1.0) < 0.3 else ('ramp', 'ouro', 0.0)
    if part.startswith('leg'):
        kz = P0['shinL'][2]
        if p.z > kz - 0.01: return ('flat', 'cal') if ((x + 2 * y) % 7 == 0) else ('ramp', 'enc', 0.0)   # wide short trousers
        return ('ramp', 'cal', 0.0) if int(p.z / 0.045) % 2 else ('ramp', 'enc', -0.2)                  # striped socks
    if part == 'foot': return ('ramp', 'breu', 0.2) if p.z > 0.022 else ('ramp', 'sola', 0)
    if part == 'hand': return ('ramp', 'pele', 0.0)
    return None
