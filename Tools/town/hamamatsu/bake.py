# 国土地理院のデータから、IC を降りた先の下道を実寸（1:1）で作る。出力：hamamatsu.bytes（形）と hamamatsu.json（道筋・信号・小物）
import json,math,struct,collections,random,sys
import numpy as np, mapbox_earcut as ec
from shapely.geometry import box,Point,LineString,Polygon,LinearRing
from shapely.ops import unary_union,linemerge
from shapely import affinity,prepared,STRtree
from shapely.validation import make_valid
from load import *
import zoom,cls as CL
OX,OZ=235.,-757.                      # 料金所を原点に
def T(lon,lat): a=zoom.xy(lon,lat); return a[0]-OX,a[1]-OZ
def O(*pts): return [(x-OX,z-OZ) for x,z in pts]
FAR=box(-900,-1050,1050,560); NEAR=box(-330,-800,480,190)
rnd=random.Random(57)
# ---------------------------------------------------------------- 道
W={'3m未満':0,'3m-5.5m未満':1,'5.5m-13m未満':2,'13m-19.5m未満':3,'19.5m以上':4}
HALF=[1.4,2.3,3.4,4.6,7.6]; WALK=[0,0,0,2.4,3.0]
lines=[[] for _ in range(5)]; tomei=[]; thin=[]
for p,l in roads():
    if p['type']!='通常部': continue
    g=LineString([T(*q) for q in l])
    if not g.intersects(FAR): continue
    if p['rdCtg']=='高速自動車国道等':
        if p['rnkWidth']=='19.5m以上' and g.centroid.y>220: tomei.append(g)
        elif p['rnkWidth']=='3m-5.5m未満': thin.append(g)
        continue
    if p['state']=='トンネル' : continue
    lines[W.get(p['rnkWidth'],1)].append(g)
def merge(ls):
    m=linemerge(unary_union([LineString([(round(x,1),round(y,1)) for x,y in l.coords]) for l in ls if l.length>.3]))
    return list(m.geoms) if hasattr(m,'geoms') else [m]
R=[merge(x) if x else [] for x in lines]
# 出口ランプ（料金所→県道をまたぐ橋→ループ→県道65号へ合流）。高さは標高データの差から
ramp=[(225,-670,0),(228,-705,0),(232,-757,0),(234,-797,0),(237,-840,0),(242,-862,0),(250,-882,.5),(266,-906,2.3),(285,-927,4.2),(305,-946,5.9),(333,-968,6.8),(358,-986,7.0),(385,-1003,6.9),(402,-1009,6.3),(417,-1009,5.6),(430,-1003,4.7),(439,-993,3.8),(443.5,-981,2.9),(443,-969,1.9),(437.5,-958,.9),(428,-950,.15),(416,-946.5,0),(404,-945.5,0),(393,-948.5,0),(386,-956,0),(382,-969,0),(379,-984,0),(375,-998,0),(371.5,-1010,0),(369.7,-1026,0),(368.6,-1045,0)]
rp=[(x-OX,z-OZ,y) for x,z,y in ramp]
def spline(P,step=2.):
    out=[]
    for i in range(len(P)-1):
        p0,p1,p2,p3=[np.array(P[max(0,min(len(P)-1,k))],float) for k in(i-1,i,i+1,i+2)]
        n=max(1,math.ceil(np.linalg.norm(p2-p1)/step))
        for k in range(n):
            t=k/n; out.append(.5*((2*p1)+(-p0+p2)*t+(2*p0-5*p1+4*p2-p3)*t*t+(-p0+3*p1-3*p2+p3)*t**3))
    out.append(np.array(P[-1],float)); return np.array(out)
rs=spline(rp); rs[:,2]=np.where(rs[:,2]<.03,0,rs[:,2])
rd=np.r_[0,np.cumsum(np.hypot(*np.diff(rs[:,:2],axis=0).T))]
iTwo=int(np.argmin(np.hypot(rs[:,0]-(428-OX),rs[:,1]-(-950-OZ))))      # ここまで対面2車線
iToll=int(np.argmin(np.hypot(rs[:,0]-(232-OX),rs[:,1]-(-757-OZ))))
def rhalf(i):
    d=rd[i]-rd[iToll]
    if i<=iTwo:
        w=6.3+ (15-6.3)*max(0,1-max(0,abs(d+8)-22)/55.); 
        k=max(0,1-(rd[iTwo]-rd[i])/14.); return w*(1-k)+4.6*k
    return 4.6-1.0*min(1,(rd[i]-rd[iTwo])/14.)
rh=np.array([rhalf(i) for i in range(len(rs))])
tan=np.gradient(rs[:,:2],axis=0); tan/=np.linalg.norm(tan,axis=1)[:,None]; rgt=np.c_[tan[:,1],-tan[:,0]]
def strip(i0,i1,extra=0.):
    qs=[]
    for i in range(i0,i1):
        a,b=i,i+1
        q=[rs[a,:2]-rgt[a]*(rh[a]+extra),rs[a,:2]+rgt[a]*(rh[a]+extra),rs[b,:2]+rgt[b]*(rh[b]+extra),rs[b,:2]-rgt[b]*(rh[b]+extra)]
        qs.append(Polygon(q).buffer(.02))
    return unary_union(qs)
hi=np.where(rs[:,2]>0)[0]; h0,h1=hi[0]-1,hi[-1]+1
rampLow=unary_union([strip(0,h0),strip(h1,len(rs)-1)])
rampHigh=strip(h0,h1)
bridge=[int(np.argmin(np.hypot(rs[:,0]-(a-OX),rs[:,1]-(b-OZ)))) for a,b in((318,-956),(392,-1006))]
rampBank=unary_union([strip(h0,bridge[0]),strip(bridge[1],h1)])
thinU=unary_union([g.buffer(2.6) for g in thin if g.centroid.y<130]).difference(rampBank.buffer(.4))
thinU=thinU.difference(box(-40,-60,40,60).difference(Point(0,0).buffer(.1)))
print('ramp',rd[-1],'hi',rd[h0],rd[h1])
# 納品するヤード（流通元町のトラック置き場）と入口
yard=Polygon(O((170,-1176),(268,-1167),(279,-1338),(187,-1346)))
gate=Polygon(O((160,-1243),(184,-1241),(186,-1275),(162,-1277)))
U=[]
for c in range(5):
    for l in R[c]: U.append(l.buffer(HALF[c],cap_style=1 if c<3 else 2,join_style=1))
