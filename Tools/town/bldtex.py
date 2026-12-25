# 新しい建物の画像：外壁 8 種（bw0〜7、継ぎ目なし・2.4m 四方・法線つき）、窓（bwin）、扉・看板など（batlas）、色見本（bpal）
import numpy as np, cv2, random
from PIL import Image,ImageDraw,ImageFont
R=np.random.default_rng(5); rnd=random.Random(5); N=512; O='res/'
def noise(s,a):
    n=R.normal(0,1,(N,N)).astype(np.float32); k=int(s*4)|1; p=np.pad(n,k,mode='wrap'); p=cv2.GaussianBlur(p,(0,0),s)[k:-k,k:-k]; return p/p.std()*a
def save(n,col,h,st=2.):
    cv2.imwrite(O+n+'.png',np.clip(col*1.16,0,250).astype(np.uint8)); dx=(np.roll(h,-1,1)-np.roll(h,1,1))*st; dy=(np.roll(h,-1,0)-np.roll(h,1,0))*st
    v=np.stack([np.ones_like(h),dy,-dx],-1); v/=np.linalg.norm(v,axis=-1,keepdims=True); cv2.imwrite(O+n+'_n.png',((v*.5+.5)*255).astype(np.uint8))
yy,xx=np.mgrid[0:N,0:N]
def base(c,a=3,b=5): return np.array(c[::-1],np.float32)[None,None]+(noise(1,a)+noise(40,b))[...,None]
def siding(c,p,name,tint=0):       # 横張りサイディング
    h=np.ones((N,N),np.float32); t=yy%p; h[t<3]=0; h+=np.clip((t-3)/p,0,1)*.25; im=base(c); im*= (1-.32*(t<2)-.10*(t==2)+.05*(t==4))[...,None]
    if tint:
        for k in range(N//p): im[k*p:(k+1)*p]*=1+R.uniform(-tint,tint)
        for k in range(N//p):
            x=rnd.randrange(N); h[k*p:(k+1)*p,x:x+2]=0; im[k*p:(k+1)*p,x:x+2]*=.75
    save(name,im,h+noise(1.2,.03))
siding((214,208,194),32,'bw0'); siding((74,66,60),43,'bw5',.12)
im=base((205,190,164),5,6); h=noise(2.2,.16)+noise(6,.1); im+=(h*14)[...,None]; save('bw1',im,h,2.4)                                 # 塗り壁（ベージュ）
def tile(c,w,hh,name,var,joint):
    h=np.zeros((N,N),np.float32); im=np.full((N,N,3),np.array(joint[::-1],np.float32)); rows=N//hh
    for r in range(rows):
        o=(r%2)*w//2
        for k in range(N//w):
            col=np.array(c[::-1],np.float32)*(1+R.uniform(-var,var)); xs=(np.arange(k*w+2,(k+1)*w)+o)%N
            im[r*hh+2:(r+1)*hh][:,xs]=col; h[r*hh+2:(r+1)*hh][:,xs]=1
    save(name,im+(noise(1,3)+noise(50,5))[...,None],cv2.GaussianBlur(h,(3,3),0),1.8)
tile((146,98,74),64,16,'bw2',.13,(120,112,104)); tile((196,186,170),64,32,'bw4',.05,(150,146,138))                                # れんが色・ベージュのタイル
h=np.ones((N,N),np.float32); im=base((150,152,152),4,7)                                                                          # コンクリート打ち放し風パネル
for k in(0,256): h[k:k+3]=0;h[:,k:k+3]=0;im[k:k+3]*=.6;im[:,k:k+3]*=.6
for a in(64,192,320,448):
    for b in(64,192,320,448): cv2.circle(h,(a,b),5,0.,-1); cv2.circle(im,(a,b),5,(105,107,106),-1)
save('bw3',im,h)
def corr(c,name,p=32):            # 角波の鉄板
    t=(xx%p)/p; h=np.clip(np.minimum((t-.1)/.12,(.62-t)/.12),0,1); im=base(c,2,5)*(.80+.24*h+.0*t)[...,None]; im*=(1-.10*(np.abs(t-.66)<.05))[...,None]; im*=(1-.25*(yy<2))[...,None]
    s=np.clip(noise(1,1)[0:1]*0+cv2.GaussianBlur(R.normal(0,1,(1,N)).astype(np.float32),(0,0),2)*3,0,1); im*=(1-.10*s*(yy/N))[...,None]; save(name,im,h.astype(np.float32),3)
corr((206,204,192),'bw6'); corr((92,118,140),'bw7')
# ---- 窓 4×4：昼はカーテンやブラインドが見える。_e は夜に灯る分
S=256; W=np.zeros((1024,1024,3),np.float32); E=np.zeros_like(W)
for k in range(16):
    c=np.zeros((S,S,3),np.float32); y=np.linspace(0,1,S)[:,None,None]; c[:]=np.array([62,54,44])*(1-.45*y)+np.array([26,22,18]); e=np.zeros_like(c); lit=k in(1,4,6,11,14); warm=np.array([[120,190,240],[190,225,245],[110,175,235]][k%3],np.float32)
    kind=k%4
    if kind in(0,3):
        col=np.array([[188,196,200],[150,170,190],[176,190,176],[170,160,196]][k//4],np.float32); w=[70,100,58,118][k//4]
        for sg in(0,1):
            for x in range(w): xx_=x if sg==0 else S-1-x; f=.78+.22*np.cos(x*.55); c[:,xx_]=c[:,xx_]*.25+col*f*.62; e[:,xx_]=warm*f*.55
        c[:12]*=.6
        if lit: e[:,w:S-w]=warm*(.9-.35*y[:,0,None]) 
    elif kind==1:
        c[:]=c*.3+np.array([186,192,196])*.62*(.86+.14*np.cos(np.arange(S)*.35))[None,:,None]
        if lit: e[:]=warm*(.55+.12*np.cos(np.arange(S)*.35))[None,:,None]
    else:
        hh=[255,150,200,110][k//4]
        for q in range(0,hh,9): c[q:q+6]=c[q:q+6]*.3+np.array([178,184,186])*.62
        if lit: e[:]=warm*.85; e[:hh:9]*=.4; e[1:hh:9]*=.4; e[2:hh:9]*=.4
    c+=np.clip(np.linspace(1,0,S)[None,:,None]-y,0,1)*26        # 空の映り込み
    r,q=divmod(k,4); W[r*S:r*S+S,q*S:q*S+S]=c; E[r*S:r*S+S,q*S:q*S+S]=e if lit else e*0
cv2.imwrite(O+'bwin.png',np.clip(W,0,255).astype(np.uint8)); cv2.imwrite(O+'bwin_e.png',np.clip(E*.62,0,255).astype(np.uint8))
# ---- 扉・シャッター・看板など 8×8（1ます 256）
AT=2048; A=Image.new('RGB',(AT,AT),(90,90,90)); AE=Image.new('RGB',(AT,AT)); d=ImageDraw.Draw(A); de=ImageDraw.Draw(AE); F='/usr/share/fonts/opentype/noto/NotoSansCJK-Black.ttc'; F2='/usr/share/fonts/opentype/noto/NotoSerifCJK-Bold.ttc'
def cell(i,j): return j*256,i*256
def shutter(i,j,c):
    x,y=cell(i,j)
    for k in range(0,256,10): d.rectangle((x,y+k,x+255,y+k+9),fill=c); d.line((x,y+k,x+255,y+k),fill=tuple(int(v*.6) for v in c),width=2); d.line((x,y+k+4,x+255,y+k+4),fill=tuple(min(255,int(v*1.12)) for v in c),width=2)
    d.rectangle((x,y+240,x+255,y+255),fill=tuple(int(v*.7) for v in c))
for j,c in enumerate([(176,178,176),(120,132,142),(150,142,128),(92,112,96)]): shutter(0,j,c)
def door(i,j,c,kind):
    x,y=cell(i,j); d.rectangle((x,y,x+255,y+255),fill=c); dk=tuple(int(v*.62) for v in c)
    for k in range(3) if kind==0 else (): d.rectangle((x+36,y+18+k*78,x+220,y+82+k*78),outline=dk,width=5)
    if kind==1: d.rectangle((x+96,y+20,x+150,y+236),fill=(58,70,78)); [d.line((x+96,y+20+k*54,x+150,y+20+k*54),fill=dk,width=4) for k in range(5)]
    if kind==2: [d.line((x+k*32,y,x+k*32,y+255),fill=dk,width=3) for k in range(8)]; d.rectangle((x+170,y+24,x+210,y+140),fill=(60,72,80))
    if kind==3: d.rectangle((x+50,y+24,x+206,y+110),fill=(70,82,90)); d.rectangle((x+50,y+24,x+206,y+110),outline=dk,width=6)
    d.rectangle((x+222,y+116,x+234,y+160),fill=(215,215,210)); d.rectangle((x,y,x+255,y+255),outline=dk,width=5)
for j,(c,k) in enumerate([((104,68,46),0),((74,52,44),1),((132,98,66),2),((160,164,164),3)]): door(0,4+j,c,k)
# 室外機・換気口・自販機・ポスターなど
x,y=cell(1,0); d.rectangle((x,y,x+255,y+255),fill=(214,214,206)); d.ellipse((x+24,y+30,x+196,y+202),fill=(60,62,62)); [d.ellipse((x+24+k,y+30+k,x+196-k,y+202-k),outline=(196,196,190),width=3) for k in range(4,86,13)]; d.rectangle((x+212,y+30,x+244,y+202),fill=(190,190,184)); d.line((x,y+226,x+255,y+226),fill=(150,150,146),width=4)
x,y=cell(1,1); d.rectangle((x,y,x+255,y+255),fill=(150,154,154)); [d.rectangle((x+10,y+k,x+245,y+k+7),fill=(74,78,78)) for k in range(12,240,16)]
x,y=cell(1,2); d.rectangle((x,y,x+255,y+255),fill=(176,26,30)); d.rectangle((x+16,y+14,x+240,y+140),fill=(236,238,236)); de.rectangle((x+16,y+14,x+240,y+140),fill=(150,158,160))
for r in range(3):
    for k in range(9): c=rnd.choice([(200,40,40),(40,90,180),(240,190,40),(60,140,70),(120,70,40)]); d.rectangle((x+24+k*24,y+20+r*40,x+40+k*24,y+52+r*40),fill=c); de.rectangle((x+24+k*24,y+20+r*40,x+40+k*24,y+52+r*40),fill=tuple(int(v*.6) for v in c))
d.rectangle((x+30,y+196,x+226,y+240),fill=(50,16,18)); d.rectangle((x+180,y+150,x+230,y+184),fill=(60,60,64))
# 店の中（ガラス越し・夜は明るい）
for j in range(3,8):
    x,y=cell(1,j); b=[(120,104,84),(96,104,108),(128,112,92),(104,92,84),(112,116,112)][j-3]; d.rectangle((x,y,x+255,y+255),fill=b); de.rectangle((x,y,x+255,y+255),fill=(96,84,64) if j%2 else (90,94,96))
    d.rectangle((x,y,x+255,y+40),fill=(196,194,184)); de.rectangle((x,y,x+255,y+40),fill=(190,184,166))
    for q in range(8): h_=rnd.randrange(50,130); w_=rnd.randrange(16,38); X=x+rnd.randrange(0,216); c=rnd.choice([(92,74,56),(150,132,106),(64,72,80),(176,172,160),(120,52,44),(70,92,84),(186,160,96),(44,48,56)]); d.rectangle((X,y+240-h_,X+w_,y+240),fill=c); de.rectangle((X,y+240-h_,X+w_,y+240),fill=tuple(int(v*.45) for v in c))
    d.rectangle((x,y+236,x+255,y+255),fill=(60,54,48)); de.rectangle((x,y+236,x+255,y+255),fill=(30,26,20))
# 横看板 4:1（2ます幅 × 半ます）…行2〜4、縦看板 1:4 …行5〜6
names=['麺処 たぬき','居酒屋 潮','クリーニング','さくら不動産','中村歯科','整骨院','コインランドリー','焼肉 大将','まちの書店','みどり薬局','美容室 AYA','喫茶 ミモザ','お弁当 まる','学習塾','カラオケ 音','田中酒店','山田製作所','鈴木運輸','丸三倉庫','東亜資材','関東製菓','高木電機','駐車場','貸店舗']
cols=[((186,24,28),(255,246,222)),((24,40,92),(255,236,170)),((240,240,234),(24,92,170)),((20,118,78),(255,255,255)),((250,250,248),(0,120,140)),((244,196,32),(40,24,20)),((36,130,196),(255,255,255)),((30,24,24),(255,176,40))]
def sign(x,y,w,h,t,c,vert=False,serif=False):
    bg,fg=c; lum=.62; d.rectangle((x,y,x+w-1,y+h-1),fill=bg); de.rectangle((x,y,x+w-1,y+h-1),fill=tuple(int(v*lum*.55) for v in bg)); n=len(t); s=int(min(h*.72,w*.90/max(n,1)*1.0)) if not vert else int(min(w*.74,h*.92/n)); f=ImageFont.truetype(F2 if serif else F,s,index=0)
    for D,k in((d,1.),(de,lum)):
        col=tuple(int(v*k) for v in fg)
        if vert:
            for q,ch in enumerate(t): D.text((x+w/2,y+h*(q+.5)/n),ch,font=f,fill=col,anchor='mm')
        else: D.text((x+w/2,y+h/2),t,font=f,fill=col,anchor='mm')
        D.rectangle((x+4,y+4,x+w-5,y+h-5),outline=col,width=3)
for k in range(24): r,c=divmod(k,4); sign(c*512,512+r*128,512,128,names[k],cols[(k*5+k//4)%8],False,k%3==0)
vn=['ラーメン','居酒屋','不動産','歯科','整骨院','焼肉','書店','薬局','美容室','喫茶','質屋','学習塾','カラオケ','酒店','空室あり','テナント募集']
for k in range(16): sign(k*128,1280,128,512,vn[k].replace(' ',''),cols[(k*3+1)%8],True)
for k in range(8):      # 下の段：のれん・日よけの縞・ポスター
    x,y=k*256,1792
    if k<4:
        a,b=[((190,30,34),(244,240,230)),((26,92,60),(240,240,230)),((30,64,130),(240,240,236)),((214,140,30),(248,244,232))][k]; [d.rectangle((x+q*32,y,x+q*32+31,y+255),fill=a if q%2 else b) for q in range(8)]
    elif k<6: c=[(28,44,96),(150,28,32)][k-4]; d.rectangle((x,y,x+255,y+255),fill=c); [d.line((x+q*64,y+40,x+q*64,y+255),fill=tuple(int(v*.5) for v in c),width=4) for q in range(1,4)]; d.text((x+128,y+140),['酒','麺'][k-4],font=ImageFont.truetype(F2,150),fill=(240,236,220),anchor='mm')
    elif k==6: [d.rectangle((x+(q%4)*64+6,y+(q//4)*85+6,x+(q%4)*64+58,y+(q//4)*85+79),fill=tuple(rnd.randrange(80,240) for _ in range(3))) for q in range(12)]
    else: d.rectangle((x,y,x+255,y+255),fill=(34,44,70)); [d.line((x+q*42,y,x+q*42,y+255),fill=(120,130,150),width=2) for q in range(7)]; [d.line((x,y+q*42,x+255,y+q*42),fill=(120,130,150),width=2) for q in range(7)]     # 太陽光パネル
A.save(O+'batlas.png'); AE.save(O+'batlas_e.png')
P=[(236,236,230),(196,198,196),(128,132,134),(62,64,68),(28,29,32),(96,66,46),(146,112,78),(214,204,180),(166,150,126),(110,124,132),(48,74,110),(150,40,36),(52,92,70),(190,120,50),(226,200,60),(176,182,188)]
p=np.zeros((64,64,3),np.uint8)
for k,c in enumerate(P): p[(k//4)*16:(k//4)*16+16,(k%4)*16:(k%4)*16+16]=c[::-1]
cv2.imwrite(O+'bpal.png',p)
