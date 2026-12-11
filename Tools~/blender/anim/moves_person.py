# ANIMADOR: passos do Tonho (e dos brincantes com o mesmo rig), chaveados quadro a quadro a 12 fps (6 por batida).
# Convencoes das chaves: ver lib.solve_person. Lado "L" = ossos *L (lado -X); a espada fica na mao R.
# Espada sempre por mira (swaim): swp = 0 em pe, 90 a frente, 180 para baixo (negativo = para tras); swy + = lado R.
from lib import Clip, pose

# ------------------------------------------------------------------ espelho de parametros (lado da passada)
NEG = ('hside', 'htw', 'cside', 'ctw', 'dside', 'dtw', 'ryaw', 'rx', 'hx', 'hatside')
def mirror(P):
    o = {}
    for k, v in P.items():
        if k[0] in 'LR' and len(k) > 1 and k[1].islower():
            o[('R' if k[0] == 'L' else 'L') + k[1:]] = v
        elif k in NEG: o[k] = -v
        else: o[k] = v
    return o

def cycle(frames, half_beats=1.0, ease='lin', sword=None, keep=()):
    """frames = quadros da meia volta (passada R); a 2a metade e o espelho. sword = lista com a mira (swp, swy) dos
    quadros da volta inteira; keep = chaves do braco da espada que NAO espelham (ficam iguais nas duas metades)."""
    n = len(frames); dt = half_beats / n
    ks = [(i * dt, dict(f), ease) for i, f in enumerate(frames)]
    for i, f in enumerate(frames):
        m = mirror(f)
        for k in keep:
            if k in f: m[k] = f[k]
            if ('L' + k[1:]) in f and k[0] == 'R': pass
        ks.append((half_beats + i * dt, m, ease))
    if sword:
        for i, (t, P, e) in enumerate(ks):
            P['swp'], P['swy'] = sword[i]
    for t, P, e in ks: P['swaim'] = 1
    return ks

GUARD = dict(swaim=1, hy=-0.05, hfwd=4, htw=6, cfwd=2, ctw=-6, Lraise=35, Laz=95, Lelb=75, Rraise=50, Raz=20, Relb=75,
             swp=55, swy=-10, Rfz=0.06, Lfz=-0.05, Rfx=0.02, Lfx=0.02, Lknee=10, Rknee=10, Lpitch=10)

# ================================================================== CORRIDA (1 passada por batida, com fase de voo)
# 0 contato R  1 amortece  2 passagem  3 voo  4 alcance  5 pre-contato  | 6..11 espelho (contato L)
RUN = [
    dict(hy=-0.03, hfwd=10, htw=12, hside=4, hx=0.015, cfwd=6, ctw=-20, cside=-3, dfwd=-8, dtw=8,
         Rfz=0.20, Rfy=0.0, Rpitch=-18, Lfz=-0.24, Lfy=0.10, Lpitch=45, Lknee=4, Rknee=4,
         Lraise=48, Laz=-8, Lelb=100, Lwfwd=10, Rraise=44, Raz=172, Relb=55, hatfwd=-3, sqy=1.0),
    dict(hy=-0.085, hfwd=12, htw=8, hside=6, hx=0.02, cfwd=9, ctw=-15, cside=-4, dfwd=-9, dtw=6,
         Rfz=0.06, Rfy=0.0, Rpitch=0, Lfz=-0.16, Lfy=0.24, Lpitch=70, Lknee=6, Rknee=4,
         Lraise=34, Laz=-6, Lelb=105, Rraise=30, Raz=170, Relb=60, hatfwd=5, sqy=0.95),
    dict(hy=-0.045, hfwd=11, htw=2, hside=3, hx=0.015, cfwd=8, ctw=-5, cside=-2, dfwd=-8, dtw=2,
         Rfz=-0.09, Rfy=0.0, Rpitch=22, Lfz=0.02, Lfy=0.24, Lpitch=35, Lknee=6, Rknee=2,
         Lraise=10, Laz=0, Lelb=90, Rraise=10, Raz=180, Relb=75, hatfwd=4, sqy=1.0),
    dict(hy=0.03, hfwd=9, htw=-6, hside=-1, hx=0.0, cfwd=6, ctw=8, cside=1, dfwd=-6, dtw=-2,
         Rfz=-0.24, Rfy=0.09, Rpitch=50, Lfz=0.13, Lfy=0.20, Lpitch=8, Lknee=4, Rknee=2,
         Lraise=28, Laz=175, Lelb=60, Rraise=32, Raz=-6, Relb=95, hatfwd=-2, sqy=1.035),
    dict(hy=0.015, hfwd=9, htw=-10, hside=-3, hx=-0.01, cfwd=6, ctw=16, cside=2, dfwd=-7, dtw=-6,
         Rfz=-0.22, Rfy=0.20, Rpitch=72, Lfz=0.22, Lfy=0.08, Lpitch=-8, Lknee=4, Rknee=4,
         Lraise=40, Laz=172, Lelb=55, Rraise=44, Raz=-8, Relb=100, hatfwd=-5, sqy=1.02),
    dict(hy=-0.01, hfwd=10, htw=-12, hside=-4, hx=-0.015, cfwd=6, ctw=19, cside=3, dfwd=-8, dtw=-8,
         Rfz=-0.25, Rfy=0.14, Rpitch=55, Lfz=0.22, Lfy=0.02, Lpitch=-16, Lknee=4, Rknee=4,
         Lraise=44, Laz=172, Lelb=55, Rraise=46, Raz=-8, Relb=100, hatfwd=-4, sqy=1.0),
]
# espada carregada em pe, inclinando com o balanco do braco R (atras -> ponta para tras; frente -> ponta a frente)
# notas do lead (11/12): cabeca/chapeu estaveis (<= 4 graus), pouco quique vertical
for _f, _hy, _hat in zip(RUN, [-0.02, -0.05, -0.03, 0.02, 0.01, -0.005], [-1, 3, 2, -1, -3, -2]):
    _f['hy'] = _hy; _f['hatfwd'] = _hat; _f['dfwd'] = 0; _f.pop('dside', None)
