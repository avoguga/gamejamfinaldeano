# blender --background --factory-startup --python preview.py -- <glb> <root> <modulo> [clip,clip] [views]
import sys, os; sys.path.insert(0, os.path.dirname(__file__))
import importlib, lib
A = sys.argv[sys.argv.index('--') + 1:]
glb, root, mod = A[0], A[1], A[2]
only = A[3].split(',') if len(A) > 3 and A[3] != '-' else None
views = A[4].split(',') if len(A) > 4 else ['side', 'tq']
OUT = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/frames/'
os.makedirs(OUT, exist_ok=True)
M = importlib.import_module(mod)
rig = lib.Rig(os.path.join(lib.CHARS, glb), root)
scn, cam = lib.setup_render(*getattr(M, 'RES', (200, 270)))
for c in M.CLIPS:
    if only and c.id not in only: continue
    for f in range(c.nframes()):
        P = c.params_at(f / c.fpb)
        D, off, scl, pos = M.SOLVER(rig, P) if hasattr(M, 'SOLVER') else lib.solve_person(rig, P)
        rig.write(D, off, scl)
        for v in views: lib.shoot(scn, cam, v, OUT + '%s_%s_%02d.png' % (c.id, v, f), getattr(M, 'ORTHO', 2.6))
    print('CLIP', c.id, c.nframes())
