# LEVANTA, BOI! povo (crowd) variants, rebuilt by MODELADOR with the cast craft (4 heads, tapered torso, faces, hands),
# keeping the crowd contract (ActorRig Kind.Povo / VaryCrowd, from unity-assets' crowd_variants.py):
#   nodes body, armL, armR (palm pivots at the shoulder; RIGID MeshFilters, no skin) + 0..n optional hat_* (ActorRig shows 0 or 1);
#   material M_crowd_vc = white 4x4 x vertex colour; TEXCOORD_1 = (ink 12/255, 1 - role/255) (glTFast flips V);
#   roles: 0 skin, 1 shirt, 2 hair, 3 trousers/skirt, 4 hat/detail (recoloured per instance), 5 FIXED (eyes, straw, leather, cane...).
#   blender --background --factory-startup --python build_cast.py -- povo   (builds every povo_* variant)
import bpy, math, os, json, time
from mathutils import Vector, Matrix
import lp
from lp import Kit, frame

V = lambda *a: Vector(a)
INK = 12; FIX = 5
SKIN, SHIRT, HAIR, PANTS, HAT = 0, 1, 2, 3, 4
DEF = {SKIN: '#7A4A30', SHIRT: '#2457D6', HAIR: '#1D1838', PANTS: '#2E2A55', HAT: '#C21E3A'}

class PK(Kit):
    """Kit whose faces carry (role, hex colour) in 'mat' / 'part'"""
    def tag(self, f0, role, col=None):
        for f in self.F[f0:]: f['mat'] = role; f['part'] = col or DEF.get(role, '#FF00FF')

def loft(k, rings, role, col=None, cap0=None, cap1=None, n=6, up=None, phase=0.0):
    f0 = len(k.F); k.loft([(V(*c), rx, ry, 'x', {'n': n, 'up': up, 'phase': phase}) for c, rx, ry in rings], 'm', 'p', cap0=cap0, cap1=cap1, smooth=False)
    k.tag(f0, role, col)

def box(k, c, size, role, col=None, rot=None):
    f0 = len(k.F); k.box(V(*c), size, 'x', 'm', 'p', rot=rot); k.tag(f0, role, col)

def quad(k, pts, out, role, col=None):
    f0 = len(k.F); k.fo(tuple(k.v(V(*p), 'x') for p in pts), 'm', 'p', V(*out), smooth=False); k.tag(f0, role, col)

# ------------------------------------------------------------------ person parts (H = head top, s = width scale)
def head(k, cz, r, hair='short', fix_hair=None, moustache=None):
    """8-sided head centred at cz (radius r): face skin, hair cap on top/back, eyes, nose"""
    n = 6
    rings = [(V(0, 0.005, cz - r * 0.95), r * 0.55, r * 0.5), (V(0, 0.0, cz - r * 0.35), r * 0.98, r * 0.95), (V(0, 0.01, cz + r * 0.45), r * 1.0, r * 1.0)]
    f0 = len(k.F)
    k.loft([(c, rx, ry, 'x', {'n': n, 'phase': math.pi / 6}) for c, rx, ry in rings], 'm', 'p', cap0=V(0, 0.01, cz - r * 1.12), cap1=V(0, 0.02, cz + r * 1.08), smooth=False)
    hr, hc = (FIX, fix_hair) if fix_hair else (HAIR, None)
    for f in k.F[f0:]:
        c = k.centroid(f['v']); nn = lp.face_normal([k.V[i] for i in f['v']])
        isback = nn.y > 0.35; top = c.z > cz + r * 0.5
        if hair == 'bald': h = isback and cz - r * 0.3 < c.z < cz + r * 0.4
        elif hair == 'long': h = top or isback or (abs(nn.x) > 0.8 and c.z > cz - r * 0.6)
        else: h = top or (isback and c.z > cz - r * 0.45) or (abs(nn.x) > 0.85 and c.z > cz + r * 0.1)
        f['mat'], f['part'] = (hr, hc or DEF[HAIR]) if h else (SKIN, DEF[SKIN])
    y = -r * 0.99
    for s in (-1, 1):   # eyes: dark quads (fixed), reads as two dots at crowd distance
        quad(k, [(s * r * 0.38 - r * 0.11, y - 0.004, cz + 0.0), (s * r * 0.38 + r * 0.11, y - 0.004, cz + 0.0),
                 (s * r * 0.38 + r * 0.11, y - 0.004, cz + r * 0.26), (s * r * 0.38 - r * 0.11, y - 0.004, cz + r * 0.26)], (0, -1, 0), FIX, '#0E0B1F')
    quad(k, [(-r * 0.12, y, cz - r * 0.05), (r * 0.12, y, cz - r * 0.05), (0, y - r * 0.28, cz - r * 0.25)], (0, -1, 0.2), SKIN, None)   # nose
    if moustache: quad(k, [(-r * 0.4, y - 0.006, cz - r * 0.42), (r * 0.4, y - 0.006, cz - r * 0.42), (r * 0.3, y - 0.006, cz - r * 0.27), (-r * 0.3, y - 0.006, cz - r * 0.27)], (0, -1, 0), FIX, moustache)