RUN_SWORD = [(-25, 10), (-20, 10), (0, 10), (20, 5), (30, 0), (30, 0), (30, 0), (25, 0), (5, 5), (-15, 10), (-25, 10), (-25, 10)]
corrida = Clip('corrida', 2, cycle(RUN, 1.0, sword=RUN_SWORD), loop=True, squash=True)

# ================================================================== PISADA do Guerreiro (passo marcado, bate o pe no tempo)
# 0 pisa R (peso desce)  1 assenta  2 peso passa  3 sobe o joelho L (antecipacao)  4 joelho no alto  5 desce rapido
PIS_ARMS = dict(Lraise=40, Laz=95, Lelb=75, Rraise=58, Raz=25, Relb=70)
PIS = [
    pose(PIS_ARMS, hy=-0.075, hfwd=4, htw=8, hside=-5, hx=0.035, cfwd=2, ctw=-10, cside=5, dfwd=4, dtw=2, dside=-3,
         Rfz=0.03, Rfy=0.0, Rpitch=0, Rfx=0.03, Lfz=-0.02, Lfy=0.03, Lpitch=18, Lfx=0.02, Lknee=12, Rknee=12, sqy=0.94,
         Rraise=50, Relb=85, hatfwd=6, hatside=-2),
    pose(PIS_ARMS, hy=-0.06, hfwd=3, htw=7, hside=-4, hx=0.04, cfwd=1, ctw=-9, cside=4, dfwd=1, dtw=2, dside=-2,
         Rfz=0.03, Rfy=0.0, Rpitch=0, Rfx=0.03, Lfz=-0.03, Lfy=0.05, Lpitch=25, Lfx=0.02, Lknee=12, Rknee=12, sqy=0.98,
         Rraise=54, Relb=78, hatfwd=3, hatside=-3),
    pose(PIS_ARMS, hy=-0.04, hfwd=2, htw=4, hside=-2, hx=0.045, cfwd=0, ctw=-5, cside=2, dfwd=0, dtw=1,
         Rfz=0.03, Rfy=0.0, Rpitch=0, Rfx=0.03, Lfz=0.03, Lfy=0.14, Lpitch=30, Lfx=0.02, Lknee=14, Rknee=12, sqy=1.0,
         Rraise=58, Relb=72, hatfwd=0, hatside=-2),
    pose(PIS_ARMS, hy=-0.025, hfwd=0, htw=0, hside=2, hx=0.045, cfwd=-2, ctw=0, cside=-1, dfwd=-2, dtw=0,
         Rfz=0.03, Rfy=0.0, Rpitch=0, Rfx=0.03, Lfz=0.08, Lfy=0.26, Lpitch=25, Lfx=0.03, Lknee=16, Rknee=10, sqy=1.02,
         Rraise=64, Relb=66, hatfwd=-3, hatside=0),
    pose(PIS_ARMS, hy=-0.02, hfwd=-1, htw=-3, hside=3, hx=0.04, cfwd=-3, ctw=3, cside=-2, dfwd=-3, dtw=-1,
         Rfz=0.03, Rfy=0.0, Rpitch=0, Rfx=0.03, Lfz=0.09, Lfy=0.30, Lpitch=18, Lfx=0.03, Lknee=16, Rknee=10, sqy=1.03,
         Rraise=66, Relb=62, hatfwd=-4, hatside=1),
    pose(PIS_ARMS, hy=-0.05, hfwd=2, htw=-5, hside=1, hx=0.02, cfwd=0, ctw=5, cside=-1, dfwd=2, dtw=-1,
         Rfz=0.03, Rfy=0.01, Rpitch=6, Rfx=0.03, Lfz=0.04, Lfy=0.06, Lpitch=4, Lfx=0.03, Lknee=14, Rknee=12, sqy=1.0,
         Rraise=56, Relb=75, hatfwd=-2, hatside=2),
]
for _f, _hy, _hat in zip(PIS, [-0.07, -0.068, -0.045, -0.03, -0.025, -0.05], [3, 3, 0, -2, -3, -1]):
    _f['hy'] = _hy; _f['hatfwd'] = _hat; _f['dfwd'] = 0; _f['dside'] = 0; _f['hatside'] = max(-2, min(2, _f.get('hatside', 0)))
# 1 quadro segurado no contato (pe chapado na batida): o quadro 1 repete o 0, so desamassa um pouco
PIS[1] = dict(PIS[0], sqy=0.96)
# espada em pe, "batendo" o tempo: a ponta cai a frente na pisada e volta
PIS_SWORD = [(28, 8), (28, 8), (10, 8), (0, 8), (-4, 8), (14, 8)] * 2
pisada = Clip('pisada', 2, cycle(PIS, 1.0, sword=PIS_SWORD, keep=('Rraise', 'Raz', 'Relb', 'Lraise', 'Laz', 'Lelb')), loop=True, squash=True)

# ================================================================== CORTE (resposta "laco"/golpe; contato em 0,5)
def K(t, *parts, e='lin', **kw): return (t, pose(GUARD, *parts, **kw), e)
CA = dict(hy=-0.13, hfwd=13, htw=22, ctw=26, cfwd=10, cside=-6, hx=0.03, hz=0.04, Rraise=85, Raz=-30, Relb=8, swp=95, swy=-25,
          Lraise=55, Laz=150, Lelb=20, Rfz=0.26, Rfy=0.0, Rpitch=0, Lfz=-0.20, Lfy=0.0, Lpitch=35, Rknee=6, hatfwd=6, dfwd=-4, dlevel=0.5)
