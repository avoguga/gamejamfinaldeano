# ANIMADOR: biblioteca de autoria de animacao (Blender 5.1, headless).
# Poses semanticas -> FK/IK proprio (mathutils) -> empties do .glb (previa) e quadros "assados" para a Unity.
#
# Espaco "alinhado": eixos do modelo no repouso (Blender: X = lado dos ossos R, -X = lado L, -Y = frente, +Z = cima).
# Para cada osso guardamos D (delta de rotacao no espaco alinhado do pai) e off (deslocamento no espaco alinhado do pai):
#   A_osso = A_pai * D           pos_osso = pos_pai + A_pai * (rel_repouso + off)
# A Unity reconstroi a rotacao local com local = inv(Wrest_pai) * D * Wrest_osso, entao o mesmo dado serve para o rig
# rigido atual (repouso = identidade) e para um rig com skin cujos ossos tenham outra orientacao de repouso.
import bpy, math, json, os
from mathutils import Vector, Quaternion, Matrix

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
CHARS = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Models', 'Characters')
RAD = math.radians
FPB = 6   # quadros por batida: 12 fps a 120 bpm (PSX em degraus)

def qx(a): return Quaternion((1, 0, 0), RAD(a))
def qy(a): return Quaternion((0, 1, 0), RAD(a))
def qz(a): return Quaternion((0, 0, 1), RAD(a))
QI = Quaternion()

# ------------------------------------------------------------------ easing
def ease(name, k):
    k = max(0.0, min(1.0, k))
    if name == 'step': return 0.0
    if name == 'hold': return 0.0
    if name == 'in': return k * k
    if name == 'in3': return k * k * k
    if name == 'out': return 1 - (1 - k) ** 2
    if name == 'out3': return 1 - (1 - k) ** 3
    if name == 'io': return k * k * (3 - 2 * k)
    if name == 'snap': return 1 - (1 - k) ** 4          # chega rapido e assenta
    if name == 'back':                                 # passa do ponto e volta
        c1 = 1.70158; c3 = c1 + 1
        return 1 + c3 * (k - 1) ** 3 + c1 * (k - 1) ** 2
    return k

