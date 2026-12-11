# LEVANTA, BOI! teclas 3D (ARTISTA 3D, 12/2026) for the "cinematico" SPACE moments.
# Chunky PSX keycaps: dark ink base + stem, cream cap with chamfered corners and bevel, label painted in a tiny
# point-filtered texture (5x7 arcade font at 2x), baked unlit shading (KHR_materials_unlit), one material per key.
# Nodes:  tecla_<id> (root, pivot at the base centre, y=0 floor, front +Z)
#           base       ink plate + stem (static)
#           cap        moves: local y 0 at rest, -CAP_PRESS when pressed (35% of the cap height); glTF animation "press"
#             rim      gold ring for the "now" state (hide by default, show on the beat)
#             contorno ink inverted hull (needs back-face culling; hide it if the material is double-sided)
# Run: blender --background --factory-startup --python Tools~/blender/props/teclas.py -- [outdir_cells]
import bpy, math, os, sys, json
from mathutils import Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib, pk; importlib.reload(pk)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..'))
OUT = os.path.join(ROOT, 'Assets', '_Project', 'Art', 'Models', 'UI')
argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
CELLS = argv[0] if argv else os.path.join(ROOT, 'Tools~', 'export', 'teclas_cells')

BASE_H, GAP, CAP_H = 0.12, 0.15, 0.42
CAP_PRESS = round(CAP_H * 0.35, 3)    # 0.147
CH = 0.10                              # corner chamfer
TPU = 30.0                             # label texels per unit
FPS = 100

# ------------------------------------------------------------------ 5x7 arcade font
G = {
    'E': ['11111', '10000', '10000', '11110', '10000', '10000', '11111'],
    'S': ['01111', '10000', '10000', '01110', '00001', '00001', '11110'],
    'P': ['11110', '10001', '10001', '11110', '10000', '10000', '10000'],
    'A': ['01110', '10001', '10001', '11111', '10001', '10001', '10001'],
    'C': ['01110', '10001', '10000', '10000', '10000', '10001', '01110'],
    'O': ['01110', '10001', '10001', '10001', '10001', '10001', '01110'],
    'R': ['11110', '10001', '10001', '11110', '10100', '10010', '10001'],
    'N': ['10001', '11001', '10101', '10011', '10001', '10001', '10001'],
    'T': ['11111', '00100', '00100', '00100', '00100', '00100', '00100'],
}
G['Ç'] = G['C'] + ['00100', '01100']   # cedilla hangs 2 rows under the baseline
ARROW_UP = ['000010000', '000111000', '001111100', '011111110', '111111111', '000111000', '000111000', '000111000', '000111000']

def rot90(g):  # clockwise
    h, w = len(g), len(g[0]); return [''.join(g[h - 1 - r][c] for r in range(h)) for c in range(w)]

ARROWS = {'cima': ARROW_UP, 'direita': rot90(ARROW_UP), 'baixo': rot90(rot90(ARROW_UP)), 'esquerda': rot90(rot90(rot90(ARROW_UP)))}

def text_bitmap(txt):
    """rows (top-down) of '0'/'1' for a string, 1 column gap, baseline at row 6 (cedilla below)"""
    gl = [G[ch] for ch in txt]; H = max(len(g) for g in gl)
    rows = [''] * H
    for k, g in enumerate(gl):
        for r in range(H): rows[r] += (g[r] if r < len(g) else '0' * len(g[0])) + ('0' if k < len(gl) - 1 else '')
    return rows

# ------------------------------------------------------------------ swatches (row on top of the label) and shading
SW = ['#FFF6E0', '#F2E2C4', '#D9C4A3', '#B79F86', '#3A3560', '#1C1830', '#0B0E1A', '#FFE58A', '#FFD23F', '#C9931A']
L = Vector((-0.35, -0.6, 0.72)).normalized()   # light from front-left-top (front = -Y)

def shade_idx(n, ramp):
    s = Vector(n).dot(L)
    if ramp == 'cream': return 0 if s > 0.8 else 1 if s > 0.5 else 2 if s > 0.12 else 3
    if ramp == 'ink': return 4 if s > 0.5 else 5 if s > 0.05 else 6
    return 7 if s > 0.55 else 8 if s > 0.1 else 9   # gold

