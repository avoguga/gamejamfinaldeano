# ANIMADOR: passos do Boi, 12 fps (6 quadros por batida). Chaves: ver lib.solve_boi.
# Regras (PERSONAGENS_REF 2.3 e 5.3): os pes do brincante marcam a batida; o corpo segue 1 quadro depois; a frente lidera e
# a traseira vem 1 quadro atras; a franja/fitas ficam no verlet. Olhos no "expr": 0 aberto, 1 meio, 2 arregalado, 3 fechado, 4 tonto.
import lib
from lib import Clip, pose

SOLVER = lib.solve_boi
BONES = lib.BOI_BONES
ORTHO = 4.6
RES = (300, 230)
VIEWS = ['bside', 'bq']

def M(P):
    """Espelho L<->R do Boi (pes trocam, rotacoes laterais invertem)."""
    o = {}
    for k, v in P.items():
        if k[0] in 'LR' and len(k) > 1 and k[1].islower(): o[('R' if k[0] == 'L' else 'L') + k[1:]] = v
        elif k in ('broll', 'byaw', 'bz', 'troll', 'tyaw', 'nyaw', 'n2yaw', 'hyaw', 'hroll', 'tailyaw', 'skroll'): o[k] = -v
        else: o[k] = v
    return o

def seq(frames, t0=0.0, dt=1 / 6, e='lin'):
    return [(t0 + i * dt, f, e) for i, f in enumerate(frames)]

def half_cycle(frames, half=1.0):
    n = len(frames); dt = half / n
    return seq(frames, 0, dt) + seq([M(f) for f in frames], half, dt)

# ================================================================== BAMBOLE (idle/meneio, pisa um pe por batida)
# 0 pisa R (corpo ainda inclinado do lado anterior: atraso de 1 quadro)  1 o corpo cai sobre o pe  2 assenta
# 3 levanta o pe L  4 pe L no alto, corpo comeca a ir para o outro lado  5 desce
BAMB = [
    dict(by=-0.06, broll=-6, troll=-4, Ry=0.0, Ly=0.04, Lx=-0.02, npitch=-4, hpitch=6, hroll=3, tailyaw=14, skroll=-5, sqy=0.95, ear=10),
    dict(by=-0.07, broll=-10, troll=-6, Ry=0.0, Ly=0.03, npitch=-2, hpitch=8, hroll=5, tailyaw=18, skroll=-8, sqy=0.96, ear=20),
    dict(by=-0.04, broll=-11, troll=-7, Ry=0.0, Ly=0.07, Lx=0.02, npitch=0, hpitch=6, hroll=6, tailyaw=14, skroll=-10, ear=25),
    dict(by=-0.01, broll=-8, troll=-6, Ry=0.0, Ly=0.16, Lx=0.05, Lpitch=20, npitch=2, hpitch=3, hroll=4, tailyaw=6, skroll=-9, sqy=1.03, ear=20),
    dict(by=0.0, broll=-3, troll=-3, Ry=0.0, Ly=0.19, Lx=0.06, Lpitch=25, npitch=3, hpitch=0, hroll=1, tailyaw=-4, skroll=-5, sqy=1.03, ear=10),
    dict(by=-0.03, broll=1, troll=-1, Ry=0.0, Ly=0.07, Lx=0.03, Lpitch=10, npitch=0, hpitch=2, hroll=-1, tailyaw=-10, skroll=0, ear=5),
]
bambole = Clip('bambole', 2, half_cycle(BAMB), loop=True, rig='boi', expr=[[0, 0]])

