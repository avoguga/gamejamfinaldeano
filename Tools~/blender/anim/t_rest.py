import sys, os; sys.path.insert(0, os.path.dirname(__file__))
import lib
OUT = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/'
rig = lib.Rig(os.path.join(lib.CHARS, 'tonho.glb'), 'tonho')
scn, cam = lib.setup_render()
P = dict(Lraise=40, Laz=0, Relb=60, Rraise=20, Raz=90)
D, off, scl, pos = lib.solve_person(rig, P)
rig.write(D, off, scl)
for v in ['front', 'side', 'tq']: lib.shoot(scn, cam, v, OUT + 'rest_' + v + '.png')
