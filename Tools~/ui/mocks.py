import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit
from kit import *
from PIL import Image, ImageDraw
kit.FD = sys.argv[1]; PRE = sys.argv[2]; OUT = sys.argv[3]; SHEET = sys.argv[4]
os.makedirs(OUT, exist_ok=True)

def star(im,cx,cy,r,c,o=P['tinta']):
    import math
    pts=[]
    for i in range(10):
        a=-math.pi/2+i*math.pi/5; rr=r if i%2==0 else r*0.45
        pts.append((cx+rr*math.cos(a),cy+rr*math.sin(a)))
    ImageDraw.Draw(im).polygon(pts,fill=c,outline=o)

# ------------------------------------------------ 1. TITULO
im = Image.open(os.path.join(PRE,'menu_titulo.png')).convert('RGB')
for x in range(0,240,4): dither(im,x,0,4,238,P['tinta'],max(0,0.6-max(0,x-150)/150))
bandeirinhas(im,2,-4,484,phase=0.4,step=16,sag=8)
# logo em tipo de madeira (cartaz de festa / lambe-lambe): creme, contorno de tinta, sombra vermelha deslocada
text(im,'LEVANTA,',14,30,'rye',30,P['papel'],outline=P['tinta'],shadow=P['verm'],sh_off=(3,3))
text(im,'BOI!',24,62,'rye',46,P['ouro'],outline=P['tinta'],shadow=P['verm'],sh_off=(3,3))
# subtitulo como faixa de chita
chita(im,14,116,166,10); rect(im,14,115,166,1,P['tinta']); rect(im,14,126,166,1,P['tinta'])
# menu: folheto de cordel
paper(im,14,134,150,96,seed=7)
items=['JOGAR','COMO JOGAR','OPÇÕES','CALIBRAR']
for i,s in enumerate(items):
    y=143+i*20
    if i==0:
        ribbon(im,28,y-2,124,16,P['verm'],P['vinho'])
        mirror(im,24,y+6,4)
        text(im,s,36,y,'pix',16,P['papel'],shadow=P['vinho'])
    else:
        text(im,s,36,y,'pix',16,P['tinta'])
