# Kit de UI "CORDEL" para LEVANTA, BOI! (mock em PIL, 480x270, sem antialias)
import os, math, random
from PIL import Image, ImageDraw, ImageFont
FD = None
def hx(h): h=h.lstrip('#'); c=tuple(int(h[i:i+2],16) for i in (0,2,4)); return tuple(round(round(v*31/255)*255/31) for v in c)
P = dict(tinta=hx('#0B0E1A'), papel=hx('#F2E2C4'), papelS=hx('#C9B48E'), papelE=hx('#A88E66'), vinho=hx('#8E1B2C'), verm=hx('#D7263D'),
         ouro=hx('#FFC233'), ouroS=hx('#B08A1C'), azul=hx('#1B4FBF'), verde=hx('#2FBF71'), rosa=hx('#FF3FA4'), ciano=hx('#4BF0C8'),
         laranja=hx('#FF7A1A'), roxo=hx('#7B2CBF'), branco=hx('#FFFFFF'), cinza=hx('#8A84A0'), noite=hx('#1C1830'))
_fc = {}
def font(name, size):
    k=(name,size)
    if k not in _fc:
        f={'rye':'Rye-Regular.ttf','alfa':'AlfaSlabOne-Regular.ttf','pix':'PixelifySans[wght].ttf','jer':'Jersey10-Regular.ttf','bun':'Bungee-Regular.ttf','p2p':'PressStart2P-Regular.ttf'}[name]
        _fc[k]=ImageFont.truetype(os.path.join(FD,f),size)
    return _fc[k]

def text_mask(s, fname, size):
    """Mascara com linha de base fixa: y=0 e o topo da maiuscula (acento sobe acima, sem mexer na linha)."""
    F=font(fname,size); d=ImageDraw.Draw(Image.new('L',(1,1))); d.fontmode='1'
    cap=d.textbbox((0,0),'H',font=F)[1]; asc,desc=F.getmetrics()
    bb=d.textbbox((0,0),s,font=F); w=bb[2]-bb[0]+2; top=min(bb[1],cap); h=asc+desc-top+2
    m=Image.new('L',(w,h),0); dd=ImageDraw.Draw(m); dd.fontmode='1'; dd.text((1-bb[0],1-top),s,font=F,fill=255)
    return m, cap-top+1

def text(im, s, x, y, fname, size, col, align='l', outline=None, shadow=None, sh_off=(1,1), thick=1):
    m,oy=text_mask(s,fname,size); w,h=m.size; y-=oy
    if align=='c': x-=w//2
    elif align=='r': x-=w
    if shadow is not None: im.paste(Image.new('RGB',m.size,shadow),(x+sh_off[0],y+sh_off[1]),m)
    if outline is not None:
        for dx in range(-thick,thick+1):
            for dy in range(-thick,thick+1):
                if dx or dy: im.paste(Image.new('RGB',m.size,outline),(x+dx,y+dy),m)
    im.paste(Image.new('RGB',m.size,col),(x,y),m)
    return w,h

def tw(s,fname,size):
    m,oy=text_mask(s,fname,size); return m.size[0], m.size[1]-oy

def rect(im,x,y,w,h,c): ImageDraw.Draw(im).rectangle([x,y,x+w-1,y+h-1],fill=c)

BAYER=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5]
def dither(im,x,y,w,h,c,k):
    px=im.load()
    for j in range(max(0,y),min(im.height,y+h)):
        for i in range(max(0,x),min(im.width,x+w)):
            if (BAYER[(j&3)*4+(i&3)]+.5)/16<k: px[i,j]=c

