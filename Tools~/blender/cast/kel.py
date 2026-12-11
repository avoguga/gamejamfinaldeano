# KEL, 10 years old, the neighbour who copies Biluca (PERSONAGENS_REF 5.3: a child playing Lira). Built by person.py.
# Ficha AbreARoda/ideias/v4/cast/kel.md: 3 heads, trapeze green dress (hem rosa + ouro, cal collar), WIDE flat straw hat (the
# only wide flat brim of the cast) with a red band and 2 long ribbons (red, gold) to the waist, two hair puffs, sandals, U lira.
# (The cardboard Guerreiro hat is the end-of-game variant: not in this file yet.)
import math
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame
from person import V, HS, hz, HSC, P0, lerp

HEM = ['verde'] * 7
C = {'lean': True, 'widths': (0.92, 0.95, 1.0), 'belly': 1.1, 'leg': 1.15, 'arm': 1.08, 'hand': 1.3, 'foot': 1.1,
     'height': 0.67, 'width': 0.80, 'head': 1.33, 'jaw': 0.95, 'nose': 0.8,
     'skirt': {'cols': HEM, 'zt': 0.98, 'zb': 0.52, 'rt': 0.20, 'rb': 0.33, 'tip': 0.0, 'alt': 1.0},
     'ink': 'verde', 'bg': '#1F3B32'}
FACE = {'skin': 'pele', 'hair': 'long', 'hairc': 'cabelo', 'brow': 'breu', 'kid': True, 'cheeks': 'rosaChita'}

HZ = P0['hat'][2]
VAR = 'kel'
def setup(name):
    global VAR
    VAR = name

def cardboard_hat():
    """end-of-game variant (ficha): a Guerreiro hat she made herself - yellow card, crooked towers, marker mirrors, tape"""
    k = Kit(); b = 'hat'; z0 = HZ - 0.04
    r0 = k.ring(V(0, 0, z0), 8, 0.15, 0.155, b); r1 = k.ring(V(0, 0, z0 + 0.07), 8, 0.155, 0.16, b)
    k.bridge(r0, r1, 'corpo', 'cband')
    for cx, hgt, w, tilt in ((0.0, 0.30, 0.085, 0.03), (-0.11, 0.21, 0.05, -0.04), (0.11, 0.20, 0.05, 0.05)):   # a bit crooked
        y0 = -0.158 + abs(cx) * 0.3
        pts = [V(cx - w, y0, z0 + 0.05), V(cx + w, y0, z0 + 0.05), V(cx + w + tilt * 0.5, y0, z0 + hgt * 0.72), V(cx + tilt, y0, z0 + hgt), V(cx - w + tilt * 0.5, y0, z0 + hgt * 0.72)]
        F = [k.v(p, b) for p in pts]; Bk = [k.v(p + V(0, 0.01, 0), b) for p in pts]
        k.fo(tuple(F), 'corpo', 'card', V(0, -1, 0), smooth=False); k.fo(tuple(Bk), 'corpo', 'cardback', V(0, 1, 0), smooth=False)
    return k

def props():
    out = []
    if VAR == 'kel_papelao':
        out.append((cardboard_hat(), 'hat_papelao', 'hat'))
        return out + [p for p in _props_common()]
    k = Kit(); b = 'hat'; z0 = HZ - 0.02
    top = k.ring(V(0, 0, z0), 8, 0.36, 0.36, b); inn = k.ring(V(0, 0, z0), 8, 0.15, 0.155, b)
    f = [k.fo((top[i], top[(i + 1) % 8], inn[(i + 1) % 8], inn[i]), 'corpo', 'brim', V(0, 0, 1)) for i in range(8)]
    k.double(f, 0.006)
    k.loft([((0, 0, z0 - 0.01), 0.155, 0.16, b, {'n': 6}), ((0, 0.005, z0 + 0.10), 0.135, 0.14, b, {'n': 6})], 'corpo', 'crown', cap1='flat')
    out.append((k, 'hat_palha', 'hat'))
    return out + _props_common()

def _props_common():
    out = []
    pf = Kit(); hb = 'head'   # two hair puffs at the sides, under the brim
    for sg in (-1, 1):
        c = HS(sg * 0.118, 0.03, 1.47)
        pf.loft([(c + V(sg * -0.03, 0, 0), 0.05, 0.05, hb, {'n': 5, 'up': (0, 0, 1)}), (c + V(sg * 0.04, 0, 0), 0.06, 0.06, hb, {'n': 5, 'up': (0, 0, 1)})],
                'corpo', 'puff', cap1=c + V(sg * 0.08, 0, 0))
    out.append((pf, 'cabelo_puffs', 'head'))
    t = Kit(); p = V(*P0['itemPivot']) + V(0.0, -0.03, 0.02); b = 'item'
    def horn(sg):
        pts = [p + V(sg * 0.05, 0, 0.0), p + V(sg * 0.075, 0, 0.17)]
        t.loft([(q, 0.013, 0.013, b, {'n': 4, 'up': (0, -1, 0)}) for q in pts], 'corpo', 'lira', cap1=p + V(sg * 0.08, 0, 0.19))
    horn(-1); horn(1)
    t.box(p + V(0, 0, 0.005), (0.10, 0.025, 0.025), b, 'corpo', 'lira')
    q = [t.v(p + V(x, -0.002, z), b) for x, z in ((-0.045, 0.02), (0.045, 0.02), (0.06, 0.16), (-0.06, 0.16))]
    t.fo(tuple(q), 'corpo', 'cordas', V(0, -1, 0), smooth=False); t.fo(tuple(q[::-1]), 'corpo', 'cordas', V(0, 1, 0), smooth=False)
    out.append((t, 'item_lira', 'item'))
    return out