def legs(k, hip, knee, ank, r, role=PANTS, col=None, shoe='#3A1E16', skirt=None, foot=1.0):
    for s in (-1, 1):
        x = s * r * 1.05
        if not skirt: loft(k, [((x, 0, hip), r * 1.15, r * 1.05), ((x, 0, knee), r * 0.95, r * 0.95), ((x, 0, ank + 0.03), r * 0.8, r * 0.8)], role, col, n=4, phase=math.pi / 4)
        else: loft(k, [((x, 0, knee), r * 0.7, r * 0.7), ((x, 0, ank + 0.03), r * 0.62, r * 0.62)], SKIN, n=4, phase=math.pi / 4)
        box(k, (x, -0.035 * foot, 0.035), (r * 1.5, 0.15 * foot, 0.07), FIX, shoe)

def torso(k, z0, z1, wa, sh, d, role=SHIRT, col=None, belly=1.0):
    loft(k, [((0, 0, z0), wa, d), ((0, 0, (z0 + z1) / 2), wa * 1.05 * belly, d * 1.05 * belly), ((0, 0, z1), sh, d * 0.95)],
         role, col, cap1=V(0, 0, z1 + 0.04))   # no bottom cap: hidden by the legs / skirt

def arm_kit(L, r, role=SHIRT, col=None, sleeve=0.5, hand=1.0):
    """arm hanging from the pivot (0,0,0) down to -L: sleeve (role) then skin, mitten hand"""
    k = PK()
    loft(k, [((0, 0, 0.03), r * 1.15, r * 1.15), ((0, 0, -L * sleeve), r, r)], role, col, n=4, phase=math.pi / 4, cap0=V(0, 0, 0.05))
    loft(k, [((0, 0, -L * sleeve), r * 0.85, r * 0.85), ((0, -0.005, -L + 0.02), r * 0.8, r * 0.8), ((0, -0.012, -L - 0.07 * hand), r * 1.1 * hand, r * 1.3 * hand)],
         SKIN, None, n=4, phase=math.pi / 4, cap1='flat')   # mitten: wrist then a wide flat-ended hand (no spike, no extra box)
    return k