U+= [rampLow,thinU,gate]
bigU=unary_union([l.buffer(HALF[c],cap_style=2) for c in(3,4) for l in R[c]]+[gate]); bigU=bigU.buffer(9).buffer(-9)      # 大型車が曲がる角は大きく丸める
roadU=unary_union(U+[bigU]).buffer(4,join_style=1).buffer(-4,join_style=1).simplify(.08)
roadU=roadU.difference(rampBank.buffer(-.05)).intersection(FAR)
walkU=unary_union([l.buffer(HALF[c]+WALK[c],cap_style=2,join_style=1) for c in(3,4) for l in R[c]]).difference(roadU).difference(rampBank.buffer(.3)).buffer(-.35).buffer(.35).intersection(FAR)
# ---------------------------------------------------------------- 水路・建物
wat=[];bld=[]
for x,y,d in layers():
    def polys(f):
        g=f['geometry']; cs=[g['coordinates']] if g['type']=='Polygon' else g['coordinates'] if g['type']=='MultiPolygon' else []
        for c in cs: yield Polygon([T(*ll(x+a/4096,y+b/4096)) for a,b in c[0]],[[T(*ll(x+a/4096,y+b/4096)) for a,b in h] for h in c[1:]])
    t=box(*(lambda a,b:(a[0],b[1],b[0],a[1]))(T(*ll(x,y)),T(*ll(x+1,y+1))))
    if not t.intersects(FAR): continue
    for f in d.get('waterarea',{}).get('features',[]):
        for p in polys(f): wat.append(make_valid(p).buffer(.05))
    for f in d.get('building',{}).get('features',[]):
        for p in polys(f):
            p=make_valid(p).intersection(t)
            for q in getattr(p,'geoms',[p]):
                if q.geom_type=='Polygon' and q.area>3: bld.append((q,f['properties']['ftCode'],q.distance(t.exterior)<.3))
water=unary_union(wat).buffer(-1.1).buffer(1.1).intersection(FAR).simplify(.15)
roadDeck=roadU.union(walkU)
waterV=water.difference(roadDeck).buffer(-.05)
# タイルの境目で切れた建物をつなぐ
edge=[b for b in bld if b[2]];rest=[b for b in bld if not b[2]]
eu=unary_union([b[0].buffer(.06) for b in edge]).buffer(-.06)
for g in getattr(eu,'geoms',[eu]):
    k=[b[1] for b in edge if b[0].intersects(g)]; rest.append((g,k[0] if k else 3101,False))
keepout=unary_union([roadU.buffer(.6),walkU.buffer(.3),rampBank.buffer(5.5),rampHigh.buffer(1.5),strip(iToll-25,iToll+25).buffer(5)])
kp=prepared.prep(keepout)
stop=Polygon(O((184,-1236),(262,-1232),(266,-1296),(186,-1300)))     # 納品場所のまわりは空ける
B=[];drop=0
for g,k,_ in rest:
    g=make_valid(g).simplify(.25)
    if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
    if g is None or not FAR.contains(g.centroid) or g.area<6: continue
    if g.intersects(stop): drop+=1; continue
    if kp.intersects(g):
        a=g.area; g=g.difference(keepout)
        if g.geom_type!='Polygon': g=max((q for q in getattr(g,'geoms',[]) if q.geom_type=='Polygon'),key=lambda q:q.area,default=None)
        if g is None or g.area<a*.6 or g.area<8: drop+=1; continue
        g=g.simplify(.2)
        if g.geom_type!='Polygon': continue
    far=not NEAR.buffer(120).contains(g.centroid)
    if far and g.area<45: continue
    B.append((orient(g) if False else g,k))
print('buildings',len(B),'dropped',drop)
bidx=STRtree([b[0] for b in B])
# ---------------------------------------------------------------- 形の入れ物
CH=180.
class Acc(dict):
    def add(s,mat,verts,uvs,tris,key=None):
        v=np.asarray(verts,float); c=v[:,[0,2]].mean(0) if key is None else key
        k=(math.floor(c[0]/CH),math.floor(c[1]/CH),mat); e=s.setdefault(k,[[],[],[],0])
        e[0].append(v); e[1].append(np.asarray(uvs,float)); e[2].append(np.asarray(tris,int).ravel()+e[3]); e[3]+=len(v)
A=Acc()
def quad(mat,a,b,c,d,ua,ub,uc,ud,key=None):  # 外から見て a左下 b右下 c右上 d左上
    A.add(mat,[a,b,c,d],[ua,ub,uc,ud],[0,3,2,0,2,1],key)
def tri(poly):
    rings=[np.array(poly.exterior.coords)[:-1]]+[np.array(r.coords)[:-1] for r in poly.interiors]
    v=np.vstack(rings).astype(np.float64); e=np.cumsum([len(r) for r in rings]).astype(np.uint32)
    t=ec.triangulate_float64(v,e).reshape(-1,3)
    a,b,c=v[t[:,0]],v[t[:,1]],v[t[:,2]]; s=(b[:,0]-a[:,0])*(c[:,1]-a[:,1])-(b[:,1]-a[:,1])*(c[:,0]-a[:,0])
    t=np.where(s[:,None]>0,t[:,[0,2,1]],t)      # 上向き（Unity は時計回りが表）
    return v,t
def PL(g):
    if g.is_empty: return []
    return [q for q in getattr(g,'geoms',[g]) if q.geom_type=='Polygon' and q.area>.02]
def flat(mat,geom,y,chunk=True):
    x0,z0,x1,z1=geom.bounds
    for i in range(math.floor(x0/CH),math.floor(x1/CH)+1):
        for j in range(math.floor(z0/CH),math.floor(z1/CH)+1):
            q=geom.intersection(box(i*CH,j*CH,(i+1)*CH,(j+1)*CH)) if chunk else geom
            for p in PL(q):
                v,t=tri(p); 
                if len(t): A.add(mat,np.c_[v[:,0],np.full(len(v),y),v[:,1]],v,t,((i+.5)*CH,(j+.5)*CH))
