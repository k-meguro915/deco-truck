# 下道を作る共通の部品（三角形の入れ物・建物・書き出し）
import json,math,struct,collections,random
import numpy as np, mapbox_earcut as ec, cv2
from shapely.geometry import box,Point,LineString,Polygon,LinearRing
from shapely.ops import unary_union,linemerge,substring
from shapely import affinity,prepared,STRtree
from shapely.validation import make_valid
from load import *
import zoom,cls as CL
W={'3m未満':0,'3m-5.5m未満':1,'5.5m-13m未満':2,'13m-19.5m未満':3,'19.5m以上':4}
HALF=[1.4,2.3,3.4,4.6,7.6]; WALK=[0,0,0,2.4,3.0]
CH=180.
class Acc(dict):
    def add(s,mat,verts,uvs,tris,key=None):
        v=np.asarray(verts,float); c=v[:,[0,2]].mean(0) if key is None else key
        k=(math.floor(c[0]/CH),math.floor(c[1]/CH),mat); e=s.setdefault(k,[[],[],[],0])
        e[0].append(v); e[1].append(np.asarray(uvs,float)); e[2].append(np.asarray(tris,int).ravel()+e[3]); e[3]+=len(v)
A=Acc()
TER=[None]      # 地面の高さ（x,z → y）。None なら平ら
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
def ang(l,at):
    c=list(l.coords); 
    if math.dist(c[0],at)>math.dist(c[-1],at): c=c[::-1]
    L=LineString(c); q=L.interpolate(min(18,L.length)); return math.atan2(q.y-c[0][1],q.x-c[0][0])
def adiff(a,b): return abs((a-b+math.pi)%(2*math.pi)-math.pi)
def dash(l,on,off):
    s=0;o=[]
    while s<l.length: o.append((s,min(l.length,s+on))); s+=on+off
    from shapely.ops import substring
    return [substring(l,a,b) for a,b in o if b-a>.8]
def LS(g): return [q for q in getattr(g,'geoms',[g]) if q.geom_type=='LineString' and q.length>1]
def off(l,d): return l if d==0 else l.parallel_offset(abs(d),'left' if d>0 else 'right',join_style=1)
PAL={'white':(205,205,200),'gray':(130,132,134),'dark':(62,66,70),'blue':(52,104,150),'brown':(112,82,66),'red':(150,62,58),'green':(62,108,88)}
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
def arc(p0,d0,p1,d1,n=12):
    p0,d0,p1,d1=map(lambda v:np.array(v,float),(p0,d0,p1,d1)); den=d0[0]*d1[1]-d0[1]*d1[0]
    u=((p1[0]-p0[0])*d1[1]-(p1[1]-p0[1])*d1[0])/den; m=p0+d0*u
    return [((1-t)**2*p0+2*t*(1-t)*m+t*t*p1) for t in np.linspace(0,1,n)]
def along(l,s,lat):    # lat 右が正（進む向き）
    q=l.interpolate(s);a=l.interpolate(max(0,s-2));b=l.interpolate(min(l.length,s+2));d=np.array([b.x-a.x,b.y-a.y]);d/=np.linalg.norm(d)
    return np.array([q.x,q.y])+np.array([d[1],-d[0]])*lat,d