# ================================================================== TROTE (correPovo / garupa): 2 passos por batida
TROT = [
    dict(by=-0.05, bpitch=4, Rx=0.10, Ry=0.0, Lx=-0.14, Ly=0.10, Lpitch=30, npitch=6, hpitch=-6, tail=20, skpitch=3, sqy=0.95, ear=30),
    dict(by=0.04, bpitch=2, Rx=-0.04, Ry=0.0, Lx=0.02, Ly=0.18, Lpitch=10, npitch=0, hpitch=2, tail=30, skpitch=-2, sqy=1.04, ear=10),
    dict(by=0.02, bpitch=3, Rx=-0.14, Ry=0.06, Rpitch=30, Lx=0.12, Ly=0.06, Lpitch=-5, npitch=-3, hpitch=6, tail=26, skpitch=-4, ear=0),
]
correPovo = Clip('correPovo', 1, half_cycle(TROT, 0.5), loop=True, rig='boi', expr=[[0, 0]])

# ================================================================== RASPADA (aviso: pata raspa o chao, cabeca baixa, peso para tras)
RASP = dict(bx=-0.10, bpitch=6, tpitch=4, npitch=22, n2pitch=12, hpitch=8, ear=-10, tail=10, sqy=0.93, by=-0.05)
raspada = Clip('raspada', 1, seq([
    pose(RASP, Rx=0.14, Ry=0.05, Rpitch=20, troll=2),
    pose(RASP, Rx=0.02, Ry=0.0, Rpitch=0, troll=3, hyaw=3),
    pose(RASP, Rx=-0.16, Ry=0.0, Rpitch=-10, troll=2, by=-0.06),     # raspa para tras
    pose(RASP, Rx=-0.20, Ry=0.06, Rpitch=30, troll=1, hyaw=-3),
    pose(RASP, Rx=0.06, Ry=0.10, Rpitch=25, troll=1),
    pose(RASP, Rx=0.14, Ry=0.07, Rpitch=20, troll=2),
]), loop=True, rig='boi', expr=[[0, 2]])

# ================================================================== INVESTIDA (carga; contato 0,5 = o golpe)
# antecipacao (PERSONAGENS_REF): recua meio passo e LEVANTA a cabeca; depois cabeca na altura da saia e dispara
investida = Clip('investida', 1.5, seq([
    dict(bx=0.0, by=-0.03, npitch=4, hpitch=0, ear=10),
    dict(bx=-0.14, by=-0.06, bpitch=-8, npitch=-18, n2pitch=-8, hpitch=-6, Lx=-0.12, Rx=0.04, Ly=0.03, tail=30, sqy=0.95, ear=30, skpitch=-4),
    dict(bx=-0.24, by=-0.10, bpitch=-12, npitch=-26, n2pitch=-12, hpitch=-8, Lx=-0.20, Rx=-0.06, Rpitch=20, tail=40, sqy=0.90, ear=35, skpitch=-6),
    # 3 GOLPE: estica, cabeca baixa (chifres a frente), corpo inclinado 15 graus
    dict(bx=0.85, by=-0.04, bpitch=12, npitch=16, n2pitch=8, hpitch=-14, Lx=-0.30, Ly=0.06, Lpitch=40, Rx=0.25, Ry=0.10, tail=55, sqy=1.12, ear=-20, skpitch=10),
    dict(bx=1.05, by=-0.06, bpitch=12, npitch=18, n2pitch=8, hpitch=-12, Lx=-0.10, Ly=0.12, Rx=0.10, Ry=0.0, tail=50, sqy=1.06, ear=-15, skpitch=12),
    dict(bx=1.15, by=-0.03, bpitch=8, npitch=13, n2pitch=6, hpitch=-6, Lx=0.12, Ly=0.0, Rx=-0.08, Ry=0.08, Rpitch=20, tail=40, ear=-5, skpitch=8),
    dict(bx=1.18, by=-0.04, bpitch=4, npitch=8, n2pitch=3, hpitch=-2, Lx=0.05, Rx=0.0, tail=30, skpitch=4),
    dict(bx=1.12, by=-0.02, bpitch=2, npitch=8, hpitch=2, tail=20, skpitch=-3, sqy=1.02),
    dict(bx=0.95, by=-0.03, bpitch=0, npitch=4, Lx=-0.08, Ly=0.05, tail=12, skpitch=-1),
    dict(bx=0.7, by=-0.02, npitch=2, Rx=-0.06, Ry=0.05, tail=8),
]) + [(1.5, dict(bx=0.4, by=-0.03), 'lin')], contact=0.5, rig='boi', expr=[[0, 0], [0.15, 2], [1.0, 0]])

