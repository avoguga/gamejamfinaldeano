import sys, os; sys.path.insert(0, os.path.dirname(__file__))
import lib, moves_person
rig = lib.Rig('C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/modelador/out/tonho.glb', 'tonho')
print('BONES', list(rig.rest.keys()), 'blade', rig.blade())
for o in __import__('bpy').data.objects:
    if o.name == 'Icosphere': o.hide_render = True
scn, cam = lib.setup_render(200, 270)
OUT = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/frames/'
for c in moves_person.CLIPS:
    for f in range(c.nframes()):
        D, off, scl, pos = lib.solve_person(rig, c.params_at(f / c.fpb)); rig.write(D, off, scl)
        for v in ['side', 'tq']: lib.shoot(scn, cam, v, OUT + 'S%s_%s_%02d.png' % (c.id, v, f), 2.9)