# ------------------------------------------------------------------ rig
class Rig:
    def __init__(self, glb, root_name):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=glb)
        self.obj = {o.name: o for o in bpy.data.objects}
        self.root = self.obj[root_name]
        bpy.context.view_layer.update()
        self.rest = {}
        self.arm = next((o for o in bpy.data.objects if o.type == 'ARMATURE'), None)
        if self.arm:   # modelo com skin (modelador): ossos do Armature, repouso em espaco do armature
            for bn in self.arm.data.bones:
                pb = self.arm.pose.bones[bn.name]; pb.rotation_mode = 'QUATERNION'
                self.rest[bn.name] = dict(loc=Vector(), rot=Quaternion(), scl=Vector((1, 1, 1)), wpos=bn.head_local.copy(),
                                          wrot=bn.matrix_local.to_quaternion(), parent=bn.parent.name if bn.parent else None, bone=True)
            return
        for n, o in self.obj.items():
            if o.type != 'EMPTY' and not n.startswith('ribbon'): continue
            o.rotation_mode = 'QUATERNION'
            self.rest[n] = dict(loc=o.location.copy(), rot=o.rotation_quaternion.copy(), scl=o.scale.copy(),
                                wpos=o.matrix_world.translation.copy(), wrot=o.matrix_world.to_quaternion(),
                                parent=o.parent.name if o.parent else None)

    def blade(self):
        """Direcao da lamina no repouso (espaco alinhado): vertice mais longe do pivo entre as malhas da espada."""
        if hasattr(self, '_blade'): return self._blade
        piv = self.rest['itemPivot']['wpos'] if 'itemPivot' in self.rest else Vector()
        best, bd = None, 0
        for o in bpy.data.objects:
            if o.type != 'MESH': continue
            pn = o.parent_bone if o.parent_type == 'BONE' else (o.parent.name if o.parent else '')
            if not (pn in ('item', 'itemPivot') or o.name.startswith('item')): continue
            for v in o.data.vertices:
                w = o.matrix_world @ v.co; d = (w - piv).length
                if d > bd: bd, best = d, w
        self._blade = (best - piv).normalized() if best is not None else self.rest['itemPivot']['wrot'] @ Vector((0, 0, -1))
        return self._blade

    def has(self, n): return n in self.rest
    def parent(self, n): return self.rest[n]['parent']
    def rel(self, n):
        p = self.parent(n)
        return self.rest[n]['wpos'] - (self.rest[p]['wpos'] if p else Vector())

    def lowest(self, D, off, scl=None):
        """z minimo (mundo) das malhas visiveis na pose dada (ignora as tiras *_strip, que viram verlet)."""
        self.write(D, off, scl); bpy.context.view_layer.update()
        z = 1e9
        for o in bpy.data.objects:
            if o.type != 'MESH' or o.name.endswith('_strip') or '_strip' in o.name: continue
            mw = o.matrix_world
            for v in o.data.vertices: z = min(z, (mw @ v.co).z)
        return z

    def write(self, D, off, scl=None):
        """D/off por osso (espaco alinhado) -> empties do Blender (para a previa)."""
        if self.arm:
            for n, r in self.rest.items():
                pb = self.arm.pose.bones[n]; wb = r['wrot']
                pb.rotation_quaternion = wb.inverted() @ D.get(n, QI) @ wb
                pb.location = wb.inverted() @ off.get(n, Vector())
                sc = (scl or {}).get(n)
                if sc:
                    m = wb.to_matrix()   # eixo do osso que mais se alinha a cada eixo alinhado
                    v = [1.0, 1.0, 1.0]
                    for ax in range(3):
                        col = [abs(m[ax][k]) for k in range(3)]; v[col.index(max(col))] = sc[ax]
                    pb.scale = Vector(v)
                else: pb.scale = Vector((1, 1, 1))
            bpy.context.view_layer.update(); return
        for n, r in self.rest.items():
            p = r['parent']
            ip = self.rest[p]['wrot'].inverted() if p in self.rest else QI
            d = D.get(n, QI); o = off.get(n, Vector())
            ob = self.obj[n]
            ob.rotation_quaternion = ip @ d @ r['wrot']
            ob.location = r['loc'] + ip @ o
            s = (scl or {}).get(n)
            ob.scale = Vector((r['scl'].x * s[0], r['scl'].y * s[1], r['scl'].z * s[2])) if s else r['scl']
        bpy.context.view_layer.update()

# ------------------------------------------------------------------ personagem (Tonho, mascarados, Zefa...)
PERSON_BONES = ['body', 'hips', 'chest', 'head', 'hatPivot', 'uArmL', 'fArmL', 'handL', 'uArmR', 'fArmR', 'handR', 'itemPivot',
                'item', 'thighL', 'shinL', 'footL', 'thighR', 'shinR', 'footR']
THIGH, SHIN = 0.29, 0.27

def side_sign(s): return -1.0 if s == 'L' else 1.0   # X do lado

def limb_dir(raise_, az, out):
    r, a = RAD(raise_), RAD(az)
    return Vector((out * math.sin(r) * math.sin(a), -math.sin(r) * math.cos(a), -math.cos(r))).normalized()

def swing(frm, to):
    if (frm + to).length < 1e-4: return Quaternion((0, 1, 0), math.pi)
    return frm.rotation_difference(to)

def frame_quat(bone_dir, pole):
    """Rotacao cujo -Z aponta para bone_dir e cujo -Y fica do lado de pole (joelho/cotovelo para pole)."""
    z = -bone_dir.normalized()
    yap = -pole
    x = yap.cross(z)
    if x.length < 1e-5: x = Vector((1, 0, 0))
    x.normalize(); y = z.cross(x)
    return Matrix((x, y, z)).transposed().to_quaternion()