# ================================================================== CHIFRADA (golpe de chifre de lado; contato 0,5)
CH = dict(by=-0.04)
chifrada = Clip('chifrada', 1, seq([
    pose(CH),
    pose(CH, npitch=-10, nyaw=-12, hyaw=-24, hroll=-8, broll=4, troll=3, bx=-0.06, ear=25, Ly=0.06),
    pose(CH, npitch=-16, nyaw=-20, hyaw=-34, hroll=-12, broll=6, troll=4, bx=-0.10, ear=35, sqy=0.94, Ly=0.08, tail=25),
    # 3 GOLPE: varre os chifres para o outro lado e joga para cima
    pose(CH, npitch=14, nyaw=22, n2pitch=-10, hyaw=36, hroll=16, hpitch=-14, broll=-10, troll=-6, byaw=8, bx=0.18, by=0.06, ear=-20, sqy=1.08, jaw=14, tail=40, Ry=0.10, Rx=0.08),
    pose(CH, npitch=8, nyaw=24, n2pitch=-14, hyaw=38, hroll=14, hpitch=-18, broll=-12, troll=-8, byaw=9, bx=0.2, by=0.05, ear=-15, sqy=1.04, jaw=10, tail=36),
    pose(CH, npitch=2, nyaw=12, hyaw=18, hroll=6, hpitch=-6, broll=-5, troll=-3, byaw=4, bx=0.12, tail=20, jaw=4),
]) + [(1.0, pose(CH, bx=0.05), 'lin')], contact=0.5, rig='boi', expr=[[0, 2], [0.6, 0]])

# ================================================================== APANHA (recuo do golpe: amassa, cabeca para tras, treme 2 quadros)
apanha = Clip('apanha', 1, seq([
    dict(bx=-0.16, by=-0.08, bpitch=-10, npitch=-26, n2pitch=-12, hpitch=-14, sqy=0.86, ear=40, tail=50, jaw=20, skpitch=-8, Lx=-0.08, Rx=-0.12),
    dict(bx=-0.20, by=-0.06, bpitch=-8, npitch=-22, hpitch=-10, broll=3, sqy=0.92, ear=30, tail=40, jaw=16, Lx=-0.1, Rx=-0.14),
    dict(bx=-0.21, by=-0.06, bpitch=-7, npitch=-20, hpitch=-8, broll=-3, sqy=0.94, ear=25, tail=35, jaw=12, Lx=-0.1, Rx=-0.14),
    dict(bx=-0.18, by=-0.04, bpitch=-3, npitch=-8, hpitch=-2, sqy=1.0, ear=10, tail=20, jaw=4, Lx=-0.06, Rx=-0.08),
    dict(bx=-0.12, by=-0.03, bpitch=0, npitch=2, hpitch=2, ear=0, tail=10, Ly=0.06),
    dict(bx=-0.08, by=-0.03, npitch=0, tail=5),
]) + [(1.0, dict(bx=-0.05, by=-0.03), 'lin')], rig='boi', expr=[[0, 3], [0.5, 1], [0.84, 0]])

# ================================================================== TONTO (cabeca roda devagar, pernas bambas)
TON = []
for i in range(12):
    import math
    a = i / 12 * math.pi * 2
    TON.append(dict(broll=6 * math.sin(a), npitch=-10 + 6 * math.cos(a), hroll=14 * math.sin(a + 0.6), hyaw=10 * math.cos(a + 0.6),
                    by=-0.06 - 0.02 * math.cos(2 * a), Lx=0.04 * math.sin(a), Rx=-0.04 * math.sin(a), Lknee=-8, Rknee=-8,
                    Ly=0.04 * max(0, math.sin(a)), Ry=0.04 * max(0, -math.sin(a)), ear=-25, tailyaw=12 * math.sin(a - 0.8), jaw=6))
