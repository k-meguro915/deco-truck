# 東京IC：環八通り → 入口ランプ → 東名の本線（約 1.3km）を実寸で作る。出典：国土地理院「地理院タイル」を加工
import sys
from town_common import *
import town_common as TC
from dem import h as DEM
OX,OZ=222.,128.
def T(lon,lat): a=zoom.xy(lon,lat); return a[0]-OX,a[1]-OZ
def O(*p): return [(x-OX,z-OZ) for x,z in p]
FAR=box(-1500-OX,-430-OZ,840-OX,760-OZ); rnd=random.Random(3)
# ---- 本線とランプの中心線と高さ（道の高さは標高データの差、橋は桁下を確保）
mainL=[]
for p,l in roads():
    if p['rdCtg']=='高速自動車国道等' and p['rnkWidth'] in('19.5m以上','13m-19.5m未満'):
        q=[T(*a) for a in l]
        if FAR.buffer(300).intersects(LineString(q)): mainL.append(LineString([(round(a,1),round(b,1)) for a,b in q]))
ml=linemerge(unary_union(mainL)); ml=max(getattr(ml,'geoms',[ml]),key=lambda l:l.length)
if ml.coords[0][0]<ml.coords[-1][0]: ml=LineString(ml.coords[::-1])       # 西行き
def res(l,st=6.):
    n=max(2,int(l.length/st)); p=np.array([l.interpolate(k*l.length/n).coords[0] for k in range(n+1)]); 
    for _ in range(3): p[1:-1]=(p[:-2]+2*p[1:-1]+p[2:])/4
    return p
MP=res(ml); MS=np.r_[0,np.cumsum(np.hypot(*np.diff(MP,axis=0).T))]; mline=LineString(MP)
MX=np.array([(900,8.5),(215,8.5),(0,8.3),(-200,7.4),(-300,6.3),(-380,4.9),(-500,2.4),(-630,-.8),(-750,-3.2),(-870,-5.0),(-980,-6.4),(-1070,-7.4),(-1200,-8.8),(-1290,-9.6),(-1400,-10.2),(-1700,-10.6)])
MY=np.interp(-(MP[:,0]+OX),-MX[:,0],MX[:,1]); 
for _ in range(12): MY[1:-1]=(MY[:-2]+2*MY[1:-1]+MY[2:])/4
def sAtX(X): return float(np.interp(-(X),-(MP[:,0]+OX),MS))
def mainY(s): return np.interp(s,MS,MY)
def mpt(s,lat):   # lat：西へ向かって右（北）が正
    p,d=along(mline,min(max(s,0),mline.length-.1),lat); return p,d
s380,s560,s680=sAtX(-380),sAtX(-560),sAtX(-690)
def halfS(s): return 14.2+3.6*min(1,max(0,(s-s380+25)/25))*min(1,max(0,(s680-s)/90))      # 南（西行き）の端
def halfN(s): return 14.2+3.6*min(1,max(0,(s-s380+25)/25))*min(1,max(0,(s680-s)/90))
# ランプ：南が入口（西行き）、北が出口（東行き）
rS=[(222,128.5),(190,133),(150,138),(114,143),(50,153),(0,162),(-100,177),(-215,192),(-300,205),(-345,211.5)]
rS=[(x,z-(1.7 if x<160 else .6)) for x,z in rS]      # 本線の桁と重ならないよう、少し外へ
rN=[(217,152.5),(190,157),(150,166),(114,172),(50,184),(0,193),(-100,211),(-208,228),(-300,241),(-345,245.5)]
rN=[(x,z+(1.7 if x<160 else .6)) for x,z in rN]
def ramp(R_,side):
    pts=[np.array(q) for q in O(*R_)]
    for X in(-395,-430,-470): s=sAtX(X); pts.append(mpt(s,side*(14.4+ (1.2 if X>-400 else 0)))[0])
    l=LineString(pts); P=res(l,4.); S=np.r_[0,np.cumsum(np.hypot(*np.diff(P,axis=0).T))]
    x=P[:,0]+OX; y=np.interp(-x,[-222,-170,-100,0,100,200,260,340,395,480],[0,0,.7,1.8,3.0,4.8,6.0,5.8,5.4,5.4])
    for _ in range(6): y[1:-1]=(y[:-2]+2*y[1:-1]+y[2:])/4
    for k in range(len(P)):
        u=min(1,max(0,(-300-x[k])/52)); y[k]=y[k]*(1-u)+mainY(mline.project(Point(P[k])))*u; y[k]=0 if x[k]>143 else y[k]*min(1,(143-x[k])/40)
    return P,S,y
RP,RS,RY=ramp(rS,-1); NP,NS,NY=ramp(rN,1)
def ribbon(P,a,b,hl,hr):
    t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1)[:,None]; r=np.c_[t[:,1],-t[:,0]]
    return unary_union([Polygon([P[k]-r[k]*hl(k),P[k]+r[k]*hr(k),P[k+1]+r[k+1]*hr(k+1),P[k+1]-r[k+1]*hl(k+1)]).buffer(.01) for k in range(a,b)])
mainU=ribbon(MP,0,len(MP)-1,lambda k:halfS(MS[k]),lambda k:halfN(MS[k])).intersection(FAR)
i0=int(np.argmax(RP[:,0]+OX<150)); j0=int(np.argmax(NP[:,0]+OX<150))
rampU=unary_union([ribbon(RP,i0,len(RP)-1,lambda k:3.45,lambda k:3.45),ribbon(NP,j0,len(NP)-1,lambda k:3.45,lambda k:3.45)]).difference(mainU)
rampG=unary_union([ribbon(RP,0,i0,lambda k:3.45,lambda k:3.45),ribbon(NP,0,j0,lambda k:3.45,lambda k:3.45)])
rlS,rlN=LineString(RP),LineString(NP)
def deckY(x,z):
    p=Point(x,z); s=mline.project(p); d=mline.distance(p)
    if d<halfS(s)+.12: return float(mainY(s))
    a,b=rlS.distance(p),rlN.distance(p); l,S,y=(rlS,RS,RY) if a<b else (rlN,NS,NY)
    return float(np.interp(l.project(p),S,y))