def sides(mat,geom,y0,y1,inward=False):
    for p in PL(geom):
        for r in [p.exterior,*p.interiors]:
            cs=list(r.coords); ccw=r.is_ccw
            if (r is not p.exterior and True): ccw=not ccw
            solidLeft=ccw
            s=0
            for a,b in zip(cs,cs[1:]):
                L=math.dist(a,b)
                if L<.02: continue
                if not solidLeft: a,b=b,a
                if inward: a,b=b,a
                n=max(1,int(L//60)+1)
                for k in range(n):
                    p0=[a[m]+(b[m]-a[m])*k/n for m in(0,1)];p1=[a[m]+(b[m]-a[m])*(k+1)/n for m in(0,1)]
                    u0,u1=s+L*k/n,s+L*(k+1)/n
                    quad(mat,(p0[0],y0,p0[1]),(p1[0],y0,p1[1]),(p1[0],y1,p1[1]),(p0[0],y1,p0[1]),(u0,0),(u1,0),(u1,y1-y0),(u0,y1-y0))
                s+=L
# ---------------------------------------------------------------- 地面
import cv2
veg=[]
res=2**16*256; 
def px2T(px,py): return T(*ll(CL.X0+px/256,CL.Y0+py/256))
for v in(1,2):
    m=(CL.cls==v).astype(np.uint8)
    cs,_=cv2.findContours(m,cv2.RETR_EXTERNAL,cv2.CHAIN_APPROX_SIMPLE); ps=[]
    for c in cs:
        if len(c)<4 or cv2.contourArea(c)<14: continue
        p=make_valid(Polygon([px2T(a[0][0]+.5,a[0][1]+.5) for a in c]))
        ps.append(p.buffer(1.2).simplify(1.2))
    veg.append(unary_union(ps))
icgreen=unary_union([rampHigh.buffer(16),*[g.buffer(22) for g in thin],*[g.buffer(26) for g in tomei]]).difference(unary_union([b[0].buffer(4) for b in B if b[0].area>60]))
base=FAR.difference(roadDeck).difference(waterV).difference(rampBank).difference(rampLow)
base=base.difference(yard)
grass=base.intersection(veg[0].union(icgreen)); base=base.difference(grass)
soil=base.intersection(veg[1]); lot=base.difference(soil)
flat('grass',grass,0); flat('soil',soil,0); flat('lot',lot,0); flat('yard',yard.difference(roadDeck),0); flat('road',roadU.difference(waterV),0)
flat('walk',walkU,.14); sides('curb',walkU,-.02,.14)
flat('water',waterV,-2.0); sides('concrete',waterV,-2.2,0,inward=True)
# 川の縁の低い壁
bank=waterV.buffer(.45,join_style=2).difference(waterV.buffer(.15,join_style=2)).difference(roadDeck.buffer(.1)).intersection(NEAR.buffer(150))
flat('concrete',bank,.7); sides('concrete',bank,0,.7)
# ---------------------------------------------------------------- 白線
paintW=[];paintY=[]
def ang(l,at):
    c=list(l.coords); 
    if math.dist(c[0],at)>math.dist(c[-1],at): c=c[::-1]
    L=LineString(c); q=L.interpolate(min(18,L.length)); return math.atan2(q.y-c[0][1],q.x-c[0][0])
major=[(c,l) for c in(2,3,4) for l in R[c] if l.intersects(NEAR.buffer(250))]
# T字：途中に突き当たる道も交差点になるよう、端の点で他の道を切る
nodes=collections.defaultdict(list)
ends=set()
for i,(c,l) in enumerate(major):
    for e in(l.coords[0],l.coords[-1]): ends.add(e)
for e in ends:
    for i,(c,l) in enumerate(major):
        if l.distance(Point(e))<.6: nodes[e].append(i)
minorU=unary_union([l.buffer(HALF[c]+.8) for c in(0,1) for l in R[c]]+[gate.buffer(.5)]); 
offmap=unary_union([thinU.buffer(.3),rampLow.buffer(.2)])
def adiff(a,b): return abs((a-b+math.pi)%(2*math.pi)-math.pi)
cut=[[] for _ in major]
for e,ids in nodes.items():
    for i in ids:
        ends_i=[p for p in(major[i][1].coords[0],major[i][1].coords[-1]) if math.dist(p,e)<.6]
        for j in ids:
            if i==j: continue
            ci,li=major[i];cj,lj=major[j]
            ej=[p for p in(lj.coords[0],lj.coords[-1]) if math.dist(p,e)<.6]
            if ends_i and ej:
                if adiff(ang(li,e),ang(lj,e))>math.radians(145): continue      # まっすぐ続く道
                if len(ids)==2: continue                                       # 曲がり角
            cut[i].append(lj.buffer(HALF[cj]+(5.2 if cj>=2 else 1),cap_style=2).intersection(Point(e).buffer(40)))
def dash(l,on,off):
    s=0;o=[]
    while s<l.length: o.append((s,min(l.length,s+on))); s+=on+off
    from shapely.ops import substring
    return [substring(l,a,b) for a,b in o if b-a>.8]
def LS(g): return [q for q in getattr(g,'geoms',[g]) if q.geom_type=='LineString' and q.length>1]
def off(l,d): return l if d==0 else l.parallel_offset(abs(d),'left' if d>0 else 'right',join_style=1)
for i,(c,l) in enumerate(major):
    J=unary_union(cut[i]) if cut[i] else Point(1e6,1e6)
    h=HALF[c]
    def put(g,w,dst,dash_=None,cutm=False):
        g=g.difference(J).difference(rampBank)
        if cutm: g=g.difference(minorU).difference(offmap)
        for q in LS(g):
            for s in (dash(q,*dash_) if dash_ else [q]): dst.append(s.buffer(w/2,cap_style=2))
    if c==4:
        for d in(.28,-.28): put(off(l,d),.15,paintY)
        for d in(3.95,-3.95): put(off(l,d),.15,paintW,(5,5))
    elif c==3: put(l,.15,paintW)
    else: put(l,.15,paintW,(5,5))
    for d in(h-.45,.45-h): put(off(l,d),.15,paintW,None,True)
# ---------------------------------------------------------------- 信号のある交差点
sigs=[]
want=O((355.8,-1145),(388,-836),(341,-1343),(163,-1161),(53,-1173),(530,-1150))
bigL=[(c,l) for c,l in major]
for wi,w in enumerate(want):
    ids=[i for i,(c,l) in enumerate(major) if l.distance(Point(w))<14]
    e=min(ends,key=lambda q:math.dist(q,w)) if min(math.dist(q,w) for q in ends)<14 else w
    arms=[]
    for i in ids:
        c,l=major[i]
        cs=[l.coords[0],l.coords[-1]]
        if min(math.dist(p,e) for p in cs)<14: 
            a=ang(l,min(cs,key=lambda p:math.dist(p,e))); 
            if l.length>16: arms.append((a,HALF[c]))
        else:
            s=l.project(Point(e))
            for sg in(1,-1):
                q=l.interpolate(max(0,min(l.length,s+sg*18))); arms.append((math.atan2(q.y-e[1],q.x-e[0]),HALF[c]))
    # 近い向きをまとめ、2 軸に分ける
    A2=[]
    for a,h in sorted(arms,key=lambda t:-t[1]):
        if all(adiff(a,b)>math.radians(35) for b,_ in A2): A2.append((a,h))
    main=max(A2,key=lambda t:(t[1],abs(math.sin(t[0]))))[0]
    out=[]
    for a,h in A2:
        ax=0 if abs(math.sin(a-main))<.7 else 1
        out.append([a,h,ax])
    for o in out: o.append(max([p[1] for p in out if p[2]!=o[2]] or [o[1]]))   # 交わる道の半幅
    S=dict(x=e[0],z=e[1],arms=[]); 
    for a,h,ax,oh in out:
        d=np.array([math.cos(a),math.sin(a)]); r=np.array([d[1],-d[0]])   # d：出ていく向き、r：その右
        zc=np.array(e)+d*(oh+2.9); 
        x=-h+.7
        while x<h-.5:
            q0=zc+r*x; paintW.append(LineString([q0-d*1.5,q0+d*1.5]).buffer(.23,cap_style=2)); x+=.95
        # 入ってくる車は d の逆向き。左側＝出ていく向きの右側
        st=np.array(e)+d*(oh+6.4); paintW.append(LineString([st+r*.35,st+r*(h-.5)]).buffer(.2,cap_style=2))
        S['arms'].append(dict(dx=float(d[0]),dz=float(d[1]),h=h,oh=oh,axis=ax))
    sigs.append(S); print('signal',[round(v) for v in e],[(round(math.degrees(a)),h,ax) for a,h,ax,_ in out])
# 県道65号の右折（対向が多い）は時差式の信号にする：北行きの青を先に終わらせる
sigs[0]['split']=True; min(sigs[0]['arms'],key=lambda a:a['dz'])['axis']=2
okp=roadU.union(yard)
for lst,m in((paintW,'white'),(paintY,'yellow')): flat(m,unary_union(lst).intersection(okp),.012)
# ヤードの区画線
yl=[]
f=np.array([.0872,-.9962]);  # 南向き
cars=[]
for k in range(20):
    p=np.array([180+k*4.2,-1184+k*.36]); yl.append(LineString([p,p+f*11]).buffer(.07,cap_style=2))
    if k<19 and rnd.random()<.62: q=p+np.array([2.1,.18])+f*5.6; cars.append([q[0]-OX,q[1]-OZ,175 if rnd.random()<.5 else 355,'Car_BoxTruck',rnd.choice([0,0,0,3,4,5])])
flat('white',affinity.translate(unary_union(yl),-OX,-OZ).intersection(yard),.012)
# ---------------------------------------------------------------- ランプ（高い所）
def edgept(i,s,e=0): q=rs[i,:2]+rgt[i]*s*(rh[i]+e); return (q[0],rs[i,2],q[1])
for i in range(h0,h1):
    a,b,c,d=edgept(i,-1),edgept(i,1),edgept(i+1,1),edgept(i+1,-1)
    A.add('ramp',[a,b,c,d],[(0,rd[i]),(2*rh[i],rd[i]),(2*rh[i+1],rd[i+1]),(0,rd[i+1])],[0,3,2,0,2,1])
    onb=bridge[0]<=i<bridge[1]
    for s in(-1,1):
        p,q=edgept(i,s,.35),edgept(i+1,s,.35)
        if not onb:
            def foot(k): 
                h=rs[k,2]; r=rs[k,:2]+rgt[k]*s*(rh[k]+.35+h*.85); return (r[0],-.05,r[1])
            f0,f1=foot(i),foot(i+1)
            P=[f0,f1,q,p] if s>0 else [f1,f0,p,q]
            A.add('bank',P,[(v[0],v[2]) for v in P],[0,3,2,0,2,1])
        else:
            lo=lambda v:(v[0],v[1]-1.3,v[2]); P=[lo(p),lo(q),q,p] if s>0 else [lo(q),lo(p),p,q]
            A.add('concrete',P,[(rd[i],0),(rd[i+1],0),(rd[i+1],1.3),(rd[i],1.3)],[0,3,2,0,2,1])
    if onb:
        lo=lambda v:(v[0],v[1]-1.3,v[2]); a,b,c,d=[lo(edgept(k,s,.35)) for k,s in((i,-1),(i,1),(i+1,1),(i+1,-1))]
        A.add('concrete',[a,b,c,d],[(v[0],v[2]) for v in(a,b,c,d)],[0,1,2,0,2,3])
for i,sgn in((bridge[0],1),(bridge[1],-1)):      # 橋台
    a,b=edgept(i,-1,.35),edgept(i,1,.35); lo=lambda v:(v[0],-.3,v[2])
    P=[lo(a),lo(b),b,a]; t=[0,3,2,0,2,1] if sgn<0 else [0,2,3,0,1,2]
    A.add('concrete',P,[(0,0),(2*rh[i],0),(2*rh[i],7),(0,7)],t)
    A.add('concrete',P,[(0,0),(2*rh[i],0),(2*rh[i],7),(0,7)],t[::-1])
# ランプの線
def rline(i0,i1,latf,w,mat,dsh=None):
    for i in range(i0,i1):
        if dsh and (rd[i]%(dsh[0]+dsh[1]))>dsh[0]: continue
        P=[]
        for k,s in((i,-1),(i,1),(i+1,1),(i+1,-1)):
            q=rs[k,:2]+rgt[k]*(latf(k)+s*w/2); P.append((q[0],rs[k,2]+.014,q[1]))
        A.add(mat,P,[(0,0)]*4,[0,3,2,0,2,1])
iw=int(np.searchsorted(rd,rd[iToll]+50))
rline(iw,iTwo-3,lambda k:.2,.15,'yellow'); rline(iw,iTwo-3,lambda k:-.2,.15,'yellow')
rline(iw,len(rs)-18,lambda k:-rh[k]+.5,.15,'white'); rline(iw,iTwo-3,lambda k:rh[k]-.5,.15,'white'); rline(iTwo+6,len(rs)-18,lambda k:rh[k]-.5,.15,'white')
# ランプの壁（ガードレール）
def rail(i0,i1,s):
    for i in range(i0,i1):
        A0=lambda k,e,y:(lambda q:(q[0],rs[k,2]+y,q[1]))(rs[k,:2]+rgt[k]*s*(rh[k]+e))
        a,b=(i,i+1) if s>0 else (i+1,i)
        quad('concrete',A0(b,.0,-.1),A0(a,.0,-.1),A0(a,.08,.85),A0(b,.08,.85),(rd[b],0),(rd[a],0),(rd[a],.9),(rd[b],.9))
        quad('concrete',A0(a,.34,-.1),A0(b,.34,-.1),A0(b,.26,.85),A0(a,.26,.85),(rd[a],0),(rd[b],0),(rd[b],.9),(rd[a],.9))
        quad('concrete',A0(b,.08,.85),A0(a,.08,.85),A0(a,.26,.85),A0(b,.26,.85),(0,0),(1,0),(1,.2),(0,.2))
rail(h0-12,len(rs)-20,-1); rail(h0-12,iTwo-3,1); rail(iTwo+9,len(rs)-20,1)
# 東名の本線（奥に見えるだけ）
for g in tomei:
    pass
tm=merge(tomei); tm=max(tm,key=lambda l:l.length); c=np.array([tm.interpolate(s).coords[0] for s in np.arange(0,tm.length,12)])
tt=np.gradient(c,axis=0);tt/=np.linalg.norm(tt,axis=1)[:,None];tr=np.c_[tt[:,1],-tt[:,0]]
for i in range(len(c)-1):
    H=6.4
    def pt(k,s,o,y): q=c[k]+tr[k]*s*o; return (q[0],y,q[1])
    P=[pt(i,-1,13,H),pt(i,1,13,H),pt(i+1,1,13,H),pt(i+1,-1,13,H)]; A.add('road',P,[(v[0],v[2]) for v in P],[0,3,2,0,2,1])
    if any(math.dist(c[i],k)<17 for k in O((437,-462))): continue
    for s in(-1,1):
        P=[pt(i,s,21,-.05),pt(i+1,s,21,-.05),pt(i+1,s,13,H),pt(i,s,13,H)]
        if s<0: P=[P[1],P[0],P[3],P[2]]
        A.add('bank',P,[(v[0],v[2]) for v in P],[0,3,2,0,2,1])
        P=[pt(i,s,13,H),pt(i+1,s,13,H),pt(i+1,s,13,H+1.1),pt(i,s,13,H+1.1)]
        for q in(P,[P[1],P[0],P[3],P[2]]): A.add('concrete',q,[(0,0),(12,0),(12,1.1),(0,1.1)],[0,3,2,0,2,1])
# ---------------------------------------------------------------- 建物
PAL={'white':(205,205,200),'gray':(130,132,134),'dark':(62,66,70),'blue':(52,104,150),'brown':(112,82,66),'red':(150,62,58),'green':(62,108,88)}
def roofcol(g):
    c=g.representative_point(); lon=(c.x+OX)/(zoom.M*zoom.K)+zoom.LON0; lat=(c.y+OZ)/110940+zoom.LAT0
    n=2**16; px=int(((lon+180)/360*n-CL.X0)*256); py=int(((1-math.asinh(math.tan(math.radians(lat)))/math.pi)/2*n-CL.Y0)*256)
    b,gg,r=CL.P[max(0,py-1):py+2,max(0,px-1):px+2].reshape(-1,3).mean(0)*1.12
    return min(PAL,key=lambda k:sum((u-v)**2 for u,v in zip((r,gg,b+12),PAL[k]))) 
def rect_of(g):
    m=g.minimum_rotated_rectangle
    if m.geom_type!='Polygon' or m.area<4: return None
    c=list(m.exterior.coords)[:4]; e=[math.dist(c[k],c[(k+1)%4]) for k in range(4)]
    if e[0]<e[1]: c=c[1:]+c[:1]; e=e[1:]+e[:1]
    c=np.array(c); 
    if not LinearRing(c).is_ccw: c=c[::-1]; c=np.roll(c,1,0) if math.dist(c[0],c[1])<math.dist(c[1],c[2]) else c
    if math.dist(c[0],c[1])<math.dist(c[1],c[2]): c=np.roll(c,-1,0)
    return c,g.area/m.area
def wall(mat,a,b,h,mode,key,y0=0,u0=0):
    L=math.dist(a,b)
    if mode=='house': n=max(1,round(L/2.7)); u=(u0/4,u0/4+n/4); v=(0,h/5.8)
    elif mode=='ware': n=max(1,round(L/6)); u=(u0/4,u0/4+n/4); v=(0,1)
    elif mode=='rc': n=max(1,round(L/3.6)); u=(u0/8,u0/8+n/8); v=(1-h/28,1)
    else: u=(0,L/6); v=(0,h/6)
    quad(mat,(a[0],y0,a[1]),(b[0],y0,b[1]),(b[0],h,b[1]),(a[0],h,a[1]),(u[0],v[0]),(u[1],v[0]),(u[1],v[1]),(u[0],v[1]),key)
def gable(r,h,rise,over,rm,wm,key):
    # r: 反時計回り 0-1 が長辺
    a,b,c,d=[np.array(p) for p in r]; m0=(a+d)/2; m1=(b+c)/2; ux=(b-a)/np.linalg.norm(b-a); uz=(d-a)/np.linalg.norm(d-a); w=np.linalg.norm(d-a)/2
    k=over/w*rise; e0=m0-ux*over; e1=m1+ux*over
    A0=a-uz*over-ux*over;B0=b-uz*over+ux*over;C0=c+uz*over+ux*over;D0=d+uz*over-ux*over
    T3=lambda p,y:(p[0],y,p[1]); L=np.linalg.norm(b-a)+2*over; sl=math.hypot(w+over,rise+k)
    for p,q,r0,r1 in((A0,B0,e1,e0),(C0,D0,e0,e1)):
        quad(rm,T3(p,h-k),T3(q,h-k),T3(r0,h+rise),T3(r1,h+rise),(0,0),(L,0),(L,sl),(0,sl),key)
        quad('eave',T3(q,h-k-.02),T3(p,h-k-.02),T3(r1,h+rise-.02),T3(r0,h+rise-.02),(0,0),(L,0),(L,sl),(0,sl),key)
    for p,q,t in((b,c,m1),(d,a,m0)):
        A.add(wm,[T3(p,h),T3(q,h),T3(t,h+rise)],[(0.02,.93),(.05,.93),(.035,.95)],[0,2,1],key)
stat=collections.Counter()
WH=Polygon(O((188,-1305),(280,-1300),(280,-1340),(190,-1344)))
QM={'bpal','batlas','bwin',*('bw%d'%k for k in range(8))}      # 四角だけの材質は、三角形の番号を書かない
import sys; sys.path.insert(0,'..'); import bld
for g,k in bld.Dress(B,A,'res/hamamatsu.json',roadU):
    c=g.centroid; key=(c.x,c.y); ar=g.area; rc=rect_of(g); rf=roofcol(g); hs=rnd.random(); u0=rnd.randrange(4)
    ring=list(g.exterior.coords); ring=ring if LinearRing(ring).is_ccw else ring[::-1]
    if k in(3111,3112):                                   # 壁の無い屋根だけの建物
        h=4.6 if ar<400 else 6.5
        flat_p=g; v,t=tri(g)
        A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.3),v[:,1]],v,t,key); A.add('eave',np.c_[v[:,0],np.full(len(v),h),v[:,1]],v,t[:,::-1],key)
        for a,b in zip(ring,ring[1:]): wall('roof_'+rf,a,b,h+.3,'x',key,h)
        for a in ring[:-1][::max(1,len(ring)//6)]:
            q=Point(a).buffer(.12,cap_style=3); q=affinity.translate(q,*(np.array([c.x,c.y])-a)/max(1,math.dist(a,key))*.4)
            for p0,p1 in zip(list(q.exterior.coords)[::-1],list(q.exterior.coords)[::-1][1:]): wall('steel',p1,p0,h,'x',key)
        stat['canopy']+=1; continue
    if k==3102 and ar>60:
        h=3.5*(2+int(hs*3)+(ar>250)); m='rc%d'%int(hs*2.99)
        for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'rc',key,0,rnd.randrange(8))
        for a,b in zip(ring,ring[1:]): wall('concrete',a,b,h+.7,'x',key,h)
        v,t=tri(g); A.add('concrete',np.c_[v[:,0],np.full(len(v),h+.7),v[:,1]],v,t,key); stat['rc']+=1; continue
    if ar<190:
        two=ar>42 and hs<.86; h=5.8 if two else 2.9; m='house%d'%rnd.randrange(3); 
        if ar<24: m='shed'; h=2.4
        if rc and rc[1]>.78 and ar>=24:
            r=rc[0]; hr={'white':'gray','gray':'gray','green':'dark'}.get(rf,rf)
            for i in range(4): wall(m,r[i],r[(i+1)%4],h,'house',key,0,u0)
            wd=math.dist(r[1],r[2]); gable(r,h,wd*.5*.45,.55,'tile_'+hr,m,key); stat['house']+=1
        else:
            for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'house' if m!='shed' else 'x',key,0,u0)
            v,t=tri(g); g2=g.buffer(.3,join_style=2); v,t=tri(g2) if g2.geom_type=='Polygon' else (v,t)
            A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h+.12),v[:,1]],v,t,key)
            rr=list(g2.exterior.coords); rr=rr if LinearRing(rr).is_ccw else rr[::-1]
            for a,b in zip(rr,rr[1:]): wall('roof_'+rf,a,b,h+.12,'x',key,h-.1)
            stat['flat']+=1
        continue
    h=7 if ar<500 else 8.5 if ar<1500 else 11
    big=WH.contains(c); m='ware%d'%(rnd.randrange(4))
    for a,b in zip(ring,ring[1:]): wall(m,a,b,h,'ware',key,0,u0)
    if rc and rc[1]>.93 and len(ring)<8:
        r=rc[0]; wd=math.dist(r[1],r[2]); gable(r,h,min(2.6,wd*.5*.14),.3,'roof_'+rf,m,key)
    else:
        v,t=tri(g); A.add('roof_'+rf,np.c_[v[:,0],np.full(len(v),h),v[:,1]],v,t,key)
    if big: print('warehouse',[ [round(v) for v in p] for p in ring],h)
    stat['ware']+=1