corte = Clip('corte', 8 / 6, [
    K(0 / 6),
    # 1-2 antecipacao: enrola o tronco para tras, espada por cima do ombro, peso no pe de tras
    K(1 / 6, hy=-0.07, hfwd=-2, htw=-14, ctw=-24, cfwd=-6, cside=6, hx=-0.02, Rraise=150, Raz=40, Relb=95, swp=-110, swy=30,
      Lraise=62, Laz=60, Lelb=40, Rfz=0.10, Rfy=0.05, Rpitch=-10, hatfwd=-3, dfwd=4),
    K(2 / 6, hy=-0.08, hfwd=-5, htw=-20, ctw=-32, cfwd=-10, cside=8, hx=-0.03, Rraise=168, Raz=60, Relb=115, swp=-140, swy=40,
      Lraise=72, Laz=50, Lelb=30, Rfz=0.12, Rfy=0.08, Rpitch=-15, hatfwd=-4, dfwd=6, sqy=0.97),
    # 3 CONTATO: corta na diagonal, pisa forte a frente; quadro de smear (lamina esticada)
    K(3 / 6, CA, sqy=0.92, swlen=1.6),
    # 4 segura o impacto (1 quadro), a lamina so desliza um pouco
    K(4 / 6, CA, sqy=0.94, swp=108, swy=-35, Rraise=78, Raz=-38),
    # 5 continuacao: passa do ponto e cruza o corpo para baixo
    K(5 / 6, hy=-0.12, hfwd=15, htw=28, ctw=34, cfwd=11, cside=-7, hx=0.03, hz=0.04, Rraise=45, Raz=-60, Relb=12, swp=150, swy=-70,
      Lraise=58, Laz=160, Lelb=25, Rfz=0.26, Lfz=-0.20, Lpitch=35, Rknee=6, hatfwd=7, dfwd=-2, dlevel=0.6, sqy=0.98),
    # 6-8 recuperacao lenta para a guarda
    K(6 / 6, hy=-0.10, hfwd=12, htw=22, ctw=20, cfwd=9, hz=0.03, Rraise=42, Raz=-35, Relb=35, swp=125, swy=-45,
      Lraise=50, Laz=140, Lelb=40, Rfz=0.21, Lfz=-0.17, Lpitch=28, hatfwd=4),
    K(7 / 6, hy=-0.07, hfwd=7, htw=12, ctw=4, cfwd=5, hz=0.01, Rraise=48, Raz=5, Relb=62, swp=80, swy=-20,
      Lraise=40, Laz=110, Lelb=60, Rfz=0.11, Lfz=-0.09, Lpitch=15, hatfwd=2),
    K(8 / 6),
], contact=0.5, legs=0.65, expr=[[0.45, 2], [0.9, 1]], squash=True)

# CORTE B: reves (de baixo, cruzando, para cima e para fora)
CB = dict(hy=-0.12, hfwd=6, htw=-24, ctw=-30, cfwd=6, cside=8, hx=-0.03, hz=0.03, Rraise=120, Raz=75, Relb=8, swp=60, swy=85,
          Lraise=62, Laz=-30, Lelb=40, Rfz=0.16, Rfx=0.10, Lfz=-0.16, Lpitch=25, hatfwd=-4, hatside=-4, dfwd=-3, dlevel=0.5)
corteB = Clip('corteB', 8 / 6, [
    K(0 / 6),
    K(1 / 6, hy=-0.08, hfwd=8, htw=24, ctw=26, cfwd=8, cside=-5, hx=0.02, Rraise=60, Raz=-70, Relb=60, swp=130, swy=-80,
      Lraise=30, Laz=120, Lelb=60, Lfz=-0.08, hatfwd=3, dfwd=2),
    K(2 / 6, hy=-0.10, hfwd=12, htw=30, ctw=34, cfwd=12, cside=-6, hx=0.03, Rraise=42, Raz=-95, Relb=75, swp=150, swy=-95,
      Lraise=25, Laz=130, Lelb=65, Lfz=-0.10, hatfwd=4, dfwd=3, sqy=0.96),
    K(3 / 6, CB, sqy=0.93, swlen=1.6),
    K(4 / 6, CB, sqy=0.95, swp=48, swy=92, Rraise=128, Raz=82),
    K(5 / 6, hy=-0.10, hfwd=2, htw=-30, ctw=-36, cfwd=2, cside=9, hx=-0.03, hz=0.03, Rraise=150, Raz=95, Relb=20, swp=15, swy=100,
      Lraise=52, Laz=-20, Lelb=50, Rfz=0.16, Rfx=0.10, Lfz=-0.16, Lpitch=25, hatfwd=-5, hatside=-3, dfwd=-3, dlevel=0.6, sqy=0.99),
    K(6 / 6, hy=-0.08, hfwd=3, htw=-20, ctw=-24, Rraise=120, Raz=70, Relb=35, swp=25, swy=70,
      Lraise=45, Laz=20, Lelb=55, Rfz=0.13, Rfx=0.07, Lfz=-0.12, Lpitch=18, hatfwd=-3, hatside=-2),
    K(7 / 6, hy=-0.06, hfwd=3, htw=-6, ctw=-10, Rraise=80, Raz=40, Relb=60, swp=40, swy=20,
      Lraise=38, Laz=75, Lelb=65, Rfz=0.09, Rfx=0.03, hatfwd=-1),
    K(8 / 6),
], contact=0.5, legs=0.65, expr=[[0.45, 2], [0.9, 1]], squash=True)

