# ANIMADOR: gera Assets/_Project/Data/Import/anim.json (quadros assados, convencao Unity/glTFast).
#   blender --background --factory-startup --python Tools~/blender/anim/export.py
# 1) todos os passos do dance.json (protoF) convertidos para quadros por osso (mesma matematica do DancePlayer.ApplyChar),
#    para nada sumir enquanto os passos sao refeitos a mao;
# 2) por cima, os passos chaveados a mao (moves_*.py) com o mesmo id.
import sys, os, json, math
sys.path.insert(0, os.path.dirname(__file__))
import lib
from mathutils import Quaternion, Vector

DANCE = os.path.join(lib.ROOT, 'Assets', '_Project', 'Data', 'Import', 'dance.json')
OUT = os.path.join(lib.ROOT, 'Assets', '_Project', 'Data', 'Import', 'anim.json')

def uq(q):
    if q.w < 0: q = -q
    return [round(q.x, 4), round(q.y, 4), round(q.z, 4), round(q.w, 4)]

# ------------------------------------------------------------------ dance.json -> quadros (porte do DancePlayer)
def R(x, y, z):  # three.js XYZ -> Unity (DancePlayer.R)
    return Quaternion((1, 0, 0), x) @ Quaternion((0, 1, 0), -y) @ Quaternion((0, 0, 1), -z)

def ease(e, k):
    k = max(0.0, min(1.0, k))
    if e == 'step': return 0.0
    if e == 'outQuad': return 1 - (1 - k) * (1 - k)
    if e == 'inQuad': return k * k
    if e == 'inCubic': return k * k * k
    if e == 'outExpo': return 1.0 if k >= 1 else 1 - 2 ** (-10 * k)
    if e == 'inOutSine': return -(math.cos(math.pi * k) - 1) / 2
    if e == 'inOutQuad': return 2 * k * k if k < 0.5 else 1 - (-2 * k + 2) ** 2 / 2
    if e == 'outBack':
        c1 = 1.70158; c3 = c1 + 1
        return 1 + c3 * (k - 1) ** 3 + c1 * (k - 1) ** 2
    return k

def convert_dance(d, rest_item_u):
    keys = d['poseKeys']; neu = d['neutral']
    def resolve(o): return [o.get(k, neu.get(k, 0.0)) if o else neu.get(k, 0.0) for k in keys]
    poses = {k: resolve(v) for k, v in d['POSES'].items()}
    KI = {k: i for i, k in enumerate(keys)}
    A, B = d['DIM']['thigh'], d['DIM']['shin']
    out = {}
    for mid, m in d['MOVES'].items():
        ks = []
        for i, kd in enumerate(m['keys']):
            p = kd['p']
            ks.append((kd['t'], poses[p] if isinstance(p, str) else resolve(p), kd.get('e') or 'lin'))
        if not ks: continue
        ln = m.get('len', 1); loop = m.get('loop', False)
        spin = m.get('spin', []); tremble = m.get('tremble')
        n = int(round(ln * lib.FPB)) + (0 if loop else 1)
        tracks = {}
        def put(b, q, p=None):
            t = tracks.setdefault(b, {'r': [], 'p': []})
            t['r'] += uq(q); t['p'] += [round(v, 4) for v in (p or (0, 0, 0))]
        for f in range(n):
            lt = f / lib.FPB
            if loop: lt = lt % ln
            lt = max(0, min(ln, lt))
            i = 0
            while i < len(ks) - 1 and ks[i + 1][0] <= lt + 1e-9: i += 1
            a = ks[i]
            if loop and i == len(ks) - 1: bt, bp = ln, ks[0][1]
            elif i + 1 < len(ks): bt, bp = ks[i + 1][0], ks[i + 1][1]
            else: bt, bp = a[0], a[1]
            span = bt - a[0]; k = (lt - a[0]) / span if span > 1e-6 else 0
            e = ease(a[2], k)
            g = [pa + (pb - pa) * e for pa, pb in zip(a[1], bp)]
            if spin:
                s = 0
                for sp in spin:
                    if lt >= sp[0]: s = sp[1]
                g[KI['spin']] += s * math.pi * 2
            if tremble and tremble[0] < lt < tremble[1]:
                g[KI['fx']] += 0.02 if int(math.floor(lt * 24)) % 2 else -0.02
            V = lambda k: g[KI[k]]
            hy = V('hy'); D = max(0.2, A + B + min(0, hy))
            cosT = max(-1, min(1, (D * D - A * A - B * B) / (2 * A * B))); th = math.acos(cosT); phi = th * B / (A + B)
            put('body', R(0, V('spin'), 0), (-V('fx'), V('lift'), V('fz')))
            put('hips', R(V('hx'), V('hY'), V('hz')), (0, hy, 0))
            put('chest', R(V('cx'), V('cY'), V('cz'))); put('head', R(V('dx'), V('dY'), V('dz')))
            put('uArmL', R(V('aLx'), V('aLy'), V('aLz'))); put('fArmL', R(V('eL'), 0, 0))
            put('uArmR', R(V('aRx'), V('aRy'), V('aRz'))); put('fArmR', R(V('eR'), 0, 0))
            put('thighL', R(V('lLx') - phi, 0, V('lLz'))); put('shinL', R(V('kL') + th, 0, 0)); put('footL', R(V('fL') - (th - phi) * 0.6, 0, 0))
            put('thighR', R(V('lRx') - phi, 0, V('lRz'))); put('shinR', R(V('kR') + th, 0, 0)); put('footR', R(V('fR') - (th - phi) * 0.6, 0, 0))
            put('itemPivot', rest_item_u @ R(V('sw'), 0, 0) @ rest_item_u.inverted())
            put('hatPivot', R(V('hatX'), 0, V('hatZ')))
        bones = {}
        for b, t in tracks.items():
            e = {'r': t['r']}
            if any(abs(x) > 1e-4 for x in t['p']): e['p'] = t['p']
            bones[b] = e
        out[mid] = {'len': ln, 'fpb': lib.FPB, 'loop': loop, 'hold': m.get('hold', False), 'contact': m.get('contact', 0),
                    'legs': m.get('legs', 1), 'squash': False, 'expr': m.get('expr', []), 'n': n, 'bones': bones, 'src': 'dance.json'}
    return out