# chaves semanticas (todas numericas, interpolaveis); faltando = 0
# root: rx ry rz (m; rx = para o lado R, rz = frente), ryaw (graus, + = vira para a esquerda vista de cima / para o lado L)
# hips: hx hy hz (m, hy<0 agacha), hfwd hside htw (graus; side + = inclina para o lado L; tw + = gira para o lado L)
# chest: cfwd cside ctw | head: dfwd dside dtw
# braco s in L/R: <s>raise <s>az <s>tw <s>elb (+ dobra o cotovelo para a frente) <s>wfwd <s>wside (punho)
# perna s: <s>fx <s>fy <s>fz (tornozelo relativo ao repouso, espaco do root; fx + = para fora), <s>pitch (+ = ponta para baixo),
#          <s>fyaw (+ = ponta para fora), <s>knee (abre o joelho para fora, graus)
# chapeu: hatfwd hatside | espada (itemPivot): swfwd swside swtw | escalas: sqy (corpo, 1 = normal), swlen (lamina)
LEG0 = THIGH + SHIN   # perna do rig chibi, para a qual as distancias foram chaveadas
SCALED = ('rx', 'ry', 'rz', 'hx', 'hy', 'hz', 'Lfx', 'Lfy', 'Lfz', 'Rfx', 'Rfy', 'Rfz')
def solve_person(rig, P):
    # distancias escalam com o comprimento da perna do modelo (o Tonho de 4 cabecas tem perna mais longa)
    ls = (rig.rel('shinL').length + rig.rel('footL').length) / LEG0
    if abs(ls - 1) > 1e-3: P = {k: (v * ls if k in SCALED else v) for k, v in P.items()}
    g = lambda k, d=0.0: P.get(k, d)
    D, off, scl = {}, {}, {}
    A, pos = {}, {}

    def fk(n, d=QI, o=None):
        p = rig.parent(n)
        Ap = A.get(p, QI); pp = pos.get(p, rig.rest[p]['wpos'] if p in rig.rest else Vector())
        o = o if o is not None else Vector()
        D[n] = d; off[n] = o
        A[n] = Ap @ d
        pos[n] = pp + Ap @ (rig.rel(n) + o)

    # root (body): deslocamento e giro
    fk('body', qz(-g('ryaw')), Vector((g('rx'), -g('rz'), g('ry'))))
    if g('sqy', 1) != 1:
        sy = g('sqy', 1); sx = 1 / math.sqrt(sy); scl['body'] = (sx, sx, sy)
    # quadril: torcao primeiro, depois frente, depois lado
    fk('hips', qy(-g('hside')) @ qx(g('hfwd')) @ qz(-g('htw')), Vector((g('hx'), -g('hz'), g('hy'))))
    fk('chest', qy(-g('cside')) @ qx(g('cfwd')) @ qz(-g('ctw')))
    # cabeca "em bandeja" (PERSONAGENS_REF 2.1): com dlevel = 1 a cabeca fica nivelada no mundo (so segue o rumo do
    # peito); a pose da cabeca (dfwd/dside/dtw) vale relativa a esse nivel. dlevel < 1 deixa o tronco levar a cabeca.
    hd = qy(-g('dside')) @ qx(g('dfwd')) @ qz(-g('dtw'))
    lv = g('dlevel', 1.0)
    if lv > 0:
        f = A['chest'] @ Vector((0, -1, 0)); yaw = math.atan2(f.x, -f.y)
        Al = Quaternion((0, 0, 1), yaw) @ hd; Af = A['chest'] @ hd
        hd = A['chest'].inverted() @ Af.slerp(Al, min(1.0, lv))
    fk('head', hd)
    if rig.has('hatPivot'): fk('hatPivot', qy(-g('hatside')) @ qx(g('hatfwd')))
    for s in 'LR':
        out = side_sign(s)
        d = limb_dir(g(s + 'raise'), g(s + 'az'), out)
        sw = swing(Vector((0, 0, -1)), d)
        fk('uArm' + s, Quaternion(d, RAD(out * g(s + 'tw'))) @ sw)
        fk('fArm' + s, qx(-g(s + 'elb')))
        if rig.has('hand' + s): fk('hand' + s, qy(out * -g(s + 'wside')) @ qx(-g(s + 'wfwd')))
    if rig.has('itemPivot'):
        if g('swaim'):
            # mira da lamina no espaco do root: swp = 0 em pe, 90 a frente, 180 para baixo; swy + = para o lado R; swr = giro no eixo
            pr, yr = RAD(g('swp')), RAD(g('swy'))
            b = A['body'] @ Vector((math.sin(pr) * math.sin(yr), -math.sin(pr) * math.cos(yr), math.cos(pr)))
            r0 = rig.blade()
            Ab = Quaternion(b, RAD(g('swr'))) @ swing(r0, b)
            fk('itemPivot', A['handR' if rig.has('handR') else 'fArmR'].inverted() @ Ab)
        else:
            fk('itemPivot', qy(-g('swside')) @ qx(g('swfwd')) @ qz(-g('swtw')))
        if rig.has('item'):
            fk('item')
            if g('swlen', 1) != 1: scl['item'] = (1, 1, g('swlen', 1))
    # pernas: IK de 2 ossos para o tornozelo
    Ab = A['body']
    fwd = Ab @ Vector((0, -1, 0))
    for s in 'LR':
        out = side_sign(s)
        th, sh, ft = 'thigh' + s, 'shin' + s, 'foot' + s
        p = rig.parent(th)
        h = pos[p] + A[p] @ rig.rel(th)
        rest_ank = rig.rest[ft]['wpos'] - rig.rest['body']['wpos']
        t = pos['body'] + Ab @ (rest_ank + Vector((out * g(s + 'fx'), -g(s + 'fz'), g(s + 'fy'))))
        TA, TB = rig.rel(sh).length, rig.rel(ft).length   # comprimentos do proprio modelo (o Tonho novo tem 4 cabecas)
        v = t - h; L = v.length
        L = max(abs(TA - TB) + 0.02, min(L, (TA + TB) * 0.9995))
        vn = v.normalized(); t = h + vn * L
        pole = Quaternion((0, 0, 1), RAD(out * g(s + 'knee'))) @ fwd
        pp = pole - vn * pole.dot(vn)
        if pp.length < 1e-4: pp = fwd.copy()
        pp.normalize()
        ca = (TA ** 2 + L ** 2 - TB ** 2) / (2 * TA * L); al = math.acos(max(-1, min(1, ca)))
        tdir = vn * math.cos(al) + pp * math.sin(al)
        knee = h + tdir * TA
        sdir = (t - knee).normalized()
        At = frame_quat(tdir, pp); As = frame_quat(sdir, pp)
        Af = Ab @ qz(out * g(s + 'fyaw')) @ qx(g(s + 'pitch'))
        D[th] = A[p].inverted() @ At; off[th] = Vector(); A[th] = At; pos[th] = h
        D[sh] = At.inverted() @ As; off[sh] = Vector(); A[sh] = As; pos[sh] = knee
        D[ft] = As.inverted() @ Af; off[ft] = Vector(); A[ft] = Af; pos[ft] = t
    return D, off, scl, pos

