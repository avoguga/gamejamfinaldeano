import sys, os; sys.path.insert(0, os.path.dirname(__file__))
import lib
from lib import Clip
OUT = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/frames/'
rig = lib.Rig(os.path.join(lib.CHARS, 'tonho.glb'), 'tonho')
scn, cam = lib.setup_render(200, 270)
for i, P in enumerate([dict(hfwd=30), dict(Lraise=90, Laz=0, Rraise=90, Raz=90), dict(Lfz=0.2, Lfy=0.1), dict(htw=30), dict(hside=20)]):
    D, off, scl, pos = lib.solve_person(rig, P); rig.write(D, off, scl)
    print('POS head', pos['head'], 'footL', pos['footL'])
    for v in ['side', 'front']: lib.shoot(scn, cam, v, OUT + 'ax_%s_%02d.png' % (v, i))
