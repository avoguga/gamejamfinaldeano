"""Folhas de contato das tiras do CameraLogTest: python sheet.py <pasta_tiras> <saida_prefixo> [colunas]"""
import os, sys, re
from collections import defaultdict
from PIL import Image, ImageDraw

src, out = sys.argv[1], sys.argv[2]
cols = int(sys.argv[3]) if len(sys.argv) > 3 else 4
groups = defaultdict(list)
for f in sorted(os.listdir(src)):
    m = re.match(r's(.+)_f(\d+)\.png', f)
    if m: groups[m.group(1)].append((int(m.group(2)), f))
for g, fs in groups.items():
    fs.sort(); ims = [Image.open(os.path.join(src, f)).convert('RGB') for _, f in fs]
    w, h = ims[0].size; rows = (len(ims) + cols - 1) // cols
    sheet = Image.new('RGB', (cols * w, rows * h), (0, 0, 0)); d = ImageDraw.Draw(sheet)
    for i, (im, (fr, _)) in enumerate(zip(ims, fs)):
        x, y = (i % cols) * w, (i // cols) * h; sheet.paste(im, (x, y))
        d.rectangle([x, y, x + 70, y + 12], fill=(0, 0, 0)); d.text((x + 2, y + 1), f"f{fr - 1}", fill=(255, 255, 0))
    p = f"{out}_sb{g}.png"; sheet.save(p); print(p)
