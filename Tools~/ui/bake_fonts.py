"""Rasteriza as fontes OFL da UI sem antialias (1 bit) num arquivo de texto que a Unity le como TextAsset.
uso: python -I bake_fonts.py <pasta_fontes> <pasta_saida>      (rodar da raiz do projeto)
  python -I "Tools~/ui/bake_fonts.py" "Tools~/ui/fonts" "Assets/_Project/Resources/UI/Fonts"
Formato de <id>.txt:
  linha 1: "LBFONT capH lineH spaceAdv"
  demais : "codepoint ox oy adv w h linhas..."  (ox,oy = canto do glifo em relacao a caneta e ao TOPO da maiuscula;
           cada linha do glifo = hex de w bits, bit mais alto = pixel da esquerda)
Nomes por papel: a Rye tem "Reserved Font Name", entao o derivado nao leva o nome dela (OFL 1.1 §3).
"""
import sys, os, unicodedata
from PIL import Image, ImageDraw, ImageFont
SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789.,:;!?¡¿'\"()[]-+=/%&#*_<>@$ÁÀÂÃÄÉÈÊËÍÌÎÏÓÒÔÕÖÚÙÛÜÇÑ×ºª◀▶"
FONTS = [("cartaz18", "Rye-Regular.ttf", 18), ("cartaz24", "Rye-Regular.ttf", 24), ("cartaz30", "Rye-Regular.ttf", 30),
         ("cartaz46", "Rye-Regular.ttf", 46), ("texto16", "PixelifySans[wght].ttf", 16), ("num20", "Jersey10-Regular.ttf", 20), ("num30", "Jersey10-Regular.ttf", 30),
         ("jogo11", "Bungee-Regular.ttf", 11), ("jogo13", "Bungee-Regular.ttf", 13), ("jogo14", "Bungee-Regular.ttf", 14), ("jogo16", "Bungee-Regular.ttf", 16), ("jogo20", "Bungee-Regular.ttf", 20), ("jogo26", "Bungee-Regular.ttf", 26),
         ("cartaz20", "Rye-Regular.ttf", 20), ("cartaz56", "Rye-Regular.ttf", 56), ("texto13", "PixelifySans[wght].ttf", 13), ("jogo18", "Bungee-Regular.ttf", 18), ("jogo22", "Bungee-Regular.ttf", 22), ("jogo28", "Bungee-Regular.ttf", 28)]
for fid, file, size in FONTS:
    F = ImageFont.truetype(os.path.join(SRC, file), size)
    d0 = ImageDraw.Draw(Image.new('L', (1, 1))); d0.fontmode = '1'
    cap = d0.textbbox((0, 0), 'H', font=F); capTop, capH = cap[1], cap[3] - cap[1]
    asc, desc = F.getmetrics()
    lines = [f"LBFONT {capH} {asc + desc - capTop} {round(F.getlength(' '))}"]
    n = 0; ink = {}   # ch -> (linha de cima, linha de baixo) da tinta, relativas ao topo da maiuscula
    def inkrows(m):
        p = m.load(); ys = [y for y in range(m.size[1]) if any(p[x, y] for x in range(m.size[0]))]
        return (ys[0], ys[-1]) if ys else (0, 0)
    for ch in CHARS:
        bb = d0.textbbox((0, 0), ch, font=F)
        w, h = bb[2] - bb[0], bb[3] - bb[1]
        if w <= 0 or h <= 0: continue
        m = Image.new('1', (w, h), 0); dd = ImageDraw.Draw(m); dd.fontmode = '1'; dd.text((-bb[0], -bb[1]), ch, font=F, fill=1)
        oy = bb[1] - capTop
        base = unicodedata.normalize('NFD', ch)[0]
        if base != ch and base in ink:
            # a letra acentuada tem que assentar na mesma linha da letra base (a Pixelify desce o "Á" 1 px):
            # alinha o pe da tinta (o topo, no Ç, que desce pela cedilha)
            t, b = inkrows(m)
            bt, bb_ = ink[base]
            oy = (bt - t) if ch in 'Çç' else (bb_ - b)
        px = m.load(); rows = []
        for y in range(h):
            v = 0
            for x in range(w): v = (v << 1) | (1 if px[x, y] else 0)
            rows.append(format(v, 'x'))
        lines.append(f"{ord(ch)} {bb[0]} {oy} {round(F.getlength(ch))} {w} {h} " + " ".join(rows))
        t, b = inkrows(m); ink[ch] = (oy + t, oy + b)
        n += 1
    open(os.path.join(OUT, fid + ".txt"), "w", encoding="ascii").write("\n".join(lines) + "\n")
    print(fid, "glifos", n, "capH", capH)