KEYS = [  # id, cap width, depth, label kind, content, glyph scale
    ('espaco', 3.6, 1.0, 'text', 'ESPAÇO', 2),
    ('esquerda', 1.0, 1.0, 'arrow', 'esquerda', 2),
    ('direita', 1.0, 1.0, 'arrow', 'direita', 2),
    ('cima', 1.0, 1.0, 'arrow', 'cima', 2),
    ('baixo', 1.0, 1.0, 'arrow', 'baixo', 2),
    ('esc', 1.5, 1.0, 'text', 'ESC', (2, 3)),
    ('r', 1.0, 1.0, 'text', 'R', (3, 3)),
    ('enter', 2.25, 1.0, 'text', 'ENTER', (2, 3)),
]

def ring(w, d, inset, z, ch=CH):
    hw, hd = w / 2 - inset, d / 2 - inset; c = min(ch, hw * 0.9, hd * 0.9)
    return [(hw - c, -hd, z), (hw, -hd + c, z), (hw, hd - c, z), (hw - c, hd, z),
            (-hw + c, hd, z), (-hw, hd - c, z), (-hw, -hd + c, z), (-hw + c, -hd, z)]

def make_texture(kid, w, d, kind, content, sc):
    tw, td = w - 0.24, d - 0.24
    Wt, Ht = max(8, round(tw * TPU)), max(8, round(td * TPU))
    W, H = max(Wt, 2 * len(SW)), Ht + 2
    px = [[pk.srgb(SW[1]) for _ in range(W)] for _ in range(H)]   # top-down rows
    for i, c in enumerate(SW):
        for dx in (0, 1):
            for dy in (0, 1): px[dy][2 * i + dx] = pk.srgb(c)
    # label area rows 2..H-1, columns 0..Wt-1: cream, 1-texel darker rim (reads as the dish edge)
    for r in range(Ht):
        for c in range(Wt):
            edge = r == 0 or c == 0 or r == Ht - 1 or c == Wt - 1
            px[2 + r][c] = pk.srgb(SW[2] if edge else SW[1])
    for c in range(1, Wt - 1): px[2 + 1][c] = pk.srgb(SW[0])   # highlight under the far edge
    sx, sy = sc if isinstance(sc, tuple) else (sc, sc)   # tall letters (sy 3) survive the ~0.6 foreshortening of a tilted key
    bm = text_bitmap(content) if kind == 'text' else ARROWS[content]
    bh = len(bm) * sy; bw = len(bm[0]) * sx
    base_rows = (7 if kind == 'text' else len(bm)) * sy   # centre on the cap body (cedilla hangs below)
    oy = 2 + (Ht - base_rows) // 2; ox = (Wt - bw) // 2
    if kind == 'text' and 'Ç' in content: oy -= sy // 2 + 1
    assert bw <= Wt - 2 and oy + bh <= H, (kid, bw, Wt, bh, Ht)
    for r, row in enumerate(bm):
        for c, ch in enumerate(row):
            if ch != '1': continue
            for yy in range(sy):
                for xx in range(sx): px[oy + r * sy + yy][ox + c * sx + xx] = pk.srgb(SW[6])
    img = bpy.data.images.new('T_tecla_' + kid, W, H, alpha=False)
    img.colorspace_settings.name = 'sRGB'   # BEFORE the pixels: changing it afterwards clears the buffer
    flat = []
    for r in range(H - 1, -1, -1):   # Blender pixels start at the bottom row
        for c in range(W): flat += [*px[r][c], 1.0]
    img.pixels = flat
    tmp = os.path.join(CELLS, 'T_tecla_%s.png' % kid); img.filepath_raw = tmp; img.file_format = 'PNG'; img.save(); img.pack()
    return img, W, H, Wt, Ht, tw, td

