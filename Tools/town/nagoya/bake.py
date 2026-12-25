# 名古屋IC：東名の出口料金所 → ループ → 東山通（東行き）→ 川ぞいの市道 → トラックターミナル（約 1.4km）を実寸で作る。
# 高さは標高データの差。出典：国土地理院「地理院タイル」を加工
import sys
from town_common import *
import town_common as TC
from dem import h as DEM
from shapely import distance,points
OX,OZ,BASE=78.,-209.5,47.5
def T(lon,lat): a=zoom.xy(lon,lat); return a[0]-OX,a[1]-OZ
def O(*p): return [(x-OX,z-OZ) for x,z in p]
FAR=box(-600-OX,-430-OZ,640-OX,330-OZ); rnd=random.Random(11)
def smooth(P,n):
    P=np.array(P,float)
    for _ in range(n): P[1:-1]=(P[:-2]+2*P[1:-1]+P[2:])/4
    return P
class Rib:      # 帯：中心線・高さ・半幅
    def __init__(s,pts,hw,st=3.,sm=6,ysm=6):
        a=np.array(pts,float); l=LineString(a[:,:2]); d=np.r_[0,np.cumsum(np.hypot(*np.diff(a[:,:2],axis=0).T))]; n=max(2,int(l.length/st))
        u=np.linspace(0,l.length,n+1); s.P=smooth([l.interpolate(v).coords[0] for v in u],sm)-[OX,OZ]
        s.Y=smooth(np.interp(u,d,a[:,2]),ysm)-BASE; s.S=np.r_[0,np.cumsum(np.hypot(*np.diff(s.P,axis=0).T))]; s.l=LineString(s.P); s.hw=hw
        t=np.gradient(s.P,axis=0); s.t=t/np.linalg.norm(t,axis=1)[:,None]; s.r=np.c_[s.t[:,1],-s.t[:,0]]
        s.poly=unary_union([Polygon([s.P[k]-s.r[k]*hw,s.P[k]+s.r[k]*hw,s.P[k+1]+s.r[k+1]*hw,s.P[k+1]-s.r[k+1]*hw]).buffer(.02) for k in range(n)])
    def y(s,x,z): return float(np.interp(s.l.project(Point(x,z)),s.S,s.Y))
# ---- 出口ランプと高架
LOOP=Rib([(100,-216,47.5),(62,-206.5,47.5),(34,-198,47.5),(-13,-185,47.5),(-45,-168,47.4),(-79,-147,47.1),(-134,-116,46.2),(-160,-101,45.6),(-183,-87,44.6),(-204,-75,43.3),(-218,-60,41.7),(-225,-42,40.2),(-222,-24,39.3),(-212,-9,39.2),(-196,0,39.6),(-178,5,40.5),(-146,12.5,42.3),(-121,16,43.8),(-74,20.5,46.7),(-43,25.5,48.2),(-14,31,48.75),(20,36,48.72)],3.5,sm=10,ysm=12)
WEST=Rib([(-146,-106,45.9),(-183,-95.5,45.7),(-237,-77,43.9),(-294,-55,43.2),(-335,-44,43.1),(-380,-36,43.1)],3.3)
ENT=Rib([(16,17,45.2),(-30,4,43.7),(-57,-1,43.6),(-71,-14,43.4),(-79,-33,43.3),(-77,-50,43.6),(-71,-62,44.4),(-58,-77,45.6),(-33,-95,47.1),(-5,-112,47.5)],3.3,sm=8)
V1=Rib([(-66,-122,47.5),(-79,-116,47.6),(-96,-105,48.1),(-121,-93,48.6),(-136,-86,48.8),(-159,-77,48.8),(-183,-69,48.7),(-212,-60,48.5),(-262,-49,46.2),(-302,-42,44.0),(-330,-38,43.3),(-380,-31,43.1)],3.6)
V3=Rib([(-256,-27,45.6),(-227,-29,46.6),(-203,-34.5,46.9),(-183,-41,47.1),(-142,-58,47.5),(-107,-77,47.8),(-60,-101,47.7),(-34,-113,47.5),(-10,-124,47.5)],3.6)
V5=Rib([(-252,-20,45.6),(-240,-19,45.8),(-215,-16.5,45.9),(-190,-14,45.9),(-176,-12,45.8)],3.9,sm=2)
decks=[V1,V3,V5]
# ---- 東名の本線（盛土と橋）
mainL=[]
for p,l in roads():
    if p['rdCtg']=='高速自動車国道等' and p['rnkWidth']=='19.5m以上':
        q=[T(*a) for a in l]; g=LineString(q)
        if FAR.buffer(300).intersects(g) and g.centroid.x+OX>-40+0 and not(g.centroid.x+OX<275 and g.centroid.y+OZ<-60): mainL.append(LineString([(round(a,1),round(b,1)) for a,b in q]))
ml=linemerge(unary_union(mainL)); ml=max(getattr(ml,'geoms',[ml]),key=lambda l:l.length)
cs=np.array(ml.coords)+[OX,OZ]; n=int(ml.length/6); u=np.linspace(0,ml.length,n+1); mp=np.array([ml.interpolate(v).coords[0] for v in u])+[OX,OZ]
dy=np.array([DEM(*q) or np.nan for q in mp],float); dy=np.where(np.isnan(dy),np.nanmedian(dy),dy); my=np.array([dy[max(0,k-7):k+8].max() for k in range(n+1)])
TM=Rib(np.c_[mp,smooth(my,20)],13.5,st=6.,sm=3,ysm=10); print('tomei',TM.l.length,(TM.Y.min()+BASE,TM.Y.max()+BASE),TM.P[0]+[OX,OZ],TM.P[-1]+[OX,OZ])
deckU=unary_union([d.poly for d in decks]+[TM.poly])
# ---- 下の道
lines=[[] for _ in range(5)]; thin=[]
cutW=box(-248-OX,-40-OZ,-181-OX,-4-OZ)
for p,l in roads():
    if p['type']!='通常部' or p['state']=='トンネル': continue
    g=LineString([T(*q) for q in l])
    if not g.intersects(FAR): continue
    if p['rdCtg']=='高速自動車国道等':
        if p['rnkWidth'] not in('19.5m以上',) and p['state']=='通常部' and g.centroid.x+OX>165: thin.append(g)
        continue
    c=W.get(p['rnkWidth'],1); c=2 if p['rdCtg'][:2]=='都道' and c==1 else c
    if p['rdCtg'][:2]!='都道' and c==1 and LineString(O((-150,13),(-121,15),(-74,18),(-42,21),(-43,31))).buffer(3).contains(g): continue      # ループの続き（帯で作る）
    if p['rdCtg'][:2]=='市区' and c==1 and LineString(O((221,46),(222,28),(202,-3))).buffer(2).contains(g): c=2
    for q in LS(g.difference(cutW)) if p['rdCtg'][:2]=='都道' else [g]: lines[c].append(q)