# ================================================================== GIRO / ESTRELA (esquiva da chifrada; em 0,5 sai do chao)
giro = Clip('giro', 1, [
    K(0 / 6),
    K(1 / 6, hy=-0.12, hfwd=14, htw=-14, ctw=-16, cfwd=10, Rraise=40, Raz=60, Relb=90, Lraise=50, Laz=110, Lelb=80, swp=60, swy=40,
      Lfz=-0.02, Rfz=0.04, Lknee=18, Rknee=18, Lpitch=0, sqy=0.93, hatfwd=6, dfwd=-10, ryaw=10),
    K(2 / 6, hy=-0.17, hfwd=20, htw=-20, ctw=-22, cfwd=14, Rraise=30, Raz=70, Relb=100, Lraise=40, Laz=120, Lelb=90, swp=70, swy=50,
      Lfz=-0.02, Rfz=0.04, Lknee=22, Rknee=22, Lpitch=0, sqy=0.88, hatfwd=9, dfwd=-12, ryaw=20),
    # 3 sai do chao girando: estica tudo, braco e espada abertos (silhueta de estrela)
    K(3 / 6, ry=0.22, hy=0.0, hfwd=-4, htw=10, ctw=10, cfwd=-6, Rraise=110, Raz=90, Relb=5, swp=80, swy=90, Lraise=115, Laz=90, Lelb=10,
      Lfz=0.05, Lfy=0.12, Lpitch=40, Rfz=-0.02, Rfy=0.0, Rpitch=45, sqy=1.08, hatfwd=-8, ryaw=-100, dtw=70, dlevel=0.4),
    K(4 / 6, ry=0.30, hy=0.0, hfwd=0, Rraise=105, Raz=90, Relb=5, swp=85, swy=90, Lraise=110, Laz=90, Lelb=15,
      Lfz=0.08, Lfy=0.18, Lpitch=40, Rfz=0.0, Rfy=0.06, Rpitch=40, sqy=1.04, hatfwd=-4, hatside=8, ryaw=-210, dtw=-75, dlevel=0.4),
    K(5 / 6, ry=0.12, hy=-0.02, hfwd=4, Rraise=140, Raz=60, Relb=20, swp=30, swy=50, Lraise=80, Laz=100, Lelb=30,
      Lfz=0.03, Lfy=0.14, Lpitch=30, Rfz=0.02, Rfy=0.02, Rpitch=20, hatfwd=2, hatside=5, ryaw=-372, dtw=-10),
    # aterrissa em pose: espada no alto
    K(1.0, hy=-0.11, hfwd=6, htw=8, ctw=-4, Rraise=165, Raz=40, Relb=20, swp=-5, swy=10, Lraise=70, Laz=100, Lelb=20,
      Rfz=0.12, Lfz=-0.10, Lknee=16, Rknee=16, sqy=0.93, hatfwd=7, ryaw=-360),
], contact=0.5, legs=1, expr=[[0.4, 1]], squash=False)

# ================================================================== TESOURA (salto de tesoura, contato 0,5 = no ar, pernas cruzando)
tesoura = Clip('tesoura', 1, [
    K(0 / 6),
    # 1-2 agacha fundo (antecipacao), bracos descem para tras
    K(1 / 6, hy=-0.14, hfwd=14, cfwd=10, dfwd=-8, Rraise=30, Raz=-150, Relb=20, swp=150, swy=-20, Lraise=35, Laz=-150, Lelb=20,
      Lknee=20, Rknee=20, Lfz=-0.02, Rfz=0.04, sqy=0.92, hatfwd=4),
    K(2 / 6, hy=-0.20, hfwd=20, cfwd=14, dfwd=-10, Rraise=40, Raz=-160, Relb=15, swp=160, swy=-20, Lraise=45, Laz=-160, Lelb=15,
      Lknee=24, Rknee=24, Lfz=-0.02, Rfz=0.04, sqy=0.86, hatfwd=6),
    # 3 NO AR: perna L chuta a frente, R para tras (tesoura), bracos e espada para o alto
    K(3 / 6, ry=0.30, hy=0.0, hfwd=-6, cfwd=-8, dfwd=4, Rraise=170, Raz=20, Relb=10, swp=-10, swy=10, Lraise=150, Laz=60, Lelb=20,
      Lfz=0.30, Lfy=0.30, Lpitch=-20, Rfz=-0.20, Rfy=0.20, Rpitch=60, sqy=1.1, hatfwd=-4),
    # 4 troca no ar (o pe de tras passa a frente)
    K(4 / 6, ry=0.34, hy=0.0, hfwd=-4, cfwd=-6, Rraise=172, Raz=20, Relb=10, swp=-12, swy=10, Lraise=150, Laz=60, Lelb=20,
      Lfz=-0.18, Lfy=0.22, Lpitch=60, Rfz=0.28, Rfy=0.30, Rpitch=-20, sqy=1.06, hatfwd=-3),
    # 5 aterrissa amortecendo
    K(5 / 6, ry=0.04, hy=-0.16, hfwd=14, cfwd=8, Rraise=110, Raz=40, Relb=30, swp=40, swy=20, Lraise=90, Laz=90, Lelb=30,
      Rfz=0.14, Lfz=-0.10, Lknee=22, Rknee=22, sqy=0.88, hatfwd=6),
    K(1.0, hy=-0.09, hfwd=6, Rfz=0.10, Lfz=-0.08, sqy=0.97),
], contact=0.5, legs=1, expr=[[0.3, 1], [0.5, 2], [0.9, 0]], squash=False)

