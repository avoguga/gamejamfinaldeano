# Mock "arcade" do feedback em jogo (pedido do usuario: EXCELENTE!, COMBO, DANCE DANCE!, PLATINA, rebobinar).
# uso: python -I arcade_mock.py <fonts> <Docs/previa> <saida>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from kit import *
from PIL import Image, ImageDraw
kit.FD = sys.argv[1]; PRE = sys.argv[2]; OUT = sys.argv[3]; os.makedirs(OUT, exist_ok=True)
RK = [('BRONZE', hx('#C07A3E')), ('PRATA', hx('#C8D0DC')), ('OURO', hx('#FFC233')), ('PLATINA', hx('#BDF2FF'))]
MAG, CIA, VER, AMA = hx('#FF3FA4'), hx('#4BF0C8'), hx('#7DFF5A'), hx('#FFD23F')

def medal(im, cx, cy, r, k, lit=True):
    d = ImageDraw.Draw(im); c = RK[k][1] if lit else hx('#2A2440'); o = P['tinta'] if lit else hx('#8A84A0')
    if k == 3:
        pts = [(cx + (r + 2 if i % 2 == 0 else (r + 2) * .45) * math.cos(-math.pi / 2 + i * math.pi / 5), cy + (r + 2 if i % 2 == 0 else (r + 2) * .45) * math.sin(-math.pi / 2 + i * math.pi / 5)) for i in range(10)]
        d.polygon(pts, fill=c, outline=o); return
    if k == 2:
        for i in range(8):
            a = i / 8 * 2 * math.pi; d.line([(cx, cy), (cx + (r + 3) * math.cos(a), cy + (r + 3) * math.sin(a))], fill=o, width=3)
            d.line([(cx, cy), (cx + (r + 3) * math.cos(a), cy + (r + 3) * math.sin(a))], fill=c, width=1)
    d.ellipse([cx - r - 1, cy - r - 1, cx + r + 1, cy + r + 1], fill=o); d.ellipse([cx - r, cy - r, cx + r, cy + r], fill=c)
    if k == 1: d.ellipse([cx - r + 3, cy - r + 3, cx + r - 3, cy + r - 3], outline=o)

def game_text(im, s, x, y, size, col, shadow=MAG, al='c', th=2):
    text(im, s, x, y, 'bun', size, col, al, outline=P['tinta'], shadow=shadow, sh_off=(2, 2), thick=th)

def score_bar(im, score, pct, fever=False):
    # placar limpo de jogo: numero grande, barra de progresso com moldura branca e medalhas nos limiares
    game_text(im, score, 474, 4, 18, P['branco'], shadow=None, al='r', th=1)
    bx, by, bw = 354, 28, 120
    rect(im, bx - 2, by - 2, bw + 4, 10, P['tinta']); rect(im, bx - 1, by - 1, bw + 2, 8, P['branco']); rect(im, bx, by, bw, 6, hx('#1C1830'))
    fw = int(bw * pct); rect(im, bx, by, fw, 6, AMA if not fever else MAG); rect(im, bx, by, fw, 2, P['branco'])
    for k, m in enumerate((.4, .6, .8, .95)):
        medal(im, bx + int(bw * m), by + 3, 4, k, pct >= m)

def combo(im, n, x=240, y=250, pop=False):
    if pop: game_text(im, f'COMBO {n}!', x, y - 4, 20, AMA, shadow=MAG)
    else:
        game_text(im, str(n), x - 2, y - 2, 18, P['branco'], shadow=None, al='r', th=1)
        text(im, 'COMBO', x + 4, y + 2, 'bun', 11, CIA, 'l', outline=P['tinta'])

def up2(im): return im.resize((im.width * 2, im.height * 2), Image.NEAREST)
base = Image.open(os.path.join(PRE, 'secoes', 'abertura_sb0400.png')).convert('RGB')

# 1) em jogo: EXCELENTE! com quique, combo, +N, barra de rank
im = base.copy()
score_bar(im, '128.450', 0.66)
game_text(im, 'EXCELENTE!', 240, 210, 26, AMA)
combo(im, 37, 240, 244)
game_text(im, '+300', 262, 140, 14, P['branco'], shadow=None, th=1)
for k in range(1, 4): mirror(im, 262 + k * 40, 140 - k * 30, 2)
up2(im).save(os.path.join(OUT, 'arcade_jogo.png'))
# variacoes das 4 palavras
im = Image.new('RGB', (480, 120), hx('#2A1745'))
for i, (w, c, sh) in enumerate([('EXCELENTE!', AMA, MAG), ('ÓTIMO!', CIA, hx('#1B4FBF')), ('BOM', VER, hx('#138A4A')), ('ERROU', hx('#8A84A0'), None)]):
    game_text(im, w, 60 + i * 120, 20 + (6 if w == 'ERROU' else 0), 22 if i < 2 else 20, c, shadow=sh)