def merge(ls):
    m=linemerge(unary_union([LineString([(round(x,1),round(y,1)) for x,y in l.coords]) for l in ls if l.length>.3])); return list(m.geoms) if hasattr(m,'geoms') else [m]
R=[merge(x) if x else [] for x in lines]
plaza=Polygon(O((-72,-101),(-50,-96),(20,-118),(60,-136),(170,-180),(235,-212),(252,-262),(150,-243),(40,-214),(-15,-193),(-52,-172),(-110,-138),(-96,-116)))
yard=Polygon(O((262,-100),(303,-116),(315,-202),(288,-192),(233,-163),(231,-148),(244,-136)))
# ---- 道筋（先に決めて、曲がり角を広げる）
EB=LineString(O((-43,31),(16,34),(130,46),(211,50.5),(240,48.6)))
SBp=O((222,40),(221.5,30),(202,-3),(182,-4),(106,-10),(28,-18),(-3,-29),(-5,-44),(-6,-77),(-7,-86),(11,-93),(29,-100),(137,-145),(164,-152),(184,-157),(202,-159),(214,-157),(228,-147),(238,-137),(255,-107))
sb=LineString(SBp); m=int(sb.length/2); SB=LineString(smooth([sb.interpolate(k*sb.length/m).coords[0] for k in range(m+1)],26))
route=[]
def add(p,k):
    p=np.array(p[:2],float)
    if not route or math.dist(route[-1][:2],p)>.9: route.append([p[0],p[1],k])