# ------------------------------------------------------------------ variants: {node: (kit, pivot)}
def v_povo(lod=False):
    b = PK()
    if lod:   # ~60 tris: 4-sided everything
        loft(b, [((0, 0, 0.02), 0.15, 0.10), ((0, 0, 0.62), 0.15, 0.10)], PANTS, n=4, phase=math.pi / 4, cap0='flat')
        loft(b, [((0, 0, 0.62), 0.16, 0.11), ((0, 0, 1.05), 0.20, 0.12)], SHIRT, n=4, phase=math.pi / 4, cap1='flat')
        loft(b, [((0, 0, 1.08), 0.12, 0.12), ((0, 0, 1.40), 0.12, 0.12)], SKIN, n=4, phase=math.pi / 4, cap1='flat')
        for f in b.F[-8:]:
            if f['mat'] == SKIN and (b.centroid(f['v']).z > 1.35 or lp.face_normal([b.V[i] for i in f['v']]).y > 0.5): f['mat'], f['part'] = HAIR, DEF[HAIR]
        quad(b, [(-0.07, -0.125, 1.25), (0.07, -0.125, 1.25), (0.07, -0.125, 1.29), (-0.07, -0.125, 1.29)], (0, -1, 0), FIX, '#0E0B1F')
        arms = {}
        for nm, s in (('armL', -1), ('armR', 1)):
            k = PK(); loft(k, [((0, 0, 0.0), 0.045, 0.045), ((0, 0, -0.48), 0.04, 0.04)], SHIRT, n=4, cap1='flat'); arms[nm] = (k, (s * 0.16, 0, 1.0))   # touching the 4-sided torso (no gap at roda distance)
        hats = hats_adult(1.40, 0.12, lod=True)
        return dict(body=(b, (0, 0, 0)), **arms, **hats)
    legs(b, 0.64, 0.34, 0.0, 0.072)
    torso(b, 0.60, 1.04, 0.15, 0.20, 0.11)
    loft(b, [((0, 0, 1.02), 0.05, 0.05), ((0, 0, 1.10), 0.048, 0.048)], SKIN, n=4)
    head(b, 1.235, 0.15)
    arms = {nm: (arm_kit(0.46, 0.045), (s * 0.225, 0, 1.0)) for nm, s in (('armL', -1), ('armR', 1))}
    return dict(body=(b, (0, 0, 0)), **arms, **hats_adult(1.385, 0.15))

def hats_adult(top, r, lod=False):
    h = {}
    k = PK()   # cap with visor (role 4)
    loft(k, [((0, 0, top - 0.07), r * 1.05, r * 1.05), ((0, 0.01, top + 0.01), r * 0.9, r * 0.9)], HAT, n=4 if lod else 6, cap1=V(0, 0.01, top + 0.03))
    box(k, (0, -r * 1.2, top - 0.06), (r * 1.3, r * 0.9, 0.015), HAT); h['hat_bone'] = (k, (0, 0, 0))
    k = PK()   # headscarf (lenco) with a knot at the back
    loft(k, [((0, 0.01, top - 0.10), r * 1.06, r * 1.08), ((0, 0.01, top - 0.01), r * 0.95, r * 0.98)], HAT, n=4 if lod else 6, cap1=V(0, 0.02, top + 0.02))
    if not lod: box(k, (0, r * 1.1, top - 0.10), (0.06, 0.05, 0.06), HAT)
    h['hat_lenco'] = (k, (0, 0, 0))
    k = PK()   # straw hat (fixed colours)
    f0 = len(k.F); rr = k.ring(V(0, 0, top - 0.05), 6, r * 2.0, r * 2.0, 'x'); ri = k.ring(V(0, 0, top - 0.045), 6, r * 1.0, r * 1.0, 'x')
    for i in range(6):
        j = (i + 1) % 6; k.fo((rr[i], rr[j], ri[j], ri[i]), 'm', 'p', V(0, 0, 1), smooth=False); k.fo((rr[i], rr[j], ri[j], ri[i]), 'm', 'p', V(0, 0, -1), smooth=False)
    k.tag(f0, FIX, '#D8B868')
    loft(k, [((0, 0, top - 0.05), r * 1.0, r * 1.0), ((0, 0, top + 0.06), r * 0.82, r * 0.82)], HAT if not lod else FIX, '#C8A452' if lod else None, n=4 if lod else 6, cap1='flat')   # crown takes the instance colour (band reads)
    h['hat_palha'] = (k, (0, 0, 0))
    return h

