# Pos-build: grava index.html + limiter.js no Builds/WebGL, parte arquivos > 30 MiB (limite do host: 32 MiB) e lista tamanhos.
import json, os, re, shutil, sys
W = os.path.dirname(os.path.abspath(__file__))
out = sys.argv[1]
LIMIT = 30 * 1024 * 1024
MIME = {'.data': 'application/octet-stream', '.wasm': 'application/wasm', '.js': 'text/javascript'}
# o Minimal gera index.html/TemplateData: o nosso substitui
for junk in ['TemplateData']:
    p = os.path.join(out, junk)
    if os.path.isdir(p): shutil.rmtree(p)
parts = {}
bdir = os.path.join(out, 'Build')
for f in sorted(os.listdir(bdir)):
    p = os.path.join(bdir, f)
    if re.search(r'\.part\d+$', f): continue
    n = os.path.getsize(p)
    if n > LIMIT:
        k = 0; names = []
        with open(p, 'rb') as src:
            while True:
                b = src.read(LIMIT)
                if not b: break
                pn = f'{f}.part{k}'; open(os.path.join(bdir, pn), 'wb').write(b); names.append('Build/' + pn); k += 1
        os.remove(p)
        parts['Build/' + f] = {'parts': names, 'type': MIME.get(os.path.splitext(f)[1], 'application/octet-stream')}
html = open(os.path.join(W, 'web', 'index.html'), encoding='utf-8').read()
html = re.sub(r'/\*LB_PARTS\*/.*?/\*LB_PARTS_END\*/', '/*LB_PARTS*/' + json.dumps(parts) + '/*LB_PARTS_END*/', html, flags=re.S)
open(os.path.join(out, 'index.html'), 'w', encoding='utf-8', newline='\n').write(html)
shutil.copy(os.path.join(W, 'web', 'limiter.js'), os.path.join(out, 'limiter.js'))
tot = 0
for root, _, files in os.walk(out):
    for f in sorted(files):
        p = os.path.join(root, f); n = os.path.getsize(p); tot += n
        print(f'{n / 1048576:8.2f} MiB  {os.path.relpath(p, out)}')
print(f'{tot / 1048576:8.2f} MiB  TOTAL; partes: {json.dumps(parts)}')
