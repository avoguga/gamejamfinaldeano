# Mock do placar visivel (pedido do usuario: "como Sayonara Wild Hearts") + HUD com mais respiro.
# uso: python -I score_mock.py <fonts> <Docs/previa> <saida>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from kit import *
from PIL import Image, ImageDraw
kit.FD = sys.argv[1]; PRE = sys.argv[2]; OUT = sys.argv[3]; os.makedirs(OUT, exist_ok=True)
MED = [('BRONZE', hx('#B0703A')), ('PRATA', hx('#C8D0DC')), ('OURO', hx('#FFC233')), ('MESTRE', hx('#FFF6E4'))]

def medal(im, cx, cy, r, col, lit=True, star_=False):
    d = ImageDraw.Draw(im)
    d.ellipse([cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1], fill=P['tinta'])
    d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=col if lit else P['noite'])
    if star_ and lit: pass

def star(im, cx, cy, r, c, o=P['tinta']):
    pts = []
    for i in range(10):
        a = -math.pi / 2 + i * math.pi / 5; rr = r if i % 2 == 0 else r * 0.46
        pts.append((cx + rr * math.cos(a), cy + rr * math.sin(a)))
    ImageDraw.Draw(im).polygon(pts, fill=c, outline=o)

def score_block(im, score, mult, pct, marks=(0.25, 0.5, 0.75, 0.95), flash=False):
    """placar grande no canto + regua de rank da secao (fita que enche) com as 4 medalhas nos limiares."""
    x1 = 474
    text(im, score, x1, 3, 'jer', 30, P['branco'] if flash else P['papel'], 'r', outline=P['tinta'])
    w, _ = tw(score, 'jer', 30)
    text(im, mult, x1 - w - 6, 10, 'pix', 16, P['ouro'], 'r', outline=P['tinta'])
    # regua: 120 px, fita de chita enchendo
    bx, by, bw = x1 - 120, 30, 120
    rect(im, bx - 1, by - 1, bw + 2, 8, P['tinta']); rect(im, bx, by, bw, 6, P['noite'])
    fw = int(bw * pct); chita(im, bx, by, fw, 6, 0)
    for i, (m, (n, c)) in enumerate(zip(marks, MED)):
        mx = bx + int(bw * m); lit = pct >= m
        rect(im, mx, by - 2, 1, 10, P['tinta'])
        if n == 'MESTRE': star(im, mx, by + 3, 6 if lit else 5, c if lit else P['noite'], P['tinta'])
        else: medal(im, mx, by + 3, 4 if lit else 3, c, lit)
    # proximo limiar
    nxt = next(((n, c) for m, (n, c) in zip(marks, MED) if pct < m), None)
    if nxt: text(im, 'PRÓXIMO: ' + nxt[0], x1, 42, 'pix', 16, nxt[1], 'r', outline=P['tinta'])

def plus(im, x, y, s, big=False):
    text(im, s, x, y, 'jer', 30 if big else 20, P['ouro'], 'c', outline=P['tinta'], shadow=P['vinho'] if big else None, sh_off=(1, 1))

def trail(im, x0, y0, x1, y1, n=5):
    for k in range(1, n):
        t = k / n; x = x0 + (x1 - x0) * t; y = y0 + (y1 - y0) * t - 30 * math.sin(math.pi * t)
        mirror(im, int(x), int(y), 2 if k < n - 1 else 3)

def tag_small(im, folego=2, label=None):
    w = 3 * 12 + 10 + (tw(label, 'pix', 16)[0] + 6 if label else 0)
    paper(im, 4, 4, w, 20, seed=11, frame=False)
    for i in range(3): mirror(im, 13 + i * 12, 13, 4, on=i < folego)
    if label: text(im, label, 48, 8, 'pix', 16, P['vinho'])

def up2(im): return im.resize((im.width * 2, im.height * 2), Image.NEAREST)

base = Image.open(os.path.join(PRE, 'secoes', 'abertura_sb0400.png')).convert('RGB')

