# Mock do CUE UNICO (playtest 1: P2-P6). uso: python -I cue_mock.py <fonts> <Docs/previa> <saida>
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from kit import *
from PIL import Image, ImageDraw
kit.FD = sys.argv[1]; PRE = sys.argv[2]; OUT = sys.argv[3]; os.makedirs(OUT, exist_ok=True)
RAINBOW = [P['verm'], P['ouro'], P['verde'], P['ciano'], P['azul'], P['rosa']]

def ring(im, cx, cy, r, c, th, outline=True):
    d = ImageDraw.Draw(im)
    if outline: d.ellipse([cx-r-th//2-1, cy-r-th//2-1, cx+r+th//2+1, cy+r+th//2+1], outline=P['tinta'], width=th+2)
    d.ellipse([cx-r-th//2, cy-r-th//2, cx+r+th//2, cy+r+th//2], outline=c, width=th)

def cue(im, cx, cy, t, act='tap', state=None, frame=0, label='ESPAÇO', reduce_flash=False):
    """t em batidas relativas ao alvo (negativo = antes). raspou ~ 0.25 batida a 100 bpm."""
    R0, RT, LEAD, WIN = 40, 104, 2.0, 0.25
    col = {'tap': P['ciano'], 'hold': P['rosa'], 'dir': P['ouro']}[act]
    if state == 'hit':
        for k in range(10):   # o aro estoura em espelhos
            a = k / 10 * 2 * math.pi; rr = R0 + 10
            mirror(im, int(cx + rr * math.cos(a)), int(cy + rr * math.sin(a)), 4)
        keycap(im, cx, cy, label, pressed=True); return
    if state == 'miss':
        ring(im, cx, cy + 4, R0, P['cinza'], 3); keycap(im, cx, cy + 4, label); return
    now = abs(t) <= WIN
    if t < -WIN:
        r = R0 + (RT - R0) * min(1, -t / LEAD)
        # alvo fixo (creme fino) + aro de aproximacao grosso na cor da acao
        ring(im, cx, cy, R0, P['papel'], 1)
        beat_flash = (t % 1) > 0.88   # pisca branco na passagem de cada batida (o metronomo do aro)
        ring(im, cx, cy, int(r), P['branco'] if beat_flash else col, 4)
        keycap(im, cx, cy, label)
        # contagem das batidas que faltam (numero grande de cartaz acima)
        n = math.ceil(-t)
        text(im, str(n), cx, cy - R0 - 30, 'rye', 24, P['papel'], 'c', outline=P['tinta'], shadow=P['vinho'], sh_off=(2, 2))
        return
    # AGORA: aro cheio no alvo, piscando em varias cores (12 qps), raios de bandeirinha, tecla acesa
    c = P['ouro'] if reduce_flash else RAINBOW[frame % len(RAINBOW)]
    fade = 1.0 if t <= 0 else 1 - t / WIN   # cauda: depois da batida ainda vale, vai apagando
    ring(im, cx, cy, R0, c, 7)
    ring(im, cx, cy, R0 + 9, RAINBOW[(frame + 3) % 6] if not reduce_flash else P['ouroS'], 2)
    if fade > 0.3 and not reduce_flash:
        for k in range(12):
            a = (k + 0.5) / 12 * 2 * math.pi; r1 = R0 + 14; r2 = R0 + 14 + int(16 * fade)
            d = ImageDraw.Draw(im); w = 0.12
            d.polygon([(cx + r1 * math.cos(a - w), cy + r1 * math.sin(a - w)), (cx + r1 * math.cos(a + w), cy + r1 * math.sin(a + w)),
                       (cx + r2 * math.cos(a), cy + r2 * math.sin(a))], fill=RAINBOW[(k + frame) % 6], outline=P['tinta'])
    keycap(im, cx, cy, label)
    text(im, 'JÁ!', cx, cy - R0 - 30, 'rye', 24, P['ouro'], 'c', outline=P['tinta'], shadow=P['verm'], sh_off=(2, 2))

def varal_obstacle(im, y):
    d = ImageDraw.Draw(im)
    d.line([(150, y), (360, y + 6)], fill=P['tinta'], width=3); d.line([(150, y), (360, y + 6)], fill=hx('#C8FF3C'), width=1)
    for x in range(160, 360, 22): d.polygon([(x, y + 2 + (x - 150) * 6 // 210), (x + 12, y + 3 + (x - 150) * 6 // 210), (x + 6, y + 12 + (x - 150) * 6 // 210)], fill=RAINBOW[(x // 22) % 6], outline=P['tinta'])
    d.line([(150, y - 40), (150, y + 50)], fill=P['tinta'], width=4); d.line([(360, y - 34), (360, y + 56)], fill=P['tinta'], width=4)

def tag(im, rodafrase=None):
    h = 44 if rodafrase else 24
    paper(im, 5, 4, 150, h, seed=11, frame=False)
    for i in range(3): mirror(im, 16 + i * 13, 14, 5, on=i < 2)
    text(im, 'FÔLEGO', 58, 9, 'pix', 16, P['tinta'])
    if rodafrase: text(im, rodafrase, 12, 28, 'pix', 16, P['vinho'])

def callout(im, x, y, w, lines, px, py):
    """Balao de folheto com ponteira para (px,py)."""
    h = 10 + 15 * len(lines)
    d = ImageDraw.Draw(im)
    bx = min(max(px, x + 10), x + w - 10)
    d.polygon([(bx - 6, y), (bx + 6, y), (px, py)], fill=P['tinta']); d.polygon([(bx - 4, y + 1), (bx + 4, y + 1), (px, py + 3)], fill=P['papel'])
    paper(im, x, y, w, h, seed=5, frame=False)
    for i, l in enumerate(lines): text(im, l, x + 9, y + 7 + i * 15, 'pix', 16, P['tinta'] if i else P['vinho'])

def up2(im): return im.resize((im.width * 2, im.height * 2), Image.NEAREST)

# ---------------- 1. anatomia do cue (corrida: o aro fica NO obstaculo, o varal)
base = Image.open(os.path.join(PRE, 'secoes', 'abertura_sb0400.png')).convert('RGB')
steps = [(-2.0, None, 'CHEGA: 2 BATIDAS ANTES'), (-1.0, None, '1 BATIDA: O ARO FECHA'), (-0.4, None, 'QUASE...'),
         (0.0, None, 'AGORA! PISCA EM CORES'), (0.15, None, 'CAUDA: UM POUCO ATRASADO AINDA VALE'), (0.0, 'hit', 'ACERTOU: ESTOURA EM ESPELHOS')]
cells = []
for i, (t, st, cap) in enumerate(steps):
    im = base.copy(); varal_obstacle(im, 168)
    cue(im, 255, 150, t, state=st, frame=i * 2)
    c = im.crop((135, 40, 375, 230)); c = up2(c)
    lab = Image.new('RGB', (c.width, 26), P['tinta']); text(lab, cap, c.width // 2, 6, 'pix', 16, P['papel'], 'c')
    cell = Image.new('RGB', (c.width, c.height + 26)); cell.paste(c, (0, 0)); cell.paste(lab, (0, c.height)); cells.append(cell)
sheet = Image.new('RGB', (cells[0].width * 3 + 8, cells[0].height * 2 + 6), P['tinta'])
for i, c in enumerate(cells): sheet.paste(c, ((i % 3) * (c.width + 4), (i // 3) * (c.height + 6)))
sheet.save(os.path.join(OUT, 'cue_anatomia.png'))

# ---------------- 2. corrida inteira: aro no obstaculo + HUD com legenda + chamada da primeira vez
im = base.copy(); varal_obstacle(im, 168)
tag(im)
cue(im, 255, 150, -0.6)
callout(im, 296, 56, 178, ['PRIMEIRA VEZ', 'APERTE QUANDO O ARO', 'FECHAR NA TECLA'], 290, 120)
callout(im, 166, 4, 212, ['ESPELHOS = FÔLEGO', 'ERROU 3, VOLTA UM POUCO'], 155, 14)
up2(im).save(os.path.join(OUT, 'cue_corrida.png'))

# ---------------- 3. roda: frase do Boi rotulada, resposta no Tonho no AGORA
b2 = Image.open(os.path.join(PRE, 'secoes', 'rodaB_sb2770.png')).convert('RGB')
rect(b2, 0, 0, 480, 40, P['noite'])
im = b2
tag(im, 'RODA B · FRASE 2/4')
d = ImageDraw.Draw(im)
text(im, 'FRASE DO BOI', 240, 3, 'pix', 16, P['papel'], 'c', outline=P['tinta'])
d.line([(176, 22), (240, 27), (304, 22)], fill=P['tinta'])
for i, (st, c) in enumerate([(2, P['ciano']), (2, P['ciano']), (1, P['rosa']), (0, P['noite'])]):
    x = 186 + i * 30; y = 23
    d.polygon([(x, y), (x + 22, y), (x + 22, y + 14), (x + 11, y + 21), (x, y + 14)], fill=P['tinta'])
    d.polygon([(x + 1, y + 1), (x + 21, y + 1), (x + 21, y + 13), (x + 11, y + 19), (x + 1, y + 13)], fill=c)
    if st == 2: check(im, x + 6, y + 4)
cue(im, 300, 165, 0.0, frame=3, act='tap')
text(im, 'ESPELHO!', 240, 236, 'rye', 24, hx('#BFE8FF'), 'c', outline=P['tinta'], shadow=P['vinho'], sh_off=(2, 2))
up2(im).save(os.path.join(OUT, 'cue_roda.png'))

# ---------------- 4. mesmo AGORA com REDUZIR FLASHES ligado
im = base.copy(); varal_obstacle(im, 168); cue(im, 255, 150, 0.0, reduce_flash=True)
up2(im.crop((135, 40, 375, 230))).save(os.path.join(OUT, 'cue_agora_sem_flash.png'))
print('ok')