def v_crianca():
    b = PK()
    legs(b, 0.40, 0.21, 0.0, 0.05, role=SKIN)
    loft(b, [((0, 0, 0.30), 0.11, 0.08), ((0, 0, 0.44), 0.12, 0.085)], PANTS, cap0='flat')           # shorts
    torso(b, 0.42, 0.70, 0.11, 0.13, 0.085, belly=1.08)
    head(b, 0.86, 0.145, hair='short')
    arms = {nm: (arm_kit(0.27, 0.033, sleeve=0.3, hand=0.75), (s * 0.15, 0, 0.68)) for nm, s in (('armL', -1), ('armR', 1))}
    h = hats_adult(1.0, 0.145)
    k = PK(); z0 = 0.95   # cardboard Guerreiro hat (kids only): band + 3 flat yellow towers with marker mirrors
    loft(k, [((0, 0, z0), 0.15, 0.155), ((0, 0, z0 + 0.05), 0.155, 0.16)], FIX, '#C21E3A')
    for cx, hg, w in ((0.0, 0.22, 0.07), (-0.09, 0.15, 0.045), (0.09, 0.15, 0.045)):
        y0 = -0.16 + abs(cx) * 0.3
        quad(k, [(cx - w, y0, z0 + 0.04), (cx + w, y0, z0 + 0.04), (cx + w, y0, z0 + hg * 0.75), (cx, y0, z0 + hg), (cx - w, y0, z0 + hg * 0.75)], (0, -1, 0), FIX, '#F2B822')
        quad(k, [(cx - w * 0.4, y0 - 0.002, z0 + hg * 0.45), (cx + w * 0.4, y0 - 0.002, z0 + hg * 0.45), (cx + w * 0.4, y0 - 0.002, z0 + hg * 0.6), (cx - w * 0.4, y0 - 0.002, z0 + hg * 0.6)], (0, -1, 0), FIX, '#F1E6CC')
    return dict(body=(b, (0, 0, 0)), **arms, hat_bone=h['hat_bone'], hat_palha=h['hat_palha'], hat_papelao=(k, (0, 0, 0)))

def v_idoso():
    b = PK()
    legs(b, 0.60, 0.32, 0.0, 0.068)
    torso(b, 0.56, 0.98, 0.15, 0.18, 0.11, belly=1.12)
    for f in b.F[-30:]: pass
    loft(b, [((0, -0.02, 0.96), 0.048, 0.048), ((0, -0.06, 1.04), 0.046, 0.046)], SKIN, n=4)
    head(b, 1.155, 0.14, hair='bald', fix_hair='#D9C4A3', moustache='#D9C4A3')
    # cane planted at the right side (fixed colour, on the body: the arm pivot rotates for the palm)
    loft(b, [((0.29, -0.10, 0.0), 0.014, 0.014), ((0.27, -0.08, 0.62), 0.014, 0.014)], FIX, '#5A3424', n=4)
    quad(b, [(0.27, -0.08, 0.62), (0.27, -0.08, 0.65), (0.27, -0.17, 0.65), (0.27, -0.17, 0.62)], (1, 0, 0), FIX, '#5A3424')
    # stoop: lean everything above the hips forward
    for i, v in enumerate(b.V):
        if v.z > 0.6: t = (v.z - 0.6); b.V[i] = V(v.x, v.y - t * 0.18, v.z - t * t * 0.08)
    arms = {nm: (arm_kit(0.42, 0.043), (s * 0.205, -0.065, 0.93)) for nm, s in (('armL', -1), ('armR', 1))}
    h = hats_adult(1.29, 0.14)
    for k_ in (h['hat_palha'][0],):
        for i, v in enumerate(k_.V): k_.V[i] = V(v.x, v.y - 0.12, v.z)
    return dict(body=(b, (0, 0, 0)), **arms, hat_palha=h['hat_palha'])