# ================================================================== TROPECO (erro: tropeca a frente, quase cai, se recompoe; 2 batidas, sem contato)
tropeco = Clip('tropeco', 2, [
    K(0 / 6, hy=-0.10, hfwd=26, cfwd=18, dfwd=-14, dlevel=0.4, Rraise=70, Raz=60, Relb=40, swp=120, swy=60, Lraise=80, Laz=60, Lelb=30,
      Rfz=-0.20, Rfy=0.06, Rpitch=40, Lfz=0.10, hz=0.06, sqy=0.94, hatfwd=12),
    K(1 / 6, hy=-0.16, hfwd=34, cfwd=24, dfwd=-18, dlevel=0.3, Rraise=100, Raz=50, Relb=20, swp=130, swy=70, Lraise=110, Laz=50, Lelb=20,
      Rfz=0.30, Rfy=0.10, Rpitch=0, Lfz=-0.10, Lfy=0.04, Lpitch=40, hz=0.16, sqy=0.9, hatfwd=18, hatside=6),
    K(2 / 6, hy=-0.20, hfwd=30, cfwd=20, dfwd=-14, dlevel=0.3, Rraise=120, Raz=70, Relb=30, swp=110, swy=80, Lraise=130, Laz=70, Lelb=30,
      Rfz=0.34, Lfz=-0.16, Lpitch=30, Rknee=20, Lknee=20, hz=0.22, sqy=0.88, hatfwd=16, hatside=8),
    # 3-4 balanca os bracos (moinho), segura o peso
    K(3 / 6, hy=-0.16, hfwd=18, cfwd=10, cside=6, dfwd=-6, Rraise=160, Raz=90, Relb=20, swp=20, swy=90, Lraise=60, Laz=100, Lelb=20,
      Rfz=0.30, Lfz=-0.10, Lfy=0.06, hz=0.24, hatfwd=10, hatside=4),
    K(4 / 6, hy=-0.14, hfwd=12, cfwd=6, cside=-6, Rraise=70, Raz=100, Relb=20, swp=90, swy=90, Lraise=160, Laz=90, Lelb=20,
      Rfz=0.28, Lfz=-0.06, hz=0.25, hatfwd=6, hatside=-4),
    K(6 / 6, hy=-0.10, hfwd=6, Rfz=0.20, Lfz=0.0, hz=0.26, hatfwd=3, Relb=60),
    # 8 sacode a cabeca e volta para a guarda
    K(8 / 6, hy=-0.08, dtw=12, hz=0.18, Rfz=0.02, Lfz=0.14, Lfy=0.06),
    K(9 / 6, hy=-0.08, dtw=-12, hz=0.10, Rfz=0.10, Rfy=0.06, Lfz=0.02),
    K(10 / 6, hy=-0.09, hz=0.04, Rfz=0.04, Lfz=-0.02),
    K(12 / 6, e='out'),   # volta ao lugar (o ator nao anda: o deslocamento zera)
], legs=1, expr=[[0, 3], [0.6, 4], [1.5, 0]], squash=True)

# ================================================================== ESTOCADA (2 batidas, contato 1 = a estocada chega na batida)
ES = dict(hy=-0.16, hfwd=18, htw=-10, ctw=-18, cfwd=14, hz=0.22, Rraise=88, Raz=-4, Relb=2, swp=92, swy=-4,
          Lraise=95, Laz=-170, Lelb=10, Rfz=0.42, Rpitch=-6, Lfz=-0.26, Lpitch=30, Rknee=8, Lknee=4, hatfwd=6, dfwd=-8, dlevel=0.6)
estocada = Clip('estocada', 2, [
    K(0 / 6),
    # recolhe: espada recua ao lado do quadril, ponta a frente, peso atras (anticipacao longa, 1 batida)
    K(2 / 6, hy=-0.10, hfwd=-4, htw=10, ctw=16, cfwd=-4, hz=-0.06, Rraise=40, Raz=-100, Relb=110, swp=88, swy=0,
      Lraise=70, Laz=-10, Lelb=40, Rfz=0.10, Lfz=-0.10, hatfwd=-2),
    K(4 / 6, hy=-0.13, hfwd=-6, htw=14, ctw=20, cfwd=-6, hz=-0.10, Rraise=36, Raz=-110, Relb=125, swp=90, swy=0,
      Lraise=80, Laz=-10, Lelb=30, Rfz=0.12, Rfy=0.04, Lfz=-0.12, sqy=0.95, hatfwd=-3),
    K(5 / 6, hy=-0.14, hfwd=-7, htw=16, ctw=22, cfwd=-7, hz=-0.11, Rraise=34, Raz=-112, Relb=130, swp=90, swy=0,
      Lraise=82, Laz=-10, Lelb=28, Rfz=0.16, Rfy=0.10, Rpitch=-10, Lfz=-0.12, sqy=0.93, hatfwd=-3),
    # 6 CONTATO: estocada longa, braco esticado, perna da frente em avanco (lunge), braco livre para tras
    K(6 / 6, ES, sqy=0.9, swlen=1.5),
    K(7 / 6, ES, sqy=0.93),
    K(9 / 6, ES, hy=-0.14, hfwd=14, cfwd=10, Rraise=80, Relb=10, swp=84),
    K(12 / 6, e='out'),
], contact=1, legs=1, expr=[[0.9, 2], [1.5, 1]], squash=True)

# ================================================================== MESURA (saudacao: chapeu a frente, curva-se, 2 batidas)
MES = dict(hy=-0.10, hfwd=34, cfwd=20, dfwd=-4, dlevel=0.2, Rraise=50, Raz=60, Relb=40, swp=150, swy=60,
           Lraise=60, Laz=-30, Lelb=90, Rfz=-0.10, Rfx=0.04, Lfz=0.10, Lknee=14, Rknee=14, hatfwd=6)
mesura = Clip('mesura', 2, [
    K(0 / 6),
    K(2 / 6, hy=-0.04, hfwd=-4, cfwd=-4, Rraise=120, Raz=80, Relb=20, swp=60, swy=90, Lraise=110, Laz=20, Lelb=60, Rfz=-0.04, sqy=1.02),
    K(4 / 6, MES),
    K(5 / 6, MES, hy=-0.11, hfwd=36),
    K(9 / 6, MES, hy=-0.11, hfwd=36),
    K(12 / 6, e='out'),
], legs=1, expr=[[0, 3], [1.4, 1]], squash=False)

# ================================================================== CRUZADO (contra-golpe: espada cruza o corpo em X e abre; contato 0,5)
cruzado = Clip('cruzado', 1.5, [
    K(0 / 6),
    # 1-2 fecha: espada cruza no peito para o lado L, tronco torce, encolhe
    K(1 / 6, hy=-0.09, htw=16, ctw=26, cfwd=6, Rraise=70, Raz=-80, Relb=110, swp=30, swy=-80, Lraise=40, Laz=60, Lelb=100, Lfz=-0.08, sqy=0.96),
    K(2 / 6, hy=-0.12, htw=22, ctw=34, cfwd=8, Rraise=75, Raz=-95, Relb=120, swp=20, swy=-95, Lraise=45, Laz=50, Lelb=110, Lfz=-0.10, sqy=0.93, hatfwd=4),
    # 3 CONTATO: abre em leque para o lado R, perna R avanca de lado
    K(3 / 6, hy=-0.15, htw=-18, ctw=-26, cfwd=4, hx=0.04, Rraise=95, Raz=95, Relb=5, swp=95, swy=95, Lraise=80, Laz=100, Lelb=10,
      Rfx=0.16, Rfz=0.06, Lfz=-0.08, Rknee=14, sqy=0.92, swlen=1.5, hatside=3),
    K(4 / 6, hy=-0.15, htw=-20, ctw=-28, cfwd=4, hx=0.04, Rraise=92, Raz=100, Relb=5, swp=98, swy=104, Lraise=80, Laz=100, Lelb=10,
      Rfx=0.16, Rfz=0.06, Lfz=-0.08, Rknee=14, sqy=0.94, hatside=2),
    K(6 / 6, hy=-0.11, htw=-10, ctw=-14, hx=0.02, Rraise=70, Raz=70, Relb=30, swp=80, swy=60, Lraise=50, Laz=100, Lelb=50, Rfx=0.08, Rfz=0.05),
    K(9 / 6, e='out'),
], contact=0.5, legs=1, expr=[[0.4, 2], [1.0, 0]], squash=True)

