"""Analise do CSV do CameraLogTest (REV_CAMERA): saltos, tremidas, FOV que pula, lente perto de malha.

uso: python camlog.py camlog_piloto.csv [--top 40]
Medidas em pixels da tela PSX (480x270): giro de 1 px = fov/270 graus.
"""
import csv, math, sys, statistics as S
from collections import defaultdict

W, H = 480, 270


def load(path):
    rows = []
    with open(path, newline='', encoding='utf8') as f:
        for r in csv.DictReader(f):
            for k in list(r):
                if k not in ('phase', 'mode', 'key', 'act', 'scn'):
                    try:
                        r[k] = float(r[k])
                    except ValueError:
                        pass
            rows.append(r)
    return rows


def vec(r, a):
    return (r[a + 'x'], r[a + 'y'], r[a + 'z'])


def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def dot(a, b): return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]
def norm(a): return math.sqrt(dot(a, a))


def ang(a, b):
    na, nb = norm(a), norm(b)
    if na < 1e-9 or nb < 1e-9:
        return 0.0
    return math.degrees(math.acos(max(-1, min(1, dot(a, b) / (na * nb)))))


def analyze(rows, top=40):
    n = len(rows)
    ev = []
    dpos = [0.0] * n; drot = [0.0] * n; dfov = [0.0] * n; dsub = [0.0] * n
    for i in range(1, n):
        a, b = rows[i - 1], rows[i]
        dpos[i] = norm(sub(vec(b, 'p'), vec(a, 'p')))
        fovpx = b['fov'] / H  # graus por pixel
        drot[i] = (ang(vec(a, 'f'), vec(b, 'f')) + 0.5 * ang(vec(a, 'u'), vec(b, 'u'))) / fovpx
        dfov[i] = b['fov'] - a['fov']
        dsub[i] = math.hypot((b['svx'] - a['svx']) * W, (b['svy'] - a['svy']) * H) if b['svz'] > 0 and a['svz'] > 0 else 0
    def med(arr, i, r=15):
        lo, hi = max(1, i - r), min(n, i + r + 1)
        w = sorted(arr[lo:hi]); return w[len(w) // 2] if w else 0
    for i in range(1, n):
        a, b = rows[i - 1], rows[i]
        keych = a['key'] != b['key']
        modech = a['mode'] != b['mode']
        phasech = a['phase'] != b['phase']
        dt = b['dt']
        tag = ('CUT ' if keych else '') + ('MODE ' if modech else '') + ('PHASE ' if phasech else '') + ('HIT ' if b['hit'] else '') + ('PAUSE ' if b['paused'] or a['paused'] else '') + ('DTSPIKE ' if dt > 0.045 else '')
        mp, mr = med(dpos, i), med(drot, i)
        if dpos[i] > max(0.35, 5 * mp) and dpos[i] > 0.05:
            ev.append((dpos[i] / max(0.05, mp), 'pos-jump', i, f"{dpos[i]:.2f} u (med {mp:.3f})", tag))
        if drot[i] > max(6, 5 * mr):
            ev.append((drot[i] / max(1, mr), 'rot-jump', i, f"{drot[i]:.1f} px (med {mr:.2f})", tag))
        if abs(dfov[i]) > 1.0 and abs(dfov[i]) > 5 * max(0.05, med([abs(x) for x in dfov], i)):
            ev.append((abs(dfov[i]) * 3, 'fov-pop', i, f"{dfov[i]:+.2f} deg", tag))
        if b['dAct'] < 0.6:
            ev.append(((0.6 - b['dAct']) * 20, 'near-actor', i, f"{b['dAct']:.2f} u {b['act']}", tag))
        if b['dScn'] < 0.25:
            ev.append(((0.25 - b['dScn']) * 20, 'near-scenery', i, f"{b['dScn']:.2f} u {b['scn']}", tag))
    # tremida: reversao de direcao do movimento (posicao) e do giro, por janela de 1 batida
    rev = defaultdict(lambda: [0, 0, 0.0])
    for i in range(2, n):
        v1 = sub(vec(rows[i - 1], 'p'), vec(rows[i - 2], 'p')); v2 = sub(vec(rows[i], 'p'), vec(rows[i - 1], 'p'))
        k = int(math.floor(rows[i]['sb']))
        rev[k][1] += 1
        if norm(v1) > 0.004 and norm(v2) > 0.004 and dot(v1, v2) < 0:
            rev[k][0] += 1
        # tremida do Tonho na tela: segunda diferenca em px
        if i >= 2 and rows[i]['svz'] > 0:
            a, b, c = rows[i - 2], rows[i - 1], rows[i]
            ddx = (c['svx'] - 2 * b['svx'] + a['svx']) * W; ddy = (c['svy'] - 2 * b['svy'] + a['svy']) * H
            rev[k][2] = max(rev[k][2], math.hypot(ddx, ddy))
    # agrupa eventos proximos (mesmo tipo a menos de 6 quadros)
    ev.sort(key=lambda e: e[2])
    merged = []
    for e in ev:
        if merged and merged[-1][1] == e[1] and e[2] - merged[-1][2] < 6:
            if e[0] > merged[-1][0]: merged[-1] = e
            continue
        merged.append(e)
    merged.sort(key=lambda e: -e[0])
    nc = [e for e in merged if e[1] in ('pos-jump', 'rot-jump', 'fov-pop') and 'CUT' not in e[4] and 'MODE' not in e[4] and 'PHASE' not in e[4]]
    cuts = [e for e in merged if e[1] in ('pos-jump', 'rot-jump') and ('CUT' in e[4] or 'PHASE' in e[4])]
    near = [e for e in merged if e[1].startswith('near')]
    print(f"RESUMO: saltos SEM corte={len(nc)}  saltos em corte/fase={len(set(rows[e[2]]['sb'] for e in cuts))}  perto da lente={len(near)}")
    print(f"quadros={n} sb {rows[0]['sb']:.1f}..{rows[-1]['sb']:.1f}  dt med={S.median(r['dt'] for r in rows)*1000:.1f} ms  max={max(r['dt'] for r in rows)*1000:.0f} ms")
    print("\n== eventos (score, tipo, sb, quadro, valor, contexto) ==")
    for s, t, i, v, tag in merged[:top]:
        r = rows[i]; p = rows[i - 1]
        print(f"{s:7.1f} {t:13s} sb={r['sb']:7.2f} f={int(r['f']):6d} {v:34s} [{tag.strip()}] {p['phase']}/{p['mode']}/{p['key']} -> {r['phase']}/{r['mode']}/{r['key']}")
    print("\n== tremida por batida (reversoes de direcao >25% dos quadros, ou Tonho na tela com 2a diferenca > 3 px) ==")
    for k in sorted(rev):
        c, t, j = rev[k]
        if t and (c / t > 0.25 or j > 3):
            md = [r for r in rows if int(math.floor(r['sb'])) == k]
            print(f"sb {k:4d}: reversoes {c}/{t}  tela 2a dif max {j:.1f} px  modo={md[0]['mode']} {md[0]['key']}")
    print("\n== trocas de chave ==")
    for i in range(1, n):
        if rows[i]['key'] != rows[i - 1]['key'] or rows[i]['phase'] != rows[i - 1]['phase']:
            print(f"sb={rows[i]['sb']:7.2f} f={int(rows[i]['f'])} {rows[i-1]['phase']}/{rows[i-1]['key']} -> {rows[i]['phase']}/{rows[i]['key']} dpos={dpos[i]:.2f} drot={drot[i]:.1f}px dfov={dfov[i]:+.1f}")
    return merged


if __name__ == '__main__':
    top = 40
    if '--top' in sys.argv: top = int(sys.argv[sys.argv.index('--top') + 1])
    analyze(load(sys.argv[1]), top)
