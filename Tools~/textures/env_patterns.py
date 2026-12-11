# LEVANTA, BOI! -> Unity: painted ground tiles, 64x64 LUMINANCE ONLY (palette tints them), low frequency, tileable.
# Port of env.js patTex (paralelepipedo, pedra portuguesa, telha, laje, terra batida). CC0, procedural.
#   python "Tools~/textures/env_patterns.py"   -> Assets/_Project/Art/Textures/Env/T_Pat_<name>.png + patterns.json
import os, json, math
from PIL import Image
HERE = os.path.dirname(os.path.abspath(__file__)); UNITY = os.path.abspath(os.path.join(HERE, '..', '..'))
OUT = os.path.join(UNITY, 'Assets', '_Project', 'Art', 'Textures', 'Env'); os.makedirs(OUT, exist_ok=True)
W = 64
def img(fn, H=W):
    im = Image.new('L', (W, H))  # row 0 = top of the image = v 1 (leaf top)
    im.putdata([max(0, min(255, round(fn(x, y) * 255))) for y in range(H) for x in range(W)]); return im
def rng(seed):  # mulberry32, same as env.js rng()
    a = [seed & 0xffffffff]
    def imul(x, y): return ((x & 0xffffffff) * (y & 0xffffffff)) & 0xffffffff
    def f():
        a[0] = (a[0] + 0x6D2B79F5) & 0xffffffff; t = a[0]
        t = imul(t ^ (t >> 15), 1 | t); t = (t + imul(t ^ (t >> 7), 61 | t)) ^ t; t &= 0xffffffff
        return ((t ^ (t >> 14)) & 0xffffffff) / 4294967296
    return f
def paralelepipedo(x, y):  # rows 8 px, stones 16 px, staggered; dark joint, lit top edge
    row = y >> 3; xo = (x + (row % 2) * 8) & 63; sx = xo & 15; sy = y & 7; i = row * 4 + (xo >> 4)
    tone = 0.62 + 0.22 * ((i * 7919) % 5) / 4
    if sx == 0 or sy == 0: return 0.18
    if sy == 1 or sx == 1: return tone + 0.14
    if sy == 7 or sx == 15: return tone - 0.12
    return tone
def pedra_portuguesa(x, y):  # calcadao waves, black/white high contrast
    w = math.sin((x / 64) * math.pi * 2 * 2) * 6; band = ((y + w + 64) % 32) < 16
    grain = 0.94 if ((x >> 2) + (y >> 2)) % 2 else 1.0
    return grain if band else 0.12
def telha(x, y):  # 8 px channels (light cap, dark gutter), 16 px courses with drip edge
    cx, ry = x & 7, y & 15; v = 0.5 + 0.45 * math.sin((cx + 0.5) / 8 * math.pi)
    if ry > 13: v *= 0.55
    elif ry < 2: v = min(1, v + 0.12)
    return v
def laje(x, y):  # 32 px plates, fine seams, broad cement stain (tileable: periods divide 64)
    if (x & 31) == 0 or (y & 31) == 0: return 0.25
    return 0.72 + 0.18 * math.sin(x * math.pi / 32 + y * math.pi / 64) * math.cos(y * math.pi / 32 - x * math.pi / 64)
_tb = None
def terra(x, y):
    return _tb[y * W + x]
def build_terra():
    global _tb
    _tb = [0.70 + 0.14 * math.sin(x * math.pi / 16 + math.sin(y * math.pi / 32) * 2) * math.cos(y * math.pi / 16) for y in range(W) for x in range(W)]
    r = rng(4040)
    for _ in range(6):  # pairs of footprints
        px, py = int(r() * 56) + 4, int(r() * 56) + 4
        for dx, dy in ((0, 0), (3, 5)):
            for j in range(4):
                for i in range(2): _tb[((py + dy + j) & 63) * W + ((px + dx + i) & 63)] = 0.42