print(stat)
# ---------------------------------------------------------------- 小物・道筋
lamps=[];poles=[];trees=[]
for i,(c,l) in enumerate(major):
    if c<3 or not l.intersects(NEAR.buffer(60)): continue
    J=unary_union(cut[i]) if cut[i] else Point(1e6,1e6); s=12;n=0
    while s<l.length-5:
        q=l.interpolate(s);q2=l.interpolate(min(l.length,s+1));d=np.array([q2.x-q.x,q2.y-q.y]);d/=np.linalg.norm(d)+1e-9;sd=1 if n%2 else -1
        p=np.array([q.x,q.y])+np.array([d[1],-d[0]])*sd*(HALF[c]+.6)
        P=Point(p)
        if walkU.contains(P) and not J.buffer(1).contains(q) and rampHigh.distance(P)>2: lamps.append([p[0],p[1],math.degrees(math.atan2(d[0],d[1]))+(0 if sd>0 else 180)])
        s+=26;n+=1
lampY=[.14]*len(lamps)
for u in np.arange(rd[iToll]+45,rd[-1]-30,30):      # 出口ランプの左の壁ぎわ
    k=int(np.searchsorted(rd,u)); q=rs[k,:2]-rgt[k]*(rh[k]+.45); lamps.append([q[0],q[1],math.degrees(math.atan2(tan[k,0],tan[k,1]))+180]); lampY.append(rs[k,2])