# ================================================================== TOUREIO (capa: o lenco/espada passa rente ao Boi; contato 0,5 = o Boi passa)
toureio = Clip('toureio', 2, [
    K(0 / 6),
    # 1-2 oferece: braco livre estendido de lado (a capa), corpo de perfil, pes plantados
    K(2 / 6, hy=-0.08, htw=-30, ctw=-20, cside=6, dfwd=0, dtw=30, Lraise=95, Laz=20, Lelb=10, Rraise=60, Raz=120, Relb=40, swp=150, swy=120,
      Rfz=-0.10, Lfz=0.08, hatside=-2),
    # 3 CONTATO: o Boi passa, o corpo arqueia para tras (veronica), braco livre varre por cima
    K(3 / 6, hy=-0.10, hfwd=-10, htw=-40, ctw=-30, cfwd=-12, cside=8, dtw=40, dlevel=0.6, Lraise=150, Laz=60, Lelb=10, Rraise=70, Raz=140, Relb=30,
      swp=160, swy=140, Rfz=-0.14, Lfz=0.10, sqy=1.03, hatfwd=-3),
    K(4 / 6, hy=-0.10, hfwd=-12, htw=-60, ctw=-46, cfwd=-12, dtw=50, dlevel=0.6, Lraise=160, Laz=100, Lelb=10, Rraise=70, Raz=150, Relb=30,
      swp=165, swy=150, Rfz=-0.14, Lfz=0.10, hatfwd=-3),
    # 5-7 vira acompanhando o Boi, recolhe a capa, peito estufado
    K(6 / 6, hy=-0.07, hfwd=-6, htw=-20, ctw=-10, cfwd=-8, ryaw=-60, Lraise=120, Laz=140, Lelb=40, Rraise=50, Raz=110, Relb=60, swp=120, swy=90),
    K(9 / 6, hy=-0.05, hfwd=-8, cfwd=-10, ryaw=-20, Lraise=40, Laz=95, Lelb=75, Rraise=60, Raz=30, Relb=60, swp=10, swy=10, hatfwd=-2),
    K(12 / 6, e='out'),
], contact=0.5, legs=1, expr=[[0.4, 2], [1.0, 1]], squash=False)

# ================================================================== LACO LONGO (nota longa: gira o laco/espada acima da cabeca, 1 volta por batida)
LL = []
for i in range(6):
    import math as _m
    a = i / 6 * 360
    LL.append(dict(swaim=1, hy=-0.07 + 0.02 * _m.cos(_m.radians(a * 2)), hfwd=2, htw=4 * _m.sin(_m.radians(a)), ctw=8 * _m.sin(_m.radians(a)),
                   Rraise=160, Raz=20 + 40 * _m.cos(_m.radians(a)), Relb=30, swp=70, swy=a - 180, swr=a,
                   Lraise=40, Laz=95, Lelb=75, Rfz=0.06, Lfz=-0.05, Lknee=12, Rknee=12, hatfwd=0, dfwd=0))
lacoLongo = Clip('lacoLongo', 1, [(i / 6, P, 'lin') for i, P in enumerate(LL)], loop=True, legs=0.5, expr=[[0, 1]])

# ================================================================== VIBRA (comemora: espada no alto, pulinhos) e PALMA (bate palma com o povo)
vibra = Clip('vibra', 1, [
    K(0 / 6, hy=-0.12, hfwd=8, Rraise=150, Raz=40, Relb=30, swp=-10, swy=0, Lraise=150, Laz=-40, Lelb=30, Lknee=20, Rknee=20, sqy=0.9),
    K(1 / 6, ry=0.10, hy=0.0, hfwd=-4, Rraise=178, Raz=20, Relb=5, swp=0, swy=0, Lraise=170, Laz=-30, Lelb=5, Lfy=0.06, Rfy=0.04, Lpitch=30, Rpitch=30, sqy=1.08),
    K(2 / 6, ry=0.14, hy=0.0, hfwd=-6, Rraise=178, Raz=20, Relb=5, swp=-5, swy=0, Lraise=172, Laz=-30, Lelb=5, Lfy=0.08, Rfy=0.06, Lpitch=35, Rpitch=35, sqy=1.04),
    K(3 / 6, ry=0.08, hy=0.0, hfwd=-3, Rraise=172, Raz=30, Relb=10, swp=5, swy=0, Lraise=165, Laz=-35, Lelb=10, Lfy=0.04, Rfy=0.03, sqy=1.02),
    K(4 / 6, hy=-0.08, hfwd=4, Rraise=160, Raz=35, Relb=20, swp=0, swy=0, Lraise=155, Laz=-38, Lelb=20, Lknee=14, Rknee=14, sqy=0.95),
    K(5 / 6, hy=-0.11, hfwd=7, Rraise=152, Raz=40, Relb=28, swp=-8, swy=0, Lraise=150, Laz=-40, Lelb=28, Lknee=18, Rknee=18, sqy=0.92),
], loop=True, legs=1, expr=[[0, 1]], squash=True)
palma = Clip('palma', 2, cycle([
    pose(PIS[0], Lraise=70, Laz=-20, Lelb=80, Rraise=70, Raz=-10, Relb=85, hatfwd=2),
    pose(PIS[1], Lraise=70, Laz=-18, Lelb=80, Rraise=70, Raz=-8, Relb=85),
    pose(PIS[2], Lraise=65, Laz=20, Lelb=70, Rraise=65, Raz=25, Relb=75),
    pose(PIS[3], Lraise=68, Laz=30, Lelb=65, Rraise=68, Raz=35, Relb=70),
    pose(PIS[4], Lraise=70, Laz=10, Lelb=75, Rraise=70, Raz=15, Relb=80),
    pose(PIS[5], Lraise=70, Laz=-15, Lelb=80, Rraise=70, Raz=-5, Relb=85),
], 1.0, sword=[(20, -20)] * 12), loop=True, legs=1, squash=True)