def v_leque():
    b = PK()
    loft(b, [((0, 0, 0.03), 0.27, 0.23), ((0, 0, 0.45), 0.21, 0.16), ((0, 0, 0.78), 0.15, 0.10)], PANTS, n=8, cap0='flat')   # long flared skirt
    for s in (-1, 1): box(b, (s * 0.07, -0.16, 0.02), (0.08, 0.10, 0.04), FIX, '#5C0F24')
    torso(b, 0.76, 1.08, 0.13, 0.18, 0.10)
    for f in b.F[-14:]: pass
    loft(b, [((0, 0, 1.06), 0.045, 0.045), ((0, 0, 1.13), 0.044, 0.044)], SKIN, n=4)
    head(b, 1.255, 0.14, hair='long')
    box(b, (0, 0.13, 1.21), (0.09, 0.08, 0.09), HAIR)                                                 # bun
    arms = {nm: (arm_kit(0.44, 0.04, sleeve=0.35), (s * 0.21, 0, 1.04)) for nm, s in (('armL', -1), ('armR', 1))}
    k = arms['armR'][0]   # paper fan in the right hand (fixed colours, pleated)
    for i in range(5):
        a0 = math.radians(-60 + i * 24); a1 = math.radians(-60 + (i + 1) * 24); c = V(0.0, -0.03, -0.50)
        quad(k, [c, c + V(math.sin(a0) * 0.16, -0.02, math.cos(a0) * 0.16), c + V(math.sin(a1) * 0.16, -0.02, math.cos(a1) * 0.16)], (0, -1, 0), FIX,
             ['#E8409A', '#F1E6CC', '#E8409A', '#F1E6CC', '#E8409A'][i])
    h = {}
    k = PK(); loft(k, [((0, 0.01, 1.17), 0.15, 0.155), ((0, 0.02, 1.35), 0.14, 0.145), ((0, 0.04, 1.42), 0.09, 0.10)], HAT, cap1='flat'); h['hat_lenco'] = (k, (0, 0, 0))
    k = PK(); c = V(0.11, -0.06, 1.36)
    for i in range(5):
        a = 2 * math.pi * i / 5; quad(k, [c, c + V(math.cos(a) * 0.045, -0.01, math.sin(a) * 0.045), c + V(math.cos(a + 1.2) * 0.045, -0.01, math.sin(a + 1.2) * 0.045)], (0, -1, 0), HAT)
    box(k, c + V(0, -0.012, 0), (0.02, 0.01, 0.02), FIX, '#F2B822'); h['hat_flor'] = (k, (0, 0, 0))
    return dict(body=(b, (0, 0, 0)), **arms, **h)

def v_vaqueiro():
    b = PK()
    legs(b, 0.62, 0.33, 0.0, 0.07, shoe='#5A3424')
    torso(b, 0.58, 1.03, 0.16, 0.21, 0.115, role=FIX, col='#8E4436')                                  # leather jacket
    quad(b, [(-0.03, -0.125, 0.62), (0.03, -0.125, 0.62), (0.03, -0.125, 1.0), (-0.03, -0.125, 1.0)], (0, -1, 0), SHIRT)      # shirt down the front
    quad(b, [(-0.15, -0.123, 0.60), (0.15, -0.123, 0.60), (0.15, -0.123, 0.64), (-0.15, -0.123, 0.64)], (0, -1, 0), FIX, '#3A1E16')   # belt
    loft(b, [((0, 0, 1.01), 0.05, 0.05), ((0, 0, 1.09), 0.048, 0.048)], SKIN, n=4)
    head(b, 1.225, 0.145)
    arms = {nm: (arm_kit(0.45, 0.046, role=FIX, col='#8E4436', sleeve=0.85), (s * 0.235, 0, 0.99)) for nm, s in (('armL', -1), ('armR', 1))}
    k = PK(); top = 1.37   # leather hat: half-moon brim turned up front and back (sertanejo), with a star
    f0 = len(k.F); rr = k.ring(V(0, 0, top - 0.03), 8, 0.24, 0.20, 'x'); ri = k.ring(V(0, 0, top - 0.02), 8, 0.15, 0.15, 'x')
    for i, v in enumerate(rr): k.V[v] = k.V[v] + V(0, 0, 0.07 * abs(math.sin(2 * math.pi * i / 8)))
    for i in range(8):
        j = (i + 1) % 8; k.fo((rr[i], rr[j], ri[j], ri[i]), 'm', 'p', V(0, 0, 1), smooth=False); k.fo((rr[i], rr[j], ri[j], ri[i]), 'm', 'p', V(0, 0, -1), smooth=False)
    k.tag(f0, FIX, '#5A3424')
    loft(k, [((0, 0, top - 0.03), 0.15, 0.15), ((0, 0, top + 0.10), 0.12, 0.12)], FIX, '#5A3424', cap1='flat')
    quad(k, [(-0.035, -0.20, top + 0.05), (0.035, -0.20, top + 0.05), (0, -0.21, top + 0.11)], (0, -1, 0), FIX, '#F2B822')
    return dict(body=(b, (0, 0, 0)), **arms, hat_couro=(k, (0, 0, 0)))