tonto = Clip('tonto', 2, seq(TON, 0, 1 / 6), loop=True, rig='boi', expr=[[0, 4]])

# ================================================================== CAI / MORRE (teatral, sem violencia) e CAIDO
# 1,5 batida: treme (respira), a frente ajoelha, tomba de lado devagar e deita; as fitas param (verlet assenta)
# a rolagem/inclinacao gira em torno do quadril (pivot 0,8 m); o export sobe o rig para nada atravessar o chao (floor=True)
ROLL = 1   # tomba pouco (deita como boi de verdade: barriga no chao, 34 graus de lado); a saia fica com a borda no chao
           # e a abertura nao aparece em nenhuma das duas cameras do duelo (frente-esquerda / tras-direita)
KNEEL = dict(Lx=0.10, Ly=0.0, Rx=0.10, Ry=0.0, Lpitch=-30, Rpitch=-30, pivot=0.8)
HALF_TUCK = dict(Lx=0.10, Ly=0.11, Rx=0.10, Ry=0.10, Lpitch=-25, Rpitch=-25, Lknee=6, Rknee=6)   # meio caminho (sem estalo de joelho)
cai = Clip('cai', 1.5, seq([
    dict(by=-0.03, npitch=-8, hpitch=-6, ear=10),
    dict(by=-0.03, npitch=-10, hpitch=-8, broll=2, ear=15),
    dict(by=-0.04, npitch=-6, hpitch=-6, broll=-2, ear=10),
    pose(KNEEL, by=-0.30, bpitch=10, npitch=0, hpitch=-2, ear=-10, tail=-10, sqy=0.95),
    pose(KNEEL, by=-0.42, bpitch=12, npitch=6, n2pitch=2, hpitch=0, ear=-20, tail=-15),
    pose(KNEEL, by=-0.45, bpitch=10, broll=14, npitch=8, n2pitch=3, hpitch=2, ear=-25, tail=-20, skroll=6),
    pose(KNEEL, HALF_TUCK, by=-0.45, bpitch=10, broll=ROLL * 30, npitch=20, hpitch=8, hroll=10, ear=-30, tail=-25, skroll=10),
    pose(KNEEL, Lx=0.10, Ly=0.22, Rx=0.10, Ry=0.20, Lpitch=-20, Rpitch=-20, Lknee=12, Rknee=12, by=-0.45, bpitch=12, broll=ROLL * 28, npitch=16, hpitch=6, hroll=18, ear=-35, tail=-30, skroll=8, skopen=0.3),
    pose(KNEEL, Lx=0.10, Ly=0.22, Rx=0.10, Ry=0.20, Lpitch=-20, Rpitch=-20, Lknee=12, Rknee=12, by=-0.65, bpitch=10, broll=ROLL * 33, npitch=18, n2pitch=6, hpitch=2, hroll=-18, nyaw=-6, n2yaw=-3, ear=-40, tail=-30, skopen=0.25, sqy=0.96),
]) + [(1.5, pose(KNEEL, Lx=0.10, Ly=0.22, Rx=0.10, Ry=0.20, Lpitch=-20, Rpitch=-20, Lknee=12, Rknee=12, by=-0.7, bpitch=8, broll=ROLL * 34, npitch=22, n2pitch=8, hpitch=4, hroll=-24, nyaw=-8, n2yaw=-4, hyaw=-6, ear=-40, tail=-30, skopen=0.15, sqy=0.9), 'lin')],
    hold=True, floor=True, rig='boi', expr=[[0, 1], [0.5, 1], [1.0, 3]])