# ------------------------------------------------------------------ espelho (alt = 1): troca L<->R e reflete em X
def mirror_name(n):
    if n.endswith('L') and n[:-1] + 'R' != n: return n[:-1] + 'R'
    if n.endswith('R'): return n[:-1] + 'L'
    return n

# ------------------------------------------------------------------ clipes: chaves -> quadros
class Clip:
    def __init__(self, cid, length, keys, loop=False, contact=0.0, legs=1.0, hold=False, expr=None, fpb=FPB, squash=False, rig='person', floor=False):
        self.floor = floor
        self.id, self.len, self.keys, self.loop, self.contact, self.legs, self.hold = cid, length, keys, loop, contact, legs, hold
        self.expr = expr or []; self.fpb = fpb; self.squash = squash; self.rig = rig

    def nframes(self): return int(round(self.len * self.fpb)) + (0 if self.loop else 1)

    def params_at(self, t):
        ks = self.keys
        if self.loop: t = t % self.len
        i = 0
        while i < len(ks) - 1 and ks[i + 1][0] <= t + 1e-9: i += 1
        ta, pa, ea = ks[i][0], ks[i][1], (ks[i][2] if len(ks[i]) > 2 else 'io')
        if i + 1 < len(ks): tb, pb = ks[i + 1][0], ks[i + 1][1]
        elif self.loop: tb, pb = self.len, ks[0][1]
        else: tb, pb = ta, pa
        k = (t - ta) / (tb - ta) if tb - ta > 1e-9 else 0
        e = ease(ea, k)
        out = {}
        for key in set(pa) | set(pb):
            a = pa.get(key, 1.0 if key in ('sqy', 'swlen', 'dlevel') else 0.0); b = pb.get(key, 1.0 if key in ('sqy', 'swlen', 'dlevel') else 0.0)
            out[key] = a + (b - a) * e
        return out