deckU=unary_union([mainU,rampU]); allDeck=deckU
# ---- 地面の高さ：環八のまわりは平ら（0）、西へ離れると標高データのまま
G0=(-1560-OX,-470-OZ); GS=8.; nx,nz=int(2460/GS)+1,int(1260/GS)+1
HG=np.zeros((nx,nz))
for i in range(nx):
    for j in range(nz):
        v=DEM(G0[0]+i*GS+OX,G0[1]+j*GS+OZ); HG[i,j]=np.nan if v is None else v-37.
HG=np.where(np.isnan(HG),np.nanmedian(HG),HG); raw=cv2.GaussianBlur(HG.astype(np.float32),(0,0),.8); sm=cv2.GaussianBlur(HG.astype(np.float32),(0,0),3)
wat=[]
gx=G0[0]+np.arange(nx)*GS; gz=G0[1]+np.arange(nz)*GS
XX,ZZ=np.meshgrid(gx,gz,indexing='ij'); w=np.clip((-(XX+OX)-10)/140,0,1); w=w*w*(3-2*w)
near=np.zeros_like(XX); 
from shapely import contains_xy,distance,points
dm=distance(points(XX.ravel(),ZZ.ravel()),mline).reshape(XX.shape); k=np.clip(1-(dm-50)/60,0,1)
HG=(raw*k+sm*(1-k))*w
dd=distance(points(XX.ravel(),ZZ.ravel()),deckU).reshape(XX.shape)
dY=np.vectorize(deckY)(XX,ZZ)
sm_main=np.vectorize(lambda x,z:mline.project(Point(x,z)))(XX,ZZ)
HG=np.where(dd<6.5,np.minimum(HG,dY-.45),HG); HG=np.where((dd>=6.5)&(dd<15),np.minimum(HG,dY-.45+(dd-6.5)*.75+.0),HG)
def terr(x,z):
    a=np.clip((np.asarray(x)-G0[0])/GS,0,nx-1.001); b=np.clip((np.asarray(z)-G0[1])/GS,0,nz-1.001); i=a.astype(int);j=b.astype(int);u=a-i;v=b-j
    # 三角形（対角線は i+1,j → i,j+1）で補間：地面の網と同じ面
    h00,h10,h01,h11=HG[i,j],HG[i+1,j],HG[i,j+1],HG[i+1,j+1]
    return np.where(u+v<=1,h00+(h10-h00)*u+(h01-h00)*v,h11+(h01-h11)*(1-u)+(h10-h11)*(1-v))
