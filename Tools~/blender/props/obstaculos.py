# LEVANTA, BOI! obstaculos da corrida (ARTISTA 3D, 12/2026). Playtest: "esse bloco que ele pula, nao entendi o que e".
# Redesign readable as "PULA POR CIMA", from the chase camera, with the same gameplay footprint:
#   prop_platibanda  colonial terrace wall across the rooftop (8,3 u wide like the old procedural one, 0,46 deep,
#                    lanes <= 1,02 u high; end finials outside the lanes |x| > 3,8), azul colonial + cal + LIMA coping
#                    (the jump colour, same as the low varal cord), terracotta pots with plants, bandeirinhas on the cornice
#   prop_banco       wooden street bench with a chita festa cloth, LIMA top rail (1,6 x 0,55 x 0,92)
#   prop_cesto       straw basket of fruit (oranges, pineapple, bananas, pitangas), handle (0,72 wide)
# Convention (WorldBuilder.ObstaclesKit "across" frame): Unity local X crosses the street, +Z = running direction,
# the chase camera looks from local -Z = glTF -Z = Blender +Y. So the FRONT (camera side) here is Blender +Y.
# Rigid props, lit (PSX Lit through WorldBuilder.SpawnProp), vertex colour COLOR_0 (linear), one material.
# Run: blender --background --factory-startup --python Tools~/blender/props/obstaculos.py -- [cells_dir]
import bpy, math, os, sys, json
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, pk; importlib.reload(pk)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Models', 'Props')
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
CELLS = argv[0] if argv else os.path.join(ROOT, 'Tools~', 'export', 'obst_cells')

CHITA = ['enc', 'ouro', 'verde', 'azul', 'rosa', 'laranja']
SH = {'+z': 1.08, '+y': 1.0, '-y': 0.72, '+x': 0.86, '-x': 0.86, '-z': 0.6}   # mild baked light (scene light does the rest)

def shaded(c, extra=None):
    d = {k: pk.mul(c, v) for k, v in SH.items()}
    if extra: d.update(extra)
    return d

def fshade(mb, c, out):
    """colour for a face by its outward normal (same baked light as the boxes)"""
    n = Vector(out).normalized(); L = Vector((-0.3, 0.55, 0.78)).normalized()
    k = 0.72 + 0.36 * max(0.0, n.dot(L)); return pk.mul(c, k)

def tilt_box(mb, c, sz, col, rot_z=0.0):
    """box rotated around Z (for bananas, handle pieces)"""
    i0 = len(mb.F); mb.box((0, 0, 0), sz, col)
    cs, sn = math.cos(rot_z), math.sin(rot_z)
    used = set(i for f in mb.F[i0:] for i in f[0])
    for i in used:
        v = mb.V[i]; mb.V[i] = Vector((c[0] + v.x * cs - v.y * sn, c[1] + v.x * sn + v.y * cs, c[2] + v.z))

def orb(mb, c, r, n, col, squash=1.0, rot=0.0):
    """low-poly fruit: n-gon belt + top/bottom apex (2n tris)"""
    belt = [(c[0] + math.cos(rot + i * 2 * math.pi / n) * r, c[1] + math.sin(rot + i * 2 * math.pi / n) * r, c[2]) for i in range(n)]
    top, bot = (c[0], c[1], c[2] + r * squash), (c[0], c[1], c[2] - r * squash)
    for i in range(n):
        j = (i + 1) % n; m = Vector(((belt[i][0] + belt[j][0]) / 2 - c[0], (belt[i][1] + belt[j][1]) / 2 - c[1], 0))
        mb.poly([belt[i], belt[j], top], fshade(mb, col, m + Vector((0, 0, 0.8))), out=m + Vector((0, 0, 0.5)))
        mb.poly([belt[j], belt[i], bot], fshade(mb, col, m - Vector((0, 0, 0.8))), out=m - Vector((0, 0, 0.5)))