VARIANTS = {'povo': lambda: v_povo(), 'povo_lod1': lambda: v_povo(lod=True), 'povo_crianca': v_crianca, 'povo_idoso': v_idoso,
            'povo_leque': v_leque, 'povo_vaqueiro': v_vaqueiro}

# ------------------------------------------------------------------ export
KEY = V(-0.35, -0.55, 0.76).normalized()
def obj(name, kit, parent, pivot, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v - V(*pivot)) for v in kit.V], [], [f['v'] for f in kit.F])
    l0 = me.uv_layers.new(name='UVMap'); l1 = me.uv_layers.new(name='UVMap.001')
    ca = me.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER'); me.update()
    for p, f in zip(me.polygons, kit.F):
        lum = max(0.66, min(1.10, 0.84 + 0.26 * p.normal.dot(KEY)))
        c = lp.srgb(f['part']); r = f['mat']
        for li in p.loop_indices:
            l0.data[li].uv = (0.0, 0.0); l1.data[li].uv = (INK / 255.0, 1.0 - r / 255.0)
            ca.data[li].color_srgb = (c[0] * lum, c[1] * lum, c[2] * lum, 1.0)
        p.use_smooth = False
    me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); o.parent = parent; o.location = (0, 0, 0)
    return o

def build(B, OUT, PREV, only=None):
    t0 = time.time(); recs = []
    for name, fn in VARIANTS.items():
        if only and name not in only: continue
        lp.reset()
        white = lp.new_image('T_Branco4', 4, 4); white.pixels = [1.0] * 64; white.pack()
        mat = lp.material('M_crowd_vc', white, vcol=True)
        P = fn(); root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
        root['asset'] = name; root['kind'] = 'crowd'
        root['cloth'] = 'TEXCOORD_1.y*255: 0 skin, 1 clothes, 2 hair, 3 pants, 4 detail/hat, 5 fixed'; root['hats'] = 'show 0 or 1 of hat_*'
        parts = {}; objs = []
        for node, (kit, piv) in P.items():
            if node.startswith('arm'): kit.V = [v + V(*piv) for v in kit.V]
            e = bpy.data.objects.new(node, None); bpy.context.scene.collection.objects.link(e); e.parent = root; e.location = piv
            objs.append(obj(node + '_m0', kit, e, piv, mat)); parts[node] = kit.tris()
        hats = sorted(v for k, v in parts.items() if k.startswith('hat_'))
        vis = sum(v for k, v in parts.items() if not k.startswith('hat_')) + (hats[-1] if hats else 0)
        root['tris'] = vis
        bpy.context.view_layer.update()
        for o in bpy.data.objects: o.select_set(False)
        dst = os.path.join(OUT, name + '.glb'); lp.export_glb(dst)
        # preview: body + one hat
        show = [o for o in objs if not o.name.startswith('hat_')] + [o for o in objs if o.name.startswith('hat_')][:1]
        for o in objs:
            if o not in show: o.hide_render = True
        lp.render_sheet(os.path.join(PREV, name + '.png'), show, views=(0, 45, 90, 180), res=(160, 256))
        recs.append({'name': name, 'tris_visible': vis, 'parts': parts})
    print('BUILT', json.dumps({'povo': recs, 'seconds': round(time.time() - t0, 1)}))