def pose(*parts, **kw):
    """Junta dicionarios de pose (os da direita sobrescrevem) + chaves avulsas."""
    o = {}
    for p in parts: o.update(p)
    o.update(kw)
    return o

# ------------------------------------------------------------------ conversao Blender -> Unity (glTFast)
# Blender (x, y, z) -> glTF (x, z, -y) -> Unity (-x, z, -y)
C = Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))
def to_unity_q(q):
    m = C @ q.to_matrix() @ C.transposed()
    u = m.to_quaternion()
    if u.w < 0: u = -u
    return [round(u.x, 4), round(u.y, 4), round(u.z, 4), round(u.w, 4)]
def to_unity_v(v):
    u = C @ v
    return [round(u.x, 4), round(u.y, 4), round(u.z, 4)]

def frame_pose(rig, clip, solver, f):
    """Pose do quadro f; com clip.floor o ponto mais baixo da malha nunca fica abaixo do chao (sobe o rig o necessario)."""
    P = clip.params_at(f / clip.fpb)
    D, off, scl, _ = solver(rig, P)
    if getattr(clip, 'floor', False):
        low = rig.lowest(D, off, scl)
        if low < 0:
            P = dict(P); P['by'] = P.get('by', 0.0) - low + 0.005
            D, off, scl, _ = solver(rig, P)
    return D, off, scl

def bake(rig, clip, solver, bones):
    """Quadros da clip em convencao Unity: {bone: {r:[...], p:[...]?, s:[...]?}}."""
    n = clip.nframes()
    tracks = {b: {'r': [], 'p': [], 's': []} for b in bones if rig.has(b)}
    for f in range(n):
        D, off, scl = frame_pose(rig, clip, solver, f)
        for b, tr in tracks.items():
            tr['r'] += to_unity_q(D.get(b, QI))
            tr['p'] += to_unity_v(off.get(b, Vector()))
            s = scl.get(b, (1, 1, 1))
            tr['s'] += [round(s[0], 4), round(s[2], 4), round(s[1], 4)]   # Blender (x,y,z) -> Unity (x,z,y) para escala
    out = {}
    for b, tr in tracks.items():
        e = {'r': tr['r']}
        if any(abs(x) > 1e-4 for x in tr['p']): e['p'] = tr['p']
        if any(abs(x - 1) > 1e-4 for x in tr['s']): e['s'] = tr['s']
        out[b] = e
    return {'len': clip.len, 'fpb': clip.fpb, 'loop': clip.loop, 'hold': clip.hold, 'contact': clip.contact, 'legs': clip.legs,
            'squash': clip.squash, 'expr': clip.expr, 'n': n, 'bones': out}