def flower(mb, cx, cz, y, r, petal, core, face=+1):
    """chita flower decal on a vertical face (normal +-Y): octagon + square core"""
    pts = [(cx + math.cos(i * math.pi / 4 + 0.39) * r, y, cz + math.sin(i * math.pi / 4 + 0.39) * r) for i in range(8)]
    mb.poly(pts, petal, out=(0, face, 0))
    q = r * 0.42; y2 = y + 0.002 * face
    mb.quad((cx - q, y2, cz - q), (cx + q, y2, cz - q), (cx + q, y2, cz + q), (cx - q, y2, cz + q), core, out=(0, face, 0))

# ------------------------------------------------------------------ platibanda
def build_platibanda():
    mb = pk.MB()
    W, D = 8.3, 0.46
    azul, azulE, cal, lima = '#2457D6', '#0E2A7A', '#F1E6CC', '#C8FF3C'
    # socle (dark wet band at the foot, so the wall reads as standing ON the roof)
    mb.box((0, 0, 0.05), (W - 0.1, 0.40, 0.10), shaded('#2E2A55'), skip=('-z',))
    # wall body
    mb.box((0, 0, 0.33), (W - 0.3, 0.32, 0.46), shaded(azul), skip=('-z', '+z'))
    # pilasters (cal) at the lane borders + centre, protruding front and back
    for x in (-2.45, 0.0, 2.45):
        mb.box((x, 0, 0.33), (0.24, 0.40, 0.46), shaded(cal), skip=('-z', '+z'))
    # recessed panels with a diamond ornament between the pilasters (front = +Y, camera side)
    yf = 0.161
    for x0, x1 in ((-3.85, -2.57), (-2.33, -0.12), (0.12, 2.33), (2.57, 3.85)):
        mb.quad((x0 + 0.1, yf, 0.18), (x1 - 0.1, yf, 0.18), (x1 - 0.1, yf, 0.50), (x0 + 0.1, yf, 0.50), pk.mul(azulE, 1.0), out=(0, 1, 0))
        cx = (x0 + x1) / 2; y2 = yf + 0.003
        mb.poly([(cx, y2, 0.22), (cx + 0.16, y2, 0.34), (cx, y2, 0.46), (cx - 0.16, y2, 0.34)], pk.mul(cal, 1.0), out=(0, 1, 0))
        # back side panel (seen after the jump): flat darker blue
        mb.quad((x0 + 0.1, -yf, 0.18), (x1 - 0.1, -yf, 0.18), (x1 - 0.1, -yf, 0.50), (x0 + 0.1, -yf, 0.50), pk.mul(azulE, 0.8), out=(0, -1, 0))
    # cornice (cal) and the LIMA coping = the edge to jump
    mb.box((0, 0, 0.60), (W, D, 0.08), shaded(cal))
    mb.box((0, 0, 0.67), (W - 0.2, 0.38, 0.06), shaded(lima, {'+z': pk.mul(lima, 1.0)}), skip=('-z',))
    # bandeirinhas hanging from the cornice, camera side
    yb = D / 2 + 0.004; n = 30
    for i in range(n):
        x = -W / 2 + 0.2 + i * (W - 0.4) / (n - 1)
        if abs(abs(x) - 2.45) < 0.14 or abs(x) < 0.14: continue   # skip the pilaster faces
        mb.poly([(x - 0.1, yb, 0.56), (x + 0.1, yb, 0.56), (x, yb, 0.40)], pk.lin(pk.PAL[CHITA[i % len(CHITA)]]), out=(0, 1, 0))
    # terracotta pots with plants, on the coping, between the lanes (top <= 1,02)
    for x in (-1.22, 1.22):
        mb.prism((x, 0), 0.10, 0.15, 0.70, 0.88, 7, lambda i: fshade(mb, '#B4552E', Vector((math.cos(i * 0.9), math.sin(i * 0.9), 0))))
        mb.prism((x, 0), 0.165, 0.165, 0.88, 0.92, 7, pk.mul('#8E4436', 1.0), col_top=pk.mul('#3A1E16', 1.0))
        for k in range(3):   # plant: 3 crossed leaf blades
            a = k * math.pi / 3; dx, dy = math.cos(a) * 0.16, math.sin(a) * 0.16
            mb.poly([(x - dx, -dy, 0.92), (x + dx, dy, 0.92), (x, 0, 1.02)], pk.mul('#138A4A', 1.0 - 0.1 * k), out=(-math.sin(a), math.cos(a), 0.2))
            mb.poly([(x + dx, dy, 0.92), (x - dx, -dy, 0.92), (x, 0, 1.02)], pk.mul('#3F6E45', 1.0), out=(math.sin(a), -math.cos(a), 0.2))
    # end pedestals + pinhas (outside the lanes: |x| 3,92..4,15), cal + terracotta + gold tip
    for sx in (-1, 1):
        x = sx * 3.98
        mb.box((x, 0, 0.42), (0.36, 0.48, 0.84), shaded(cal), skip=('-z',))
        mb.box((x, 0, 0.87), (0.40, 0.52, 0.06), shaded('#D9C4A3'))
        mb.prism((x, 0), 0.08, 0.15, 0.90, 1.08, 6, lambda i: fshade(mb, '#B4552E', Vector((math.cos(i), math.sin(i), 0))))
        mb.prism((x, 0), 0.15, 0.0, 1.08, 1.34, 6, lambda i: fshade(mb, '#F2B822', Vector((math.cos(i), math.sin(i), 0.4))))
    return mb