def build_key(kid, w, d, kind, content, sc):
    pk.reset(); os.makedirs(CELLS, exist_ok=True)
    img, W, H, Wt, Ht, tw, td = make_texture(kid, w, d, kind, content, sc)
    mat = pk.mat_unlit_tex('M_tecla_%s_unlit' % kid, img)
    sw_uv = lambda i: [((2 * i + 1) / W, 1 - 1 / H)] * 8
    def face(mb, pts, ramp, out):
        n = pk.normal([Vector(p) for p in pts])
        if n.dot(Vector(out)) < 0: n = -n
        i = shade_idx(n, ramp); return mb.poly(pts, '#FFFFFF', [sw_uv(i)[0]] * len(pts), out=out)
    def band(mb, a, b, ramp, ctr=(0, 0), flip=False):
        for i in range(8):
            j = (i + 1) % 8; q = [a[i], a[j], b[j], b[i]]
            m = Vector(((a[i][0] + a[j][0]) / 2 - ctr[0], (a[i][1] + a[j][1]) / 2 - ctr[1], 0)).normalized()
            if flip:
                face(mb, q, ramp, -m); mb.F[-1] = mb.F[-1]   # inward
            else:
                face(mb, q, ramp, m)

    root = pk.empty('tecla_' + kid)
    # ---- base: chamfered ink plate + stem
    mb = pk.MB()
    b0, b1, b2 = ring(w, d, -0.08, 0.0), ring(w, d, -0.08, BASE_H * 0.6), ring(w, d, -0.03, BASE_H)
    band(mb, b0, b1, 'ink');
    for i in range(8):   # chamfer faces lean outward and up
        j = (i + 1) % 8; q = [b1[i], b1[j], b2[j], b2[i]]
        m = Vector(((b1[i][0] + b1[j][0]) / 2, (b1[i][1] + b1[j][1]) / 2, 0)).normalized()
        n = pk.normal([Vector(p) for p in q]); n = n if n.dot(m) > 0 else -n
        face(mb, q, 'ink', n)
    face(mb, b2, 'ink', (0, 0, 1))
    sw2, sd2 = min(w * 0.5, 0.6) / 2, 0.22
    st = [(-sw2, -sd2), (sw2, -sd2), (sw2, sd2), (-sw2, sd2)]
    z0, z1 = BASE_H, BASE_H + GAP + 0.03
    for i in range(4):
        j = (i + 1) % 4; a, b = st[i], st[j]
        m = Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, 0)).normalized()
        face(mb, [(a[0], a[1], z0), (b[0], b[1], z0), (b[0], b[1], z1), (a[0], a[1], z1)], 'ink', m)
    pk.to_object(mb, 'base', mat, root)
    t_base = mb.tris()
    # ---- cap
    cap = pk.MB()
    r0, r1, r2 = ring(w, d, 0.0, 0.0), ring(w, d, 0.035, 0.30), ring(w, d, 0.12, CAP_H, CH * 0.8)
    band(cap, r0, r1, 'cream')
    for i in range(8):
        j = (i + 1) % 8; q = [r1[i], r1[j], r2[j], r2[i]]
        m = Vector(((r1[i][0] + r1[j][0]) / 2, (r1[i][1] + r1[j][1]) / 2, 0)).normalized()
        n = pk.normal([Vector(p) for p in q]); n = n if n.dot(m) > 0 else -n
        face(cap, q, 'cream', n)
    # top: planar label mapping (text up = +Y = away from the viewer)
    def uv_top(p):
        u = (p[0] + tw / 2) / tw * Wt / W
        r = 2 + (td / 2 - p[1]) / td * Ht          # image row from the top
        return (u, 1 - r / H)
    cap.poly(r2, '#FFFFFF', [uv_top(p) for p in r2], out=(0, 0, 1))
    face(cap, r0, 'cream', (0, 0, -1))
    capo = pk.to_object(cap, 'cap', mat, root, loc=(0, 0, BASE_H + GAP))
    t_cap = cap.tris()
    # ---- rim (gold, "now"): outer band + top lip + under lip, hugging the cap side
    rim = pk.MB()
    ra, rb = ring(w, d, -0.04, 0.18), ring(w, d, -0.04, 0.33)
    rc = ring(w, d, 0.045, 0.33); rd = ring(w, d, -0.01, 0.18)
    band(rim, ra, rb, 'gold')
    for i in range(8):
        j = (i + 1) % 8
        face(rim, [rb[i], rb[j], rc[j], rc[i]], 'gold', (0, 0, 1))
        face(rim, [ra[i], ra[j], rd[j], rd[i]], 'gold', (0, 0, -1))
    pk.to_object(rim, 'rim', mat, capo)
    t_rim = rim.tris()
    # ---- contorno: inverted hull (faces wound inward, ink)
    hull = pk.MB(); e = 0.03
    h0, h1, h2 = ring(w, d, -e, -0.01), ring(w, d, 0.035 - e, 0.30 + e * 0.5), ring(w, d, 0.12 - e, CAP_H + e)
    for (a, b) in ((h0, h1), (h1, h2)):
        for i in range(8):
            j = (i + 1) % 8; q = [a[i], a[j], b[j], b[i]]
            m = Vector(((a[i][0] + a[j][0]) / 2, (a[i][1] + a[j][1]) / 2, 0)).normalized()
            n = pk.normal([Vector(p) for p in q]); n = n if n.dot(m) > 0 else -n
            hull.poly(q, '#FFFFFF', [sw_uv(6)[0]] * 4, out=-n)
    hull.poly(h2, '#FFFFFF', [sw_uv(6)[0]] * 8, out=(0, 0, -1))
    pk.to_object(hull, 'contorno', mat, capo)
    t_hull = hull.tris()
    # ---- press animation on the cap (glTF "press"): down in 40 ms, hold, release with a small overshoot
    scn = bpy.context.scene; scn.render.fps = FPS
    z = BASE_H + GAP
    keys = [(0, z), (4, z - CAP_PRESS), (12, z - CAP_PRESS), (20, z + 0.015), (25, z)]
    for f, zz in keys:
        capo.location.z = zz; capo.keyframe_insert('location', index=-1, frame=f)
    act = capo.animation_data.action; act.name = 'press'
    try:
        for fc in act.fcurves:
            for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
    except Exception:
        for ly in act.layers:
            for stp in ly.strips:
                for cb in stp.channelbags:
                    for fc in cb.fcurves:
                        for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
    scn.frame_start, scn.frame_end = 0, 25
    scn.frame_set(0)
    path = os.path.join(OUT, 'tecla_%s.glb' % kid)
    pk.export_glb(path, animations=True)
    info = pk.glb_info(path)
    info.update(id=kid, tris_parts={'base': t_base, 'cap': t_cap, 'rim': t_rim, 'contorno': t_hull}, tex=[W, H], cap_w=w, cap_d=d)
    print('TECLA', json.dumps(info))
    previews(kid, root, capo, w, d)
    return info