# ---------- A. corrida: +N no lugar da acao voando para o placar
im = base.copy()
tag_small(im)
score_block(im, '12.480', '×4', 0.58)
plus(im, 262, 150, '+150', True); text(im, 'NO TEMPO!', 262, 168, 'pix', 16, P['papel'], 'c', outline=P['tinta'])
trail(im, 262, 150, 430, 12)
plus(im, 330, 120, '+50')   # fita pega, a meio caminho
plus(im, 395, 60, '+50')
up2(im).save(os.path.join(OUT, 'placar_corrida.png'))

# ---------- B. fim de secao: carimbo curto do rank, sob o placar
im = base.copy()
tag_small(im)
score_block(im, '14.920', '×4', 0.81, flash=True)
tw_, _ = tw('TÚNEL DE BANDEIRINHAS', 'pix', 16); bw = tw_ + 18
paper(im, 474 - bw, 58, bw, 54, seed=9, frame=False)
text(im, 'TÚNEL DE BANDEIRINHAS', 474 - bw // 2, 64, 'pix', 16, P['tinta'], 'c')
stamp(im, 'OURO', 474 - bw // 2, 93, P['verm'], angle=-6, size=18)
up2(im).save(os.path.join(OUT, 'placar_fim_secao.png'))

# ---------- C. resultado: rank por secao + o que faltou
res = Image.open(os.path.join(PRE, 'secoes', 'festa_resultado.png')).convert('RGB')
dither(res, 0, 0, 300, 270, P['tinta'], 0.6)
paper(res, 6, 6, 286, 238, seed=21)
chita(res, 11, 11, 276, 6); rect(res, 11, 17, 276, 22, P['vinho']); chita(res, 11, 39, 276, 4, 8)
text(res, 'FIM DA BRINCADEIRA', 149, 21, 'rye', 18, P['papel'], 'c', shadow=P['tinta'], sh_off=(1, 1))
text(res, 'PONTOS', 18, 52, 'pix', 16, P['tinta']); text(res, '72.730', 150, 48, 'jer', 30, P['vinho'], 'r')
text(res, 'CORRENTE 84', 18, 72, 'pix', 16, P['tinta'])
stamp(res, 'OURO', 228, 64, P['verm'], angle=-7, size=24, sub='NOTA DA RODA')
rect(res, 16, 92, 268, 1, P['tinta'])
rows = [('CORTEJO', 3, '5.120', None), ('TÚNEL DE BANDEIRINHAS', 2, '6.010', 'OURO: +900'), ('TELHADOS', 3, '7.450', None),
        ('O BOI ESTRELA', 4, '9.800', None), ('CORRE, MATEUS!', 1, '4.300', 'OURO: +2.100'), ('SALTO DO MIRANTE', 2, '6.900', 'OURO: +700'),
        ('EMBAIXADA', 3, '8.020', None), ('CIRANDA', 2, '7.110', 'OURO: +350'), ('CANTA, BOI', 3, '8.400', None), ('ACABOU? NÃO!', 4, '9.620', None)]
for i, (n, lv, pts, falta) in enumerate(rows):
    y = 98 + i * 14
    text(res, n, 18, y, 'pix', 16, P['tinta'])
    nm, c = MED[lv - 1]
    if nm == 'MESTRE': star(res, 226, y + 6, 6, c)
    else: medal(res, 226, y + 6, 5, c)
    text(res, pts, 284, y, 'jer', 20, P['vinho'], 'r')
dither(res, 0, 248, 480, 22, P['tinta'], 0.8)
text(res, 'PERTO DO OURO: TÚNEL (+900)', 470, 252, 'pix', 16, P['ouro'], 'r', outline=P['tinta'])
keycap(res, 44, 256, 'ESPAÇO'); text(res, 'JOGAR DE NOVO', 80, 252, 'pix', 16, P['papel'])
up2(res).save(os.path.join(OUT, 'placar_resultado.png'))
print('ok')