# ------------------------------------------------------------------ banco
def build_banco():
    mb = pk.MB()
    W = 1.6
    wood, woodS, lima = '#B47A52', '#5A3424', '#C8FF3C'
    for sx in (-1, 1):
        mb.box((sx * 0.68, 0.17, 0.21), (0.08, 0.08, 0.42), shaded(woodS), skip=('-z', '+z'))      # front legs
        mb.box((sx * 0.68, -0.19, 0.46), (0.08, 0.08, 0.92), shaded(woodS), skip=('-z',))         # back posts
    mb.box((0, 0.17, 0.12), (W - 0.24, 0.05, 0.05), shaded(woodS), skip=('-z', '+z'))             # stretcher
    mb.box((0, 0, 0.455), (W, 0.50, 0.07), shaded(wood))                                           # seat
    mb.box((0, -0.19, 0.64), (W - 0.06, 0.05, 0.11), shaded(wood))                                 # back rail
    mb.box((0, -0.19, 0.86), (W + 0.04, 0.07, 0.10), shaded(lima, {'+z': pk.mul(lima, 1.0)}))      # top rail = LIMA
    # chita festa cloth draped over the seat and hanging over the front with a zigzag hem
    red = '#C21E3A'; cw = 1.04; y0, y1 = -0.14, 0.262; zt = 0.493
    mb.quad((-cw / 2, y0, zt), (cw / 2, y0, zt), (cw / 2, y1, zt), (-cw / 2, y1, zt), pk.mul(red, 1.06), out=(0, 0, 1))
    zb = 0.27
    mb.quad((-cw / 2, y1, zt), (cw / 2, y1, zt), (cw / 2, y1, zb), (-cw / 2, y1, zb), pk.mul(red, 0.95), out=(0, 1, 0))
    nz = 6
    for i in range(nz):
        xa = -cw / 2 + i * cw / nz; xb = xa + cw / nz
        mb.poly([(xa, y1, zb), (xb, y1, zb), ((xa + xb) / 2, y1, zb - 0.07)], pk.mul('#F2B822' if i % 2 else red, 0.95), out=(0, 1, 0))
    for sx in (-1, 1):   # side drops
        x = sx * cw / 2
        mb.quad((x, y0, zt), (x, y1, zt), (x, y1, zb + 0.04), (x, y0, zb + 0.1), pk.mul(red, 0.8), out=(sx, 0, 0))
    yfl = y1 + 0.003
    for cx, cz, pet in ((-0.32, 0.38, '#F2B822'), (0.0, 0.36, '#F0506A'), (0.32, 0.38, '#2457D6')):
        flower(mb, cx, cz, yfl, 0.065, pk.mul(pet, 1.0), pk.mul('#FFE58A' if pet != '#F2B822' else '#138A4A', 1.0))
    for cx, cy in ((-0.25, 0.06), (0.25, 0.1)):   # flowers on the seat part
        pts = [(cx + math.cos(i * math.pi / 4) * 0.06, cy + math.sin(i * math.pi / 4) * 0.06, zt + 0.002) for i in range(8)]
        mb.poly(pts, pk.mul('#F2B822', 1.05), out=(0, 0, 1))
    return mb