def previews(kid, root, capo, w, d):
    scn = bpy.context.scene
    rim = bpy.data.objects['rim']
    span = max(w + 0.5, 1.7)
    def shot(name, res, ortho, elev, yaw, pressed=False, rim_on=False):
        pk.setup_render(*res, bg='#2A1745')
        scn.frame_set(8 if pressed else 0)
        rim.hide_render = not rim_on
        cam = bpy.data.objects.get('cam') or pk.camera('cam', ortho=ortho)
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = ortho
        a, e = math.radians(yaw), math.radians(elev); tgt = Vector((0, 0, 0.32)); dist = 8
        pk.look(cam, tgt + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist, tgt)
        pk.render(os.path.join(CELLS, '%s_%s.png' % (kid, name)))
    shot('a_rest', (240, 160), span * 1.05, 38, 10)
    shot('b_now', (240, 160), span * 1.05, 38, 10, pressed=True, rim_on=True)
    shot('c_side', (240, 160), span * 1.05, 6, 90)
    shot('d_top', (240, 160), span * 1.05, 89, 0)
    # small: 1 u = 22 px, like a keycap drawn on the 480x270 screen (composed 3x nearest)
    shot('e_small', (96, 64), 96 / 22.0, 38, 0)
    scn.frame_set(0); rim.hide_render = True

if __name__ == '__main__':
    os.makedirs(OUT, exist_ok=True)
    allinfo = [build_key(*k) for k in KEYS]
    with open(os.path.join(CELLS, 'teclas_report.json'), 'w', encoding='utf-8') as f: json.dump(allinfo, f, indent=1, ensure_ascii=False)
    print('OK', len(allinfo))