def drape(mat,geom,dy):
    """地面に沿わせる：地面の網（三角形）で切って、頂点の高さを網から取る"""
    flatpart=geom.intersection(box(-10-OX,-3000,3000,3000)); flat(mat,flatpart,dy)
    g=geom.intersection(box(-3000,-3000,-10-OX,3000))
    for p in PL(g):
        pp=prepared.prep(p); x0,z0,x1,z1=p.bounds
        for i in range(int((x0-G0[0])//GS),int((x1-G0[0])//GS)+1):
            for j in range(int((z0-G0[1])//GS),int((z1-G0[1])//GS)+1):
                X,Z=G0[0]+i*GS,G0[1]+j*GS; key=((math.floor((X+4)/CH)+.5)*CH,(math.floor((Z+4)/CH)+.5)*CH)
                for tr in(Polygon([(X,Z),(X+GS,Z),(X,Z+GS)]),Polygon([(X+GS,Z),(X+GS,Z+GS),(X,Z+GS)])):
                    if not pp.intersects(tr): continue
                    q=tr if pp.contains(tr) else p.intersection(tr)
                    for c in PL(q):
                        v,t=tri(c); 
                        if len(t): A.add(mat,np.c_[v[:,0],terr(v[:,0],v[:,1])+dy,v[:,1]],v,t,key)
def on(x,z,dy=0): return float(terr(x,z))+dy
# ---- 下の道
lines=[[] for _ in range(5)]
for p,l in roads():
    if p['type'] not in('通常部',) or p['rdCtg']=='高速自動車国道等' or p['state']=='トンネル': continue
    g=LineString([T(*q) for q in l])
    if g.intersects(FAR): lines[W.get(p['rnkWidth'],1)].append(g)
def merge(ls):
    m=linemerge(unary_union([LineString([(round(x,1),round(y,1)) for x,y in l.coords]) for l in ls if l.length>.3])); return list(m.geoms) if hasattr(m,'geoms') else [m]
R=[merge(x) if x else [] for x in lines]
HALF[2]=3.0; TC.HALF[2]=3.0
U=[l.buffer(HALF[c],cap_style=1 if c<3 else 2) for c in range(5) for l in R[c]]+[rampG]
bigU=unary_union([l.buffer(HALF[4],cap_style=2) for l in R[4]]+[rampG]).buffer(15).buffer(-15)
roadU=unary_union(U+[bigU]).buffer(4).buffer(-4).simplify(.08).intersection(FAR)
emb=deckU.intersection(box(-3000,-3000,-355-OX,3000)); emb=emb.difference(box(-1330-OX,-500,-1085-OX,900))      # 盛土・切土の区間（下に道は無い）
over=unary_union([l.buffer(HALF[c]+1) for c in(2,) for l in R[c]])
roadU=roadU.difference(emb.buffer(1.0))
walkU=unary_union([l.buffer(HALF[c]+WALK[c],cap_style=2) for c in(3,4) for l in R[c]]).difference(roadU).buffer(-.35).buffer(.35).intersection(FAR)
bld=[]
for x,y,d in layers():
    def polys(f):
        g=f['geometry']; cs=[g['coordinates']] if g['type']=='Polygon' else g['coordinates'] if g['type']=='MultiPolygon' else []
        for c in cs: yield Polygon([T(*ll(x+a/4096,y+b/4096)) for a,b in c[0]],[[T(*ll(x+a/4096,y+b/4096)) for a,b in h] for h in c[1:]])
    a,b=T(*ll(x,y)),T(*ll(x+1,y+1)); t=box(a[0],b[1],b[0],a[1])
    if not t.intersects(FAR): continue
    for f in d.get('waterarea',{}).get('features',[]):
        for p in polys(f): wat.append(make_valid(p).buffer(.05))
    for f in d.get('building',{}).get('features',[]):
        for p in polys(f):
            p=make_valid(p).intersection(t)
            for q in getattr(p,'geoms',[p]):
                if q.geom_type=='Polygon' and q.area>3: bld.append((q,f['properties']['ftCode'],q.distance(t.exterior)<.3))
water=unary_union(wat).buffer(-1.1).buffer(1.1).intersection(FAR).simplify(.3); roadDeck=roadU.union(walkU); waterV=water.difference(roadDeck).difference(emb.buffer(2))
edge=[b for b in bld if b[2]];rest=[b for b in bld if not b[2]]; eu=unary_union([b[0].buffer(.06) for b in edge]).buffer(-.06)
for g in getattr(eu,'geoms',[eu]):
    k_=[b[1] for b in edge if b[0].intersects(g)]; rest.append((g,k_[0] if k_ else 3101,False))
kan=LineString(O((340,-400),(330,-280),(300,-150),(222,128),(170,350),(110,560),(60,740)))
VIEW=unary_union([mline.intersection(FAR).buffer(330),kan.buffer(260)])
keep=unary_union([roadU.buffer(.5),walkU.buffer(.3),deckU.buffer(5)]); kp=prepared.prep(keep); B=[]
for g,k_,_ in rest:
    g=make_valid(g).simplify(.3)
    if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
    if g is None or g.area<14 or not FAR.contains(g.centroid): continue
    if not VIEW.contains(g.centroid) and g.area<230: continue
    if kp.intersects(g):
        a=g.area; g=g.difference(keep)
        if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
        if g is None or g.area<a*.6 or g.area<14: continue
        g=g.simplify(.2)
        if g.geom_type!='Polygon': continue
    B.append((g,k_))
print('buildings',len(B))
# ---- 地面を貼る
def px2T(px,py): return T(*ll(CL.X0+px/256,CL.Y0+py/256))
cs,hr=cv2.findContours(CL.cls,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_SIMPLE); ps=[];hs_=[]
for c,h_ in zip(cs,hr[0]):
    if len(c)<4 or cv2.contourArea(c)<25: continue
    (ps if h_[3]<0 else hs_).append(make_valid(Polygon([px2T(a[0][0]+.5,a[0][1]+.5) for a in c])).buffer(.8).simplify(1.6))
park=Polygon(O((-770,300),(-380,262),(-10,205),(185,180),(120,480),(40,700),(-100,680),(-300,690),(-740,730)))
green=unary_union(ps).difference(unary_union(hs_)).union(park).union(deckU.buffer(13)).buffer(0)
base=FAR.difference(roadDeck).difference(waterV).difference(emb.buffer(-.4)); grass=base.intersection(green); lot=base.difference(grass)
print('drape'); drape('grass',grass,0); drape('lot',lot,0); drape('road',roadU,0); drape('walk',walkU.intersection(box(-60-OX,-3000,3000,3000)),.14); sides('curb',walkU.intersection(box(-60-OX,-3000,3000,3000)),-.02,.14)
drape('water',waterV,-1.6)
for p in PL(waterV):
    for r in [p.exterior,*p.interiors]:
        for a,b in zip(r.coords,list(r.coords)[1:]):
            if math.dist(a,b)<.05: continue
            q=[(a[0],on(*a,-1.7),a[1]),(b[0],on(*b,-1.7),b[1]),(b[0],on(*b,.05),b[1]),(a[0],on(*a,.05),a[1])]
            for v in(q,[q[1],q[0],q[3],q[2]]): quad('concrete',*v,(0,0),(math.dist(a,b),0),(math.dist(a,b),1.7),(0,1.7))
# ---- 本線・ランプの床
def strips(P,S,Yf,hl,hr,a,b,mat='ramp',clip=None):
    t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1)[:,None]; r=np.c_[t[:,1],-t[:,0]]
    for k in range(a,b):
        pts=[(P[k]-r[k]*hl(k),k),(P[k]+r[k]*hr(k),k),(P[k+1]+r[k+1]*hr(k+1),k+1),(P[k+1]-r[k+1]*hl(k+1),k+1)]
        A.add(mat,[(p[0],Yf(i),p[1]) for p,i in pts],[(0,S[k]),(hl(k)+hr(k),S[k]),(hl(k)+hr(k),S[k+1]),(0,S[k+1])],[0,3,2,0,2,1])
    return r
mi=[k for k in range(len(MP)) if FAR.contains(Point(MP[k]))]; m0,m1=mi[0],mi[-1]
mr=strips(MP,MS,lambda k:MY[k],lambda k:halfS(MS[k]),lambda k:halfN(MS[k]),m0,m1)
for q in PL(rampU):       # ランプ：本線と重ならない所だけ
    g0=q.bounds
    for x in np.arange(math.floor(g0[0]/6)*6,g0[2],6.):
        for c in PL(q.intersection(box(x,-3000,x+6,3000))):
            v,t=tri(c); A.add('ramp',np.c_[v[:,0],[deckY(*u) for u in v],v[:,1]],v,t)
# 側面・桁・壁
rp_=prepared.prep(rampU.buffer(.3)); mp_=prepared.prep(mainU.buffer(-.4))
def wall_(p,q,y0,y1,ya,yb,mat,s0,s1):
    a,b=(p[0],y0,p[1]),(q[0],y1,q[1]); c,d=(q[0],yb,q[1]),(p[0],ya,p[1]); quad(mat,a,b,c,d,(s0,0),(s1,0),(s1,abs(yb-y1)),(s0,abs(ya-y0)))
def side(P,S,Y,hf,sg,a,b,skip,sound):
    t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1)[:,None]; r=np.c_[t[:,1],-t[:,0]]
    for k in range(a,b):
        E=lambda i,e:P[i]+r[i]*sg*(hf(i)+e); m=(E(k,0)+E(k+1,0))/2
        if skip(m): continue
        i,j=(k,k+1) if sg>0 else (k+1,k); X=m[0]+OX
        g=min(on(*E(k,.3)),on(*E(k+1,.3))); viad=Y[k]-g>3.2
        top=lambda i:Y[i]+.95
        # 内側・外側・上
        wall_(E(j,.0),E(i,.0),Y[j]-.05,Y[i]-.05,top(j),top(i),'concrete',S[j],S[i]); wall_(E(i,.3),E(j,.3),(Y[i]-1.6 if viad else on(*E(i,.3))-1.2),(Y[j]-1.6 if viad else on(*E(j,.3))-1.2),top(i),top(j),'concrete',S[i],S[j])
        quad('concrete',(*E(j,0)[:1],top(j),E(j,0)[1]),(E(i,0)[0],top(i),E(i,0)[1]),(E(i,.3)[0],top(i),E(i,.3)[1]),(E(j,.3)[0],top(j),E(j,.3)[1]),(0,0),(1,0),(1,.3),(0,.3))
        if sound(X):
            for p,q,(u,v) in((E(j,.12),E(i,.12),(j,i)),(E(i,.2),E(j,.2),(i,j))): wall_(p,q,top(u),top(v),top(u)+2.1,top(v)+2.1,'soundwall',S[u],S[v])
nocross=lambda m:False
inR=lambda m:rampU.buffer(.5).contains(Point(m)); inM=lambda m:mainU.buffer(-.3).contains(Point(m))
snd=lambda X:-1500<X<-690 or 225<X<840 or -640<X<-420
side(MP,MS,MY,lambda k:halfS(MS[k]),-1,m0,m1,inR,snd); side(MP,MS,MY,lambda k:halfN(MS[k]),1,m0,m1,inR,snd)
e1=len(RP)-1; e2=len(NP)-1
side(RP,RS,RY,lambda k:3.45,-1,i0-6,e1,inM,lambda X:False); side(RP,RS,RY,lambda k:3.45,1,i0-6,e1,inM,lambda X:False)
side(NP,NS,NY,lambda k:3.45,-1,j0-6,e2,inM,lambda X:False); side(NP,NS,NY,lambda k:3.45,1,j0-6,e2,inM,lambda X:False)
# 中央分離帯
for k in range(m0,m1):
    E=lambda i,e:MP[i]+mr[i]*e
    for a,b,s in((k,k+1,1),(k+1,k,-1)): wall_(E(a,.3*s),E(b,.3*s),MY[a]-.02,MY[b]-.02,MY[a]+.9,MY[b]+.9,'concrete',MS[a],MS[b])
    quad('concrete',*[(E(i,e)[0],MY[i]+.9,E(i,e)[1]) for i,e in((k,-.3),(k,.3),(k+1,.3),(k+1,-.3))],(0,0),(1,0),(1,1),(0,1))
# 床の裏と橋脚
def under(P,Y,hl,hr,a,b,every):
    t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1)[:,None]; r=np.c_[t[:,1],-t[:,0]]; last=-99
    for k in range(a,b):
        if Y[k]-on(*P[k])<3.2: continue
        q=[P[k]-r[k]*(hl(k)+.3),P[k]+r[k]*(hr(k)+.3),P[k+1]+r[k+1]*(hr(k+1)+.3),P[k+1]-r[k+1]*(hl(k+1)+.3)]; ys=[Y[k]-1.6,Y[k]-1.6,Y[k+1]-1.6,Y[k+1]-1.6]
        A.add('concrete',[(u[0],v,u[1]) for u,v in zip(q,ys)],[(u[0],u[1]) for u in q],[0,2,3,0,1,2])
        if k-last>=every and not roadU.buffer(1.5).intersects(Point(P[k]).buffer(2.2)) :
            last=k; w=hl(k)+hr(k)
            for off_ in((-w*.28,w*.28) if w>20 else (0,)):
                c=P[k]+r[k]*(off_+(hr(k)-hl(k))/2); 
                if roadU.buffer(1).contains(Point(c)): continue
                sides_box(c,t[k],2.2,2.6 if w>20 else 2.0,on(*c)-1,Y[k]-3.2)
            sides_box(P[k]+r[k]*(hr(k)-hl(k))/2,t[k],2.4,w*.86,Y[k]-3.2,Y[k]-1.6)
def sides_box(c,t,l,w,y0,y1):
    if y1-y0<.3: return
    r=np.array([t[1],-t[0]]); q=[c-t*l/2-r*w/2,c-t*l/2+r*w/2,c+t*l/2+r*w/2,c+t*l/2-r*w/2]
    for i in range(4):
        a,b=q[i],q[(i+1)%4]; quad('concrete',(a[0],y0,a[1]),(b[0],y0,b[1]),(b[0],y1,b[1]),(a[0],y1,a[1]),(0,0),(math.dist(a,b),0),(math.dist(a,b),y1-y0),(0,y1-y0))
under(MP,MY,lambda k:halfS(MS[k]),lambda k:halfN(MS[k]),m0,m1,5)
under(RP,RY,lambda k:3.45,lambda k:3.45,i0,e1-12,8); under(NP,NY,lambda k:3.45,lambda k:3.45,j0,e2-12,8)
# ---- 白線：高速
def line3(P,S,Y,lat,w,mat,a,b,dsh=None,ok=None):
    t=np.gradient(P,axis=0); t/=np.linalg.norm(t,axis=1)[:,None]; r=np.c_[t[:,1],-t[:,0]]; L=0.
    for k in range(a,b):
        if ok and not ok(k): continue
        segs=[(0.,1.)]
        if dsh:
            segs=[];s=math.floor(S[k]/(dsh[0]+dsh[1]))*(dsh[0]+dsh[1])
            while s<S[k+1]:
                u=max(s,S[k]);v=min(s+dsh[0],S[k+1])
                if v-u>.05: segs.append(((u-S[k])/(S[k+1]-S[k]),(v-S[k])/(S[k+1]-S[k])))
                s+=dsh[0]+dsh[1]
        for u,v in segs:
            q=[]
            for f,sg in((u,-1),(u,1),(v,1),(v,-1)):
                e=(P[k]+r[k]*(lat(k)+sg*w/2))*(1-f)+(P[k+1]+r[k+1]*(lat(k+1)+sg*w/2))*f; q.append((e[0],Y[k]*(1-f)+Y[k+1]*f+.016,e[1]))
            A.add(mat,q,[(0,0)]*4,[0,3,2,0,2,1])
aux=lambda k:s380+5<MS[k]<s680-85
for sg in(-1,1):
    line3(MP,MS,MY,lambda k:sg*1.5,.2,'white',m0,m1)
    for o in(5.2,8.9): line3(MP,MS,MY,lambda k:sg*o,.15,'white',m0,m1,(8,12))
    line3(MP,MS,MY,lambda k:sg*12.6,.2,'white',m0,m1,None,lambda k:not aux(k)); line3(MP,MS,MY,lambda k:sg*12.6,.3,'white',m0,m1,(5,5),aux)
for P,S,Y,a in((RP,RS,RY,i0-5),(NP,NS,NY,j0-5)):
    for o in(-2.95,2.95): line3(P,S,Y,lambda k:o,.15,'white',a,len(P)-1,None,lambda k:P[k][0]+OX>-372)
# ---- 白線：下の道
major=[(c,l) for c in(2,3,4) for l in R[c] if l.intersects(VIEW)]
ends={e for _,l in major for e in(l.coords[0],l.coords[-1])}; idx=STRtree([l for _,l in major]); nodes=collections.defaultdict(list)
for e in ends:
    for i in idx.query(Point(e).buffer(.6)):
        if major[i][1].distance(Point(e))<.6: nodes[e].append(int(i))
minorU=unary_union([l.buffer(HALF[c]+.8) for c in(0,1) for l in R[c]]+[rampG.buffer(.3)]); cutx=[[] for _ in major]
for e,ids in nodes.items():
    for i in ids:
        li=major[i][1]; ei=min(math.dist(p,e) for p in(li.coords[0],li.coords[-1]))<.6
        for j in ids:
            if i==j: continue
            cj,lj=major[j]; ej=min(math.dist(p,e) for p in(lj.coords[0],lj.coords[-1]))<.6
            if ei and ej and (adiff(ang(li,e),ang(lj,e))>math.radians(145) or len(ids)==2): continue
            cutx[i].append(lj.buffer(HALF[cj]+(5.2 if cj>=2 else 1),cap_style=2).intersection(Point(e).buffer(40)))
pw=[];py=[]
for i,(c,l) in enumerate(major):
    J=unary_union(cutx[i]) if cutx[i] else Point(1e6,1e6); h_=HALF[c]
    def put(g,w,dst,d_=None,cm=False):
        g=g.difference(J); g=g.difference(minorU) if cm else g
        for q in LS(g):
            for s in(dash(q,*d_) if d_ else [q]): dst.append(s.buffer(w/2,cap_style=2))
    if c==4:
        for d in(.28,-.28): put(off(l,d),.15,py)
        for d in(3.95,-3.95): put(off(l,d),.15,pw,(5,5))
    elif c==3: put(l,.15,pw)
    else: put(l,.15,pw,(5,5))
    for d in(h_-.45,.45-h_): put(off(l,d),.15,pw,None,True)
sigs=[]
for w_ in O((222.5,128),(163,365)):
    e=min(ends,key=lambda q:math.dist(q,w_)); e=e if math.dist(e,w_)<20 else w_; arms=[]
    for i in idx.query(Point(e).buffer(3)):
        c,l=major[int(i)]; cs_=[l.coords[0],l.coords[-1]]
        if l.distance(Point(e))>3: continue
        if min(math.dist(p,e) for p in cs_)<12: 
            if l.length>16: arms.append((ang(l,min(cs_,key=lambda p:math.dist(p,e))),HALF[c]))
        else:
            s=l.project(Point(e))
            for sg in(1,-1): q=l.interpolate(max(0,min(l.length,s+sg*18))); arms.append((math.atan2(q.y-e[1],q.x-e[0]),HALF[c]))
    A2=[]
    for a,h_ in sorted(arms,key=lambda t:-t[1]):
        if all(adiff(a,b)>math.radians(35) for b,_ in A2): A2.append((a,h_))
    main=max(A2,key=lambda t:t[1])[0]; out=[[a,h_,0 if abs(math.sin(a-main))<.7 else 1] for a,h_ in A2]
    for o in out: o.append(max([p[1] for p in out if p[2]!=o[2]] or [4.]))
    S_=dict(x=e[0],z=e[1],arms=[])
    for a,h_,ax,oh in out:
        d=np.array([math.cos(a),math.sin(a)]); r=np.array([d[1],-d[0]]); zc=np.array(e)+d*(oh+2.9); x=-h_+.7
        while x<h_-.5: q=zc+r*x; pw.append(LineString([q-d*1.5,q+d*1.5]).buffer(.23,cap_style=2)); x+=.95
        st=np.array(e)+d*(oh+6.4); pw.append(LineString([st+r*.35,st+r*(h_-.5)]).buffer(.2,cap_style=2)); S_['arms'].append(dict(dx=float(d[0]),dz=float(d[1]),h=h_,oh=oh,axis=ax))
    sigs.append(S_); print('signal',[round(v) for v in e],[(round(math.degrees(o[0])),o[1],o[2]) for o in out])
drape('white',unary_union(pw).intersection(roadU),.012); drape('yellow',unary_union(py).intersection(roadU),.012)
# ---- 建物
def roofcol(g):
    c=g.representative_point(); lon=(c.x+OX)/(zoom.M*zoom.K)+zoom.LON0; lat=(c.y+OZ)/110940+zoom.LAT0; n=2**16
    px=int(((lon+180)/360*n-CL.X0)*256); py_=int(((1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n-CL.Y0)*256); b,gg,r=CL.P[max(0,py_-1):py_+2,max(0,px-1):px+2].reshape(-1,3).mean(0)*.92
    return min(PAL,key=lambda k:sum((u-v)**2 for u,v in zip((r,gg,b),PAL[k])))
stat=collections.Counter()
QM={'bpal','batlas','bwin',*('bw%d'%k for k in range(8))}      # 四角だけの材質は、三角形の番号を書かない
import sys; sys.path.insert(0,'..'); import bld
for g,k_ in bld.Dress(B,A,'res/tokyo.json',roadU,on):
    c=g.centroid; key=(c.x,c.y); ar=g.area; rc=rect_of(g); rf=roofcol(g); hs=rnd.random(); u0=rnd.randrange(4); ring=list(g.exterior.coords); ring=ring if LinearRing(ring).is_ccw else ring[::-1]
    y0=min(on(*p) for p in ring); n0={k2:len(v[0]) for k2,v in A.items()}
    near=VIEW.contains(c); dk=kan.distance(c)<75
    if k_ in(3111,3112):
        v,t=tri(g); h=5; A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.3),v[:,1]],v,t,key); A.add('eave',np.c_[v[:,0],np.full(len(v),h),v[:,1]],v,t[:,::-1],key)
        for a,b in zip(ring,ring[1:]): wall('roof_'+rf,a,b,h+.3,'x',key,h)
    elif (k_==3102 and ar>70) or (dk and ar>130) or ar>380:
        f=2+int(hs*3)+(ar>250)+(3 if dk else 0)+(2 if ar>700 and k_==3102 else 0); h=3.3*f; m='rc%d'%int(hs*2.99)
        for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'rc',key,-1.5 if y0 else 0,rnd.randrange(8)); wall('concrete',a,b,h+.7,'x',key,h)
        v,t=tri(g); A.add('concrete',np.c_[v[:,0],np.full(len(v),h+.7),v[:,1]],v,t,key); stat['rc']+=1
    else:
        h=5.8 if hs<.8 else 8.4; m='house%d'%rnd.randrange(3); wm=m; low=-2.0 if c.x+OX<-10 else 0
        if rc and rc[1]>.8:
            r=rc[0]
            for i in range(4): wall(m,r[i],r[(i+1)%4],h,'house',key,0,u0)
            hr_={'white':'gray','green':'dark'}.get(rf,rf); gable(r,h,math.dist(r[1],r[2])*.5*.42,.35,'tile_'+hr_,m,key); sk=r
        else:
            for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'house',key,0,u0)
            v,t=tri(g); A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.05),v[:,1]],v,t,key); sk=ring[:-1]
        if low:
            for i in range(len(sk)): a,b=sk[i],sk[(i+1)%len(sk)]; wall('concrete',a,b,0,'x',key,low)
        stat['house']+=1
    if y0:       # 地面の高さへ持ち上げる
        for k2,v in A.items():
            for q in v[0][n0.get(k2,0):] if k2[0]==math.floor(key[0]/CH) and k2[1]==math.floor(key[1]/CH) else []: q[:,1]+=y0