# ------------------------------------------------------------------ cesto de frutas
def build_cesto():
    mb = pk.MB()
    straw, strawD, strawL = '#C9973F', '#8A5A00', '#E8C070'
    n = 10; rings = [(0.0, 0.27), (0.12, 0.31), (0.24, 0.345), (0.34, 0.36)]
    for k in range(len(rings) - 1):
        (z0, r0), (z1, r1) = rings[k], rings[k + 1]
        mb.prism((0, 0), r0, r1, z0, z1, n, (lambda kk: (lambda i: fshade(mb, straw if (i + kk) % 2 else strawD if kk == 1 else strawL, Vector((math.cos((i + 0.5) * 2 * math.pi / n), math.sin((i + 0.5) * 2 * math.pi / n), 0)))))(k),
                  col_bot=pk.mul(strawD, 0.6) if k == 0 else None)
    # rim: a thick rolled lip
    mb.prism((0, 0), 0.375, 0.375, 0.33, 0.39, n, lambda i: fshade(mb, strawD, Vector((math.cos((i + 0.5) * 0.628), math.sin((i + 0.5) * 0.628), 0.3))))
    mb.prism((0, 0), 0.375, 0.30, 0.39, 0.40, n, pk.mul(strawL, 1.0))
    # fruit mound (inner fill + fruits)
    mb.prism((0, 0), 0.30, 0.0, 0.38, 0.46, n, pk.mul('#3F6E45', 0.9))   # banana leaf lining
    for (x, y, z, r, c) in ((0.14, 0.1, 0.47, 0.1, '#FF7A1A'), (-0.12, 0.13, 0.47, 0.1, '#FF7A1A'), (0.0, -0.16, 0.47, 0.1, '#FF7A1A'),
                            (0.18, -0.08, 0.45, 0.085, '#F2B822')):
        orb(mb, (x, y, z), r, 6, c, 0.95, rot=x * 3)
    for (x, y) in ((-0.2, -0.02), (-0.06, 0.24), (0.24, 0.16)):   # pitangas
        orb(mb, (x, y, 0.45), 0.05, 4, '#C21E3A', 1.0)
    # pineapple standing in the middle-back with a crown (the tall silhouette)
    mb.prism((-0.04, -0.02), 0.10, 0.11, 0.42, 0.56, 6, lambda i: fshade(mb, '#C98A1C' if i % 2 else '#A8641A', Vector((math.cos(i), math.sin(i), 0))))
    mb.prism((-0.04, -0.02), 0.11, 0.06, 0.56, 0.62, 6, pk.mul('#C98A1C', 1.0), col_top=pk.mul('#8A5A00', 1.0))
    for k in range(3):
        a = k * math.pi / 3 + 0.3; dx, dy = math.cos(a) * 0.1, math.sin(a) * 0.1
        for s in (1, -1):
            mb.poly([(-0.04 - dx * s, -0.02 - dy * s, 0.60), (-0.04 + dx * s, -0.02 + dy * s, 0.60), (-0.04, -0.02, 0.80)],
                    pk.mul('#138A4A' if k % 2 else '#3F6E45', 1.0), out=(-math.sin(a) * s, math.cos(a) * s, 0.1))
    # bananas: a bunch of 3 curved fingers (2 boxes each) on the front side
    for k in range(3):
        y = 0.2 + k * 0.035; z = 0.47 + k * 0.025
        tilt_box(mb, (0.06 + k * 0.02, y, z), (0.18, 0.05, 0.05), shaded('#FFD23F'), rot_z=0.25)
        tilt_box(mb, (-0.1 + k * 0.02, y - 0.03, z + 0.01), (0.16, 0.05, 0.05), shaded('#F2B822'), rot_z=-0.35)
    # handle arch across X (thin, dark wood)
    pts = [(-0.36, 0.0, 0.38), (-0.3, 0.0, 0.62), (-0.12, 0.0, 0.76), (0.12, 0.0, 0.76), (0.3, 0.0, 0.62), (0.36, 0.0, 0.38)]
    for a, b in zip(pts[:-1], pts[1:]):
        c = ((a[0] + b[0]) / 2, 0, (a[2] + b[2]) / 2); L = math.hypot(b[0] - a[0], b[2] - a[2]); ang = math.atan2(b[2] - a[2], b[0] - a[0])
        i0 = len(mb.F); mb.box((0, 0, 0), (L + 0.03, 0.045, 0.045), shaded('#8A5A00'), skip=('+x', '-x'))
        used = set(i for f in mb.F[i0:] for i in f[0])
        cs, sn = math.cos(ang), math.sin(ang)
        for i in used:
            v = mb.V[i]; mb.V[i] = Vector((c[0] + v.x * cs - v.z * sn, v.y, c[2] + v.x * sn + v.z * cs))
    return mb