combo(im, 20, 240, 80, pop=True)
up2(im).save(os.path.join(OUT, 'arcade_palavras.png'))

# 2) FEVER: faixa DANCE DANCE! x2 atravessando o topo, bordas pulsando em magenta
im = base.copy()
d = ImageDraw.Draw(im)
for t in range(3): d.rectangle([t, t, 479 - t, 269 - t], outline=MAG if t != 1 else AMA)
d.polygon([(0, 44), (480, 36), (480, 66), (0, 74)], fill=P['tinta']); d.polygon([(0, 47), (480, 39), (480, 63), (0, 71)], fill=MAG)
for x in range(-20, 480, 24): d.polygon([(x, 71 - x * 8 // 480), (x + 10, 71 - x * 8 // 480), (x + 18, 47 - x * 8 // 480), (x + 8, 47 - x * 8 // 480)], fill=hx('#E8409A'))
game_text(im, 'DANCE DANCE!', 230, 46, 22, AMA, shadow=P['tinta'])
game_text(im, '×2', 400, 44, 22, P['branco'], shadow=P['tinta'])
score_bar(im, '131.020', 0.72, fever=True)
combo(im, 52, 240, 244)
up2(im).save(os.path.join(OUT, 'arcade_fever.png'))

# 3) rebobinar: DE NOVO! com setas de voltar, linhas de VHS, sem vidas
im = base.copy()
dither(im, 0, 0, 480, 270, hx('#1C1830'), 0.35)
for y in (40, 97, 150, 203, 231): rect(im, 0, y, 480, 2, hx('#C8C4DC'))
for k, x in enumerate((170, 196)):
    d = ImageDraw.Draw(im); d.polygon([(x + 22, 108), (x, 124), (x + 22, 140)], fill=P['tinta']); d.polygon([(x + 20, 112), (x + 4, 124), (x + 20, 136)], fill=CIA)
game_text(im, 'DE NOVO!', 280, 112, 26, P['branco'], shadow=CIA)
text(im, 'VOLTA 4 TEMPOS', 240, 150, 'pix', 16, P['papel'], 'c', outline=P['tinta'])
score_bar(im, '128.450', 0.66)
up2(im).save(os.path.join(OUT, 'arcade_denovo.png'))

# 4) resultado: o folheto continua; ranks de jogo (medalha grande + nome), linhas com medalha e pontos
res = Image.open(os.path.join(PRE, 'secoes', 'festa_resultado.png')).convert('RGB')
dither(res, 0, 0, 300, 270, P['tinta'], 0.6)
paper(res, 6, 6, 286, 238, seed=21)
chita(res, 11, 11, 276, 6); rect(res, 11, 17, 276, 22, P['vinho']); chita(res, 11, 39, 276, 4, 8)
text(res, 'FIM DA BRINCADEIRA', 149, 21, 'rye', 18, P['papel'], 'c', shadow=P['tinta'], sh_off=(1, 1))
text(res, 'PONTOS', 18, 50, 'pix', 16, P['tinta']); text(res, '202.150', 150, 47, 'bun', 18, P['vinho'], 'r')
text(res, 'COMBO MÁX. 84', 18, 70, 'pix', 16, P['tinta'])
medal(res, 214, 66, 15, 2); game_text(res, 'OURO', 256, 58, 18, AMA, shadow=P['vinho'], al='c', th=1)
text(res, 'RANK DA RODA', 236, 82, 'pix', 16, P['vinho'], 'c')
rect(res, 16, 94, 268, 1, P['tinta'])
rows = [('CORTEJO', 2, '18.120'), ('TÚNEL DE BANDEIRINHAS', 1, '16.010'), ('TELHADOS', 3, '21.450'), ('O BOI ESTRELA', 3, '24.800'), ('CORRE, MATEUS!', 0, '9.300'),
        ('SALTO DO MIRANTE', 1, '15.900'), ('EMBAIXADA', 2, '22.020'), ('CIRANDA', 2, '20.110'), ('CANTA, BOI', 3, '27.400'), ('ACABOU? NÃO!', 2, '27.040')]
for i, (n, k, pts) in enumerate(rows):
    y = 99 + i * 14
    text(res, n, 18, y, 'pix', 16, P['tinta']); medal(res, 226, y + 6, 5, k); text(res, pts, 284, y, 'jer', 20, P['vinho'], 'r')
dither(res, 0, 248, 480, 22, P['tinta'], 0.8)
keycap(res, 44, 256, 'ESPAÇO'); text(res, 'JOGAR DE NOVO', 80, 252, 'pix', 16, P['papel'])
text(res, 'PERTO DO OURO: TÚNEL (+900)', 470, 252, 'pix', 16, P['ouro'], 'r', outline=P['tinta'])
up2(res).save(os.path.join(OUT, 'arcade_resultado.png'))
print('ok')
