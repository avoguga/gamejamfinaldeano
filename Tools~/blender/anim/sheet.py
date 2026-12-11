import sys, glob, os
from PIL import Image, ImageDraw
D = 'C:/Users/User/AppData/Local/Temp/claude/s/499805297770/scratchpad/anim/frames/'
for cid in sys.argv[1].split(','):
    views = sys.argv[2].split(',') if len(sys.argv) > 2 else ['side', 'tq']
    rows = []
    for v in views:
        fs = sorted(glob.glob(D + '%s_%s_*.png' % (cid, v)))
        rows.append([Image.open(f) for f in fs])
    w, h = rows[0][0].size; n = max(len(r) for r in rows)
    s = Image.new('RGB', (w * n, h * len(rows)), (20, 20, 20)); d = ImageDraw.Draw(s)
    for j, r in enumerate(rows):
        for i, im in enumerate(r): s.paste(im, (i * w, j * h)); d.text((i * w + 4, j * h + 4), str(i), fill=(255, 255, 0))
    s.save(D + '../sheet_%s.png' % cid)