# rodape: dicas de tecla
dither(im,0,238,480,32,P['tinta'],0.75)
arrowkeys(im,12,246); text(im,'ESCOLHE',52,251,'pix',16,P['papel'])
kw,_=keycap(im,160,255,'ESPAÇO'); text(im,'CONFIRMA',160+kw//2+5,251,'pix',16,P['papel'])
text(im,'AVISO: LUZES PISCANTES',470,250,'pix',16,P['ouro'],'r',outline=P['tinta'])
im.save(os.path.join(OUT,'mock_titulo.png'))
t1=im

# ------------------------------------------------ 2. HUD (ciranda, resposta no tempo)
sh = Image.open(os.path.join(os.path.dirname(OUT),'..','us','hud_sheet.png')).convert('RGB') if False else None
im = Image.open(sys.argv[5]).convert('RGB').crop((480,270,960,540))
# topo esquerdo: plaquinha de cordel com os espelhos (folego) e a roda
paper(im,5,4,128,36,seed=11,frame=False)
for i in range(3): mirror(im,16+i*13,13,4,on=i<2)
text(im,'RODA B',52,6,'pix',16,P['vinho'])
text(im,'CIRANDA',10,22,'pix',16,P['tinta'])
for k in range(4): rect(im,90+k*8,27,6,6,P['vinho'] if k<2 else P['papelS'])   # frase 2 de 4
# topo centro: a frase do Boi como bandeirinhas num cordao (uma por golpe)
d=ImageDraw.Draw(im); d.line([(176,9),(240,14),(304,9)],fill=P['tinta'])
cols=[P['ciano'],P['ciano'],P['rosa'],P['ciano']]; states=[2,2,1,0]
for i in range(4):
    x=186+i*30; y=10+ (2 if i in (1,2) else 0)
    c=cols[i] if states[i]>0 else P['noite']
    d.polygon([(x,y),(x+22,y),(x+22,y+16),(x+11,y+23),(x,y+16)],fill=P['tinta'])
    d.polygon([(x+1,y+1),(x+21,y+1),(x+21,y+15),(x+11,y+21),(x+1,y+15)],fill=c)
    if states[i]==2: check(im,x+6,y+5)
    if states[i]==1: rect(im,x+5,y+7,12,4,P['papel']); rect(im,x+5,y+7,8,4,P['branco'])
# topo direito: pontos + corrente + BAQUE VIRADO (faixa de chita)
text(im,'2.250',474,2,'jer',20,P['papel'],'r',outline=P['tinta'])
text(im,'CORRENTE 18',474,20,'pix',16,P['ouro'],'r',outline=P['tinta'])
chita(im,350,38,126,20,ox=3); rect(im,350,37,126,1,P['tinta']); rect(im,350,58,126,1,P['tinta'])
rect(im,355,41,118,14,P['tinta'])
text(im,'BAQUE VIRADO ×2',414,40,'pix',16,P['ouro'],'c')
# prompt: octogono de aproximacao (ciano = tocar) fechando na tecla
cx,cy=244,118
octagon(im,cx,cy,40,P['tinta'],4); octagon(im,cx,cy,40,P['ciano'],2)
octagon(im,cx,cy,22,P['papel'],1)
keycap(im,cx,cy,'ESPAÇO',big=True)
for k in range(4):   # batidas que faltam
    c=P['ciano'] if k<3 else P['papel']; rect(im,cx-17+k*10,cy+30,6,6,P['tinta']); rect(im,cx-16+k*10,cy+31,4,4,c)
# julgamento: palavra talhada com faiscas de espelho, centro-baixo fixo
text(im,'ESPELHO!',240,222,'rye',24,P['ouro'],outline=P['tinta'],shadow=P['verm'],sh_off=(2,2))
for (x,y) in [(170,226),(312,222),(184,246),(300,248)]: mirror(im,x,y,3)
text(im,'+300',240,250,'pix',16,P['papel'],'c',outline=P['tinta'])
im.save(os.path.join(OUT,'mock_hud.png'))
t2=im

# ------------------------------------------------ 3. RESULTADO
im = Image.open(os.path.join(PRE,'secoes','festa_resultado.png')).convert('RGB')
rect(im,0,0,278,270,(0,0,0)); im2=Image.open(os.path.join(PRE,'secoes','festa_resultado.png')).convert('RGB')
im.paste(im2.crop((278,0,480,270)),(278,0))
# o lado esquerdo vira a rua escura (sem o painel antigo): dither sobre o proprio fundo da direita espelhado
bg=im2.crop((278,0,480,270)).transpose(Image.FLIP_LEFT_RIGHT); im.paste(bg,(76,0)); im.paste(bg.crop((126,0,202,270)),(0,0))
dither(im,0,0,282,270,P['tinta'],0.6)
paper(im,8,6,262,240,seed=21)
# cabeca: faixa vinho com borda de chita (capa de folheto)
chita(im,13,11,252,6); rect(im,13,17,252,22,P['vinho']); chita(im,13,39,252,4,ox=8)
text(im,'FIM DA BRINCADEIRA',139,17,'rye',18,P['papel'],'c',shadow=P['tinta'])
def leader(y,a,b,colb=P['tinta'],fb=('pix',16)):
    text(im,a,20,y,'pix',16,P['tinta'])
    wa,_=tw(a,'pix',16); wb,_=tw(b,*fb)
    for x in range(22+wa,258-wb-2,3): im.putpixel((x,y+10),P['papelE'])
    text(im,b,258,y+(0 if fb[0]=='pix' else -4),fb[0],fb[1],colb,'r')
leader2=lambda y,a,b,fb=('pix',16),cb=P['tinta']: (text(im,a,20,y,'pix',16,P['tinta']), text(im,b,128,y+(0 if fb[0]=='pix' else -3),fb[0],fb[1],cb,'r'))
leader2(48,'PONTOS','68.410',('jer',20),P['vinho'])
leader2(64,'CORRENTE','84')
leader2(78,'REBOBINOU','0')
stamp(im,'MESTRE',204,70,P['verm'],angle=-8,size=24,sub='NOTA GERAL')
rect(im,18,96,242,1,P['tinta'])
G={'ESTRELA':(P['ouro'],'*'),'MESTRE':(P['verm'],'M'),'CONTRAMESTRE':(P['azul'],'C')}
clips=[('CORTEJO','ESTRELA'),('TÚNEL DE BANDEIRINHAS','ESTRELA'),('TELHADOS','MESTRE'),('O BOI ESTRELA','ESTRELA'),
       ('CORRE, MATEUS!','MESTRE'),('SALTO DO MIRANTE','CONTRAMESTRE'),('EMBAIXADA','ESTRELA'),('CIRANDA','MESTRE'),
       ('CANTA, BOI','ESTRELA'),('ACABOU? NÃO!','ESTRELA')]
for i,(n,g) in enumerate(clips):
    y=100+i*13
    text(im,n,20,y,'pix',16,P['tinta'])
    wn,_=tw(n,'pix',16)
    lvl={'BRINCANTE':1,'EMBAIXADOR':2,'CONTRAMESTRE':3,'MESTRE':4,'ESTRELA':5}[g]
    for x in range(24+wn,212,3): im.putpixel((x,y+10),P['papelE'])
    for k in range(5): star(im,218+k*9,y+6,4,P['ouro'] if k<lvl else P['papel'],P['tinta'] if k<lvl else P['papelE'])
dither(im,0,248,480,22,P['tinta'],0.8)
kw,_=keycap(im,44,256,'ESPAÇO'); x=44+kw//2+5; ww,_=text(im,'JOGAR DE NOVO',x,252,'pix',16,P['papel']); x+=ww+14
kw,_=keycap(im,x+16,256,'ESC',w=32); text(im,'TÍTULO',x+37,252,'pix',16,P['papel'])
im.save(os.path.join(OUT,'mock_resultado.png'))
t3=im

sheet=Image.new('RGB',(480*2+6,270*2*3+12),P['tinta'])
for k,t in enumerate([t1,t2,t3]): sheet.paste(up(t,2),(3,3+k*(540+3)))
sheet.save(SHEET)
print('ok')