# ------------------------------------------------------------------ previa: render de folha de quadros
def setup_render(w=220, h=300, bg=(0.33, 0.31, 0.42, 1)):
    scn = bpy.context.scene
    scn.render.engine = 'BLENDER_EEVEE'
    try: scn.eevee.taa_render_samples = 1
    except Exception: pass
    scn.view_settings.view_transform = 'Standard'
    scn.render.resolution_x = w; scn.render.resolution_y = h
    scn.render.film_transparent = False
    if scn.world is None: scn.world = bpy.data.worlds.new('W')
    scn.world.use_nodes = True
    b = scn.world.node_tree.nodes.get('Background'); b.inputs[0].default_value = bg; b.inputs[1].default_value = 1.0
    sd = bpy.data.lights.new('sun', 'SUN'); sd.energy = 2.5; s = bpy.data.objects.new('sun', sd); scn.collection.objects.link(s)
    s.rotation_euler = (RAD(50), 0, RAD(-30))
    for m in bpy.data.materials:
        if m.node_tree:
            for nd in m.node_tree.nodes:
                if nd.type == 'TEX_IMAGE': nd.interpolation = 'Closest'
    for o in bpy.data.objects:
        if o.name.endswith('_strip') or '_strip' in o.name: o.hide_render = True
    # chao com grade (le o contato do pe)
    bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
    pl = bpy.context.active_object
    mat = bpy.data.materials.new('chao'); mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF'); bsdf.inputs[0].default_value = (0.2, 0.19, 0.24, 1)
    pl.data.materials.append(mat)
    cd = bpy.data.cameras.new('cam'); cam = bpy.data.objects.new('cam', cd); scn.collection.objects.link(cam); scn.camera = cam
    cd.type = 'ORTHO'; cd.ortho_scale = 2.6
    return scn, cam

VIEWS = {
    'side': (Vector((-6, 0, 1.0)), Vector((0, 0, 1.0))),     # perfil (lado L para a camera)
    'tq': (Vector((-4.2, -4.2, 2.2)), Vector((0, 0, 0.95))),  # 3/4 de frente
    'front': (Vector((0, -6, 1.0)), Vector((0, 0, 1.0))),
    'back': (Vector((0, 6, 1.6)), Vector((0, 0, 0.95))),
    'game': (Vector((2.0, 5.0, 3.4)), Vector((0, 0, 0.9))),   # camera do jogo: atras e acima
    'sideR': (Vector((6, 0, 1.0)), Vector((0, 0, 1.0))),
    'bside': (Vector((0.9, -8, 1.3)), Vector((0.9, 0, 1.3))),   # Boi de perfil (olha para +X)
    'bgF': (Vector((6.41, 9.84, 4.51)), Vector((0.5, 0, 0.9))),   # camera do duelo A: frente-esquerda do Boi (59 graus da frente, 17 de elevacao)
    'bgB': (Vector((-5.41, -9.84, 4.51)), Vector((0.5, 0, 0.9))),   # camera do duelo B (troca a cada 16 batidas): tras-direita (121 graus)
    'bq': (Vector((6.4, -5.0, 2.8)), Vector((0.9, 0, 1.1))),     # Boi 3/4 de frente
}

def shoot(scn, cam, view, path, ortho=2.6):
    loc, tgt = VIEWS[view]
    cam.data.ortho_scale = ortho
    cam.location = loc; cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    scn.render.filepath = path; bpy.ops.render.render(write_still=True)

# ------------------------------------------------------------------ Boi (olha para +X; lado L = +Y; brincante embaixo)
BOI_BONES = ['rig', 'body', 'neck', 'neck2', 'head', 'jaw', 'earL', 'earR', 'tailRibbon.012', 'skirtG',
             'dancer_thL', 'dancer_shL', 'dancer_ftL', 'dancer_thR', 'dancer_shR', 'dancer_ftR']

