# ANIMADOR: povo (plateia), 12 fps. Loops baratos de 1-2 batidas; a fase (0-3 quadros) e a amplitude (+-20%) variam por pessoa
# na Unity (DancePlayer.PoseCrowdBaked). Chaves: ver lib.solve_povo.
import lib
from lib import Clip

SOLVER = lib.solve_povo
BONES = lib.POVO_BONES
ORTHO = 2.4
RES = (200, 240)
VIEWS = ['front', 'side', 'tq']

def M(P):
    o = {}
    for k, v in P.items():
        if k[0] in 'LR' and len(k) > 1 and k[1].islower(): o[('R' if k[0] == 'L' else 'L') + k[1:]] = v
        elif k in ('bx', 'roll', 'yaw'): o[k] = -v
        else: o[k] = v
    return o

def seq(frames, dt=1 / 6):
    return [(i * dt, f, 'lin') for i, f in enumerate(frames)]

def half_cycle(frames):
    return seq(frames + [M(f) for f in frames])

CLAP = dict(Lraise=75, Laz=-19, Rraise=75, Raz=-19, Ltw=-30, Rtw=-30)
OPEN = dict(Lraise=70, Laz=10, Rraise=70, Raz=10, Ltw=-20, Rtw=-20)
# palmas: as maos batem NA batida (quadro 0), abrem e voltam; o corpo desce na palma
palmas = Clip('palmas', 1, seq([
    dict(CLAP, by=-0.03, sqy=0.96, lean=4),
    dict(CLAP, Lraise=78, Rraise=78, Laz=-15, Raz=-15, by=-0.02, lean=3),
    dict(OPEN, by=0.0, lean=1),
    dict(OPEN, Laz=16, Raz=16, by=0.01, sqy=1.02),
    dict(OPEN, Laz=6, Raz=6, by=0.0),
    dict(CLAP, Laz=-12, Raz=-12, by=-0.01, lean=2),
]), loop=True, rig='povo')
# balanco: corpo vai de um lado ao outro (1 lado por batida), bracos soltos atrasados 1 quadro, palma no alto a cada 2
BAL = [
    dict(bx=0.04, roll=10, by=-0.02, Lraise=20, Laz=40, Rraise=12, Raz=20, sqy=0.97),
    dict(bx=0.05, roll=11, by=-0.01, Lraise=26, Laz=45, Rraise=16, Raz=26),
    dict(bx=0.04, roll=8, by=0.0, Lraise=22, Laz=40, Rraise=14, Raz=22),
    dict(bx=0.0, roll=2, by=0.01, Lraise=14, Laz=30, Rraise=14, Raz=30),
    dict(bx=-0.01, roll=-2, by=0.0, Lraise=12, Laz=24, Rraise=18, Raz=36),
    dict(bx=-0.03, roll=-7, by=-0.01, Lraise=12, Laz=20, Rraise=20, Raz=40),
]
balanco = Clip('balanco', 2, half_cycle(BAL), loop=True, rig='povo')
# acena: um braco no alto balanca (o "ooo"), o outro na cintura
UP = dict(Rraise=12, Raz=40, Rtw=0)
acena = Clip('acena', 2, half_cycle([
    dict(UP, Lraise=165, Laz=40, roll=-4, by=-0.02, sqy=0.97),
    dict(UP, Lraise=168, Laz=55, roll=-5, by=-0.01),
    dict(UP, Lraise=166, Laz=70, roll=-5, by=0.0),
    dict(UP, Lraise=162, Laz=78, roll=-4, by=0.01),
    dict(UP, Lraise=164, Laz=66, roll=-3, by=0.0),
    dict(UP, Lraise=166, Laz=50, roll=-3, by=-0.01),
]), loop=True, rig='povo')
acena.keys = [(t, dict(P), e) for t, P, e in acena.keys]
# acena nao espelha o braco: a segunda metade volta (ida e volta do mesmo braco)
_h = [k[1] for k in acena.keys[:6]]
acena.keys = seq(_h + [dict(P, Laz=120 - P['Laz']) for P in _h])
# pulinho (vibra/comemora): os dois bracos para cima, pula na batida
pulinho = Clip('pulinho', 1, seq([
    dict(Lraise=150, Laz=50, Rraise=150, Raz=50, by=-0.06, sqy=0.9, lean=6),
    dict(Lraise=170, Laz=30, Rraise=170, Raz=30, by=0.10, sqy=1.08, lean=-2),
    dict(Lraise=172, Laz=25, Rraise=172, Raz=25, by=0.16, sqy=1.04, lean=-3),
    dict(Lraise=168, Laz=35, Rraise=168, Raz=35, by=0.12, lean=-1),
    dict(Lraise=160, Laz=45, Rraise=160, Raz=45, by=0.03, sqy=0.98),
    dict(Lraise=150, Laz=50, Rraise=150, Raz=50, by=-0.04, sqy=0.93, lean=4),
]), loop=True, rig='povo')

CLIPS = [palmas, balanco, acena, pulinho]
