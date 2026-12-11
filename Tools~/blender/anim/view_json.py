# Previa do anim.json (o que a Unity recebe), voltando da convencao Unity para o Blender.
# blender -b --factory-startup --python view_json.py -- <glb> <root> <rig> clip,clip [views]
import sys, os, json; sys.path.insert(0, os.path.dirname(__file__))
import lib
from mathutils import Quaternion, Vector, Matrix
A = sys.argv[sys.argv.index('--') + 1:]
glb, root, rigid, ids = A[0], A[1], A[2], A[3].split(',')
views = A[4].split(',') if len(A) > 4 else ['side', 'tq']
OUT = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/frames/'
doc = json.load(open(os.path.join(lib.ROOT, 'Assets/_Project/Data/Import/anim.json'), encoding='utf-8'))
rig = lib.Rig(os.path.join(lib.CHARS, glb), root)
scn, cam = lib.setup_render(300, 230)
Ct = lib.C.transposed()
for cid in ids:
    c = doc['clips'][rigid][cid]
    for f in range(c['n']):
        D, off, scl = {}, {}, {}
        for b, t in c['bones'].items():
            x, y, z, w = t['r'][f * 4:f * 4 + 4]
            m = Ct @ Quaternion((w, x, y, z)).to_matrix() @ lib.C
            D[b] = m.to_quaternion()
            if 'p' in t: off[b] = Ct @ Vector(t['p'][f * 3:f * 3 + 3])
            if 's' in t: s = t['s'][f * 3:f * 3 + 3]; scl[b] = (s[0], s[2], s[1])
        rig.write(D, off, scl)
        for v in views: lib.shoot(scn, cam, v, OUT + 'J%s_%s_%02d.png' % (cid, v, f))
    print('CLIP', cid, c['n'])