allB=unary_union([b[0] for b in B if NEAR.buffer(100).contains(b[0].centroid)]); pb=prepared.prep(allB.buffer(.4)); pr=prepared.prep(roadU.union(walkU).union(waterV).buffer(.25))
used=[]
for c in(1,2):
    for l in R[c]:
        if l.length<45 or not l.intersects(NEAR): continue
        for sd in(1,-1):
            run=[];s=8
            while s<l.length-4:
                q=l.interpolate(s);q2=l.interpolate(min(l.length,s+1));d=np.array([q2.x-q.x,q2.y-q.y]);d/=np.linalg.norm(d)+1e-9
                p=np.array([q.x,q.y])+np.array([d[1],-d[0]])*sd*(HALF[c]+.7);P=Point(p)
                ok=NEAR.contains(P) and not pb.contains(P) and not pr.contains(P) and rampHigh.distance(P)>10 and rampLow.distance(P)>4 and not yard.contains(P) and all(math.dist(p,u)>16 for u in used)
                if ok: run.append([p[0],p[1],math.degrees(math.atan2(d[0],d[1]))])
                else:
                    if len(run)>1: poles.append(run)
                    run=[]
                s+=32
            if len(run)>1: poles.append(run)
            got=[r for r in poles[-3:]]; 
            if any(got) and run: used+= [r[:2] for r in run]; break