def brot(pitch=0, roll=0, yaw=0):
    """pitch + = focinho para baixo; roll + = lado L desce; yaw + = vira para o lado L."""
    return qz(yaw) @ qx(-roll) @ qy(pitch)

def ik2(h, t, la, lb, pole, rest_pole):
    v = t - h; L = max(abs(la - lb) + 0.02, min(v.length, (la + lb) * 0.9995))
    vn = v.normalized(); t = h + vn * L
    pp = pole - vn * pole.dot(vn)
    if pp.length < 1e-4: pp = pole.copy()
    pp.normalize()
    al = math.acos(max(-1, min(1, (la * la + L * L - lb * lb) / (2 * la * L))))
    tdir = vn * math.cos(al) + pp * math.sin(al); knee = h + tdir * la
    sdir = (t - knee).normalized()
    r0 = frame_quat(Vector((0, 0, -1)), rest_pole).inverted()
    return frame_quat(tdir, pp) @ r0, frame_quat(sdir, pp) @ r0, knee, t

# chaves do Boi:
# rig: bx by bz (m; bx frente, bz lado L), bpitch broll byaw, sqy (amassa o boi inteiro)
# body (corpo/armacao, relativo ao rig): tpitch troll tyaw | neck: npitch nyaw | neck2: n2pitch n2yaw | head: hpitch hyaw hroll
# jaw (graus, abre), ear (graus, orelhas sobem), tail (graus, rabo sobe), tailyaw
# saia: skopen (0..1 abre o sino), skpitch skroll (balanco atrasado)
# pes do brincante s in L/R: <s>x <s>y <s>z (frente, cima, fora) <s>pitch (ponta para baixo) <s>knee (abre o joelho)
def solve_boi(rig, P):
    g = lambda k, d=0.0: P.get(k, d)
    D, off, scl, A, pos = {}, {}, {}, {}, {}
    def fk(n, d=QI, o=None):
        p = rig.parent(n); Ap = A.get(p, QI); pp = pos.get(p, rig.rest[p]['wpos'] if p in rig.rest else Vector())
        o = o if o is not None else Vector()
        D[n] = d; off[n] = o; A[n] = Ap @ d; pos[n] = pp + Ap @ (rig.rel(n) + o)
    Rr = brot(g('bpitch'), g('broll'), g('byaw')); o = Vector((g('bx'), g('bz'), g('by')))
    if g('pivot'):   # gira em torno de um ponto a 'pivot' m de altura (quadril), nao do chao
        pv = Vector((0, 0, g('pivot'))); o = o + pv - Rr @ pv
    fk('rig', Rr, o)
    if g('sqy', 1) != 1:
        sy = g('sqy', 1); sx = 1 / math.sqrt(sy); scl['rig'] = (sx, sx, sy)
    fk('body', brot(g('tpitch'), g('troll'), g('tyaw')))
    fk('neck', brot(g('npitch'), 0, g('nyaw')))
    fk('neck2', brot(g('n2pitch'), 0, g('n2yaw')))
    fk('head', brot(g('hpitch'), g('hroll'), g('hyaw')))
    if rig.has('jaw'): fk('jaw', qy(g('jaw')))
    if rig.has('earL'): fk('earL', qx(g('ear'))); fk('earR', qx(-g('ear')))
    if rig.has('tailRibbon.012'): fk('tailRibbon.012', qz(g('tailyaw')) @ qy(g('tail')))
    if rig.has('skirtG'):
        o = g('skopen'); fk('skirtG', qx(-g('skroll')) @ qy(g('skpitch')), Vector((0, 0, 0.08 * o)))
        if o: scl['skirtG'] = (1 + 0.45 * o, 1 + 0.45 * o, 1 - 0.25 * o)
    Ar = A['rig']
    for s in 'LR':
        out = 1.0 if s == 'L' else -1.0
        th, sh, ft = 'dancer_th' + s, 'dancer_sh' + s, 'dancer_ft' + s
        if not rig.has(th): continue
        h = pos['rig'] + Ar @ rig.rel(th)
        rest_ank = rig.rest[ft]['wpos'] - rig.rest['rig']['wpos']
        t = pos['rig'] + Ar @ (rest_ank + Vector((g(s + 'x'), out * g(s + 'z'), g(s + 'y'))))
        # os pes do brincante pisam o chao: o quique/agachamento do boi (by < 0) nao afunda o pe; no pulo (by > 0) ele sobe junto
        # so no quique normal: deitado (rolagem >= 25 graus) ou ajoelhado (by <= -0,30) os pes ficam onde a pose mandou;
        # os pesos entram aos poucos (rolagem 25 -> 10 graus, by -0,30 -> -0,15) para nao estalar o joelho na troca
        wf = max(0.0, min(1.0, (25 - abs(g('broll'))) / 15)) * max(0.0, min(1.0, (g('by') + 0.30) / 0.15))
        if wf > 0: t.z = t.z + wf * max(0.0, rig.rest[ft]['wpos'].z + max(0.0, g(s + 'y')) - t.z)
        pole = Ar @ (Quaternion((0, 0, 1), RAD(out * g(s + 'knee'))) @ Vector((1, 0, 0)))
        At, As, knee, t = ik2(h, t, rig.rel(sh).length, rig.rel(ft).length, pole, Vector((1, 0, 0)))
        Af = Ar @ qy(g(s + 'pitch'))
        D[th] = Ar.inverted() @ At; off[th] = Vector(); A[th] = At; pos[th] = h
        D[sh] = At.inverted() @ As; off[sh] = Vector(); A[sh] = As; pos[sh] = knee
        D[ft] = As.inverted() @ Af; off[ft] = Vector(); A[ft] = Af; pos[ft] = t
    return D, off, scl, pos