build_terra()
# ---- facade pieces (ids 6-9): UV 0..1 per leaf / pane / tile (see inpage.js facadeUV)
def porta(x, y):  # 64x128 panelled door leaf: stiles 6 px, rails, 2 raised panels with 2 px bevel (light top-left, dark bottom-right)
    v = 0.62
    if x < 6 or x > 57 or y < 6 or y > 121: v = 0.5
    for (x0, y0, x1, y1) in ((12, 12, 51, 62), (12, 72, 51, 115)):
        if x0 <= x <= x1 and y0 <= y <= y1:
            v = 0.72
            if x < x0 + 2 or y < y0 + 2: v = 0.86
            elif x > x1 - 2 or y > y1 - 2: v = 0.34
    return v
def veneziana(x, y):  # 64x128 louvred shutter: frame 5 px, louvres every 8 px (lit lip, shadow), mid rail
    if x < 5 or x > 58 or y < 5 or y > 122 or 60 <= y <= 67: return 0.48
    k = (y - 5) % 8
    return 0.86 if k < 2 else (0.3 if k > 5 else 0.62)
def janela(x, y):  # 64x64 glazed pane: frame 4 px, muntin cross 3 px, soft diagonal reflection band
    if x < 4 or x > 59 or y < 4 or y > 59: return 0.4
    if 30 <= x <= 33 or 30 <= y <= 33: return 0.3
    d = (x + y) % 64
    return 0.95 if 18 <= d <= 26 else 0.78
def azulejo(x, y):  # 64x64 = 2x2 tiles of 32: flower in the centre, quarter-circles in the corners join across tiles; grout 2 px
    tx, ty = x % 32, y % 32
    if tx < 2 or ty < 2: return 0.55
    cx, cy = tx - 16.5, ty - 16.5; r = math.hypot(cx, cy); a = math.atan2(cy, cx)
    petal = 7 + 4 * abs(math.cos(2 * a))
    if r < 3: return 0.9
    if r < petal: return 0.22
    rc = min(math.hypot(tx - 1, ty - 1), math.hypot(tx - 32, ty - 1), math.hypot(tx - 1, ty - 32), math.hypot(tx - 32, ty - 32))
    if 9 < rc < 12: return 0.3
    return 0.92
SPEC = {'paralelepipedo': (paralelepipedo, [2.4, 2.4]), 'telha': (telha, [1.3, 1.1]), 'laje': (laje, [4.0, 4.0]),
        'terra_batida': (terra, [3.2, 3.2]), 'pedra_portuguesa': (pedra_portuguesa, [4.0, 4.0]),
        'porta': (porta, [1, 1], 128), 'veneziana': (veneziana, [1, 1], 128), 'janela': (janela, [1, 1]), 'azulejo': (azulejo, [1, 1])}
IDS = {'paralelepipedo': 1, 'pedra_portuguesa': 2, 'telha': 3, 'laje': 4, 'terra_batida': 5, 'porta': 6, 'veneziana': 7, 'janela': 8, 'azulejo': 9}
meta = {}
for name, spec in SPEC.items():
    fn, tile = spec[0], spec[1]; H = spec[2] if len(spec) > 2 else W
    img(fn, H).save(os.path.join(OUT, 'T_Pat_%s.png' % name))
    meta[name] = {'id': IDS[name], 'file': 'T_Pat_%s.png' % name, 'size_px': [W, H], 'luminance_only': True,
                  ('tile_u' if IDS[name] <= 5 else 'uv'): (tile if IDS[name] <= 5 else '0..1 per leaf/pane/tile (TEXCOORD_0)')}
json.dump({'note': 'greyscale 64x64, tinted by the clip palette; tile_u = world units per tile (x, y); pattern id = TEXCOORD_2.y*255: 1 paralelepipedo, 2 pedra_portuguesa, 3 telha, 4 laje, 5 terra_batida (tile units) | 6 porta, 7 veneziana, 8 janela, 9 azulejo (UV 0..1 per piece)', 'patterns': meta}, open(os.path.join(OUT, 'patterns.json'), 'w'), indent=1)
print('ok', list(meta))