# ================================================================== SENTADO (cansado no checkpoint: sentado no chao, respira, espada no colo)
SEN = dict(swaim=1, hy=-0.42, hz=-0.10, hfwd=-10, cfwd=16, dfwd=-6, dlevel=0.6, Lfz=0.22, Lfy=0.0, Lpitch=-20, Lfx=0.08, Lknee=30,
           Rfz=0.26, Rfy=0.0, Rpitch=-25, Rfx=0.06, Rknee=30, Lraise=30, Laz=40, Lelb=60, Rraise=35, Raz=-20, Relb=70, swp=90, swy=-80, hatfwd=4)
sentado = Clip('sentado', 2, [
    (0 / 6, pose(SEN), 'lin'),
    (3 / 6, pose(SEN, hy=-0.41, cfwd=12, dfwd=-9, sqy=1.02), 'lin'),   # inspira: peito sobe
    (6 / 6, pose(SEN, hy=-0.415, cfwd=10, dfwd=-10, sqy=1.03), 'lin'),
    (9 / 6, pose(SEN, hy=-0.425, cfwd=18, dfwd=-4, sqy=0.98), 'lin'),   # expira: cabeca cai um pouco
    (12 / 6, pose(SEN), 'lin'),
], loop=True, legs=1, expr=[[0, 3]])

# ================================================================== CORTE FORTE (ESPELHO): clipe separado que COMECA no quadro de contato
# o gameplay chama SetMove("corteForte", b, 1, alt) no dsp do contato, por cima do corte/estocada pre-armado (que ja fez a
# antecipacao). 1 batida: impacto segurado 2 quadros com lamina longa, avanco curto, continuacao que passa do ponto ate o
# chao e recuperacao para a guarda. contato 0 = o primeiro quadro ja e o golpe. alt 1 espelha.
CF = pose(CA, hy=-0.16, hfwd=18, cfwd=14, htw=28, ctw=32, hz=0.10, Rfz=0.34, Lfz=-0.26, Lpitch=45, Rraise=80, Raz=-36, swp=100, swy=-30)
corteForte = Clip('corteForte', 1, [
    K(0 / 6, CF, sqy=0.88, swlen=1.9),
    K(1 / 6, CF, sqy=0.9, swlen=1.3, swp=106, swy=-36),
    K(2 / 6, hy=-0.18, hfwd=24, htw=36, ctw=40, cfwd=16, cside=-8, hx=0.03, hz=0.12, Rraise=30, Raz=-70, Relb=5, swp=168, swy=-80,
      Lraise=70, Laz=170, Lelb=15, Rfz=0.36, Lfz=-0.28, Lpitch=50, Rknee=8, hatfwd=8, dfwd=-2, dlevel=0.5, sqy=0.96),
    K(3 / 6, hy=-0.17, hfwd=22, htw=38, ctw=42, cfwd=15, cside=-8, hx=0.03, hz=0.12, Rraise=28, Raz=-74, Relb=5, swp=172, swy=-84,
      Lraise=72, Laz=172, Lelb=15, Rfz=0.36, Lfz=-0.28, Lpitch=50, Rknee=8, hatfwd=7, dfwd=-2, dlevel=0.5, sqy=0.98),
    K(4 / 6, hy=-0.11, hfwd=12, htw=18, ctw=14, cfwd=8, hz=0.07, Rraise=42, Raz=-30, Relb=40, swp=118, swy=-40,
      Lraise=50, Laz=140, Lelb=40, Rfz=0.22, Lfz=-0.16, Lpitch=26, hatfwd=4),
    K(5 / 6, hy=-0.07, hfwd=6, htw=8, ctw=2, cfwd=4, hz=0.02, Rraise=48, Raz=10, Relb=65, swp=70, swy=-15,
      Lraise=38, Laz=105, Lelb=65, Rfz=0.09, Lfz=-0.07, Lpitch=12, hatfwd=1),
    K(6 / 6),
], contact=0, legs=0.75, expr=[[0, 2], [0.7, 1]], squash=True)

CLIPS = [corrida, pisada, corte, corteB, giro, tesoura, tropeco, estocada, mesura, cruzado, toureio, lacoLongo, vibra, palma, sentado, corteForte]

# ================================================================== MASCARADOS (mesmo rig "person"; sem mira de espada: a bexiga/chicote segue a mao)
# ginga provocadora larga: quadril joga de lado, bracos abertos chamando, cabeca balanca (pode, eles sao palhacos)
MG = dict(hy=-0.08, hfwd=6, Lknee=14, Rknee=14, Lfx=0.08, Rfx=0.08, Lelb=40, Relb=40)
mascGinga = Clip('mascGinga', 2, cycle([
    pose(MG, hx=0.06, hside=8, cside=-12, dside=-8, dlevel=0.3, Lraise=70, Laz=110, Rraise=40, Raz=70, Rfy=0.0, Lfy=0.0, hy=-0.10, sqy=0.95),
    pose(MG, hx=0.07, hside=9, cside=-14, dside=-10, dlevel=0.3, Lraise=80, Laz=115, Rraise=36, Raz=60, Lfy=0.06, Lfz=0.04),
    pose(MG, hx=0.05, hside=6, cside=-10, dside=-6, dlevel=0.3, Lraise=84, Laz=110, Rraise=40, Raz=60, Lfy=0.14, Lfz=0.06, Lpitch=20),
    pose(MG, hx=0.02, hside=2, cside=-4, dside=0, dlevel=0.3, Lraise=76, Laz=100, Rraise=50, Raz=75, Lfy=0.12, Lfz=0.04, Lpitch=15, hy=-0.06),
    pose(MG, hx=-0.01, hside=-2, cside=3, dside=4, dlevel=0.3, Lraise=60, Laz=95, Rraise=62, Raz=90, Lfy=0.04, hy=-0.07),
    pose(MG, hx=-0.03, hside=-5, cside=8, dside=6, dlevel=0.3, Lraise=48, Laz=90, Rraise=68, Raz=100, hy=-0.09),
]), loop=True, legs=1)
for _t, _P, _e in mascGinga.keys: _P.pop('swaim', None)