k0=int(np.argmin(np.hypot(*(LOOP.P-[0,0]).T)))
sE=EB.project(Point(O((14,33))[0]))
kE=int(np.argmin(np.abs(LOOP.P[:,0]+OX-(-22))+50*(np.arange(len(LOOP.P))<len(LOOP.P)//2)))
for k in range(k0,kE): add(LOOP.P[k],0)
s=EB.project(Point(LOOP.P[kE])); q,d=along(EB,s,0); l0=float(np.dot(LOOP.P[kE]-q,[d[1],-d[0]])); s0=s; sT=EB.project(Point(O((206,50))[0]))
while s<sT: v=min(1,(s-s0)/45); v=v*v*(3-2*v); add(along(EB,s,l0*(1-v)+1.6*v)[0],1); s+=3
iStop=len(route)-1
p0,d0=along(EB,sT+1,1.6); s1=SB.project(Point(O((213.5,17))[0])); p1,d1=along(SB,s1,-1.3)
for p in arc(p0,d0,p1,d1,18): add(p,2)
gateS=SB.project(Point(O((238,-138.5))[0])); gd=np.array([.86,-.51]); gd/=np.linalg.norm(gd); goal=np.array(O((283,-155))[0]); s=s1+3
while s<gateS-15: add(along(SB,s,-1.35)[0],3); s+=3
p0,d0=along(SB,gateS-13,-1.35); pg=goal-gd*28
for p in arc(p0,d0,pg,gd,16): add(p,4)
for k in range(1,29,3): add(pg+gd*k,5)
add(goal,5)
RL=LineString([q[:2] for q in route]); iTurn=[next(k for k,q in enumerate(route) if q[2]==c) for c in(1,2,3,4,5)]; print('route',len(route),RL.length,iTurn)
# ---- 地面
GS=5.; G0=(-620-OX,-450-OZ); nx,nz=int(1280/GS)+1,int(800/GS)+1
HG=np.array([[np.nan if (v:=DEM(G0[0]+i*GS+OX,G0[1]+j*GS+OZ)) is None else v-BASE for j in range(nz)] for i in range(nx)])
gx=G0[0]+np.arange(nx)*GS; gz=G0[1]+np.arange(nz)*GS; XX,ZZ=np.meshgrid(gx,gz,indexing='ij'); PT=points(XX.ravel(),ZZ.ravel())
dist=lambda g: distance(PT,g).reshape(XX.shape)
bad=np.isnan(HG)|(dist(LineString(O((-60,-122),(-136,-86),(-183,-69),(-262,-49),(-330,-38))))<9)|(dist(LineString(O((-262,-20),(-227,-28),(-183,-40),(-107,-77),(-40,-110))))<9)|(dist(LineString(O((-450,-26),(-330,-30),(-183,-22))))<6)|(dist(plaza)<2)|(dist(LineString(O((-137,-44),(-183,-10))))<7)
HG=np.where(bad,np.nan,HG)
while np.isnan(HG).any():
    pad=np.pad(HG,1,constant_values=np.nan); nb=np.stack([pad[1+a:1+a+nx,1+b:1+b+nz] for a in(-1,0,1) for b in(-1,0,1)]); import warnings; warnings.simplefilter('ignore'); HG=np.where(np.isnan(HG),np.nanmean(nb,axis=0),HG)
raw=cv2.GaussianBlur(HG.astype(np.float32),(0,0),.7); sm=cv2.GaussianBlur(HG.astype(np.float32),(0,0),2.2); dT=dist(TM.l); w=np.clip((dT-22)/25,0,1)
HG=(raw*(1-w)+sm*w).astype(float)
def profile(rib): return np.array([rib.y(x,z) for x,z in zip(XX.ravel(),ZZ.ravel())]).reshape(XX.shape)
def carve(y,d,flat_,fade):
    global HG
    w=np.clip(1-(d-flat_)/fade,0,1); w=w*w*(3-2*w); HG=HG*(1-w)+y*w
carve(profile(WEST),dist(WEST.l),7,10); carve(profile(ENT),dist(ENT.l),7,8)
class L2: pass
wb=Rib([(-300,-21,44.6),(-262,-20,45.5),(-240,-19,45.8),(-190,-14,45.8),(-176,-12,45.7),(-150,-8,45.3),(-121,-3,44.6),(-60,8,44.4),(13,18,45.4)],3.6,sm=3); carve(profile(wb),dist(wb.l),7,7)
carve(0.,dist(plaza),2,14); carve(46.9-BASE,dist(yard),2,12)
iE=int(np.argmin(np.abs(LOOP.P[:,0]+OX-(-10))+50*(np.arange(len(LOOP.P))<len(LOOP.P)//2))); lp=LineString(LOOP.P[:iE]); carve(profile(LOOP),dist(lp),6.5,9)
# 交差点と、市道の道なり（横に傾かないように）
sy=smooth([0]*(int(SB.length/3)+1),0); ps=np.array([SB.interpolate(k*3).coords[0] for k in range(len(sy))])
def terr(x,z):
    a=np.clip((np.asarray(x)-G0[0])/GS,0,nx-1.001); b=np.clip((np.asarray(z)-G0[1])/GS,0,nz-1.001); i=a.astype(int);j=b.astype(int);u=a-i;v=b-j
    h00,h10,h01,h11=HG[i,j],HG[i+1,j],HG[i,j+1],HG[i+1,j+1]
    return np.where(u+v<=1,h00+(h10-h00)*u+(h01-h00)*v,h11+(h01-h11)*(1-u)+(h10-h11)*(1-v))
def on(x,z,dy=0): return float(terr(x,z))+dy
for LN,cut0 in((LineString(O((-329,10),(-184,22),(-121,28),(-43,31),(16,34),(130,46),(211,51),(330,55),(560,75),(640,80))),4),(SB,3)):
    k=np.arange(0,LN.length,3); q=np.array([LN.interpolate(v).coords[0] for v in k]); yy=smooth(terr(q[:,0],q[:,1]),60); 
    pr=np.array([np.interp(LN.project(p),k,yy) for p in PT]).reshape(XX.shape); dd=dist(LN); lim=np.where(dist(yard)<3,0,1); w=np.clip(1-(dd-(7 if cut0==4 else 5.5))/7,0,1)*lim*np.where(cut0==4,np.clip(dist(lp)/8-.6,0,1),1); w=w*w*(3-2*w); HG=HG*(1-w)+pr*w
yT=profile(TM); HG=np.where(dT<13.9,np.minimum(HG,yT-.45),HG)
for d in decks:
    dd=dist(d.l); HG=np.where((dd<8),np.minimum(HG,profile(d)-(.12 if d is not V5 else .1)),HG)
def drape(mat,geom,dy):
    for p in PL(geom):
        pp=prepared.prep(p); x0,z0,x1,z1=p.bounds
        for i in range(max(0,int((x0-G0[0])//GS)),min(nx-1,int((x1-G0[0])//GS)+1)):
            for j in range(max(0,int((z0-G0[1])//GS)),min(nz-1,int((z1-G0[1])//GS)+1)):
                X,Z=G0[0]+i*GS,G0[1]+j*GS; key=((math.floor((X+2)/CH)+.5)*CH,(math.floor((Z+2)/CH)+.5)*CH)
                for tr in(Polygon([(X,Z),(X+GS,Z),(X,Z+GS)]),Polygon([(X+GS,Z),(X+GS,Z+GS),(X,Z+GS)])):
                    if not pp.intersects(tr): continue
                    q=tr if pp.contains(tr) else p.intersection(tr)
                    for c in PL(q):
                        v,t=tri(c)
                        if len(t): A.add(mat,np.c_[v[:,0],terr(v[:,0],v[:,1])+dy,v[:,1]],v,t,key)
# ---- 道の面
gr=unary_union([LOOP.poly.intersection(lp.buffer(3.6)),WEST.poly,ENT.poly,plaza]); thinU=unary_union([g.buffer(3.4) for g in thin]).difference(TM.poly.buffer(1.5))
U=[l.buffer(HALF[c],cap_style=1 if c<3 else 2) for c in range(5) for l in R[c]]+[gr,thinU]
rt=RL.buffer(2.3); junction=Polygon(O((206,54.6),(226,54.6),(226,32),(206,31.5)))
bigU=unary_union([l.buffer(HALF[c],cap_style=2) for c in(2,3,4) for l in R[c] if l.distance(RL)<4]+[rt,junction,Polygon(O((225,-152),(250,-122),(262,-104),(270,-140),(244,-160)))]).buffer(8).buffer(-8)
roadU=unary_union(U+[bigU]).buffer(3).buffer(-3).simplify(.08).intersection(FAR)
median=LineString(O((20,27),(101,35),(205,43.3))).buffer(2.2).difference(RL.buffer(3.4))      # 上り下りの間の植え込み
emb=TM.poly.buffer(1.5); br=[Point(p).buffer(24) for p in O((258,52),(405,-235),(285,-28))]
roadU=roadU.difference(emb.difference(unary_union(br)))
cutV=V5.poly.buffer(.4).union(cutW.intersection(V5.l.buffer(6))); 
roadU=roadU.difference(V5.poly.difference(lp.buffer(3.6)))
walkU=unary_union([l.buffer(HALF[c]+(3.0 if c==4 else 2.2),cap_style=2) for c in(3,4) for l in R[c]]+[EB.buffer(5.9).intersection(box(-30-OX,-500,205-OX,900)),LineString(O((13,18),(101,25),(205,34))).buffer(5.7)]).difference(roadU.buffer(.02)).difference(median.buffer(6)).buffer(-.35).buffer(.35).intersection(FAR).difference(deckU.buffer(1)).difference(gr.buffer(2))
wat=[];bld=[]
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
roadU=roadU.difference(median); roadDeck=roadU.union(walkU).union(median); water=unary_union(wat).buffer(-.6).buffer(.6).intersection(FAR).simplify(.3); waterV=water.difference(roadDeck).difference(yard.buffer(1))
edge=[b for b in bld if b[2]];rest=[b for b in bld if not b[2]]; eu=unary_union([b[0].buffer(.06) for b in edge]).buffer(-.06)
for g in getattr(eu,'geoms',[eu]):
    k_=[b[1] for b in edge if b[0].intersects(g)]; rest.append((g,k_[0] if k_ else 3101,False))
VIEW=unary_union([RL.buffer(230),LineString(O((-560,-24),(-200,0),(600,75))).buffer(130)])
keep=unary_union([roadU.buffer(.5),walkU.buffer(.3),deckU.buffer(4),yard.buffer(2)]); kp=prepared.prep(keep); B=[]
for g,k_,_ in rest:
    g=make_valid(g).simplify(.3)
    if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
    if g is None or g.area<14 or not FAR.contains(g.centroid): continue
    if not VIEW.contains(g.centroid) and g.area<200: continue
    if kp.intersects(g):
        a=g.area; g=g.difference(keep)
        if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
        if g is None or g.area<a*.6 or g.area<14: continue
        g=g.simplify(.2)
        if g.geom_type!='Polygon': continue
    B.append((g,k_))
depot=Polygon(O((294,-113.5),(302.5,-117),(313.5,-199),(304,-196))); B.append((depot,9999)); print('buildings',len(B))
def px2T(px,py): return T(*ll(CL.X0+px/256,CL.Y0+py/256))
cs,hr=cv2.findContours(CL.cls,cv2.RETR_CCOMP,cv2.CHAIN_APPROX_SIMPLE); ps=[];hs_=[]
for c,h_ in zip(cs,hr[0]):
    if len(c)<4 or cv2.contourArea(c)<25: continue
    (ps if h_[3]<0 else hs_).append(make_valid(Polygon([px2T(a[0][0]+.5,a[0][1]+.5) for a in c])).buffer(.8).simplify(1.6))
ic=Polygon(O((-370,-24),(-240,8),(-100,24),(0,14),(-20,-90),(-90,-140),(-200,-108),(-330,-62)))
green=unary_union(ps).difference(unary_union(hs_)).union(ic).union(TM.poly.buffer(9)).union(unary_union([g.buffer(14) for g in thin])).buffer(0)
base=FAR.difference(roadDeck).difference(waterV).difference(yard); grass=base.intersection(green).union(median); lot=base.difference(green)
drape('grass',grass,0); drape('lot',lot,0); drape('road',roadU,0); drape('yard',yard.difference(roadU),0); drape('walk',walkU,.14); drape('water',waterV,-.5)
for p in PL(waterV):      # 川岸
    for r in [p.exterior,*p.interiors]:
        for a,b in zip(r.coords,list(r.coords)[1:]):
            L=math.dist(a,b); n=max(1,int(L//5)+1)
            for k in range(n):
                a_=[a[m]+(b[m]-a[m])*k/n for m in(0,1)];b_=[a[m]+(b[m]-a[m])*(k+1)/n for m in(0,1)]; q=[(a_[0],on(*a_,-.7),a_[1]),(b_[0],on(*b_,-.7),b_[1]),(b_[0],on(*b_,.06),b_[1]),(a_[0],on(*a_,.06),a_[1])]
                for v in(q,[q[1],q[0],q[3],q[2]]): quad('concrete',*v,(0,0),(L/n,0),(L/n,.7),(0,.7))
for p in PL(walkU):       # 縁石
    for r in [p.exterior,*p.interiors]:
        for a,b in zip(r.coords,list(r.coords)[1:]):
            L=math.dist(a,b); n=max(1,int(L//5)+1)
            for k in range(n):
                a_=[a[m]+(b[m]-a[m])*k/n for m in(0,1)];b_=[a[m]+(b[m]-a[m])*(k+1)/n for m in(0,1)]; q=[(a_[0],on(*a_,-.05),a_[1]),(b_[0],on(*b_,-.05),b_[1]),(b_[0],on(*b_,.14),b_[1]),(a_[0],on(*a_,.14),a_[1])]
                for v in(q,[q[1],q[0],q[3],q[2]]): quad('curb',*v,(0,0),(1,0),(1,.2),(0,.2))
# ---- 高架・東名の床と壁
def wall_(p,q,y0,y1,ya,yb,mat,s0,s1): quad(mat,(p[0],y0,p[1]),(q[0],y1,q[1]),(q[0],yb,q[1]),(p[0],ya,p[1]),(s0,0),(s1,0),(s1,abs(yb-y1)),(s0,abs(ya-y0)))
def strips(R_,a,b,mat='ramp',up=0.):
    for k in range(a,b):
        pts=[(R_.P[k]-R_.r[k]*R_.hw,k),(R_.P[k]+R_.r[k]*R_.hw,k),(R_.P[k+1]+R_.r[k+1]*R_.hw,k+1),(R_.P[k+1]-R_.r[k+1]*R_.hw,k+1)]
        A.add(mat,[(p[0],R_.Y[i]+up,p[1]) for p,i in pts],[(0,R_.S[k]),(2*R_.hw,R_.S[k]),(2*R_.hw,R_.S[k+1]),(0,R_.S[k+1])],[0,3,2,0,2,1])
def side(R_,sg,a,b,skip=lambda m:False,sound=False,ground=False,hw=None):
    hw=hw or R_.hw
    for k in range(a,b):
        E=lambda i,e:R_.P[i]+R_.r[i]*sg*(hw+e); m=(E(k,0)+E(k+1,0))/2
        if skip(m): continue
        i,j=(k,k+1) if sg>0 else (k+1,k); Y=(lambda i:on(*E(i,0))) if ground else (lambda i:R_.Y[i]); S=R_.S; top=lambda i:Y(i)+.9
        foot=lambda i:(Y(i)-1.5 if not ground and Y(i)-on(*E(i,.3))>3.0 else on(*E(i,.3))-.8)
        wall_(E(j,0),E(i,0),Y(j)-.1,Y(i)-.1,top(j),top(i),'concrete',S[j],S[i]); wall_(E(i,.3),E(j,.3),foot(i),foot(j),top(i),top(j),'concrete',S[i],S[j])
        quad('concrete',(E(j,0)[0],top(j),E(j,0)[1]),(E(i,0)[0],top(i),E(i,0)[1]),(E(i,.3)[0],top(i),E(i,.3)[1]),(E(j,.3)[0],top(j),E(j,.3)[1]),(0,0),(1,0),(1,.3),(0,.3))
        if sound:
            for p,q,(u,v) in((E(j,.12),E(i,.12),(j,i)),(E(i,.2),E(j,.2),(i,j))): wall_(p,q,top(u),top(v),top(u)+2.6,top(v)+2.6,'soundwall',S[u],S[v])
def sides_box(c,t,l,w,y0,y1):
    if y1-y0<.3: return
    r=np.array([t[1],-t[0]]); q=[c-t*l/2-r*w/2,c-t*l/2+r*w/2,c+t*l/2+r*w/2,c+t*l/2-r*w/2]
    for i in range(4): a,b=q[i],q[(i+1)%4]; quad('concrete',(a[0],y0,a[1]),(b[0],y0,b[1]),(b[0],y1,b[1]),(a[0],y1,a[1]),(0,0),(math.dist(a,b),0),(math.dist(a,b),y1-y0),(0,y1-y0))
def under(R_,a,b,every,dk=1.5,piers=True):
    last=-99
    for k in range(a,b):
        if R_.Y[k]-on(*R_.P[k])<2.6: continue
        w=R_.hw+.3; q=[R_.P[k]-R_.r[k]*w,R_.P[k]+R_.r[k]*w,R_.P[k+1]+R_.r[k+1]*w,R_.P[k+1]-R_.r[k+1]*w]; ys=[R_.Y[k]-dk]*2+[R_.Y[k+1]-dk]*2
        A.add('concrete',[(u[0],v,u[1]) for u,v in zip(q,ys)],[(u[0],u[1]) for u in q],[0,2,3,0,1,2])
        if piers and k-last>=every and not roadU.buffer(2.0).intersects(Point(R_.P[k])): last=k; c=R_.P[k]; sides_box(c,R_.t[k],1.8,2.4,on(*c)-1,R_.Y[k]-2.6); sides_box(c,R_.t[k],2.0,R_.hw*1.8,R_.Y[k]-2.6,R_.Y[k]-dk)
inG=lambda m:plaza.buffer(1.).contains(Point(m)) or gr.buffer(.6).contains(Point(m)) and Point(m).distance(plaza)<25
mi=[k for k in range(len(TM.P)) if FAR.contains(Point(TM.P[k]))]; m0,m1=mi[0],mi[-1]
strips(TM,m0,m1); under(TM,m0,m1,5,1.6,False)
for sg in(-1,1): side(TM,sg,m0,m1,lambda m:thinU.buffer(1.2).contains(Point(m)),True)
for k in range(m0,m1):
    E=lambda i,e:TM.P[i]+TM.r[i]*e
    for a,b,s in((k,k+1,1),(k+1,k,-1)): wall_(E(a,.3*s),E(b,.3*s),TM.Y[a]-.02,TM.Y[b]-.02,TM.Y[a]+.9,TM.Y[b]+.9,'concrete',TM.S[a],TM.S[b])
    quad('concrete',*[(E(i,e)[0],TM.Y[i]+.9,E(i,e)[1]) for i,e in((k,-.3),(k,.3),(k+1,.3),(k+1,-.3))],(0,0),(1,0),(1,1),(0,1))
for d in(V1,V3):
    strips(d,0,len(d.P)-1,up=.03); under(d,0,len(d.P)-1,8)
    oth=[q.poly.buffer(-.2) for q in(V1,V3,V5) if q is not d]; far0=box(-1000,-500,-300-OX,500)
    for sg in(-1,1): side(d,sg,0,len(d.P)-1,lambda m:plaza.buffer(1).contains(Point(m)) or any(o.contains(Point(m)) for o in oth) or WEST.poly.buffer(.3).contains(Point(m)) or m[0]+OX<-372 or (d is V3 and m[0]+OX<-246))
strips(V5,0,len(V5.P)-1,up=.03); under(V5,0,len(V5.P)-1,99,1.3,False)
for sg in(-1,1): side(V5,sg,2,len(V5.P)-3,lambda m:V3.poly.buffer(.3).contains(Point(m)))
# ランプの壁：道筋の左右（合流・分岐の所は空ける）
lk=lambda X,half:int(np.argmin(np.abs(LOOP.P[:,0]+OX-X)+900*((np.arange(len(LOOP.P))>int(np.argmin(LOOP.P[:,0])))!=half)))
kw=lambda m:WEST.poly.buffer(1.0).contains(Point(m)) or plaza.buffer(1.).contains(Point(m))
side(LOOP,-1,lk(-100,False),lk(-62,True),kw,ground=True); side(LOOP,1,lk(-128,False),lk(-20,True),kw,ground=True)
oL=lp.buffer(4.6)
side(WEST,-1,2,len(WEST.P)-3,lambda m:oL.contains(Point(m)) or plaza.buffer(1.).contains(Point(m)),ground=True); side(WEST,1,2,len(WEST.P)-3,lambda m:oL.contains(Point(m)) or V1.poly.buffer(1).contains(Point(m)),ground=True)
rn=prepared.prep(roadU.difference(ENT.poly.buffer(.5)).buffer(-.3))
for sg in(-1,1): side(ENT,sg,6,len(ENT.P)-4,lambda m:rn.contains(Point(m)) or plaza.buffer(1).contains(Point(m)),ground=True)
# ---- 白線
def rline(R_,lat,w,mat,a,b,dsh=None,ground=False,up=.05,ok=None):
    for k in range(a,b):
        if ok and not ok(R_.P[k]+R_.r[k]*lat): continue
        if dsh and R_.S[k]%(dsh[0]+dsh[1])>dsh[0]: continue
        q=[]
        for i,sg in((k,-1),(k,1),(k+1,1),(k+1,-1)): e=R_.P[i]+R_.r[i]*(lat+sg*w/2); q.append((e[0],(on(*e) if ground else R_.Y[i])+(.018 if ground else up),e[1]))
        A.add(mat,q,[(0,0)]*4,[0,3,2,0,2,1])
for sg in(-1,1):
    rline(TM,sg*1.4,.2,'white',m0,m1,up=.016); rline(TM,sg*11.8,.2,'white',m0,m1,up=.016)
    for o in(4.9,8.4): rline(TM,sg*o,.15,'white',m0,m1,(8,10),up=.016)
    for d in(V1,V3,V5): rline(d,sg*3.05,.15,'white',0,len(d.P)-1,ok=lambda p:not plaza.contains(Point(p)))
pw=[];py=[]
def edgeL(rib,a,b,skip):
    c=[tuple(p) for p in rib.P[a:b]]; l=LineString(c)
    for o in(3.0,-3.0): 
        for q in LS(off(l,o).difference(skip)): pw.append(q.buffer(.075,cap_style=2))
edgeL(LOOP,lk(-60,False),lk(-14,True),unary_union([WEST.poly.buffer(.2),plaza])); edgeL(WEST,1,len(WEST.P),unary_union([LOOP.poly.buffer(.2),plaza,V1.poly])); edgeL(ENT,2,len(ENT.P),plaza)
for a,b in(((60,-206),(-52,-170)),((60,-188),(-60,-150)),((60,-160),(-40,-118)),((60,-143),(-20,-112))):      # 広場の案内の破線
    for q in dash(LineString(O(a,b)),3,5): pw.append(q.buffer(.09,cap_style=2))
major=[(c,l) for c in(2,3,4) for l in R[c] if l.intersects(VIEW)]
ends={e for _,l in major for e in(l.coords[0],l.coords[-1])}; idx=STRtree([l for _,l in major]); nodes=collections.defaultdict(list)
for e in ends:
    for i in idx.query(Point(e).buffer(.6)):
        if major[i][1].distance(Point(e))<.6: nodes[e].append(int(i))
minorU=unary_union([l.buffer(HALF[c]+.8) for c in(0,1) for l in R[c]]+[gr.buffer(.3),Point(O((238,-138))[0]).buffer(16)]); cutx=[[] for _ in major]
J0=Point(O((221,43))[0]); JX=Polygon(O((209,60),(232,60),(232,24),(209,24)))
for e,ids in nodes.items():
    for i in ids:
        li=major[i][1]; ei=min(math.dist(p,e) for p in(li.coords[0],li.coords[-1]))<.6
        for j in ids:
            if i==j: continue
            cj,lj=major[j]; ej=min(math.dist(p,e) for p in(lj.coords[0],lj.coords[-1]))<.6
            if ei and ej and (adiff(ang(li,e),ang(lj,e))>math.radians(145) or len(ids)==2): continue
            cutx[i].append(lj.buffer(HALF[cj]+(5.2 if cj>=2 else 1),cap_style=2).intersection(Point(e).buffer(40)))
for i,(c,l) in enumerate(major):
    J=unary_union(cutx[i]+[JX]); h_=HALF[c]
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
# 交差点（東山通の上り下りの間に市道が抜ける）
e=np.array(O((221,43))[0]); arms=[(np.array([-.995,-.1]),11.6,4.5,0),(np.array([.997,.08]),7.6,4.5,2),(np.array([-.35,-.94]),3.4,14.,1),(np.array([-.3,.95]),2.3,12.,1)]
S_=dict(x=e[0],z=e[1],y=on(*e),arms=[])
for d,h_,oh,ax in arms:
    d=d/np.linalg.norm(d); r=np.array([d[1],-d[0]]); c=e+(d*(oh+2.9)); x=-h_+.7
    while x<h_-.5: q=c+r*x; pw.append(LineString([q-d*1.5,q+d*1.5]).buffer(.23,cap_style=2)); x+=.95
    st=e+d*(oh+6.4); pw.append(LineString([st+r*(.35 if h_<10 else 3.4),st+r*(h_-.5)]).buffer(.2,cap_style=2)); S_['arms'].append(dict(dx=float(d[0]),dz=float(d[1]),h=h_,oh=oh,axis=ax))
sigs=[S_]
yl=[]; cars=[]; f=np.array([.42,.91]);f/=np.linalg.norm(f); g_=np.array([f[1],-f[0]])
for k in range(9):      # 奥（南）側の駐車枠
    p=np.array([236,-164.5])+np.array([.9,-.44])*k*4.3; yl.append(LineString([p,p+np.array([.44,.9])*10]).buffer(.07,cap_style=2))
    if k<8 and k!=3 and rnd.random()<.75: q=p+np.array([.9,-.44])*2.15+np.array([.44,.9])*5.4; cars.append([q[0]-OX,q[1]-OZ,26 if rnd.random()<.5 else 206,'Car_BoxTruck',rnd.choice([0,0,0,3,4,5])])
pw+=[affinity.translate(unary_union(yl),-OX,-OZ).intersection(yard)]
okp=roadU.union(yard).difference(median); drape('white',unary_union(pw).intersection(okp),.014); drape('yellow',unary_union(py).intersection(okp),.014)
# ---- 建物
def roofcol(g):
    c=g.representative_point(); lon=(c.x+OX)/(zoom.M*zoom.K)+zoom.LON0; lat=(c.y+OZ)/110940+zoom.LAT0; n=2**16
    px=int(((lon+180)/360*n-CL.X0)*256); py_=int(((1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n-CL.Y0)*256); b,gg,r=CL.P[max(0,py_-1):py_+2,max(0,px-1):px+2].reshape(-1,3).mean(0)*.95
    return min(PAL,key=lambda k:sum((u-v)**2 for u,v in zip((r,gg,b),PAL[k])))
street=unary_union([EB,LineString(O((13,18),(221,36),(640,80))),LineString(O((-560,-24),(-329,10),(-43,31)))]); stat=collections.Counter()
QM={'bpal','batlas','bwin',*('bw%d'%k for k in range(8))}      # 四角だけの材質は、三角形の番号を書かない
import sys; sys.path.insert(0,'..'); import bld
for g,k_ in bld.Dress(B,A,'res/nagoya.json',roadU,on):
    c=g.centroid; key=(c.x,c.y); ar=g.area; rc=rect_of(g); rf=roofcol(g); hs=rnd.random(); u0=rnd.randrange(4); ring=list(g.exterior.coords); ring=ring if LinearRing(ring).is_ccw else ring[::-1]
    y0=min(on(*p) for p in ring); n0={k2:len(v[0]) for k2,v in A.items()}; dk=street.distance(c)<48
    if k_ in(3111,3112):
        v,t=tri(g); h=5; A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.3),v[:,1]],v,t,key); A.add('eave',np.c_[v[:,0],np.full(len(v),h),v[:,1]],v,t[:,::-1],key)
        for a,b in zip(ring,ring[1:]): wall('roof_'+rf,a,b,h+.3,'x',key,h)
    elif k_==9999 or (ar>1300 and not dk):
        h=9.5; m='ware%d'%rnd.randrange(4)
        for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'ware',key,-.0,u0); wall('concrete',a,b,.0,'x',key,-3)
        v,t=tri(g); A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h),v[:,1]],v,t,key); stat['ware']+=1
    elif (k_==3102 and ar>70) or (dk and ar>120) or ar>420:
        fl=2+int(hs*3)+(ar>250)+(2 if dk else 0)+(2 if ar>700 and k_==3102 else 0); h=3.3*fl; m='rc%d'%int(hs*2.99)
        for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'rc',key,-3.,rnd.randrange(8)); wall('concrete',a,b,h+.7,'x',key,h)
        v,t=tri(g); A.add('concrete',np.c_[v[:,0],np.full(len(v),h+.7),v[:,1]],v,t,key); stat['rc']+=1
    else:
        h=5.8 if hs<.8 else 8.4; m='house%d'%rnd.randrange(3)
        if rc and rc[1]>.8:
            r=rc[0]
            for i in range(4): wall(m,r[i],r[(i+1)%4],h,'house',key,0,u0)
            hr_={'white':'gray','green':'dark'}.get(rf,rf); gable(r,h,math.dist(r[1],r[2])*.5*.42,.35,'tile_'+hr_,m,key); sk=r
        else:
            for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'house',key,0,u0)
            v,t=tri(g); A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.05),v[:,1]],v,t,key); sk=ring[:-1]
        for i in range(len(sk)): a,b=sk[i],sk[(i+1)%len(sk)]; wall('concrete',a,b,0,'x',key,-3.)
        stat['house']+=1
    for k2,v in A.items():
        if k2[0]==math.floor(key[0]/CH) and k2[1]==math.floor(key[1]/CH):
            for q in v[0][n0.get(k2,0):]: q[:,1]+=y0
print(stat)
# ---- 小物
lamps=[];lampY=[];poles=[];trees=[];hl=[]
def lamp(p,yaw,y): lamps.append([p[0],p[1],yaw]); lampY.append(y)
for l,off_,flip in((LineString(O((-329,10),(-184,22),(-121,28),(-43,31),(16,34),(130,46),(211,51))),-4.6,0),(LineString(O((13,18),(101,25),(221,36))),4.6,1)):
    s=10
    while s<l.length-14: p,d=along(l,s,off_); lamp(p,math.degrees(math.atan2(d[0],d[1]))+(0 if off_>0 else 180),on(*p)+.1); s+=30
for c,l in major:
    if c<4: continue
    s=14;n=0
    while s<l.length-5:
        p,d=along(l,s,(1 if n%2 else -1)*(HALF[c]+.6))
        if walkU.contains(Point(p)) and l.interpolate(s).distance(J0)>16: lamp(p,math.degrees(math.atan2(d[0],d[1]))+(0 if n%2 else 180),on(*p)+.14)
        s+=28;n+=1
for s in np.arange(LOOP.S[lk(-60,False)],LOOP.S[lk(-62,True)],28):
    p,d=along(LOOP.l,s,-3.9); lamp(p,math.degrees(math.atan2(d[0],d[1]))+180,on(*p))
for s in np.arange(18,gateS-10,32):
    p,d=along(SB,s,-4.0)
    if not roadU.contains(Point(p)): lamp(p,math.degrees(math.atan2(d[0],d[1]))+180,on(*p))
for p,yaw in((O((262,-103))[0],20),(O((292,-190))[0],210),(O((246,-168))[0],210)): lamp(p,yaw,on(*p))
s=TM.S[m0]+20
while s<TM.S[m1]-10: p,d=along(TM.l,s,0); hl.append([p[0],p[1],TM.y(*p)+.9,math.degrees(math.atan2(d[0],d[1]))]); s+=44
allB=prepared.prep(unary_union([b[0] for b in B]).buffer(.4)); pr=prepared.prep(unary_union([roadU,walkU,waterV,deckU.buffer(6),yard]).buffer(.25)); used=[list(p[:2]) for p in lamps]
for c in(1,2):
    for l in R[c]:
        if l.length<45 or not l.intersects(VIEW) or l.distance(RL)>200: continue
        for sd in(1,-1):
            run=[];new=[];s=8
            while s<l.length-4:
                p,d=along(l,s,sd*(HALF[c]+.6));P=Point(p)
                if FAR.contains(P) and not allB.contains(P) and not pr.contains(P) and all(math.dist(p,u)>12 for u in used): run.append([p[0],p[1],math.degrees(math.atan2(d[0],d[1])),on(*p)])
                else:
                    if len(run)>1: new.append(run)
                    run=[]
                s+=30
            if len(run)>1: new.append(run)
            if new: poles+=new; used+=[r[:2] for q in new for r in q]; break
gt=green.intersection(FAR).difference(deckU.buffer(6)).difference(roadDeck.buffer(2)).difference(unary_union([b[0] for b in B]).buffer(1.5)).difference(yard.buffer(2)).difference(waterV); gp=prepared.prep(gt); tg=set();tr_=0
while len(trees)<330 and tr_<40000:
    tr_+=1; p=(rnd.uniform(-420-OX,520-OX),rnd.uniform(-330-OZ,200-OZ)); q=(int(p[0]//6),int(p[1]//6))
    if q in tg or not gp.contains(Point(p)) or RL.distance(Point(p))>190 or any(math.dist(p,u[:2])<4 for u in lamps): continue
    tg.add(q); trees.append((p[0],p[1],on(*p)))
for s in np.arange(6,LineString(median.exterior.coords if median.geom_type=='Polygon' else [(0,0),(1,1)]).length*.46,9):
    p,_=along(LineString(O((24,27.5),(101,35),(200,43))),min(s,170),0)
    if median.buffer(-.8).contains(Point(p)) and RL.distance(Point(p))>4.2: trees.append((p[0],p[1],on(*p)))
# ---- 道筋の高さと速さ
RT=[[p[0],on(p[0],p[1]),p[1],p[2]] for p in route]; Vm=[10.5,13.5,5.,8.6,4.2,3.2]; n=len(RT); sp=[]
xy_=np.array([[q[0],q[2]] for q in RT])
for k in range(n):
    a,b,c=xy_[max(0,k-3)],xy_[k],xy_[min(n-1,k+3)]; u,v,w=math.dist(a,b),math.dist(b,c),math.dist(a,c); ar=abs((b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0]))/2; Rr=u*v*w/(4*ar) if ar>1e-3 else 1e4; sp.append(min(Vm[int(RT[k][3])],max(3.4,math.sqrt(1.7*Rr))))
sp[-1]=sp[-2]=1.2
for k in range(n-2,-1,-1): sp[k]=min(sp[k],math.sqrt(sp[k+1]**2+2*1.0*math.dist(RT[k][:3],RT[k+1][:3])))
D3=[math.dist(a[:3],b[:3]) for a,b in zip(RT,RT[1:])]; print('len',sum(D3),'time',sum(d/s for d,s in zip(D3,sp)),'maxslope',max(abs(b[1]-a[1])/max(.5,math.dist((a[0],a[2]),(b[0],b[2]))) for a,b in zip(RT,RT[1:])),'y',min(q[1] for q in RT),max(q[1] for q in RT))
nr=lambda X,Z:min(range(n),key=lambda j:math.dist((RT[j][0]+OX,RT[j][2]+OZ),(X,Z)))
cues=[dict(i=nr(-185,-86),text='右　ループで東山通 長久手方面へ',icon='KeepRight'),dict(i=nr(-20,31),text='東山通に合流　右の車線を直進',icon='Straight'),dict(i=iTurn[1],text='右折　高架の手前を市道へ',icon='Right'),dict(i=nr(-4,-60),text='道なり　川ぞいを左へ',icon='Left'),dict(i=iTurn[3],text='右　名古屋物流センター',icon='Right'),dict(i=n-2,text='名古屋物流センター',icon='Goal')]
r2=lambda v:round(float(v),2); signs=[]
def sgn(l,s,lat,w,h,lines_,size,kind='',bottom=4.9): p,d=along(l,s,lat); signs.append(dict(x=r2(p[0]),z=r2(p[1]),y=r2(on(*p)),yaw=r2(math.degrees(math.atan2(d[0],d[1]))),w=w,h=h,size=size,lines=lines_,kind=kind,bottom=bottom))
sgn(LOOP.l,LOOP.S[lk(-92,False)],-4.5,5.6,2.5,['↑ 長久手　東山通','← 本山・栄'],.95,'green'); sgn(EB,EB.project(Point(O((120,45))[0])),-4.9,5.2,2.3,['↑ 長久手','川ぞいの市道 →'],.85)
q=np.array(O((299,-158))[0])+np.array([-.99,-.13])*.4; signs.append(dict(x=r2(O((297.95,-150))[0][0]),z=r2(O((297.95,-150))[0][1]),y=r2(46.9-BASE),yaw=83.1,w=20,h=2.2,size=1.9,lines=['名古屋物流センター'],kind='wall',bottom=6.4))
tolls=[]; yw=lambda k:math.degrees(math.atan2(LOOP.t[k,0],LOOP.t[k,1])); p=LOOP.P[k0]; tolls.append(dict(x=r2(p[0]+LOOP.r[k0][0]*3),z=r2(p[1]+LOOP.r[k0][1]*3),yaw=round(yw(k0),1),name='名古屋 料金所')); q=O((100,-166))[0]; tolls.append(dict(x=r2(q[0]),z=r2(q[1]),yaw=round(yw(k0)+180,1),name='名古屋 料金所'))
# 停めてある車
free=prepared.prep(lot.difference(unary_union([b[0] for b in B]).buffer(1.8)).difference(roadDeck.buffer(2.4)).difference(yard.buffer(3)).difference(deckU.buffer(5))); mids=[(b[0].centroid,rect_of(b[0])) for b in B if b[0].area>90]; mt=STRtree([m_[0] for m_ in mids]); tries=0
while len(cars)<95 and tries<20000:
    tries+=1; p=(rnd.uniform(-330-OX,420-OX),rnd.uniform(-220-OZ,150-OZ)); P=Point(p)
    if not free.contains(P) or RL.distance(P)>110: continue
    m_=mids[int(mt.nearest(P))]
    if m_[0].distance(P)>50 or m_[1] is None: continue
    c=m_[1][0]; a=math.degrees(math.atan2(c[1][0]-c[0][0],c[1][1]-c[0][1]))
    for k in range(rnd.choice([1,2,3,3,4])):
        q=(p[0]+math.sin(math.radians(a))*2.8*k,p[1]+math.cos(math.radians(a))*2.8*k)
        if not free.contains(Point(q)) or any(math.dist(q,u[:2])<2.7 for u in cars) or abs(on(q[0]+1.5,q[1])-on(q[0]-1.5,q[1]))+abs(on(q[0],q[1]+1.5)-on(q[0],q[1]-1.5))>.35: break
        cars.append([q[0],q[1],a+90,rnd.choice(['Car_Sedan','Car_Kei','Car_Minivan','Car_Compact','Car_KeiVan','Car_KeiTruck','Car_VanCargo']),rnd.randrange(6)])
# ---- 車の流れ
streams=[]
def st3(P,speed,count,stops=[]): streams.append(dict(pts=[r2(v) for p in P for v in(p[0],p[1])],ys=[r2(p[2]) for p in P],stops=stops,speed=speed,count=count))
for lat,v in((-3.15,26.),(-6.65,23.),(-10.1,21.)):
    ks=np.arange(TM.S[m0]+5,TM.S[m1]-5,6)
    for rev in(0,1):
        P=[(*along(TM.l,s,-lat if rev else lat)[0],0) for s in ks]; P=[(p[0],p[1],TM.y(p[0],p[1])) for p in P]; st3(P[::-1] if rev else P,v,4)
def dpts(cl,step=4): l=LineString(O(*cl)); return l
EBf=LineString(O((-329,10),(-184,22),(-121,28),(-43,31),(16,34),(130,46),(211,50.4),(231,52),(284,57.6),(400,67),(560,80.5),(636,86)))
def flow(l,lat,v,count,ds):
    P=np.array([along(l,s,lat)[0] for s in np.arange(2,l.length-2,4)]); P=smooth(P,8); L_=LineString(P); u=L_.project(J0); st3([(p[0],p[1],on(*p)) for p in P],v,count,[dict(d=r2(u-ds),sig=0,axis=0 if l is EBf else 2)])
flow(EBf,-1.6,12.6,5,12.2)
WBf=LineString(O((636,80),(560,74.5),(400,61.5),(284,52),(231,43),(221,36),(101,25),(13,18),(-7,16),(-121,-3),(-190,-14),(-252,-20),(-371,-20),(-560,-24)))
for lat in(-1.6,1.6): flow(WBf,lat,12.8 if lat>0 else 11.8,6,12.2)
for s in streams[-3:]:      # 西行きは橋（V5）の高さに
    for k in range(len(s['ys'])):
        P=Point(s['pts'][2*k],s['pts'][2*k+1])
        if V5.poly.contains(P): s['ys'][k]=r2(V5.y(P.x,P.y)+.03)
P=[(p[0],p[1],y) for p,y in zip(V1.P,V1.Y+.03) if p[0]+OX>-372]; st3(P,12.,2); P=[(p[0],p[1],y) for p,y in zip(V3.P,V3.Y+.03) if p[0]+OX>-250]; st3(P,11.,1)
near_roads=[dict(w=HALF[c]*2,pts=[round(v,1) for p in l.simplify(.6).coords for v in p]) for c in range(1,5) for l in R[c] if l.intersects(VIEW)]
near_roads+=[dict(w=26,pts=[round(float(v),1) for p in TM.P[m0:m1:3] for v in p])]+[dict(w=6.8,pts=[round(float(v),1) for p in np.vstack([d.P[::3],d.P[-1:]]) for v in p]) for d in(LOOP,WEST,ENT,V1,V3,V5)]
meta=dict(name='名古屋',source='国土地理院「地理院タイル」（ベクトルタイル・道路中心線・基盤地図情報数値標高モデル・空中写真）を加工して作成',terrain=True,
 route=[r2(v) for p in RT for v in p[:3]],routeSpeed=[r2(v) for v in sp],cues=cues,signs=signs,tolls=tolls,cars=[dict(x=r2(c[0]),z=r2(c[1]),y=r2(on(c[0],c[1])),yaw=round(c[2]%360,1),model=c[3],color=c[4]) for c in cars],bounds=[r2(v) for v in FAR.bounds],
 stops=[dict(i=iStop,sig=0,axis=0)],signals=[dict(x=r2(s['x']),z=r2(s['z']),y=r2(s['y']),split=True,arms=[{k:(r2(v) if k!='axis' else v) for k,v in a.items()} for a in s['arms']]) for s in sigs],streams=streams,roads=near_roads,
 lamps=[r2(v) for l in lamps for v in l],lampY=[r2(v) for v in lampY],highLamps=[r2(v) for l in hl for v in l],poles=[dict(pts=[r2(v) for p in r for v in p[:3]],ys=[r2(p[3]) for p in r]) for r in poles],trees=[r2(v) for t in trees for v in t[:2]],treeY=[r2(t[2]) for t in trees],goal=[r2(goal[0]),r2(goal[1]),r2(math.degrees(math.atan2(gd[0],gd[1]))),r2(46.9-BASE)])
json.dump(meta,open('res/nagoya.json','w'),ensure_ascii=False,separators=(',',':'))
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
struct.pack_into('<i',out,8,n); open('res/nagoya_mesh.bytes','wb').write(out); print('meshes',n,'verts',tv,'tris',tt,'MB',len(out)/1e6,'lamps',len(lamps),len(hl),'poles',sum(map(len,poles)),'trees',len(trees))
import pickle; pickle.dump(dict(A={k:(np.vstack(v[0]),np.concatenate(v[2])) for k,v in A.items()},RT=RT,roadU=roadU,walkU=walkU,lot=lot,grass=grass,soil=Polygon(),waterV=waterV,B=B,rampHigh=unary_union([V1.poly,V3.poly,V5.poly,TM.poly]),rampLow=Polygon(),yard=yard,white=pw,yellow=py,lamps=lamps,poles=poles,trees=trees,streams=[dict(pts=list(zip(s['pts'][::2],s['pts'][1::2]))) for s in streams]),open('dbg.pkl','wb'))