def paper(im,x,y,w,h,seed=1,fill=None,frame=True):
    """Folheto de cordel: borda de tinta talhada (entalhes irregulares), papel creme com fibras, filete interno."""
    rnd=random.Random(seed); fill=fill or P['papel']; px=im.load()
    rect(im,x,y,w,h,P['tinta'])
    # entalhes da goiva na borda externa (o contorno nao e reto)
    for i in range(x,x+w):
        if rnd.random()<.18: px[i,y]=im.getpixel((i,y-1)) if y>0 else P['tinta']
        if rnd.random()<.18 and y+h<im.height: px[i,y+h-1]=im.getpixel((i,y+h))
    rect(im,x+2,y+2,w-4,h-4,fill)
    for _ in range(w*h//60):   # fibras do papel
        i=rnd.randrange(x+3,x+w-3); j=rnd.randrange(y+3,y+h-3); px[i,j]=P['papelS']
    if frame:
        for i in range(x+4,x+w-4):
            if rnd.random()>.06: px[i,y+4]=P['tinta']; px[i,y+h-5]=P['tinta']
        for j in range(y+4,y+h-4):
            if rnd.random()>.06: px[x+4,j]=P['tinta']; px[x+w-5,j]=P['tinta']
    # sombra de tinta solida 2px (impressao deslocada)
    rect(im,x+2,y+h,w,2,P['tinta']); rect(im,x+w,y+2,2,h,P['tinta'])

def chita_tile():
    t=Image.new('RGB',(16,16),P['verm']); p=t.load()
    def flower(cx,cy,pet,mid):
        for dx,dy in [(0,-2),(0,2),(-2,0),(2,0),(-1,-1),(1,-1),(-1,1),(1,1)]: p[(cx+dx)%16,(cy+dy)%16]=pet
        for dx,dy in [(0,-1),(0,1),(-1,0),(1,0)]: p[(cx+dx)%16,(cy+dy)%16]=pet
        p[cx%16,cy%16]=mid
    for dx,dy in [(4,0),(5,1),(3,1)]: p[(3+dx)%16,(4+dy)%16]=P['verde']
    for dx,dy in [(-4,0),(-5,-1),(-3,-1)]: p[(11+dx)%16,(12+dy)%16]=P['verde']
    flower(3,4,P['branco'],P['ouro']); flower(11,12,P['ouro'],P['azul'])
    p[12,3]=P['azul']; p[4,12]=P['branco']; p[8,8]=P['ouro']
    return t
CHITA=None
def chita(im,x,y,w,h,ox=0):
    global CHITA
    CHITA=CHITA or chita_tile()
    for j in range(h):
        for i in range(w):
            im.putpixel((x+i,y+j),CHITA.getpixel(((i+ox)%16,j%16)))

def bandeirinhas(im,y,x0=0,x1=480,phase=0.0,step=14,sag=6,cols=None):
    cols=cols or [P['verm'],P['ouro'],P['azul'],P['verde'],P['laranja'],P['roxo'],P['rosa']]
    d=ImageDraw.Draw(im); n=(x1-x0)//step+1
    pts=[(x0+i*step, y+round(sag*math.sin(math.pi*i/(n-1)))) for i in range(n)]
    d.line(pts,fill=P['tinta'],width=1)
    for i,(x,yy) in enumerate(pts[:-1]):
        sw=round(1.5*math.sin(phase+i*0.9)); c=cols[i%len(cols)]
        d.polygon([(x+2,yy+1),(x+step-2,yy+1),(x+step//2+sw,yy+10)],fill=c,outline=P['tinta'])

def capH(fname,size):
    d=ImageDraw.Draw(Image.new('L',(1,1))); d.fontmode='1'; b=d.textbbox((0,0),'H',font=font(fname,size)); return b[3]-b[1]
def keycap(im,cx,cy,label='ESPAÇO',pressed=False,w=None,big=False):
    f=('jer',20) if big else ('pix',16)
    lw,_=tw(label,*f); ch=capH(*f); w=w or max(lw+14, 30); h=ch+(12 if big else 8); x=cx-w//2; y=cy-h//2
    off=2 if pressed else 0
    rect(im,x,y+off,w,h+3-off,P['tinta'])           # contorno + lado
    rect(im,x+1,y+h-1,w-2,3-off,P['papelE'])        # lateral da tecla (3 px)
    rect(im,x+1,y+1+off,w-2,h-2,P['papel'])
    rect(im,x+2,y+1+off,w-4,1,P['branco'])          # brilho
    text(im,label,cx,y+(h-ch)//2+off-1,f[0],f[1],P['tinta'],'c')
    return w,h

def ribbon(im,x,y,w,h,c,cs):
    """Fita de foco: barra com rabo em V nas pontas (fita do chapeu)."""
    d=ImageDraw.Draw(im)
    d.polygon([(x-6,y),(x+w+6,y),(x+w+1,y+h//2),(x+w+6,y+h-1),(x-6,y+h-1),(x-1,y+h//2)],fill=c)
    rect(im,x-6,y+h,w+12,1,cs)

def mirror(im,cx,cy,r=4,on=True):
    d=ImageDraw.Draw(im); c=P['branco'] if on else P['cinza']
    d.polygon([(cx,cy-r-1),(cx+r+1,cy),(cx,cy+r+1),(cx-r-1,cy)],fill=P['tinta'])
    d.polygon([(cx,cy-r),(cx+r,cy),(cx,cy+r),(cx-r,cy)],fill=hx('#BFE8FF') if on else hx('#2E2A55'))
    if on: d.line([(cx-1,cy-r+2),(cx+1,cy-r+2)],fill=c); im.putpixel((cx-2,cy-1),c)

def stamp(im,s,cx,cy,col,angle=-8,size=24,fname='rye',seed=3,sub=None):
    """Carimbo: moldura dupla + texto talhado, girado, com falhas de tinta."""
    m,_=text_mask(s,fname,size); mw,mh=m.size; pad=6
    sm=None
    if sub: sm=text_mask(sub,'pix',13)[0]
    W=max(mw,sm.size[0] if sm else 0)+pad*2+4; H=mh+pad*2+(sm.size[1]+2 if sm else 0)
    L=Image.new('L',(W,H),0); d=ImageDraw.Draw(L)
    d.rectangle([0,0,W-1,H-1],outline=255,width=2); d.rectangle([4,4,W-5,H-5],outline=255,width=1)
    L.paste(255,((W-mw)//2,pad),m)
    if sm: L.paste(255,((W-sm.size[0])//2,pad+mh),sm)
    L=L.rotate(angle,resample=Image.NEAREST,expand=True)
    rnd=random.Random(seed); lp=L.load()
    for j in range(L.height):
        for i in range(L.width):
            if lp[i,j] and rnd.random()<.10: lp[i,j]=0
    x=cx-L.width//2; y=cy-L.height//2
    im.paste(Image.new('RGB',L.size,col),(x,y),L)

def octagon(im,cx,cy,r,c,th=2):
    d=ImageDraw.Draw(im)
    pts=[(cx+r*math.cos((i+.5)/8*2*math.pi), cy+r*math.sin((i+.5)/8*2*math.pi)) for i in range(8)]
    d.line(pts+[pts[0]],fill=c,width=th)

def up(im,s=3): return im.resize((im.width*s,im.height*s),Image.NEAREST)

def check(im,x,y,c=None):
    c=c or P['tinta']
    for i,(dx,dy) in enumerate([(0,4),(1,5),(2,6),(3,5),(4,4),(5,3),(6,2),(7,1),(8,0)]):
        rect(im,x+dx,y+dy,2,2,c)

def arrowkeys(im,x,y):
    """Duas teclinhas com setas desenhadas (a fonte nao tem setas)."""
    for k,up in enumerate([True,False]):
        kx=x+k*18; rect(im,kx,y,16,17,P['tinta']); rect(im,kx+1,y+13,14,3,P['papelE']); rect(im,kx+1,y+1,14,12,P['papel'])
        d=ImageDraw.Draw(im); cx=kx+8
        if up: d.polygon([(cx,y+3),(cx+4,y+8),(cx-4,y+8)],fill=P['tinta']); rect(im,cx-1,y+8,3,3,P['tinta'])
        else: d.polygon([(cx,y+11),(cx+4,y+6),(cx-4,y+6)],fill=P['tinta']); rect(im,cx-1,y+3,3,3,P['tinta'])