PROPS = [('prop_platibanda', build_platibanda), ('prop_banco', build_banco), ('prop_cesto', build_cesto)]

def build(name, fn):
    pk.reset(); os.makedirs(CELLS, exist_ok=True)
    mat = pk.mat_vcol('M_%s_vc' % name)
    mb = fn()
    root = pk.empty(name)
    pk.to_object(mb, name + '_m0', mat, root)
    path = os.path.join(OUT, name + '.glb'); pk.export_glb(path)
    info = pk.glb_info(path); info['id'] = name
    o = bpy.data.objects[name + '_m0']
    mn = [min(v.co[i] for v in o.data.vertices) for i in range(3)]; mx = [max(v.co[i] for v in o.data.vertices) for i in range(3)]
    info['bounds_blender'] = [mn, mx]
    print('PROP', json.dumps(info))
    previews(name, mn, mx)
    return info

def tonho_proxy(x, y, z, h=1.7):
    """flat ink silhouette for scale in the previews (not exported)"""
    mb = pk.MB()
    mb.box((x, y, z + h * 0.32), (0.34, 0.22, h * 0.64), '#E8409A')
    mb.box((x, y, z + h * 0.78), (0.28, 0.26, h * 0.28), '#B47A52')
    mb.prism((x, y), 0.22, 0.0, z + h * 0.9, z + h * 1.15, 4, '#F2B822', rot=0.78)
    return pk.to_object(mb, 'proxy', pk.mat_vcol('M_proxy'))

def previews(name, mn, mx):
    scn = pk.setup_render(240, 180, bg='#4A4778')
    sun_d = bpy.data.lights.new('sun', 'SUN'); sun_d.energy = 3.0; sun = bpy.data.objects.new('sun', sun_d); scn.collection.objects.link(sun)
    sun.rotation_euler = (math.radians(45), 0, math.radians(200))
    scn.world.node_tree.nodes['Background'].inputs[1].default_value = 1.6
    size = max(mx[0] - mn[0], mx[2] - mn[2]); ctr = Vector(((mn[0] + mx[0]) / 2, (mn[1] + mx[1]) / 2, (mn[2] + mx[2]) / 2))
    cam = pk.camera('cam', ortho=size * 1.2)
    for i, yaw in enumerate((0, 35, 90, 180)):   # 0 = camera side (+Y)
        a = math.radians(yaw)
        pk.look(cam, ctr + Vector((math.sin(a), math.cos(a), 0.45)).normalized() * 12, ctr)
        pk.render(os.path.join(CELLS, '%s_v%d.png' % (name, i)))
    # chase view: roof/street floor, Tonho proxy 3 u before the obstacle, perspective camera behind and above
    fl = pk.MB(); fl.quad((-6, -6, 0), (6, -6, 0), (6, 14, 0), (-6, 14, 0), '#B79F86', out=(0, 0, 1))
    pk.to_object(fl, 'floor', pk.mat_vcol('M_floor'))
    tonho_proxy(0.6, 3.2, 0)
    cam.data.type = 'PERSP'; cam.data.lens = 24
    scn.render.resolution_x, scn.render.resolution_y = 480, 270
    pk.look(cam, (0.6, 9.5, 3.0), (0.3, -1.0, 0.6))
    pk.render(os.path.join(CELLS, '%s_chase.png' % name))

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    rep = [build(n, f) for n, f in PROPS]
    with open(os.path.join(CELLS, 'obst_report.json'), 'w') as f: json.dump(rep, f, indent=1)
    print('OK', len(rep))
