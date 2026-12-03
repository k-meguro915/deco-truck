# 首都高3号は実寸（1:1）、東名・名神は 1/20 のまま
import sys, json, math, numpy as np
sys.path.insert(0,'/tmp/road')
import process as P0
from routes import *
HS_,VS_=P0.HS_,P0.VS_
proj,unproj,H,urban=P0.proj,P0.unproj,P0.H,P0.urban
OSM=json.load(open('/tmp/plateau/osm.json'))['elements']
DOWN=json.load(open('/tmp/plateau/down.json'))
def gsm(a,sig): return P0.gsmooth(np.asarray(a,float),sig)

def build_tm():
    rs=routes()
    t=resample(rs['tomei'],100); m=resample(rs['meishin'],100)
    line=t+m[1:]
    jt=joints(t); jm=joints(m); o2=len(t)-1
    js=[(i,n,k) for i,n,k in jt if k!='4']+[(i+o2,n,k) for i,n,k in jm]
    seen=set(); J=[]
    for i,n,k in sorted(js):
        if n in seen: continue
        seen.add(n); J.append([i,n,k])
    Pp=np.array([proj(*p) for p in line])/HS_
    Hc=np.array([H(*p) or 0.0 for p in line])
    def smooth(a,sig):
        r=int(sig*3); k=np.exp(-0.5*(np.arange(-r,r+1)/sig)**2); k/=k.sum()
        pad=np.pad(a,((r,r),(0,0)),mode='edge')
        return np.stack([np.convolve(pad[:,c],k,'valid') for c in range(a.shape[1])],1)
    def minradius(Q):
        d=np.diff(Q,axis=0); h=np.unwrap(np.arctan2(d[:,0],d[:,1])); ds=np.linalg.norm(d,axis=1)
        k=np.abs(np.diff(h))/((ds[1:]+ds[:-1])/2); kk=P0.gsmooth(k,4); return 1/kk.max(),1/kk
    Q=smooth(Pp,8)
    for it in range(200):
        r,rr=minradius(Q)
        if r>=320: break
        bad=np.zeros(len(Q)); bad[1:-1]=(rr<340).astype(float)
        w=np.clip(P0.gsmooth(bad,10)*4,0,1)[:,None]
        Q=Q*(1-w)+smooth(Q,6)*w
    print('tomei min radius',r)
    return line,Q,Hc,J