# ------------------------------------------------------------------ Povo (body, armL, armR; sem cotovelo). Olha para -Y, L em -X.
POVO_BONES = ['body', 'armL', 'armR', 'hat_bone', 'hat_lenco', 'hat_palha']
# chaves: by (sobe), bx (lado, + = para L), lean (frente), roll (+ = inclina para o lado L), yaw, sqy; <s>raise <s>az <s>tw
# bracos e chapeus sao irmaos do body no .glb: herdam o movimento do corpo aqui (pivo do corpo no chao)
def solve_povo(rig, P):
    g = lambda k, d=0.0: P.get(k, d)
    D, off, scl, pos = {}, {}, {}, {}
    Rb = qz(g('yaw')) @ qy(-g('roll')) @ qx(g('lean'))
    bo = Vector((-g('bx'), 0, g('by')))
    sy = g('sqy', 1); sx = 1 / math.sqrt(sy)
    D['body'] = Rb; off['body'] = bo
    if sy != 1: scl['body'] = (sx, sx, sy)
    def carry(n):
        r = rig.rest[n]['wpos']; rs = Vector((r.x * sx, r.y * sx, r.z * sy))
        return Rb @ rs + bo - r
    for s in 'LR':
        if not rig.has('arm' + s): continue
        out = side_sign(s)
        d = limb_dir(g(s + 'raise'), g(s + 'az'), out)
        D['arm' + s] = Rb @ Quaternion(d, RAD(out * g(s + 'tw'))) @ swing(Vector((0, 0, -1)), d)
        off['arm' + s] = carry('arm' + s)
    for h in ('hat_bone', 'hat_lenco', 'hat_palha'):
        if rig.has(h):
            D[h] = Rb; off[h] = bo + Rb @ Vector((0, 0, 1.41 * (sy - 1)))   # o no fica no chao; a malha a 1,41 m
    return D, off, scl, pos