g=icgreen.intersection(NEAR).difference(roadDeck.buffer(3)).difference(rampHigh.buffer(9)).difference(rampLow.buffer(4)).difference(waterV.buffer(2)).difference(unary_union([q.buffer(16) for q in tomei]))
cz=0
while len(trees)<150 and cz<6000:
    cz+=1; p=(rnd.uniform(-330,480),rnd.uniform(-330,190))
    if g.contains(Point(p)) and all(math.dist(p,t)>6 for t in trees): trees.append(p)
# 道筋：ランプ左車線 → 65号南行き → 流通元町へ右折 → 左折 → ヤード
def lane_ramp(i):
    k=min(1,max(0,(rd[i]-rd[iTwo]+10)/24)); d=abs(rd[i]-rd[iToll]); t=max(0,1-max(0,d-25)/55)
    return (-3.1*(1-t)-7.0*t)*(1-k)+(-.2)*k
r2_=lambda v:round(float(v),2)
route=[]
for i in range(iToll,len(rs)-8): q=rs[i,:2]+rgt[i]*lane_ramp(i); route.append((q[0],rs[i,2],q[1],0))
def arc(p0,d0,p1,d1,n=12):
    p0,d0,p1,d1=map(lambda v:np.array(v,float),(p0,d0,p1,d1)); den=d0[0]*d1[1]-d0[1]*d1[0]
    u=((p1[0]-p0[0])*d1[1]-(p1[1]-p0[1])*d1[0])/den; m=p0+d0*u
    return [((1-t)**2*p0+2*t*(1-t)*m+t*t*p1) for t in np.linspace(0,1,n)]
def big(c,near,far):   # 道の中心線（near→far の向き）
    ls=[l for l in R[c] if l.distance(Point(near))<3 or l.distance(Point(far))<3]
    return ls
main65=linemerge(unary_union([l for l in R[4] if abs(l.coords[0][0]-l.coords[-1][0])<abs(l.coords[0][1]-l.coords[-1][1]) and l.distance(Point(*O((355.8,-1145))[0]))<900]))
main65=max(getattr(main65,'geoms',[main65]),key=lambda l:l.length)
ew=linemerge(unary_union([l for l in R[4] if abs(l.coords[0][0]-l.coords[-1][0])>abs(l.coords[0][1]-l.coords[-1][1]) and l.distance(Point(*O((250,-1150))[0]))<400]))
ew=max(getattr(ew,'geoms',[ew]),key=lambda l:l.length)
if main65.coords[0][1]<main65.coords[-1][1]: main65=LineString(main65.coords[::-1])      # 南行き
if ew.coords[0][0]<ew.coords[-1][0]: ew=LineString(ew.coords[::-1])                     # 西行き
def along(l,s,lat):    # lat 右が正（進む向き）
    q=l.interpolate(s);a=l.interpolate(max(0,s-2));b=l.interpolate(min(l.length,s+2));d=np.array([b.x-a.x,b.y-a.y]);d/=np.linalg.norm(d)
    return np.array([q.x,q.y])+np.array([d[1],-d[0]])*lat,d
X=O((355.8,-1145))[0]; sX=main65.project(Point(X)); eX=ew.project(Point(X)); Y=O((163,-1161))[0]; eY=ew.project(Point(Y))
last=np.array([route[-1][0],route[-1][2]]); s=main65.project(Point(last))+10
print('65 total',main65.length,'at',s,'X',sX,'ew',ew.length,eX,eY, 'lat',[round(float(np.dot(last-along(main65,s-10,0)[0],[along(main65,s-10,0)[1][1],-along(main65,s-10,0)[1][0]])),1)])
stops=[]
latO=-5.7;latI=-2.1
s0=s
while s<sX-22:
    k=min(1,max(0,(s-s0-8)/40)); lat=float(np.dot(last-along(main65,s0-10,0)[0],[along(main65,s0-10,0)[1][1],-along(main65,s0-10,0)[1][0]])); a0=lat*max(0,1-(s-s0)/14)+latO*min(1,(s-s0)/14)
    p,_=along(main65,s,a0*(1-k)+latI*k); route.append((p[0],0,p[1],0)); s+=3
stops.append(dict(i=len(route)-1,sig=0,axis=0))
p0,d0=along(main65,sX-9,latI);p1,d1=along(ew,eX+15,-3.4); route.append((*[along(main65,sX-15,latI)[0][0],0,along(main65,sX-15,latI)[0][1]],0))
for p in arc(p0,d0,p1,d1): route.append((p[0],0,p[1],1))
s=eX+18
while s<eY-22:
    k=min(1,max(0,(s-eX-18)/30)); e_=min(1,max(0,(s-eY+45)/20)); p,_=along(ew,s,(-3.4*(1-k)+latO*k)+1.4*e_); route.append((p[0],0,p[1],0)); s+=3