def ribbons():   # 2 long hat ribbons (red, gold) down to the waist, from the band at the back-right
    out = []
    if VAR == 'kel_papelao':   # crepe-paper streamers taped to the back of the cardboard hat
        for i, (x, c) in enumerate(((-0.05, 'enc'), (0.05, 'ouro'))):
            pos = V(x, 0.15, HZ + 0.0); col = lp.PAL[c].lower()
            out.append(('ribbon_%02d' % i, pos, 'hat', {'len': 0.42, 'width': 0.06, 'colors': [col] * 4, 'stiff': 0, 'dir': [0, -1, 0]}, V(0, 1, 0)))
        return out
    for i, (a, c) in enumerate(((60, 'enc'), (80, 'ouro'))):
        pos = V(math.cos(math.radians(a)) * 0.165, math.sin(math.radians(a)) * 0.165, HZ + 0.02); col = lp.PAL[c].lower()
        out.append(('ribbon_%02d' % i, pos, 'hat', {'len': 0.45, 'width': 0.055, 'colors': [col] * 4, 'stiff': 0, 'dir': [0, -1, 0]}, V(pos.x, pos.y, 0)))
    return out

def uv_scale(p):
    if p.startswith('brim'): return 0.8
    return 1.0

def paint(part, p, n, ao, x, y):
    if part == 'card':   # yellow card, marker-drawn mirrors (2x2 white on the even grid, blue outline), red crayon dashes
        h = p.z - (HZ - 0.04)
        if (x + 2 * y) % 9 == 0: return ('flat', 'enc')
        if 0.09 < h < 0.20 and (x // 2) % 3 == 0 and (y // 2) % 3 == 0: return ('flat', 'espelho')
        if 0.09 < h < 0.20 and (x // 2) % 3 == 1 and (y // 2) % 3 == 0: return ('flat', 'azul')
        return ('ramp', 'ouro', 0.0)
    if part == 'cardback':   # painted back too (lead): same yellow card, crayon zigzag and a red star
        if (x + y) % 6 == 0 or (x - y) % 6 == 0: return ('flat', 'azul')
        if (x // 2 + y // 2) % 7 == 0: return ('flat', 'enc')
        return ('abs', 'ouro', 1.0)
    if part == 'cband': return ('ramp', 'enc', 0.0) if (x // 3) % 2 else ('ramp', 'ouro', 0.0)
    if part.startswith('brim'): return ('ramp', 'calQ', -0.4 if part.endswith('_in') else 0.0) if (x + y) % 5 else ('ramp', 'areia', 0.0)
    if part == 'crown':
        if p.z - (HZ - 0.02) < 0.05: return ('ramp', 'enc', 0.0)          # red band
        return ('ramp', 'areia', 0.0)
    if part == 'puff': return ('ramp', 'cabelo', 0.3)
    if part == 'lira': return ('ramp', 'ouro', 0.3)
    if part == 'cordas': return ('flat', 'ouroL') if x % 3 == 0 else ('ramp', 'ouroS', 0.0)
    if part.startswith('skirt_'):
        if part.endswith('_in'): return ('ramp', 'verde', -0.9)
        if p.z < 0.55: return ('ramp', 'rosa', 0.0)                        # hem: ribbon (rosa)
        if p.z < 0.575: return ('ramp', 'ouro', 0.0)                       # and galloon (ouro)
        return ('ramp', 'verde', 0.0)
    if part == 'torso':
        if p.z > 1.07: return ('ramp', 'cal', 0.0)                         # collar
        return ('ramp', 'verde', 0.0)
    if part.startswith('arm'):
        S = part[3]; sh = V(*P0['uArm' + S])
        if p.z > sh.z - 0.07: return ('ramp', 'verde', 0.0)
        return ('ramp', 'pele', 0.0)
    if part.startswith('leg'): return ('ramp', 'pele', 0.0)
    if part == 'foot': return ('ramp', 'breu', 0.2) if p.z > 0.022 else ('ramp', 'sola', 0)
    if part == 'hand': return ('ramp', 'pele', 0.0)
    return None
