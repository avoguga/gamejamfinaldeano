# LEVANTA, BOI! -> Unity: palette LUTs from Data/Import/palettes.json (python make_luts.py)
# Port of protoF js/art/render.js buildBlock()/palTexture() (A2 §2.7), same costs, same layout:
#   LUT_<sec>.png  1024x64 RGBA8, linear: rows 0-31 = ENV palette, rows 32-63 = CHAR palette.
#                  texel (r + 32*b, g [+32]) -> R = i1 (nearest palette index), G = i2 (neighbour on the L ramp), B = t*255 (dither mix)
#   PAL_<sec>.png  48x1 RGBA8: x 0..23 = ENV colours, 24..47 = CHAR colours; A = index of the "inverse luma" partner (protoF rim/outline use)
#   CLUT_<sec>.png 1024x32 sRGB colour strip (nearest colour, ENV palette) usable directly as URP Color Lookup / preview
import json, os, math
import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
UNITY = os.path.abspath(os.path.join(HERE, '..', '..'))
SRC = os.path.join(UNITY, 'Assets', '_Project', 'Data', 'Import', 'palettes.json')
OUT = os.path.join(UNITY, 'Assets', '_Project', 'Art', 'Textures', 'LUT')
os.makedirs(OUT, exist_ok=True)

def s2l(v): return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)
def oklab(rgb):
    r, g, b = [s2l(rgb[..., i]) for i in range(3)]
    l = np.cbrt(0.4122214708 * r + 0.5363325363 * g + 0.0514459929 * b)
    m = np.cbrt(0.2119034982 * r + 0.6806995451 * g + 0.1073969566 * b)
    s = np.cbrt(0.0883024619 * r + 0.2817188376 * g + 0.6299787005 * b)
    return np.stack([0.2104542553 * l + 0.7936177850 * m - 0.0040720468 * s,
                     1.9779984951 * l - 2.4285922050 * m + 0.4505937099 * s,
                     0.0259040371 * l + 0.7827717662 * m - 0.8086757660 * s], -1)
def hex3(h): return np.array([int(h[1:3], 16), int(h[3:5], 16), int(h[5:7], 16)], dtype=np.float64) / 255

NG = 32
rr, gg, bb = np.meshgrid(np.arange(NG), np.arange(NG), np.arange(NG), indexing='ij')  # [r,g,b]
GRID = oklab(np.stack([rr, gg, bb], -1) / 31.0)  # [r,g,b,3]

def build_block(hexes):
    P = oklab(np.array([hex3(h) for h in hexes]))  # [n,3]
    n = len(P); PC = np.hypot(P[:, 1], P[:, 2]); PH = np.arctan2(P[:, 2], P[:, 1])
    L, a, b = GRID[..., 0][..., None], GRID[..., 1][..., None], GRID[..., 2][..., None]
    Cc = np.hypot(a, b); Hh = np.arctan2(b, a)
    cost = (L - P[:, 0]) ** 2 + 1.3 * ((a - P[:, 1]) ** 2 + (b - P[:, 2]) ** 2)
    cost = cost + np.where((Cc > 0.05) & (PC < 0.025), 0.015, 0) + np.where((Cc < 0.03) & (PC > 0.08), 0.010, 0)
    dh = np.abs(Hh - PH); dh = np.where(dh > math.pi, 2 * math.pi - dh, dh)
    cost = cost + np.where((Cc > 0.02) & (PC > 0.03), 0.012 * dh * dh * np.minimum(1, Cc / 0.06), 0)
    i1 = np.argmin(cost, -1)  # first minimum, like the JS strict '<'
    side = np.sign(L[..., 0] - P[i1, 0])
    # i2: best cost on the other side in L, same hue family or neutral
    ok = np.sign(P[:, 0][None, None, None, :] - P[i1, 0][..., None]) == side[..., None]
    ok &= side[..., None] != 0
    ok &= np.arange(n)[None, None, None, :] != i1[..., None]
    neutral = (PC[None, None, None, :] < 0.04) | (PC[i1][..., None] < 0.04)
    dh2 = np.abs(PH[None, None, None, :] - PH[i1][..., None]); dh2 = np.where(dh2 > math.pi, 2 * math.pi - dh2, dh2)
    ok &= neutral | (dh2 <= 0.9)
    c2 = np.where(ok, cost, 1e9); i2 = np.argmin(c2, -1); i2 = np.where(np.min(c2, -1) >= 1e9, i1, i2)
    p1 = P[i1]; p2 = P[i2]; e = p2 - p1; ll = (e ** 2).sum(-1)
    t = np.where(i2 != i1, np.clip(((GRID - p1) * e).sum(-1) / np.where(ll > 0, ll, 1), 0, 1), 0)
    blk = np.zeros((NG, NG * NG, 4), np.uint8)  # row g, column r + 32*b
    for g in range(NG):
        for bq in range(NG):
            blk[g, bq * 32:(bq + 1) * 32, 0] = i1[:, g, bq]; blk[g, bq * 32:(bq + 1) * 32, 1] = i2[:, g, bq]
            blk[g, bq * 32:(bq + 1) * 32, 2] = np.round(t[:, g, bq] * 255)
    blk[..., 3] = 255
    return blk, i1

def pal_row(env, chr_):
    d = np.zeros((1, 48, 4), np.uint8)
    for lst, base in ((env, 0), (chr_, 24)):
        labs = oklab(np.array([hex3(h) for h in lst]))
        for i, h in enumerate(lst):
            c = hex3(h); d[0, base + i, :3] = np.round(c * 255)
            dd = np.abs(labs[:, 0] - (1 - labs[i, 0])) + 0.3 * np.hypot(labs[:, 1] - labs[i, 1], labs[:, 2] - labs[i, 2])
            d[0, base + i, 3] = int(np.argmin(dd))
    return d

pal = json.load(open(SRC, encoding='utf8'))
secs = pal['pals']; made = []
for name, s in secs.items():
    env = list(s['env']); chr_ = [h for h in s['char'] if h]
    be, ie = build_block(env); bc, _ = build_block(chr_)
    Image.fromarray(np.concatenate([be, bc], 0)).transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(OUT, 'LUT_%s.png' % name))
    Image.fromarray(pal_row(env, chr_)).save(os.path.join(OUT, 'PAL_%s.png' % name))
    cols = np.array([np.round(hex3(h) * 255) for h in env], np.uint8)
    strip = np.zeros((NG, NG * NG, 3), np.uint8)
    for g in range(NG):
        for bq in range(NG): strip[g, bq * 32:(bq + 1) * 32] = cols[ie[:, g, bq]]
    Image.fromarray(strip).transpose(Image.FLIP_TOP_BOTTOM).save(os.path.join(OUT, 'CLUT_%s.png' % name))
    made.append(name)
print('LUTs:', len(made), ', '.join(made))
# note: images are flipped so that Unity's bottom-up texel rows match protoF's row index (row 0 = bottom in Unity)