CAIDO = pose(KNEEL, Lx=0.10, Ly=0.22, Rx=0.10, Ry=0.20, Lpitch=-20, Rpitch=-20, Lknee=12, Rknee=12, by=-0.7, bpitch=8, broll=ROLL * 34, npitch=22, n2pitch=8, hpitch=4, hroll=-24, nyaw=-8, n2yaw=-4, hyaw=-6, ear=-40, tail=-30, skopen=0.15, sqy=0.9)
caido = Clip('caido', 2, [(0, CAIDO, 'lin'), (2, CAIDO, 'lin')], loop=True, floor=True, rig='boi', expr=[[0, 3]])

# ================================================================== LEVANTA (o renascer, 2 batidas, 5 tempos)
# 1) a cabeca treme (respira)  2) os pes do brincante firmam  3) a frente sobe (ajoelhado, cabeca erguida)  4) pausa
# 5) sobe a traseira e sacode o corpo inteiro (squash 8%)
levanta = Clip('levanta', 2, seq([
    CAIDO,
    pose(CAIDO, hpitch=-4, hroll=16, ear=-30),
    pose(CAIDO, hpitch=2, hroll=22, ear=-38),
    pose(CAIDO, broll=ROLL * 30, by=-0.45, npitch=4, hpitch=-6, ear=-20),
    pose(KNEEL, HALF_TUCK, by=-0.38, broll=ROLL * 30, bpitch=6, npitch=-4, hpitch=-6, ear=-5, tail=-10, skopen=0.3),
    pose(KNEEL, by=-0.40, broll=8, bpitch=8, npitch=-14, n2pitch=-6, hpitch=-10, ear=10, tail=0, skopen=0.15),
    # 3 a frente sobe: traseira ainda baixa (focinho alto)
    pose(KNEEL, by=-0.28, broll=0, bpitch=-6, tpitch=-3, npitch=-8, n2pitch=-3, hpitch=0, Lx=0.04, Rx=0.04, ear=20, tail=10),
    pose(KNEEL, by=-0.24, bpitch=-7, tpitch=-4, npitch=-10, n2pitch=-4, hpitch=-2, Lx=0.02, Rx=0.02, ear=25, tail=15),
    # 4 pausa (segura)
    pose(KNEEL, by=-0.24, bpitch=-7, tpitch=-4, npitch=-10, n2pitch=-4, hpitch=-2, Lx=0.02, Rx=0.02, ear=25, tail=15),
    # 5 sobe a traseira e sacode
    dict(by=0.10, bpitch=-2, npitch=-20, n2pitch=-10, hpitch=-14, Ly=0.12, Ry=0.0, tail=50, sqy=1.08, ear=35, skopen=0.5),
    dict(by=0.04, bpitch=0, broll=8, npitch=-10, hroll=-10, hpitch=-6, Ry=0.10, tail=45, sqy=0.92, ear=20, skopen=0.8, skroll=8, jaw=10),
    dict(by=0.0, broll=-8, npitch=-6, hroll=10, hpitch=-4, Ly=0.08, tail=35, sqy=1.04, ear=30, skopen=0.5, skroll=-8, jaw=6),
]) + [(2.0, dict(by=0.0, npitch=-4, hpitch=-2, tail=20, ear=15), 'lin')], hold=True, floor=True, rig='boi', expr=[[0, 3], [0.33, 1], [1.0, 2], [1.6, 0]])

# ================================================================== MESURA (saudacao: ajoelha a frente, cabeca baixa)
mesura = Clip('mesura', 2, seq([
    dict(by=-0.03),
    pose(KNEEL, by=-0.10, bpitch=6, npitch=10, hpitch=4, ear=0),
    pose(KNEEL, by=-0.20, bpitch=14, tpitch=4, npitch=26, n2pitch=12, hpitch=10, ear=-15, tail=20),
    pose(KNEEL, by=-0.26, bpitch=18, tpitch=6, npitch=34, n2pitch=16, hpitch=12, ear=-20, tail=25, skopen=0.15),
]) + [(1.4, pose(KNEEL, by=-0.26, bpitch=18, tpitch=6, npitch=34, n2pitch=16, hpitch=12, ear=-20, tail=25, skopen=0.15), 'lin'),
      (2.0, dict(by=-0.03, npitch=4), 'out')], hold=True, rig='boi', expr=[[0, 0], [0.5, 1], [1.6, 0]])

