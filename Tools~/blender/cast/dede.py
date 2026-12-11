# SEU DEDE, the old miolo of the Boi with bad knees (PERSONAGENS_REF 5.3). Built by person.py.
# 4 heads with the head pushed forward and a curved back, knees bent, loose white (cal) suit with suspenders, short-brim felt hat,
# cane (bengala) on the item bone reaching the ground, and a FADED old Boi ribbon tied on the left wrist (the link to the past).
import math
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame
from person import V, HS, hz, HSC, P0, lerp

C = {'lean': True, 'widths': (0.98, 1.0, 0.98), 'belly': 1.12, 'leg': 1.12, 'arm': 1.08, 'hand': 1.3, 'foot': 1.15, 'trouser': 1.3, 'sleeve': 1.15,
     'height': 0.97, 'head': 1.0, 'stoop': 0.0, 'head_fwd': 0.0,   # ficha: bind ERECT (the ~20 deg curve is animador's base pose)
     'nose': 1.3, 'ears': 1.15,
     'ink': 'cal', 'bg': '#D9C4A3'}
FACE = {'skin': 'pele', 'hair': 'short', 'hairc': 'calQ', 'brow': 'calQ', 'old': True, 'moustache': 'calQ', 'wrinkles': True}

HZ = P0['hat'][2]
def props():
    out = []
    k = Kit(); b = 'hat'; z0 = HZ - 0.06
    k.loft([((0, 0, z0), 0.135, 0.14, b, {'n': 8}), ((0, 0.005, z0 + 0.09), 0.125, 0.13, b, {'n': 8}), ((0, 0.01, z0 + 0.12), 0.095, 0.10, b, {'n': 8})],
           'corpo', 'crown', cap1=V(0, 0.01, z0 + 0.105))     # pinched (dented) top
    top = k.ring(V(0, 0, z0 + 0.005), 8, 0.215, 0.22, b); inn = k.ring(V(0, 0, z0 + 0.005), 8, 0.13, 0.135, b)
    f = []
    for i in range(8):
        j = (i + 1) % 8; f.append(k.fo((top[i], top[j], inn[j], inn[i]), 'corpo', 'brim', V(0, 0, 1)))
    k.double(f, 0.006)
    out.append((k, 'hat_feltro', 'hat'))
    # cane: from the right hand down to the floor, with a crook
    c = Kit(); p = V(*P0['itemPivot']); bt = V(p.x + 0.03, p.y - 0.10, 0.0); bb = 'item'
    d = (bt - p).normalized(); ax, ay = frame(d, V(1, 0, 0))
    r0 = [c.v(p + (ax * math.cos(a) + ay * math.sin(a)) * 0.016, bb) for a in (0, 2.1, 4.2)]
    r1 = [c.v(bt + (ax * math.cos(a) + ay * math.sin(a)) * 0.014, bb) for a in (0, 2.1, 4.2)]
    c.bridge(r0, r1, 'corpo', 'cane', smooth=False); c.cap(r1, 'corpo', 'cane', smooth=False)
    hk = [p, p + V(0, 0, 0.06), p + V(0, -0.05, 0.085), p + V(0, -0.09, 0.06)]
    c.loft([(q, 0.016, 0.016, bb, {'n': 4, 'up': (1, 0, 0)}) for q in hk], 'corpo', 'cane', cap1=p + V(0, -0.095, 0.045))
    out.append((c, 'item_bengala', 'item'))
    return out

def ribbons():   # the faded Boi ribbon on the left wrist
    pos = V(*P0['handL']) + V(0, -0.01, 0.05); col = ['#d07a86'] * 4   # faded pink ribbon (ficha)
    return [('ribbon_00', pos, 'fArmL', {'len': 0.22, 'width': 0.05, 'colors': col, 'stiff': 0, 'dir': [0, -1, 0]}, V(-1, 0, 0))]

def uv_scale(p):
    if p in ('cane',): return 0.6
    if p.startswith('brim') and p.endswith('_in'): return 0.4
    return 1.0

def paint(part, p, n, ao, x, y):
    if part == 'crown':
        if p.z - (HZ - 0.06) < 0.03: return ('ramp', 'peleS', 0.0)       # dark band
        return ('ramp', 'marrom', 0.0)
    if part.startswith('brim'): return ('ramp', 'marrom', -0.5 if part.endswith('_in') else 0.0)
    if part == 'cane': return ('ramp', 'marrom', 0.3 if y % 4 else -0.4)
    if part == 'torso':
        z = p.z
        if z > 1.08: return ('ramp', 'cal', 0.0)
        if abs(abs(p.x) - 0.075) < 0.012 and n.y < -0.2: return ('ramp', 'marrom', 0.0)     # suspenders (front)
        if abs(abs(p.x) - 0.05) < 0.012 and n.y > 0.2: return ('ramp', 'marrom', 0.0)      # suspenders (back, crossing)
        if n.y < -0.5 and abs(p.x) < 0.01 and z > 0.85 and (y % 4 == 0): return ('flat', 'marrom')   # shirt buttons
        return ('ramp', 'cal', -0.2 if 0.80 < z < 0.84 else 0.0)
    if part.startswith('arm'):
        S = part[3]; wr = V(*P0['hand' + S])
        if S == 'L' and wr.z + 0.03 < p.z < wr.z + 0.07: return ('flat', '#D07A86')   # the faded ribbon knot
        return ('ramp', 'cal', -0.3 if (p.z % 0.08) < 0.012 else 0.0)                  # loose cloth creases
    if part.startswith('leg'): return ('ramp', 'cal', -0.3 if (p.z % 0.1) < 0.012 else 0.0)
    if part == 'foot': return ('ramp', 'sola', 0) if p.z < 0.024 else ('ramp', 'breu', 0.2)   # SAME dark shoes as the brincante under the Boi
    if part == 'hand': return ('ramp', 'pele', 0.0)
    return None
