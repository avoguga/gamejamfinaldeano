"""Prepara os assets CC0 de terceiros para o HUD (pixel nativo, 1 bit de alfa, cores quantizadas em 15 bits).
uso (da raiz do projeto): python -I "Tools~/ui/prep_assets.py" <pasta ui_kits/download>
Saida: Assets/_Project/Resources/UI/Fx/*.png.bytes (lidos com ImageConversion) + as licencas ao lado.
- Kenney Input Prompts Pixel (CC0): ESC, R e setas (normal e apertada), 16x16.
- North Star Free Pixel Effects (CC0): hit-spark-32-a (8 quadros), hit-spark-16, explosion-gold-48 (tiras horizontais).
- Kenney Particle Pack (CC0): star_01 e flare_01 reduzidos a 16 px com vizinho mais proximo (mascara branca).
"""
import sys, os, shutil, json
from PIL import Image
SRC = sys.argv[1]
OUT = "Assets/_Project/Resources/UI/Fx"; os.makedirs(OUT, exist_ok=True)
TP = "Tools~/ui/third_party"; os.makedirs(TP, exist_ok=True)

def q15(im):
    im = im.convert('RGBA'); px = im.load()
    for y in range(im.height):
        for x in range(im.width):
            r, g, b, a = px[x, y]
            if a < 128: px[x, y] = (0, 0, 0, 0)
            else: px[x, y] = tuple(round(round(v * 31 / 255) * 255 / 31) for v in (r, g, b)) + (255,)
    return im

def save(im, name): q15(im).save(os.path.join(OUT, name + ".png.bytes"), format="PNG")

# Kenney prompts: tilemap 16 px, coluna/linha; linhas 8+ = apertada
k = os.path.join(SRC, "kenney_input-prompts-pixel"); tm = Image.open(os.path.join(k, "Tilemap", "tilemap_packed.png")).convert('RGBA')
for name, (c, r) in {"key_esc": (17, 0), "key_r": (20, 2), "key_up": (30, 4), "key_right": (31, 4), "key_down": (32, 4), "key_left": (33, 4)}.items():
    save(tm.crop((c * 16, r * 16, c * 16 + 16, r * 16 + 16)), name)
    save(tm.crop((c * 16, (r + 8) * 16, c * 16 + 16, (r + 8) * 16 + 16)), name + "_p")
shutil.copy(os.path.join(k, "License.txt"), os.path.join(OUT, "LICENSE_kenney_input_prompts.txt"))
# North Star
n = os.path.join(SRC, "northstar_free_pixel_effects", "free-pixel-effects")
for sub, f in [("hit-sparks", "hit-spark-32-a"), ("hit-sparks", "hit-spark-16"), ("explosions", "explosion-gold-48")]:
    save(Image.open(os.path.join(n, sub, f + ".png")), f)
    meta = json.load(open(os.path.join(n, sub, f + ".json")))
    open(os.path.join(OUT, f + ".txt"), "w").write(f"{meta['frame_width']} {meta['frame_height']} {meta['frame_count']} {meta.get('fps', 15)}\n")
shutil.copy(os.path.join(n, "LICENSE.txt"), os.path.join(OUT, "LICENSE_northstar_free_pixel_effects.txt"))
# Kenney particle: mascaras 16 px
p = os.path.join(SRC, "kenney_particle-pack", "PNG (Transparent)")
for f in ["star_01", "flare_01"]:
    im = Image.open(os.path.join(p, f + ".png")).convert('RGBA'); a = im.split()[3].resize((16, 16), Image.BILINEAR)
    m = Image.new('RGBA', (16, 16), (0, 0, 0, 0)); mp = m.load(); ap = a.load()
    for y in range(16):
        for x in range(16):
            if ap[x, y] > 96: mp[x, y] = (255, 255, 255, 255)
    save(m, f)
shutil.copy(os.path.join(SRC, "kenney_particle-pack", "License.txt"), os.path.join(OUT, "LICENSE_kenney_particle_pack.txt"))
for f in os.listdir(OUT): pass
print("ok", sorted(os.listdir(OUT)))