# ================================================================== TOADA (canta: cabeca erguida, boca no ritmo)
TOA = dict(npitch=-24, n2pitch=-10, hpitch=-12, by=-0.03, ear=20)
toada = Clip('toada', 2, half_cycle([
    pose(TOA, jaw=26, by=-0.06, sqy=0.97, hroll=4, Ry=0.0, Ly=0.04, tailyaw=8),
    pose(TOA, jaw=22, by=-0.05, hroll=5, Ly=0.08, tailyaw=10),
    pose(TOA, jaw=8, by=-0.03, hroll=4, Ly=0.12, tailyaw=8),
    pose(TOA, jaw=24, by=-0.04, hroll=2, Ly=0.1, tailyaw=4, sqy=1.02),
    pose(TOA, jaw=18, by=-0.03, hroll=0, Ly=0.06, tailyaw=0),
    pose(TOA, jaw=6, by=-0.04, hroll=-2, Ly=0.02, tailyaw=-4),
]), loop=True, rig='boi', expr=[[0, 1]])

# ================================================================== COICE (aviso: rabo sobe, traseira arma; coice: traseira para cima)
coiceAviso = Clip('coiceAviso', 1, seq([
    dict(tail=60, bpitch=-4, by=-0.06, sqy=0.95, npitch=-6, ear=25, Ly=0.03),
    dict(tail=70, bpitch=-6, by=-0.07, sqy=0.94, npitch=-8, ear=30, Ry=0.03),
    dict(tail=75, bpitch=-6, by=-0.07, sqy=0.94, npitch=-8, ear=30),
    dict(tail=68, bpitch=-5, by=-0.06, sqy=0.95, npitch=-6, ear=25, Ly=0.03),
    dict(tail=72, bpitch=-6, by=-0.07, sqy=0.94, npitch=-8, ear=30, Ry=0.03),
    dict(tail=75, bpitch=-6, by=-0.07, sqy=0.94, npitch=-8, ear=30),
]), loop=True, rig='boi', expr=[[0, 2]])
coice = Clip('coice', 1, seq([
    dict(tail=80, bpitch=22, tpitch=6, by=0.10, npitch=20, hpitch=10, Lx=0.10, Rx=0.10, ear=-20, sqy=1.08, skpitch=12),
    dict(tail=85, bpitch=26, tpitch=8, by=0.14, npitch=22, hpitch=12, Lx=0.10, Rx=0.10, ear=-20, sqy=1.05, skpitch=16),
    dict(tail=70, bpitch=18, tpitch=4, by=0.08, npitch=16, hpitch=8, ear=-10, skpitch=10),
    dict(tail=50, bpitch=6, by=0.0, npitch=6, ear=0, sqy=0.94, skpitch=-4),
    dict(tail=40, bpitch=0, by=-0.04, ear=10, skpitch=-2),
    dict(tail=30, by=-0.03),
]) + [(1.0, dict(tail=25, by=-0.03), 'lin')], rig='boi', expr=[[0, 2], [0.5, 0]])

# ================================================================== RODOPIO (aviso abre a saia; giro de 90 graus por batida com batida-pausa)
rodopioAviso = Clip('rodopioAviso', 1, seq([dict(skopen=0.2 + 0.08 * i, by=0.02 * i, ear=20, npitch=-6, tail=20 + 4 * i, Ly=0.06 * (i % 2), Ry=0.06 * ((i + 1) % 2)) for i in range(6)]),
                    loop=True, rig='boi', expr=[[0, 2]])
ROD = []
for b in range(4):
    for i, (k, sq) in enumerate(zip([0, 0.55, 0.9, 1.06, 1.0, 1.0], [0.95, 1.04, 1.02, 1.0, 1.0, 0.97])):
        ROD.append(dict(byaw=-(b + k) * 90, by=0.14, skopen=1.0, sqy=sq, tail=40, ear=30, npitch=-8, hroll=8 * (1 - k),
                        Ly=0.10 if (i < 3) == (b % 2 == 0) else 0.0, Ry=0.10 if (i < 3) != (b % 2 == 0) else 0.0))