stops.append(dict(i=len(route)-1,sig=3,axis=0))
r163=[l for l in R[3] if l.distance(Point(*O((180,-1330))[0]))<12 and l.length>100][0]
if r163.coords[0][1]<r163.coords[-1][1]: r163=LineString(r163.coords[::-1])
p0,d0=along(ew,eY-15,latO+1.4); route.append((p0[0],0,p0[1],0)); q0=r163.project(Point(Y)); p1,d1=along(r163,q0+23,-1.0)
for p in arc(p0,d0,p1,d1)[1:]: route.append((p[0],0,p[1],1))
s=q0+26; gy=O((172,-1259))[0]; sg=r163.project(Point(gy))
while s<sg-14: p,_=along(r163,s,-1.0-1.3*min(1,max(0,(s-q0-26)/25))); route.append((p[0],0,p[1],0)); s+=3
goal=O((232,-1264))[0]; p0,d0=along(r163,sg-13,-2.3); gd=np.array([.9962,.0872]); p1=np.array(goal)-gd*42
for p in arc(p0,d0,p1,gd): route.append((p[0],0,p[1],1))
for k in range(1,18): p=p1+gd*k*3; route.append((p[0],0,p[1],2 if k<11 else 3))
RT=[route[0]]
for q in route[1:]:
    if math.dist(q[:3],RT[-1][:3])>.8: RT.append(q)
    else:
        for st in stops:
            if st['i']>=len(RT)+0 and False: pass
# 停止線の点を、間引いた後の番号に直す
for st in stops: q=route[st['i']]; st['i']=min(range(len(RT)),key=lambda j:math.dist(RT[j][:3],q[:3]))
mx=0
for a,b,c in zip(RT,RT[1:],RT[2:]):
    t=adiff(math.atan2(b[2]-a[2],b[0]-a[0]),math.atan2(c[2]-b[2],c[0]-b[0])); mx=max(mx,math.degrees(t))
print('route pts',len(RT),'len',sum(math.dist(a[:3],b[:3]) for a,b in zip(RT,RT[1:])),'max bend',mx)
# 車の流れ
def lane(l,lat,step=4,rev=False):
    def lt(s):
        if l is not ew: return lat
        h=min(float(np.interp(s+u,ewD,ewW)) for u in(-12,0,12)); return max(lat,-1.7) if h<4 else max(lat,-2.4) if h<7 else lat
    P=[along(l,s,lt(s) if not rev else -lt(s))[0] for s in np.arange(2,l.length-2,step)]
    P=[(np.mean([P[j][0] for j in range(max(0,i-2),min(len(P),i+3))]),np.mean([P[j][1] for j in range(max(0,i-2),min(len(P),i+3))])) for i in range(len(P))]
    return [[float(a),float(b)] for a,b in (P[::-1] if rev else P)]
from shapely.ops import substring as dash_sub
def extend(l,far):      # 道の先（幅の狭い区間）までつなぐ。車が見える所で行き止まりにならないように
    pts=list(l.coords); w=[7.6]*len(pts)
    for end in(1,0):
        got=0
        while got<far:
            e=pts[-1] if end else pts[0]; f=pts[-2] if end else pts[1]; a0=math.atan2(e[1]-f[1],e[0]-f[0]); best=None
            for c in range(1,5):
                for q in R[c]:
                    if q.distance(Point(e))>3: continue
                    sm=q.project(Point(e)); parts=[list(q.coords),list(q.coords)[::-1]]
                    if 5<sm<q.length-5: parts=[list(dash_sub(q,sm,q.length).coords),list(dash_sub(q,0,sm).coords)[::-1]]      # 途中を通る道
                    for cs in parts:
                        if math.dist(cs[0],e)<3.0 and q.length>1.5 and LineString(pts).distance(q.interpolate(.5,normalized=True))>1:
                            d=adiff(math.atan2(cs[1][1]-cs[0][1],cs[1][0]-cs[0][0]),a0)
                            if d<math.radians(50) and (best is None or d<best[0]): best=(d,cs,c,LineString(cs).length)
            if best is None: break
            add=best[1][1:]; got+=best[3]
            if end: pts+=add; w+=[HALF[best[2]]]*len(add)
            else: pts=add[::-1]+pts; w=[HALF[best[2]]]*len(add)+w
    return LineString(pts),w
ew,ewW=extend(ew,330); eX=ew.project(Point(X)); eY=ew.project(Point(Y)); print('ew extended',ew.length,eX,eY)
ewD=np.r_[0,np.cumsum([math.dist(a,b) for a,b in zip(ew.coords,ew.coords[1:])])]
streams=[]
sgn65=[(0,sX),(1,main65.project(Point(O((388,-836))[0]))),(2,main65.project(Point(O((341,-1343))[0])))]
sgnew=[(0,eX),(3,eY),(4,ew.project(Point(O((53,-1173))[0]))),(5,ew.project(Point(O((530,-1150))[0])))]
for l,sg,lats in((main65,sgn65,(latO,latI)),(ew,sgnew,(latO,latI))):
    for lat in lats:
        for rev in(False,True):
            st=[]
            for idx,sp in sg:
                if sp<30 or sp>l.length-30: continue
                arm=[a for a in sigs[idx]['arms']]; d=along(l,sp,0)[1]*(-1 if rev else 1)
                best=min(arm,key=lambda a:a['dx']*d[0]+a['dz']*d[1])   # 入ってくる側の腕（逆向き）
                pos=(sp if not rev else l.length-sp)-(best['oh']+7.2)-2
                st.append(dict(d=round(pos,1),sig=idx,axis=best['axis']))
            P=lane(l,lat,4,rev); keep=[k for k,p in enumerate(P) if -760<p[1]<170 and (-330<p[0]<480 or l is ew)]; k0,k1=keep[0],keep[-1]
            for q in st: q['d']=round(q['d']-k0*4,1)
            streams.append(dict(pts=[[round(a,2),round(b,2)] for a,b in P[k0:k1+1]],stops=sorted([q for q in st if q['d']>15],key=lambda q:q['d']),speed=14.5 if lat==latI else 12.8,count=6 if l is main65 else 4))
V={0:12.,1:4.8,2:4.,3:1.2}
sp=[]
for k,q in enumerate(RT):
    v=V[int(q[3])]
    if q[3]==0:
        near=int(np.argmin(np.hypot(rs[:,0]-q[0],rs[:,1]-q[2])))
        if math.hypot(rs[near,0]-q[0],rs[near,1]-q[2])<9 and near<len(rs)-25: v=11 if rd[near]<rd[bridge[1]]-8 else 7.6
    sp.append(v)
for k in range(len(RT)-2,-1,-1): sp[k]=min(sp[k],math.sqrt(sp[k+1]**2+2*1.1*math.dist(RT[k][:3],RT[k+1][:3])))
def nearRT(p): return min(range(len(RT)),key=lambda j:math.dist((RT[j][0],RT[j][2]),p))
turns=[k for k in range(1,len(RT)) if RT[k][3]==1 and RT[k-1][3]!=1]
cues=[dict(i=nearRT(O((400,-1009))[0]),text='ループを下りて県道65号へ',icon='KeepLeft'),dict(i=turns[0],text='右折　流通元町の方へ',icon='Right'),dict(i=turns[1],text='左折　トラックターミナル',icon='Left'),dict(i=turns[2],text='左　浜松物流センター',icon='Left'),dict(i=len(RT)-3,text='浜松物流センター',icon='Goal')]
signs=[]
def road_sign(l,s,latp,w,h,lines,size,kind=''):
    p,d=along(l,s,latp); signs.append(dict(x=round(float(p[0]),2),z=round(float(p[1]),2),y=.14,yaw=round(math.degrees(math.atan2(d[0],d[1])),1),w=w,h=h,size=size,lines=lines,kind=kind,bottom=4.9))