# golpe: arma por cima da cabeca, pula para a frente e bate (contato 0,5 = a batida do obstaculo)
MB = dict(hy=-0.06, Lknee=10, Rknee=10)
mascGolpe = Clip('mascGolpe', 1.5, [
    (0 / 6, pose(MB), 'lin'),
    (1 / 6, pose(MB, hy=-0.10, hfwd=-8, cfwd=-12, dfwd=6, dlevel=0.4, Rraise=170, Raz=20, Relb=70, Lraise=60, Laz=-10, Lelb=30,
                 Rfz=0.10, Lfz=-0.06, sqy=0.95, hz=-0.04), 'lin'),
    (2 / 6, pose(MB, hy=-0.12, hfwd=-12, cfwd=-16, dfwd=8, dlevel=0.4, Rraise=178, Raz=10, Relb=100, Lraise=70, Laz=-15, Lelb=20,
                 Rfz=0.12, Lfz=-0.08, sqy=0.92, hz=-0.06), 'lin'),
    # 3 GOLPE
    (3 / 6, pose(MB, hy=-0.16, hfwd=22, cfwd=18, dfwd=-6, dlevel=0.5, Rraise=95, Raz=-10, Relb=5, Lraise=40, Laz=120, Lelb=20,
                 Rfz=0.30, Lfz=-0.24, Lpitch=35, sqy=0.9, hz=0.10), 'lin'),
    (4 / 6, pose(MB, hy=-0.16, hfwd=22, cfwd=18, dfwd=-6, dlevel=0.5, Rraise=88, Raz=-14, Relb=8, Lraise=40, Laz=120, Lelb=20,
                 Rfz=0.30, Lfz=-0.24, Lpitch=35, sqy=0.93, hz=0.10), 'lin'),
    (5 / 6, pose(MB, hy=-0.13, hfwd=16, cfwd=12, dlevel=0.5, Rraise=50, Raz=-30, Relb=10, Lraise=45, Laz=110, Lelb=30,
                 Rfz=0.28, Lfz=-0.22, Lpitch=30, hz=0.10), 'lin'),
    (7 / 6, pose(MB, hy=-0.09, hfwd=8, cfwd=6, Rraise=40, Raz=30, Relb=40, Lraise=40, Laz=90, Lelb=40, Rfz=0.16, Lfz=-0.12, hz=0.05), 'lin'),
    (9 / 6, pose(MB), 'out'),
], contact=0.5, legs=1, expr=[[0, 2], [1.0, 0]], squash=True)

# apanha: leva o golpe do Tonho, a mascara voa (modelo), recua cambaleando de costas, bracos para cima; termina rindo (vira brincante)
mascApanha = Clip('mascApanha', 1.5, [
    (0 / 6, pose(MB, hy=-0.12, hfwd=-22, cfwd=-20, dfwd=14, dlevel=0.2, Rraise=150, Raz=80, Relb=30, Lraise=150, Laz=80, Lelb=30,
                 hz=-0.12, Lfz=-0.10, Rfz=0.12, Rfy=0.06, Rpitch=-20, sqy=0.9, hatfwd=-20), 'lin'),
    (1 / 6, pose(MB, hy=-0.10, hfwd=-26, cfwd=-22, dfwd=16, dlevel=0.2, Rraise=165, Raz=70, Relb=40, Lraise=160, Laz=75, Lelb=40,
                 hz=-0.20, Lfz=-0.20, Rfz=0.02, Rfy=0.10, Rpitch=-30, hatfwd=-30), 'lin'),
    (2 / 6, pose(MB, hy=-0.11, hfwd=-20, cfwd=-16, dfwd=10, dlevel=0.3, cside=8, Rraise=140, Raz=90, Relb=50, Lraise=150, Laz=85, Lelb=30,
                 hz=-0.26, Lfz=-0.10, Lfy=0.08, Rfz=-0.22, hatfwd=-20), 'lin'),
    (3 / 6, pose(MB, hy=-0.12, hfwd=-12, cfwd=-8, cside=-8, dlevel=0.3, Rraise=120, Raz=100, Relb=60, Lraise=125, Laz=95, Lelb=50,
                 hz=-0.30, Lfz=-0.24, Rfz=-0.14, Rfy=0.06), 'lin'),
    (5 / 6, pose(MB, hy=-0.09, hfwd=4, cfwd=8, dfwd=-6, Rraise=60, Raz=60, Relb=80, Lraise=60, Laz=60, Lelb=80, hz=-0.32, sqy=0.96), 'lin'),
    (7 / 6, pose(MB, hy=-0.07, hfwd=0, cfwd=-6, dfwd=8, Rraise=150, Raz=60, Relb=20, Lraise=150, Laz=60, Lelb=20, hz=-0.32, Lfy=0.1), 'lin'),
    (8 / 6, pose(MB, hz=-0.16, Rfy=0.06, Rfz=0.10), 'lin'),
    (9 / 6, pose(MB), 'out'),
], legs=1, expr=[[0, 3], [0.6, 1], [1.1, 0]], squash=True)

MASC_CLIPS = [mascGinga, mascGolpe, mascApanha]
CLIPS = CLIPS + MASC_CLIPS