def shuto():
    pts=DOWN['pts']
    # 東名の起点（東京IC）で切る
    t0=routes()['tomei'][0]
    i=min(range(len(pts)),key=lambda k:dist(pts[k],t0)); pts=pts[:i+1]; pts[-1]=t0
    # 道ごとの階層（高さ）・ふた（建物の下を通る所）
    lay=[];cov=[]
    for wid,n,tags in DOWN['ways']:
        l=tags.get('layer'); c=1 if tags.get('tunnel')=='yes' else 0
        for k in range(n-1 if lay else n):
            lay.append(None if l in (None,'-1') else int(l)); cov.append(c)
    lay=lay[:len(pts)]; cov=cov[:len(pts)]
    while len(lay)<len(pts): lay.append(lay[-1]); cov.append(0)
    # 実寸 10m ごとに
    R_=[proj(*p) for p in pts]
    cum=[0.0]
    for a,b in zip(R_,R_[1:]): cum.append(cum[-1]+math.dist(a,b))
    L=cum[-1]; n=int(L//10)+1; ss=np.linspace(0,L,n)
    X=np.interp(ss,cum,[p[0] for p in R_]); Z=np.interp(ss,cum,[p[1] for p in R_])
    X=gsm(X,1.0); Z=gsm(Z,1.0)
    # 階層を高さへ（未設定は前後から補間）
    known=[(c,9+5*l) for c,l in zip(cum,lay) if l is not None]
    el=np.interp(ss,[k[0] for k in known],[k[1] for k in known])
    cv=np.interp(ss,cum,cov)>0.5
    print('shuto real length',L,'pts',n)
    return ss,X,Z,el,cv

def export():
    line,Q,Hc,J=build_tm()
    ssh,SX,SZ,sel,scov=shuto()
    T=np.array([Q[0,0]-SX[-1], Q[0,1]-SZ[-1]])   # 実寸 → ゲーム座標のずらし
    def sh_lonlat(x,z): return unproj(x-T[0],z-T[1])   # ゲーム座標（首都高の近く）→ 経緯度
    # ---- 東名・名神（以前と同じ作り方）----
    g=Hc/VS_
    ds=np.linalg.norm(np.diff(Q,axis=0),axis=1); s=np.concatenate([[0],np.cumsum(ds)])
    road=P0.minmaxfilter(g,13,np.min); road=P0.minmaxfilter(road,13,np.max); road=P0.gsmooth(road,6)
    G=0.045
    for _ in range(3):
        for i in range(1,len(road)): road[i]=min(max(road[i],road[i-1]-G*ds[i-1]),road[i-1]+G*ds[i-1])
        for i in range(len(road)-2,-1,-1): road[i]=min(max(road[i],road[i+1]-G*ds[i]),road[i+1]+G*ds[i])
    road=P0.gsmooth(road,3)
    cover=g-road
    tunnel=(P0.gsmooth(cover,2)>7).astype(int)
    i=0; N=len(tunnel)
    while i<N:
        if tunnel[i]:
            j=i
            while j<N and tunnel[j]: j+=1
            if s[min(j,N-1)]-s[i]<40: tunnel[i:j]=0
            i=j
        else: i+=1
    U=np.array([urban(*p) for p in line])
    idx=list(range(0,len(Q),2))
    if idx[-1]!=len(Q)-1: idx.append(len(Q)-1)
    # ---- 首都高（実寸）----
    sg=np.array([(H(*sh_lonlat(x+T[0],z+T[1])) or 0.0)/VS_ for x,z in zip(SX,SZ)])
    sg=gsm(sg,3)
    sroad=sg+gsm(sel,6)
    GS=0.05
    for _ in range(3):
        for i in range(1,len(sroad)): sroad[i]=min(max(sroad[i],sroad[i-1]-GS*10),sroad[i-1]+GS*10)
        for i in range(len(sroad)-2,-1,-1): sroad[i]=min(max(sroad[i],sroad[i+1]-GS*10),sroad[i+1]+GS*10)
    # 東名の入口で高さをそろえる（東名側を 600m かけて合わせる）
    dh=sroad[-1]-road[0]
    road=road+dh*np.clip(1-s/600.0,0,1)
    bridge=(((road-P0.gsmooth(g,2))>5)).astype(int)
    NS=len(SX)-1   # 首都高の点の数（最後の点は東名の最初の点と同じなので除く）
    # 246 号の上か（一般道との距離）
    trunk=[]
    for e in OSM:
        t=e['tags']
        if t.get('highway')=='trunk' and t.get('ref') in ('246','412'):
            g_=[(q['lon'],q['lat']) for q in e['geometry']]
            for a,b in zip(g_,g_[1:]):
                pa=proj(*a); pb=proj(*b); m=max(1,int(math.dist(pa,pb)/8))
                for k in range(m+1): trunk.append((pa[0]+(pb[0]-pa[0])*k/m, pa[1]+(pb[1]-pa[1])*k/m))
    trunk=np.array(trunk)
    street=[]
    for x,z in zip(SX,SZ):
        d=np.min(np.hypot(trunk[:,0]-x,trunk[:,1]-z)); street.append(1 if d<30 else 0)
    street=np.array(street)
    # 実際の km（首都高は谷町から。東名は 1/20 で換算）
    pts=[]; lanes=[]
    for k in range(NS):
        pts.append([SX[k]+T[0],SZ[k]+T[1],sroad[k],sg[k],0,1 if sroad[k]-sg[k]>3 else 0,1.0,2,ssh[k]/1000,int(scov[k]),int(street[k])])
    kmS=ssh[-1]/1000
    remap={}
    for k,i in enumerate(idx):
        remap[i]=NS+k
        pts.append([Q[i,0],Q[i,1],road[i],g[i],int(tunnel[i]),int(bridge[i]),float(U[i]),3,kmS+s[i]*HS_/1000,0,0])
    PT=np.array(pts,float)
    # 車線数：東名の最初 300m で 2→3
    ln=PT[:,7].copy()
    ln=np.clip(P0.gsmooth(ln,8),2,3); PT[:,7]=ln
    def out_idx(i): return remap[min(idx,key=lambda q:abs(q-i))]
    # ---- 出入口（首都高は OSM から：向き別・左右別）----
    sh_xy=np.stack([SX,SZ],1)
    def near_sh(lon,lat):
        p=np.array(proj(lon,lat)); return int(np.argmin(np.linalg.norm(sh_xy-p,axis=1)))
    links={e['id']:e for e in OSM}
    def at(wid,first):
        g_=links[wid]['geometry']; q=g_[0] if first else g_[-1]; return near_sh(q['lon'],q['lat'])
    # side: -1 左 / 1 右（それぞれの向きで進む向きに対して）
    # [名前, 種類(1=出入口 3=JCT), 下り入口, 下り出口, 上り入口, 上り出口]   (位置の点, 左右)
    SJ=[('飯倉',1,(0,-1),None,None,(0,-1)),
        ('谷町JCT',3,None,None,None,None),
        ('高樹町',1,None,(at(202809278,True),-1),(at(203832857,False),-1),None),
        ('渋谷',1,(at(775539556,False),-1),(at(311740421,True),-1),(at(311740424,False),-1),(at(382210314,True),-1)),
        ('大橋JCT',3,None,None,None,None),
        ('池尻',1,(at(199152232,False),1),None,None,(at(227213875,True),1)),
        ('三軒茶屋',1,None,(at(227213874,True),1),(at(227213878,False),1),None),
        ('用賀',1,None,(at(201278188,True),-1),(at(678426241,False),-1),None)]
    JL=[]   # [index, name, kind, in1i,in1s,out1i,out1s,in2i,in2s,out2i,out2s]
    jpos={'谷町JCT':0,'大橋JCT':at(78334075,True)}
    for nm,kd,a,b,c,d in SJ:
        vals=[a,b,c,d]
        ii=[v[0] for v in vals if v]
        li=jpos.get(nm, int(round(np.mean(ii))) if ii else 0)
        row=[li,nm,kd]
        for v in vals: row+= [v[0],v[1]] if v else [li,0]
        JL.append(row)
    shn={r[0] for r in SJ}
    for i,n,kd in J:
        k=out_idx(i)
        if kd=='4' or n in shn: continue
        JL.append([k,n,int(kd),k,-1,k,-1,k,-1,k,-1])
    JL.sort(key=lambda r:r[0])
    for r in JL[:12]: print(r)
    # ---- SA・PA ----
    jidx={n:i for i,n,kd in J}
    ANCH=[('東京',0),('東名川崎',7.6),('横浜青葉',13.3),('横浜町田',19.7),('綾瀬SIC',28.9),('厚木',35.0),('大井松田',57.9),
          ('足柄SIC',80.5),('御殿場',83.2),('裾野',95.0),('沼津',104.5),('愛鷹SIC',107.1),('富士',122.7),('富士川SIC',128.7),
          ('清水',149.0),('静岡',163.0),('焼津',174.8),('吉田',186.8),('相良牧之原',197.8),('菊川',203.0),('掛川',209.0),
          ('袋井',220.6),('浜松',231.2),('浜松西',241.7),('三ケ日',252.3),('豊川',275.2),('音羽蒲郡',286.4),('岡崎',299.6),
          ('小牧',346.7),('養老SASIC',381.7),('多賀SIC',416.7),('湖東三山SIC',424.2),('西宮IC/JCT',536.0)]
    ANCH=[(jidx[n],k) for n,k in ANCH if n in jidx]
    def kp_index(kp):
        for (i0,k0),(i1,k1) in zip(ANCH,ANCH[1:]):
            if k0<=kp<=k1: return i0+(i1-i0)*(kp-k0)/(k1-k0)
        return ANCH[-1][0]
    rest=[]
    for name,kind,kpd,kpu in P0.REST:
        for dirc,kp in ((1,kpd),(2,kpu)):
            if kp is None: continue
            i=int(round(kp_index(kp)))
            if 0<=i<len(Q): rest.append([out_idx(i),name,kind,dirc])
    # ---- 横方向の地形（50m ごと。首都高は実寸の距離で）----
    OFFS=P0.OFFS; lat=[]
    XY=PT[:,:2]
    for k in range(0,len(PT),5):
        a=XY[max(k-1,0)]; b=XY[min(k+1,len(PT)-1)]; t=(b-a)/np.linalg.norm(b-a); rgt=np.array([t[1],-t[0]])
        row=[]
        for o in OFFS:
            p=XY[k]+rgt*o
            lon,la = sh_lonlat(*p) if k<NS else unproj(p[0]*HS_,p[1]*HS_)
            h=H(lon,la); row.append(round((h or 0.0)/VS_,1))
        lat.append(row)
    # ---- 遠景（首都高に近いセルは実寸で、ほかは 1/20 で）----
    cell=100.0; mn=XY.min(0)-2600; mx=XY.max(0)+2600
    nx=int((mx[0]-mn[0])/cell)+1; nz=int((mx[1]-mn[1])/cell)+1
    shs=XY[:NS:10]; tms=XY[NS::20]
    far=[];farU=[]
    for zi in range(nz):
        for xi in range(nx):
            x=mn[0]+xi*cell; z=mn[1]+zi*cell
            dS=np.min(np.hypot(shs[:,0]-x,shs[:,1]-z)); dT=np.min(np.hypot(tms[:,0]-x,tms[:,1]-z))
            if dS<dT: lon,la=sh_lonlat(x,z)
            else: lon,la=unproj(x*HS_,z*HS_)
            h=H(lon,la); far.append(float('nan') if h is None else h/VS_); farU.append(round(urban(lon,la),2))
    F=np.array(far).reshape(nz,nx)
    for _ in range(300):
        m=np.isnan(F)
        if not m.any(): break
        P2=np.pad(F,1,mode='edge'); acc=np.zeros_like(F); cnt=np.zeros_like(F)
        for dz in (-1,0,1):
            for dx in (-1,0,1):
                v=P2[1+dz:1+dz+nz,1+dx:1+dx+nx]; ok=~np.isnan(v); acc+=np.where(ok,v,0); cnt+=ok
        F=np.where(m&(cnt>0),acc/np.maximum(cnt,1),F)
    far=[round(float(v),1) for v in np.nan_to_num(F).ravel()]
    tt=proj(139.7454,35.6586)
    pts_out=[]
    for r in PT:
        pts_out+= [round(float(r[0]),2),round(float(r[1]),2),round(float(r[2]),2),round(float(r[3]),2),int(r[4]),int(r[5]),round(float(r[6]),2),round(float(r[7]),2),round(float(r[8]),3),int(r[9]),int(r[10])]
    J=JL
    # 大橋JCT（ループの建物）
    oc=np.array(proj(139.68773,35.65132))+T
    data=dict(name='首都高・東名・名神',scaleH=HS_,scaleV=VS_,points=pts_out,stride=11,shutoPoints=NS,
              joints=[j[0] for j in J],jointNames=[j[1] for j in J],jointKinds=[j[2] for j in J],
              jointIn1=[j[3] for j in J],jointIn1Side=[j[4] for j in J],jointOut1=[j[5] for j in J],jointOut1Side=[j[6] for j in J],
              jointIn2=[j[7] for j in J],jointIn2Side=[j[8] for j in J],jointOut2=[j[9] for j in J],jointOut2Side=[j[10] for j in J],
              restIndex=[r[0] for r in rest],restNames=[r[1] for r in rest],restKinds=[r[2] for r in rest],restDirs=[r[3] for r in rest],
              landmarkNames=['東京タワー','大橋JCT'],landmarkX=[tt[0]+T[0],float(oc[0])],landmarkZ=[tt[1]+T[1],float(oc[1])],landmarkH=[333.0,35.0],
              lateralEvery=5,offsets=OFFS,lateral=sum(lat,[]),farX0=float(mn[0]),farZ0=float(mn[1]),farCell=cell,farNX=nx,farNZ=nz,far=far,farU=farU)
    print('points',len(PT),'shuto',NS,'far',nx,nz,'T',T)
    return data,T,PT,NS
if __name__=='__main__':
    data,T,PT,NS=export()
    json.dump(data,open('/tmp/road/out/tomei_meishin.json','w'),ensure_ascii=False,separators=(',',':'))
    np.save('/tmp/road/out/T.npy',T); np.save('/tmp/road/out/PT.npy',PT)
