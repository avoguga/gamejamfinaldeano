# Pos-build: grava index.html + limiter.js no Builds/WebGL, parte arquivos > 30 MiB (limite do host: 32 MiB) em base64 .txt e lista tamanhos.
# uso: python post.py <Builds/WebGL> [--raw]   (rodar logo depois do build: precisa do WebGL.data inteiro)
import base64, json, os, re, shutil, sys
W = os.path.dirname(os.path.abspath(__file__))
WEB = os.path.join(W, 'web') if os.path.isdir(os.path.join(W, 'web')) else W   # scratchpad: web/; Docs/webgl: mesma pasta
out = sys.argv[1]
LIMIT = 30 * 1024 * 1024
MIME = {'.data': 'application/octet-stream', '.wasm': 'application/wasm', '.js': 'text/javascript'}
# o Minimal gera index.html/TemplateData: o nosso substitui
for junk in ['TemplateData']:
    p = os.path.join(out, junk)
    if os.path.isdir(p): shutil.rmtree(p)
parts = {}
bdir = os.path.join(out, 'Build')
# o host so serve extensoes conhecidas: arquivo grande vira base64 em .txt, partido em fronteira de 4 caracteres
# (index.html decodifica com b64ToBuf). --raw: partes binarias .partN (servidor que aceite qualquer extensao).
RAW = '--raw' in sys.argv
for f in sorted(os.listdir(bdir)):
    p = os.path.join(bdir, f)
    if re.search(r'\.(part\d+|b64\.\d+\.txt)$', f): os.remove(p); continue   # sobras de um pos-build anterior
for f in sorted(os.listdir(bdir)):
    p = os.path.join(bdir, f)
    n = os.path.getsize(p)
    if n <= LIMIT: continue
    data = open(p, 'rb').read(); names = []
    if RAW:
        for k in range(0, (n + LIMIT - 1) // LIMIT):
            pn = f'{f}.part{k}'; open(os.path.join(bdir, pn), 'wb').write(data[k * LIMIT:(k + 1) * LIMIT]); names.append('Build/' + pn)
    else:
        b = base64.b64encode(data); q = (len(b) + LIMIT - 1) // LIMIT
        step = ((len(b) + q - 1) // q + 3) // 4 * 4
        for k in range(q):
            pn = f'{f}.b64.{k}.txt'; open(os.path.join(bdir, pn), 'wb').write(b[k * step:(k + 1) * step]); names.append('Build/' + pn)
        assert base64.b64decode(b''.join(open(os.path.join(out, x), 'rb').read() for x in names)) == data
    os.remove(p)
    e = {'parts': names}
    if not RAW: e['b64'] = True
    e['type'] = MIME.get(os.path.splitext(f)[1], 'application/octet-stream')
    parts['Build/' + f] = e
# o prefixo dos arquivos segue o nome da pasta de saida (Unity): BUILD do index.html vem do loader que existe de fato
loaders = [f for f in os.listdir(bdir) if f.endswith('.loader.js')]
assert len(loaders) == 1, f'esperava 1 loader em Build/, achei {loaders}'
prefix = 'Build/' + loaders[0][:-len('.loader.js')]
html = open(os.path.join(WEB, 'index.html'), encoding='utf-8').read()
html, nb = re.subn(r"var BUILD = '[^']*';", f"var BUILD = '{prefix}';", html)
assert nb == 1, 'var BUILD nao encontrado no index.html'
print('BUILD =', prefix)
html = re.sub(r'/\*LB_PARTS\*/.*?/\*LB_PARTS_END\*/', '/*LB_PARTS*/' + json.dumps(parts) + '/*LB_PARTS_END*/', html, flags=re.S)
# stems (duracao -> taxa de decodificacao) do premix.py
mf = os.path.join(WEB, 'web_stems.json')
stems = [{'id': e['id'], 'dur': e['dur'], 'rate': e['rate']} for e in json.load(open(mf))] if os.path.exists(mf) else []
html = re.sub(r'/\*LB_STEMS\*/.*?/\*LB_STEMS_END\*/', '/*LB_STEMS*/' + json.dumps(stems) + '/*LB_STEMS_END*/', html, flags=re.S)
print('stems no index.html:', ', '.join(f"{e['id']} {e['dur']}s@{e['rate']}" for e in stems) or 'nenhum (todos a 32 kHz)')
open(os.path.join(out, 'index.html'), 'w', encoding='utf-8', newline='\n').write(html)
shutil.copy(os.path.join(WEB, 'limiter.js'), os.path.join(out, 'limiter.js'))
if os.path.exists(os.path.join(WEB, 'thumb.png')): shutil.copy(os.path.join(WEB, 'thumb.png'), os.path.join(out, 'thumb.png'))   # <link rel="artifact-thumbnail">
tot = 0
for root, _, files in os.walk(out):
    for f in sorted(files):
        p = os.path.join(root, f); n = os.path.getsize(p); tot += n
        print(f'{n / 1048576:8.2f} MiB  {os.path.relpath(p, out)}')
print(f'{tot / 1048576:8.2f} MiB  TOTAL; partes: {json.dumps(parts)}')
