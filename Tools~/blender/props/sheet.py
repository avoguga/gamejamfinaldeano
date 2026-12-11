# Compose preview cells (rendered by teclas.py / obstaculos.py) into one sheet. python sheet.py <cells_dir> <out.png> <prefix,...> <view,...>
import sys, os
from PIL import Image, ImageDraw
cells, out, rows, cols = sys.argv[1], sys.argv[2], sys.argv[3].split(','), sys.argv[4].split(',')
ims = [[Image.open(os.path.join(cells, '%s_%s.png' % (r, c))).convert('RGB') for c in cols] for r in rows]
def up(im, h):  # small cells: nearest upscale to the row height
    k = max(1, h // im.height); return im.resize((im.width * k, im.height * k), Image.NEAREST)
H = max(im.height for row in ims for im in row)
ims = [[up(im, H) if im.height < H else im for im in row] for row in ims]
W = [max(ims[r][c].width for r in range(len(rows))) for c in range(len(cols))]
pad, lab = 4, 16
sheet = Image.new('RGB', (sum(W) + pad * (len(cols) + 1), (H + lab + pad) * len(rows) + pad), (11, 14, 26))
d = ImageDraw.Draw(sheet)
for r, row in enumerate(ims):
    y = pad + r * (H + lab + pad); x = pad
    for c, im in enumerate(row):
        d.text((x + 2, y + 2), '%s  %s' % (rows[r], cols[c]), fill=(242, 226, 196))
        sheet.paste(im, (x, y + lab)); x += W[c] + pad
sheet.save(out); print(out, sheet.size)