road_sign(main65,sX-75,-HALF[4]-.8,5.2,2.0,['↑ 国道1号','← 磐田　流通元町 →'],.8)
road_sign(ew,eY-70,-HALF[4]-.8,4.8,2.0,['↑ 浜松市街','← 流通元町'],.95)
i=int(np.searchsorted(rd,rd[iToll]+70)); q=rs[i,:2]-rgt[i]*(rh[i]+.9); signs.append(dict(x=r2_(q[0]),z=r2_(q[1]),y=0,yaw=round(math.degrees(math.atan2(tan[i,0],tan[i,1])),1),w=5.0,h=2.3,size=.9,lines=['出口　県道65号','浜松市街・磐田'],kind='green',bottom=4.9))
wm=np.array([-4,-553.55]); wn=np.array([-.083,.9965]); q=wm+wn*.35; signs.append(dict(x=r2_(q[0]),z=r2_(q[1]),y=0,yaw=175.2,w=20,h=2.4,size=2.1,lines=['浜松物流センター'],kind='wall',bottom=7.6))
tolls=[dict(x=r2_((rs[iToll,:2]+rgt[iToll]*k)[0]),z=r2_((rs[iToll,:2]+rgt[iToll]*k)[1]),yaw=round(math.degrees(math.atan2(tan[iToll,0],tan[iToll,1])),1)+(0 if k<0 else 180),name='浜松 料金所') for k in(-7.0,7.6)]
# 停めてある車
roadsNear=unary_union([l for c in range(5) for l in R[c] if l.intersects(NEAR)]); free=prepared.prep(lot.intersection(NEAR).difference(allB.buffer(1.8)).difference(roadU.union(walkU).buffer(2.2)).difference(yard.buffer(3))); tries=0
mids=[(b[0].centroid,rect_of(b[0])) for b in B if b[0].area>90]; mt=STRtree([m[0] for m in mids])
while len(cars)<105 and tries<20000:
    tries+=1; p=(rnd.uniform(-300,460),rnd.uniform(-760,160)); P=Point(p)
    if not free.contains(P) or roadsNear.distance(P)>45: continue
    m=mids[int(mt.nearest(P))]
    if m[0].distance(P)>60 or m[1] is None: continue
    c=m[1][0]; a=math.degrees(math.atan2(c[1][0]-c[0][0],c[1][1]-c[0][1]))
    for k in range(rnd.choice([1,2,3,3,4])):
        q=(p[0]+math.sin(math.radians(a))*2.8*k,p[1]+math.cos(math.radians(a))*2.8*k)
        if not free.contains(Point(q)) or any(math.dist(q,u[:2])<2.7 for u in cars): break
        cars.append([q[0],q[1],a+90,rnd.choice(['Car_Sedan','Car_Kei','Car_Minivan','Car_Minivan','Car_Kei','Car_BoxTruck']) if k<1 else rnd.choice(['Car_Sedan','Car_Kei','Car_Minivan']),rnd.randrange(6)])
near_roads=[]
for c in range(5):
    for l in R[c]:
        if c>=1 and l.intersects(NEAR.buffer(80)): near_roads.append(dict(w=HALF[c]*2,pts=[round(v,1) for p in l.simplify(.5).coords for v in p]))
r2=lambda v:round(float(v),2)
meta=dict(name='浜松',source='国土地理院「地理院タイル」（ベクトルタイル・道路中心線・基盤地図情報数値標高モデル・空中写真）を加工して作成',
 route=[r2(v) for p in RT for v in p[:3]],routeSpeed=[r2(v) for v in sp],cues=cues,signs=signs,tolls=tolls,cars=[dict(x=r2(c[0]),z=r2(c[1]),yaw=round(c[2]%360,1),model=c[3],color=c[4]) for c in cars],bounds=[r2(v) for v in FAR.bounds],stops=stops,
 signals=[dict(x=r2(s['x']),z=r2(s['z']),split=s.get('split',False),arms=[{k:(r2(v) if k!='axis' else v) for k,v in a.items()} for a in s['arms']]) for s in sigs],
 streams=[dict(pts=[v for p in s['pts'] for v in p],stops=s['stops'],speed=s['speed'],count=s['count']) for s in streams],
 roads=near_roads,lamps=[r2(v) for l in lamps for v in l],lampY=[r2(v) for v in lampY],poles=[dict(pts=[r2(v) for p in r for v in p]) for r in poles],trees=[r2(v) for t in trees for v in t],
 goal=[r2(goal[0]),r2(goal[1]),r2(math.degrees(math.atan2(gd[0],gd[1])))])
json.dump(meta,open('res/hamamatsu.json','w'),ensure_ascii=False,separators=(',',':'))
# ---------------------------------------------------------------- 書き出し
mats=sorted({k[2] for k in A}); out=bytearray(struct.pack('<4sii',b'TWN1',len(mats),0))
for m in mats: b=m.encode(); out+=struct.pack('<B',len(b))+b
n=0;tv=tt_=0
for (i,j,m),(V,UV,Tt,_) in sorted(A.items()):
    V=np.vstack(V);UV=np.vstack(UV);Tt=np.concatenate(Tt); cx,cz=(i+.5)*CH,(j+.5)*CH
    q=np.round((V-[cx,0,cz])*100).astype(int)
    lim=np.abs(q).max()
    sc=1 if lim<32000 else 2
    q=np.round((V-[cx,0,cz])*100/sc).astype(int).clip(-32767,32767).astype('<i2')
    UV=UV-np.floor(UV.min(0)/4)*4 if m in('road','grass','soil','lot','walk','yard','water','bank') else UV
    out+=struct.pack('<iffiii',mats.index(m),cx,cz,sc,len(q),-(len(q)//4) if m in QM else len(Tt)); out+=np.c_[q].tobytes()+UV.astype('<f2').tobytes()+(b'' if m in QM else Tt.astype('<i4').tobytes()); n+=1;tv+=len(q);tt_+=len(Tt)//3
struct.pack_into('<i',out,8,n); open('res/hamamatsu_mesh.bytes','wb').write(out)
print('meshes',n,'verts',tv,'tris',tt_,'MB',len(out)/1e6,mats,'lamps',len(lamps),'poles',sum(map(len,poles)),'trees',len(trees))
import pickle; pickle.dump(dict(A={k:(np.vstack(v[0]),np.concatenate(v[2])) for k,v in A.items()},RT=RT,roadU=roadU,walkU=walkU,lot=lot,grass=grass,soil=soil,waterV=waterV,B=B,rampHigh=rampHigh,rampLow=rampLow,yard=yard,white=paintW,yellow=paintY,lamps=lamps,poles=poles,trees=trees,streams=streams),open('dbg.pkl','wb'))