def main():
    d = json.load(open(DANCE, encoding='utf-8'))
    rig = lib.Rig(os.path.join(lib.CHARS, 'tonho.glb'), 'tonho')
    # repouso do itemPivot em Unity: glTF (x,y,z,w) -> (x,-y,-z,w); no Blender o glTF chega convertido (x, -z, y)
    rb = rig.rest['itemPivot']['rot']
    m = lib.C @ rb.to_matrix() @ lib.C.transposed(); rest_item_u = m.to_quaternion()
    person = convert_dance(d, rest_item_u)
    import moves_person
    hand = []
    for c in moves_person.CLIPS:
        person[c.id] = lib.bake(rig, c, lib.solve_person, lib.PERSON_BONES); person[c.id]['src'] = 'hand'; hand.append(c.id)
    import moves_boi
    brig = lib.Rig(os.path.join(lib.CHARS, 'boi.glb'), 'boi')
    boi = {}
    for c in moves_boi.CLIPS:
        boi[c.id] = lib.bake(brig, c, lib.solve_boi, lib.BOI_BONES); boi[c.id]['src'] = 'hand'; hand.append('boi/' + c.id)
    import moves_povo
    prig = lib.Rig(os.path.join(lib.CHARS, 'povo.glb'), 'povo')
    povo = {}
    for c in moves_povo.CLIPS:
        povo[c.id] = lib.bake(prig, c, lib.solve_povo, lib.POVO_BONES); povo[c.id]['src'] = 'hand'; hand.append('povo/' + c.id)
    doc = {
        '_source': 'Tools~/blender/anim (ANIMADOR): export.py; chaveados a mao: moves_*.py; o resto convertido do dance.json',
        'fpb': lib.FPB,
        'rigs': {
            'person': {'mirror': 'x', 'bones': lib.PERSON_BONES},
            'boi': {'mirror': 'z', 'bones': lib.BOI_BONES},
            'povo': {'mirror': 'x', 'bones': lib.POVO_BONES},
        },
        'clips': {'person': person, 'boi': boi, 'povo': povo},
    }
    s = json.dumps(doc, separators=(',', ':'))
    open(OUT, 'w', encoding='utf-8').write(s)
    print('ANIM', OUT, len(s) // 1024, 'KiB', 'person', len(person), 'hand', hand)

main()