print(stat)
# ---- 小物
lamps=[];poles=[];trees=[];hl=[]
for i,(c,l) in enumerate(major):
    if c<3 or l.distance(kan)>40: continue
    J=unary_union(cutx[i]) if cutx[i] else Point(1e6,1e6); s=12;n=0
    while s<l.length-5:
        p,d=along(l,s,(1 if n%2 else -1)*(HALF[c]+.6)); P=Point(p)
        if walkU.contains(P) and not J.buffer(1).contains(l.interpolate(s)) and mainU.distance(P)>2 and FAR.contains(P): lamps.append([p[0],p[1],math.degrees(math.atan2(d[0],d[1]))+(0 if n%2 else 180)])
        s+=26;n+=1
lampY=[.14]*len(lamps)
for P,S,Y,a,b,sg_ in((RP,RS,RY,i0,e1,-1),(NP,NS,NY,j0,e2,1)):      # ランプの外側の壁ぎわ
    t_=np.gradient(P,axis=0); t_/=np.linalg.norm(t_,axis=1)[:,None]
    for u in np.arange(S[a]+8,S[b]-40,32):
        k=int(np.searchsorted(S,u)); q=P[k]+np.array([t_[k,1],-t_[k,0]])*sg_*3.85; lamps.append([q[0],q[1],math.degrees(math.atan2(t_[k,0],t_[k,1]))+(180 if sg_<0 else 0)]); lampY.append(Y[k])