rodopio = Clip('rodopio', 4, seq(ROD), loop=True, rig='boi', expr=[[0, 0]])

# ================================================================== OFERTA (de lado, saia meio aberta, olha para o Tonho) e RODADA
OF = dict(byaw=50, bpitch=-4, skopen=0.45, nyaw=-14, hyaw=-20, npitch=-6, ear=10)
oferta = Clip('oferta', 2, half_cycle([
    pose(OF, by=-0.05, broll=2, Ly=0.0, sqy=0.97), pose(OF, by=-0.04, broll=3, Ly=0.06), pose(OF, by=-0.02, broll=3, Ly=0.12),
    pose(OF, by=-0.02, broll=2, Ly=0.10), pose(OF, by=-0.03, broll=1, Ly=0.05), pose(OF, by=-0.04, broll=0),
]), loop=True, rig='boi', expr=[[0, 1]])
oferta.keys = [(t, dict(P, byaw=50, nyaw=-14, hyaw=-20), e) for t, P, e in oferta.keys]   # a orientacao nao espelha
ROA = [dict(byaw=-i * 30, by=0.2, skopen=1.0, npitch=-10, tail=30, ear=25, sqy=1.0 if i % 3 else 0.96,
            Ly=0.08 if i % 6 < 3 else 0.0, Ry=0.0 if i % 6 < 3 else 0.08) for i in range(12)]
rodada = Clip('rodada', 2, seq(ROA), loop=True, rig='boi', expr=[[0, 0]])

# ================================================================== ESPERA e FESTA
espera = Clip('espera', 2, half_cycle([dict(by=-0.03, hpitch=4, npitch=-2, ear=5), dict(by=-0.035, hpitch=5, ear=8), dict(by=-0.03, hpitch=4, ear=5),
                                       dict(by=-0.025, hpitch=3, Ly=0.03), dict(by=-0.025, hpitch=3, Ly=0.04), dict(by=-0.03, hpitch=4, Ly=0.01)]),
              loop=True, rig='boi', expr=[[0, 1]])
# festa: pulinhos alegres no tempo, cabeca balanca e joga os chifres, saia aberta
FES = [
    dict(by=-0.08, sqy=0.92, broll=-6, npitch=6, hroll=-10, skopen=0.5, ear=-10, tail=30, tailyaw=10, jaw=8),
    dict(by=0.12, sqy=1.08, broll=-2, npitch=-16, hpitch=-10, hroll=-4, skopen=0.7, ear=40, tail=60, tailyaw=0, jaw=20, Ly=0.12, Ry=0.10),
    dict(by=0.18, sqy=1.04, broll=4, npitch=-18, hpitch=-12, hroll=6, skopen=0.8, ear=40, tail=55, tailyaw=-10, jaw=16, Ly=0.14, Ry=0.12),
    dict(by=0.08, sqy=1.0, broll=6, npitch=-6, hpitch=-4, hroll=10, skopen=0.7, ear=20, tail=40, tailyaw=-12, jaw=8, Ly=0.06, Ry=0.04),
    dict(by=-0.04, sqy=0.94, broll=4, npitch=4, hroll=6, skopen=0.55, ear=0, tail=30, tailyaw=-6),
    dict(by=-0.02, sqy=1.0, broll=0, npitch=2, hroll=0, skopen=0.5, ear=10, tail=30),
]
festa = Clip('festa', 2, half_cycle(FES), loop=True, rig='boi', expr=[[0, 1]])

CLIPS = [bambole, correPovo, raspada, investida, chifrada, apanha, tonto, cai, caido, levanta, mesura, toada,
         coiceAviso, coice, rodopioAviso, rodopio, oferta, rodada, espera, festa]