s=MS[m0]+20;n=0
while s<MS[m1]-10:      # 本線の照明（中央分離帯の両側）
    p,d=mpt(s,0); hl.append([p[0],p[1],float(mainY(s))+.9,math.degrees(math.atan2(d[0],d[1]))]); s+=42
allB=prepared.prep(unary_union([b[0] for b in B]).buffer(.4)); pr=prepared.prep(unary_union([roadU,walkU,waterV,deckU.buffer(6)]).buffer(.25)); used=[]
for c in(1,2):
    for l in R[c]:
        if l.length<45 or not l.intersects(VIEW) or (kan.distance(l)>230 and mline.distance(l)>90): continue
        for sd in(1,-1):
            run=[];new=[];s=8
            while s<l.length-4:
                p,d=along(l,s,sd*(HALF[c]+.6));P=Point(p)
                if FAR.contains(P) and not allB.contains(P) and not pr.contains(P) and all(math.dist(p,u)>17 for u in used): run.append([p[0],p[1],math.degrees(math.atan2(d[0],d[1])),on(*p)])
                else:
                    if len(run)>1: new.append(run)
                    run=[]
                s+=30
            if len(run)>1: new.append(run)
            if new: poles+=new; used+=[r[:2] for q in new for r in q]; break
gt=grass.difference(deckU.buffer(5)).difference(roadDeck.buffer(1.5)).intersection(unary_union([mline.buffer(75),kan.buffer(70)])).difference(unary_union([b[0] for b in B]).buffer(1.5)); gp=prepared.prep(gt); tg=set();tr_=0
while len(trees)<430 and tr_<30000:
    tr_+=1; p=(rnd.uniform(-1500-OX,300-OX),rnd.uniform(-300-OZ,700-OZ)); q=(int(p[0]//6),int(p[1]//6))
    if q in tg or not gp.contains(Point(p)): continue
    if mline.distance(Point(p))>75 and kan.distance(Point(p))>70: continue
    tg.add(q); trees.append((p[0],p[1],on(*p)))
# ---- 道筋：環八（内回り・北行き）→ 左折 → 入口ランプ → 加速車線 → 本線の左車線
k8=max((l for l in R[4] if l.distance(kan)<25),key=lambda l:l.length)
if k8.coords[0][1]>k8.coords[-1][1]: k8=LineString(k8.coords[::-1])      # 北行き
X_=O((222.5,128))[0]; sX=k8.project(Point(X_)); print('kanpachi',k8.length,sX)
route=[]; s=max(5,sX-300)
while s<sX-20: p,_=along(k8,s,-5.6+1.3*min(1,max(0,(s-sX+50)/25))); route.append([p[0],0,p[1],0]); s+=3
stop=len(route)-2
a0=int(np.searchsorted(RS,27)); p0,d0=along(k8,sX-15,-4.3); t0=RP[a0+1]-RP[a0-1]; t0/=np.linalg.norm(t0)
for p in arc(p0,d0,RP[a0],t0,14)[1:]: route.append([p[0],0,p[1],1])
sa,sb=sAtX(-455),sAtX(-520)
for k in range(a0+1,len(RP)):
    if mline.project(Point(RP[k]))>sa: break
    route.append([RP[k][0],RY[k],RP[k][1],2 if RP[k][0]+OX>100 else 3])
s=sa+4; q0=np.array([route[-1][0],route[-1][2]]); l0=float(np.dot(q0-mpt(sa,0)[0],[mpt(sa,0)[1][1],-mpt(sa,0)[1][0]]))
end=sAtX(-1290)
while s<end:
    u=min(1,max(0,(s-sb)/110)); u=u*u*(3-2*u); v=min(1,(s-sa)/40); lat=(l0*(1-v)-14.4*v)*(1-u)-10.75*u
    p,_=mpt(s,lat); route.append([p[0],float(mainY(s)),p[1],4]); s+=5
RT=route; bend=max(math.degrees(adiff(math.atan2(b[2]-a[2],b[0]-a[0]),math.atan2(c[2]-b[2],c[0]-b[0]))) for a,b,c in zip(RT,RT[1:],RT[2:])); print('route',len(RT),sum(math.dist(a[:3],b[:3]) for a,b in zip(RT,RT[1:])),'bend',bend)
V=[12.5,4.6,11.,17.,23.]; sp=[V[q[3]] for q in RT]
for k in range(len(RT)-2,-1,-1): sp[k]=min(sp[k],math.sqrt(sp[k+1]**2+2*1.1*math.dist(RT[k][:3],RT[k+1][:3])))
def nr(X,Z): return min(range(len(RT)),key=lambda j:math.dist((RT[j][0]+OX,RT[j][2]+OZ),(X,Z)))
turn=next(k for k in range(len(RT)) if RT[k][3]==1)
cues=[dict(i=turn,text='左折　東京IC 入口（東名高速）',icon='Left'),dict(i=nr(-520,240),text='東名高速 本線に合流',icon='KeepRight'),dict(i=len(RT)-3,text='東名高速 下り　直進',icon='Straight')]
r2=lambda v:round(float(v),2); signs=[]
def sg(l,s,lat,w,h,lines_,size,kind,y=.14,bottom=4.9): p,d=along(l,s,lat); signs.append(dict(x=r2(p[0]),z=r2(p[1]),y=r2(y),yaw=r2(math.degrees(math.atan2(d[0],d[1]))),w=w,h=h,size=size,lines=lines_,kind=kind,bottom=bottom))
sg(k8,sX-170,-HALF[4]-.8,5.0,2.3,['← 東名高速','東京IC 入口'],.9,'green'); sg(k8,sX-62,-HALF[4]-.8,5.4,2.3,['← 東名高速・厚木','↑ 環八通り　荻窪'],.75,'')
sg(rlS,RS[int(np.searchsorted(-(RP[:,0]+OX),-120))],-4.4,4.8,2.3,['東名高速','厚木・静岡'],.95,'green',.6)
for X in(-760,-1150): s=sAtX(X); sg(mline,s,-halfS(s)-.6,6,2.6,['東名高速 下り','東京料金所　直進'],.95,'green',float(mainY(s)),5.0)
cars=[]
streams=[]
def st3(pts,speed,count,stops=[]): streams.append(dict(pts=[r2(v) for p in pts for v in(p[0],p[2])],ys=[r2(p[1]) for p in pts],stops=stops,speed=speed,count=count))
for lat,sp_ in((-3.4,27.),(-7.05,24.),(-10.75,21.5)):
    P=[(*(lambda q:(q[0],float(mainY(s)),q[1]))(mpt(s,lat)[0]),) for s in np.arange(MS[m0]+5,MS[m1]-5,6)]; st3(P,sp_,8)
    P=[(*(lambda q:(q[0],float(mainY(s)),q[1]))(mpt(s,-lat)[0]),) for s in np.arange(MS[m0]+5,MS[m1]-5,6)][::-1]; st3(P,sp_,7)
kin=[s for s in np.arange(3,k8.length-3,4) if FAR.buffer(-15).contains(k8.interpolate(s))]
for lat in(-5.6,-2.1):
    for rev in(False,True):
        P=[along(k8,s,lat if not rev else -lat)[0] for s in kin]; P=P[::-1] if rev else P; stp=[]
        for q,S_ in enumerate(sigs):
            u=k8.project(Point(S_['x'],S_['z'])); d=along(k8,u,0)[1]*(-1 if rev else 1); b=min(S_['arms'],key=lambda a:a['dx']*d[0]+a['dz']*d[1]); pos=(u-kin[0] if not rev else kin[-1]-u)-(b['oh']+7.2)
            if pos>15: stp.append(dict(d=r2(pos),sig=q,axis=b['axis']))
        st3([(p[0],0,p[1]) for p in P],13.5 if lat==-2.1 else 12.2,7,sorted(stp,key=lambda q:q['d']))
near_roads=[dict(w=HALF[c]*2,pts=[round(v,1) for p in l.simplify(.6).coords for v in p]) for c in range(1,5) for l in R[c] if l.intersects(VIEW)]
near_roads+=[dict(w=26,pts=[round(float(v),1) for p in MP[m0:m1:3] for v in p]),dict(w=6.5,pts=[round(float(v),1) for p in RP[::3] for v in p]),dict(w=6.5,pts=[round(float(v),1) for p in NP[::3] for v in p])]
meta=dict(name='東京',source='国土地理院「地理院タイル」（ベクトルタイル・道路中心線・基盤地図情報数値標高モデル・空中写真）を加工して作成',
 route=[r2(v) for p in RT for v in p[:3]],routeSpeed=[r2(v) for v in sp],cues=cues,signs=signs,tolls=[],cars=[],bounds=[r2(v) for v in FAR.bounds],
 ground=[r2(-10-OX),r2(FAR.bounds[1]),r2(FAR.bounds[2]),r2(FAR.bounds[3])],stops=[dict(i=stop,sig=0,axis=min(sigs[0]['arms'],key=lambda a:a['dz'])['axis'])],
 signals=[dict(x=r2(s['x']),z=r2(s['z']),arms=[{k:(r2(v) if k!='axis' else v) for k,v in a.items()} for a in s['arms']]) for s in sigs],streams=streams,roads=near_roads,
 lamps=[r2(v) for l in lamps for v in l],lampY=[r2(v) for v in lampY],highLamps=[r2(v) for l in hl for v in l],poles=[dict(pts=[r2(v) for p in r for v in p[:3]],ys=[r2(p[3]) for p in r]) for r in poles],trees=[r2(v) for t in trees for v in t[:2]],treeY=[r2(t[2]) for t in trees],goal=[])
json.dump(meta,open('res/tokyo.json','w'),ensure_ascii=False,separators=(',',':'))
mats=sorted({k[2] for k in A}); out=bytearray(struct.pack('<4sii',b'TWN1',len(mats),0))
for m in mats: b=m.encode(); out+=struct.pack('<B',len(b))+b
n=tv=tt=0
for (i,j,m),(V_,UV,Tt,_) in sorted(A.items()):
    V_=np.vstack(V_);UV=np.vstack(UV);Tt=np.concatenate(Tt)
    if m in('grass','lot','road','water','roof_x'):        # 地面：同じ点をまとめて、なめらかな面にする
        q,ix,inv=np.unique(np.round(V_,2),axis=0,return_index=True,return_inverse=True); V_=V_[ix];UV=UV[ix];Tt=inv.ravel()[Tt]
    cx,cz=(i+.5)*CH,(j+.5)*CH; lim=np.abs((V_-[cx,0,cz])*100).max(); sc=1 if lim<32000 else 2; q=np.round((V_-[cx,0,cz])*100/sc).astype(int).clip(-32767,32767).astype('<i2')
    if m in('road','grass','soil','lot','walk','yard','water','bank','ramp','concrete','soundwall'): UV=UV-np.floor(UV.min(0)/200)*200 if m in('ramp','concrete','soundwall') else UV-np.floor(UV.min(0)/4)*4
    out+=struct.pack('<iffiii',mats.index(m),cx,cz,sc,len(q),-(len(q)//4) if m in QM else len(Tt)); out+=q.tobytes()+UV.astype('<f2').tobytes()+(b'' if m in QM else Tt.astype('<i4').tobytes()); n+=1;tv+=len(q);tt+=len(Tt)//3
struct.pack_into('<i',out,8,n); open('res/tokyo_mesh.bytes','wb').write(out); print('meshes',n,'verts',tv,'tris',tt,'MB',len(out)/1e6,'lamps',len(lamps),len(hl),'poles',sum(map(len,poles)),'trees',len(trees))
import pickle; pickle.dump(dict(A={k:(np.vstack(v[0]),np.concatenate(v[2])) for k,v in A.items()},RT=RT),open('dbg.pkl','wb'))
